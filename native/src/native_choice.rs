// Native implementations of Toggles and Choices that the PowerShell tweak blocks handled with a Value/Apply script:
// region formats, Storage Sense, taskbar/input/IPv6, DNS, and the region clock Toggle.

use std::os::windows::process::CommandExt;
use std::process::Command;
use winreg::enums::*;
use winreg::RegKey;

use windows::core::{PCWSTR, PSTR, PWSTR};
use windows::Win32::Globalization::{
    GetLocaleInfoEx, GetUserDefaultLocaleName, LOCALE_IFIRSTDAYOFWEEK, LOCALE_ITIME, LOCALE_SDECIMAL,
    LOCALE_SLIST, LOCALE_SSHORTDATE, LOCALE_SSHORTTIME, LOCALE_STIMEFORMAT,
};
use windows::Win32::NetworkManagement::IpHelper::{
    GetAdaptersAddresses, GAA_FLAG_SKIP_ANYCAST, GAA_FLAG_SKIP_MULTICAST, IF_TYPE_ETHERNET_CSMACD,
    IF_TYPE_IEEE80211, IP_ADAPTER_ADDRESSES_LH,
};

const CREATE_NO_WINDOW: u32 = 0x08000000;
const INTERNATIONAL: &str = "Control Panel\\International";
const STORAGE_POLICY: &str = "Software\\Microsoft\\Windows\\CurrentVersion\\StorageSense\\Parameters\\StoragePolicy";
const ADVANCED: &str = "Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced";
const MOUSE: &str = "Control Panel\\Mouse";
const TCPIP6: &str = "SYSTEM\\CurrentControlSet\\Services\\Tcpip6\\Parameters";

const REGION_CHOICES: &[&str] = &[
    "region-decimal",
    "region-first-day",
    "region-list-separator",
    "region-short-date",
];

const STORAGE_CHOICES: &[&str] = &[
    "gaming-storage-sense-downloads",
    "gaming-storage-sense-recycle-bin",
    "gaming-storage-sense-temporary-files",
    "gaming-storage-sense-frequency",
];

const OTHER_CHOICES: &[&str] = &[
    "taskbar-never-small-icons",
    "input-background-polling-uncapped",
    "network-ipv6-preference",
    "network-dns",
];

fn root(hkcu: bool) -> RegKey {
    if hkcu {
        RegKey::predef(HKEY_CURRENT_USER)
    } else {
        RegKey::predef(HKEY_LOCAL_MACHINE)
    }
}

fn read_dword(hkcu: bool, path: &str, name: &str) -> Option<u32> {
    root(hkcu).open_subkey(path).ok()?.get_value::<u32, _>(name).ok()
}

fn write_dword(hkcu: bool, path: &str, name: &str, value: u32) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_value(name, &value).map_err(|e| format!("{path}: {e}"))
}

fn delete_value(hkcu: bool, path: &str, name: &str) -> Result<(), String> {
    if let Ok(key) = root(hkcu).open_subkey_with_flags(path, KEY_SET_VALUE) {
        match key.delete_value(name) {
            Ok(_) => {}
            Err(err) if err.kind() == std::io::ErrorKind::NotFound => {}
            Err(err) => return Err(format!("{path}\\{name}: {err}")),
        }
    }
    Ok(())
}

fn read_string(hkcu: bool, path: &str, name: &str) -> Option<String> {
    root(hkcu).open_subkey(path).ok()?.get_value::<String, _>(name).ok()
}

fn write_string(hkcu: bool, path: &str, name: &str, value: &str) -> Result<(), String> {
    let (key, _) = root(hkcu).create_subkey(path).map_err(|e| format!("{path}: {e}"))?;
    key.set_value(name, &value.to_string()).map_err(|e| format!("{path}: {e}"))
}

fn delete_tree(hkcu: bool, path: &str) {
    let hive = root(hkcu);
    if hive.open_subkey(path).is_ok() {
        let _ = hive.delete_subkey_all(path);
    }
}

// ---- Region formats ----

fn locale_name() -> String {
    if let Some(v) = read_string(true, INTERNATIONAL, "LocaleName") {
        if !v.trim().is_empty() {
            return v;
        }
    }
    let mut buf = [0u16; 85];
    let n = unsafe { GetUserDefaultLocaleName(&mut buf) };
    if n > 0 {
        let len = (n as usize).saturating_sub(1).min(buf.len());
        String::from_utf16_lossy(&buf[..len])
    } else {
        "en-US".into()
    }
}

