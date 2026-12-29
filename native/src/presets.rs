// Native preset handling: built-in AkariOS preset, One-click picks, export/import.

use serde::Deserialize;
use serde_json::json;
use std::collections::HashSet;

use crate::apps;

#[derive(Deserialize, Clone)]
#[serde(untagged)]
enum RawEntry {
    Plain(String),
    Set(serde_json::Map<String, serde_json::Value>),
}

#[derive(Deserialize, Clone)]
#[serde(rename_all = "PascalCase")]
struct RawPhase {
    #[serde(default)]
    name: String,
    #[serde(default)]
    boot: String,
    #[serde(default)]
    tweaks: Vec<RawEntry>,
}

#[derive(Deserialize, Clone)]
#[serde(rename_all = "PascalCase")]
struct RawPreset {
    #[serde(default)]
    name: String,
    #[serde(default)]
    description: String,
    #[serde(default)]
    phases: Vec<RawPhase>,
    #[serde(default)]
    tweaks: Vec<RawEntry>,
    #[serde(default)]
    except: Vec<String>,
}

#[derive(Clone, Debug)]
pub struct PresetItem {
    pub id: String,
    pub value: Option<String>,
}

#[derive(Clone, Debug)]
pub struct PresetPhase {
    pub name: String,
    pub boot: String,
    pub items: Vec<PresetItem>,
}

fn parse_raw(text: &str) -> Result<RawPreset, String> {
    serde_json::from_str(text).map_err(|e| format!("not a valid preset file: {e}"))
}

pub fn parse_file(path: &std::path::Path) -> Result<(String, Vec<PresetPhase>), String> {
    let text = std::fs::read_to_string(path).map_err(|e| format!("{}: {e}", path.display()))?;
    let raw = parse_raw(&text)?;
    let except = raw.except.clone();
    let (name, phases) = raw_to_preset(raw)?;
    Ok((name, resolve_phases(&phases, &except)))
}

fn raw_to_preset(raw: RawPreset) -> Result<(String, Vec<RawPhase>), String> {
    let name = if raw.name.is_empty() { "Preset".to_string() } else { raw.name };
    let phases = if !raw.phases.is_empty() {
        raw.phases
    } else if !raw.tweaks.is_empty() {
        vec![RawPhase {
            name: "Tweaks".into(),
            boot: "Normal".into(),
            tweaks: raw.tweaks,
        }]
    } else {
        Vec::new()
    };
    Ok((name, phases))
}

fn never_removed(name: &str) -> bool {
    name.contains("CBS")
        || name == "Microsoft.Windows.ShellExperienceHost"
        || name == "Microsoft.Windows.StartMenuExperienceHost"
        || name == "windows.immersivecontrolpanel"
}

pub fn wildcard_match(pattern: &str, text: &str) -> bool {
    let p = pattern.to_ascii_lowercase().replace('*', "");
    text.to_ascii_lowercase().contains(&p)
}

fn expand_wildcard(group: &str, except: &[String]) -> Vec<String> {
    let d = apps::data();
    let mut out = Vec::new();
    let is_excepted = |entry_id: &str| {
        except.iter().any(|e| e.eq_ignore_ascii_case(entry_id))
            || except.iter().any(|e| {
                e.strip_prefix(&format!("{group}/"))
                    .map(|n| wildcard_match(n, entry_id.split('/').nth(1).unwrap_or(entry_id)))
                    .unwrap_or(false)
            })
    };
    match group {
        "appx" => {
            for row in &d.appx.entries {
                if row.keep
                    || never_removed(&row.name)
                    || d.appx.keep.iter().any(|k| k.eq_ignore_ascii_case(&row.name))
                {
                    continue;
                }
                let eid = format!("appx:{}", row.name);
                if except.iter().any(|e| e.eq_ignore_ascii_case(&format!("appx/{}", row.name))) {
                    continue;
                }
                let _ = is_excepted;
                out.push(eid);
            }
        }
        "capability" => {
            // bulk: every installed optional feature its keep-list leaves
            out.push("capability".to_string());
        }
        "feature" => {
            out.push("feature".to_string());
        }
        "store" => {
            for row in &d.store.entries {
                out.push(format!("store:{}", row.name));
            }
        }
        _ => {}
    }
    out
}

