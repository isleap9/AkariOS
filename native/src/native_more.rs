// The remaining native Optimize Toggles and Choices (device/power settings, update modes, IPv4-only, ...).

use std::collections::HashSet;
use std::os::windows::process::CommandExt;
use std::time::{SystemTime, UNIX_EPOCH};
use winreg::enums::*;
use winreg::{RegKey, RegValue};

const CREATE_NO_WINDOW: u32 = 0x08000000;

fn root(hkcu: bool) -> RegKey {
    if hkcu {
        RegKey::predef(HKEY_CURRENT_USER)
    } else {
        RegKey::predef(HKEY_LOCAL_MACHINE)
    }
}

fn read_dword(hkcu: bool, path: &str, name: &str) -> Option<u32> {
    root(hkcu).open_subkey(path).ok()?.get_value::<u32, _>(name).ok()
}

fn write_dword(hkcu: bool, path: &str, name: &str, value: u32) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_value(name, &value).map_err(|e| format!("{path}: {e}"))
}

fn delete_value(hkcu: bool, path: &str, name: &str) -> Result<(), String> {
    if let Ok(key) = root(hkcu).open_subkey_with_flags(path, KEY_SET_VALUE) {
        match key.delete_value(name) {
            Ok(_) => {}
            Err(err) if err.kind() == std::io::ErrorKind::NotFound => {}
            Err(err) => return Err(format!("{path}\\{name}: {err}")),
        }
    }
    Ok(())
}

fn read_string(hkcu: bool, path: &str, name: &str) -> Option<String> {
    root(hkcu).open_subkey(path).ok()?.get_value::<String, _>(name).ok()
}

fn write_string(hkcu: bool, path: &str, name: &str, value: &str) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_value(name, &value.to_string()).map_err(|e| format!("{path}: {e}"))
}

fn key_exists(hkcu: bool, path: &str) -> bool {
    root(hkcu).open_subkey(path).is_ok()
}

fn delete_tree_quiet(hkcu: bool, path: &str) {
    let hive = root(hkcu);
    if hive.open_subkey(path).is_ok() {
        let _ = hive.delete_subkey_all(path);
    }
}

fn enum_subkeys(hkcu: bool, path: &str) -> Vec<String> {
    let mut names = Vec::new();
    if let Ok(key) = root(hkcu).open_subkey(path) {
        for name in key.enum_keys().flatten() {
            names.push(name);
        }
    }
    names
}

fn walk_named_keys(hive: &RegKey, path: &str, target: &str, out: &mut Vec<String>, depth: usize) {
    if depth > 14 {
        return;
    }
    let Ok(key) = hive.open_subkey(path) else {
        return;
    };
    for child in key.enum_keys().flatten() {
        let child_path = format!("{path}\\{child}");
        if child.eq_ignore_ascii_case(target) {
            out.push(child_path.clone());
        }
        walk_named_keys(hive, &child_path, target, out, depth + 1);
    }
}

fn collect_named_keys(base: &str, target: &str) -> Vec<String> {
    let mut out = Vec::new();
    let hive = root(false);
    for branch in base.split('|') {
        walk_named_keys(&hive, branch, target, &mut out, 0);
    }
    out
}

fn write_binary_zero(path: &str, name: &str) -> Result<(), String> {
    let (key, _) = root(false).create_subkey(path).map_err(|e| e.to_string())?;
    key.set_raw_value(
        name,
        &RegValue {
            bytes: vec![0u8].into(),
            vtype: REG_BINARY,
        },
    )
    .map_err(|e| e.to_string())
}

fn string_value_nonempty(key: &RegKey, name: &str) -> bool {
    if let Ok(text) = key.get_value::<String, _>(name) {
        return !text.is_empty();
    }
    if let Ok(list) = key.get_value::<Vec<String>, _>(name) {
        return !list.is_empty();
    }
    false
}

// ---- Gaming / Network / Performance toggles ----

const MONITOR_STORE: &str = "SYSTEM\\CurrentControlSet\\Control\\GraphicsDrivers\\MonitorDataStore";

fn auto_color_state() -> crate::registry::State {
    use crate::registry::State;
    let subs = enum_subkeys(false, MONITOR_STORE);
    if subs.is_empty() {
        return State::Default;
    }
    let values: Vec<Option<u32>> = subs
        .iter()
        .map(|s| read_dword(false, &format!("{MONITOR_STORE}\\{s}"), "AutoColorManagementEnabled"))
        .collect();
    if values.iter().all(|v| *v == Some(1)) {
        State::Optimized
    } else if values.iter().all(|v| v.is_none()) {
        State::Default
    } else {
        State::Custom
    }
}

fn auto_color_apply(apply: bool) -> Result<(), String> {
    for sub in enum_subkeys(false, MONITOR_STORE) {
        let path = format!("{MONITOR_STORE}\\{sub}");
        if apply {
            write_dword(false, &path, "AutoColorManagementEnabled", 1)?;
        } else {
            delete_value(false, &path, "AutoColorManagementEnabled")?;
        }
    }
    Ok(())
}

fn nvidia_fts_key() -> &'static str {
    if key_exists(false, "SYSTEM\\CurrentControlSet\\Services\\nvlddmkm\\Parameters\\FTS") {
        "SYSTEM\\CurrentControlSet\\Services\\nvlddmkm\\Parameters\\FTS"
    } else {
        "SYSTEM\\CurrentControlSet\\Services\\nvlddmkm\\FTS"
    }
}

const PRESENCE_WRITER: &str = "SOFTWARE\\Microsoft\\WindowsRuntime\\ActivatableClassId\\Windows.Gaming.GameBar.PresenceServer.Internal.PresenceWriter";
const SR_POLICY: &str = "SOFTWARE\\Policies\\Microsoft\\Windows NT\\SystemRestore";
const SR_CURRENT: &str = "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore";

const RAZER_ASUS_HOSTS: &[&str] = &[
    "synapse3ui-common.razerzone.com",
    "bespoke-analytics.razerapi.com",
    "discovery.razerapi.com",
    "manifest.razerapi.com",
    "cdn.razersynapse.com",
    "assets.razerzone.com",
    "assets2.razerzone.com",
    "deals-assets-cdn.razerzone.com",
    "synapse-3-webservice.razerzone.com",
    "albedozero.razerapi.com",
    "gms.razersynapse.com",
    "fs.razersynapse.com",
    "id.razer.com",
    "liveupdate01s.asus.com",
    "asusactivateservice.azurewebsites.net",
    "rog-live-service.asus.com",
    "dlcdn-rogboxbu1.asus.com",
    "dlcdn-rogboxbu2.asus.com",
    "mymessage.asus.com",
    "gaming-config.asus.com",
    "rog-content-platform.asus.com",
    "nomos.asus.com",
    "dlcdnrog.asus.com",
    "account.asus.com",
];

fn hosts_path() -> std::path::PathBuf {
    let root = std::env::var_os("SystemRoot")
        .map(std::path::PathBuf::from)
        .unwrap_or_else(|| std::path::PathBuf::from("C:\\Windows"));
    root.join("System32").join("drivers").join("etc").join("hosts")
}

fn hosts_lines() -> Vec<String> {
    std::fs::read_to_string(hosts_path())
        .unwrap_or_default()
        .lines()
        .map(String::from)
        .collect()
}

fn hosts_block() -> Option<Vec<String>> {
    let lines = hosts_lines();
    let start = lines.iter().position(|l| l == "# AkariOS razer-asus start")?;
    let end = lines.iter().position(|l| l == "# AkariOS razer-asus end")?;
    if end < start {
        return None;
    }
    Some(lines[start + 1..end].to_vec())
}

