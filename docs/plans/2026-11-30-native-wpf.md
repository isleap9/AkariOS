# The native app back on WPF

ADR 0012. `app/` only (local, git-ignored); `src/` is not changed. Reference: the WinUI app on branch `native-app`.

1. **Projects**: `UseWPF` in Framework and App; no Windows App SDK, WinUIEx or Behaviors packages. The Framework keeps
   what the App uses (navigation, settings, theme, dialogs' contract, messages, view model bases, collections, logging).
2. **View models** unchanged but for usings: `Visibility` = System.Windows; `InfoBarSeverity` and `ContentDialogResult`
   are the Framework's own enums with the same names.
3. **Views**: the WinUI XAML converted one to one: `x:Bind` to `Binding` (the page's DataContext is its view model),
   theme brushes to the shared keys (Tx, Mu, Ter, S1, Acc...), spacing through `Stack` / `Cells` panels.
4. **Shell**: MainWindow (own pane and nav list, Frame-less `ContentControl` host through `IPageHost`), Mica through DWM,
   dialogs as an overlay inside the window (one at a time), `Microsoft.Win32` file dialogs, `DispatcherTimer`.
5. **Tests**: the existing ones, plus STA tests that load the shared XAML and build every page in memory, dark and
   light, with no binding error. Nothing is shown (rule 12). The user checks on the VM.

## Status

Done 2026-11-30: projects, Framework, controls, look, shell, every view, the tests. Passed: the solution's tests, with
every page built dark and light and at narrow widths; a self-contained single-file publish (97 MB, was 117).

Not checked yet, on the VM: the first launch, Mica and the caption in both themes, dialogs and the keyboard, the file
dialogs elevated, One-click's hand-off to the console, an update restarting into the new exe, high contrast, long lists
(Services with Show all: the lists are not virtualized).

Differences from the WinUI app: glass is a translucent fill (no acrylic blur); text in descriptions isn't selectable;
expanders open without an animation; a page's picks under a SelectorBar change without sliding.

## One-click, as the PowerShell app's (357096f)

2026-11-30: a Run of several removals reads the PC once, removes the Optional features and the Windows features in one
dism call each (those left one by one) and the provisioned copies together; each change is timed, written to akari.log
as it comes, and the summary names the slowest; a Store app's settings hive is tried again for 3 seconds; the reg.reg
Action names the keys Windows refused; the startup cleanup is one TrustedInstaller call. The preset, reg.reg, the dropped
pauses and the final restart's 5 seconds come from the shared files or were there. Not the same: the capabilities are
read through the DISM API, which has no LimitAccess.

## Quick toggles and the sidebar

2026-12-01, in both apps. So "`src/` is not changed" above holds for the port only.

- Quick toggles: its own page in the pane, under Optimize. Glass panels of Toggles in two columns (one when narrow), the
  list in `src/UI/QuickToggles.psd1`. A row is the Catalogue card of that Tweak in a compact look, so it acts, queues, asks
  and waits for Safe Mode the same way. Home's Quick settings are four of these rows and See all.
- Five new Tweaks, all Advanced only (`Guided = $false`), none in the AkariOS preset: Wi-Fi, Bluetooth, Windows VPN and
  Printing off (`Advanced/Services/Files/switches.psd1`), Clipboard history. `advanced-services-off` sets the same
  services, so their State is what the PC has; switching one back gives Windows' start type, whoever turned it off.
- Native only: Optimize's list in the pane closes (the chevron, or a click on Optimize on its own page) and stays closed
  until opened.

Not checked yet, on the VM: all of it.