fn resolve_phases(raw_phases: &[RawPhase], except: &[String]) -> Vec<PresetPhase> {
    let mut out = Vec::new();
    let mut seen: HashSet<String> = HashSet::new();
    for ph in raw_phases {
        let mut items = Vec::new();
        for entry in &ph.tweaks {
            match entry {
                RawEntry::Plain(id) => {
                    if let Some(group) = id.strip_suffix("/*") {
                        for eid in expand_wildcard(group, except) {
                            if seen.insert(eid.clone()) {
                                items.push(PresetItem { id: eid, value: None });
                            }
                        }
                    } else if seen.insert(id.clone()) {
                        items.push(PresetItem { id: id.clone(), value: None });
                    }
                }
                RawEntry::Set(map) => {
                    for (id, v) in map {
                        if !seen.insert(id.clone()) {
                            continue;
                        }
                        let value = match v {
                            serde_json::Value::String(s) => Some(s.clone()),
                            serde_json::Value::Number(n) => Some(n.to_string()),
                            serde_json::Value::Bool(b) => Some(if *b { "1".into() } else { "0".into() }),
                            _ => None,
                        };
                        items.push(PresetItem { id: id.clone(), value });
                    }
                }
            }
        }
        if !items.is_empty() {
            out.push(PresetPhase {
                name: if ph.name.is_empty() { "Tweaks".into() } else { ph.name.clone() },
                boot: if ph.boot.is_empty() { "Normal".into() } else { ph.boot.clone() },
                items,
            });
        }
    }
    out
}

pub fn builtin_phases() -> Vec<PresetPhase> {
    let raw = parse_raw(include_str!("../../src/Presets/AkariOS.json")).expect("built-in preset parses");
    let except = raw.except.clone();
    let (_, phases) = raw_to_preset(raw).expect("built-in preset shape");
    resolve_phases(&phases, &except)
}

// ---------------------------------------------------------------------------
// One-click picks

#[derive(Clone)]
pub struct OneClickPicks {
    pub browser: String,
    pub chassis: String,
    pub security: String,
    pub drivers: bool,
    pub keep_xbox: bool,
    pub wallpaper: String,
    pub update: String,
    pub keep_edge: bool,
    pub keep_onedrive: bool,
    pub notifications: bool,
    pub ipv4_only: bool,
    pub theme: String,
    pub taskbar: String,
    pub animations: bool,
    pub store_apps: String,
    pub timer_resolution: bool,
}

impl Default for OneClickPicks {
    fn default() -> Self {
        Self {
            browser: "install-helium".into(),
            chassis: "Desktop".into(),
            security: "AkariOS".into(),
            drivers: true,
            keep_xbox: false,
            wallpaper: "AkariOS".into(),
            update: "Paused".into(),
            keep_edge: false,
            keep_onedrive: false,
            notifications: true,
            ipv4_only: true,
            theme: "AkariOS".into(),
            taskbar: "AkariOS".into(),
            animations: true,
            store_apps: "All".into(),
            timer_resolution: false,
        }
    }
}

pub fn oneclick_browsers() -> Vec<(String, String)> {
    let mut list: Vec<(String, String)> = apps::data()
        .install
        .iter()
        .filter(|a| a.app_type == "Browsers" && a.kind != "store_group")
        .map(|a| (a.id.clone(), a.name.clone()))
        .collect();
    list.sort_by(|a, b| {
        let ka = if a.0 == "install-helium" { 0 } else { 1 };
        let kb = if b.0 == "install-helium" { 0 } else { 1 };
        ka.cmp(&kb).then_with(|| a.1.cmp(&b.1))
    });
    list
}