fn set_hosts_block(lines: Option<&[String]>) -> Result<(), String> {
    let mut all = hosts_lines();
    if let (Some(s), Some(e)) = (
        all.iter().position(|l| l == "# AkariOS razer-asus start"),
        all.iter().position(|l| l == "# AkariOS razer-asus end"),
    ) {
        if e >= s {
            let mut kept: Vec<String> = all[..s].to_vec();
            kept.extend_from_slice(&all[e + 1..]);
            all = kept;
        }
    }
    if let Some(new_lines) = lines {
        all.push("# AkariOS razer-asus start".into());
        all.extend(new_lines.iter().cloned());
        all.push("# AkariOS razer-asus end".into());
    }
    let mut text = all.join("\r\n");
    text.push_str("\r\n");
    let path = hosts_path();
    if let Some(dir) = path.parent() {
        let _ = std::fs::create_dir_all(dir);
    }
    std::fs::write(&path, text).map_err(|e| format!("hosts: {e}"))?;
    let _ = std::process::Command::new("ipconfig")
        .arg("/flushdns")
        .creation_flags(CREATE_NO_WINDOW)
        .status();
    Ok(())
}

fn expected_razer_lines() -> Vec<String> {
    RAZER_ASUS_HOSTS.iter().map(|h| format!("0.0.0.0 {h}")).collect()
}

fn razer_state() -> crate::registry::State {
    use crate::registry::State;
    match hosts_block() {
        None => State::Default,
        Some(lines) => {
            if lines == expected_razer_lines() {
                State::Optimized
            } else {
                State::Custom
            }
        }
    }
}

fn nagle_keys() -> Vec<String> {
    let base = "SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces";
    let mut out = Vec::new();
    for sub in enum_subkeys(false, base) {
        let path = format!("{base}\\{sub}");
        if let Ok(key) = root(false).open_subkey(&path) {
            if string_value_nonempty(&key, "DhcpIPAddress") || string_value_nonempty(&key, "IPAddress") {
                out.push(path);
            }
        }
    }
    out
}

fn nagle_state() -> crate::registry::State {
    use crate::registry::State;
    let keys = nagle_keys();
    if keys.is_empty() {
        return State::Default;
    }
    let all = keys.iter().all(|p| {
        read_dword(false, p, "TcpAckFrequency") == Some(1) && read_dword(false, p, "TCPNoDelay") == Some(1)
    });
    if all { State::Optimized } else { State::Default }
}

fn nagle_apply(apply: bool) -> Result<(), String> {
    for path in nagle_keys() {
        for name in ["TcpAckFrequency", "TCPNoDelay"] {
            if apply {
                write_dword(false, &path, name, 1)?;
            } else {
                delete_value(false, &path, name)?;
            }
        }
    }
    Ok(())
}

fn write_cache_keys() -> Vec<String> {
    collect_named_keys(
        "SYSTEM\\ControlSet001\\Enum\\SCSI|SYSTEM\\ControlSet001\\Enum\\NVME",
        "Device Parameters",
    )
}

fn write_cache_state() -> crate::registry::State {
    use crate::registry::State;
    let keys = write_cache_keys();
    if keys.is_empty() {
        return State::Default;
    }
    let vals: Vec<bool> = keys
        .iter()
        .map(|k| read_dword(false, &format!("{k}\\Disk"), "CacheIsPowerProtected") == Some(1))
        .collect();
    let on = vals.iter().filter(|v| **v).count();
    if on == vals.len() { State::Optimized } else if on == 0 { State::Default } else { State::Custom }
}

fn write_cache_apply(apply: bool) -> Result<(), String> {
    for k in write_cache_keys() {
        let disk = format!("{k}\\Disk");
        if apply {
            write_dword(false, &disk, "CacheIsPowerProtected", 1)?;
        } else {
            delete_value(false, &disk, "CacheIsPowerProtected")?;
        }
    }
    Ok(())
}

fn device_power_keys() -> Vec<String> {
    collect_named_keys(
        "SYSTEM\\ControlSet001\\Enum\\ACPI|SYSTEM\\ControlSet001\\Enum\\HID|SYSTEM\\ControlSet001\\Enum\\PCI|SYSTEM\\ControlSet001\\Enum\\USB",
        "Device Parameters",
    )
}

fn device_wdf_keys() -> Vec<String> {
    collect_named_keys(
        "SYSTEM\\ControlSet001\\Enum\\ACPI|SYSTEM\\ControlSet001\\Enum\\HID|SYSTEM\\ControlSet001\\Enum\\PCI|SYSTEM\\ControlSet001\\Enum\\USB",
        "WDF",
    )
}

fn device_power_state() -> crate::registry::State {
    use crate::registry::State;
    let keys = device_power_keys();
    if keys.is_empty() {
        return State::Default;
    }
    let off = keys
        .iter()
        .filter(|k| read_dword(false, k, "WaitWakeEnabled") == Some(0))
        .count();
    if off == keys.len() { State::Optimized } else if off == 0 { State::Default } else { State::Custom }
}

fn device_power_apply(apply: bool) -> Result<(), String> {
    if apply {
        for k in device_power_keys() {
            let _ = write_dword(false, &k, "EnhancedPowerManagementEnabled", 0);
            let _ = write_binary_zero(&k, "SelectiveSuspendEnabled");
            let _ = write_dword(false, &k, "SelectiveSuspendOn", 0);
            let _ = write_dword(false, &k, "WaitWakeEnabled", 0);
        }
        for k in device_wdf_keys() {
            let _ = write_dword(false, &k, "IdleInWorkingState", 0);
        }
    } else {
        for k in device_power_keys() {
            for name in [
                "EnhancedPowerManagementEnabled",
                "SelectiveSuspendEnabled",
                "SeleactiveSuspendEnabled",
                "SelectiveSuspendOn",
                "WaitWakeEnabled",
            ] {
                let _ = delete_value(false, &k, name);
            }
        }
        for k in device_wdf_keys() {
            let _ = delete_value(false, &k, "IdleInWorkingState");
        }
    }
    Ok(())
}

const NET_CLASS: &str = "SYSTEM\\ControlSet001\\Control\\Class\\{4d36e972-e325-11ce-bfc1-08002be10318}";
const NIC_SETTINGS: &[&str] = &[
    "AdvancedEEE",
    "*EEE",
    "EEELinkAdvertisement",
    "SipsEnabled",
    "ULPMode",
    "GigaLite",
    "EnableGreenEthernet",
    "PowerSavingMode",
    "S5WakeOnLan",
    "*WakeOnMagicPacket",
    "*ModernStandbyWoLMagicPacket",
    "*WakeOnPattern",
    "WakeOnLink",
];

fn nic_keys() -> Vec<String> {
    enum_subkeys(false, NET_CLASS)
        .into_iter()
        .filter(|s| s.len() == 4 && s.chars().all(|c| c.is_ascii_digit()))
        .map(|s| format!("{NET_CLASS}\\{s}"))
        .collect()
}

fn nic_power_state() -> crate::registry::State {
    use crate::registry::State;
    let keys = nic_keys();
    if keys.is_empty() {
        return State::Default;
    }
    let off = keys
        .iter()
        .filter(|k| read_dword(false, k, "PnPCapabilities") == Some(24))
        .count();
    if off == keys.len() { State::Optimized } else if off == 0 { State::Default } else { State::Custom }
}

fn nic_power_apply(apply: bool) -> Result<(), String> {
    for k in nic_keys() {
        if apply {
            let _ = write_dword(false, &k, "PnPCapabilities", 24);
            for name in NIC_SETTINGS {
                let _ = write_string(false, &k, name, "0");
            }
        } else {
            let _ = delete_value(false, &k, "PnPCapabilities");
            for name in NIC_SETTINGS {
                let _ = delete_value(false, &k, name);
            }
        }
    }
    Ok(())
}


