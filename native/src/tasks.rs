// Native Task Scheduler helper (COM ITaskService), used for the update and defrag Twakes.

use windows::core::{BSTR, GUID};
use windows::Win32::Foundation::VARIANT_BOOL;
use windows::Win32::System::Com::{CoCreateInstance, CoInitializeEx, CLSCTX_INPROC_SERVER, COINIT_APARTMENTTHREADED};
use windows::Win32::System::TaskScheduler::{ITaskService, IRegisteredTaskCollection, ITaskFolder};
use windows::Win32::System::Variant::VARIANT;

const CLSID_TASK_SCHEDULER: GUID = GUID::from_u128(0x0f87369f_a4e5_4cfc_bd3e_73e6154572dd);

fn init_com() {
    unsafe {
        let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
    }
}

fn open_service() -> Result<ITaskService, String> {
    init_com();
    unsafe {
        let service: ITaskService =
            CoCreateInstance(&CLSID_TASK_SCHEDULER, None, CLSCTX_INPROC_SERVER).map_err(|e| e.message())?;
        let empty = VARIANT::default();
        service
            .Connect(&empty, &empty, &empty, &empty)
            .map_err(|e| e.message())?;
        Ok(service)
    }
}

fn tasks_in_folder(service: &ITaskService, folder: &str) -> Vec<(String, bool)> {
    let mut out = Vec::new();
    unsafe {
        let Ok(f) = service.GetFolder(&BSTR::from(folder)) else {
            return out;
        };
        let Ok(collection) = f.GetTasks(1) else {
            return out;
        };
        let count = collection.Count().unwrap_or(0);
        for i in 0..count {
            let mut index = VARIANT::default();
            {
                let inner = &mut *index.Anonymous.Anonymous;
                inner.vt = windows::Win32::System::Variant::VT_I4;
                inner.Anonymous.lVal = i;
            }
            if let Ok(task) = collection.get_Item(&index) {
                let name = task.Name().map(|b| b.to_string()).unwrap_or_default();
                let enabled = match task.Enabled() {
                    Ok(v) => v.as_bool(),
                    Err(_) => false,
                };
                out.push((name, enabled));
            }
        }
    }
    out
}

pub fn set_folder_tasks_enabled(folders: &[&str], enabled: bool) -> Result<(), String> {
    let service = open_service()?;
    unsafe {
        for folder in folders {
            let f = match service.GetFolder(&BSTR::from(*folder)) {
                Ok(f) => f,
                Err(_) => continue,
            };
            let Ok(collection): Result<IRegisteredTaskCollection, _> = f.GetTasks(1) else {
                continue;
            };
            let count = collection.Count().unwrap_or(0);
            for i in 0..count {
                let mut index = VARIANT::default();
                {
                    let inner = &mut *index.Anonymous.Anonymous;
                    inner.vt = windows::Win32::System::Variant::VT_I4;
                    inner.Anonymous.lVal = i;
                }
                if let Ok(task) = collection.get_Item(&index) {
                    let current = task.Enabled().map(|v| v.as_bool()).unwrap_or(false);
                    if current != enabled {
                        let _ = task.SetEnabled(if enabled { VARIANT_BOOL(-1) } else { VARIANT_BOOL(0) });
                    }
                }
            }
        }
    }
    Ok(())
}

pub fn set_named_tasks_enabled(name_part: &str, enabled: bool) -> Result<(), String> {
    let service = open_service()?;
    let mut folders = vec!["\\".to_string()];
    // Search the usual task folders; the caller only needs the few named system tasks.
    for f in [
        "\\Microsoft\\Windows\\Defrag",
        "\\Microsoft\\Windows\\UpdateOrchestrator",
        "\\Microsoft\\Windows\\InstallService",
        "\\Microsoft\\Windows\\UpdateAssistant",
        "\\Microsoft\\Windows\\WaaSMedic",
        "\\Microsoft\\Windows\\WindowsUpdate",
        "\\Microsoft\\Windows\\ExploitGuard",
        "\\Microsoft\\Windows\\Windows Defender",
    ] {
        folders.push(f.to_string());
    }
    unsafe {
        for folder in &folders {
            let Ok(f) = service.GetFolder(&BSTR::from(folder.as_str())) else {
                continue;
            };
            let Ok(collection) = f.GetTasks(1) else {
                continue;
            };
            let count = collection.Count().unwrap_or(0);
            for i in 0..count {
                let mut index = VARIANT::default();
                {
                    let inner = &mut *index.Anonymous.Anonymous;
                    inner.vt = windows::Win32::System::Variant::VT_I4;
                    inner.Anonymous.lVal = i;
                }
                if let Ok(task) = collection.get_Item(&index) {
                    let name = task.Name().map(|b| b.to_string()).unwrap_or_default();
                    if name.to_ascii_lowercase().contains(&name_part.to_ascii_lowercase()) {
                        let current = task.Enabled().map(|v| v.as_bool()).unwrap_or(false);
                        if current != enabled {
                            let _ = task.SetEnabled(if enabled { VARIANT_BOOL(-1) } else { VARIANT_BOOL(0) });
                        }
                    }
                }
            }
        }
    }
    Ok(())
}