pub const ONECLICK_FIELDS: &[(&str, &str, &str)] = &[
    ("oc-browser", "Browser", "combo"),
    ("oc-keep-edge", "Keep Microsoft Edge", "toggle"),
    ("oc-keep-onedrive", "Keep OneDrive", "toggle"),
    ("oc-store", "Store apps", "combo"),
    ("oc-keep-xbox", "Keep Xbox and Game Pass", "toggle"),
    ("oc-security", "Windows Security", "combo"),
    ("oc-drivers", "Graphics drivers (DDU)", "toggle"),
    ("oc-update", "Windows Update", "combo"),
    ("oc-notifications", "Turn off notifications", "toggle"),
    ("oc-ipv4", "IPv4 only", "toggle"),
    ("oc-theme", "Theme", "combo"),
    ("oc-wallpaper", "Wallpaper", "combo"),
    ("oc-taskbar", "Taskbar layout", "combo"),
    ("oc-animations", "Keep animations", "toggle"),
    ("oc-timer", "Timer resolution service", "toggle"),
    ("oc-chassis", "This PC", "combo"),
];

pub fn oneclick_options(key: &str) -> Vec<String> {
    match key {
        "oc-browser" => {
            let mut v = vec!["No browser".to_string()];
            v.extend(oneclick_browsers().into_iter().map(|(_, n)| n));
            v
        }
        "oc-store" => vec!["All".into(), "Everyday".into(), "None".into()],
        "oc-security" => vec!["AkariOS".into(), "Vbs".into(), "Windows".into()],
        "oc-update" => vec!["Paused".into(), "SecurityOnly".into(), "Windows".into()],
        "oc-theme" => vec!["AkariOS".into(), "Dark".into(), "Windows".into()],
        "oc-wallpaper" => vec!["AkariOS".into(), "Black".into(), "Windows".into()],
        "oc-taskbar" => vec!["AkariOS".into(), "Windows".into()],
        "oc-chassis" => vec!["Desktop".into(), "Laptop".into()],
        _ => Vec::new(),
    }
}

pub fn oneclick_value(picks: &OneClickPicks, key: &str) -> String {
    match key {
        "oc-browser" => {
            if picks.browser.is_empty() {
                "No browser".into()
            } else {
                apps::install_app(&picks.browser)
                    .map(|a| a.name.clone())
                    .unwrap_or_else(|| "No browser".into())
            }
        }
        "oc-keep-edge" => bool_label(picks.keep_edge, "Keep", "Remove"),
        "oc-keep-onedrive" => bool_label(picks.keep_onedrive, "Keep", "Remove"),
        "oc-store" => picks.store_apps.clone(),
        "oc-keep-xbox" => bool_label(picks.keep_xbox, "Keep", "Remove"),
        "oc-security" => picks.security.clone(),
        "oc-drivers" => bool_label(picks.drivers, "Run DDU", "Skip"),
        "oc-update" => picks.update.clone(),
        "oc-notifications" => bool_label(picks.notifications, "On", "Off"),
        "oc-ipv4" => bool_label(picks.ipv4_only, "On", "Off"),
        "oc-theme" => picks.theme.clone(),
        "oc-wallpaper" => picks.wallpaper.clone(),
        "oc-taskbar" => picks.taskbar.clone(),
        "oc-animations" => bool_label(picks.animations, "Keep", "Off"),
        "oc-timer" => bool_label(picks.timer_resolution, "On", "Off"),
        "oc-chassis" => picks.chassis.clone(),
        _ => String::new(),
    }
}

fn bool_label(v: bool, on: &str, off: &str) -> String {
    if v { on.into() } else { off.into() }
}

