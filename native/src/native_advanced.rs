// Native implementations of the remaining Advanced Toggles and Actions.

use serde::Deserialize;
use serde_json::Value as Json;
use std::collections::HashMap;
use std::path::PathBuf;
use std::sync::OnceLock;
use winreg::enums::*;
use winreg::RegValue;

use crate::registry::State;
use crate::reg_util as ru;

#[derive(Deserialize)]
struct FeatureItem {
    name: String,
    default: String,
}

#[derive(Deserialize)]
struct FeatureGroup {
    #[serde(default)]
    payload: bool,
    features: Vec<FeatureItem>,
}

#[derive(Deserialize, Clone)]
struct DefRow {
    path: String,
    name: String,
    #[serde(rename = "type")]
    kind: String,
    value: Option<Json>,
    default: Option<Json>,
}

#[derive(Deserialize)]
struct DefenderRows {
    registry: Vec<DefRow>,
}

#[derive(Deserialize)]
struct ExtraFile {
    features: HashMap<String, FeatureGroup>,
    defender_settings: DefenderRows,
    defender_off: DefenderRows,
}

fn extra() -> &'static ExtraFile {
    static DATA: OnceLock<ExtraFile> = OnceLock::new();
    DATA.get_or_init(|| serde_json::from_str(include_str!("../data/extra.json")).expect("extra.json valid"))
}

fn split_hive(path: &str) -> Option<(bool, String)> {
    if let Some(rest) = path.strip_prefix("HKLM:\\") {
        Some((false, rest.to_string()))
    } else if let Some(rest) = path.strip_prefix("HKCU:\\") {
        Some((true, rest.to_string()))
    } else {
        None
    }
}

fn reg_name(name: &str) -> &str {
    if name == "(default)" {
        ""
    } else {
        name
    }
}

fn expand_env(text: &str) -> String {
    let mut out = String::new();
    let mut rest = text;
    while let Some(i) = rest.find('%') {
        out.push_str(&rest[..i]);
        let after = &rest[i + 1..];
        if let Some(j) = after.find('%') {
            let var = &after[..j];
            out.push_str(&std::env::var(var).unwrap_or_else(|_| format!("%{var}%")));
            rest = &after[j + 1..];
        } else {
            out.push('%');
            rest = after;
        }
    }
    out.push_str(rest);
    out
}

fn json_bytes(v: &Json) -> Option<Vec<u8>> {
    let arr = v.get("bytes")?.as_array()?;
    arr.iter().map(|x| x.as_u64().map(|n| n as u8)).collect()
}

fn json_string(v: &Json) -> String {
    match v {
        Json::String(s) => s.clone(),
        Json::Null => String::new(),
        other => other.to_string(),
    }
}

fn row_matches_def(row: &DefRow, raw: Option<&Json>) -> bool {
    let Some((hkcu, path)) = split_hive(&row.path) else { return false };
    let name = reg_name(&row.name);
    let hive = ru::root(hkcu);
    let key = hive.open_subkey(&path).ok();
    match raw {
        None | Some(Json::Null) => key
            .as_ref()
            .map(|k| k.get_raw_value(name).is_err())
            .unwrap_or(true),
        Some(v) => {
            let Some(key) = key else { return false };
            match row.kind.as_str() {
                "DWord" => key
                    .get_value::<u32, _>(name)
                    .ok()
                    .map(|x| x == v.as_i64().unwrap_or(-1) as u32)
                    .unwrap_or(false),
                "Binary" => {
                    let Some(expected) = json_bytes(v) else { return false };
                    key.get_raw_value(name)
                        .map(|r| r.bytes.as_ref() == expected.as_slice())
                        .unwrap_or(false)
                }
                "ExpandString" => key
                    .get_value::<String, _>(name)
                    .ok()
                    .map(|x| expand_env(&x) == expand_env(&json_string(v)))
                    .unwrap_or(false),
                _ => key
                    .get_value::<String, _>(name)
                    .ok()
                    .map(|x| x == json_string(v))
                    .unwrap_or(false),
            }
        }
    }
}

