use serde::Deserialize;
use std::collections::HashMap;
use std::ffi::OsStr;
use std::os::windows::process::CommandExt;
use std::os::windows::ffi::OsStrExt;
use std::path::{Path, PathBuf};
use std::process::Command;
use windows::core::PCWSTR;
use windows::Win32::UI::Shell::ShellExecuteW;
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;

const CREATE_NO_WINDOW: u32 = 0x08000000;

#[derive(Deserialize, Clone)]
pub struct OpenTarget {
    pub target: String,
    #[serde(default)]
    pub args: Vec<String>,
}

#[derive(Deserialize, Clone)]
pub struct WingetTool {
    pub id: String,
    pub exe: String,
}

#[derive(Deserialize)]
struct ActionsFile {
    #[serde(default)]
    opens: HashMap<String, Vec<OpenTarget>>,
    #[serde(default)]
    winget: HashMap<String, WingetTool>,
}

#[derive(Clone)]
pub struct Actions {
    opens: HashMap<String, Vec<OpenTarget>>,
    winget: HashMap<String, WingetTool>,
}

fn wide(text: &str) -> Vec<u16> {
    OsStr::new(text).encode_wide().chain(std::iter::once(0)).collect()
}

pub fn open_target(target: &str, args: &[String]) -> Result<(), String> {
    let verb = wide("open");
    let file = wide(target);
    let params = wide(&args.join(" "));
    let result = unsafe {
        ShellExecuteW(
            None,
            PCWSTR(verb.as_ptr()),
            PCWSTR(file.as_ptr()),
            if args.is_empty() { PCWSTR::null() } else { PCWSTR(params.as_ptr()) },
            PCWSTR::null(),
            SW_SHOWNORMAL,
        )
    };
    if result.0 as isize > 32 {
        Ok(())
    } else {
        Err(format!("Windows could not open {target}"))
    }
}

fn root_env(name: &str) -> PathBuf {
    PathBuf::from(std::env::var_os(name).unwrap_or_default())
}

fn remove_path(path: &Path) -> bool {
    if path.is_dir() {
        std::fs::remove_dir_all(path).is_ok()
    } else if path.is_file() {
        std::fs::remove_file(path).is_ok()
    } else {
        false
    }
}

fn clean_dir_children(dir: &Path) -> u32 {
    let mut count = 0;
    if let Ok(entries) = std::fs::read_dir(dir) {
        for entry in entries.flatten() {
            if remove_path(&entry.path()) {
                count += 1;
            }
        }
    }
    count
}

fn clean_temp() -> Result<String, String> {
    let mut count = 0;
    if let Some(local) = std::env::var_os("LOCALAPPDATA") {
        count += clean_dir_children(&PathBuf::from(local).join("Temp"));
    }
    if let Some(root) = std::env::var_os("SystemRoot") {
        count += clean_dir_children(&PathBuf::from(root).join("Temp"));
    }
    if let Some(drive) = std::env::var_os("SystemDrive") {
        for name in ["DumpStack.log", "Output.txt", "PerfLogs", "Windows.old"] {
            let p = PathBuf::from(&drive).join(name);
            if p.exists() && remove_path(&p) {
                count += 1;
            }
        }
    }
    Ok(format!("Cleaned {count} temporary items"))
}

fn clean_nvidia_shader_cache() -> Result<String, String> {
    let mut count = 0;
    if let Some(local) = std::env::var_os("LOCALAPPDATA") {
        let local = PathBuf::from(local);
        if remove_path(&local.join("NVIDIA").join("GLCache")) {
            count += 1;
        }
        if let Some(parent) = local.parent() {
            if remove_path(&parent.join("LocalLow").join("NVIDIA").join("PerDriverVersion").join("DXCache")) {
                count += 1;
            }
        }
    }
    Ok(format!("Cleaned {count} shader cache folders"))
}

fn clean_windows_old() -> Result<String, String> {
    let drive = std::env::var_os("SystemDrive").map(PathBuf::from).unwrap_or_else(|| PathBuf::from("C:"));
    let path = drive.join("Windows.old");
    if !path.exists() {
        return Ok("There is no Windows.old folder".into());
    }
    match std::fs::remove_dir_all(&path) {
        Ok(()) => Ok("Deleted Windows.old".into()),
        Err(err) => Err(format!("Could not delete Windows.old: {err}")),
    }
}