pub fn oneclick_is_on(picks: &OneClickPicks, key: &str) -> bool {
    match key {
        "oc-keep-edge" => picks.keep_edge,
        "oc-keep-onedrive" => picks.keep_onedrive,
        "oc-keep-xbox" => picks.keep_xbox,
        "oc-drivers" => picks.drivers,
        "oc-notifications" => picks.notifications,
        "oc-ipv4" => picks.ipv4_only,
        "oc-animations" => picks.animations,
        "oc-timer" => picks.timer_resolution,
        _ => false,
    }
}

pub fn oneclick_toggle(picks: &mut OneClickPicks, key: &str) {
    match key {
        "oc-keep-edge" => picks.keep_edge = !picks.keep_edge,
        "oc-keep-onedrive" => picks.keep_onedrive = !picks.keep_onedrive,
        "oc-keep-xbox" => picks.keep_xbox = !picks.keep_xbox,
        "oc-drivers" => picks.drivers = !picks.drivers,
        "oc-notifications" => picks.notifications = !picks.notifications,
        "oc-ipv4" => picks.ipv4_only = !picks.ipv4_only,
        "oc-animations" => picks.animations = !picks.animations,
        "oc-timer" => picks.timer_resolution = !picks.timer_resolution,
        _ => {}
    }
}

pub fn oneclick_set(picks: &mut OneClickPicks, key: &str, value: &str) {
    match key {
        "oc-browser" => {
            if value == "No browser" {
                picks.browser.clear();
            } else if let Some((id, _)) = oneclick_browsers().into_iter().find(|(_, n)| n == value) {
                picks.browser = id;
            }
        }
        "oc-store" => picks.store_apps = value.to_string(),
        "oc-security" => picks.security = value.to_string(),
        "oc-update" => picks.update = value.to_string(),
        "oc-theme" => picks.theme = value.to_string(),
        "oc-wallpaper" => picks.wallpaper = value.to_string(),
        "oc-taskbar" => picks.taskbar = value.to_string(),
        "oc-chassis" => picks.chassis = value.to_string(),
        _ => {}
    }
}

