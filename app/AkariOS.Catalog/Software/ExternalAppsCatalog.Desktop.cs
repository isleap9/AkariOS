using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

internal static partial class ExternalAppsCatalog
{
    private const string DesktopCategory = "Desktop Tweaks";
    private const string CompressionCategory = "Archivers";
    private const string FilesCategory = "Files, Disks & Drives";
    private const string RemoteCategory = "Remote Desktop & Access";
    private const string DiscCategory = "Disc Tools";

    private static IReadOnlyList<SoftwareItem> GetDesktopTweaks() =>
    [
        SW.X("nilesoft-shell", "Nilesoft Shell", "A lightweight context-menu customizer for Windows 11 that lets you hide, rename and regroup shell entries.", DesktopCategory,
            winget: "Nilesoft.Shell", choco: "nilesoft-shell", website: "https://nilesoft.org/"),

        SW.X("startallback", "StartAllBack", "Restores a classic-style Start menu, taskbar and File Explorer look on Windows 11; it is a paid product with a trial.", DesktopCategory,
            winget: "StartIsBack.StartAllBack", choco: "startallback", store: "XPFMHKP3QHRQRH", website: "https://www.startallback.com/",
            registryDisplayName: "StartAllBack"),

        SW.X("startisback", "StartIsBack++", "The Windows 10 edition of StartIsBack, bringing back a traditional Start menu and taskbar behaviour.", DesktopCategory,
            winget: "StartIsBack.StartIsBack", website: "https://www.startisback.com/",
            registrySubKey: "StartIsBack", registryDisplayName: "StartIsBack++"),

        SW.X("open-shell", "Open-Shell", "An open-source Start menu replacement that brings back the classic Windows 7 style Start menu and Explorer tweaks.", DesktopCategory,
            winget: "Open-Shell.Open-Shell-Menu", choco: "open-shell", website: "https://github.com/Open-Shell/Open-Shell-Menu"),

        SW.X("windhawk", "Windhawk", "A modding platform for Windows that applies small community-made tweaks to the taskbar, Start menu and more without patching system files.", DesktopCategory,
            winget: "RamenSoftware.Windhawk", choco: "windhawk", website: "https://windhawk.net/"),

        SW.X("lively-wallpaper", "Lively Wallpaper", "Turns your desktop into an animated wallpaper engine with support for video, GIF and interactive web wallpapers.", DesktopCategory,
            winget: "rocksdanister.LivelyWallpaper", choco: "lively", store: "9NTM2QC6QWS7", website: "https://github.com/rocksdanister/lively",
            registryDisplayName: "Lively Wallpaper version {version}"),

        SW.X("sucrose-wallpaper", "Sucrose Wallpaper Engine", "A wallpaper engine with animated and interactive backgrounds, multi-monitor support and a low background footprint.", DesktopCategory,
            winget: "Taiizor.SucroseWallpaperEngine", choco: "sucrose", store: "XP8JGPBHTJGLCQ", website: "https://github.com/Taiizor/Sucrose"),

        SW.X("rainmeter", "Rainmeter", "A desktop customization tool that shows customizable skins for system stats, clocks, launchers and feeds on your wallpaper.", DesktopCategory,
            winget: "Rainmeter.Rainmeter", choco: "rainmeter", website: "https://www.rainmeter.net/"),

        SW.X("explorerpatcher", "ExplorerPatcher", "Restores the Windows 10 taskbar and File Explorer layout on Windows 11 with fine-grained switching between old and new parts.", DesktopCategory,
            winget: "valinet.ExplorerPatcher", website: "https://github.com/valinet/ExplorerPatcher"),

        SW.X("johns-background-switcher", "John's Background Switcher", "Automatically rotates your desktop wallpaper from local folders or online albums such as Flickr and Unsplash on a schedule.", DesktopCategory,
            winget: "johnsadventures.JohnsBackgroundSwitcher", choco: "jbs", store: "9MWKCB9MH93K", appx: ["32808ManuelKurtz.BackgroundSwitcher"],
            website: "https://johnsadventures.com/software/backgroundswitcher/", registryDisplayName: "John's Background Switcher {version}"),

        SW.X("powertoys", "Microsoft PowerToys", "Microsoft's power-user toolkit with FancyZones, PowerToys Run, Text Extractor, advanced paste and many more small utilities.", DesktopCategory,
            winget: "Microsoft.PowerToys", choco: "powertoys", store: "XP89DCGQ3K6VLD", website: "https://github.com/microsoft/PowerToys",
            registryDisplayName: "PowerToys (Preview) {arch}"),

        SW.X("nexus-dock", "Nexus Dock", "A skinnable application dock for the desktop with animated icons, widgets and multiple dock zones.", DesktopCategory,
            winget: "WinStep.Nexus", website: "https://www.winstep.net/nexus.asp"),

        SW.X("autohotkey-v2", "AutoHotkey v2", "A scripting language for automating keystrokes, mouse clicks, window actions and small desktop macros on Windows.", DesktopCategory,
            winget: "AutoHotkey.AutoHotkey", choco: "autohotkey", store: "9PLQFDG8HH9D", website: "https://www.autohotkey.com/",
            registryDisplayName: "AutoHotkey"),
    ];

