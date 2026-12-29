// Native phased Runs: preparation, Safe Mode phase, restart, resume through RunOnce, final boot back to normal.

use serde::{Deserialize, Serialize};
use std::collections::{HashMap, HashSet};
use std::os::windows::process::CommandExt;
use std::path::PathBuf;
use std::process::Command;
use std::time::Instant;

use crate::data;
use crate::presets::PresetPhase;
use crate::reg_util as ru;

const CREATE_NO_WINDOW: u32 = 0x08000000;
const RUNONCE_KEY: &str = r"Software\Microsoft\Windows\CurrentVersion\RunOnce";
const RESUME_VALUE_SAFE: &str = "*!akari-native-resume";
const RESUME_VALUE_NORMAL: &str = "!akari-native-resume";

#[derive(Serialize, Deserialize, Clone, Debug)]
pub struct RunItem {
    pub id: String,
    #[serde(default)]
    pub value: Option<String>,
    #[serde(default)]
    pub mode: Option<String>,
}

#[derive(Serialize, Deserialize, Clone, Debug)]
pub struct RunPhase {
    pub name: String,
    pub boot: String,
    #[serde(default)]
    pub items: Vec<RunItem>,
}

#[derive(Serialize, Deserialize, Clone, Debug)]
pub struct Outcome {
    pub id: String,
    pub mode: String,
    pub outcome: String,
    #[serde(default)]
    pub message: String,
    #[serde(default)]
    pub reboot: bool,
    #[serde(default)]
    pub seconds: f64,
}

#[derive(Serialize, Deserialize, Clone, Debug)]
pub struct NativeRun {
    pub name: String,
    #[serde(default)]
    pub next: usize,
    pub phases: Vec<RunPhase>,
    #[serde(default)]
    pub outcomes: Vec<Outcome>,
    #[serde(default)]
    pub reg_skip: Vec<String>,
}

pub struct RunResult {
    pub status: &'static str,
    pub message: String,
    pub ok: usize,
    pub failed: Vec<String>,
}

pub fn run_file() -> PathBuf {
    ru::program_data().join("Akari").join("native-run.json")
}

pub fn is_safe_mode() -> bool {
    std::env::var("SAFEBOOT_OPTION")
        .map(|v| !v.trim().is_empty())
        .unwrap_or(false)
}

fn save_run(run: &NativeRun) -> Result<(), String> {
    let path = run_file();
    if let Some(parent) = path.parent() {
        std::fs::create_dir_all(parent).map_err(|e| e.to_string())?;
    }
    let text = serde_json::to_string_pretty(run).map_err(|e| e.to_string())?;
    std::fs::write(&path, text).map_err(|e| e.to_string())
}

fn load_run() -> Option<NativeRun> {
    let text = std::fs::read_to_string(run_file()).ok()?;
    serde_json::from_str(&text).ok()
}

fn clear_run() {
    let path = run_file();
    let _ = std::fs::remove_file(&path);
    clear_resume_values();
}

fn clear_resume_values() {
    let _ = ru::delete_value(true, RUNONCE_KEY, RESUME_VALUE_SAFE);
    let _ = ru::delete_value(true, RUNONCE_KEY, RESUME_VALUE_NORMAL);
}

fn bcdedit(args: &[&str]) -> Result<(), String> {
    let exe = ru::system_root().join("System32").join("bcdedit.exe");
    let out = Command::new(&exe)
        .args(args)
        .creation_flags(CREATE_NO_WINDOW)
        .output()
        .map_err(|e| format!("bcdedit: {e}"))?;
    if out.status.success() {
        Ok(())
    } else {
        Err(format!(
            "bcdedit {} failed (exit code {}): {}",
            args.join(" "),
            out.status.code().unwrap_or(-1),
            String::from_utf8_lossy(&out.stdout).trim()
        ))
    }
}

