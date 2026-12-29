# The native app is Rust + Slint, with the PowerShell app's UI

> **Superseded 2026-12-28 by ADR 0020**: the native app is C# WPF again with the Rust UI look, no webview; the Rust
> app in `native/` is kept as the UI reference only. One-click stays on the CLI.

Decided 2026-12-27. Plan `docs/plans/2026-12-27-native-rust-slint.md`. Supersedes ADR 0018 (C# WPF with the 1.3.0 UI), ADR 0007's
C# / WPF / MVVM stack, and the native side of ADR 0009, 0012, 0013, 0016 and 0017 (tools and sharing with the PowerShell app
stay; their C# implementations are kept only in the old copy). ADR 0006's own identity and ADR 0008's flat WinUI 3 look
stand; the native app now copies the PowerShell app's current UI instead of the 1.3.0 look. `src/` is not changed.

- **Rust + Slint**: a new app in `native/` (`akarios-native`), built with Cargo; the UI is `.slint` files compiled by
  `slint-build` into the executable. The GUI replicates the PowerShell app: the same 48 px title bar, the 280 px
  navigation pane (menu button, logo glow, version, search box, Optimise's indented sections, Settings at the bottom,
  the 3 x 16 crimson selection bar), the Surf content layer with its 8 px top-left corner, the 28 px type ramp, the
  same theme tokens (`src/UI/Theme.Dark.xaml` / `Theme.Light.xaml`), controls (`Controls.xaml` metrics: 32 px buttons,
  40 x 20 switch, 20 px check and radio, 32 px combo, 68 px Settings cards, 4 / 8 px corners) and Fluent icons
  (`src/UI/Icons.xaml`, converted to Slint `Path` commands).
- **Pages first, engine next**: the first build has the shell, Home, Optimize > Section > Category, Tweak cards,
  search results, Quick toggles, Settings and the Install AkariOS chooser. Toggles and Choices change in memory and
  show the same Recommended / Windows default / Custom pills; Actions, States, and applying anything are the engine
  port's work (plan phases 2-5). Downloads, Install USB and the ISO Builder show placeholder pages for now.
- **Catalogue data**: `native/tools/export-catalog.ps1` reads `src/UI/Categories.psd1`, `QuickToggles.psd1`,
  `SettingGroups.psd1` and each one-file Tweak's metadata into `native/data/catalog.json`; `export-icons.ps1` turns
  `src/UI/Icons.xaml` into `native/ui/icons.slint` and `native/src/icons.rs`. No tweak UI is hard-coded: sections,
  categories, counts, quick groups, choices and marks come from the export.
- **The C# app (`app/`)**: kept as it is for reference while the Rust app replaces it; it is not worked on. The
  developer-only rule stands (never published, tested on a VM, never run on the developer's PC: rule 12 applies to
  both apps).
- **Licence**: Slint is GPL-3.0-only / royalty-free / commercial; the native app stays local-only and unpublished like
  the C# one. If it is ever published, the licence is decided then (GPL-3.0-only for the binary, or a Slint licence).

## Considered options

- **Stay on C# WPF (ADR 0018)**: rejected; the user wants Rust and Slint, and the 1.3.0 look is dropped for the
  PowerShell UI.
- **Keep C# WPF and only change the look**: rejected; the plan is the Rust stack itself.
- **Avalonia / egui / iced**: rejected; Slint is the chosen framework.
- **Keep the C# engine behind the Rust UI**: rejected; two runtimes and an interop layer are not worth it. The
  engine is ported to Rust in phases; the export is the bridge until then.

## Consequences

- `native/` is a second build (`cargo build --release`, `cargo test` in `native/`), not part of the PowerShell release
  zip or the Pester suite. `native/target/` is ignored.
- Native-only features from ADR 0017 (Undo, Disk space, details, Services/Tasks/Startup/Games lists) will be ported
  when the engine lands; the PowerShell Tweaks in `src/Tweaks` remain the single source for both apps' catalogue.
- `app/AGENTS.md` describes the C# copy; the Rust app's guide is `native/README.md`.
