# Command line & presets

The GUI and the command line share the same engine. The PowerShell app's CLI is `Akari.ps1`; the native app has the same commands in `AkariOS-Native.exe` with double-dash switches. Both use the same preset files and Tweak ids.

Run from an elevated shell in the app folder, unless the command only reads (`-List`, `-DryRun`).

## PowerShell app

```powershell
.\Akari.ps1 -List
.\Akari.ps1 -Apply id1,id2
.\Akari.ps1 -Revert id1,id2
.\Akari.ps1 -Preset AkariOS
.\Akari.ps1 -Preset .\my-settings.json
.\Akari.ps1 -RevertPreset my-settings.json
.\Akari.ps1 -DryRun -Preset AkariOS
.\Akari.ps1 -Resume
.\Akari.ps1 -FirstSignIn
```

| Switch | What it does |
|---|---|
| `-List` | Prints every Tweak by id with Kind, Section, Category, Risk and its live State. No elevation needed. |
| `-Apply id,id` | Applies the Tweaks in order. Each id can be a Tweak id or a Group Entry such as `appx/Microsoft.BingNews` (ids are case-insensitive). |
| `-Revert id,id` | Reverts each Tweak to the Windows default. Actions have no Revert and report Skipped. |
| `-Preset <name or file.json>` | Runs a preset by name (built-in `AkariOS` or a user preset) or a `.json` path. Wildcards (`appx/*`, `capability/*`, `feature/*`) mean what is on this PC. A preset with `Phases` restarts the PC between them and resumes in Akari's own console (`-Resume`). |
| `-RevertPreset <name or file.json>` | Reverts the preset in reverse order, one Run, skipping Actions. |
| `-DryRun` | With `-Apply`, `-Revert`, `-Preset` or `-RevertPreset`: prints what would change and changes nothing. No elevation, no restore point, no history. |
| `-Resume` | Continues a Run in phases after a restart, in a console. RunOnce starts it automatically; run by hand only if needed. |
| `-ResumeWindow` | Continues One-click in the app's install screen after a restart. RunOnce starts it automatically. |
| `-FirstSignIn` | Finishes an AkariOS ISO's first sign-in (RunOnce; no restore point). |

**Outcome lines** are printed as `Applied id  message`, `Reverted`, `Already`, `Skipped` or `Failed`, and written to `akari.log`. `Reboot pending` is printed when any change needs a restart. Exit code is 0 on success, 1 when a change Failed, 2 for a usage or elevation error, and 3 when another AkariOS is already running (a named mutex allows one at a time; `-Resume`, `-FirstSignIn` and `-List` don't take it in the CLI's case).

**Dry run output** is one line per item: `id  State -> Target` (a Toggle already there prints only its State), an Action prints `runs` (or `skipped: Action has no Revert` on a revert), an unmet Requirement prints `skipped: needs <x>`, and an unknown id prints `unknown`.

## Native app

`AkariOS-Native.exe` (installed in `C:\Program Files\AkariOS`) accepts the same commands with double-dash switches:

```powershell
AkariOS-Native.exe --list
AkariOS-Native.exe --apply id1,id2
AkariOS-Native.exe --revert id1,id2
AkariOS-Native.exe --preset AkariOS
AkariOS-Native.exe --revert-preset .\my-settings.json
AkariOS-Native.exe --dry-run --preset AkariOS
AkariOS-Native.exe --version
```

`--list` prints Id, Kind, Section, Category, Risk, State and whether the Tweak is native-supported. Outcome lines, `Reboot pending`, `--dry-run` and exit codes match the PowerShell CLI. Internal switches: `--resume`, `--resume-window`, `--first-sign-in`, `--gpu-sign-in`, `--gpu-fans`, `--competitive "<game.exe>"`.

## Presets

A preset is a JSON file with a name, an optional description and a list of Tweaks:

```json
{
  "Name": "My preset",
  "Description": "What it changes",
  "Tweaks": [
    "gaming-game-mode",
    "gaming-hags",
    { "update-mode": "SecurityOnly" },
    { "microsoft-defender-off": "Default" },
    "appx/*"
  ]
}
```

