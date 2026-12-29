#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

mod account;
mod apps;
mod action;
mod data;
mod native_advanced;
mod native_choice;
mod native_graphics;
mod native_more;
mod native_tools;
mod page_dashboard;
mod page_other;
mod ps_bridge;
mod presets;
mod registry;
mod run_phases;
mod restore;
mod service;
mod system;
mod tasks;
mod theme;
mod trusted;
mod widgets;
mod wmi;

use gpui::prelude::*;
use gpui::{
    Animation, AnimationExt, App, AssetSource, Bounds, Context, FocusHandle, FontWeight, KeyDownEvent,
    MouseButton, ObjectFit, Point, Render, ScrollHandle, SharedString, Task, Window, WindowBounds,
    WindowControlArea, WindowOptions, anchored, div, img, point, px, rgb, rgba, size,
};
use std::borrow::Cow;
use std::collections::{HashMap, HashSet};
use std::sync::mpsc;
use std::time::{Duration, Instant};

use data::DataFile;
use reg_util as ru;
use system::{SysStats, SystemReader};
use theme::*;
use widgets::{account_avatar, ease_spring, ease_out, glow_layers, icon, txt};

enum TaskMsg {
    Action { name: String, result: Result<String, String> },
    Restore(Result<(), String>),
    AppsDone { ok: usize, failed: Vec<String> },
    Progress { done: usize, total: usize, step: String },
    PresetDone { name: String, message: String, ok: usize, failed: Vec<String> },
    Installed(std::collections::HashMap<String, bool>),
}

pub struct AkariosApp {
    pub data: DataFile,
    pub page: String,
    pub section: String,
    pub category: String,
    pub query: String,
    pub download_type: String,
    pub selected: HashSet<String>,
    pub toggles: HashMap<String, bool>,
    pub choices: HashMap<String, String>,
    pub usb_step: usize,
    pub iso_step: usize,
    pub apps_running: bool,
    pub apps_done: usize,
    pub apps_total: usize,
    pub progress_step: String,
    pub app_installed: HashMap<String, bool>,
    pub install_view: String,
    pub oc_picks: presets::OneClickPicks,
    pub guided_step: usize,
    pub guided_apps: HashSet<String>,
    pub guided_filter: String,
    pub restore_status: String,
    pub account_name: String,
    pub avatar_path: Option<std::path::PathBuf>,
    pub account_menu: bool,
    pub combo_open: Option<String>,
    pub combo_pos: Point<gpui::Pixels>,
    pub page_scroll: ScrollHandle,
    pub scroll_drag: Option<(f32, f32)>,
    search_focus: FocusHandle,
    pub wave_phase: f32,
    _wave_task: Task<()>,
    pub pill_from: f32,
    pub pill_serial: u64,
    pub stats: SysStats,
    pub cpu_history: Vec<f32>,
    pub toast: String,
    pub toast_until: Option<Instant>,
    toast_serial: u64,
    registry: registry::NativeRegistry,
    actions: action::Actions,
    task_tx: mpsc::Sender<TaskMsg>,
    task_rx: mpsc::Receiver<TaskMsg>,
    reader: SystemReader,
    _stats_task: Task<()>,
    _task_poll: Task<()>,
}


fn build_initial_choices(data: &DataFile, registry: &registry::NativeRegistry) -> HashMap<String, String> {
    let mut map = HashMap::new();
    for t in &data.tweaks {
        if t.k != "Choice" {
            continue;
        }
        let mut label: Option<String> = None;
        if registry.has_choice(&t.id) {
            if let Some(raw) = registry.choice_value(&t.id) {
                label = t
                    .ch
                    .iter()
                    .find(|l| t.value_map.get(*l).map(String::as_str) == Some(raw.as_str()))
                    .cloned();
            }
            if label.is_none() {
                label = Some(registry.current_choice_label(t));
            }
        } else {
            label = t
                .ch
                .iter()
                .find(|l| t.value_map.get(*l) == Some(&t.default_value))
                .cloned()
                .or_else(|| t.ch.first().cloned());
        }
        map.insert(t.id.clone(), label.unwrap_or_else(|| "Windows default".into()));
    }
    map
}

