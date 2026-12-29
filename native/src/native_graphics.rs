// Native implementations of the Hardware > Graphics Toggles (per GPU adapter).

use std::path::{Path, PathBuf};
use std::process::Command;

use crate::registry::State;
use crate::reg_util as ru;

const GPU_CLASS: &str = r"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
const DISPLAY_CLASS_GUID: &str = "{4d36e968-e325-11ce-bfc1-08002be10318}";

#[derive(Clone)]
struct Gpu {
    path: String,
    vendor: String,
}

fn gpus() -> Vec<Gpu> {
    let mut out = Vec::new();
    for sub in ru::subkeys(false, GPU_CLASS) {
        if sub.len() != 4 || !sub.chars().all(|c| c.is_ascii_digit()) {
            continue;
        }
        let path = format!("{GPU_CLASS}\\{sub}");
        let provider = ru::read_string(false, &path, "ProviderName").unwrap_or_default();
        let desc = ru::read_string(false, &path, "DriverDesc").unwrap_or_default();
        let text = format!("{provider} {desc}").to_ascii_lowercase();
        let vendor = if text.contains("nvidia") {
            "NVIDIA"
        } else if text.contains("amd")
            || text.contains("ati")
            || text.contains("advanced micro")
            || text.contains("radeon")
        {
            "AMD"
        } else if text.contains("intel") {
            "Intel"
        } else {
            "Other"
        };
        out.push(Gpu { path, vendor: vendor.to_string() });
    }
    out
}

fn gpus_of(vendor: &str) -> Vec<Gpu> {
    gpus().into_iter().filter(|g| g.vendor == vendor).collect()
}

fn find_display_devices() -> Vec<String> {
    fn walk(hive: &winreg::RegKey, path: &str, rel: &str, out: &mut Vec<String>, depth: usize) {
        if depth > 5 {
            return;
        }
        let Ok(key) = hive.open_subkey(path) else {
            return;
        };
        if let Ok(guid) = key.get_value::<String, _>("ClassGUID") {
            if guid.eq_ignore_ascii_case(DISPLAY_CLASS_GUID) {
                out.push(rel.to_string());
                return;
            }
        }
        for child in key.enum_keys().flatten() {
            let child_rel = format!("{rel}\\{child}");
            let child_path = format!("{path}\\{child}");
            walk(hive, &child_path, &child_rel, out, depth + 1);
        }
    }
    let hive = ru::root(false);
    let mut out = Vec::new();
    for branch in ["PCI", "ROOT"] {
        let base = format!(r"SYSTEM\CurrentControlSet\Enum\{branch}");
        walk(&hive, &base, branch, &mut out, 0);
    }
    out
}

fn aggregate_states(states: &[State]) -> State {
    if states.is_empty() {
        return State::Default;
    }
    if states.iter().all(|s| *s == State::Optimized) {
        State::Optimized
    } else if states.iter().all(|s| *s == State::Default) {
        State::Default
    } else {
        State::Custom
    }
}


fn amd_settings_state() -> State {
    let cn = r"Software\AMD\CN";
    let w = ru::read_string(true, cn, "WizardProfile");
    let a = ru::read_string(true, cn, "AllowWebContent");
    if w.as_deref() == Some("PROFILE_CUSTOM") && a.as_deref() == Some("false") {
        State::Optimized
    } else if w.is_none() && a.is_none() {
        State::Default
    } else {
        State::Custom
    }
}

