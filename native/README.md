# AkariOS Rust UI: reference only

This folder is the **UI reference** for the native WPF app (ADR 0020, plan
`docs/plans/2026-12-28-native-wpf-rust-ui.md`). The native app is `app/` (`AkariOS-Native.exe`, C# WPF, .NET 10); it
has no webview, no Tauri and no Rust runtime. Nothing here is built or shipped as the product.

## What is here

- `src/css/tokens.css`, `src/css/base.css`, `src/css/components.css` and `preview.html` — the red / black / white
  design: colours, type (Inter + Space Grotesk), shell metrics and motion.
- `src/theme.rs`, `src/main.rs` and `src/page_*.rs` / `native_*.rs` — the GPUI screens the design was built in.
- `src/js/data.js` and `data/*.json` — the data shown in the mock screens.
- `src-tauri/`, `bridge/` and the HTML/CSS/JS front end — the retired Tauri/webview attempt; not part of the app.
- `assets/fonts` — Inter and Space Grotesk (OFL), copied into the WPF app's `Assets/Fonts`.
- `DESIGN.md`, `PLAN.md`, `PROMPT.md` — early notes (historical; ADR 0020 and the plan above are authoritative).

## Rules

- Never launch `native/` or `app/` on the developer's PC (rule 12 of the repo's `AGENTS.md`: test on a VM).
- The native app is never published: a release carries the PowerShell app and the scripts only.
- Port look and motion into `app/AkariOS.App/Look` and the WPF pages; keep the C# engine and the console CLI
  One-click path.
