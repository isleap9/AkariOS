using static AkariOS.Catalog.Catalog.H;
using static AkariOS.Core.Settings.StateValue;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog.Optimize;

/// <summary>Safe script-backed and action settings imported from the AkariOS catalogue. No recommended or default roles.</summary>
internal static class AkariSafeOptimizeSpecialsCatalog
{
    public static IReadOnlyList<Setting> All { get; } =
    [
        S("power-mode-best-performance", "Power mode: best performance", "Sets the Windows 11 power mode to Best performance. It only changes behaviour while the Balanced power plan is active; the Ultimate Performance plan already decides.", "Power mode", "power", section: "optimize", order: 540,
            targets: [new RegTarget("OverlayAc", ["HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Control\\Power\\User\\PowerSchemes"], "ActiveOverlayAcPowerScheme", RegistryValueType.String),
                new RegTarget("OverlayDc", ["HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Control\\Power\\User\\PowerSchemes"], "ActiveOverlayDcPowerScheme", RegistryValueType.String)],
            states: [St("on", "On", set: [("OverlayAc", Of("ded574b5-45a0-4f42-8737-46345c09c238")), ("OverlayDc", Of("ded574b5-45a0-4f42-8737-46345c09c238"))], effects: [new ScriptEffect(@"& ""$env:SystemRoot\System32\powercfg.exe"" /overlaysetactive OVERLAY_SCHEME_MAX")]),
                St("off", "Off", set: [("OverlayAc", Of("00000000-0000-0000-0000-000000000000").OrAbsent()), ("OverlayDc", Of("00000000-0000-0000-0000-000000000000").OrAbsent())], fallback: true, effects: [new ScriptEffect(@"& ""$env:SystemRoot\System32\powercfg.exe"" /overlaysetactive OVERLAY_SCHEME_NONE")])],
            glyph: "\uE945", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: ApplyBehavior.None),
        S("sound-open-classic-panel", "Classic Sound panel", "Opens the classic Sound control panel, with playback and recording devices, audio formats, exclusive mode and communications settings.", "Sound", "sound", section: "optimize", order: 2020,
            states: [], glyph: "\uE767", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'mmsys.cpl'")], apply: ApplyBehavior.None),
        S("security-open-core-isolation", "Core isolation and System Information", "Opens Windows Security on the Core isolation page and launches System Information, where virtualization-based security can be checked.", "Security", "privacy", section: "optimize", order: 2070,
            states: [], glyph: "\uE72E", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'msinfo32'; Start-Process 'windowsdefender://coreisolation/'")], apply: ApplyBehavior.None),
        S("performance-clean-temp", "Clean temporary files", "Empties the current user and Windows temporary folders, removes the Windows Update download cache, Windows.old, PerfLogs and crash logs, then runs Disk Cleanup. Files in use are skipped.", "Storage", "gaming-performance", section: "optimize", order: 2080,
            states: [], glyph: "\uE74D", availability: Availability.Everywhere, effects: [new ScriptEffect(@"
Remove-Item (Join-Path $env:TEMP '*') -Recurse -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:SystemRoot 'Temp\*') -Recurse -Force -ErrorAction SilentlyContinue
foreach ($p in 'DumpStack.log', 'Output.txt', 'PerfLogs', 'Windows.old') {
    Remove-Item (Join-Path $env:SystemDrive $p) -Recurse -Force -ErrorAction SilentlyContinue
}
Stop-Service -Name wuauserv -Force -ErrorAction SilentlyContinue
Remove-Item (Join-Path $env:SystemRoot 'SoftwareDistribution\*') -Recurse -Force -ErrorAction SilentlyContinue
Start-Process 'cleanmgr.exe' -ArgumentList ('/autoclean /d ' + $env:SystemDrive) -Wait -ErrorAction SilentlyContinue
")], apply: ApplyBehavior.None),
        S("performance-open-startup-apps", "Startup apps (Settings)", "Opens Settings to Apps > Startup, where apps that start at sign-in can be turned off.", "Startup", "gaming-performance", section: "optimize", order: 2060,
            states: [], glyph: "\uE770", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'ms-settings:startupapps'")], apply: ApplyBehavior.None),
        S("performance-open-startup-taskmgr", "Startup apps (Task Manager)", "Opens Task Manager on the Startup apps tab, which also shows each startup app's impact.", "Startup", "gaming-performance", section: "optimize", order: 2070,
            states: [], glyph: "\uE9D9", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'taskmgr.exe' -ArgumentList '/0','/startup'")], apply: ApplyBehavior.None),
        S("notifications-priority-list-empty", "Empty the priority notifications list", "Clears the priority-only Do not disturb profile so no app is allowed through while priority-only notifications are active.", "Priority notifications", "notifications", section: "optimize", order: 2040,
            states: [], glyph: "\uEA8F", availability: Availability.Everywhere, effects: [new ScriptEffect("""
$cur = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current'
$guids = @(Get-ChildItem -LiteralPath $cur -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -match '^\{[a-f0-9-]+\}\$' } | ForEach-Object { ($_.PSChildName -split '\$')[0] } | Select-Object -Unique)
if (-not $guids.Count) { return }
$data = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('IkRhdGEiPWhleCgzKTo0Myw0MiwwMSwwMCwwQSwwMiwwMSwwMCwyQSwwNixERixCOCxCNCxDQywwNiwyQSwyQiwwRSxEMCwwMyxcDQogIDQzLDQyLDAxLDAwLEMyLDBBLDAxLENELDE0LDA2LDAyLDA1LDAwLDAwLDAxLDAxLDAyLDAwLDAzLDAxLDA0LDAwLENDLDMyLDEyLFwNCiAgMDUsMjgsNEQsMDAsNjksMDAsNjMsMDAsNzIsMDAsNkYsMDAsNzMsMDAsNkYsMDAsNjYsMDAsNzQsMDAsMkUsMDAsNTMsMDAsNjMsXA0KICAwMCw3MiwwMCw2NSwwMCw2NSwwMCw2RSwwMCw1MywwMCw2QiwwMCw2NSwwMCw3NCwwMCw2MywwMCw2OCwwMCw1RiwwMCwzOCwwMCxcDQogIDc3LDAwLDY1LDAwLDZCLDAwLDc5LDAwLDYyLDAwLDMzLDAwLDY0LDAwLDM4LDAwLDYyLDAwLDYyLDAwLDc3LDAwLDY1LDAwLDIxLFwNCiAgMDAsNDEsMDAsNzAsMDAsNzAsMDAsMjksNEQsMDAsNjksMDAsNjMsMDAsNzIsMDAsNkYsMDAsNzMsMDAsNkYsMDAsNjYsMDAsNzQsXA0KICAwMCwyRSwwMCw1NywwMCw2OSwwMCw2RSwwMCw2NCwwMCw2RiwwMCw3NywwMCw3MywwMCw0MSwwMCw2QywwMCw2MSwwMCw3MiwwMCxcDQogIDZELDAwLDczLDAwLDVGLDAwLDM4LDAwLDc3LDAwLDY1LDAwLDZCLDAwLDc5LDAwLDYyLDAwLDMzLDAwLDY0LDAwLDM4LDAwLDYyLFwNCiAgMDAsNjIsMDAsNzcsMDAsNjUsMDAsMjEsMDAsNDEsMDAsNzAsMDAsNzAsMDAsMzEsNEQsMDAsNjksMDAsNjMsMDAsNzIsMDAsNkYsXA0KICAwMCw3MywwMCw2RiwwMCw2NiwwMCw3NCwwMCwyRSwwMCw1OCwwMCw2MiwwMCw2RiwwMCw3OCwwMCw0MSwwMCw3MCwwMCw3MCwwMCxcDQogIDVGLDAwLDM4LDAwLDc3LDAwLDY1LDAwLDZCLDAwLDc5LDAwLDYyLDAwLDMzLDAwLDY0LDAwLDM4LDAwLDYyLDAwLDYyLDAwLDc3LFwNCiAgMDAsNjUsMDAsMjEsMDAsNEQsMDAsNjksMDAsNjMsMDAsNzIsMDAsNkYsMDAsNzMsMDAsNkYsMDAsNjYsMDAsNzQsMDAsMkUsMDAsXA0KICA1OCwwMCw2MiwwMCw2RiwwMCw3OCwwMCw0MSwwMCw3MCwwMCw3MCwwMCwyRCw0RCwwMCw2OSwwMCw2MywwMCw3MiwwMCw2RiwwMCxcDQogIDczLDAwLDZGLDAwLDY2LDAwLDc0LDAwLDJFLDAwLDU4LDAwLDYyLDAwLDZGLDAwLDc4LDAwLDQ3LDAwLDYxLDAwLDZELDAwLDY5LFwNCiAgMDAsNkUsMDAsNjcsMDAsNEYsMDAsNzYsMDAsNjUsMDAsNzIsMDAsNkMsMDAsNjEsMDAsNzksMDAsNUYsMDAsMzgsMDAsNzcsMDAsXA0KICA2NSwwMCw2QiwwMCw3OSwwMCw2MiwwMCwzMywwMCw2NCwwMCwzOCwwMCw2MiwwMCw2MiwwMCw3NywwMCw2NSwwMCwyMSwwMCw0MSxcDQogIDAwLDcwLDAwLDcwLDAwLDI5LDU3LDAwLDY5LDAwLDZFLDAwLDY0LDAwLDZGLDAwLDc3LDAwLDczLDAwLDJFLDAwLDUzLDAwLDc5LFwNCiAgMDAsNzMsMDAsNzQsMDAsNjUsMDAsNkQsMDAsMkUsMDAsNEUsMDAsNjUsMDAsNjEsMDAsNzIsMDAsNTMsMDAsNjgsMDAsNjEsMDAsXA0KICA3MiwwMCw2NSwwMCw0NSwwMCw3OCwwMCw3MCwwMCw2NSwwMCw3MiwwMCw2OSwwMCw2NSwwMCw2RSwwMCw2MywwMCw2NSwwMCw1MixcDQogIDAwLDY1LDAwLDYzLDAwLDY1LDAwLDY5LDAwLDc2LDAwLDY1LDAwLDAwLDAwLDAwLDAwDQo='))
$text = "Windows Registry Editor Version 5.00`r`n"
foreach ($g in $guids) {
    $text += "`r`n[HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\CloudStore\Store\DefaultAccount\Current\$g`$windows.data.donotdisturb.quiethoursprofile`$quiethoursprofilelist\windows.data.donotdisturb.quiethoursprofile`$microsoft.quiethoursprofile.priorityonly]`r`n" + $data
}
$tmp = [IO.Path]::GetTempFileName()
try {
    [IO.File]::WriteAllText($tmp, $text, [Text.Encoding]::Unicode)
    & reg.exe import $tmp | Out-Null
} finally {
    Remove-Item -LiteralPath $tmp -Force -ErrorAction SilentlyContinue
}
""")], apply: ApplyBehavior.None),
        S("graphics-open-display", "Resolution and refresh rate", "Opens Settings to Display, where each monitor's resolution and refresh rate can be set.", "Display", "gaming-performance", section: "optimize", order: 2090,
            states: [], glyph: "\uE7F4", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'ms-settings:display'")], apply: ApplyBehavior.None),
    ];
}
