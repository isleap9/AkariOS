# The native app is WinUI 3 again

Decided 2026-12-01. Supersedes ADR 0012; ADR 0009 stands again as written. The PowerShell app stays the main app and is
not touched.

The user prefers WinUI 3: its controls, motion and acrylic come with it, where the WPF app rebuilt them by hand.

- **Taken back**: `AkariOS.App`, `AkariOS.Framework` and their tests from the local branch `native-app` (1.6.2).
- **Kept from the WPF app**: `AkariOS.Core`, `AkariOS.Tweaks` and their tests (1.7.0), and the Quick toggles page, ported
  to WinUI.
- The WPF app stays on the local branch `native-wpf`, complete at 1.7.0.

## Consequences

- The costs ADR 0012 lists come back: the NavigationView selection workaround, high contrast followed through
  `UISettings`, UI errors without a stack trace, no page built in a test (`PagesTests` is gone), an exe of about 111 MB.
- Cards are a translucent fill, not acrylic: many live acrylic cards inside a page's entrance flickered. Acrylic stays on
  the page footers and toasts. The Aurora light is the window's, not each page's.
- File pickers are `Microsoft.Windows.Storage.Pickers`, which work elevated.
- The native app no longer reads `src/UI/*.xaml`; it still reads `src/UI/*.psd1` (`QuickToggles.psd1`, `Unattend.psd1`,
  `Categories.psd1`).