// ---- Logitech Download Assistant deny rule ----

fn logitech_dir() -> std::path::PathBuf {
    std::env::var_os("ProgramFiles")
        .map(std::path::PathBuf::from)
        .unwrap_or_else(|| std::path::PathBuf::from("C:\\Program Files"))
        .join("LogiDownloadAssistant")
}

fn logitech_deny_mask() -> u32 {
    use std::ffi::c_void;
    use windows::core::PCWSTR;
    use windows::Win32::Foundation::{LocalFree, HLOCAL};
    use windows::Win32::Security::Authorization::{
        ConvertStringSidToSidW, GetExplicitEntriesFromAclW, GetNamedSecurityInfoW, DENY_ACCESS,
        EXPLICIT_ACCESS_W, SE_FILE_OBJECT,
    };
    use windows::Win32::Security::{EqualSid, ACL, DACL_SECURITY_INFORMATION, PSECURITY_DESCRIPTOR, PSID};
    let path = logitech_dir();
    if !path.exists() {
        return 0;
    }
    let wide: Vec<u16> = path.as_os_str().to_string_lossy().encode_utf16().chain(std::iter::once(0)).collect();
    let sid_text: Vec<u16> = "S-1-1-0".encode_utf16().chain(std::iter::once(0)).collect();
    unsafe {
        let mut sd = PSECURITY_DESCRIPTOR::default();
        let mut dacl: *mut ACL = std::ptr::null_mut();
        let err = GetNamedSecurityInfoW(
            PCWSTR(wide.as_ptr()),
            SE_FILE_OBJECT,
            DACL_SECURITY_INFORMATION,
            None,
            None,
            Some(&mut dacl),
            None,
            &mut sd,
        );
        if err.0 != 0 || dacl.is_null() {
            return 0;
        }
        let mut everyone = PSID::default();
        if ConvertStringSidToSidW(PCWSTR(sid_text.as_ptr()), &mut everyone).is_err() {
            let _ = LocalFree(Some(HLOCAL(sd.0)));
            return 0;
        }
        let mut count = 0u32;
        let mut entries: *mut EXPLICIT_ACCESS_W = std::ptr::null_mut();
        let err2 = GetExplicitEntriesFromAclW(dacl, &mut count, &mut entries);
        let mut mask = 0u32;
        if err2.0 == 0 && !entries.is_null() {
            let list = std::slice::from_raw_parts(entries, count as usize);
            for entry in list {
                if entry.grfAccessMode == DENY_ACCESS {
                    let trustee = PSID(entry.Trustee.ptstrName.0 as *mut c_void);
                    if EqualSid(trustee, everyone).is_ok() {
                        mask |= entry.grfAccessPermissions;
                    }
                }
            }
            let _ = LocalFree(Some(HLOCAL(entries as *mut c_void)));
        }
        let _ = LocalFree(Some(HLOCAL(everyone.0)));
        let _ = LocalFree(Some(HLOCAL(sd.0)));
        mask
    }
}

fn logitech_state() -> crate::registry::State {
    use crate::registry::State;
    let r = logitech_deny_mask();
    if (r & 278) == 278 {
        State::Optimized
    } else if r == 0 {
        State::Default
    } else {
        State::Custom
    }
}

fn logitech_apply(apply: bool) -> Result<(), String> {
    let path = logitech_dir();
    if apply {
        let _ = std::process::Command::new("taskkill")
            .args(["/F", "/IM", "logi_download_assistant.exe"])
            .creation_flags(CREATE_NO_WINDOW)
            .status();
        if path.exists() {
            if let Ok(entries) = std::fs::read_dir(&path) {
                for entry in entries.flatten() {
                    let p = entry.path();
                    let _ = if p.is_dir() { std::fs::remove_dir_all(&p) } else { std::fs::remove_file(&p) };
                }
            }
        } else {
            std::fs::create_dir_all(&path).map_err(|e| e.to_string())?;
        }
        let status = std::process::Command::new("icacls")
            .args([
                path.to_string_lossy().as_ref(),
                "/deny",
                "*S-1-1-0:(W)",
            ])
            .creation_flags(CREATE_NO_WINDOW)
            .status()
            .map_err(|e| e.to_string())?;
        if !status.success() {
            return Err("icacls could not lock the folder".into());
        }
    } else if path.exists() {
        let _ = std::process::Command::new("icacls")
            .args([path.to_string_lossy().as_ref(), "/remove:d", "*S-1-1-0"])
            .creation_flags(CREATE_NO_WINDOW)
            .status();
    }
    Ok(())
}

// ---- Power / Update toggles ----

const POWER_SCHEMES: &str = "SYSTEM\\CurrentControlSet\\Control\\Power\\User\\PowerSchemes";
const OVERLAY_MAX: &str = "ded574b5-45a0-4f42-8737-46345c09c238";
const OVERLAY_ZERO: &str = "00000000-0000-0000-0000-000000000000";
const BALANCED_GUID: &str = "381b4222-f694-41f0-9685-ff5bb260df2e";
const ULTIMATE_GUID: &str = "e9a42b02-d5df-448d-aa00-03f14749eb61";

fn power_mode_state() -> crate::registry::State {
    use crate::registry::State;
    match read_string(false, POWER_SCHEMES, "ActiveOverlayAcPowerScheme") {
        Some(v) if v.eq_ignore_ascii_case(OVERLAY_MAX) => State::Optimized,
        None => State::Default,
        Some(v) if v.eq_ignore_ascii_case(OVERLAY_ZERO) || v.is_empty() => State::Default,
        _ => State::Custom,
    }
}

fn power_mode_apply(apply: bool) -> Result<(), String> {
    if apply {
        let _ = crate::registry::run_capture("powercfg", &["/overlaysetactive", "OVERLAY_SCHEME_MAX"]);
        for name in ["ActiveOverlayAcPowerScheme", "ActiveOverlayDcPowerScheme"] {
            write_string(false, POWER_SCHEMES, name, OVERLAY_MAX)?;
        }
    } else {
        let _ = crate::registry::run_capture("powercfg", &["/overlaysetactive", "OVERLAY_SCHEME_NONE"]);
        for name in ["ActiveOverlayAcPowerScheme", "ActiveOverlayDcPowerScheme"] {
            write_string(false, POWER_SCHEMES, name, OVERLAY_ZERO)?;
        }
    }
    Ok(())
}

fn power_signin_state() -> crate::registry::State {
    use crate::registry::State;
    let Ok((ac, dc)) = crate::registry::power_indexes("sub_none", "consolelock") else {
        return State::Default;
    };
    if ac == 0 && dc == 0 {
        State::Optimized
    } else if ac == 1 && dc == 1 {
        State::Default
    } else {
        State::Custom
    }
}

fn power_signin_apply(apply: bool) -> Result<(), String> {
    let v = if apply { 0 } else { 1 };
    crate::registry::set_power("sub_none", "consolelock", v, v)
}

const TIMER_SERVICE_NAME: &str = "Set Timer Resolution Service";

fn timer_resolution_state() -> crate::registry::State {
    use crate::registry::State;
    match crate::service::start_type(TIMER_SERVICE_NAME) {
        None => State::Default,
        Some(2) => State::Optimized,
        Some(_) => State::Custom,
    }
}