fn amd_settings_apply(apply: bool) -> Result<(), String> {
    let cn = r"Software\AMD\CN";
    if apply {
        ru::write_dword(true, cn, "AutoUpdate", 0)?;
        ru::write_dword(true, r"Software\AMD\AIM", "LaunchBugTool", 0)?;
        ru::write_dword(true, r"Software\AMD\DVR", "HotkeysDisabled", 1)?;
        ru::write_string(true, r"Software\AMD\DVR", "ShowRSOverlay", "false")?;
        for (name, value) in [
            ("SystemTray", "false"),
            ("RSXBrowserUnavailable", "true"),
            ("AllowWebContent", "false"),
            ("CN_Hide_Toast_Notification", "true"),
            ("AnimationEffect", "false"),
            ("WizardProfile", "PROFILE_CUSTOM"),
        ] {
            ru::write_string(true, cn, name, value)?;
        }
        ru::write_string(true, &format!("{cn}\\CustomResolutions"), "EulaAccepted", "true")?;
        ru::write_string(true, &format!("{cn}\\DisplayOverride"), "EulaAccepted", "true")?;
        for g in gpus_of("AMD") {
            let _ = ru::write_dword(false, &g.path, "KMD_DeLagEnabled", 1);
            let _ = ru::write_binary(false, &g.path, "IsAutoDefault", vec![0, 0, 0, 0]);
            let _ = ru::write_binary(false, &g.path, "IsComponentControl", vec![0x0f, 0, 0, 0]);
            let umd = format!("{}\\UMD", g.path);
            if ru::key_exists(false, &umd) {
                for (n, v) in [
                    ("VSyncControl", vec![0x30, 0]),
                    ("TFQ", vec![0x32, 0]),
                    ("Tessellation", vec![0x31, 0]),
                    ("Tessellation_OPTION", vec![0x32, 0]),
                ] {
                    let _ = ru::write_binary(false, &umd, n, v);
                }
            }
            let power = format!("{}\\power_v1", g.path);
            if ru::key_exists(false, &power) {
                let _ = ru::write_binary(false, &power, "abmlevel", vec![0, 0, 0, 0]);
            }
        }
        let notification = format!("{cn}\\Notification");
        ru::delete_tree(true, &notification);
        let _ = ru::create_key(true, &notification);
        for k in ["FreeSync", "OverlayNotification", "VirtualSuperResolution"] {
            let _ = ru::write_dword(true, &format!("{notification}\\{k}"), "AlreadyNotified", 1);
        }
    } else {
        ru::delete_value(true, cn, "AutoUpdate")?;
        ru::write_dword(true, r"Software\AMD\AIM", "LaunchBugTool", 1)?;
        ru::delete_value(true, r"Software\AMD\DVR", "HotkeysDisabled")?;
        ru::delete_value(true, r"Software\AMD\DVR", "ShowRSOverlay")?;
        for v in [
            "SystemTray",
            "RSXBrowserUnavailable",
            "AllowWebContent",
            "CN_Hide_Toast_Notification",
            "AnimationEffect",
            "WizardProfile",
        ] {
            ru::delete_value(true, cn, v)?;
        }
        for g in gpus_of("AMD") {
            let _ = ru::write_dword(false, &g.path, "KMD_DeLagEnabled", 0);
            let _ = ru::write_dword(false, &g.path, "IsAutoDefault", 1);
            let _ = ru::write_binary(false, &g.path, "IsComponentControl", vec![0, 0, 0, 0]);
            let umd = format!("{}\\UMD", g.path);
            if ru::key_exists(false, &umd) {
                let _ = ru::write_binary(false, &umd, "VSyncControl", vec![0x31, 0, 0, 0]);
                let _ = ru::delete_value(false, &umd, "TFQ");
                let _ = ru::write_binary(false, &umd, "Tessellation", vec![0x36, 0, 0x34, 0, 0, 0]);
                let _ = ru::write_binary(false, &umd, "Tessellation_OPTION", vec![0x30, 0, 0, 0]);
            }
            let power = format!("{}\\power_v1", g.path);
            if ru::key_exists(false, &power) {
                let _ = ru::delete_value(false, &power, "abmlevel");
            }
        }
        for k in [
            "CustomResolutions",
            "DisplayOverride",
            "Notification",
            "FreeSync",
            "OverlayNotification",
            "VirtualSuperResolution",
        ] {
            ru::delete_tree(true, &format!("{cn}\\{k}"));
        }
    }
    Ok(())
}