    private static IReadOnlyList<SoftwareItem> GetCompression() =>
    [
        SW.X("7zip", "7-Zip", "The classic open-source archive manager with strong 7z compression and support for almost every archive format.", CompressionCategory,
            winget: "7zip.7zip", choco: "7zip", website: "https://www.7-zip.org/"),

        SW.X("winrar", "WinRAR", "A veteran archive tool best known for its RAR format support and recovery records; it is shareware with a trial period.", CompressionCategory,
            winget: "RARLab.WinRAR", choco: "winrar", website: "https://www.win-rar.com/"),

        SW.X("peazip", "PeaZip", "A free archiving utility that handles over 200 formats and adds encryption, split archives and secure deletion tools.", CompressionCategory,
            winget: "Giorgiotani.Peazip", choco: "peazip", website: "https://peazip.github.io/", registryDisplayName: "PeaZip {version} ({arch})"),

        SW.X("nanazip", "NanaZip", "A modern 7-Zip derivative with a native Windows 11 context menu, dark mode and extra archive formats.", CompressionCategory,
            winget: "M2Team.NanaZip", choco: "nanazip", store: "9N8G7TSCL18R", appx: ["40174MouriNaruto.NanaZip"], website: "https://github.com/M2Team/NanaZip"),
    ];

    private static IReadOnlyList<SoftwareItem> GetFilesAndDisks() =>
    [
        SW.X("windirstat", "WinDirStat", "A disk usage analyzer that shows where your storage went with a colour-coded treemap of folders and files.", FilesCategory,
            winget: "WinDirStat.WinDirStat", choco: "windirstat", website: "https://windirstat.net/"),

        SW.X("wiztree", "WizTree", "A very fast disk space analyzer that reads the NTFS master file table directly and shows folder sizes visually.", FilesCategory,
            winget: "AntibodySoftware.WizTree", choco: "wiztree", website: "https://diskanalyzer.com/", registryDisplayName: "WizTree {version}"),

        SW.X("treesize-free", "TreeSize Free", "Shows which folders use the most space with a folder tree, charts and fast scanning of local drives.", FilesCategory,
            winget: "JAMSoftware.TreeSize.Free", choco: "treesizefree", store: "XPDDXV3SD1SB5K", website: "https://www.jam-software.com/treesize_free",
            registryDisplayName: "TreeSize Free {version}"),

        SW.X("everything", "Everything", "An instant file and folder search tool that indexes NTFS volumes and finds files as you type.", FilesCategory,
            winget: "voidtools.Everything", choco: "everything", website: "https://www.voidtools.com/",
            registryDisplayName: "Everything {version} ({arch})"),

        SW.X("teracopy", "TeraCopy", "Replaces the Windows file copy dialog with faster transfers, verification, pause/resume and detailed progress.", FilesCategory,
            winget: "CodeSector.TeraCopy", choco: "teracopy", store: "XPDCCPPSK2XPQW", website: "https://www.codesector.com/teracopy"),

        SW.X("file-converter", "File Converter", "Adds a right-click Convert menu to turn images, documents, audio and video files into other formats with batch support.", FilesCategory,
            winget: "AdrienAllard.FileConverter", choco: "file-converter", website: "https://file-converter.github.io/"),

        SW.X("crystal-disk-info", "CrystalDiskInfo", "Shows S.M.A.R.T. health, temperature and usage of internal and external drives to warn about failing disks.", FilesCategory,
            winget: "CrystalDewWorld.CrystalDiskInfo", choco: "crystaldiskinfo", store: "XP8K4RGX25G3GM", website: "https://crystalmark.info/en/software/crystaldiskinfo/"),

        SW.X("bulk-rename-utility", "Bulk Rename Utility", "Renames many files and folders at once using rules for numbering, dates, case, extensions and regular expressions.", FilesCategory,
            winget: "TGRMNSoftware.BulkRenameUtility", choco: "bulkrenameutility", website: "https://www.bulkrenameutility.co.uk/",
            registryDisplayName: "Bulk Rename Utility {version} ({arch})"),

        SW.X("iobit-unlocker", "IObit Unlocker", "A small utility that unlocks files and folders held by other processes so they can be renamed, moved or deleted.", FilesCategory,
            winget: "IObit.IObitUnlocker", choco: "iobit-unlocker", website: "https://www.iobit.com/en/iobit-unlocker.php"),

        SW.X("sandisk-dashboard", "SanDisk Dashboard", "SanDisk's drive toolkit for checking health, firmware updates and secure erase on SanDisk SSDs and flash drives.", FilesCategory,
            winget: "SanDisk.Dashboard", choco: "sandisk-dashboard", website: "https://www.sandisk.com/support", registrySubKey: "SanDisk Dashboard"),

        SW.X("samsung-magician", "Samsung Magician", "Samsung's SSD management app for firmware updates, health checks, benchmark tests and over-provisioning.", FilesCategory,
            choco: "samsung-magician", store: "XPDDT99J9GKB5C", website: "https://semiconductor.samsung.com/consumer-storage/magician/"),

        SW.X("rufus", "Rufus", "Creates bootable USB drives for Windows and Linux installers, BIOS or UEFI, with flexible partition options.", FilesCategory,
            winget: "Rufus.Rufus", choco: "rufus", store: "9PC3H3V7Q9CH", website: "https://rufus.ie/", registryDisplayName: "Rufus"),

        SW.X("advanced-renamer", "Advanced Renamer", "A batch renaming tool with many methods, filters, previews and support for files, folders and metadata.", FilesCategory,
            winget: "HulubuluSoftware.AdvancedRenamer", choco: "advanced-renamer", store: "XP9MD3S1KFCPH1", website: "https://www.advancedrenamer.com/",
            registryDisplayName: "Advanced Renamer"),

        SW.X("ventoy", "Ventoy", "Installs a bootloader onto a USB drive so you can boot several ISO files copied to it without reformatting. Best on a spare USB drive.", FilesCategory,
            winget: "Ventoy.Ventoy", choco: "ventoy", website: "https://www.ventoy.net/"),
    ];

