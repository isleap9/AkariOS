using static AkariOS.Catalog.Catalog.H;
using static AkariOS.Core.Settings.StateValue;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog.Customize;

/// <summary>Safe selection, script-backed and action settings imported from the AkariOS catalogue. No recommended or default roles.</summary>
internal static class AkariSafeCustomizeSpecialsCatalog
{
    public static IReadOnlyList<Setting> All { get; } =
    [
        S("input-background-polling-uncapped", "Background mouse polling cap", "Windows 11 limits raw mouse input for background windows to 125 Hz. Remove that cap for smoother mouse input, or lower it to 50 Hz to save a little CPU.", "Mouse", "input", section: "customize", order: 2070,
            targets: [new RegTarget("ThrottleEnabled", ["HKEY_CURRENT_USER\\Control Panel\\Mouse"], "RawMouseThrottleEnabled", RegistryValueType.DWord),
                new RegTarget("ThrottleDuration", ["HKEY_CURRENT_USER\\Control Panel\\Mouse"], "RawMouseThrottleDuration", RegistryValueType.DWord)],
            states: [St("uncapped", "No cap", set: [("ThrottleEnabled", Of(0)), ("ThrottleDuration", Absent)]),
                St("50-hz", "Capped at 50 Hz", set: [("ThrottleEnabled", Of(1)), ("ThrottleDuration", Of(20))]),
                St("default", "Capped at 125 Hz", set: [("ThrottleEnabled", Absent), ("ThrottleDuration", Absent)], fallback: true)], glyph: "\uE962", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: ApplyBehavior.None),
        S("taskbar-quick-settings-unpin", "Fewer quick settings tiles", "Unpins Night light, Accessibility, Nearby sharing, Cast and Project from the Quick Settings panel. Pin them back at any time with the panel's Edit button.", "Quick settings", "taskbar", section: "customize", order: 2100,
            targets: [new RegTarget("BlueLight", ["HKEY_CURRENT_USER\\Control Panel\\Quick Actions\\Control Center\\Unpinned"], "Microsoft.QuickAction.BlueLightReduction", RegistryValueType.Binary),
                new RegTarget("Accessibility", ["HKEY_CURRENT_USER\\Control Panel\\Quick Actions\\Control Center\\Unpinned"], "Microsoft.QuickAction.Accessibility", RegistryValueType.Binary),
                new RegTarget("NearShare", ["HKEY_CURRENT_USER\\Control Panel\\Quick Actions\\Control Center\\Unpinned"], "Microsoft.QuickAction.NearShare", RegistryValueType.Binary),
                new RegTarget("Cast", ["HKEY_CURRENT_USER\\Control Panel\\Quick Actions\\Control Center\\Unpinned"], "Microsoft.QuickAction.Cast", RegistryValueType.Binary),
                new RegTarget("Project", ["HKEY_CURRENT_USER\\Control Panel\\Quick Actions\\Control Center\\Unpinned"], "Microsoft.QuickAction.ProjectL2", RegistryValueType.Binary)],
            states: [St("on", "On", set: [("BlueLight", Of(Array.Empty<byte>())), ("Accessibility", Of(Array.Empty<byte>())), ("NearShare", Of(Array.Empty<byte>())), ("Cast", Of(Array.Empty<byte>())), ("Project", Of(Array.Empty<byte>()))]),
                St("off", "Off", set: [("BlueLight", Absent), ("Accessibility", Absent), ("NearShare", Absent), ("Cast", Absent), ("Project", Absent)], fallback: true)], glyph: "\uE7C4", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: new ApplyBehavior { Restart = new RestartProcess("Explorer") }),
        S("region-clock-24h", "24-hour clock", "Shows the taskbar clock and Explorer dates in 24-hour form, such as 18:42. Turning it off restores the current region's own time patterns.", "Clock", "time-region-language", section: "customize", order: 2010,
            targets: [new RegTarget("ShortTime", ["HKEY_CURRENT_USER\\Control Panel\\International"], "sShortTime", RegistryValueType.String),
                new RegTarget("TimeFormat", ["HKEY_CURRENT_USER\\Control Panel\\International"], "sTimeFormat", RegistryValueType.String),
                new RegTarget("TimeStyle", ["HKEY_CURRENT_USER\\Control Panel\\International"], "iTime", RegistryValueType.String)],
            states: [St("on", "On", set: [("ShortTime", Of("HH:mm")), ("TimeFormat", Of("HH:mm:ss")), ("TimeStyle", Of("1"))]),
                St("off", "Off", set: [("ShortTime", Absent), ("TimeFormat", Absent), ("TimeStyle", Absent)], fallback: true, effects: [new ScriptEffect(@"
$k = 'Registry::HKEY_CURRENT_USER\Control Panel\International'
$name = (Get-ItemProperty -LiteralPath $k -Name LocaleName -ErrorAction SilentlyContinue).LocaleName
if ($name) {
    try {
        $c = [Globalization.CultureInfo]::new([string]$name)
        Set-ItemProperty -LiteralPath $k -Name sShortTime -Value $c.DateTimeFormat.ShortTimePattern
        Set-ItemProperty -LiteralPath $k -Name sTimeFormat -Value $c.DateTimeFormat.LongTimePattern
        Set-ItemProperty -LiteralPath $k -Name iTime -Value '1'
    } catch { }
}
")])], glyph: "\uE823", availability: Availability.Everywhere, apply: new ApplyBehavior { Restart = new RestartProcess("Explorer") }),
        S("theme-black-accent", "Black accent color", "Sets a near-black accent colour on Start, the taskbar and window title bars instead of the default blue. Turning it off restores the stock Windows accent palette.", "Accent colour", "windows-theme", section: "customize", order: 145,
            targets: [new RegTarget("ColorPrevalence", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize"], "ColorPrevalence", RegistryValueType.DWord),
                new RegTarget("AccentPalette", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Accent"], "AccentPalette", RegistryValueType.Binary),
                new RegTarget("StartColorMenu", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Accent"], "StartColorMenu", RegistryValueType.DWord),
                new RegTarget("AccentColorMenu", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Accent"], "AccentColorMenu", RegistryValueType.DWord),
                new RegTarget("EnableWindowColorization", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\DWM"], "EnableWindowColorization", RegistryValueType.DWord),
                new RegTarget("AccentColor", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\DWM"], "AccentColor", RegistryValueType.DWord),
                new RegTarget("ColorizationColor", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\DWM"], "ColorizationColor", RegistryValueType.DWord),
                new RegTarget("ColorizationAfterglow", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\DWM"], "ColorizationAfterglow", RegistryValueType.DWord)],
            states: [St("on", "On", set: [
                    ("ColorPrevalence", Of(1)),
                    ("AccentPalette", Of(new byte[] { 0x64, 0x64, 0x64, 0, 0x6b, 0x6b, 0x6b, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 })),
                    ("StartColorMenu", Of(-4167936)),
                    ("AccentColorMenu", Of(-2852864)),
                    ("EnableWindowColorization", Of(1)),
                    ("AccentColor", Of(-15132391)),
                    ("ColorizationColor", Of(-1004988135)),
                    ("ColorizationAfterglow", Of(-1004988135))]),
                St("off", "Off", set: [
                    ("ColorPrevalence", Of(0).OrAbsent()),
                    ("AccentPalette", Of(new byte[] { 0x99, 0xeb, 0xff, 0, 0x4c, 0xc2, 0xff, 0, 0x00, 0x91, 0xf8, 0, 0x00, 0x78, 0xd4, 0, 0x00, 0x67, 0xc0, 0, 0x00, 0x3e, 0x92, 0, 0x00, 0x1a, 0x68, 0, 0xf7, 0x63, 0x0c, 0 }).OrAbsent()),
                    ("StartColorMenu", Of(-4167936).OrAbsent()),
                    ("AccentColorMenu", Of(-2852864).OrAbsent()),
                    ("EnableWindowColorization", Of(0).OrAbsent()),
                    ("AccentColor", Of(-2852864).OrAbsent()),
                    ("ColorizationColor", Of(-1006602028).OrAbsent()),
                    ("ColorizationAfterglow", Of(-1006602028).OrAbsent())])], glyph: "\uE790", availability: Availability.Everywhere, apply: new ApplyBehavior { Restart = new RestartProcess("Explorer") }),
        S("theme-black-lock-screen", "Black lock screen", "Creates a plain black image and sets it as the lock screen and sign-in background, replacing Windows Spotlight pictures. Turning it off removes the image and the policy values.", "Lock screen", "windows-theme", section: "customize", order: 150,
            targets: [new RegTarget("ImagePath", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\PersonalizationCSP"], "LockScreenImagePath", RegistryValueType.String),
                new RegTarget("ImageStatus", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\PersonalizationCSP"], "LockScreenImageStatus", RegistryValueType.DWord)],
            states: [St("on", "On", set: [("ImagePath", Of("C:\\Windows\\Black.jpg")), ("ImageStatus", Of(1))], effects: [new ScriptEffect(@"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$size = [System.Windows.Forms.SystemInformation]::PrimaryMonitorSize
$file = Join-Path $env:SystemRoot 'Black.jpg'
$bmp = New-Object System.Drawing.Bitmap $size.Width, $size.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
try { $g.Clear([System.Drawing.Color]::Black) } finally { $g.Dispose() }
try { $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Jpeg) } finally { $bmp.Dispose() }
")]),
                St("off", "Off", set: [("ImagePath", Absent), ("ImageStatus", Absent)], fallback: true, effects: [new ScriptEffect(@"
Remove-Item (Join-Path $env:SystemRoot 'Black.jpg') -Force -ErrorAction SilentlyContinue
")])], glyph: "\uE72E", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("theme-black-wallpaper", "Black wallpaper", "Generates a plain black image sized to the main screen and uses it as the desktop background. Turning it off restores Windows' default wallpaper and removes the generated image.", "Desktop", "windows-theme", section: "customize", order: 160,
            targets: [new RegTarget("BackgroundType", ["HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\Wallpapers"], "BackgroundType", RegistryValueType.DWord),
                new RegTarget("Wallpaper", ["HKEY_CURRENT_USER\\Control Panel\\Desktop"], "Wallpaper", RegistryValueType.String),
                new RegTarget("WallpaperStyle", ["HKEY_CURRENT_USER\\Control Panel\\Desktop"], "WallpaperStyle", RegistryValueType.String),
                new RegTarget("TileWallpaper", ["HKEY_CURRENT_USER\\Control Panel\\Desktop"], "TileWallpaper", RegistryValueType.String)],
            states: [St("on", "On", set: [("BackgroundType", Of(0)), ("Wallpaper", Of("C:\\Windows\\Web\\AkariOSBlack\\black.jpg")), ("WallpaperStyle", Of("10")), ("TileWallpaper", Of("0"))], effects: [new ScriptEffect(@"
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$dir = Join-Path $env:SystemRoot 'Web\AkariOSBlack'
New-Item -ItemType Directory -Path $dir -Force | Out-Null
$file = Join-Path $dir 'black.jpg'
$size = [System.Windows.Forms.SystemInformation]::PrimaryMonitorSize
$bmp = New-Object System.Drawing.Bitmap $size.Width, $size.Height
$g = [System.Drawing.Graphics]::FromImage($bmp)
try { $g.Clear([System.Drawing.Color]::Black) } finally { $g.Dispose() }
try { $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Jpeg) } finally { $bmp.Dispose() }
if (-not ('AkariOSWallpaper' -as [type])) { Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public class AkariOSWallpaper { [DllImport(""user32.dll"", CharSet = CharSet.Unicode)] public static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni); }' }
[void][AkariOSWallpaper]::SystemParametersInfo(20, 0, $file, 2)
")]),
                St("off", "Off", set: [("BackgroundType", Of(0)), ("Wallpaper", Of("C:\\Windows\\Web\\Wallpaper\\Windows\\img0.jpg")), ("WallpaperStyle", Of("10")), ("TileWallpaper", Of("0"))], fallback: true, effects: [new ScriptEffect(@"
$img0 = Join-Path $env:SystemRoot 'Web\Wallpaper\Windows\img0.jpg'
if (-not ('AkariOSWallpaper' -as [type])) { Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public class AkariOSWallpaper { [DllImport(""user32.dll"", CharSet = CharSet.Unicode)] public static extern int SystemParametersInfo(int uAction, int uParam, string lpvParam, int fuWinIni); }' }
[void][AkariOSWallpaper]::SystemParametersInfo(20, 0, $img0, 2)
Remove-Item (Join-Path $env:SystemRoot 'Web\AkariOSBlack') -Recurse -Force -ErrorAction SilentlyContinue
")])], glyph: "\uE790", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("input-open-pointer-options", "Mouse pointer options", "Opens the classic Mouse Properties dialog on the Pointer Options tab, where pointer speed and Enhance pointer precision can be changed.", "Mouse", "input", section: "customize", order: 2080,
            states: [], glyph: "\uE962", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'control.exe' -ArgumentList 'main.cpl ,2'")], apply: ApplyBehavior.None),
        S("system-open-date-time", "Date, language, region and time", "Opens Settings to Time & language > Date & time, where the clock, time zone and automatic time options live.", "Settings shortcuts", "system", section: "customize", order: 2140,
            states: [], glyph: "\uE774", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'ms-settings:dateandtime'")], apply: ApplyBehavior.None),
        S("system-open-display-scaling", "Advanced display scaling", "Opens Settings to Display > Advanced display, where custom scaling and refresh rate can be changed.", "Settings shortcuts", "system", section: "customize", order: 2150,
            states: [], glyph: "\uE7C4", availability: Availability.Everywhere, effects: [new ScriptEffect("Start-Process 'ms-settings:display-advanced'")], apply: ApplyBehavior.None),
        S("start-folder-shortcuts", "Start folder shortcuts", "Adds shortcuts for both Start menu folders, both Startup folders and the Recycle Bin to All apps, making them quick to open and tidy.", "Start menu", "start-menu", section: "customize", order: 2020,
            states: [], glyph: "\uE80F", availability: Availability.Everywhere, effects: [new ScriptEffect(@"
$programs = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs'
$mine = [Environment]::GetFolderPath('Programs')
$links = [ordered]@{
    'Start Menu Shortcuts 1' = $programs
    'Start Menu Shortcuts 2' = $mine
    'Startup Programs 1' = (Join-Path $mine 'Startup')
    'Startup Programs 2' = (Join-Path $programs 'StartUp')
    'Recycle Bin' = '::{645ff040-5081-101b-9f08-00aa002f954e}'
}
$shell = New-Object -ComObject WScript.Shell
foreach ($n in $links.Keys) {
    $s = $shell.CreateShortcut((Join-Path $programs ($n + '.lnk')))
    $s.TargetPath = $links[$n]
    $s.Save()
}
")], apply: ApplyBehavior.None),
    ];
}
