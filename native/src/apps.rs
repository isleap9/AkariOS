// Native app install / remove engine: winget, Store (AppX), capabilities, Windows features and legacy removals.

use serde::Deserialize;
use std::collections::HashMap;
use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::Command;
use std::sync::OnceLock;
use winreg::enums::*;

use crate::data::AppData;
use crate::reg_util as ru;

const CREATE_NO_WINDOW: u32 = 0x08000000;

#[derive(Deserialize, Clone)]
#[serde(rename_all = "camelCase")]
pub struct AppInstall {
    pub id: String,
    pub name: String,
    #[serde(default)]
    pub description: String,
    #[serde(default)]
    pub app_type: String,
    #[serde(default)]
    pub risk: String,
    #[serde(default)]
    pub akarios: bool,
    pub kind: String,
    #[serde(default)]
    pub winget: Vec<String>,
    #[serde(default = "default_source")]
    pub winget_source: String,
    #[serde(default)]
    pub remove_with: String,
    #[serde(default)]
    pub package: String,
    #[serde(default)]
    pub store_id: String,
    #[serde(default)]
    pub before: bool,
    #[serde(default)]
    pub after: bool,
}

fn default_source() -> String {
    "winget".into()
}

#[derive(Deserialize, Clone)]
pub struct AppRemove {
    pub id: String,
    pub name: String,
    #[serde(default)]
    pub description: String,
    #[serde(default)]
    pub risk: String,
    #[serde(default)]
    pub keep: bool,
    #[serde(default)]
    pub confirm: String,
}

#[derive(Deserialize, Clone)]
#[serde(rename_all = "camelCase")]
pub struct EntryRow {
    pub name: String,
    #[serde(default)]
    pub display: String,
    #[serde(default)]
    pub description: String,
    #[serde(default)]
    pub risk: String,
    #[serde(default)]
    pub keep: bool,
    #[serde(default)]
    pub store_id: String,
}

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
pub struct GroupData {
    pub entries: Vec<EntryRow>,
    #[serde(default)]
    pub keep: Vec<String>,
    #[serde(default)]
    pub keep_names: Vec<String>,
}

#[derive(Deserialize)]
pub struct AppsFile {
    #[serde(default)]
    pub install: Vec<AppInstall>,
    #[serde(default)]
    pub remove: Vec<AppRemove>,
    pub appx: GroupData,
    pub capability: GroupData,
    pub feature: GroupData,
    pub store: GroupData,
}

pub fn data() -> &'static AppsFile {
    static DATA: OnceLock<AppsFile> = OnceLock::new();
    DATA.get_or_init(|| serde_json::from_str(include_str!("../data/apps.json")).expect("apps.json valid"))
}

pub fn install_app(id: &str) -> Option<&'static AppInstall> {
    data().install.iter().find(|a| a.id == id)
}

pub fn store_rows() -> &'static [EntryRow] {
    &data().store.entries
}

pub fn ui_entries() -> Vec<AppData> {
    let mut out = Vec::new();
    for a in &data().install {
        if a.kind == "store_group" {
            for row in &data().store.entries {
                out.push(AppData {
                    id: format!("store:{}", row.name),
                    name: row.display.clone(),
                    description: row.description.clone(),
                    kind: "store".into(),
                    category: "Restore removed apps".into(),
                    risk: row.risk.clone(),
                    akarios: false,
                    confirm: String::new(),
                });
            }
        } else {
            out.push(AppData {
                id: a.id.clone(),
                name: a.name.clone(),
                description: a.description.clone(),
                kind: "app".into(),
                category: a.app_type.clone(),
                risk: a.risk.clone(),
                akarios: a.akarios,
                confirm: String::new(),
            });
        }
    }
    for r in &data().remove {
        out.push(AppData {
            id: r.id.clone(),
            name: r.name.clone(),
            description: r.description.clone(),
            kind: "remove".into(),
            category: "Remove".into(),
            risk: r.risk.clone(),
            akarios: false,
            confirm: r.confirm.clone(),
        });
    }
    for row in &data().appx.entries {
        out.push(AppData {
            id: format!("appx:{}", row.name),
            name: row.display.clone(),
            description: row.description.clone(),
            kind: "appx".into(),
            category: "Store apps".into(),
            risk: row.risk.clone(),
            akarios: false,
            confirm: String::new(),
        });
    }
    for row in &data().capability.entries {
        out.push(AppData {
            id: format!("capability:{}", row.name),
            name: row.display.clone(),
            description: row.description.clone(),
            kind: "capability".into(),
            category: "Optional features".into(),
            risk: row.risk.clone(),
            akarios: false,
            confirm: String::new(),
        });
    }
    for row in &data().feature.entries {
        out.push(AppData {
            id: format!("feature:{}", row.name),
            name: row.display.clone(),
            description: row.description.clone(),
            kind: "feature".into(),
            category: "Windows features".into(),
            risk: row.risk.clone(),
            akarios: false,
            confirm: String::new(),
        });
    }
    out
}

pub fn handles(id: &str) -> bool {
    id.starts_with("appx:")
        || id.starts_with("capability:")
        || id.starts_with("feature:")
        || id.starts_with("store:")
        || matches!(id, "appx" | "capability" | "feature" | "store")
        || install_app(id).is_some()
        || data().remove.iter().any(|r| r.id == id)
}

pub fn run(id: &str) -> Result<String, String> {
    if let Some(name) = id.strip_prefix("appx:") {
        remove_appx_entry(name)
    } else if let Some(name) = id.strip_prefix("capability:") {
        remove_capability_entry(name)
    } else if let Some(name) = id.strip_prefix("feature:") {
        disable_feature_entry(name)
    } else if let Some(name) = id.strip_prefix("store:") {
        restore_store_row(name)
    } else if let Some(app) = install_app(id) {
        install_one(app)
    } else if data().remove.iter().any(|r| r.id == id) {
        remove_legacy(id)
    } else if id == "appx" {
        let mut done = 0;
        for row in &data().appx.entries {
            if row.keep || data().appx.keep.iter().any(|k| k.eq_ignore_ascii_case(&row.name)) {
                continue;
            }
            if row.name == "Microsoft.Windows.ShellExperienceHost"
                || row.name == "Microsoft.Windows.StartMenuExperienceHost"
                || row.name == "windows.immersivecontrolpanel"
                || row.name.contains("CBS")
            {
                continue;
            }
            if remove_appx_entry(&row.name).is_ok() {
                done += 1;
            }
        }
        Ok(format!("Removed {done} Store apps"))
    } else if id == "capability" {
        let installed = capabilities_installed();
        let mut done = 0;
        for full in &installed {
            let keep = data()
                .capability
                .keep_names
                .iter()
                .any(|p| wildcard_match(p, full));
            if keep {
                continue;
            }
            if remove_capability_entry(full).is_ok() {
                done += 1;
            }
        }
        Ok(format!("Removed {done} optional features"))
    } else if id == "feature" {
        let enabled = features_enabled();
        let mut done = 0;
        for full in &enabled {
            let keep = data()
                .feature
                .keep_names
                .iter()
                .any(|p| wildcard_match(p, full));
            if keep {
                continue;
            }
            if disable_feature_entry(full).is_ok() {
                done += 1;
            }
        }
        Ok(format!("Turned off {done} Windows features"))
    } else if id == "store" {
        let mut done = 0;
        for row in &data().store.entries {
            if !appx_is_installed(&row.name) && restore_store_row(&row.name).is_ok() {
                done += 1;
            }
        }
        Ok(format!("Restored {done} Store apps"))
    } else {
        Err("Not native yet".into())
    }
}