fn def_rows_state(rows: &[DefRow], skip_epoch: bool) -> State {
    let filtered: Vec<&DefRow> = rows
        .iter()
        .filter(|r| {
            if skip_epoch && r.path.contains(r"\Services\SharedAccess\Epoch") {
                return false;
            }
            if r.path.contains(r"\Services\") {
                if let Some((hkcu, p)) = split_hive(&r.path) {
                    return ru::key_exists(hkcu, &p);
                }
            }
            true
        })
        .collect();
    if filtered.is_empty() {
        return State::Default;
    }
    let opt = filtered.iter().all(|r| row_matches_def(r, r.value.as_ref()));
    let def = filtered.iter().all(|r| row_matches_def(r, r.default.as_ref()));
    if opt {
        State::Optimized
    } else if def {
        State::Default
    } else {
        State::Custom
    }
}

fn write_def_row(row: &DefRow, raw: Option<&Json>) -> Result<(), String> {
    let Some((hkcu, path)) = split_hive(&row.path) else {
        return Err(format!("unsupported path {}", row.path));
    };
    let name = reg_name(&row.name);
    if raw.is_none() || matches!(raw, Some(Json::Null)) {
        return ru::delete_value(hkcu, &path, name);
    }
    let v = raw.unwrap();
    match row.kind.as_str() {
        "DWord" => ru::write_dword(hkcu, &path, name, v.as_i64().unwrap_or(0) as u32),
        "Binary" => ru::write_binary(hkcu, &path, name, json_bytes(v).unwrap_or_default()),
        "ExpandString" => {
            let (key, _) = ru::root(hkcu).create_subkey(&path).map_err(|e| e.to_string())?;
            let text = json_string(v);
            let bytes: Vec<u8> = text
                .encode_utf16()
                .chain(std::iter::once(0))
                .flat_map(|u| u.to_le_bytes())
                .collect();
            key.set_raw_value(name, &RegValue { bytes: bytes.into(), vtype: REG_EXPAND_SZ })
                .map_err(|e| e.to_string())
        }
        _ => ru::write_string(hkcu, &path, name, &json_string(v)),
    }
}

fn write_def_rows(rows: &[DefRow], apply: bool) -> Result<(), String> {
    let hklm_rows: Vec<&DefRow> = rows
        .iter()
        .filter(|r| split_hive(&r.path).map(|(h, _)| !h).unwrap_or(false))
        .collect();
    if !hklm_rows.is_empty() {
        let ops: Vec<crate::trusted::TrustedOp> = hklm_rows
            .iter()
            .map(|r| crate::trusted::TrustedOp {
                path: r.path.clone(),
                name: r.name.clone(),
                kind: r.kind.clone(),
                value: if apply { r.value.clone() } else { r.default.clone() },
            })
            .collect();
        match crate::trusted::apply_ops_trusted(ops) {
            Ok(()) => {}
            Err(e) => {
                crate::reg_util::log_line(&format!("TrustedInstaller helper failed: {e}; trying fallback"));
                let trusted_result = crate::trusted::with_trusted(|| {
                    for r in &hklm_rows {
                        let raw = if apply { r.value.as_ref() } else { r.default.as_ref() };
                        let _ = write_def_row(r, raw);
                    }
                });
                if trusted_result.is_err() {
                    for r in &hklm_rows {
                        let raw = if apply { r.value.as_ref() } else { r.default.as_ref() };
                        write_def_row(r, raw)?;
                    }
                }
            }
        }
    }
    for r in rows {
        if split_hive(&r.path).map(|(h, _)| h).unwrap_or(false) {
            let raw = if apply { r.value.as_ref() } else { r.default.as_ref() };
            write_def_row(r, raw)?;
        }
    }
    Ok(())
}

// ---- Windows features / capabilities via DISM ----

fn dism_exe() -> String {
    ru::system_root().join("System32").join("dism.exe").to_string_lossy().into_owned()
}

