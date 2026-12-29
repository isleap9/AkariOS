// Current Windows account for the sidebar card.
use serde_json::Value;
use std::os::windows::process::CommandExt;
use std::process::Command;

const NO_WINDOW: u32 = 0x0800_0000;

const SCRIPT: &str = r#"
$ErrorActionPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$id = [Security.Principal.WindowsIdentity]::GetCurrent()
$u = Get-LocalUser -SID $id.User
$name = if ($u.FullName) { $u.FullName } else { $env:USERNAME }
$key = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\$($id.User.Value)"
$pic = Get-ItemProperty $key
$path = @($pic.Image208, $pic.Image192, $pic.Image96, $pic.Image448) | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
$avatar = if ($path) { 'data:image/jpeg;base64,' + [Convert]::ToBase64String([IO.File]::ReadAllBytes($path)) }
@{
    name   = $name
    avatar = $avatar
} | ConvertTo-Json -Compress
"#;

#[tauri::command]
pub async fn account_info() -> Result<Value, String> {
    tauri::async_runtime::spawn_blocking(|| {
        let out = Command::new("powershell.exe")
            .args(["-NoProfile", "-NonInteractive", "-Command", SCRIPT])
            .creation_flags(NO_WINDOW)
            .output()
            .map_err(|e| e.to_string())?;
        serde_json::from_slice(&out.stdout).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| e.to_string())?
}

// The UI sends only a fixed word, never a path or command.
#[tauri::command]
pub fn account_open(target: String) -> Result<(), String> {
    let arg = match target.as_str() {
        "settings" => "ms-settings:yourinfo".to_string(),
        "folder" => std::env::var("USERPROFILE").map_err(|e| e.to_string())?,
        _ => return Err("unknown target".into()),
    };
    Command::new("explorer.exe").arg(arg).spawn().map(|_| ()).map_err(|e| e.to_string())
}
