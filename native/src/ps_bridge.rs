// Embeds the PowerShell app source and launches One-click through its CLI engine.

use std::os::windows::process::CommandExt;
use std::path::{Path, PathBuf};
use std::process::{Child, Command};

const BUNDLE: &[u8] = include_bytes!(concat!(env!("OUT_DIR"), "/akari_src.bin"));

fn fnv1a(bytes: &[u8]) -> u64 {
    let mut hash: u64 = 0xcbf29ce484222325;
    for b in bytes {
        hash ^= *b as u64;
        hash = hash.wrapping_mul(0x100000001b3);
    }
    hash
}

fn ps_root() -> PathBuf {
    let hash = format!("{:016x}", fnv1a(BUNDLE));
    crate::reg_util::program_data().join("Akari").join("ps").join(hash)
}

fn extract_bundle() -> Result<PathBuf, String> {
    let root = ps_root();
    let akari = root.join("Akari.ps1");
    if akari.is_file() {
        return Ok(root);
    }
    std::fs::create_dir_all(&root).map_err(|e| format!("ps folder: {e}"))?;
    let mut pos = 0usize;
    while pos + 4 <= BUNDLE.len() {
        let len = u32::from_le_bytes([BUNDLE[pos], BUNDLE[pos + 1], BUNDLE[pos + 2], BUNDLE[pos + 3]]) as usize;
        pos += 4;
        if len == 0 {
            break;
        }
        if pos + len + 8 > BUNDLE.len() {
            break;
        }
        let rel = String::from_utf8_lossy(&BUNDLE[pos..pos + len]).replace('\\', "/");
        pos += len;
        let size = u64::from_le_bytes([
            BUNDLE[pos],
            BUNDLE[pos + 1],
            BUNDLE[pos + 2],
            BUNDLE[pos + 3],
            BUNDLE[pos + 4],
            BUNDLE[pos + 5],
            BUNDLE[pos + 6],
            BUNDLE[pos + 7],
        ]) as usize;
        pos += 8;
        if pos + size > BUNDLE.len() {
            break;
        }
        let bytes = &BUNDLE[pos..pos + size];
        pos += size;
        if rel.contains("..") {
            continue;
        }
        let out = root.join(rel);
        if let Some(parent) = out.parent() {
            std::fs::create_dir_all(parent).map_err(|e| format!("{}: {e}", parent.display()))?;
        }
        std::fs::write(&out, bytes).map_err(|e| format!("{}: {e}", out.display()))?;
    }
    if akari.is_file() {
        crate::reg_util::log_line(&format!("PowerShell source extracted to {}", root.display()));
        Ok(root)
    } else {
        Err("the embedded PowerShell source could not be extracted".into())
    }
}

fn ps_quote(path: &Path) -> String {
    path.to_string_lossy().replace('\'', "''")
}

