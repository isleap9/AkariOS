# Native app: WPF with the Rust UI (no webview, CLI One-click)

Decided 2026-12-28. ADR 0020 (`docs/adr/0020-native-app-wpf-rust-ui.md`). Active app: `app/` (`AkariOS-Native.exe`, C#
WPF on .NET 10). `src/` is not changed. UI reference: `native/` (GPUI screens in `native/src/*.rs`, tokens in
`native/src/css/tokens.css`, shell in `native/src/main.rs`, `native/DESIGN.md` and `native/preview.html`). Reference
only: no Tauri, no WebView2, no HTML/CSS/JS runtime, no Rust in the app.

## Non-negotiables

- **WPF only** (`UseWPF`, .NET 10); no UI kit/webview added. Everything in `app/AkariOS.App` is XAML + C#.
- **Existing engine and view models stay**: `AkariOS.Core`, `AkariOS.Engine`, `AkariOS.Catalog`,
  `AkariOS.Framework`, the non-UI tests and the CLI. The WPF port changes look/views, not tweak behaviour.
- **One-click keeps the CLI**: `StartOneClickAsync` gathers the picks and closes the window; `Program.InConsole` /
  `RunConsole.OneClick` runs the AkariOS preset in its console. Do not move One-click into the WPF window.
- **No regressions while porting**: app tests stay green; pages already ported keep working.

## Look to port (from `native/`)

Tokens (`Theme.Dark.xaml` / `Theme.Light.xaml`, same keys in both; no hex outside those files):

| Token | Dark | Light |
|---|---|---|
| Bg | `#0A0A0C` | `#F3F3F5` |
| Pane / Sidebar | `#0F0F12` | `#F8F8FA` |
| Card | `#131316` | `#FFFFFF` |
| Raised | `#222227` | `#ECECF1` |
| Line | `#26262B` | `#E2E2E8` |
| Off | `#3F3F46` | `#C8C8D0` |
| Acc / fill | `#E11D2E` / `#C9182A` | `#C8102E` / `#C8102E` |
| AccText | `#FF3B4A` | `#A50D25` |
| Tx | `#FFFFFF` | `#111114` |
| Mu | `#A1A1AA` | `#5F6170` |
| Selected | `#24090D` | `#FDE8EC` |

Fonts: Inter (text) and Space Grotesk (headings), local TTFs from `native/assets/fonts`, fallback Segoe UI.
Type scale: page title 30 px / 650, section title 16 px / 600, body 14 px, muted 12–13 px, mono Consolas 12 px.

Shell: custom 42 px title bar (wordmark `AkariOS` with red `OS`, right-aligned 46 x 41 px caption buttons whose
close hovers red) over a floating 232 px sidebar (12 px inset, 20 px corners, 18/12 px padding, user avatar + name,
group labels Home / Tweaks / Tools / App, 40 px nav rows with 10 px corners and 6 ms red pill indicator, Restore
point card at the bottom) beside the scrolling content (radial red glow top-right at ~9 %, page max 1120 px, padding
28 px 32 px 44 px). Page header: 30 px heading, muted lead, actions on the right.

Components: cards 16 px corners, 1 px line stroke, 18 px padding, hover lift `translateY(-3px)` with red border and
soft red shadow; buttons 40–44 px high, 10 px corners, primary red fill (`#C9182A`), pressed scale .96; switches
48 x 28 px red track with 22 px white knob translating 20 px; chips 34 px pills; toasts bottom-right, raised card,
1 px red border; dialogs 440 px, 16 px corners. Motion as `DESIGN.md`: page enter 500 ms `cubic-bezier(.2,.8,.2,1)`
with 16 px rise, card stagger 35 ms, sidebar pill 420 ms spring, switch 320 ms spring, card hover 280 ms, press 150 ms;
reduced motion / Animation effects off stops animation. (Tokens and motion values come from `native/src/css` /
`native/src/theme.rs`; replace 1.3.0 values in `app/AkariOS.App/Look` and `MainWindow.xaml`.)

Pages/nav (from the Rust UI): Dashboard, Install AkariOS, Optimize, Quick toggles, Downloads, Install USB, ISO
Builder, Settings; sidebar groups Home (Dashboard), Tweaks (Install AkariOS, Optimize, Quick toggles), Tools
(Downloads, Install USB, ISO Builder), App (Settings). Keep names/routes the existing view models expect (`Home`,
`Downloads`/`Software`, `Unattend`, `Iso`, etc.) and only restyle the visible labels.

## Phases

### Phase 0 — plan/docs (done 2026-12-28)
ADR 0020, this plan, `AGENTS.md`, `app/AGENTS.md`, `native/README.md` updated; ADR 0018/0019 marked superseded.