fn amd_ulps_state() -> State {
    let raw: Vec<Option<u32>> = gpus_of("AMD")
        .iter()
        .map(|g| ru::read_dword(false, &g.path, "EnableUlps"))
        .collect();
    if raw.is_empty() {
        State::Default
    } else if raw.iter().all(|v| *v == Some(0)) {
        State::Optimized
    } else if raw.iter().all(|v| v.is_none() || *v == Some(1)) {
        State::Default
    } else {
        State::Custom
    }
}

fn amd_ulps_apply(apply: bool) -> Result<(), String> {
    for g in gpus_of("AMD") {
        ru::write_dword(false, &g.path, "EnableUlps", if apply { 0 } else { 1 })?;
    }
    Ok(())
}

fn hdcp_state() -> State {
    let raw: Vec<Option<u32>> = gpus_of("NVIDIA")
        .iter()
        .map(|g| ru::read_dword(false, &g.path, "RMHdcpKeyglobZero"))
        .collect();
    if raw.is_empty() {
        State::Default
    } else if raw.iter().all(|v| *v == Some(1)) {
        State::Optimized
    } else if raw.iter().all(|v| v.is_none() || *v == Some(0)) {
        State::Default
    } else {
        State::Custom
    }
}

fn hdcp_apply(apply: bool) -> Result<(), String> {
    for g in gpus_of("NVIDIA") {
        if apply {
            ru::write_dword(false, &g.path, "RMHdcpKeyglobZero", 1)?;
        } else {
            ru::delete_value(false, &g.path, "RMHdcpKeyglobZero")?;
        }
    }
    Ok(())
}

fn intel_state() -> State {
    let list = gpus_of("Intel");
    if list.is_empty() {
        return State::Default;
    }
    let mut states = Vec::new();
    for g in list {
        let keys = format!("{}\\3DKeys", g.path);
        let a = ru::read_dword(false, &keys, "Global_AsyncFlipMode");
        let l = ru::read_dword(false, &keys, "Global_LowLatency");
        states.push(if a == Some(2) && l == Some(1) {
            State::Optimized
        } else if a.is_none() && l.is_none() {
            State::Default
        } else {
            State::Custom
        });
    }
    aggregate_states(&states)
}

fn intel_apply(apply: bool) -> Result<(), String> {
    for g in gpus_of("Intel") {
        if apply {
            let keys = format!("{}\\3DKeys", g.path);
            ru::write_dword(false, &keys, "Global_AsyncFlipMode", 2)?;
            ru::write_dword(false, &keys, "Global_LowLatency", 1)?;
        } else {
            ru::delete_tree(false, &format!("{}\\3DKeys", g.path));
        }
    }
    Ok(())
}

fn msi_state() -> State {
    let devices = find_display_devices();
    if devices.is_empty() {
        return State::Default;
    }
    let raw: Vec<Option<u32>> = devices
        .iter()
        .map(|id| {
            ru::read_dword(
                false,
                &format!(r"SYSTEM\CurrentControlSet\Enum\{id}\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties"),
                "MSISupported",
            )
        })
        .collect();
    if raw.iter().all(|v| *v == Some(1)) {
        State::Optimized
    } else if raw.iter().all(|v| v.is_none() || *v == Some(0)) {
        State::Default
    } else {
        State::Custom
    }
}

fn msi_apply(apply: bool) -> Result<(), String> {
    for id in find_display_devices() {
        let path = format!(
            r"SYSTEM\CurrentControlSet\Enum\{id}\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties"
        );
        if apply {
            ru::write_dword(false, &path, "MSISupported", 1)?;
        } else {
            ru::delete_value(false, &path, "MSISupported")?;
        }
    }
    Ok(())
}

