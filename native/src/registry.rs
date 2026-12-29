use serde::Deserialize;
use serde_json::Value;
use std::collections::HashMap;
use std::os::windows::process::CommandExt;
use std::process::Command;
use winreg::enums::*;
use winreg::{RegKey, RegValue};

#[derive(Clone, Copy, PartialEq, Eq)]
pub enum State {
    Optimized,
    Default,
    Custom,
}

#[derive(Deserialize)]
struct RegistryFile {
    tweaks: HashMap<String, NativeTweak>,
}

#[derive(Deserialize, Clone)]
pub struct Choice {
    pub value: Value,
    #[allow(dead_code)]
    pub label: String,
}

#[derive(Deserialize, Clone)]
pub struct NativeTweak {
    pub kind: String,
    pub rows: Vec<RegRow>,
    #[serde(default)]
    pub choices: Vec<Choice>,
    #[serde(default)]
    pub recommended: Option<Value>,
    #[serde(default)]
    pub default: Option<Value>,
    #[serde(default)]
    pub editable: bool,
    #[serde(default)]
    pub requires: Vec<String>,
    #[serde(default)]
    pub reboot: bool,
    #[serde(default)]
    pub explorer: bool,
    #[serde(default)]
    pub confirm: Option<String>,
    #[serde(default)]
    pub subgroup: Option<String>,
    #[serde(default)]
    pub setting: Option<String>,
    #[serde(default)]
    pub services: Vec<ServiceRow>,
    #[serde(default)]
    pub start: Vec<String>,
    #[serde(default)]
    pub light: Vec<String>,
    #[serde(default)]
    pub manual: Vec<String>,
    #[serde(default)]
    pub akarios_rows: Vec<ServiceRow>,
    #[serde(default)]
    pub effects: Vec<VisualEffect>,
}

#[derive(Deserialize, Clone)]
pub struct VisualEffect {
    #[allow(dead_code)]
    pub id: String,
    pub off: String,
    #[serde(default)]
    pub akari_off: bool,
    pub row: RegRow,
}

#[derive(Deserialize, Clone)]
pub struct ServiceRow {
    pub name: String,
    #[serde(default)]
    pub default: u32,
    #[serde(default)]
    pub off: Option<u32>,
    #[serde(default)]
    pub start: Option<u32>,
}

#[derive(Deserialize, Clone)]
pub struct RegRow {
    pub path: String,
    pub name: Option<String>,
    #[serde(rename = "type")]
    pub kind: Option<String>,
    pub value: Option<Value>,
    pub default: Option<Value>,
    pub entry: Option<String>,
    pub mask: Option<Value>,
}

pub struct NativeRegistry {
    tweaks: HashMap<String, NativeTweak>,
    build: u32,
}

enum RowTarget {
    Key,
    DeleteKey,
    Value(ValueData),
}

enum ValueData {
    Delete,
    DWord(u32),
    QWord(u64),
    String(String),
    ExpandString(String),
    Binary(Vec<u8>),
    MultiString(Vec<String>),
}

fn current_build() -> u32 {
    RegKey::predef(HKEY_LOCAL_MACHINE)
        .open_subkey("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion")
        .ok()
        .and_then(|key| key.get_value::<String, _>("CurrentBuild").ok())
        .and_then(|v| v.parse::<u32>().ok())
        .unwrap_or(22000)
}

fn split_path(path: &str) -> Option<(bool, String)> {
    let trimmed = path.trim();
    for (prefix, hkcu) in [("HKLM:\\", false), ("HKCU:\\", true), ("HKLM:/", false), ("HKCU:/", true)] {
        if let Some(rest) = trimmed.strip_prefix(prefix) {
            let rest = rest.trim_matches(|c| c == '\\' || c == '/');
            if rest.is_empty() {
                return None;
            }
            return Some((hkcu, rest.replace('/', "\\")));
        }
    }
    None
}

fn root_key(hkcu: bool) -> RegKey {
    if hkcu {
        RegKey::predef(HKEY_CURRENT_USER)
    } else {
        RegKey::predef(HKEY_LOCAL_MACHINE)
    }
}

fn resolve_json(value: &Value, build: u32) -> Value {
    match value {
        Value::Object(map) => {
            let key = if build >= 22000 { "Win11" } else { "Win10" };
            map.get(key).cloned().unwrap_or(Value::Null)
        }
        other => other.clone(),
    }
}

fn parse_bytes(value: &Value) -> Option<Vec<u8>> {
    match value {
        Value::String(text) => {
            let mut bytes = Vec::new();
            for part in text.split(',') {
                let part = part.trim().trim_start_matches("0x").trim_start_matches("0X");
                if part.is_empty() {
                    continue;
                }
                bytes.push(u8::from_str_radix(part, 16).ok()?);
            }
            Some(bytes)
        }
        Value::Array(items) => {
            let mut bytes = Vec::new();
            for item in items {
                bytes.push(item.as_u64()? as u8);
            }
            Some(bytes)
        }
        _ => None,
    }
}

fn text_value(value: &Value) -> String {
    match value {
        Value::String(s) => s.clone(),
        Value::Null => String::new(),
        other => other.to_string(),
    }
}

fn number_i64(value: &Value) -> Option<i64> {
    match value {
        Value::Number(n) => n
            .as_i64()
            .or_else(|| n.as_u64().map(|v| v as i64))
            .or_else(|| n.as_f64().map(|v| v as i64)),
        Value::String(s) => {
            let s = s.trim();
            if let Some(hex) = s.strip_prefix("0x").or_else(|| s.strip_prefix("0X")) {
                i64::from_str_radix(hex, 16).ok()
            } else {
                s.parse::<i64>().ok()
            }
        }
        _ => None,
    }
}

fn value_equals(expected: &Value, kind: Option<&str>, actual: &ActualValue) -> bool {
    match (kind.unwrap_or("String"), actual) {
        (_, ActualValue::Missing) => false,
        ("DWord", ActualValue::DWord(v)) => number_i64(expected).map(|n| (n as u32) == *v).unwrap_or(false),
        ("QWord", ActualValue::QWord(v)) => number_i64(expected).map(|n| (n as u64) == *v).unwrap_or(false),
        ("String", ActualValue::String(v)) => text_value(expected) == *v,
        ("ExpandString", ActualValue::String(v)) => {
            text_value(expected) == *v || expand_env(&text_value(expected)) == expand_env(v)
        }
        ("Binary", ActualValue::Binary(v)) => parse_bytes(expected).map(|b| b == *v).unwrap_or(false),
        ("MultiString", ActualValue::MultiString(v)) => match expected {
            Value::Array(items) => {
                let want: Vec<String> = items.iter().map(|x| x.as_str().unwrap_or("").to_string()).collect();
                want == *v
            }
            Value::String(s) => *s == v.join(" "),
            _ => false,
        },
        _ => false,
    }
}

