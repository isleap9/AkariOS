use gpui::prelude::*;
use gpui::{
    Animation, AnimationExt, AnyElement, BoxShadow, Div, FontWeight, PathBuilder, Svg, canvas,
    div, point, px, relative, rgb, rgba, svg,
};
use std::time::Duration;

use crate::theme::*;

pub fn ease_out(delta: f32) -> f32 { 1.0 - (1.0 - delta).powi(3) }

pub fn ease_spring(delta: f32) -> f32 {
    if delta >= 1.0 {
        return 1.0;
    }
    let t = delta;
    1.0 - (1.0 - t).powi(3) * (t * std::f32::consts::PI * 2.2).cos()
}

pub fn with_alpha(hex: u32, a: u8) -> gpui::Rgba {
    rgba((hex << 8) | a as u32)
}

pub fn glow_layers(size: f32, hex: u32, layer_alpha: u8, layers: usize) -> Div {
    let mut el = div().relative().flex_none().size(px(size));
    for i in 0..layers {
        let frac = 1.0 - (i as f32) * (0.78 / layers as f32);
        let s = size * frac;
        let offset = (size - s) / 2.0;
        el = el.child(
            div()
                .absolute()
                .left(px(offset))
                .top(px(offset))
                .size(px(s))
                .rounded_full()
                .bg(with_alpha(hex, layer_alpha)),
        );
    }
    el
}

pub fn icon_bytes(name: &str) -> &'static [u8] {
    match name {
        "house" => include_bytes!("../assets/icons/house.svg"),
        "zap" => include_bytes!("../assets/icons/zap.svg"),
        "sliders_horizontal" => include_bytes!("../assets/icons/sliders_horizontal.svg"),
        "power" => include_bytes!("../assets/icons/power.svg"),
        "download" => include_bytes!("../assets/icons/download.svg"),
        "usb" => include_bytes!("../assets/icons/usb.svg"),
        "disc_3" => include_bytes!("../assets/icons/disc_3.svg"),
        "settings" => include_bytes!("../assets/icons/settings.svg"),
        "check" => include_bytes!("../assets/icons/check.svg"),
        "chevron_down" => include_bytes!("../assets/icons/chevron_down.svg"),
        "chevron_right" => include_bytes!("../assets/icons/chevron_right.svg"),
        "search" => include_bytes!("../assets/icons/search.svg"),
        "minus" => include_bytes!("../assets/icons/minus.svg"),
        "square" => include_bytes!("../assets/icons/square.svg"),
        "x" => include_bytes!("../assets/icons/x.svg"),
        "cpu" => include_bytes!("../assets/icons/cpu.svg"),
        "hard_drive" => include_bytes!("../assets/icons/hard_drive.svg"),
        "folder" => include_bytes!("../assets/icons/folder.svg"),
        "arrow_right" => include_bytes!("../assets/icons/arrow_right.svg"),
        "refresh_cw" => include_bytes!("../assets/icons/refresh_cw.svg"),
        "triangle_alert" => include_bytes!("../assets/icons/triangle_alert.svg"),
        "sparkle" => include_bytes!("../assets/icons/sparkle.svg"),
        _ => include_bytes!("../assets/icons/settings.svg"),
    }
}

pub fn icon(name: &str, icon_size: f32, color: u32) -> Svg {
    svg()
        .data(icon_bytes(name))
        .size(px(icon_size))
        .text_color(rgb(color))
}

pub fn txt(text: impl Into<gpui::SharedString>, font_size: f32, color: u32) -> Div {
    div()
        .font_family(FONT_TEXT)
        .text_size(px(font_size))
        .text_color(rgb(color))
        .child(text.into())
}

pub fn heading(text: impl Into<gpui::SharedString>, font_size: f32, color: u32) -> Div {
    txt(text, font_size, color)
        .font_family(FONT_DISPLAY)
        .font_weight(FontWeight::BOLD)
}

pub fn btn(label: impl Into<gpui::SharedString>, ghost: bool, enabled: bool) -> Div {
    let fill = if ghost { rgb(RAISED) } else { rgb(FILL) };
    let hover = if ghost { rgb(RAISED) } else { rgb(RED) };
    div()
        .flex()
        .items_center()
        .justify_center()
        .min_h(px(40.))
        .px(px(18.))
        .rounded(px(10.))
        .bg(fill)
        .hover(move |style| {
            let style = style.bg(hover);
            if !ghost {
                style.shadow(vec![BoxShadow::new(px(0.), px(8.), rgba(0xE11D2E59).into()).blur_radius(px(22.))])
            } else {
                style
            }
        })
        .opacity(if enabled { 1.0 } else { 0.5 })
        .text_size(px(14.))
        .font_weight(FontWeight::SEMIBOLD)
        .text_color(rgb(WHITE))
        .child(label.into())
}