impl AkariosApp {
    fn new(cx: &mut Context<Self>) -> Self {
        let data = data::load();
        let account = account::info();
        let registry = registry::NativeRegistry::load();
        let actions = action::Actions::load();
        let (task_tx, task_rx) = mpsc::channel();
        let initial_toggles = registry.optimized_map();
        let initial_choices = build_initial_choices(&data, &registry);
        let mut reader = SystemReader::new();
        let stats = reader.read();
        let mut cpu_history = vec![stats.cpu_load as f32];
        cpu_history.reserve(48);
        let mut app = Self {
            data,
            page: "Dashboard".into(),
            section: "Optimize".into(),
            category: "Gaming".into(),
            query: String::new(),
            download_type: "All".into(),
            selected: HashSet::new(),
            toggles: initial_toggles,
            choices: initial_choices,
            usb_step: 0,
            iso_step: 0,
            apps_running: false,
            apps_done: 0,
            apps_total: 0,
            progress_step: String::new(),
            app_installed: HashMap::new(),
            install_view: "chooser".into(),
            oc_picks: presets::OneClickPicks::default(),
            guided_step: 0,
            guided_apps: HashSet::new(),
            guided_filter: "Suggested".into(),
            restore_status: "Not created yet".into(),
            account_name: account.name,
            avatar_path: account.avatar_path.map(std::path::PathBuf::from),
            account_menu: false,
            combo_open: None,
            combo_pos: point(px(0.), px(0.)),
            page_scroll: ScrollHandle::new(),
            scroll_drag: None,
            search_focus: cx.focus_handle(),
            wave_phase: 0.0,
            _wave_task: Task::ready(()),
            pill_from: 30.0,
            pill_serial: 0,
            stats,
            cpu_history,
            toast: String::new(),
            toast_until: None,
            toast_serial: 0,
            registry,
            actions,
            task_tx,
            task_rx,
            reader,
            _stats_task: Task::ready(()),
            _task_poll: Task::ready(()),
        };
        let task = cx.spawn(async move |this, cx| loop {
            cx.background_executor()
                .timer(Duration::from_secs(1))
                .await;
            let ok = this.update(cx, |app, cx| {
                app.stats = app.reader.read();
                app.cpu_history.push(app.stats.cpu_load as f32);
                if app.cpu_history.len() > 40 {
                    app.cpu_history.remove(0);
                }
                cx.notify();
            });
            if ok.is_err() {
                break;
            }
        });
        app._stats_task = task;
        let wave_task = cx.spawn(async move |this, cx| loop {
            cx.background_executor().timer(Duration::from_millis(33)).await;
            let ok = this.update(cx, |app, cx| {
                let mut dirty = false;
                if app.page == "Dashboard" {
                    app.wave_phase = (app.wave_phase + 0.07) % std::f32::consts::TAU;
                    dirty = true;
                }
                if let Some(until) = app.toast_until {
                    if Instant::now() >= until {
                        app.toast.clear();
                        app.toast_until = None;
                        dirty = true;
                    }
                }
                if dirty {
                    cx.notify();
                }
            });
            if ok.is_err() {
                break;
            }
        });
        app._wave_task = wave_task;
        let poll_task = cx.spawn(async move |this, cx| loop {
            cx.background_executor().timer(Duration::from_millis(60)).await;
            let ok = this.update(cx, |app, cx| {
                let mut changed = false;
                loop {
                    match app.task_rx.try_recv() {
                        Ok(msg) => {
                            match msg {
                                TaskMsg::Action { name, result } => match result {
                                    Ok(message) => {
                                        if message != "Not native yet" {
                                            ru::log_line(&format!("Action: {name}: {message}"));
                                        }
                                        app.set_toast(format!("{name}: {message}"))
                                    }
                                    Err(err) if err == "Not native yet" => {
                                        ru::log_line(&format!("Action: {name}: not native yet"));
                                        app.set_toast(format!("Not native yet: {name}"))
                                    }
                                    Err(err) => {
                                        ru::log_line(&format!("Action FAILED: {name}: {err}"));
                                        app.set_toast(format!("{name} failed: {err}"))
                                    }
                                },
                                TaskMsg::Restore(Ok(())) => {
                                    app.restore_status = "Created".into();
                                    app.set_toast("Restore point created".into());
                                }
                                TaskMsg::Restore(Err(err)) => {
                                    app.restore_status = "Failed".into();
                                    app.set_toast(format!("Restore point failed: {err}"));
                                }
                                TaskMsg::Progress { done, total, step } => {
                                    app.apps_done = done;
                                    app.apps_total = total;
                                    app.progress_step = step;
                                    changed = true;
                                }
                                TaskMsg::AppsDone { ok, failed } => {
                                    app.apps_running = false;
                                    app.apps_done = app.apps_total;
                                    if failed.is_empty() {
                                        app.set_toast(format!("Finished {ok} changes"));
                                    } else {
                                        app.set_toast(format!("{ok} done, {} failed: {}", failed.len(), failed.join("; ")));
                                    }
                                    app.progress_step.clear();
                                    app.refresh_installed();
                                }
                                TaskMsg::PresetDone { name: _name, message, ok: _ok, failed: _failed } => {
                                    app.apps_running = false;
                                    app.apps_done = app.apps_total;
                                    app.progress_step.clear();
                                    app.set_toast(message);
                                    app.refresh_installed();
                                }
                                TaskMsg::Installed(map) => {
                                    if !map.is_empty() || app.app_installed.is_empty() {
                                        app.app_installed = map;
                                    }
                                }
                            }
                            changed = true;
                        }
                        Err(mpsc::TryRecvError::Empty) => break,
                        Err(mpsc::TryRecvError::Disconnected) => break,
                    }
                }
                if changed {
                    cx.notify();
                }
            });
            if ok.is_err() {
                break;
            }
        });
        app._task_poll = poll_task;
        app.refresh_installed();
        let _ = cx.spawn(async move |this, cx| {
            cx.background_executor().timer(Duration::from_millis(120)).await;
            let _ = this.update(cx, |_app, cx| cx.notify());
        });
        app
    }

    pub fn set_toast(&mut self, message: String) {
        self.toast = message;
        self.toast_until = Some(Instant::now() + Duration::from_secs(3));
        self.toast_serial += 1;
    }

    pub fn request_toggle(&mut self, id: String, apply: bool, cx: &mut Context<Self>) {
        if self.registry.has(&id) {
            let result = if apply {
                self.registry.apply(&id)
            } else {
                self.registry.revert(&id)
            };
            match result {
                Ok(()) => {
                    let on = self.registry.state(&id) == Some(registry::State::Optimized);
                    self.toggles.insert(id, on);
                }
                Err(err) => {
                    self.set_toast(format!("Failed: {err}"));
                }
            }
        } else {
            let name = self
                .data
                .tweaks
                .iter()
                .find(|t| t.id == id)
                .map(|t| t.n.clone())
                .unwrap_or(id);
            self.set_toast(format!("Not native yet: {name}"));
        }
        cx.notify();
    }