fn locale_info(lctype: u32) -> String {
    let name = locale_name();
    let wide: Vec<u16> = name.encode_utf16().chain(std::iter::once(0)).collect();
    let mut buf = [0u16; 256];
    let n = unsafe { GetLocaleInfoEx(PCWSTR(wide.as_ptr()), lctype, Some(&mut buf)) };
    if n <= 0 {
        return String::new();
    }
    let len = (n as usize).saturating_sub(1).min(buf.len());
    String::from_utf16_lossy(&buf[..len])
}

fn region_default(name: &str) -> String {
    match name {
        "sDecimal" => locale_info(LOCALE_SDECIMAL),
        "sList" => locale_info(LOCALE_SLIST),
        "sShortDate" => locale_info(LOCALE_SSHORTDATE),
        "sShortTime" => locale_info(LOCALE_SSHORTTIME),
        "sTimeFormat" => locale_info(LOCALE_STIMEFORMAT),
        "iFirstDayOfWeek" => locale_info(LOCALE_IFIRSTDAYOFWEEK),
        "iTime" => locale_info(LOCALE_ITIME),
        _ => String::new(),
    }
}

fn region_now(name: &str) -> String {
    read_string(true, INTERNATIONAL, name).unwrap_or_default()
}

fn set_region_value(name: &str, value: &str) -> Result<(), String> {
    let resolved = if value == "Default" { region_default(name) } else { value.to_string() };
    if resolved.is_empty() {
        delete_value(true, INTERNATIONAL, name)
    } else {
        write_string(true, INTERNATIONAL, name, &resolved)
    }
}

fn region_choice_value(id: &str) -> Option<String> {
    let (name, allowed, special): (&str, &[&str], Option<(&str, &str)>) = match id {
        "region-decimal" => ("sDecimal", &[".", ","], None),
        "region-list-separator" => ("sList", &[",", ";"], None),
        "region-short-date" => ("sShortDate", &["yyyy-MM-dd", "dd/MM/yyyy", "M/d/yyyy"], None),
        "region-first-day" => ("iFirstDayOfWeek", &[], Some(("0", "Monday"))),
        _ => return None,
    };
    let now = region_now(name);
    let default = region_default(name);
    if !default.is_empty() && now == default {
        return Some("Default".into());
    }
    if now.is_empty() && default.is_empty() {
        return Some("Default".into());
    }
    if let Some((raw, label)) = special {
        if now == raw {
            return Some(label.into());
        }
        return None;
    }
    if allowed.contains(&now.as_str()) {
        Some(now)
    } else {
        None
    }
}

fn region_apply(id: &str, raw: &str) -> Result<(), String> {
    if id == "region-first-day" {
        let value = match raw {
            "Monday" => "0",
            "Sunday" => "6",
            "Default" => "Default",
            other => return Err(format!("unknown value '{other}'")),
        };
        return set_region_value("iFirstDayOfWeek", value);
    }
    let name = match id {
        "region-decimal" => "sDecimal",
        "region-list-separator" => "sList",
        "region-short-date" => "sShortDate",
        _ => return Err(format!("unknown region choice '{id}'")),
    };
    set_region_value(name, raw)
}

fn region_clock_state() -> Option<crate::registry::State> {
    use crate::registry::State;
    let short = region_now("sShortTime");
    if short == "HH:mm" {
        return Some(State::Optimized);
    }
    let default_ok = region_now("sShortTime") == region_default("sShortTime")
        && region_now("sTimeFormat") == region_default("sTimeFormat")
        && region_now("iTime") == region_default("iTime");
    Some(if default_ok { State::Default } else { State::Custom })
}

fn region_clock_apply(apply: bool) -> Result<(), String> {
    if apply {
        set_region_value("sShortTime", "HH:mm")?;
        set_region_value("sTimeFormat", "HH:mm:ss")?;
        set_region_value("iTime", "1")?;
    } else {
        set_region_value("sShortTime", "Default")?;
        set_region_value("sTimeFormat", "Default")?;
        set_region_value("iTime", "Default")?;
    }
    Ok(())
}

// ---- Storage Sense ----

fn storage_days_value(d: u32) -> String {
    if d == 1 {
        "1 day".into()
    } else {
        format!("{d} days")
    }
}