pub fn card() -> Div {
    div()
        .relative()
        .flex()
        .flex_col()
        .gap(px(10.))
        .p(px(18.))
        .rounded(px(18.))
        .bg(gpui::linear_gradient(
            165.,
            gpui::linear_color_stop(rgb(0x18181C), 0.),
            gpui::linear_color_stop(rgb(0x0F0F12), 1.),
        ))
        .border_1()
        .border_color(rgb(LINE))
        .hover(|style| {
            style
                .border_color(rgb(RED))
                .top(px(-3.))
                .shadow(vec![BoxShadow::new(px(0.), px(14.), rgba(0xE11D2E2E).into()).blur_radius(px(34.))])
        })
}

pub fn hero_card(icon_name: &str) -> Div {
    div()
        .relative()
        .overflow_hidden()
        .flex()
        .flex_row()
        .items_center()
        .gap(px(16.))
        .p(px(24.))
        .rounded(px(16.))
        .bg(rgb(CARD))
        .border_1()
        .border_color(rgb(RED))
        .shadow(vec![
            BoxShadow::new(px(0.), px(0.), rgba(0xE11D2E33).into()).blur_radius(px(34.)),
        ])
        .child(
            div()
                .absolute()
                .right(px(-30.))
                .top(px(-60.))
                .child(glow_layers(360., RED, 0x05, 10)),
        )
        .child(
            div()
                .flex()
                .items_center()
                .justify_center()
                .size(px(58.))
                .rounded(px(16.))
                .bg(gpui::linear_gradient(
                    145.,
                    gpui::linear_color_stop(rgb(0xE11D2E), 0.),
                    gpui::linear_color_stop(rgb(0x6E0A14), 1.),
                ))
                .shadow(vec![BoxShadow::new(px(0.), px(10.), rgba(0xE11D2E66).into()).blur_radius(px(26.))])
                .child(icon(icon_name, 30., WHITE)),
        )
}

pub fn badge(text: impl Into<gpui::SharedString>, tone: &str) -> Div {
    let (fg, dot) = match tone {
        "advanced" => (REDTEXT, RED),
        "caution" => (WHITE, RED),
        _ => (MUTED, WHITE),
    };
    div()
        .flex()
        .flex_row()
        .items_center()
        .gap(px(6.))
        .text_size(px(11.))
        .font_weight(FontWeight::SEMIBOLD)
        .text_color(rgb(fg))
        .child(div().size(px(5.)).rounded_full().bg(rgb(dot)))
        .child(text.into())
}

pub fn dot_label(label: impl Into<gpui::SharedString>, active: bool) -> Div {
    let base = div()
        .flex()
        .items_center()
        .justify_center()
        .h(px(34.))
        .px(px(14.))
        .rounded_full()
        .border_1()
        .text_size(px(13.))
        .text_color(rgb(if active { WHITE } else { MUTED }))
        .child(label.into());
    if active {
        base.bg(rgb(FILL)).border_color(rgb(FILL))
    } else {
        base.bg(rgb(CARD))
            .border_color(rgb(LINE))
            .hover(|s| s.text_color(rgb(WHITE)).mt(px(-1.)))
    }
}

pub fn switch(anim_id: &str, checked: bool) -> Div {
    let knob_id = gpui::SharedString::from(format!("sw-{anim_id}-{checked}"));
    let knob = div()
        .absolute()
        .top(px(3.))
        .size(px(22.))
        .rounded_full()
        .bg(rgb(WHITE))
        .with_animation(knob_id, Animation::new(Duration::from_millis(320)), move |el, delta| {
            let x = if checked {
                3. + 20. * delta
            } else {
                23. - 20. * delta
            };
            el.left(px(x))
        });
    let track = div()
        .relative()
        .flex_none()
        .w(px(48.))
        .h(px(28.))
        .rounded_full()
        .bg(rgb(if checked { RED } else { OFF }))
        .child(knob);
    if checked {
        track.shadow(vec![BoxShadow::new(px(0.), px(0.), rgba(0xE11D2E99).into()).blur_radius(px(16.))])
    } else {
        track
    }
}

pub fn progress(value: f32) -> Div {
    div()
        .w_full()
        .h(px(10.))
        .rounded_full()
        .bg(rgb(LINE))
        .overflow_hidden()
        .child(
            div()
                .h_full()
                .w(relative(value.clamp(0., 1.)))
                .rounded_full()
                .bg(rgb(RED)),
        )
}

pub fn divider() -> Div {
    div().h(px(1.)).w_full().bg(rgb(LINE))
}

pub fn account_avatar(name: &str, path: Option<&std::path::PathBuf>) -> Div {
    let base = div()
        .relative()
        .size(px(68.))
        .rounded_full()
        .bg(rgb(RAISED))
        .overflow_hidden()
        .flex()
        .items_center()
        .justify_center();
    if let Some(path) = path {
        base.child(gpui::img(path.clone()).size(px(68.)).object_fit(gpui::ObjectFit::Cover).rounded_full())
    } else {
        base.child(
            div()
                .text_size(px(24.))
                .font_family(FONT_TEXT)
                .font_weight(FontWeight::SEMIBOLD)
                .text_color(rgb(WHITE))
                .child(
                    name.chars()
                        .next()
                        .map(|c| c.to_uppercase().collect::<String>())
                        .unwrap_or_else(|| "W".into()),
                ),
        )
    }
}

