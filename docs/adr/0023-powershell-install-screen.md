# Install AkariOS runs in the window (PowerShell app)

Decided 2026-12-30. Follows ADR 0022 and matches the native app's ADR 0021. The PowerShell app's One-click no longer
closes the window for a console: the install screen covers the shell while the AkariOS preset runs.

- **The install screen** (`UI/InstallRun.ps1`, added to `$Shell` as a full-window overlay): the liquid gauge is a
  clipped Acc fill rising with the overall progress; around it the phase, the Tweak running now, a per-phase
  progress bar, Applied / Already set / Skipped / Failed counters and the last outcomes. Restarting shows the 5 s
  countdown in the gauge; Done and Stopped show the result and one `Open AkariOS` button. Closing the window is
  refused while the install runs.
- **One-click starts it in the window** (`UI/Steps.ps1`): the confirmation, then the restore point rule and
  `Start-AkariInstallRun`; the preset is resolved and run in the GUI job (`Start-AkariJob`, `Shared` carries the Run,
  progress and error). The console hand-off after `ShowDialog` is no longer used by the GUI; the CLI presets, the
  ISO first sign-in and `-Resume` keep the console.
- **Resume**: a Run started in the window saves `Window = true` in `run.json`. `Set-AkariNextBoot` writes
  `-ResumeWindow` after a normal-mode phase (`Akari.ps1 -ResumeWindow`, the GUI opens on the install screen and
  resumes), and `-Resume` in the console for Safe Mode phases (the console `-Resume` keeps `Window`, so its next
  normal phase returns to the window). A normal launch with a saved window Run resumes it too.
- **Progress**: `Start-AkariPhases` fills the job's shared hashtable (`Phase`, `PhaseName`, `PhaseBoot`,
  `PhaseTotal`, `Restarting`, `RestartingAt`); `Set-AkariProgress` keeps `Done` / `Total` / `Step`; the Run's
  `Outcomes` are read live by the UI timer.

## Consequences

- Install AkariOS stays in the window for normal phases, with the countdown and the result screen; Safe Mode legs
  still show the console while Windows is in Safe Mode.
- `Core/Phases.ps1` Run JSON gains `Window` (old Runs load with `false`); `Set-AkariNextBoot` takes `-Window` as a
  third argument. Tests `RunPhases.Tests` (window resume), `Steps.Tests` (One-click starts the install screen and the
  window stays open), `Ui.Tests` (loads `InstallRun.ps1`), `InstallRun.Tests` (overlay, counters, phase strip, Stopped / Done, job start, Close).
- Still PowerShell side: the install screen is drawn in PowerShell/WPF (no new package); the liquid gauge is a
  rising fill, not the native sloshing surface.