enum ActualValue {
    Missing,
    DWord(u32),
    QWord(u64),
    String(String),
    Binary(Vec<u8>),
    MultiString(Vec<String>),
    Other,
}

fn expand_env(text: &str) -> String {
    let mut out = String::with_capacity(text.len());
    let mut rest = text;
    while let Some(start) = rest.find('%') {
        out.push_str(&rest[..start]);
        let after = &rest[start + 1..];
        if let Some(end) = after.find('%') {
            let name = &after[..end];
            let value = std::env::var(name).unwrap_or_else(|_| format!("%{name}%"));
            out.push_str(&value);
            rest = &after[end + 1..];
        } else {
            out.push('%');
            rest = after;
        }
    }
    out.push_str(rest);
    out
}

fn read_actual(key: Option<&RegKey>, name: &str) -> ActualValue {
    let Some(key) = key else {
        return ActualValue::Missing;
    };
    let Ok(raw) = key.get_raw_value(name) else {
        return ActualValue::Missing;
    };
    match raw.vtype {
        REG_DWORD => {
            let bytes: [u8; 4] = raw.bytes.iter().take(4).copied().collect::<Vec<_>>().try_into().unwrap_or([0; 4]);
            ActualValue::DWord(u32::from_le_bytes(bytes))
        }
        REG_QWORD => {
            let bytes: [u8; 8] = raw.bytes.iter().take(8).copied().collect::<Vec<_>>().try_into().unwrap_or([0; 8]);
            ActualValue::QWord(u64::from_le_bytes(bytes))
        }
        REG_SZ | REG_EXPAND_SZ => match key.get_value::<String, _>(name) {
            Ok(s) => ActualValue::String(s),
            Err(_) => ActualValue::Other,
        },
        REG_BINARY => ActualValue::Binary(raw.bytes.to_vec()),
        REG_MULTI_SZ => match key.get_value::<Vec<String>, _>(name) {
            Ok(v) => ActualValue::MultiString(v),
            Err(_) => ActualValue::Other,
        },
        _ => ActualValue::Other,
    }
}

fn entry_pairs(text: &str) -> Vec<(String, String)> {
    let mut pairs = Vec::new();
    for part in text.split(';') {
        let part = part.trim();
        if part.is_empty() {
            continue;
        }
        if let Some(pos) = part.find('=') {
            pairs.push((part[..pos].to_string(), part[pos + 1..].to_string()));
        }
    }
    pairs
}

fn get_entry_value(text: &str, entry: &str) -> Option<String> {
    entry_pairs(text)
        .into_iter()
        .find(|(name, _)| name == entry)
        .map(|(_, value)| value)
}

fn set_entry_value(text: &str, entry: &str, value: Option<&str>) -> Option<String> {
    let mut pairs = entry_pairs(text);
    let pos = pairs.iter().position(|(name, _)| name == entry);
    match (value, pos) {
        (None, Some(i)) => {
            pairs.remove(i);
        }
        (Some(v), Some(i)) => pairs[i].1 = v.to_string(),
        (Some(v), None) => pairs.push((entry.to_string(), v.to_string())),
        (None, None) => {}
    }
    if pairs.is_empty() {
        return None;
    }
    Some(
        pairs
            .into_iter()
            .map(|(name, value)| format!("{name}={value};"))
            .collect::<Vec<_>>()
            .join(""),
    )
}

fn masked_bytes(bytes: &[u8], mask: &[u8]) -> Vec<u8> {
    (0..mask.len())
        .map(|i| {
            let b = bytes.get(i).copied().unwrap_or(0);
            b & mask[i]
        })
        .collect()
}

fn merge_mask_bytes(current: &[u8], value: &[u8], mask: &[u8]) -> Vec<u8> {
    let n = current.len().max(mask.len());
    (0..n)
        .map(|i| {
            let cb = current.get(i).copied().unwrap_or(0);
            let mb = mask.get(i).copied().unwrap_or(0);
            let vb = value.get(i).copied().unwrap_or(0);
            (cb & !mb) | (vb & mb)
        })
        .collect()
}

fn target_for(value: Option<&Value>, kind: Option<&str>, build: u32) -> RowTarget {
    let Some(value) = value else {
        return RowTarget::Value(ValueData::Delete);
    };
    let resolved = resolve_json(value, build);
    if let Value::String(text) = &resolved {
        if kind.is_none() && matches!(text.as_str(), "Key" | "Delete" | "DeleteKey" | "Remove") {
            return if text == "Key" {
                RowTarget::Key
            } else {
                RowTarget::DeleteKey
            };
        }
    }
    if resolved.is_null() {
        if kind.is_none() {
            return RowTarget::DeleteKey;
        }
        return RowTarget::Value(ValueData::Delete);
    }
    match kind.unwrap_or("String") {
        "DWord" => {
            let number = number_i64(&resolved).unwrap_or(0);
            RowTarget::Value(ValueData::DWord(number as u32))
        }
        "QWord" => {
            let number = number_i64(&resolved).unwrap_or(0);
            RowTarget::Value(ValueData::QWord(number as u64))
        }
        "Binary" => RowTarget::Value(ValueData::Binary(parse_bytes(&resolved).unwrap_or_default())),
        "ExpandString" => RowTarget::Value(ValueData::ExpandString(text_value(&resolved))),
        "MultiString" => {
            let items = match &resolved {
                Value::Array(values) => values.iter().map(text_value).collect::<Vec<_>>(),
                Value::String(text) => vec![text.clone()],
                _ => Vec::new(),
            };
            RowTarget::Value(ValueData::MultiString(items))
        }
        _ => RowTarget::Value(ValueData::String(text_value(&resolved))),
    }
}

fn row_expected(row: &RegRow, raw: Option<&Value>, build: u32) -> Option<ValueData> {
    let kind = row.kind.as_deref().unwrap_or("String");
    let target = target_for(raw, Some(kind), build);
    match target {
        RowTarget::Value(ValueData::Delete) => None,
        RowTarget::Value(v) => Some(v),
        RowTarget::Key | RowTarget::DeleteKey => None,
    }
}