fn p0_state() -> State {
    let raw: Vec<Option<u32>> = gpus_of("NVIDIA")
        .iter()
        .map(|g| ru::read_dword(false, &g.path, "DisableDynamicPstate"))
        .collect();
    if raw.is_empty() {
        State::Default
    } else if raw.iter().all(|v| *v == Some(1)) {
        State::Optimized
    } else if raw.iter().all(|v| v.is_none() || *v == Some(0)) {
        State::Default
    } else {
        State::Custom
    }
}

fn p0_apply(apply: bool) -> Result<(), String> {
    for g in gpus_of("NVIDIA") {
        if apply {
            ru::write_dword(false, &g.path, "DisableDynamicPstate", 1)?;
        } else {
            ru::delete_value(false, &g.path, "DisableDynamicPstate")?;
        }
    }
    Ok(())
}

const NVTWEAK: &str = r"SYSTEM\CurrentControlSet\Services\nvlddmkm\Parameters\Global\NVTweak";

fn nvidia_settings_state() -> State {
    let a = ru::read_dword(false, NVTWEAK, "NvCplPhysxAuto");
    let b = ru::read_dword(false, NVTWEAK, "NvDevToolsVisible");
    let c = ru::read_dword(true, r"Software\NVIDIA Corporation\NvTray", "StartOnLogin");
    if a == Some(0) && b == Some(1) && c == Some(0) {
        State::Optimized
    } else if a.is_none() && b.is_none() && c.is_none() {
        State::Default
    } else {
        State::Custom
    }
}

fn profile_inspector_exe() -> PathBuf {
    let base = std::env::var_os("ProgramFiles(x86)")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Program Files (x86)"));
    base.join("Nvidia Profile Inspector").join("Nvidia Profile Inspector.exe")
}

fn run_profile_inspector(nip_bytes: &[u8], args_extra: &[&str]) -> Result<(), String> {
    let exe = profile_inspector_exe();
    if !exe.is_file() {
        ru::save_akari_file("inspector.exe", &exe)?;
    }
    let _ = ru::create_shortcut(
        &ru::program_data()
            .join(r"Microsoft\Windows\Start Menu\Programs")
            .join("Nvidia Profile Inspector.lnk"),
        &exe.to_string_lossy(),
        "",
        "",
    );
    let temp = std::env::temp_dir().join("akari-nvidia-profile.nip");
    std::fs::write(&temp, nip_bytes).map_err(|e| e.to_string())?;
    let mut args: Vec<String> = args_extra.iter().map(|s| s.to_string()).collect();
    args.push("-silent".into());
    args.push(temp.to_string_lossy().into_owned());
    let _ = Command::new(&exe).args(&args).status();
    let _ = std::fs::remove_file(&temp);
    Ok(())
}

fn nvidia_settings_apply(apply: bool) -> Result<(), String> {
    if apply {
        for (n, v) in [("NvCplPhysxAuto", 0), ("NvDevToolsVisible", 1), ("RmProfilingAdminOnly", 0)] {
            ru::write_dword(false, NVTWEAK, n, v)?;
        }
        for g in gpus_of("NVIDIA") {
            let _ = ru::write_dword(false, &g.path, "RmProfilingAdminOnly", 0);
        }
        ru::write_dword(true, r"Software\NVIDIA Corporation\NvTray", "StartOnLogin", 0)?;
        for k in [
            r"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS",
            r"SYSTEM\CurrentControlSet\Services\nvlddmkm\Parameters\FTS",
        ] {
            let _ = ru::write_dword(false, k, "EnableGR535", 0);
        }
        run_profile_inspector(
            include_bytes!("../../src/Tweaks/Hardware/Graphics/Files/nvidia-base-profile.nip"),
            &["-silentImport"],
        )
    } else {
        for n in ["NvCplPhysxAuto", "NvDevToolsVisible", "RmProfilingAdminOnly"] {
            ru::delete_value(false, NVTWEAK, n)?;
        }
        for g in gpus_of("NVIDIA") {
            let _ = ru::delete_value(false, &g.path, "RmProfilingAdminOnly");
        }
        ru::delete_value(true, r"Software\NVIDIA Corporation\NvTray", "StartOnLogin")?;
        for k in [
            r"SYSTEM\CurrentControlSet\Services\nvlddmkm\FTS",
            r"SYSTEM\CurrentControlSet\Services\nvlddmkm\Parameters\FTS",
        ] {
            let _ = ru::write_dword(false, k, "EnableGR535", 1);
        }
        run_profile_inspector(
            include_bytes!("../../src/Tweaks/Hardware/Graphics/Files/nvidia-default-profile.nip"),
            &["-silentImport"],
        )
    }
}

