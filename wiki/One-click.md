# One-click

**One-click** is the full AkariOS setup in one go, recommended for a fresh Windows install. It removes bloat, tunes Windows, cleans and reinstalls graphics drivers, handles the trip through Safe Mode and takes roughly 20 minutes. Your PC restarts several times; AkariOS resumes by itself each time until the setup is finished.

> [!WARNING]
> One-click changes a lot of Windows, restarts several times, and can lower security on purpose (Defender settings, UAC, memory integrity). Use it on a fresh install or a PC you can reinstall. Save your work and don't interrupt it.

## Before you start

- **Use a fresh install or a PC you can reinstall.** Remove anything you can't afford to lose first.
- **Connect to the internet.** Windows Update and Store changes, the browser, runtimes and DDU need it.
- **Plug in a laptop** and keep it plugged in.
- **Save your work.** Your PC restarts several times, including once into Safe Mode.
- **If you clean your graphics drivers**, download or note where to get a fresh graphics driver *before* starting; you install it after One-click finishes.

The first time you open AkariOS it offers once to create a System Restore point. When One-click starts it makes sure a restore point exists before its first change: an AkariOS restore point that is already there is reused without asking. If System Protection is off, AkariOS enables it for the system drive.

## The questions One-click asks

One-click asks a series of simple questions, one dialog each. **Back** changes a previous answer; **Next** moves on; **Cancel** on any step stops everything and nothing is changed. The summary at the end shows every answer with **Back** and **Continue**, and canceling there changes nothing either.

Recommended options are marked in the dialog. In order, the questions are:

| # | Question | Options (recommended first unless noted) |
|---|---|---|
| 1 | **Browser** *(only if the app has browsers to install)* | Pick a browser to install (Helium is first and recommended), or **No browser**. |
| 2 | **Microsoft Edge** | **Remove Microsoft Edge** (recommended) - **Keep Microsoft Edge** |
| 3 | **OneDrive** | **Remove OneDrive** (recommended) - **Keep OneDrive** |
| 4 | **Store apps** | **Remove every app AkariOS removes** (recommended) - **Keep the everyday apps** (Calculator, Camera, Media Player, Clock, Sound Recorder, Sticky Notes) - **Don't remove Store apps** |
| 5 | **Xbox and Game Pass** | **Remove the Xbox apps** (recommended) - **Keep the Xbox apps** |
| 6 | **Windows Security** | **AkariOS optimization** (recommended) - **Only turn off virtualization-based security** - **Leave Windows Security as it is** |
| 7 | **Graphics drivers** | **Clean them with DDU** (desktop recommended) - **Keep my drivers** (laptop recommended; a laptop starts on this option) |
| 8 | **Windows Update** | **Pause updates for a year, no driver updates** (recommended) - **Security updates only** *(not offered on Home)* - **Leave Windows Update as it is** |
| 9 | **Notifications** | **Turn notifications off** (recommended) - **Keep notifications** |
| 10 | **IPv6** | **IPv4 only** (recommended) - **Keep IPv6 on** |
| 11 | **Theme** | **AkariOS black theme** (recommended: dark mode, black accent and lock screen, no transparency) - **Dark mode only** - **Leave the theme as it is** |
| 12 | **Wallpaper** | **AkariOS wallpaper** (recommended) - **Black wallpaper** - **Leave it as it is** |
| 13 | **Taskbar** | **AkariOS taskbar** (recommended: left aligned, no search or Task view, apps unpinned, every tray icon shown) - **Leave the taskbar layout as it is** |
| 14 | **Animations** | **Turn animations off** (recommended) - **Keep the animations** |
| 15 | **Timer resolution service** | **Don't install it** (recommended) - **Install the timer resolution service** |

A few things worth knowing about these choices:

- **Edge:** AkariOS removes Microsoft Edge, but WebView2 (which apps need) stays. If you pick Microsoft Edge as your browser, Edge is kept automatically.
- **Store apps:** The Microsoft Store, Photos, Paint, Notepad and the Snipping Tool always stay.
- **Windows Security:** "AkariOS optimization" applies Defender settings, UAC off and Defender scheduled tasks off. "Only turn off virtualization-based security" turns off VBS and leaves the rest alone; some anti-cheats need VBS or memory integrity on, so choose "Leave Windows Security as it is" for those games.
- **Graphics drivers:** DDU removes both graphics and audio drivers in Safe Mode. You install a fresh graphics driver afterwards. On a laptop this can be hard to undo, which is why laptops start on **Keep my drivers**.
- **IPv6:** AkariOS turns IPv6 off by default; keep it if your provider or network needs it.
- **Theme, Wallpaper, Taskbar, Animations:** choosing "Leave it" leaves those tweaks out; "Dark mode only" keeps dark mode and leaves out AkariOS's black accent, black lock screen and no-transparency tweaks.

## The warning before it starts

After the summary, AkariOS shows a final warning built from your answers. It reminds you to:

- run it on a fresh install or a PC you can reinstall
- that Undo puts **settings** back, but removed apps and drivers stay removed
- when security is lowered on purpose
- that your PC restarts several times (once into Safe Mode if security changes or drivers are chosen) and not to interrupt it
- that graphics and audio drivers are removed if you chose DDU, and to install a fresh graphics driver afterwards
- that it is tuned for desktops: power saving is turned off
- that it needs an internet connection

For a laptop it adds a note: the Ultimate Performance power plan is left out, so the power plan and battery life stay as they are.

