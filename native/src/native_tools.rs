// Native implementations of the remaining Tools and OneClick Actions.

use std::path::{Path, PathBuf};
use std::process::{Command, Stdio};
use std::time::{SystemTime, UNIX_EPOCH};
use winreg::enums::*;

use crate::reg_util as ru;
use std::sync::Mutex;
static ONECLICK_SKIP: Mutex<Vec<String>> = Mutex::new(Vec::new());

fn sys32(name: &str) -> PathBuf {
    ru::system_root().join("System32").join(name)
}

fn program_files() -> PathBuf {
    std::env::var_os("ProgramFiles").map(PathBuf::from).unwrap_or_else(|| PathBuf::from(r"C:\Program Files"))
}

fn program_files_x86() -> PathBuf {
    std::env::var_os("ProgramFiles(x86)")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Program Files (x86)"))
}

fn start_menu_programs() -> PathBuf {
    ru::program_data().join(r"Microsoft\Windows\Start Menu\Programs")
}

fn open_url(url: &str) -> Result<(), String> {
    crate::action::open_target(url, &[])
}

fn spawn_file(path: &Path, args: &[&str]) -> Result<(), String> {
    if !path.exists() {
        return Err(format!("{} is missing", path.display()));
    }
    Command::new(path)
        .args(args)
        .spawn()
        .map(|_| ())
        .map_err(|e| format!("{}: {e}", path.display()))
}

fn wait_file(path: &Path, args: &[&str]) -> Result<i32, String> {
    if !path.exists() {
        return Err(format!("{} is missing", path.display()));
    }
    let status = Command::new(path).args(args).status().map_err(|e| format!("{}: {e}", path.display()))?;
    Ok(status.code().unwrap_or(-1))
}

fn seven_zip() -> Result<PathBuf, String> {
    let z = program_files().join("7-Zip").join("7z.exe");
    if z.is_file() {
        return Ok(z);
    }
    let _ = Command::new("winget")
        .args([
            "install", "--id", "7zip.7zip", "--exact", "--silent", "--accept-package-agreements",
            "--accept-source-agreements",
        ])
        .status();
    if z.is_file() {
        Ok(z)
    } else {
        Err("7-Zip is not installed, and winget could not install it".into())
    }
}

fn expand_archive(archive: &Path, dir: &Path) -> Result<(), String> {
    if dir.exists() {
        let _ = std::fs::remove_dir_all(dir);
    }
    let z = seven_zip()?;
    let out_arg = format!("-o{}", dir.display());
    let code = wait_file(&z, &["x", &archive.to_string_lossy(), &out_arg, "-y"])?;
    if code == 0 {
        Ok(())
    } else {
        Err(format!("{} could not be unpacked", archive.display()))
    }
}

fn wildcard_match(pattern: &str, text: &str) -> bool {
    let p = pattern.to_ascii_lowercase();
    let t = text.to_ascii_lowercase();
    if !p.contains('*') {
        return p == t;
    }
    let parts: Vec<&str> = p.split('*').collect();
    let mut pos = 0usize;
    for (i, part) in parts.iter().enumerate() {
        if part.is_empty() {
            continue;
        }
        if i == 0 && !t.starts_with(part) {
            return false;
        }
        if i == parts.len() - 1 && !t.ends_with(part) {
            return false;
        }
        if let Some(found) = t[pos..].find(part) {
            pos += found + part.len();
        } else {
            return false;
        }
    }
    true
}

fn downloads_dir() -> PathBuf {
    std::env::var_os("USERPROFILE")
        .map(PathBuf::from)
        .unwrap_or_else(|| PathBuf::from(r"C:\Users\Default"))
        .join("Downloads")
}

fn newest_download(like: &str, not_like: &str) -> Option<PathBuf> {
    let dir = downloads_dir();
    let mut best: Option<(SystemTime, PathBuf)> = None;
    for entry in std::fs::read_dir(dir).ok()?.flatten() {
        let path = entry.path();
        if !path.is_file() {
            continue;
        }
        let name = entry.file_name().to_string_lossy().into_owned();
        if !wildcard_match(like, &name) || (!not_like.is_empty() && wildcard_match(not_like, &name)) {
            continue;
        }
        let modified = entry.metadata().and_then(|m| m.modified()).unwrap_or(UNIX_EPOCH);
        if best.as_ref().map(|(t, _)| modified > *t).unwrap_or(true) {
            best = Some((modified, path));
        }
    }
    best.map(|(_, p)| p)
}

fn get_driver_package(like: &str, not_like: &str, page: &str, vendor: &str) -> Result<PathBuf, String> {
    if let Some(path) = newest_download(like, not_like) {
        return Ok(path);
    }
    let _ = open_url(page);
    Err(format!(
        "no {vendor} driver package ({like}) in your Downloads folder: download the full driver from the page that just opened, then press again"
    ))
}

fn remove_path(path: &Path) {
    if path.is_dir() {
        let _ = std::fs::remove_dir_all(path);
    } else if path.is_file() {
        let _ = std::fs::remove_file(path);
    }
}