fn timer_resolution_apply(apply: bool) -> Result<(), String> {
    if apply {
        if crate::service::start_type(TIMER_SERVICE_NAME).is_some() {
            let _ = crate::service::delete(TIMER_SERVICE_NAME);
        }
        let exe = std::env::current_exe().map_err(|e| e.to_string())?;
        let bin = format!("\"{}\" --timer-service", exe.to_string_lossy());
        crate::service::create_auto(TIMER_SERVICE_NAME, &bin)?;
        let _ = crate::service::start(TIMER_SERVICE_NAME);
        write_dword(
            false,
            "SYSTEM\\CurrentControlSet\\Control\\Session Manager\\kernel",
            "GlobalTimerResolutionRequests",
            1,
        )?;
    } else {
        let _ = crate::service::delete(TIMER_SERVICE_NAME);
        delete_value(
            false,
            "SYSTEM\\CurrentControlSet\\Control\\Session Manager\\kernel",
            "GlobalTimerResolutionRequests",
        )?;
    }
    Ok(())
}

fn memory_compression_state() -> crate::registry::State {
    use crate::registry::State;
    match crate::wmi::memory_compression() {
        Ok(false) => State::Optimized,
        Ok(true) => State::Default,
        Err(_) => State::Custom,
    }
}

fn memory_compression_apply(apply: bool) -> Result<(), String> {
    crate::wmi::set_memory_compression(!apply)
}

const WU_POLICY: &str = "SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate";

fn prevent_upgrade_state() -> crate::registry::State {
    use crate::registry::State;
    let on = read_dword(false, WU_POLICY, "TargetReleaseVersion");
    let info = read_string(false, WU_POLICY, "TargetReleaseVersionInfo");
    let pv = read_string(false, WU_POLICY, "ProductVersion");
    if on == Some(1)
        && info.as_deref().map(|s| !s.is_empty()).unwrap_or(false)
        && pv.as_deref().map(|s| !s.is_empty()).unwrap_or(false)
    {
        State::Optimized
    } else if on.is_none() && info.is_none() && pv.is_none() {
        State::Default
    } else {
        State::Custom
    }
}

fn prevent_upgrade_apply(apply: bool) -> Result<(), String> {
    if apply {
        let version = read_string(false, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "DisplayVersion")
            .filter(|v| !v.is_empty())
            .ok_or_else(|| "this Windows does not say its version".to_string())?;
        let build = read_string(false, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "CurrentBuild")
            .and_then(|b| b.parse::<u32>().ok())
            .unwrap_or(22000);
        write_string(
            false,
            WU_POLICY,
            "ProductVersion",
            if build >= 22000 { "Windows 11" } else { "Windows 10" },
        )?;
        write_dword(false, WU_POLICY, "TargetReleaseVersion", 1)?;
        write_string(false, WU_POLICY, "TargetReleaseVersionInfo", &version)?;
    } else {
        delete_value(false, WU_POLICY, "ProductVersion")?;
        delete_value(false, WU_POLICY, "TargetReleaseVersion")?;
        delete_value(false, WU_POLICY, "TargetReleaseVersionInfo")?;
    }
    Ok(())
}

// ---- Update Choices ----

const WU_UX: &str = "SOFTWARE\\Microsoft\\WindowsUpdate\\UX\\Settings";
const WU_POLICY_NAMES: &[&str] = &[
    "WUServer",
    "WUStatusServer",
    "UpdateServiceUrlAlternate",
    "DoNotConnectToWindowsUpdateInternetLocations",
    "SetDisableUXWUAccess",
    "DeferFeatureUpdates",
    "DeferFeatureUpdatesPeriodInDays",
    "DeferQualityUpdates",
    "DeferQualityUpdatesPeriodInDays",
    "ExcludeUpdateClassifications",
];
const WU_UX_NAMES: &[&str] = &[
    "PauseFeatureUpdatesStartTime",
    "PauseFeatureUpdatesEndTime",
    "PauseQualityUpdatesStartTime",
    "PauseQualityUpdatesEndTime",
    "PauseUpdatesStartTime",
    "PauseUpdatesExpiryTime",
    "PausedQualityDate",
    "PausedFeatureDate",
    "PausedFeatureStatus",
    "PausedQualityStatus",
    "FlightSettingsMaxPauseDays",
    "BranchReadinessLevel",
    "DeferFeatureUpdates",
    "DeferFeatureUpdatesPeriodInDays",
    "DeferQualityUpdates",
    "DeferQualityUpdatesPeriodInDays",
];
const WU_AU_NAMES: &[&str] = &["NoAutoUpdate", "AUOptions", "UseWUServer"];
const WU_TASK_FOLDERS: &[&str] = &[
    "\\Microsoft\\Windows\\InstallService",
    "\\Microsoft\\Windows\\UpdateOrchestrator",
    "\\Microsoft\\Windows\\UpdateAssistant",
    "\\Microsoft\\Windows\\WaaSMedic",
    "\\Microsoft\\Windows\\WindowsUpdate",
];
const WU_SERVICES: &[(&str, u32)] = &[("wuauserv", 3), ("UsoSvc", 2), ("WaaSMedicSvc", 3)];

fn value_exists(hkcu: bool, path: &str, name: &str) -> bool {
    root(hkcu)
        .open_subkey(path)
        .ok()
        .and_then(|k| k.get_raw_value(name).ok())
        .is_some()
}

fn wu_policy_get_dword(subkey: &str, name: &str) -> Option<u32> {
    for hkcu in [false, true] {
        let path = if subkey.is_empty() {
            WU_POLICY.to_string()
        } else {
            format!("{WU_POLICY}\\{subkey}")
        };
        if let Some(v) = read_dword(hkcu, &path, name) {
            return Some(v);
        }
    }
    None
}

fn wu_policy_get_exists(subkey: &str, name: &str) -> bool {
    for hkcu in [false, true] {
        let path = if subkey.is_empty() {
            WU_POLICY.to_string()
        } else {
            format!("{WU_POLICY}\\{subkey}")
        };
        if value_exists(hkcu, &path, name) {
            return true;
        }
    }
    false
}

fn wu_policy_delete(subkey: &str, name: &str) {
    for hkcu in [false, true] {
        let path = if subkey.is_empty() {
            WU_POLICY.to_string()
        } else {
            format!("{WU_POLICY}\\{subkey}")
        };
        let _ = delete_value(hkcu, &path, name);
    }
}

fn wu_policy_set_dword(subkey: &str, name: &str, value: u32) -> Result<(), String> {
    for hkcu in [false, true] {
        let path = if subkey.is_empty() {
            WU_POLICY.to_string()
        } else {
            format!("{WU_POLICY}\\{subkey}")
        };
        write_dword(hkcu, &path, name, value)?;
    }
    Ok(())
}

fn wu_policy_set_string(subkey: &str, name: &str, value: &str) -> Result<(), String> {
    for hkcu in [false, true] {
        let path = if subkey.is_empty() {
            WU_POLICY.to_string()
        } else {
            format!("{WU_POLICY}\\{subkey}")
        };
        write_string(hkcu, &path, name, value)?;
    }
    Ok(())
}

fn update_mode_clean() -> bool {
    for name in WU_UX_NAMES {
        if value_exists(false, WU_UX, name) {
            return false;
        }
    }
    for name in WU_POLICY_NAMES {
        if wu_policy_get_exists("", name) {
            return false;
        }
    }
    for name in WU_AU_NAMES {
        if wu_policy_get_exists("AU", name) {
            return false;
        }
    }
    for (svc, _) in WU_SERVICES {
        if crate::registry::service_start(svc) == Some(4) {
            return false;
        }
    }
    true
}

