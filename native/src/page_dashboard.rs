use gpui::prelude::*;
use gpui::{AnyElement, Context, FontWeight, div, px, relative, rgb};

use crate::theme::*;
use crate::widgets::*;
use crate::AkariosApp;

fn fmt_gb(value: f32) -> String {
    let s = format!("{:.1}", value);
    let s = s.strip_suffix(".0").unwrap_or(&s);
    format!("{s} GB")
}

impl AkariosApp {
    pub fn render_dashboard(&mut self, _cx: &mut Context<Self>) -> AnyElement {
        let s = &self.stats;
        let hero = hero_card("house")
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
                            .child(heading("Welcome ", 28., WHITE))
                            .child(heading("back", 28., REDTEXT)),
                    )
                    .child(txt("Your system at a glance", 14., MUTED)),
            )
            .child(
                btn("Optimize now", false, true)
                    .id("dash-optimize")
                    .on_click(_cx.listener(|this, _, _, cx| {
                        this.go("Optimize");
                        cx.notify();
                    })),
            );

        let cpu_card = card()
            .flex_1()
            .child(
                div()
                    .flex()
                    .flex_row()
                    .items_center()
                    .justify_between()
                    .child(txt("CPU load", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
                    .child(heading(format!("{}%", s.cpu_load), 28., WHITE)),
            )
            .child(cpu_chart(&self.cpu_history))
            .child(txt(format!("{} processes", s.processes), 14., MUTED));

        let mem_card = card()
            .flex_none()
            .w(px(308.))
            .child(txt("Memory", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(
                div()
                    .flex()
                    .justify_center()
                    .child(liquid_gauge(s.ram_percent, self.wave_phase)),
            )
            .child(kv_row("In use", fmt_gb(s.ram_used_gb)))
            .child(kv_row(
                "Free",
                fmt_gb((s.ram_total_gb - s.ram_used_gb).max(0.0)),
            ))
            .child(kv_row("Total", fmt_gb(s.ram_total_gb)));

        let system_card = card()
            .flex_1()
            .child(txt("System", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
            .child(kv_row("Operating system", s.os.clone()))
            .child(kv_row("Processor", s.cpu.clone()))
            .child(kv_row("Graphics", s.gpu.clone()));

        let storage_card = card()
            .flex_none()
            .w(px(308.))
            .child(
                div()
                    .flex()
                    .flex_row()
                    .items_center()
                    .justify_between()
                    .child(txt("Storage C:", 15., WHITE).font_weight(FontWeight::SEMIBOLD))
                    .child(
                        txt(format!("{}% used", s.disk_percent), 14., MUTED)
                            .font_weight(FontWeight::SEMIBOLD),
                    ),
            )
            .child(progress(s.disk_percent as f32 / 100.))
            .child(txt(
                format!("{} GB used, {} GB free", s.disk_used_gb, s.disk_free_gb),
                14.,
                MUTED,
            ));

        div()
            .flex()
            .flex_col()
            .gap(px(16.))
            .w_full()
            .child(hero)
            .child(
                div()
                    .flex()
                    .flex_row()
                    .gap(px(16.))
                    .items_stretch()
                    .child(cpu_card)
                    .child(mem_card),
            )
            .child(
                div()
                    .flex()
                    .flex_row()
                    .gap(px(16.))
                    .items_stretch()
                    .child(system_card)
                    .child(storage_card),
            )
            .into_any_element()
    }

    pub fn render_optimize(&mut self, cx: &mut Context<Self>) -> AnyElement {
        let section = self.section.clone();
        let query = self.query.trim().to_lowercase();
        let cats: Vec<String> = self
            .data
            .tweaks
            .iter()
            .filter(|t| t.s == section)
            .fold(Vec::new(), |mut acc, t| {
                if !acc.contains(&t.c) {
                    acc.push(t.c.clone());
                }
                acc
            });
        if !cats.contains(&self.category) {
            self.category = cats.first().cloned().unwrap_or_default();
        }
        let category = self.category.clone();

        let mut visible: Vec<(String, String, String, String, String, bool, String)> = Vec::new();
        for t in &self.data.tweaks {
            let hit = if query.is_empty() {
                t.s == section && t.c == category
            } else {
                format!("{} {}", t.n, t.d).to_lowercase().contains(&query)
            };
            if !hit || visible.len() >= 60 {
                continue;
            }
            let checked = *self.toggles.get(&t.id).unwrap_or(&false);
            let choice = self
                .choices
                .get(&t.id)
                .cloned()
                .unwrap_or_else(|| "Windows default".to_string());
            visible.push((
                t.id.clone(),
                t.n.clone(),
                t.d.clone(),
                t.k.clone(),
                t.r.clone(),
                checked,
                choice,
            ));
        }
        let count = visible.len();
        let second = if query.is_empty() {
            category.clone()
        } else {
            "search".into()
        };

        let hero = hero_card("sliders_horizontal")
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
                            .child(heading(format!("{section} "), 28., WHITE))
                            .child(heading(second, 28., REDTEXT)),
                    )
                    .child(txt(format!("{count} tweaks"), 14., MUTED)),
            )
            .child(
                div()
                    .flex()
                    .flex_row()
                    .items_center()
                    .w(px(250.))
                    .h(px(40.))
                    .px(px(14.))
                    .rounded(px(10.))
                    .border_1()
                    .border_color(rgb(LINE))
                    .bg(rgb(CARD))
                    .id("search-field")
                    .track_focus(&self.search_focus)
                    .on_click(cx.listener(|this, _, window, cx| {
                        window.focus(&this.search_focus, cx);
                        cx.notify();
                    }))
                    .on_key_down(cx.listener(Self::on_search_key))
                    .text_size(px(14.))
                    .text_color(rgb(if self.query.is_empty() { MUTED } else { WHITE }))
                    .child(if self.query.is_empty() {
                        "Search all tweaks".into()
                    } else {
                        self.query.clone()
                    }),
            );

        let mut section_chips = div().flex().flex_row().flex_wrap().gap(px(8.));
        for s in ["Optimize", "Customize", "Hardware", "Advanced", "Tools"] {
            let active = s == section;
            let label = s.to_string();
            section_chips = section_chips.child(
                dot_label(s, active)
                    .id(format!("section-{s}"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        this.section = label.clone();
                        this.category = String::new();
                        this.combo_open = None;
                        this.scroll_top();
                        cx.notify();
                    })),
            );
        }
        let mut category_chips = div().flex().flex_row().flex_wrap().gap(px(8.));
        for c in &cats {
            let label = c.clone();
            category_chips = category_chips.child(
                dot_label(c.clone(), *c == category)
                    .id(format!("cat-{c}"))
                    .on_click(cx.listener(move |this, _, _, cx| {
                        this.category = label.clone();
                        this.combo_open = None;
                        this.scroll_top();
                        cx.notify();
                    })),
            );
        }

        let mut grid = div().flex().flex_row().flex_wrap().gap(px(16.)).w_full();
        for item in visible {
            let mut card_el = card().w(px(308.)).min_h(px(140.)).child(
                div()
                    .flex()
                    .flex_row()
                    .items_center()
                    .justify_between()
                    .gap(px(12.))
                    .w_full()
                    .child(
                        txt(item.1.clone(), 15., WHITE)
                            .font_weight(FontWeight::SEMIBOLD)
                            .flex_1()
                            .min_w(px(0.)),
                    )
                    .child(match item.3.as_str() {
                        "Choice" => {
                            let id_choice = item.0.clone();
                            let open = self.combo_open.as_deref() == Some(item.0.as_str());
                            combo_field(item.6.clone(), open)
                                .id(format!("choice-{}", item.0))
                                .on_click(cx.listener(move |this, event: &gpui::ClickEvent, _, cx| {
                                    let pos = event.position();
                                    this.open_combo(&id_choice, pos, cx);
                                }))
                        }
                        "Action" => {
                            let id2 = item.0.clone();
                            btn("Run", true, true)
                                .id(format!("run-{}", item.0))
                                .on_click(cx.listener(move |this, _, _, cx| {
                                    this.request_action(id2.clone(), cx);
                                }))
                        }
                        _ => {
                            let checked = item.5;
                            let id3 = item.0.clone();
                            switch(&item.0, checked)
                                .id(format!("toggle-{}", item.0))
                                .on_click(cx.listener(move |this, _, _, cx| {
                                    let current = *this.toggles.get(&id3).unwrap_or(&false);
                                    this.request_toggle(id3.clone(), !current, cx);
                                }))
                        }
                    }),
            );
            card_el = card_el
                .child(
                    txt(item.2.clone(), 14., MUTED)
                        .line_height(relative(1.5))
                        .flex_1(),
                )
                .child(
                    div().flex().flex_row().items_center().child(badge(
                        item.4.clone(),
                        match item.4.as_str() {
                            "Advanced" => "advanced",
                            "Caution" => "caution",
                            _ => "safe",
                        },
                    )),
                );
            grid = grid.child(card_el);
        }
        if count == 0 {
            grid = grid.child(txt("No tweaks match.", 14., MUTED));
        }

        let mut body = div()
            .flex()
            .flex_col()
            .gap(px(16.))
            .w_full()
            .child(hero);
        if query.is_empty() {
            body = body.child(section_chips).child(category_chips);
        }
        body.child(grid).into_any_element()
    }
}

pub fn kv_row(label: impl Into<gpui::SharedString>, value: impl Into<gpui::SharedString>) -> gpui::Div {
    div()
        .flex()
        .flex_row()
        .items_center()
        .justify_between()
        .gap(px(12.))
        .child(txt(label, 14., MUTED))
        .child(txt(value, 14., WHITE).font_weight(FontWeight::SEMIBOLD))
}