### Phase 1 — WPF look and shell
Done 2026-12-28 (look/shell slice; pages are Phase 2):
- `Look/Theme.Dark.xaml` / `Theme.Light.xaml` now carry the Rust UI tokens (same keys in both, plus `Fill`,
  `Selected`, `Sidebar`, `SidebarLine`, `NavHover`, `S1`, `S2`, `ContentGlow`).
- `Assets/Fonts` has Inter and Space Grotesk (with OFL texts); `Typography.xaml` uses Space Grotesk for display,
  Inter for text and Consolas for ids; `Motion.xaml` has the Rust durations (`Motion.Pill` 420 ms, `Fast` 150 ms,
  `Base` 320 ms, `Slow` 500 ms, `Stagger` 35 ms) and spring easing.
- `MainWindow.xaml` is the Rust shell: 42 px title bar (logo + AkariOS wordmark, 46 x 41 caption buttons), floating
  232 px sidebar (Windows picture/name only, sidebar search, Home / Tweaks / Tools / App groups, sliding red nav pill
  animated 420 ms, Restore point card) and content area with the red corner glow and slim status line; `MainWindow.xaml.cs`
  builds the nav, loads the account and moves the pill. No options menu; pages and routes stay wired.
- Shared controls updated to the Rust metrics: 10 px / 40 px buttons with the `Fill` primary, 16 px cards, 10 px
  rounded fields, slimmer banner (no icon), radius 16 mode cards / notice.
- Removed the duplicate page `Banner` from Settings and Optimize (the shell header names them).
- Verified: `dotnet build app\AkariOS.App` succeeds; `LookTests` and `MainWindowTests` pass (6/6); full App tests
  keep the same 12 pre-existing failures from the working-tree `src/` edits (255 pass).
Rest: pages are restyled and built in Phase 2.

### Phase 2 — port the pages to the Rust UI look
In progress 2026-12-28:
- Built and wired the main WPF pages against the existing view models:
  - `HomePage`: update/drift bars, hero (facts, One-click / Choose changes), Since AkariOS, Get started tiles,
    Quick settings Tweak cards, This PC facts, Recent activity.
  - `DownloadsPage`: Windows apps (Remove apps lists, Select recommended / AkariOS / Clear, Only installed, Remove)
    and External apps (toolbar with selection, Sort/View, Refresh, Update all, sections and store-style cards).
  - `InstallPage`: chooser (One-click / Guided, One-click phases and warning), Guided Apps step (Remove/Install
    tabs, lists, filter, Only installed, quick picks), Tweaks step (Quick select presets, Clear, Save preset,
    Show current state, filter, Sections > Categories expanders, row checkbox / Choice combo), Review, Run,
    Result and footer.
  - `UnattendPage`: drive bar (drive list, Refresh, Save to USB / folder), error bar, Open file / Reset, and the
    whole Unattend Generator form built from `UnattendForm` bindings (sections, radio branches, checks, inputs,
    selects, multi-selects, accounts, scripts, components, bloatware; visibility gates and growing rows).
  - `IsoPage`: six-step wizard (mode cards, Windows image with file / Microsoft / UUP Dump / Massgrave sources,
    folder and edition, Components with removal groups and Custom lists, Build settings / answer file / AkariOS /
    build switches, Review cards, Create ISO stages and operations, result / error, Back/Next footer).
- `MainWindow` now routes Home, Software (Downloads), Install AkariOS, Install USB and ISO Builder to these pages
  and hides its own header where the page has one.
- Shared styles now apply to the existing Settings, Catalogue, Optimize and Quick toggles pages.
- Live list views added as WPF controls and placed inside `CataloguePage`'s group template:
  - `ServicesListView` (filter, search, restore defaults, start type combo, Start / Stop, state lines),
  - `TasksListView` (filter, Show all, AkariOS / Windows default, switches),
  - `StartupListView` (filter, switches, Remove),
  - `GamesListView` (search, switch list, Remove, Play / Shortcut, Add a game),
  - `DiskListView` (drive, Scan / Stop, biggest folders and files with share bars and Open),
  - `PickListView` (drivers / disconnected devices lists: filters, selection, action / second action, Refresh).
- `GraphicsPage` built and routed (facts, live numbers, tuning sliders, fan speed / fan curve, try / keep / back,
  defaults, driver restart, profiles and sign-in), with a `Graphics cards` Tools nav item.
- Catalogue's old "coming next batch" notice now only applies to the Explorer / Theme views (still future work).
- Verified: `RustUiPagesTests` builds and loads the pages, including Catalogue pages with live lists and Graphics
  (1/1); App tests 256 pass with the same 12 pre-existing failures from the working-tree `src/` edits.