    pub fn request_action(&mut self, id: String, cx: &mut Context<Self>) {
        let name = self
            .data
            .tweaks
            .iter()
            .find(|t| t.id == id)
            .map(|t| t.n.clone())
            .unwrap_or_else(|| id.clone());
        let actions = self.actions.clone();
        let tx = self.task_tx.clone();
        self.set_toast(format!("{name}: running..."));
        std::thread::spawn(move || {
            let result = actions.run(&id);
            let _ = tx.send(TaskMsg::Action { name, result });
        });
        cx.notify();
    }

    pub fn refresh_installed(&self) {
        let tx = self.task_tx.clone();
        std::thread::spawn(move || {
            let map = crate::apps::installed_map();
            let _ = tx.send(TaskMsg::Installed(map));
        });
    }

    pub fn request_apps(&mut self, ids: Vec<String>, cx: &mut Context<Self>) {
        if ids.is_empty() || self.apps_running {
            return;
        }
        self.apps_running = true;
        self.apps_done = 0;
        self.apps_total = ids.len();
        self.progress_step.clear();
        self.set_toast(format!("Running {} changes...", ids.len()));
        let actions = self.actions.clone();
        let tx = self.task_tx.clone();
        std::thread::spawn(move || {
            let mut ok = 0usize;
            let mut failed = Vec::new();
            let total = ids.len();
            for (idx, id) in ids.into_iter().enumerate() {
                let _ = tx.send(TaskMsg::Progress { done: idx, total, step: id.clone() });
                let result = actions.run(&id);
                match result {
                    Ok(_) => ok += 1,
                    Err(err) => failed.push(format!("{id}: {err}")),
                }
                let _ = tx.send(TaskMsg::Progress { done: idx + 1, total, step: id });
            }
            let _ = tx.send(TaskMsg::AppsDone { ok, failed });
        });
        cx.notify();
    }

    pub fn progress_fraction(&self) -> f32 {
        if self.apps_running && self.apps_total > 0 {
            (self.apps_done as f32 / self.apps_total as f32).clamp(0.0, 1.0)
        } else {
            0.0
        }
    }

    pub fn progress_text(&self) -> String {
        if self.apps_running && self.apps_total > 0 {
            let pct = (self.progress_fraction() * 100.0).round() as u32;
            if self.progress_step.is_empty() {
                format!("{pct}%  ({} of {})", self.apps_done, self.apps_total)
            } else {
                format!("{pct}%  ({} of {})  {}", self.apps_done, self.apps_total, self.progress_step)
            }
        } else {
            String::new()
        }
    }

    pub fn request_oneclick_powershell(&mut self, cx: &mut Context<Self>) {
        if self.apps_running {
            return;
        }
        self.apps_running = true;
        self.apps_done = 0;
        self.apps_total = 1;
        self.progress_step = "Launching PowerShell One-click...".into();
        self.set_toast("One-click: starting PowerShell...".into());
        let picks = self.oc_picks.clone();
        let tx = self.task_tx.clone();
        std::thread::spawn(move || {
            match crate::ps_bridge::launch_oneclick(&picks) {
                Ok(mut child) => {
                    let result = child.wait();
                    let code = match &result {
                        Ok(st) => st.code().unwrap_or(-1),
                        Err(e) => {
                            ru::log_line(&format!("One-click PowerShell wait failed: {e}"));
                            -1
                        }
                    };
                    ru::log_line(&format!("One-click PowerShell finished (exit code {code})"));
                    let message = if code == 0 {
                        "One-click finished in PowerShell. Log: ".to_string()
                    } else {
                        format!("One-click PowerShell exited with code {code}. Log: ")
                    };
                    let _ = tx.send(TaskMsg::PresetDone {
                        name: "One-click".into(),
                        message: format!("{}{}", message, ru::log_path().display()),
                        ok: 1,
                        failed: if code == 0 { Vec::new() } else { vec![format!("exit code {code}")] },
                    });
                }
                Err(e) => {
                    ru::log_line(&format!("One-click PowerShell launch failed: {e}"));
                    let _ = tx.send(TaskMsg::PresetDone {
                        name: "One-click".into(),
                        message: format!("One-click could not start PowerShell: {e}"),
                        ok: 0,
                        failed: vec![e],
                    });
                }
            }
        });
        cx.notify();
    }

    pub fn request_preset(&mut self, name: String, phases: Vec<presets::PresetPhase>, cx: &mut Context<Self>) {
        self.request_preset_with_skip(name, phases, Vec::new(), cx);
    }

    pub fn request_preset_with_skip(
        &mut self,
        name: String,
        phases: Vec<presets::PresetPhase>,
        reg_skip: Vec<String>,
        cx: &mut Context<Self>,
    ) {
        let total = presets::phases_item_count(&phases);
        if total == 0 || self.apps_running {
            return;
        }
        self.apps_running = true;
        self.apps_done = 0;
        self.apps_total = total;
        self.progress_step.clear();
        self.set_toast(format!("{name}: starting {total} changes..."));
        let tx = self.task_tx.clone();
        let tx_progress = tx.clone();
        ru::log_line(&format!("{name}: starting a phased run with {total} changes"));
        std::thread::spawn(move || {
            match crate::restore::create("AkariOS setup") {
                Ok(()) => ru::log_line("Restore point created"),
                Err(e) => ru::log_line(&format!("Restore point failed: {e}")),
            }
            let progress = Box::new(move |done: usize, total: usize, step: &str| {
                let _ = tx_progress.send(TaskMsg::Progress {
                    done,
                    total,
                    step: step.to_string(),
                });
            });
            let result = crate::run_phases::start_with_progress(&name, phases, reg_skip, Some(progress));
            ru::log_line(&format!("{name}: {}", result.message));
            let _ = tx.send(TaskMsg::PresetDone {
                name,
                message: result.message,
                ok: result.ok,
                failed: result.failed,
            });
        });
        cx.notify();
    }

