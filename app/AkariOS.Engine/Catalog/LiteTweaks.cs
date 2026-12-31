using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Catalog;

/// <summary>
/// The AkariOS Lite preset's own Tweaks: its registry settings exactly as the lite setup script writes them, plus
/// the code-backed actions its services, scheduled tasks, power, cleanup and Defender steps need. Every prompt the
/// script asks has its own Tweak here, so One-click Lite can ask and then include or leave out exactly that part.
/// Native app only. Section OneClick keeps them out of the Catalogue.
/// </summary>
public static class LiteTweaks
{
    private static OsValue NoDefault => new(null, null);

    private static RegistryRow Dword(string path, string name, int value) => new(path, name, "DWord", value, NoDefault, false);

    private static RegistryRow Text(string path, string name, string value) => new(path, name, "String", value, NoDefault, false);

    private static Tweak Toggle(string id, string name, string description, IReadOnlyList<RegistryRow> rows, bool explorer = false) => new()
    {
        Id = id,
        Name = name,
        Description = description,
        Section = "OneClick",
        Category = "Lite",
        Kind = TweakKind.Toggle,
        Risk = Risk.Safe,
        AkariOS = false,
        Guided = false,
        Explorer = explorer,
        Registry = rows,
        Source = $"src/Tweaks/OneClick/Lite/{id}.ps1",
    };

    private static Tweak Action(string id, string name, string description, bool code) => new()
    {
        Id = id,
        Name = name,
        Description = description,
        Section = "OneClick",
        Category = "Lite",
        Kind = TweakKind.Action,
        Risk = Risk.Safe,
        Button = "Run",
        AkariOS = false,
        Guided = false,
        Blocks = code ? new HashSet<string> { "Apply" } : new HashSet<string>(),
        NeedsCode = code,
        Source = $"src/Tweaks/OneClick/Lite/{id}.ps1",
    };

