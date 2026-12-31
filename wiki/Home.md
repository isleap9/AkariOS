# AkariOS Wiki

**Windows, tuned for games.**

AkariOS debloats and optimizes Windows 11 for gaming. It removes the apps you don't want, silences telemetry and background noise, and tunes Windows, your graphics driver and your input devices. You see every change before it happens, and almost every change can be put back.

## Start here

- **[Basics](Basics)** - what AkariOS is, what you need, how to install it, how it keeps you safe, and what the app's pages do.
- **[One-click](One-click)** - the full AkariOS setup in one go: what you can customize, the phases it runs, One-click Lite, and what happens on your PC.
- **[Native app](Native-app)** - the C# WPF app on .NET 10: install, differences from the PowerShell app, One-click Lite, Graphics cards and Competitive Mode.

## Using the app

- **[Guided setup](Guided-setup)** - PowerShell app: pick apps to remove and install, pick tweaks, review every change, then apply them together.
- **[Optimize & tweaks](Optimize)** - how the tweak catalogue is laid out, what each section and category covers, and how State, risks, Apply recommended and What it changes work.
- **[Quick toggles](Quick-toggles)** - the switches gamers reach for, on one page.
- **[Downloads](Downloads)** - 290 apps through winget, updating and uninstalling, and restoring removed Store apps.
- **[Remove apps](Remove-apps)** - Store apps, optional features, Windows features, Edge, WebView2, OneDrive and the legacy app removals.
- **[Per-game settings](Per-game-settings)** - high-performance GPU, fullscreen optimizations off and high CPU priority per game.
- **[Startup, services & tasks](Startup-services-tasks)** - startup apps, service startup types and scheduled tasks, or the AkariOS pick in one go.
- **[Disk space](Disk-space)** - the scan of a drive's biggest folders and files.
- **[Install USB](Install-USB)** - build an `autounattend.xml` for a Windows install USB.
- **[ISO Builder](ISO-Builder)** - build your own Windows 11 ISO with apps, features and Windows AI removed, drivers and AkariOS baked in.
- **[Import / Export](Import-Export)** - PowerShell app: save this PC's settings to a file and load them on another PC.

## Reference

- **[Settings, recovery & undo](Settings-recovery)** - appearance, import/export, run history and Undo, setup checks, support files, updates and where your data lives.
- **[Command line & presets](Command-line)** - every switch in both apps (`-List`, `-Apply`, `-Revert`, `-Preset`, `-RevertPreset`, `-DryRun`, `-Resume`), the preset format, phases and the individual scripts.
- **[Tweaks & internals](Tweaks-internals)** - how a tweak file is written, groups and entries, Safe Mode, phases and the files behind the scenes.
- **[Troubleshooting](Troubleshooting)** - common questions, logs, Safe Mode and where to get help.
- **[Development & contributing](Contributing)** - repository layout, the two apps, tests, ADRs and how to add a tweak.

## What's new in 2.5.0

- **Windows 11 only**: Windows 10 is no longer supported. On Windows 10, stay on [2.4.0](https://github.com/isleap9/AkariOS/releases/tag/v2.4.0).
- **One look for both apps**: the PowerShell app takes the native app's red, black and white design, with a live Dashboard (CPU chart, memory gauge, system and storage), a floating sidebar and Lucide icons.
- **Install AkariOS stays in the window**: One-click shows its progress in an install screen instead of a console, and comes back to it after a restart. Only the Safe Mode part still uses a console.
- **No more question after question**: pick a browser and start, or open **Customize...** to change every option on one page.
- **One-click Lite** (native app): a lighter setup with no Safe Mode and no driver clean.
- **Simpler native app**: Guided, Import / Export and Check my setup are now in the PowerShell app only.

## Quick links

- **Website:** https://isleap9.github.io/AkariOS/
- **Website wiki:** https://isleap9.github.io/AkariOS/wiki/
- **Releases:** https://github.com/isleap9/AkariOS/releases
- **Source code:** https://github.com/isleap9/AkariOS
- **Issues:** https://github.com/isleap9/AkariOS/issues
- **Discord:** https://discord.gg/px2W4VyQK4
- **Credits:** https://github.com/isleap9/AkariOS/blob/main/CREDITS.md