fn set_safe_boot(on: bool) -> Result<(), String> {
    if on {
        bcdedit(&["/set", "{current}", "safeboot", "minimal"])
    } else {
        match bcdedit(&["/deletevalue", "{current}", "safeboot"]) {
            Ok(()) => Ok(()),
            Err(e) => {
                // turning it off when it is already off is fine
                ru::log_line(&format!("Safe boot off: {e}"));
                Ok(())
            }
        }
    }
}

fn set_next_boot(boot: &str) -> Result<(), String> {
    clear_resume_values();
    let safe = boot.eq_ignore_ascii_case("SafeMode");
    set_safe_boot(safe)?;
    let exe = std::env::current_exe().map_err(|e| format!("current exe: {e}"))?;
    let command = format!("\"{}\" --resume", exe.display());
    let value_name = if safe { RESUME_VALUE_SAFE } else { RESUME_VALUE_NORMAL };
    ru::write_string(true, RUNONCE_KEY, value_name, &command)?;
    ru::log_line(&format!(
        "Next boot: {}; RunOnce {} = {}",
        if safe { "Safe Mode" } else { "normal mode" },
        value_name,
        command
    ));
    Ok(())
}

fn restart_pc(seconds: u32) -> Result<(), String> {
    ru::log_line(&format!("Restarting the PC in {seconds} seconds"));
    let secs = seconds.to_string();
    let exe = ru::system_root().join("System32").join("shutdown.exe");
    let status = Command::new(&exe)
        .args(["/r", "/t", &secs])
        .creation_flags(CREATE_NO_WINDOW)
        .status()
        .map_err(|e| format!("shutdown: {e}"))?;
    if status.success() || seconds > 0 {
        Ok(())
    } else {
        Err(format!("shutdown failed (exit code {})", status.code().unwrap_or(-1)))
    }
}

fn prepare_phase(phase: &RunPhase) {
    for item in &phase.items {
        let mode = item.mode.clone().unwrap_or_else(|| "Apply".into());
        let apply = !mode.eq_ignore_ascii_case("Revert");
        if let Err(e) = crate::native_advanced::prepare_safemode(&item.id, apply) {
            ru::log_line(&format!("Prepare failed {}: {e}", item.id));
        }
        if let Err(e) = crate::native_tools::prepare_safemode(&item.id) {
            ru::log_line(&format!("Prepare failed {}: {e}", item.id));
        }
    }
}

fn convert_items(items: &[crate::presets::PresetItem]) -> Vec<RunItem> {
    let mut out = Vec::new();
    for i in items {
        let mut mode = "Apply".to_string();
        let mut value = i.value.clone();
        if let Some(v) = &value {
            if v.eq_ignore_ascii_case("Default") {
                mode = "Revert".into();
                value = None;
            }
        }
        out.push(RunItem { id: i.id.clone(), value, mode: Some(mode) });
    }
    out
}

pub fn from_preset_phases(phases: &[PresetPhase]) -> Vec<RunPhase> {
    phases
        .iter()
        .map(|p| RunPhase {
            name: p.name.clone(),
            boot: if p.boot.is_empty() { "Normal".into() } else { p.boot.clone() },
            items: convert_items(&p.items),
        })
        .collect()
}

fn is_restarting(id: &str, mode: &str) -> bool {
    if mode.eq_ignore_ascii_case("Revert") {
        return false;
    }
    let _ = id;
    match data::meta(id) {
        Some(m) => m.reboot,
        None => false,
    }
}

fn is_safe_tweak(id: &str, mode: &str) -> bool {
    if mode.eq_ignore_ascii_case("Revert") {
        return false;
    }
    data::meta(id).map(|m| m.safe_mode).unwrap_or(false)
}

