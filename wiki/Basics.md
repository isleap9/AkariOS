# Basics

Welcome to AkariOS. This page covers what the app is, how to get it running, how it keeps your PC recoverable, and what each part of the app does.

## What is AkariOS?

AkariOS is a Windows debloat and optimization tool built for gaming. It:

- removes preinstalled Store apps, optional features, Windows features and legacy apps you don't want
- turns off telemetry, suggestions, ads and other background noise
- tunes Windows power, privacy, the taskbar, Explorer, input and graphics settings
- installs the apps, runtimes and drivers you need
- can build a Windows 11 ISO or a Windows install USB with AkariOS baked in

It is **open source (MIT)** and comes in two apps that share the same tweaks, presets and rules:

- the **PowerShell app**, built on Windows PowerShell 5.1 and WPF, which runs straight from the repository files
- the **native app** (`AkariOS-Native.exe`), a C# WPF app on .NET 10 with its own installer and the same tweak catalogue

There is no server, account or telemetry. Every tweak lives in its own small file in the repository, and the GUI, the command line and the individual scripts are all built from those files.

## Requirements

| | |
|---|---|
| **Windows** | Windows 11 (Home, Pro, LTSC, IoT). Windows 10 is no longer supported since 2.5.0. |
| **PowerShell** | Windows PowerShell 5.1 (built into Windows) for the PowerShell app |
| **Native app** | 64-bit Windows 11, .NET 10 runtime (bundled in the installer) |
| **Account** | An administrator account - elevation is requested for you |
| **Internet** | Needed for apps, drivers and updates |
| **First run** | Best on a fresh install, or a PC you can safely reinstall |

> [!WARNING]
> AkariOS changes a lot of Windows and can lower security on purpose (Defender settings, UAC, memory integrity, virtualization-based security). Tweaks that do this say so and ask first. Use it at your own risk, and keep anything you can't afford to lose backed up.

## Installing AkariOS

### One-line install (recommended)

Open **PowerShell** and paste:

```powershell
iwr 'https://github.com/isleap9/AkariOS/releases/latest/download/Akari.ps1' -useb | iex
```

It asks for administrator rights, downloads the latest release, verifies its SHA-256, installs it to `C:\AkariOS`, adds a Start menu and desktop shortcut, and starts the app. Run the same line again any time to update.

### Portable zip