pub fn oneclick_phases(picks: &OneClickPicks) -> Vec<PresetPhase> {
    let raw = parse_raw(include_str!("../../src/Presets/AkariOS.json")).expect("built-in preset parses");
    let mut except: Vec<String> = raw.except.clone();
    if picks.keep_xbox {
        for n in [
            "Microsoft.GamingApp",
            "Microsoft.XboxIdentityProvider",
            "Microsoft.Xbox.TCUI",
            "Microsoft.XboxGamingOverlay",
            "Microsoft.XboxGameOverlay",
            "Microsoft.XboxSpeechToTextOverlay",
        ] {
            except.push(format!("appx/{n}"));
        }
    }
    if picks.store_apps == "Everyday" {
        for n in [
            "Microsoft.WindowsCalculator",
            "Microsoft.WindowsCamera",
            "Microsoft.ZuneMusic",
            "Microsoft.WindowsSoundRecorder",
            "Microsoft.WindowsAlarms",
            "Microsoft.MicrosoftStickyNotes",
        ] {
            except.push(format!("appx/{n}"));
        }
    }

    let mut drop: HashSet<String> = HashSet::new();
    let mut swap: std::collections::HashMap<String, String> = std::collections::HashMap::new();
    if picks.browser == "install-microsoft-edge" {
        drop.insert("remove-edge".into());
    }
    if picks.chassis == "Laptop" {
        drop.insert("power-ultimate-plan".into());
    }
    if picks.security != "AkariOS" && !picks.security.is_empty() {
        drop.insert("security-defender-settings".into());
        drop.insert("security-uac-off".into());
    }
    if !picks.drivers {
        drop.insert("oneclick-ddu-prepare".into());
        drop.insert("oneclick-ddu-clean".into());
    }
    match picks.wallpaper.as_str() {
        "Black" => {
            swap.insert("theme-akarios-wallpaper".into(), "theme-black-wallpaper".into());
        }
        "Windows" => {
            drop.insert("theme-akarios-wallpaper".into());
        }
        _ => {}
    }
    if picks.update == "Windows" {
        drop.insert("update-mode".into());
        drop.insert("update-no-driver-updates".into());
    } else if picks.update == "SecurityOnly" {
        swap.insert("update-mode".into(), "SecurityOnly".into());
    }
    if picks.keep_edge {
        drop.insert("remove-edge".into());
    }
    if picks.keep_onedrive {
        drop.insert("remove-onedrive".into());
    }
    if !picks.notifications {
        drop.insert("notifications-off".into());
    }
    if !picks.ipv4_only {
        drop.insert("network-ipv4-only".into());
    }
    if picks.theme == "Dark" || picks.theme == "Windows" {
        for id in ["theme-black-accent", "theme-black-lock-screen", "theme-no-transparency", "theme-no-signin-blur"] {
            drop.insert(id.into());
        }
    }
    if picks.theme == "Windows" {
        drop.insert("theme-dark-mode".into());
    }
    if picks.taskbar == "Windows" {
        for id in [
            "taskbar-align-left",
            "taskbar-hide-search",
            "taskbar-hide-task-view",
            "taskbar-unpin-all",
            "taskbar-show-all-tray-icons",
            "taskbar-far-corner-desktop",
            "taskbar-never-small-icons",
        ] {
            drop.insert(id.into());
        }
    }
    if !picks.animations {
        drop.insert("performance-visual-effects".into());
    }
    if picks.store_apps == "None" {
        drop.insert("appx/*".into());
    }
    if !picks.timer_resolution {
        drop.insert("performance-timer-resolution".into());
    }

    let mut phases = Vec::new();
    let mut placed_browser = false;
    let mut seen: HashSet<String> = HashSet::new();
    let last_normal_idx = raw
        .phases
        .iter()
        .enumerate()
        .filter(|(_, p)| !p.boot.eq_ignore_ascii_case("safemode"))
        .map(|(i, _)| i)
        .last();
    for (phase_idx, ph) in raw.phases.iter().enumerate() {
        let mut items: Vec<PresetItem> = Vec::new();
        let mut push_unique = |items: &mut Vec<PresetItem>, item: PresetItem| {
            if seen.insert(item.id.clone()) {
                items.push(item);
            }
        };
        for entry in &ph.tweaks {
            match entry {
                RawEntry::Plain(id) => {
                    if id == "install-helium" {
                        if !picks.browser.is_empty() && !placed_browser {
                            push_unique(&mut items, PresetItem { id: picks.browser.clone(), value: None });
                        }
                        placed_browser = true;
                        continue;
                    }
                    if !picks.browser.is_empty() && id == &picks.browser {
                        if !placed_browser {
                            push_unique(&mut items, PresetItem { id: id.clone(), value: None });
                        }
                        placed_browser = true;
                        continue;
                    }
                    if drop.contains(id) {
                        continue;
                    }
                    if !picks.animations && id.starts_with("visual-") {
                        continue;
                    }
                    if let Some(replacement) = swap.get(id) {
                        if id == "update-mode" {
                            push_unique(&mut items, PresetItem { id: id.clone(), value: Some(replacement.clone()) });
                        } else {
                            push_unique(&mut items, PresetItem { id: replacement.clone(), value: None });
                        }
                        continue;
                    }
                    if let Some(group) = id.strip_suffix("/*") {
                        for eid in expand_wildcard(group, &except) {
                            push_unique(&mut items, PresetItem { id: eid, value: None });
                        }
                    } else {
                        push_unique(&mut items, PresetItem { id: id.clone(), value: None });
                    }
                }
                RawEntry::Set(map) => {
                    for (id, v) in map {
                        if drop.contains(id) {
                            continue;
                        }
                        let val = match v {
                            serde_json::Value::String(s) => Some(s.clone()),
                            serde_json::Value::Number(n) => Some(n.to_string()),
                            serde_json::Value::Bool(b) => Some(if *b { "1".into() } else { "0".into() }),
                            _ => None,
                        };
                        push_unique(&mut items, PresetItem { id: id.clone(), value: val });
                    }
                }
            }
        }
        if picks.security == "Vbs" && Some(phase_idx) == last_normal_idx {
            push_unique(&mut items, PresetItem { id: "security-vbs-off".into(), value: None });
        }
        if !items.is_empty() {
            let boot = if ph.boot.is_empty() { "Normal".into() } else { ph.boot.clone() };
            phases.push(PresetPhase { name: ph.name.clone(), boot, items });
        }
    }
    phases
}


