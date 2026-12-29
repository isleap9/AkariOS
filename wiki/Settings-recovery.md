# Settings, recovery & undo

**Settings** is the gear item in the sidebar (called **Settings** in the PowerShell app and **Settings** in the native app). It holds Appearance, Settings files, Recovery and About. Its page has these sections in the PowerShell app; the native app has its own Settings page with the same tools and a few look differences.

## Appearance

In the PowerShell app:

- **App theme:** Light, Dark, Use system setting. Switching cross-fades and follows Windows' theme changes while set to system.
- **Accent colour:** **Akari crimson**, or follow Windows' accent colour. The whole app updates at once.
- **Animation effects:** follows Windows; turn it off in the app to stop the motion immediately.

The native app has **App theme** (Light, Dark, System) and follows Windows' animation effects (reduced motion) automatically. Its red, black and white look is the Rust UI design ported to WPF.

## Settings files

- **Import settings** and **Export settings**: see [Import / Export](Import-Export). Exported files are presets and can be loaded on another PC through Guided.

## Recovery

### System Restore

Opens Windows' System Restore dialog.

### Logs

Opens the log folder. The log is `akari.log` (the PowerShell app keeps the older half as `akari.log.1` when it reaches 2 MB). The native app uses `%LOCALAPPDATA%\AkariOS.Native\akari.log`; the PowerShell app uses `%LOCALAPPDATA%\Akari\akari.log`.

### Undo the last run

**Undo the last run** puts back the values the last Guided or One-click Run changed - *your* previous values, not just Windows' defaults. It reads the newest record in `history\`:

- **Exact rows** are written back as they were, including values that were missing.
- **Tweaks with code** (script blocks) can't have their earlier values read; Undo offers **Back to Windows' default** (their Revert) or leaving them.
- **Actions, app removals and installs** are listed as "can't be undone here" - they are one-shot changes.
- A deleted key row's subkeys are not saved; those Tweaks go back to Windows' default.
- One record covers Guided's Run and each preset Run in phases (One-click, CLI presets). Single changes from Optimize are reverted from their own cards.
- After a successful Undo the record is renamed `<name>.undone` so the next Undo goes one Run further back. The newest 10 records are kept (undone ones count).
- The Undo asks first with the list of what will change, then runs as a job and reports failures. Explorer restarts once if needed.

### Check my setup

Windows updates can reset some values. The drift check compares `expected.json` - what AkariOS last set - with the live States:

- It runs in the background at launch, only when Windows' build or update revision changed since the last check.
- **Check my setup** runs it by hand at any time.
- When settings drifted back, Home shows an InfoBar with **Review** (and `Settings` offers the review). Review opens **Guided's Tweaks step** with the drifted settings already ticked, so you can see them and apply them again.
- Unknown States are ignored; Actions, Group Entries and Tweaks this PC no longer meets are left out.
- The two apps keep separate `expected.json` files next to their own `state.json`.

### Save a support file

Saves `AkariOS-support-<yyyyMMdd-HHmm>.zip` where you choose. It contains the logs, `activity.json`, `state.json`, `settings.json`, `run.json` when there is one, the last used preset, and `system.txt` with: AkariOS version, Windows build, edition, chassis, VM or not, Safe Mode, admin, GPUs and driver versions. Profile paths and your user and computer names are replaced with `<user>` and `<pc>` in every text file. Nothing is uploaded anywhere: you attach the zip to an issue yourself.

### What it changes (Undo my change)

Separate from Undo the last run: every Toggle and Choice card has an info button. It opens **What it changes**, showing every registry value with Now, Optimized / Recommended, Windows default and **Before** (the values before AkariOS first changed the Tweak, stored in `originals.json`). If those originals are saved, **Undo my change** queues the change that puts them back. Originals are kept for Toggles and Choices whose effects are registry rows, and are removed when undone.

## About and updates