Download `AkariOS-<version>.zip` from [Releases](https://github.com/isleap9/AkariOS/releases/latest), unpack it anywhere, and run `AkariOS.exe`. It is a small launcher that starts `Akari.ps1` as administrator.

### Individual scripts

Every tweak is also available as its own PowerShell script in `AkariOS-Scripts-<version>.zip`. Right-click a script and choose **Run with PowerShell** to get a small menu (Apply or Windows default, or pick a Choice value), or call it with `-Mode Apply` / `-Mode Revert` to skip the menu. The app installs are in one Installers menu.

### Native app

The native app has its own installer, `AkariOS-Native-Setup.exe`, on the [Releases](https://github.com/isleap9/AkariOS/releases/latest) page. It installs to `C:\Program Files\AkariOS` with a Start menu shortcut, an optional desktop shortcut and an uninstaller. It updates itself from its Settings page and shares presets with the PowerShell app. See [Native app](Native-app).

### A note on SmartScreen and antivirus

`AkariOS.exe`, `AkariOS-Native-Setup.exe` and the native app are not code-signed. The first time, Windows SmartScreen may say **"Windows protected your PC"** - click **More info**, then **Run anyway**. Some antivirus tools flag any tool that changes Windows settings; the source of both apps is entirely in the repository, so you can read exactly what every tweak does before running it.

## Tweak vocabulary

AkariOS uses a small, consistent set of words throughout the app and this wiki:

| Term | Meaning |
|---|---|
| **Tweak** | One change to Windows, defined in its own file and addressed by a unique id. |
| **Toggle** | A Tweak that can be both applied and reverted, and whose current state can be read. |
| **Choice** | A Tweak with more than two valid values (for example, a service's startup type). It has a Recommended value and a Windows Default. |
| **Action** | A one-shot Tweak with no revert, such as an installer, cleanup or check. It says so before it runs. |
| **Group / Entry** | A bundle of related Tweaks (for example, the Store apps to remove) where each Entry can be targeted on its own. |
| **Apply** | Perform a Tweak's change. |
| **Revert** | Put a setting back to its stock Windows **Default**. |
| **State** | What a Toggle's setting currently is on this PC: **Optimized** (matches Apply), **Default** (matches stock Windows), **Custom** (readable but neither) or **Unknown**. |
| **Risk** | **Safe** (no trade-offs for most PCs), **Caution** (read first) or **Advanced** (lowers security or stability on purpose; asks first). |
| **Preset** | A named list of Tweak ids, optionally split into **Phases** that run with a reboot between them. |
| **Run** | One call to the engine that applies a list of changes. |
| **Outcome** | What happened to one Tweak in a Run: **Applied**, **Reverted**, **Already**, **Skipped** or **Failed**. |

The full glossary lives in [`docs/GLOSSARY.md`](https://github.com/isleap9/AkariOS/blob/main/docs/GLOSSARY.md) in the repository.

## Safety first

AkariOS is built so you can see, undo and repeat every change:

- **Restore point first.** The first time you open AkariOS it offers once to create a System Restore point. Before the first change of a session in Install AkariOS (Guided or One-click), Optimize or Remove apps, AkariOS makes sure a restore point exists; if it already has one, it reuses it without asking. If System Protection is off, it turns it on for the system drive.
- **Revert to default.** Every Toggle and Choice has a way back to the stock Windows default. The loader rejects a tweak without one.
- **Undo your own values.** Before a run, AkariOS saves each registry value as it was. **Settings > Recovery > Undo the last run** writes *your* previous values back, not just Windows' defaults. The last 10 runs are kept.
- **What it changes.** Every Toggle and Choice card has an info button. It shows each registry value: now, optimized or recommended, Windows default, and what it was before AkariOS first changed it. **Undo my change** puts back those original values.
- **Honest actions.** Installs, cleanups, removed apps and driver removals can't be undone - and they tell you before they run.
- **Risk badges.** Every row is marked Safe, Caution or Advanced, so you know what you're changing before you click.
- **See it first.** Guided (PowerShell app) shows every change before it happens, and each row shows the setting's live state on this PC.

> [!IMPORTANT]
> Undo covers **settings** only. Removed Store apps can be put back from Downloads, but removed apps, cleanups and removed drivers stay removed. A clean graphics driver removal means you install a fresh driver afterwards.

## What's in the app

The PowerShell app has these pages:

| Page | What it does |
|---|---|
| **Home** | The Dashboard: live CPU load and memory, this PC's system and storage, and "Since AkariOS" before/after numbers. |
| **Install AkariOS** | One-click Standard (the full AkariOS setup) or Guided (pick apps and tweaks yourself). See [One-click](One-click) and [Guided setup](Guided-setup). |
| **Optimize** | Every tweak by section and category, applied right away, plus Quick toggles, Services, Scheduled tasks, Startup, per-game settings, Disk space and Tools. See [Optimize & tweaks](Optimize). |
| **Downloads** | Install apps through winget, update all apps, uninstall installed apps, or reinstall Store apps the debloat removed. See [Downloads](Downloads). |
| **Install USB** | Generate an `autounattend.xml` for a Windows install USB. See [Install USB](Install-USB). |
| **ISO Builder** | Build your own Windows 11 ISO with apps and features removed, this PC's drivers, an answer file and AkariOS baked in. See [ISO Builder](ISO-Builder). |
| **Settings** | Appearance, import/export settings, run history and recovery, setup check, support file, about and updates. See [Settings, recovery & undo](Settings-recovery). |

The pages have their own guides in the sidebar, including [Quick toggles](Quick-toggles), [Remove apps](Remove-apps), [Per-game settings](Per-game-settings), [Startup, services & tasks](Startup-services-tasks) and [Disk space](Disk-space).

The native app has the same One-click, optimize, downloads, USB and ISO tools, plus **One-click Lite**, a **Graphics cards** page and Competitive Mode. Guided, Import / Export and Check my setup are in the PowerShell app only. See [Native app](Native-app) for the differences.

## Settings and logs

The PowerShell app keeps its settings, presets, logs and run history in `%LOCALAPPDATA%\Akari`, so they survive updates:

- `akari.log` - the app's log (the previous log is kept as `akari.log.1`)
- `state.json` - remembered tweak states
- `expected.json` - the settings AkariOS last changed (for the setup check)
- `originals.json` - each setting's values before AkariOS first changed it
- `history\` - the last 10 runs and Undo records
- `settings.json`, `games.json` - app settings and per-game settings
- `presets\` - your saved presets (also read by the native app)

Shared machine data lives in `%ProgramData%\Akari`. The PowerShell app updates itself from **Settings > About**.

The native app keeps its own log, state, history and settings in `%LOCALAPPDATA%\AkariOS.Native`, its saved Run in phases in `%ProgramData%\AkariOS.Native`, and shares presets in `%LOCALAPPDATA%\Akari\presets`.

## Command line

The GUI and the command line share the same engine. From an elevated PowerShell in the app folder:

```powershell
.\Akari.ps1 -List                          # every tweak id
.\Akari.ps1 -Apply id1,id2                 # apply tweaks
.\Akari.ps1 -Revert id1,id2                # put them back to the Windows default
.\Akari.ps1 -Preset AkariOS                # run a preset by name, or a .json file
.\Akari.ps1 -RevertPreset my-settings.json # revert a whole preset
.\Akari.ps1 -DryRun -Preset AkariOS        # show what would change, change nothing
```

The native app has the same CLI with double-dash switches (`AkariOS-Native.exe --list`, `--apply`, `--revert`, `--preset`, `--revert-preset`, `--dry-run`). See [Command line & presets](Command-line) for every switch, the preset format and phases.

## Next steps

- Ready to set up a fresh PC? Read **[One-click](One-click)**.
- Want to pick every change yourself? Use the PowerShell app and read **[Guided setup](Guided-setup)**.
- Trying the other app? Read **[Native app](Native-app)**.
- Looking for a reference? Use the sidebar, or start with **[Command line & presets](Command-line)** and **[Tweaks & internals](Tweaks-internals)**.