    pub fn export_preset_file(&mut self, cx: &mut Context<Self>) {
        let mut list: Vec<serde_json::Value> = Vec::new();
        for t in &self.data.tweaks {
            match t.k.as_str() {
                "Toggle" => {
                    if *self.toggles.get(&t.id).unwrap_or(&false) {
                        list.push(serde_json::Value::String(t.id.clone()));
                    }
                }
                "Choice" => {
                    if let Some(label) = self.choices.get(&t.id) {
                        if label == "Windows default" {
                            continue;
                        }
                        if let Some(raw) = t.value_map.get(label) {
                            if raw == "Default" || raw == &t.default_value {
                                continue;
                            }
                            let mut map = serde_json::Map::new();
                            map.insert(t.id.clone(), serde_json::Value::String(raw.clone()));
                            list.push(serde_json::Value::Object(map));
                        }
                    }
                }
                _ => {}
            }
        }
        let Some(path) = presets::save_path_dialog("Export AkariOS settings") else {
            return;
        };
        let text = presets::export_json("AkariOS export", &list);
        match std::fs::write(&path, text) {
            Ok(()) => self.set_toast(format!("Exported {} settings to {}", list.len(), path.display())),
            Err(e) => self.set_toast(format!("Export failed: {e}")),
        }
        cx.notify();
    }

    pub fn import_preset_file(&mut self, cx: &mut Context<Self>) {
        let Some(path) = presets::open_path_dialog("Open an AkariOS preset") else {
            return;
        };
        match presets::parse_file(&path) {
            Ok((name, phases)) => {
                let label = if name.is_empty() { "Preset".to_string() } else { name };
                self.request_preset(label, phases, cx);
            }
            Err(err) => {
                self.set_toast(format!("Preset failed: {err}"));
                cx.notify();
            }
        }
    }

    pub fn request_restore(&mut self, cx: &mut Context<Self>) {
        let tx = self.task_tx.clone();
        self.restore_status = "Creating...".into();
        self.set_toast("Creating a restore point...".into());
        std::thread::spawn(move || {
            let _ = tx.send(TaskMsg::Restore(restore::create("AkariOS setup")));
        });
        cx.notify();
    }

    pub fn go(&mut self, page: &str) {
        if self.page != page {
            self.pill_from = page_y(&self.page);
            self.pill_serial += 1;
        }
        self.page = page.to_string();
        self.query.clear();
        self.account_menu = false;
        self.combo_open = None;
        self.scroll_drag = None;
        self.page_scroll.set_offset(point(px(0.), px(0.)));
    }

    pub fn scroll_top(&self) {
        self.page_scroll.set_offset(point(px(0.), px(0.)));
    }

    pub fn open_combo(&mut self, id: &str, pos: Point<gpui::Pixels>, cx: &mut Context<Self>) {
        if self.combo_open.as_deref() == Some(id) {
            self.combo_open = None;
        } else {
            self.combo_open = Some(id.to_string());
            self.combo_pos = pos;
        }
        cx.notify();
    }

    pub fn close_combo(&mut self, cx: &mut Context<Self>) {
        if self.combo_open.take().is_some() {
            cx.notify();
        }
    }

    pub fn combo_options(&self, id: &str) -> Vec<String> {
        if id.starts_with("oc-") {
            return crate::presets::oneclick_options(id);
        }
        self.choice_options(id)
    }

    pub fn choice_options(&self, id: &str) -> Vec<String> {
        let Some(t) = self.data.tweaks.iter().find(|t| t.id == id) else {
            return Vec::new();
        };
        let mut options = t.ch.clone();
        let has_default = options.iter().any(|l| l.to_ascii_lowercase().contains("windows default"))
            || t.value_map.values().any(|v| v.eq_ignore_ascii_case("Default"))
            || (!t.default_value.is_empty()
                && t.value_map.values().any(|v| v == &t.default_value));
        if !has_default {
            options.insert(0, "Windows default".to_string());
        }
        options
    }

    pub fn select_choice(&mut self, id: &str, label: String, cx: &mut Context<Self>) {
        if id.starts_with("oc-") {
            crate::presets::oneclick_set(&mut self.oc_picks, id, &label);
            self.combo_open = None;
            cx.notify();
            return;
        }
        let Some(t) = self.data.tweaks.iter().find(|t| t.id == id).cloned() else {
            self.combo_open = None;
            return;
        };
        self.combo_open = None;
        if !self.registry.has_choice(id) {
            self.set_toast(format!("Not native yet: {}", t.n));
            cx.notify();
            return;
        }
        let is_extra_default = label == "Windows default" && !t.ch.contains(&label);
        let result = if is_extra_default {
            self.registry.revert(id)
        } else {
            let raw = t.value_map.get(&label).cloned().unwrap_or_else(|| label.clone());
            self.registry.apply_choice(id, &raw)
        };
        match result {
            Ok(()) => {
                let label = self.registry.current_choice_label(&t);
                self.choices.insert(id.to_string(), label);
            }
            Err(err) => self.set_toast(format!("Failed: {err}")),
        }
        cx.notify();
    }

