using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

/// <summary>
/// Preinstalled Windows apps (Store / AppX packages and desktop apps) with AkariOS's own wording.
/// Protected components (shell, Store, App Installer) are intentionally not listed; SoftwarePolicy blocks them.
/// </summary>
internal static class WindowsAppsCatalog
{
    public static IReadOnlyList<SoftwareItem> All { get; } =
    [
        // ---- 3D & Mixed Reality ---------------------------------------------------------------------------
        SW.W("windows-app-3d-viewer", "3D Viewer",
            "Opens and inspects 3D models, animations and mixed-reality scenes in common formats. Keep it only if you preview 3D content; it can be reinstalled from the Store later.",
            "3D & Mixed Reality", ["Microsoft.Microsoft3DViewer"], store: "9NBLGGH42THS"),

        SW.W("windows-app-mixed-reality-portal", "Mixed Reality Portal",
            "The setup and launcher app for Windows Mixed Reality headsets. Microsoft retired most of this experience on newer releases, so it is safe to remove unless you still use a supported headset.",
            "3D & Mixed Reality", ["Microsoft.MixedReality.Portal"], store: "9NG1H8B3ZC7M"),

        // ---- Search & News --------------------------------------------------------------------------------
        SW.W("windows-app-bing-search", "Bing Search",
            "Adds web results from Bing into Windows search surfaces. Removing it leaves local file, app and settings search working as usual, and it can be installed again from the Store.",
            "Search & News", ["Microsoft.BingSearch"], store: "9NZBF4GT040C"),

        SW.W("windows-app-microsoft-news", "Microsoft News",
            "A news feed app that pulls headlines and topics of interest from MSN. It can be reinstalled from the Store whenever you decide you want it back.",
            "Search & News", ["Microsoft.BingNews"], store: "9WZDNCRFHVFW"),

        SW.W("windows-app-msn-weather", "MSN Weather",
            "Shows forecasts, radar and severe-weather alerts from MSN Weather. Handy on a laptop or tablet, and easy to reinstall from the Store if you remove it now.",
            "Search & News", ["Microsoft.BingWeather"], store: "9WZDNCRFJ3Q2"),

        // ---- Camera & Media -------------------------------------------------------------------------------
        SW.W("windows-app-camera", "Camera",
            "Captures photos and video with the built-in or a USB webcam. Removing the app does not disable the camera hardware; other programs can still use it and the app can be reinstalled.",
            "Camera & Media", ["Microsoft.WindowsCamera"], store: "9WZDNCRFJBBG"),

        SW.W("windows-app-clipchamp", "Clipchamp",
            "A video editor with templates, screen recording and stock media that Windows 11 promotes heavily. Remove it if you edit video elsewhere; it can be reinstalled from the Store at any time.",
            "Camera & Media", ["Clipchamp.Clipchamp"], store: "9P1J8S7CCWWT"),

        // ---- Everyday Tools -------------------------------------------------------------------------------
        SW.W("windows-app-alarms-clock", "Alarms & Clock",
            "The built-in alarm, timer, stopwatch and world clock. Many people use it daily for timers, so remove it only if you already rely on another clock tool.",
            "Everyday Tools", ["Microsoft.WindowsAlarms"], store: "9WZDNCRFJ3PR"),

        SW.W("windows-app-cortana", "Cortana",
            "The standalone Cortana assistant app. Microsoft has retired Cortana, so the app is no longer developed and cannot be installed again once removed.",
            "Everyday Tools", ["Microsoft.549981C3F5F10"], store: "9NFFX4SZZ23L", reinstallable: false),

        SW.W("windows-app-get-help", "Get Help",
            "Opens Microsoft's guided support articles and contact options for Windows problems. Safe to remove if you prefer looking up help in a web browser instead.",
            "Everyday Tools", ["Microsoft.GetHelp"], store: "9PKDZBMV1H3T"),

        SW.W("windows-app-calculator", "Calculator",
            "The everyday calculator with scientific, programmer, graphing and unit-conversion modes. Small and handy, so keep it unless you already have another calculator you prefer.",
            "Everyday Tools", ["Microsoft.WindowsCalculator"], store: "9WZDNCRFHVN5"),

        // ---- Development ----------------------------------------------------------------------------------
        SW.W("windows-app-dev-home", "Windows Advanced Settings (Dev Home)",
            "The successor to Dev Home, now branded Windows Advanced Settings. It adds developer-focused machine insights and widgets; safe to remove if you do not use those tools.",
            "Development", ["Microsoft.Windows.DevHome"], store: "9N8MHTPHNGVV"),

        // ---- Communication --------------------------------------------------------------------------------
        SW.W("windows-app-family-safety", "Microsoft Family Safety",
            "Manages screen-time limits, app and game filters and location sharing for Microsoft family accounts. Keep it if you use Family Safety to manage this PC.",
            "Communication", ["MicrosoftCorporationII.MicrosoftFamily"], store: "9PDJDJS743XF"),

        SW.W("windows-app-mail-calendar", "Mail and Calendar",
            "The classic Mail and Calendar app for Windows. It has been replaced by the new Outlook, so it is safe to remove when you use Outlook, Thunderbird or webmail.",
            "Communication", ["microsoft.windowscommunicationsapps"], store: "9WZDNCRFHVQM"),

        SW.W("windows-app-skype", "Skype",
            "The consumer Skype messaging and calling app. Microsoft retired the standalone Skype client, so once removed it cannot be installed again from the Store.",
            "Communication", ["Microsoft.SkypeApp"], store: "9WZDNCRFJ364", reinstallable: false),

        SW.W("windows-app-teams", "Microsoft Teams",
            "The preinstalled Microsoft Teams app for chats, meetings and calls. Remove it if you use Teams in the browser or a work installation; it can be reinstalled from Microsoft when needed.",
            "Communication", ["MSTeams"], store: "XP8BT8DW290MPQ"),

        // ---- System Tools ---------------------------------------------------------------------------------
        SW.W("windows-app-feedback-hub", "Feedback Hub",
            "Sends feedback, suggestions and problem reports to Microsoft and keeps track of what you submitted. Removing it does not affect Windows Update or error reporting.",
            "System Tools", ["Microsoft.WindowsFeedbackHub"], store: "9NBLGGH4R32N"),

        SW.W("windows-app-maps", "Maps",
            "The offline-capable Maps app with route planning and local search. Not much use on a desktop without location hardware, and it cannot be installed again once removed.",
            "System Tools", ["Microsoft.WindowsMaps"], store: "9WZDNCRDTBVB", reinstallable: false),

        SW.W("windows-app-terminal", "Windows Terminal",
            "The tabbed terminal host for PowerShell, Command Prompt and Linux profiles. Remove it only if you use a different terminal, since it is the main way to reach modern command-line tools.",
            "System Tools", ["Microsoft.WindowsTerminal"], store: "9N0DX20HK701"),

        // ---- Office ---------------------------------------------------------------------------------------
        SW.W("windows-app-office-hub", "Microsoft 365 hub (Office Hub)",
            "The Microsoft 365 hub that promotes Office apps and subscriptions. Recent builds also use this package as the Copilot wrapper, so its removal is handled together with the Copilot cleanup.",
            "Office", ["Microsoft.MicrosoftOfficeHub"], store: "9WZDNCRD29V9"),

        SW.W("windows-app-outlook", "Outlook for Windows",
            "The new Outlook for Windows mail and calendar client. Remove it if you prefer classic Outlook, another mail app or webmail; it is available again from the Store.",
            "Office", ["Microsoft.OutlookForWindows"], store: "9NRX63209R7B"),

        SW.W("windows-app-onenote", "OneNote",
            "The OneNote desktop app for notebooks, notes and clippings. Removal also runs the OneNote uninstaller so the desktop version goes away, not only its package. It can be reinstalled from the Store.",
            "Office", ["Microsoft.Office.OneNote"], store: "XPFFZHVGQWWLHB"),

        // ---- Graphics -------------------------------------------------------------------------------------
        SW.W("windows-app-paint-3d", "Paint 3D",
            "The older 3D painting and model-building app that was meant to replace Paint. Microsoft no longer develops it, and it cannot be installed again after removal.",
            "Graphics", ["Microsoft.MSPaint"], reinstallable: false),

        SW.W("windows-app-paint", "Paint",
            "The modern Paint app with layers, dark mode and AI-assisted tools. Keep it if you touch up screenshots or annotate images; it can be reinstalled from the Store.",
            "Graphics", ["Microsoft.Paint"], store: "9PCFS5B6T72H"),

        SW.W("windows-app-photos", "Photos",
            "The photo gallery and editor for browsing, cropping and light adjustments. Removing it also runs the vendor uninstaller for the linked OneDrive Photos companion package.",
            "Graphics", ["Microsoft.Windows.Photos", "Microsoft.OneDrive.Photos"], store: "9WZDNCRFJBH4"),

        SW.W("windows-app-snipping-tool", "Snipping Tool",
            "Takes screenshots and screen recordings with annotation. Many people use it every day, so keep it unless you already have another capture tool you trust.",
            "Graphics", ["Microsoft.ScreenSketch"], store: "9MZ95KL8MR0L"),

        // ---- Social ---------------------------------------------------------------------------------------
        SW.W("windows-app-people", "People",
            "The People bar and contacts integration that used to sit on the taskbar. Microsoft has removed most of its features from recent releases and it cannot be installed again.",
            "Social", ["Microsoft.People"], store: "9NBLGGH10PG8", reinstallable: false),

        // ---- Automation -----------------------------------------------------------------------------------
        SW.W("windows-app-power-automate", "Power Automate",
            "The desktop app for building automated flows between apps and services. Safe to remove if you do not create Power Automate flows; it can be reinstalled from the Store.",
            "Automation", ["Microsoft.PowerAutomateDesktop"], store: "9NFTCH6J7FHV"),

        // ---- Support --------------------------------------------------------------------------------------
        SW.W("windows-app-quick-assist", "Quick Assist",
            "The current Quick Assist remote-help app for sharing your screen with friends or support staff. Keep it if someone helps you remotely; it can be reinstalled from the Store.",
            "Support", ["MicrosoftCorporationII.QuickAssist"], store: "9P7BP5VNWKX5"),

        // ---- Games ----------------------------------------------------------------------------------------
        SW.W("windows-app-solitaire", "Solitaire Collection",
            "The Microsoft Solitaire Collection card games with daily challenges and ads. Safe to remove, and it can be reinstalled from the Store whenever you want it.",
            "Games", ["Microsoft.MicrosoftSolitaireCollection"], store: "9WZDNCRFHWD2"),

        SW.W("windows-app-xbox", "Xbox",
            "The Xbox app for PC Game Pass, cloud gaming and capturing game clips. Remove it if you do not game on this PC; it is available again from the Store.",
            "Games", ["Microsoft.GamingApp", "Microsoft.XboxApp"], store: "9MV0B5HZVK9Z"),

        SW.W("windows-app-xbox-identity-provider", "Xbox Identity Provider",
            "The sign-in helper that many Xbox and Game Pass titles use to link your Microsoft account. Some games still ask for it even when the Xbox app is not installed.",
            "Games", ["Microsoft.XboxIdentityProvider"], store: "9WZDNCRD1HKW"),

        SW.W("windows-app-xbox-game-bar-plugin", "Xbox Game Bar Plugin",
            "A companion overlay component used by Xbox Game Bar. Remove it together with Game Bar; it cannot be installed again on its own.",
            "Games", ["Microsoft.XboxGameOverlay"], store: "9NBLGGH537C2", reinstallable: false),

        SW.W("windows-app-xbox-live-ingame", "Xbox Live In-Game Experience",
            "The in-game Xbox Live services behind achievements, cloud saves and multiplayer sign-in for some titles. Removing it can break those features in games.",
            "Games", ["Microsoft.Xbox.TCUI"], store: "9NKNC0LD5NN6"),

        SW.W("windows-app-xbox-game-bar", "Xbox Game Bar",
            "The gaming overlay for screen capture, performance widgets and quick settings in games. Removing it also clears the Game Bar protocol prompts; on AMD 3D V-Cache systems it can affect game core scheduling.",
            "Games", ["Microsoft.XboxGamingOverlay"], store: "9NZKPSTSNW4P",
            machineWarningKey: @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\amd3dvcacheSvc",
            machineWarningText: "This PC runs the AMD 3D V-Cache service, which can use Game Bar to keep games on the fastest cores. Removing Game Bar may reduce gaming performance."),

        // ---- Media ----------------------------------------------------------------------------------------
        SW.W("windows-app-media-player", "Media Player",
            "The modern Media Player for local music and video. The classic Windows Media Player is a separate optional capability; this app can be reinstalled from the Store.",
            "Media", ["Microsoft.ZuneMusic"], store: "9WZDNCRFJ3PT"),

        SW.W("windows-app-movies-tv", "Movies & TV",
            "The Movies & TV player for rented or purchased videos and personal recordings. Remove it if you use another player; it can be reinstalled from the Store.",
            "Media", ["Microsoft.ZuneVideo"], store: "9WZDNCRFJ3P2"),

        SW.W("windows-app-sound-recorder", "Sound Recorder",
            "Records voice notes and simple audio clips with the microphone. Safe to remove if you never record audio, and it can be reinstalled from the Store.",
            "Media", ["Microsoft.WindowsSoundRecorder"], store: "9WZDNCRFHWKN"),

        // ---- Productivity ---------------------------------------------------------------------------------
        SW.W("windows-app-sticky-notes", "Sticky Notes",
            "Quick digital sticky notes that sync across devices signed in to your Microsoft account. Keep it if you jot notes on the desktop; it can be reinstalled from the Store.",
            "Productivity", ["Microsoft.MicrosoftStickyNotes"], store: "9NBLGGH4QGHW"),

        SW.W("windows-app-tips", "Tips",
            "The Tips app with Windows walkthroughs and feature highlights. Once removed it cannot be installed again from the Store.",
            "Productivity", ["Microsoft.Getstarted"], reinstallable: false),

        SW.W("windows-app-todo", "To Do",
            "Microsoft To Do for task lists, reminders and Microsoft account sync. Remove it if you use another task manager; it is available again from the Store.",
            "Productivity", ["Microsoft.Todos"], store: "9NBLGGH5R558"),

        SW.W("windows-app-notepad", "Notepad",
            "The modern Notepad with tabs, session restore and dark mode. The classic Notepad capability is separate; this app can be reinstalled from the Store.",
            "Productivity", ["Microsoft.WindowsNotepad"], store: "9MSMLRH6LZF3"),

        // ---- Phone ----------------------------------------------------------------------------------------
        SW.W("windows-app-phone-link", "Phone Link",
            "Links your Android phone or iPhone to this PC for messages, calls, photos and notifications. Only remove it if you do not pair a phone with this computer.",
            "Phone", ["Microsoft.YourPhone"], store: "9NMPJ99VJBWV"),

        // ---- AI -------------------------------------------------------------------------------------------
        SW.W("windows-app-copilot", "Copilot",
            "The Copilot assistant for Windows together with its provider and packaged components. Removal also runs the Copilot desktop cleanup flow; it can be reinstalled from the Store.",
            "AI", ["Microsoft.Copilot", "Microsoft.Windows.Ai.Copilot.Provider", "Microsoft.Copilot_8wekyb3d8bbwe"], store: "XP9CXNGPPJ97XX",
            registrySubKey: "Microsoft Copilot"),

        SW.W("windows-app-client-aix", "Windows AI Experience",
            "The package that delivers Windows AI experiences to the shell. Remove it only if you do not use any Windows AI features; it cannot be installed again from the Store.",
            "AI", ["MicrosoftWindows.Client.AIX"], reinstallable: false),

        SW.W("windows-app-client-copilot", "Windows Copilot Client",
            "The Copilot client package used by the Windows shell integration. It cannot be reinstalled once removed, so remove it only if you are sure you do not want it.",
            "AI", ["MicrosoftWindows.Client.CoPilot"], reinstallable: false),

        SW.W("windows-app-edge-game-assist", "Microsoft Edge Game Assist",
            "The Edge Game Assist overlay that shows guides and tips while you play. Safe to remove if you never use Game Assist; it cannot be reinstalled directly.",
            "AI", ["Microsoft.Edge.GameAssist"], reinstallable: false),

        SW.W("windows-app-office-actions-server", "Office Actions Server",
            "A background component that brokers Office actions for Windows AI and Copilot features. Remove it only if you do not use Office or Windows AI integrations; it cannot be reinstalled.",
            "AI", ["Microsoft.Office.ActionsServer"], reinstallable: false),

        SW.W("windows-app-ai-manager", "AI Manager",
            "The Office AI Manager that routes local AI requests for Office apps. Removing it can break AI features in Office, and it cannot be installed again once removed.",
            "AI", ["aimgr"], reinstallable: false),

        SW.W("windows-app-writing-assistant", "Writing Assistant",
            "The Windows writing assistant that suggests rewrites and summaries in supported apps. Remove it only if you never use these suggestions; it cannot be reinstalled.",
            "AI", ["Microsoft.WritingAssistant"], reinstallable: false),

        SW.W("windows-app-ai-workloads", "AI Workload Packages",
            "The collection of on-device AI packages for text recognition, image search, super-resolution, summarization and similar features. Removing them disables those features and cannot be undone.",
            "AI",
            [
                "WindowsWorkload.OnnxRuntimeGenAI", "WindowsWorkload.SemanticTextSimilarity", "WindowsWorkload.ImageSearch",
                "WindowsWorkload.ContentExtraction", "WindowsWorkload.ScreenRegionDetection", "WindowsWorkload.TextRecognition",
                "WindowsWorkload.ImageContentModeration", "WindowsWorkload.ScreenSemanticsOCR", "WindowsWorkload.ImageSuperResolution",
                "WindowsWorkload.ObjectErase", "WindowsWorkload.ImageDescriptor", "WindowsWorkload.PortraitBlur",
                "WindowsWorkload.TextToSpeech", "WindowsWorkload.SpeechToText", "WindowsWorkload.ImageSegmentation",
                "WindowsWorkload.CreativeFilter", "WindowsWorkload.StudioEffects", "WindowsWorkload.SubtitleTranslation",
                "WindowsWorkload.Summarization", "WindowsWorkload.RewriteTextSuggestion",
            ],
            reinstallable: false),

        SW.W("windows-app-copilot-plus-pc", "Copilot+ PC AI Packages",
            "The voice, speech, live-typing and file packages built for Copilot+ PCs with a neural processor. Only present on Copilot+ hardware, and removing them cannot be undone.",
            "AI",
            ["MicrosoftWindows.Voiess", "MicrosoftWindows.Speion", "MicrosoftWindows.Livtop", "MicrosoftWindows.Inpapp", "MicrosoftWindows.Filons"],
            reinstallable: false),

        // ---- Browsers -------------------------------------------------------------------------------------
        SW.W("windows-app-edge", "Microsoft Edge",
            "Microsoft's Chromium-based browser that ships with Windows and is used by many built-in components. Removal runs a full cleanup script; reinstalling later may not restore every integration.",
            "Browsers", ["Microsoft.MicrosoftEdge.Stable"], store: "XPFFTQ037JWMHS", winget: "Microsoft.Edge",
            warning: SoftwarePolicy.InstabilityWarningText, scriptId: "edge", scriptName: "EdgeRemoval", scriptAtStartup: true,
            detectionPaths:
            [
                @"%ProgramFiles(x86)%\Microsoft\Edge\Application\msedge.exe",
                @"%ProgramFiles%\Microsoft\Edge\Application\msedge.exe",
                @"%LOCALAPPDATA%\Microsoft\Edge\Application\msedge.exe",
            ]),

        SW.D("windows-app-edge-webview", "Microsoft Edge WebView2 and EdgeUpdate",
            "The Edge WebView2 runtime and Edge Update service that many apps embed to show web content. Removing it also removes Edge and stops WebView2-based apps such as Widgets from working.",
            "Browsers", winget: "Microsoft.EdgeWebView2Runtime",
            warning: SoftwarePolicy.InstabilityWarningText, scriptId: "edge", scriptName: "EdgeRemoval", scriptAtStartup: true,
            alsoRemoves: ["windows-app-edge"],
            registrySubKey: "Microsoft EdgeWebView", registryDisplayName: "Microsoft Edge WebView2 Runtime"),

        // ---- System ---------------------------------------------------------------------------------------
        SW.W("windows-app-onedrive", "OneDrive",
            "Microsoft's cloud storage sync client that integrates with File Explorer. Removal runs OneDrive's own uninstaller and cleans its shortcuts and tasks while leaving your synced files in place.",
            "System", ["Microsoft.OneDriveSync", "Microsoft.OneDrive.Photos"], winget: "Microsoft.OneDrive",
            scriptId: "onedrive", scriptName: "OneDriveRemoval", scriptAtStartup: false,
            registrySubKey: "OneDriveSetup.exe",
            detectionPaths:
            [
                @"%LOCALAPPDATA%\Microsoft\OneDrive\OneDrive.exe",
                @"%ProgramFiles%\Microsoft OneDrive\OneDrive.exe",
                @"%ProgramFiles(x86)%\Microsoft OneDrive\OneDrive.exe",
            ]),

        SW.W("windows-app-widgets", "Widgets",
            "The Widgets board that slides in from the taskbar with news, weather and feeds. Remove it if you prefer a quieter taskbar; it can be reinstalled from the Store.",
            "System", ["MicrosoftWindows.Client.WebExperience"], store: "9MSSGKG348SP", explorer: true),
    ];
}
