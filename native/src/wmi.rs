// Small SWbem WMI helper: the MMAgent settings (memory compression) live in the PS_MMAgent WMI class.

use windows::core::{BSTR, GUID};
use windows::Win32::Foundation::VARIANT_TRUE;
use windows::Win32::System::Com::{CoCreateInstance, CoInitializeEx, IDispatch, CLSCTX_INPROC_SERVER, COINIT_APARTMENTTHREADED};
use windows::Win32::System::Variant::{VARIANT, VT_BOOL, VT_I4};
use std::collections::HashMap;
use windows::Win32::System::Wmi::{ISWbemLocator, ISWbemObject, ISWbemServices};

const CLSID_SWBEM_LOCATOR: GUID = GUID::from_u128(0x76a64158_cb41_11d1_8b02_00600806d9b6);
const WBEM_FLAG_RETURN_IMMEDIATELY: i32 = 16;
const WBEM_FLAG_FORWARD_ONLY: i32 = 32;

fn connect(namespace: &str) -> Result<ISWbemServices, String> {
    unsafe {
        let _ = CoInitializeEx(None, COINIT_APARTMENTTHREADED);
        let locator: ISWbemLocator =
            CoCreateInstance(&CLSID_SWBEM_LOCATOR, None, CLSCTX_INPROC_SERVER).map_err(|e| e.message())?;
        locator
            .ConnectServer(
                &BSTR::new(),
                &BSTR::from(namespace),
                &BSTR::new(),
                &BSTR::new(),
                &BSTR::new(),
                &BSTR::new(),
                0,
                None::<&IDispatch>,
            )
            .map_err(|e| e.message())
    }
}

fn mmagent_class(services: &ISWbemServices) -> Result<ISWbemObject, String> {
    unsafe { services.Get(&BSTR::from("PS_MMAgent"), 0, None::<&IDispatch>).map_err(|e| e.message()) }
}

#[allow(dead_code)]
fn variant_bool(value: &VARIANT) -> bool {
    unsafe {
        let inner = &*value.Anonymous.Anonymous;
        if inner.vt == VT_BOOL {
            inner.Anonymous.boolVal.as_bool()
        } else {
            inner.Anonymous.lVal != 0
        }
    }
}

fn make_bool(value: bool) -> VARIANT {
    let mut v = VARIANT::default();
    unsafe {
        let inner = &mut *v.Anonymous.Anonymous;
        inner.vt = VT_BOOL;
        inner.Anonymous.boolVal = if value {
            VARIANT_TRUE
        } else {
            windows::Win32::Foundation::VARIANT_BOOL(0)
        };
    }
    v
}

fn parse_memory_compression(text: &str) -> Option<bool> {
    for line in text.lines() {
        let trimmed = line.trim();
        if let Some(rest) = trimmed.strip_prefix("MemoryCompression") {
            let rest = rest.trim();
            if let Some(value) = rest.split('=').nth(1) {
                let value = value.trim().trim_end_matches(';').trim();
                if value.eq_ignore_ascii_case("TRUE") {
                    return Some(true);
                }
                if value.eq_ignore_ascii_case("FALSE") {
                    return Some(false);
                }
            }
        }
    }
    None
}


fn make_i4(value: i32) -> VARIANT {
    let mut v = VARIANT::default();
    unsafe {
        let inner = &mut *v.Anonymous.Anonymous;
        inner.vt = VT_I4;
        inner.Anonymous.lVal = value;
    }
    v
}

fn mmagent_get_text(services: &ISWbemServices) -> Result<String, String> {
    unsafe {
        let class_obj = mmagent_class(services)?;
        let methods = class_obj.Methods_().map_err(|e| e.message())?;
        let _method = methods.Item(&BSTR::from("Get"), 0).map_err(|e| e.message())?;
        let out = class_obj
            .ExecMethod_(&BSTR::from("Get"), None::<&IDispatch>, 0, None::<&IDispatch>)
            .map_err(|e| e.message())?;
        Ok(out.GetObjectText_(0).map_err(|e| e.message())?.to_string())
    }
}


fn parse_mof_values(text: &str) -> HashMap<String, String> {
    let mut out = HashMap::new();
    for line in text.lines() {
        let trimmed = line.trim();
        if trimmed.starts_with('[') || trimmed.starts_with('}') || trimmed.starts_with("instance") || trimmed.starts_with("class") {
            continue;
        }
        if let Some((name, rest)) = trimmed.split_once('=') {
            let name = name.trim();
            if name.is_empty() || !name.chars().all(|c| c.is_ascii_alphanumeric() || c == '_') {
                continue;
            }
            let mut v = rest.trim().trim_end_matches(';').trim().to_string();
            if v.starts_with('"') && v.ends_with('"') && v.len() >= 2 {
                v = v[1..v.len() - 1].replace("\\\"", "\"");
            }
            out.insert(name.to_string(), v);
        }
    }
    out
}