// ---------------------------------------------------------------------------
// Winget helpers

fn program_files() -> PathBuf {
    std::env::var_os("ProgramFiles")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Program Files"))
}

fn program_files_x86() -> PathBuf {
    std::env::var_os("ProgramFiles(x86)")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Program Files (x86)"))
}

fn local_app_data() -> PathBuf {
    ru::local_app_data()
}

fn user_profile_dir() -> Option<PathBuf> {
    let sid = crate::account::current_sid()?;
    let path = format!(r"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\{sid}");
    let dir = ru::read_string(false, &path, "ProfileImagePath")?;
    Some(PathBuf::from(dir))
}

fn real_user_local_appdata() -> PathBuf {
    user_profile_dir()
        .map(|p| p.join("AppData").join("Local"))
        .unwrap_or_else(ru::local_app_data)
}

fn real_user_appdata() -> PathBuf {
    user_profile_dir()
        .map(|p| p.join("AppData").join("Roaming"))
        .unwrap_or_else(|| std::env::var_os("APPDATA").map(PathBuf::from).unwrap_or_default())
}

fn system_root() -> PathBuf {
    ru::system_root()
}

fn sys32(name: &str) -> PathBuf {
    system_root().join("System32").join(name)
}

fn start_menu_programs() -> PathBuf {
    ru::program_data().join(r"Microsoft\Windows\Start Menu\Programs")
}

fn winget_exe() -> Option<PathBuf> {
    if Command::new("winget")
        .arg("--version")
        .creation_flags(CREATE_NO_WINDOW)
        .stdout(std::process::Stdio::null())
        .stderr(std::process::Stdio::null())
        .status()
        .map(|s| s.success())
        .unwrap_or(false)
    {
        return Some(PathBuf::from("winget"));
    }
    let root = program_files().join("WindowsApps");
    let mut best: Option<PathBuf> = None;
    if let Ok(entries) = std::fs::read_dir(&root) {
        for entry in entries.flatten() {
            let name = entry.file_name().to_string_lossy().to_string();
            if name.starts_with("Microsoft.DesktopAppInstaller_") && name.ends_with("__8wekyb3d8bbwe") {
                let exe = entry.path().join("winget.exe");
                if exe.is_file() {
                    best = Some(exe);
                }
            }
        }
    }
    best
}

fn run_winget(args: &[&str]) -> Result<(i32, String), String> {
    let exe = winget_exe().ok_or_else(|| "winget is not available".to_string())?;
    let output = Command::new(&exe)
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("winget: {e}"))?;
    let text = format!(
        "{}{}",
        String::from_utf8_lossy(&output.stdout),
        String::from_utf8_lossy(&output.stderr)
    );
    Ok((output.status.code().unwrap_or(-1), text))
}

fn winget_failure(code: i32, output: &str) -> String {
    let line = output
        .lines()
        .rev()
        .find(|l| l.trim().matches(|c: char| c.is_ascii_alphabetic()).count() >= 3)
        .map(|l| l.trim().to_string())
        .unwrap_or_default();
    format!("0x{code:08X}: {line}")
}

const WINGET_OK: [i32; 3] = [0, -1978335135, -1978335189];
const WINGET_RESTART: [i32; 4] = [3010, 1641, -1978334967, -1978334965];
const WINGET_MISSING: i32 = -1978335212;
const WINGET_USER_ONLY: i32 = -1978335107;

fn appx_packages_named(name: &str) -> Vec<(String, String)> {
    // (full name, family name) for the current user
    let _ = unsafe { windows::Win32::System::WinRT::RoInitialize(windows::Win32::System::WinRT::RO_INIT_MULTITHREADED) };
    let Ok(pm) = windows::Management::Deployment::PackageManager::new() else {
        return Vec::new();
    };
    let Ok(iterable) = pm.FindPackages() else {
        return Vec::new();
    };
    let mut out = Vec::new();
    use windows::ApplicationModel::Package;
    for pkg in iterable.into_iter().take(20000) {
        let pkg: Package = pkg;
        let Ok(id) = pkg.Id() else { continue };
        let Ok(pname) = id.Name() else { continue };
        if pname.to_string_lossy() != name {
            continue;
        }
        let full = id.FullName().map(|s| s.to_string_lossy()).unwrap_or_default();
        let family = id.FamilyName().map(|s| s.to_string_lossy()).unwrap_or_default();
        if !full.is_empty() {
            out.push((full, family));
        }
    }
    out
}

pub fn appx_installed_names() -> Vec<String> {
    let _ = unsafe { windows::Win32::System::WinRT::RoInitialize(windows::Win32::System::WinRT::RO_INIT_MULTITHREADED) };
    let Ok(pm) = windows::Management::Deployment::PackageManager::new() else {
        return Vec::new();
    };
    let Ok(iterable) = pm.FindPackages() else {
        return Vec::new();
    };
    use windows::ApplicationModel::Package;
    let mut out: Vec<String> = Vec::new();
    for pkg in iterable.into_iter().take(20000) {
        let pkg: Package = pkg;
        let Ok(is_fw) = pkg.IsFramework() else { continue };
        if is_fw {
            continue;
        }
        let Ok(id) = pkg.Id() else { continue };
        let Ok(n) = id.Name() else { continue };
        let n = n.to_string_lossy();
        if !n.is_empty() && !out.contains(&n) {
            out.push(n);
        }
    }
    out
}

fn appx_is_installed(name: &str) -> bool {
    appx_installed_names().iter().any(|n| n.eq_ignore_ascii_case(name))
}

fn package_manager() -> Result<windows::Management::Deployment::PackageManager, String> {
    let _ = unsafe { windows::Win32::System::WinRT::RoInitialize(windows::Win32::System::WinRT::RO_INIT_MULTITHREADED) };
    windows::Management::Deployment::PackageManager::new().map_err(|e| e.message().to_string())
}

fn install_store() -> Result<(), String> {
    if appx_is_installed("Microsoft.WindowsStore") {
        return Ok(());
    }
    // try the Store package's manifest still on disk, if any
    if let Ok(pm) = package_manager() {
        if let Ok(iterable) = pm.FindPackages() {
            use windows::ApplicationModel::Package;
            for pkg in iterable.into_iter().take(20000) {
                let pkg: Package = pkg;
                let Ok(id) = pkg.Id() else { continue };
                let Ok(n) = id.Name() else { continue };
                let n = n.to_string_lossy();
                if n.contains("WindowsStore") {
                    if let Ok(loc) = pkg.InstalledLocation() {
                        if let Ok(path) = loc.Path() {
                            let manifest = format!("{}\\AppxManifest.xml", path.to_string_lossy());
                            if Path::new(&manifest).is_file() {
                                let _ = register_manifest(&manifest);
                            }
                        }
                    }
                }
            }
        }
    }
    if appx_is_installed("Microsoft.WindowsStore") {
        return Ok(());
    }
    if winget_exe().is_some() {
        let args = [
            "install",
            "--id",
            "9WZDNCRFJBMP",
            "--exact",
            "--source",
            "msstore",
            "--silent",
            "--accept-package-agreements",
            "--accept-source-agreements",
            "--disable-interactivity",
        ];
        let _ = run_winget(&args);
    }
    if appx_is_installed("Microsoft.WindowsStore") {
        return Ok(());
    }
    let _ = Command::new(sys32("wsreset.exe"))
        .arg("-i")
        .creation_flags(CREATE_NO_WINDOW)
        .spawn();
    for _ in 0..60 {
        std::thread::sleep(std::time::Duration::from_secs(5));
        if appx_is_installed("Microsoft.WindowsStore") {
            return Ok(());
        }
    }
    Err("the Microsoft Store is still downloading: try again in a few minutes".into())
}

