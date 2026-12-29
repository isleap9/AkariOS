// Current Windows account info and actions, native only (no PowerShell).
use std::ffi::c_void;
use std::os::windows::ffi::OsStrExt;
use std::path::{Path, PathBuf};

use windows::core::{PCWSTR, PWSTR};
use windows::Win32::Foundation::{CloseHandle, HLOCAL, LocalFree};
use windows::Win32::Security::Authorization::ConvertSidToStringSidW;
use windows::Win32::Security::{GetTokenInformation, TokenUser, TOKEN_QUERY, TOKEN_USER};
use windows::Win32::System::Threading::{GetCurrentProcess, OpenProcessToken};
use windows::Win32::UI::Shell::ShellExecuteW;
use windows::Win32::UI::WindowsAndMessaging::SW_SHOWNORMAL;
use winreg::enums::HKEY_LOCAL_MACHINE;
use winreg::RegKey;

pub struct AccountInfo {
    pub name: String,
    pub avatar_path: Option<String>,
}

pub fn current_sid() -> Option<String> {
    unsafe {
        let mut token = windows::Win32::Foundation::HANDLE::default();
        if OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &mut token).is_err() {
            return None;
        }
        let mut len = 0u32;
        let _ = GetTokenInformation(token, TokenUser, None, 0, &mut len);
        if len == 0 {
            let _ = CloseHandle(token);
            return None;
        }
        let words = (len as usize + std::mem::size_of::<usize>() - 1) / std::mem::size_of::<usize>();
        let mut buf = vec![0usize; words];
        if GetTokenInformation(
            token,
            TokenUser,
            Some(buf.as_mut_ptr() as *mut c_void),
            (words * std::mem::size_of::<usize>()) as u32,
            &mut len,
        )
        .is_err()
        {
            let _ = CloseHandle(token);
            return None;
        }
        let user = &*(buf.as_ptr() as *const TOKEN_USER);
        let mut sid_string = PWSTR::null();
        if ConvertSidToStringSidW(user.User.Sid, &mut sid_string).is_err() {
            let _ = CloseHandle(token);
            return None;
        }
        let mut string_len = 0usize;
        if !sid_string.0.is_null() {
            while *sid_string.0.add(string_len) != 0 {
                string_len += 1;
            }
        }
        let sid = if string_len > 0 {
            let slice = std::slice::from_raw_parts(sid_string.0, string_len);
            Some(String::from_utf16_lossy(slice))
        } else {
            None
        };
        let _ = LocalFree(Some(HLOCAL(sid_string.0 as *mut c_void)));
        let _ = CloseHandle(token);
        sid
    }
}

fn image_mime_ok(path: &Path) -> bool {
    matches!(
        path.extension()
            .and_then(|e| e.to_str())
            .map(|e| e.to_ascii_lowercase())
            .as_deref(),
        Some("png") | Some("jpg") | Some("jpeg") | Some("bmp")
    )
}

fn largest_picture(dir: &Path) -> Option<PathBuf> {
    let entries = std::fs::read_dir(dir).ok()?;
    let mut best: Option<(u64, PathBuf)> = None;
    for entry in entries.flatten() {
        let path = entry.path();
        if !path.is_file() || !image_mime_ok(&path) {
            continue;
        }
        let size = entry.metadata().map(|m| m.len()).unwrap_or(0);
        if size > 0 && best.as_ref().map_or(true, |(s, _)| size > *s) {
            best = Some((size, path));
        }
    }
    best.map(|(_, path)| path)
}

fn account_picture(sid: Option<&str>) -> Option<String> {
    let hklm = RegKey::predef(HKEY_LOCAL_MACHINE);
    if let Some(sid) = sid {
        if let Ok(key) = hklm.open_subkey(format!(
            "SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\AccountPicture\\Users\\{sid}"
        )) {
            for name in ["Image240", "Image192", "Image208", "Image96", "Image448", "Image32"] {
                if let Ok(path) = key.get_value::<String, _>(name) {
                    if !path.trim().is_empty() && Path::new(&path).is_file() {
                        return Some(path);
                    }
                }
            }
        }
        let public = std::env::var_os("PUBLIC")
            .map(PathBuf::from)
            .unwrap_or_else(|| PathBuf::from("C:\\Users\\Public"));
        if let Some(path) = largest_picture(&public.join("AccountPictures").join(sid)) {
            return Some(path.to_string_lossy().into_owned());
        }
    }
    None
}

pub fn info() -> AccountInfo {
    let raw = std::env::var("USERNAME")
        .or_else(|_| std::env::var("USER"))
        .unwrap_or_else(|_| "Windows user".into());
    let trimmed = raw.trim();
    let name = if trimmed.is_empty() || trimmed.contains('@') {
        "Windows user".to_string()
    } else {
        trimmed.to_string()
    };
    let sid = current_sid();
    let avatar_path = account_picture(sid.as_deref());
    AccountInfo { name, avatar_path }
}

pub fn open(target: &str) -> Result<(), String> {
    let target = match target {
        "settings" => "ms-settings:yourinfo".to_string(),
        "folder" => std::env::var("USERPROFILE").map_err(|e| e.to_string())?,
        _ => return Err("unknown target".into()),
    };
    let wide: Vec<u16> = std::ffi::OsStr::new(&target)
        .encode_wide()
        .chain(std::iter::once(0))
        .collect();
    let op: Vec<u16> = "open".encode_utf16().chain(std::iter::once(0)).collect();
    unsafe {
        ShellExecuteW(
            None,
            PCWSTR(op.as_ptr()),
            PCWSTR(wide.as_ptr()),
            PCWSTR::null(),
            PCWSTR::null(),
            SW_SHOWNORMAL,
        );
    }
    Ok(())
}
