#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod account;
mod bridge;
mod commands;
mod system;

use base64::Engine as _;
use serde::Serialize;
use std::fs;
use std::path::{Path, PathBuf};

#[derive(Serialize)]
struct UserProfile {
    name: String,
    avatar: Option<String>,
}

fn image_mime(path: &Path) -> Option<&'static str> {
    match path
        .extension()
        .and_then(|ext| ext.to_str())
        .map(|ext| ext.to_ascii_lowercase())
        .as_deref()
    {
        Some("png") => Some("image/png"),
        Some("jpg") | Some("jpeg") => Some("image/jpeg"),
        Some("bmp") => Some("image/bmp"),
        Some("webp") => Some("image/webp"),
        _ => None,
    }
}

fn largest_picture(dir: &Path, depth: u8) -> Option<(u64, PathBuf)> {
    if depth > 3 {
        return None;
    }
    let entries = fs::read_dir(dir).ok()?;
    let mut best: Option<(u64, PathBuf)> = None;
    for entry in entries.flatten() {
        let path = entry.path();
        if path.is_dir() {
            if let Some(found) = largest_picture(&path, depth + 1) {
                if best.as_ref().map_or(true, |(size, _)| found.0 > *size) {
                    best = Some(found);
                }
            }
            continue;
        }
        if image_mime(&path).is_none() {
            continue;
        }
        let size = entry.metadata().map(|meta| meta.len()).unwrap_or(0);
        if size == 0 {
            continue;
        }
        if best.as_ref().map_or(true, |(best_size, _)| size > *best_size) {
            best = Some((size, path));
        }
    }
    best
}

fn current_sid() -> Option<String> {
    let mut command = std::process::Command::new("whoami");
    command.args(["/user", "/fo", "csv", "/nh"]);
    #[cfg(windows)]
    {
        use std::os::windows::process::CommandExt;
        command.creation_flags(0x08000000);
    }
    let output = command.output().ok()?;
    if !output.status.success() {
        return None;
    }
    let text = String::from_utf8_lossy(&output.stdout);
    let line = text.lines().find(|line| !line.trim().is_empty())?;
    let sid = line
        .rsplit(',')
        .next()
        .unwrap_or("")
        .trim()
        .trim_matches('"');
    if sid.starts_with("S-") {
        Some(sid.to_string())
    } else {
        None
    }
}

fn picture_dirs() -> Vec<PathBuf> {
    let mut dirs = Vec::new();
    if let Some(sid) = current_sid() {
        let public = std::env::var_os("PUBLIC")
            .map(PathBuf::from)
            .unwrap_or_else(|| PathBuf::from("C:\\Users\\Public"));
        dirs.push(public.join("AccountPictures").join(sid));
    }
    if let Some(profile) = std::env::var_os("USERPROFILE") {
        dirs.push(
            PathBuf::from(&profile)
                .join("AppData")
                .join("Roaming")
                .join("Microsoft")
                .join("Windows")
                .join("AccountPictures"),
        );
        dirs.push(
            PathBuf::from(&profile)
                .join("AppData")
                .join("Local")
                .join("Microsoft")
                .join("Windows")
                .join("AccountPictures"),
        );
    }
    if let Some(appdata) = std::env::var_os("APPDATA") {
        dirs.push(
            PathBuf::from(appdata)
                .join("Microsoft")
                .join("Windows")
                .join("AccountPictures"),
        );
    }
    dirs
}

fn account_picture() -> Option<String> {
    for dir in picture_dirs() {
        let Some((_, path)) = largest_picture(&dir, 0) else {
            continue;
        };
        let Ok(bytes) = fs::read(&path) else {
            continue;
        };
        if bytes.is_empty() {
            continue;
        }
        let Some(mime) = image_mime(&path) else {
            continue;
        };
        let encoded = base64::engine::general_purpose::STANDARD.encode(bytes);
        return Some(format!("data:{mime};base64,{encoded}"));
    }
    None
}

#[tauri::command]
fn get_user_profile() -> UserProfile {
    let name = std::env::var("USERNAME")
        .or_else(|_| std::env::var("USER"))
        .unwrap_or_else(|_| "User".into());
    UserProfile {
        name,
        avatar: account_picture(),
    }
}

fn main() {
    tauri::Builder::default()
        .manage(commands::CatalogBridge(std::sync::Mutex::new(
            commands::CatalogState::new(),
        )))
        .manage(commands::SystemBridge(std::sync::Mutex::new(
            bridge::Bridge::new(),
        )))
        .manage(system::SystemInfoState::new())
        .invoke_handler(tauri::generate_handler![
            get_user_profile,
            account::account_info,
            account::account_open,
            commands::get_catalog,
            commands::get_state,
            system::get_system_info,
            commands::apply,
            commands::revert,
            commands::restore_point
        ])
        .run(tauri::generate_context!())
        .expect("error while running AkariOS");
}