fn now_utc_iso(offset_days: i64) -> String {
    let secs = SystemTime::now()
        .duration_since(UNIX_EPOCH)
        .map(|d| d.as_secs() as i64)
        .unwrap_or(0)
        + offset_days * 86400;
    let days = secs.div_euclid(86400);
    let rem = secs.rem_euclid(86400);
    let (y, m, d) = civil_from_days(days);
    format!(
        "{:04}-{:02}-{:02}T{:02}:{:02}:{:02}Z",
        y,
        m,
        d,
        rem / 3600,
        (rem % 3600) / 60,
        rem % 60
    )
}

fn civil_from_days(z: i64) -> (i64, i64, i64) {
    let z = z + 719468;
    let era = if z >= 0 { z } else { z - 146096 } / 146097;
    let doe = z - era * 146097;
    let yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
    let y = yoe + era * 400;
    let doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    let mp = (5 * doy + 2) / 153;
    let d = doy - (153 * mp + 2) / 5 + 1;
    let m = if mp < 10 { mp + 3 } else { mp - 9 };
    (if m <= 2 { y + 1 } else { y }, m, d)
}

fn days_from_civil(y: i64, m: i64, d: i64) -> i64 {
    let y = if m <= 2 { y - 1 } else { y };
    let era = if y >= 0 { y } else { y - 399 } / 400;
    let yoe = y - era * 400;
    let mp = if m > 2 { m - 3 } else { m + 9 };
    let doy = (153 * mp + 2) / 5 + d - 1;
    let doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    era * 146097 + doe - 719468
}

fn parse_utc_iso(text: &str) -> Option<i64> {
    let text = text.trim();
    let t = text.strip_suffix('Z').unwrap_or(text);
    let (date, time) = t.split_once('T')?;
    let mut dp = date.split('-');
    let y: i64 = dp.next()?.parse().ok()?;
    let mo: i64 = dp.next()?.parse().ok()?;
    let d: i64 = dp.next()?.parse().ok()?;
    let mut tp = time.split(':');
    let h: i64 = tp.next()?.parse().ok()?;
    let mi: i64 = tp.next()?.parse().ok()?;
    let s: i64 = tp.next().unwrap_or("0").parse().ok()?;
    Some(days_from_civil(y, mo, d) * 86400 + h * 3600 + mi * 60 + s)
}

fn update_mode_value() -> Option<String> {
    let disabled = WU_SERVICES
        .iter()
        .filter(|(name, _)| crate::registry::service_start(name) == Some(4))
        .count();
    if disabled == WU_SERVICES.len() {
        return Some("Off".into());
    }
    if disabled > 0 {
        return None;
    }
    let mut expired_pause = false;
    if let Some(end) = read_string(false, WU_UX, "PauseUpdatesExpiryTime").filter(|s| !s.is_empty()) {
        let now = SystemTime::now()
            .duration_since(UNIX_EPOCH)
            .map(|d| d.as_secs() as i64)
            .unwrap_or(0);
        if parse_utc_iso(&end).map(|ts| ts > now).unwrap_or(false) {
            return Some("Paused".into());
        }
        expired_pause = true;
    }
    let au = wu_policy_get_dword("AU", "AUOptions");
    let defer = read_dword(false, WU_UX, "DeferFeatureUpdates");
    if au == Some(2) && defer == Some(1) {
        let feat_days = read_dword(false, WU_UX, "DeferFeatureUpdatesPeriodInDays");
        let qual = read_dword(false, WU_UX, "DeferQualityUpdates");
        let qual_days = read_dword(false, WU_UX, "DeferQualityUpdatesPeriodInDays");
        let branch = read_dword(false, WU_UX, "BranchReadinessLevel");
        if feat_days == Some(365) && qual == Some(1) && qual_days == Some(7) && branch == Some(20) {
            return Some("SecurityOnly".into());
        }
        return None;
    }
    if au == Some(2) {
        return Some("NotifyOnly".into());
    }
    if update_mode_clean() {
        return Some("Default".into());
    }
    if expired_pause
        && wu_policy_get_dword("", "DeferFeatureUpdates").is_none()
        && wu_policy_get_dword("", "DeferQualityUpdates").is_none()
        && defer.is_none()
    {
        return Some("Default".into());
    }
    None
}

fn update_mode_apply(raw: &str) -> Result<(), String> {
    if !matches!(raw, "Default" | "Paused" | "SecurityOnly" | "NotifyOnly" | "Off") {
        return Err(format!("unknown value '{raw}'"));
    }
    for name in WU_UX_NAMES {
        delete_value(false, WU_UX, name)?;
    }
    for name in WU_POLICY_NAMES {
        wu_policy_delete("", name);
    }
    for name in WU_AU_NAMES {
        wu_policy_delete("AU", name);
    }
    if raw == "Off" {
        for (svc, _) in WU_SERVICES {
            if crate::registry::service_start(svc).is_some() {
                let _ = crate::registry::set_service_start(svc, 4);
                let _ = crate::service::stop(svc);
            }
        }
        let _ = crate::tasks::set_folder_tasks_enabled(WU_TASK_FOLDERS, false);
        wu_policy_set_dword("", "DoNotConnectToWindowsUpdateInternetLocations", 1)?;
        wu_policy_set_string("", "UpdateServiceUrlAlternate", "http://127.0.0.1")?;
        wu_policy_set_string("", "WUServer", "http://127.0.0.1")?;
        wu_policy_set_string("", "WUStatusServer", "http://127.0.0.1")?;
        wu_policy_set_dword("", "SetDisableUXWUAccess", 1)?;
        wu_policy_set_dword("AU", "NoAutoUpdate", 1)?;
        wu_policy_set_dword("AU", "UseWUServer", 1)?;
        wu_policy_set_dword("AU", "AUOptions", 1)?;
        return Ok(());
    }
    let services_off = WU_SERVICES
        .iter()
        .any(|(name, _)| crate::registry::service_start(name) == Some(4));
    if services_off {
        for (svc, start) in WU_SERVICES {
            if crate::registry::service_start(svc).is_some() {
                let _ = crate::registry::set_service_start(svc, *start);
            }
        }
        let _ = crate::tasks::set_folder_tasks_enabled(WU_TASK_FOLDERS, true);
        for (svc, _) in WU_SERVICES {
            let _ = crate::service::start(svc);
        }
    }
    match raw {
        "Paused" => {
            let start = now_utc_iso(0);
            let end = now_utc_iso(365);
            for name in [
                "PauseFeatureUpdatesStartTime",
                "PauseQualityUpdatesStartTime",
                "PauseUpdatesStartTime",
                "PausedQualityDate",
                "PausedFeatureDate",
            ] {
                write_string(false, WU_UX, name, &start)?;
            }
            for name in ["PauseFeatureUpdatesEndTime", "PauseQualityUpdatesEndTime", "PauseUpdatesExpiryTime"] {
                write_string(false, WU_UX, name, &end)?;
            }
            write_dword(false, WU_UX, "PausedFeatureStatus", 1)?;
            write_dword(false, WU_UX, "PausedQualityStatus", 1)?;
            write_dword(false, WU_UX, "FlightSettingsMaxPauseDays", 365)?;
        }
        "SecurityOnly" => {
            wu_policy_set_dword("AU", "AUOptions", 2)?;
            write_dword(false, WU_UX, "BranchReadinessLevel", 20)?;
            write_dword(false, WU_UX, "DeferFeatureUpdates", 1)?;
            write_dword(false, WU_UX, "DeferFeatureUpdatesPeriodInDays", 365)?;
            write_dword(false, WU_UX, "DeferQualityUpdates", 1)?;
            write_dword(false, WU_UX, "DeferQualityUpdatesPeriodInDays", 7)?;
        }
        "NotifyOnly" => {
            wu_policy_set_dword("AU", "AUOptions", 2)?;
        }
        _ => {}
    }
    Ok(())
}

