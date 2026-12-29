use serde::Deserialize;
use std::collections::HashMap;

#[derive(Clone)]
pub struct TweakData {
    pub id: String,
    pub n: String,
    pub s: String,
    pub c: String,
    pub k: String,
    pub r: String,
    pub d: String,
    pub ch: Vec<String>,
    pub value_map: HashMap<String, String>,
    pub default_value: String,
    pub akarios: bool,
}

#[derive(Deserialize)]
struct CatalogChoice {
    value: String,
    #[serde(default)]
    label: String,
}

#[derive(Deserialize)]
struct CatalogTweak {
    id: String,
    name: String,
    #[serde(default)]
    description: String,
    section: String,
    category: String,
    kind: String,
    #[serde(default)]
    risk: String,
    #[serde(default)]
    akarios: bool,
    #[serde(default)]
    choices: Vec<CatalogChoice>,
    #[serde(default)]
    default: String,
}

#[derive(Deserialize)]
struct CatalogFile {
    tweaks: Vec<CatalogTweak>,
}

#[derive(Deserialize)]
struct UiFile {
    #[serde(default)]
    quick: Vec<(String, Vec<String>)>,
}

#[derive(Clone)]
pub struct AppData {
    pub id: String,
    pub name: String,
    pub description: String,
    pub kind: String,
    pub category: String,
    pub risk: String,
    pub akarios: bool,
    pub confirm: String,
}

pub struct DataFile {
    pub tweaks: Vec<TweakData>,
    pub apps: Vec<AppData>,
    pub quick: Vec<(String, Vec<String>)>,
}

pub fn load() -> DataFile {
    let catalog: CatalogFile =
        serde_json::from_str(include_str!("../data/catalog.json")).expect("data/catalog.json is not valid JSON");
    let ui: UiFile =
        serde_json::from_str(include_str!("../data/ui.json")).expect("data/ui.json is not valid JSON");
    let mut tweaks = Vec::new();
    for t in catalog.tweaks {
        if matches!(t.section.as_str(), "Apps" | "OneClick") {
            continue;
        }
        let mut labels = Vec::new();
        let mut value_map = HashMap::new();
        for c in t.choices {
            let label = if c.label.trim().is_empty() { c.value.clone() } else { c.label.clone() };
            if !labels.contains(&label) {
                labels.push(label.clone());
            }
            value_map.insert(label, c.value);
        }
        tweaks.push(TweakData {
            id: t.id,
            n: t.name,
            s: t.section,
            c: t.category,
            k: t.kind,
            r: if t.risk.is_empty() { "Safe".into() } else { t.risk },
            d: t.description,
            ch: labels,
            value_map,
            default_value: t.default,
            akarios: t.akarios,
        });
    }
    DataFile {
        tweaks,
        apps: crate::apps::ui_entries(),
        quick: ui.quick,
    }
}


use std::sync::OnceLock;

#[derive(Deserialize, Clone)]
pub struct CatalogMeta {
    pub id: String,
    #[serde(default)]
    pub name: String,
    #[serde(default)]
    pub kind: String,
    #[serde(default)]
    pub section: String,
    #[serde(default)]
    pub category: String,
    #[serde(default, rename = "safeMode")]
    pub safe_mode: bool,
    #[serde(default)]
    pub reboot: bool,
    #[serde(default, rename = "needsReboot")]
    pub needs_reboot: bool,
    #[serde(default)]
    pub recommended: String,
    #[serde(default)]
    pub explorer: bool,
    #[serde(default)]
    pub requires: Vec<String>,
}

#[derive(Deserialize)]
struct CatalogMetaFile {
    tweaks: Vec<CatalogMeta>,
}

pub fn meta_map() -> &'static HashMap<String, CatalogMeta> {
    static MAP: OnceLock<HashMap<String, CatalogMeta>> = OnceLock::new();
    MAP.get_or_init(|| {
        let file: CatalogMetaFile =
            serde_json::from_str(include_str!("../data/catalog.json")).expect("catalog.json valid");
        file.tweaks.into_iter().map(|t| (t.id.clone(), t)).collect()
    })
}

pub fn meta(id: &str) -> Option<&'static CatalogMeta> {
    meta_map().get(id)
}

pub fn recommended_raw(id: &str) -> Option<String> {
    meta(id).map(|m| m.recommended.clone()).filter(|r| !r.is_empty())
}
