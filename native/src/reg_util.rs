// Shared native registry/file/service helpers for the remaining Tweak families.

use std::os::windows::process::CommandExt;
use std::process::Command;
use winreg::enums::*;
use winreg::{RegKey, RegValue};

pub const CREATE_NO_WINDOW: u32 = 0x08000000;

pub fn root(hkcu: bool) -> RegKey {
    if hkcu {
        RegKey::predef(HKEY_CURRENT_USER)
    } else {
        RegKey::predef(HKEY_LOCAL_MACHINE)
    }
}

pub fn read_dword(hkcu: bool, path: &str, name: &str) -> Option<u32> {
    root(hkcu).open_subkey(path).ok()?.get_value::<u32, _>(name).ok()
}

pub fn read_qword(hkcu: bool, path: &str, name: &str) -> Option<u64> {
    root(hkcu).open_subkey(path).ok()?.get_value::<u64, _>(name).ok()
}

pub fn read_string(hkcu: bool, path: &str, name: &str) -> Option<String> {
    root(hkcu).open_subkey(path).ok()?.get_value::<String, _>(name).ok()
}

pub fn read_raw(hkcu: bool, path: &str, name: &str) -> Option<Vec<u8>> {
    root(hkcu)
        .open_subkey(path)
        .ok()?
        .get_raw_value(name)
        .ok()
        .map(|v| v.bytes.to_vec())
}

pub fn write_dword(hkcu: bool, path: &str, name: &str, value: u32) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_value(name, &value).map_err(|e| format!("{path}: {e}"))
}

pub fn write_dword_trusted(hkcu: bool, path: &str, name: &str, value: u32) -> Result<(), String> {
    match write_dword(hkcu, path, name, value) {
        Ok(()) => Ok(()),
        Err(_) if !hkcu => crate::trusted::with_trusted(|| write_dword(false, path, name, value))?,
        Err(e) => Err(e),
    }
}

pub fn write_string(hkcu: bool, path: &str, name: &str, value: &str) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_value(name, &value.to_string()).map_err(|e| format!("{path}: {e}"))
}

pub fn write_string_trusted(hkcu: bool, path: &str, name: &str, value: &str) -> Result<(), String> {
    match write_string(hkcu, path, name, value) {
        Ok(()) => Ok(()),
        Err(_) if !hkcu => {
            crate::trusted::with_trusted(|| write_string(false, path, name, value))?
        }
        Err(e) => Err(e),
    }
}

pub fn write_expand_string(hkcu: bool, path: &str, name: &str, value: &str) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_raw_value(
        name,
        &RegValue {
            bytes: value.encode_utf16().chain(std::iter::once(0)).flat_map(|u| u.to_le_bytes()).collect::<Vec<u8>>().into(),
            vtype: REG_EXPAND_SZ,
        },
    )
    .map_err(|e| format!("{path}: {e}"))
}

pub fn write_binary(hkcu: bool, path: &str, name: &str, bytes: Vec<u8>) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_raw_value(name, &RegValue { bytes: bytes.into(), vtype: REG_BINARY })
        .map_err(|e| format!("{path}: {e}"))
}

pub fn write_none(path: &str, name: &str) -> Result<(), String> {
    let (key, _) = root(true).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_raw_value(name, &RegValue { bytes: Vec::<u8>::new().into(), vtype: REG_NONE })
        .map_err(|e| format!("{path}: {e}"))
}

pub fn delete_value(hkcu: bool, path: &str, name: &str) -> Result<(), String> {
    if let Ok(key) = root(hkcu).open_subkey_with_flags(path, KEY_SET_VALUE) {
        match key.delete_value(name) {
            Ok(_) => {}
            Err(err) if err.kind() == std::io::ErrorKind::NotFound => {}
            Err(err) => return Err(format!("{path}\\{name}: {err}")),
        }
    }
    Ok(())
}

pub fn delete_value_trusted(hkcu: bool, path: &str, name: &str) -> Result<(), String> {
    match delete_value(hkcu, path, name) {
        Ok(()) => Ok(()),
        Err(_) if !hkcu => crate::trusted::with_trusted(|| delete_value(false, path, name))?,
        Err(e) => Err(e),
    }
}

pub fn create_key(hkcu: bool, path: &str) -> Result<RegKey, String> {
    root(hkcu).create_subkey(path).map(|(k, _)| k).map_err(|e| format!("{path}: {e}"))
}