fn row_matches(row: &RegRow, apply: bool, build: u32) -> bool {
    let Some((hkcu, path)) = split_path(&row.path) else {
        return false;
    };
    let raw = if apply { row.value.as_ref() } else { row.default.as_ref() };
    let root = root_key(hkcu);
    let key = root.open_subkey_with_flags(&path, KEY_READ).ok();
    if row.name.is_none() {
        let exists = key.is_some();
        return match target_for(raw, None, build) {
            RowTarget::Key => exists,
            RowTarget::DeleteKey => !exists,
            _ => false,
        };
    }
    let name = row.name.as_ref().unwrap();
    // Entry row: part of a String value.
    if let Some(entry) = &row.entry {
        let actual = match read_actual(key.as_ref(), name) {
            ActualValue::String(s) => s,
            _ => String::new(),
        };
        let expected = raw.map(|v| resolve_json(v, build)).filter(|v| !v.is_null()).map(|v| text_value(&v));
        let current = get_entry_value(&actual, entry);
        return current == expected;
    }
    // Mask row: masked bytes of a Binary value.
    if let Some(mask_value) = &row.mask {
        let mask = parse_bytes(mask_value).unwrap_or_default();
        let actual = match read_actual(key.as_ref(), name) {
            ActualValue::Binary(b) => b,
            _ => return false,
        };
        let expected_bytes = raw.map(|v| parse_bytes(&resolve_json(v, build)).unwrap_or_default()).unwrap_or_default();
        return masked_bytes(&actual, &mask) == masked_bytes(&expected_bytes, &mask);
    }
    let actual = read_actual(key.as_ref(), name);
    match target_for(raw, Some(row.kind.as_deref().unwrap_or("String")), build) {
        RowTarget::Value(ValueData::Delete) => matches!(actual, ActualValue::Missing),
        RowTarget::Value(ValueData::DWord(v)) => matches!(actual, ActualValue::DWord(a) if a == v),
        RowTarget::Value(ValueData::QWord(v)) => matches!(actual, ActualValue::QWord(a) if a == v),
        RowTarget::Value(ValueData::String(v)) => matches!(&actual, ActualValue::String(a) if *a == v),
        RowTarget::Value(ValueData::ExpandString(v)) => {
            matches!(&actual, ActualValue::String(a) if expand_env(a) == expand_env(&v))
        }
        RowTarget::Value(ValueData::Binary(v)) => matches!(&actual, ActualValue::Binary(a) if *a == v),
        RowTarget::Value(ValueData::MultiString(v)) => matches!(&actual, ActualValue::MultiString(a) if *a == v),
        RowTarget::Key => key.is_some(),
        RowTarget::DeleteKey => key.is_none(),
    }
}

fn write_value(key: &RegKey, name: &str, data: ValueData) -> Result<(), String> {
    match data {
        ValueData::Delete => match key.delete_value(name) {
            Ok(_) => Ok(()),
            Err(err) if err.kind() == std::io::ErrorKind::NotFound => Ok(()),
            Err(err) => Err(err.to_string()),
        },
        ValueData::DWord(v) => key.set_value(name, &v).map_err(|e| e.to_string()),
        ValueData::QWord(v) => key.set_value(name, &v).map_err(|e| e.to_string()),
        ValueData::String(v) => key.set_value(name, &v).map_err(|e| e.to_string()),
        ValueData::ExpandString(v) => key.set_value(name, &v).map_err(|e| e.to_string()),
        ValueData::Binary(v) => key
            .set_raw_value(
                name,
                &RegValue {
                    bytes: v.into(),
                    vtype: REG_BINARY,
                },
            )
            .map_err(|e| e.to_string()),
        ValueData::MultiString(v) => key.set_value(name, &v).map_err(|e| e.to_string()),
    }
}

fn write_row(row: &RegRow, apply: bool, build: u32, override_value: Option<&Value>) -> Result<(), String> {
    let Some((hkcu, path)) = split_path(&row.path) else {
        return Err(format!("unsupported registry path '{}'", row.path));
    };
    let root = root_key(hkcu);
    let raw = override_value.or(if apply { row.value.as_ref() } else { row.default.as_ref() });
    let kind = row.name.as_ref().map(|_| row.kind.as_deref().unwrap_or("String"));
    if row.name.is_none() {
        return match target_for(raw, None, build) {
            RowTarget::Key => root.create_subkey(&path).map(|_| ()).map_err(|e| e.to_string()),
            RowTarget::DeleteKey => {
                if root.open_subkey(&path).is_ok() {
                    root.delete_subkey_all(&path).map_err(|e| e.to_string())?;
                }
                Ok(())
            }
            _ => Err("invalid key row".into()),
        };
    }
    let name = row.name.as_ref().unwrap();
    if let Some(entry) = &row.entry {
        let current = match root.open_subkey_with_flags(&path, KEY_READ | KEY_SET_VALUE) {
            Ok(key) => match read_actual(Some(&key), name) {
                ActualValue::String(s) => s,
                _ => String::new(),
            },
            Err(_) => String::new(),
        };
        let value = raw.map(|v| resolve_json(v, build)).filter(|v| !v.is_null()).map(|v| text_value(&v));
        match set_entry_value(&current, entry, value.as_deref()) {
            None => {
                if let Ok(key) = root.open_subkey_with_flags(&path, KEY_SET_VALUE) {
                    let _ = key.delete_value(name);
                }
            }
            Some(text) => {
                let (key, _) = root.create_subkey(&path).map_err(|e| format!("{path}: {e}"))?;
                key.set_value(name, &text).map_err(|e| e.to_string())?;
            }
        }
        return Ok(());
    }
    if let Some(mask_value) = &row.mask {
        let mask = parse_bytes(mask_value).unwrap_or_default();
        let default_bytes = row
            .default
            .as_ref()
            .map(|v| parse_bytes(&resolve_json(v, build)).unwrap_or_default())
            .unwrap_or_default();
        let key = root.open_subkey_with_flags(&path, KEY_READ | KEY_SET_VALUE).ok();
        let current = match key.as_ref().map(|k| read_actual(Some(k), name)) {
            Some(ActualValue::Binary(b)) if b.len() >= default_bytes.len() && !default_bytes.is_empty() => b,
            _ => default_bytes,
        };
        let value_bytes = raw.map(|v| parse_bytes(&resolve_json(v, build)).unwrap_or_default()).unwrap_or_default();
        let merged = merge_mask_bytes(&current, &value_bytes, &mask);
        let (key, _) = root.create_subkey(&path).map_err(|e| format!("{path}: {e}"))?;
        let _ = key.delete_value(name);
        return key
            .set_raw_value(
                name,
                &RegValue {
                    bytes: merged.into(),
                    vtype: REG_BINARY,
                },
            )
            .map_err(|e| e.to_string());
    }
    let target = target_for(raw, kind, build);
    match target {
        RowTarget::Value(data) => {
            if matches!(data, ValueData::Delete) {
                if let Ok(key) = root.open_subkey_with_flags(&path, KEY_SET_VALUE) {
                    return write_value(&key, name, data);
                }
                return Ok(());
            }
            let (key, _) = root.create_subkey(&path).map_err(|e| format!("{path}: {e}"))?;
            write_value(&key, name, data)
        }
        _ => Err("invalid value row".into()),
    }
}

fn value_string(value: &Value) -> String {
    match value {
        Value::String(s) => s.clone(),
        Value::Null => String::new(),
        other => other.to_string(),
    }
}

