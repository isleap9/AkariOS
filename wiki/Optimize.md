# Optimize & tweaks

**Optimize** is the tweak catalogue: every change AkariOS can make, grouped like Windows 11 Settings, with each setting's live state on this PC. Changes apply right away, one at a time; there is no Apply button here.

## How the Optimize pages work

- **Sections:** Optimize, Customize, Hardware (shown as Graphics & Hardware), Advanced and Tools. Open a Section to see its Categories, then open a Category.
- **Cards:** each Tweak has a card with its name, description, id, badges (AkariOS, risk, restart, Safe Mode), its live State (**Optimized**, **Default**, **Custom** or **Unknown**) and its control:
  - a **switch** for a Toggle (On applies, Off reverts)
  - a **drop-down** for a Choice, with Recommended and Windows default marked beside the values
  - **Run** or **Open** for an Action
- **Apply recommended:** each titled group on a setting page has **Apply recommended** (when something differs from AkariOS's value). It asks once, then queues every Toggle and Choice in the section that is off AkariOS's recommended value. Advanced and Safe Mode tweaks are left for their own switches.
- **What it changes** (the info button): shows every registry value a Toggle or Choice reads and writes, with **Now**, **Optimized / Recommended**, **Windows default** and **Before** AkariOS's first change. If AkariOS saved the original values, **Undo my change** puts *your* earlier values back.
- **History:** the States are read in the background. Changes are queued in a job so they run one at a time. The first change of a session gets the restore point rule (see [Settings, recovery & undo](Settings-recovery)).
- **Restart bars:** when a change needs Explorer restarted or Windows restarted, an InfoBar appears at the top of the page with **Restart Explorer** or **Restart now**.
- **Safe Mode tweaks:** if a Safe Mode Tweak is switched outside Safe Mode, it waits in a bar. **Restart into Safe Mode** asks once, then restarts, applies the waiting changes and comes back. A waiting change can also be discarded.
- **Search:** use the sidebar search (or Ctrl+F / Ctrl+E) for a Tweak name, id or text. Results are grouped by Section and Category, and the match is highlighted. A suggestion opens its card directly.
- **Power plan presets:** above Optimize > Power plan are tiles for **AkariOS**, **Balanced** and **Battery saver**. One click asks once, then sets every power setting Choice on the page to the preset's values. The preset in use says **In use**.
- **Services, Scheduled tasks, Startup, per-game settings and Disk space** are live lists under their Categories, described on their own pages below.
- **Legacy (PowerShell app only):** the frozen old AkariOS-Ultimate scripts are still under Optimize's Legacy expander. They act right away and are kept for reference; `Tweaks/Ported.psd1` maps them to the one-file Tweaks that replace them. The native app does not include Legacy.

## Optimize

### Gaming

Gaming gathers the tweaks that affect play: game mode and scheduling, Game Bar and recording, display and graphics, startup and background work, network, input and accessibility, Explorer and startup/shutdown behaviour, and security trade-offs.

Groups on the page:

- **Game Mode and scheduling:** Game Mode, HAGS (hardware GPU scheduling), game priorities, system responsiveness, Win32 priority separation, svchost split threshold, background apps off, timer resolution and more.
- **Game Bar and recording:** Game DVR, capture, Xbox Game Bar tips and presence writer, controller Game Bar, full-screen Xbox overlay.
- **Display and graphics:** windowed optimizations, VRR optimizations, Auto HDR, overlays, multiplane overlay off, fullscreen exclusive, desktop composition, wallpaper compression, NVIDIA legacy sharpen.
- **Startup, background and storage:** startup delay, maintenance, fast startup animation, memory compression, last access time, write-cache flushing, defrag schedule, Storage Sense, search, BitLocker, icon cache, temporary-file cleanup.
- **Network:** DNS provider Choice, IPv6 preference, IPv4 only, network throttling, Nagle's algorithm, Razer/ASUS download servers, ICS control.
- **Input and accessibility:** pointer precision, mouse hover time, accessibility shortcuts, scroll bars.
- **System and Explorer:** menu show delay, Alt+Tab, BSOD details, verbose logon, app archiving.
- **Security:** VBS and memory integrity are their own switches; the stronger Defender, UAC and firewall changes live in Advanced > Security.

### Visual effects

This is Performance Options' Visual Effects tab in one place. **performance-visual-effects** sets the overall mode (AkariOS, Let Windows choose, Best appearance, Best performance) first.

Each checkbox is its own Toggle, stored in `UserPreferencesMask` or its own value, and the cards follow Windows' real checkbox direction. AkariOS leaves the selection rectangle and window contents while dragging on. Changes reach the running desktop right away through `SystemParametersInfo`; a restart is not normally needed.

Groups: **All at once**, **Animations**, **Shadows and transparency**, **Windows, thumbnails and text**.

### Power

**Power** holds AkariOS's own power switches:

- **Plan and mode:** **AkariOS Power Plan** (an untouched copy of Windows' Ultimate Performance plan, renamed and made active; your other plans are left alone), power mode, throttling off, video on battery.
- **Sleep and startup:** fast startup off, hibernate off, S3 sleep, standby network, sign-in after sleep, sleep study, lock/sleep hide, hibernate in the power menu.
- **Device power saving:** device and network adapter power saving off.
- **Screen and sleep:** display, sleep, hibernate and disk timeouts, hybrid sleep, wake timers, desktop slideshow.
- **Processor:** min/max state, boost mode, EPP, increase/decrease policies and thresholds, cooling policy, core parking.
- **USB and PCIe:** USB selective suspend, PCIe link state, USB hub timeout and USB 3 link power management.
- **Buttons and lid:** power button, sleep button and lid actions.
- **Battery:** low/critical battery levels, actions and notifications, reserve level, energy saver level, brightness and policy.
- **Graphics and multimedia:** Intel graphics power plan, AMD/ATI sliders and power play, switchable graphics, media sharing, video quality bias, video playback, JavaScript timer, wireless power mode.

The **Power plan** Category next to it holds the active plan's 26 setting Choices (display, sleep, processor, USB, PCIe, battery, graphics and so on) with the presets above them. On a desktop One-click uses the AkariOS Power Plan; on a laptop One-click leaves the power plan out and keeps battery life as it is.

### Privacy

- **Diagnostics and tracking:** telemetry, device usage, inking and typing, document history, PowerShell telemetry, Find My Device, remote assistance, online speech.
- **Ads and suggestions:** ads, advertising ID, publishing wizard.
- **Search:** web search, search highlights, Cortana.
- **Copilot and AI:** Copilot, Copilot key, limits, runtime, microphone access, Settings agent and AI agents.
- **Microsoft 365 Apps:** optional experiences off.
- **App permissions:** camera, location, voice activation, OneDrive folder backup, all app permissions.

### Update

- **Windows Update:** **update-mode** is one Choice: **Paused for a year** (Recommended, AkariOS), **Windows default**, **Security updates only**, **Notify only** or **Windows Update off**. The page also has defer policies, stay on this version, latest early, other products and metered downloads.
- **Restarts:** no restart while signed in, hide shutdown option, restart notifications, restart as soon as possible, notification level.
- **Drivers:** no driver updates, driver co-installers off, block Logitech Assistant.
- **Store and other updates:** Store auto-update, maps auto-update, Delivery Optimization (Disabled, Default, LAN only, LAN and Internet).

Windows Update settings can be changed with **Tools > Fixes > Windows Update reset** if Windows acts up; see [Troubleshooting](Troubleshooting).

## Customize

| Category | What it covers |
|---|---|
| **Taskbar** | Left alignment, position, size, lock, multi-display, unpin, small icons, search/Task view/Widgets/news/Copilot/Chat/Meet Now buttons, tray icons, battery percentage, Quick Settings, clock seconds, hover and flashing behaviour. |
| **Start** | Layout and menu size, AkariOS pins and shortcuts, Recommended, recent and most-used items, suggestions, account notifications, launch tracking, shutdown default. |
| **Explorer** | File extensions, hidden files, This PC on open, drive letters, new tabs, navigation pane folders, gallery/home/network, compact view, check boxes, full path title, thumbnail cache, grouping, desktop icons, separate process, transfer dialog and more. |
| **Context menu** | AkariOS's classic menu and trimmed entries, Take Ownership, Run as administrator, Print, Cast, repair and maintenance entries (SFC, DISM, CHKDSK, restore point, Disk Cleanup, memory diagnostic, battery report and more). |
| **Theme** | Dark mode, black accent, no transparency, AkariOS or black wallpaper, lock and sign-in screens, account pictures, desktop spotlight and icon changes. |
| **System** | Snapping, 100% scaling shortcut, dynamic lighting, Settings home, Aero Shake, fast shutdown, boot UI, password sign-in, reopen apps, consoles, time server, UTC clock, date/time open, fewer questions and extras (autoplay, low disk warning, troubleshooters, share suggestions, web services, long paths, WPBT and more). |
| **Region** | 24-hour clock, first day of week, short date, decimal symbol, list separator. Defaults come from this region's own Windows format. |
| **Notifications** | Do not disturb, notification center, Windows' own notifications, priority list, suggestions and quiet system. |
| **Input** | Mouse pointers and precision, pointer options open, key repeat delay, Num Lock, touch keyboard, language bar, autocorrect, clipboard history, Print Screen Snipping. |
| **Sound** | Communication ducking, loudness equalization, Windows sounds and startup sound. |
| **Accessibility** | Filter Keys, Narrator, scroll bars and accessibility shortcuts. |
| **Apps** | Edge, Brave and Chrome settings and AI off, Outlook classic, Store settings and search ads, Notepad, Photos warning, Windows Terminal warning, app actions off. |

## Hardware

- **Graphics:** MSI mode, P0 state, open display settings, NVIDIA settings and HDCP off, NVIDIA Resizable BAR force, AMD settings and ULPS off, Intel settings.
- **Input:** mouse polling uncapped in background windows.

The native app also has a **Graphics cards** page with live clocks, temperature, power, fan, profiles and fan curves; see [Native app](Native-app).

## Advanced

Advanced holds the changes that need a decision: most are **Advanced only** (left out of Guided unless asked) and some are **Safe Mode** changes that only work in Safe Mode.

| Category | Groups |
|---|---|
| **System** | Prefetch, reserved storage, NVMe driver, Start and Search hosts. |
| **Services** | `advanced-services-off` (Choice: AkariOS recommended, Light, Manual or Windows default), FR33THY's all-off Toggle, Bluetooth/Wi-Fi/VPN/printing service switches, and the live Services list. |
| **Scheduled tasks** | `advanced-remove-scheduled-tasks` (remove every task FR33THY and ZOICWARE turn off) and the live Scheduled tasks list. |
| **Display** | Flip models off, multiplane overlay off, fullscreen exclusive. |
| **Security** | Microsoft Defender settings and full disable, download warning off, firewall off; UAC no prompts and UAC off; core isolation, Spectre/Meltdown, DEP, fault-tolerant heap; encryption, WHQL/Secure Boot bypass and RDP unsigned warning. |
| **Features** | .NET Framework 3.5, Hyper-V, Windows Sandbox (Pro), WSL, Legacy Media, NFS, OpenSSH Server, F8 recovery boot menu, daily registry backup. |

### Services list

Optimize > Advanced > Services shows the services AkariOS, FR33THY and ZOICWARE change, each with what their picks set it to. Actions:

- Change a service's startup type (Automatic, Automatic (delayed start), Manual, Disabled), Start or Stop it.
- Filters: All, Running, Automatic, Manual, Disabled, Changed.
- Search by name, display name or description.
- **Show all** lists every service on this PC, like Windows' Services console, with its Windows default when AkariOS knows it.

Each change goes through the queue with the restore point first. Disabling or stopping a service Windows needs asks first and describes the risk. **Refresh** reads the services again.

### Scheduled tasks list

Optimize > Advanced > Scheduled tasks shows the tasks FR33THY and ZOICWARE turn off, with who and why. Each row has a switch that turns the task on or off right away. Filters: All, Enabled, Disabled, Windows (`\Microsoft\`), Apps. **Show all** lists every task on the PC, like Task Scheduler. **Refresh** reads them again; changes act right away with the restore point first.

## Tools

| Category | Groups |
|---|---|
| **Setup** | Create a restore point, activation, Home to Pro, update all apps. |
| **Drivers** | Latest NVIDIA, AMD and Intel drivers, DDU clean, DDU manual, controller overclock. |
| **Startup** | `oneclick-startup-cleanup` and the live Startup apps list. |
| **Cleanup** | Temporary files, Windows.old, event and Windows logs, NVIDIA shader cache, old duplicate drivers, Disk Cleanup, component store cleanup, disconnected devices, installed drivers (export or delete), and Disk space. |
| **Fixes** | Windows Update reset, network reset, system corruption scan (CHKDSK, SFC, DISM), WinGet reinstall, AutoLogon. |
| **Check** | BIOS, storage, RAM, GPU, OCCT, FurMark, mouse polling and monitor tests, bufferbloat, Autoruns, O&O ShutUp10++, installed programs, Windows and optional features. Links open the named tool (installing it through winget when it is missing). |
| **Refresh** | Reinstall Windows 10/11 with Microsoft's Media Creation Tool, factory reset, Gaming Services repair, local account, network driver, restart to BIOS. |
| **Panels** | Open classic Windows panels: Control Panel, Network Connections, Power Options, Device Manager and others. |

Actions cannot be undone; they say so before they run and ask for confirmation where they change things.

## Risk badges

| Badge | Meaning |
|---|---|
| **Safe** | No trade-offs for most PCs. |
| **Caution** | Read the description first; some apps or setups may need it. |
| **Advanced** | Lowers security or stability on purpose. It asks before applying. |

## Related pages

- [Optimize's live pages](Startup-services-tasks)
- [Per-game settings](Per-game-settings)
- [Disk space](Disk-space)
- [Quick toggles](Quick-toggles)
- [Settings, recovery & undo](Settings-recovery)
- [Tweaks & internals](Tweaks-internals)