fn delivery_choice_value() -> Option<String> {
    const SVC: &str = "S-1-5-20\\Software\\Microsoft\\Windows\\CurrentVersion\\DeliveryOptimization\\Settings";
    const POL: &str = "SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization";
    let svc = RegKey::predef(HKEY_USERS)
        .open_subkey(SVC)
        .ok()
        .and_then(|k| k.get_value::<u32, _>("DownloadMode").ok());
    let pol = read_dword(false, POL, "DODownloadMode");
    match (svc, pol) {
        (None, None) => Some("Default".into()),
        (Some(a), Some(b)) if a == b => match a {
            1 => Some("LanOnly".into()),
            3 => Some("LanAndInternet".into()),
            99 => Some("Disabled".into()),
            _ => None,
        },
        _ => None,
    }
}

fn delivery_apply(raw: &str) -> Result<(), String> {
    const SVC: &str = "S-1-5-20\\Software\\Microsoft\\Windows\\CurrentVersion\\DeliveryOptimization\\Settings";
    const POL: &str = "SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization";
    if raw == "Default" {
        if let Ok(key) = RegKey::predef(HKEY_USERS).open_subkey_with_flags(SVC, KEY_SET_VALUE) {
            let _ = key.delete_value("DownloadMode");
        }
        delete_value(false, POL, "DODownloadMode")?;
        return Ok(());
    }
    let value = match raw {
        "LanOnly" => 1,
        "LanAndInternet" => 3,
        "Disabled" => 99,
        other => return Err(format!("unknown value '{other}'")),
    };
    let (key, _) = RegKey::predef(HKEY_USERS)
        .create_subkey(SVC)
        .map_err(|e| e.to_string())?;
    key.set_value("DownloadMode", &value).map_err(|e| e.to_string())?;
    write_dword(false, POL, "DODownloadMode", value)
}

fn notification_choice_value() -> Option<String> {
    let set = read_dword(false, WU_POLICY, "SetUpdateNotificationLevel");
    let lvl = read_dword(false, WU_POLICY, "UpdateNotificationLevel");
    match (set, lvl) {
        (None, None) => Some("All".into()),
        (Some(1), Some(1)) => Some("NoNotifications".into()),
        (Some(1), Some(2)) => Some("None".into()),
        _ => None,
    }
}

fn notification_apply(raw: &str) -> Result<(), String> {
    let hkcu_pol = "SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate";
    delete_value(true, hkcu_pol, "SetUpdateNotificationLevel")?;
    if raw == "All" {
        for name in [
            "SetUpdateNotificationLevel",
            "UpdateNotificationLevel",
            "NoUpdateNotificationsDuringActiveHours",
        ] {
            delete_value(false, WU_POLICY, name)?;
        }
        return Ok(());
    }
    let level = match raw {
        "NoNotifications" => 1,
        "None" => 2,
        other => return Err(format!("unknown value '{other}'")),
    };
    write_dword(false, WU_POLICY, "SetUpdateNotificationLevel", 1)?;
    write_dword(false, WU_POLICY, "UpdateNotificationLevel", level)?;
    write_dword(false, WU_POLICY, "NoUpdateNotificationsDuringActiveHours", 0)
}

// ---- Xbox controller protocol rows ----

const GAME_CLASSES: &str = "SOFTWARE\\Classes";

fn xbox_optimized() -> bool {
    if read_dword(true, "Software\\Microsoft\\GameBar", "UseNexusForGameBarEnabled") != Some(0)
        || read_dword(true, "Software\\Microsoft\\GameBar", "GamepadNexusChordEnabled") != Some(0)
    {
        return false;
    }
    let systray = "%SystemRoot%\\System32\\systray.exe";
    for p in ["ms-gamebar", "ms-gamingoverlay"] {
        let base = format!("{GAME_CLASSES}\\{p}");
        if read_string(false, &base, "NoOpenWith").as_deref() != Some("") {
            return false;
        }
        let cmd = format!("{base}\\shell\\open\\command");
        if read_string(false, &cmd, "(default)").as_deref() != Some(systray) || !key_exists(false, &cmd) {
            return false;
        }
    }
    let base = format!("{GAME_CLASSES}\\ms-gamebarservices");
    let cmd = format!("{base}\\shell\\open\\command");
    read_string(false, &base, "(default)").as_deref() == Some("URL:ms-gamebarservices")
        && read_string(false, &base, "URL Protocol").as_deref() == Some("")
        && read_string(false, &base, "NoOpenWith").as_deref() == Some("")
        && read_string(false, &cmd, "(default)").as_deref() == Some(systray)
        && key_exists(false, &base)
}

fn xbox_default() -> bool {
    if read_dword(true, "Software\\Microsoft\\GameBar", "UseNexusForGameBarEnabled").is_some()
        || read_dword(true, "Software\\Microsoft\\GameBar", "GamepadNexusChordEnabled").is_some()
    {
        return false;
    }
    for p in ["ms-gamebar", "ms-gamingoverlay", "ms-gamebarservices"] {
        let base = format!("{GAME_CLASSES}\\{p}");
        if key_exists(false, &base) {
            return false;
        }
    }
    true
}

fn xbox_apply(apply: bool) -> Result<(), String> {
    if apply {
        write_dword(true, "Software\\Microsoft\\GameBar", "UseNexusForGameBarEnabled", 0)?;
        write_dword(true, "Software\\Microsoft\\GameBar", "GamepadNexusChordEnabled", 0)?;
        let systray = "%SystemRoot%\\System32\\systray.exe";
        for p in ["ms-gamebar", "ms-gamingoverlay"] {
            let base = format!("{GAME_CLASSES}\\{p}");
            write_string(false, &base, "NoOpenWith", "")?;
            let cmd = format!("{base}\\shell\\open\\command");
            write_string(false, &cmd, "(default)", systray)?;
        }
        let base = format!("{GAME_CLASSES}\\ms-gamebarservices");
        write_string(false, &base, "(default)", "URL:ms-gamebarservices")?;
        write_string(false, &base, "URL Protocol", "")?;
        write_string(false, &base, "NoOpenWith", "")?;
        let cmd = format!("{base}\\shell\\open\\command");
        write_string(false, &cmd, "(default)", systray)?;
    } else {
        delete_value(true, "Software\\Microsoft\\GameBar", "UseNexusForGameBarEnabled")?;
        delete_value(true, "Software\\Microsoft\\GameBar", "GamepadNexusChordEnabled")?;
        for p in ["ms-gamebar", "ms-gamingoverlay"] {
            let base = format!("{GAME_CLASSES}\\{p}");
            delete_value(false, &base, "NoOpenWith")?;
            delete_tree_quiet(false, &format!("{base}\\shell\\open\\command"));
        }
        delete_tree_quiet(false, &format!("{GAME_CLASSES}\\ms-gamebarservices"));
    }
    Ok(())
}

// ---- Network IPv4-only through INetCfg COM ----

const CLSID_CNETCFG: windows::core::GUID = windows::core::GUID::from_u128(0x5b035261_40f9_11d1_aaec_00805fc1270e);

fn pwstr_text(ptr: windows::core::PWSTR) -> String {
    if ptr.0.is_null() {
        return String::new();
    }
    unsafe {
        let mut len = 0usize;
        while *ptr.0.add(len) != 0 {
            len += 1;
        }
        String::from_utf16_lossy(std::slice::from_raw_parts(ptr.0, len))
    }
}