pub(crate) fn service_start(name: &str) -> Option<u32> {
    let key = RegKey::predef(HKEY_LOCAL_MACHINE)
        .open_subkey(format!("SYSTEM\\CurrentControlSet\\Services\\{name}"))
        .ok()?;
    key.get_value::<u32, _>("Start").ok()
}

pub(crate) fn set_service_start(name: &str, value: u32) -> Result<(), String> {
    let write = || -> Result<(), String> {
        let key = RegKey::predef(HKEY_LOCAL_MACHINE)
            .open_subkey_with_flags(format!("SYSTEM\\CurrentControlSet\\Services\\{name}"), KEY_SET_VALUE)
            .map_err(|e| format!("{name}: {e}"))?;
        key.set_value("Start", &value).map_err(|e| format!("{name}: {e}"))
    };
    match write() {
        Ok(()) => Ok(()),
        Err(_) => crate::trusted::with_trusted(write)?,
    }
}

fn service_control(name: &str, action: &str) {
    let _ = Command::new("sc")
        .args([action, name])
        .creation_flags(CREATE_NO_WINDOW)
        .status();
}

fn hibernate_enabled() -> Option<u32> {
    RegKey::predef(HKEY_LOCAL_MACHINE)
        .open_subkey("SYSTEM\\CurrentControlSet\\Control\\Power")
        .ok()
        .and_then(|k| k.get_value::<u32, _>("HibernateEnabled").ok())
}

fn service_pick_rows(tweak: &NativeTweak, pick: &str) -> Vec<(String, u32)> {
    let mut rows = Vec::new();
    for svc in &tweak.services {
        if service_start(&svc.name).is_none() {
            continue;
        }
        let value = match pick {
            "Light" => {
                if tweak.light.iter().any(|n| n == &svc.name) {
                    4
                } else {
                    svc.default
                }
            }
            "Manual" => {
                if tweak.manual.iter().any(|n| n == &svc.name) {
                    3
                } else {
                    svc.default
                }
            }
            "AkariOS" => tweak
                .akarios_rows
                .iter()
                .find(|r| r.name == svc.name)
                .and_then(|r| r.start)
                .unwrap_or(svc.default),
            _ => svc.default,
        };
        rows.push((svc.name.clone(), value));
    }
    rows
}

fn service_choice_value(tweak: &NativeTweak) -> Option<String> {
    let present: Vec<(String, Option<u32>)> = tweak
        .services
        .iter()
        .filter(|svc| service_start(&svc.name).is_some())
        .map(|svc| (svc.name.clone(), service_start(&svc.name)))
        .collect();
    if present.is_empty() {
        return Some("Default".into());
    }
    for pick in ["Default", "Light", "Manual", "AkariOS"] {
        let expected = service_pick_rows(tweak, pick);
        if !expected.is_empty()
            && expected.iter().all(|(name, value)| {
                present
                    .iter()
                    .find(|(n, _)| n == name)
                    .map(|(_, start)| *start == Some(*value))
                    .unwrap_or(false)
            })
        {
            return Some(pick.into());
        }
    }
    None
}

fn service_choice_apply(tweak: &NativeTweak, pick: &str) -> Result<(), String> {
    let rows = service_pick_rows(tweak, pick);
    let mut failures = 0usize;
    for (name, value) in rows {
        let current = service_start(&name);
        if current.is_none() || current == Some(value) {
            continue;
        }
        if set_service_start(&name, value).is_err() {
            failures += 1;
        }
    }
    if failures > 0 {
        Err(format!("{failures} services were kept by Windows"))
    } else {
        Ok(())
    }
}

fn kind_is_toggle(kind: &str) -> bool {
    matches!(kind, "Toggle" | "ServiceSwitch" | "ServiceAll" | "PowerHibernate")
}

const CREATE_NO_WINDOW: u32 = 0x08000000;

pub(crate) fn run_capture(program: &str, args: &[&str]) -> Result<String, String> {
    let output = Command::new(program)
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("{program}: {e}"))?;
    if !output.status.success() {
        return Err(format!(
            "{program} failed: {}",
            String::from_utf8_lossy(&output.stderr).trim()
        ));
    }
    Ok(String::from_utf8_lossy(&output.stdout).into_owned())
}

fn parse_hex_at_end(line: &str) -> Option<i32> {
    let line = line.trim_end();
    let pos = line.rfind("0x")?;
    let tail = &line[pos + 2..];
    if tail.len() == 8 && tail.chars().all(|c| c.is_ascii_hexdigit()) {
        i32::from_str_radix(tail, 16).ok()
    } else {
        None
    }
}

fn extract_guid(line: &str) -> Option<String> {
    let bytes = line.as_bytes();
    if bytes.len() < 36 {
        return None;
    }
    for start in 0..=bytes.len() - 36 {
        let candidate = &line[start..start + 36];
        let parts: Vec<&str> = candidate.split('-').collect();
        if parts.len() == 5
            && parts.iter().map(|p| p.len()).eq([8, 4, 4, 4, 12])
            && candidate.chars().all(|c| c.is_ascii_hexdigit() || c == '-')
        {
            return Some(candidate.to_ascii_lowercase());
        }
    }
    None
}

fn power_current_map() -> &'static HashMap<(String, String), (i32, i32)> {
    static MAP: std::sync::OnceLock<HashMap<(String, String), (i32, i32)>> = std::sync::OnceLock::new();
    MAP.get_or_init(|| {
        let mut map = HashMap::new();
        let Ok(output) = run_capture("powercfg", &["/q", "scheme_current"]) else {
            return map;
        };
        let mut subgroup = String::new();
        let mut setting = String::new();
        let mut pending: Vec<i32> = Vec::new();
        let flush = |map: &mut HashMap<(String, String), (i32, i32)>,
                     subgroup: &str,
                     setting: &str,
                     pending: &mut Vec<i32>| {
            if !subgroup.is_empty() && !setting.is_empty() && pending.len() >= 2 {
                let ac = pending[pending.len() - 2];
                let dc = pending[pending.len() - 1];
                map.insert((subgroup.to_string(), setting.to_string()), (ac, dc));
            }
            pending.clear();
        };
        for line in output.lines() {
            let indent = line.len() - line.trim_start().len();
            if let Some(guid) = extract_guid(line) {
                if indent <= 2 {
                    flush(&mut map, &subgroup, &setting, &mut pending);
                    subgroup = guid;
                    setting.clear();
                    continue;
                }
                if indent <= 4 && !line.contains("0x") {
                    flush(&mut map, &subgroup, &setting, &mut pending);
                    setting = guid;
                    continue;
                }
            }
            if let Some(value) = parse_hex_at_end(line) {
                pending.push(value);
            }
        }
        flush(&mut map, &subgroup, &setting, &mut pending);
        map
    })
}