fn make_index(i: i32) -> VARIANT {
    let mut index = VARIANT::default();
    unsafe {
        let inner = &mut *index.Anonymous.Anonymous;
        inner.vt = windows::Win32::System::Variant::VT_I4;
        inner.Anonymous.lVal = i;
    }
    index
}

pub fn set_task_enabled(folder: &str, name: &str, enabled: bool) -> Result<(), String> {
    let service = open_service()?;
    unsafe {
        let f = service.GetFolder(&BSTR::from(folder)).map_err(|e| e.message())?;
        let task = f.GetTask(&BSTR::from(name)).map_err(|e| e.message())?;
        let current = task.Enabled().map(|v| v.as_bool()).unwrap_or(false);
        if current != enabled {
            task.SetEnabled(if enabled { VARIANT_BOOL(-1) } else { VARIANT_BOOL(0) })
                .map_err(|e| e.message())?;
        }
    }
    Ok(())
}

fn remove_tasks_in_folder(folder: &ITaskFolder, keep: &[&str]) -> u32 {
    let mut removed = 0;
    unsafe {
        if let Ok(collection) = folder.GetTasks(1) {
            let count = collection.Count().unwrap_or(0);
            for i in 0..count {
                if let Ok(task) = collection.get_Item(&make_index(i)) {
                    let name = task.Name().map(|b| b.to_string()).unwrap_or_default();
                    if !keep.iter().any(|k| *k == name) && folder.DeleteTask(&BSTR::from(name.as_str()), 0).is_ok() {
                        removed += 1;
                    }
                }
            }
        }
        if let Ok(folders) = folder.GetFolders(0) {
            let count = folders.Count().unwrap_or(0);
            for i in 0..count {
                if let Ok(child) = folders.get_Item(&make_index(i)) {
                    removed += remove_tasks_in_folder(&child, keep);
                }
            }
        }
    }
    removed
}

pub fn remove_all_tasks(keep: &[&str]) -> Result<u32, String> {
    let service = open_service()?;
    unsafe {
        let root = service.GetFolder(&BSTR::from("\\")).map_err(|e| e.message())?;
        Ok(remove_tasks_in_folder(&root, keep))
    }
}

fn remove_matching(folder: &ITaskFolder, needle: &str, out: &mut u32) {
    unsafe {
        if let Ok(collection) = folder.GetTasks(1) {
            let count = collection.Count().unwrap_or(0);
            for i in 0..count {
                if let Ok(task) = collection.get_Item(&make_index(i)) {
                    let name = task.Name().map(|b| b.to_string()).unwrap_or_default();
                    let lname = name.to_ascii_lowercase();
                    let lneedle = needle.trim_matches('*').to_ascii_lowercase();
                    let matches = lneedle.is_empty() || lname.contains(&lneedle) || lname == lneedle;
                    if matches && folder.DeleteTask(&BSTR::from(name.as_str()), 0).is_ok() {
                        *out += 1;
                    }
                }
            }
        }
        if let Ok(folders) = folder.GetFolders(0) {
            let count = folders.Count().unwrap_or(0);
            for i in 0..count {
                if let Ok(child) = folders.get_Item(&make_index(i)) {
                    remove_matching(&child, needle, out);
                }
            }
        }
    }
}

pub fn delete_matching(needle: &str) -> Result<u32, String> {
    let service = open_service()?;
    let mut removed = 0;
    unsafe {
        let root = service.GetFolder(&BSTR::from("\\")).map_err(|e| e.message())?;
        remove_matching(&root, needle, &mut removed);
    }
    Ok(removed)
}

pub fn delete_task(name: &str) -> Result<u32, String> {
    let service = open_service()?;
    let mut removed = 0;
    unsafe {
        let root = service.GetFolder(&BSTR::from("\\")).map_err(|e| e.message())?;
        remove_matching(&root, name, &mut removed);
    }
    Ok(removed)
}