- Shows the version, the last update check's status, **Update now** when a newer release is available, **Check for updates**, and **What's new** (the release notes, shortened).
- The update check runs quietly at launch. When a newer release is found and you are on Home, a prompt shows the notes with **Update now / Later**; later it stays in Home's update InfoBar.
- **Update now** downloads the release, verifies its SHA-256 and version, closes AkariOS, installs the update and opens it again. Your settings and presets stay.
- The PowerShell app updates the folder it runs from (`C:\AkariOS`, or the portable folder). It refuses to update while a Run in phases is saved, changes are applying or a job is running, and a developer copy with a `.git` folder is blocked.
- The native app updates its installed copy with the release's setup silently and relaunches. It refuses a developer build, a saved Run in phases, a busy shell or a Guided Run.
- The update needs GitHub's release API; rate limits show when they reset. If you installed through the one-liner, running it again also updates.
- Also in About: links (GitHub, Report a bug, Discord, License), the credits and a link to `CREDITS.md` (every credit, tweak by tweak).

## First-run restore point

The first time you open either app, after the window paints, it shows a dialog titled **System Protection** offering **Create Restore Point** or **Skip**:

- **Create Restore Point** makes an AkariOS System Restore point. If System Protection is off, AkariOS turns it on for the system drive. Success shows a message; failure shows the reason and where to try again (Optimize > Tools > Create restore point).
- **Skip** is remembered. Both answers are saved in `settings.json` as `FirstRunRestore = Done`, so the offer doesn't return.
- If an AkariOS restore point already exists on this PC, the offer is skipped.

Before the first change of a session in Install AkariOS, Optimize or Remove apps, AkariOS makes sure a restore point exists: if an AkariOS one is already there it is reused without asking. Downloads (app installs) never make one.

## Where your data lives

**PowerShell app:**

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\Akari\akari.log` (and `.1`) | App and run log |
| `%LOCALAPPDATA%\Akari\state.json` | Remembered tweak states |
| `%LOCALAPPDATA%\Akari\expected.json` | Settings AkariOS last changed (drift check) |
| `%LOCALAPPDATA%\Akari\originals.json` | Values before AkariOS first changed each Tweak |
| `%LOCALAPPDATA%\Akari\history\` | Run history and Undo records (last 10) |
| `%LOCALAPPDATA%\Akari\settings.json` | App settings (theme, accent, first-run restore point, search tip, drift build) |
| `%LOCALAPPDATA%\Akari\games.json` | Games added by hand and per-game choices |
| `%LOCALAPPDATA%\Akari\activity.json` | Recent activity |
| `%LOCALAPPDATA%\Akari\presets\` | User presets (shared with the native app) |
| `%ProgramData%\Akari\run.json` | A Run in phases awaiting its restart |
| `%ProgramData%\Akari\tweaks-cache.ps1` | Loaded tweak cache (written elevated; Administrators and SYSTEM only) |

**Native app:**

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\AkariOS.Native\` | `akari.log`, `state.json`, `settings.json`, `activity.json`, `expected.json`, `originals.json`, `history\`, `lastused.json`, games, graphics profiles, `competitive-options.json` |
| `%ProgramData%\AkariOS.Native\` | `run.json`, the exe copy a Run resumes from, files for tools |
| `%LOCALAPPDATA%\Akari\presets\` | Shared presets |

Installed app copies: PowerShell app in `C:\AkariOS` (one-liner) or the unpacked zip folder; native app in `C:\Program Files\AkariOS`.

## Keyboard shortcuts

- **Ctrl+F** or **Ctrl+E** opens the search and focuses it (and opens the pane when compact); **Enter** opens the results or selected suggestion.
- **Alt+Left** goes back in page history (the title bar's Back button does the same).
- **/** focuses the wiki search on the website.

## Related pages

- [Troubleshooting](Troubleshooting)
- [Command line & presets](Command-line)
- [Import / Export](Import-Export)
- [Native app](Native-app)