pub(crate) fn power_indexes(sub: &str, set: &str) -> Result<(i32, i32), String> {
    if let Some(value) = power_current_map().get(&(sub.to_string(), set.to_string())) {
        return Ok(*value);
    }
    let output = run_capture("powercfg", &["/qh", "scheme_current", sub, set])?;
    let values: Vec<i32> = output.lines().filter_map(parse_hex_at_end).collect();
    if values.len() < 2 {
        return Err(format!("powercfg does not know the power setting {set}"));
    }
    Ok((values[values.len() - 2], values[values.len() - 1]))
}

pub(crate) fn power_defaults(sub: &str, set: &str) -> Result<(i32, i32), String> {
    let power_key = RegKey::predef(HKEY_LOCAL_MACHINE)
        .open_subkey("SYSTEM\\CurrentControlSet\\Control\\Power")
        .map_err(|e| e.to_string())?;
    let plan = power_key
        .open_subkey("User\\PowerSchemes")
        .ok()
        .and_then(|k| k.get_value::<String, _>("ActivePowerScheme").ok())
        .filter(|p| !p.trim().is_empty())
        .unwrap_or_else(|| "381b4222-f694-41f0-9685-ff5bb260df2e".into());
    let candidates = [
        format!("User\\Default\\PowerSchemes\\{plan}\\{sub}\\{set}"),
        format!("PowerSettings\\{sub}\\{set}\\DefaultPowerSchemeValues\\{plan}"),
        format!("PowerSettings\\{sub}\\{set}\\DefaultPowerSchemeValues\\381b4222-f694-41f0-9685-ff5bb260df2e"),
    ];
    for path in candidates {
        if let Ok(key) = power_key.open_subkey(&path) {
            if let (Ok(ac), Ok(dc)) = (
                key.get_value::<u32, _>("ACSettingIndex"),
                key.get_value::<u32, _>("DCSettingIndex"),
            ) {
                return Ok((ac as i32, dc as i32));
            }
        }
    }
    Err(format!("Windows keeps no default for the power setting {set}"))
}

fn power_allowed(tweak: &NativeTweak, value: &str) -> bool {
    tweak.choices.iter().any(|c| value_string(&c.value) == value)
}

fn power_choice_value(tweak: &NativeTweak) -> Option<String> {
    let sub = tweak.subgroup.as_deref()?;
    let set = tweak.setting.as_deref()?;
    let (ac, dc) = power_indexes(sub, set).ok()?;
    if ac == dc {
        let value = ac.to_string();
        if power_allowed(tweak, &value) {
            return Some(value);
        }
    }
    if let Ok((dac, ddc)) = power_defaults(sub, set) {
        if dac == ac && ddc == dc && power_allowed(tweak, "Default") {
            return Some("Default".into());
        }
    }
    None
}

fn power_is_default(tweak: &NativeTweak) -> Option<bool> {
    let sub = tweak.subgroup.as_deref()?;
    let set = tweak.setting.as_deref()?;
    let (ac, dc) = power_indexes(sub, set).ok()?;
    let (dac, ddc) = power_defaults(sub, set).ok()?;
    Some(ac == dac && dc == ddc)
}

pub(crate) fn set_power(sub: &str, set: &str, ac: i32, dc: i32) -> Result<(), String> {
    let ac_s = ac.to_string();
    let dc_s = dc.to_string();
    run_capture("powercfg", &["/setacvalueindex", "scheme_current", sub, set, &ac_s])?;
    run_capture("powercfg", &["/setdcvalueindex", "scheme_current", sub, set, &dc_s])?;
    run_capture("powercfg", &["/setactive", "scheme_current"])?;
    Ok(())
}

fn run_toggle_after(id: &str, apply: bool) {
    match id {
        "performance-defrag-schedule-off" => {
            let _ = crate::tasks::set_named_tasks_enabled("ScheduledDefrag", !apply);
        }
        "system-time-server" => {
            let _ = run_capture("w32tm", &["/config", "/update"]);
            let _ = Command::new("w32tm")
                .args(["/resync", "/nowait"])
                .creation_flags(CREATE_NO_WINDOW)
                .status();
        }
        "privacy-app-permissions" => {
            let _ = Command::new("sc")
                .args(["stop", "camsvc"])
                .creation_flags(CREATE_NO_WINDOW)
                .status();
            if let Some(program_data) = std::env::var_os("ProgramData") {
                let dir = std::path::PathBuf::from(program_data)
                    .join("Microsoft\\Windows\\CapabilityAccessManager");
                if let Ok(entries) = std::fs::read_dir(&dir) {
                    for entry in entries.flatten() {
                        let name = entry.file_name().to_string_lossy().to_ascii_lowercase();
                        if name.starts_with("capabilityconsentstorage.db") {
                            let _ = std::fs::remove_file(entry.path());
                        }
                    }
                }
            }
        }
        _ => {}
    }
}

fn visual_wanted(mode: &str, effects: &[VisualEffect]) -> Option<Vec<bool>> {
    match mode {
        "Default" => Some(effects.iter().map(|e| e.off == "Apply").collect()),
        "Appearance" => Some(vec![true; effects.len()]),
        "Performance" => Some(vec![false; effects.len()]),
        "AkariOS" => Some(effects.iter().map(|e| !e.akari_off).collect()),
        _ => None,
    }
}

impl NativeRegistry {
    pub fn load() -> Self {
        let file: RegistryFile = serde_json::from_str(include_str!("../data/registry_tweaks.json"))
            .expect("registry_tweaks.json is not valid");
        Self {
            tweaks: file.tweaks,
            build: current_build(),
        }
    }

    pub fn has(&self, id: &str) -> bool {
        self.tweaks.contains_key(id) || crate::native_choice::is_toggle(id) || crate::native_choice::is_choice(id)
    }

    pub fn tweak(&self, id: &str) -> Option<&NativeTweak> {
        self.tweaks.get(id)
    }

