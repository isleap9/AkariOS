using static AkariOS.Catalog.Catalog.H;
using static AkariOS.Core.Settings.StateValue;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog.Customize;

/// <summary>Built-in catalog entries converted from the Winhance reference catalog for the start-menu feature.</summary>
internal static class StartMenuCatalog
{
    public static IReadOnlyList<Setting> All { get; } =
    [
        S("start-menu-clean-10", "Reset the Start menu (Windows 10)", "Windows 10: removes all pinned Start items and applies a clean Start layout for the current user and any profiles created later. Run it while signed in as each existing user to clean their Start menu too.", "Layout", "start-menu", section: "customize", order: 10, states: [], effects: [new ScriptEffect(@"
$layoutPath = 'C:\Users\Default\AppData\Local\Microsoft\Windows\Shell\LayoutModification.xml'
$layoutXml = @'
<?xml version=""1.0"" encoding=""utf-8""?>
<LayoutModificationTemplate xmlns:defaultlayout=""http://schemas.microsoft.com/Start/2014/FullDefaultLayout"" xmlns:start=""http://schemas.microsoft.com/Start/2014/StartLayout"" Version=""1"" xmlns:taskbar=""http://schemas.microsoft.com/Start/2014/TaskbarLayout"" xmlns=""http://schemas.microsoft.com/Start/2014/LayoutModification"">
    <LayoutOptions StartTileGroupCellWidth=""6"" />
    <DefaultLayoutOverride>
        <StartLayoutCollection>
            <defaultlayout:StartLayout GroupCellWidth=""6"" />
        </StartLayoutCollection>
    </DefaultLayoutOverride>
</LayoutModificationTemplate>
'@

# Future users: drop the clean template into the Default profile (force-create dir, overwrite if present).
New-Item -ItemType Directory -Path (Split-Path $layoutPath) -Force | Out-Null
[System.IO.File]::WriteAllText($layoutPath, $layoutXml)

# Current user only: apply now via their SID (HKU, not HKCU - correct under OTS), then unlock so they can still customize.
# Other existing users are intentionally not touched - Win10 has no supported way to apply a
# customizable layout to a signed-out profile, so users re-run this per account (see description).
$me = ((Get-CimInstance Win32_ComputerSystem).UserName -split '\\')[-1]
if ($me) {
    $sid = (New-Object System.Security.Principal.NTAccount($me)).Translate([System.Security.Principal.SecurityIdentifier]).Value
    $key = ""HKU\$sid\SOFTWARE\Policies\Microsoft\Windows\Explorer""
    reg add $key /v StartLayoutFile /t REG_SZ /d $layoutPath /f | Out-Null
    reg add $key /v LockedStartLayout /t REG_DWORD /d 1 /f | Out-Null
    Stop-Process -Name StartMenuExperienceHost -Force -EA SilentlyContinue; Start-Sleep 3
    reg add $key /v LockedStartLayout /t REG_DWORD /d 0 /f | Out-Null
    Stop-Process -Name StartMenuExperienceHost -Force -EA SilentlyContinue
}
", RunContext.System)], glyph: "\uE74D", availability: new Availability { Builds = [BuildRange.Windows10] }, apply: new ApplyBehavior { RequiresConfirmation = true }),
        S("start-menu-clean-11", "Reset the Start menu (Windows 11)", "Windows 11: removes all pinned Start items and cached Start layout data so the Start menu returns to a clean default layout.", "Layout", "start-menu", section: "customize", order: 20, states: [], effects: [new RegistryWriteEffect("HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\PolicyManager\\current\\device\\Start", "ConfigureStartPins", RegistryValueType.String, "{\"pinnedList\":[]}"), new RegistryWriteEffect("HKEY_LOCAL_MACHINE\\SOFTWARE\\Policies\\Microsoft\\Windows\\Explorer", "ConfigureStartPins", RegistryValueType.String, "{\"pinnedList\":[]}") { IsGroupPolicy = true }, new ScriptEffect(@"
# Clear cached pinned-list data (start.bin / start2.bin) for every real user profile.
# Iterating HKLM\ProfileList is OTS-safe and admin can delete in any profile, so the
# current user and every other user are handled in one loop. ProfileImagePath gives
# the correct path even for non-default profile locations (e.g. D:\Users\...).
$systemAccounts = @('Public','Default','All Users','Default User')
Get-ChildItem 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList' |
    Where-Object { $_.PSChildName -like 'S-1-5-21-*' } |
    ForEach-Object {
        $profilePath = (Get-ItemProperty $_.PSPath -Name 'ProfileImagePath' -ErrorAction SilentlyContinue).ProfileImagePath
        if ($profilePath -and ((Split-Path $profilePath -Leaf) -notin $systemAccounts)) {
            Remove-Item ""$profilePath\AppData\Local\Packages\Microsoft.Windows.StartMenuExperienceHost_cw5n1h2txyewy\LocalState\start*.bin"" -Force -ErrorAction SilentlyContinue
        }
    }

# Restart the Start Menu host so the cleared layout takes effect immediately.
Stop-Process -Name 'StartMenuExperienceHost' -Force -ErrorAction SilentlyContinue
", RunContext.System)], glyph: "\uE74D", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: new ApplyBehavior { RequiresConfirmation = true }),
        S("start-menu-layout", "Start menu layout", "Chooses how the Start menu shares its space: a balanced default, more room for pinned apps, or more room for recommendations. Available on builds up to 26120.", "Layout", "start-menu", section: "customize", order: 30, preference: true, targets: [new RegTarget("Start_Layout", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_Layout", RegistryValueType.DWord)], states: [St("default", "Default", set: [("Start_Layout", Of(0).OrAbsent())], roles: [Def]),
                St("more-pins", "More pins", set: [("Start_Layout", Of(1))], roles: [Rec]),
                St("more-recommendations", "More recommendations", set: [("Start_Layout", Of(2))])], glyph: "\uE8A1", availability: new Availability { Builds = [BuildRange.Between(22000, 26120)] }, apply: ApplyBehavior.None),
        S("start-all-apps-view", "All apps layout", "Chooses how the All apps section of Start is displayed: grouped by category, as a grid, or as a simple list.", "Layout", "start-menu", section: "customize", order: 40, preference: true, targets: [new RegTarget("AllAppsViewMode", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "AllAppsViewMode", RegistryValueType.DWord)], states: [St("category", "Category", set: [("AllAppsViewMode", Of(0).OrAbsent())], roles: [Def]),
                St("grid", "Grid", set: [("AllAppsViewMode", Of(1))]),
                St("list", "List", set: [("AllAppsViewMode", Of(2))], roles: [Rec])], glyph: "\uE7C4", addedInVersion: "26.05.26", availability: new Availability { Builds = [BuildRange.AtLeast(26100)] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-recommended-section", "Recommended section", "Shows or hides the lower section of the Start menu that displays recently opened files and suggested apps. Related suggestion settings may also be affected.", "Layout", "start-menu", section: "customize", order: 50, preference: true, targets: [new RegTarget("HideRecommendedSection", ["HKEY_CURRENT_USER\\SOFTWARE\\Policies\\Microsoft\\Windows\\Explorer", "HKEY_LOCAL_MACHINE\\SOFTWARE\\Policies\\Microsoft\\Windows\\Explorer", "HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\PolicyManager\\current\\device\\Start"], "HideRecommendedSection", RegistryValueType.DWord) { IsGroupPolicy = true }, new RegTarget("IsEducationEnvironment", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\PolicyManager\\current\\device\\Education"], "IsEducationEnvironment", RegistryValueType.DWord)], states: [St("show", "Show", set: [("HideRecommendedSection", Absent), ("IsEducationEnvironment", Absent)], roles: [Def]),
                St("hide", "Hide", set: [("HideRecommendedSection", Of(1)), ("IsEducationEnvironment", Of(1))], roles: [Rec], riskWarning: "On Windows 11 Home the Recommended area stays visible, just empty. On Pro and higher it disappears completely.")], glyph: "\uE8A1", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-menu-size", "Start menu size", "Chooses how large the Start menu opens: Automatic lets Windows pick a size suited to your screen, or pick Small or Large.", "Layout", "start-menu", section: "customize", order: 60, preference: true, targets: [new RegTarget("StartMenuSize", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "StartMenuSize", RegistryValueType.DWord)], states: [St("automatic", "Automatic", set: [("StartMenuSize", Of(0).OrAbsent())], roles: [Def]),
                St("small", "Small", set: [("StartMenuSize", Of(1))]),
                St("large", "Large", set: [("StartMenuSize", Of(2))])], glyph: "\uE740", addedInVersion: "26.11.17", availability: new Availability { Builds = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-show-pinned-section", "Pinned section", "Shows the Pinned apps area in the Start menu.", "Layout", "start-menu", section: "customize", order: 70, preference: true, targets: [new RegTarget("ShowPinnedSection", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "ShowPinnedSection", RegistryValueType.DWord)], states: [St("on", "On", set: [("ShowPinnedSection", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("ShowPinnedSection", Of(0))], fallback: true)], glyph: "\uE718", addedInVersion: "26.11.17", availability: new Availability { Builds = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-show-recent-section", "Recent section", "Shows your recently used files and apps in the Start menu.", "Layout", "start-menu", section: "customize", order: 80, preference: true, targets: [new RegTarget("ShowRecentSection", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "ShowRecentSection", RegistryValueType.DWord)], states: [St("on", "On", set: [("ShowRecentSection", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("ShowRecentSection", Of(0))], fallback: true)], glyph: "\uE81C", addedInVersion: "26.11.17", availability: new Availability { Builds = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-show-all-apps-section", "All apps section", "Shows the All apps list containing every installed application in the Start menu.", "Layout", "start-menu", section: "customize", order: 90, preference: true, targets: [new RegTarget("ShowAllAppsSection", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "ShowAllAppsSection", RegistryValueType.DWord)], states: [St("on", "On", set: [("ShowAllAppsSection", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("ShowAllAppsSection", Of(0))], fallback: true)], glyph: "\uE8FD", addedInVersion: "26.11.17", availability: new Availability { Builds = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-show-user-info", "Account name and picture on Start", "Shows your account name and profile picture in the Start menu.", "Layout", "start-menu", section: "customize", order: 100, preference: true, targets: [new RegTarget("HideUserInformation", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "HideUserInformation", RegistryValueType.DWord)], states: [St("on", "On", set: [("HideUserInformation", Of(0).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("HideUserInformation", Of(1))], fallback: true)], glyph: "\uE77B", addedInVersion: "26.11.17", availability: new Availability { Builds = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }, apply: new ApplyBehavior { Restart = new RestartProcess("StartMenuExperienceHost") }),
        S("start-show-recently-added-apps", "Recently added apps", "Displays apps you installed recently at the top of the Start menu's all-apps list.", "Start menu settings", "start-menu", section: "customize", order: 110, targets: [new RegTarget("ShowRecentList", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "ShowRecentList", RegistryValueType.DWord)], states: [St("on", "On", set: [("ShowRecentList", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("ShowRecentList", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE710", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("start-show-frequent-list", "Most used apps on Start", "Displays the apps you launch most often at the top of the Start menu for quick access.", "Start menu settings", "start-menu", section: "customize", order: 120, targets: [new RegTarget("ShowFrequentList", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "ShowFrequentList", RegistryValueType.DWord)], states: [St("on", "On", set: [("ShowFrequentList", Of(1))]),
                St("off", "Off", set: [("ShowFrequentList", Of(0).OrAbsent())], roles: [Rec, Def], fallback: true)], glyph: "\uE71D", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: ApplyBehavior.None),
        S("start-track-progs", "Most used apps (Windows 10)", "Windows 10: displays your frequently launched applications at the top of the Start app list.", "Start menu settings", "start-menu", section: "customize", order: 130, targets: [new RegTarget("Start_TrackProgs", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_TrackProgs", RegistryValueType.DWord)], states: [St("on", "On", set: [("Start_TrackProgs", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("Start_TrackProgs", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE71D", availability: new Availability { Builds = [BuildRange.Windows10] }, apply: ApplyBehavior.None),
        S("start-show-suggestions", "Start menu suggestions (Windows 10)", "Windows 10: shows app suggestions and promotional content from the Microsoft Store in the Start menu.", "Start menu settings", "start-menu", section: "customize", order: 140, targets: [new RegTarget("SubscribedContent-338388Enabled", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\ContentDeliveryManager"], "SubscribedContent-338388Enabled", RegistryValueType.DWord)], states: [St("on", "On", set: [("SubscribedContent-338388Enabled", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("SubscribedContent-338388Enabled", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE82F", availability: new Availability { Builds = [BuildRange.Windows10] }, apply: ApplyBehavior.None),
        S("start-show-recommended-files", "Recommended files and recent items", "Shows recently opened documents and files in the Recommended section of the Start menu. Requires the Recommended section to be visible.", "Start menu settings", "start-menu", section: "customize", order: 150, targets: [new RegTarget("Start_TrackDocs", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_TrackDocs", RegistryValueType.DWord) { AppliesTo = [BuildRange.AtMost(26100), BuildRange.Between(26101, 26200), BuildRange.Between(26201, 26299)] }, new RegTarget("ShowSuggestedFiles", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Start"], "ShowSuggestedFiles", RegistryValueType.DWord) { AppliesTo = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }], states: [St("on", "On", set: [("Start_TrackDocs", Of(1).OrAbsent()), ("ShowSuggestedFiles", Of(1).OrAbsent())], roles: [Def], links: [new Link("start-recommended-section", LinkKind.Requires, "show")]),
                St("off", "Off", set: [("Start_TrackDocs", Of(0)), ("ShowSuggestedFiles", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE8A5", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("start-jump-list-recent-items", "Recent items in jump lists", "Lists files you opened recently in taskbar jump lists and in File Explorer's recent items.", "Start menu settings", "start-menu", section: "customize", order: 160, targets: [new RegTarget("Start_TrackDocs", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_TrackDocs", RegistryValueType.DWord)], states: [St("on", "On", set: [("Start_TrackDocs", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("Start_TrackDocs", Of(0))], fallback: true)], glyph: "\uE7C4", addedInVersion: "26.11.17", availability: new Availability { Builds = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }, apply: ApplyBehavior.None),
        S("start-menu-recommendations", "Tips, shortcuts and new app suggestions", "Shows personalised Windows suggestions in the Recommended section, including tips, app shortcuts and Microsoft Store apps.", "Start menu settings", "start-menu", section: "customize", order: 170, targets: [new RegTarget("Start_IrisRecommendations", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_IrisRecommendations", RegistryValueType.DWord)], states: [St("on", "On", set: [("Start_IrisRecommendations", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("Start_IrisRecommendations", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE945", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: ApplyBehavior.None),
        S("start-show-account-notifications", "Account notifications on Start", "Shows notifications about Microsoft account sign-in, sync status and account-related suggestions.", "Start menu settings", "start-menu", section: "customize", order: 180, targets: [new RegTarget("Start_AccountNotifications", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_AccountNotifications", RegistryValueType.DWord)], states: [St("on", "On", set: [("Start_AccountNotifications", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("Start_AccountNotifications", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE7BA", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: ApplyBehavior.None),
        S("start-disable-bing-search-results", "Web results in Start search", "Shows web results from Bing alongside local files and apps when searching in the Start menu.", "Start menu settings", "start-menu", section: "customize", order: 190, targets: [new RegTarget("DisableSearchBoxSuggestions", ["HKEY_CURRENT_USER\\Software\\Policies\\Microsoft\\Windows\\Explorer", "HKEY_LOCAL_MACHINE\\Software\\Policies\\Microsoft\\Windows\\Explorer"], "DisableSearchBoxSuggestions", RegistryValueType.DWord) { IsGroupPolicy = true }, new RegTarget("BingSearchEnabled", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Search"], "BingSearchEnabled", RegistryValueType.DWord), new RegTarget("IsWebSuggestionsEnabled", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\SearchSettings"], "IsWebSuggestionsEnabled", RegistryValueType.DWord) { AppliesTo = [BuildRange.Between(26100, 26100), BuildRange.Between(26200, 26200), BuildRange.AtLeast(26300)] }], states: [St("on", "On", set: [("DisableSearchBoxSuggestions", Absent), ("BingSearchEnabled", Of(1).OrAbsent()), ("IsWebSuggestionsEnabled", Of(1).OrAbsent())], roles: [Def]),
                St("off", "Off", set: [("DisableSearchBoxSuggestions", Of(1)), ("BingSearchEnabled", Of(0)), ("IsWebSuggestionsEnabled", Of(0))], roles: [Rec], fallback: true)], glyph: "\uE721", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("start-shut-down-dialog-default", "Default choice in the Alt+F4 dialog", "Chooses which action is preselected when the classic Shut Down Windows dialog opens after pressing Alt+F4 on the desktop.", "Start menu settings", "start-menu", section: "customize", order: 200, preference: true, targets: [new RegTarget("Start_PowerButtonAction", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Advanced"], "Start_PowerButtonAction", RegistryValueType.DWord)], states: [St("shut-down", "Shut down", set: [("Start_PowerButtonAction", Of(2).OrAbsent())], roles: [Def]),
                St("restart", "Restart", set: [("Start_PowerButtonAction", Of(4))]),
                St("sleep", "Sleep", set: [("Start_PowerButtonAction", Of(16))]),
                St("sign-out", "Sign out", set: [("Start_PowerButtonAction", Of(1))]),
                St("switch-user", "Switch user", set: [("Start_PowerButtonAction", Of(256))])], glyph: "\uE7E8", addedInVersion: "26.10.02", availability: Availability.Everywhere, apply: ApplyBehavior.None)
    ];
}
