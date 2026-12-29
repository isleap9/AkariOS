// Native Store/Notepad/Photos app settings.dat access: a settings file is a registry hive, loaded with reg.exe.

use std::collections::HashMap;
use std::path::{Path, PathBuf};
use windows::Win32::Storage::FileSystem::{
    GetFileAttributesW, SetFileAttributesW, FILE_ATTRIBUTE_HIDDEN, FILE_ATTRIBUTE_NORMAL,
};

use crate::reg_util as ru;

fn settings_path(family: &str) -> PathBuf {
    ru::local_app_data()
        .join("Packages")
        .join(family)
        .join("Settings")
        .join("settings.dat")
}

fn temp_dir_name(tag: &str) -> PathBuf {
    let n = std::time::SystemTime::now()
        .duration_since(std::time::UNIX_EPOCH)
        .map(|d| d.as_nanos())
        .unwrap_or(0);
    std::env::temp_dir().join(format!("akari-{tag}-{}-{n}", std::process::id()))
}

fn delete_dir_force(dir: &Path) {
    if dir.exists() {
        clear_readonly_recursive(dir);
        let _ = std::fs::remove_dir_all(dir);
    }
}

fn clear_readonly_recursive(path: &Path) {
    fn clear(p: &Path) {
        if let Ok(meta) = std::fs::metadata(p) {
            let mut perms = meta.permissions();
            if perms.readonly() {
                perms.set_readonly(false);
                let _ = std::fs::set_permissions(p, perms);
            }
        }
        if p.is_dir() {
            if let Ok(entries) = std::fs::read_dir(p) {
                for entry in entries.flatten() {
                    clear(&entry.path());
                }
            }
        }
    }
    clear(path);
}

fn load_hive(hive: &str, file: &Path) -> bool {
    let key = format!("HKLM\\{hive}");
    let file_str = file.to_string_lossy().into_owned();
    for _ in 0..12 {
        let ok = ru::run_hidden("reg", &["load", &key, &file_str]).unwrap_or(false);
        if ok {
            return true;
        }
        std::thread::sleep(std::time::Duration::from_millis(250));
    }
    false
}

fn unload_hive(hive: &str) {
    let key = format!("HKLM\\{hive}");
    for _ in 0..12 {
        if ru::run_hidden("reg", &["unload", &key]).unwrap_or(false) {
            return;
        }
        std::thread::sleep(std::time::Duration::from_millis(250));
    }
}

/// Reads the first byte of each requested `LocalState\...` value from a copy of the app's settings hive.
pub fn read_app_settings(family: &str, names: &[&str]) -> Result<HashMap<String, Option<Vec<u8>>>, String> {
    let dat = settings_path(family);
    let mut out = HashMap::new();
    if !dat.exists() {
        for name in names {
            out.insert((*name).to_string(), None);
        }
        return Ok(out);
    }
    let dir = temp_dir_name("read");
    std::fs::create_dir_all(&dir).map_err(|e| e.to_string())?;
    let copy = dir.join("settings.dat");
    let copied = std::fs::copy(&dat, &copy).is_ok();
    if copied {
        for log in ["LOG1", "LOG2"] {
            let src = dat.with_extension(format!("dat.{log}"));
            let dst = dir.join(format!("settings.dat.{log}"));
            if src.exists() {
                let _ = std::fs::copy(src, dst);
            }
        }
    }
    if !copied {
        delete_dir_force(&dir);
        return Err("the settings file is held open".into());
    }
    if !load_hive("AkariAppRead", &copy) {
        delete_dir_force(&dir);
        return Err("could not load the settings hive".into());
    }
    let hklm = winreg::RegKey::predef(winreg::enums::HKEY_LOCAL_MACHINE);
    for name in names {
        let (key_path, value_name) = match name.rsplit_once('\\') {
            Some((k, v)) => (format!("AkariAppRead\\{k}"), v.to_string()),
            None => ("AkariAppRead".to_string(), (*name).to_string()),
        };
        let value = hklm
            .open_subkey(&key_path)
            .ok()
            .and_then(|key| key.get_raw_value(&value_name).ok())
            .map(|v| v.bytes.to_vec());
        out.insert((*name).to_string(), value);
    }
    drop(hklm);
    unload_hive("AkariAppRead");
    delete_dir_force(&dir);
    Ok(out)
}

/// Imports a .reg text into a copy of the app's settings hive (the text uses HKLM\AkariAppHive paths).
pub fn import_app_settings(family: &str, reg_text: &str) -> Result<(), String> {
    let dat = settings_path(family);
    if !dat.exists() {
        return Err(format!("{family} has no settings file yet"));
    }
    let dir = temp_dir_name("import");
    std::fs::create_dir_all(&dir).map_err(|e| e.to_string())?;
    let reg_file = dir.join("settings.reg");
    let mut bytes: Vec<u8> = vec![0xFF, 0xFE];
    for unit in reg_text.encode_utf16() {
        bytes.extend_from_slice(&unit.to_le_bytes());
    }
    std::fs::write(&reg_file, &bytes).map_err(|e| e.to_string())?;
    if !load_hive("AkariAppHive", &dat) {
        delete_dir_force(&dir);
        return Err("the app's settings could not be opened (close the app and try again)".into());
    }
    let reg_str = reg_file.to_string_lossy().into_owned();
    let import_ok = ru::run_hidden("reg", &["import", &reg_str]).unwrap_or(false);
    unload_hive("AkariAppHive");
    delete_dir_force(&dir);
    if import_ok {
        Ok(())
    } else {
        Err("reg.exe could not write the app's settings".into())
    }
}

pub fn delete_app_settings(family: &str) -> Result<(), String> {
    let dat = settings_path(family);
    if dat.exists() {
        clear_readonly_recursive(&dat);
        std::fs::remove_file(&dat).map_err(|e| e.to_string())?;
    }
    for log in ["LOG1", "LOG2"] {
        let p = dat.with_extension(format!("dat.{log}"));
        if p.exists() {
            clear_readonly_recursive(&p);
            let _ = std::fs::remove_file(p);
        }
    }
    Ok(())
}

/// State from first bytes: rows are (name, optimized byte, default byte).
pub fn app_rows_state(family: &str, rows: &[(&str, u8, u8)]) -> Option<crate::registry::State> {
    use crate::registry::State;
    let names: Vec<&str> = rows.iter().map(|r| r.0).collect();
    let values = read_app_settings(family, &names).ok()?;
    let mut opt = true;
    let mut def = true;
    for (name, value, default) in rows {
        let first = values
            .get(*name)
            .and_then(|v| v.as_ref())
            .and_then(|bytes| bytes.first().copied());
        if first != Some(*value) {
            opt = false;
        }
        if let Some(b) = first {
            if b != *default {
                def = false;
            }
        }
    }
    Some(if opt {
        State::Optimized
    } else if def {
        State::Default
    } else {
        State::Custom
    })
}

// Silence unused import if Windows' file attribute helpers are not needed in some builds.
#[allow(dead_code)]
fn _touch_attrs(path: &Path) {
    use std::os::windows::ffi::OsStrExt;
    use windows::core::PCWSTR;
    let wide: Vec<u16> = path.as_os_str().encode_wide().chain(std::iter::once(0)).collect();
    unsafe {
        let _ = GetFileAttributesW(PCWSTR(wide.as_ptr()));
        let _ = SetFileAttributesW(PCWSTR(wide.as_ptr()), FILE_ATTRIBUTE_NORMAL);
        let _ = FILE_ATTRIBUTE_HIDDEN;
    }
}