fn feature_states() -> &'static HashMap<String, String> {
    static MAP: OnceLock<HashMap<String, String>> = OnceLock::new();
    MAP.get_or_init(|| {
        let mut map = HashMap::new();
        let out = ru::capture_hidden(&dism_exe(), &["/English", "/Online", "/Get-Features"]).unwrap_or_default();
        let mut current: Option<String> = None;
        for line in out.lines() {
            let t = line.trim();
            if let Some(name) = t.strip_prefix("Feature Name : ") {
                current = Some(name.trim().to_string());
            } else if let Some(state) = t.strip_prefix("State : ") {
                if let Some(name) = current.take() {
                    map.insert(name, state.trim().to_string());
                }
            }
        }
        map
    })
}

fn dism_feature_enable(name: &str, source: Option<&str>) -> Result<(), String> {
    let mut args: Vec<String> = vec![
        "/English".into(),
        "/Online".into(),
        "/Enable-Feature".into(),
        format!("/FeatureName:{name}"),
        "/All".into(),
        "/NoRestart".into(),
    ];
    if let Some(src) = source {
        args.push(format!("/Source:{src}"));
        args.push("/LimitAccess".into());
    }
    let refs: Vec<&str> = args.iter().map(String::as_str).collect();
    if ru::run_hidden(&dism_exe(), &refs)? {
        Ok(())
    } else {
        Err(format!("DISM could not enable {name}"))
    }
}

fn dism_feature_disable(name: &str) -> Result<(), String> {
    let args = [
        "/English",
        "/Online",
        "/Disable-Feature",
        &format!("/FeatureName:{name}"),
        "/NoRestart",
    ];
    if ru::run_hidden(&dism_exe(), &args)? {
        Ok(())
    } else {
        Err(format!("DISM could not disable {name}"))
    }
}

fn find_windows_source() -> Option<String> {
    for letter in b'A'..=b'Z' {
        let root = format!("{}:\\", letter as char);
        let sxs = PathBuf::from(&root).join("sources").join("sxs");
        if sxs.is_dir() {
            return Some(sxs.to_string_lossy().into_owned());
        }
    }
    None
}

fn enable_names(names: &[String], payload: bool) -> Result<(), String> {
    if names.is_empty() {
        return Ok(());
    }
    let source = if payload { find_windows_source() } else { None };
    if payload && source.is_none() {
        let was_off = crate::registry::service_start("wuauserv") == Some(4);
        if was_off {
            let _ = crate::registry::set_service_start("wuauserv", 3);
        }
        let mut result = Ok(());
        for name in names {
            if let Err(e) = dism_feature_enable(name, None) {
                result = Err(format!("{e}. Connect to the internet, or mount a Windows ISO, and try again"));
                break;
            }
        }
        if was_off {
            let _ = crate::registry::set_service_start("wuauserv", 4);
        }
        result
    } else {
        for name in names {
            dism_feature_enable(name, source.as_deref())?;
        }
        Ok(())
    }
}

fn feature_toggle_state(id: &str) -> State {
    let Some(group) = extra().features.get(id) else {
        return State::Default;
    };
    let states = feature_states();
    let mut present = Vec::new();
    for f in &group.features {
        if let Some(s) = states.get(&f.name) {
            let on = s == "Enabled" || s == "EnablePending";
            let default_on = f.default == "Enabled";
            present.push((on, default_on));
        }
    }
    if present.is_empty() {
        return State::Default;
    }
    if present.iter().all(|(on, _)| *on) {
        State::Optimized
    } else if present.iter().all(|(on, default_on)| on == default_on) {
        State::Default
    } else {
        State::Custom
    }
}

