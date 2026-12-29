use serde_json::{json, Value};
use std::sync::Mutex;
use winreg::enums::HKEY_LOCAL_MACHINE;
use winreg::RegKey;

use windows::core::PCWSTR;
use windows::Win32::Foundation::{CloseHandle, FILETIME};
use windows::Win32::Storage::FileSystem::GetDiskFreeSpaceExW;
use windows::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS,
};
use windows::Win32::System::SystemInformation::{GlobalMemoryStatusEx, MEMORYSTATUSEX};
use windows::Win32::System::Threading::GetSystemTimes;

#[derive(Clone, Copy)]
struct CpuSample {
    idle: u64,
    kernel: u64,
    user: u64,
}

pub struct SystemInfoState {
    last_cpu: Mutex<Option<CpuSample>>,
}

impl SystemInfoState {
    pub fn new() -> Self {
        Self {
            last_cpu: Mutex::new(None),
        }
    }
}

fn filetime_value(time: FILETIME) -> u64 {
    ((time.dwHighDateTime as u64) << 32) | time.dwLowDateTime as u64
}

fn cpu_load(state: &SystemInfoState) -> u32 {
    let mut idle = FILETIME {
        dwLowDateTime: 0,
        dwHighDateTime: 0,
    };
    let mut kernel = idle;
    let mut user = idle;
    if unsafe { GetSystemTimes(Some(&mut idle), Some(&mut kernel), Some(&mut user)) }.is_err() {
        return 0;
    }
    let now = CpuSample {
        idle: filetime_value(idle),
        kernel: filetime_value(kernel),
        user: filetime_value(user),
    };
    let mut guard = match state.last_cpu.lock() {
        Ok(value) => value,
        Err(_) => return 0,
    };
    let load = if let Some(previous) = *guard {
        let delta_idle = now.idle.saturating_sub(previous.idle);
        let delta_kernel = now.kernel.saturating_sub(previous.kernel);
        let delta_user = now.user.saturating_sub(previous.user);
        let total = delta_kernel + delta_user;
        if total == 0 {
            0.0
        } else {
            ((total.saturating_sub(delta_idle)) as f64 / total as f64) * 100.0
        }
    } else {
        let total = now.kernel + now.user;
        if total == 0 {
            0.0
        } else {
            ((total.saturating_sub(now.idle)) as f64 / total as f64) * 100.0
        }
    };
    *guard = Some(now);
    load.round().clamp(0.0, 100.0) as u32
}

fn memory_status() -> MEMORYSTATUSEX {
    let mut status = MEMORYSTATUSEX {
        dwLength: std::mem::size_of::<MEMORYSTATUSEX>() as u32,
        dwMemoryLoad: 0,
        ullTotalPhys: 0,
        ullAvailPhys: 0,
        ullTotalPageFile: 0,
        ullAvailPageFile: 0,
        ullTotalVirtual: 0,
        ullAvailVirtual: 0,
        ullAvailExtendedVirtual: 0,
    };
    let _ = unsafe { GlobalMemoryStatusEx(&mut status) };
    status
}

fn process_count() -> u32 {
    let mut count = 0u32;
    unsafe {
        let Ok(snapshot) = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0) else {
            return 0;
        };
        let mut entry: PROCESSENTRY32W = std::mem::zeroed();
        entry.dwSize = std::mem::size_of::<PROCESSENTRY32W>() as u32;
        if Process32FirstW(snapshot, &mut entry).is_ok() {
            loop {
                count += 1;
                if Process32NextW(snapshot, &mut entry).is_err() {
                    break;
                }
            }
        }
        let _ = CloseHandle(snapshot);
    }
    count
}

fn disk_space() -> (String, u64, u64, u32) {
    let drive = std::env::var("SystemDrive").unwrap_or_else(|_| "C:".into());
    let root: Vec<u16> = format!("{drive}\\").encode_utf16().chain([0u16]).collect();
    let mut available = 0u64;
    let mut total = 0u64;
    let mut free = 0u64;
    let ok = unsafe {
        GetDiskFreeSpaceExW(
            PCWSTR(root.as_ptr()),
            Some(&mut available as *mut u64),
            Some(&mut total as *mut u64),
            Some(&mut free as *mut u64),
        )
    };
    if ok.is_err() || total == 0 {
        return (drive, 0, 0, 0);
    }
    let gb = 1024.0 * 1024.0 * 1024.0;
    let used = total.saturating_sub(available) as f64 / gb;
    let free_gb = free as f64 / gb;
    let percent = ((used / (total as f64 / gb)) * 100.0).round() as u32;
    (drive, used.round() as u64, free_gb.round() as u64, percent)
}

