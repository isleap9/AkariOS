using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

internal static partial class ExternalAppsCatalog
{
    private const string UtilitiesCategory = "Everyday Utilities";
    private const string SecurityCategory = "Security & Privacy";
    private const string DeveloperCategory = "Developer Tools";
    private const string RuntimesCategory = "Runtimes & Redistributables";

    private static IReadOnlyList<SoftwareItem> GetEverydayUtilities() =>
    [
        SW.X("ccleaner", "CCleaner", "A PC cleanup and optimization tool that removes temporary files, cleans browser traces and manages startup items.", UtilitiesCategory,
            winget: "Piriform.CCleaner", choco: "ccleaner", store: "XPFCWP0SQWXM3V", website: "https://www.ccleaner.com/",
            registrySubKey: "CCleaner {version}", registryDisplayName: "CCleaner {version}"),

        SW.X("snappy-driver-installer", "Snappy Driver Installer Origin", "A free driver installer and updater that works offline with indexed driver packs and handles missing device drivers.", UtilitiesCategory,
            winget: "GlennDelahoy.SnappyDriverInstallerOrigin", choco: "sdio", website: "https://www.sdi-tool.org/"),

        SW.X("nvidia-control-panel", "NVIDIA Control Panel", "NVIDIA's control panel for display settings, 3D quality options and driver configuration on NVIDIA graphics cards.", UtilitiesCategory,
            store: "9NF8H0H7WMLT", appx: ["NVIDIACorp.NVIDIAControlPanel"], website: "https://www.nvidia.com/"),

        SW.X("wise-disk-cleaner", "Wise Disk Cleaner", "A small disk cleanup tool that removes junk files, browser leftovers and traces to free up space.", UtilitiesCategory,
            winget: "WiseCleaner.WiseDiskCleaner", store: "XP9CW3GPQQS852", website: "https://www.wisecleaner.com/", registryDisplayName: "Wise Disk Cleaner"),

        SW.X("wise-registry-cleaner", "Wise Registry Cleaner", "Scans the registry for invalid entries and optionally compacts it; use with care and back up first.", UtilitiesCategory,
            winget: "WiseCleaner.WiseRegistryCleaner", store: "XPDLS1XBTXVPP4", website: "https://www.wisecleaner.com/"),

        SW.X("unigetui", "UniGetUI", "A graphical front-end that manages WinGet, Chocolatey, Scoop, pip and other package managers from one window.", UtilitiesCategory,
            wingetIds: ["Devolutions.UniGetUI", "MartiCliment.UniGetUI"], choco: "unigetui", store: "XPFFTQ032PTPHF", website: "https://github.com/marticliment/UniGetUI"),

        SW.X("qbittorrent", "qBittorrent", "A clean, open-source BitTorrent client with a built-in search engine, RSS support and no ads.", UtilitiesCategory,
            winget: "qBittorrent.qBittorrent", choco: "qbittorrent", website: "https://www.qbittorrent.org/"),

        SW.X("internet-download-manager", "Internet Download Manager", "A download manager that accelerates transfers with segmented downloading, resumes broken downloads and captures browser links. Paid software with a trial.", UtilitiesCategory,
            winget: "Tonec.InternetDownloadManager", choco: "internet-download-manager", website: "https://www.internetdownloadmanager.com/"),

        SW.X("openrgb", "OpenRGB", "Controls RGB lighting across many keyboards, mice, fans and motherboards from one app without vendor software.", UtilitiesCategory,
            winget: "OpenRGB.OpenRGB", choco: "openrgb", website: "https://openrgb.org/"),

        SW.X("fancontrol", "FanControl", "A highly configurable fan speed controller that reacts to temperature sensors and lets you set custom curves.", UtilitiesCategory,
            winget: "Rem0o.FanControl", choco: "fancontrol", website: "https://github.com/Rem0o/FanControl.Releases"),

        SW.X("openaudible", "OpenAudible", "Downloads and manages your Audible audiobook library as MP3 or M4B files with a simple desktop interface.", UtilitiesCategory,
            winget: "OpenAudible.OpenAudible", choco: "openaudible", website: "https://openaudible.org/", registryDisplayName: "OpenAudible {version}"),

        SW.X("naps2", "NAPS2", "A document scanner app that scans from flatbeds and document feeders, applies OCR and saves searchable PDFs.", UtilitiesCategory,
            winget: "Cyanfish.NAPS2", choco: "naps2", store: "9N3QQ9W0B23Q", appx: ["NAPS2Software.NAPS2-NotAnotherPDFScanner"], website: "https://www.naps2.com/"),

        SW.X("iobit-uninstaller", "IObit Uninstaller", "Removes programs and scans for leftover files, folders and registry entries afterwards.", UtilitiesCategory,
            winget: "IObit.Uninstaller", choco: "iobit-uninstaller", store: "XP8K2SCQWD27VT", website: "https://www.iobit.com/en/advanceduninstaller.php",
            registrySubKey: "IObitUninstall", registryDisplayName: "IObit Uninstaller {version}"),

        SW.X("revo-uninstaller", "Revo Uninstaller", "A thorough uninstaller that runs a program's own uninstaller and then scans for and removes leftover traces.", UtilitiesCategory,
            winget: "RevoUninstaller.RevoUninstaller", choco: "revo-uninstaller", store: "XPFFVD4CMXN8VN", website: "https://www.revouninstaller.com/",
            registrySubKey: "{A28DBDA2-3CC7-4ADC-8BFE-66D7743C6C97}_is1", registryDisplayName: "Revo Uninstaller {version}"),

        SW.X("virtualbox", "Oracle VirtualBox", "Oracle's free desktop virtualization app for running other operating systems in virtual machines on Windows.", UtilitiesCategory,
            winget: "Oracle.VirtualBox", choco: "virtualbox", website: "https://www.virtualbox.org/",
            registryDisplayName: "Oracle VirtualBox {version}|Oracle VM VirtualBox {version}"),
    ];

