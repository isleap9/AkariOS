use winreg::enums::*;
use windows::Win32::System::Restore::{
    SRSetRestorePointW, STATEMGRSTATUS, BEGIN_SYSTEM_CHANGE, MODIFY_SETTINGS, RESTOREPOINTINFOW,
};

const RESTORE_KEY: &str = r"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";

fn try_create(description: &str) -> Result<(), u32> {
    let wide: Vec<u16> = description.encode_utf16().take(255).collect();
    let mut info = RESTOREPOINTINFOW::default();
    info.dwEventType = BEGIN_SYSTEM_CHANGE;
    info.dwRestorePtType = MODIFY_SETTINGS;
    info.llSequenceNumber = 0;
    unsafe {
        let dst = std::ptr::addr_of_mut!(info.szDescription) as *mut u16;
        for (i, ch) in wide.iter().enumerate() {
            *dst.add(i) = *ch;
        }
        *dst.add(wide.len()) = 0;
    }
    let mut status = STATEMGRSTATUS::default();
    let result = unsafe { SRSetRestorePointW(&info, &mut status) };
    let code = unsafe { std::ptr::read_unaligned(std::ptr::addr_of!(status.nStatus)).0 };
    if result.as_bool() && code == 0 {
        Ok(())
    } else {
        Err(code.max(1) as u32)
    }
}

fn service_start(name: &str) -> Option<u32> {
    winreg::RegKey::predef(HKEY_LOCAL_MACHINE)
        .open_subkey(format!("SYSTEM\\CurrentControlSet\\Services\\{name}"))
        .ok()
        .and_then(|k| k.get_value::<u32, _>("Start").ok())
}

pub fn create(description: &str) -> Result<(), String> {
    match try_create(description) {
        Ok(()) => return Ok(()),
        Err(code) => crate::reg_util::log_line(&format!(
            "Restore point: System Restore error {code}; enabling System Protection and retrying"
        )),
    }
    let old_freq = crate::reg_util::read_dword(false, RESTORE_KEY, "SystemRestorePointCreationFrequency");
    let old_disable = crate::reg_util::read_dword(false, RESTORE_KEY, "DisableSR");
    let _ = crate::reg_util::write_dword_trusted(false, RESTORE_KEY, "DisableSR", 0);
    let _ = crate::reg_util::write_dword_trusted(false, RESTORE_KEY, "SystemRestorePointCreationFrequency", 0);
    // System Restore needs its services; a debloat may have disabled them
    let mut changed: Vec<(String, u32)> = Vec::new();
    for svc in ["VSS", "swprv", "SDRSVC"] {
        if let Some(start) = service_start(svc) {
            if start == 4 {
                let _ = crate::registry::set_service_start(svc, 3);
                changed.push((svc.to_string(), start));
            }
            let _ = crate::service::start(svc);
        }
    }
    std::thread::sleep(std::time::Duration::from_millis(800));
    let result = try_create(description);
    if let Some(old) = old_freq {
        let _ = crate::reg_util::write_dword_trusted(false, RESTORE_KEY, "SystemRestorePointCreationFrequency", old);
    } else {
        let _ = crate::reg_util::delete_value_trusted(false, RESTORE_KEY, "SystemRestorePointCreationFrequency");
    }
    if let Some(old) = old_disable {
        let _ = crate::reg_util::write_dword_trusted(false, RESTORE_KEY, "DisableSR", old);
    }
    let _ = changed;
    match result {
        Ok(()) => {
            crate::reg_util::log_line("Restore point created (System Protection enabled)");
            Ok(())
        }
        Err(code) => Err(format!("System Restore error {code}")),
    }
}