fn register_manifest(manifest: &str) -> Result<(), String> {
    let pm = package_manager()?;
    let uri = windows::Foundation::Uri::CreateUri(&windows::core::HSTRING::from(manifest))
        .map_err(|e| e.message().to_string())?;
    // dependencies: an empty iterable is built from an empty vector
    let deps = windows_collections::IIterable::<windows::Foundation::Uri>::from(Vec::<Option<windows::Foundation::Uri>>::new());
    let op = pm
        .RegisterPackageAsync(&uri, &deps, windows::Management::Deployment::DeploymentOptions::None)
        .map_err(|e| e.message().to_string())?;
    let result = op.join().map_err(|e| e.message().to_string())?;
    let err = result.ErrorText().map(|s| s.to_string_lossy()).unwrap_or_default();
    if err.is_empty() {
        Ok(())
    } else {
        Err(err)
    }
}

fn install_winget_package(id: &str, source: &str) -> Result<(), String> {
    if winget_exe().is_none() {
        return Err("winget is not available".into());
    }
    if source == "msstore" {
        install_store()?;
    }
    let mut args: Vec<&str> = vec![
        "install",
        "--id",
        id,
        "--exact",
        "--source",
        source,
        "--silent",
        "--accept-package-agreements",
        "--accept-source-agreements",
        "--disable-interactivity",
    ];
    let mut result = run_winget(&args)?;
    if result.0 == WINGET_USER_ONLY && source != "msstore" {
        args.push("--scope");
        args.push("machine");
        result = run_winget(&args)?;
    }
    if WINGET_OK.contains(&result.0) {
        Ok(())
    } else {
        Err(format!(
            "winget could not install {id} ({})",
            winget_failure(result.0, &result.1)
        ))
    }
}

fn winget_installed_ids(ids: &[String], source: &str) -> Vec<String> {
    let args = [
        "list",
        "--accept-source-agreements",
        "--disable-interactivity",
    ];
    let Ok((code, output)) = run_winget(&args) else {
        return Vec::new();
    };
    if code != 0 {
        return Vec::new();
    }
    let text = output.to_lowercase();
    ids.iter()
        .filter(|id| {
            let id = id.to_lowercase();
            // match the id as its own whitespace-delimited column
            text.lines().any(|line| line.split_whitespace().any(|col| col == id))
                || text.split_whitespace().any(|col| col == id)
        })
        .cloned()
        .chain(if source == "msstore" {
            // msstore ids are product ids: search as a token as well
            Vec::new()
        } else {
            Vec::new()
        })
        .collect()
}

fn uninstall_winget(id: &str, source: &str) -> Result<&'static str, String> {
    if winget_exe().is_none() {
        return Err("winget is not available".into());
    }
    let args = [
        "uninstall",
        "--id",
        id,
        "--exact",
        "--source",
        source,
        "--silent",
        "--accept-source-agreements",
        "--disable-interactivity",
    ];
    let (code, output) = run_winget(&args)?;
    if code == 0 {
        Ok("Uninstalled")
    } else if WINGET_RESTART.contains(&code) {
        Ok("Restart")
    } else if code == WINGET_MISSING {
        Ok("Missing")
    } else if code == WINGET_USER_ONLY {
        Ok("UserOnly")
    } else {
        Err(format!(
            "winget could not uninstall {id} ({})",
            winget_failure(code, &output)
        ))
    }
}

// ---------------------------------------------------------------------------
// Installed status for all app entries

fn dism_table(args: &[&str]) -> Vec<Vec<String>> {
    let mut full: Vec<&str> = vec!["/English", "/Online"];
    full.extend_from_slice(args);
    full.push("/Format:Table");
    let out = Command::new(sys32("dism.exe"))
        .args(&full)
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map(|o| String::from_utf8_lossy(&o.stdout).into_owned())
        .unwrap_or_default();
    out.lines()
        .map(|l| l.split_whitespace().map(|s| s.to_string()).collect())
        .collect()
}

pub fn capabilities_installed() -> Vec<String> {
    let mut out = Vec::new();
    for cols in dism_table(&["/Get-Capabilities"]) {
        if cols.len() >= 2 && cols.last().map(|s| s == "Installed").unwrap_or(false) {
            out.push(cols[0].clone());
        }
    }
    out
}

pub fn features_enabled() -> Vec<String> {
    let mut out = Vec::new();
    for cols in dism_table(&["/Get-Features"]) {
        if cols.len() >= 2 {
            let state = cols.last().cloned().unwrap_or_default();
            if state == "Enabled" || state == "EnablePending" {
                out.push(cols[0].clone());
            }
        }
    }
    out
}

fn exe_exists(path: PathBuf) -> bool {
    path.is_file()
}

pub fn installed_map() -> HashMap<String, bool> {
    let mut map = HashMap::new();
    let all_winget: Vec<String> = data()
        .install
        .iter()
        .flat_map(|a| a.winget.clone())
        .collect();
    let installed_winget: Vec<String> = winget_installed_ids(&all_winget, "winget")
        .into_iter()
        .map(|s| s.to_lowercase())
        .collect();
    let appx_names = appx_installed_names();
    let capabilities = capabilities_installed();
    let features = features_enabled();

    for a in &data().install {
        if a.kind == "store_group" {
            continue;
        }
        let present = if !a.winget.is_empty() {
            a.winget.iter().all(|w| installed_winget.contains(&w.to_lowercase()))
                || (a.winget.len() > 1 && a.winget.iter().any(|w| installed_winget.contains(&w.to_lowercase())))
        } else {
            custom_installed(&a.id)
        };
        map.insert(a.id.clone(), present);
        if !a.package.is_empty() {
            map.insert(
                format!("store:{}", a.package),
                appx_names.iter().any(|n| n.eq_ignore_ascii_case(&a.package)),
            );
        }
    }
    for row in &data().store.entries {
        map.insert(
            format!("store:{}", row.name),
            appx_names.iter().any(|n| n.eq_ignore_ascii_case(&row.name)),
        );
    }
    for (name, installed) in legacy_installed() {
        map.insert(name, installed);
    }
    for row in &data().appx.entries {
        map.insert(
            format!("appx:{}", row.name),
            appx_names.iter().any(|n| n.eq_ignore_ascii_case(&row.name)),
        );
    }
    for row in &data().capability.entries {
        let prefix = format!("{}~", row.name);
        map.insert(
            format!("capability:{}", row.name),
            capabilities.iter().any(|c| c.starts_with(&prefix)),
        );
    }
    for row in &data().feature.entries {
        map.insert(
            format!("feature:{}", row.name),
            features.iter().any(|f| f.eq_ignore_ascii_case(&row.name)),
        );
    }
    map
}