    pub fn on_search_key(&mut self, event: &KeyDownEvent, _window: &mut Window, cx: &mut Context<Self>) {
        let ks = &event.keystroke;
        if ks.key == "backspace" {
            self.query.pop();
            cx.notify();
        } else if ks.key == "escape" {
            self.query.clear();
            cx.notify();
        } else if let Some(text) = &ks.key_char {
            if !ks.modifiers.control && !ks.modifiers.platform && !text.is_empty() {
                self.query.push_str(text);
                cx.notify();
            }
        }
    }

    pub fn cycle_choice(&mut self, id: &str, cx: &mut Context<Self>) {
        let Some(t) = self.data.tweaks.iter().find(|t| t.id == id).cloned() else {
            return;
        };
        if t.ch.is_empty() {
            self.set_toast(format!("Not native yet: {}", t.n));
            cx.notify();
            return;
        }
        let current = self.choices.get(id).cloned().unwrap_or_default();
        let idx = t.ch.iter().position(|o| o == &current);
        let next_idx = match idx {
            Some(i) => (i + 1) % t.ch.len(),
            None => 0,
        };
        let next = t.ch[next_idx].clone();
        if self.registry.has_choice(id) {
            let raw = t.value_map.get(&next).cloned().unwrap_or_else(|| next.clone());
            match self.registry.apply_choice(id, &raw) {
                Ok(()) => {
                    let label = self.registry.current_choice_label(&t);
                    self.choices.insert(id.to_string(), label);
                }
                Err(err) => self.set_toast(format!("Failed: {err}")),
            }
        } else {
            self.set_toast(format!("Not native yet: {}", t.n));
        }
        cx.notify();
    }

    fn render_combo_popup(&self, cx: &mut Context<Self>) -> Option<gpui::AnyElement> {
        let id = self.combo_open.clone()?;
        let options = self.combo_options(&id);
        if options.is_empty() {
            return None;
        }
        let current = self.choices.get(&id).cloned().unwrap_or_default();
        let pos = self.combo_pos;
        let mut list = div()
            .id("combo-list")
            .flex()
            .flex_col()
            .gap(px(2.))
            .p(px(6.))
            .w(px(270.))
            .max_h(px(320.))
            .overflow_y_scroll()
            .rounded(px(12.))
            .bg(rgb(CARD_HI))
            .border_1()
            .border_color(rgb(LINE))
            .shadow(vec![gpui::BoxShadow::new(px(0.), px(16.), rgba(0x000000AA).into()).blur_radius(px(36.))])
            .occlude();
        for option in options {
            let selected = option == current;
            let id_click = id.clone();
            let opt_click = option.clone();
            let row = div()
                .flex()
                .flex_row()
                .items_center()
                .justify_between()
                .gap(px(8.))
                .min_h(px(34.))
                .w_full()
                .px(px(10.))
                .py(px(6.))
                .rounded(px(8.))
                .text_size(px(13.))
                .text_color(rgb(if selected { WHITE } else { MUTED }))
                .when(selected, |s| s.bg(rgb(FILL)))
                .hover(|s| s.bg(rgb(FILL)).text_color(rgb(WHITE)))
                .child(div().min_w(px(0.)).flex_1().child(option.clone()))
                .children(if selected { Some(icon("check", 14., REDTEXT)) } else { None })
                .id(format!("combo-opt-{}-{}", id, option))
                .on_click(cx.listener(move |this, _, _, cx| {
                    this.select_choice(&id_click, opt_click.clone(), cx);
                }));
            list = list.child(row);
        }
        let popup = anchored()
            .position(point(pos.x - px(90.), pos.y + px(14.)))
            .child(list);
        Some(popup.into_any_element())
    }

    fn render_page_scrollbar(&self, cx: &mut Context<Self>) -> Option<gpui::AnyElement> {
        let bounds = self.page_scroll.bounds();
        let viewport = bounds.size.height.as_f32();
        let max = self.page_scroll.max_offset().y.as_f32();
        if max <= 0.5 || viewport <= 1.0 {
            return None;
        }
        let offset = (-self.page_scroll.offset().y.as_f32()).clamp(0.0, max);
        let left = bounds.origin.x.as_f32() + bounds.size.width.as_f32() - 11.0;
        let top = bounds.origin.y.as_f32() + 4.0;
        let track_h = (viewport - 8.0).max(20.0);
        let thumb_h = (viewport * viewport / (viewport + max)).max(32.0).min(track_h);
        let thumb_top = top + (track_h - thumb_h) * (offset / max);
        let max_for_track = max;
        let track_h_for_click = track_h;
        let top_for_click = top;
        let track = div()
            .absolute()
            .left(px(left))
            .top(px(top))
            .w(px(8.))
            .h(px(track_h))
            .rounded_full()
            .on_mouse_down(
                MouseButton::Left,
                cx.listener(move |this, event: &gpui::MouseDownEvent, _window, cx| {
                    let y = event.position.y.as_f32();
                    let frac = ((y - top_for_click) / track_h_for_click).clamp(0.0, 1.0);
                    this.page_scroll.set_offset(point(px(0.), px(-frac * max_for_track)));
                    cx.notify();
                }),
            )
            .child(
                div()
                    .absolute()
                    .left(px(0.))
                    .top(px(thumb_top - top))
                    .w(px(8.))
                    .h(px(thumb_h))
                    .rounded_full()
                    .bg(rgb(OFF))
                    .hover(|s| s.bg(rgb(MUTED)))
                    .on_mouse_down(
                        MouseButton::Left,
                        cx.listener(move |this, event: &gpui::MouseDownEvent, _window, cx| {
                            let current = (-this.page_scroll.offset().y.as_f32()).clamp(0.0, max_for_track);
                            this.scroll_drag = Some((event.position.y.as_f32(), current));
                            cx.notify();
                        }),
                    ),
            );
        Some(track.into_any_element())
    }