Entry forms:

| Entry | Meaning |
|---|---|
| `"id"` | Apply the Tweak. A Choice gets its Recommended value. |
| `{ "id": value }` | Set a Choice to `value`. |
| `{ "id": "Default" }` | Revert the Tweak to Windows default. |
| `"<group>/*"` | Every Entry of that data-list Group on this PC not on its keep-list: `appx/*` (Store apps), `capability/*` (Optional features), `feature/*` (Windows features). |

Optional top-level fields: `Except` (Entry ids a wildcard leaves out), `Exported` (written by Export, ignored on read by the engine), and either `Tweaks` or `Phases`:

```json
{
  "Name": "My phased preset",
  "Phases": [
    { "Name": "Preparation", "Boot": "Normal", "Tweaks": [ "update-mode", "install-7-zip" ] },
    { "Name": "Safe Mode security", "Boot": "SafeMode", "Tweaks": [ "security-defender-settings", "security-uac-off" ] },
    { "Name": "Debloat and tweaks", "Boot": "Normal", "Tweaks": [ "appx/*", "gaming-game-mode" ] }
  ]
}
```

- A phase runs in `Normal` or `SafeMode`; AkariOS restarts into Safe Mode for a `SafeMode` phase and back, using a RunOnce entry and `run.json`, and resumes itself.
- A SafeMode Tweak in a Normal phase is moved into its own Safe Mode phase automatically.
- A phase with nothing to do is skipped along with its restart.
- The built-in **AkariOS** preset is `src/Presets/AkariOS.json`. User presets live in `%LOCALAPPDATA%\Akari\presets\*.json`; both apps read them. `Last used` is `%LOCALAPPDATA%\Akari\lastused.json`.

One-click uses the built-in AkariOS preset and applies your dialog answers on top of a copy of it (browser in Helium's place, Edge/OneDrive/Store apps/Xbox/Security/Drivers/Update/Theme/Wallpaper/Taskbar/Animations/notifications/IPv6/timer resolution, no power plan on a laptop). It also records the reg.reg values your answers leave out so `oneclick-registry` skips them.

## Individual scripts

`AkariOS-Scripts-<version>.zip` contains one self-contained `.ps1` script per one-file Tweak (not One-click steps), one `Installers.ps1` menu for app installs, and one script each for the Store apps, Optional features and Windows features removal groups. Each script embeds the Tweak file and only the Core functions it needs.

- Right-click > **Run with PowerShell** shows a menu: **Apply** or **Windows default** (Revert), a Choice's values (its Default is Revert), **Type a value** when the Choice is Editable, or the Action's button.
- Non-interactive: `-Mode Apply` (or `-Mode Revert`) with an optional `-Value <choice value>`.
- A Safe Mode Tweak's script runs `Prepare`, registers a RunOnce entry, turns on Safe Mode and restarts, then finishes on the next boot.
- The scripts ask for administrator rights themselves (`$env:AKARI_SCRIPT_NO_ELEVATE` skips it for tests).
- `Installers.ps1 -Install id,id` installs chosen apps from the menu; the Group scripts list what is on this PC (`-All` for every entry).

## Examples

```powershell
# What would the AkariOS preset change right now?
.\Akari.ps1 -DryRun -Preset AkariOS

# Apply a few tweaks and revert one
.\Akari.ps1 -Apply gaming-game-mode,gaming-hags,win32-priority-separation
.\Akari.ps1 -Revert network-ipv4-only

# Save this PC's settings on one PC and apply them on another
# (Settings > Export settings -> copy the JSON -> Settings > Import settings, or:)
.\Akari.ps1 -Preset .\Exported-from-MYPC.json
.\Akari.ps1 -RevertPreset .\Exported-from-MYPC.json

# The native app does the same
& 'C:\Program Files\AkariOS\AkariOS-Native.exe' --dry-run --preset AkariOS
& 'C:\Program Files\AkariOS\AkariOS-Native.exe' --apply gaming-game-mode
```

## Related pages

- [Import / Export](Import-Export)
- [Guided setup](Guided-setup)
- [One-click](One-click)
- [Tweaks & internals](Tweaks-internals)
