# AkariOS

AkariOS debloats and optimizes Windows 10 22H2 and Windows 11 for gaming. It removes the apps you don't want, turns off
telemetry and background noise, and tunes Windows, the graphics driver and your input devices. You see every change
before it happens, and almost every change can be put back to the Windows default.

## Run it

Open PowerShell and paste:

```powershell
iwr 'https://github.com/isleap9/AkariOS/releases/latest/download/Akari.ps1' -useb | iex
```

It asks for administrator rights, downloads the latest release, checks it against its SHA-256, installs it to
`C:\AkariOS`, adds AkariOS to the Start menu and the desktop and starts it. Run the line again any time to get the
latest version.

Or download `AkariOS-<version>.zip` from [Releases](https://github.com/isleap9/AkariOS/releases), unpack it anywhere
and run `AkariOS.exe`.

Either way, AkariOS updates itself from its About page, and your settings and presets stay in `%LOCALAPPDATA%\Akari`.

### Individual scripts

Prefer the old way, one script per tweak? `AkariOS-Scripts-<version>.zip` on
[Releases](https://github.com/isleap9/AkariOS/releases) has every AkariOS tweak as its own PowerShell script, made from
the app's own tweak files: right-click one and pick Run with PowerShell. Each asks for administrator rights and shows a
menu (Apply or Windows default, a setting's values); `-Mode Apply` / `-Mode Revert` runs it without the menu. The apps
are one Installers menu; Store apps, Optional features and Windows features list what is on the PC.

### The native app

AkariOS is also a native Windows app (WinUI 3 on .NET, no PowerShell engine). From
[Releases](https://github.com/isleap9/AkariOS/releases), `AkariOS-Native-Setup.exe` installs it to
`C:\Program Files\AkariOS` with a Start menu shortcut and an uninstaller; there is nothing else to install first.

It updates itself from Settings › About. It is separate from the PowerShell app above; presets are shared. Its own
source isn't in this repository.

> [!NOTE]
> `AkariOS.exe` is a small launcher that starts `Akari.ps1` as administrator. It isn't code-signed, so the first time
> Windows SmartScreen may say "Windows protected your PC": click **More info**, then **Run anyway**. Some antivirus
> tools flag tools that change Windows settings; the source of the PowerShell app is all in this
> repository. `AkariOS-Native-Setup.exe` isn't signed either.

**Needs:** Windows 10 22H2 or Windows 11, Windows PowerShell 5.1 (built in), an administrator account. Run it on a
PC you can reinstall, ideally a fresh install, the first time.

## What's inside

- **Install AkariOS**
  - **One-click**: the full AkariOS setup in one go (apps, drivers, Safe Mode, tweaks), restarts handled for you. For a
    fresh install.
  - **Guided**: pick the apps to remove and the tweaks to apply, review every change, then apply them in one go.
- **Optimize › Advanced**: every tweak by category (Optimize, Customize, Graphics & Hardware, Advanced, Tools), each
  change applied right away. Also Remove apps and Downloads.
- **Downloads**: browsers, launchers, runtimes, tools and chat apps, mostly through winget, and Store apps the debloat
  removed.
- **Unattend Generator**: an `autounattend.xml` for a Windows install USB (accounts, language, edition, disk, bloatware), after
  Christoph Schneegans' generator.
- **ISO Builder**: your own Windows 11 ISO, after zoicware's zISO Tweaker: apps and features removed, updates, Defender,
  telemetry and Windows AI your way, an answer file and AkariOS built in. It can download the ISO too (UUP Dump for
  23H2 to 26H2 in any language and edition, Massgrave for LTSC and IoT LTSC).
- **Import / Export settings**: save this PC's settings to a file and load them on another PC, reviewed in Guided
  before anything changes.

## Safety

- A Windows restore point is made before the first change of a session.
- Every tweak that changes a setting has a Revert to the stock Windows default. Actions (installs, cleanups, checks)
  can't be undone and say so before they run.
- One-click and some Advanced tweaks lower security on purpose (Defender settings, UAC, memory integrity). They say so
  and ask first.

## Command line

From an elevated PowerShell in the AkariOS folder:

```powershell
.\Akari.ps1 -List                         # every tweak id
.\Akari.ps1 -Apply id1,id2                # apply tweaks
.\Akari.ps1 -Revert id1,id2               # put them back to the Windows default
.\Akari.ps1 -Preset AkariOS               # a preset by name, or a .json file (an exported settings file works too)
.\Akari.ps1 -RevertPreset my-settings.json
```

## Credits and license

AkariOS builds on FR33THY's Ultimate and WinSux, ZOICWARE and zISO Tweaker, Win11Debloat, Christoph Schneegans' unattend
generator and others: see [CREDITS.md](CREDITS.md) for each tweak's source. MIT license: [LICENSE](LICENSE).

## Development

- `src/` is what AkariOS runs from (`Akari.ps1`, `Core/`, `UI/`, `Tweaks/`, `Presets/`, `OneClick/`, `Assets/`); the
  release zip ships it as one `AkariOS\` folder.
- `tests/`: Pester 3.4, `powershell -NoProfile -ExecutionPolicy Bypass -File tests\Run.ps1` (tests never change this
  PC: they use test registry keys, TestDrive and mocks).
- `build/Bootstrap.ps1`: the one-liner's script; `build/Launcher.cs`: `AkariOS.exe`; `build/Scripts.ps1`: the
  individual scripts; `.github/workflows/release.yml` builds them and publishes a release on a `v*` tag.
- `docs/`: the plan, the glossary, decisions (ADRs) and milestone plans. [AGENTS.md](AGENTS.md) is the guide for
  contributors and coding agents.
