# Install USB

**Install USB** generates an `autounattend.xml` answer file for a Windows install USB. It is a full port of [Christoph Schneegans' unattend generator](https://schneegans.de/windows/unattend-generator/) (MIT): the same sections, field names and values, so a file made on his site opens here and a file made here opens there. The form is AkariOS's own tool, not one of AkariOS's Tweaks.

## Saving the file

At the top of the page is the drive bar:

- **Drive:** removable drives and others that have `sources\install.wim` or `.esd` on them are found first; drives without Windows setup are listed too. The system drive is never listed. Use **Refresh** after plugging in a USB.
- **Save to USB** writes `autounattend.xml` to the root of the picked drive.
- **Save to a folder...** writes it anywhere, for example to add it to a USB you make later with Rufus or Ventoy.

You are asked first when:

- the file wipes a disk by itself (a generated Windows PE stage that partitions or wipes a disk),
- the picked drive has no Windows setup on it,
- the folder or drive already has an `autounattend.xml`.

The generator's own checks (names, keys, one administrator, diskpart letters and so on) show under the drive bar; the file is only written when they pass. After saving, the folder opens in Explorer.

**Open file...** loads an `autounattend.xml` made by Akari or by Schneegans' generator. The choices are stored in the file's first comment as his bookmark URL (without passwords), so they can be read back. **Reset to defaults** puts every section back to the defaults and this PC's language, keyboard, region and time zone.

## The form

The form has the generator's sections as expanders. The first one is open at start; each header says **Default** or **Changed from the default**. A branch's fields only apply while the branch is picked.

| Section | What it controls |
|---|---|
| **Region and language** | Install language, display language, locale, keyboard layouts (up to three), home location; or pick them interactively in Setup. |
| **Processor architectures** | x86, amd64 and/or arm64, to make one file fit several PCs. |
| **Setup settings** | Bypass Windows 11 requirements check, allow install without internet, hide PowerShell windows, keep sensitive files, start Narrator. |
| **Windows PE stage** | Interactive (you pick the disk) or a generated `.cmd` script: partition layout (GPT/MBR/automatic), system and recovery partitions, Windows RE removed or kept, which image to install, paging file, Defender, 8.3 names, Compact OS, integrity check, pauses; or your own `.cmd`. |
| **Activation** | Generic key by edition, your own product key, or the firmware's key. |
| **Computer name** | A name, a pattern, or a script. |
| **Time zone** | The Windows time zone. |
| **User accounts** | Local administrator accounts, autologon, skip OOBE, an interactive local account or no accounts. |
| **Password expiration** | Password expires or never. |
| **Account lockout policy** | Lockout threshold and duration. |
| **File Explorer tweaks** | File extensions, hidden files, This PC on open, compact view and more. |
| **Start menu and taskbar** | Taskbar layout, Start pins, search box, taskbar buttons and tray. |
| **Start tiles (Windows 10)** | A Start layout XML, only for a Windows 10 USB. |
| **Start pins (Windows 11)** | Start pins JSON for Windows 11. |
| **System tweaks** | UAC, Game DVR, hibernation, power options and other system settings. |
| **Visual effects** | Animations, transparency and visual effects. |
| **Desktop icons** | Show or hide This PC, Network, Recycle Bin and other desktop icons. |
| **Folders on Start** | Which folders appear on Start. |
| **Virtual machine host: core isolation** | Memory integrity settings for VMs. |
| **Virtual machine guest tools** | Install VMware, VirtualBox, Parallels or VirtIO guest tools. |
| **Wi-Fi setup** | Wi-Fi profile XML and password, so Setup connects by itself. |
| **Express settings** | Windows' privacy and express settings. |
| **Lock key settings** | Caps Lock, Num Lock and Scroll Lock at sign-in. |
| **Sticky keys** | Sticky Keys and its shortcut. |
| **Personalization** | Colors, theme, wallpaper, lock screen and background. |
| **Remove bloatware** | Windows' preinstalled Store apps to remove during setup. |
| **Run custom scripts** | Scripts for the System, default user, first sign-in and every new user. |
| **AppLocker** | AppLocker rules (validated against the AppLocker schema). |
| **XML markup for more components** | Extra components and their XML. |

The file is written as ASCII XML the way Windows Setup expects. Passwords are never put into the bookmark comment; they stay in the XML.

## Using the file

Copy `autounattend.xml` to the root of a Windows install USB (next to the `sources` folder from the Windows ISO). Windows Setup reads it at startup and applies your choices. The file only affects setup of that Windows install; it does not change this PC. See [ISO Builder](ISO-Builder) if you want an ISO with the answer file, apps and AkariOS already inside.

> [!WARNING]
> A generated Windows PE stage can wipe and partition a disk without asking. Use that option only on a PC whose disk you mean to erase, and check the target disk selection carefully.

## Related pages

- [ISO Builder](ISO-Builder)
- [Basics](Basics)
- [One-click](One-click)