pub fn liquid_gauge(percent: i32, phase: f32) -> Div {
    let ratio = (percent.clamp(0, 100) as f32) / 100.0;
    let wave_canvas = canvas(
        |_, _, _| {},
        move |bounds, _, window, _| {
            let w = f32::from(bounds.size.width);
            let h = f32::from(bounds.size.height);
            let radius = (w.min(h)) / 2.0;
            let cx = bounds.origin.x + px(w / 2.0);
            let cy = bounds.origin.y + px(h / 2.0);
            let surface = bounds.origin.y + px(h * (1.0 - ratio));
            let mut draw_wave = |wave_phase: f32, strength: f32, color: gpui::Rgba| {
                let mut top: Vec<(f32, f32)> = Vec::new();
                let samples = 120;
                for i in 0..=samples {
                    let dx = -radius + (2.0 * radius * i as f32 / samples as f32);
                    let half_sq = radius * radius - dx * dx;
                    if half_sq < 0.0 {
                        continue;
                    }
                    let half = half_sq.sqrt();
                    let wave = (4.5 * strength)
                        * (((dx / 160.0) * std::f32::consts::TAU * 2.0) + wave_phase).sin();
                    let wave_y = f32::from(surface) + wave;
                    let circle_top = f32::from(cy) - half;
                    let circle_bottom = f32::from(cy) + half;
                    let top_y = wave_y.max(circle_top);
                    if top_y > circle_bottom {
                        continue;
                    }
                    top.push((f32::from(cx) + dx, top_y));
                }
                if top.len() < 2 {
                    return;
                }
                let mut builder = PathBuilder::fill();
                builder.move_to(point(px(top[0].0), px(top[0].1)));
                for (x, y) in top.iter().skip(1) {
                    builder.line_to(point(px(*x), px(*y)));
                }
                for (x, _) in top.iter().rev() {
                    let dx = *x - f32::from(cx);
                    let half = (radius * radius - dx * dx).max(0.0).sqrt();
                    builder.line_to(point(px(*x), px(f32::from(cy) + half)));
                }
                builder.close();
                if let Ok(path) = builder.build() {
                    window.paint_path(path, color);
                }
            };
            draw_wave(-phase * 0.6, 1.0, rgba(0xE11D2E73));
            draw_wave(phase, 1.0, rgb(RED));
        },
    )
    .absolute()
    .inset_0()
    .size_full();
    div()
        .relative()
        .flex_none()
        .size(px(160.))
        .rounded_full()
        .bg(rgb(DEEP))
        .child(wave_canvas)
        .child(
            div()
                .absolute()
                .inset_0()
                .flex()
                .flex_col()
                .items_center()
                .justify_center()
                .child(heading(format!("{percent}%"), 30., WHITE))
                .child(txt("In use", 12., WHITE).font_weight(FontWeight::SEMIBOLD)),
        )
}

pub fn cpu_chart(history: &[f32]) -> AnyElement {
    let data: Vec<f32> = history.to_vec();
    div()
        .relative()
        .flex_none()
        .w_full()
        .h(px(150.))
        .child(
            canvas(
                |_, _, _| {},
                move |bounds, _, window, _| {
                    if data.len() < 2 {
                        return;
                    }
                    let w = f32::from(bounds.size.width);
                    let h = f32::from(bounds.size.height);
                    let mut build_path = |width: f32, color_alpha: f32| {
                        let mut builder = PathBuilder::stroke(px(width));
                        for (i, value) in data.iter().enumerate() {
                            let x = bounds.origin.x + px(w * i as f32 / (data.len() - 1) as f32);
                            let y = bounds.origin.y
                                + px(h - (h * (value.clamp(0., 100.) / 100.0)) * 0.92 - h * 0.04);
                            if i == 0 {
                                builder.move_to(point(x, y));
                            } else {
                                builder.line_to(point(x, y));
                            }
                        }
                        if let Ok(path) = builder.build() {
                            window.paint_path(path, rgba(0xE11D2E00 | ((color_alpha * 255.0) as u32)));
                        }
                    };
                    build_path(10.0, 0.25);
                    build_path(2.5, 1.0);
                },
            )
            .absolute()
            .inset_0()
            .w_full()
            .h_full(),
        )
        .into_any_element()
}




pub fn combo_field(label: impl Into<gpui::SharedString>, open: bool) -> Div {
    div()
        .flex()
        .flex_row()
        .items_center()
        .justify_between()
        .gap(px(8.))
        .h(px(40.))
        .min_w(px(96.))
        .max_w(px(190.))
        .px(px(12.))
        .rounded(px(10.))
        .border_1()
        .border_color(rgb(if open { RED } else { LINE }))
        .bg(rgb(CARD))
        .text_size(px(14.))
        .text_color(rgb(WHITE))
        .hover(|style| style.border_color(rgb(RED)))
        .child(
            div()
                .min_w(px(0.))
                .overflow_hidden()
                .truncate()
                .child(label.into()),
        )
        .child(div().flex_none().child(icon("chevron_down", 12., MUTED)))
}
