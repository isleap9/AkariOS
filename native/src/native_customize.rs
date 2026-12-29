// Native implementations of the remaining Customize Toggles and Actions.

use serde::Deserialize;
use std::collections::HashMap;
use std::path::{Path, PathBuf};
use std::sync::OnceLock;
use winreg::enums::*;

use crate::app_settings;
use crate::registry::State;
use crate::reg_util as ru;

#[derive(Deserialize)]
struct OffDef {
    key: String,
    off: Vec<u8>,
    default: Vec<u8>,
}

#[derive(Deserialize)]
struct FocusDef {
    key: String,
    off: Vec<u8>,
}

#[derive(Deserialize)]
struct DndDef {
    cache: Vec<OffDef>,
    rules: Vec<OffDef>,
    focus: FocusDef,
}

#[derive(Deserialize)]
struct FeatureDef {
    name: String,
    default: String,
}

#[derive(Deserialize)]
struct FeatureGroup {
    #[serde(default)]
    payload: bool,
    features: Vec<FeatureDef>,
}

#[derive(Deserialize)]
struct ExtraData {
    dnd: DndDef,
    priority_notifications: Vec<u8>,
    features: HashMap<String, FeatureGroup>,
}

fn extra() -> &'static ExtraData {
    static DATA: OnceLock<ExtraData> = OnceLock::new();
    DATA.get_or_init(|| serde_json::from_str(include_str!("../data/extra.json")).expect("extra.json is valid"))
}

// ---- Simple registry row engine for the declarative Customize Toggles ----

#[derive(Clone)]
enum Val {
    Key,
    Delete,
    DWord(u32),
    Str(String),
    Expand(String),
}

#[derive(Clone)]
struct Row {
    hkcu: bool,
    path: String,
    name: Option<String>,
    apply: Val,
    default: Val,
    trusted: bool,
}

fn row(hkcu: bool, path: &str, name: &str, apply: Val, default: Val) -> Row {
    Row { hkcu, path: path.to_string(), name: Some(name.to_string()), apply, default, trusted: false }
}

fn key_row(hkcu: bool, path: &str, create: bool) -> Row {
    Row {
        hkcu,
        path: path.to_string(),
        name: None,
        apply: if create { Val::Key } else { Val::Delete },
        default: Val::Delete,
        trusted: false,
    }
}

fn trusted_rows(mut rows: Vec<Row>) -> Vec<Row> {
    for r in &mut rows {
        r.trusted = true;
    }
    rows
}

fn val_matches(hkcu: bool, path: &str, name: Option<&str>, expected: &Val) -> bool {
    let hive = ru::root(hkcu);
    match name {
        None => match expected {
            Val::Key => hive.open_subkey(path).is_ok(),
            Val::Delete => hive.open_subkey(path).is_err(),
            _ => false,
        },
        Some(name) => match expected {
            Val::Delete => hive
                .open_subkey(path)
                .ok()
                .and_then(|k| k.get_raw_value(name).ok())
                .is_none(),
            Val::Key => false,
            Val::DWord(v) => hive
                .open_subkey(path)
                .ok()
                .and_then(|k| k.get_value::<u32, _>(name).ok())
                .map(|x| x == *v)
                .unwrap_or(false),
            Val::Str(v) | Val::Expand(v) => {
                let expand = |s: String| {
                    let mut out = String::new();
                    let mut rest = s.as_str();
                    while let Some(i) = rest.find('%') {
                        out.push_str(&rest[..i]);
                        let after = &rest[i + 1..];
                        if let Some(j) = after.find('%') {
                            out.push_str(&std::env::var(&after[..j]).unwrap_or_else(|_| after[..j].to_string()));
                            rest = &after[j + 1..];
                        } else {
                            out.push('%');
                            rest = after;
                        }
                    }
                    out.push_str(rest);
                    out
                };
                hive.open_subkey(path)
                    .ok()
                    .and_then(|k| k.get_value::<String, _>(name).ok())
                    .map(|x| if matches!(expected, Val::Expand(_)) { expand(x) == expand(v.clone()) } else { x == *v })
                    .unwrap_or(false)
            }
        },
    }
}

fn write_val(hkcu: bool, path: &str, name: Option<&str>, val: &Val) -> Result<(), String> {
    let hive = ru::root(hkcu);
    match name {
        None => match val {
            Val::Key => {
                hive.create_subkey(path).map(|_| ()).map_err(|e| format!("{path}: {e}"))
            }
            Val::Delete => {
                if hive.open_subkey(path).is_ok() {
                    hive.delete_subkey_all(path).map_err(|e| format!("{path}: {e}"))?;
                }
                Ok(())
            }
            _ => Err("invalid key row".into()),
        },
        Some(name) => match val {
            Val::Delete => ru::delete_value(hkcu, path, name),
            Val::DWord(v) => ru::write_dword(hkcu, path, name, *v),
            Val::Str(v) => ru::write_string(hkcu, path, name, v),
            Val::Expand(v) => ru::write_expand_string(hkcu, path, name, v),
            Val::Key => Err("invalid value row".into()),
        },
    }
}

fn rows_state(rows: &[Row]) -> State {
    if rows.is_empty() {
        return State::Default;
    }
    let opt = rows
        .iter()
        .all(|r| val_matches(r.hkcu, &r.path, r.name.as_deref(), &r.apply));
    let def = rows
        .iter()
        .all(|r| val_matches(r.hkcu, &r.path, r.name.as_deref(), &r.default));
    if opt {
        State::Optimized
    } else if def {
        State::Default
    } else {
        State::Custom
    }
}

fn apply_rows(rows: &[Row], apply: bool) -> Result<(), String> {
    for r in rows {
        let val = if apply { &r.apply } else { &r.default };
        if r.trusted && !r.hkcu {
            let write = || write_val(r.hkcu, &r.path, r.name.as_deref(), val);
            match write() {
                Ok(()) => {}
                Err(_) => crate::trusted::with_trusted(write)??,
            }
        } else {
            write_val(r.hkcu, &r.path, r.name.as_deref(), val)?;
        }
    }
    Ok(())
}

// ---- Context menu / Start / Taskbar row lists ----

fn context_menu_rows() -> Vec<Row> {
    let mut rows = Vec::new();
    for p in [
        r"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked",
        r"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked",
    ] {
        for g in ["{b8cdcb65-b1bf-4b42-9428-1dfdb7ee92af}", "{EE07CEF5-3441-4CFB-870A-4002C724783A}"] {
            rows.push(row(false, p, g, Val::Str(String::new()), Val::Delete));
        }
    }
    rows
}

fn print_verb_rows() -> Vec<Row> {
    let verbs = [
        r"AppX4ztfk9wxr86nxmzzq47px0nh0e58b8fw\Shell\Print",
        r"SystemFileAssociations\image\shell\print",
        r"batfile\shell\print",
        r"cmdfile\shell\print",
        r"docxfile\shell\print",
        r"fonfile\shell\print",
        r"htmlfile\shell\print",
        r"inffile\shell\print",
        r"inifile\shell\print",
        r"JSEFile\Shell\Print",
        r"otffile\shell\print",
        r"pfmfile\shell\print",
        r"regfile\shell\print",
        r"rtffile\shell\print",
        r"ttcfile\shell\print",
        r"ttffile\shell\print",
        r"txtfile\shell\print",
        r"VBEFile\Shell\Print",
        r"VBSFile\Shell\Print",
        r"WSFFile\Shell\Print",
    ];
    let mut rows = Vec::new();
    for v in verbs {
        let path = format!("SOFTWARE\\Classes\\{v}");
        if ru::key_exists(false, &path) {
            rows.push(row(false, &path, "ProgrammaticAccessOnly", Val::Str(String::new()), Val::Delete));
        }
    }
    rows
}

fn classic_menu_capable() -> bool {
    let build = ru::build_number();
    let ubr = ru::ubr();
    build >= 28000 || (build >= 26100 && ubr >= 9818)
}

fn classic_menu_paths() -> Vec<&'static str> {
    let mut paths = vec![
        r"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}",
    ];
    if classic_menu_capable() {
        paths.push(r"Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}");
    }
    paths
}

fn classic_menu_state() -> State {
    let rows = classic_menu_rows();
    rows_state(&rows)
}

fn classic_menu_rows() -> Vec<Row> {
    let mut rows = Vec::new();
    for base in classic_menu_paths() {
        rows.push(key_row(true, base, true));
        rows.push(row(
            true,
            &format!("{base}\\InprocServer32"),
            "(default)",
            Val::Str(String::new()),
            Val::Delete,
        ));
    }
    rows
}

