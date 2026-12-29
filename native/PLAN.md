# AkariOS Rust app: full plan

Read this first, then `DESIGN.md` (colors, shape, motion) and the repo's `AGENTS.md` and `docs/GLOSSARY.md`.

## 1. Goal
A Tauri 2 app in `native/` with the new red, black and white look and fluid motion, doing what the PowerShell app does today.

## 2. What exists
- `src/` is the PowerShell 5.1 + WPF app: engine in `src/Core`, tweaks in `src/Tweaks`, presets in `src/Presets`.
- The old C# WinUI 3 app (`app/`) is git-ignored and local only.

## 3. Key decision: reuse the engine
Do not port tweaks to Rust. There are over 800 tweak files, and `src/Core` already handles state, Apply, Revert, history, undo, restore points and restarts. A second copy would drift and break machines.

    HTML/CSS/JS  --invoke-->  Rust (Tauri)  --JSON lines-->  Bridge.ps1  -->  src/Core + src/Tweaks

- `native/bridge/Bridge.ps1` runs in one long-lived `powershell.exe` (5.1) with `-NoProfile -NonInteractive -ExecutionPolicy Bypass`.
- It dot-sources the Core files and loads tweaks the way the GUI branch of `src/Akari.ps1` does, including legacy tweaks.
- It sets the same `$AkariExpectedPath`, `$AkariHistoryDir`, `$AkariOriginalsPath`, `$AkariTweaksCache` and `$AkariRoot`, and uses `Test-AkariSingleInstance`, so both apps share state and never run together.
- `src/` is read-only for this work. If the engine needs a change, stop and ask.

## 4. Protocol
One JSON object per line. Protocol lines from the bridge start with `@@AKARI@@`; every other stdout line is log text (tweaks use `Write-Host`).

    -> {"id":1,"cmd":"apply","ids":["gaming-game-mode"]}
    <- @@AKARI@@{"id":1,"ok":true,"data":[{"Id":"gaming-game-mode","Outcome":"Applied","Reboot":false,"Message":""}]}

| Command | Engine function to use |
|---|---|
| catalog | `Get-AkariTweaks`, `Import-AkariLegacyTweaks`, `New-AkariCatalogue` |
| state | `Get-AkariState`, `Get-AkariChoiceValue` |
| apply, revert | `Invoke-AkariRun`; `Invoke-AkariTweak` for a Choice value |
| dryrun | `Get-AkariDryRunLines` |
| restorepoint | `New-AkariRestorePoint` |
| undo | `Get-AkariUndoPlan`, `Invoke-AkariUndo` |
| preset | `Find-AkariPreset`, `New-AkariPresetRun`, `Start-AkariPhases` |

Check each function's real parameters in `src/Core` before calling it.

Rust side: one queue (one change at a time), a timeout for status reads only (never kill a running change), restart the bridge if it dies, stream log lines to the UI as events.

## 5. Pages
Same navigation as today, with the new look.

| Page | Content |
|---|---|
| Home | System info, restore point status, pending restart |
| Install AkariOS | The AkariOS preset: confirmation, restore point, phases |
| Optimize | Sections Optimize, Customize, Hardware, Advanced, Tools; categories from `UI/Categories.psd1` |
| Quick toggles | Panels from `UI/QuickToggles.psd1` |
| Downloads | Apps install and remove (the debloat) |
| Install USB, ISO Builder | Last phase |
| Settings | Version, logs, import and export |

Convert `.psd1` data to JSON in the bridge. Do not copy it into JavaScript.

Controls by tweak kind: Toggle = switch, Choice = dropdown, Action = button, Group = list with checkboxes. Show Risk badges and the `Confirm` text before running. Long lists must render only visible rows, so animations stay smooth.

## 6. Safety rules
1. The app runs as administrator (manifest set in `build.rs`).
2. The UI sends ids and Choice values only. Rust checks them against the catalog. No script text crosses from the UI.
3. A restore point before the first change of a run. If it fails, ask.
4. A switch moves to its new position only after the engine reports the state.
5. Installed builds keep scripts in a folder only administrators can write (Program Files).
6. Test changes in a Windows VM with a snapshot, never first on your own PC.

## 7. Layout
    native/
      src/         index.html, css/, js/{app.js,pages/,components/}, fonts/
      src-tauri/   build.rs, tauri.conf.json, src/{main.rs,bridge.rs,commands.rs}
      bridge/      Bridge.ps1
      tests/       Bridge.Tests.ps1 (Pester 3.4, like the repo's tests)

No file over about 300 lines. Add `/native/` to `.gitignore` if it should stay private like `app/`; otherwise ignore only `native/src-tauri/target/`.

## 8. Setup
1. Visual Studio Build Tools with "Desktop development with C++".
2. Rust through rustup (MSVC toolchain).
3. `cargo install tauri-cli --version "^2" --locked`
4. `cargo tauri dev` from `native/`.

Tauri 2 only, no npm: set `app.withGlobalTauri: true`, `build.frontendDist: "../src"`, and use `window.__TAURI__.core.invoke`.

## 9. Phases
Finish and check one before starting the next.

| # | Build | Done when |
|---|---|---|
| 1 | Empty window, custom title bar, admin manifest | Opens elevated; minimize, maximize, close and drag work |
| 2 | Tokens, sidebar, page switching, components on fake data | Matches the mockup; motion smooth; reduced motion respected |
| 3 | Bridge: catalog and state only | Tweak count matches `Akari.ps1 -List` plus legacy entries you can account for; Pester tests pass |
| 4 | Apply and revert for one Toggle, with restore point and log | Works in the VM and survives an app restart |
| 5 | All Optimize pages, search, Choice and Action | Every category opens; no load errors |
| 6 | Quick toggles, Home, Downloads | State matches the PowerShell app |
| 7 | Presets and Install AkariOS with restarts | Full run completes in the VM, including Safe Mode |
| 8 | Undo, history, import, export | Undo restores what a run changed |
| 9 | Install USB and ISO Builder | A built ISO installs in the VM |
| 10 | Packaging | Installer works on a clean VM |

Watch for: tweaks that prompt or open their own window (they can hang a non-interactive host; list them and ask), and Guided steps that exist only in the WPF UI.

## 10. How to work with DeepSeek
One phase per session. Start each with:

> Read native/PLAN.md and native/DESIGN.md. Do phase N only. Work only inside native/. src/ is read-only. Before coding, list the files you will create or change. After coding, run cargo check and the tests, and tell me how to verify "Done when".

Commit after every phase that passes.