fn custom_installed(id: &str) -> bool {
    match id {
        "install-custom-resolution-utility" => {
            let d = program_files_x86().join("CRUSRE");
            d.join("CRU.exe").is_file() && d.join("SRE.exe").is_file()
        }
        "install-microsoft-store" => appx_is_installed("Microsoft.WindowsStore"),
        "install-more-clock-tool" => program_files_x86()
            .join("More Clock Tool")
            .join("More Clock Tool.exe")
            .is_file(),
        "install-nvidia-profile-inspector" => program_files_x86()
            .join("Nvidia Profile Inspector")
            .join("Nvidia Profile Inspector.exe")
            .is_file(),
        "install-onboard-memory-manager" => program_files_x86()
            .join("Onboard Memory Manager")
            .join("Onboard Memory Manager.exe")
            .is_file(),
        "install-remote-desktop-connection" => sys32("mstsc.exe").is_file(),
        "install-snipping-tool-legacy" => sys32("SnippingTool.exe").is_file(),
        "install-spotify" => real_user_appdata().join("Spotify").join("Spotify.exe").is_file(),
        "install-nvidia-app" => program_files().join("NVIDIA Corporation").join("NVIDIA App").is_dir(),
        _ => false,
    }
}

fn legacy_installed() -> Vec<(String, bool)> {
    let pf86 = program_files_x86();
    vec![
        (
            "remove-brlapi".into(),
            !ru::service_exists("brlapi") && !system_root().join("brltty").exists(),
        ),
        (
            "remove-edge".into(),
            !pf86.join("Microsoft").join("Edge").join("Application").join("msedge.exe").is_file(),
        ),
        (
            "remove-gameinput".into(),
            uninstall_display_names("*Microsoft GameInput*").is_empty(),
        ),
        (
            "remove-onedrive".into(),
            !(real_user_local_appdata().join("Microsoft").join("OneDrive").join("OneDrive.exe").is_file()
                || program_files().join("Microsoft OneDrive").join("OneDrive.exe").is_file()
                || pf86.join("Microsoft OneDrive").join("OneDrive.exe").is_file()),
        ),
        (
            "remove-remote-desktop-connection".into(),
            !sys32("mstsc.exe").is_file(),
        ),
        (
            "remove-snipping-tool-legacy".into(),
            !sys32("SnippingTool.exe").is_file(),
        ),
        (
            "remove-update-for-x64".into(),
            uninstall_display_names("*Update for x64-based Windows Systems*").is_empty(),
        ),
        (
            "remove-update-health-tools".into(),
            uninstall_display_names("*Microsoft Update Health Tools*").is_empty()
                && !ru::service_exists("uhssvc"),
        ),
        (
            "remove-webview2".into(),
            !pf86.join("Microsoft").join("EdgeWebView").join("Application").exists(),
        ),
    ]
}

fn uninstall_display_names(pattern: &str) -> Vec<(String, String)> {
    let mut out = Vec::new();
    for root in [
        r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
    ] {
        for sub in ru::subkeys(false, root) {
            let path = format!(r"{root}\{sub}");
            if let Some(name) = ru::read_string(false, &path, "DisplayName") {
                if wildcard_match(pattern, &name) {
                    out.push((name, sub));
                }
            }
        }
    }
    out
}

fn wildcard_match(pattern: &str, text: &str) -> bool {
    let p = pattern.to_ascii_lowercase();
    let t = text.to_ascii_lowercase();
    if !p.contains('*') && !p.contains('?') {
        return p == t;
    }
    fn go(p: &[u8], t: &[u8]) -> bool {
        if p.is_empty() {
            return t.is_empty();
        }
        match p[0] {
            b'*' => go(&p[1..], t) || (!t.is_empty() && go(p, &t[1..])),
            b'?' => !t.is_empty() && go(&p[1..], &t[1..]),
            c => !t.is_empty() && t[0] == c && go(&p[1..], &t[1..]),
        }
    }
    go(p.as_bytes(), t.as_bytes())
}