    /// <summary>The Lite-only Tweak definitions, one per script prompt where the script asks.</summary>
    public static IReadOnlyList<Tweak> All { get; } =
    [
        // ---- Set-Privacy (the part the script applies without asking)
        Toggle("lite-privacy", "Lite: privacy and telemetry", "The lite setup script's privacy policies, telemetry, speech, search, Chrome and app-diagnostic settings.", [
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "LimitDiagnosticLogCollection", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DataCollection", "LimitDumpCollection", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo", "DisabledByGroupPolicy", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableConsumerAccountStateContent", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1),
            Dword(@"HKCU:\Software\Policies\Microsoft\Windows\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\TabletPC", "PreventHandwritingDataSharing", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\TextInput", "AllowLinguisticDataCollection", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\InputPersonalization", "AllowInputPersonalization", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System", "EnableActivityFeed", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System", "AllowCrossDeviceClipboard", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System", "EnableCdp", 0),
            Dword(@"HKCU:\Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search", "DisableWebSearch", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search", "ConnectedSearchUseWeb", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search", "AllowCloudSearch", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search", "EnableDynamicContentInWSB", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork", 1),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsGetDiagnosticInfo", 2),
            Dword(@"HKLM:\SOFTWARE\Policies\Google\Chrome", "MetricsReportingEnabled", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Google\Chrome", "UrlKeyedAnonymizedDataCollectionEnabled", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Google\Chrome", "BackgroundModeEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0),
            Dword(@"HKCU:\Software\Microsoft\Input\TIPC", "Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
            Dword(@"HKCU:\Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
            Dword(@"HKCU:\Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0),
            Dword(@"HKCU:\Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0),
            Dword(@"HKCU:\Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_TrackProgs", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsAADCloudSearchEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\SearchSettings", "IsMSACloudSearchEnabled", 0),
            Dword(@"HKCU:\Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1),
            Text(@"HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Environment", "DOTNET_CLI_TELEMETRY_OPTOUT", "1"),
            Text(@"HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Environment", "POWERSHELL_TELEMETRY_OPTOUT", "1"),
        ]),

        // ---- Set-Privacy's asked parts, one Tweak each
        Action("lite-location", "Lite: location off", "The lite setup script's location consent, sensor, Maps settings and location service.", true),
        Toggle("lite-app-permissions", "Lite: Store app permissions", "The lite setup script's Store app account, contact, calendar, email, call and message permissions.", [
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessAccountInfo", 2),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessContacts", 2),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCalendar", 2),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessEmail", 2),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessCallHistory", 2),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsAccessMessaging", 2),
        ]),
        Toggle("lite-background-apps", "Lite: background apps off", "The lite setup script's Store app background permission.", [
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
        ]),
        Toggle("lite-clipboard-history", "Lite: clipboard history off", "The lite setup script's clipboard history setting.", [
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\System", "AllowClipboardHistory", 0),
        ]),
        Action("lite-defender-samples", "Lite: Defender sample submission off", "The lite setup script's Defender sample submission setting.", true),

        // ---- Set-Ads (no prompt in the script)
        Toggle("lite-ads", "Lite: ads and suggestions off", "The lite setup script's ContentDeliveryManager slots, Start suggestions, news, Notepad AI and Settings home.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-310093Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338387Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338388Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338389Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-338393Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353694Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SubscribedContent-353696Enabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SystemPaneSuggestionsEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SilentInstalledAppsEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "SoftLandingEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager", "RotatingLockScreenOverlayEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Start_IrisRecommendations", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\WindowsNotepad", "DisableAIFeatures", 1),
            Text(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "SettingsPageVisibility", "hide:home;aicomponents"),
        ]),

        // ---- Set-Interface's asked parts, one Tweak each
        Toggle("lite-dark-theme", "Lite: dark theme", "The lite setup script's dark theme setting.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0),
        ], explorer: true),
        Toggle("lite-transparency", "Lite: no transparency", "The lite setup script's transparency setting.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0),
        ], explorer: true),
        Toggle("lite-show-files", "Lite: file extensions and hidden files", "The lite setup script's file extension and hidden file settings.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "HideFileExt", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "Hidden", 1),
        ], explorer: true),
        Toggle("lite-explorer-this-pc", "Lite: Explorer opens This PC", "The lite setup script's Explorer Home, Gallery and folder auto-discovery settings.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "LaunchTo", 1),
            Dword(@"HKCU:\Software\Classes\CLSID\{f874310e-b6b7-47dc-bc84-b9e6b38f5903}", "System.IsPinnedToNameSpaceTree", 0),
            Dword(@"HKCU:\Software\Classes\CLSID\{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}", "System.IsPinnedToNameSpaceTree", 0),
            Text(@"HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", "NotSpecified"),
        ], explorer: true),
        Toggle("lite-classic-context-menu", "Lite: classic right-click menu", "The lite setup script's classic context menu keys.", [
            Text(@"HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32", "(default)", ""),
            Text(@"HKCU:\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32", "(default)", ""),
        ], explorer: true),
        Toggle("lite-clean-taskbar", "Lite: clean taskbar", "The lite setup script's taskbar search, Task View, alignment and End task settings.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowTaskViewButton", 0),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAl", 1),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced\TaskbarDeveloperSettings", "TaskbarEndTask", 1),
        ], explorer: true),
        Toggle("lite-mouse-keys", "Lite: mouse and keyboard", "The lite setup script's mouse acceleration, Sticky Keys and Num Lock settings.", [
            Text(@"HKCU:\Control Panel\Mouse", "MouseSpeed", "0"),
            Text(@"HKCU:\Control Panel\Mouse", "MouseThreshold1", "0"),
            Text(@"HKCU:\Control Panel\Mouse", "MouseThreshold2", "0"),
            Text(@"HKCU:\Control Panel\Accessibility\StickyKeys", "Flags", "506"),
            Text(@"HKCU:\Control Panel\Keyboard", "InitialKeyboardIndicators", "0"),
        ]),

        // ---- Set-System (no prompt in the script)
        Toggle("lite-system", "Lite: system tweaks", "The lite setup script's Game Mode, WPBT, blue screen details, long paths, IPv4 preference and Storage Sense settings.", [
            Dword(@"HKCU:\Software\Microsoft\GameBar", "AllowAutoGameMode", 1),
            Dword(@"HKCU:\Software\Microsoft\GameBar", "AutoGameModeEnabled", 1),
            Dword(@"HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager", "DisableWpbtExecution", 1),
            Dword(@"HKLM:\SYSTEM\CurrentControlSet\Control\CrashControl", "DisplayParameters", 1),
            Dword(@"HKLM:\SYSTEM\CurrentControlSet\Control\CrashControl", "DisableEmoticon", 1),
            Dword(@"HKLM:\SYSTEM\CurrentControlSet\Control\FileSystem", "LongPathsEnabled", 1),
            Dword(@"HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters", "DisabledComponents", 32),
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy", "01", 0),
        ]),

        // ---- Remove-Xbox's registry part (its packages are appx entries, its services and task are code actions)
        Toggle("lite-xbox", "Lite: Xbox and Game Bar settings", "The lite setup script's Game DVR, Game Bar policy and Game Bar protocol handlers.", [
            Dword(@"HKCU:\Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0),
            Dword(@"HKCU:\System\GameConfigStore", "GameDVR_Enabled", 0),
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebar", "(default)", "URL:ms-gamebar"),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebar", "URL Protocol", ""),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebar", "NoOpenWith", ""),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebar\shell\open\command", "(default)", "%SystemRoot%\\System32\\systray.exe"),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebarservices", "(default)", "URL:ms-gamebarservices"),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebarservices", "URL Protocol", ""),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebarservices", "NoOpenWith", ""),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamebarservices\shell\open\command", "(default)", "%SystemRoot%\\System32\\systray.exe"),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamingoverlay", "(default)", "URL:ms-gamingoverlay"),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamingoverlay", "URL Protocol", ""),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamingoverlay", "NoOpenWith", ""),
            Text(@"HKLM:\SOFTWARE\Classes\ms-gamingoverlay\shell\open\command", "(default)", "%SystemRoot%\\System32\\systray.exe"),
        ]),

        // ---- Actions with code (services, tasks, power, cleanup)
        Action("lite-services", "Lite: services", "The lite setup script's service startup types (the part it applies without asking).", true),
        Action("lite-xbox-services", "Lite: Xbox services", "The lite setup script's Xbox services turned off.", true),
        Action("lite-sharedaccess", "Lite: SharedAccess off", "The lite setup script's SharedAccess service setting.", true),
        Action("lite-tasks", "Lite: scheduled tasks", "The lite setup script's scheduled tasks turned off.", true),
        Action("lite-xbox-tasks", "Lite: Xbox task", "The lite setup script's Xbox scheduled task turned off.", true),
        Action("lite-usb-suspend", "Lite: USB selective suspend off", "The lite setup script's USB selective suspend setting.", true),
        Toggle("lite-bitlocker-prevent", "Lite: no device encryption", "The lite setup script's PreventDeviceEncryption value.", [
            Dword(@"HKLM:\SYSTEM\CurrentControlSet\Control\BitLocker", "PreventDeviceEncryption", 1),
        ]),
        Toggle("lite-onedrive-policy", "Lite: OneDrive sync policy", "The lite setup script's DisableFileSyncNGSC policy set with OneDrive removal.", [
            Dword(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1),
        ]),
        Action("lite-clean-temp", "Lite: temporary files", "The lite setup script's temporary file cleanup.", true),
        Action("lite-disk-cleanup", "Lite: Disk Cleanup", "The lite setup script's Disk Cleanup run.", true),
        Action("lite-reserved-storage", "Lite: reserved storage off", "The lite setup script's reserved storage step (skipped while Windows Update is using it).", true),
    ];
}
