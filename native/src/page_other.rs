use gpui::prelude::*;
use gpui::{AnyElement, Context, FontWeight, div, px, relative, rgb};
use std::time::Duration;

use crate::theme::*;
use crate::widgets::*;
use crate::AkariosApp;

impl AkariosApp {
    pub fn render_quick(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let groups: Vec<(String, Vec<String>)> = self
            .data
            .quick
            .iter()
            .map(|(name, ids)| {
                let rows = ids
                    .iter()
                    .filter(|id| self.data.tweaks.iter().any(|t| &t.id == *id))
                    .map(|id| id.clone())
                    .collect();
                (name.clone(), rows)
            })
            .collect();
        let mut wrap = div().flex().flex_row().flex_wrap().gap(px(16.)).w_full();
        for (name, ids) in groups {
            let mut card_el = card().w(px(308.)).child(txt(name.clone(), 15., WHITE).font_weight(FontWeight::SEMIBOLD));
            for id in ids {
                if let Some(t) = self.data.tweaks.iter().find(|t| t.id == id) {
                    let checked = *self.toggles.get(&id).unwrap_or(&false);
                    let id_for_click = id.clone();
                    let control = match t.k.as_str() {
                        "Choice" => {
                            let current = self
                                .choices
                                .get(&id)
                                .cloned()
                                .unwrap_or_else(|| "Windows default".into());
                            let open = self.combo_open.as_deref() == Some(id.as_str());
                            combo_field(current, open)
                                .id(format!("quick-choice-{id}"))
                                .on_click(cx.listener(move |this, event: &gpui::ClickEvent, _, cx| {
                                    let pos = event.position();
                                    this.open_combo(&id_for_click, pos, cx);
                                }))
                        }
                        "Action" => {
                            btn("Run", true, true)
                                .id(format!("quick-run-{id}"))
                                .on_click(cx.listener(move |this, _, _, cx| {
                                    this.request_action(id_for_click.clone(), cx);
                                }))
                        }
                        _ => switch(&id, checked)
                            .id(format!("quick-{id}"))
                            .on_click(cx.listener(move |this, _, _, cx| {
                                let current = *this.toggles.get(&id_for_click).unwrap_or(&false);
                                this.request_toggle(id_for_click.clone(), !current, cx);
                            })),
                    };
                    card_el = card_el.child(
                        div()
                            .flex()
                            .flex_row()
                            .items_center()
                            .justify_between()
                            .gap(px(12.))
                            .w_full()
                            .child(txt(t.n.clone(), 14., WHITE).flex_1().min_w(px(0.)))
                            .child(control),
                    );
                }
            }
            wrap = wrap.child(card_el);
        }
        page_column("quick-page", hero_split("power", "Quick", "toggles", "The switches you use most"))
            .child(wrap)
            .into_any_element()
    }