fn feature_toggle_apply(id: &str, apply: bool) -> Result<(), String> {
    let Some(group) = extra().features.get(id) else {
        return Err(format!("unknown feature toggle {id}"));
    };
    let states = feature_states();
    let mut present = Vec::new();
    for f in &group.features {
        if let Some(s) = states.get(&f.name) {
            let on = s == "Enabled" || s == "EnablePending";
            let default_on = f.default == "Enabled";
            present.push((f.name.clone(), on, default_on));
        }
    }
    if present.is_empty() {
        return Err("none of its Windows features is on this Windows".into());
    }
    if apply {
        let names: Vec<String> = present.iter().filter(|(_, on, _)| !*on).map(|(n, _, _)| n.clone()).collect();
        enable_names(&names, group.payload)
    } else {
        for (name, on, default_on) in &present {
            if *on && !*default_on {
                dism_feature_disable(name)?;
            }
        }
        let names: Vec<String> = present.iter().filter(|(_, on, default_on)| !*on && *default_on).map(|(n, _, _)| n.clone()).collect();
        enable_names(&names, false)
    }
}

fn capability_state(name: &str) -> Option<String> {
    let arg = format!("/CapabilityName:{name}");
    let out = ru::capture_hidden(&dism_exe(), &["/English", "/Online", "/Get-CapabilityInfo", &arg]).ok()?;
    for line in out.lines() {
        if let Some(state) = line.trim().strip_prefix("State : ") {
            return Some(state.trim().to_string());
        }
    }
    None
}

fn dism_capability_add(name: &str) -> Result<(), String> {
    let arg = format!("/CapabilityName:{name}");
    if ru::run_hidden(&dism_exe(), &["/English", "/Online", "/Add-Capability", &arg])? {
        Ok(())
    } else {
        Err(format!("DISM could not add {name}"))
    }
}

fn dism_capability_remove(name: &str) -> Result<(), String> {
    let arg = format!("/CapabilityName:{name}");
    if ru::run_hidden(&dism_exe(), &["/English", "/Online", "/Remove-Capability", &arg])? {
        Ok(())
    } else {
        Err(format!("DISM could not remove {name}"))
    }
}

// ---- BCD / scheduled task / reserved storage ----

fn bcd_value(name: &str) -> Option<String> {
    let out = ru::capture_hidden("bcdedit", &["/enum", "{current}"]).ok()?;
    for line in out.lines() {
        let trimmed = line.trim();
        let mut parts = trimmed.split_whitespace();
        if let Some(first) = parts.next() {
            if first.eq_ignore_ascii_case(name) {
                return parts.next().map(String::from);
            }
        }
    }
    None
}

fn f8_state() -> State {
    match bcd_value("bootmenupolicy") {
        Some(v) if v.eq_ignore_ascii_case("Legacy") => State::Optimized,
        _ => State::Default,
    }
}

fn f8_apply(apply: bool) -> Result<(), String> {
    let value = if apply { "legacy" } else { "standard" };
    if ru::run_hidden("bcdedit", &["/set", "{current}", "bootmenupolicy", value])? {
        Ok(())
    } else {
        Err("bcdedit could not change the boot menu".into())
    }
}

fn task_exists(path: &str) -> bool {
    ru::run_hidden("schtasks", &["/Query", "/TN", path]).unwrap_or(false)
}

fn registry_backup_state() -> State {
    let k = r"SYSTEM\CurrentControlSet\Control\Session Manager\Configuration Manager";
    let enabled = ru::read_dword(false, k, "EnablePeriodicBackup");
    let count = ru::read_dword(false, k, "BackupCount");
    let task = task_exists(r"\AkariOS\RegistryBackup");
    if enabled == Some(1) && count == Some(2) && task {
        State::Optimized
    } else if enabled.is_none() && count.is_none() && !task {
        State::Default
    } else {
        State::Custom
    }
}

