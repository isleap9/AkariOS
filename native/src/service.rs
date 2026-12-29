// Windows service helpers: the timer-resolution service and updates' service start types.

use std::ffi::OsStr;
use std::os::windows::ffi::OsStrExt;

use windows::core::PCWSTR;
use windows::Win32::System::Services::{
    CloseServiceHandle, ControlService, CreateServiceW, DeleteService, OpenSCManagerW, OpenServiceW,
    StartServiceW, SC_MANAGER_CONNECT, SC_MANAGER_CREATE_SERVICE, SERVICE_AUTO_START, SERVICE_CONTROL_STOP,
    SERVICE_ERROR_NORMAL, SERVICE_START, SERVICE_STATUS, SERVICE_STOP, SERVICE_WIN32_OWN_PROCESS,
};

fn wide(text: &str) -> Vec<u16> {
    OsStr::new(text).encode_wide().chain(std::iter::once(0)).collect()
}

pub fn start_type(name: &str) -> Option<u32> {
    winreg::RegKey::predef(winreg::enums::HKEY_LOCAL_MACHINE)
        .open_subkey(format!("SYSTEM\\CurrentControlSet\\Services\\{name}"))
        .ok()?
        .get_value::<u32, _>("Start")
        .ok()
}

pub fn create_auto(name: &str, bin_path: &str) -> Result<(), String> {
    unsafe {
        let scm = OpenSCManagerW(None, None, SC_MANAGER_CONNECT | SC_MANAGER_CREATE_SERVICE)
            .map_err(|e| format!("SCM: {}", e.message()))?;
        let name_w = wide(name);
        let bin_w = wide(bin_path);
        let result = CreateServiceW(
            scm,
            PCWSTR(name_w.as_ptr()),
            PCWSTR(name_w.as_ptr()),
            windows::Win32::System::Services::SERVICE_ALL_ACCESS,
            SERVICE_WIN32_OWN_PROCESS,
            SERVICE_AUTO_START,
            SERVICE_ERROR_NORMAL,
            PCWSTR(bin_w.as_ptr()),
            None,
            None,
            None,
            None,
            None,
        );
        let _ = CloseServiceHandle(scm);
        match result {
            Ok(handle) => {
                let _ = CloseServiceHandle(handle);
                Ok(())
            }
            Err(e) => Err(format!("CreateService: {}", e.message())),
        }
    }
}

pub fn stop(name: &str) -> Result<(), String> {
    unsafe {
        let scm = OpenSCManagerW(None, None, SC_MANAGER_CONNECT).map_err(|e| e.message())?;
        let name_w = wide(name);
        let service = match OpenServiceW(scm, PCWSTR(name_w.as_ptr()), SERVICE_STOP | SERVICE_START) {
            Ok(s) => s,
            Err(_) => {
                let _ = CloseServiceHandle(scm);
                return Ok(());
            }
        };
        let mut status = SERVICE_STATUS::default();
        let _ = ControlService(service, SERVICE_CONTROL_STOP, &mut status);
        let _ = CloseServiceHandle(service);
        let _ = CloseServiceHandle(scm);
        Ok(())
    }
}

pub fn start(name: &str) -> Result<(), String> {
    unsafe {
        let scm = OpenSCManagerW(None, None, SC_MANAGER_CONNECT).map_err(|e| e.message())?;
        let name_w = wide(name);
        let service = OpenServiceW(scm, PCWSTR(name_w.as_ptr()), SERVICE_START).map_err(|e| e.message())?;
        let result = StartServiceW(service, None).map_err(|e| e.message());
        let _ = CloseServiceHandle(service);
        let _ = CloseServiceHandle(scm);
        result
    }
}

pub fn delete(name: &str) -> Result<(), String> {
    let _ = stop(name);
    unsafe {
        let scm = OpenSCManagerW(None, None, SC_MANAGER_CONNECT).map_err(|e| e.message())?;
        let name_w = wide(name);
        let service = match OpenServiceW(
            scm,
            PCWSTR(name_w.as_ptr()),
            windows::Win32::System::Services::SERVICE_ALL_ACCESS,
        ) {
            Ok(s) => s,
            Err(_) => {
                let _ = CloseServiceHandle(scm);
                return Ok(());
            }
        };
        let result = DeleteService(service).map_err(|e| e.message());
        let _ = CloseServiceHandle(service);
        let _ = CloseServiceHandle(scm);
        result
    }
}

pub fn list_names() -> Vec<String> {
    let mut out = Vec::new();
    if let Ok(key) = winreg::RegKey::predef(winreg::enums::HKEY_LOCAL_MACHINE)
        .open_subkey("SYSTEM\\CurrentControlSet\\Services")
    {
        for name in key.enum_keys().flatten() {
            out.push(name);
        }
    }
    out
}
