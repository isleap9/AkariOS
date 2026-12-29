// Native TrustedInstaller impersonation for registry keys an administrator cannot write.

use std::ffi::OsStr;
use std::os::windows::ffi::OsStrExt;
use serde::{Deserialize, Serialize};
use serde_json::Value as Json;
use windows::core::PCWSTR;
use windows::Win32::Foundation::{CloseHandle, HANDLE};
use windows::Win32::Security::{
    DuplicateTokenEx, SecurityImpersonation, TokenImpersonation, TOKEN_ALL_ACCESS, TOKEN_DUPLICATE,
    TOKEN_QUERY,
};
use windows::Win32::System::Diagnostics::ToolHelp::{
    CreateToolhelp32Snapshot, Process32FirstW, Process32NextW, PROCESSENTRY32W, TH32CS_SNAPPROCESS,
};
use windows::Win32::System::Services::{
    ChangeServiceConfigW, CloseServiceHandle, ControlService, OpenSCManagerW, OpenServiceW,
    QueryServiceConfigW, QueryServiceStatus, StartServiceW, ENUM_SERVICE_TYPE, QUERY_SERVICE_CONFIGW,
    SC_HANDLE, SC_MANAGER_CONNECT, SERVICE_CHANGE_CONFIG, SERVICE_CONTROL_STOP, SERVICE_ERROR,
    SERVICE_NO_CHANGE, SERVICE_QUERY_CONFIG, SERVICE_QUERY_STATUS, SERVICE_START, SERVICE_START_TYPE,
    SERVICE_STATUS, SERVICE_STOP,
};
use windows::Win32::System::Threading::{OpenProcess, OpenProcessToken, SetThreadToken, PROCESS_QUERY_LIMITED_INFORMATION};

fn wide(text: &str) -> Vec<u16> {
    OsStr::new(text).encode_wide().chain(std::iter::once(0)).collect()
}

fn start_service() -> Result<(), String> {
    unsafe {
        let scm = OpenSCManagerW(None, None, SC_MANAGER_CONNECT).map_err(|e| e.message())?;
        let name = wide("TrustedInstaller");
        let service = OpenServiceW(scm, PCWSTR(name.as_ptr()), SERVICE_START).map_err(|e| e.message())?;
        let result = StartServiceW(service, None);
        let _ = CloseServiceHandle(service);
        let _ = CloseServiceHandle(scm);
        match result {
            Ok(()) => Ok(()),
            Err(e) => {
                // ERROR_SERVICE_ALREADY_RUNNING is fine.
                if e.code().0 == 0x80070420u32 as i32 {
                    Ok(())
                } else {
                    Err(e.message())
                }
            }
        }
    }
}

fn trusted_installer_pid() -> Option<u32> {
    unsafe {
        let snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0).ok()?;
        let mut entry = PROCESSENTRY32W {
            dwSize: std::mem::size_of::<PROCESSENTRY32W>() as u32,
            ..Default::default()
        };
        let mut pid = None;
        if Process32FirstW(snapshot, &mut entry).is_ok() {
            loop {
                let name = String::from_utf16_lossy(
                    &entry.szExeFile[..entry.szExeFile.iter().position(|c| *c == 0).unwrap_or(entry.szExeFile.len())],
                );
                if name.eq_ignore_ascii_case("TrustedInstaller.exe") {
                    pid = Some(entry.th32ProcessID);
                    break;
                }
                if Process32NextW(snapshot, &mut entry).is_err() {
                    break;
                }
            }
        }
        let _ = CloseHandle(snapshot);
        pid
    }
}

pub fn with_trusted<F, R>(f: F) -> Result<R, String>
where
    F: FnOnce() -> R,
{
    start_service()?;
    let mut pid = None;
    for _ in 0..60 {
        pid = trusted_installer_pid();
        if pid.is_some() {
            break;
        }
        std::thread::sleep(std::time::Duration::from_millis(100));
    }
    let pid = pid.ok_or_else(|| "TrustedInstaller did not start".to_string())?;
    unsafe {
        let process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid).map_err(|e| e.message())?;
        let mut token = HANDLE::default();
        if let Err(e) = OpenProcessToken(process, TOKEN_DUPLICATE | TOKEN_QUERY, &mut token) {
            let _ = CloseHandle(process);
            return Err(e.message());
        }
        let mut dup = HANDLE::default();
        let dup_result = DuplicateTokenEx(
            token,
            TOKEN_ALL_ACCESS,
            None,
            SecurityImpersonation,
            TokenImpersonation,
            &mut dup,
        );
        let _ = CloseHandle(token);
        let _ = CloseHandle(process);
        dup_result.map_err(|e| e.message())?;
        SetThreadToken(None, Some(dup)).map_err(|e| e.message())?;
        let result = f();
        let _ = SetThreadToken(None, None);
        let _ = CloseHandle(dup);
        let _ = crate::service::stop("TrustedInstaller");
        Ok(result)
    }
}


// ---- TrustedInstaller service helper (works on Windows 11 where the process token can't be opened) ----

