# AkariOS Wiki

**Windows, tuned for games.**

AkariOS debloats and optimizes Windows 10 22H2 and Windows 11 for gaming. It removes the apps you don't want, silences telemetry and background noise, and tunes Windows, your graphics driver and your input devices. You see every change before it happens, and almost every change can be put back.

## Start here

- **[Basics](Basics)** - what AkariOS is, what you need, how to install it, how it keeps you safe, and what the app's pages do.
- **[One-click](One-click)** - the full AkariOS setup in one go: every question it asks, the phases it runs, and what happens on your PC.
- **[Native app](Native-app)** - the C# WPF app on .NET 10: install, differences from the PowerShell app, Graphics cards and Competitive Mode.

## Using the app

- **[Guided setup](Guided-setup)** - pick apps to remove and install, pick tweaks, review every change, then apply them together.
- **[Optimize & tweaks](Optimize)** - how the tweak catalogue is laid out, what each section and category covers, and how State, risks, Apply recommended and What it changes work.
- **[Quick toggles](Quick-toggles)** - the switches gamers reach for, on one page.
- **[Downloads](Downloads)** - 290 apps through winget, updating and uninstalling, and restoring removed Store apps.
- **[Remove apps](Remove-apps)** - Store apps, optional features, Windows features, Edge, WebView2, OneDrive and the legacy app removals.
- **[Per-game settings](Per-game-settings)** - high-performance GPU, fullscreen optimizations off and high CPU priority per game.
- **[Startup, services & tasks](Startup-services-tasks)** - startup apps, service startup types and scheduled tasks, or the AkariOS pick in one go.
- **[Disk space](Disk-space)** - the scan of a drive's biggest folders and files.
- **[Install USB](Install-USB)** - build an `autounattend.xml` for a Windows install USB.
- **[ISO Builder](ISO-Builder)** - build your own Windows 11 ISO with apps, features and Windows AI removed, drivers and AkariOS baked in.
- **[Import / Export](Import-Export)** - save this PC's settings to a file and load them on another PC.

## Reference

- **[Settings, recovery & undo](Settings-recovery)** - appearance, import/export, run history and Undo, setup checks, support files, updates and where your data lives.
- **[Command line & presets](Command-line)** - every switch in both apps (`-List`, `-Apply`, `-Revert`, `-Preset`, `-RevertPreset`, `-DryRun`, `-Resume`), the preset format, phases and the individual scripts.
- **[Tweaks & internals](Tweaks-internals)** - how a tweak file is written, groups and entries, Safe Mode, phases and the files behind the scenes.
- **[Troubleshooting](Troubleshooting)** - common questions, logs, Safe Mode and where to get help.
- **[Development & contributing](Contributing)** - repository layout, the two apps, tests, ADRs and how to add a tweak.

## What's new in 2.4.0

- **The native app is released again**: a C# WPF app on .NET 10 with the red, black and white look and its own installer, `AkariOS-Native-Setup.exe`. It shares the tweak catalogue and presets with the PowerShell app and adds a live Dashboard, Graphics cards and Competitive Mode.
- **First-run restore point**: AkariOS now offers once to create a System Restore point when you first open it, and reuses an existing AkariOS restore point without asking on later runs.
- **Visual effects fixes**: `UserPreferencesMask` is written as a binary value and window thumbnails read their real default, so the Visual effects page shows the right state after One-click.
- **Both test suites in CI and releases**: the PowerShell Pester tests and the native .NET tests run before a release, and the release attaches the native installer beside the PowerShell zip and scripts.

## Quick links

- **Website:** https://isleap9.github.io/AkariOS/
- **Website wiki:** https://isleap9.github.io/AkariOS/wiki/
- **Releases:** https://github.com/isleap9/AkariOS/releases
- **Source code:** https://github.com/isleap9/AkariOS
- **Issues:** https://github.com/isleap9/AkariOS/issues
- **Discord:** https://discord.gg/px2W4VyQK4
- **Credits:** https://github.com/isleap9/AkariOS/blob/main/CREDITS.md