    pub fn render_downloads(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let mut types: Vec<String> = vec!["Install".into()];
        for a in &self.data.apps {
            if a.kind == "app" && !a.category.is_empty() && !types.contains(&a.category) {
                types.push(a.category.clone());
            }
        }
        for t in ["Remove", "Store apps", "Optional features", "Windows features"] {
            if !types.contains(&t.to_string()) {
                types.push(t.to_string());
            }
        }
        if !types.contains(&self.download_type) {
            self.download_type = "Install".into();
        }
        let mut chips = div().flex().flex_row().flex_wrap().gap(px(8.));
        for kind in types {
            let label = kind.clone();
            chips = chips.child(
                dot_label(kind.clone(), kind == self.download_type)
                    .id(format!("dltab-{kind}"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        this.download_type = label.clone();
                        this.scroll_top();
                        cx.notify();
                    })),
            );
        }
        let mut wrap = div().flex().flex_row().flex_wrap().gap(px(12.)).w_full();
        for a in self.data.apps.clone() {
            let keep = match self.download_type.as_str() {
                "Install" => a.kind == "app" || a.kind == "store",
                "Remove" => a.kind == "remove",
                "Store apps" => a.kind == "appx",
                "Optional features" => a.kind == "capability",
                "Windows features" => a.kind == "feature",
                other => (a.kind == "app" || a.kind == "store") && a.category == other,
            };
            if !keep {
                continue;
            }
            let checked = self.selected.contains(&a.id);
            let id_for_click = a.id.clone();
            let installed = if a.kind == "app" || a.kind == "store" {
                *self.app_installed.get(&a.id).unwrap_or(&false)
            } else {
                false
            };
            let desc: String = if a.description.chars().count() > 130 {
                format!("{}...", a.description.chars().take(128).collect::<String>())
            } else {
                a.description.clone()
            };
            let risk_color = match a.risk.as_str() {
                "Advanced" => RED,
                "Caution" => 0xE0A040,
                _ => MUTED,
            };
            let mut card_el = div()
                .flex()
                .flex_col()
                .gap(px(8.))
                .w(px(308.))
                .min_h(px(104.))
                .px(px(18.))
                .py(px(16.))
                .rounded(px(18.))
                .bg(gpui::linear_gradient(
                    165.,
                    gpui::linear_color_stop(rgb(0x18181C), 0.),
                    gpui::linear_color_stop(rgb(0x0F0F12), 1.),
                ))
                .border_1()
                .border_color(rgb(if checked { RED } else { LINE }))
                .hover(|style| style.border_color(rgb(RED)))
                .child(
                    div()
                        .flex()
                        .flex_row()
                        .items_center()
                        .gap(px(10.))
                        .w_full()
                        .child(
                            div()
                                .size(px(18.))
                                .rounded(px(4.))
                                .border_1()
                                .border_color(rgb(if checked { RED } else { OFF }))
                                .bg(rgb(if checked { RED } else { 0x00000000 }))
                                .flex()
                                .items_center()
                                .justify_center()
                                .children(if checked { Some(icon("check", 12., WHITE)) } else { None }),
                        )
                        .child(txt(a.name.clone(), 14., WHITE).font_weight(FontWeight::SEMIBOLD).flex_1().min_w(px(0.)).truncate())
                        .when(a.akarios, |el| el.child(txt("AkariOS", 10.5, REDTEXT).font_weight(FontWeight::SEMIBOLD))),
                );
            if !desc.is_empty() {
                card_el = card_el.child(txt(desc, 12.5, MUTED));
            }
            let mut footer = div().flex().flex_row().items_center().gap(px(8.));
            if !a.category.is_empty() && a.kind == "app" {
                footer = footer.child(txt(a.category.clone(), 11., MUTED));
            }
            footer = footer.child(txt(a.risk.clone(), 11., risk_color));
            if installed {
                footer = footer.child(txt("Installed", 11., 0x6BCB77));
            }
            card_el = card_el.child(footer);
            wrap = wrap.child(
                card_el
                    .id(format!("app-{}", a.id))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        if this.selected.contains(&id_for_click) {
                            this.selected.remove(&id_for_click);
                        } else {
                            this.selected.insert(id_for_click.clone());
                        }
                        cx.notify();
                    })),
            );
        }
        let picked = self.selected.len();
        let progress_val = self.progress_fraction();
        let hero = hero_card("download")
            .child(
                div()
                    .flex()
                    .flex_col()
                    .flex_1()
                    .gap(px(2.))
                    .child(
                        div()
                            .flex()
                            .flex_row()
                            .items_baseline()
                            .child(heading("Down", 28., WHITE))
                            .child(heading("loads", 28., REDTEXT)),
                    )
                    .child(txt("Pick apps, then run them together", 14., MUTED)),
            )
            .child(
                div()
                    .flex()
                    .flex_row()
                    .items_center()
                    .gap(px(10.))
                    .child(
                        btn("Update all apps", true, !self.apps_running)
                            .id("update-all-apps")
                            .on_click(cx.listener(|this, _, _, cx| {
                                this.request_action("tools-update-apps".into(), cx);
                            })),
                    )
                    .child(
                        btn(format!("Run selected ({picked})"), false, picked > 0 && !self.apps_running)
                            .id("run-selected")
                            .on_click(cx.listener(|this, _, _, cx| {
                                if this.selected.is_empty() || this.apps_running {
                                    return;
                                }
                                let ids: Vec<String> = this.selected.drain().collect();
                                this.request_apps(ids, cx);
                            })),
                    ),
            );
        let mut body = page_column("downloads-page", hero)
            .child(chips)
            .child(progress(progress_val))
            .child(wrap);
        if self.apps_running {
            body = body.child(txt(self.progress_text(), 13., MUTED));
        }
        body.into_any_element()
    }

    pub fn render_install(&mut self, cx: &mut Context<Self>) -> AnyElement {
        match self.install_view.clone().as_str() {
            "oneclick" => self.render_oneclick(cx),
            "guided" => self.render_guided(cx),
            _ => self.render_install_chooser(cx),
        }
    }

    fn render_install_chooser(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let hero = hero_card("zap")
            .child(
                div()
                    .flex()
                    .flex_col()
                    .flex_1()
                    .gap(px(2.))
                    .child(
                        div()
                            .flex()
                            .flex_row()
                            .items_baseline()
                            .child(heading("Install ", 28., WHITE))
                            .child(heading("AkariOS", 28., REDTEXT)),
                    )
                    .child(txt("The full setup. Pick how much you want to choose.", 14., MUTED)),
            );
        let oneclick = card()
            .w(px(360.))
            .min_h(px(230.))
            .child(txt("One-click", 18., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(txt("Recommended", 12., REDTEXT).font_weight(FontWeight::SEMIBOLD))
            .child(txt(
                "The full AkariOS setup: debloat, Windows Security, drivers, apps, theme and every AkariOS tweak. You pick the browser, Edge, OneDrive, drivers and the rest first.",
                13.,
                MUTED,
            ).line_height(relative(1.45)).flex_1())
            .child(
                btn("Choose options", false, !self.apps_running)
                    .id("open-oneclick")
                    .on_click(cx.listener(|this, _, _, cx| {
                        this.install_view = "oneclick".into();
                        this.combo_open = None;
                        this.scroll_top();
                        cx.notify();
                    })),
            );
        let guided = card()
            .w(px(360.))
            .min_h(px(230.))
            .child(txt("Guided", 18., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(txt("Your picks", 12., MUTED).font_weight(FontWeight::SEMIBOLD))
            .child(txt(
                "Choose the apps to install or remove, look through the tweaks, review what you picked and apply it. A restore point is made first.",
                13.,
                MUTED,
            ).line_height(relative(1.45)).flex_1())
            .child(
                btn("Start guided", false, !self.apps_running)
                    .id("open-guided")
                    .on_click(cx.listener(|this, _, _, cx| {
                        this.install_view = "guided".into();
                        this.guided_step = 0;
                        this.combo_open = None;
                        this.scroll_top();
                        cx.notify();
                    })),
            );
        let preset = card()
            .w(px(360.))
            .min_h(px(230.))
            .child(txt("Preset file", 18., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(txt("Import", 12., MUTED).font_weight(FontWeight::SEMIBOLD))
            .child(txt(
                "Open an AkariOS preset (.json) you saved or got from Settings > Export, review nothing and run its tweaks.",
                13.,
                MUTED,
            ).line_height(relative(1.45)).flex_1())
            .child(
                btn("Open preset...", false, !self.apps_running)
                    .id("open-preset")
                    .on_click(cx.listener(|this, _, _, cx| {
                        this.import_preset_file(cx);
                    })),
            );
        let mut body = page_column("install-page", hero)
            .child(
                div()
                    .flex()
                    .flex_row()
                    .flex_wrap()
                    .gap(px(16.))
                    .child(oneclick)
                    .child(guided)
                    .child(preset),
            );
        if self.apps_running {
            body = body.child(progress(self.progress_fraction())).child(txt(self.progress_text(), 13., MUTED));
        }
        body.into_any_element()
    }

    fn render_oneclick(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let phases = crate::presets::oneclick_phases(&self.oc_picks);
        let count = crate::presets::phases_item_count(&phases);
        let hero = hero_card("zap")
            .child(
                div()
                    .flex()
                    .flex_col()
                    .flex_1()
                    .gap(px(2.))
                    .child(
                        div()
                            .flex()
                            .flex_row()
                            .items_baseline()
                            .child(heading("One-click ", 28., WHITE))
                            .child(heading("setup", 28., REDTEXT)),
                    )
                    .child(txt("The full AkariOS setup with your choices.", 14., MUTED)),
            );
        let mut left = card().w(px(430.));
        let mut right = card().w(px(430.));
        for (idx, (key, label, kind)) in crate::presets::ONECLICK_FIELDS.iter().enumerate() {
            let control: AnyElement = match *kind {
                "combo" => {
                    let value = crate::presets::oneclick_value(&self.oc_picks, key);
                    let open = self.combo_open.as_deref() == Some(*key);
                    let key_owned = key.to_string();
                    combo_field(value, open)
                        .id(format!("{key}-field"))
                        .on_click(cx.listener(move |this, event: &gpui::ClickEvent, _, cx| {
                            let pos = event.position();
                            this.open_combo(&key_owned, pos, cx);
                        }))
                        .into_any_element()
                }
                _ => {
                    let on = crate::presets::oneclick_is_on(&self.oc_picks, key);
                    let key_owned = key.to_string();
                    switch(*key, on)
                        .id(format!("{key}-switch"))
                        .on_click(cx.listener(move |this, _, _, cx| {
                            crate::presets::oneclick_toggle(&mut this.oc_picks, &key_owned);
                            cx.notify();
                        }))
                        .into_any_element()
                }
            };
            let row = div()
                .flex()
                .flex_row()
                .items_center()
                .justify_between()
                .gap(px(12.))
                .w_full()
                .min_h(px(34.))
                .child(txt((*label).to_string(), 14., WHITE).flex_1())
                .child(control);
            if idx % 2 == 0 {
                left = left.child(row);
            } else {
                right = right.child(row);
            }
        }
        let summary = card().child(
            div()
                .flex()
                .flex_row()
                .items_center()
                .justify_between()
                .gap(px(16.))
                .w_full()
                .child(
                    div()
                        .flex()
                        .flex_col()
                        .gap(px(3.))
                        .child(txt(format!("{count} changes in {} phases", phases.len()), 15., WHITE).font_weight(FontWeight::SEMIBOLD))
                        .child(txt(
                            "A restore point is created first. Anything that needs a restart is left for you to restart when ready.",
                            13.,
                            MUTED,
                        )),
                ),
        );
        let mut actions = div().flex().flex_row().gap(px(10.));
        actions = actions.child(
            btn("Back", true, !self.apps_running)
                .id("oneclick-back")
                .on_click(cx.listener(|this, _, _, cx| {
                    this.install_view = "chooser".into();
                    this.combo_open = None;
                    this.scroll_top();
                    cx.notify();
                })),
        );
        actions = actions.child(
            btn("Start install", false, !self.apps_running && count > 0)
                .id("oneclick-start")
                .on_click(cx.listener(|this, _, _, cx| {
                    this.request_oneclick_powershell(cx);
                })),
        );
        let mut body = page_column("install-page", hero)
            .child(steps_row(&["1. Options", "2. Apply"], 0))
            .child(div().flex().flex_row().flex_wrap().gap(px(16.)).child(left).child(right))
            .child(summary)
            .child(actions);
        if self.apps_running {
            body = body.child(txt("One-click is running in the PowerShell window. Progress and restarts happen there.", 13., MUTED));
        }
        body.into_any_element()
    }

    fn render_guided(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let step = self.guided_step.min(2);
        let hero = hero_card("zap")
            .child(
                div()
                    .flex()
                    .flex_col()
                    .flex_1()
                    .gap(px(2.))
                    .child(
                        div()
                            .flex()
                            .flex_row()
                            .items_baseline()
                            .child(heading("Install ", 28., WHITE))
                            .child(heading("AkariOS", 28., REDTEXT)),
                    )
                    .child(txt("Guided: pick apps, check tweaks and review before applying.", 14., MUTED)),
            );
        let steps = steps_row(&["1. Apps", "2. Tweaks", "3. Review & Apply"], step as i32);
        let body = match step {
            0 => self.render_guided_apps(cx),
            1 => self.render_guided_tweaks(cx),
            _ => self.render_guided_review(cx),
        };
        let mut actions = div().flex().flex_row().gap(px(10.));
        actions = actions.child(
            btn("Back", true, true)
                .id("guided-back")
                .on_click(cx.listener(|this, _, _, cx| {
                    if this.guided_step > 0 {
                        this.guided_step -= 1;
                    } else {
                        this.install_view = "chooser".into();
                    }
                    this.combo_open = None;
                    this.scroll_top();
                    cx.notify();
                })),
        );
        if step < 2 {
            actions = actions.child(
                btn("Next", false, true)
                    .id("guided-next")
                    .on_click(cx.listener(|this, _, _, cx| {
                        this.guided_step = (this.guided_step + 1).min(2);
                        this.scroll_top();
                        cx.notify();
                    })),
            );
        } else {
            let n = self.guided_apps.len();
            actions = actions.child(
                btn(format!("Apply {n} changes"), false, n > 0 && !self.apps_running)
                    .id("guided-apply")
                    .on_click(cx.listener(|this, _, _, cx| {
                        if this.guided_apps.is_empty() || this.apps_running {
                            return;
                        }
                        let mut items = Vec::new();
                        for a in &this.data.apps {
                            if this.guided_apps.contains(&a.id) {
                                items.push(crate::presets::PresetItem { id: a.id.clone(), value: None });
                            }
                        }
                        let phases = vec![crate::presets::PresetPhase {
                            name: "Guided".into(),
                            boot: "Normal".into(),
                            items,
                        }];
                        this.request_preset("Guided".into(), phases, cx);
                    })),
            );
        }
        let mut page = page_column("install-page", hero).child(steps).child(body).child(actions);
        if self.apps_running {
            page = page.child(progress(self.progress_fraction())).child(txt(self.progress_text(), 13., MUTED));
        }
        page.into_any_element()
    }

    fn render_guided_apps(&mut self, cx: &mut Context<Self>) -> gpui::Div {
        let filters = ["Suggested", "All apps", "Remove", "Store apps", "Optional features", "Windows features"];
        if !filters.contains(&self.guided_filter.as_str()) {
            self.guided_filter = "Suggested".into();
        }
        let mut chips = div().flex().flex_row().flex_wrap().gap(px(8.));
        for f in filters {
            let label = f.to_string();
            chips = chips.child(
                dot_label(f, f == self.guided_filter)
                    .id(format!("gf-{f}"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        this.guided_filter = label.clone();
                        cx.notify();
                    })),
            );
        }
        let filter = self.guided_filter.clone();
        let entries: Vec<crate::data::AppData> = self
            .data
            .apps
            .iter()
            .filter(|a| match filter.as_str() {
                "Suggested" => {
                    a.kind == "remove"
                        || (a.kind == "app"
                            && (a.akarios || matches!(a.category.as_str(), "Browsers" | "Runtimes")))
                }
                "All apps" => a.kind == "app" || a.kind == "store",
                "Remove" => a.kind == "remove",
                "Store apps" => a.kind == "appx",
                "Optional features" => a.kind == "capability",
                "Windows features" => a.kind == "feature",
                _ => true,
            })
            .cloned()
            .collect();
        let mut grid = div().flex().flex_row().flex_wrap().gap(px(10.)).w_full();
        for a in entries {
            let checked = self.guided_apps.contains(&a.id);
            let id = a.id.clone();
            grid = grid.child(
                div()
                    .id(format!("ga-{}", a.id))
                    .flex()
                    .flex_row()
                    .items_center()
                    .gap(px(10.))
                    .w(px(310.))
                    .min_h(px(52.))
                    .px(px(14.))
                    .py(px(10.))
                    .rounded(px(14.))
                    .bg(rgb(CARD))
                    .border_1()
                    .border_color(rgb(if checked { RED } else { LINE }))
                    .hover(|s| s.border_color(rgb(RED)))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        if this.guided_apps.contains(&id) {
                            this.guided_apps.remove(&id);
                        } else {
                            this.guided_apps.insert(id.clone());
                        }
                        cx.notify();
                    }))
                    .child(
                        div()
                            .size(px(18.))
                            .rounded(px(4.))
                            .border_1()
                            .border_color(rgb(if checked { RED } else { OFF }))
                            .bg(rgb(if checked { RED } else { 0x00000000 }))
                            .flex()
                            .items_center()
                            .justify_center()
                            .children(if checked { Some(icon("check", 12., WHITE)) } else { None }),
                    )
                    .child(
                        div()
                            .flex()
                            .flex_col()
                            .gap(px(2.))
                            .flex_1()
                            .min_w(px(0.))
                            .child(txt(a.name.clone(), 13.5, WHITE).font_weight(FontWeight::SEMIBOLD).truncate())
                            .child(txt(format!("{} ? {}", a.category, a.risk), 11., MUTED)),
                    ),
            );
        }
        div()
            .flex()
            .flex_col()
            .gap(px(12.))
            .w_full()
            .child(chips)
            .child(txt(format!("{} apps selected", self.guided_apps.len()), 13., MUTED))
            .child(grid)
    }

    fn render_guided_tweaks(&mut self, cx: &mut Context<Self>) -> gpui::Div {
        let mut grid = div().flex().flex_row().flex_wrap().gap(px(16.)).w_full();
        for section in ["Optimize", "Customize", "Hardware", "Advanced", "Tools"] {
            let count = self.data.tweaks.iter().filter(|t| t.s == section).count();
            let optimized = self
                .data
                .tweaks
                .iter()
                .filter(|t| t.s == section && *self.toggles.get(&t.id).unwrap_or(&false))
                .count();
            let sec = section.to_string();
            grid = grid.child(
                card()
                    .w(px(308.))
                    .min_h(px(140.))
                    .child(txt(section, 16., WHITE).font_weight(FontWeight::SEMIBOLD))
                    .child(txt(format!("{count} tweaks, {optimized} active"), 13., MUTED).flex_1())
                    .child(
                        btn("Open", true, true)
                            .id(format!("guided-open-{section}"))
                            .on_click(cx.listener(move |this, _, _, cx| {
                                this.section = sec.clone();
                                this.category.clear();
                                this.go("Optimize");
                                this.scroll_top();
                                cx.notify();
                            })),
                    ),
            );
        }
        div()
            .flex()
            .flex_col()
            .gap(px(12.))
            .w_full()
            .child(
                card().child(txt(
                    "Tweaks live in the Optimize pages. Changes there apply right away. Open a section to adjust it, then come back to Install AkariOS to finish.",
                    13.,
                    MUTED,
                )),
            )
            .child(grid)
    }

    fn render_guided_review(&mut self, cx: &mut Context<Self>) -> gpui::Div {
        let names: Vec<String> = self
            .data
            .apps
            .iter()
            .filter(|a| self.guided_apps.contains(&a.id))
            .map(|a| format!("{} ({})", a.name, a.category))
            .collect();
        let active_toggles = self.toggles.values().filter(|v| **v).count();
        let mut list = div().flex().flex_col().gap(px(6.)).w_full();
        if names.is_empty() {
            list = list.child(txt("No apps picked. Go back to the Apps step to choose some.", 13., MUTED));
        } else {
            for n in &names {
                list = list.child(txt(format!("- {n}"), 13., WHITE));
            }
        }
        div()
            .flex()
            .flex_col()
            .gap(px(12.))
            .w_full()
            .child(
                card().child(
                    div()
                        .flex()
                        .flex_col()
                        .gap(px(6.))
                        .w_full()
                        .child(txt(format!("{} apps and {active_toggles} active tweaks", names.len()), 15., WHITE).font_weight(FontWeight::SEMIBOLD))
                        .child(txt(
                            "Applying creates a restore point, then installs or removes the picked apps. Tweak states stay as they are.",
                            13.,
                            MUTED,
                        ))
                        .child(list),
                ),
            )
    }

    pub fn render_usb(&mut self, cx: &mut Context<Self>) -> AnyElement {
        self.render_wizard("usb", "usb", "Install USB", "Make a Windows setup USB", "Write USB", cx)
    }

    pub fn render_iso(&mut self, cx: &mut Context<Self>) -> AnyElement {
        self.render_wizard("iso", "disc_3", "ISO Builder", "Build your own Windows image", "Build ISO", cx)
    }

    fn render_wizard(
        &mut self,
        key: &'static str,
        icon_name: &'static str,
        title: &'static str,
        subtitle: &'static str,
        done_label: &'static str,
        cx: &mut Context<Self>,
    ) -> AnyElement {
        let step = if key == "usb" { self.usb_step } else { self.iso_step };
        let steps = if key == "usb" {
            ["Drive", "Setup answers", "Write"]
        } else {
            ["Source", "Mode", "Build"]
        };
        let labels: Vec<String> = steps
            .iter()
            .enumerate()
            .map(|(i, s)| format!("{}. {s}", i + 1))
            .collect();
        let (part1, part2) = match title {
            "Install USB" => ("Install", "USB"),
            "ISO Builder" => ("ISO", "Builder"),
            _ => (title, ""),
        };
        let hero = hero_card(icon_name).child(
            div()
                .flex()
                .flex_col()
                .flex_1()
                .gap(px(2.))
                .child(
                    div()
                        .flex()
                        .flex_row()
                        .items_baseline()
                        .child(heading(part1, 28., WHITE))
                        .when(!part2.is_empty(), |el| {
                            el.child(heading(" ", 28., WHITE)).child(heading(part2, 28., REDTEXT))
                        }),
                )
                .child(txt(subtitle, 14., MUTED)),
        );
        let step_labels: Vec<&str> = labels.iter().map(|s| s.as_str()).collect();
        let steps_el = steps_row(&step_labels, step as i32);
        let mut body = div().flex().flex_col().gap(px(10.)).w_full();
        match (key, step) {
            ("usb", 0) => {
                body = body.child(select_row("USB drive", "[Your USB drive]"));
            }
            ("usb", 1) => {
                body = body
                    .child(check_row("Skip the Microsoft account", true))
                    .child(check_row("Skip hardware checks", true))
                    .child(check_row("Disable BitLocker", true));
            }
            ("usb", 2) => {
                body = body
                    .child(txt("Everything on the drive will be erased.", 14., MUTED))
                    .child(progress(0.0))
                    .child(log_box());
            }
            ("iso", 0) => {
                body = body.child(select_row("Windows ISO", "Choose a .iso file"));
            }
            ("iso", 1) => {
                body = body
                    .child(select_row("Mode", "AkariOS"))
                    .child(check_row("Remove Edge", false))
                    .child(check_row("Remove OneDrive", true));
            }
            _ => {
                body = body
                    .child(txt("Building takes a while. Keep the PC on.", 14., MUTED))
                    .child(progress(0.0))
                    .child(log_box());
            }
        }
        let mut actions = div().flex().flex_row().justify_end().gap(px(10.));
        if step > 0 {
            actions = actions.child(
                btn("Back", true, true)
                    .id(format!("{key}-back"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        if key == "usb" {
                            this.usb_step = this.usb_step.saturating_sub(1);
                        } else {
                            this.iso_step = this.iso_step.saturating_sub(1);
                        }
                        cx.notify();
                    })),
            );
        }
        if step < 2 {
            actions = actions.child(
                btn("Next", false, true)
                    .id(format!("{key}-next"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        if key == "usb" {
                            this.usb_step = (this.usb_step + 1).min(2);
                        } else {
                            this.iso_step = (this.iso_step + 1).min(2);
                        }
                        cx.notify();
                    })),
            );
        } else {
            actions = actions.child(
                btn(done_label, false, true)
                    .id(format!("{key}-build"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        this.restore_status = format!("{title} queued");
                        cx.notify();
                    })),
            );
        }
        let card_el = card()
            .child(txt(steps[step.min(2)], 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(body)
            .child(actions);
        page_column(if key == "usb" { "usb-page" } else { "iso-page" }, hero)
            .child(steps_el)
            .child(card_el)
            .into_any_element()
    }

    pub fn render_settings(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let behavior = card()
            .w(px(308.))
            .child(txt("Behaviour", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(check_row("Ask before risky tweaks", true))
            .child(check_row("Create a restore point before changes", true));
        let backup = card()
            .w(px(308.))
            .child(txt("Backup", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(txt("Save or load your tweaks as a preset file.", 13., MUTED))
            .child(
                div()
                    .flex()
                    .flex_row()
                    .gap(px(10.))
                    .child(
                        btn("Export", true, !self.apps_running)
                            .id("settings-export")
                            .on_click(cx.listener(|this, _, _, cx| this.export_preset_file(cx))),
                    )
                    .child(
                        btn("Import", true, !self.apps_running)
                            .id("settings-import")
                            .on_click(cx.listener(|this, _, _, cx| this.import_preset_file(cx))),
                    ),
            );
        let preset_count = crate::presets::phases_item_count(&crate::presets::builtin_phases());
        let presets = card()
            .w(px(308.))
            .child(txt("Presets", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(txt(format!("AkariOS preset: {preset_count} changes in 3 phases"), 13., MUTED))
            .child(
                div()
                    .flex()
                    .flex_row()
                    .gap(px(10.))
                    .child(
                        btn("Run AkariOS", true, !self.apps_running)
                            .id("settings-run-akarios")
                            .on_click(cx.listener(|this, _, _, cx| {
                                this.request_preset("AkariOS".into(), crate::presets::builtin_phases(), cx);
                            })),
                    )
                    .child(
                        btn("Open...", true, !self.apps_running)
                            .id("settings-open-preset")
                            .on_click(cx.listener(|this, _, _, cx| this.import_preset_file(cx))),
                    ),
            );
        let about = card()
            .w(px(308.))
            .child(txt("About", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(txt("AkariOS, native Rust edition. Everything runs natively.", 13., MUTED))
            .child(txt(format!("Log: {}", crate::reg_util::log_path().display()), 11., MUTED))
            .child(
                btn("Open log folder", true, true)
                    .id("open-log-folder")
                    .on_click(cx.listener(|_, _, _, _| {
                        let dir = crate::reg_util::log_dir();
                        let _ = std::fs::create_dir_all(&dir);
                        let _ = crate::action::open_target(&dir.to_string_lossy(), &[]);
                    })),
            )
            .child(txt(self.restore_status.clone(), 12., MUTED));
        let mut page = page_column(
            "settings-page",
            hero_split("settings", "App", "settings", "AkariOS preferences"),
        )
        .child(
            div()
                .flex()
                .flex_row()
                .flex_wrap()
                .gap(px(16.))
                .child(behavior)
                .child(backup)
                .child(presets)
                .child(about),
        );
        if self.apps_running {
            page = page.child(progress(self.progress_fraction())).child(txt(self.progress_text(), 13., MUTED));
        }
        page.into_any_element()
    }
}

pub fn hero_page(icon_name: &str, title: &str, subtitle: &str) -> gpui::Div {
    hero_split(icon_name, title, "", subtitle)
}

pub fn hero_split(icon_name: &str, first: &str, second: &str, subtitle: &str) -> gpui::Div {
    hero_card(icon_name).child(
        div()
            .flex()
            .flex_col()
            .flex_1()
            .gap(px(2.))
            .child(
                div()
                    .flex()
                    .flex_row()
                    .items_baseline()
                    .child(heading(first.to_string(), 28., WHITE))
                    .when(!second.is_empty(), |el| {
                        el.child(heading(" ", 28., WHITE))
                            .child(heading(second.to_string(), 28., REDTEXT))
                    }),
            )
            .child(txt(subtitle.to_string(), 14., MUTED)),
    )
}

pub fn page_column(_id: &'static str, hero: gpui::Div) -> gpui::Div {
    div()
        .flex()
        .flex_col()
        .gap(px(16.))
        .w_full()
        .child(hero)
}

pub fn steps_row(labels: &[&str], active: i32) -> gpui::Div {
    let mut row = div().flex().flex_row().gap(px(8.)).w_full();
    for (idx, label) in labels.iter().enumerate() {
        let on = idx as i32 <= active;
        row = row.child(
            div()
                .flex()
                .flex_col()
                .gap(px(8.))
                .flex_1()
                .child(div().h(px(3.)).w_full().bg(rgb(if on { RED } else { LINE })))
                .child(txt(label.to_string(), 12., if on { WHITE } else { MUTED }).text_center()),
        );
    }
    row
}

pub fn select_row(label: &str, selected: &str) -> gpui::Div {
    div()
        .flex()
        .flex_row()
        .items_center()
        .justify_between()
        .gap(px(12.))
        .w_full()
        .child(txt(label.to_string(), 14., WHITE))
        .child(
            div()
                .flex()
                .flex_row()
                .items_center()
                .justify_between()
                .h(px(40.))
                .min_w(px(210.))
                .px(px(14.))
                .rounded(px(10.))
                .border_1()
                .border_color(rgb(LINE))
                .bg(rgb(CARD))
                .text_size(px(14.))
                .text_color(rgb(WHITE))
                .child(selected.to_string())
                .child(icon("chevron_down", 12., MUTED)),
        )
}

pub fn log_box() -> gpui::Div {
    div()
        .flex()
        .flex_col()
        .w_full()
        .h(px(170.))
        .p(px(12.))
        .rounded(px(10.))
        .bg(rgb(DEEP))
        .font_family(FONT_MONO)
        .text_size(px(12.))
        .text_color(rgb(MUTED))
        .child("Ready.")
}

pub fn check_row(label: &str, checked: bool) -> gpui::Div {
    div()
        .flex()
        .flex_row()
        .items_center()
        .gap(px(10.))
        .child(
            div()
                .size(px(18.))
                .rounded(px(4.))
                .border_1()
                .border_color(rgb(if checked { RED } else { OFF }))
                .bg(rgb(if checked { RED } else { 0x00000000 }))
                .flex()
                .items_center()
                .justify_center()
                .children(if checked { Some(icon("check", 12., WHITE)) } else { None }),
        )
        .child(txt(label.to_string(), 13., WHITE))
}