fn classic_menu_apply(apply: bool) -> Result<(), String> {
    if apply {
        apply_rows(&classic_menu_rows(), true)
    } else {
        for base in [
            r"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}",
            r"Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}",
        ] {
            ru::delete_tree(true, base);
        }
        Ok(())
    }
}

fn start_new_menu_rows() -> Vec<Row> {
    let mut rows = Vec::new();
    for f in ["2792562829", "3036241548", "734731404", "762256525"] {
        rows.push(row(
            false,
            &format!(r"SYSTEM\ControlSet001\Control\FeatureManagement\Overrides\14\{f}"),
            "EnabledState",
            Val::DWord(2),
            Val::Delete,
        ));
    }
    rows
}

fn ribbon_rows() -> Vec<Row> {
    let c = r"HKCU:\Software\Classes\CLSID";
    let _ = c;
    let dll = r"C:\Windows\System32\Windows.UI.FileExplorer.dll_";
    let mut rows = Vec::new();
    for (g, name) in [
        ("{2aa9162e-c906-4dd9-ad0b-3d24a8eef5a0}", "CLSID_ItemsViewAdapter"),
        ("{6480100b-5a83-4d1e-9f69-8ae5a88e9a33}", "File Explorer Xaml Island View Adapter"),
    ] {
        let base = format!(r"Software\Classes\CLSID\{g}");
        rows.push(row(true, &base, "(default)", Val::Str(name.to_string()), Val::Delete));
        rows.push(row(
            true,
            &format!("{base}\\InProcServer32"),
            "(default)",
            Val::Str(dll.to_string()),
            Val::Delete,
        ));
        rows.push(row(
            true,
            &format!("{base}\\InProcServer32"),
            "ThreadingModel",
            Val::Str("Apartment".into()),
            Val::Delete,
        ));
        rows.push(key_row(true, &base, true));
    }
    rows
}

fn context_remove_key_state(shell_key: &str) -> State {
    let path = format!(r"SOFTWARE\Classes\DesktopBackground\Shell\{shell_key}");
    let rows = trusted_rows(vec![row(
        false,
        &path,
        "ProgrammaticAccessOnly",
        Val::Str(String::new()),
        Val::Delete,
    )]);
    rows_state(&rows)
}

fn context_remove_key_apply(shell_key: &str, apply: bool) -> Result<(), String> {
    let path = format!(r"SOFTWARE\Classes\DesktopBackground\Shell\{shell_key}");
    let rows = trusted_rows(vec![row(
        false,
        &path,
        "ProgrammaticAccessOnly",
        Val::Str(String::new()),
        Val::Delete,
    )]);
    apply_rows(&rows, apply)
}

// ---- Do not disturb / CloudStore ----

fn cloud_current() -> &'static str {
    r"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current"
}

fn account_guids() -> Vec<String> {
    let mut guides = Vec::new();
    let base = cloud_current();
    for name in ru::subkeys(true, base) {
        if !name.starts_with('{') {
            continue;
        }
        if let Some((guid, rest)) = name.split_once('$') {
            if rest == "windows.data.donotdisturb.quietmoment$quietmomentlist" && !guides.contains(&guid.to_string()) {
                guides.push(guid.to_string());
            }
        }
    }
    guides
}

fn dnd_path(prefix: &str, rule_key: &str) -> String {
    format!(r"{}\{prefix}${rule_key}", cloud_current())
}

fn dnd_state() -> State {
    let data = &extra().dnd;
    let mut prefixes = vec!["default".to_string()];
    prefixes.extend(account_guids());
    let mut rows: Vec<(String, Vec<u8>, Option<Vec<u8>>)> = Vec::new();
    for prefix in &prefixes {
        for r in &data.rules {
            rows.push((dnd_path(prefix, &r.key), r.off.clone(), Some(r.default.clone())));
        }
    }
    for r in &data.cache {
        let path = format!(r"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\{}", r.key);
        rows.push((path, r.off.clone(), Some(r.default.clone())));
    }
    let focus_path = format!(r"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\{}", data.focus.key);
    rows.push((focus_path, data.focus.off.clone(), None));
    let opt = rows.iter().all(|(p, off, _)| ru::read_raw(true, p, "Data").as_deref() == Some(off.as_slice()));
    let def = rows.iter().all(|(p, _, default)| match default {
        Some(d) => ru::read_raw(true, p, "Data").as_deref() == Some(d.as_slice()),
        None => !ru::key_exists(true, p),
    });
    if opt {
        State::Optimized
    } else if def {
        State::Default
    } else {
        State::Custom
    }
}

fn dnd_apply(apply: bool) -> Result<(), String> {
    let data = &extra().dnd;
    let mut prefixes = vec!["default".to_string()];
    prefixes.extend(account_guids());
    for prefix in &prefixes {
        for r in &data.rules {
            let path = dnd_path(prefix, &r.key);
            let bytes = if apply { &r.off } else { &r.default };
            ru::write_binary(true, &path, "Data", bytes.clone())?;
        }
    }
    for r in &data.cache {
        let path = format!(r"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\{}", r.key);
        let bytes = if apply { &r.off } else { &r.default };
        ru::write_binary(true, &path, "Data", bytes.clone())?;
    }
    let focus_path = format!(r"Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\{}", data.focus.key);
    if apply {
        ru::write_binary(true, &focus_path, "Data", data.focus.off.clone())?;
    } else {
        ru::delete_tree(true, &focus_path);
    }
    Ok(())
}

// ---- Wallpaper and account pictures ----

fn set_wallpaper(path: &Path) {
    use windows::core::PCWSTR;
    use windows::Win32::UI::WindowsAndMessaging::{
        SystemParametersInfoW, SPIF_SENDCHANGE, SPI_SETDESKWALLPAPER,
    };
    let wide: Vec<u16> = path
        .as_os_str()
        .to_string_lossy()
        .encode_utf16()
        .chain(std::iter::once(0))
        .collect();
    unsafe {
        let _ = SystemParametersInfoW(
            SPI_SETDESKWALLPAPER,
            0,
            Some(wide.as_ptr() as *mut std::ffi::c_void),
            SPIF_SENDCHANGE,
        );
    }
}

fn wallpaper_desktop_values(wallpaper: &str, jpeg_quality: Option<u32>) -> Result<(), String> {
    ru::write_dword(true, r"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers", "BackgroundType", 0)?;
    ru::write_string(true, r"Control Panel\Desktop", "WallpaperStyle", "10")?;
    ru::write_string(true, r"Control Panel\Desktop", "TileWallpaper", "0")?;
    match jpeg_quality {
        Some(q) => ru::write_dword(true, r"Control Panel\Desktop", "JPEGImportQuality", q)?,
        None => ru::delete_value(true, r"Control Panel\Desktop", "JPEGImportQuality")?,
    }
    ru::write_string(true, r"Control Panel\Desktop", "Wallpaper", wallpaper)
}

fn img0_path() -> String {
    ru::system_root().join("Web").join("Wallpaper").join("Windows").join("img0.jpg").to_string_lossy().into_owned()
}

fn akari_wallpaper_state() -> State {
    let dst = ru::system_root().join("Web").join("AkariOS").join("img.jpg");
    let current = ru::read_string(true, r"Control Panel\Desktop", "Wallpaper");
    let src = include_bytes!("../../src/OneClick/img.jpg");
    let same = dst.is_file() && std::fs::metadata(&dst).map(|m| m.len() as usize == src.len()).unwrap_or(false);
    if current.as_deref() == Some(dst.to_string_lossy().as_ref()) && same {
        State::Optimized
    } else if current.as_deref() == Some(img0_path().as_str()) {
        State::Default
    } else {
        State::Custom
    }
}

fn akari_wallpaper_apply(apply: bool) -> Result<(), String> {
    if apply {
        let dst = ru::system_root().join("Web").join("AkariOS").join("img.jpg");
        if let Some(dir) = dst.parent() {
            std::fs::create_dir_all(dir).map_err(|e| e.to_string())?;
        }
        std::fs::write(&dst, include_bytes!("../../src/OneClick/img.jpg")).map_err(|e| e.to_string())?;
        let dst_s = dst.to_string_lossy().into_owned();
        wallpaper_desktop_values(&dst_s, Some(100))?;
        set_wallpaper(&dst);
    } else {
        let img0 = img0_path();
        wallpaper_desktop_values(&img0, None)?;
        set_wallpaper(Path::new(&img0));
        let dir = ru::system_root().join("Web").join("AkariOS");
        if dir.exists() {
            let _ = std::fs::remove_dir_all(dir);
        }
    }
    Ok(())
}