fn clear_event_logs() -> Result<String, String> {
    let output = Command::new("wevtutil")
        .arg("el")
        .output()
        .map_err(|e| e.to_string())?;
    let text = String::from_utf8_lossy(&output.stdout);
    let mut count = 0;
    for log in text.lines().map(str::trim).filter(|l| !l.is_empty()) {
        let okay = Command::new("wevtutil")
            .args(["cl", log])
            .output()
            .map(|o| o.status.success())
            .unwrap_or(false);
        if okay {
            count += 1;
        }
    }
    Ok(format!("Cleared {count} event logs"))
}

fn remove_glob(base: &Path, pattern: &str) -> u32 {
    if let Some(prefix) = pattern.strip_suffix('*') {
        let dir = base.join(prefix.trim_end_matches(['\\', '/']));
        return clean_dir_children(&dir);
    }
    let path = base.join(pattern);
    if path.exists() && remove_path(&path) {
        1
    } else {
        0
    }
}

fn clean_windows_logs() -> Result<String, String> {
    let root = root_env("SystemRoot");
    let local = root_env("LOCALAPPDATA");
    let patterns = [
        "DtcInstall.log", "comsetup.log", "PFRO.log", "setupact.log", "setuperr.log", "setupapi.log",
        "Panther\\*", "inf\\setupapi.app.log", "inf\\setupapi.dev.log", "inf\\setupapi.offline.log",
        "Performance\\WinSAT\\winsat.log", "debug\\PASSWD.LOG", "Logs\\CBS\\CBS.log", "Logs\\DISM\\DISM.log",
        "Logs\\SIH\\*", "Logs\\NetSetup\\*", "System32\\LogFiles\\setupcln\\*", "Temp\\CBS\\*", "Logs\\waasmedic",
        "System32\\catroot2\\dberr.txt", "System32\\catroot2.log", "System32\\catroot2.jrs", "System32\\catroot2.edb",
        "System32\\catroot2.chk", "Traces\\WindowsUpdate\\*",
    ];
    let mut count = 0;
    for pattern in patterns {
        count += remove_glob(&root, pattern);
    }
    let local_patterns = [
        "Microsoft\\CLR_v4.0\\UsageTraces\\*",
        "Microsoft\\CLR_v4.0_32\\UsageTraces\\*",
    ];
    for pattern in local_patterns {
        count += remove_glob(&local, pattern);
    }
    Ok(format!("Deleted {count} log files and folders"))
}

fn startup_cleanup() -> Result<String, String> {
    let mut count = 0;
    let hkcu = winreg::RegKey::predef(winreg::enums::HKEY_CURRENT_USER);
    let hklm = winreg::RegKey::predef(winreg::enums::HKEY_LOCAL_MACHINE);
    let run_paths = [
        "Software\\Microsoft\\Windows\\CurrentVersion\\RunNotification",
        "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
        "Software\\Microsoft\\Windows\\CurrentVersion\\Run",
    ];
    for sub in run_paths {
        if let Ok(key) = hkcu.open_subkey_with_flags(sub, winreg::enums::KEY_ALL_ACCESS) {
            let names: Vec<String> = key.enum_values().filter_map(|v| v.ok().map(|(n, _)| n)).collect();
            for name in names {
                if key.delete_value(&name).is_ok() {
                    count += 1;
                }
            }
        }
    }
    let machine_paths = [
        "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
        "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run",
        "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\RunOnce",
        "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run",
    ];
    for sub in machine_paths {
        if let Ok(key) = hklm.open_subkey_with_flags(sub, winreg::enums::KEY_ALL_ACCESS) {
            let names: Vec<String> = key.enum_values().filter_map(|v| v.ok().map(|(n, _)| n)).collect();
            for name in names {
                if key.delete_value(&name).is_ok() {
                    count += 1;
                }
            }
        }
    }
    if let Some(programs) = std::env::var_os("APPDATA") {
        count += clean_dir_children(
            &PathBuf::from(programs).join("Microsoft\\Windows\\Start Menu\\Programs\\Startup"),
        );
    }
    if let Some(programs) = std::env::var_os("ProgramData") {
        count += clean_dir_children(
            &PathBuf::from(programs).join("Microsoft\\Windows\\Start Menu\\Programs\\StartUp"),
        );
    }
    Ok(format!("Removed {count} startup entries"))
}