pub fn oneclick_reg_skip(picks: &OneClickPicks) -> Vec<String> {
    let raw = parse_raw(include_str!("../../src/Presets/AkariOS.json")).expect("built-in preset parses");
    let mut skip_ids: Vec<String> = Vec::new();
    let mut add = |id: &str| {
        if !skip_ids.iter().any(|x| x == id) {
            skip_ids.push(id.to_string());
        }
    };
    if picks.browser == "install-microsoft-edge" {
        add("remove-edge");
    }
    if picks.chassis == "Laptop" {
        add("power-ultimate-plan");
    }
    if picks.security != "AkariOS" && !picks.security.is_empty() {
        add("security-defender-settings");
        add("security-uac-off");
    }
    if !picks.drivers {
        add("oneclick-ddu-prepare");
        add("oneclick-ddu-clean");
    }
    match picks.wallpaper.as_str() {
        "Black" => add("theme-akarios-wallpaper"),
        "Windows" => add("theme-akarios-wallpaper"),
        _ => {}
    }
    if picks.update == "Windows" {
        add("update-mode");
        add("update-no-driver-updates");
    } else if picks.update == "SecurityOnly" {
        add("update-mode");
    }
    if picks.keep_edge {
        add("remove-edge");
    }
    if picks.keep_onedrive {
        add("remove-onedrive");
    }
    if !picks.notifications {
        add("notifications-off");
    }
    if !picks.ipv4_only {
        add("network-ipv4-only");
    }
    if picks.theme == "Dark" || picks.theme == "Windows" {
        for id in ["theme-black-accent", "theme-black-lock-screen", "theme-no-transparency", "theme-no-signin-blur"] {
            add(id);
        }
    }
    if picks.theme == "Windows" {
        add("theme-dark-mode");
    }
    if picks.taskbar == "Windows" {
        for id in [
            "taskbar-align-left",
            "taskbar-hide-search",
            "taskbar-hide-task-view",
            "taskbar-unpin-all",
            "taskbar-show-all-tray-icons",
            "taskbar-far-corner-desktop",
            "taskbar-never-small-icons",
        ] {
            add(id);
        }
    }
    if !picks.animations {
        add("performance-visual-effects");
        for ph in &raw.phases {
            for e in &ph.tweaks {
                if let RawEntry::Plain(id) = e {
                    if id.starts_with("visual-") {
                        add(id);
                    }
                }
            }
        }
    }
    if picks.store_apps == "None" {
        add("appx/*");
    }
    if !picks.timer_resolution {
        add("performance-timer-resolution");
    }
    let mut skip: Vec<String> = Vec::new();
    let mut push = |v: String| {
        if !skip.contains(&v) {
            skip.push(v);
        }
    };
    let extra = |id: &str| -> &'static [&'static str] {
        match id {
            "performance-visual-effects" => &["HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\VisualEffects|VisualFXSetting"],
            "taskbar-never-small-icons" => &["HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced|IconSizePreference"],
            "taskbar-show-all-tray-icons" => &["HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer|EnableAutoTray"],
            _ => &[],
        }
    };
    let registry = crate::registry::NativeRegistry::load();
    for id in &skip_ids {
        for x in extra(id) {
            push((*x).to_string());
        }
        for row in registry.row_keys(id) {
            push(row);
        }
    }
    skip
}