fn black_wallpaper_path() -> PathBuf {
    ru::system_root().join("Web").join("AkariBlack").join("black.jpg")
}

fn black_wallpaper_state() -> State {
    let file = black_wallpaper_path();
    let current = ru::read_string(true, r"Control Panel\Desktop", "Wallpaper");
    if current.as_deref() == Some(file.to_string_lossy().as_ref()) && file.is_file() {
        State::Optimized
    } else if current.as_deref() == Some(img0_path().as_str()) {
        State::Default
    } else {
        State::Custom
    }
}

fn black_wallpaper_apply(apply: bool) -> Result<(), String> {
    if apply {
        let file = black_wallpaper_path();
        if let Some(dir) = file.parent() {
            std::fs::create_dir_all(dir).map_err(|e| e.to_string())?;
        }
        std::fs::write(&file, include_bytes!("../assets/black.jpg")).map_err(|e| e.to_string())?;
        let s = file.to_string_lossy().into_owned();
        wallpaper_desktop_values(&s, None)?;
        set_wallpaper(&file);
    } else {
        let img0 = img0_path();
        wallpaper_desktop_values(&img0, None)?;
        set_wallpaper(Path::new(&img0));
        let dir = ru::system_root().join("Web").join("AkariBlack");
        if dir.exists() {
            let _ = std::fs::remove_dir_all(dir);
        }
    }
    Ok(())
}

fn lock_screen_state() -> State {
    let path = ru::read_string(false, r"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP", "LockScreenImagePath");
    let expected = ru::system_root().join("Black.jpg");
    match path {
        None => State::Default,
        Some(p) => {
            if p == expected.to_string_lossy() && Path::new(&p).is_file() {
                State::Optimized
            } else {
                State::Custom
            }
        }
    }
}

fn lock_screen_apply(apply: bool) -> Result<(), String> {
    let file = ru::system_root().join("Black.jpg");
    if apply {
        std::fs::write(&file, include_bytes!("../assets/black.jpg")).map_err(|e| e.to_string())?;
        ru::write_string(
            false,
            r"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
            "LockScreenImagePath",
            &file.to_string_lossy(),
        )?;
        ru::write_dword(
            false,
            r"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
            "LockScreenImageStatus",
            1,
        )?;
    } else {
        ru::delete_value(
            false,
            r"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
            "LockScreenImagePath",
        )?;
        ru::delete_value(
            false,
            r"SOFTWARE\Microsoft\Windows\CurrentVersion\PersonalizationCSP",
            "LockScreenImageStatus",
        )?;
        let _ = std::fs::remove_file(file);
    }
    Ok(())
}

fn copy_dir_all(src: &Path, dst: &Path) -> std::io::Result<()> {
    std::fs::create_dir_all(dst)?;
    for entry in std::fs::read_dir(src)? {
        let entry = entry?;
        let to = dst.join(entry.file_name());
        if entry.path().is_dir() {
            copy_dir_all(&entry.path(), &to)?;
        } else {
            std::fs::copy(entry.path(), to)?;
        }
    }
    Ok(())
}

fn copy_dir_contents(src: &Path, dst: &Path) -> std::io::Result<()> {
    std::fs::create_dir_all(dst)?;
    for entry in std::fs::read_dir(src)? {
        let entry = entry?;
        let to = dst.join(entry.file_name());
        if entry.path().is_dir() {
            copy_dir_all(&entry.path(), &to)?;
        } else {
            std::fs::copy(entry.path(), to)?;
        }
    }
    Ok(())
}

fn account_pictures_state() -> State {
    let pic = ru::program_data().join("Microsoft").join("User Account Pictures").join("user.png");
    let bak = ru::program_data().join("User Account Pictures").join("user.png");
    if !bak.is_file() {
        return State::Default;
    }
    if !pic.is_file() {
        return State::Custom;
    }
    match (std::fs::read(&pic), std::fs::read(&bak)) {
        (Ok(a), Ok(b)) if a == b => State::Default,
        (Ok(_), Ok(_)) => State::Optimized,
        _ => State::Custom,
    }
}

fn fill_black_recursive(dir: &Path) -> Result<(), String> {
    let entries = std::fs::read_dir(dir).map_err(|e| e.to_string())?;
    for entry in entries.flatten() {
        let path = entry.path();
        if path.is_dir() {
            fill_black_recursive(&path)?;
            continue;
        }
        let ext = path.extension().and_then(|e| e.to_str()).map(|e| e.to_ascii_lowercase());
        if !matches!(ext.as_deref(), Some("png") | Some("bmp")) {
            continue;
        }
        let Ok(img) = image::open(&path) else { continue };
        let (w, h) = (img.width(), img.height());
        let black = image::RgbaImage::from_pixel(w, h, image::Rgba([0, 0, 0, 255]));
        let _ = if ext.as_deref() == Some("png") {
            black.save_with_format(&path, image::ImageFormat::Png)
        } else {
            black.save_with_format(&path, image::ImageFormat::Bmp)
        };
    }
    Ok(())
}

fn account_pictures_apply(apply: bool) -> Result<(), String> {
    let dir = ru::program_data().join("Microsoft").join("User Account Pictures");
    let bak = ru::program_data().join("User Account Pictures");
    if apply {
        if !bak.exists() {
            copy_dir_all(&dir, &bak).map_err(|e| e.to_string())?;
        }
        fill_black_recursive(&dir)
    } else if bak.exists() {
        copy_dir_contents(&bak, &dir).map_err(|e| e.to_string())
    } else {
        Ok(())
    }
}

// ---- Start pins / folder visibility / boot UI ----

fn start2_path() -> PathBuf {
    ru::local_app_data()
        .join("Packages")
        .join("Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy")
        .join("LocalState")
        .join("start2.bin")
}

fn start_pins_state() -> State {
    if ru::build_number() < 22000 {
        return State::Default;
    }
    let file = start2_path();
    if !file.is_file() {
        return State::Default;
    }
    match std::fs::read(&file) {
        Ok(bytes) if bytes.as_slice() == include_bytes!("../data/start2.bin") => State::Optimized,
        Ok(_) => State::Custom,
        Err(_) => State::Default,
    }
}

fn start_pins_apply(apply: bool) -> Result<(), String> {
    if ru::build_number() >= 22000 {
        let file = start2_path();
        if apply {
            if let Some(dir) = file.parent() {
                std::fs::create_dir_all(dir).map_err(|e| e.to_string())?;
            }
            std::fs::write(&file, include_bytes!("../data/start2.bin")).map_err(|e| e.to_string())?;
        } else {
            let _ = std::fs::remove_file(&file);
        }
        ru::kill_process_name("StartMenuExperienceHost");
        return Ok(());
    }
    // Windows 10 layout file
    let xml = ru::system_root().join("StartMenuLayout.xml");
    let data = if apply {
        include_bytes!("../../src/Tweaks/Customize/Start/Files/StartLayoutEmpty-Win10.xml").as_slice()
    } else {
        include_str!("../../src/Tweaks/Customize/Start/Files/StartLayoutDefault-Win10.xml").as_bytes()
    };
    std::fs::write(&xml, data).map_err(|e| e.to_string())?;
    for hkcu in [false, true] {
        ru::write_dword(hkcu, r"SOFTWARE\Policies\Microsoft\Windows\Explorer", "LockedStartLayout", 1)?;
        ru::write_expand_string(hkcu, r"SOFTWARE\Policies\Microsoft\Windows\Explorer", "StartLayoutFile", &xml.to_string_lossy())?;
    }
    ru::restart_explorer();
    std::thread::sleep(std::time::Duration::from_secs(5));
    for hkcu in [false, true] {
        ru::write_dword(hkcu, r"SOFTWARE\Policies\Microsoft\Windows\Explorer", "LockedStartLayout", 0)?;
        ru::delete_value(hkcu, r"SOFTWARE\Policies\Microsoft\Windows\Explorer", "StartLayoutFile")?;
    }
    let _ = std::fs::remove_file(xml);
    Ok(())
}

fn start_folders() -> Vec<PathBuf> {
    let mut dirs = Vec::new();
    if let Some(user_programs) = std::env::var_os("APPDATA") {
        dirs.push(PathBuf::from(user_programs).join("Microsoft\\Windows\\Start Menu\\Programs\\Accessibility"));
    }
    let programs = ru::program_data().join("Microsoft").join("Windows").join("Start Menu").join("Programs");
    dirs.push(programs.join("Accessibility"));
    dirs.push(programs.join("Accessories"));
    dirs.into_iter().filter(|p| p.exists()).collect()
}