pub fn launch_oneclick(picks: &crate::presets::OneClickPicks) -> Result<Child, String> {
    let root = extract_bundle()?;
    let data_dir = crate::reg_util::program_data().join("Akari");
    std::fs::create_dir_all(&data_dir).map_err(|e| e.to_string())?;
    let picks_path = data_dir.join("oneclick-picks.json");
    let picks_json = serde_json::json!({
        "Browser": picks.browser,
        "Chassis": picks.chassis,
        "Security": picks.security,
        "Drivers": picks.drivers,
        "KeepXbox": picks.keep_xbox,
        "Wallpaper": picks.wallpaper,
        "Update": picks.update,
        "KeepEdge": picks.keep_edge,
        "KeepOneDrive": picks.keep_onedrive,
        "Notifications": picks.notifications,
        "Ipv4Only": picks.ipv4_only,
        "Theme": picks.theme,
        "Taskbar": picks.taskbar,
        "Animations": picks.animations,
        "StoreApps": picks.store_apps,
        "TimerResolution": picks.timer_resolution,
    });
    std::fs::write(
        &picks_path,
        serde_json::to_string_pretty(&picks_json).map_err(|e| e.to_string())?,
    )
    .map_err(|e| e.to_string())?;

    let root_q = ps_quote(&root);
    let picks_q = ps_quote(&picks_path);
    let command = format!(
        r#"$ErrorActionPreference = 'Stop'
$root = '{root}'
$picksFile = '{picks}'
$AkariExpectedPath = Join-Path $env:LOCALAPPDATA 'Akari\expected.json'
$AkariHistoryDir = Join-Path $env:LOCALAPPDATA 'Akari\history'
$AkariOriginalsPath = Join-Path $env:LOCALAPPDATA 'Akari\originals.json'
$AkariTweaksCache = Join-Path $env:ProgramData 'Akari\tweaks-cache.ps1'
$AkariRunPath = Join-Path $env:ProgramData 'Akari\run.json'
$AkariConsoleBars = $true
foreach ($f in 'Log','Trusted','Registry','Loader','State','Runner','Appx','Winget','AppSetup','System','Presets','Phases','Restore','History','Version') {{ . (Join-Path $root "Core\$f.ps1") }}
Write-AkariBanner 'AkariOS One-click is running...'
$picks = @{{}}
foreach ($p in (Get-Content -LiteralPath $picksFile -Raw | ConvertFrom-Json).PSObject.Properties) {{ $picks[$p.Name] = $p.Value }}
$base = Read-AkariPreset (Join-Path $root 'Presets\AkariOS.json') $true
if (-not $base) {{ Write-Host 'AkariOS preset could not be read.'; exit 1 }}
$oneClickPreset = Get-AkariOneClickPreset $base $picks
$rp = New-AkariRestorePoint 'AkariOS'
if (-not $rp.Ok) {{
    Write-Host "Restore point failed: $($rp.Message)"
    try {{
        Add-Type -AssemblyName PresentationFramework
        $go = [System.Windows.MessageBox]::Show("Akari could not create a restore point:`n`n$($rp.Message)`n`nRun AkariOS One-click without a restore point?", 'Akari', 'YesNo', 'Warning')
        if ($go -ne 'Yes') {{ Write-Log 'One-click cancelled: no restore point.'; exit }}
    }} catch {{ Write-Log 'One-click: continuing without a restore point.' }}
}}
Write-Log 'Reading the apps and features on this PC...'
$loaded = Get-AkariTweaks (Join-Path $root 'Tweaks')
$r = New-AkariPresetRun $oneClickPreset $loaded
$r.Run.RegSkip = @(Get-AkariOneClickRegSkip $oneClickPreset.Skip $r.Tweaks)
$status = @(Start-AkariPhases $r.Run $r.Tweaks | Where-Object {{ $_ -is [string] }}) | Select-Object -Last 1
Clear-AkariConsoleBar
if ($status -ne 'Restarting') {{
    Write-AkariRunSummary $r.Run.Outcomes
    Write-AkariConsoleClose
    Start-Sleep -Seconds 8
}}
"#,
        root = root_q,
        picks = picks_q,
    );
    let mut units: Vec<u16> = Vec::with_capacity(command.len() + 1);
    for unit in command.encode_utf16() {
        units.push(unit);
    }
    let bytes: Vec<u8> = units.iter().flat_map(|u| u.to_le_bytes()).collect();
    let encoded = base64(&bytes);
    let ps = crate::reg_util::system_root()
        .join("System32")
        .join("WindowsPowerShell")
        .join("v1.0")
        .join("powershell.exe");
    crate::reg_util::log_line(&format!(
        "One-click: launching PowerShell CLI ({}), source {}",
        ps.display(),
        root.display()
    ));
    Command::new(&ps)
        .args([
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-WindowStyle",
            "Maximized",
            "-EncodedCommand",
            &encoded,
        ])
        .creation_flags(0) // own visible console window
        .spawn()
        .map_err(|e| format!("could not start PowerShell: {e}"))
}

fn base64(data: &[u8]) -> String {
    const TABLE: &[u8; 64] = b"ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
    let mut out = String::with_capacity((data.len() + 2) / 3 * 4);
    for chunk in data.chunks(3) {
        let b0 = chunk[0] as u32;
        let b1 = if chunk.len() > 1 { chunk[1] as u32 } else { 0 };
        let b2 = if chunk.len() > 2 { chunk[2] as u32 } else { 0 };
        let n = (b0 << 16) | (b1 << 8) | b2;
        out.push(TABLE[((n >> 18) & 63) as usize] as char);
        out.push(TABLE[((n >> 12) & 63) as usize] as char);
        if chunk.len() > 1 {
            out.push(TABLE[((n >> 6) & 63) as usize] as char);
        } else {
            out.push('=');
        }
        if chunk.len() > 2 {
            out.push(TABLE[(n & 63) as usize] as char);
        } else {
            out.push('=');
        }
    }
    out
}