pub fn phases_item_count(phases: &[PresetPhase]) -> usize {
    phases.iter().map(|p| p.items.len()).sum()
}

pub fn export_json(name: &str, tweaks: &[serde_json::Value]) -> String {
    let doc = json!({
        "Name": name,
        "Description": "Exported from AkariOS",
        "Tweaks": tweaks,
    });
    serde_json::to_string_pretty(&doc).unwrap_or_else(|_| "{}".into())
}

pub fn save_path_dialog(title: &str) -> Option<std::path::PathBuf> {
    dialog(false, title)
}

pub fn open_path_dialog(title: &str) -> Option<std::path::PathBuf> {
    dialog(true, title)
}

fn dialog(open: bool, title: &str) -> Option<std::path::PathBuf> {
    use std::os::windows::ffi::OsStrExt;
    use windows::Win32::UI::Controls::Dialogs::{GetOpenFileNameW, GetSaveFileNameW, OPENFILENAMEW, OPEN_FILENAME_FLAGS, OFN_FILEMUSTEXIST, OFN_OVERWRITEPROMPT, OFN_PATHMUSTEXIST};
    let mut buf: Vec<u16> = vec![0u16; 1024];
    let title_w: Vec<u16> = std::ffi::OsStr::new(title).encode_wide().chain(std::iter::once(0)).collect();
    let filter: Vec<u16> = "AkariOS preset (*.json)\0*.json\0All files (*.*)\0*.*\0\0".encode_utf16().collect();
    let mut ofn = OPENFILENAMEW::default();
    ofn.lStructSize = std::mem::size_of::<OPENFILENAMEW>() as u32;
    ofn.lpstrFile = windows::core::PWSTR(buf.as_mut_ptr());
    ofn.nMaxFile = buf.len() as u32;
    ofn.lpstrFilter = windows::core::PCWSTR(filter.as_ptr());
    ofn.nFilterIndex = 1;
    ofn.lpstrTitle = windows::core::PCWSTR(title_w.as_ptr());
    ofn.Flags = OFN_PATHMUSTEXIST | OFN_OVERWRITEPROMPT | if open { OFN_FILEMUSTEXIST } else { OPEN_FILENAME_FLAGS(0) };
    let ok = unsafe {
        if open {
            GetOpenFileNameW(&mut ofn).as_bool()
        } else {
            GetSaveFileNameW(&mut ofn).as_bool()
        }
    };
    if !ok {
        return None;
    }
    let len = buf.iter().position(|&c| c == 0).unwrap_or(0);
    let s = String::from_utf16_lossy(&buf[..len]);
    if s.is_empty() {
        None
    } else {
        let mut p = std::path::PathBuf::from(s);
        if p.extension().is_none() {
            p.set_extension("json");
        }
        Some(p)
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn builtin_preset_resolves() {
        let phases = builtin_phases();
        assert_eq!(phases.len(), 3);
        let total = phases_item_count(&phases);
        assert!(total > 100, "expected the AkariOS preset to have many items, got {total}");
        assert!(phases.iter().any(|p| p.items.iter().any(|i| i.id == "update-mode")));
        assert!(phases.iter().any(|p| p.items.iter().any(|i| i.id.starts_with("appx:"))));
    }

    #[test]
    fn oneclick_picks_change_the_preset() {
        let mut picks = OneClickPicks::default();
        picks.keep_edge = true;
        picks.wallpaper = "Black".into();
        picks.update = "SecurityOnly".into();
        picks.store_apps = "None".into();
        picks.browser = "install-firefox".into();
        let phases = oneclick_phases(&picks);
        let ids: Vec<&str> = phases.iter().flat_map(|p| p.items.iter().map(|i| i.id.as_str())).collect();
        assert!(!ids.contains(&"remove-edge"));
        assert!(ids.contains(&"theme-black-wallpaper"));
        assert!(!ids.contains(&"theme-akarios-wallpaper"));
        assert!(!ids.iter().any(|i| i.starts_with("appx:")));
        assert!(!ids.contains(&"install-helium"));
        assert!(ids.contains(&"install-firefox"));
        let update = phases
            .iter()
            .flat_map(|p| p.items.iter())
            .find(|i| i.id == "update-mode")
            .unwrap();
        assert_eq!(update.value.as_deref(), Some("SecurityOnly"));
    }
}


#[cfg(test)]
mod oneclick_order_tests {
    use super::*;

    #[test]
    fn vbs_option_puts_security_vbs_off_in_the_last_normal_phase() {
        let mut picks = OneClickPicks::default();
        picks.security = "Vbs".into();
        let phases = oneclick_phases(&picks);
        let ids: Vec<&str> = phases.iter().flat_map(|p| p.items.iter().map(|i| i.id.as_str())).collect();
        assert!(!ids.contains(&"security-defender-settings"));
        assert!(!ids.contains(&"security-uac-off"));
        let last_normal = phases.iter().rev().find(|p| p.boot != "SafeMode").unwrap();
        assert_eq!(last_normal.items.last().map(|i| i.id.as_str()), Some("security-vbs-off"));
        assert!(phases.iter().any(|p| p.boot == "SafeMode" && p.items.iter().any(|i| i.id == "oneclick-ddu-clean")));
    }

    #[test]
    fn no_animations_drops_every_visual_toggle() {
        let mut picks = OneClickPicks::default();
        picks.animations = false;
        let phases = oneclick_phases(&picks);
        let ids: Vec<&str> = phases.iter().flat_map(|p| p.items.iter().map(|i| i.id.as_str())).collect();
        assert!(!ids.contains(&"performance-visual-effects"));
        assert!(!ids.iter().any(|i| i.starts_with("visual-")));
    }

    #[test]
    fn order_matches_the_powershell_phases() {
        let phases = oneclick_phases(&OneClickPicks::default());
        assert_eq!(phases.len(), 3);
        assert_eq!(phases[0].boot, "Normal");
        assert_eq!(phases[1].boot, "SafeMode");
        assert_eq!(phases[2].boot, "Normal");
        let p0: Vec<&str> = phases[0].items.iter().map(|i| i.id.as_str()).collect();
        assert_eq!(p0[0], "update-mode");
        assert_eq!(p0[1], "update-store-auto-update");
        assert_eq!(p0[2], "update-delivery-optimization");
        let p1: Vec<&str> = phases[1].items.iter().map(|i| i.id.as_str()).collect();
        assert_eq!(p1, vec!["security-defender-settings", "security-uac-off", "oneclick-ddu-clean"]);
        let p2: Vec<&str> = phases[2].items.iter().map(|i| i.id.as_str()).collect();
        assert!(p2[0].starts_with("appx:"));
        let reg = p2.iter().position(|i| *i == "oneclick-registry").unwrap();
        assert!(reg > 0);
        assert!(p2[..reg].iter().all(|i| i.starts_with("appx:") || *i == "capability" || *i == "feature"));
        assert_eq!(p2[reg + 1], "remove-brlapi");
    }

    #[test]
    fn reg_skip_lists_rows_of_skipped_tweaks() {
        let mut picks = OneClickPicks::default();
        picks.keep_edge = true;
        picks.notifications = false;
        picks.update = "SecurityOnly".into();
        picks.animations = false;
        let skip = oneclick_reg_skip(&picks);
        assert!(skip.iter().any(|s| s.starts_with("HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\PushNotifications|ToastEnabled")));
        assert!(skip.iter().any(|s| s.contains("VisualFXSetting")));
    }
}
