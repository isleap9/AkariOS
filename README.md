<div align="center">

<picture>
  <source media="(prefers-color-scheme: dark)" srcset="src/Assets/AkariLogo-dark.png">
  <source media="(prefers-color-scheme: light)" srcset="src/Assets/AkariLogo-light.png">
  <img src="src/Assets/AkariLogo-dark.png" alt="AkariOS" width="110">
</picture>

# AkariOS

**Windows, tuned for games.**

Debloat and optimize Windows 11 for gaming. You see every change before it happens,<br>
and almost every change can be put back to the Windows default.

[![Release](https://img.shields.io/github/v/release/isleap9/AkariOS?style=flat-square&color=ff6b7d&label=release)](https://github.com/isleap9/AkariOS/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/isleap9/AkariOS/total?style=flat-square&color=27272a)](https://github.com/isleap9/AkariOS/releases)
[![Windows](https://img.shields.io/badge/Windows-11-0078D4?style=flat-square&logo=windows11&logoColor=white)](#requirements)
[![PowerShell](https://img.shields.io/badge/PowerShell-5.1-5391FE?style=flat-square&logo=powershell&logoColor=white)](#requirements)
[![License](https://img.shields.io/github/license/isleap9/AkariOS?style=flat-square&color=27272a)](LICENSE)
[![Discord](https://img.shields.io/badge/Discord-join-5865F2?style=flat-square&logo=discord&logoColor=white)](https://discord.gg/px2W4VyQK4)

[**Website**](https://isleap9.github.io/AkariOS/) · [**Wiki**](https://isleap9.github.io/AkariOS/wiki/) · [**Download**](https://github.com/isleap9/AkariOS/releases/latest) · [**Features**](#features) · [**Safety**](#safety) · [**Command line**](#command-line) · [**FAQ**](#faq)

</div>

<!-- Add a screenshot of the app here, e.g. docs/screenshot.png:
<p align="center"><img src="docs/screenshot.png" alt="AkariOS" width="900"></p>
-->

## Quick start

Open **PowerShell** and paste:

```powershell
iwr 'https://github.com/isleap9/AkariOS/releases/latest/download/Akari.ps1' -useb | iex
```

It asks for administrator rights, downloads the latest release, checks it against its SHA-256, installs it to
`C:\AkariOS`, adds AkariOS to the Start menu and the desktop, and starts it. Run the same line again any time to get the
latest version.

<table>
<tr>
<td width="50%" valign="top">

**🎯 At a glance**

- **440+** revertible tweaks in **33** categories
- **290** apps to install through winget
- **148** preinstalled Store apps to remove
- One-click, Lite or Guided setup, restarts handled for you
- Your own Windows 11 ISO and install USB answer file

</td>
<td width="50%" valign="top">

**🛡️ Built to be undone**

- A restore point before the first change of a session
- Every setting has a Revert to the Windows default
- Run history with Undo back to *your* previous values
- Safe / Caution / Advanced badges on every row
- Settings stay in `%LOCALAPPDATA%\Akari` across updates

</td>
</tr>
</table>

## Get AkariOS

| | Download | What it is |
|---|---|---|
| ⚡ **One-line install** *(recommended)* | The command above | Installs to `C:\AkariOS` with shortcuts, verified by SHA-256. Run again to update. |
| 📦 **Portable zip** | `AkariOS-<version>.zip` | Unpack anywhere and run `AkariOS.exe`, a small launcher that starts `Akari.ps1` as administrator. |
| 📜 **Individual scripts** | `AkariOS-Scripts-<version>.zip` | Every tweak as its own PowerShell script, made from the app's own tweak files. |
| **Native app** | `AkariOS-Native-Setup.exe` | A WPF app on .NET 10 with its own installer and uninstaller. Adds One-click Lite, graphics card tuning and Competitive Mode. |

All four are on [Releases](https://github.com/isleap9/AkariOS/releases/latest). The PowerShell app and the native app
update themselves from their About / Settings pages.

<details>
<summary><b>Using the individual scripts</b></summary>
<br>

Right-click a script and pick **Run with PowerShell**. Each one asks for administrator rights and shows a menu: Apply
or Windows default, or a setting's values. `-Mode Apply` / `-Mode Revert` runs it without the menu. The apps are one
Installers menu; Store apps, Optional features and Windows features list what is on the PC.

</details>

> [!NOTE]
> `AkariOS.exe` isn't code-signed, so the first time Windows SmartScreen may say
> "Windows protected your PC": click **More info**, then **Run anyway**. Some antivirus tools flag any tool that changes
> Windows settings; the source of the PowerShell app is all in this repository.

### Requirements

- Windows 11 (Windows 10 is no longer supported since 2.5.0; [2.4.0](https://github.com/isleap9/AkariOS/releases/tag/v2.4.0) is the last release for it)
- Windows PowerShell 5.1 (built into Windows)
- An administrator account
- The first time, a PC you can reinstall, ideally a fresh install

## Features

### Install AkariOS

| Mode | For | What happens |
|---|---|---|
| **One-click Standard** | A fresh install | The full AkariOS setup in one go. Pick a browser and start, or change every option under Customize. Restarts and Safe Mode are handled for you. |
| **One-click Lite** *(native app)* | A lighter setup | Fewer apps removed and fewer tweaks, no Safe Mode and no driver clean. |
| **Guided** *(PowerShell app)* | A PC you already use | Pick the apps to remove and the tweaks to apply, review every change, then apply them in one go. |

One-click Standard runs the `AkariOS` preset in three phases, with its progress in the window:

| Phase | Boot | Does |
|:-:|---|---|
| 1 · Preparation | Normal | Pauses updates, installs 7-Zip, the VC++ and DirectX runtimes, prepares Display Driver Uninstaller |
| 2 · Safe Mode | Safe Mode | Windows Security settings, UAC, a clean graphics driver removal |
| 3 · Debloat and tweaks | Normal | Store apps, features, Edge and OneDrive (outside the keep-lists), then every tweak marked AkariOS |

When it's done, Home shows before and after numbers: RAM in use, processes, running services and startup apps.

### Everything else

| | |
|---|---|
| 🎛️ **Optimize** | Every tweak by category, laid out like Windows 11 Settings. Each row shows the setting's live state, a risk badge and **Optimize** / **Default**. Changes apply right away. |
| ✅ **Quick toggles** | Game Mode, Game DVR, GPU scheduling, MPO, fullscreen exclusive, VBS, UAC, Defender, Wi-Fi / Bluetooth / VPN / printing services and more, on one page. |
| ⬇️ **Downloads** | 290 apps in 17 categories through winget (browsers, launchers, chat, media, dev tools, utilities…) plus the Store apps the debloat removed. Update all, uninstall, show installed. |
| 🗑️ **Remove apps** | 148 preinstalled Store apps with recommendations, optional features and Windows features with keep-lists, Edge, WebView2, OneDrive. |
| 🎮 **Per-game settings** | Finds your Steam, Epic and GOG games (or add an exe): high-performance GPU, fullscreen optimizations off, high CPU priority. |
| 🚀 **Startup apps** | Every app that starts with Windows, as Task Manager lists them, each with a switch and Remove. |
| ⚙️ **Services and scheduled tasks** | Every service's startup type and every scheduled task, or the AkariOS pick in one go. |
| 💽 **Disk space** | What fills a drive: its biggest folders and files, scanned in the background. Read only. |
| 💿 **ISO Builder** | Your own Windows 11 ISO, after zoicware's zISO Tweaker: apps, features and Windows AI removed, updates and Defender your way, this PC's drivers, an answer file and AkariOS built in. Downloads the ISO too: UUP Dump for 23H2 to 26H2 in any language and edition, Massgrave for LTSC and IoT LTSC. Lite and Minimal modes after Tiny11 Builder. |
| 🔌 **Install USB** | An `autounattend.xml` for a Windows install USB (accounts, language, edition, disk, bloatware), a PowerShell port of Christoph Schneegans' generator. |
| 🔁 **Import / Export** *(PowerShell app)* | Save this PC's settings to a file and load them on another PC, reviewed in Guided before anything changes. |

### The catalogue

<details>
<summary><b>All 33 categories</b> (click to expand)</summary>
<br>

| Section | Category | What's inside |
|---|---|---|
| **Optimize** | Gaming | Game Mode, Game DVR, GPU scheduling, performance, network, input and tuning tweaks |
| | Visual effects | Performance Options in one place: animations, shadows, Peek, font smoothing |
| | Power | Power plan presets, the active plan builder, sleep, devices and battery |
| | Privacy | Ads and suggestions, Copilot and AI, activity history, app permissions, location |
| | Update | Pause or defer updates, no driver updates, Store app updates, stay on this version |
| **Customize** | Taskbar | Alignment, the Search, Widgets and Copilot buttons, tray icons, Quick Settings |
| | Start | AkariOS pins, Recommended, All apps, recent files and suggestions |
| | Explorer | Classic right-click menu, file extensions, hidden files, the navigation pane |
| | Context menu | Right-click entries to add or remove: Take Ownership, Run as administrator, Print, Cast |
| | Theme | Dark mode, the AkariOS wallpaper, lock and sign-in screens, transparency |
| | System | Alt+Tab, consoles, snapping, shut down, display scaling, the clock |
| | Region | The 24-hour clock, first day of the week, date format, decimal symbol, list separator |
| | Notifications | Do not disturb, the notification center, Windows' own notifications |
| | Input | Mouse pointers and precision, key repeat, touch keyboard, autocorrect |
| | Sound | Call ducking, loudness equalization, Windows and startup sounds |
| | Accessibility | Filter Keys, Narrator, scroll bars, accessibility shortcuts |
| | Apps | Edge, Brave, Notepad, Photos, Microsoft Store, Windows Terminal, Outlook |
| **Hardware** | Graphics | NVIDIA, AMD and Intel settings, MSI mode, full GPU clocks, Resizable BAR |
| | Input | Mouse polling in background windows |
| **Advanced** | System | Prefetch, reserved storage, the NVMe driver, the Start and Search hosts |
| | Services | Every Windows service's startup type, or most of them off at once |
| | Scheduled tasks | Every scheduled task on or off, or all of them removed |
| | Display | Flip models and multiplane overlay |
| | Security | Microsoft Defender, the firewall, SmartScreen, Spectre and Meltdown, core isolation |
| | Features | .NET 3.5, Hyper-V, Sandbox, WSL, OpenSSH Server, F8 recovery |
| **Tools** | Setup | A restore point, activation, Home to Pro, updating every app |
| | Drivers | The latest NVIDIA, AMD and Intel drivers, a DDU clean, controller overclock |
| | Startup | Every app that starts with Windows on or off, or all of them removed |
| | Cleanup | Temporary files, Windows.old, logs, old drivers |
| | Fixes | Windows Update reset, network reset, corruption scan, WinGet reinstall |
| | Check | BIOS, storage, RAM, GPU and polling rate tests, O&O ShutUp10++ |
| | Refresh | Reinstall Windows, factory reset, Gaming Services repair, restart to BIOS |
| | Panels | Control Panel, Network Connections, Power Options and the other classic panels |

</details>

## Safety

- **Restore point first.** The first launch offers once to create a System Restore point, and a restore point is
  ensured before the first change of a session (an existing AkariOS restore point is reused without asking). If System
  Protection is off, AkariOS turns it on for the system drive.
- **Revert to default.** Every tweak that changes a setting has a Revert to the stock Windows default; the loader
  rejects a tweak without one.
- **Undo your own values.** Before a run, each registry value is saved as it was. Undo writes your values back, not just
  Windows' defaults. The last 10 runs are kept.
- **Honest about the rest.** Actions (installs, cleanups, checks) can't be undone and say so before they run.
- **Risk badges.** Every row is **Safe**, **Caution** or **Advanced**.

> [!WARNING]
> One-click and some Advanced tweaks lower security on purpose (Defender settings, UAC, memory integrity). They say so
> and ask first. Use AkariOS at your own risk, ideally on a fresh install the first time.

## Command line

The GUI and the command line share the same engine. From an elevated PowerShell in the AkariOS folder:

```powershell
.\Akari.ps1 -List                          # every tweak id
.\Akari.ps1 -Apply id1,id2                 # apply tweaks
.\Akari.ps1 -Revert id1,id2                # put them back to the Windows default
.\Akari.ps1 -Preset AkariOS                # a preset by name, or a .json file (an exported settings file works too)
.\Akari.ps1 -RevertPreset my-settings.json # revert a whole preset
```

## FAQ

<details>
<summary><b>Can I undo what AkariOS changed?</b></summary>
<br>
Yes, for settings: the restore point, each tweak's Revert to the Windows default, and Run history's Undo back to your
own values. Installs, cleanups and removed apps can't be undone, and AkariOS tells you before they run.
</details>

<details>
<summary><b>One-click, Lite or Guided?</b></summary>
<br>
One-click Standard is the full AkariOS setup for a fresh install; it restarts into Safe Mode and back on its own. One-click
Lite (native app) is a lighter setup without Safe Mode. Guided (PowerShell app) is for a PC you already use: you choose
every app and tweak and review the list first. Optimize and Quick toggles change settings
one at a time.
</details>

<details>
<summary><b>Where are my settings?</b></summary>
<br>
In <code>%LOCALAPPDATA%\Akari</code>: settings, presets, the log and run history. They survive updates.
</details>

<details>
<summary><b>Does it work on Windows 10?</b></summary>
<br>
Not any more: since 2.5.0 AkariOS supports Windows 11 only. On Windows 10, stay on
<a href="https://github.com/isleap9/AkariOS/releases/tag/v2.4.0">2.4.0</a> and don't update.
</details>

## Development

```
src/            what AkariOS runs from: Akari.ps1, Core/, UI/, Tweaks/, Presets/, OneClick/, Assets/
tests/          Pester 3.4 suites (they never change this PC: test registry keys, TestDrive and mocks)
build/          Bootstrap.ps1 (the one-liner), Launcher.cs (AkariOS.exe), Scripts.ps1 (the individual scripts), Native.ps1 (the native exe and installer)
app/            the native app: C# WPF on .NET 10, its engine, catalogue and tests
native/         the Rust UI reference (not built or shipped)
docs/           the plan, the glossary, decisions (ADRs) and milestone plans
site/           the website, published to GitHub Pages (its wiki at site/wiki/)
wiki/           source for the GitHub Wiki (github.com/isleap9/AkariOS/wiki)
```

**Tweaks are data, one per file.** Each tweak in `src/Tweaks/` is a small `.ps1` that returns a hashtable; the GUI, the
CLI and the individual scripts are all built from it.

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
    Registry    = @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\PriorityControl'; Name = 'Win32PrioritySeparation'; Type = 'DWord' }
    Choices     = @( @{ Value = 0x26; Label = '0x26 short, variable, 3:1' }, @{ Value = 0x28; Label = '0x28 short, fixed' } )
    Recommended = 0x26
    Default     = 2
}
```

- Run the tests: `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Run.ps1`
- Release: push a `v*` tag matching `$AkariVersion` in `src/Core/Version.ps1`; `.github/workflows/release.yml` builds
  and publishes it.
- [AGENTS.md](AGENTS.md) is the guide for contributors and coding agents.

## Credits

AkariOS builds on the work of
[FR33THY Ultimate](https://github.com/FR33THYFR33THY/Ultimate) and [WinSux](https://github.com/FR33THYFR33THY/WinSux),
[ZOICWARE](https://github.com/zoicware/ZOICWARE) and [zISO Tweaker](https://github.com/zoicware/zISOTweaker),
[Win11Debloat](https://github.com/Raphire/Win11Debloat),
[winutil](https://github.com/ChrisTitusTech/winutil),
[Sophia Script](https://github.com/farag2/Sophia-Script-for-Windows),
[Christoph Schneegans' unattend generator](https://github.com/cschneegans/unattend-generator),
[Tiny11 Builder](https://github.com/ntdevlabs/tiny11builder),
[NVIDIA Profile Inspector](https://github.com/Orbmu2k/nvidiaProfileInspector),
[Display Driver Uninstaller](https://www.wagnardsoft.com/display-driver-uninstaller-ddu) and
[Lucide](https://lucide.dev).
[CREDITS.md](CREDITS.md) lists each tweak's source.

## License

[MIT](LICENSE) © 2026 isleap9

<sub>AkariOS is an independent project and is not affiliated with or endorsed by Microsoft. Windows is a trademark of
Microsoft Corporation.</sub>