fn expand_runtime_groups(phases: &mut Vec<PresetPhase>) {
    use crate::apps;
    use crate::presets::wildcard_match;
    for phase in phases.iter_mut() {
        let mut items: Vec<crate::presets::PresetItem> = Vec::new();
        for item in phase.items.drain(..) {
            if item.id == "capability" {
                let mut caps = apps::capabilities_installed();
                caps.sort();
                caps.dedup();
                for full in caps {
                    let base = full.split('~').next().unwrap_or(&full).to_string();
                    let keep = apps::data()
                        .capability
                        .keep_names
                        .iter()
                        .any(|p| wildcard_match(p, &base) || wildcard_match(p, &full));
                    if !keep {
                        items.push(crate::presets::PresetItem { id: format!("capability:{full}"), value: item.value.clone() });
                    }
                }
            } else if item.id == "feature" {
                let mut feats = apps::features_enabled();
                feats.sort();
                feats.dedup();
                for name in feats {
                    let keep = apps::data().feature.keep_names.iter().any(|p| wildcard_match(p, &name));
                    if !keep {
                        items.push(crate::presets::PresetItem { id: format!("feature:{name}"), value: item.value.clone() });
                    }
                }
            } else {
                items.push(item);
            }
        }
        phase.items = items;
    }
    phases.retain(|p| !p.items.is_empty());
}

fn chassis_is_laptop() -> Option<bool> {
    let info = crate::wmi::query_first("root\\cimv2", "SELECT ChassisTypes FROM Win32_SystemEnclosure").ok()?;
    let text = info.get("ChassisTypes")?.to_ascii_lowercase();
    // "3, 10" or "{3, 10}" / array text: find the first number
    let nums: Vec<u32> = text
        .split(|c: char| !c.is_ascii_digit())
        .filter(|s| !s.is_empty())
        .filter_map(|s| s.parse().ok())
        .collect();
    let laptop_codes = [8u32, 9, 10, 11, 12, 14, 18, 21, 31, 32];
    Some(nums.iter().any(|n| laptop_codes.contains(n)))
}

fn gpu_present(vendor: &str) -> Option<bool> {
    let info = crate::wmi::query_first("root\\cimv2", "SELECT Name FROM Win32_VideoController").ok()?;
    let text = info.values().cloned().collect::<Vec<_>>().join(" ").to_ascii_lowercase();
    let found = match vendor {
        "NVIDIA" => text.contains("nvidia") || text.contains("geforce") || text.contains("quadro") || text.contains("rtx"),
        "AMD" => text.contains("amd") || text.contains("radeon") || text.contains("ati "),
        "Intel" => text.contains("intel"),
        _ => false,
    };
    Some(found)
}

fn requirement_missing(requires: &[String]) -> Option<String> {
    if requires.is_empty() {
        return None;
    }
    let build = ru::build_number();
    for r in requires {
        let met = match r.as_str() {
            "Win10" => build < 22000,
            "Win11" => build >= 22000,
            "Win11-24H2" => build >= 26100,
            "Win11-26H2" => build >= 26300,
            "Laptop" => chassis_is_laptop().unwrap_or(false),
            "Desktop" => !chassis_is_laptop().unwrap_or(false),
            "Home" => crate::registry::edition_is_home(),
            "Pro" => !crate::registry::edition_is_home(),
            "NVIDIA" | "AMD" | "Intel" => gpu_present(r).unwrap_or(false),
            _ => false,
        };
        if !met {
            return Some(format!("needs {r}"));
        }
    }
    None
}