fn parse_storage_days(raw: &str) -> Option<u32> {
    let digits: String = raw.chars().take_while(|c| c.is_ascii_digit()).collect();
    digits.parse().ok()
}

fn storage_choice_value(id: &str) -> Option<String> {
    match id {
        "gaming-storage-sense-downloads" => {
            let e = read_dword(true, STORAGE_POLICY, "32");
            let d = read_dword(true, STORAGE_POLICY, "512");
            match e {
                None | Some(0) => {
                    if d.unwrap_or(0) == 0 {
                        Some("Never".into())
                    } else {
                        None
                    }
                }
                Some(1) => match d {
                    None | Some(0) => Some("Never".into()),
                    Some(days) => Some(storage_days_value(days)),
                },
                _ => None,
            }
        }
        "gaming-storage-sense-recycle-bin" => {
            let e = read_dword(true, STORAGE_POLICY, "08");
            let d = read_dword(true, STORAGE_POLICY, "256");
            match e {
                Some(0) => {
                    if d.unwrap_or(0) == 0 {
                        Some("Never".into())
                    } else {
                        None
                    }
                }
                None | Some(1) => match d {
                    None => Some("30 days".into()),
                    Some(days) => Some(storage_days_value(days)),
                },
                _ => None,
            }
        }
        "gaming-storage-sense-temporary-files" => match read_dword(true, STORAGE_POLICY, "04") {
            None | Some(1) => Some("On".into()),
            Some(0) => Some("Off".into()),
            _ => None,
        },
        "gaming-storage-sense-frequency" => match read_dword(true, STORAGE_POLICY, "2048") {
            None | Some(0) => Some("WhenLow".into()),
            Some(1) => Some("Daily".into()),
            Some(7) => Some("Weekly".into()),
            Some(30) => Some("Monthly".into()),
            _ => None,
        },
        _ => None,
    }
}

fn storage_apply(id: &str, raw: &str) -> Result<(), String> {
    match id {
        "gaming-storage-sense-downloads" => {
            if raw == "Never" {
                write_dword(true, STORAGE_POLICY, "32", 0)?;
                write_dword(true, STORAGE_POLICY, "512", 0)?;
            } else {
                let days = parse_storage_days(raw).ok_or_else(|| format!("unknown value '{raw}'"))?;
                write_dword(true, STORAGE_POLICY, "32", 1)?;
                write_dword(true, STORAGE_POLICY, "512", days)?;
            }
            Ok(())
        }
        "gaming-storage-sense-recycle-bin" => {
            if raw == "Never" {
                write_dword(true, STORAGE_POLICY, "08", 0)?;
                write_dword(true, STORAGE_POLICY, "256", 0)?;
            } else {
                let days = parse_storage_days(raw).ok_or_else(|| format!("unknown value '{raw}'"))?;
                write_dword(true, STORAGE_POLICY, "08", 1)?;
                write_dword(true, STORAGE_POLICY, "256", days)?;
            }
            Ok(())
        }
        "gaming-storage-sense-temporary-files" => {
            let value = match raw {
                "Off" => 0,
                "On" => 1,
                other => return Err(format!("unknown value '{other}'")),
            };
            write_dword(true, STORAGE_POLICY, "04", value)
        }
        "gaming-storage-sense-frequency" => {
            let value = match raw {
                "Daily" => 1,
                "Weekly" => 7,
                "Monthly" => 30,
                "WhenLow" => 0,
                other => return Err(format!("unknown value '{other}'")),
            };
            write_dword(true, STORAGE_POLICY, "2048", value)
        }
        _ => Err(format!("unknown storage choice '{id}'")),
    }
}

fn storage_revert(id: &str) -> Result<(), String> {
    let names: &[&str] = match id {
        "gaming-storage-sense-downloads" => &["32", "512"],
        "gaming-storage-sense-recycle-bin" => &["08", "256"],
        "gaming-storage-sense-temporary-files" => &["04"],
        "gaming-storage-sense-frequency" => &["2048"],
        _ => return Err(format!("unknown storage choice '{id}'")),
    };
    for name in names {
        delete_value(true, STORAGE_POLICY, name)?;
    }
    Ok(())
}

// ---- Taskbar, input, IPv6 ----