fn registry_backup_apply(apply: bool) -> Result<(), String> {
    let k = r"SYSTEM\CurrentControlSet\Control\Session Manager\Configuration Manager";
    if apply {
        ru::write_dword(false, k, "EnablePeriodicBackup", 1)?;
        ru::write_dword(false, k, "BackupCount", 2)?;
        let tr = r#"schtasks.exe /run /i /tn "\Microsoft\Windows\Registry\RegIdleBackup""#;
        if !ru::run_hidden(
            "schtasks",
            &[
                "/Create", "/TN", r"\AkariOS\RegistryBackup", "/TR", tr, "/SC", "DAILY", "/ST", "00:30", "/RU", "SYSTEM",
                "/RL", "HIGHEST", "/F",
            ],
        )? {
            return Err("schtasks could not register the registry backup task".into());
        }
    } else {
        ru::delete_value(false, k, "EnablePeriodicBackup")?;
        ru::delete_value(false, k, "BackupCount")?;
        let _ = ru::run_hidden("schtasks", &["/Delete", "/TN", r"\AkariOS\RegistryBackup", "/F"]);
    }
    Ok(())
}

fn reserved_state() -> State {
    let out = ru::capture_hidden(&dism_exe(), &["/English", "/Online", "/Get-ReservedStorageState"]).unwrap_or_default();
    let lower = out.to_ascii_lowercase();
    if lower.contains("reserved storage is disabled") {
        State::Optimized
    } else if lower.contains("reserved storage is enabled") {
        State::Default
    } else {
        State::Custom
    }
}

fn reserved_apply(apply: bool) -> Result<(), String> {
    let state = if apply { "/State:Disabled" } else { "/State:Enabled" };
    if ru::run_hidden(&dism_exe(), &["/English", "/Online", "/Set-ReservedStorageState", state])? {
        Ok(())
    } else {
        Err("DISM could not change reserved storage (let Windows Update finish, restart, then try again)".into())
    }
}

// ---- MMAgent / Start Search Shell / DEP ----

const PREFETCH_PATH: &str = r"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters";

fn mmagent_state() -> State {
    let Ok(m) = crate::wmi::mmagent_values() else {
        return State::Custom;
    };
    let pf = ru::read_dword(false, PREFETCH_PATH, "EnablePrefetcher");
    let get = |k: &str| m.get(k).copied().unwrap_or(0);
    let off = get("ApplicationLaunchPrefetching") == 0
        && get("ApplicationPreLaunch") == 0
        && get("OperationAPI") == 0
        && get("MaxOperationAPIFiles") == 1
        && pf == Some(0);
    let on = get("ApplicationLaunchPrefetching") == 1
        && get("ApplicationPreLaunch") == 1
        && get("OperationAPI") == 1
        && get("MaxOperationAPIFiles") == 512
        && pf == Some(3);
    if off {
        State::Optimized
    } else if on {
        State::Default
    } else {
        State::Custom
    }
}

fn mmagent_apply(apply: bool) -> Result<(), String> {
    if apply {
        ru::write_dword(false, PREFETCH_PATH, "EnablePrefetcher", 0)?;
        let _ = crate::wmi::mmagent_call("Disable", &["ApplicationLaunchPrefetching"], None);
        let _ = crate::wmi::mmagent_call("Disable", &["ApplicationPreLaunch"], None);
        let _ = crate::wmi::mmagent_call("Set", &[], Some(1));
        let _ = crate::wmi::mmagent_call("Disable", &["OperationAPI"], None);
        let _ = crate::wmi::mmagent_call("Disable", &["PageCombining"], None);
    } else {
        ru::write_dword(false, PREFETCH_PATH, "EnablePrefetcher", 3)?;
        let _ = crate::wmi::mmagent_call("Enable", &["ApplicationLaunchPrefetching"], None);
        let _ = crate::wmi::mmagent_call("Enable", &["ApplicationPreLaunch"], None);
        let _ = crate::wmi::mmagent_call("Set", &[], Some(512));
        let _ = crate::wmi::mmagent_call("Enable", &["OperationAPI"], None);
        let _ = crate::wmi::mmagent_call("Enable", &["PageCombining"], None);
    }
    Ok(())
}

const SEARCH_HOSTS: &[&str] = &[
    "Microsoft.Windows.Search_cw5n1h2txyewy",
    "ShellExperienceHost_cw5n1h2txyewy",
    "Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy",
];

