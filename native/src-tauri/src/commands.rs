use crate::bridge::Bridge;
use serde_json::{json, Value};
use std::collections::HashSet;
use std::sync::Mutex;
use tauri::{AppHandle, Emitter, State};

pub struct CatalogState {
    pub bridge: Bridge,
    pub ids: Option<HashSet<String>>,
}

impl CatalogState {
    pub fn new() -> Self {
        Self {
            bridge: Bridge::new(),
            ids: None,
        }
    }
}

pub struct CatalogBridge(pub Mutex<CatalogState>);
pub struct SystemBridge(pub Mutex<Bridge>);

fn cache_ids(state: &mut CatalogState, response: &Value) {
    let mut set = HashSet::new();
    if let Some(items) = response
        .pointer("/data/tweaks")
        .and_then(|value| value.as_array())
    {
        for item in items {
            if let Some(id) = item.get("id").and_then(|value| value.as_str()) {
                set.insert(id.to_string());
            }
        }
    }
    state.ids = Some(set);
}

fn ensure_ids(state: &mut CatalogState) -> Result<(), String> {
    if state.ids.is_some() {
        return Ok(());
    }
    let response = state.bridge.request("catalog", json!({}))?;
    if response.get("ok").and_then(|value| value.as_bool()) != Some(true) {
        return Err(response
            .get("error")
            .and_then(|value| value.as_str())
            .unwrap_or("catalog request failed")
            .to_string());
    }
    cache_ids(state, &response);
    Ok(())
}

#[tauri::command]
pub fn get_catalog(state: State<'_, CatalogBridge>) -> Result<Value, String> {
    let mut guard = state.0.lock().map_err(|error| error.to_string())?;
    let response = guard.bridge.request("catalog", json!({}))?;
    cache_ids(&mut guard, &response);
    Ok(response)
}

#[tauri::command]
pub fn get_state(ids: Option<Vec<String>>, state: State<'_, CatalogBridge>) -> Result<Value, String> {
    let mut guard = state.0.lock().map_err(|error| error.to_string())?;
    let extra = match ids {
        Some(values) => json!({ "ids": values }),
        None => json!({}),
    };
    guard.bridge.request("state", extra)
}

fn emit_line(app: &AppHandle, line: &str) {
    let _ = app.emit("bridge-log", line.to_string());
}

fn run_change(
    cmd: &str,
    ids: Vec<String>,
    value: Option<Value>,
    app: AppHandle,
    state: State<'_, CatalogBridge>,
) -> Result<Value, String> {
    if ids.is_empty() {
        return Err("no Tweak ids given".into());
    }
    let mut guard = state.0.lock().map_err(|error| error.to_string())?;
    ensure_ids(&mut guard)?;
    let known = guard.ids.as_ref().cloned().unwrap_or_default();
    for id in &ids {
        if !known.contains(id) {
            return Err(format!("unknown Tweak id '{id}'"));
        }
    }
    let mut extra = json!({ "ids": ids });
    if cmd == "apply" {
        if let Some(value) = value {
            extra["value"] = value;
        }
    }
    let mut emit = |line: &str| emit_line(&app, line);
    guard.bridge.request_emit(cmd, extra, &mut emit)
}

#[tauri::command]
pub fn apply(
    ids: Vec<String>,
    value: Option<Value>,
    app: AppHandle,
    state: State<'_, CatalogBridge>,
) -> Result<Value, String> {
    run_change("apply", ids, value, app, state)
}

#[tauri::command]
pub fn revert(
    ids: Vec<String>,
    app: AppHandle,
    state: State<'_, CatalogBridge>,
) -> Result<Value, String> {
    run_change("revert", ids, None, app, state)
}

#[tauri::command]
pub fn restore_point(
    app: AppHandle,
    state: State<'_, SystemBridge>,
) -> Result<Value, String> {
    let mut bridge = state.0.lock().map_err(|error| error.to_string())?;
    let mut emit = |line: &str| emit_line(&app, line);
    bridge.request_emit("restorepoint", json!({}), &mut emit)
}