pub fn create_key_trusted(path: &str) -> Result<(), String> {
    match create_key(false, path) {
        Ok(_) => Ok(()),
        Err(_) => {
            crate::trusted::with_trusted(|| create_key(false, path))??;
            Ok(())
        }
    }
}

pub fn key_exists(hkcu: bool, path: &str) -> bool {
    root(hkcu).open_subkey(path).is_ok()
}

pub fn delete_tree(hkcu: bool, path: &str) {
    let hive = root(hkcu);
    if hive.open_subkey(path).is_ok() {
        let _ = hive.delete_subkey_all(path);
    }
}

pub fn delete_tree_trusted(hkcu: bool, path: &str) {
    if delete_tree_ok(hkcu, path) {
        return;
    }
    if !hkcu {
        let _ = crate::trusted::with_trusted(|| {
            let hive = root(false);
            if hive.open_subkey(path).is_ok() {
                let _ = hive.delete_subkey_all(path);
            }
        });
    }
}

fn delete_tree_ok(hkcu: bool, path: &str) -> bool {
    let hive = root(hkcu);
    if hive.open_subkey(path).is_ok() {
        hive.delete_subkey_all(path).is_ok()
    } else {
        true
    }
}

pub fn value_names(hkcu: bool, path: &str) -> Vec<String> {
    let mut names = Vec::new();
    if let Ok(key) = root(hkcu).open_subkey(path) {
        for item in key.enum_values().flatten() {
            names.push(item.0);
        }
    }
    names
}

pub fn subkeys(hkcu: bool, path: &str) -> Vec<String> {
    let mut names = Vec::new();
    if let Ok(key) = root(hkcu).open_subkey(path) {
        for name in key.enum_keys().flatten() {
            names.push(name);
        }
    }
    names
}

pub fn run_hidden(program: &str, args: &[&str]) -> Result<bool, String> {
    let status = Command::new(program)
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .status()
        .map_err(|e| format!("{program}: {e}"))?;
    Ok(status.success())
}

pub fn capture_hidden(program: &str, args: &[&str]) -> Result<String, String> {
    let output = Command::new(program)
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("{program}: {e}"))?;
    Ok(String::from_utf8_lossy(&output.stdout).into_owned())
}

pub fn stop_processes(names: &[&str]) {
    for name in names {
        let image = format!("{name}.exe");
        let _ = Command::new("taskkill")
            .args(["/F", "/IM", &image])
            .creation_flags(CREATE_NO_WINDOW)
            .status();
    }
}

pub fn kill_process_name(name: &str) {
    stop_processes(&[name]);
}

pub fn restart_explorer() {
    stop_processes(&["explorer"]);
    for _ in 0..10 {
        std::thread::sleep(std::time::Duration::from_millis(500));
        let out = capture_hidden("tasklist", &["/FI", "IMAGENAME eq explorer.exe"]).unwrap_or_default();
        if out.to_ascii_lowercase().contains("explorer.exe") {
            return;
        }
    }
    if let Some(root) = std::env::var_os("SystemRoot") {
        let exe = std::path::PathBuf::from(root).join("explorer.exe");
        let _ = Command::new(exe).spawn();
    }
}

pub fn build_number() -> u32 {
    read_string(false, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "CurrentBuild")
        .and_then(|s| s.parse().ok())
        .unwrap_or(22000)
}