fn shell_move_pairs(apply: bool) -> Vec<(PathBuf, PathBuf)> {
    let root = ru::system_root();
    let mut pairs = Vec::new();
    for host in SEARCH_HOSTS {
        let a = root.join("SystemApps").join(host);
        let b = root.join(host);
        if apply {
            pairs.push((a, b));
        } else {
            pairs.push((b, a));
        }
    }
    let sys2 = root.join("System32").join("mobsync.exe");
    let root_m = root.join("mobsync.exe");
    if apply {
        pairs.push((sys2, root_m));
    } else {
        pairs.push((root_m, sys2));
    }
    pairs
}

fn search_shell_state() -> State {
    let root = ru::system_root();
    let moved = SEARCH_HOSTS.iter().filter(|h| root.join(h).exists()).count() + usize::from(root.join("mobsync.exe").exists());
    let in_place = SEARCH_HOSTS
        .iter()
        .filter(|h| root.join("SystemApps").join(h).exists())
        .count()
        + usize::from(root.join("System32").join("mobsync.exe").exists());
    if moved > 0 && in_place == 0 {
        State::Optimized
    } else if in_place > 0 && moved == 0 {
        State::Default
    } else {
        State::Custom
    }
}

fn grant_ownership(path: &std::path::Path) {
    let p = path.to_string_lossy().into_owned();
    let _ = ru::run_hidden("takeown", &["/f", &p, "/a", "/r", "/d", "y"]);
    let _ = ru::run_hidden("icacls", &[&p, "/grant", "*S-1-5-32-544:F", "/t", "/q"]);
}

fn search_shell_apply(apply: bool) -> Result<(), String> {
    let stop_names = [
        "AppActions", "Copilot", "CrossDeviceResume", "FESearchHost", "MiniSearchHost", "RuntimeBroker",
        "ScreenClippingHost", "Search", "SearchApp", "SearchHost", "ShellExperienceHost",
        "StartMenuExperienceHost", "StoreDesktopExtension", "TextInputHost", "WebExperienceHostApp",
        "WidgetService", "Widgets", "backgroundTaskHost", "explorer", "mobsync", "smartscreen",
    ];
    let pairs = shell_move_pairs(apply);
    for (src, _) in &pairs {
        if src.exists() {
            grant_ownership(src);
        }
    }
    for (src, dst) in pairs {
        if !src.exists() {
            if apply {
                continue;
            } else {
                continue;
            }
        }
        if dst.exists() {
            let _ = if dst.is_dir() { std::fs::remove_dir_all(&dst) } else { std::fs::remove_file(&dst) };
        }
        let mut moved = false;
        for _ in 0..5 {
            ru::stop_processes(&stop_names);
            if std::fs::rename(&src, &dst).is_ok() {
                moved = true;
                break;
            }
            std::thread::sleep(std::time::Duration::from_millis(500));
        }
        if !moved && apply {
            return Err(format!("could not move {} (in use)", src.display()));
        }
    }
    if apply {
        ru::write_dword(
            false,
            r"SOFTWARE\Microsoft\PolicyManager\default\Search\DisableSearch",
            "value",
            1,
        )?;
        ru::write_dword(false, r"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableSearch", 1)?;
        let _ = crate::registry::set_service_start("WSearch", 4);
        let _ = crate::service::stop("WSearch");
    } else {
        ru::write_dword(
            false,
            r"SOFTWARE\Microsoft\PolicyManager\default\Search\DisableSearch",
            "value",
            0,
        )?;
        ru::delete_value(false, r"SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableSearch")?;
        let _ = crate::registry::set_service_start("WSearch", 2);
        let _ = crate::service::start("WSearch");
    }
    Ok(())
}

fn dep_state() -> State {
    match bcd_value("nx") {
        None => State::Default,
        Some(v) if v.eq_ignore_ascii_case("AlwaysOff") => State::Optimized,
        Some(v) if v.eq_ignore_ascii_case("OptIn") => State::Default,
        Some(_) => State::Custom,
    }
}