fn restart_firmware() -> Result<String, String> {
    let status = Command::new("shutdown")
        .args(["/r", "/fw", "/t", "0"])
        .status()
        .map_err(|e| e.to_string())?;
    if status.success() {
        Ok("Restarting into firmware settings".into())
    } else {
        Err("This PC can't restart into its firmware settings".into())
    }
}

fn clean_amd_cache() -> Result<String, String> {
    let mut count = 0;
    if let Some(local) = std::env::var_os("LOCALAPPDATA") {
        let local = PathBuf::from(local);
        for dir in ["AMD\\DxCache", "AMD\\GLCache", "AMD\\VkCache", "D3DSCache"] {
            if remove_path(&local.join(dir)) {
                count += 1;
            }
        }
    }
    Ok(format!("Cleaned {count} cache folders"))
}

fn wildcard_match(pattern: &str, text: &str) -> bool {
    let pattern = pattern.to_ascii_lowercase();
    let text = text.to_ascii_lowercase();
    if let Some((prefix, suffix)) = pattern.split_once('*') {
        text.starts_with(prefix) && text.ends_with(suffix)
    } else {
        text == pattern
    }
}

fn find_file(dir: &Path, filter: &str, depth: usize) -> Option<PathBuf> {
    if depth == 0 {
        return None;
    }
    let entries = std::fs::read_dir(dir).ok()?;
    let mut dirs = Vec::new();
    for entry in entries.flatten() {
        let path = entry.path();
        if path.is_file() {
            if let Some(name) = path.file_name().and_then(|n| n.to_str()) {
                if wildcard_match(filter, name) {
                    return Some(path);
                }
            }
        } else if path.is_dir() {
            dirs.push(path);
        }
    }
    for child in dirs {
        if let Some(found) = find_file(&child, filter, depth - 1) {
            return Some(found);
        }
    }
    None
}

fn locate_tool_exe(filter: &str) -> Option<PathBuf> {
    let mut roots = Vec::new();
    if let Some(local) = std::env::var_os("LOCALAPPDATA") {
        roots.push(PathBuf::from(local).join("Microsoft\\WinGet"));
    }
    if let Some(program_files) = std::env::var_os("ProgramFiles") {
        roots.push(PathBuf::from(program_files).join("WinGet"));
    }
    if let Some(x86) = std::env::var_os("ProgramFiles(x86)") {
        roots.push(PathBuf::from(x86));
    }
    for root in roots {
        if let Some(found) = find_file(&root, filter, 6) {
            return Some(found);
        }
    }
    None
}

fn run_winget_tool(tool: &WingetTool) -> Result<String, String> {
    if let Some(exe) = locate_tool_exe(&tool.exe) {
        let status = Command::new(&exe).spawn().map_err(|e| e.to_string())?;
        let _ = status.id();
        return Ok(format!("Opened {}", tool.id));
    }
    let status = Command::new("winget")
        .args([
            "install",
            "--id",
            &tool.id,
            "--exact",
            "--silent",
            "--accept-package-agreements",
            "--accept-source-agreements",
        ])
        .status()
        .map_err(|e| format!("winget: {e}"))?;
    if !status.success() {
        return Err(format!("winget could not install {}", tool.id));
    }
    if let Some(exe) = locate_tool_exe(&tool.exe) {
        Command::new(&exe).spawn().map_err(|e| e.to_string())?;
        Ok(format!("Installed and opened {}", tool.id))
    } else {
        Ok(format!("Installed {}", tool.id))
    }
}

impl Actions {
    pub fn load() -> Self {
        let file: ActionsFile = serde_json::from_str(include_str!("../data/actions.json"))
            .expect("actions.json is not valid");
        Self {
            opens: file.opens,
            winget: file.winget,
        }
    }