#[derive(Serialize, Deserialize, Clone, Debug)]
pub struct TrustedOp {
    pub path: String,
    #[serde(default)]
    pub name: String,
    #[serde(rename = "type", default)]
    pub kind: String,
    #[serde(default)]
    pub value: Option<Json>,
}

#[derive(Serialize, Deserialize)]
struct TrustedRequest {
    ops: Vec<TrustedOp>,
}

#[derive(Serialize, Deserialize, Default)]
struct TrustedResponse {
    errors: Vec<String>,
}

fn pwstr_to_string(p: windows::core::PWSTR) -> String {
    if p.0.is_null() {
        return String::new();
    }
    unsafe {
        let mut len = 0usize;
        while *p.0.add(len) != 0 {
            len += 1;
        }
        String::from_utf16_lossy(std::slice::from_raw_parts(p.0, len))
    }
}

unsafe fn query_binpath(service: SC_HANDLE) -> Result<String, String> {
    let mut needed = 0u32;
    let _ = QueryServiceConfigW(service, None, 0, &mut needed);
    if needed == 0 {
        return Err("QueryServiceConfigW returned no size".into());
    }
    let mut buf = vec![0u8; needed as usize];
    QueryServiceConfigW(
        service,
        Some(buf.as_mut_ptr() as *mut QUERY_SERVICE_CONFIGW),
        needed,
        &mut needed,
    )
    .map_err(|e| format!("QueryServiceConfigW: {}", e.message()))?;
    let cfg = &*(buf.as_ptr() as *const QUERY_SERVICE_CONFIGW);
    Ok(pwstr_to_string(cfg.lpBinaryPathName))
}

unsafe fn change_binpath(service: SC_HANDLE, path: &str) -> Result<(), String> {
    let w = wide(path);
    ChangeServiceConfigW(
        service,
        ENUM_SERVICE_TYPE(SERVICE_NO_CHANGE),
        SERVICE_START_TYPE(SERVICE_NO_CHANGE),
        SERVICE_ERROR(SERVICE_NO_CHANGE),
        PCWSTR(w.as_ptr()),
        PCWSTR::null(),
        None,
        PCWSTR::null(),
        PCWSTR::null(),
        PCWSTR::null(),
        PCWSTR::null(),
    )
    .map_err(|e| format!("ChangeServiceConfigW: {}", e.message()))
}

unsafe fn stop_service_wait(service: SC_HANDLE) {
    let mut status = SERVICE_STATUS::default();
    let _ = ControlService(service, SERVICE_CONTROL_STOP, &mut status);
    for _ in 0..100 {
        let mut st = SERVICE_STATUS::default();
        if QueryServiceStatus(service, &mut st).is_err() {
            break;
        }
        if st.dwCurrentState == windows::Win32::System::Services::SERVICE_STOPPED {
            break;
        }
        std::thread::sleep(std::time::Duration::from_millis(100));
    }
}

pub fn apply_ops_trusted(ops: Vec<TrustedOp>) -> Result<(), String> {
    if ops.is_empty() {
        return Ok(());
    }
    let dir = crate::reg_util::system_root().join("Temp");
    let _ = std::fs::create_dir_all(&dir);
    let pid = std::process::id();
    let req = dir.join(format!("akari-trusted-{pid}.req.json"));
    let res = dir.join(format!("akari-trusted-{pid}.res.json"));
    let _ = std::fs::remove_file(&res);
    let request = TrustedRequest { ops };
    std::fs::write(&req, serde_json::to_vec(&request).map_err(|e| e.to_string())?)
        .map_err(|e| format!("trusted request: {e}"))?;

    let result = (|| -> Result<(), String> {
        let scm = unsafe {
            OpenSCManagerW(None, None, SC_MANAGER_CONNECT).map_err(|e| format!("SCM: {}", e.message()))?
        };
        let rights = SERVICE_QUERY_CONFIG | SERVICE_CHANGE_CONFIG | SERVICE_START | SERVICE_STOP | SERVICE_QUERY_STATUS;
        let name_w = wide("TrustedInstaller");
        let service = unsafe {
            OpenServiceW(scm, PCWSTR(name_w.as_ptr()), rights)
                .map_err(|e| format!("OpenService TrustedInstaller: {}", e.message()))?
        };
        let original = unsafe { query_binpath(service) }.unwrap_or_else(|_| {
            format!("\"{}\"", crate::reg_util::system_root().join("servicing").join("TrustedInstaller.exe").display())
        });
        let exe = std::env::current_exe().map_err(|e| format!("current_exe: {e}"))?;
        let new_bin = format!(
            "\"{}\" --trusted-write \"{}\" \"{}\"",
            exe.display(),
            req.display(),
            res.display()
        );
        unsafe {
            stop_service_wait(service);
            change_binpath(service, &new_bin)?;
        }
        let start = unsafe { StartServiceW(service, None) };
        let mut started = start.is_ok();
        if let Err(e) = &start {
            // ERROR_SERVICE_ALREADY_RUNNING
            if e.code().0 == (0x80070420u32 as i32) {
                started = true;
            }
        }
        let mut response: Option<TrustedResponse> = None;
        if started {
            for _ in 0..600 {
                std::thread::sleep(std::time::Duration::from_millis(100));
                if let Ok(text) = std::fs::read_to_string(&res) {
                    if let Ok(r) = serde_json::from_str::<TrustedResponse>(&text) {
                        response = Some(r);
                        break;
                    }
                }
            }
        }
        unsafe {
            stop_service_wait(service);
            let restore = change_binpath(service, &original);
            let _ = CloseServiceHandle(service);
            let _ = CloseServiceHandle(scm);
            if let Err(e) = restore {
                crate::reg_util::log_line(&format!("TrustedInstaller binPath restore failed: {e}"));
            }
        }
        if !started {
            return Err(format!(
                "TrustedInstaller service could not start: {}",
                start.err().map(|e| e.message().to_string()).unwrap_or_default()
            ));
        }
        match response {
            Some(r) => {
                for e in &r.errors {
                    crate::reg_util::log_line(&format!("TrustedInstaller row kept/failed: {e}"));
                }
                Ok(())
            }
            None => Err("TrustedInstaller helper did not report back".into()),
        }
    })();
    let _ = std::fs::remove_file(&req);
    let _ = std::fs::remove_file(&res);
    result
}

