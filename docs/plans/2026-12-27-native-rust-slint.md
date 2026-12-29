# Native app: Rust + Slint, replicating the PowerShell UI

> **Superseded 2026-12-28 by ADR 0020 / plan `2026-12-28-native-wpf-rust-ui.md`**: the native app is C# WPF with the
> Rust UI look (reference only in `native/`), no webview; One-click stays on the CLI.

Decided 2026-12-27. ADR 0019 (`docs/adr/0019-native-app-rust-slint.md`). New folder `native/`; `src/` is not changed.
Reference: `src/UI/MainWindow.xaml`, `Controls.xaml`, `Theme.Dark.xaml` / `Theme.Light.xaml`, `Icons.xaml`, `Cards.ps1`,
`Pages.ps1`, `CataloguePage.ps1`, `QuickPage.ps1`, `About.ps1`, `Steps.ps1` (the chooser), and the PowerShell UI's
WinUI 3 prototype `docs/design/akarios-prototype.html`.

## Done (phase 1: the look)

- **Project**: `native/` (`akarios-native`), Rust 2021, Slint 1.19, `serde` / `serde_json`; `build.rs` compiles
  `ui/app.slint`. `cargo test` runs 9 unit tests over the catalogue and the state (no GUI object).
- **Data export**: `native/tools/export-catalog.ps1` → `native/data/catalog.json` (version 2.2.0, 820 one-file Tweaks,
  7 sections incl. 5 catalogue sections, 33 Category rows, 68 setting groups, 5 Quick groups). `tools/export-icons.ps1`
  → `native/ui/icons.slint` (105 Fluent paths) and `native/src/icons.rs` (`icon_path` / `icon_path_filled`).
  Icons and logos are copied from `src/Assets` (`native/assets`).
- **Theme** (`ui/theme.slint`): every brush of `Theme.Dark.xaml` / `Theme.Light.xaml` with the same values, the nav
  icon colours, the type faces (Segoe UI Variable Display / Text / Small, Cascadia Mono) and the motion durations;
  Light / Dark / Use system setting radios and the Animation effects switch work in Settings.
- **Controls** (`ui/components.slint`): Icon (Fluent path), Btn / primary, IconBtn, LinkBtn, CrumbLink, Switch, CheckBox,
  RadioOption, ComboField, Badge (AkariOS / Caution / Advanced), Blob, SectionTitle, SettingsCardButton, SettingsLinkRow,
  SettingsThemeRow / AccentRow / SwitchRow, InfoBar, HomeTile, NavRow, TweakRowCard, SectionCardItem, CategoryCardItem,
  QuickRowItem, QuickPanelCard, PanelCard — all WinUI 3 metrics from `Controls.xaml` / `Cards.ps1`.
- **Shell** (`ui/app.slint`): `no-frame` window with the 48 px drag bar (Back, 16 px logo, AkariOS, custom
  minimize / maximize / close in the caption area), 280 px nav pane (collapses to 48 px under 1000 px or by the menu
  button; logo glow, version, search box with placeholder and Ctrl look, nav items with their own icon colours and
  filled selected icon, Optimize children indented 36 px, the 3 x 16 Acc selection bar, Settings footer), the Surf
  content layer with its 8 px top-left corner and Div top/left edge, a scrolling page at most 992 px wide with 28 px
  top / 36 px side padding, crumbs / 28 px Display heading / Mu lead.
- **Pages** (`ui/pages.slint`):
  - Home: hero card (76 px logo, soft AccSoft corner light, headline, lead, Start One-click / Choose changes, facts
    Tweaks / Apps you can remove / Changes applied), Get started tiles (One-click recommended in Acc, Guided,
    Optimize; 3 or 1 across), Quick settings list panel of the four AkariOS toggles with See all, Recent activity
    empty state.
  - Optimize: catalogue sections as 2-column cards (icon, header, first four Categories, count, chevron), Tools with
    the first three real tool cards, Legacy expander card.
  - Section page: Categories grouped as `Categories.psd1` says (`group-title`), count badge, line, chevron.
  - Category page: `SettingGroups.psd1` sections with headings, rest under More; Tweak cards with icon, name,
    description, mono id, pill (Recommended Ok/OkSoft, Windows default Sub/Mu, Custom WarnSoft/Tx), badges, restart /
    Safe Mode marks, What it changes button, and the Toggle switch / Choice combo (click cycles the choice) / Action
    button.
  - Search results (Enter in the search box), grouped Section › Category, empty state.
  - Quick toggles: QuickToggles.psd1 groups as two columns of list panels (one column under 720 px), header with
    Blob, name, "n of m on", rows with badge and switch, name opens its card.
  - Settings: Appearance (App theme, Accent colour combo, Animation effects), Settings files, Recovery (restore,
    logs, undo, check setup, support file), About expander with version, Check for updates / Update now and the links.
  - Install AkariOS chooser: two big tiles, "What One-click does" expander with the five phases, "Undo covers
    settings only" warning InfoBar.
  - Placeholders for Downloads, Install USB and ISO Builder with their real titles and leads, saying they are next.
- **State** (`src/main.rs`): `AppState` holds the catalogue, the value of each Tweak (in memory), history, the current
  view; `render` fills the Slint models. Navigation is `navigate` / `back` / crumbs; Actions are recognised but not
  run yet.

## Next

- **Phase 2, engine**: port the registry helpers (`Core/Registry.ps1`: Set-Reg / Remove-Reg, key rows, Entry / Mask
  parts, HKCU to the real user's hive), `Get-AkariState`, the Runner (Toggle / Choice / Action blocks → registry rows),
  and read the real States (Optimized / Default / Custom / Unknown) into the cards, Quick rows and Home's "Changes
  applied". Registry writes must go through a Rust module faked in tests, per rule 12.
- **Phase 3, catalogue actions**: Actions (restore point, winget installs, DISM features, cleanup, Services / Tasks /
  Startup lists), Safe Mode / restart phases (`Core/Phases.ps1`), presets (`Core/Presets.ps1`), history / Undo,
  Originals and "What it changes" details, drift check.
- **Phase 4, pages**: Downloads (Windows apps / External apps store cards, queues, install / uninstall / update all),
  Guided steps (Apps, Tweaks, Review, Run, Result), Install USB (Unattend Generator), ISO Builder wizard (six steps
  and operations), Power plan presets, Services / Tasks / Startup / Games / Disk views.
- **Phase 5, Windows integration and packaging**: CLI (`--apply`, `--revert`, `--preset`, `--dry-run`, `--list`,
  `--first-sign-in`, `--resume`), elevated start and single instance, log (akari.log, support file), update check,
  packaging (`native/` built with `cargo build --release`; still local-only), VM check by the user.
- Keep `native/tools/export-catalog.ps1` in step with `src/UI/*.psd1`: rerun it when the PowerShell catalogues change
  (unit tests fail when a Quick group, setting group or Category names lose their Tweak).