    private static IReadOnlyList<SoftwareItem> GetSecurityPrivacy() =>
    [
        SW.X("malwarebytes", "Malwarebytes", "Anti-malware scanning and real-time protection from Malwarebytes that can run alongside another antivirus.", SecurityCategory,
            winget: "Malwarebytes.Malwarebytes", choco: "malwarebytes", website: "https://www.malwarebytes.com/",
            registryDisplayName: "Malwarebytes version {version}"),

        SW.X("malwarebytes-adwcleaner", "Malwarebytes AdwCleaner", "A portable, on-demand cleaner for adware, toolbars and unwanted programs, ideal for a quick scan of an infected PC.", SecurityCategory,
            winget: "Malwarebytes.AdwCleaner", choco: "adwcleaner", website: "https://www.malwarebytes.com/adwcleaner"),

        SW.X("malwarebytes-firewall-control", "Windows Firewall Control", "Manages Windows Firewall rules and notifications with an easier interface, per-program rules and lock options.", SecurityCategory,
            winget: "BiniSoft.WindowsFirewallControl", choco: "windowsfirewallcontrol", website: "https://www.binisoft.org/wfc"),

        SW.X("onionshare", "OnionShare", "Shares files and hosts temporary websites anonymously through the Tor network from your own computer.", SecurityCategory,
            winget: "OnionShare.OnionShare", choco: "onionshare", website: "https://onionshare.org/"),

        SW.X("protonvpn", "Proton VPN", "Proton's VPN app with WireGuard, a kill switch and a choice of servers in many countries.", SecurityCategory,
            winget: "Proton.ProtonVPN", choco: "protonvpn", website: "https://protonvpn.com/"),

        SW.X("shutup10", "O&O ShutUp10++", "O&O ShutUp10++ tunes Windows 10 and 11 privacy and telemetry settings with recommended presets and explanations.", SecurityCategory,
            winget: "OO-Software.ShutUp10", choco: "shutup10", website: "https://www.oo-software.com/en/shutup10"),
    ];