fn reg_string(path: &str, name: &str) -> Option<String> {
    let hklm = RegKey::predef(HKEY_LOCAL_MACHINE);
    let key = hklm.open_subkey(path).ok()?;
    key.get_value::<String, _>(name).ok()
}

fn os_name() -> String {
    let path = "SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion";
    let mut product = reg_string(path, "ProductName")
        .map(|value| value.trim().to_string())
        .filter(|value| !value.is_empty())
        .unwrap_or_else(|| "Windows".into());
    let build = reg_string(path, "CurrentBuild")
        .and_then(|value| value.parse::<u32>().ok())
        .or_else(|| {
            reg_string(path, "CurrentBuildNumber").and_then(|value| value.parse::<u32>().ok())
        })
        .unwrap_or(0);
    if build >= 22000 && product.starts_with("Windows 10") {
        product = product.replacen("Windows 10", "Windows 11", 1);
    }
    product
}

fn cpu_name() -> String {
    let raw = reg_string(
        "HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0",
        "ProcessorNameString",
    )
    .or_else(|| std::env::var("PROCESSOR_IDENTIFIER").ok())
    .unwrap_or_else(|| "Unknown processor".into());
    raw.split_whitespace().collect::<Vec<_>>().join(" ")
}

fn gpu_name() -> String {
    let path = "SYSTEM\\CurrentControlSet\\Control\\Class\\{4d36e968-e325-11ce-bfc1-08002be10318}";
    let hklm = RegKey::predef(HKEY_LOCAL_MACHINE);
    if let Ok(key) = hklm.open_subkey(path) {
        let mut names: Vec<String> = Vec::new();
        for sub in key.enum_keys().flatten() {
            if sub.len() != 4 || !sub.chars().all(|c| c.is_ascii_digit()) {
                continue;
            }
            if let Ok(adapter) = key.open_subkey(&sub) {
                if let Ok(desc) = adapter.get_value::<String, _>("DriverDesc") {
                    let desc = desc.trim().to_string();
                    if !desc.is_empty() && !names.contains(&desc) {
                        names.push(desc);
                    }
                }
            }
        }
        if !names.is_empty() {
            return names.join(" + ");
        }
    }
    "Graphics".into()
}

#[tauri::command]
pub fn get_system_info(state: tauri::State<'_, SystemInfoState>) -> Result<Value, String> {
    let load = cpu_load(&state);
    let mem = memory_status();
    let gb = 1024.0 * 1024.0 * 1024.0;
    let total_gb = mem.ullTotalPhys as f64 / gb;
    let used_gb = (mem.ullTotalPhys.saturating_sub(mem.ullAvailPhys)) as f64 / gb;
    let ram_percent = if mem.ullTotalPhys > 0 {
        ((used_gb / total_gb) * 100.0).round() as u32
    } else {
        0
    };
    let (disk_letter, disk_used_gb, disk_free_gb, disk_percent) = disk_space();
    let threads = std::thread::available_parallelism()
        .map(|value| value.get() as u32)
        .unwrap_or(0);
    let data = json!({
        "os": os_name(),
        "cpu": cpu_name(),
        "gpu": gpu_name(),
        "cores": threads,
        "threads": threads,
        "cpuLoad": load,
        "ramUsedGb": (used_gb * 10.0).round() / 10.0,
        "ramTotalGb": (total_gb * 10.0).round() / 10.0,
        "ramPercent": ram_percent,
        "processes": process_count(),
        "diskLetter": disk_letter,
        "diskUsedGb": disk_used_gb,
        "diskFreeGb": disk_free_gb,
        "diskPercent": disk_percent,
        "restorePoint": ""
    });
    Ok(json!({ "ok": true, "data": data }))
}
