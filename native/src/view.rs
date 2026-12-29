use crate::data::{DataFile, TweakData};
use crate::{AppState, AppWindow, AppRow, ChipItem, QuickGroup, QuickRow, TweakRow};
use slint::{ModelRc, VecModel};
use std::collections::HashSet;

pub fn vec_model<T: Clone + 'static>(items: Vec<T>) -> ModelRc<T> {
    ModelRc::new(VecModel::from(items))
}

pub fn option_list(t: &TweakData) -> Vec<String> {
    let mut options = vec!["Windows default".to_string()];
    if t.ch.is_empty() {
        options.push("AkariOS".to_string());
    } else {
        options.extend(t.ch.iter().cloned());
    }
    options
}

pub fn refresh_optimize(ui: &AppWindow, state: &mut AppState) {
    const SECTIONS: [&str; 5] = ["Optimize", "Customize", "Hardware", "Advanced", "Tools"];
    if !SECTIONS.contains(&state.section.as_str()) {
        state.section = "Optimize".into();
    }
    let mut cats: Vec<String> = Vec::new();
    for t in &state.data.tweaks {
        if t.s == state.section && !cats.contains(&t.c) {
            cats.push(t.c.clone());
        }
    }
    if !cats.contains(&state.category) {
        state.category = cats.first().cloned().unwrap_or_default();
    }
    ui.set_sections(vec_model(
        SECTIONS
            .iter()
            .map(|s| ChipItem {
                text: (*s).into(),
                active: *s == state.section,
            })
            .collect(),
    ));
    ui.set_categories(vec_model(
        cats.iter()
            .map(|c| ChipItem {
                text: c.as_str().into(),
                active: *c == state.category,
            })
            .collect(),
    ));

    let query = state.query.trim().to_lowercase();
    let mut rows: Vec<TweakRow> = Vec::new();
    for t in &state.data.tweaks {
        let hit = if query.is_empty() {
            t.s == state.section && t.c == state.category
        } else {
            format!("{} {}", t.n, t.d).to_lowercase().contains(&query)
        };
        if !hit || rows.len() >= 60 {
            continue;
        }
        let kind = match t.k.as_str() {
            "Choice" => 1,
            "Action" => 2,
            _ => 0,
        };
        let checked = *state.toggles.get(&t.id).unwrap_or(&false);
        let choice = state
            .choices
            .get(&t.id)
            .cloned()
            .unwrap_or_else(|| "Windows default".to_string());
        rows.push(TweakRow {
            id: t.id.as_str().into(),
            name: t.n.as_str().into(),
            description: t.d.as_str().into(),
            kind,
            risk: t.r.as_str().into(),
            checked,
            choice: choice.as_str().into(),
        });
    }
    ui.set_tweak_count(rows.len() as i32);
    ui.set_tweaks(vec_model(rows));
}

pub fn refresh_quick(ui: &AppWindow, state: &AppState) {
    let mut groups: Vec<QuickGroup> = Vec::new();
    for (name, ids) in &state.data.quick {
        let mut rows: Vec<QuickRow> = Vec::new();
        for id in ids {
            if let Some(t) = state.data.tweaks.iter().find(|t| &t.id == id) {
                rows.push(QuickRow {
                    id: t.id.as_str().into(),
                    name: t.n.as_str().into(),
                    description: t.d.as_str().into(),
                    checked: *state.toggles.get(&t.id).unwrap_or(&false),
                });
            }
        }
        groups.push(QuickGroup {
            name: name.as_str().into(),
            rows: vec_model(rows),
        });
    }
    ui.set_quick_groups(vec_model(groups));
}

fn download_types(data: &DataFile) -> Vec<String> {
    let mut types = vec!["All".to_string(), "Remove".to_string()];
    let mut seen: HashSet<String> = HashSet::new();
    for (_, _, kind, cat) in &data.apps {
        if kind == "Install" && seen.insert(cat.clone()) {
            types.push(cat.clone());
        }
    }
    types
}

pub fn refresh_downloads(ui: &AppWindow, state: &mut AppState) {
    let types = download_types(&state.data);
    if !types.contains(&state.download_type) {
        state.download_type = "All".into();
    }
    ui.set_download_types(vec_model(
        types
            .iter()
            .map(|t| ChipItem {
                text: t.as_str().into(),
                active: *t == state.download_type,
            })
            .collect(),
    ));
    let mut rows: Vec<AppRow> = Vec::new();
    for (id, name, kind, category) in &state.data.apps {
        let keep = match state.download_type.as_str() {
            "All" => kind == "Install",
            "Remove" => kind == "Remove",
            other => kind == "Install" && category == other,
        };
        if !keep {
            continue;
        }
        rows.push(AppRow {
            id: id.as_str().into(),
            name: name.as_str().into(),
            category: category.as_str().into(),
            kind: kind.as_str().into(),
            checked: state.selected.contains(id),
        });
    }
    ui.set_picked_count(state.selected.len() as i32);
    ui.set_apps(vec_model(rows));
}

pub fn refresh_all(ui: &AppWindow, state: &mut AppState) {
    refresh_optimize(ui, state);
    refresh_quick(ui, state);
    refresh_downloads(ui, state);
}