fn value_to_u32(v: &Json) -> Option<u32> {
    match v {
        Json::Number(n) => n.as_u64().map(|x| x as u32).or_else(|| n.as_i64().map(|x| x as u32)),
        Json::String(s) => {
            let t = s.trim();
            if let Some(h) = t.strip_prefix("0x").or_else(|| t.strip_prefix("0X")) {
                u32::from_str_radix(h, 16).ok()
            } else {
                t.parse().ok()
            }
        }
        Json::Bool(b) => Some(if *b { 1 } else { 0 }),
        _ => None,
    }
}

fn value_to_bytes(v: &Json) -> Option<Vec<u8>> {
    let arr = if let Some(a) = v.get("bytes").and_then(|x| x.as_array()) {
        a
    } else if let Some(a) = v.as_array() {
        a
    } else if let Json::String(s) = v {
        let mut out = Vec::new();
        for part in s.split(',') {
            let p = part.trim().trim_start_matches("0x").trim_start_matches("0X");
            if p.is_empty() {
                continue;
            }
            out.push(u8::from_str_radix(p, 16).ok()?);
        }
        return Some(out);
    } else {
        return None;
    };
    arr.iter().map(|x| x.as_u64().map(|n| n as u8)).collect()
}

fn apply_trusted_op(op: &TrustedOp) -> Result<(), String> {
    let raw_path = op.path.trim();
    let (hkcu, path) = if let Some(rest) = raw_path.strip_prefix("HKLM:\\") {
        (false, rest.to_string())
    } else if let Some(rest) = raw_path.strip_prefix("HKCU:\\") {
        (true, rest.to_string())
    } else if let Some(rest) = raw_path.strip_prefix("HKLM:\\".to_ascii_lowercase().as_str()) {
        (false, rest.to_string())
    } else {
        return Err(format!("unsupported path {raw_path}"));
    };
    let name = if op.name == "(default)" { "" } else { op.name.as_str() };
    match &op.value {
        None | Some(Json::Null) => crate::reg_util::delete_value(hkcu, &path, name),
        Some(v) => match op.kind.as_str() {
            "DWord" => {
                let n = value_to_u32(v).ok_or_else(|| "bad DWord value".to_string())?;
                crate::reg_util::write_dword(hkcu, &path, name, n)
            }
            "Binary" => {
                let b = value_to_bytes(v).ok_or_else(|| "bad Binary value".to_string())?;
                crate::reg_util::write_binary(hkcu, &path, name, b)
            }
            "ExpandString" => {
                let s = match v {
                    Json::String(s) => s.clone(),
                    other => other.to_string(),
                };
                crate::reg_util::write_expand_string(hkcu, &path, name, &s)
            }
            _ => {
                let s = match v {
                    Json::String(s) => s.clone(),
                    other => other.to_string(),
                };
                crate::reg_util::write_string(hkcu, &path, name, &s)
            }
        },
    }
}

pub fn run_trusted_helper(request_path: &str, result_path: &str) {
    let mut errors: Vec<String> = Vec::new();
    match std::fs::read_to_string(request_path) {
        Ok(text) => match serde_json::from_str::<TrustedRequest>(&text) {
            Ok(req) => {
                for op in &req.ops {
                    if let Err(e) = apply_trusted_op(op) {
                        errors.push(format!("{}|{}: {e}", op.path, op.name));
                    }
                }
            }
            Err(e) => errors.push(format!("bad request: {e}")),
        },
        Err(e) => errors.push(format!("request not readable: {e}")),
    }
    let response = TrustedResponse { errors };
    let text = serde_json::to_string(&response).unwrap_or_else(|_| "{\"errors\":[\"serialize failed\"]}".into());
    let _ = std::fs::write(result_path, text);
}