Choose **Start One-click** to begin, or **Cancel** to do nothing.

## What happens when it runs

One-click runs the built-in **AkariOS preset** (`src/Presets/AkariOS.json`) in Akari's own console window, after the app window closes. The native app does the same: its window gathers the answers, closes, and the preset runs in its console with the same preset and runner rules. Your answers trim or adjust the preset. The setup is described as five phases; AkariOS restarts the PC between phases and resumes automatically.

| Phase | Boot mode | What it does |
|---|---|---|
| **1 - Prepare** | Normal | Allows scripts, makes a restore point, gets the graphics driver cleanup (DDU) ready, sets up Windows Update and Store update settings, and installs the basics: 7-Zip, the Visual C++ and DirectX runtimes, and your chosen browser. |
| **2 - Drivers** | Safe Mode | Restarts into Safe Mode and removes graphics and audio drivers with Display Driver Uninstaller (only if you chose DDU). |
| **3 - Safe Mode** | Safe Mode | Applies the Windows Security changes that only work in Safe Mode (Defender protections and notifications, UAC, Defender scheduled tasks), then restarts back to normal Windows. |
| **4 - Debloat and tweaks** | Normal | Removes the Store apps, optional features, Windows features, Edge, OneDrive and legacy apps in the keep-lists' scope; imports AkariOS's registry settings and applies every AkariOS Tweak (gaming, performance, privacy, update, power, Explorer, taskbar, Start, theme, input, sound and more). |
| **5 - Finish** | Normal | Finishing touches: startup cleanup, performance counters, the final registry pass and temporary-file cleanup, then a final restart when one is needed. |

Under the hood the preset has three phases - **Preparation** (Normal), **Safe Mode: Windows Security, UAC and drivers** (Safe Mode) and **Debloat and tweaks** (Normal) - and the engine inserts extra Safe Mode phases for Safe Mode tweaks and restarts whenever a phase needs one. AkariOS resumes the run after each restart using a RunOnce entry and `run.json`.

If a phase ends up with nothing to do because of your answers (for example, no driver cleanup and no Safe Mode changes), it is skipped, along with its restart.

### What your answers change

Your picks are applied on top of the preset without changing the built-in preset itself:

- **Browser:** your browser is installed in Helium's place, or left out for "No browser". Picking Edge also keeps Edge.
- **Edge / OneDrive / Notifications / IPv6 / Timer resolution:** choosing to keep them leaves their tweaks out.
- **Store apps:** "Everyday" adds the everyday apps to the preset's keep list; "Don't remove Store apps" leaves the Store app removal group out.
- **Xbox:** keeping Xbox leaves the Xbox apps, Xbox sign-in and Game Bar overlays out of the removal group (needed for Game Pass and some Store games).
- **Windows Security:** "Only turn off VBS" replaces the Defender/UAC tweaks with a single VBS-off tweak; "Leave as it is" leaves all of them out.
- **Graphics drivers:** "Keep my drivers" leaves both DDU tweaks out.
- **Windows Update:** "Security updates only" sets the update mode to security-only instead of paused; "Leave it as it is" leaves the update mode and driver-update block out.
- **Theme / Wallpaper / Taskbar / Animations:** the chosen look is kept, or left as stock Windows. Keeping animations leaves out the visual-effects tweak and every individual visual effect.
- **Laptop:** the Ultimate Performance power plan is left out.

The choices are also written to `akari.log` so you have a record.

## After One-click

- **Restarts are automatic.** Your PC may restart several times. Don't shut it down or interrupt it; it picks up where it left off.
- **Computer restarts into Safe Mode on purpose.** This is normal and temporary; Windows comes back to a normal boot by itself.
- **Install a fresh graphics driver** if you chose DDU. Your old driver was removed.
- **Removed Store apps can be restored** from **Downloads > Windows apps** (they are marked Removed with an Install option when they can be put back).
- **Settings can be undone.** Your run is in **Settings > Recovery > Undo the last run**: it puts your previous values back (settings only).
- **Check what changed.** Home shows **Since AkariOS** before/after numbers (RAM in use, processes, services, startup apps), and **Optimize** shows the live state of each tweak.
- **Logs:** if something goes wrong, `%LOCALAPPDATA%\Akari\akari.log` has the full run (the native app logs to `%LOCALAPPDATA%\AkariOS.Native\akari.log`), and **Settings > Recovery > Save a support file** bundles it for a bug report.

## If something goes wrong

- **Nothing happens after a restart:** make sure you don't power off during a phase; the run resumes from `%ProgramData%\Akari\run.json` through the `Akari.ps1 -Resume` RunOnce entry (the native app uses its own `%ProgramData%\AkariOS.Native\run.json` and `--resume`).
- **A change failed in Safe Mode:** a failure in Safe Mode stops the run and turns Safe Mode off so you don't get stuck.
- **A tweak says it waits for Safe Mode:** that only happens when changing tweaks one by one from Optimize, not during One-click; there the Safe Mode tweaks run in their own phase automatically.
- **You need help:** collect a support file from **Settings > Recovery**, then open an issue at https://github.com/isleap9/AkariOS/issues or ask in the [Discord](https://discord.gg/px2W4VyQK4). See also [Troubleshooting](Troubleshooting).

---

One-click is best on a fresh install. To pick every app and tweak yourself on a PC you already use, see **[Guided setup](Guided-setup)**. For the app's pages and safety features, read **[Basics](Basics)**.
