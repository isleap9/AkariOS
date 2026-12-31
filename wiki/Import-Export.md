# Import / Export

**Import / Export** saves this PC's AkariOS settings to a JSON file and loads them on another PC. Both are in the **PowerShell app**, under **Settings > Settings files**; the native app no longer has them since 2.5.0, but can still run an exported file from the command line. Apps are not part of it.

## Export

**Settings > Settings files > Export settings** asks where to save the file and writes a preset named after this PC, for example `Exported from MYPC.json`.

It contains:

- one Toggle per Toggle that is currently **Optimized** (applied), as its id
- one Choice per Choice that is off its Windows default, as its current value (or its id when it is on the Recommended value)
- an `Exported` block with the computer name, date, AkariOS version and Windows build

It does not include: Actions, Group Entries (removed apps/features), apps to install, OneClick steps, Tools, or Legacy scripts. Those can't be reproduced by a settings file.

The file is an ordinary preset, so it can also be run from the command line: `Akari.ps1 -Preset "Exported from MYPC.json"` or `AkariOS-Native.exe --preset "Exported from MYPC.json"`.

## Import

**Settings > Settings files > Import settings** asks for a file: an exported settings file or any AkariOS preset.

- AkariOS reads the file's entries and opens **Install AkariOS > Guided** on its **Tweaks** step with those changes picked.
- A copy of the file is saved into `%LOCALAPPDATA%\Akari\presets` so it stays in Quick select (a warning is logged if that fails).
- Nothing changes until you review the picked tweaks in Guided and choose **Apply**. Tweaks this PC doesn't have or doesn't meet the requirements for are left out; the warning says how many entries were read.
- Files with no AkariOS settings say so and are not imported.

This is the way to:
- carry your tuned settings to a new PC or a fresh Windows install
- restore a backup of your choices
- share a preset someone sent you

Apps and removed Store apps are not imported; install apps from Downloads and remove/restore Store apps from Downloads > Windows apps.

## The preset file

A preset is a small JSON file:

```json
{
  "Name": "Exported from MYPC",
  "Description": "Settings exported from MYPC on 2026-12-29 10:00",
  "Tweaks": [
    "gaming-game-mode",
    "gaming-hags",
    { "update-mode": "SecurityOnly" },
    { "privacy-telemetry": "Default" },
    "appx/*"
  ],
  "Exported": {
    "Computer": "MYPC",
    "Date": "2026-12-29 10:00",
    "AkariVersion": "2.5.0",
    "WindowsBuild": "27700"
  }
}
```

- `"id"` applies the Tweak (a Choice gets its Recommended value).
- `{ "id": value }` sets a Choice to a value.
- `{ "id": "Default" }` reverts it to the Windows default.
- `"<group>/*"` applies or reverts every Entry of that data-list Group on this PC that isn't on its keep-list (`appx/*`, `capability/*`, `feature/*`).
- Instead of `Tweaks`, a preset can have `Phases`: a list of `{ "Name", "Boot": "Normal" | "SafeMode", "Tweaks": [ ... ] }` that restart the PC between phases.

Presets live in `%LOCALAPPDATA%\Akari\presets` (shared by both apps). The built-in **AkariOS** preset is `src/Presets/AkariOS.json` in the app folder. **Last used** is saved after a Guided Run to `%LOCALAPPDATA%\Akari\lastused.json`.

## Related pages

- [Guided setup](Guided-setup)
- [Command line & presets](Command-line)
- [Settings, recovery & undo](Settings-recovery)