fn execute_item(item: &RunItem, registry: &crate::registry::NativeRegistry, actions: &crate::action::Actions) -> Outcome {
    let start = Instant::now();
    let mode = if let Some(m) = &item.mode {
        m.clone()
    } else if item.value.as_deref().map(|v| v.eq_ignore_ascii_case("Default")).unwrap_or(false) {
        "Revert".into()
    } else {
        "Apply".into()
    };
    let id = item.id.clone();
    ru::log_line(&format!("Start     {} ({})", id, mode));
    let meta = data::meta(&id);
    let reboot = is_restarting(&id, &mode);
    let finish = |outcome: &str, message: String| {
        let seconds = start.elapsed().as_secs_f64();
        let o = Outcome {
            id: id.clone(),
            mode: mode.clone(),
            outcome: outcome.to_string(),
            message: message.clone(),
            reboot,
            seconds,
        };
        ru::log_line(&format!(
            "{:<9} {}  {}{}",
            outcome,
            id,
            message.trim(),
            if seconds >= 0.05 { format!("  ({seconds:.1} s)") } else { String::new() }
        ));
        o
    };
    if let Some(m) = meta {
        if let Some(why) = requirement_missing(&m.requires) {
            return finish("Skipped", why);
        }
        if m.kind == "Action" && mode.eq_ignore_ascii_case("Revert") {
            return finish("Skipped", "Action has no Revert".into());
        }
    }
    let result: Result<(String, String), String> = if mode.eq_ignore_ascii_case("Revert") {
        if registry.has(&id) {
            registry.revert(&id).map(|_| ("Reverted".into(), String::new()))
        } else {
            Ok(("Skipped".into(), "not a toggle or choice".into()))
        }
    } else if let Some(value) = &item.value {
        if registry.has_choice(&id) {
            registry.apply_choice(&id, value).map(|_| ("Applied".into(), String::new()))
        } else if registry.has(&id) {
            registry.apply(&id).map(|_| ("Applied".into(), String::new()))
        } else {
            actions.run(&id).map(|m| ("Applied".into(), m))
        }
    } else if registry.has(&id) {
        if !registry.has_choice(&id) && registry.state(&id) == Some(crate::registry::State::Optimized) {
            Ok(("Already".into(), String::new()))
        } else if registry.has_choice(&id) {
            // Choice: already recommended?
            registry.apply(&id).map(|_| ("Applied".into(), String::new()))
        } else {
            registry.apply(&id).map(|_| ("Applied".into(), String::new()))
        }
    } else {
        actions.run(&id).map(|m| ("Applied".into(), m))
    };
    match result {
        Ok((outcome, message)) => finish(&outcome, message),
        Err(err) => finish("Failed", err),
    }
}

fn split_safemode_phases(run: &mut NativeRun) {
    let registry = crate::registry::NativeRegistry::load();
    let mut i = run.next;
    while i < run.phases.len() {
        if run.phases[i].boot.eq_ignore_ascii_case("SafeMode") {
            i += 1;
            continue;
        }
        let phase_name = run.phases[i].name.clone();
        let mut moved: Vec<RunItem> = Vec::new();
        let mut keep: Vec<RunItem> = Vec::new();
        for item in run.phases[i].items.clone() {
            let mode = item.mode.clone().unwrap_or_else(|| "Apply".into());
            if !is_safe_tweak(&item.id, &mode) {
                keep.push(item);
                continue;
            }
            // a Toggle/Choice already in its target state stays in the normal phase (reported Already)
            let mut already = false;
            if registry.has(&item.id) && data::meta(&item.id).map(|m| m.kind != "Action").unwrap_or(false) {
                let want = if mode.eq_ignore_ascii_case("Revert") {
                    crate::registry::State::Default
                } else {
                    crate::registry::State::Optimized
                };
                already = registry.state(&item.id) == Some(want);
            }
            if already {
                keep.push(item);
            } else {
                moved.push(item);
            }
        }
        if !moved.is_empty() {
            run.phases[i].items = keep;
            run.phases.insert(
                i + 1,
                RunPhase {
                    name: format!("{phase_name} (Safe Mode part)"),
                    boot: "SafeMode".into(),
                    items: moved,
                },
            );
            if i + 2 >= run.phases.len() {
                run.phases.push(RunPhase { name: "Back to normal".into(), boot: "Normal".into(), items: Vec::new() });
            }
            ru::log_line(&format!("Split Safe Mode tweaks from phase '{phase_name}' into their own Safe Mode phase"));
            i += 1;
        }
        i += 1;
    }
    let _ = save_run(run);
}

