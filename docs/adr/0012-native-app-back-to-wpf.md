# The native app is WPF again

Superseded by ADR 0013 (2026-12-01: WinUI 3 again).

Decided 2026-11-30 (plan `docs/plans/2026-11-30-native-wpf.md`). Supersedes ADR 0009; ADR 0007 stands again as
written (C#, WPF on .NET 10, MVVM), its Look point included. The PowerShell app is not touched.

WinUI 3 cost more than it gave. The app carries workarounds for its faults (a NavigationView that throws "invalid
vector subscript" with no stack trace, high contrast events that fail in an unpackaged app and stopped it opening,
file pickers that fail elevated, pages that keep an old width), its errors have no stack traces, its Views can't be made
in a test, and it ships a 115 MB exe around the Windows App SDK. WPF is in .NET, runs elevated without special cases,
and its pages can be built in memory by the tests.

- **Kept**: `AkariOS.Core`, `AkariOS.Tweaks`, the CLI and consoles, the view models and their tests, the pages' layout.
- **Look**: the shared `src/UI` XAML (Theme.*, Icons, Motion, Controls, MainWindow's styles, Dialog's values) embedded
  and loaded through `AkariXaml`, as the first WPF app did: one look for both apps.
- **Controls** WPF lacks (InfoBar, ToggleSwitch, ProgressRing, SelectorBar, spacing panels) are the app's own, in
  `app/AkariOS.App/Controls`. No third-party UI library.

## Considered Options

- **Stay on WinUI 3**: rejected, above.
- **WPF's own Fluent theme** (`ThemeMode`): rejected; still experimental, follows the Windows accent, and would be a
  second look beside the PowerShell app's.
- **WPF-UI or another library**: rejected; a dependency to follow for a handful of controls.

## Consequences

- Changing `src/UI/*.xaml` can break the native app: its tests load every shared file and build every page.
- Acrylic glass becomes the PowerShell app's translucent fill (ADR 0011: no blur in WPF).
- The WinUI app stays on the local branch `native-app`.