fn visible_binding_paths(bindings: &windows::Win32::NetworkManagement::NetManagement::INetCfgComponentBindings) -> Vec<windows::Win32::NetworkManagement::NetManagement::INetCfgBindingPath> {
    use windows::Win32::NetworkManagement::NetManagement::{INetCfgBindingPath, IEnumNetCfgBindingPath};
    let mut out = Vec::new();
    unsafe {
        let mut enum_paths: Option<IEnumNetCfgBindingPath> = None;
        if bindings.EnumBindingPaths(2, Some(&mut enum_paths)).is_err() {
            return out;
        }
        let Some(enum_paths) = enum_paths else {
            return out;
        };
        loop {
            let mut item: [Option<INetCfgBindingPath>; 1] = [None];
            let _ = enum_paths.Next(&mut item, None);
            let Some(path) = item[0].take() else {
                break;
            };
            let mut token_ptr = windows::core::PWSTR::null();
            let _ = path.GetPathToken(Some(&mut token_ptr));
            let token = pwstr_text(token_ptr).to_ascii_lowercase();
            if !token.is_empty()
                && (token.contains("nonpnpnetworkinterface") || token.contains("root\\kdnic"))
            {
                continue;
            }
            out.push(path);
        }
    }
    out
}

fn netcfg_binding_states(component_id: &str) -> Result<Vec<bool>, String> {
    use windows::core::{Interface, PCWSTR};
    use windows::Win32::NetworkManagement::NetManagement::{
        INetCfg, INetCfgComponent, INetCfgComponentBindings,
    };
    use windows::Win32::System::Com::{CoCreateInstance, CoInitializeEx, CLSCTX_INPROC_SERVER, COINIT_APARTMENTTHREADED};
    let mut states = Vec::new();
    unsafe {
        let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
        let netcfg: INetCfg = CoCreateInstance(&CLSID_CNETCFG, None, CLSCTX_INPROC_SERVER)
            .map_err(|e| e.message())?;
        netcfg.Initialize(None).map_err(|e| e.message())?;
        let mut comp: Option<INetCfgComponent> = None;
        let id_w: Vec<u16> = component_id.encode_utf16().chain(std::iter::once(0)).collect();
        let _ = netcfg.FindComponent(PCWSTR(id_w.as_ptr()), Some(&mut comp));
        if let Some(comp) = comp {
            let bindings: INetCfgComponentBindings = comp.cast().map_err(|e: windows::core::Error| e.message())?;
            for path in visible_binding_paths(&bindings) {
                let raw = Interface::as_raw(&path);
                let vtable = *(raw as *const *const usize);
                let func: unsafe extern "system" fn(*mut std::ffi::c_void) -> i32 =
                    std::mem::transmute(*vtable.add(5));
                let hr = func(raw);
                states.push(hr == 0);
            }
        }
        let _ = netcfg.Uninitialize();
    }
    Ok(states)
}

fn ipv4_only_state() -> crate::registry::State {
    use crate::registry::State;
    match netcfg_binding_states("ms_tcpip6") {
        Ok(states) if states.is_empty() => State::Default,
        Ok(states) => {
            let on = states.iter().filter(|s| **s).count();
            if on == 0 {
                State::Optimized
            } else if on == states.len() {
                State::Default
            } else {
                State::Custom
            }
        }
        Err(_) => State::Default,
    }
}

fn netcfg_set_bindings(component_ids: &[&str], enable: bool) -> Result<(), String> {
    use windows::core::{Interface, PCWSTR};
    use windows::Win32::NetworkManagement::NetManagement::{
        INetCfg, INetCfgComponent, INetCfgComponentBindings, INetCfgLock,
    };
    use windows::Win32::System::Com::{CoCreateInstance, CoInitializeEx, CLSCTX_INPROC_SERVER, COINIT_APARTMENTTHREADED};
    unsafe {
        let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
        let netcfg: INetCfg = CoCreateInstance(&CLSID_CNETCFG, None, CLSCTX_INPROC_SERVER)
            .map_err(|e| e.message())?;
        netcfg.Initialize(None).map_err(|e| e.message())?;
        let lock: INetCfgLock = netcfg.cast().map_err(|e: windows::core::Error| e.message())?;
        let desc: Vec<u16> = "AkariOS".encode_utf16().chain(std::iter::once(0)).collect();
        lock.AcquireWriteLock(5000, PCWSTR(desc.as_ptr()), None)
            .map_err(|e| format!("network configuration lock: {}", e.message()))?;
        for id in component_ids {
            let mut comp: Option<INetCfgComponent> = None;
            let id_w: Vec<u16> = id.encode_utf16().chain(std::iter::once(0)).collect();
            let _ = netcfg.FindComponent(PCWSTR(id_w.as_ptr()), Some(&mut comp));
            let Some(comp) = comp else {
                continue;
            };
            let Ok(bindings) = comp.cast::<INetCfgComponentBindings>() else {
                continue;
            };
            for path in visible_binding_paths(&bindings) {
                let _ = path.Enable(enable);
            }
        }
        let apply_result = netcfg.Apply().map_err(|e| e.message());
        let _ = lock.ReleaseWriteLock();
        let _ = netcfg.Uninitialize();
        apply_result
    }
}

fn ipv4_only_apply(apply: bool) -> Result<(), String> {
    if apply {
        netcfg_set_bindings(
            &["ms_lldp", "ms_lltdio", "ms_implat", "ms_rspndr", "ms_tcpip6", "ms_server", "ms_msclient", "ms_pacer"],
            false,
        )
    } else {
        netcfg_set_bindings(
            &["ms_lldp", "ms_lltdio", "ms_implat", "ms_tcpip", "ms_rspndr", "ms_tcpip6", "ms_server", "ms_msclient", "ms_pacer"],
            true,
        )
    }
}