fn hide_folders_state() -> State {
    let dirs = start_folders();
    if dirs.is_empty() {
        return State::Default;
    }
    let hidden = dirs.iter().filter(|d| ru::is_hidden(d)).count();
    if hidden == dirs.len() {
        State::Optimized
    } else if hidden == 0 {
        State::Default
    } else {
        State::Custom
    }
}

fn hide_folders_apply(apply: bool) -> Result<(), String> {
    for dir in start_folders() {
        ru::set_hidden_recursive(&dir, apply);
    }
    Ok(())
}

fn boot_ui_state() -> State {
    let out = ru::capture_hidden("bcdedit", &["/enum", "{globalsettings}"]).unwrap_or_default();
    if out.lines().any(|l| l.trim_start().starts_with("bootuxdisabled")) {
        State::Optimized
    } else {
        State::Default
    }
}

fn boot_ui_apply(apply: bool) -> Result<(), String> {
    let ok = if apply {
        ru::run_hidden("bcdedit", &["/set", "{globalsettings}", "bootuxdisabled", "on"]).unwrap_or(false)
    } else {
        ru::run_hidden("bcdedit", &["/deletevalue", "{globalsettings}", "bootuxdisabled"]).unwrap_or(false)
    };
    if ok {
        Ok(())
    } else {
        Err("bcdedit could not change the boot settings".into())
    }
}

// ---- Taskbar ----

const QUICK_SETTINGS_NAMES: &[&str] = &[
    "Microsoft.QuickAction.BlueLightReduction",
    "Microsoft.QuickAction.Accessibility",
    "Microsoft.QuickAction.NearShare",
    "Microsoft.QuickAction.Cast",
    "Microsoft.QuickAction.ProjectL2",
];

fn quick_settings_state() -> State {
    let path = r"Control Panel\Quick Actions\Control Center\Unpinned";
    let names = ru::value_names(true, path);
    let n = QUICK_SETTINGS_NAMES.iter().filter(|x| names.iter().any(|v| v == *x)).count();
    if n == QUICK_SETTINGS_NAMES.len() {
        State::Optimized
    } else if n == 0 {
        State::Default
    } else {
        State::Custom
    }
}

fn quick_settings_apply(apply: bool) -> Result<(), String> {
    let path = r"Control Panel\Quick Actions\Control Center\Unpinned";
    for name in QUICK_SETTINGS_NAMES {
        if apply {
            ru::write_none(path, name)?;
        } else {
            ru::delete_value(true, path, name)?;
        }
    }
    Ok(())
}

fn tray_icons_state() -> State {
    if ru::build_number() < 22000 {
        return match ru::read_dword(true, r"Software\Microsoft\Windows\CurrentVersion\Explorer", "EnableAutoTray") {
            Some(0) => State::Optimized,
            None => State::Default,
            _ => State::Custom,
        };
    }
    let keys = ru::subkeys(true, r"Control Panel\NotifyIconSettings");
    if keys.is_empty() {
        return State::Default;
    }
    let on = keys
        .iter()
        .filter(|k| ru::read_dword(true, &format!(r"Control Panel\NotifyIconSettings\{k}"), "IsPromoted") == Some(1))
        .count();
    if on == keys.len() {
        State::Optimized
    } else if on == 0 {
        State::Default
    } else {
        State::Custom
    }
}

fn tray_icons_apply(apply: bool) -> Result<(), String> {
    if ru::build_number() < 22000 {
        let path = r"Software\Microsoft\Windows\CurrentVersion\Explorer";
        if apply {
            ru::write_dword(true, path, "EnableAutoTray", 0)
        } else {
            ru::delete_value(true, path, "EnableAutoTray")
        }
    } else {
        for k in ru::subkeys(true, r"Control Panel\NotifyIconSettings") {
            ru::write_dword(
                true,
                &format!(r"Control Panel\NotifyIconSettings\{k}"),
                "IsPromoted",
                if apply { 1 } else { 0 },
            )?;
        }
        Ok(())
    }
}

// ---- Apps settings / Terminal ----

const APP_DISABLED_APPS: &[&str] = &[
    "Microsoft.Paint_8wekyb3d8bbwe",
    "Microsoft.Windows.Photos_8wekyb3d8bbwe",
    "MicrosoftWindows.Client.CBS_cw5n1h2txyewy",
];

fn app_actions_state() -> State {
    let rows: Vec<(String, u8, u8)> = APP_DISABLED_APPS
        .iter()
        .map(|a| (format!("LocalState\\DisabledApps\\{a}"), 1u8, 0u8))
        .collect();
    let refs: Vec<(&str, u8, u8)> = rows.iter().map(|(n, v, d)| (n.as_str(), *v, *d)).collect();
    app_settings::app_rows_state("MicrosoftWindows.Client.CBS_cw5n1h2txyewy", &refs).unwrap_or(State::Custom)
}

fn app_actions_apply(apply: bool) -> Result<(), String> {
    ru::stop_processes(&[
        "AppActions", "CrossDeviceResume", "DesktopStickerEditorWin32Exe", "DiscoveryHubApp", "FESearchHost",
        "SearchHost", "SoftLandingTask", "TextInputHost", "VisualAssistExe", "WebExperienceHostApp",
        "WindowsBackupClient", "WindowsMigration",
    ]);
    let byte = if apply { "01" } else { "00" };
    let mut body = String::from("Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\AkariAppHive\\LocalState\\DisabledApps]\r\n");
    for app in APP_DISABLED_APPS {
        body.push_str(&format!(
            "\"{app}\"=hex(5f5e10b):{byte},61,ed,11,34,f7,9f,dc,01\r\n"
        ));
    }
    app_settings::import_app_settings("MicrosoftWindows.Client.CBS_cw5n1h2txyewy", &body)
}

fn notepad_settings_state() -> State {
    app_settings::app_rows_state(
        "Microsoft.WindowsNotepad_8wekyb3d8bbwe",
        &[
            ("LocalState\\OpenFile", 1, 0),
            ("LocalState\\GhostFile", 0, 1),
            ("LocalState\\RewriteEnabled", 0, 1),
        ],
    )
    .unwrap_or(State::Custom)
}

fn notepad_settings_apply(apply: bool) -> Result<(), String> {
    ru::kill_process_name("Notepad");
    if apply {
        let body = "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\AkariAppHive\\LocalState]\r\n\"OpenFile\"=hex(5f5e104):01,00,00,00,d1,55,24,57,d1,84,db,01\r\n\"GhostFile\"=hex(5f5e10b):00,42,60,f1,5a,d1,84,db,01\r\n\"RewriteEnabled\"=hex(5f5e10b):00,12,4a,7f,5f,d1,84,db,01\r\n";
        app_settings::import_app_settings("Microsoft.WindowsNotepad_8wekyb3d8bbwe", body)
    } else {
        std::thread::sleep(std::time::Duration::from_secs(2));
        app_settings::delete_app_settings("Microsoft.WindowsNotepad_8wekyb3d8bbwe")
    }
}

fn notepad_badges_state() -> State {
    app_settings::app_rows_state(
        "Microsoft.WindowsNotepad_8wekyb3d8bbwe",
        &[("LocalState\\GenerateNewBadgeLifetime", 0, 1)],
    )
    .unwrap_or(State::Custom)
}

fn notepad_badges_apply(apply: bool) -> Result<(), String> {
    let body = if apply {
        "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\AkariAppHive\\LocalState]\r\n\"GenerateNewBadgeLifetime\"=hex(5f5e105):00,00,00,00,4e,05,87,c4,dc,bb,dc,01\r\n"
    } else {
        "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\AkariAppHive\\LocalState]\r\n\"GenerateNewBadgeLifetime\"=-\r\n"
    };
    app_settings::import_app_settings("Microsoft.WindowsNotepad_8wekyb3d8bbwe", body)
}

fn photos_state() -> State {
    app_settings::app_rows_state(
        "Microsoft.Windows.Photos_8wekyb3d8bbwe",
        &[("LocalState\\DeleteConfirmationDialogStatus", 1, 0)],
    )
    .unwrap_or(State::Custom)
}

fn photos_apply(apply: bool) -> Result<(), String> {
    let body = if apply {
        "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\AkariAppHive\\LocalState]\r\n\"DeleteConfirmationDialogStatus\"=hex(5f5e10b):01,3c,82,63,f2,31,e0,dc,01\r\n"
    } else {
        "Windows Registry Editor Version 5.00\r\n\r\n[HKEY_LOCAL_MACHINE\\AkariAppHive\\LocalState]\r\n\"DeleteConfirmationDialogStatus\"=-\r\n"
    };
    app_settings::import_app_settings("Microsoft.Windows.Photos_8wekyb3d8bbwe", body)
}