    fn nav_button(&self, label: &'static str, icon_name: &'static str, cx: &mut Context<Self>) -> gpui::Stateful<gpui::Div> {
        let active = self.page == label;
        let text_color = if active { WHITE } else { MUTED };
        let base = div()
            .relative()
            .flex()
            .flex_row()
            .items_center()
            .gap(px(12.))
            .h(px(38.))
            .w_full()
            .px(px(14.))
            .rounded(px(10.))
            .text_color(rgb(text_color))
            .child(icon(icon_name, 18., text_color))
            .child(txt(label, 14., text_color).font_weight(FontWeight::MEDIUM));
        let button = if active {
            base
        } else {
            base.hover(|style| style.bg(rgb(0x17171B)).text_color(rgb(WHITE)))
        };
        button.id(format!("nav-{label}")).on_click(cx.listener(move |this, _, _, cx| {
            this.go(label);
            cx.notify();
        }))
    }

    fn window_button(
        &self,
        symbol: &'static str,
        close: bool,
        id: &'static str,
        _cx: &mut Context<Self>,
    ) -> gpui::Stateful<gpui::Div> {
        let mut button = div()
            .flex()
            .items_center()
            .justify_center()
            .w(px(46.))
            .h(px(41.))
            .text_size(px(14.))
            .text_color(rgb(WHITE))
            .child(symbol);
        button = if close {
            button.hover(|style| style.bg(rgb(RED)))
        } else {
            button.hover(|style| style.bg(rgb(RAISED)))
        };
        let area = match id {
            "win-min" => WindowControlArea::Min,
            "win-max" => WindowControlArea::Max,
            _ => WindowControlArea::Close,
        };
        button.id(id).window_control_area(area)
    }

    fn render_account_menu(&self, _cx: &mut Context<Self>) -> gpui::Div {
        let item = |label: &'static str, target: &'static str| {
            div()
                .flex()
                .items_center()
                .h(px(38.))
                .px(px(12.))
                .rounded(px(9.))
                .text_size(px(13.))
                .text_color(rgb(WHITE))
                .hover(|style| style.bg(rgb(FILL)))
                .child(label)
                .id(format!("acct-{target}"))
                .on_click(move |_, _, _| {
                    let _ = account::open(target);
                })
        };
        div()
            .absolute()
            .left(px(22.))
            .top(px(183.))
            .w(px(228.))
            .p(px(6.))
            .flex()
            .flex_col()
            .gap(px(2.))
            .rounded(px(14.))
            .bg(rgb(CARD_HI))
            .border_1()
            .border_color(rgb(LINE))
            .shadow(vec![gpui::BoxShadow::new(px(0.), px(18.), rgba(0x00000099).into()).blur_radius(px(40.))])
            .child(item("Account settings", "settings"))
            .child(item("Open user folder", "folder"))
    }
}

impl Render for AkariosApp {
    fn render(&mut self, _window: &mut Window, cx: &mut Context<Self>) -> impl IntoElement {
        let page = match self.page.as_str() {
            "Optimize" => self.render_optimize(cx),
            "Quick toggles" => self.render_quick(cx),
            "Downloads" => self.render_downloads(cx),
            "Install AkariOS" => self.render_install(cx),
            "Install USB" => self.render_usb(cx),
            "ISO Builder" => self.render_iso(cx),
            "Settings" => self.render_settings(cx),
            _ => self.render_dashboard(cx),
        };

        let titlebar = div()
            .flex()
            .flex_row()
            .items_center()
            .justify_between()
            .h(px(42.))
            .w_full()
            .flex_none()
            .child(
                div()
                    .flex()
                    .flex_row()
                    .items_center()
                    .flex_1()
                    .h_full()
                    .pl(px(16.))
                    .id("titlebar-drag")
                    .window_control_area(WindowControlArea::Drag)
                    .child(
                        div()
                            .flex()
                            .flex_row()
                            .items_center()
                            .gap(px(8.))
                            .child(img("akari-logo-dark.png").size(px(22.)).object_fit(ObjectFit::Contain))
                            .child(txt("Akari", 14., WHITE).font_weight(FontWeight::BOLD))
                            .child(txt("OS", 14., REDTEXT).font_weight(FontWeight::BOLD)),
                    ),
            )
            .child(
                div()
                    .flex()
                    .flex_row()
                    .flex_none()
                    .child(self.window_button("\u{2013}", false, "win-min", cx))
                    .child(self.window_button("\u{25a1}", false, "win-max", cx))
                    .child(self.window_button("\u{2715}", true, "win-close", cx)),
            );

        let account_card = div()
            .flex()
            .flex_col()
            .items_center()
            .gap(px(6.))
            .w_full()
            .pt(px(18.))
            .pb(px(12.))
            .px(px(10.))
            .child(account_avatar(&self.account_name, self.avatar_path.as_ref()))
            .child(
                txt(self.account_name.clone(), 14., WHITE)
                    .font_weight(FontWeight::SEMIBOLD)
                    .max_w_full()
                    .truncate()
                    .hover(|style| style.text_color(rgb(REDTEXT))),
            )
            .id("account-card")
            .on_click(cx.listener(|this, _, _, cx| {
                this.account_menu = !this.account_menu;
                cx.notify();
            }));

        let nav_group = |title: &'static str| {
            txt(title, 11., DIM)
                .font_weight(FontWeight::SEMIBOLD)
                .h(px(26.))
                .pt(px(8.))
                .px(px(12.))
        };
        let (from_y, to_y) = (self.pill_from, page_y(&self.page));
        let pill = div()
            .absolute()
            .left_0()
            .right_0()
            .h(px(38.))
            .rounded(px(10.))
            .bg(gpui::linear_gradient(
                90.,
                gpui::linear_color_stop(rgb(FILL), 0.),
                gpui::linear_color_stop(rgb(0x8E0F1C), 1.),
            ))
            .shadow(vec![gpui::BoxShadow::new(px(0.), px(6.), rgba(0xE11D2E66).into()).blur_radius(px(22.))])
            .with_animation(
                format!("nav-pill-{}", self.pill_serial),
                Animation::new(Duration::from_millis(420)).with_easing(crate::widgets::ease_spring),
                move |el, delta| el.top(px(from_y + (to_y - from_y) * delta)),
            )
            .into_any_element();
        let nav = div()
            .relative()
            .flex()
            .flex_col()
            .gap(px(4.))
            .w_full()
            .child(pill)
            .child(nav_group("Home"))
            .child(self.nav_button("Dashboard", "house", cx))
            .child(nav_group("Tweaks"))
            .child(self.nav_button("Install AkariOS", "zap", cx))
            .child(self.nav_button("Optimize", "sliders_horizontal", cx))
            .child(self.nav_button("Quick toggles", "power", cx))
            .child(nav_group("Tools"))
            .child(self.nav_button("Downloads", "download", cx))
            .child(self.nav_button("Install USB", "usb", cx))
            .child(self.nav_button("ISO Builder", "disc_3", cx))
            .child(nav_group("App"))
            .child(self.nav_button("Settings", "settings", cx));