fn guids_in(line: &str) -> Option<String> {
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

fn power_ultimate_apply(apply: bool) -> Result<(), String> {
    if apply {
        let list = crate::registry::run_capture("powercfg", &["/list"]).unwrap_or_default();
        let mut plan = String::new();
        for line in list.lines() {
            if line.contains("(AkariOS Power Plan)") {
                if let Some(g) = guids_in(line) {
                    plan = g;
                    break;
                }
            }
        }
        if plan.is_empty() {
            let before: HashSet<String> = list.lines().filter_map(guids_in).collect();
            let out = crate::registry::run_capture("powercfg", &["/duplicatescheme", ULTIMATE_GUID])?;
            for line in out.lines() {
                if let Some(g) = guids_in(line) {
                    if g != ULTIMATE_GUID && !before.contains(&g) {
                        plan = g;
                        break;
                    }
                }
            }
            if plan.is_empty() {
                let again = crate::registry::run_capture("powercfg", &["/list"]).unwrap_or_default();
                for line in again.lines() {
                    if let Some(g) = guids_in(line) {
                        if !before.contains(&g) {
                            plan = g;
                            break;
                        }
                    }
                }
            }
        }
        if plan.is_empty() {
            return Err("Windows did not create the AkariOS Power Plan.".into());
        }
        let _ = crate::registry::run_capture(
            "powercfg",
            &[
                "/changename",
                &plan,
                "AkariOS Power Plan",
                "A copy of Windows Ultimate Performance.",
            ],
        );
        let _ = crate::registry::run_capture("powercfg", &["/setactive", &plan]);
        Ok(())
    } else {
        let list = crate::registry::run_capture("powercfg", &["/list"]).unwrap_or_default();
        for line in list.lines() {
            if line.contains("(AkariOS Power Plan)") {
                if let Some(g) = guids_in(line) {
                    let _ = crate::registry::run_capture("powercfg", &["/delete", &g]);
                }
            }
        }
        let _ = crate::registry::run_capture("powercfg", &["/setactive", BALANCED_GUID]);
        Ok(())
    }
}

// ---- Dispatcher for the remaining native Toggles / Choices ----

pub const EXTRA_TOGGLE_IDS: &[&str] = &[
    "gaming-auto-color-management",
    "nvidia-legacy-sharpen",
    "gaming-presence-writer-off",
    "gaming-system-restore",
    "gaming-xbox-controller-no-game-bar",
    "network-block-razer-asus",
    "network-ipv4-only",
    "network-no-nagle",
    "disable-memory-compression",
    "performance-timer-resolution",
    "performance-write-cache-flushing-off",
    "power-device-power-saving-off",
    "power-network-adapter-power-saving-off",
    "power-mode-best-performance",
    "power-no-sign-in-after-sleep",
    "power-ultimate-plan",
    "update-prevent-os-upgrade",
    "update-block-logitech-assistant",
];

pub const EXTRA_CHOICE_IDS: &[&str] = &["update-mode", "update-delivery-optimization", "update-notification-level"];

pub fn is_toggle(id: &str) -> bool {
    EXTRA_TOGGLE_IDS.contains(&id)
}

pub fn is_choice(id: &str) -> bool {
    EXTRA_CHOICE_IDS.contains(&id)
}

pub fn toggle_state(id: &str) -> Option<crate::registry::State> {
    use crate::registry::State;
    Some(match id {
        "gaming-auto-color-management" => auto_color_state(),
        "nvidia-legacy-sharpen" => match read_dword(false, nvidia_fts_key(), "EnableGR535") {
            Some(0) => State::Optimized,
            None => State::Default,
            Some(_) => State::Custom,
        },
        "gaming-presence-writer-off" => match read_dword(false, PRESENCE_WRITER, "ActivationType") {
            Some(0) => State::Optimized,
            Some(1) | None => State::Default,
            Some(_) => State::Custom,
        },
        "gaming-system-restore" => {
            if read_dword(false, SR_POLICY, "DisableSR") == Some(1) {
                State::Optimized
            } else {
                State::Default
            }
        }
        "gaming-xbox-controller-no-game-bar" => {
            if xbox_optimized() {
                State::Optimized
            } else if xbox_default() {
                State::Default
            } else {
                State::Custom
            }
        }
        "network-block-razer-asus" => razer_state(),
        "network-ipv4-only" => ipv4_only_state(),
        "network-no-nagle" => nagle_state(),
        "disable-memory-compression" => memory_compression_state(),
        "performance-timer-resolution" => timer_resolution_state(),
        "performance-write-cache-flushing-off" => write_cache_state(),
        "power-device-power-saving-off" => device_power_state(),
        "power-network-adapter-power-saving-off" => nic_power_state(),
        "power-mode-best-performance" => power_mode_state(),
        "power-no-sign-in-after-sleep" => power_signin_state(),
        "power-ultimate-plan" => {
            let out = crate::registry::run_capture("powercfg", &["/getactivescheme"]).unwrap_or_default();
            if out.contains("AkariOS Power Plan") {
                State::Optimized
            } else if out.to_ascii_lowercase().contains(BALANCED_GUID) {
                State::Default
            } else {
                State::Custom
            }
        }
        "update-prevent-os-upgrade" => prevent_upgrade_state(),
        "update-block-logitech-assistant" => logitech_state(),
        _ => return None,
    })
}

pub fn toggle_apply(id: &str, apply: bool) -> Result<(), String> {
    match id {
        "gaming-auto-color-management" => auto_color_apply(apply),
        "nvidia-legacy-sharpen" => {
            if apply {
                write_dword(false, nvidia_fts_key(), "EnableGR535", 0)
            } else {
                delete_value(false, "SYSTEM\\CurrentControlSet\\Services\\nvlddmkm\\Parameters\\FTS", "EnableGR535")?;
                delete_value(false, "SYSTEM\\CurrentControlSet\\Services\\nvlddmkm\\FTS", "EnableGR535")
            }
        }
        "gaming-presence-writer-off" => {
            let value = if apply { 0 } else { 1 };
            match write_dword(false, PRESENCE_WRITER, "ActivationType", value) {
                Ok(()) => Ok(()),
                Err(_) => crate::trusted::with_trusted(|| write_dword(false, PRESENCE_WRITER, "ActivationType", value))?,
            }
        }
        "gaming-system-restore" => {
            if apply {
                write_dword(false, SR_POLICY, "DisableSR", 1)?;
                write_dword(false, SR_CURRENT, "DisableSR", 1)
            } else {
                delete_value(false, SR_POLICY, "DisableSR")?;
                delete_value(false, SR_CURRENT, "DisableSR")
            }
        }
        "gaming-xbox-controller-no-game-bar" => xbox_apply(apply),
        "network-block-razer-asus" => {
            if apply {
                let lines = expected_razer_lines();
                set_hosts_block(Some(&lines))
            } else {
                set_hosts_block(None)
            }
        }
        "network-ipv4-only" => ipv4_only_apply(apply),
        "network-no-nagle" => nagle_apply(apply),
        "disable-memory-compression" => memory_compression_apply(apply),
        "performance-timer-resolution" => timer_resolution_apply(apply),
        "performance-write-cache-flushing-off" => write_cache_apply(apply),
        "power-device-power-saving-off" => device_power_apply(apply),
        "power-network-adapter-power-saving-off" => nic_power_apply(apply),
        "power-mode-best-performance" => power_mode_apply(apply),
        "power-no-sign-in-after-sleep" => power_signin_apply(apply),
        "power-ultimate-plan" => power_ultimate_apply(apply),
        "update-prevent-os-upgrade" => prevent_upgrade_apply(apply),
        "update-block-logitech-assistant" => logitech_apply(apply),
        _ => Err(format!("unknown native toggle '{id}'")),
    }
}

pub fn choice_value(id: &str) -> Option<String> {
    match id {
        "update-mode" => update_mode_value(),
        "update-delivery-optimization" => delivery_choice_value(),
        "update-notification-level" => notification_choice_value(),
        _ => None,
    }
}

pub fn apply_choice(id: &str, raw: &str) -> Result<(), String> {
    match id {
        "update-mode" => update_mode_apply(raw),
        "update-delivery-optimization" => delivery_apply(raw),
        "update-notification-level" => notification_apply(raw),
        _ => Err(format!("unknown native choice '{id}'")),
    }
}

pub fn revert_choice(id: &str) -> Result<(), String> {
    match id {
        "update-mode" => update_mode_apply("Default"),
        "update-delivery-optimization" => delivery_apply("Default"),
        "update-notification-level" => notification_apply("All"),
        _ => Err(format!("unknown native choice '{id}'")),
    }
}


#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dates_round_trip() {
        for ts in [0i64, 1700000000, 1790000000, 1830000000] {
            let days = ts.div_euclid(86400);
            let (y, m, d) = civil_from_days(days);
            assert_eq!(days_from_civil(y, m, d), days);
            let rem = ts.rem_euclid(86400);
            let text = format!(
                "{:04}-{:02}-{:02}T{:02}:{:02}:{:02}Z",
                y, m, d, rem / 3600, (rem % 3600) / 60, rem % 60
            );
            assert_eq!(parse_utc_iso(&text), Some(ts));
        }
    }

    #[test]
    fn guids_are_found() {
        let line = "Power Scheme GUID: 381b4222-f694-41f0-9685-ff5bb260df2e  (Balanced)";
        assert_eq!(guids_in(line).as_deref(), Some("381b4222-f694-41f0-9685-ff5bb260df2e"));
    }

    #[test]
    fn netcfg_reads_bindings() {
        let states = netcfg_binding_states("ms_tcpip6");
        println!("ms_tcpip6 bindings: {:?}", states);
        assert!(states.is_ok());
    }
}