fn taskbar_choice_value() -> Option<String> {
    match read_dword(true, ADVANCED, "IconSizePreference") {
        None => Some("Default".into()),
        Some(1) => Some("Never".into()),
        Some(0) => Some("Always".into()),
        Some(_) => None,
    }
}

fn taskbar_apply(raw: &str) -> Result<(), String> {
    match raw {
        "Never" => write_dword(true, ADVANCED, "IconSizePreference", 1),
        "Always" => write_dword(true, ADVANCED, "IconSizePreference", 0),
        "Default" => delete_value(true, ADVANCED, "IconSizePreference"),
        other => Err(format!("unknown value '{other}'")),
    }
}

fn input_choice_value() -> Option<String> {
    let on = read_dword(true, MOUSE, "RawMouseThrottleEnabled");
    let ms = read_dword(true, MOUSE, "RawMouseThrottleDuration");
    match (on, ms) {
        (None, None) => Some("Default".into()),
        (Some(0), None) => Some("Uncapped".into()),
        (Some(1), Some(20)) => Some("50Hz".into()),
        _ => None,
    }
}

fn input_apply(raw: &str) -> Result<(), String> {
    match raw {
        "Uncapped" => {
            write_dword(true, MOUSE, "RawMouseThrottleEnabled", 0)?;
            delete_value(true, MOUSE, "RawMouseThrottleDuration")
        }
        "50Hz" => {
            write_dword(true, MOUSE, "RawMouseThrottleEnabled", 1)?;
            write_dword(true, MOUSE, "RawMouseThrottleDuration", 20)
        }
        "Default" => {
            delete_value(true, MOUSE, "RawMouseThrottleEnabled")?;
            delete_value(true, MOUSE, "RawMouseThrottleDuration")
        }
        other => Err(format!("unknown value '{other}'")),
    }
}

fn input_revert() -> Result<(), String> {
    delete_value(true, MOUSE, "RawMouseThrottleEnabled")?;
    delete_value(true, MOUSE, "RawMouseThrottleDuration")
}

fn ipv6_choice_value() -> Option<String> {
    match read_dword(false, TCPIP6, "DisabledComponents") {
        None => Some("Default".into()),
        Some(0x20) => Some("PreferIPv4".into()),
        Some(0x01) => Some("TunnelsOff".into()),
        Some(0x21) => Some("Both".into()),
        Some(_) => None,
    }
}

fn teredo(state: &str) {
    let _ = Command::new("netsh")
        .args(["interface", "teredo", "set", "state", state])
        .creation_flags(CREATE_NO_WINDOW)
        .status();
}

fn ipv6_apply(raw: &str) -> Result<(), String> {
    match raw {
        "PreferIPv4" => {
            write_dword(false, TCPIP6, "DisabledComponents", 0x20)?;
            teredo("default");
        }
        "TunnelsOff" => {
            write_dword(false, TCPIP6, "DisabledComponents", 0x01)?;
            teredo("disabled");
        }
        "Both" => {
            write_dword(false, TCPIP6, "DisabledComponents", 0x21)?;
            teredo("disabled");
        }
        "Default" => {
            delete_value(false, TCPIP6, "DisabledComponents")?;
            teredo("default");
        }
        other => return Err(format!("unknown value '{other}'")),
    }
    Ok(())
}

// ---- DNS ----