        let restore = div()
            .mt_auto()
            .p(px(12.))
            .rounded(px(12.))
            .border_1()
            .border_color(rgb(LINE))
            .flex()
            .flex_col()
            .gap(px(2.))
            .child(txt("Restore point", 12., MUTED))
            .child(txt(self.restore_status.clone(), 12., WHITE).font_weight(FontWeight::BOLD));

        let sidebar = div()
            .flex()
            .flex_col()
            .gap(px(14.))
            .flex_none()
            .w(px(248.))
            .ml(px(12.))
            .mb(px(12.))
            .px(px(10.))
            .py(px(14.))
            .rounded(px(20.))
            .overflow_hidden()
            .border_1()
            .border_color(rgb(LINE))
            .bg(rgba(0x111114D9))
            .child(account_card)
            .child(nav)
            .child(restore);

        let animated_page = div()
            .w_full()
            .child(page)
            .with_animation(
                format!("page-{}", self.page),
                Animation::new(Duration::from_millis(500)).with_easing(ease_out),
                |el, delta| el.opacity(delta).mt(px(16. * (1.0 - delta))),
            );
        let page_scroll = self.page_scroll.clone();
        let content = div()
            .id("page-scroll")
            .flex()
            .flex_col()
            .flex_1()
            .min_w(px(0.))
            .min_h(px(0.))
            .h_full()
            .overflow_y_scroll()
            .track_scroll(&page_scroll)
            .on_scroll(cx.listener(|_this, _event, _window, cx| cx.notify()))
            .child(div().flex().flex_col().w_full().px(px(32.)).pt(px(28.)).pb(px(44.)).child(animated_page));

        let shell = div()
            .flex()
            .flex_row()
            .flex_1()
            .min_h(px(0.))
            .child(sidebar)
            .child(content);

        let mut root = div()
            .relative()
            .flex()
            .flex_col()
            .size_full()
            .bg(rgb(BG))
            .font_family(FONT_TEXT)
            .text_size(px(14.))
            .text_color(rgb(WHITE))
            .overflow_hidden()
            .child(
                div()
                    .absolute()
                    .right(px(-260.))
                    .top(px(-340.))
                    .child(glow_layers(780., RED, 0x04, 12)),
            )
            .child(
                div()
                    .absolute()
                    .left(px(-240.))
                    .bottom(px(-380.))
                    .child(glow_layers(700., RED, 0x03, 12)),
            )
            .child(titlebar)
            .child(shell);
        if self.combo_open.is_some() {
            root = root.child(
                div()
                    .absolute()
                    .inset_0()
                    .occlude()
                    .on_mouse_down(
                        MouseButton::Left,
                        cx.listener(|this, _, _, cx| {
                            this.combo_open = None;
                            cx.notify();
                        }),
                    ),
            );
        }
        if let Some(popup) = self.render_combo_popup(cx) {
            root = root.child(popup);
        }
        if let Some(scrollbar) = self.render_page_scrollbar(cx) {
            root = root.child(scrollbar);
        }
        if self.scroll_drag.is_some() {
            root = root.child(
                div()
                    .absolute()
                    .inset_0()
                    .occlude()
                    .on_mouse_move(cx.listener(|this, event: &gpui::MouseMoveEvent, _window, cx| {
                        if let Some((start_y, start_off)) = this.scroll_drag {
                            let max = this.page_scroll.max_offset().y.as_f32().max(0.0);
                            let viewport = this.page_scroll.bounds().size.height.as_f32();
                            let track_h = (viewport - 8.0).max(20.0);
                            let thumb_h = (viewport * viewport / (viewport + max).max(1.0)).max(32.0);
                            let ratio = max / (track_h - thumb_h).max(1.0);
                            let new_off = (start_off + (event.position.y.as_f32() - start_y) * ratio).clamp(0.0, max);
                            this.page_scroll.set_offset(point(px(0.), px(-new_off)));
                        }
                        cx.notify();
                    }))
                    .on_mouse_up(
                        MouseButton::Left,
                        cx.listener(|this, _, _, cx| {
                            this.scroll_drag = None;
                            cx.notify();
                        }),
                    ),
            );
        }
        if self.account_menu {
            root = root.child(self.render_account_menu(cx));
        }
        if !self.toast.is_empty() {
            root = root.child(
                div()
                    .absolute()
                    .right(px(20.))
                    .bottom(px(20.))
                    .px(px(16.))
                    .py(px(12.))
                    .rounded(px(12.))
                    .bg(rgb(RAISED))
                    .border_1()
                    .border_color(rgb(RED))
                    .shadow(vec![gpui::BoxShadow::new(px(0.), px(14.), rgba(0x00000099).into()).blur_radius(px(34.))])
                    .with_animation(
                        format!("toast-{}", self.toast_serial),
                        Animation::new(Duration::from_millis(450)).with_easing(ease_spring),
                        |el, delta| el.opacity(delta).mr(px(60. * (1. - delta))),
                    )
                    .child(txt(self.toast.clone(), 14., WHITE)),
            );
        }
        root
    }
}