fn continue_run(run: &mut NativeRun, progress: &mut dyn FnMut(usize, usize, &str)) -> String {
    let registry = crate::registry::NativeRegistry::load();
    let actions = crate::action::Actions::load();
    let count = run.phases.len();
    let mut last_phase_outcomes: Vec<Outcome> = Vec::new();
    let mut i = run.next;
    while i < count {
        if i >= run.phases.len() {
            break;
        }
        let phase = run.phases[i].clone();
        let safe_phase = phase.boot.eq_ignore_ascii_case("SafeMode");
        let safe_now = is_safe_mode();
        if safe_phase != safe_now {
            if safe_phase {
                prepare_phase(&phase);
            }
            run.next = i;
            let _ = save_run(run);
            if let Err(e) = set_next_boot(if safe_phase { "SafeMode" } else { "Normal" }) {
                ru::log_line(&format!("Restart setup failed: {e}"));
                return "stopped".into();
            }
            ru::log_line(&format!(
                "{}: Restarting into {} for: {}",
                run.name,
                if safe_phase { "Safe Mode" } else { "normal mode" },
                phase.name
            ));
            if let Err(e) = restart_pc(0) {
                ru::log_line(&format!("Restart failed: {e}"));
                return "stopped".into();
            }
            return "restarting".into();
        }
        ru::log_line(&format!(
            "{}: phase {} of {}: {}",
            run.name,
            i + 1,
            count,
            phase.name
        ));
        run.next = i + 1;
        let _ = save_run(run);
        let next_phase = run.phases.get(i + 1).cloned();
        if let Some(next) = &next_phase {
            if next.boot.eq_ignore_ascii_case("SafeMode") && !safe_now && !safe_phase {
                prepare_phase(next);
            }
        }

        // Runner order: normal items first, changes that restart the PC last
        let mut now: Vec<RunItem> = Vec::new();
        let mut last: Vec<RunItem> = Vec::new();
        for item in &phase.items {
            let mode = item.mode.clone().unwrap_or_else(|| "Apply".into());
            if is_restarting(&item.id, &mode) {
                last.push(item.clone());
            } else {
                now.push(item.clone());
            }
        }
        let phase_restarts = !last.is_empty();
        if next_phase.is_some() && phase_restarts {
            if let Some(next) = &next_phase {
                let boot = if next.boot.eq_ignore_ascii_case("SafeMode") { "SafeMode" } else { "Normal" };
                if let Err(e) = set_next_boot(boot) {
                    ru::log_line(&format!("Next boot setup failed: {e}"));
                    return "stopped".into();
                }
            }
        } else if phase_restarts && safe_now {
            let _ = set_safe_boot(false);
        }

        let mut phase_failed = false;
        let mut phase_restarted = false;
        let phase_outcome_start = run.outcomes.len();
        let phase_total = now.len() + last.len();
        let mut phase_done = 0usize;
        for item in &now {
            progress(phase_done, phase_total, &item.id);
            let o = execute_item(item, &registry, &actions);
            phase_done += 1;
            progress(phase_done, phase_total, &item.id);
            if o.outcome == "Failed" {
                phase_failed = true;
            }
            if o.outcome == "Applied" || o.outcome == "Reverted" {
                if o.reboot {
                    phase_restarted = true;
                }
            }
            run.outcomes.push(o);
            let _ = save_run(run);
        }
        if !last.is_empty() {
            let first = &last[0];
            progress(phase_done, phase_total, &first.id);
            let o = execute_item(first, &registry, &actions);
            phase_done += 1;
            progress(phase_done, phase_total, &first.id);
            if o.outcome == "Failed" {
                phase_failed = true;
            }
            if (o.outcome == "Applied" || o.outcome == "Reverted") && o.reboot {
                phase_restarted = true;
            }
            run.outcomes.push(o);
            let _ = save_run(run);
            for extra in last.iter().skip(1) {
                let mode = extra.mode.clone().unwrap_or_else(|| "Apply".into());
                let o = Outcome {
                    id: extra.id.clone(),
                    mode,
                    outcome: "Skipped".into(),
                    message: "restarts the PC too: select it again after this restart".into(),
                    reboot: false,
                    seconds: 0.0,
                };
                ru::log_line(&format!("Skipped   {}  (restarts the PC too)", extra.id));
                run.outcomes.push(o);
                let _ = save_run(run);
            }
        }

        last_phase_outcomes = run.outcomes[phase_outcome_start..].to_vec();
        if safe_now && phase_failed {
            clear_run();
            let _ = set_safe_boot(false);
            ru::log_line("Stopped in Safe Mode: a change failed. Safe Mode is off again; restart when you are ready.");
            return "stopped".into();
        }
        if phase_restarted {
            if next_phase.is_none() {
                clear_run();
            }
            ru::log_line(&format!("{}: a change restarted the PC; continuing after it", run.name));
            if let Err(e) = restart_pc(0) {
                ru::log_line(&format!("Restart failed: {e}"));
                return "stopped".into();
            }
            return "restarting".into();
        }
        if let Some(next) = &next_phase {
            let next_safe = next.boot.eq_ignore_ascii_case("SafeMode");
            if next_safe != safe_now {
                if !phase_restarts {
                    if let Err(e) = set_next_boot(if next_safe { "SafeMode" } else { "Normal" }) {
                        ru::log_line(&format!("Next boot setup failed: {e}"));
                        return "stopped".into();
                    }
                }
                ru::log_line(&format!(
                    "{}: Restarting into {} for: {}",
                    run.name,
                    if next_safe { "Safe Mode" } else { "normal mode" },
                    next.name
                ));
                if let Err(e) = restart_pc(0) {
                    ru::log_line(&format!("Restart failed: {e}"));
                    return "stopped".into();
                }
                return "restarting".into();
            }
        }
        i += 1;
    }
    clear_run();
    if is_safe_mode() {
        let _ = set_safe_boot(false);
    }
    let last_reboot = last_phase_outcomes.iter().any(|o| {
        (o.outcome == "Applied" || o.outcome == "Reverted")
            && data::meta(&o.id)
                .map(|m| m.needs_reboot || m.reboot)
                .unwrap_or(false)
    });
    log_summary(run);
    if count > 1 && last_reboot && run.phases.len() > 1 {
        ru::log_line("All phases done. Restarting in 5 seconds to finish.");
        let _ = restart_pc(5);
        return "restarting".into();
    }
    "done".into()
}