fn store_settings_state() -> State {
    app_settings::app_rows_state(
        "Microsoft.WindowsStore_8wekyb3d8bbwe",
        &[
            ("LocalState\\VideoAutoplay", 0, 1),
            ("LocalState\\EnableAppInstallNotifications", 0, 1),
            ("LocalState\\PersistentSettings\\PersonalizationEnabled", 0, 1),
        ],
    )
    .unwrap_or(State::Custom)
}

fn store_settings_apply(apply: bool) -> Result<(), String> {
    ru::stop_processes(&["WinStore.App", "backgroundTaskHost", "StoreDesktopExtension"]);
    let text = include_str!("../../src/Tweaks/Customize/Apps/Files/store-settings.reg").replace("{0}", if apply { "00" } else { "01" });
    app_settings::import_app_settings("Microsoft.WindowsStore_8wekyb3d8bbwe", &text)
}

fn store_db_path() -> PathBuf {
    ru::local_app_data()
        .join("Packages")
        .join("Microsoft.WindowsStore_8wekyb3d8bbwe")
        .join("LocalState")
        .join("store.db")
}

fn store_search_state() -> State {
    let db = store_db_path();
    if !db.is_file() {
        return State::Default;
    }
    let r = ru::deny_mask(&db);
    if (r & 7) == 7 {
        State::Optimized
    } else if r == 0 {
        State::Default
    } else {
        State::Custom
    }
}

fn store_search_apply(apply: bool) -> Result<(), String> {
    let db = store_db_path();
    if apply {
        if !db.is_file() {
            return Err("Open the Microsoft Store once first: it has no search database yet.".into());
        }
        ru::apply_deny(&db, 7)
    } else {
        ru::remove_deny(&db)
    }
}

fn terminal_settings_path() -> PathBuf {
    ru::local_app_data()
        .join("Packages")
        .join("Microsoft.WindowsTerminal_8wekyb3d8bbwe")
        .join("LocalState")
        .join("settings.json")
}

fn terminal_state() -> State {
    let Ok(text) = std::fs::read_to_string(terminal_settings_path()) else {
        return State::Default;
    };
    let Some(pos) = text.find("\"confirmCloseAllTabs\"") else {
        return State::Default;
    };
    let rest = &text[pos + "\"confirmCloseAllTabs\"".len()..];
    let Some(colon) = rest.find(':') else {
        return State::Custom;
    };
    let value = rest[colon + 1..].trim_start();
    if value.starts_with("false") {
        State::Optimized
    } else if value.starts_with("true") {
        State::Default
    } else {
        State::Custom
    }
}

fn terminal_apply(apply: bool) -> Result<(), String> {
    let path = terminal_settings_path();
    let Ok(text) = std::fs::read_to_string(&path) else {
        return Err("Windows Terminal has no settings file yet (open it once, then try again)".into());
    };
    let new_text = if apply {
        if let Some(pos) = text.find("\"confirmCloseAllTabs\"") {
            let after = &text[pos + "\"confirmCloseAllTabs\"".len()..];
            if let Some(colon) = after.find(':') {
                let val_start = pos + "\"confirmCloseAllTabs\"".len() + colon + 1;
                let rest = &text[val_start..];
                let trimmed = rest.trim_start();
                if trimmed.starts_with("true") || trimmed.starts_with("false") {
                    let lead = rest.len() - trimmed.len();
                    let old_len = if trimmed.starts_with("true") { 4 } else { 5 };
                    let mut out = String::new();
                    out.push_str(&text[..val_start + lead]);
                    out.push_str("false");
                    out.push_str(&trimmed[old_len..]);
                    out
                } else {
                    return Err("Windows Terminal's settings file is not a JSON object".into());
                }
            } else {
                return Err("Windows Terminal's settings file is not a JSON object".into());
            }
        } else {
            let nl = if text.contains("\r\n") { "\r\n" } else { "\n" };
            let Some(i) = text.find('{') else {
                return Err("Windows Terminal's settings file is not a JSON object".into());
            };
            let tail = &text[i + 1..];
            let empty = tail.trim() == "}";
            let comma = if empty { "" } else { "," };
            let existing_nl = if tail.starts_with(nl) { "" } else { nl };
            format!(
                "{}{nl}    \"confirmCloseAllTabs\": false{comma}{existing_nl}{}",
                &text[..=i],
                tail
            )
        }
    } else {
        let mut lines: Vec<&str> = text.split_inclusive('\n').collect();
        let Some(idx) = lines.iter().position(|l| l.trim_start().starts_with("\"confirmCloseAllTabs\"")) else {
            return Ok(());
        };
        let line = lines.remove(idx);
        let has_comma = line.trim_end().trim_end_matches('\n').trim_end_matches('\r').trim_end().ends_with(',');
        let mut joined: String = lines.concat();
        if !has_comma && idx > 0 {
            if let Some(prev_idx) = idx.checked_sub(1) {
                // previous line now exists at idx-1 in the shortened vector
                if prev_idx < lines.len() {
                    let prev = lines[prev_idx];
                    let trimmed_end = prev.trim_end_matches(['\r', '\n']);
                    let nl_part = &prev[trimmed_end.len()..];
                    let no_comma = trimmed_end.trim_end().trim_end_matches(',');
                    let restored = format!("{no_comma}{nl_part}");
                    let start: usize = lines[..prev_idx].iter().map(|s| s.len()).sum();
                    joined = format!("{}{}{}", &joined[..start], restored, &joined[start + prev.len()..]);
                }
            }
        }
        joined
    };
    std::fs::write(&path, new_text).map_err(|e| e.to_string())
}


// ---- Dynamic Context menu Toggles (rows built from helpers in the PowerShell files) ----

fn rstr(path: &str, name: &str, value: &str) -> Row {
    row(false, path, name, Val::Str(value.into()), Val::Delete)
}
fn rexp(path: &str, name: &str, value: &str) -> Row {
    row(false, path, name, Val::Expand(value.into()), Val::Delete)
}
fn rkey(path: &str) -> Row {
    Row { hkcu: false, path: path.to_string(), name: None, apply: Val::Key, default: Val::Delete, trusted: false }
}
fn rdel_restore_str(path: &str, name: &str, default: &str) -> Row {
    row(false, path, name, Val::Delete, Val::Str(default.into()))
}
fn rdel_restore_dword(path: &str, name: &str, default: u32) -> Row {
    row(false, path, name, Val::Delete, Val::DWord(default))
}
fn rdel_restore_key(path: &str) -> Row {
    Row { hkcu: false, path: path.to_string(), name: None, apply: Val::Delete, default: Val::Key, trusted: false }
}
fn rhandler_rows(rows: &mut Vec<Row>, path: &str, clsid: &str) {
    rows.push(rdel_restore_str(path, "(default)", clsid));
    rows.push(rdel_restore_key(path));
}

