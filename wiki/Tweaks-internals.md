# Tweaks & internals

AkariOS is built around a small engine and a data-driven catalogue: every Tweaks is a file that returns a PowerShell hashtable, and the GUI, the CLI, the presets and the individual scripts are all built from those files. The vocabulary is in [`docs/GLOSSARY.md`](https://github.com/isleap9/AkariOS/blob/main/docs/GLOSSARY.md); the engine rules are in [`AGENTS.md`](https://github.com/isleap9/AkariOS/blob/main/AGENTS.md) and the decisions in [`docs/adr/`](https://github.com/isleap9/AkariOS/tree/main/docs/adr).

## Tweak files

One file per Tweak, at `src/Tweaks/<Section>/<Category>/<Name>.ps1` (data-list Groups have one data file instead). A Tweak returns a hashtable with an `Id`, `Name`, `Section`, `Category`, `Kind`, `Risk`, `Description`, and its setting:

```powershell
# src/Tweaks/Advanced/Tuning/Win32PrioritySeparation.ps1
@{
    Id          = 'win32-priority-separation'
    Name        = 'Win32 Priority Separation'
    Section     = 'Advanced'
    Category    = 'Tuning'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Reboot      = $true
    Description = 'How Windows splits CPU time between foreground and background work.'
    Registry    = @{
        Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\PriorityControl'
        Name = 'Win32PrioritySeparation'
        Type = 'DWord'
    }
    Choices     = @(
        @{ Value = 0x26; Label = '0x26 short, variable, 3:1' }
        @{ Value = 0x28; Label = '0x28 short, fixed' }
    )
    Recommended = 0x26
    Default     = 2
}
```

### Kinds

| Kind | Meaning | UI |
|---|---|---|
| **Toggle** | Applies and reverts, and its state can be read. | A switch. |
| **Choice** | More than two values; has `Choices`, `Recommended` and `Default` (and `Editable = $true` for a free value). | A drop-down. |
| **Action** | One-shot with no Revert: install, removal, cleanup, check, open. | A Run / Open button. |
| **Group / Entry** | Data-list Group (Store apps, Optional features, Windows features, Store installs) whose rows become Tweak Entries `<group>/<name>`. | A list with checkboxes. |

### Properties

| Property | Meaning |
|---|---|
| `Id`, `Name`, `Section`, `Category`, `Description` | The Tweak's identity and placement. |
| `Kind`, `Risk` | Toggle / Choice / Action; Safe / Caution / Advanced. |
| `Registry` | One row or a list of rows: `Path`, `Name`, `Type`, `Value`, `Default`, or for a Toggle whose value is shared: `Entry` (one `name=value;` string entry) or `Mask` (bits of a Binary value). |
| `Apply`, `Revert`, `Detect` | Script blocks for code-backed Tweaks (or for toggles with a `Detect` and row writes). A Toggle must have a Revert path. |
| `Before`, `After`, `Prepare` | Extra code around a Tweak: `Before` / `After` (after re-applying rows, with `$AkariMode`), `Prepare` before Safe Mode. |
| `Requires` | A requirement in `$AkariRequirements`: Win10, Win11, Laptop, Desktop, Home, Pro, NVIDIA, AMD, Intel. An unmet requirement leaves the Tweak out. |
| `Reboot`, `Explorer`, `SafeMode` | Marks: a restart is needed; Explorer must restart; only works in Safe Mode. |
| `AkariOS = $true` | Part of the AkariOS preset. A test keeps the preset equal to the marks. |
| `Guided = $false` | Shown on Optimize > Advanced only (default: Guided too). |
| `Winget`, `WingetSource`, `AppType`, `RemoveWith`, `Button` | Install, category, removal link, and Open-button details for Actions. |

### Registry rows

- Paths are literal: `HKLM:\SOFTWARE\Classes\*` is the "all files" key, never a wildcard.
- `HKCU:` always maps to the real logged-in user's hive (`HKEY_USERS\<sid>`), even when AkariOS is elevated as another admin account.
- The unnamed value is `Name = '(default)'`.
- `Binary` values can be written as hex text (`'ab,01'`).
- A row that Windows denies reading is left out; an unreadable State is `Unknown`.
- A Toggle's `Entry` row changes only its `name=value;` entry in a `String` value and removes the value with its last entry. A `Mask` row changes only its bits in a `Binary` value.
- **One owner per registry value:** the loader rejects a Tweak that writes a value another one-file Tweak already owns (Entry and Mask rows are checked per entry and per bit).

## Loading and rules

- The loader reads `src/Tweaks/**/*.ps1`, validates each file (has an Id, a Kind, a Revert path for Toggle / Choice, a known Requirement, no duplicate id, no registry overlap) and reports `Problems` (Errors stop a Tweak, Warnings go to the log).
- The default rules: one Tweak per file; every Toggle and Choice has a Revert to the stock Windows default; Actions only when no Default exists (the file says why); no tweak logic in `Core/`; the GUI builds everything from the loader output.
- `Tweaks/Ported.psd1` maps the frozen Legacy ids to the one-file Tweaks that replace them. Legacy (`Tweaks/*.ps1`) is frozen and is never edited or deleted.
- The loaded result is cached in `%ProgramData%\Akari\tweaks-cache.ps1` keyed by a hash of all Tweaks files and the loader, so the next launch reads it back fast. Elevated, the cache is owned by Administrators and SYSTEM only.
- The native app has the C# equivalent of the same loader, state reader and runner; a parity test keeps both apps' Tweak lists equal.

## State, Run and outcomes

- `Get-AkariState` reads a Toggle: `Optimized` (matches Apply), `Default` (matches stock Windows), `Custom` (readable, neither) or `Unknown` (can't read).
- A Run takes a list of items `{ Id; Mode = Apply|Revert; Value? }` and returns one Outcome per item: **Applied**, **Reverted**, **Already** (State already matched), **Skipped** (Requirement unmet or Actions on Revert) or **Failed** (with a message). Each Outcome is timed.
- Changes that restart Explorer restart it once at the end; changes that restart the PC run last.
- A Safe Mode Tweak run outside Safe Mode goes into a Safe Mode phase: AkariOS finishes the rest, restarts into Safe Mode, runs it and comes back. A Safe Mode Tweak's `Prepare` runs first in normal mode (for example a download).
- The Run history records each Outcome. The Tweaks' before-values are saved for exact Undo, and `expected.json` remembers what AkariOS set for the drift check.
- `-DryRun` reads States only and changes nothing.

## Phases and restarts

A Run with phases is saved to `run.json` in `%ProgramData%\Akari` (native: `%ProgramData%\AkariOS.Native`). Before a phase that ends in a restart, AkariOS sets Windows' Safe Boot when needed and a RunOnce entry (`Akari.ps1 -Resume`, or the native exe `--resume`; One-click's normal-mode phases use `-ResumeWindow` / `--resume-window` to come back in the window) for the user's logon, then restarts. After the restart the Run picks up, runs the next phase and clears `run.json` when done. A failure in Safe Mode stops the Run and turns Safe Mode off so the PC isn't left stuck.

## Phases of One-click

The built-in AkariOS preset has three phases: **Preparation** (Normal), **Safe Mode: Windows Security, UAC and drivers** (Safe Mode) and **Debloat and tweaks** (Normal). The engine inserts extra Safe Mode phases for Safe Mode Tweaks and restarts where needed. Apps are removed in batches (Store apps once, optional features in one DISM call, Windows features in one DISM call, provisioned Store apps once after the last app).

## Import / Export, history and originals

- **Export** (PowerShell app) reads the States of one-file Toggles and Choices (not Actions, Entries, Apps, OneClick or Tools) and writes a preset with the applied Toggles and non-default Choices; **Import** loads a preset into Guided's Tweaks step.
- **History** (`%LOCALAPPDATA%\Akari\history\`) keeps the newest 10 Run records, with the rows the Run changed before its first change. **Undo** writes back the exact values for row-only Toggles and Choices, puts code-backed Tweaks back to Windows' default, and lists Actions as not undoable.
- **Originals** (`%LOCALAPPDATA%\Akari\originals.json`) keeps each Toggle's values before AkariOS first changed it. **What it changes** shows them and can **Undo my change** back to them.
- **Drift check** (PowerShell app) compares `expected.json` with live States at launch (when the Windows build changed) or on **Check my setup**, and opens Guided with the drifted settings ticked.

## The individual scripts and Unattend / ISO data

- `build/Scripts.ps1` builds `AkariOS-Scripts-<version>.zip`: it reads every one-file Tweak, finds the Core functions and variables it calls, and writes a self-contained `.ps1` with a menu. It also copies every Tweaks `Files` folder and `OneClick\` next to them.
- The Install USB form is a port of Christoph Schneegans' generator (`src/Core/Unattend/` and `UI/Unattend.psd1`); its data files are in `src/Core/Unattend/Data/`.
- The ISO Builder's modes and removal groups are data in `src/Core/Iso/Wizard/Modes/*.psd1` and `Groups/*.psd1`, shared with the native app. `src/Core/Iso/` and `src/Core/IsoDownload.ps1` hold the build engine and downloads.

## Related pages

- [Optimize & tweaks](Optimize)
- [Command line & presets](Command-line)
- [Development & contributing](Contributing)
- [Basics](Basics)