- Follow-up polish done 2026-12-28: Dashboard rewritten to the Rust GPUI layout (Welcome back hero + Optimize now,
  CPU load card with chart, Memory card with animated liquid gauge, System card, Storage C: card; live stats via
  `ISystemStats` / `LiveSystemStats` polled each second); window corners rounded via DWM; ProgressBar, Slider,
  Expander cards and colour swatches rounded; Games switches / PickList checkboxes themed.

### Phase 3 — engine and One-click
Verified 2026-12-28 on the developer machine (no GUI or CLI launched there; VM check remains for the user):
- Every new page reads/writes only through the existing view models / `Engine`: Home (HomeViewModel), Downloads
  (DownloadsViewModel), Install (InstallViewModel), Unattend (UnattendViewModel + UnattendForm), Iso
  (IsoBuilderViewModel), Graphics (GraphicsViewModel), Catalogue live lists (Services/Tasks/Startup/Games/Disk/
  Pick list VMs), Theme (WindowsThemeViewModel) and Explorer (ExplorerViewModel). No tweak logic in XAML or
  code-behind.
- One-click keeps the console CLI path unchanged: `InstallViewModel.StartOneClickAsync` collects the picks and
  calls `OneClickHandoff` (window closes), `Program.Main` then runs `InConsole(console => console.OneClick(engine,
  preset))`; `RunConsole.OneClick` is the same `RunPreset` path `Resume` / `FirstSignIn` / `--preset` use. Covered
  by `InstallTests` (One-click picks / handoff) and `CliTests` (`RunConsole.OneClick`); the PowerShell `src/`
  CLI is untouched.
- Theme/Explorer dedicated views built (`ThemeView`, `CatalogSettingsView`) and embedded in Catalogue when
  `IsThemeView` / `IsExplorerView`; the old "coming next batch" notices are gone. Services page keeps both the
  WinMint/Winhance service cards and the live services list.
- `RustUiPagesTests` now builds all pages, Catalogue pages with live lists, ThemeView and CatalogSettingsView in
  memory (1/1 pass). App tests: 256 pass, same 12 pre-existing failures from working-tree `src/` edits (no new
  failures).

### Phase 4 — clean-up and VM check
Clean-up done 2026-12-28:
- Tauri / webview pieces in `native/` clearly marked retired (`OBSOLETE.md` in `native/src-tauri`, `native/bridge`
  and `native/ui`; `WEB-RETIRED.md` in `native/src`; `native/README.md` states reference-only).
- Confirmed `app/` projects reference no WebView / WebView2 / Tauri / Rust / Windows App SDK packages and no
  WebBrowser control appears in any WPF XAML. The app is pure WPF on .NET 10.
- Fresh dev publish: `dist\AkariOS-Native-dev\AkariOS-Native.exe` (self-contained folder for a VM copy).
- Docs/AGENTS updated; tests: App 256 pass with the same 12 pre-existing `src/`-driven failures; LookTests,
  MainWindowTests and RustUiPagesTests pass.

Final UI pass (2026-12-29): all pages share the 32 px page frame and the Rust card/control look:
- Settings keeps its original row-card layout (the card-grid experiment was reverted on request).
- Quick toggles uses compact list-row panels with the group icon blob, count, state pill and switch; a name opens
  the full card.
- Downloads uses app cards with large icons (60 px tile, package-icons from `isleap9/package-icons` embedded under
  `Assets/PackageIcons`, with the `src/Assets/Apps` icons as fallback), responsive CardGrid sections, selected-card
  accents and click-anywhere selection; Windows apps uses the same cards. `AppIconView` is also used by Guided's
  app lists and the ISO image lists.
- Home shows the live Dashboard cards (CPU load, Memory, System, Storage C:) and Since AkariOS; Quick settings and
  Recent activity were removed from the dashboard on request.
- The Rust UI Optimize page is used for Optimize, Customize, Hardware, Advanced and Tools: hero
  with Section (white) + Category (crimson) + count + search box, Section chips, Category chips, a responsive grid of
  the PowerShell app's Tweak cards (`TweakCard`: Category icon, name, description + mono id, control on its own row
  so long names never squeeze, badges/marks and state), the PowerShell app's `Categories.psd1` placement/order and
  `SettingGroups.psd1` sections (no WinMint catalog replacement on the pages), Power's value presets
  (`PowerPresets.psd1`), and the live lists (Services, Tasks, Startup, Games, Drivers/Cleanup picks, Disk) under
  their Category. `Optimize` opens its first Category page like the Rust UI; the shell header is hidden on these
  pages.