    pub fn state(&self, id: &str) -> Option<State> {
        if crate::native_choice::is_toggle(id) {
            return crate::native_choice::toggle_state(id);
        }
        let tweak = self.tweaks.get(id)?;
        if tweak.kind == "VisualEffectsChoice" {
            return Some(match self.visual_effect_mode(tweak).as_deref() {
                Some("AkariOS") => State::Optimized,
                Some("Default") => State::Default,
                _ => State::Custom,
            });
        }
        if tweak.kind == "ServiceChoice" {
            return Some(match service_choice_value(tweak) {
                Some(v) if v == "AkariOS" => State::Optimized,
                Some(v) if v == "Default" => State::Default,
                _ => State::Custom,
            });
        }
        if tweak.kind == "PowerHibernate" {
            let state = match hibernate_enabled() {
                Some(0) => State::Optimized,
                Some(1) | None => State::Default,
                Some(_) => State::Custom,
            };
            return Some(state);
        }
        if tweak.kind == "ServiceSwitch" || tweak.kind == "ServiceAll" {
            let present: Vec<(u32, u32)> = tweak
                .services
                .iter()
                .filter_map(|svc| {
                    let start = service_start(&svc.name)?;
                    Some((start, 4))
                })
                .collect();
            if tweak.kind == "ServiceSwitch" {
                let disabled = present.iter().filter(|(start, _)| *start == 4).count();
                let state = if present.is_empty() || disabled == 0 {
                    State::Default
                } else if disabled == present.len() {
                    State::Optimized
                } else {
                    State::Custom
                };
                return Some(state);
            }
            let mut default_ok = true;
            let mut off_ok = !present.is_empty();
            for svc in &tweak.services {
                let Some(start) = service_start(&svc.name) else {
                    continue;
                };
                if start != svc.default {
                    default_ok = false;
                }
                if start != svc.off.unwrap_or(svc.default) {
                    off_ok = false;
                }
            }
            return Some(if off_ok {
                State::Optimized
            } else if default_ok {
                State::Default
            } else {
                State::Custom
            });
        }
        if tweak.kind == "PowerChoice" {
            return Some(match power_choice_value(tweak) {
                Some(v) if tweak.recommended.as_ref().map(value_string).as_deref() == Some(v.as_str()) => State::Optimized,
                Some(_) => State::Custom,
                None => State::Custom,
            });
        }
        let optimized = tweak.rows.iter().all(|row| row_matches(row, true, self.build));
        let default = tweak.rows.iter().all(|row| row_matches(row, false, self.build));
        Some(if optimized {
            State::Optimized
        } else if default {
            State::Default
        } else {
            State::Custom
        })
    }

    pub fn optimized_map(&self) -> HashMap<String, bool> {
        let mut map = HashMap::new();
        for (id, tweak) in &self.tweaks {
            if kind_is_toggle(&tweak.kind) && self.state(id) == Some(State::Optimized) {
                map.insert(id.clone(), true);
            }
        }
        if crate::native_choice::is_toggle("region-clock-24h")
            && crate::native_choice::toggle_state("region-clock-24h") == Some(State::Optimized)
        {
            map.insert("region-clock-24h".into(), true);
        }
        for id in crate::native_more::EXTRA_TOGGLE_IDS {
            if crate::native_more::toggle_state(id) == Some(State::Optimized) {
                map.insert((*id).to_string(), true);
            }
        }
        for id in crate::native_customize::EXTRA_TOGGLE_IDS {
            if crate::native_customize::toggle_state(id) == Some(State::Optimized) {
                map.insert((*id).to_string(), true);
            }
        }
        for id in crate::native_graphics::EXTRA_TOGGLE_IDS {
            if crate::native_graphics::toggle_state(id) == Some(State::Optimized) {
                map.insert((*id).to_string(), true);
            }
        }
        for id in crate::native_advanced::EXTRA_TOGGLE_IDS {
            if crate::native_advanced::toggle_state(id) == Some(State::Optimized) {
                map.insert((*id).to_string(), true);
            }
        }
        map
    }

    pub fn apply(&self, id: &str) -> Result<(), String> {
        if crate::native_choice::is_toggle(id) {
            return crate::native_choice::toggle_apply(id, true);
        }
        if crate::native_choice::is_choice(id) {
            let raw = crate::data::recommended_raw(id)
                .unwrap_or_else(|| crate::native_choice::default_value(id).to_string());
            return crate::native_choice::apply_choice(id, &raw);
        }
        let tweak = self
            .tweaks
            .get(id)
            .ok_or_else(|| format!("unknown native Tweak '{id}'"))?;
        if tweak.kind == "VisualEffectsChoice" {
            return self.visual_apply(tweak, "AkariOS");
        }
        if tweak.kind == "ServiceChoice" {
            return service_choice_apply(tweak, "AkariOS");
        }
        if tweak.kind == "PowerHibernate" {
            let _ = run_capture("powercfg", &["/hibernate", "off"]);
            let key = RegKey::predef(HKEY_LOCAL_MACHINE)
                .open_subkey_with_flags("SYSTEM\\CurrentControlSet\\Control\\Power", KEY_SET_VALUE)
                .map_err(|e| e.to_string())?;
            key.set_value("HibernateEnabled", &0u32).map_err(|e| e.to_string())?;
            key.set_value("HibernateEnabledDefault", &0u32).map_err(|e| e.to_string())?;
            return Ok(());
        }
        if tweak.kind == "ServiceSwitch" || tweak.kind == "ServiceAll" {
            for svc in &tweak.services {
                if service_start(&svc.name).is_none() {
                    continue;
                }
                let start = if tweak.kind == "ServiceSwitch" { 4 } else { svc.off.unwrap_or(svc.default) };
                set_service_start(&svc.name, start)?;
            }
            if tweak.kind == "ServiceSwitch" {
                for svc in &tweak.services {
                    if service_start(&svc.name).is_some() {
                        service_control(&svc.name, "stop");
                    }
                }
            }
            return Ok(());
        }
        if twkind_is_choice(&tweak.kind) {
            let recommended = tweak.recommended.clone().or_else(|| {
                tweak.choices.first().map(|c| c.value.clone())
            });
            let value = recommended.ok_or_else(|| "Choice has no value".to_string())?;
            return self.apply_choice(id, &value_string(&value));
        }
        for row in &tweak.rows {
            write_row(row, true, self.build, None)?;
        }
        run_toggle_after(id, true);
        Ok(())
    }

    pub fn revert(&self, id: &str) -> Result<(), String> {
        if crate::native_choice::is_toggle(id) {
            return crate::native_choice::toggle_apply(id, false);
        }
        if crate::native_choice::is_choice(id) {
            return crate::native_choice::revert_choice(id);
        }
        let tweak = self
            .tweaks
            .get(id)
            .ok_or_else(|| format!("unknown native Tweak '{id}'"))?;
        if tweak.kind == "VisualEffectsChoice" {
            return self.visual_apply(tweak, "Default");
        }
        if tweak.kind == "ServiceChoice" {
            return service_choice_apply(tweak, "Default");
        }
        if tweak.kind == "PowerHibernate" {
            let _ = run_capture("powercfg", &["/hibernate", "on"]);
            let key = RegKey::predef(HKEY_LOCAL_MACHINE)
                .open_subkey_with_flags("SYSTEM\\CurrentControlSet\\Control\\Power", KEY_SET_VALUE)
                .map_err(|e| e.to_string())?;
            let _ = key.delete_value("HibernateEnabled");
            key.set_value("HibernateEnabledDefault", &1u32).map_err(|e| e.to_string())?;
            return Ok(());
        }
        if tweak.kind == "ServiceSwitch" || tweak.kind == "ServiceAll" {
            for svc in &tweak.services {
                if service_start(&svc.name).is_none() {
                    continue;
                }
                set_service_start(&svc.name, svc.default)?;
            }
            if tweak.kind == "ServiceSwitch" {
                for name in &tweak.start {
                    if service_start(name).is_some() {
                        service_control(name, "start");
                    }
                }
            }
            return Ok(());
        }
        if tweak.kind == "PowerChoice" {
            return self.apply_choice(id, "Default");
        }
        if tweak.kind == "Choice" {
            if let Some(def) = &tweak.default {
                if !def.is_null() {
                    for row in &tweak.rows {
                        write_row(row, true, self.build, Some(def))?;
                    }
                    return Ok(());
                }
            }
        }
        for row in &tweak.rows {
            write_row(row, false, self.build, None)?;
        }
        run_toggle_after(id, false);
        Ok(())
    }