    private static IReadOnlyList<SoftwareItem> GetRemoteAccess() =>
    [
        SW.X("rustdesk", "RustDesk", "An open-source remote desktop app that works through public relay servers or your own self-hosted server.", RemoteCategory,
            choco: "rustdesk", website: "https://rustdesk.com/"),

        SW.X("anydesk", "AnyDesk", "A fast remote desktop app for remote support, file transfer and unattended access with a simple address code.", RemoteCategory,
            winget: "AnyDesk.AnyDesk", choco: "anydesk", website: "https://anydesk.com/"),

        SW.X("teamviewer", "TeamViewer", "A mature remote support and remote access tool with session recording, file transfer and unattended host mode. Free for personal use.", RemoteCategory,
            winget: "TeamViewer.TeamViewer", choco: "teamviewer", store: "XPDM17HK323C4X", website: "https://www.teamviewer.com/"),

        SW.X("ultraviewer", "UltraViewer", "A simple, lightweight remote support tool aimed at people helping friends or customers over the internet.", RemoteCategory,
            winget: "DucFabulous.UltraViewer", choco: "ultraviewer", website: "https://www.ultraviewer.net/",
            registryDisplayName: "UltraViewer version {version}"),

        SW.X("vnc-server", "RealVNC Server", "RealVNC Server shares this PC's desktop so you can connect to it remotely from a VNC viewer.", RemoteCategory,
            winget: "RealVNC.VNCServer", choco: "vnc-connect", store: "XP98VL6ML4GPS9", website: "https://www.realvnc.com/",
            registryDisplayName: "RealVNC Server {version}"),

        SW.X("vnc-viewer", "RealVNC Viewer", "RealVNC Viewer connects to remote desktops running VNC Server on any platform.", RemoteCategory,
            winget: "RealVNC.VNCViewer", choco: "vnc-viewer", store: "XP99DVCPGKTXNJ", website: "https://www.realvnc.com/",
            registryDisplayName: "RealVNC Viewer {version}"),

        SW.X("chrome-remote-desktop", "Chrome Remote Desktop", "Lets you access this computer's desktop from another device through a web browser signed in to your Google account.", RemoteCategory,
            winget: "Google.ChromeRemoteDesktopHost", choco: "chrome-remote-desktop-host", website: "https://remotedesktop.google.com/",
            registryDisplayName: "Chrome Remote Desktop Host"),

        SW.X("parsec", "Parsec", "A low-latency remote desktop built for gaming and creative work, streaming your PC to another device.", RemoteCategory,
            winget: "Parsec.Parsec", choco: "parsec", website: "https://parsec.app/"),

        SW.X("parsec-display", "Parsec Virtual Display Driver", "The virtual display driver that lets Parsec create extra monitors for headless or remote streaming sessions.", RemoteCategory,
            winget: "Parsec.ParsecVDD", website: "https://parsec.app/", registrySubKey: "ParsecVDD", registryDisplayName: "Parsec Virtual Display Driver"),

        SW.X("parsec-usb", "Parsec Virtual USB Driver", "The virtual USB driver that lets Parsec forward supported USB devices to a remote session.", RemoteCategory,
            winget: "Parsec.ParsecVUD", website: "https://parsec.app/", registrySubKey: "ParsecVUD", registryDisplayName: "Parsec Virtual USB Adapter Driver"),

        SW.X("input-leap", "InputLeap", "An open-source KVM software tool that lets one keyboard and mouse control several computers over the network.", RemoteCategory,
            winget: "input-leap.input-leap", choco: "input-leap", website: "https://github.com/input-leap/input-leap",
            registryDisplayName: "InputLeap {version}-release"),

        SW.X("deskflow", "Deskflow", "The continuation of the Synergy codebase for sharing one keyboard, mouse and clipboard across multiple computers.", RemoteCategory,
            winget: "Deskflow.Deskflow", choco: "deskflow", website: "https://github.com/deskflow/deskflow"),
    ];