- The shell plays the 500 ms page enter (opacity + 16 px rise) unless animations are off; `HoverCardBorder` and
  `CardButton` lift 3 px on hover; `PillRadio` is the Rust 34 px chip; Controls' manual rows are 16 px cards.
- Install USB and Graphics cards use the shell header (no duplicated page title); every page fills the content
  width with consistent padding.
- Tasks defaults to the FR33THY / ZOICWARE suggestion list (tasks.psd1), matching its "Show all" switch.
- The status line's determinate progress fill is anchored left (it was centered by WPF's Grid layout).
- Apply recommended is one button per Category page (the per-section buttons are gone) and only sets the
  AkariOS-tagged settings that differ (Advanced / Safe Mode ones stay for their own switches).
- The sidebar's Tweaks group has only Install AkariOS, Optimize and Quick toggles; the five Optimize Sections open
  from the Optimize page's chips and breadcrumbs (every catalogue page selects Optimize).
- Removed the radial ContentGlow overlay from the Home and Catalogue hero banners (it showed as a red rectangle);
  the content area's corner glow stays.
- Downloads has its own Rust hero banner (icon, "Down" + "loads", lead); the shell header stays hidden there.
- Removed the dead WinMint catalog UI and old overview: `ThemeView`, `CatalogSettingsView`, `ExplorerViewModel`,
  `WindowsThemeViewModel`, `CatalogRuntime`, `CatalogPages`, `OptimizePage` / `OptimizeViewModel`, the per-section
  Apply recommended leftovers on `CatalogueGroup` and `TopGroups`; `Theme` / `Explorer` pages stay the PowerShell
  Tweak cards.
- Reduced motion: when Windows' animation effects are off, the motion tokens load as zero durations (and the nav
  pill / page enter skip their code animations), so every template animation is instant too.
- TrustedInstaller's process start (`schtasks`, `cmd` cleanup) now enables SeAssignPrimaryToken, SeIncreaseQuota
  and SeTcb on the SYSTEM impersonation token and falls back cleanly to CreateProcessAsUserW when Safe Mode has no
  Secondary Logon (and when the session move isn't available).
- Redesigned Graphics cards, Install USB and ISO Builder in the Rust UI look:
  - Graphics cards: hero banner, card heads with maker pill, fact and live-number tiles, tuning panels for power/clocks and fans, a clean profile/sign-in panel.
  - Install USB: hero banner, drive bar card, styled section expanders with glyphs and changed/default pills, and roomier form controls.
  - ISO Builder: hero banner with lead and image summary, a styled stepper, mode cards with selected accent, field panels for each image source, card-based removal/lists/settings/review/build steps and a card footer.
- Removed the search box from the Catalogue hero banner; the sidebar search shows live suggestions (up to six, "No tweaks match." when empty, See all results) and Enter opens the full results page.
- Install AkariOS and Quick toggles redesigned in the Rust UI look: hero banners, mode chooser cards, Guided
  stepper pills, card toolbars, card-based app/tweak/review/run/result sections and the card footer; Quick toggles
  gained the hero banner, summary pill and refreshed panel headers.
- Settings gained its hero banner (`App` + `settings`).
- The first-run restore point offer now also skips when an AkariOS restore point already exists on the PC, and
  uses a fresh settings key so returning testers see the first-run question once.
- App tests: 264 pass, 0 failed; full native solution: 958 pass. Fresh dev publish:
  `dist\AkariOS-Native-dev\AkariOS-Native.exe`.

### Phase 5 — Install AkariOS in the window (2026-12-30, ADR 0021)
- One-click no longer closes the window for a console: `OneClickHandoff` starts `InstallRunViewModel` and the window
  shows `Pages/InstallRunView` (the Dashboard's `LiquidGauge` filling with overall progress; splash on phase change
  and on Done; restarting drains the liquid over the 5 s countdown; Done / Stopped / Failed results in the screen).
- Normal-mode phases resume in the window after a restart (`--resume-window`, `PhaseRun.Window` in `run.json`,
  `RunBoot.Next(boot, window)`); Safe Mode phases resume in the console (`--resume`) so the user sees the install is
  still going. `RunWatcher` on `Engine.Phases` gives the screen the phases, each Outcome and the restart notice.
- Tests: `InstallRunTests`, `RunsTests`, `LiquidSurfaceTests`, `RustUiPagesTests`.

Remaining (the user's VM check; rule 12: never run the GUI/CLI on the developer's PC):
- Elevated start, Install AkariOS install screen (Standard, Lite, restart into Safe Mode console, window resumes),
  Settings, Downloads, Install USB, ISO Builder, dark / light / reduced motion.