fn log_summary(run: &NativeRun) {
    let mut counts: HashMap<&str, usize> = HashMap::new();
    for o in &run.outcomes {
        *counts.entry(o.outcome.as_str()).or_insert(0) += 1;
    }
    let line = format!(
        "Done ({}): applied {}, reverted {}, already {}, skipped {}, failed {}",
        run.name,
        counts.get("Applied").copied().unwrap_or(0),
        counts.get("Reverted").copied().unwrap_or(0),
        counts.get("Already").copied().unwrap_or(0),
        counts.get("Skipped").copied().unwrap_or(0),
        counts.get("Failed").copied().unwrap_or(0),
    );
    ru::log_line(&line);
    for o in &run.outcomes {
        if o.outcome == "Failed" {
            ru::log_line(&format!("  Failed: {}: {}", o.id, o.message));
        }
    }
}

fn result_from_run(run: &NativeRun, status: &str) -> RunResult {
    let ok = run
        .outcomes
        .iter()
        .filter(|o| matches!(o.outcome.as_str(), "Applied" | "Reverted" | "Already"))
        .count();
    let failed: Vec<String> = run
        .outcomes
        .iter()
        .filter(|o| o.outcome == "Failed")
        .map(|o| format!("{}: {}", o.id, o.message))
        .collect();
    let log = ru::log_path();
    let message = match status {
        "restarting" => format!("Restarting to continue {}. Log: {}", run.name, log.display()),
        "stopped" => format!("Stopped: {} failed. Safe Mode is off. Log: {}", failed.len(), log.display()),
        _ => {
            if failed.is_empty() {
                format!("{} done ({} changes). Log: {}", run.name, ok, log.display())
            } else {
                format!("{}: {} done, {} failed. Log: {}", run.name, ok, failed.len(), log.display())
            }
        }
    };
    RunResult { status: if status == "done" { "done" } else if status == "stopped" { "stopped" } else { "restarting" }, message, ok, failed }
}