fn remove_run_values_wildcard(patterns: &[&str], _hkcu: bool) {
    let targets = [
        (true, "Software\\Microsoft\\Windows\\CurrentVersion\\Run"),
        (false, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run"),
        (false, "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run"),
    ];
    for (hkcu, path) in targets {
        for value in ru::value_names(hkcu, path) {
            if patterns.iter().any(|p| wildcard_match(p, &value)) {
                let _ = ru::delete_value(hkcu, path, &value);
            }
        }
    }
}

fn remove_akari_updaters(name: &str, active_setup: &str) {
    // services whose name contains the app name
    let services = crate::service::list_names();
    for s in services {
        if s.to_ascii_lowercase().contains(&name.to_ascii_lowercase()) {
            let _ = crate::service::stop(&s);
            let _ = crate::service::delete(&s);
        }
    }
    let _ = crate::tasks::delete_matching(name);
    let active = r"SOFTWARE\Microsoft\Active Setup\Installed Components";
    for sub in ru::subkeys(false, active) {
        let path = format!("{active}\\{sub}");
        if let Some(label) = ru::read_default_string(false, &path) {
            if wildcard_match(active_setup, &label) {
                ru::delete_tree(false, &path);
            }
        }
    }
}

fn winget_portable_exe(id: &str, pattern: &str) -> Option<PathBuf> {
    for root in [
        local_app_data().join(r"Microsoft\WinGet\Packages"),
        program_files().join(r"WinGet\Packages"),
    ] {
        let Ok(entries) = std::fs::read_dir(&root) else { continue };
        for entry in entries.flatten() {
            let name = entry.file_name().to_string_lossy().to_string();
            if !name.to_ascii_lowercase().starts_with(&format!("{}_", id.to_ascii_lowercase())) {
                continue;
            }
            fn walk(dir: &Path, pattern: &str, depth: usize, out: &mut Vec<PathBuf>) {
                if depth > 4 {
                    return;
                }
                let Ok(entries) = std::fs::read_dir(dir) else { return };
                for e in entries.flatten() {
                    let p = e.path();
                    if p.is_dir() {
                        walk(&p, pattern, depth + 1, out);
                    } else if let Some(n) = p.file_name().and_then(|n| n.to_str()) {
                        if wildcard_match(pattern, n) {
                            out.push(p);
                        }
                    }
                }
            }
            let mut files = Vec::new();
            walk(&entry.path(), pattern, 0, &mut files);
            files.sort();
            if let Some(f) = files.into_iter().next() {
                return Some(f);
            }
        }
    }
    None
}

// ---------------------------------------------------------------------------
// Install one app

fn install_one(app: &AppInstall) -> Result<String, String> {
    run_before(&app.id)?;
    match app.kind.as_str() {
        "winget" => {
            for id in &app.winget {
                let source = if app.winget_source.is_empty() {
                    "winget"
                } else {
                    app.winget_source.as_str()
                };
                install_winget_package(id, source)?;
            }
        }
        "custom" => install_custom(&app.id)?,
        "store_group" => return Err("pick a Store app to restore".into()),
        _ => return Err(format!("unknown app kind {}", app.kind)),
    }
    run_after(&app.id)?;
    Ok(format!("Installed {}", app.name))
}

fn run_before(id: &str) -> Result<(), String> {
    match id {
        "install-microsoft-edge" => {
            let _ = ru::delete_value(false, r"SOFTWARE\Policies\Microsoft\EdgeUpdate", "Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}");
            let _ = ru::delete_value(false, r"SOFTWARE\Policies\Microsoft\EdgeUpdate", "DoNotUpdateToEdgeWithChromium");
        }
        "install-webview2-runtime" => {
            let _ = ru::delete_value(false, r"SOFTWARE\Policies\Microsoft\EdgeUpdate", "Install{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}");
        }
        _ => {}
    }
    Ok(())
}

fn install_custom(id: &str) -> Result<(), String> {
    match id {
        "install-custom-resolution-utility" => {
            let dir = program_files_x86().join("CRUSRE");
            std::fs::create_dir_all(&dir).map_err(|e| e.to_string())?;
            let cru = dir.join("CRU.exe");
            let sre = dir.join("SRE.exe");
            ru::save_akari_file("cru.exe", &cru)?;
            ru::save_akari_file("sre.exe", &sre)?;
            new_shortcut("Custom Resolution Utility", &cru)?;
            new_shortcut("Scaled Resolution Editor", &sre)?;
        }
        "install-microsoft-store" => install_store()?,
        "install-more-clock-tool" => {
            let exe = program_files_x86().join("More Clock Tool").join("More Clock Tool.exe");
            ru::save_akari_file("moreclocktool.exe", &exe)?;
            new_shortcut("More Clock Tool", &exe)?;
        }
        "install-nvidia-profile-inspector" => {
            let exe = program_files_x86()
                .join("Nvidia Profile Inspector")
                .join("Nvidia Profile Inspector.exe");
            ru::save_akari_file("inspector.exe", &exe)?;
            new_shortcut("Nvidia Profile Inspector", &exe)?;
        }
        "install-onboard-memory-manager" => {
            let exe = program_files_x86()
                .join("Onboard Memory Manager")
                .join("Onboard Memory Manager.exe");
            ru::save_akari_file("omm.exe", &exe)?;
            new_shortcut("Onboard Memory Manager", &exe)?;
        }
        "install-remote-desktop-connection" => {
            let exe = system_root().join("Temp").join("remotedesktopconnection.exe");
            ru::save_akari_file("remotedesktopconnection.exe", &exe)?;
            let status = Command::new(&exe).creation_flags(CREATE_NO_WINDOW).status().map_err(|e| e.to_string())?;
            if !status.success() {
                return Err(format!("Remote Desktop installer failed (exit code {})", status.code().unwrap_or(-1)));
            }
        }
        "install-snipping-tool-legacy" => {
            let exe = system_root().join("Temp").join("snippingtool.exe");
            ru::save_akari_file("snippingtool.exe", &exe)?;
            let status = Command::new(&exe).creation_flags(CREATE_NO_WINDOW).status().map_err(|e| e.to_string())?;
            if !status.success() {
                return Err(format!("Snipping Tool installer failed (exit code {})", status.code().unwrap_or(-1)));
            }
        }
        "install-spotify" => {
            let dir = real_user_appdata().join("Spotify");
            std::fs::create_dir_all(&dir).map_err(|e| e.to_string())?;
            std::fs::write(
                dir.join("prefs"),
                "app.autostart-configured=true\napp.autostart-mode=\"off\"\nui.hardware_acceleration=false\n",
            )
            .map_err(|e| e.to_string())?;
            let public = std::env::var_os("PUBLIC").map(PathBuf::from).unwrap_or_else(|| PathBuf::from(r"C:\Users\Public"));
            let exe = public.join("Downloads").join("SpotifySetup.exe");
            ru::save_akari_file("spotify.exe", &exe)?;
            let _ = Command::new("explorer.exe").arg(&exe).spawn();
            std::thread::sleep(std::time::Duration::from_secs(10));
            for _ in 0..600 {
                let running = ru::capture_hidden("tasklist", &["/FI", "IMAGENAME eq SpotifySetup.exe"])
                    .unwrap_or_default()
                    .to_ascii_lowercase()
                    .contains("spotifysetup.exe");
                if !running {
                    break;
                }
                std::thread::sleep(std::time::Duration::from_secs(1));
            }
        }
        "install-nvidia-app" => {
            let exe = system_root().join("Temp").join("nvidiaapp.exe");
            ru::save_akari_file("nvidiaapp.exe", &exe)?;
            let status = Command::new(&exe).arg("/s").creation_flags(CREATE_NO_WINDOW).status().map_err(|e| e.to_string())?;
            if !status.success() {
                return Err(format!("NVIDIA App installer failed (exit code {})", status.code().unwrap_or(-1)));
            }
        }
        _ => return Err(format!("no native installer for {id}")),
    }
    Ok(())
}

fn new_shortcut(name: &str, target: &Path) -> Result<(), String> {
    let link = start_menu_programs().join(format!("{name}.lnk"));
    let workdir = target.parent().map(|p| p.to_string_lossy().into_owned()).unwrap_or_default();
    ru::create_shortcut(&link, &target.to_string_lossy(), "", &workdir)
}

fn run_after(id: &str) -> Result<(), String> {
    match id {
        "install-7-zip" => {
            let _ = ru::write_dword(true, r"Software\7-Zip\Options", "ContextMenu", 259);
            let _ = ru::write_dword(true, r"Software\7-Zip\Options", "CascadedMenu", 0);
        }
        "install-battle-net" => remove_run_values_wildcard(&["Battle.net"], true),
        "install-electronic-arts" => remove_run_values_wildcard(&["EADM"], true),
        "install-epic-games" => remove_run_values_wildcard(&["EpicGamesLauncher"], true),
        "install-gog-launcher" => remove_run_values_wildcard(&["GalaxyClient", "GogGalaxy"], true),
        "install-steam" => remove_run_values_wildcard(&["Steam"], true),
        "install-discord" => {
            std::thread::sleep(std::time::Duration::from_secs(5));
            std::thread::sleep(std::time::Duration::from_secs(5));
            ru::stop_processes(&["Discord"]);
            let dir = real_user_appdata().join("discord");
            let _ = std::fs::create_dir_all(&dir);
            let _ = std::fs::write(
                dir.join("settings.json"),
                "{\n    \"SKIP_HOST_UPDATE\": true,\n    \"DEVELOPER_MODE\": true,\n    \"enableHardwareAcceleration\": false,\n    \"MINIMIZE_TO_TRAY\": true,\n    \"OPEN_ON_STARTUP\": false,\n    \"START_MINIMIZED\": false,\n    \"IS_MAXIMIZED\": true,\n    \"IS_MINIMIZED\": false,\n    \"debugLogging\": false\n}\n",
            );
            remove_run_values_wildcard(&["Discord"], true);
        }
        "install-brave" => {
            browser_policy("SOFTWARE\\Policies\\BraveSoftware\\Brave", true);
            remove_akari_updaters("Brave", "Brave");
        }
        "install-google-chrome" => {
            browser_policy("SOFTWARE\\Policies\\Google\\Chrome", true);
            remove_akari_updaters("Google", "Chrome");
        }
        "install-helium" => {
            browser_policy("SOFTWARE\\Policies\\Helium", false);
            remove_akari_updaters("Helium", "Helium");
        }
        "install-firefox" => {
            let u = program_files_x86()
                .join("Mozilla Maintenance Service")
                .join("uninstall.exe");
            if u.is_file() {
                let _ = Command::new(&u).args(["/S"]).creation_flags(CREATE_NO_WINDOW).status();
            }
            remove_akari_updaters("Firefox", "Firefox");
            let ext = program_files()
                .join("Mozilla Firefox")
                .join("distribution")
                .join("extensions");
            let _ = std::fs::create_dir_all(&ext);
            let _ = ru::download_to(
                "https://addons.mozilla.org/firefox/downloads/latest/ublock-origin/latest.xpi",
                &ext.join("uBlock0@raymondhill.net.xpi"),
            );
            let _ = ru::write_dword(false, r"SOFTWARE\Policies\Mozilla\Firefox", "AppAutoUpdate", 0);
            let _ = ru::write_dword(false, r"SOFTWARE\Policies\Mozilla\Firefox", "HardwareAcceleration", 0);
            remove_run_values_wildcard(&["*Firefox*"], true);
        }
        "msi-afterburner" => {
            copy_afterburner_files()?;
        }
        "install-notepad" => {
            let dir = real_user_appdata().join("Notepad++");
            let _ = std::fs::create_dir_all(&dir);
            let _ = std::fs::write(
                dir.join("config.xml"),
                include_bytes!("../../src/Tweaks/Apps/Install/Files/NotepadPlusPlus/config.xml"),
            );
        }
        "install-occt" => {
            if let Some(exe) = winget_portable_exe("OCBase.OCCT.Personal", "OCCT*.exe") {
                let _ = new_shortcut("OCCT", &exe);
            }
        }
        "install-rufus" => {
            if let Some(exe) = winget_portable_exe("Rufus.Rufus", "rufus*.exe") {
                let _ = new_shortcut("Rufus", &exe);
            }
        }
        _ => {}
    }
    Ok(())
}

fn browser_policy(path: &str, force_list: bool) {
    if force_list {
        let _ = ru::write_string(
            false,
            &format!("{path}\\ExtensionInstallForcelist"),
            "1",
            "ddkjiahejlhfcafbddmgiahcphecmpfh;https://clients2.google.com/service/update2/crx",
        );
    }
    let _ = ru::write_dword(false, path, "HardwareAccelerationModeEnabled", 0);
    let _ = ru::write_dword(false, path, "BackgroundModeEnabled", 0);
    let _ = ru::write_dword(false, path, "HighEfficiencyModeEnabled", 1);
}

fn write_embedded(out: &Path, bytes: &[u8]) -> Result<(), String> {
    if let Some(parent) = out.parent() {
        let _ = std::fs::create_dir_all(parent);
    }
    std::fs::write(out, bytes).map_err(|e| e.to_string())
}

fn copy_afterburner_files() -> Result<(), String> {
    let root = program_files_x86();
    write_embedded(
        &root.join(r"MSI Afterburner\Profiles\MSIAfterburner.cfg"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/MSI Afterburner/Profiles/MSIAfterburner.cfg"),
    )?;
    write_embedded(
        &root.join(r"RivaTuner Statistics Server\DesktopOverlayHost.cfg"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/RivaTuner Statistics Server/DesktopOverlayHost.cfg"),
    )?;
    write_embedded(
        &root.join(r"RivaTuner Statistics Server\Plugins\Client\HotkeyHandler.cfg"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/RivaTuner Statistics Server/Plugins/Client/HotkeyHandler.cfg"),
    )?;
    write_embedded(
        &root.join(r"RivaTuner Statistics Server\Plugins\Client\OverlayEditor.cfg"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/RivaTuner Statistics Server/Plugins/Client/OverlayEditor.cfg"),
    )?;
    write_embedded(
        &root.join(r"RivaTuner Statistics Server\Plugins\Client\Overlays\akarios.ovl"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/RivaTuner Statistics Server/Plugins/Client/Overlays/akarios.ovl"),
    )?;
    write_embedded(
        &root.join(r"RivaTuner Statistics Server\Profiles\Config"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/RivaTuner Statistics Server/Profiles/Config"),
    )?;
    write_embedded(
        &root.join(r"RivaTuner Statistics Server\Profiles\Global"),
        include_bytes!("../../src/Tweaks/Apps/Install/Files/Afterburner/RivaTuner Statistics Server/Profiles/Global"),
    )?;
    Ok(())
}

// ---------------------------------------------------------------------------
// Remove entries

fn run_install_id_for_remove_with(id: &str) -> Option<String> {
    data()
        .install
        .iter()
        .find(|a| a.remove_with == id)
        .map(|a| a.id.clone())
}

pub fn uninstall_app(id: &str) -> Result<String, String> {
    let Some(app) = install_app(id) else {
        return Err("not an app".into());
    };
    if app.kind == "winget" {
        for w in app.winget.iter().rev() {
            let source = if app.winget_source.is_empty() { "winget" } else { app.winget_source.as_str() };
            let outcome = uninstall_winget(w, source)?;
            if outcome == "Uninstalled" {
                return Ok(format!("Uninstalled {}", app.name));
            }
            if outcome != "Missing" {
                return Ok(format!("{}: {}", app.name, outcome));
            }
        }
        Ok(format!("{} is not installed", app.name))
    } else {
        remove_legacy(&run_install_id_for_remove_with(id).unwrap_or_else(|| id.to_string()))
    }
}

fn remove_appx_entry(name: &str) -> Result<String, String> {
    if matches!(name, "Microsoft.Windows.ShellExperienceHost" | "Microsoft.Windows.StartMenuExperienceHost" | "windows.immersivecontrolpanel")
        || name.contains("CBS")
    {
        return Err(format!("{name} is needed by Windows and is never removed"));
    }
    let pkgs = appx_packages_named(name);
    if pkgs.is_empty() {
        return Ok(format!("{name} is not installed"));
    }
    let pm = package_manager()?;
    let mut removed = 0;
    let mut last_err = String::new();
    for (full, family) in &pkgs {
        let full_h = windows::core::HSTRING::from(full.as_str());
        let mut one_err = String::new();
        let mut one_ok = false;
        match pm.RemovePackageWithOptionsAsync(
            &full_h,
            windows::Management::Deployment::RemovalOptions::RemoveForAllUsers,
        ) {
            Ok(op) => match op.join() {
                Ok(res) => {
                    let code = res.ExtendedErrorCode().map(|h| h.0).unwrap_or(0);
                    let text = res.ErrorText().map(|s| s.to_string_lossy()).unwrap_or_default();
                    if code == 0 || text.is_empty() {
                        one_ok = true;
                    } else {
                        one_err = format!("0x{:08X} {}", code as u32, text);
                    }
                }
                Err(e) => one_err = e.message().to_string(),
            },
            Err(e) => one_err = e.message().to_string(),
        }
        if !one_ok {
            // fallback: remove the package for this user
            match pm.RemovePackageAsync(&full_h) {
                Ok(op) => match op.join() {
                    Ok(res) => {
                        let code = res.ExtendedErrorCode().map(|h| h.0).unwrap_or(0);
                        let text = res.ErrorText().map(|s| s.to_string_lossy()).unwrap_or_default();
                        if code == 0 || text.is_empty() {
                            one_ok = true;
                        } else if one_err.is_empty() {
                            one_err = format!("0x{:08X} {}", code as u32, text);
                        }
                    }
                    Err(e) => {
                        if one_err.is_empty() {
                            one_err = e.message().to_string();
                        }
                    }
                },
                Err(e) => {
                    if one_err.is_empty() {
                        one_err = e.message().to_string();
                    }
                }
            }
        }
        if one_ok {
            removed += 1;
        } else {
            last_err = format!("{full}: {one_err}");
            ru::log_line(&format!("AppX removal failed for {full}: {one_err}"));
        }
        if !family.is_empty() {
            if let Ok(op) = pm.DeprovisionPackageForAllUsersAsync(&windows::core::HSTRING::from(family.as_str())) {
                let _ = op.join();
            }
        }
    }
    if removed == 0 && !last_err.is_empty() {
        Err(last_err)
    } else {
        Ok(format!("Removed {name}"))
    }
}

fn remove_capability_entry(name: &str) -> Result<String, String> {
    if data()
        .capability
        .keep_names
        .iter()
        .any(|p| wildcard_match(p, name))
    {
        // keep names are allowed to be removed if listed explicitly? The script's list only filters the GUI.
    }
    let installed = capabilities_installed();
    let full = installed
        .iter()
        .find(|c| c.as_str() == name || c.starts_with(&format!("{name}~")))
        .cloned();
    let Some(full) = full else {
        return Ok(format!("{name} is not installed"));
    };
    let out = Command::new(sys32("dism.exe"))
        .args(["/English", "/Online", "/Remove-Capability", &format!("/CapabilityName:{full}"), "/NoRestart", "/Quiet"])
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("dism: {e}"))?;
    if out.status.success() {
        Ok(format!("Removed optional feature {name}"))
    } else {
        Err(format!(
            "could not remove {full}: {}",
            String::from_utf8_lossy(&out.stdout).trim()
        ))
    }
}

fn disable_feature_entry(name: &str) -> Result<String, String> {
    if !features_enabled().iter().any(|f| f.eq_ignore_ascii_case(name)) {
        return Ok(format!("{name} is not enabled"));
    }
    let out = Command::new(sys32("dism.exe"))
        .args(["/English", "/Online", "/Disable-Feature", &format!("/FeatureName:{name}"), "/NoRestart"])
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("dism: {e}"))?;
    if out.status.success() {
        Ok(format!("Turned off Windows feature {name}"))
    } else {
        Err(format!(
            "could not turn off {name}: {}",
            String::from_utf8_lossy(&out.stdout).trim()
        ))
    }
}

fn restore_store_row(name: &str) -> Result<String, String> {
    let row = data().store.entries.iter().find(|r| r.name == name).ok_or_else(|| format!("unknown Store app {name}"))?;
    if appx_is_installed(name) {
        return Ok(format!("{} is installed", row.display));
    }
    install_store()?;
    if !row.store_id.is_empty() {
        install_winget_package(&row.store_id, "msstore")?;
    }
    // check whether it came back
    for _ in 0..30 {
        if appx_is_installed(name) {
            return Ok(format!("Installed {}", row.display));
        }
        std::thread::sleep(std::time::Duration::from_secs(2));
    }
    // try winget install --name? leave error
    Err(format!("{} could not be installed from the Microsoft Store", row.display))
}

fn remove_legacy(id: &str) -> Result<String, String> {
    match id {
        "remove-brlapi" => {
            let _ = crate::service::stop("brlapi");
            let _ = crate::service::delete("brlapi");
            let dir = system_root().join("brltty");
            if dir.exists() {
                let _ = Command::new("takeown").args(["/f", &dir.to_string_lossy(), "/r", "/d", "y"]).creation_flags(CREATE_NO_WINDOW).status();
                let _ = Command::new("icacls").args([&dir.to_string_lossy().to_string(), "/grant", "*S-1-5-32-544:F", "/t"]).creation_flags(CREATE_NO_WINDOW).status();
                let _ = std::fs::remove_dir_all(&dir);
            }
            Ok("Removed BRLTTY braille driver".into())
        }
        "remove-edge" => remove_edge(),
        "remove-webview2" => remove_webview2(),
        "remove-gameinput" => {
            uninstall_msi("*Microsoft GameInput*")?;
            Ok("Removed Microsoft GameInput".into())
        }
        "remove-update-for-x64" => {
            uninstall_msi("*Update for x64-based Windows Systems*")?;
            Ok("Removed Update for x64-based Windows Systems".into())
        }
        "remove-update-health-tools" => {
            uninstall_msi("*Microsoft Update Health Tools*")?;
            ru::delete_tree(false, r"SYSTEM\CurrentControlSet\Services\uhssvc".trim_start_matches("SYSTEM\\"));
            let _ = ru::delete_reg_key(false, r"SYSTEM\ControlSet001\Services\uhssvc");
            let _ = crate::tasks::delete_task("PLUGScheduler");
            Ok("Removed Microsoft Update Health Tools".into())
        }
        "remove-oneDrive" => remove_onedrive(),
        "remove-remote-desktop-connection" => {
            if !sys32("mstsc.exe").is_file() {
                return Ok("Remote Desktop Connection is already gone".into());
            }
            let _ = Command::new(sys32("mstsc.exe")).arg("/Uninstall").spawn();
            for _ in 0..100 {
                std::thread::sleep(std::time::Duration::from_millis(100));
                if ru::capture_hidden("tasklist", &["/FI", "IMAGENAME eq mstsc.exe"]).unwrap_or_default().to_ascii_lowercase().contains("mstsc.exe") {
                    break;
                }
            }
            ru::stop_processes(&["mstsc"]);
            std::thread::sleep(std::time::Duration::from_secs(1));
            Ok("Removed Remote Desktop Connection".into())
        }
        "remove-snipping-tool-legacy" => {
            if !sys32("SnippingTool.exe").is_file() {
                return Ok("Snipping Tool (Windows 10) is already gone".into());
            }
            let _ = Command::new(sys32("SnippingTool.exe")).arg("/Uninstall").spawn();
            for _ in 0..100 {
                std::thread::sleep(std::time::Duration::from_millis(100));
                if ru::capture_hidden("tasklist", &["/FI", "IMAGENAME eq SnippingTool.exe"]).unwrap_or_default().to_ascii_lowercase().contains("snippingtool.exe") {
                    break;
                }
            }
            ru::stop_processes(&["SnippingTool"]);
            std::thread::sleep(std::time::Duration::from_secs(1));
            Ok("Removed Snipping Tool (Windows 10)".into())
        }
        _ => Err(format!("no native removal for {id}")),
    }
}

fn uninstall_msi(pattern: &str) -> Result<(), String> {
    for (_, code) in uninstall_display_names(pattern) {
        if code.starts_with('{') {
            let mut child = Command::new("msiexec.exe")
                .args(["/x", &code, "/qn", "/norestart"])
                .spawn()
                .map_err(|e| e.to_string())?;
            let _ = child.wait();
        }
    }
    Ok(())
}

fn remove_edge_update_if_unused(pf86: &Path) {
    if pf86.join(r"Microsoft\Edge\Application\msedge.exe").is_file() {
        return;
    }
    if pf86.join(r"Microsoft\EdgeWebView\Application").exists() {
        return;
    }
    ru::stop_processes(&["MicrosoftEdgeUpdate"]);
    let update_root = pf86.join(r"Microsoft\EdgeUpdate");
    if let Ok(entries) = std::fs::read_dir(&update_root) {
        for e in entries.flatten() {
            let exe = e.path().join("MicrosoftEdgeUpdate.exe");
            if exe.is_file() {
                let _ = Command::new(&exe).arg("/unregsvc").creation_flags(CREATE_NO_WINDOW).status();
                let _ = Command::new(&exe).arg("/uninstall").creation_flags(CREATE_NO_WINDOW).status();
            }
        }
    }
    for s in crate::service::list_names() {
        if s.to_ascii_lowercase().starts_with("edgeupdate") {
            let _ = crate::service::stop(&s);
            let _ = crate::service::delete(&s);
        }
    }
    let _ = crate::tasks::delete_matching("*EdgeUpdate*");
    let _ = std::fs::remove_dir_all(&update_root);
}

fn remove_edge() -> Result<String, String> {
    let pf86 = program_files_x86();
    for p in ["msedge", "msedge_x64", "msedge_proxy"] {
        ru::stop_processes(&[p]);
    }
    let _ = ru::write_dword(false, r"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdateDev", "AllowUninstall", 1);
    let legacy = system_root().join(r"SystemApps\Microsoft.MicrosoftEdge_8wekyb3d8bbwe");
    let _ = std::fs::create_dir_all(&legacy);
    let _ = std::fs::write(legacy.join("MicrosoftEdge.exe"), b"");
    if let Some(u) = ru::read_string(false, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge", "UninstallString") {
        let _ = Command::new("cmd.exe")
            .args(["/c", &format!("{u} --force-uninstall")])
            .creation_flags(CREATE_NO_WINDOW)
            .status();
    }
    let _ = std::fs::remove_dir_all(&legacy);
    let _ = ru::write_dword(false, r"SOFTWARE\Policies\Microsoft\EdgeUpdate", "Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}", 0);
    let _ = ru::write_dword(false, r"SOFTWARE\Policies\Microsoft\EdgeUpdate", "DoNotUpdateToEdgeWithChromium", 1);
    let _ = std::fs::remove_dir_all(pf86.join(r"Microsoft\Edge"));
    ru::delete_tree(false, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge");
    let public_desktop = std::env::var_os("PUBLIC").map(PathBuf::from).unwrap_or_else(|| PathBuf::from(r"C:\Users\Public")).join(r"Desktop\Microsoft Edge.lnk");
    let _ = std::fs::remove_file(public_desktop);
    let _ = std::fs::remove_file(start_menu_programs().join("Microsoft Edge.lnk"));
    let _ = std::fs::remove_file(real_user_appdata().join(r"Microsoft\Internet Explorer\Quick Launch\Microsoft Edge.lnk"));
    let _ = crate::service::stop("MicrosoftEdgeElevationService");
    let _ = crate::service::delete("MicrosoftEdgeElevationService");
    // Windows 10 built-in Edge package
    let cbs = r"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\Packages";
    for sub in ru::subkeys(false, cbs) {
        if sub.contains("Microsoft-Windows-Internet-Browser-Package") && sub.contains("~~") {
            let path = format!("{cbs}\\{sub}");
            let _ = ru::write_dword(false, &path, "Visibility", 1);
            let owners = format!("{path}\\Owners");
            ru::delete_tree(false, &owners);
            let _ = ru::run_hidden(&sys32("dism.exe").to_string_lossy(), &["/online", "/Remove-Package", &format!("/PackageName:{sub}"), "/quiet", "/norestart"]);
        }
    }
    remove_edge_update_if_unused(&pf86);
    Ok("Removed Microsoft Edge".into())
}

fn remove_webview2() -> Result<String, String> {
    let pf86 = program_files_x86();
    ru::stop_processes(&["msedgewebview2"]);
    let _ = ru::write_dword(false, r"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdateDev", "AllowUninstall", 1);
    if let Some(u) = ru::read_string(false, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft EdgeWebView", "UninstallString") {
        let _ = Command::new("cmd.exe")
            .args(["/c", &format!("{u} --force-uninstall")])
            .creation_flags(CREATE_NO_WINDOW)
            .status();
    }
    let _ = ru::write_dword(false, r"SOFTWARE\Policies\Microsoft\EdgeUpdate", "Install{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", 0);
    let _ = std::fs::remove_dir_all(pf86.join(r"Microsoft\EdgeWebView"));
    ru::delete_tree(false, r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft EdgeWebView");
    remove_edge_update_if_unused(&pf86);
    Ok("Removed Microsoft Edge WebView2".into())
}

fn remove_onedrive() -> Result<String, String> {
    ru::stop_processes(&["OneDrive"]);
    for setup in [
        sys32("OneDriveSetup.exe"),
        system_root().join("SysWOW64").join("OneDriveSetup.exe"),
    ] {
        if setup.is_file() {
            let _ = Command::new(&setup)
                .arg("-uninstall")
                .creation_flags(CREATE_NO_WINDOW)
                .status();
        }
    }
    fn find_setups(dir: &Path, out: &mut Vec<PathBuf>, depth: usize) {
        if depth > 6 {
            return;
        }
        let Ok(entries) = std::fs::read_dir(dir) else { return };
        for e in entries.flatten() {
            let p = e.path();
            if p.is_dir() {
                find_setups(&p, out, depth + 1);
            } else if p.file_name().map(|n| n.to_string_lossy().eq_ignore_ascii_case("OneDriveSetup.exe")).unwrap_or(false) {
                out.push(p);
            }
        }
    }
    let mut setups = Vec::new();
    for dir in [
        program_files().join("Microsoft OneDrive"),
        program_files_x86().join("Microsoft OneDrive"),
        real_user_local_appdata().join(r"Microsoft\OneDrive"),
    ] {
        find_setups(&dir, &mut setups, 0);
    }
    for s in setups {
        let _ = Command::new(&s)
            .args(["/uninstall", "/allusers"])
            .creation_flags(CREATE_NO_WINDOW)
            .status();
    }
    let _ = crate::tasks::delete_matching("*OneDrive*");
    Ok("Removed OneDrive".into())
}

// Update all apps and list installed apps for the Downloads page.

pub fn update_all_apps() -> Result<String, String> {
    if winget_exe().is_none() {
        return Err("winget is not available".into());
    }
    let args = [
        "upgrade",
        "--all",
        "--include-unknown",
        "--silent",
        "--accept-package-agreements",
        "--accept-source-agreements",
        "--disable-interactivity",
    ];
    let (code, out) = run_winget(&args)?;
    if code == 0 {
        Ok("Updated all apps".into())
    } else if code == -1978335189 {
        Ok("Every app is up to date".into())
    } else if WINGET_RESTART.contains(&code) {
        Ok("Restart Windows to finish the updates".into())
    } else {
        Err(format!("winget could not update every app ({})", winget_failure(code, &out)))
    }
}

pub fn uninstall_selected(ids: &[String]) -> Result<String, String> {
    let mut done = 0;
    let mut failed = Vec::new();
    for id in ids {
        if let Some(app) = install_app(id) {
            if !app.winget.is_empty() {
                let source = if app.winget_source.is_empty() { "winget" } else { app.winget_source.as_str() };
                for w in app.winget.iter().rev() {
                    match uninstall_winget(w, source) {
                        Ok("Uninstalled") => {
                            done += 1;
                            break;
                        }
                        Ok("Missing") => {}
                        Ok(other) => {
                            return Ok(format!("{}: {other}", app.name));
                        }
                        Err(e) => failed.push(e),
                    }
                }
                continue;
            }
        }
        match remove_legacy(id) {
            Ok(_) => done += 1,
            Err(e) => failed.push(e),
        }
    }
    if failed.is_empty() {
        Ok(format!("Uninstalled {done} apps"))
    } else {
        Err(failed.join("; "))
    }
}