fn dep_apply(apply: bool) -> Result<(), String> {
    let ok = if apply {
        ru::run_hidden("bcdedit", &["/set", "{current}", "nx", "AlwaysOff"]).unwrap_or(false)
    } else {
        ru::run_hidden("bcdedit", &["/deletevalue", "{current}", "nx"]).unwrap_or(false)
    };
    if ok {
        Ok(())
    } else {
        Err("bcdedit could not change DEP".into())
    }
}

// ---- Defender ----

fn defender_settings_state() -> State {
    def_rows_state(&extra().defender_settings.registry, true)
}

fn smartscreen_moved_paths() -> (PathBuf, PathBuf) {
    let root = ru::system_root();
    (root.join("System32").join("smartscreen.exe"), root.join("smartscreen.exe"))
}

fn move_smartscreen(apply: bool) -> bool {
    let (sys, root) = smartscreen_moved_paths();
    let (src, dst) = if apply { (sys, root) } else { (root, sys) };
    if !src.is_file() {
        return false;
    }
    let s = src.clone();
    let d = dst.clone();
    let _ = crate::trusted::with_trusted(|| {
        if d.exists() {
            let _ = std::fs::remove_file(&d);
        }
        std::fs::rename(&s, &d).is_ok()
    });
    src.exists()
}

fn defender_off_state() -> State {
    let rows = &extra().defender_off.registry;
    let s = def_rows_state(rows, false);
    let (sys, root) = smartscreen_moved_paths();
    let in_system32 = sys.is_file();
    let moved = root.is_file();
    if s == State::Optimized && !in_system32 {
        State::Optimized
    } else if s == State::Default && !moved {
        State::Default
    } else {
        State::Custom
    }
}

const DEFENDER_TASK_FOLDER: &str = r"\Microsoft\Windows\Windows Defender";
const EXPLOIT_TASK_FOLDER: &str = r"\Microsoft\Windows\ExploitGuard";

fn set_defender_tasks(enabled: bool) {
    let _ = crate::tasks::set_task_enabled(EXPLOIT_TASK_FOLDER, "ExploitGuard MDM policy Refresh", enabled);
    for name in [
        "Windows Defender Cache Maintenance",
        "Windows Defender Cleanup",
        "Windows Defender Scheduled Scan",
        "Windows Defender Verification",
    ] {
        let _ = crate::tasks::set_task_enabled(DEFENDER_TASK_FOLDER, name, enabled);
    }
}

fn defender_settings_apply(apply: bool) -> Result<(), String> {
    let rows = &extra().defender_settings.registry;
    set_defender_tasks(!apply);
    write_def_rows(rows, apply)?;
    if apply {
        let _ = ru::delete_value(false, r"SYSTEM\CurrentControlSet\Control\DeviceGuard", "EnableVirtualizationBasedSecurity");
        for v in ["allowedinmemorysettings", "isolatedcontext", "hypervisorlaunchtype"] {
            let _ = ru::run_hidden("bcdedit", &["/deletevalue", v]);
        }
    }
    Ok(())
}

pub fn prepare_safemode(id: &str, apply: bool) -> Result<(), String> {
    match id {
        "security-defender-settings" => {
            set_defender_tasks(!apply);
            Ok(())
        }
        _ => Ok(()),
    }
}

fn defender_off_apply(apply: bool) -> Result<(), String> {
    let rows = &extra().defender_off.registry;
    write_def_rows(rows, apply)?;
    ru::stop_processes(&["smartscreen"]);
    let _ = move_smartscreen(apply);
    Ok(())
}

// ---- Dispatcher ----

pub const EXTRA_TOGGLE_IDS: &[&str] = &[
    "features-dotnet35",
    "features-f8-recovery",
    "features-hyperv",
    "features-legacy-media",
    "features-nfs",
    "features-openssh-server",
    "features-registry-backup",
    "features-sandbox",
    "features-wsl",
    "security-dep-off",
    "security-defender-off",
    "security-defender-settings",
    "system-mmagent-off",
    "system-reserved-storage-off",
    "system-start-search-shell-off",
];