pub fn start(name: &str, phases: Vec<PresetPhase>, reg_skip: Vec<String>) -> RunResult {
    start_with_progress(name, phases, reg_skip, None)
}

pub fn start_with_progress(
    name: &str,
    mut phases: Vec<PresetPhase>,
    reg_skip: Vec<String>,
    progress: Option<Box<dyn Fn(usize, usize, &str) + Send>>,
) -> RunResult {
    crate::native_tools::set_oneclick_reg_skip(reg_skip.clone());
    expand_runtime_groups(&mut phases);
    let mut run = NativeRun {
        name: name.to_string(),
        next: 0,
        phases: from_preset_phases(&phases),
        outcomes: Vec::new(),
        reg_skip,
    };
    ru::log_line(&format!(
        "=== {}: start ({} phases, {} items), Safe Mode: {} ===",
        name,
        run.phases.len(),
        phases.iter().map(|p| p.items.len()).sum::<usize>(),
        if is_safe_mode() { "yes" } else { "no" }
    ));
    for (i, p) in run.phases.iter().enumerate() {
        ru::log_line(&format!("  phase {} [{}]: {} ({} items)", i + 1, p.boot, p.name, p.items.len()));
    }
    split_safemode_phases(&mut run);
    if let Err(e) = save_run(&run) {
        ru::log_line(&format!("Could not save run: {e}"));
        return RunResult { status: "stopped", message: format!("Could not save run: {e}"), ok: 0, failed: vec![e] };
    }
    let mut cb = move |done: usize, total: usize, step: &str| {
        if let Some(f) = &progress {
            f(done, total, step);
        }
    };
    let status = continue_run(&mut run, &mut cb);
    result_from_run(&run, &status)
}

pub fn resume_main() {
    ru::log_line("=== Resume invoked ===");
    let Some(mut run) = load_run() else {
        ru::log_line("Nothing to continue (no native-run.json).");
        return;
    };
    crate::native_tools::set_oneclick_reg_skip(run.reg_skip.clone());
    ru::log_line(&format!(
        "{}: resuming at phase {} of {} in {}",
        run.name,
        run.next + 1,
        run.phases.len(),
        if is_safe_mode() { "Safe Mode" } else { "normal mode" }
    ));
    let mut noop = |_: usize, _: usize, _: &str| {};
    let status = continue_run(&mut run, &mut noop);
    ru::log_line(&format!("Resume finished: {status}"));
    if status != "restarting" {
        let summary = result_from_run(&run, &status).message;
        show_message("AkariOS", &summary);
    }
}

fn show_message(title: &str, text: &str) {
    use std::os::windows::ffi::OsStrExt;
    use windows::core::PCWSTR;
    use windows::Win32::UI::WindowsAndMessaging::{MessageBoxW, MB_ICONINFORMATION, MB_OK};
    let wide = |s: &str| -> Vec<u16> { std::ffi::OsStr::new(s).encode_wide().chain(std::iter::once(0)).collect() };
    let t = wide(title);
    let m = wide(text);
    unsafe {
        let _ = MessageBoxW(None, PCWSTR(m.as_ptr()), PCWSTR(t.as_ptr()), MB_OK | MB_ICONINFORMATION);
    }
}