struct DnsProvider {
    key: &'static str,
    v4: [&'static str; 2],
    v6: [&'static str; 2],
    doh: &'static str,
}

const DNS_PROVIDERS: &[DnsProvider] = &[
    DnsProvider { key: "Cloudflare", v4: ["1.1.1.1", "1.0.0.1"], v6: ["2606:4700:4700::1111", "2606:4700:4700::1001"], doh: "https://cloudflare-dns.com/dns-query" },
    DnsProvider { key: "CloudflareMalware", v4: ["1.1.1.2", "1.0.0.2"], v6: ["2606:4700:4700::1112", "2606:4700:4700::1002"], doh: "https://security.cloudflare-dns.com/dns-query" },
    DnsProvider { key: "CloudflareFamily", v4: ["1.1.1.3", "1.0.0.3"], v6: ["2606:4700:4700::1113", "2606:4700:4700::1003"], doh: "https://family.cloudflare-dns.com/dns-query" },
    DnsProvider { key: "Google", v4: ["8.8.8.8", "8.8.4.4"], v6: ["2001:4860:4860::8888", "2001:4860:4860::8844"], doh: "https://dns.google/dns-query" },
    DnsProvider { key: "Quad9", v4: ["9.9.9.9", "149.112.112.112"], v6: ["2620:fe::fe", "2620:fe::9"], doh: "https://dns.quad9.net/dns-query" },
    DnsProvider { key: "OpenDns", v4: ["208.67.222.222", "208.67.220.220"], v6: ["2620:119:35::35", "2620:119:53::53"], doh: "https://doh.opendns.com/dns-query" },
    DnsProvider { key: "AdGuard", v4: ["94.140.14.14", "94.140.15.15"], v6: ["2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff"], doh: "https://dns.adguard-dns.com/dns-query" },
    DnsProvider { key: "AdGuardFamily", v4: ["94.140.14.15", "94.140.15.16"], v6: ["2a10:50c0::bad1:ff", "2a10:50c0::bad2:ff"], doh: "https://family.adguard-dns.com/dns-query" },
];

fn find_provider(key: &str) -> Option<&'static DnsProvider> {
    DNS_PROVIDERS.iter().find(|p| p.key == key)
}

struct AdapterInfo {
    friendly_name: String,
    guid: String,
}

fn pwstr_to_string(ptr: PWSTR) -> String {
    if ptr.0.is_null() {
        return String::new();
    }
    let mut len = 0usize;
    unsafe {
        while *ptr.0.add(len) != 0 {
            len += 1;
        }
        String::from_utf16_lossy(std::slice::from_raw_parts(ptr.0, len))
    }
}

fn pstr_to_string(ptr: PSTR) -> String {
    if ptr.0.is_null() {
        return String::new();
    }
    let mut len = 0usize;
    unsafe {
        while *ptr.0.add(len) as u8 != 0 {
            len += 1;
        }
        String::from_utf8_lossy(std::slice::from_raw_parts(ptr.0 as *const u8, len)).into_owned()
    }
}

fn adapters() -> Vec<AdapterInfo> {
    let mut out = Vec::new();
    unsafe {
        let flags = GAA_FLAG_SKIP_ANYCAST | GAA_FLAG_SKIP_MULTICAST;
        let mut size: u32 = 0;
        let first = GetAdaptersAddresses(0, flags, None, None, &mut size);
        if first != 111 || size == 0 {
            return out;
        }
        let words = (size as usize + 7) / 8;
        let mut buf: Vec<u64> = vec![0; words];
        let ptr = buf.as_mut_ptr() as *mut IP_ADAPTER_ADDRESSES_LH;
        let result = GetAdaptersAddresses(0, flags, None, Some(ptr), &mut size);
        if result != 0 {
            return out;
        }
        let mut cur = ptr;
        while !cur.is_null() {
            let adapter = &*cur;
            if adapter.PhysicalAddressLength > 0
                && (adapter.IfType == IF_TYPE_ETHERNET_CSMACD || adapter.IfType == IF_TYPE_IEEE80211)
            {
                let friendly_name = pwstr_to_string(adapter.FriendlyName);
                let raw_guid = pstr_to_string(adapter.AdapterName);
                let guid = raw_guid.trim_matches(['{', '}']).to_ascii_lowercase();
                if !friendly_name.is_empty() && !guid.is_empty() {
                    out.push(AdapterInfo { friendly_name, guid });
                }
            }
            cur = adapter.Next;
        }
    }
    out
}

fn interface_key_for(guid: &str) -> Option<String> {
    let interfaces = root(false)
        .open_subkey("SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces")
        .ok()?;
    for name in interfaces.enum_keys().flatten() {
        if name.trim_matches(['{', '}']).to_ascii_lowercase() == guid {
            return Some(format!("SYSTEM\\CurrentControlSet\\Services\\Tcpip\\Parameters\\Interfaces\\{name}"));
        }
    }
    None
}

fn dns_static(guid: &str) -> String {
    let Some(key) = interface_key_for(guid) else {
        return String::new();
    };
    let Some(value) = read_string(false, &key, "NameServer") else {
        return String::new();
    };
    value
        .split([',', ' '])
        .map(str::trim)
        .filter(|s| !s.is_empty())
        .collect::<Vec<_>>()
        .join(",")
}

fn dns_choice_value() -> Option<String> {
    let list = adapters();
    if list.is_empty() {
        return None;
    }
    let mut picks: Vec<String> = Vec::new();
    for adapter in &list {
        let servers = dns_static(&adapter.guid);
        if servers.is_empty() {
            picks.push("Default".into());
            continue;
        }
        let hit = DNS_PROVIDERS
            .iter()
            .find(|p| format!("{},{}", p.v4[0], p.v4[1]) == servers)
            .map(|p| p.key.to_string())
            .unwrap_or_else(|| "?".into());
        picks.push(hit);
    }
    picks.sort();
    picks.dedup();
    if picks.len() == 1 && picks[0] != "?" {
        Some(picks.remove(0))
    } else {
        None
    }
}

fn netsh(args: &[String]) -> Result<(), String> {
    let status = Command::new("netsh")
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .status()
        .map_err(|e| format!("netsh: {e}"))?;
    if status.success() {
        Ok(())
    } else {
        Err(format!("netsh {} failed", args.join(" ")))
    }
}

fn netsh_quiet(args: &[String]) {
    let _ = Command::new("netsh")
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .status();
}

fn clear_adapter_doh(guid: &str) {
    delete_tree(
        false,
        &format!("SYSTEM\\CurrentControlSet\\Services\\Dnscache\\InterfaceSpecificParameters\\{{{guid}}}\\DohInterfaceSettings"),
    );
    delete_tree(
        false,
        &format!("SYSTEM\\CurrentControlSet\\Services\\Dnscache\\InterfaceSpecificParameters\\{guid}\\DohInterfaceSettings"),
    );
}

fn dns_apply(raw: &str) -> Result<(), String> {
    let list = adapters();
    if list.is_empty() {
        return Err("no physical network adapter".into());
    }
    if raw == "Default" {
        for adapter in &list {
            let name = format!("name={}", adapter.friendly_name);
            netsh(&["interface".into(), "ipv4".into(), "set".into(), "dnsservers".into(), name.clone(), "source=dhcp".into()])?;
            netsh(&["interface".into(), "ipv6".into(), "set".into(), "dnsservers".into(), name, "source=dhcp".into()])?;
            clear_adapter_doh(&adapter.guid);
        }
        for provider in DNS_PROVIDERS {
            for ip in [provider.v4[0], provider.v4[1], provider.v6[0], provider.v6[1]] {
                netsh_quiet(&[
                    "dns".into(),
                    "delete".into(),
                    "encryption".into(),
                    format!("server={ip}"),
                ]);
            }
        }
    } else {
        let provider = find_provider(raw).ok_or_else(|| format!("unknown value '{raw}'"))?;
        for adapter in &list {
            let name = format!("name={}", adapter.friendly_name);
            for (family, servers) in [("ipv4", provider.v4), ("ipv6", provider.v6)] {
                netsh(&[
                    "interface".into(),
                    family.into(),
                    "set".into(),
                    "dnsservers".into(),
                    name.clone(),
                    "source=static".into(),
                    format!("address={}", servers[0]),
                    "register=primary".into(),
                    "validate=no".into(),
                ])?;
                let _ = netsh(&[
                    "interface".into(),
                    family.into(),
                    "add".into(),
                    "dnsservers".into(),
                    name.clone(),
                    format!("address={}", servers[1]),
                    "index=2".into(),
                    "validate=no".into(),
                ]);
            }
        }
        for ip in [provider.v4[0], provider.v4[1], provider.v6[0], provider.v6[1]] {
            netsh_quiet(&[
                "dns".into(),
                "delete".into(),
                "encryption".into(),
                format!("server={ip}"),
            ]);
            netsh_quiet(&[
                "dns".into(),
                "add".into(),
                "encryption".into(),
                format!("server={ip}"),
                format!("dohtemplate={}", provider.doh),
                "autoupgrade=yes".into(),
                "udpfallback=yes".into(),
            ]);
        }
        for adapter in &list {
            clear_adapter_doh(&adapter.guid);
            let base = format!(
                "SYSTEM\\CurrentControlSet\\Services\\Dnscache\\InterfaceSpecificParameters\\{{{}\\}}\\DohInterfaceSettings",
                adapter.guid
            );
            let set_qword = |path: &str, value: u64| -> Result<(), String> {
                let (key, _) = root(false).create_subkey(path).map_err(|e| e.to_string())?;
                key.set_value("DohFlags", &value).map_err(|e| e.to_string())
            };
            for ip in provider.v4 {
                let _ = set_qword(&format!("{base}\\Doh\\{ip}"), 1);
            }
            for ip in provider.v6 {
                let _ = set_qword(&format!("{base}\\Doh6\\{ip}"), 1);
            }
        }
    }
    let _ = Command::new("ipconfig")
        .arg("/flushdns")
        .creation_flags(CREATE_NO_WINDOW)
        .status();
    Ok(())
}

// ---- Dispatcher ----

pub fn is_choice(id: &str) -> bool {
    REGION_CHOICES.contains(&id)
        || STORAGE_CHOICES.contains(&id)
        || OTHER_CHOICES.contains(&id)
        || crate::native_more::is_choice(id)
}

pub fn is_toggle(id: &str) -> bool {
    id == "region-clock-24h" || crate::native_more::is_toggle(id) || crate::native_customize::is_toggle(id) || crate::native_graphics::is_toggle(id) || crate::native_advanced::is_toggle(id)
}

pub fn choice_value(id: &str) -> Option<String> {
    if REGION_CHOICES.contains(&id) {
        return region_choice_value(id);
    }
    if STORAGE_CHOICES.contains(&id) {
        return storage_choice_value(id);
    }
    match id {
        "taskbar-never-small-icons" => taskbar_choice_value(),
        "input-background-polling-uncapped" => input_choice_value(),
        "network-ipv6-preference" => ipv6_choice_value(),
        "network-dns" => dns_choice_value(),
        _ => crate::native_more::choice_value(id),
    }
}

pub fn default_value(id: &str) -> &'static str {
    match id {
        "gaming-storage-sense-recycle-bin" => "30 days",
        "gaming-storage-sense-temporary-files" => "On",
        "gaming-storage-sense-frequency" => "WhenLow",
        "gaming-storage-sense-downloads" => "Never",
        _ => "Default",
    }
}