fn trim_context_menu_rows() -> Vec<Row> {
    let c = r"SOFTWARE\Classes";
    let verb = "{b455f46e-e4af-4035-b0a4-cf18d2f6f28e}";
    let w11 = ru::build_number() >= 22000;
    let mut rows = Vec::new();
    rows.push(row(false, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoCustomizeThisFolder", Val::DWord(1), Val::Delete));
    rows.push(row(false, r"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer", "NoPreviousVersionsPage", Val::DWord(1), Val::Delete));
    for g in ["{9F156763-7844-4DC4-B2B1-901F640F5155}", "{09A47860-11B0-4DA5-AFA5-26D86198A780}", "{f81e9010-6ea4-11ce-a7ff-00aa003ca9f6}"] {
        rows.push(rstr(r"SOFTWARE\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked", g, ""));
    }
    rows.push(rdel_restore_str(&format!(r"{c}\Folder\shell\pintohome\command"), "DelegateExecute", verb));
    rows.push(rdel_restore_str(&format!(r"{c}\Folder\shell\pintohome"), "AppliesTo", r#"System.ParsingName:<>"::{f874310e-b6b7-47dc-bc84-b9e6b38f5903}" AND System.ParsingName:<>"::{679f85cb-0220-4080-b29b-5540cc05aab6}" AND System.IsFolder:=System.StructuredQueryType.Boolean#True"#));
    rows.push(rdel_restore_str(&format!(r"{c}\Folder\shell\pintohome"), "CommandStateHandler", verb));
    rows.push(rdel_restore_str(&format!(r"{c}\Folder\shell\pintohome"), "CommandStateSync", ""));
    rows.push(rdel_restore_str(&format!(r"{c}\Folder\shell\pintohome"), "MUIVerb", "@shell32.dll,-51601"));
    rows.push(rdel_restore_dword(&format!(r"{c}\Folder\shell\pintohome"), "SkipCloudDownload", 0));
    rows.push(rdel_restore_key(&format!(r"{c}\Folder\shell\pintohome")));
    let p = format!(r"{c}\*\shell\pintohomefile");
    if w11 {
        rows.push(rdel_restore_str(&format!(r"{p}\command"), "DelegateExecute", verb));
        rows.push(rdel_restore_str(&p, "CommandStateHandler", verb));
        rows.push(rdel_restore_str(&p, "CommandStateSync", ""));
        rows.push(rdel_restore_str(&p, "MUIVerb", "@shell32.dll,-51608"));
        rows.push(rdel_restore_str(&p, "NeverDefault", ""));
        rows.push(rdel_restore_dword(&p, "SkipCloudDownload", 0));
        rows.push(rdel_restore_key(&p));
    } else {
        for (path, name) in [
            (format!(r"{p}\command"), "DelegateExecute"),
            (p.clone(), "CommandStateHandler"),
            (p.clone(), "CommandStateSync"),
            (p.clone(), "MUIVerb"),
            (p.clone(), "NeverDefault"),
            (p.clone(), "SkipCloudDownload"),
        ] {
            rows.push(row(false, &path, name, Val::Delete, Val::Delete));
        }
        rows.push(Row { hkcu: false, path: p, name: None, apply: Val::Delete, default: Val::Delete, trusted: false });
    }
    rhandler_rows(&mut rows, &format!(r"{c}\exefile\shellex\ContextMenuHandlers\Compatibility"), "{1d27f844-3a1f-4410-85ac-14651078412d}");
    rhandler_rows(&mut rows, &format!(r"{c}\Folder\ShellEx\ContextMenuHandlers\Library Location"), "{3dad6c5d-2167-4cae-9914-f99e41c12cfa}");
    rhandler_rows(&mut rows, &format!(r"{c}\AllFilesystemObjects\shellex\ContextMenuHandlers\ModernSharing"), "{e2bf9676-5f8f-435c-97eb-11607a5bedf7}");
    rhandler_rows(&mut rows, &format!(r"{c}\AllFilesystemObjects\shellex\ContextMenuHandlers\SendTo"), "{7BA4C740-9E81-11CF-99D3-00AA004AE837}");
    rhandler_rows(&mut rows, &format!(r"{c}\UserLibraryFolder\shellex\ContextMenuHandlers\SendTo"), "{7BA4C740-9E81-11CF-99D3-00AA004AE837}");
    trusted_rows(rows)
}

fn legacy_settings_rows() -> Vec<Row> {
    let k = r"SOFTWARE\Classes\DesktopBackground\Shell\Personalization";
    let mut rows = vec![
        rstr(k, "Icon", "shell32.dll,-137"),
        rstr(k, "MUIVerb", "Legacy settings"),
        rstr(k, "Position", "Bottom"),
        rstr(k, "SubCommands", ""),
    ];
    let items = [
        ("001flyout", "SndVol.exe,-101", "Sound", "rundll32.exe shell32.dll,Control_RunDLL mmsys.cpl,,0"),
        ("002flyout", "powercpl.dll,0", "Power Options", "rundll32.exe shell32.dll,Control_RunDLL powercfg.cpl"),
        ("003flyout", "main.cpl", "Mouse Properties", "rundll32.exe shell32.dll,Control_RunDLL main.cpl,,0"),
        ("004flyout", "SystemPropertiesAdvanced.exe", "System Properties", "SystemPropertiesAdvanced.exe"),
        ("005flyout", "desk.cpl", "Desktop Icon Settings", "rundll32.exe shell32.dll,Control_RunDLL desk.cpl,,0"),
    ];
    for (n, icon, verb, cmd) in items {
        let base = format!(r"{k}\shell\{n}");
        rows.push(rstr(&base, "Icon", icon));
        rows.push(rstr(&base, "MUIVerb", verb));
        rows.push(rstr(&format!(r"{base}\command"), "(default)", cmd));
    }
    trusted_rows(rows)
}

fn new_files_rows() -> Vec<Row> {
    let c = r"SOFTWARE\Classes";
    let mut rows = Vec::new();
    for (ext, name) in [
        (".bat", "@C:\\Windows\\System32\\acppage.dll,-6002"),
        (".ps1", "@\"C:\\Windows\\system32\\windowspowershell\\v1.0\\powershell.exe\",-103"),
        (".reg", "@C:\\Windows\\regedit.exe,-309"),
    ] {
        let path = format!(r"{c}\{ext}\ShellNew");
        rows.push(rexp(&path, "ItemName", name));
        rows.push(rstr(&path, "NullFile", ""));
        rows.push(rkey(&path));
    }
    trusted_rows(rows)
}

fn powershell_cmd_rows() -> Vec<Row> {
    let c = r"SOFTWARE\Classes";
    let cmd = r#"PowerShell.exe -windowstyle hidden -Command "Start-Process cmd.exe -ArgumentList '/s,/k,pushd,%V' -Verb RunAs""#;
    let ps = r#"PowerShell.exe -windowstyle hidden -Command "Start-Process cmd.exe -ArgumentList '/s,/c,pushd %V && powershell' -Verb RunAs""#;
    let mut rows = Vec::new();
    for p in [r"Directory\background\shell", r"Directory\shell", r"Drive\shell", r"LibraryFolder\Shell"] {
        for (name, label, icon, command) in [
            ("OpenElevatedCmd", "Command Prompt (Administrator)", "cmd.exe", cmd),
            ("OpenElevatedPS", "Windows PowerShell (Run as Administrator)", "PowerShell.exe", ps),
        ] {
            let base = format!(r"{c}\{p}\{name}");
            rows.push(rstr(&base, "(default)", label));
            rows.push(rstr(&base, "NoWorkingDirectory", ""));
            rows.push(rstr(&base, "NeverDefault", ""));
            rows.push(rstr(&base, "Icon", icon));
            rows.push(rstr(&format!(r"{base}\command"), "(default)", command));
            rows.push(rkey(&base));
        }
    }
    trusted_rows(rows)
}

fn ps1_options_rows() -> Vec<Row> {
    let k = r"SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\run_edit";
    let mut rows = vec![rstr(k, "SubCommands", ""), rstr(k, "MUIVerb", "Run or modify...")];
    let items: &[(&str, &str, &str, &str, bool, bool)] = &[
        (
            "001RunwithPS",
            "Run with PowerShell",
            "powershell.exe",
            r#"powershell.exe "-Command" "if((Get-ExecutionPolicy ) -ne 'AllSigned') { Set-ExecutionPolicy -Scope Process Bypass }; & '%1'""#,
            false,
            false,
        ),
        (
            "002RunwithPSElevated",
            "Run with PowerShell as administrator",
            "powershell.exe",
            r#"powershell.exe "-Command" ""& {Start-Process PowerShell.exe -ArgumentList '-ExecutionPolicy RemoteSigned -File \"%1\"' -Verb RunAs}""#,
            true,
            false,
        ),
        (
            "005EditwithISE",
            "Open in PowerShell ISE",
            "powershell_ise.exe",
            r#"C:\Windows\System32\WindowsPowerShell\v1.0\powershell_ise.exe "%1""#,
            false,
            true,
        ),
        (
            "006EditwithISEelevated",
            "Open in PowerShell ISE as administrator",
            "powershell_ise.exe",
            r#"PowerShell -windowstyle hidden -Command "Start-Process cmd -ArgumentList '/s,/c,start PowerShell_ISE.exe "%1"'  -Verb RunAs""#,
            true,
            false,
        ),
        (
            "007EditwithISEx86",
            "Open in PowerShell ISE (x86)",
            "powershell_ise.exe",
            r#"C:\Windows\Syswow64\WindowsPowerShell\v1.0\powershell_ise.exe "%1""#,
            false,
            true,
        ),
        (
            "008EditwithISEx86elevated",
            "Open in PowerShell ISE (x86) as administrator",
            "powershell_ise.exe",
            r#"PowerShell -windowstyle hidden -Command "Start-Process cmd -ArgumentList '/s,/c,start %windir%\syswow64\WindowsPowerShell\v1.0\powershell_ise.exe "%1"'  -Verb RunAs""#,
            true,
            false,
        ),
        (
            "009EditwithNotepad",
            "Open in Notepad",
            "notepad.exe",
            r#"C:\Windows\System32\notepad.exe "%1""#,
            false,
            true,
        ),
        (
            "010EditwithNotepadElevated",
            "Open in Notepad as administrator",
            "notepad.exe",
            r#"PowerShell -windowstyle hidden -Command "Start-Process cmd -ArgumentList '/s,/c,start notepad.exe "%1"'  -Verb RunAs""#,
            true,
            false,
        ),
    ];
    for (n, verb, icon, command, shield, flags) in items {
        let base = format!(r"{k}\shell\{n}");
        rows.push(rstr(&base, "MUIVerb", verb));
        rows.push(rstr(&base, "Icon", icon));
        if *shield {
            rows.push(rstr(&base, "HasLUAShield", ""));
        }
        if *flags {
            rows.push(row(false, &base, "CommandFlags", Val::DWord(0x20), Val::Delete));
        }
        rows.push(rstr(&format!(r"{base}\Command"), "(default)", command));
    }
    rows.push(rkey(k));
    trusted_rows(rows)
}

fn run_as_admin_rows() -> Vec<Row> {
    let c = r"SOFTWARE\Classes";
    let mut rows = Vec::new();
    for (path, command) in [
        (
            r"Microsoft.PowerShellScript.1\Shell\runas",
            r#"powershell.exe "-Command" "if((Get-ExecutionPolicy ) -ne 'AllSigned') { Set-ExecutionPolicy -Scope Process Bypass }; & '%1'""#,
        ),
        (r"Msi.Package\shell\runas", r#""%SystemRoot%\System32\msiexec.exe" /i "%1" %*"#),
        (r"VBSFile\Shell\runas", r#""%SystemRoot%\System32\WScript.exe" "%1" %*"#),
    ] {
        let base = format!(r"{c}\{path}");
        rows.push(rstr(&base, "HasLUAShield", ""));
        rows.push(rexp(&format!(r"{base}\command"), "(default)", command));
        rows.push(rkey(&base));
    }
    trusted_rows(rows)
}

fn take_ownership_rows() -> Vec<Row> {
    let c = r"SOFTWARE\Classes";
    let file = r#"cmd.exe /c takeown /f "%1" && icacls "%1" /grant *S-1-5-32-544:F"#;
    let folder = r#"cmd.exe /c takeown /f "%1" /r /d y && icacls "%1" /grant *S-1-5-32-544:F /t"#;
    let mut rows = Vec::new();
    for (path, command) in [(r"*\shell\runas", file), (r"Directory\shell\runas", folder)] {
        let base = format!(r"{c}\{path}");
        rows.push(rstr(&base, "(default)", "Take Ownership"));
        rows.push(rstr(&format!(r"{base}\command"), "(default)", command));
        rows.push(rstr(&format!(r"{base}\command"), "IsolatedCommand", command));
        rows.push(rkey(&base));
    }
    trusted_rows(rows)
}

fn chkdsk_rows() -> Vec<Row> {
    let k = r"SOFTWARE\Classes\DesktopBackground\Shell\AkariChkdsk";
    let mut rows = vec![
        rstr(k, "MUIVerb", "CHKDSK"),
        rstr(k, "Icon", "cmd.exe"),
        rstr(k, "SubCommands", ""),
    ];
    for (n, verb, arg) in [
        ("001check", "Check the system drive", "scan"),
        ("002fix", "Fix its errors (F)", "f"),
        ("003sectors", "Look for bad sectors (R, slow)", "r"),
    ] {
        let base = format!(r"{k}\shell\{n}");
        rows.push(rstr(&base, "MUIVerb", verb));
        rows.push(rstr(&base, "Icon", "cmd.exe"));
        let cmd = format!(
            r#"powershell.exe -NoProfile -Command "Start-Process -FilePath cmd.exe -ArgumentList '/s','/k',('chkdsk ' + $env:SystemDrive + ' /{arg}') -Verb RunAs""#
        );
        rows.push(rstr(&format!(r"{base}\command"), "(default)", &cmd));
    }
    rows.push(rkey(k));
    trusted_rows(rows)
}

fn dism_rows() -> Vec<Row> {
    let k = r"SOFTWARE\Classes\DesktopBackground\Shell\AkariDism";
    let mut rows = vec![
        rstr(k, "MUIVerb", "DISM"),
        rstr(k, "Icon", "dism.exe"),
        rstr(k, "SubCommands", ""),
    ];
    for (n, verb, arg) in [
        ("001health", "Check health (quick)", "CheckHealth"),
        ("002scan", "Scan health (deep)", "ScanHealth"),
        ("003repair", "Restore health (repair)", "RestoreHealth"),
        ("004cleanup", "Clean up the component store", "StartComponentCleanup"),
    ] {
        let base = format!(r"{k}\shell\{n}");
        rows.push(rstr(&base, "MUIVerb", verb));
        rows.push(rstr(&base, "Icon", "dism.exe"));
        let cmd = format!(
            r#"powershell.exe -NoProfile -Command "Start-Process -FilePath cmd.exe -ArgumentList '/s','/k','dism /Online /Cleanup-Image /{arg}' -Verb RunAs""#
        );
        rows.push(rstr(&format!(r"{base}\command"), "(default)", &cmd));
    }
    rows.push(rkey(k));
    trusted_rows(rows)
}

// ---- Dispatcher ----

pub const EXTRA_TOGGLE_IDS: &[&str] = &[
    "apps-app-actions-off",
    "apps-notepad-no-new-badges",
    "apps-notepad-settings",
    "apps-photos-no-delete-warning",
    "apps-store-no-search-ads",
    "apps-store-settings",
    "apps-terminal-no-close-tabs-warning",
    "explorer-classic-context-menu",
    "context-remove-display",
    "context-remove-extract-all",
    "context-remove-personalize",
    "context-remove-print",
    "explorer-windows10-ribbon",
    "explorer-trim-context-menu",
    "context-add-legacy-settings",
    "context-add-new-files",
    "context-add-powershell-cmd",
    "context-add-ps1-options",
    "context-add-run-as-admin",
    "context-add-take-ownership",
    "context-chkdsk",
    "context-dism",
    "notifications-no-auto-dnd",
    "start-akarios-pins",
    "start-hide-accessibility-folders",
    "start-new-menu",
    "system-no-boot-ui",
    "taskbar-quick-settings-unpin",
    "taskbar-show-all-tray-icons",
    "theme-akarios-wallpaper",
    "theme-black-account-pictures",
    "theme-black-lock-screen",
    "theme-black-wallpaper",
];

pub const EXTRA_ACTION_IDS: &[&str] = &[
    "notifications-priority-list-empty",
    "sound-loudness-eq-tab",
    "start-akarios-shortcuts",
    "taskbar-unpin-all",
];

pub fn is_toggle(id: &str) -> bool {
    EXTRA_TOGGLE_IDS.contains(&id)
}

pub fn toggle_state(id: &str) -> Option<State> {
    Some(match id {
        "apps-app-actions-off" => app_actions_state(),
        "apps-notepad-no-new-badges" => notepad_badges_state(),
        "apps-notepad-settings" => notepad_settings_state(),
        "apps-photos-no-delete-warning" => photos_state(),
        "apps-store-no-search-ads" => store_search_state(),
        "apps-store-settings" => store_settings_state(),
        "apps-terminal-no-close-tabs-warning" => terminal_state(),
        "explorer-classic-context-menu" => classic_menu_state(),
        "context-remove-display" => context_remove_key_state("Display"),
        "context-remove-personalize" => context_remove_key_state("Personalize"),
        "context-remove-extract-all" => rows_state(&context_menu_rows()),
        "context-remove-print" => rows_state(&print_verb_rows()),
        "explorer-windows10-ribbon" => rows_state(&ribbon_rows()),
        "explorer-trim-context-menu" => rows_state(&trim_context_menu_rows()),
        "context-add-legacy-settings" => rows_state(&legacy_settings_rows()),
        "context-add-new-files" => rows_state(&new_files_rows()),
        "context-add-powershell-cmd" => rows_state(&powershell_cmd_rows()),
        "context-add-ps1-options" => rows_state(&ps1_options_rows()),
        "context-add-run-as-admin" => rows_state(&run_as_admin_rows()),
        "context-add-take-ownership" => rows_state(&take_ownership_rows()),
        "context-chkdsk" => rows_state(&chkdsk_rows()),
        "context-dism" => rows_state(&dism_rows()),
        "notifications-no-auto-dnd" => dnd_state(),
        "start-akarios-pins" => start_pins_state(),
        "start-hide-accessibility-folders" => hide_folders_state(),
        "start-new-menu" => rows_state(&start_new_menu_rows()),
        "system-no-boot-ui" => boot_ui_state(),
        "taskbar-quick-settings-unpin" => quick_settings_state(),
        "taskbar-show-all-tray-icons" => tray_icons_state(),
        "theme-akarios-wallpaper" => akari_wallpaper_state(),
        "theme-black-account-pictures" => account_pictures_state(),
        "theme-black-lock-screen" => lock_screen_state(),
        "theme-black-wallpaper" => black_wallpaper_state(),
        _ => return None,
    })
}

pub fn toggle_apply(id: &str, apply: bool) -> Result<(), String> {
    match id {
        "apps-app-actions-off" => app_actions_apply(apply),
        "apps-notepad-no-new-badges" => notepad_badges_apply(apply),
        "apps-notepad-settings" => notepad_settings_apply(apply),
        "apps-photos-no-delete-warning" => photos_apply(apply),
        "apps-store-no-search-ads" => store_search_apply(apply),
        "apps-store-settings" => store_settings_apply(apply),
        "apps-terminal-no-close-tabs-warning" => terminal_apply(apply),
        "explorer-classic-context-menu" => classic_menu_apply(apply),
        "context-remove-display" => context_remove_key_apply("Display", apply),
        "context-remove-personalize" => context_remove_key_apply("Personalize", apply),
        "context-remove-extract-all" => apply_rows(&context_menu_rows(), apply),
        "context-remove-print" => apply_rows(&print_verb_rows(), apply),
        "explorer-windows10-ribbon" => apply_rows(&ribbon_rows(), apply),
        "explorer-trim-context-menu" => apply_rows(&trim_context_menu_rows(), apply),
        "context-add-legacy-settings" => apply_rows(&legacy_settings_rows(), apply),
        "context-add-new-files" => apply_rows(&new_files_rows(), apply),
        "context-add-powershell-cmd" => apply_rows(&powershell_cmd_rows(), apply),
        "context-add-ps1-options" => apply_rows(&ps1_options_rows(), apply),
        "context-add-run-as-admin" => apply_rows(&run_as_admin_rows(), apply),
        "context-add-take-ownership" => apply_rows(&take_ownership_rows(), apply),
        "context-chkdsk" => apply_rows(&chkdsk_rows(), apply),
        "context-dism" => apply_rows(&dism_rows(), apply),
        "notifications-no-auto-dnd" => dnd_apply(apply),
        "start-akarios-pins" => start_pins_apply(apply),
        "start-hide-accessibility-folders" => hide_folders_apply(apply),
        "start-new-menu" => apply_rows(&start_new_menu_rows(), apply),
        "system-no-boot-ui" => boot_ui_apply(apply),
        "taskbar-quick-settings-unpin" => quick_settings_apply(apply),
        "taskbar-show-all-tray-icons" => tray_icons_apply(apply),
        "theme-akarios-wallpaper" => akari_wallpaper_apply(apply),
        "theme-black-account-pictures" => account_pictures_apply(apply),
        "theme-black-lock-screen" => lock_screen_apply(apply),
        "theme-black-wallpaper" => black_wallpaper_apply(apply),
        _ => Err(format!("unknown Customize toggle '{id}'")),
    }
}

// ---- Customize Actions ----

fn priority_notifications_empty() -> Result<String, String> {
    let base = cloud_current();
    let mut guids: Vec<String> = Vec::new();
    for name in ru::subkeys(true, base) {
        if let Some((guid, _)) = name.split_once('$') {
            if guid.starts_with('{') && !guids.contains(&guid.to_string()) {
                guids.push(guid.to_string());
            }
        }
    }
    if guids.is_empty() {
        return Ok("No account settings yet: nothing to change".into());
    }
    let bytes = extra().priority_notifications.clone();
    for g in guids {
        let path = format!(
            r"{base}\{g}$windows.data.donotdisturb.quiethoursprofile$quiethoursprofilelist\windows.data.donotdisturb.quiethoursprofile$microsoft.quiethoursprofile.priorityonly"
        );
        ru::write_binary(true, &path, "Data", bytes.clone())?;
    }
    Ok("Priority notifications list emptied".into())
}

fn loudness_eq_tab() -> Result<String, String> {
    let _ = crate::service::stop("audiosrv");
    let _ = crate::service::stop("AudioEndpointBuilder");
    let base = r"SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio\Render";
    let mut count = 0;
    for sub in ru::subkeys(false, base) {
        let path = format!(r"{base}\{sub}\FxProperties");
        let result = ru::write_string(
            false,
            &path,
            "{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},3",
            "{5860E1C5-F95C-4a7a-8EC8-8AEF24F379A1}",
        );
        if result.is_ok() {
            count += 1;
        }
    }
    let _ = crate::service::start("AudioEndpointBuilder");
    let _ = crate::service::start("audiosrv");
    Ok(format!("Enabled the Enhancements tab on {count} playback devices"))
}

fn create_shortcut(link: &Path, target: &str, args: &str, workdir: &str) -> Result<(), String> {
    use windows::core::{Interface, PCWSTR};
    use windows::Win32::System::Com::{CoCreateInstance, IPersistFile, CLSCTX_INPROC_SERVER};
    use windows::Win32::UI::Shell::{IShellLinkW, ShellLink};
    if let Some(dir) = link.parent() {
        let _ = std::fs::create_dir_all(dir);
    }
    let wide = |s: &str| -> Vec<u16> { s.encode_utf16().chain(std::iter::once(0)).collect() };
    unsafe {
        let link_obj: IShellLinkW = CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER)
            .map_err(|e| e.message())?;
        let target_w = wide(target);
        link_obj.SetPath(PCWSTR(target_w.as_ptr())).map_err(|e| e.message())?;
        if !args.is_empty() {
            let args_w = wide(args);
            link_obj.SetArguments(PCWSTR(args_w.as_ptr())).map_err(|e| e.message())?;
        }
        if !workdir.is_empty() {
            let wd_w = wide(workdir);
            link_obj.SetWorkingDirectory(PCWSTR(wd_w.as_ptr())).map_err(|e| e.message())?;
        }
        let file: IPersistFile = link_obj.cast().map_err(|e: windows::core::Error| e.message())?;
        let link_w = wide(&link.to_string_lossy());
        file.Save(PCWSTR(link_w.as_ptr()), true).map_err(|e| e.message())
    }
}

fn start_akarios_shortcuts() -> Result<String, String> {
    let programs = ru::program_data().join("Microsoft\\Windows\\Start Menu\\Programs");
    let user_programs = ru::app_data().join("Microsoft\\Windows\\Start Menu\\Programs");
    let links: Vec<(&str, String, String, String)> = vec![
        ("Start Menu Shortcuts 1", programs.to_string_lossy().into_owned(), String::new(), String::new()),
        ("Start Menu Shortcuts 2", user_programs.to_string_lossy().into_owned(), String::new(), String::new()),
        (
            "Startup Programs 1",
            user_programs.join("Startup").to_string_lossy().into_owned(),
            String::new(),
            String::new(),
        ),
        (
            "Startup Programs 2",
            programs.join("StartUp").to_string_lossy().into_owned(),
            String::new(),
            String::new(),
        ),
        (
            "Recycle Bin",
            "explorer.exe".into(),
            "shell:RecycleBinFolder".into(),
            String::new(),
        ),
    ];
    for (name, target, args, wd) in links {
        create_shortcut(&programs.join(format!("{name}.lnk")), &target, &args, &wd)?;
    }
    Ok("Start shortcuts added".into())
}

fn taskbar_unpin_all() -> Result<String, String> {
    ru::delete_tree(true, r"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband");
    let ql = ru::app_data().join("Microsoft").join("Internet Explorer").join("Quick Launch");
    if ql.exists() {
        let _ = std::fs::remove_dir_all(ql);
    }
    Ok("Taskbar pins removed".into())
}

pub fn run_action(id: &str) -> Option<Result<String, String>> {
    match id {
        "notifications-priority-list-empty" => Some(priority_notifications_empty()),
        "sound-loudness-eq-tab" => Some(loudness_eq_tab()),
        "start-akarios-shortcuts" => Some(start_akarios_shortcuts()),
        "taskbar-unpin-all" => Some(taskbar_unpin_all()),
        _ => None,
    }
}

// Keep the module's unused helper reachable for the generic rows path.
pub fn _unused(_: &Val) {}
