# Install AkariOS runs in the window; Safe Mode resumes in the console

Decided 2026-12-30. Supersedes ADR 0020's "One-click keeps the CLI" for the native app's Install AkariOS flow only.
Plan `docs/plans/2026-12-28-native-wpf-rust-ui.md` (addendum below). `src/` (the PowerShell app and its one-click)
is not changed; the native CLI (`--preset`), the ISO's first sign-in and the PowerShell app keep their consoles.

- **No terminal for One-click**: the window stays open after the restore point. `InstallViewModel`'s hand-off
  (`OneClickHandoff`) starts `InstallRunViewModel` instead of closing the window; the AkariOS / AkariOS Lite preset
  runs in phases off the UI thread (`Engine.Phases(...)` with a `RunWatcher`) and the window shows the install screen
  (`Pages/InstallRunView`) over the workspace.
- **The animated screen is the Dashboard's liquid gauge**: `LiquidGauge` / `LiquidSurface` (the Memory card's
  interactive liquid), bigger, with the level = overall install progress across all phases; still sloshes toward
  the pointer. A `LiquidSurface.Splash(strength)` ripple plays on a phase starting after the first and on the whole
  install finishing (not per change). Around it: the current phase, the Tweak running now, a per-phase bar, the
  per-phase strip (done ✓ / current crimson / to come), Applied / Already set / Skipped / Failed counters and the
  last five Outcomes sliding in. Restarting drains the liquid over the 5 s countdown; Done fills it and splashes;
  Stopped in Safe Mode and errors show the failures and a restart / close action.
- **Restarts resume in the window in normal mode, in the console in Safe Mode**: `PhaseRun.Window` is saved in
  `run.json`; `IRunBoot.Next(boot, window)` writes `--resume-window` (the WPF app opens on the install screen and
  resumes the saved Run) only when the next phase is a normal-mode phase. A Safe Mode phase writes `--resume`: the
  console (`RunConsole.Resume`, banner, live log, bar) shows the install is still going; its next normal-mode phase
  writes `--resume-window` again.
- **Watcher**: `RunWatcher` (`Phase`, `Each`, `Restarting` with a `RestartNotice`) is called on the Run's thread and
  handed to the UI thread; `Restarting` fires before `Boot.Restart(5)` sleeps, so the countdown is real.
- **Guards**: `ShellState.Locked` while the Run runs (other work waits), `ClosingGuard` refuses to close while
  installing/restarting, `MainWindow` ignores its shell keys under the overlay; `App.OneClick`,
  `Program.InConsole`'s One-click path and `MainWindow.CloseForOneClick` are gone.

## Consequences

- Install AkariOS never opens a terminal. A normal-mode restart reopens the app window by itself (RunOnce, elevated
  through a hidden PowerShell, one UAC prompt); a Safe Mode leg shows the familiar console until the PC is back in
  normal mode.
- CLI runs in phases (`--resume`) and Safe Mode changes started from Optimize stay on the console.
- Tests: `Core.Tests/RunsTests` (Window in run.json, the RunOnce argument per boot, the watcher), `App.Tests/
  InstallRunTests` (start, restart countdown, console Safe Mode resume, window resume to Done, nothing to continue,
  Stopped in Safe Mode, closing), `LiquidSurfaceTests` (splash), `RustUiPagesTests` (the view builds).