pub fn ubr() -> u32 {
    read_dword(false, "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "UBR").unwrap_or(0)
}

pub fn system_root() -> std::path::PathBuf {
    std::env::var_os("SystemRoot")
        .map(std::path::PathBuf::from)
        .unwrap_or_else(|| std::path::PathBuf::from("C:\\Windows"))
}

pub fn local_app_data() -> std::path::PathBuf {
    std::env::var_os("LOCALAPPDATA")
        .map(std::path::PathBuf::from)
        .unwrap_or_default()
}

pub fn program_data() -> std::path::PathBuf {
    std::env::var_os("ProgramData")
        .map(std::path::PathBuf::from)
        .unwrap_or_else(|| std::path::PathBuf::from("C:\\ProgramData"))
}

pub fn app_data() -> std::path::PathBuf {
    std::env::var_os("APPDATA")
        .map(std::path::PathBuf::from)
        .unwrap_or_default()
}

pub fn set_file_attributes_hidden(path: &std::path::Path, hidden: bool) {
    use std::os::windows::ffi::OsStrExt;
    use windows::core::PCWSTR;
    use windows::Win32::Storage::FileSystem::{
        GetFileAttributesW, SetFileAttributesW, FILE_ATTRIBUTE_HIDDEN, FILE_ATTRIBUTE_SYSTEM,
        INVALID_FILE_ATTRIBUTES,
    };
    let wide: Vec<u16> = path.as_os_str().encode_wide().chain(std::iter::once(0)).collect();
    unsafe {
        let attrs = GetFileAttributesW(PCWSTR(wide.as_ptr()));
        if attrs == INVALID_FILE_ATTRIBUTES || (attrs & FILE_ATTRIBUTE_SYSTEM.0) != 0 {
            return;
        }
        let new_attrs = if hidden {
            attrs | FILE_ATTRIBUTE_HIDDEN.0
        } else {
            attrs & !FILE_ATTRIBUTE_HIDDEN.0
        };
        let _ = SetFileAttributesW(
            PCWSTR(wide.as_ptr()),
            windows::Win32::Storage::FileSystem::FILE_FLAGS_AND_ATTRIBUTES(new_attrs),
        );
    }
}

pub fn set_hidden_recursive(path: &std::path::Path, hidden: bool) {
    if !path.exists() {
        return;
    }
    let mut stack = vec![path.to_path_buf()];
    while let Some(item) = stack.pop() {
        set_file_attributes_hidden(&item, hidden);
        if item.is_dir() {
            if let Ok(entries) = std::fs::read_dir(&item) {
                for entry in entries.flatten() {
                    stack.push(entry.path());
                }
            }
        }
    }
}

pub fn is_hidden(path: &std::path::Path) -> bool {
    use std::os::windows::ffi::OsStrExt;
    use windows::core::PCWSTR;
    use windows::Win32::Storage::FileSystem::{
        GetFileAttributesW, FILE_ATTRIBUTE_HIDDEN, INVALID_FILE_ATTRIBUTES,
    };
    let wide: Vec<u16> = path.as_os_str().encode_wide().chain(std::iter::once(0)).collect();
    unsafe {
        let attrs = GetFileAttributesW(PCWSTR(wide.as_ptr()));
        attrs != INVALID_FILE_ATTRIBUTES && (attrs & FILE_ATTRIBUTE_HIDDEN.0) != 0
    }
}

pub fn delete_children(dir: &std::path::Path) -> u32 {
    let mut count = 0;
    if let Ok(entries) = std::fs::read_dir(dir) {
        for entry in entries.flatten() {
            let p = entry.path();
            let ok = if p.is_dir() {
                std::fs::remove_dir_all(&p).is_ok()
            } else {
                std::fs::remove_file(&p).is_ok()
            };
            if ok {
                count += 1;
            }
        }
    }
    count
}

pub fn deny_mask(path: &std::path::Path) -> u32 {
    use std::ffi::c_void;
    use windows::core::PCWSTR;
    use windows::Win32::Foundation::{HLOCAL, LocalFree};
    use windows::Win32::Security::Authorization::{
        ConvertStringSidToSidW, GetExplicitEntriesFromAclW, GetNamedSecurityInfoW, DENY_ACCESS,
        EXPLICIT_ACCESS_W, SE_FILE_OBJECT,
    };
    use windows::Win32::Security::{EqualSid, ACL, DACL_SECURITY_INFORMATION, PSECURITY_DESCRIPTOR, PSID};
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
            for entry in std::slice::from_raw_parts(entries, count as usize) {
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

pub fn apply_deny(path: &std::path::Path, mask: u32) -> Result<(), String> {
    if !path.exists() {
        return Err(format!("{} does not exist", path.display()));
    }
    let permission = format!("(W)");
    let status = Command::new("icacls")
        .args([path.to_string_lossy().as_ref(), "/deny", &format!("*S-1-1-0:{permission}")])
        .creation_flags(CREATE_NO_WINDOW)
        .status()
        .map_err(|e| e.to_string())?;
    if status.success() {
        Ok(())
    } else {
        let _ = mask;
        Err("icacls could not set the deny rule".into())
    }
}

pub fn remove_deny(path: &std::path::Path) -> Result<(), String> {
    if !path.exists() {
        return Ok(());
    }
    let _ = Command::new("icacls")
        .args([path.to_string_lossy().as_ref(), "/remove:d", "*S-1-1-0"])
        .creation_flags(CREATE_NO_WINDOW)
        .status();
    Ok(())
}

pub fn download_to(url: &str, out: &std::path::Path) -> Result<(), String> {
    if let Some(dir) = out.parent() {
        let _ = std::fs::create_dir_all(dir);
    }
    let out_str = out.to_string_lossy().into_owned();
    let ok = Command::new("curl.exe")
        .args(["-L", "--fail", "--silent", "--show-error", "-o", &out_str, url])
        .creation_flags(CREATE_NO_WINDOW)
        .status()
        .map(|s| s.success())
        .unwrap_or(false);
    if ok && out.is_file() {
        Ok(())
    } else {
        Err(format!("could not download {url}"))
    }
}

pub fn save_akari_file(name: &str, out: &std::path::Path) -> Result<(), String> {
    let url = format!("https://github.com/isleap9/AkariOS-Files/releases/download/Files/{name}");
    download_to(&url, out)
}


pub fn remembered_state(id: &str) -> Option<bool> {
    let path = local_app_data().join("Akari").join("state.json");
    let text = std::fs::read_to_string(path).ok()?;
    let value: serde_json::Value = serde_json::from_str(&text).ok()?;
    value.get(id).and_then(|v| v.as_bool())
}

pub fn set_remembered_state(id: &str, applied: bool) {
    let dir = local_app_data().join("Akari");
    let _ = std::fs::create_dir_all(&dir);
    let path = dir.join("state.json");
    let mut map: serde_json::Map<String, serde_json::Value> = std::fs::read_to_string(&path)
        .ok()
        .and_then(|t| serde_json::from_str::<serde_json::Value>(&t).ok())
        .and_then(|v| v.as_object().cloned())
        .unwrap_or_default();
    map.insert(id.to_string(), serde_json::Value::Bool(applied));
    if let Ok(text) = serde_json::to_string_pretty(&serde_json::Value::Object(map)) {
        let _ = std::fs::write(path, text);
    }
}

pub fn create_shortcut(link: &std::path::Path, target: &str, args: &str, workdir: &str) -> Result<(), String> {
    use windows::core::{Interface, PCWSTR};
    use windows::Win32::System::Com::{CoCreateInstance, IPersistFile, CLSCTX_INPROC_SERVER};
    use windows::Win32::UI::Shell::{IShellLinkW, ShellLink};
    if let Some(dir) = link.parent() {
        let _ = std::fs::create_dir_all(dir);
    }
    let wide = |s: &str| -> Vec<u16> { s.encode_utf16().chain(std::iter::once(0)).collect() };
    unsafe {
        let link_obj: IShellLinkW =
            CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER).map_err(|e| e.message())?;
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

pub fn read_default_string(hkcu: bool, path: &str) -> Option<String> {
    root(hkcu).open_subkey(path).ok()?.get_value::<String, _>("").ok()
}

pub fn delete_reg_key(hkcu: bool, path: &str) {
    delete_tree(hkcu, path);
}

pub fn service_exists(name: &str) -> bool {
    if root(false)
        .open_subkey(format!("SYSTEM\\CurrentControlSet\\Services\\{name}"))
        .is_ok()
    {
        return true;
    }
    false
}


// ---- AkariOS log file (%LOCALAPPDATA%\Akari\akari.log) ----
use std::sync::Mutex;

static LOG_LOCK: Mutex<()> = Mutex::new(());

pub fn log_dir() -> std::path::PathBuf {
    local_app_data().join("Akari")
}

pub fn log_path() -> std::path::PathBuf {
    log_dir().join("akari.log")
}

fn local_timestamp() -> String {
    use windows::Win32::System::SystemInformation::GetLocalTime;
    let t = unsafe { GetLocalTime() };
    format!(
        "{:04}-{:02}-{:02}T{:02}:{:02}:{:02}",
        t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond
    )
}

pub fn log_line(message: &str) {
    let _guard = LOG_LOCK.lock();
    let dir = log_dir();
    let _ = std::fs::create_dir_all(&dir);
    let path = dir.join("akari.log");
    if let Ok(meta) = std::fs::metadata(&path) {
        if meta.len() >= 2 * 1024 * 1024 {
            let old = dir.join("akari.log.1");
            let _ = std::fs::remove_file(&old);
            let _ = std::fs::rename(&path, &old);
        }
    }
    let line = format!("[{}] {}\r\n", local_timestamp(), message);
    use std::io::Write;
    if let Ok(mut f) = std::fs::OpenOptions::new().create(true).append(true).open(&path) {
        let _ = f.write_all(line.as_bytes());
    }
}