pub fn query_first(namespace: &str, query: &str) -> Result<HashMap<String, String>, String> {
    let services = connect(namespace)?;
    unsafe {
        let set = services
            .ExecQuery(
                &BSTR::from(query),
                &BSTR::from("WQL"),
                WBEM_FLAG_RETURN_IMMEDIATELY | WBEM_FLAG_FORWARD_ONLY,
                None::<&IDispatch>,
            )
            .map_err(|e| e.message())?;
        let obj = set.ItemIndex(0).map_err(|e| e.message())?;
        let text = obj.GetObjectText_(0).map_err(|e| e.message())?.to_string();
        Ok(parse_mof_values(&text))
    }
}

pub fn mmagent_values() -> Result<HashMap<String, u32>, String> {
    let services = connect("root\\Microsoft\\Windows\\PS_MMAgent")?;
    let text = mmagent_get_text(&services)?;
    let mut out = HashMap::new();
    for line in text.lines() {
        let trimmed = line.trim();
        if let Some((name, value)) = trimmed.split_once('=') {
            let name = name.trim();
            if name.is_empty() || !name.chars().all(|c| c.is_ascii_alphanumeric() || c == '_') {
                continue;
            }
            let value = value.trim().trim_end_matches(';').trim();
            let number = if value.eq_ignore_ascii_case("TRUE") {
                Some(1)
            } else if value.eq_ignore_ascii_case("FALSE") {
                Some(0)
            } else {
                value.parse::<i64>().ok().map(|v| v as u32)
            };
            if let Some(n) = number {
                out.insert(name.to_string(), n);
            }
        }
    }
    Ok(out)
}

pub fn mmagent_call(method: &str, bool_props: &[&str], max_files: Option<u32>) -> Result<(), String> {
    let services = connect("root\\Microsoft\\Windows\\PS_MMAgent")?;
    unsafe {
        let class_obj = mmagent_class(&services)?;
        let methods = class_obj.Methods_().map_err(|e| e.message())?;
        let method_obj = methods.Item(&BSTR::from(method), 0).map_err(|e| e.message())?;
        let in_params = method_obj.InParameters().map_err(|e| e.message())?;
        let props = in_params.Properties_().map_err(|e| e.message())?;
        for p in bool_props {
            let prop = props.Item(&BSTR::from(*p), 0).map_err(|e| e.message())?;
            let v = make_bool(true);
            prop.SetValue(&v).map_err(|e| e.message())?;
        }
        if let Some(files) = max_files {
            let prop = props.Item(&BSTR::from("MaxOperationAPIFiles"), 0).map_err(|e| e.message())?;
            let v = make_i4(files as i32);
            prop.SetValue(&v).map_err(|e| e.message())?;
        }
        let _ = class_obj
            .ExecMethod_(&BSTR::from(method), &in_params, 0, None::<&IDispatch>)
            .map_err(|e| e.message())?;
        Ok(())
    }
}

pub fn memory_compression() -> Result<bool, String> {
    let services = connect("root\\Microsoft\\Windows\\PS_MMAgent")?;
    unsafe {
        let dbg = |stage: &str, e: windows::core::Error| format!("{stage}: {:#x} {}", e.code().0, e.message());
        let class_obj = mmagent_class(&services).map_err(|e| format!("class: {e}"))?;
        let methods = class_obj.Methods_().map_err(|e| dbg("methods", e))?;
        let _method = methods.Item(&BSTR::from("Get"), 0).map_err(|e| dbg("item", e))?;
        let out = class_obj
            .ExecMethod_(&BSTR::from("Get"), None::<&IDispatch>, 0, None::<&IDispatch>)
            .map_err(|e| dbg("exec", e))?;
        let text = out.GetObjectText_(0).map_err(|e| dbg("text", e))?.to_string();
        parse_memory_compression(&text).ok_or_else(|| format!("no MemoryCompression in: {text}"))
    }
}

pub fn set_memory_compression(enabled: bool) -> Result<(), String> {
    let services = connect("root\\Microsoft\\Windows\\PS_MMAgent")?;
    unsafe {
        let class_obj = mmagent_class(&services)?;
        let method_name = if enabled { "Enable" } else { "Disable" };
        let methods = class_obj.Methods_().map_err(|e| e.message())?;
        let method = methods
            .Item(&BSTR::from(method_name), 0)
            .map_err(|e| e.message())?;
        let in_params = method.InParameters().map_err(|e| e.message())?;
        let props = in_params.Properties_().map_err(|e| e.message())?;
        let prop = props
            .Item(&BSTR::from("MemoryCompression"), 0)
            .map_err(|e| e.message())?;
        let value = make_bool(true);
        prop.SetValue(&value).map_err(|e| e.message())?;
        let _ = class_obj
            .ExecMethod_(&BSTR::from(method_name), &in_params, 0, None::<&IDispatch>)
            .map_err(|e| e.message())?;
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reads_mmemory_compression() {
        let result = memory_compression();
        println!("memory compression: {:?}", result);
        assert!(result.is_ok());
    }
}
