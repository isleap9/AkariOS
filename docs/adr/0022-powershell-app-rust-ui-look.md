# The PowerShell app takes the Rust UI look

Decided 2026-12-30. Supersedes the WinUI 3 look of ADR 0008 / ADR 0016 for `src/` (the PowerShell app's UI only; the
engine, Tweaks and CLI are unchanged). The reference is the native app's look since ADR 0020:
`app/AkariOS.App/Look/Theme.Dark.xaml`, `Theme.Light.xaml`, `Typography.xaml`, `Controls.xaml`, `AppStyles.xaml` and
`MainWindow.xaml` (itself the Rust UI in `native/`, which stays reference only).

- **One look for both apps**: the Rust UI's red, black and white. Dark `#0A0A0C` background, `#131316` cards,
  `#222227` raised controls, `#E11D2E` red / `#C9182A` fill, muted `#A1A1AA`; the light theme is the same red on
  paper. `src/UI/Theme.Dark.xaml` and `Theme.Light.xaml` carry the native tokens (and the WinUI key names the
  PowerShell pages already use are mapped to them, so every DynamicResource follows).
- **Type**: Inter for text and Space Grotesk for headings, Consolas for ids. The OFL TTFs are in
  `src/Assets/Fonts` (copied from the native app's `Assets/Fonts`, with their OFL texts) and loaded from disk by
  `UI/Shell.ps1` into the window's `FontDisplay` / `FontText` / `FontSmall` / `FontMono` resources. Windows' own
  fonts are no longer required.
- **Motion**: the Rust UI's timings (`Fast` 150 ms, `Base` 320 ms, `Slow` / `Page` 500 ms, `Stagger` 35 ms,
  `Ease` cubic-bezier(.2,.8,.2,1), `Exit` .55,.55 0,1) in `UI/Motion.xaml`.
- **Shell**: flat `Bg` (no Mica), 42 px title bar with the AkariOS wordmark, floating 232 px sidebar with
  `Sidebar` fill, 1 px `SidebarLine` edge and 20 px corners, the link-shaped corners gone, the 30 px Space Grotesk
  page heading, the 32 px page padding and the `ContentGlow` red corner glow. The navigation is monochrome (Mu
  icons, white on the selected crimson pill) with group captions Home / Tweaks / Tools / App, and a Restore point
  card above Settings.
- **Controls**: the native metrics the PowerShell pages build on: 16 px cards and panels, 10 px corners on buttons
  (40 px high) and inputs, 48 x 28 switches with a 20 px thumb, 22 px check boxes and radios, 40 px comboboxes,
  14 px list panels, and the red fill on accent buttons.
- **Dashboard and Install AkariOS (ADR 0022 follow-ups)**: Home is the native Dashboard (Welcome back hero,
  CPU load chart, Memory liquid gauge, System and Storage C: cards, Since AkariOS) with live reads through
  `UI/Dashboard.cs` (`Akari.Dash`: kernel32 calls + registry names) plain WPF shapes for the chart, and the
  native gauge's liquid simulation ported to C# 5 (`UI/LiquidGauge.cs`: it follows the pointer),
  no new package. Install AkariOS has the compact Standard / Guided cards, the browser row and the in-page
  Customize screen (`UI/Steps.ps1`); One-click starts the in-window install screen (`UI/InstallRun.ps1`, ADR 0023).
- **Page layouts (2026-12-30)**: the pages take the native app's composition too: Lucide outline icons
  (`build/LucideIcons.ps1`, in place of Fluent System Icons), the account and search at the top of the sidebar, our own
  caption buttons, the red-edged hero on every page, a status line at the bottom. Optimize opens on a Category with the
  Sections and Categories as chips over a grid of cards and one Apply recommended per page (only AkariOS settings);
  Legacy is one of its Sections. Downloads groups its apps by type in folds with one search box and a sort; Install USB
  has the drive card and full-width sections; the ISO Builder has step chips, two-column modes and its own footer in the
  page. Dialogs, toasts, InfoBars and the list pages follow the same cards.
- **Window corners**: Windows 11's rounded corners are asked for (DWM attribute 33), as the native app does.
- **Still only in one app**: Graphics cards (native, its engine is C#; One-click Lite is in both since ADR 0024); Import / Export, the
  drift check, Accent colour, Animation effects and Guided's Tweaks step (PowerShell). Downloads' View dropdown, which
  does nothing yet in the native app, is left out.
- **Tests**: `tests/Ui.Tests.ps1` is updated to the Rust UI values (theme tokens, fonts shipped and loaded, radii up
  to 20 px for the sidebar, 40 px buttons, 30 px heading, 232 px pane, 42 px title bar, 150/320/500 ms motion).

## Consequences

- One look for both apps; `src/UI` no longer tracks ADR 0016's flat WinUI 3 rules. The native app's own pages remain
  the reference for layout and behaviour.
- The release zip ships `src/Assets/Fonts` (Inter and Space Grotesk, OFL). No new dependency: plain WPF resource
  lookups and TTF files.
- `src/UI/Theme.Light.xaml` follows the native light theme (`#F3F3F5` background, white cards).
