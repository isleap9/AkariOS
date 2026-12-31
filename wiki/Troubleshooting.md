# Troubleshooting

Most problems leave a clear line in the log and can be fixed from the app. This page covers the common ones. For a bug report, save a support file first (see below).

## First steps for any problem

1. **Settings > Recovery > Save a support file** saves a zip of the logs, state, settings, run record and `system.txt` with your names removed. Attach it to an issue: https://github.com/isleap9/AkariOS/issues
2. Find the log:
   - PowerShell app: `%LOCALAPPDATA%\Akari\akari.log` (older half `akari.log.1`; Settings > Recovery > Logs opens the folder)
   - native app: `%LOCALAPPDATA%\AkariOS.Native\akari.log`
3. Note what you were doing and any error text on screen or in the log.
4. Ask in the [Discord](https://discord.gg/px2W4VyQK4) if you want to talk it through.

## Installation and startup

### Does AkariOS work on Windows 10?

No. Since 2.5.0 only Windows 11 is supported and tested. The app doesn't block Windows 10, but nothing is checked there: don't update, and stay on [2.4.0](https://github.com/isleap9/AkariOS/releases/tag/v2.4.0).

### Windows says "Windows protected your PC" or SmartScreen blocks it

`AkariOS.exe`, `AkariOS-Native-Setup.exe` and the native exe are not code-signed. Click **More info**, then **Run anyway**. If you downloaded the zip, right-click the zip > **Properties** > **Unblock** before extracting.

### My antivirus flags AkariOS

Any tool that changes Windows settings, especially security settings, is often flagged. The source of both apps is in the repository; you can read every tweak file (it is plain PowerShell data). You can also use the **Individual scripts** zip to run one tweak at a time.

### AkariOS says it is already running

Only one AkariOS can run at a time (it shares `run.json`, history and the restore point rule). Close the window or the console it opened behind it, then start again. Check Task Manager for a leftover `AkariOS-Native.exe` or `powershell.exe` window.

### The PowerShell app starts but the window is blank or closes

Run `Akari.ps1` from an elevated PowerShell to see the console errors, or read `%LOCALAPPDATA%\Akari\akari.log`. A crashed launch writes the error there (and shows a message box if WPF loaded). Common causes: missing `UI`/`Tweaks` folders after a partial extraction (extract the whole zip) or Windows PowerShell 5.1 not available.

### The native app won't start or closes at launch

Run it from a normal, elevated command prompt (`"C:\Program Files\AkariOS\AkariOS-Native.exe"`) and read `%LOCALAPPDATA%\AkariOS.Native\akari.log`. If it was installed over an old copy, reinstall `AkariOS-Native-Setup.exe`. The native app requires 64-bit Windows 11.

### My update fails or says it is blocked

- **Developer copy:** a folder with `.git` (PowerShell app) or an unpublished native build can't self-update; use `git pull` or a release build.
- **A Run in phases is saved:** finish or clear `run.json` (finish the Run, or delete the file if the PC is already back to normal).
- **Changes are running / waiting:** wait for the job or Safe Mode changes to finish.
- **GitHub errors:** network or rate limit; the message says when the limit resets. Try again later, or run the one-liner again for the PowerShell app.
- **Native app setup fails:** run `AkariOS-Native-Setup.exe` by hand from [Releases](https://github.com/isleap9/AkariOS/releases/latest).

## Restore points and safety

### A restore point failed

The first-run offer and the per-session restore point show the failure reason. Common causes: System Protection couldn't be enabled, not enough disk space for shadow copies, or the System Restore service is disabled. Free some space on the system drive, then use **Optimize > Tools > Setup > Create restore point** or Windows' System Restore to try again. You can choose **Apply anyway** when asked; changes still run, and the log records the failure.

### No restore point was made before a change

- Downloads (app installs) never make one.
- A restore point is made once per session, or reused when an AkariOS restore point already exists. If you changed something after a failed restore point or chose to skip, later changes in the same session don't prompt again; use **Create restore point** in Tools.

### System Protection was off

AkariOS turns System Protection on for the system drive when it creates its restore point. The first-run dialog and the restore point failure message tell you if it failed.

## Changes, States and Undo

### A change failed

Open the log for the error. On Optimize, the card shows the failure and can be retried; in a Run, the result lists it under **Needs attention** with **Open log**. Typical causes:

- Antivirus or a Windows policy protected the key or file.
- A service or feature was already removed by another change (it often counts as done).
- The PC is not in the state the Tweak needs (for example a GPU vendor Tweak on another card, or a laptop-only Tweak on a desktop).
- A winget install failed (see app installs below).

### My setting went back to Windows' default after an update

Windows updates can reset some settings. In the PowerShell app, open **Settings > Recovery > Check my setup** (or click **Review** on Home's drift InfoBar). It finds settings AkariOS set that no longer match and opens Guided's Tweaks step with them ticked so you can re-apply them. In the native app, open the page in Optimize and use **Apply recommended**.

### Undo the last run says nothing can be undone

Undo covers settings from the last **Guided Run** or **run in phases** (One-click, CLI presets). Single changes made in Optimize are reverted from their own cards (turn the switch off or pick Windows default). Actions, app removals and installs can't be undone by Undo; the dialog lists them. If the last record was already undone, it is renamed `.undone` and the next Undo goes one record further back.

### I want my original values back for one Tweak

Open the card's info button **What it changes**. If AkariOS saved the values from before it first changed the Tweak, **Undo my change** puts those values back. This is separate from Undo the last run and works even outside a Run.

### Safe Mode Tweak says it waits

In Optimize and Quick toggles, a Safe Mode Tweak can't run in normal Windows. It waits in the Safe Mode bar; choose **Restart into Safe Mode** to go there, apply the waiting changes and come back (asks first). During Guided or One-click the Safe Mode phase is handled automatically.

### A Safe Mode run stopped or the PC is stuck in Safe Mode

A failed change in Safe Mode stops the Run and turns Safe Mode off. If the PC still boots into Safe Mode after a crash or power loss, run `bcdedit /deletevalue {current} safeboot` in an administrator command prompt (Safe Mode's command prompt works) and restart. Then check `akari.log` for what happened.

### Defender, UAC or another security setting won't stay changed

These keys are protected from a normal administrator; AkariOS writes them as TrustedInstaller and uses Safe Mode where needed (Defender settings in One-click). If an antivirus or Windows Tamper Protection blocks it, the change fails and the log says so. Turn off Tamper Protection/third-party protection or revert the change, and reboot once Windows asks.

### The whole one-click run stopped after a restart

Uninterrupted runs resume by themselves. If you powered off mid-phase, Windows may not have run the RunOnce yet: start AkariOS again and a saved One-click continues in the install screen. A preset started from the command line continues with `Akari.ps1 -Resume` (native: `AkariOS-Native.exe --resume`). If nothing was saved, start the setup again. Check `akari.log` for the stop reason (a Safe Mode failure logs it).

## Apps and Store

### An app install fails

1. Open **Optimize > Tools > Fixes > WinGet reinstall** to reinstall/update App Installer. The app also tries `Install-AkariAppInstaller` automatically when winget doesn't work.
2. Make sure the Microsoft Store is registered for your account and you're online; **Downloads** tries the Store for `msstore` packages and `wsreset -i` as a last resort.
3. Some installers need a restart before the app works; the result says so.
4. Portable packages (CPU-Z, OCCT, O&O ShutUp10++) are installed for all users automatically when run elevated. If an app still can't be found, install it normally from its website.
5. Read `akari.log` for winget's exact error.

### A removed Store app won't come back

Go to **Downloads > Windows apps** (or **Restore removed apps** in Downloads), find the app marked **Removed**, and click **Install**. It needs the Microsoft Store and internet. Some apps are no longer on the Store or are installed by Windows on demand; **Optimize > Advanced > Features** or Windows' own Store handles those.

### A feature (Windows feature / optional feature) can't be removed or added

DISM may need a reboot (dism returns 3010) or the feature may be in use by another feature. **Optimize > Advanced > Features** handles the ones AkariOS supports turning on (.NET 3.5, Hyper-V, Windows Sandbox, WSL, Legacy Media, NFS, OpenSSH Server) and pulls missing payloads from the Windows ISO's `sources\sxs` if a drive with it is connected. Otherwise use Windows' **Turn Windows features on or off**.

## ISO Builder and Install USB

### ISO Builder refuses an ISO or folder

- Only Windows 11 images (build 22000 and newer) are accepted.
- The output folder must be on an **NTFS** drive with about **25 GB free**. Desktop and Documents may be blocked by Controlled Folder Access; use `C:\AkariISO`.
- A mounted image left by a crashed build is discarded automatically on the next app launch.

### The ISO build fails

Open **Open log** and the `<name>.report.json` next to the output folder: it lists the failed stage, operation, error and timings. Common causes: no disk space, no internet for ADK or UUP Dump, an image with pending updates (Minimal refuses to prune it), or a feature/package DISM refused (removal groups skip items an image doesn't have, but an error stops the build). Close other DISM/Windows Setup tools and retry. Test the finished ISO in a VM first, especially Minimal.

### UUP Dump or Massgrave download problems

- UUP Dump asks its API for the newest build; rate limits or outages show a message and can be retried later.
- Massgrave opens its page in your browser (its download hosts block scripts). Download the ISO in the browser; AkariOS watches your Downloads folder for it and picks it up by name.
- Microsoft's page: the browser downloads the ISO (pick the language there); AkariOS watches Downloads for a new `Win11*.iso`, checks its SHA-256 against Microsoft's table and uses it when it matches. If the table can't be read, the ISO is still used, with a note that it wasn't checked.

### The Install USB file doesn't work

- Make sure `autounattend.xml` is at the **root** of the Windows install USB, next to the `sources` folder.
- Check the form's checks under the drive bar (one administrator, valid key, diskpart letters W: and S:, valid XML).
- A generated Windows PE stage that partitions wipes the selected disk; make sure the target disk conditions/script pick the right disk.
- The file is ASCII XML with the choices in a comment; don't edit the XML by hand if you want to reopen it in AkariOS (passwords are deliberately not in the comment).

## Graphics drivers (DDU)

One-click can remove your graphics and audio drivers in Safe Mode with Display Driver Uninstaller. After the run, Windows uses a basic display driver until you install a fresh graphics driver. Download or note where to get the driver **before** running One-click. On a laptop, leave **Keep my drivers** selected unless you know how to reinstall the vendor's drivers.

## Native app specifics

- **No Legacy page:** the old frozen AkariOS-Ultimate scripts are only in the PowerShell app.
- **Graphics cards page shows no live numbers or tuning:** NVIDIA's library (NVML) is needed for live numbers on NVIDIA cards; other makers show facts and profiles where supported. The app still works without it.
- **A console opens in the middle of One-click:** this is expected in Safe Mode, in both apps; the install screen comes back with normal Windows. Collect `akari.log` if it fails.
- **No Guided, Import / Export or Check my setup:** they are only in the PowerShell app since 2.5.0.
- **Competitive Mode didn't put things back:** if the app closed or crashed during a session, the next launch offers to put the changed settings back and lists any notes in `akari.log`.

## Where to get help

- [GitHub Issues](https://github.com/isleap9/AkariOS/issues): attach the support file and say what you did.
- [Discord](https://discord.gg/px2W4VyQK4): ask for help.
- [Releases](https://github.com/isleap9/AkariOS/releases): changelog, older versions and checksums.
