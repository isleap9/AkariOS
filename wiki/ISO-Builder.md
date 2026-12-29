# ISO Builder

**ISO Builder** makes a custom Windows 11 ISO: it removes the Store apps, features and Windows AI you don't want, can add this PC's drivers, adds an answer file, and can bake AkariOS into the image so the new Windows starts with it. Your own Windows and your source ISO are never changed; the ISO is copied into a work folder and the new ISO is written next to it.

The wizard follows Tiny11 Builder's layout: six steps, Back and Next at the bottom, and a summary of the picked image beside them. It takes roughly 20 to 40 minutes depending on compression and the PC.

## Before you start

- **Windows 11 only.** An ISO whose edition is older than build 22000 is refused.
- **A work folder on an NTFS drive with at least 25 GB free.** The default is `C:\AkariISO`; Desktop, Documents and other user folders can be refused by Windows Security's Controlled Folder Access.
- **Internet** for UUP Dump downloads, ADK deployment tools and the AkariOS copy.
- **Microsoft's Windows ADK Deployment Tools (oscdimg).** AkariOS installs them if they are missing when a build reaches the ISO step.
- **Disk image tools** (DISM and PowerShell) come with Windows.
- **Leave the PC on while it builds.** A build runs in the background job; close the window and it asks first. A second build or another job is refused while one runs. If the app closes or the PC loses power mid-build, the leftover mounted image and work folder are discarded on the next launch.
- **Test the ISO on a VM** before installing it on a real PC, especially Minimal.

## The six steps

### 1 - Start

Pick a mode:

| Mode | What it does | Keeps |
|---|---|---|
| **AkariOS** (recommended) | The AkariOS setup out of the box: One-click's app removals done in the image, its registry-only Tweaks written into the image's hives, AkariOS-Native.exe copied to `C:\AkariOS` with shortcuts, and the rest of the preset run at each new account's first sign-in. | Windows Update, Defender settings as the preset sets them, WinRE, the Store. |
| **Lite** | A smaller, update-safe image: bundled Store apps, Windows AI, Edge/WebView2, OneDrive, ads and Copilot removed; hardware checks skipped; reserved storage and automatic BitLocker encryption off. | Windows Update, Defender, WinRE, the Store, shared runtimes. |
| **Minimal** | Tiny11 Core: Lite, then Windows Update and Defender off, recovery and component store pruned. **For test virtual machines only.** It can never be updated, repaired or have features or languages added; it asks for agreement before it is picked. | Only what boots and runs. |
| **Custom** | Nothing picked for you: choose the removal groups and the image's own apps and features yourself. Starts with the hardware-check skip ticked. | What you leave. |

Picking a mode opens the next step. You can switch modes on the Components step.

### 2 - Windows image

Pick the source:

- **A file** — an ISO you already have: **Open ISO...**
- **Microsoft** — opens Microsoft's Windows 11 download page in your browser (pick the language there). AkariOS reads the SHA-256 table Microsoft publishes on that page, watches `Downloads` for a new `Win11*.iso` and uses it only when its SHA-256 matches a row. It never calls Microsoft's download service.
- **UUP Dump** — pick a version: **26H2** (build 26300), **25H2** (26200), **24H2** (26100) or **23H2** (22631); pick a language and an edition (Home, Home N, Pro, Pro N, or a virtual edition built from Pro: Enterprise, Education, IoT Enterprise, Pro Education, Pro for Workstations). **Download** runs UUP Dump's converter to make the ISO.
- **Massgrave** — choose a product and language, open the download page in your browser, and AkariOS finds the downloaded ISO in `Downloads` by its name. Use this for LTSC, IoT LTSC and media UUP Dump doesn't make.

Then:

- **Output folder** — default `C:\AkariISO`. It needs NTFS and about 25 GB free.
- **Edition** — the Windows 11 editions in the ISO; the first Pro is picked when there is one. Only build 22000 and newer are listed.

### 3 - Components

- The mode's removal plan is shown as checkboxes / a summary. In **Custom** you can tick any removal group.
- In **Custom** the wizard also reads the image's own four lists: **Store apps**, **Optional features**, **Windows features** and **OS packages** (advanced). Use **Select recommended** (Win11Debloat's Safe pick), **Clear**, the filter, and tick what to remove. The other modes pick their own groups.
- Removal groups include: skip Windows 11 hardware checks; no sponsored apps; Store apps AkariOS removes; Store apps safe to remove; Edge (WebView2 kept); Edge and WebView2; OneDrive; Windows AI; reserved storage; automatic BitLocker off; bundled apps (Tiny11); Paint/Camera/Terminal/OEM apps; optional Windows features; ads/privacy/Copilot/Widgets; and Core (no updates, Defender or recovery; Minimal only).

### 4 - Build settings

- **Answer file:** **None**, **A local account** (user name, password, skip OOBE; Windows PE still asks for the disk), or **The Unattend Generator's choices** (opens the Install USB generator to change them).
- **AkariOS:** **Put AkariOS on the new Windows** (copies `C:\AkariOS`, Start menu and desktop shortcuts; nothing runs by itself). In the AkariOS mode there is also **Finish AkariOS at the first sign-in**: the rest of the preset (script blocks, drivers, security, installs) runs at each new account's first sign-in after one UAC prompt, like One-click. The registry-only settings are already written into the image.
- **Final compression:** **Recovery ESD** (smallest, slowest; default), **Maximum WIM** or **Fast WIM**.
- **Turbo feature removal:** disables the picked features in one DISM call instead of one each, then checks each.
- **Remove leftover image data:** removes downloaded updates, temp files, archived logs, error reports and crash dumps inside the image. Kept when the image has updates waiting to finish.
- **Add this PC's drivers:** exports this PC's third-party drivers (graphics, network, storage, audio) and adds them to the image. Meant for this PC or one built like it.
- **Leave .NET 3.5's setup files off the ISO:** removes `sources\sxs` after .NET 3.5 is added to the image.

### 5 - Review

Cards show the image, the mode and removal counts, the output folder, installation options and build settings. **Build ISO** asks once and starts the build.

### 6 - Create ISO

Each stage shows its state (Waiting, Running, Done, Skipped, Failed) and its time; click a stage to see its operations and notes. The current operation is shown above the stages. At the end:

- **Your ISO is ready**: its path, size, SHA-256, the report's path, and **Open folder**.
- **Not built**: the failed stage and operation, the error, and **Open log**.
- A `<name>.report.json` sits next to the ISO in either case, with the stages, operations, timings, settings and hash.
- **Build another** resets the wizard.

## What a mode's build does

The steps run in order: mount the ISO and export the edition to `install.wim`; add this PC's drivers (if picked); remove the picked Store apps, features, capabilities and packages; write the settings and removal groups into the offline hives; add .NET Framework 3.5; apply the answer file; copy AkariOS in; clean up and prune (if picked); save with the chosen compression; remove leftover image data; leave out `sources\sxs` (if picked); write `boot.wim` settings; make the ISO with `oscdimg`; hash it and write the report.

## Related pages

- [Install USB](Install-USB)
- [One-click](One-click)
- [Troubleshooting](Troubleshooting)
- [Command line & presets](Command-line)
