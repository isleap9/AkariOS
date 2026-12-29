// Fast native Windows stats for the pure-Rust Dashboard.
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
use windows::Win32::System::Services::{
    RegisterServiceCtrlHandlerW, SetServiceStatus, StartServiceCtrlDispatcherW, SERVICE_ACCEPT_STOP,
    SERVICE_CONTROL_STOP, SERVICE_RUNNING, SERVICE_START_PENDING, SERVICE_STATUS,
    SERVICE_STOPPED, SERVICE_TABLE_ENTRYW, SERVICE_WIN32_OWN_PROCESS,
};
use windows::Win32::Media::{timeBeginPeriod, timeEndPeriod};
use std::sync::atomic::{AtomicBool, Ordering};
use std::time::Duration;

#[derive(Clone, Copy)]
struct CpuSample {
    idle: u64,
    kernel: u64,
    user: u64,
}

pub struct SysStats {
    pub cpu_load: i32,
    pub ram_used_gb: f32,
    pub ram_total_gb: f32,
    pub ram_percent: i32,
    pub processes: i32,
    pub os: String,
    pub cpu: String,
    pub gpu: String,
    pub disk_used_gb: i32,
    pub disk_free_gb: i32,
    pub disk_percent: i32,
}

pub struct SystemReader {
    last_cpu: Option<CpuSample>,
}

impl SystemReader {
    pub fn new() -> Self {
        Self { last_cpu: None }
    }

    pub fn read(&mut self) -> SysStats {
        let cpu_load = self.cpu_load();
        let mem = memory_status();
        let gb = 1024.0 * 1024.0 * 1024.0;
        let total_gb = mem.ullTotalPhys as f64 / gb;
        let used_gb = mem.ullTotalPhys.saturating_sub(mem.ullAvailPhys) as f64 / gb;
        let ram_percent = if mem.ullTotalPhys > 0 {
            ((used_gb / total_gb) * 100.0).round() as i32
        } else {
            0
        };
        let (disk_used, disk_free, disk_percent) = disk_space();
        SysStats {
            cpu_load,
            ram_used_gb: ((used_gb * 10.0).round() / 10.0) as f32,
            ram_total_gb: ((total_gb * 10.0).round() / 10.0) as f32,
            ram_percent,
            processes: process_count(),
            os: os_name(),
            cpu: cpu_name(),
            gpu: gpu_name(),
            disk_used_gb: disk_used,
            disk_free_gb: disk_free,
            disk_percent,
        }
    }

    fn cpu_load(&mut self) -> i32 {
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
        let load = if let Some(previous) = self.last_cpu {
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
        self.last_cpu = Some(now);
        load.round().clamp(0.0, 100.0) as i32
    }
}

fn filetime_value(time: FILETIME) -> u64 {
    ((time.dwHighDateTime as u64) << 32) | time.dwLowDateTime as u64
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

fn process_count() -> i32 {
    let mut count = 0i32;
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

fn disk_space() -> (i32, i32, i32) {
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
        return (0, 0, 0);
    }
    let gb = 1024.0 * 1024.0 * 1024.0;
    let used_gb = total.saturating_sub(available) as f64 / gb;
    let free_gb = free as f64 / gb;
    let percent = ((used_gb / (total as f64 / gb)) * 100.0).round() as i32;
    (used_gb.round() as i32, free_gb.round() as i32, percent)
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


static TIMER_STOP: AtomicBool = AtomicBool::new(false);

unsafe extern "system" fn timer_ctrl_handler(control: u32) {
    if control == SERVICE_CONTROL_STOP {
        TIMER_STOP.store(true, Ordering::SeqCst);
    }
}

unsafe extern "system" fn timer_service_main(_argc: u32, _argv: *mut windows::core::PWSTR) {
    let name: Vec<u16> = "Set Timer Resolution Service\0".encode_utf16().collect();
    let handle = match RegisterServiceCtrlHandlerW(
        PCWSTR(name.as_ptr()),
        Some(timer_ctrl_handler),
    ) {
        Ok(h) => h,
        Err(_) => return,
    };
    let mut status = SERVICE_STATUS {
        dwServiceType: SERVICE_WIN32_OWN_PROCESS,
        dwCurrentState: SERVICE_START_PENDING,
        dwControlsAccepted: 0,
        dwWin32ExitCode: 0,
        dwServiceSpecificExitCode: 0,
        dwCheckPoint: 0,
        dwWaitHint: 0,
    };
    let _ = SetServiceStatus(handle, &status);
    status.dwCurrentState = SERVICE_RUNNING;
    status.dwControlsAccepted = SERVICE_ACCEPT_STOP;
    let _ = SetServiceStatus(handle, &status);
    timeBeginPeriod(1);
    while !TIMER_STOP.load(Ordering::SeqCst) {
        std::thread::sleep(Duration::from_secs(1));
    }
    timeEndPeriod(1);
    status.dwCurrentState = SERVICE_STOPPED;
    status.dwControlsAccepted = 0;
    let _ = SetServiceStatus(handle, &status);
}

/// Entry point when the executable is started by the Service Control Manager as "--timer-service".
pub fn run_timer_service() {
    let name: &'static mut [u16] = Box::leak("Set Timer Resolution Service\0".encode_utf16().collect::<Vec<u16>>().into_boxed_slice());
    let table = [
        SERVICE_TABLE_ENTRYW {
            lpServiceName: windows::core::PWSTR(name.as_mut_ptr()),
            lpServiceProc: Some(timer_service_main),
        },
        SERVICE_TABLE_ENTRYW::default(),
    ];
    unsafe {
        let _ = StartServiceCtrlDispatcherW(table.as_ptr());
    }
}