    pub fn run(&self, id: &str) -> Result<String, String> {
        if let Some(result) = crate::native_customize::run_action(id) {
            return result;
        }
        if let Some(result) = crate::native_advanced::run_action(id) {
            return result;
        }
        if let Some(result) = crate::native_tools::run_action(id) {
            return result;
        }
        if crate::apps::handles(id) {
            return crate::apps::run(id);
        }
        if let Some(targets) = self.opens.get(id) {
            for target in targets {
                open_target(&target.target, &target.args)?;
            }
            return Ok(if targets.len() == 1 {
                "Opened".into()
            } else {
                "Opened".into()
            });
        }
        if let Some(tool) = self.winget.get(id) {
            return run_winget_tool(tool);
        }
        match id {
            "security-open-core-isolation" => {
                open_target("msinfo32", &[])?;
                open_target("windowsdefender://coreisolation/", &[])?;
                Ok("Opened".into())
            }
            "oneclick-restore-point" => {
                crate::restore::create("AkariOS setup")?;
                Ok("Restore point created".into())
            }
            "tools-restart-to-bios" => restart_firmware(),
            "cleanup-temp-files" | "performance-clean-temp" => clean_temp(),
            "cleanup-nvidia-shader-cache" => clean_nvidia_shader_cache(),
            "cleanup-windows-old" => clean_windows_old(),
            "cleanup-event-logs" => clear_event_logs(),
            "cleanup-windows-logs" => clean_windows_logs(),
            "oneclick-startup-cleanup" => startup_cleanup(),
            "tools-fix-network" => {
                for args in [&["winsock", "reset"][..], &["int", "ip", "reset"][..]] {
                    let _ = Command::new("netsh").args(args).status();
                }
                Ok("Network reset; restart Windows to finish".into())
            }
            "tools-fix-winget" => {
                let _ = Command::new("winget")
                    .args([
                        "install",
                        "--id",
                        "Microsoft.AppInstaller",
                        "--source",
                        "winget",
                        "--exact",
                        "--silent",
                        "--accept-package-agreements",
                        "--accept-source-agreements",
                    ])
                    .status();
                Ok("App Installer reinstalled".into())
            }
            "tools-update-apps" => {
                let status = Command::new("winget")
                    .args(["upgrade", "--all", "--include-unknown", "--accept-package-agreements", "--accept-source-agreements"])
                    .status()
                    .map_err(|e| e.to_string())?;
                if status.success() {
                    Ok("Apps updated".into())
                } else {
                    Err("winget could not update the apps".into())
                }
            }
            "tools-component-cleanup" => {
                let status = Command::new("dism")
                    .args(["/Online", "/Cleanup-Image", "/StartComponentCleanup", "/ResetBase", "/NoRestart"])
                    .status()
                    .map_err(|e| e.to_string())?;
                if status.success() {
                    Ok("Component store cleaned".into())
                } else {
                    Err("DISM component cleanup failed".into())
                }
            }
            "cleanup-disk-cleanup" => {
                let _ = Command::new("cleanmgr").args(["/d", "C:"]).spawn();
                Ok("Disk Cleanup opened".into())
            }
            "performance-bitlocker-off" => {
                let drive = std::env::var("SystemDrive").unwrap_or_else(|_| "C:".into());
                let result = Command::new("manage-bde")
                    .args(["-off", &drive])
                    .creation_flags(CREATE_NO_WINDOW)
                    .status();
                match result {
                    Ok(status) if status.success() => Ok("Decrypting BitLocker drives".into()),
                    _ => Ok("BitLocker is not on this edition of Windows".into()),
                }
            }
            "tools-gaming-repair" => {
                let _ = Command::new("wsreset").arg("-i").spawn();
                Ok("Repairing Gaming Services".into())
            }
            _ => Err("Not native yet".into()),
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn every_catalog_tweak_has_a_native_handler() {
        let catalog: serde_json::Value = serde_json::from_str(include_str!("../data/catalog.json")).unwrap();
        let registry = crate::registry::NativeRegistry::load();
        let actions = Actions::load();
        let sources = concat!(
            include_str!("action.rs"),
            include_str!("native_choice.rs"),
            include_str!("native_more.rs"),
            include_str!("native_customize.rs"),
            include_str!("native_graphics.rs"),
            include_str!("native_advanced.rs"),
            include_str!("native_tools.rs"),
            include_str!("apps.rs"),
        );
        let mut missing = Vec::new();
        for t in catalog["tweaks"].as_array().unwrap() {
            let id = t["id"].as_str().unwrap();
            let section = t["section"].as_str().unwrap_or("");
            let kind = t["kind"].as_str().unwrap_or("");
            let handled = registry.has(id)
                || crate::apps::handles(id)
                || actions.opens.contains_key(id)
                || actions.winget.contains_key(id)
                || (section == "Apps" && matches!(id, "appx" | "capability" | "feature" | "store"))
                || (kind == "Action" && sources.contains(&format!("\"{id}\"")));
            if !handled {
                missing.push(id.to_string());
            }
        }
        assert!(missing.is_empty(), "catalog tweaks without a native handler: {missing:?}");
    }
}
