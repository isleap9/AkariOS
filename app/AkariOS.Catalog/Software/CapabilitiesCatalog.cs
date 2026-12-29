using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

/// <summary>Windows capabilities that can be removed and re-added as optional components.</summary>
internal static class CapabilitiesCatalog
{
    public static IReadOnlyList<SoftwareItem> All { get; } =
    [
        SW.Cap("capability-internet-explorer", "Internet Explorer",
            "The legacy Internet Explorer browser engine and shortcut. Almost nothing needs it today, but some old business sites and tools rely on it, and it cannot be added back once removed.",
            "Browsers", "Browser.InternetExplorer", reinstallable: false),

        SW.Cap("capability-powershell-ise", "PowerShell ISE",
            "The classic Windows PowerShell script editor with its built-in debugger and console. Windows PowerShell itself is not affected; only the editor goes away.",
            "Development", "Microsoft.Windows.PowerShell.ISE"),

        SW.Cap("capability-quick-assist", "Quick Assist (classic)",
            "The built-in remote-help tool from older Windows 10 releases. The current Quick Assist is a Store app, so removing this legacy copy does not stop friends or support staff from helping you.",
            "Support", "App.Support.QuickAssist", reinstallable: false),

        SW.Cap("capability-steps-recorder", "Steps Recorder",
            "Records a click-by-click log with screenshots to help describe a problem to support. Useful occasionally; can be added back from Windows optional components.",
            "Everyday Tools", "App.StepsRecorder"),

        SW.Cap("capability-windows-media-player", "Windows Media Player",
            "The classic desktop media player for local music, video and playlists. The modern Media Player app is a separate Store app and is not affected by removing it.",
            "Media", "Media.WindowsMediaPlayer"),

        SW.Cap("capability-wordpad", "WordPad",
            "The simple rich-text editor for RTF and older Word documents. Newer Windows releases ship it as an optional component, and once removed it cannot be installed again.",
            "Productivity", "Microsoft.Windows.WordPad", reinstallable: false),

        SW.Cap("capability-notepad", "Notepad (classic)",
            "The legacy Win32 Notepad component kept alongside the modern Notepad app. Removing it does not touch the current Notepad app, but the classic component cannot be added back.",
            "Productivity", "Microsoft.Windows.Notepad", reinstallable: false),

        SW.Cap("capability-paint-legacy", "Paint (classic)",
            "The legacy desktop Paint component kept beside the modern Paint app. Removing it does not affect the current Paint app, and the classic component cannot be installed again.",
            "Graphics", "Microsoft.Windows.MSPaint", reinstallable: false),

        SW.Cap("capability-openssh-client", "OpenSSH Client",
            "The command-line Secure Shell tools shipped with Windows. Needed if you connect to servers or Git hosts over SSH from a terminal; can be added back at any time.",
            "Networking", "OpenSSH.Client"),

        SW.Cap("capability-openssh-server", "OpenSSH Server",
            "The Secure Shell server that lets other computers connect to this PC. Only needed when you host remote sessions; remove it if you do not run SSH access to this machine.",
            "Networking", "OpenSSH.Server"),
    ];
}
