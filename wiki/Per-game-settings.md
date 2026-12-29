# Per-game settings

**Optimize > Gaming** has a list of the games installed on this PC. Each game has three switches that apply right away, and the native app adds **Competitive Mode**.

## Finding games

AkariOS looks for games in:

- **Steam** — the Steam library folders (`libraryfolders.vdf`) and each app's manifest.
- **Epic Games** — the launcher's installed manifests.
- **GOG** — GOG's game registry entries.
- **Added by hand** — pick any `.exe` with **Add a game...**; it is saved in `games.json`.
- **Battle.net and Xbox** are not read automatically; add a game's exe by hand if it is missing.

A game's row shows its name, exe and source. If a Steam game's guessed exe is wrong, use **Add a game...** for the right exe. **Remove from list** deletes an added game from `games.json`. **Refresh** searches again.

## The three switches

Each switch writes one registry value; turning it off removes that value or puts back the default:

| Switch | What it sets |
|---|---|
| **High-performance GPU** | `HKCU\Software\Microsoft\DirectX\UserGpuPreferences`, the game's exe path = `GpuPreference=2;`. Windows runs it on the high-performance graphics card. Off: Windows decides. |
| **Fullscreen optimizations off** | `HKCU\Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers`, the game's exe path = `~ DISABLEDXMAXIMIZEDWINDOWEDMODE`. The game gets exclusive fullscreen as it asks; other compatibility layers already on the value are kept. |
| **High CPU priority** | `HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\<exe name>\PerfOptions`, `CpuPriorityClass = 3`. The game starts at High priority. This applies to every program with that exe name; the row says so. |

Changes go through the Catalogue's queue, one at a time, with the session's restore point first (if the session doesn't have one). The list is read once in the background; **Refresh** reads it again.

Per-game settings are not Tweaks and are not stored in presets or exported settings; they stay on this PC in `games.json`. Turning a switch off returns Windows' default for that game.

## Competitive Mode (native app)

In the native app, Optimize > Gaming shows a **Competitive Mode** card above the game list:

- Options: CPU priority (High or Above normal), turn on Game Mode focus, pause background services, and switch the power plan for the session.
- **Play** on a game row starts a session around that game: sets the chosen options, launches the game, and puts everything back when the game closes or you press **End session**.
- Each game row can create a **Competitive Mode** desktop shortcut. The shortcut runs `AkariOS-Native.exe --competitive "<game.exe>"` without opening the window, so the session ends with the game.
- Options are saved in `competitive-options.json` in `%LOCALAPPDATA%\AkariOS.Native`.
- If the app is closed during a session, the next launch asks whether to put the changed settings back. Lines about the session go to `akari.log`.

The PowerShell app has the three per-game switches and the game list; Competitive Mode is native only.

## Related pages

- [Optimize & tweaks](Optimize)
- [Install USB](Install-USB)
- [Troubleshooting](Troubleshooting)