    private static IReadOnlyList<SoftwareItem> GetDiscTools() =>
    [
        SW.X("imgburn", "ImgBurn", "A small, precise disc image tool for creating ISO files, burning images and building audio or data discs.", DiscCategory,
            winget: "LIGHTNINGUK.ImgBurn", choco: "imgburn", website: "https://www.imgburn.com/"),

        SW.X("anyburn", "AnyBurn", "A lightweight disc burning tool for ISO files, audio CDs, bootable USBs and disc image conversion.", DiscCategory,
            winget: "PowerSoftware.AnyBurn", website: "https://www.anyburn.com/"),

        SW.X("cdburnerxp", "CDBurnerXP", "A free disc burning utility for CDs, DVDs and Blu-ray discs, including ISO creation and audio CD ripping.", DiscCategory,
            choco: "cdburnerxp", website: "https://cdburnerxp.se/", registryDisplayName: "CDBurnerXP"),

        SW.X("makemkv", "MakeMKV", "Rips and converts video from DVDs and Blu-ray discs into MKV files; the Blu-ray ripping feature needs a purchased key or beta key.", DiscCategory,
            winget: "GuinpinSoft.MakeMKV", choco: "makemkv", website: "https://www.makemkv.com/", registryDisplayName: "MakeMKV {version}"),
    ];
}