    private static IReadOnlyList<SoftwareItem> GetDeveloperTools() =>
    [
        SW.X("python313", "Python 3.13", "The Python 3.13 interpreter with the standard library, pip and optional PATH integration for scripting and development.", DeveloperCategory,
            winget: "Python.Python.3.13", choco: "python3", store: "9PNRBTZXMB4Z", appx: ["PythonSoftwareFoundation.Python.3.13"],
            website: "https://www.python.org/", registryDisplayName: "Python {version} ({arch})"),

        SW.X("powershell", "PowerShell", "The modern cross-platform PowerShell 7 shell with faster parsing, better error messages and side-by-side install beside Windows PowerShell.", DeveloperCategory,
            winget: "Microsoft.PowerShell", choco: "powershell-core", store: "9MZ1SNWT0N5D", appx: ["Microsoft.PowerShell"], website: "https://github.com/PowerShell/PowerShell"),

        SW.X("notepadplusplus", "Notepad++", "A fast, lightweight text and source code editor with syntax highlighting, macros and a plugin ecosystem.", DeveloperCategory,
            winget: "Notepad++.Notepad++", choco: "notepadplusplus", website: "https://notepad-plus-plus.org/"),

        SW.X("winscp", "WinSCP", "An SFTP, FTP and SCP client with a two-pane file manager interface for transferring files to servers securely.", DeveloperCategory,
            winget: "WinSCP.WinSCP", choco: "winscp", store: "9P0PQ8B65N8X", appx: ["MartinPikryl.WinSCP"], website: "https://winscp.net/",
            registryDisplayName: "WinSCP {version}"),

        SW.X("putty", "PuTTY", "A small SSH and Telnet client with key generation and file transfer companions for remote command-line access.", DeveloperCategory,
            winget: "PuTTY.PuTTY", choco: "putty", store: "XPFNZKSKLBP7RJ", website: "https://www.putty.org/",
            registryDisplayName: "PuTTY release {version} ({arch})"),

        SW.X("winmerge", "WinMerge", "A visual file and folder comparison and merge tool that highlights differences and helps combine changes.", DeveloperCategory,
            winget: "WinMerge.WinMerge", choco: "winmerge", website: "https://winmerge.org/", registryDisplayName: "WinMerge {version}"),

        SW.X("eclipse", "Eclipse IDE for Java", "A Java integrated development environment with a pluggable workbench for building Java and other language projects.", DeveloperCategory,
            winget: "EclipseFoundation.Eclipse.Java", choco: "eclipse-java-oxygen", website: "https://www.eclipse.org/ide/",
            registryDisplayName: "Eclipse IDE for Java Developers"),

        SW.X("vscode", "Visual Studio Code", "Microsoft's free code editor with IntelliSense, debugging, Git integration and thousands of extensions.", DeveloperCategory,
            winget: "Microsoft.VisualStudioCode", choco: "vscode", store: "XP9KHM4BK9FZ7Q", website: "https://code.visualstudio.com/",
            registryDisplayName: "Microsoft Visual Studio Code|Microsoft Visual Studio Code (User)"),

        SW.X("git", "Git", "The distributed version control system with Git Bash, credential manager and command-line tools for tracking source code.", DeveloperCategory,
            winget: "Git.Git", choco: "git", website: "https://git-scm.com/"),

        SW.X("github-desktop", "GitHub Desktop", "A graphical Git client from GitHub for cloning repositories, committing changes and reviewing branches without the command line.", DeveloperCategory,
            winget: "GitHub.GitHubDesktop", choco: "github-desktop", website: "https://desktop.github.com/"),

        SW.X("meld", "Meld", "A graphical diff and merge tool for comparing files, folders and version-control working copies.", DeveloperCategory,
            winget: "Meld.Meld", choco: "meld", website: "https://meldmerge.org/"),
    ];