fn rebar_state() -> State {
    if ru::remembered_state("graphics-nvidia-rebar-force") == Some(true) {
        State::Optimized
    } else {
        State::Default
    }
}

fn rebar_apply(apply: bool) -> Result<(), String> {
    if apply {
        run_profile_inspector(
            include_bytes!("../../src/Tweaks/Hardware/Graphics/Files/nvidia-rebar-on.nip"),
            &["-silentImport", "-mergeImport"],
        )?;
        ru::set_remembered_state("graphics-nvidia-rebar-force", true);
    } else {
        let fr33thy = ru::read_dword(false, NVTWEAK, "NvCplPhysxAuto") == Some(0)
            && ru::read_dword(false, NVTWEAK, "NvDevToolsVisible") == Some(1);
        let bytes: &[u8] = if fr33thy {
            include_bytes!("../../src/Tweaks/Hardware/Graphics/Files/nvidia-base-profile.nip")
        } else {
            include_bytes!("../../src/Tweaks/Hardware/Graphics/Files/nvidia-default-profile.nip")
        };
        run_profile_inspector(bytes, &["-silentImport"])?;
        ru::set_remembered_state("graphics-nvidia-rebar-force", false);
    }
    Ok(())
}

pub const EXTRA_TOGGLE_IDS: &[&str] = &[
    "graphics-amd-settings",
    "graphics-amd-ulps-off",
    "graphics-hdcp-off",
    "graphics-intel-settings",
    "graphics-msi-mode",
    "graphics-nvidia-settings",
    "graphics-p0-state",
    "graphics-nvidia-rebar-force",
];

pub fn is_toggle(id: &str) -> bool {
    EXTRA_TOGGLE_IDS.contains(&id)
}

pub fn toggle_state(id: &str) -> Option<State> {
    Some(match id {
        "graphics-amd-settings" => amd_settings_state(),
        "graphics-amd-ulps-off" => amd_ulps_state(),
        "graphics-hdcp-off" => hdcp_state(),
        "graphics-intel-settings" => intel_state(),
        "graphics-msi-mode" => msi_state(),
        "graphics-nvidia-settings" => nvidia_settings_state(),
        "graphics-p0-state" => p0_state(),
        "graphics-nvidia-rebar-force" => rebar_state(),
        _ => return None,
    })
}

pub fn toggle_apply(id: &str, apply: bool) -> Result<(), String> {
    match id {
        "graphics-amd-settings" => amd_settings_apply(apply),
        "graphics-amd-ulps-off" => amd_ulps_apply(apply),
        "graphics-hdcp-off" => hdcp_apply(apply),
        "graphics-intel-settings" => intel_apply(apply),
        "graphics-msi-mode" => msi_apply(apply),
        "graphics-nvidia-settings" => nvidia_settings_apply(apply),
        "graphics-p0-state" => p0_apply(apply),
        "graphics-nvidia-rebar-force" => rebar_apply(apply),
        _ => Err(format!("unknown Graphics toggle '{id}'")),
    }
}

#[allow(dead_code)]
fn _unused(_: &Path) {}
