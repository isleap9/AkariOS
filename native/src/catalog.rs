// The catalogue exported from src/UI/*.psd1 and src/Tweaks/**/*.ps1 by tools/export-catalog.ps1.
// It is the same snapshot the PowerShell app loads at runtime: every one-file Tweak's metadata,
// the Sections and Categories, the setting groups and the Quick toggles.
use serde::Deserialize;
use std::collections::HashMap;

#[derive(Debug, Deserialize)]
pub struct Catalog {
    pub version: String,
    pub sections: Vec<Section>,
    pub categories: Vec<CategoryRow>,
    #[serde(rename = "settingGroups")]
    pub setting_groups: Vec<SettingGroup>,
    #[serde(rename = "quickGroups")]
    pub quick_groups: Vec<QuickGroup>,
    pub tweaks: Vec<Tweak>,
}

#[derive(Debug, Deserialize, Clone)]
pub struct Section {
    pub section: String,
    pub header: String,
    pub icon: String,
    pub count: usize,
    pub categories: Vec<String>,
}

#[derive(Debug, Deserialize, Clone)]
pub struct CategoryRow {
    pub section: String,
    pub category: String,
    pub group: String,
    pub line: String,
    pub icon: String,
}

#[derive(Debug, Deserialize, Clone)]
pub struct SettingGroup {
    pub page: String,
    pub name: String,
    pub tweaks: Vec<String>,
}

#[derive(Debug, Deserialize, Clone)]
pub struct QuickGroup {
    pub name: String,
    pub icon: String,
    pub column: i32,
    pub tweaks: Vec<String>,
}

#[derive(Debug, Deserialize, Clone)]
#[allow(dead_code)]
pub struct Tweak {
    pub id: String,
    pub name: String,
    pub description: String,
    pub section: String,
    pub category: String,
    pub kind: String,
    pub risk: String,
    pub akarios: bool,
    pub guided: bool,
    #[serde(default)]
    pub requires: Vec<String>,
    #[serde(default)]
    pub choices: Vec<Choice>,
    #[serde(default)]
    pub default: String,
    #[serde(default)]
    pub recommended: String,
    #[serde(default)]
    pub button: String,
    #[serde(default, rename = "appType")]
    pub app_type: String,
    #[serde(default, rename = "safeMode")]
    pub safe_mode: bool,
    #[serde(default)]
    pub reboot: bool,
}

#[derive(Debug, Deserialize, Clone)]
pub struct Choice {
    pub value: String,
    pub label: String,
}

/// The catalogue's Sections in the sidebar order (Optimize › Customize › Hardware › Advanced › Tools;
/// Apps and OneClick are data sections, not catalogue pages).
pub const CATALOGUE_SECTIONS: &[&str] = &["Optimize", "Customize", "Hardware", "Advanced", "Tools"];

impl Catalog {
    pub fn load() -> Self {
        serde_json::from_str(include_str!("../data/catalog.json"))
            .expect("data/catalog.json is not valid (run tools/export-catalog.ps1)")
    }

    /// id -> index into `tweaks`.
    pub fn index(&self) -> HashMap<String, usize> {
        self.tweaks
            .iter()
            .enumerate()
            .map(|(i, t)| (t.id.clone(), i))
            .collect()
    }

    /// "Section/Category" -> indices of its Tweaks, in file order.
    pub fn page_map(&self) -> HashMap<String, Vec<usize>> {
        let mut map: HashMap<String, Vec<usize>> = HashMap::new();
        for (i, t) in self.tweaks.iter().enumerate() {
            map.entry(format!("{}/{}", t.section, t.category))
                .or_default()
                .push(i);
        }
        map
    }

    pub fn section(&self, section: &str) -> Option<&Section> {
        self.sections.iter().find(|s| s.section == section)
    }

    pub fn section_header(&self, section: &str) -> String {
        self.section(section)
            .map(|s| s.header.clone())
            .unwrap_or_else(|| section.to_string())
    }

    pub fn section_icon(&self, section: &str) -> String {
        self.section(section)
            .map(|s| s.icon.clone())
            .unwrap_or_else(|| "settings".to_string())
    }

    /// A Category's icon name: Cards.ps1's $AkariCategoryGlyphs, else 'settings'.
    pub fn category_icon(&self, category: &str) -> String {
        self.categories
            .iter()
            .find(|c| c.category == category)
            .map(|c| c.icon.clone())
            .unwrap_or_else(|| "settings".to_string())
    }

    /// The catalogue's Tweaks: one-file Toggles, Choices and Actions outside Apps and OneClick.
    pub fn is_catalogue_tweak(t: &Tweak) -> bool {
        t.section != "Apps" && t.section != "OneClick"
    }

    pub fn catalogue_count(&self) -> usize {
        self.tweaks
            .iter()
            .filter(|t| Self::is_catalogue_tweak(t))
            .count()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn catalog_loads_and_has_the_powershell_sections() {
        let c = Catalog::load();
        assert_eq!(c.version, "2.2.0");
        for s in CATALOGUE_SECTIONS {
            assert!(c.section(s).is_some(), "missing section {s}");
        }
        assert!(c.catalogue_count() > 400);
        assert!(!c.quick_groups.is_empty());
        assert!(!c.setting_groups.is_empty());
    }

    #[test]
    fn every_quick_toggle_exists_and_is_a_toggle() {
        let c = Catalog::load();
        let idx = c.index();
        for g in &c.quick_groups {
            for id in &g.tweaks {
                let i = idx
                    .get(id)
                    .unwrap_or_else(|| panic!("quick toggle {id} missing"));
                assert_eq!(c.tweaks[*i].kind, "Toggle", "{id} is not a Toggle");
            }
        }
    }

    #[test]
    fn every_setting_group_names_existing_tweaks() {
        let c = Catalog::load();
        let idx = c.index();
        for g in &c.setting_groups {
            for id in &g.tweaks {
                assert!(
                    idx.contains_key(id),
                    "group {} names unknown tweak {id}",
                    g.name
                );
            }
        }
    }

    #[test]
    fn choice_tweaks_have_choices_and_labels() {
        let c = Catalog::load();
        for t in c.tweaks.iter().filter(|t| t.kind == "Choice") {
            assert!(!t.choices.is_empty(), "{} has no choices", t.id);
            assert!(
                t.choices
                    .iter()
                    .all(|ch| !ch.value.is_empty() && !ch.label.is_empty()),
                "{} has an unnamed choice",
                t.id
            );
        }
    }
}
