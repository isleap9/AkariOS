# The native app is WPF with the Rust UI, no webview; One-click stays on its CLI

> 2027-01-01: the reference folder `native/` was removed from the repo; it is last in commit `ba05155`.

Decided 2026-12-28. Plan `docs/plans/2026-12-28-native-wpf-rust-ui.md`. Supersedes ADR 0019 and the 1.3.0 look of
ADR 0018. ADR 0007's C# / WPF / MVVM stack stands again, as do the C# engine, catalogue and tests in `app/`. The Rust
app in `native/` is kept as the UI reference only. `src/` (the PowerShell app and its CLI) is not changed.

- **WPF, no webview**: the native app is C# WPF on .NET 10 in `app/` (`AkariOS-Native.exe`). No WebView2, no Tauri,
  no HTML/CSS/JS UI and no Rust runtime in the app. The WPF stack is the one already proven to work, with its engine
  and catalogue (`AkariOS.Core`, `AkariOS.Engine`, `AkariOS.Catalog`, `AkariOS.Framework`).
- **The look is the Rust UI**: the red, black and white design built in `native/` (`native/src/css`, the GPUI
  `src/theme.rs` / `src/main.rs` and `DESIGN.md`): `#0A0A0C` background, `#0F0F12` floating sidebar, `#131316` cards,
  `#222227` raised fills, `#E11D2E` red / `#C9182A` fill, Inter and Space Grotesk, the 42 px title bar with wordmark,
  the 232 px sidebar with the user avatar, grouped navigation, one sliding red pill and the restore-point card, 16 px
  card corners, 10 px button corners, 44 px controls and the motion tokens (page rise 500 ms, card stagger 35 ms,
  sidebar pill 420 ms spring, switch knob 320 ms spring, card hover 280 ms, button press 150 ms). Light theme and
  reduced motion follow the tokens.
- **Rust UI is reference only**: `native/` is not built or shipped as the product. Its Tauri/HTML webview attempt
  (`native/src-tauri`, `native/bridge`, the HTML/CSS/JS front end) is retired; the GPUI app's screens, tokens and
  motion remain the source of truth for porting the look into `app/AkariOS.App/Look` and `MainWindow.xaml`.
- **One-click keeps the CLI**: the One-click way stays on its proven console/CLI path. The window only asks the
  One-click questions and handles the picks; it closes, and the existing console run (`Program.InConsole` →
  `RunConsole.OneClick`, the same `AkariOS` preset run the PowerShell CLI performs) does the work. It is not rebuilt in
  the new UI and must keep working independently of the WPF look.

## Considered options

- **Rust + GPUI / Slint / Tauri**: rejected; no webview and no second Rust runtime. Rust stays only as the UI
  reference.
- **Stay on WPF with the 1.3.0 look (ADR 0018)**: rejected; the Rust UI is the look wanted, and the 1.3.0 look is
  dropped.
- **WebView2 or Tauri wrapping the HTML UI**: rejected; no webview at all.
- **Port the engine to Rust**: rejected; the C# engine is already proven and tested.

## Consequences

- `app/` is the active native app again, with the Rust UI look ported into its WPF pages.
- `native/` is reference material only (no cargo/dotnet build is part of the app or CI). `native/README.md` says so.
- The native app is tested on a VM, never on the developer's PC (rule 12 of the repo's `AGENTS.md`). The release
  workflow runs the native tests, builds `build/Native.ps1` and attaches `AkariOS-Native-Setup.exe` to the draft
  release beside the PowerShell app and scripts; the portable exe stays in `dist/` for testing.
- `app/AGENTS.md` describes the app; the top section records this decision. Old ADRs 0009, 0012, 0013, 0016 and 0017
  keep their history; where they describe the native app, this ADR and ADR 0007/WPF are authoritative.