pub fn choice_is_default(id: &str, default_value: &str) -> Option<bool> {
    let current = choice_value(id)?;
    Some(current == default_value)
}

pub fn apply_choice(id: &str, raw: &str) -> Result<(), String> {
    if REGION_CHOICES.contains(&id) {
        return region_apply(id, raw);
    }
    if STORAGE_CHOICES.contains(&id) {
        return storage_apply(id, raw);
    }
    match id {
        "taskbar-never-small-icons" => taskbar_apply(raw),
        "input-background-polling-uncapped" => input_apply(raw),
        "network-ipv6-preference" => ipv6_apply(raw),
        "network-dns" => dns_apply(raw),
        _ => crate::native_more::apply_choice(id, raw),
    }
}

pub fn revert_choice(id: &str) -> Result<(), String> {
    if REGION_CHOICES.contains(&id) {
        return region_apply(id, "Default");
    }
    if STORAGE_CHOICES.contains(&id) {
        return storage_revert(id);
    }
    match id {
        "taskbar-never-small-icons" => taskbar_apply("Default"),
        "input-background-polling-uncapped" => input_revert(),
        "network-ipv6-preference" => ipv6_apply("Default"),
        "network-dns" => dns_apply("Default"),
        _ => crate::native_more::revert_choice(id),
    }
}

pub fn toggle_state(id: &str) -> Option<crate::registry::State> {
    match id {
        "region-clock-24h" => region_clock_state(),
        _ => crate::native_more::toggle_state(id)
            .or_else(|| crate::native_customize::toggle_state(id))
            .or_else(|| crate::native_graphics::toggle_state(id))
            .or_else(|| crate::native_advanced::toggle_state(id)),
    }
}

pub fn toggle_apply(id: &str, apply: bool) -> Result<(), String> {
    match id {
        "region-clock-24h" => region_clock_apply(apply),
        _ => {
            if crate::native_more::is_toggle(id) {
                crate::native_more::toggle_apply(id, apply)
            } else if crate::native_customize::is_toggle(id) {
                crate::native_customize::toggle_apply(id, apply)
            } else if crate::native_graphics::is_toggle(id) {
                crate::native_graphics::toggle_apply(id, apply)
            } else if crate::native_advanced::is_toggle(id) {
                crate::native_advanced::toggle_apply(id, apply)
            } else {
                Err(format!("unknown native toggle '{id}'"))
            }
        }
    }
}