pub const EXTRA_ACTION_IDS: &[&str] = &["advanced-remove-scheduled-tasks"];

pub fn is_toggle(id: &str) -> bool {
    EXTRA_TOGGLE_IDS.contains(&id)
}

pub fn toggle_state(id: &str) -> Option<State> {
    Some(match id {
        "features-dotnet35" | "features-hyperv" | "features-legacy-media" | "features-nfs" | "features-sandbox"
        | "features-wsl" => feature_toggle_state(id),
        "features-f8-recovery" => f8_state(),
        "features-registry-backup" => registry_backup_state(),
        "features-openssh-server" => match capability_state("OpenSSH.Server~~~~0.0.1.0").as_deref() {
            Some("Installed") => State::Optimized,
            _ => State::Default,
        },
        "security-dep-off" => dep_state(),
        "security-defender-off" => defender_off_state(),
        "security-defender-settings" => defender_settings_state(),
        "system-mmagent-off" => mmagent_state(),
        "system-reserved-storage-off" => reserved_state(),
        "system-start-search-shell-off" => search_shell_state(),
        _ => return None,
    })
}

fn features_openssh_apply(apply: bool) -> Result<(), String> {
    let cap = "OpenSSH.Server~~~~0.0.1.0";
    if apply {
        let state = capability_state(cap);
        if state.is_none() {
            return Err("this Windows has no OpenSSH Server".into());
        }
        if state.as_deref() != Some("Installed") {
            dism_capability_add(cap)?;
        }
        for name in ["sshd", "ssh-agent"] {
            if crate::registry::service_start(name).is_some() {
                let _ = crate::registry::set_service_start(name, 2);
                let _ = crate::service::start(name);
            }
        }
        let keys = ru::program_data().join("ssh").join("administrators_authorized_keys");
        if let Some(parent) = keys.parent() {
            let _ = std::fs::create_dir_all(parent);
        }
        if !keys.exists() {
            let _ = std::fs::write(&keys, "");
        }
        let ks = keys.to_string_lossy().into_owned();
        let _ = ru::run_hidden(
            "icacls",
            &[
                &ks,
                "/inheritance:r",
                "/grant:r",
                "*S-1-5-32-544:F",
                "*S-1-5-18:F",
            ],
        );
        Ok(())
    } else {
        if capability_state(cap).as_deref() == Some("Installed") {
            if crate::registry::service_start("sshd").is_some() {
                let _ = crate::service::stop("sshd");
            }
            dism_capability_remove(cap)?;
        }
        if crate::registry::service_start("ssh-agent").is_some() {
            let _ = crate::service::stop("ssh-agent");
            let _ = crate::registry::set_service_start("ssh-agent", 4);
        }
        Ok(())
    }
}

pub fn toggle_apply(id: &str, apply: bool) -> Result<(), String> {
    match id {
        "features-dotnet35" | "features-hyperv" | "features-legacy-media" | "features-nfs" | "features-sandbox"
        | "features-wsl" => feature_toggle_apply(id, apply),
        "features-f8-recovery" => f8_apply(apply),
        "features-registry-backup" => registry_backup_apply(apply),
        "features-openssh-server" => features_openssh_apply(apply),
        "security-dep-off" => dep_apply(apply),
        "security-defender-off" => defender_off_apply(apply),
        "security-defender-settings" => defender_settings_apply(apply),
        "system-mmagent-off" => mmagent_apply(apply),
        "system-reserved-storage-off" => reserved_apply(apply),
        "system-start-search-shell-off" => search_shell_apply(apply),
        _ => Err(format!("unknown Advanced toggle '{id}'")),
    }
}

pub fn run_action(id: &str) -> Option<Result<String, String>> {
    match id {
        "advanced-remove-scheduled-tasks" => Some(match crate::tasks::remove_all_tasks(&["SvcRestartTask", "MsCtfMonitor"]) {
            Ok(n) => Ok(format!("Removed {n} scheduled tasks")),
            Err(e) => Err(e),
        }),
        _ => None,
    }
}