pub fn page_y(page: &str) -> f32 {
    match page {
        "Dashboard" => 30.0,
        "Install AkariOS" => 102.0,
        "Optimize" => 144.0,
        "Quick toggles" => 186.0,
        "Downloads" => 258.0,
        "Install USB" => 300.0,
        "ISO Builder" => 342.0,
        _ => 414.0,
    }
}

struct Assets {
    base: std::path::PathBuf,
}

impl AssetSource for Assets {
    fn load(&self, path: &str) -> anyhow::Result<Option<Cow<'static, [u8]>>> {
        let p = std::path::Path::new(path);
        let full = if p.is_absolute() { p.to_path_buf() } else { self.base.join(p) };
        std::fs::read(full)
            .map(|data| Some(Cow::Owned(data)))
            .map_err(|e| e.into())
    }

    fn list(&self, path: &str) -> anyhow::Result<Vec<SharedString>> {
        let p = std::path::Path::new(path);
        let full = if p.is_absolute() { p.to_path_buf() } else { self.base.join(p) };
        std::fs::read_dir(full)
            .map(|entries| {
                entries
                    .filter_map(|e| e.ok().and_then(|e| e.file_name().into_string().ok()).map(SharedString::from))
                    .collect()
            })
            .map_err(|e| e.into())
    }
}

fn application() -> gpui::Application {
    let platform = gpui_platform_windows::WindowsPlatform::new(false).expect("failed to initialize Windows platform");
    gpui::Application::with_platform(std::rc::Rc::new(platform))
}

fn main() {
    std::panic::set_hook(Box::new(|info| {
        crate::reg_util::log_line(&format!("PANIC: {info}"));
    }));
    if std::env::args().any(|a| a == "--timer-service") {
        system::run_timer_service();
        return;
    }
    let args: Vec<String> = std::env::args().collect();
    if let Some(pos) = args.iter().position(|a| a == "--trusted-write") {
        if pos + 2 < args.len() {
            trusted::run_trusted_helper(&args[pos + 1], &args[pos + 2]);
        }
        return;
    }
    if args.iter().any(|a| a == "--resume" || a == "-Resume") {
        run_phases::resume_main();
        return;
    }
    application()
        .with_assets(Assets {
            base: std::path::PathBuf::from(env!("CARGO_MANIFEST_DIR")).join("assets"),
        })
        .run(|cx: &mut App| {
        let fonts = vec![
            Cow::Borrowed(include_bytes!("../assets/fonts/Inter-Regular.ttf").as_slice()),
            Cow::Borrowed(include_bytes!("../assets/fonts/Inter-Medium.ttf").as_slice()),
            Cow::Borrowed(include_bytes!("../assets/fonts/Inter-SemiBold.ttf").as_slice()),
            Cow::Borrowed(include_bytes!("../assets/fonts/Inter-Bold.ttf").as_slice()),
            Cow::Borrowed(include_bytes!("../assets/fonts/SpaceGrotesk-Medium.ttf").as_slice()),
            Cow::Borrowed(include_bytes!("../assets/fonts/SpaceGrotesk-SemiBold.ttf").as_slice()),
            Cow::Borrowed(include_bytes!("../assets/fonts/SpaceGrotesk-Bold.ttf").as_slice()),
        ];
        cx.text_system().add_fonts(fonts).expect("failed to load bundled fonts");
        let bounds = Bounds::centered(None, size(px(1280.), px(800.)), cx);
        cx.open_window(
            WindowOptions {
                window_bounds: Some(WindowBounds::Windowed(bounds)),
                window_min_size: Some(size(px(1100.), px(720.))),
                titlebar: Some(gpui::TitlebarOptions {
                    title: Some("AkariOS".into()),
                    appears_transparent: true,
                    ..Default::default()
                }),
                ..Default::default()
            },
            |_, cx| cx.new(AkariosApp::new),
        )
        .detach_and_log_err(cx);
        cx.activate(true);
    });
}

mod app_settings;
mod native_customize;
mod reg_util;