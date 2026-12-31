# One-click

**One-click Standard** is the full AkariOS setup in one go, recommended for a fresh Windows install. It removes bloat, tunes Windows, cleans graphics drivers, handles the trip through Safe Mode and takes roughly 20 minutes. Your PC restarts several times; AkariOS resumes by itself each time until the setup is finished. **One-click Lite** is a lighter setup (see [below](#one-click-lite)).

> [!WARNING]
> One-click changes a lot of Windows, restarts several times, and can lower security on purpose (Defender settings, UAC, memory integrity). Use it on a fresh install or a PC you can reinstall. Save your work and don't interrupt it.

## Before you start

- **Use a fresh install or a PC you can reinstall.** Remove anything you can't afford to lose first.
- **Connect to the internet.** Windows Update and Store changes, the browser, runtimes and DDU need it.
- **Plug in a laptop** and keep it plugged in.
- **Save your work.** Your PC restarts several times, including once into Safe Mode.
- **BitLocker is turned off.** One-click Standard decrypts every BitLocker drive and has no option to keep it; turn it back on in Windows' BitLocker settings afterwards.
- **If you clean your graphics drivers**, download or note where to get a fresh graphics driver *before* starting; you install it after One-click finishes.

The first time you open AkariOS it offers once to create a System Restore point. When One-click starts it makes sure a restore point exists before its first change: an AkariOS restore point that is already there is reused without asking. If System Protection is off, AkariOS enables it for the system drive.

## Starting One-click

Open **Install AkariOS**:

1. Pick a **browser** in the row at the top: Helium (recommended), Google Chrome, Brave or Firefox.
2. Press **Start One-click** (Standard) or **Start Lite** to use the recommended options, or **Customize...** to change them first.
3. Read the confirmation, which lists what will change, and accept it. **Cancel** changes nothing.

**What One-click Standard does** and **What One-click Lite does** lower on the page unfold the phases.

## What you can customize

**Customize...** opens one page with every option, grouped as Apps, Security and drivers, Windows, Look and feel, and Extras. The recommended options are already selected. **Reset to recommended** puts them back, **Back** returns without starting, and **Start One-click** uses what is selected. Your picks are kept until you close the app.

| Option | Choices (recommended first unless noted) |
|---|---|
| **Browser** | Helium (recommended), Google Chrome, Brave or Firefox. |
| **Microsoft Edge** | **Remove Microsoft Edge** (recommended) - **Keep Microsoft Edge** |
| **OneDrive** | **Remove OneDrive** (recommended) - **Keep OneDrive** |
| **Store apps** | **Remove every app AkariOS removes** (recommended) - **Keep the everyday apps** (Calculator, Camera, Media Player, Clock, Sound Recorder, Sticky Notes) - **Don't remove Store apps** |
| **Xbox and Game Pass** | **Remove the Xbox apps** (recommended) - **Keep the Xbox apps** |
| **Windows Security** | **AkariOS optimization** (recommended) - **Only turn off virtualization-based security** - **Leave Windows Security as it is** |
| **Graphics drivers** | **Clean them with DDU** (desktop recommended) - **Keep my drivers** (laptop recommended; a laptop starts on this option) |
| **Windows Update** | **Pause updates for a year, no driver updates** (recommended) - **Security updates only** *(not offered on Home)* - **Leave Windows Update as it is** |
| **Notifications** | **Turn notifications off** (recommended) - **Keep notifications** |
| **IPv6** | **IPv4 only** (recommended) - **Keep IPv6 on** |
| **Theme** | **AkariOS black theme** (recommended: dark mode, black accent and lock screen, no transparency) - **Dark mode only** - **Leave the theme as it is** |
| **Wallpaper** | **AkariOS wallpaper** (recommended) - **Black wallpaper** - **Leave it as it is** |
| **Taskbar** | **AkariOS taskbar** (recommended: left aligned, no search or Task view, apps unpinned, every tray icon shown) - **Leave the taskbar layout as it is** |
| **Animations** | **Turn animations off** (recommended) - **Keep the animations** |
| **Timer resolution service** | **Don't install it** (recommended) - **Install the timer resolution service** |

A few things worth knowing about these choices:

- **Edge:** AkariOS removes Microsoft Edge, but WebView2 (which apps need) stays.
- **Store apps:** The Microsoft Store, Photos, Paint, Notepad and the Snipping Tool always stay.
- **Windows Security:** "AkariOS optimization" applies Defender settings, UAC off and Defender scheduled tasks off. "Only turn off virtualization-based security" turns off VBS and leaves the rest alone; some anti-cheats need VBS or memory integrity on, so choose "Leave Windows Security as it is" for those games.
- **Graphics drivers:** DDU removes both graphics and audio drivers in Safe Mode. You install a fresh graphics driver afterwards. On a laptop this can be hard to undo, which is why laptops start on **Keep my drivers**.
- **IPv6:** AkariOS turns IPv6 off by default; keep it if your provider or network needs it.
- **Theme, Wallpaper, Taskbar, Animations:** choosing "Leave it" leaves those tweaks out; "Dark mode only" keeps dark mode and leaves out AkariOS's black accent, black lock screen and no-transparency tweaks.

## The warning before it starts

Before anything runs, AkariOS shows a warning built from your options; the native app also lists what will change. It reminds you to:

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

One-click runs the built-in **AkariOS preset** (`src/Presets/AkariOS.json`) in the app's window. The **install screen** covers the app while it runs: a liquid gauge fills with the overall progress, next to the current phase, the change running now, the Applied / Already set / Skipped / Failed counts and the latest results. The window can't be closed until it is done. Your options trim or adjust the preset. The setup is described as five phases; AkariOS restarts the PC between phases and resumes automatically: before a restart the screen counts down five seconds, and afterwards AkariOS opens on the install screen again. While Windows is in Safe Mode the progress shows in a console window instead; the install screen returns with normal Windows. At the end it shows the result and **Open AkariOS**.

| Phase | Boot mode | What it does |
|---|---|---|
| **1 - Prepare** | Normal | Allows scripts, makes a restore point, gets the graphics driver cleanup (DDU) ready, sets up Windows Update and Store update settings, and installs the basics: 7-Zip, the Visual C++ and DirectX runtimes, and your chosen browser. |
| **2 - Drivers** | Safe Mode | Restarts into Safe Mode and removes graphics and audio drivers with Display Driver Uninstaller (only if you chose DDU). |
| **3 - Safe Mode** | Safe Mode | Applies the Windows Security changes that only work in Safe Mode (Defender protections and notifications, UAC, Defender scheduled tasks), then restarts back to normal Windows. |
| **4 - Debloat and tweaks** | Normal | Removes the Store apps, optional features, Windows features, Edge, OneDrive and legacy apps in the keep-lists' scope; imports AkariOS's registry settings and applies every AkariOS Tweak (gaming, performance, privacy, update, power, Explorer, taskbar, Start, theme, input, sound and more). |
| **5 - Finish** | Normal | Finishing touches: startup cleanup, performance counters, the final registry pass and temporary-file cleanup, then a final restart when one is needed. |

Under the hood the preset has three phases - **Preparation** (Normal), **Safe Mode: Windows Security, UAC and drivers** (Safe Mode) and **Debloat and tweaks** (Normal) - and the engine inserts extra Safe Mode phases for Safe Mode tweaks and restarts whenever a phase needs one. AkariOS resumes the run after each restart using a RunOnce entry and `run.json`.

If a phase ends up with nothing to do because of your options (for example, no driver cleanup and no Safe Mode changes), it is skipped, along with its restart.

### What your options change

Your picks are applied on top of the preset without changing the built-in preset itself:

- **Browser:** your browser is installed in Helium's place.
- **Edge / OneDrive / Notifications / IPv6 / Timer resolution:** choosing to keep them leaves their tweaks out.
- **Store apps:** "Everyday" adds the everyday apps to the preset's keep list; "Don't remove Store apps" leaves the Store app removal group out.
- **Xbox:** keeping Xbox leaves the Xbox apps, Xbox sign-in and Game Bar overlays out of the removal group (needed for Game Pass and some Store games).
- **Windows Security:** "Only turn off VBS" replaces the Defender/UAC tweaks with a single VBS-off tweak; "Leave as it is" leaves all of them out.
- **Graphics drivers:** "Keep my drivers" leaves both DDU tweaks out.
- **Windows Update:** "Security updates only" sets the update mode to security-only instead of paused; "Leave it as it is" leaves the update mode and driver-update block out.
- **Theme / Wallpaper / Taskbar / Animations:** the chosen look is kept, or left as stock Windows. Keeping animations leaves out the visual-effects tweak and every individual visual effect.
- **Laptop:** the Ultimate Performance power plan is left out.

The choices are also written to `akari.log` so you have a record.

## One-click Lite

**One-click Lite** is a lighter setup, beside Standard on the Install AkariOS page. It never enters Safe Mode, doesn't touch your graphics drivers and leaves UAC and most of Windows Security alone. The PC needs one restart when it finishes.

| Phase | What it does |
|---|---|
| **1 - Prepare** | Makes a restore point, installs your browser, 7-Zip and the Visual C++ runtimes. |
| **2 - Debloat and tweaks** | Removes a shorter list of Store apps, Xbox, OneDrive and Microsoft Edge, then applies the lite privacy, interface, system, services, tasks, power and cleanup settings. |

It has its own **Customize...** page:

| Group | Options |
|---|---|
| **Apps** | 7-Zip, Store apps, Xbox and Game Bar, OneDrive, WebView2 (kept unless you remove it) |
| **Privacy** | Location, app permissions, background apps, clipboard history, Defender samples, Mobile hotspot |
| **Interface** | Dark theme, transparency, file extensions and hidden files, Explorer opening to This PC, the classic right-click menu, taskbar, mouse and keyboard |
| **System** | AkariOS Power Plan (not offered on a laptop), USB selective suspend, hibernation, Win32PrioritySeparation, BitLocker, memory compression |
| **Cleanup** | Temporary files, reserved storage, Disk Cleanup |

> [!WARNING]
> With the recommended options, Lite **decrypts your BitLocker drives** and stops Microsoft Defender from sending samples. It also turns off Mobile hotspot, and removing Xbox stops Game Pass and Xbox sign-in. Open **Customize...** first if you want to keep any of these.

## After One-click

- **Restarts are automatic.** Your PC may restart several times. Don't shut it down or interrupt it; it picks up where it left off.
- **Computer restarts into Safe Mode on purpose.** This is normal and temporary; Windows comes back to a normal boot by itself.
- **Install a fresh graphics driver** if you chose DDU. Your old driver was removed.
- **Removed Store apps can be restored** from **Downloads > Windows apps** (they are marked Removed with an Install option when they can be put back).
- **Settings can be undone.** Your run is in **Settings > Recovery > Undo the last run**: it puts your previous values back (settings only).
- **Check what changed.** Home shows **Since AkariOS** before/after numbers (RAM in use, processes, services, startup apps), and **Optimize** shows the live state of each tweak.
- **Logs:** if something goes wrong, `%LOCALAPPDATA%\Akari\akari.log` has the full run (the native app logs to `%LOCALAPPDATA%\AkariOS.Native\akari.log`), and **Settings > Recovery > Save a support file** bundles it for a bug report.

## If something goes wrong

- **Nothing happens after a restart:** make sure you don't power off during a phase; the run resumes from `%ProgramData%\Akari\run.json` through a RunOnce entry (the native app uses its own `%ProgramData%\AkariOS.Native\run.json`). Opening AkariOS yourself also continues a saved One-click.
- **A change failed in Safe Mode:** a failure in Safe Mode stops the run and turns Safe Mode off so you don't get stuck.
- **A tweak says it waits for Safe Mode:** that only happens when changing tweaks one by one from Optimize, not during One-click; there the Safe Mode tweaks run in their own phase automatically.
- **You need help:** collect a support file from **Settings > Recovery**, then open an issue at https://github.com/isleap9/AkariOS/issues or ask in the [Discord](https://discord.gg/px2W4VyQK4). See also [Troubleshooting](Troubleshooting).

---

One-click is best on a fresh install. To pick every app and tweak yourself on a PC you already use, see **[Guided setup](Guided-setup)**. For the app's pages and safety features, read **[Basics](Basics)**.