    private static IReadOnlyList<SoftwareItem> GetRuntimes() =>
    [
        SW.X("dotnet-runtime-3-1", "Microsoft .NET Runtime 3.1", "The end-of-life .NET Core 3.1 runtime needed only by older apps built for it.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.3_1", choco: "dotnetcore-3.1-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 3.1.{version} ({arch})|Microsoft .NET Core Runtime - 3.1.{version} ({arch})"),

        SW.X("dotnet-runtime-5", "Microsoft .NET Runtime 5.0", "The out-of-support .NET 5 runtime kept only for applications that have not moved to a newer release.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.5", choco: "dotnet-5.0-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 5.0.{version} ({arch})"),

        SW.X("dotnet-runtime-6", "Microsoft .NET Runtime 6.0", "The .NET 6 runtime for apps built for that long-term-support release.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.6", choco: "dotnet-6.0-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 6.0.{version} ({arch})"),

        SW.X("dotnet-runtime-7", "Microsoft .NET Runtime 7.0", "The short-lived .NET 7 runtime required by some older desktop tools.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.7", choco: "dotnet-7.0-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 7.0.{version} ({arch})"),

        SW.X("dotnet-runtime-8", "Microsoft .NET Runtime 8.0", "The .NET 8 runtime that many current Windows apps and games bundle or require.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.8", choco: "dotnet-8.0-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 8.0.{version} ({arch})"),

        SW.X("dotnet-runtime-9", "Microsoft .NET Runtime 9.0", "The .NET 9 runtime for newer apps targeting the standard-term release that followed .NET 8.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.9", choco: "dotnet-9.0-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 9.0.{version} ({arch})"),

        SW.X("dotnet-runtime-10", "Microsoft .NET Runtime 10.0", "The .NET 10 runtime for the latest long-term-support .NET release.", RuntimesCategory,
            winget: "Microsoft.DotNet.Runtime.10", choco: "dotnet-10.0-runtime", website: "https://dotnet.microsoft.com/",
            registryDisplayName: "Microsoft .NET Runtime - 10.0.{version} ({arch})"),

        SW.X("dotnet-framework", ".NET Framework 4.8.1", "The .NET Framework 4.8.1 runtime and developer pack components for older Windows desktop applications.", RuntimesCategory,
            winget: "Microsoft.DotNet.Framework.DeveloperPack_4", choco: "netfx-4.8.1-devpack", website: "https://dotnet.microsoft.com/download/dotnet-framework",
            registryDisplayName: "Microsoft .NET Framework 4.8.1 SDK"),

        SW.X("directx", "DirectX Runtime", "The DirectX runtime libraries that older games and media apps need for rendering and audio.", RuntimesCategory,
            winget: "Microsoft.DirectX", choco: "directx", appx: ["Microsoft.DirectXRuntime"], website: "https://www.microsoft.com/download/details.aspx?FamilyID=2da43d38-db71-4c1b-bc6a-9b6652cd92a3"),

        SW.X("java-jre", "Java Runtime Environment", "The Java Runtime Environment needed to run Java-based desktop apps such as some launchers and enterprise tools.", RuntimesCategory,
            winget: "Oracle.JavaRuntimeEnvironment", choco: "jre8", website: "https://www.java.com/", registryDisplayName: "Java {version}"),

        SW.X("vcredist-2005-x86", "Visual C++ 2005 (x86)", "The Microsoft Visual C++ 2005 (x86) runtime library that older games and utilities built with Visual Studio 2005 need to start.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2005.x86", choco: "vcredist2005", registryDisplayName: "Microsoft Visual C++ 2005 Redistributable"),

        SW.X("vcredist-2005-x64", "Visual C++ 2005 (x64)", "The Microsoft Visual C++ 2005 (x64) runtime library for 64-bit programs that were built with Visual Studio 2005.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2005.x64", choco: "vcredist2005", registryDisplayName: "Microsoft Visual C++ 2005 Redistributable ({arch})"),

        SW.X("vcredist-2008-x86", "Visual C++ 2008 (x86)", "The Microsoft Visual C++ 2008 (x86) runtime library required by many older 32-bit games and desktop utilities.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2008.x86", choco: "vcredist2008", registryDisplayName: "Microsoft Visual C++ 2008 Redistributable - x86 {version}"),

        SW.X("vcredist-2008-x64", "Visual C++ 2008 (x64)", "The Microsoft Visual C++ 2008 (x64) runtime library required by 64-bit programs built with Visual Studio 2008.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2008.x64", choco: "vcredist2008", registryDisplayName: "Microsoft Visual C++ 2008 Redistributable - x64 {version}"),

        SW.X("vcredist-2010-x86", "Visual C++ 2010 (x86)", "The Microsoft Visual C++ 2010 (x86) runtime library needed by older 32-bit applications and games built with Visual Studio 2010.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2010.x86", choco: "vcredist2010", registryDisplayName: "Microsoft Visual C++ 2010  x86 Redistributable - {version}"),

        SW.X("vcredist-2010-x64", "Visual C++ 2010 (x64)", "The Microsoft Visual C++ 2010 (x64) runtime library needed by 64-bit applications built with Visual Studio 2010.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2010.x64", choco: "vcredist2010", registryDisplayName: "Microsoft Visual C++ 2010  x64 Redistributable - {version}"),

        SW.X("vcredist-2012-x86", "Visual C++ 2012 (x86)", "The Microsoft Visual C++ 2012 (x86) runtime library used by 32-bit desktop software built with Visual Studio 2012.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2012.x86", choco: "vcredist2012", registryDisplayName: "Microsoft Visual C++ 2012 Redistributable (x86) - {version}"),

        SW.X("vcredist-2012-x64", "Visual C++ 2012 (x64)", "The Microsoft Visual C++ 2012 (x64) runtime library used by 64-bit desktop software built with Visual Studio 2012.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2012.x64", choco: "vcredist2012", registryDisplayName: "Microsoft Visual C++ 2012 Redistributable (x64) - {version}"),

        SW.X("vcredist-2013-x86", "Visual C++ 2013 (x86)", "The Microsoft Visual C++ 2013 (x86) runtime library required by many 32-bit games and tools built with Visual Studio 2013.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2013.x86", choco: "vcredist2013", registryDisplayName: "Microsoft Visual C++ 2013 Redistributable (x86) - {version}"),

        SW.X("vcredist-2013-x64", "Visual C++ 2013 (x64)", "The Microsoft Visual C++ 2013 (x64) runtime library required by 64-bit games and tools built with Visual Studio 2013.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2013.x64", choco: "vcredist2013", registryDisplayName: "Microsoft Visual C++ 2013 Redistributable (x64) - {version}"),

        SW.X("vcredist-2015-2022-x86", "Visual C++ 2015-2022 (x86)", "The current Microsoft Visual C++ 2015-2022 (x86) redistributable runtime shared by modern 32-bit Windows applications.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2015+.x86", choco: "vcredist140", registryDisplayName: "Microsoft Visual C++ 2015-2022 Redistributable (x86) - {version}|Microsoft Visual C++ v14 Redistributable (x86) - {version}"),

        SW.X("vcredist-2015-2022-x64", "Visual C++ 2015-2022 (x64)", "The current Microsoft Visual C++ 2015-2022 (x64) redistributable runtime shared by modern 64-bit Windows applications and games.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2015+.x64", choco: "vcredist140", registryDisplayName: "Microsoft Visual C++ 2015-2022 Redistributable (x64) - {version}|Microsoft Visual C++ v14 Redistributable (x64) - {version}"),

        SW.X("vcredist-2022-arm64", "Visual C++ 2015-2022 (ARM64)", "The Microsoft Visual C++ 2015-2022 runtime for ARM64 devices such as Surface and Copilot+ PCs running native ARM apps.", RuntimesCategory,
            winget: "Microsoft.VCRedist.2015+.arm64", choco: "vcredist140", registryDisplayName: "Microsoft Visual C++ 2022 Redistributable (arm64) - {version}|Microsoft Visual C++ v14 Redistributable (arm64) - {version}"),
    ];
}