    pub fn apply_choice(&self, id: &str, raw: &str) -> Result<(), String> {
        if crate::native_choice::is_choice(id) {
            return crate::native_choice::apply_choice(id, raw);
        }
        let tweak = self
            .tweaks
            .get(id)
            .ok_or_else(|| format!("unknown native Tweak '{id}'"))?;
        if !twkind_is_choice(&tweak.kind) {
            return Err(format!("'{id}' is not a Choice"));
        }
        let choice = tweak
            .choices
            .iter()
            .find(|c| value_string(&c.value) == raw)
            .ok_or_else(|| format!("unknown value '{raw}' for '{id}'"))?;
        if tweak.kind == "VisualEffectsChoice" {
            return self.visual_apply(tweak, raw);
        }
        if tweak.kind == "ServiceChoice" {
            return service_choice_apply(tweak, raw);
        }
        if tweak.kind == "PowerChoice" {
            let sub = tweak.subgroup.as_deref().ok_or_else(|| "PowerChoice has no subgroup".to_string())?;
            let set = tweak.setting.as_deref().ok_or_else(|| "PowerChoice has no setting".to_string())?;
            if raw == "Default" {
                let (ac, dc) = power_defaults(sub, set)?;
                set_power(sub, set, ac, dc)
            } else {
                let value: i32 = raw.parse().map_err(|_| format!("invalid power value '{raw}'"))?;
                set_power(sub, set, value, value)
            }
        } else {
            for row in &tweak.rows {
                write_row(row, true, self.build, Some(&choice.value))?;
            }
            Ok(())
        }
    }

    /// The Choice value that matches the registry now (`None` = Windows default / not a listed value).
    pub fn choice_value(&self, id: &str) -> Option<String> {
        if crate::native_choice::is_choice(id) {
            return crate::native_choice::choice_value(id);
        }
        let tweak = self.tweaks.get(id)?;
        if tweak.kind == "VisualEffectsChoice" {
            return self.visual_effect_mode(tweak);
        }
        if tweak.kind == "ServiceChoice" {
            return service_choice_value(tweak);
        }
        if tweak.kind == "PowerChoice" {
            return power_choice_value(tweak);
        }
        if tweak.kind != "Choice" {
            return None;
        }
        for choice in &tweak.choices {
            if row_all_choice(tweak, &choice.value, self.build) {
                return Some(value_string(&choice.value));
            }
        }
        None
    }

    pub fn choice_default_value(&self, id: &str) -> Option<String> {
        let tweak = self.tweaks.get(id)?;
        if tweak.kind != "Choice" {
            return None;
        }
        tweak.default.as_ref().map(value_string)
    }

    pub fn choice_is_default(&self, id: &str) -> Option<bool> {
        if crate::native_choice::is_choice(id) {
            return Some(crate::native_choice::choice_value(id).as_deref() == Some(crate::native_choice::default_value(id)));
        }
        let tweak = self.tweaks.get(id)?;
        if tweak.kind == "VisualEffectsChoice" {
            return Some(self.visual_effect_mode(tweak).as_deref() == Some("Default"));
        }
        if tweak.kind == "ServiceChoice" {
            return Some(service_choice_value(tweak).as_deref() == Some("Default"));
        }
        if tweak.kind == "PowerChoice" {
            return power_is_default(tweak);
        }
        if tweak.kind != "Choice" {
            return None;
        }
        if let Some(def) = &tweak.default {
            if !def.is_null() {
                return Some(row_all_choice(tweak, def, self.build));
            }
        }
        Some(tweak.rows.iter().all(|row| row_matches(row, false, self.build)))
    }

    fn visual_effect_mode(&self, tweak: &NativeTweak) -> Option<String> {
        if tweak.effects.is_empty() {
            return None;
        }
        let mut on = Vec::new();
        for effect in &tweak.effects {
            let optimized = row_matches(&effect.row, true, self.build);
            let on_now = if effect.off == "Apply" { !optimized } else { optimized };
            on.push(on_now);
        }
        for mode in ["Default", "AkariOS", "Appearance", "Performance"] {
            if visual_wanted(mode, &tweak.effects).as_deref() == Some(on.as_slice()) {
                return Some(mode.into());
            }
        }
        None
    }

    fn visual_apply(&self, tweak: &NativeTweak, mode: &str) -> Result<(), String> {
        let wanted = visual_wanted(mode, &tweak.effects).ok_or_else(|| format!("unknown value '{mode}'"))?;
        for (i, effect) in tweak.effects.iter().enumerate() {
            let want = wanted[i];
            let off_is_apply = effect.off == "Apply";
            let revert = mode == "Default" || want == off_is_apply;
            write_row(&effect.row, !revert, self.build, None)?;
        }
        let fx_key = RegKey::predef(HKEY_CURRENT_USER);
        let fx_path = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\VisualEffects";
        match mode {
            "Default" => {
                if let Ok(key) = fx_key.open_subkey_with_flags(fx_path, KEY_SET_VALUE) {
                    let _ = key.delete_value("VisualFXSetting");
                }
            }
            "Appearance" => {
                let (key, _) = fx_key.create_subkey(fx_path).map_err(|e| e.to_string())?;
                key.set_value("VisualFXSetting", &1u32).map_err(|e| e.to_string())?;
            }
            "Performance" => {
                let (key, _) = fx_key.create_subkey(fx_path).map_err(|e| e.to_string())?;
                key.set_value("VisualFXSetting", &2u32).map_err(|e| e.to_string())?;
            }
            "AkariOS" => {
                let (key, _) = fx_key.create_subkey(fx_path).map_err(|e| e.to_string())?;
                key.set_value("VisualFXSetting", &3u32).map_err(|e| e.to_string())?;
            }
            _ => {}
        }
        Ok(())
    }

