# Native app

The **native app** (`AkariOS-Native.exe`) is AkariOS as a C# WPF application on .NET 10. It has its own engine and catalogue, needs no PowerShell engine, and uses no webview. Its red, black and white look (Inter and Space Grotesk type, a floating sidebar with a sliding red pill, a Dashboard, cards and compact motion) is the design built for AkariOS and ported into WPF.

Both apps share the same tweaks, presets and rules. Pick the native app for One-click Lite, graphics card tuning and Competitive Mode; pick the PowerShell app if you want Guided setup, Import / Export or to work straight from the repository files.

## Installing and updating

Download `AkariOS-Native-Setup.exe` from [Releases](https://github.com/isleap9/AkariOS/releases/latest).

- The installer puts the app in `C:\Program Files\AkariOS`, adds an **AkariOS** Start menu shortcut and offers a desktop shortcut.
- It includes an uninstaller. Your settings, logs and presets are kept when you uninstall.
- The app requires administrator rights and runs on 64-bit Windows 11.
- The installer and exe are not code-signed. SmartScreen may ask the first time: click **More info**, then **Run anyway**.

The native app checks GitHub Releases for updates from **Settings > About**. **Update now** downloads the setup, checks its SHA-256 and version, closes the app, installs the update silently and opens it again. Running the setup by hand works too. At launch, if a new version is found, Home shows an update bar with **Update now** and **What's new**; the launch prompt can ask whether to update now or later.

## What the native app has

| Page | What it does |
|---|---|
| **Home** (Dashboard) | Live CPU load chart, memory gauge, system and storage cards, **Since AkariOS** before/after numbers, the update bar and a shortcut to Optimize. |
| **Install AkariOS** | **One-click Standard** and **One-click Lite**, each with a **Customize...** page, and the install screen that follows the progress. See [One-click](One-click). |
| **Optimize** | Every tweak by Section and Category with live states, risk badges, Apply recommended and **What it changes**, plus the live Services, Scheduled tasks, Startup, per-game settings (with Competitive Mode), Disk space and driver lists. |
| **Quick toggles** | The same Quick toggles page as the PowerShell app. |
| **Downloads** | External apps through winget, app updates, and **Windows apps** to remove or restore Store apps, optional features and Windows features. |
| **Graphics cards** (native only) | Every graphics card's facts and live numbers (clocks, temperature, power, fan, load, memory, what holds it back), tuning panels (power, clock, core and memory offsets, fan speed) and saved fan curves and profiles. Sign-in profiles apply a saved profile when you sign in. NVIDIA's live numbers and tuning need NVIDIA's library; AMD and Intel cards show their facts and profiles where supported. Nothing is changed until you press Try or Save. |
| **Install USB** | The Unattend Generator form for `autounattend.xml`. |
| **ISO Builder** | The six-step Windows 11 ISO wizard. |
| **Settings** | App theme (Light, Dark, System), System Restore, Logs, Undo the last run, Save a support file, About with updates, links and credits. |

### Competitive Mode (native only)

On **Optimize > Gaming**, the game list has a Competitive Mode card. A session can set the game's high CPU priority, switch the power plan, turn on Game Mode focus (pause background work) and set Windows' Game Mode for the game while it runs. Play starts the session around the game; **End session** puts everything back. Every game row can also make a **Competitive Mode** desktop shortcut that starts `AkariOS-Native.exe --competitive "<game.exe>"` without a window, so the session lasts as long as the game runs.

The session's options live in `competitive-options.json` next to the native app's log. If the app is closed during a session, it asks to put things back on the next launch.

## What is shared and what differs

**Shared between the apps:**

- the same Tweak catalogue, ids, states, risk levels and presets (a test keeps the two apps' tweak lists equal)
- the AkariOS preset, user presets in `%LOCALAPPDATA%\Akari\presets` and the preset file format
- One-click Standard: the same options, preset, phases and install screen in the window
- the red, black and white look and the live Dashboard
- settings rules: Revert to Windows default, the restore point rule, Undo the last run, What it changes and Undo my change, the support file format and the Quick toggles
- the command line switches (`--list`, `--apply`, `--revert`, `--preset`, `--revert-preset`, `--dry-run`)

**Native only:**

- **One-click Lite**
- the **Graphics cards** page
- **Competitive Mode** and per-game desktop shortcuts

**PowerShell app only:**

- **[Guided setup](Guided-setup)**, with Quick select and saving your own presets
- **[Import / Export](Import-Export)** and **Check my setup**
- the frozen **Legacy** page (the old AkariOS-Ultimate category scripts)
- the `Akari.ps1` script entry point, individual scripts and the portable zip
- the settings for accent colour and animation effects

## Where the native app keeps its files

The native app has its own data folders; presets are shared with the PowerShell app:

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\AkariOS.Native` | `akari.log` (and `akari.log.1`), `state.json`, `settings.json`, `activity.json`, `expected.json`, `originals.json`, `history\`, `lastused.json`, games list, graphics profiles and `competitive-options.json` |
| `%ProgramData%\AkariOS.Native` | `run.json` for a Run in phases, the exe copy a Run resumes from, files written for tools |
| `%LOCALAPPDATA%\Akari\presets` | shared user presets, written and read by both apps |

The PowerShell app uses `%LOCALAPPDATA%\Akari` and `%ProgramData%\Akari` for the same kind of files. A Run in One-click or from a preset in either app resumes after a restart through its own RunOnce entry and its own `run.json`.

## Command line

The native exe has the same CLI as `Akari.ps1`, with double-dash switches:

```powershell
AkariOS-Native.exe --list
AkariOS-Native.exe --apply id1,id2
AkariOS-Native.exe --revert id1,id2
AkariOS-Native.exe --preset AkariOS
AkariOS-Native.exe --revert-preset my-settings.json
AkariOS-Native.exe --dry-run --preset AkariOS
AkariOS-Native.exe --version
```

`--list` also says whether each Tweak is native-supported. `--dry-run` prints what a command would change without elevation, a restore point or history. Exit code 0 is success, 1 means a change failed, 2 is a usage error, and 3 means another AkariOS instance is already running.

Internal switches the app uses for its own restarts: `--resume` continues a Run in phases after a restart in a console; `--resume-window` continues Install AkariOS in the window; `--first-sign-in` finishes an AkariOS ISO's first sign-in; `--gpu-sign-in` and `--gpu-fans` handle graphics profiles and fan curves; `--competitive "<game.exe>"` starts a Competitive Mode session. See [Command line & presets](Command-line) for the full reference.