fn remove_run_values(names: &[&str], keys: &[bool]) {
    // keys: true = HKCU, false = HKLM
    let run_paths = [
        (true, "Software\\Microsoft\\Windows\\CurrentVersion\\Run"),
        (true, "Software\\Microsoft\\Windows\\CurrentVersion\\RunOnce"),
        (false, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run"),
        (false, "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\RunOnce"),
        (false, "SOFTWARE\\WOW6432Node\\Microsoft\\Windows\\CurrentVersion\\Run"),
    ];
    for (hkcu, path) in run_paths {
        if !keys.contains(&hkcu) {
            continue;
        }
        for value in ru::value_names(hkcu, path) {
            if names.iter().any(|n| wildcard_match(n, &value)) {
                let _ = ru::delete_value(hkcu, path, &value);
            }
        }
    }
}

fn remove_driver_services(names: &[&str]) {
    for n in names {
        let _ = crate::service::stop(n);
        let _ = crate::service::delete(n);
    }
}

fn uninstall_msi_like(pattern: &str) {
    for path in [
        r"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",
        r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
    ] {
        for sub in ru::subkeys(false, path) {
            let key_path = format!(r"{path}\{sub}");
            if let Some(name) = ru::read_string(false, &key_path, "DisplayName") {
                if wildcard_match(pattern, &name) && sub.starts_with('{') {
                    let code = wait_file(&sys32("msiexec.exe"), &["/x", &sub, "/qn", "/norestart"]).unwrap_or(-1);
                    let _ = code;
                }
            }
        }
    }
}

fn find_file_in(dir: &Path, pattern: &str) -> Option<PathBuf> {
    fn walk(dir: &Path, pattern: &str, depth: usize, out: &mut Vec<PathBuf>) {
        if depth > 3 {
            return;
        }
        let Ok(entries) = std::fs::read_dir(dir) else { return };
        for entry in entries.flatten() {
            let path = entry.path();
            if path.is_dir() {
                walk(&path, pattern, depth + 1, out);
            } else if let Some(name) = path.file_name().and_then(|n| n.to_str()) {
                if wildcard_match(pattern, name) {
                    out.push(path);
                }
            }
        }
    }
    let mut out = Vec::new();
    walk(dir, pattern, 0, &mut out);
    out.sort_by_key(|p| std::fs::metadata(p).and_then(|m| m.modified()).ok());
    out.pop()
}

fn curl_text(url: &str) -> Result<String, String> {
    let out = Command::new("curl.exe")
        .args(["-L", "--fail", "--silent", "--show-error", url])
        .output()
        .map_err(|e| format!("curl: {e}"))?;
    if out.status.success() {
        Ok(String::from_utf8_lossy(&out.stdout).into_owned())
    } else {
        Err(format!("could not fetch {url}"))
    }
}

// ---- Checks ----

fn board_info() -> (String, String, String) {
    let board = crate::wmi::query_first("root\\cimv2", "SELECT Manufacturer, Product FROM Win32_BaseBoard").unwrap_or_default();
    let bios = crate::wmi::query_first("root\\cimv2", "SELECT SMBIOSBIOSVersion, ReleaseDate FROM Win32_BIOS").unwrap_or_default();
    let vendor = board.get("Manufacturer").cloned().unwrap_or_default();
    let product = board.get("Product").cloned().unwrap_or_default();
    let version = bios.get("SMBIOSBIOSVersion").cloned().unwrap_or_default();
    (vendor, product, version)
}

fn bios_check() -> Result<String, String> {
    let (vendor, product, version) = board_info();
    let query = format!("{vendor} {product} BIOS");
    let url = format!("https://www.google.com/search?q={}", query.replace(' ', "+"));
    let _ = open_url(&url);
    Ok(format!(
        "Motherboard: {vendor} {product}, BIOS {version}. Turn on XMP/DOCP/EXPO and ReBAR; fans on performance; TPM and Secure Boot on for anti-cheat games"
    ))
}

fn monitor_test() -> Result<String, String> {
    open_url("https://www.testufo.com/framerates#count=6&background=none&pps=1920")?;
    Ok("Opened TestUFO. Use the monitor's highest refresh rate and overdrive without overshoot".into())
}

fn storage_check() -> Result<String, String> {
    use std::os::windows::ffi::OsStrExt;
    use windows::core::PCWSTR;
    use windows::Win32::Storage::FileSystem::{GetDiskFreeSpaceExW, GetLogicalDrives};
    let mask = unsafe { GetLogicalDrives() };
    let mut lines = Vec::new();
    for i in 0..26u32 {
        if mask & (1 << i) == 0 {
            continue;
        }
        let letter = (b'A' + i as u8) as char;
        let root = format!("{letter}:\\");
        let wide: Vec<u16> = std::ffi::OsStr::new(&root).encode_wide().chain(std::iter::once(0)).collect();
        let mut free = 0u64;
        let mut total = 0u64;
        let mut total_free = 0u64;
        let ok = unsafe {
            GetDiskFreeSpaceExW(
                PCWSTR(wide.as_ptr()),
                Some(&mut free),
                Some(&mut total),
                Some(&mut total_free),
            )
        };
        if ok.is_ok() && total > 0 {
            let pct = (free as f64 / total as f64 * 100.0).round() as u64;
            lines.push(format!("{letter}: {pct}% free ({} of {} GB)", free / 1_073_741_824, total / 1_073_741_824));
        }
    }
    let _ = Command::new("explorer.exe").arg("shell:MyComputerFolder").spawn();
    Ok(lines.join("; "))
}

fn polling_tool(exe_name: &str, asset: &str, shortcut: &str) -> Result<String, String> {
    let dir = if exe_name == "Polling" {
        program_files_x86().join("Polling")
    } else {
        program_files_x86().join("Mouse Movement Recorder")
    };
    let exe = dir.join(format!("{exe_name}.exe"));
    if !exe.is_file() {
        ru::save_akari_file(asset, &exe)?;
    }
    let _ = ru::create_shortcut(
        &start_menu_programs().join(format!("{shortcut}.lnk")),
        &exe.to_string_lossy(),
        "",
        &dir.to_string_lossy(),
    );
    spawn_file(&exe, &[])?;
    Ok(format!("Opened {shortcut}"))
}

// ---- Cleanup / drivers ----

struct DriverPackage {
    published: String,
    original: String,
    provider: String,
    class: String,
    version: String,
    date: String,
}

fn driver_packages() -> Vec<DriverPackage> {
    let out = Command::new("pnputil")
        .args(["/enum-drivers"])
        .output()
        .map(|o| String::from_utf8_lossy(&o.stdout).into_owned())
        .unwrap_or_default();
    let mut list = Vec::new();
    let mut current = DriverPackage {
        published: String::new(),
        original: String::new(),
        provider: String::new(),
        class: String::new(),
        version: String::new(),
        date: String::new(),
    };
    let flush = |cur: &mut DriverPackage, list: &mut Vec<DriverPackage>| {
        if !cur.published.is_empty() {
            list.push(DriverPackage {
                published: cur.published.clone(),
                original: cur.original.clone(),
                provider: cur.provider.clone(),
                class: cur.class.clone(),
                version: cur.version.clone(),
                date: cur.date.clone(),
            });
        }
        cur.published.clear();
        cur.original.clear();
        cur.provider.clear();
        cur.class.clear();
        cur.version.clear();
        cur.date.clear();
    };
    for line in out.lines() {
        let t = line.trim();
        if t.is_empty() {
            flush(&mut current, &mut list);
            continue;
        }
        if let Some((k, v)) = t.split_once(':') {
            let k = k.trim().to_ascii_lowercase();
            let v = v.trim().to_string();
            if k.contains("published name") {
                current.published = v;
            } else if k.contains("original name") {
                current.original = v;
            } else if k.contains("provider") {
                current.provider = v;
            } else if k == "class name" || k == "class" {
                current.class = v;
            } else if k.contains("driver version") {
                current.version = v;
            } else if k == "date" {
                current.date = v;
            }
        }
    }
    flush(&mut current, &mut list);
    list
}

fn version_parts(v: &str) -> Vec<u64> {
    v.split(|c: char| !c.is_ascii_digit())
        .filter(|s| !s.is_empty())
        .filter_map(|s| s.parse().ok())
        .collect()
}

fn cleanup_old_drivers() -> Result<String, String> {
    let pkgs = driver_packages();
    let mut groups: std::collections::HashMap<String, Vec<DriverPackage>> = std::collections::HashMap::new();
    for p in pkgs {
        let base = Path::new(&p.original)
            .file_name()
            .map(|n| n.to_string_lossy().to_ascii_lowercase())
            .unwrap_or_else(|| p.original.to_ascii_lowercase());
        let key = format!("{base}|{}|{}", p.provider.to_ascii_lowercase(), p.class.to_ascii_lowercase());
        groups.entry(key).or_default().push(p);
    }
    let mut total = 0;
    let mut deleted = 0;
    for (_, mut list) in groups {
        if list.len() < 2 {
            continue;
        }
        list.sort_by(|a, b| {
            version_parts(&b.version)
                .cmp(&version_parts(&a.version))
                .then_with(|| b.date.cmp(&a.date))
        });
        for old in list.into_iter().skip(1) {
            total += 1;
            let ok = Command::new("pnputil")
                .args(["/delete-driver", &old.published])
                .status()
                .map(|s| s.success())
                .unwrap_or(false);
            if ok {
                deleted += 1;
            }
        }
    }
    Ok(format!("Deleted {deleted} of {total} old driver packages"))
}

fn controller_overclock() -> Result<String, String> {
    let temp = ru::system_root().join("Temp").join("hidusbf.zip");
    ru::save_akari_file("hidusbf.zip", &temp)?;
    let root = program_files_x86().join("hidusbf");
    expand_archive(&temp, &root)?;
    if let Ok(entries) = std::fs::read_dir(&root) {
        for entry in entries.flatten() {
            let p = entry.path();
            if p.is_dir() {
                if let Some(name) = p.file_name().and_then(|n| n.to_str()) {
                    if name.to_ascii_lowercase().starts_with("hidusbf") {
                        if let Ok(children) = std::fs::read_dir(&p) {
                            for child in children.flatten() {
                                let dest = root.join(child.file_name());
                                let _ = std::fs::rename(child.path(), dest);
                            }
                        }
                        let _ = std::fs::remove_dir_all(&p);
                    }
                }
            }
        }
    }
    let setup = root.join("DRIVER").join("Setup.exe");
    let inf = root.join("DRIVER").join("HIDUSBF_AS.INF");
    let _ = wait_file(
        &sys32("rundll32.exe"),
        &["setupapi.dll,InstallHinfSection", "DefaultInstall", "132", &inf.to_string_lossy()],
    );
    let _ = ru::create_shortcut(
        &start_menu_programs().join("hidusbf Setup.lnk"),
        &setup.to_string_lossy(),
        "",
        &setup.parent().map(|p| p.to_string_lossy().into_owned()).unwrap_or_default(),
    );
    spawn_file(&setup, &[])?;
    Ok("Installed hidusbf and opened its Setup".into())
}

fn initialize_driver_ddu() -> Result<(), String> {
    let exe = ru::system_root().join("Temp").join("ddu.exe");
    let dir = ru::system_root().join("Temp").join("ddu");
    ru::save_akari_file("ddu.exe", &exe)?;
    expand_archive(&exe, &dir)?;
    let cfg = dir.join("Settings").join("Settings.xml");
    if let Some(parent) = cfg.parent() {
        let _ = std::fs::create_dir_all(parent);
    }
    if cfg.exists() {
        let mut perms = std::fs::metadata(&cfg).map_err(|e| e.to_string())?.permissions();
        perms.set_readonly(false);
        let _ = std::fs::set_permissions(&cfg, perms);
    }
    std::fs::write(&cfg, include_bytes!("../../src/Tweaks/OneClick/Prepare/Files/ddu-settings.xml"))
        .map_err(|e| e.to_string())?;
    let mut perms = std::fs::metadata(&cfg).map_err(|e| e.to_string())?.permissions();
    perms.set_readonly(true);
    let _ = std::fs::set_permissions(&cfg, perms);
    Ok(())
}

fn ddu_exe() -> PathBuf {
    ru::system_root().join("Temp").join("ddu").join("Display Driver Uninstaller.exe")
}

fn ddu_clean() -> Result<String, String> {
    initialize_driver_ddu()?;
    let exe = ddu_exe();
    let code = wait_file(
        &exe,
        &["-CleanSoundBlaster", "-CleanRealtek", "-CleanAllGpus", "-Restart"],
    )?;
    Ok(format!("Display Driver Uninstaller finished (exit code {code})"))
}

fn ddu_manual() -> Result<String, String> {
    initialize_driver_ddu()?;
    let exe = ddu_exe();
    let code = wait_file(&exe, &[])?;
    Ok(format!("Display Driver Uninstaller closed (exit code {code})"))
}

fn nvidia_driver_url() -> Result<String, String> {
    let lookup = "https://gfwsl.geforce.com/services_toolkit/services/com/nvidia/services/AjaxDriverService.php?func=DriverManualLookup&psid=120&pfid=929&osID=57&languageCode=1033&isWHQL=1&dch=1&sort1=0&numberOfResults=1";
    let text = curl_text(lookup)?;
    let pos = text.find("\"downloadInfo\"").ok_or("NVIDIA's driver lookup gave no version")?;
    let rest = &text[pos..];
    let vpos = rest.find("\"Version\"").ok_or("NVIDIA's driver lookup gave no version")?;
    let after = &rest[vpos + "\"Version\"".len()..];
    let colon = after.find(':').ok_or("NVIDIA's driver lookup gave no version")?;
    let tail = after[colon + 1..].trim_start();
    if !tail.starts_with('"') {
        return Err("NVIDIA's driver lookup gave no version".into());
    }
    let end = tail[1..].find('"').ok_or("NVIDIA's driver lookup gave no version")?;
    let version = &tail[1..1 + end];
    if version.is_empty() {
        return Err("NVIDIA's driver lookup gave no version".into());
    }
    Ok(format!(
        "https://international.download.nvidia.com/Windows/{v}/{v}-desktop-win10-win11-64bit-international-dch-whql.exe",
        v = version
    ))
}

fn driver_amd() -> Result<String, String> {
    let html = curl_text("https://www.amd.com/en/support/download/drivers.html")?;
    let mut candidate = String::new();
    let mut search = html.as_str();
    while let Some(pos) = search.find("https://drivers.amd.com/drivers/installer/") {
        let rest = &search[pos..];
        let end = rest
            .find(|c: char| c == '"' || c == '\'' || c == ' ' || c == '<' || c == '>')
            .unwrap_or(rest.len());
        let url = &rest[..end];
        if url.contains("minimalsetup") && url.ends_with("_web.exe") {
            candidate = url.to_string();
            break;
        }
        search = &search[pos + 1..];
    }
    if candidate.is_empty() {
        return Err("AMD's driver page has no Adrenalin setup link (the page changed?)".into());
    }
    let exe = ru::system_root().join("Temp").join("amddriver.exe");
    ru::download_to(&candidate, &exe)?;
    spawn_file(&exe, &[])?;
    Ok("Downloaded AMD's Adrenalin setup and started it".into())
}

fn replace_all(path: &Path, replacements: &[(&str, &str)]) {
    if let Ok(text) = std::fs::read_to_string(path) {
        let mut out = text;
        for (a, b) in replacements {
            out = out.replace(a, b);
        }
        let _ = std::fs::write(path, out);
    }
}

fn driver_amd_debloat() -> Result<String, String> {
    let pkg = get_driver_package(
        "*amd-software-adrenalin-edition*.exe",
        "*minimalsetup*",
        "https://www.amd.com/en/support/download/drivers.html",
        "AMD",
    )?;
    let dir = ru::system_root().join("Temp").join("amddriver");
    expand_archive(&pkg, &dir)?;
    for name in [
        "AMDAUEPInstaller", "AMDCOMPUTE", "AMDLinkDriverUpdate", "AMDRELAUNCHER", "AMDScoSupportTypeUpdate",
        "AMDUpdater", "AMDUWPLauncher", "EnableWindowsDriverSearch", "InstallUEP", "ModifyLinkUpdate",
    ] {
        let f = dir.join("Config").join(format!("{name}.xml"));
        replace_all(
            &f,
            &[("<Enabled>true</Enabled>", "<Enabled>false</Enabled>"), ("<Hidden>true</Hidden>", "<Hidden>false</Hidden>")],
        );
    }
    for f in [dir.join("Config").join("InstallManifest.json"), dir.join("Bin64").join("cccmanifest_64.json")] {
        if let Ok(text) = std::fs::read_to_string(&f) {
            let out = text.replace("\"InstallByDefault\" : \"Yes\"", "\"InstallByDefault\" : \"No\"");
            let _ = std::fs::write(f, out);
        }
    }
    let _ = wait_file(&dir.join("Bin64").join("ATISetup.exe"), &["-INSTALL", "-VIEW:2"]);
    remove_run_values(&["AMDNoiseSuppression", "StartRSX"], &[true]);
    let _ = ru::run_hidden("schtasks", &["/Delete", "/TN", "StartCN", "/F"]);
    remove_driver_services(&[
        "AMD Crash Defender Service", "amdfendr", "amdfendrmgr", "amdacpbus", "AMDSAFD", "AtiHDAudioService",
    ]);
    remove_path(&ru::program_data().join(r"Microsoft\Windows\Start Menu\Programs\AMD Bug Report Tool"));
    remove_path(&ru::system_root().join("SysWOW64").join("AMDBugReportTool.exe"));
    uninstall_msi_like("*AMD Install Manager*");
    remove_path(&pkg);
    remove_path(&dir);
    let drive = std::env::var("SystemDrive").unwrap_or_else(|_| "C:".into());
    remove_path(&PathBuf::from(drive).join("AMD"));
    Ok("Installed the AMD driver (debloated)".into())
}

fn driver_intel_debloat() -> Result<String, String> {
    let pkg = get_driver_package(
        "gfx_win_*.exe",
        "",
        "https://www.intel.com/content/www/us/en/search.html#sortCriteria=%40lastmodifieddt%20descending&f-operatingsystem_en=Windows%2011%20Family*&f-downloadtype=Drivers&cf-tabfilter=Downloads",
        "Intel",
    )?;
    let drive = std::env::var("SystemDrive").unwrap_or_else(|_| "C:".into());
    let dir = PathBuf::from(&drive).join("inteldriver");
    expand_archive(&pkg, &dir)?;
    let _ = wait_file(&dir.join("Installer.exe"), &["-f", "--noExtras", "--terminateProcesses", "-s"]);
    if let Some(igs) = find_file_in(&dir.join("Resources").join("Extras"), "IntelGraphicsSoftware_*.exe") {
        let _ = wait_file(&igs, &["/s"]);
    }
    remove_run_values(&["Intel\u{00ae} Graphics Software"], &[true, false]);
    remove_driver_services(&["IntelGFXFWupdateTool", "cplspcon", "CtaChildDriver", "GSCAuxDriver", "GSCx64"]);
    ru::stop_processes(&["IntelGraphicsSoftware", "PresentMonService"]);
    remove_path(&pkg);
    remove_path(&dir);
    remove_path(&PathBuf::from(&drive).join("Intel"));
    Ok("Installed the Intel graphics driver (debloated)".into())
}

fn driver_nvidia() -> Result<String, String> {
    let url = nvidia_driver_url()?;
    let exe = ru::system_root().join("Temp").join("nvidiadriver.exe");
    ru::download_to(&url, &exe)?;
    spawn_file(&exe, &[])?;
    Ok("Downloaded the latest NVIDIA driver and started its installer".into())
}

fn driver_nvidia_debloat() -> Result<String, String> {
    let url = nvidia_driver_url()?;
    let exe = ru::system_root().join("Temp").join("nvidiadriver.exe");
    let dir = ru::system_root().join("Temp").join("nvidiadriver");
    ru::download_to(&url, &exe)?;
    expand_archive(&exe, &dir)?;
    for p in [
        "Display.Nview", "FrameViewSDK", "HDAudio", "MSVCRT", "NvApp.MessageBus", "NvBackend", "NvContainer", "NvCpl",
        "NvDLISR", "NVPCF", "NvTelemetry", "NvVAD", "PhysX", "PPC", "ShadowPlay", "NvApp\\CEF", "NvApp\\osc",
        "NvApp\\Plugins", "NvApp\\UpgradeConsent", "NvApp\\www", "NvApp\\7z.dll", "NvApp\\7z.exe",
        "NvApp\\DarkModeCheck.exe", "NvApp\\InstallerExtension.dll", "NvApp\\NvApp.nvi", "NvApp\\NvAppApi.dll",
        "NvApp\\NvAppExt.dll", "NvApp\\NvConfigGenerator.dll",
    ] {
        remove_path(&dir.join(p));
    }
    let _ = wait_file(&dir.join("setup.exe"), &["-s", "-noreboot", "-noeula", "-clean"]);
    let nvp = ru::system_root().join("Temp").join("nvp.appx");
    if ru::save_akari_file("nvp.appx", &nvp).is_ok() {
        let _ = Command::new("explorer.exe").arg(&nvp).spawn();
    }
    remove_path(&exe);
    let drive = std::env::var("SystemDrive").unwrap_or_else(|_| "C:".into());
    remove_path(&PathBuf::from(drive).join("NVIDIA"));
    Ok("Installed the NVIDIA driver (debloated)".into())
}

// ---- Fixes / refresh / setup ----

fn run_repair_step(exe: &Path, args: &[&str], ok_codes: &[i32]) -> Result<(), String> {
    let code = wait_file(exe, args)?;
    if code == 0 || ok_codes.contains(&code) {
        Ok(())
    } else {
        Err(format!("{} failed (exit code {code})", exe.display()))
    }
}

fn system_repair() -> Result<String, String> {
    run_repair_step(&sys32("chkdsk.exe"), &["/scan", "/perf"], &[1, 2])?;
    run_repair_step(&sys32("sfc.exe"), &["/scannow"], &[])?;
    run_repair_step(&sys32("dism.exe"), &["/Online", "/Cleanup-Image", "/RestoreHealth"], &[3010])?;
    Ok("System repair: done".into())
}

fn windows_update_reset() -> Result<String, String> {
    let services = ["BITS", "wuauserv", "appidsvc", "cryptsvc"];
    for s in services.iter().chain(["UsoSvc", "WaaSMedicSvc"].iter()) {
        let _ = crate::service::stop(s);
    }
    // clear BITS queue and old download cache
    if let Some(pd) = std::env::var_os("ProgramData") {
        let dir = PathBuf::from(pd).join(r"Microsoft\Network\Downloader");
        if let Ok(entries) = std::fs::read_dir(&dir) {
            for e in entries.flatten() {
                let name = e.file_name().to_string_lossy().to_string();
                if wildcard_match("qmgr*.dat", &name) {
                    let _ = std::fs::remove_file(e.path());
                }
            }
        }
    }
    let sw = ru::system_root().join("SoftwareDistribution");
    remove_path(&sw.join("Download.bak"));
    remove_path(&ru::system_root().join("WindowsUpdate.log"));
    let download = sw.join("Download");
    if download.exists() {
        let _ = std::fs::rename(&download, sw.join("Download.bak"));
    }
    let dlls = [
        "atl.dll", "urlmon.dll", "mshtml.dll", "shdocvw.dll", "browseui.dll", "jscript.dll", "vbscript.dll",
        "scrrun.dll", "msxml.dll", "msxml3.dll", "msxml6.dll", "actxprxy.dll", "softpub.dll", "wintrust.dll",
        "dssenh.dll", "rsaenh.dll", "gpkcsp.dll", "sccbase.dll", "slbcsp.dll", "cryptdlg.dll", "oleaut32.dll",
        "ole32.dll", "shell32.dll", "initpki.dll", "wuapi.dll", "wuaueng.dll", "wuaueng1.dll", "wucltui.dll",
        "wups.dll", "wups2.dll", "wuweb.dll", "qmgr.dll", "qmgrprxy.dll", "wucltux.dll", "muweb.dll", "wuwebv.dll",
    ];
    for dll in dlls {
        let _ = Command::new(sys32("regsvr32.exe"))
            .args(["/s", dll])
            .stdout(Stdio::null())
            .stderr(Stdio::null())
            .status();
    }
    for (path, name) in [
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate", "AccountDomainSid"),
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate", "PingID"),
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate", "SusClientId"),
        (r"SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork"),
        (r"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Settings", "DisableSendGenericDriverNotFoundToWER"),
        (r"SOFTWARE\Policies\Microsoft\Windows\DeviceInstall\Settings", "DisableSendRequestAdditionalSoftwareToWER"),
        (r"SOFTWARE\Policies\Microsoft\Windows\DriverSearching", "DontPromptForWindowsUpdate"),
        (r"SOFTWARE\Policies\Microsoft\Windows\DriverSearching", "DontSearchWindowsUpdate"),
        (r"SOFTWARE\Policies\Microsoft\Windows\DriverSearching", "DriverUpdateWizardWuSearchEnabled"),
        (r"SOFTWARE\Policies\Microsoft\Windows\WindowsStore", "AutoDownload"),
        (r"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode"),
        (r"SOFTWARE\Policies\Microsoft\Windows\Appx", "AllowAutomaticAppArchiving"),
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork"),
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig"),
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate", "AutoDownload"),
        (r"SYSTEM\Maps", "AutoUpdateEnabled"),
        (r"SOFTWARE\Microsoft\Windows\CurrentVersion\Device Installer", "DisableCoInstallers"),
    ] {
        let _ = ru::delete_value(false, path, name);
    }
    let _ = ru::delete_value(false, r"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "SetUpdateNotificationLevel");
    // service account Delivery Optimization setting (HKEY_USERS\S-1-5-20)
    let hku = winreg::RegKey::predef(HKEY_USERS);
    if let Ok(key) = hku.open_subkey_with_flags(
        r"S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings",
        KEY_SET_VALUE,
    ) {
        let _ = key.delete_value("DownloadMode");
    }
    let wu_values = [
        "DoNotConnectToWindowsUpdateInternetLocations", "UpdateServiceUrlAlternate", "WUServer", "WUStatusServer",
        "SetDisableUXWUAccess", "DeferFeatureUpdates", "DeferFeatureUpdatesPeriodInDays", "DeferQualityUpdates",
        "DeferQualityUpdatesPeriodInDays", "ExcludeUpdateClassifications", "SetUpdateNotificationLevel",
        "UpdateNotificationLevel", "NoUpdateNotificationsDuringActiveHours", "TargetReleaseVersion",
        "TargetReleaseVersionInfo", "ProductVersion",
    ];
    let au_values = [
        "NoAutoUpdate", "AUOptions", "UseWUServer", "NoAutoRebootWithLoggedOnUsers", "AUPowerManagement",
        "NoAUShutdownOption", "AlwaysAutoRebootAtScheduledTime", "AutoInstallMinorUpdates",
        "IncludeRecommendedUpdates", "EnableFeaturedSoftware",
    ];
    for hkcu in [false, true] {
        let root = r"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        for n in wu_values {
            let _ = ru::delete_value(hkcu, root, n);
        }
        let au = format!("{root}\\AU");
        for n in au_values {
            let _ = ru::delete_value(hkcu, &au, n);
        }
    }
    let ux = r"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
    for n in [
        "PauseFeatureUpdatesStartTime", "PauseFeatureUpdatesEndTime", "PauseQualityUpdatesStartTime",
        "PauseQualityUpdatesEndTime", "PauseUpdatesStartTime", "PauseUpdatesExpiryTime", "PausedQualityDate",
        "PausedFeatureDate", "PausedFeatureStatus", "PausedQualityStatus", "FlightSettingsMaxPauseDays",
        "BranchReadinessLevel", "DeferFeatureUpdates", "DeferFeatureUpdatesPeriodInDays", "DeferQualityUpdates",
        "DeferQualityUpdatesPeriodInDays", "IsContinuousInnovationOptedIn",
        "AllowAutoWindowsUpdateDownloadOverMeteredNetwork", "AllowMUUpdateService", "IsExpedited",
        "RestartNotificationsAllowed2",
    ] {
        let _ = ru::delete_value(false, ux, n);
    }
    let _ = ru::run_hidden(&sys32("netsh.exe").to_string_lossy(), &["winsock", "reset"]);
    let _ = ru::run_hidden(&sys32("netsh.exe").to_string_lossy(), &["winhttp", "reset", "proxy"]);
    let _ = ru::run_hidden(&sys32("netsh.exe").to_string_lossy(), &["int", "ip", "reset"]);
    let bits = Command::new(sys32("bitsadmin.exe"))
        .args(["/reset", "/allusers"])
        .stdout(Stdio::null())
        .stderr(Stdio::null())
        .status();
    let _ = bits;
    for s in services {
        let _ = crate::registry::set_service_start(s, 3);
        let _ = crate::service::start(s);
    }
    for (s, start) in [("UsoSvc", 2), ("WaaSMedicSvc", 3)] {
        let _ = crate::registry::set_service_start(s, start);
        let _ = crate::service::start(s);
    }
    let _ = crate::tasks::set_folder_tasks_enabled(
        &[
            "\\Microsoft\\Windows\\InstallService",
            "\\Microsoft\\Windows\\UpdateOrchestrator",
            "\\Microsoft\\Windows\\UpdateAssistant",
            "\\Microsoft\\Windows\\WaaSMedic",
            "\\Microsoft\\Windows\\WindowsUpdate",
        ],
        true,
    );
    let _ = Command::new(sys32("wuauclt.exe"))
        .args(["/resetauthorization", "/detectnow"])
        .spawn();
    Ok("Windows Update reset: done. Restart Windows to finish".into())
}

fn network_driver() -> Result<String, String> {
    let (vendor, product, _) = board_info();
    let url = format!("https://www.google.com/search?q={} {} network driver", vendor.replace(' ', "+"), product.replace(' ', "+"));
    open_url(&url)?;
    Ok(format!("Opened a search for {vendor} {product} network drivers"))
}

fn media_creation_tool(version: &str, url: &str) -> Result<String, String> {
    let exe = ru::system_root().join("Temp").join(format!("MediaCreationTool_{version}.exe"));
    ru::download_to(url, &exe)?;
    spawn_file(&exe, &[])?;
    Ok(format!("Downloaded and started Microsoft's Media Creation Tool for Windows {version}"))
}

fn home_to_pro() -> Result<String, String> {
    let key = "VK7JG-NPHTM-C97JM-9MPGT-3V66T";
    if let Ok(mut child) = Command::new("clip.exe").stdin(Stdio::piped()).spawn() {
        use std::io::Write;
        if let Some(mut stdin) = child.stdin.take() {
            let _ = stdin.write_all(key.as_bytes());
        }
        let _ = child.wait();
    }
    let exe = sys32("SystemSettingsAdminFlows.exe");
    spawn_file(&exe, &["EnterProductKey"])?;
    Ok("Generic Pro key copied; paste it into the Change product key dialog".into())
}

// ---- OneClick actions ----

fn allow_scripts() -> Result<String, String> {
    let ps = "%SystemRoot%\\System32\\WindowsPowerShell\\v1.0\\powershell.exe";
    ru::write_string(
        false,
        r"SOFTWARE\Classes\Applications\powershell.exe\shell\open\command",
        "(default)",
        &format!("{ps} -NoLogo -ExecutionPolicy unrestricted -File \"%1\""),
    )?;
    for hkcu in [true, false] {
        ru::write_string(
            hkcu,
            r"SOFTWARE\Microsoft\PowerShell\1\ShellIds\Microsoft.PowerShell",
            "ExecutionPolicy",
            "Unrestricted",
        )?;
    }
    Ok("PowerShell scripts now run on double-click".into())
}

fn performance_counters() -> Result<String, String> {
    for dir in ["System32", "SysWOW64"] {
        let exe = ru::system_root().join(dir).join("lodctr.exe");
        if exe.is_file() {
            let _ = wait_file(&exe, &["/R"]);
        }
    }
    Ok("Rebuilt performance counters".into())
}

fn reg_key_text(key: &str) -> String {
    let mut k = key.trim().trim_end_matches('\\').to_string();
    for (from, to) in [
        ("Registry::", ""),
        ("HKEY_CURRENT_USER", "HKCU:"),
        ("HKEY_LOCAL_MACHINE", "HKLM:"),
        ("HKEY_CLASSES_ROOT", "HKLM:\\SOFTWARE\\Classes"),
        ("HKCR:", "HKLM:\\SOFTWARE\\Classes"),
        ("HKEY_USERS", "HKU:"),
    ] {
        if k.to_ascii_lowercase().starts_with(&from.to_ascii_lowercase()) {
            k = format!("{to}{}", &k[from.len()..]);
            break;
        }
    }
    k.to_ascii_lowercase().replace("\\controlset001\\", "\\currentcontrolset\\")
}

pub fn remove_reg_text_values(text: &str, skip: &[String]) -> String {
    use std::collections::HashSet;
    let mut set: HashSet<String> = HashSet::new();
    for s in skip {
        if let Some(i) = s.rfind('|') {
            let key = reg_key_text(&s[..i]);
            set.insert(format!("{key}|{}", s[i + 1..].to_ascii_lowercase()));
        }
    }
    if set.is_empty() {
        return text.to_string();
    }
    let mut out = String::new();
    let mut key: Option<String> = None;
    let mut drop_key = false;
    let mut dropping = false;
    for line in text.split_inclusive('\n') {
        let l = line.trim();
        if l.starts_with('[') && l.ends_with(']') {
            let raw = l.trim_start_matches('[').trim_end_matches(']');
            let raw = raw.strip_prefix('-').unwrap_or(raw);
            let k = reg_key_text(raw);
            drop_key = set.contains(&format!("{k}|"));
            dropping = false;
            if !drop_key {
                out.push_str(line);
            }
            key = Some(k);
            continue;
        }
        if drop_key {
            continue;
        }
        if dropping {
            dropping = l.ends_with('\\');
            continue;
        }
        if key.is_some() && (l.starts_with('@') || l.starts_with('"')) {
            let name = if l.starts_with('@') {
                "(default)".to_string()
            } else {
                let rest = &l[1..];
                // find unescaped closing quote
                let mut end = 0usize;
                let bytes = rest.as_bytes();
                while end < bytes.len() {
                    if bytes[end] == b'"' && (end == 0 || bytes[end - 1] != b'\\') {
                        break;
                    }
                    end += 1;
                }
                rest[..end].replace("\\\\", "\\").replace("\\\"", "\"").to_ascii_lowercase()
            };
            if set.contains(&format!("{}|{name}", key.as_deref().unwrap_or(""))) {
                dropping = l.ends_with('\\');
                continue;
            }
        }
        out.push_str(line);
    }
    out
}

pub fn set_oneclick_reg_skip(skip: Vec<String>) {
    ONECLICK_SKIP.lock().map(|mut g| *g = skip).ok();
}

fn oneclick_registry() -> Result<String, String> {
    let original = include_str!("../../src/OneClick/reg.reg");
    let skip: Vec<String> = ONECLICK_SKIP.lock().map(|g| g.clone()).unwrap_or_default();
    let filtered = remove_reg_text_values(original, &skip);
    let mapped = if let Some(sid) = crate::account::current_sid() {
        filtered.replace("[HKEY_CURRENT_USER\\", &format!("[HKEY_USERS\\{sid}\\"))
    } else {
        filtered
    };
    let text = mapped.as_str();
    let temp = std::env::temp_dir().join("akari-oneclick-reg.reg");
    // reg.exe import accepts UTF-16LE with a BOM.
    let mut bytes: Vec<u8> = vec![0xFF, 0xFE];
    for unit in text.encode_utf16() {
        bytes.extend_from_slice(&unit.to_le_bytes());
    }
    std::fs::write(&temp, bytes).map_err(|e| e.to_string())?;
    let ok = ru::run_hidden("reg", &["import", &temp.to_string_lossy()]).unwrap_or(false);
    let _ = std::fs::remove_file(&temp);
    if ok {
        Ok("Imported AkariOS registry settings".into())
    } else {
        Err("reg.exe could not import reg.reg (some keys may have been imported)".into())
    }
}

pub const EXTRA_ACTION_IDS: &[&str] = &[
    "tools-bios-check",
    "tools-controller-polling-test",
    "tools-monitor-test",
    "tools-mouse-polling-test",
    "tools-storage-check",
    "cleanup-old-drivers",
    "tools-controller-overclock",
    "tools-ddu-clean",
    "tools-ddu-manual",
    "tools-driver-amd",
    "tools-driver-amd-debloat",
    "tools-driver-intel-debloat",
    "tools-driver-nvidia",
    "tools-driver-nvidia-debloat",
    "tools-system-repair",
    "tools-fix-windows-update",
    "tools-network-driver",
    "tools-reinstall-windows-10",
    "tools-reinstall-windows-11",
    "tools-home-to-pro",
    "oneclick-ddu-clean",
    "oneclick-performance-counters",
    "oneclick-registry",
    "oneclick-allow-scripts",
    "oneclick-ddu-prepare",
];

pub fn handles(id: &str) -> bool {
    EXTRA_ACTION_IDS.contains(&id)
}

pub fn run_action(id: &str) -> Option<Result<String, String>> {
    Some(match id {
        "tools-bios-check" => bios_check(),
        "tools-controller-polling-test" => polling_tool("Polling", "polling.exe", "Polling"),
        "tools-mouse-polling-test" => polling_tool(
            "Mouse Movement Recorder",
            "mousemovementrecorder.exe",
            "Mouse Movement Recorder",
        ),
        "tools-monitor-test" => monitor_test(),
        "tools-storage-check" => storage_check(),
        "cleanup-old-drivers" => cleanup_old_drivers(),
        "tools-controller-overclock" => controller_overclock(),
        "tools-ddu-clean" => ddu_clean(),
        "tools-ddu-manual" => ddu_manual(),
        "tools-driver-amd" => driver_amd(),
        "tools-driver-amd-debloat" => driver_amd_debloat(),
        "tools-driver-intel-debloat" => driver_intel_debloat(),
        "tools-driver-nvidia" => driver_nvidia(),
        "tools-driver-nvidia-debloat" => driver_nvidia_debloat(),
        "tools-system-repair" => system_repair(),
        "tools-fix-windows-update" => windows_update_reset(),
        "tools-network-driver" => network_driver(),
        "tools-reinstall-windows-10" => media_creation_tool("Win10", "https://go.microsoft.com/fwlink/?LinkId=691209"),
        "tools-reinstall-windows-11" => media_creation_tool("Win11", "https://go.microsoft.com/fwlink/?linkid=2156295"),
        "tools-home-to-pro" => home_to_pro(),
        "oneclick-ddu-clean" => {
            if ddu_exe().is_file() {
                match wait_file(&ddu_exe(), &["-CleanSoundBlaster", "-CleanRealtek", "-CleanAllGpus", "-Restart"]) {
                    Ok(code) => Ok(format!("Display Driver Uninstaller finished (exit code {code})")),
                    Err(e) => Err(e),
                }
            } else {
                Ok("DDU is not ready (oneclick-ddu-prepare): the drivers stay".into())
            }
        }
        "oneclick-performance-counters" => performance_counters(),
        "oneclick-registry" => oneclick_registry(),
        "oneclick-allow-scripts" => allow_scripts(),
        "oneclick-ddu-prepare" => initialize_driver_ddu().map(|_| "Display Driver Uninstaller is ready".into()),
        _ => return None,
    })
}

pub fn prepare_safemode(id: &str) -> Result<(), String> {
    match id {
        "tools-ddu-clean" | "tools-ddu-manual" => initialize_driver_ddu(),
        _ => Ok(()),
    }
}