    pub fn current_choice_label(&self, t: &crate::data::TweakData) -> String {
        let label_for = |raw: &str| {
            t.ch
                .iter()
                .find(|l| t.value_map.get(*l).map(String::as_str) == Some(raw))
                .cloned()
        };
        if let Some(raw) = self.choice_value(&t.id) {
            if let Some(label) = label_for(&raw) {
                return label;
            }
        }
        if self.choice_is_default(&t.id) == Some(true) {
            if let Some(label) = label_for(&t.default_value) {
                return label;
            }
            if let Some(def) = self.tweaks.get(&t.id).and_then(|x| x.default.as_ref()) {
                if let Some(label) = label_for(&value_string(def)) {
                    return label;
                }
            }
        }
        if self.has_choice(&t.id) {
            "Custom".into()
        } else {
            "Windows default".into()
        }
    }

    pub fn choice_recommended(&self, id: &str) -> Option<String> {
        let tweak = self.tweaks.get(id)?;
        tweak.recommended.as_ref().map(value_string)
    }

    pub fn tweak_for_choice(&self, id: &str) -> Option<Vec<String>> {
        let tweak = self.tweaks.get(id)?;
        if tweak.kind != "Choice" {
            return None;
        }
        Some(tweak.choices.iter().map(|c| value_string(&c.value)).collect())
    }

    pub fn has_choice(&self, id: &str) -> bool {
        crate::native_choice::is_choice(id)
            || self.tweaks.get(id).map(|t| twkind_is_choice(&t.kind)).unwrap_or(false)
    }

    pub fn exists(&self, id: &str) -> bool {
        self.tweaks.contains_key(id)
    }

    pub fn requires(&self, id: &str) -> Vec<String> {
        self.tweaks.get(id).map(|t| t.requires.clone()).unwrap_or_default()
    }

    pub fn rebuild_map(&self) -> HashMap<String, bool> {
        self.optimized_map()
    }
}

fn twkind_is_choice(kind: &str) -> bool {
    kind == "Choice" || kind == "PowerChoice" || kind == "ServiceChoice" || kind == "VisualEffectsChoice"
}

fn row_all_choice(tweak: &NativeTweak, value: &Value, build: u32) -> bool {
    tweak
        .rows
        .iter()
        .all(|row| row_matches_value(row, value, build))
}

fn row_matches_value(row: &RegRow, value: &Value, build: u32) -> bool {
    // Build a temporary row whose apply value is the given Choice value.
    let mut copy = row.clone();
    copy.value = Some(value.clone());
    row_matches(&copy, true, build)
}


#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn entry_values_round_trip() {
        assert_eq!(get_entry_value("A=1;B=2;", "B").as_deref(), Some("2"));
        assert_eq!(set_entry_value("A=1;B=2;", "B", Some("3")).as_deref(), Some("A=1;B=3;"));
        assert_eq!(set_entry_value("A=1;", "B", Some("2")).as_deref(), Some("A=1;B=2;"));
        assert_eq!(set_entry_value("A=1;B=2;", "A", None).as_deref(), Some("B=2;"));
        assert_eq!(set_entry_value("A=1;", "A", None), None);
    }

    #[test]
    fn masks_merge_bits() {
        let merged = merge_mask_bytes(&[0x9e, 0x3e, 0x07, 0x80, 0x12], &[0, 0, 0, 0, 0], &[0, 0, 0, 0, 2]);
        assert_eq!(merged, vec![0x9e, 0x3e, 0x07, 0x80, 0x10]);
        assert_eq!(masked_bytes(&merged, &[0, 0, 0, 0, 2]), vec![0, 0, 0, 0, 0]);
    }

    #[test]
    fn bundled_registry_data_is_consistent() {
        let registry = NativeRegistry::load();
        assert!(registry.tweaks.len() > 250);
        for (id, tweak) in &registry.tweaks {
            if tweak.kind == "PowerChoice" {
                assert!(tweak.subgroup.is_some() && tweak.setting.is_some(), "{id} lacks its power setting ids");
            } else if matches!(tweak.kind.as_str(), "ServiceSwitch" | "ServiceAll" | "PowerHibernate" | "ServiceChoice" | "VisualEffectsChoice") {
                assert!(
                    matches!(tweak.kind.as_str(), "PowerHibernate" | "VisualEffectsChoice") || !tweak.services.is_empty(),
                    "{id} has no services"
                );
            } else {
                assert!(!tweak.rows.is_empty(), "{id} has no rows");
            }
            if twkind_is_choice(&tweak.kind) {
                assert!(!tweak.choices.is_empty(), "{id} has no choices");
            } else if tweak.kind != "Toggle"
                && !matches!(tweak.kind.as_str(), "ServiceSwitch" | "ServiceAll" | "PowerHibernate" | "ServiceChoice" | "VisualEffectsChoice")
            {
                panic!("{id} has an unexpected kind {}", tweak.kind);
            }
        }
    }

    #[test]
    fn reads_all_optimize_states() {
        let registry = NativeRegistry::load();
        let start = std::time::Instant::now();
        let map = registry.optimized_map();
        println!("states: {} optimized in {:?}", map.len(), start.elapsed());
        for id in [
            "update-mode",
            "performance-visual-effects",
            "network-dns",
            "advanced-services-off",
            "update-delivery-optimization",
            "update-notification-level",
            "gaming-auto-color-management",
            "network-ipv4-only",
            "disable-memory-compression",
            "power-ultimate-plan",
            "privacy-app-permissions",
        ] {
            println!("{id}: {:?}", registry.choice_value(id));
        }
    }

    #[test]
    fn bundled_choices_are_valid() {
        let registry = NativeRegistry::load();
        for (id, tweak) in &registry.tweaks {
            if tweak.kind != "Choice" && tweak.kind != "PowerChoice" {
                continue;
            }
            if let Some(rec) = &tweak.recommended {
                let raw = value_string(rec);
                assert!(
                    tweak.choices.iter().any(|c| value_string(&c.value) == raw),
                    "{id}: recommended value {raw} is not one of its choices"
                );
            }
        }
    }
}

pub fn edition_is_home() -> bool {
    crate::reg_util::read_string(false, r"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID")
        .map(|e| e.starts_with("Core"))
        .unwrap_or(false)
}

impl NativeRegistry {
    pub fn row_keys(&self, id: &str) -> Vec<String> {
        let Some(t) = self.tweaks.get(id) else { return Vec::new() };
        let mut out = Vec::new();
        let push_row = |r: &RegRow, out: &mut Vec<String>| {
            let name = r.name.clone().unwrap_or_default();
            out.push(format!("{}|{}", r.path, name));
        };
        for r in &t.rows {
            push_row(r, &mut out);
        }
        for e in &t.effects {
            push_row(&e.row, &mut out);
        }
        out
    }
}
