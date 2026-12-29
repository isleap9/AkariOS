using static AkariOS.Catalog.Catalog.H;
using static AkariOS.Core.Settings.StateValue;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog.Customize;

/// <summary>Safe context-menu entries imported from the AkariOS catalogue. No recommended or default roles.</summary>
internal static class AkariSafeContextMenuCatalog
{
    public static IReadOnlyList<Setting> All { get; } =
    [
        S("context-add-cab-install", "Add Install to the .cab menu", "Right-clicking an update package (.cab) shows Install, which adds it to Windows with DISM as administrator.", "File types", "context-menu", section: "customize", order: 2010, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\CABFolder\\Shell\\runas"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\CABFolder\Shell\runas]
""MUIVerb""=""@shell32.dll,-10210""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\CABFolder\Shell\runas\Command]
@=""cmd /c DISM.exe /Online /Add-Package /PackagePath:\""%1\"" /NoRestart & pause""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\CABFolder\Shell\runas]
")])], glyph: "\uE712", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-empty-recycle-bin", "Add Empty Recycle Bin to the desktop menu", "Right-clicking the desktop shows Empty Recycle Bin (greyed out while it is empty).", "Desktop menu", "context-menu", section: "customize", order: 2020, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\DesktopBackground\\Shell\\EmptyRecycleBin"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\EmptyRecycleBin]
""MUIVerb""=""@shell32.dll,-10564""
""Icon""=""imageres.dll,-54""
""CommandStateHandler""=""{c9298eef-69dd-4cdd-b153-bdbc38486781}""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\EmptyRecycleBin\command]
""DelegateExecute""=""{48527bb3-e8de-450b-8910-8c4099cb8624}""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\EmptyRecycleBin]
")])], glyph: "\uE712", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-msi-extract", "Add Extract to the .msi menu", "Right-clicking an installer (.msi) shows Extract, which unpacks its files into a folder next to it without installing.", "File types", "context-menu", section: "customize", order: 2030, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Msi.Package\\shell\\Extract"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Msi.Package\shell\Extract]
""MUIVerb""=""@shell32.dll,-37514""
""Icon""=""%SystemRoot%\\System32\\shell32.dll,-16817""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Msi.Package\shell\Extract\Command]
@=""msiexec.exe /a \""%1\"" /qb TARGETDIR=\""%1 extracted\""""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Msi.Package\shell\Extract]
")])], glyph: "\uE712", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-new-files", "Add batch, PowerShell and registry files to New", "The New menu (right-click a folder background) can make an empty .bat, .ps1 or .reg file.", "New menu", "context-menu", section: "customize", order: 2040, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\.bat\\ShellNew"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\.bat\ShellNew]
""ItemName""=hex(2):40,00,43,00,3a,00,5c,00,57,00,69,00,6e,00,64,00,6f,00,77,00,73,00,5c,00,53,00,79,00,73,00,74,00,65,00,6d,00,33,00,32,00,5c,00,61,00,63,00,70,00,70,00,61,00,67,00,65,00,2e,00,64,00,6c,00,6c,00,2c,00,2d,00,36,00,30,00,30,00,32,00,00,00
""NullFile""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\.ps1\ShellNew]
""ItemName""=hex(2):40,00,22,00,43,00,3a,00,5c,00,57,00,69,00,6e,00,64,00,6f,00,77,00,73,00,5c,00,73,00,79,00,73,00,74,00,65,00,6d,00,33,00,32,00,5c,00,77,00,69,00,6e,00,64,00,6f,00,77,00,73,00,70,00,6f,00,77,00,65,00,72,00,73,00,68,00,65,00,6c,00,6c,00,5c,00,76,00,31,00,2e,00,30,00,5c,00,70,00,6f,00,77,00,65,00,72,00,73,00,68,00,65,00,6c,00,6c,00,2e,00,65,00,78,00,65,00,22,00,2c,00,2d,00,31,00,30,00,33,00,00,00
""NullFile""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\.reg\ShellNew]
""ItemName""=hex(2):40,00,43,00,3a,00,5c,00,57,00,69,00,6e,00,64,00,6f,00,77,00,73,00,5c,00,72,00,65,00,67,00,65,00,64,00,69,00,74,00,2e,00,65,00,78,00,65,00,2c,00,2d,00,33,00,30,00,39,00,00,00
""NullFile""=""""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\.bat\ShellNew]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\.ps1\ShellNew]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\.reg\ShellNew]
")])], glyph: "\uE712", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-powershell-cmd", "Add elevated Command Prompt and PowerShell to folders", "Right-clicking a folder, a folder background, a drive or a library shows Command Prompt (Administrator) and Windows PowerShell (Run as Administrator), opened in that folder.", "Folders and drives", "context-menu", section: "customize", order: 2050, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\background\\shell\\OpenElevatedCmd"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\background\shell\OpenElevatedCmd]
@=""Command Prompt (Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""cmd.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\background\shell\OpenElevatedCmd\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/k,pushd,%V' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\background\shell\OpenElevatedPS]
@=""Windows PowerShell (Run as Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""PowerShell.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\background\shell\OpenElevatedPS\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/c,pushd %V && powershell' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\OpenElevatedCmd]
@=""Command Prompt (Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""cmd.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\OpenElevatedCmd\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/k,pushd,%V' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\OpenElevatedPS]
@=""Windows PowerShell (Run as Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""PowerShell.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\OpenElevatedPS\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/c,pushd %V && powershell' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\OpenElevatedCmd]
@=""Command Prompt (Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""cmd.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\OpenElevatedCmd\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/k,pushd,%V' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\OpenElevatedPS]
@=""Windows PowerShell (Run as Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""PowerShell.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\OpenElevatedPS\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/c,pushd %V && powershell' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\LibraryFolder\Shell\OpenElevatedCmd]
@=""Command Prompt (Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""cmd.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\LibraryFolder\Shell\OpenElevatedCmd\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/k,pushd,%V' -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\LibraryFolder\Shell\OpenElevatedPS]
@=""Windows PowerShell (Run as Administrator)""
""NoWorkingDirectory""=""""
""NeverDefault""=""""
""Icon""=""PowerShell.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\LibraryFolder\Shell\OpenElevatedPS\command]
@=""PowerShell.exe -windowstyle hidden -Command \""Start-Process cmd.exe -ArgumentList '/s,/c,pushd %V && powershell' -Verb RunAs\""""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\background\shell\OpenElevatedCmd]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\background\shell\OpenElevatedPS]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\OpenElevatedCmd]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\OpenElevatedPS]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\OpenElevatedCmd]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\OpenElevatedPS]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\LibraryFolder\Shell\OpenElevatedCmd]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\LibraryFolder\Shell\OpenElevatedPS]
")])], glyph: "\uE756", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-run-as-admin", "Add Run as administrator to .ps1, .msi and .vbs files", "Right-clicking a PowerShell script, an installer package or a VBScript shows Run as administrator.", "File types", "context-menu", section: "customize", order: 2060, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Microsoft.PowerShellScript.1\\Shell\\runas"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Microsoft.PowerShellScript.1\Shell\runas]
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Microsoft.PowerShellScript.1\Shell\runas\command]
@=hex(2):70,00,6f,00,77,00,65,00,72,00,73,00,68,00,65,00,6c,00,6c,00,2e,00,65,00,78,00,65,00,20,00,22,00,2d,00,43,00,6f,00,6d,00,6d,00,61,00,6e,00,64,00,22,00,20,00,22,00,69,00,66,00,28,00,28,00,47,00,65,00,74,00,2d,00,45,00,78,00,65,00,63,00,75,00,74,00,69,00,6f,00,6e,00,50,00,6f,00,6c,00,69,00,63,00,79,00,20,00,29,00,20,00,2d,00,6e,00,65,00,20,00,27,00,41,00,6c,00,6c,00,53,00,69,00,67,00,6e,00,65,00,64,00,27,00,29,00,20,00,7b,00,20,00,53,00,65,00,74,00,2d,00,45,00,78,00,65,00,63,00,75,00,74,00,69,00,6f,00,6e,00,50,00,6f,00,6c,00,69,00,63,00,79,00,20,00,2d,00,53,00,63,00,6f,00,70,00,65,00,20,00,50,00,72,00,6f,00,63,00,65,00,73,00,73,00,20,00,42,00,79,00,70,00,61,00,73,00,73,00,20,00,7d,00,3b,00,20,00,26,00,20,00,27,00,25,00,31,00,27,00,22,00,00,00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Msi.Package\shell\runas]
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Msi.Package\shell\runas\command]
@=hex(2):22,00,25,00,53,00,79,00,73,00,74,00,65,00,6d,00,52,00,6f,00,6f,00,74,00,25,00,5c,00,53,00,79,00,73,00,74,00,65,00,6d,00,33,00,32,00,5c,00,6d,00,73,00,69,00,65,00,78,00,65,00,63,00,2e,00,65,00,78,00,65,00,22,00,20,00,2f,00,69,00,20,00,22,00,25,00,31,00,22,00,20,00,25,00,2a,00,00,00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBSFile\Shell\runas]
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBSFile\Shell\runas\command]
@=hex(2):22,00,25,00,53,00,79,00,73,00,74,00,65,00,6d,00,52,00,6f,00,6f,00,74,00,25,00,5c,00,53,00,79,00,73,00,74,00,65,00,6d,00,33,00,32,00,5c,00,57,00,53,00,63,00,72,00,69,00,70,00,74,00,2e,00,65,00,78,00,65,00,22,00,20,00,22,00,25,00,31,00,22,00,20,00,25,00,2a,00,00,00
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Microsoft.PowerShellScript.1\Shell\runas]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Msi.Package\shell\runas]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBSFile\Shell\runas]
")])], glyph: "\uE7EF", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-shutdown", "Add Shut down and Restart to the desktop menu", "Right-clicking the desktop shows a Shut Down submenu: shut down or restart, right away or with the usual warning.", "Desktop menu", "context-menu", section: "customize", order: 2070, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\DesktopBackground\\Shell\\ShutDown"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown]
""Position""=""Bottom""
""MUIVerb""=""Shut Down""
""SubCommands""=""""
""Icon""=""shell32.dll,-28""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\001ShutdownInstantly]
""Icon""=""shell32.dll,-28""
""MUIVerb""=""Shut down instantly""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\001ShutdownInstantly\Command]
@=""shutdown -s -f -t 0""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\002ShutdownWarning]
""MUIVerb""=""Shut down with warning""
""Icon""=""shell32.dll,-28""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\002ShutdownWarning\Command]
@=""shutdown -s""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\003RestartInstantly]
""MUIVerb""=""Restart instantly""
""Icon""=""shell32.dll,-16739""
""CommandFlags""=dword:00000020

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\003RestartInstantly\Command]
@=""shutdown -r -f -t 0""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\004RestartWarning]
""Icon""=""shell32.dll,-16739""
""MUIVerb""=""Restart with warning""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown\shell\004RestartWarning\Command]
@=""shutdown -r""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\ShutDown]
")])], glyph: "\uE7E8", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-add-snipping-tool", "Add Snipping Tool to the desktop menu", "Right-clicking the desktop shows a Snipping Tool submenu: take a screen snip or open the Snipping Tool.", "Desktop menu", "context-menu", section: "customize", order: 2080, targets: [new RegTarget("KeyExists", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\DesktopBackground\\Shell\\SnippingTool"], null, RegistryValueType.Key)], states: [St("on", "On", set: [("KeyExists", Exists)], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\SnippingTool]
""MUIVerb""=""@SnippingTool.exe,-101""
""Icon""=""SnippingTool.exe""
""Position""=""Bottom""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\SnippingTool\shell\Screen Snip]
""MUIVerb""=""@SnippingTool.exe,-15052""
""Icon""=""SnippingTool.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\SnippingTool\shell\Screen Snip\Command]
@=""explorer.exe ms-screenclip:""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\SnippingTool\shell\SnippingTool]
""MUIVerb""=""@SnippingTool.exe,-101""
""Icon""=""SnippingTool.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\SnippingTool\shell\SnippingTool\Command]
@=""cmd.exe /c SnippingTool""
")]),
                St("off", "Off", set: [("KeyExists", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\SnippingTool]
")])], glyph: "\uE722", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-remove-display", "Remove Display settings from the desktop menu", "Right-clicking the desktop no longer shows Display settings (Settings > System > Display still opens it).", "Desktop menu", "context-menu", section: "customize", order: 2090, targets: [new RegTarget("Blocked", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\DesktopBackground\\Shell\\Display"], "ProgrammaticAccessOnly", RegistryValueType.String)], states: [St("on", "On", set: [("Blocked", Of(""))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\Display]
""ProgrammaticAccessOnly""=""""
")]),
                St("off", "Off", set: [("Blocked", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\Display]
""ProgrammaticAccessOnly""=-
")])], glyph: "\uE7C4", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-remove-personalize", "Remove Personalize from the desktop menu", "Right-clicking the desktop no longer shows Personalize (Settings > Personalization still opens it).", "Desktop menu", "context-menu", section: "customize", order: 2100, targets: [new RegTarget("Blocked", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\DesktopBackground\\Shell\\Personalize"], "ProgrammaticAccessOnly", RegistryValueType.String)], states: [St("on", "On", set: [("Blocked", Of(""))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\Personalize]
""ProgrammaticAccessOnly""=""""
")]),
                St("off", "Off", set: [("Blocked", Absent)], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\DesktopBackground\Shell\Personalize]
""ProgrammaticAccessOnly""=-
")])], glyph: "\uE790", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-remove-print", "Remove Print from files", "Right-clicking a picture, document, font or script no longer shows Print (apps can still print it).", "File types", "context-menu", section: "customize", order: 2110, targets: [new RegTarget("P0", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\AppX4ztfk9wxr86nxmzzq47px0nh0e58b8fw\\Shell\\Print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P1", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\SystemFileAssociations\\image\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P2", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\batfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P3", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\cmdfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P4", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\docxfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P5", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\fonfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P6", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\htmlfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P7", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\inffile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P8", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\inifile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P9", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\JSEFile\\Shell\\Print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P10", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\otffile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P11", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\pfmfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P12", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\regfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P13", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\rtffile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P14", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\ttcfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P15", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\ttffile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P16", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\txtfile\\shell\\print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P17", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\VBEFile\\Shell\\Print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P18", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\VBSFile\\Shell\\Print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }, new RegTarget("P19", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\WSFFile\\Shell\\Print"], "ProgrammaticAccessOnly", RegistryValueType.String) { ReadOnly = true }], states: [St("off", "Off", set: [("P0", Absent), ("P1", Absent), ("P2", Absent), ("P3", Absent), ("P4", Absent), ("P5", Absent), ("P6", Absent), ("P7", Absent), ("P8", Absent), ("P9", Absent), ("P10", Absent), ("P11", Absent), ("P12", Absent), ("P13", Absent), ("P14", Absent), ("P15", Absent), ("P16", Absent), ("P17", Absent), ("P18", Absent), ("P19", Absent)], fallback: true, effects: [new ScriptEffect(@"$paths = @(
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\AppX4ztfk9wxr86nxmzzq47px0nh0e58b8fw\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\image\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\batfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\cmdfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\docxfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\fonfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\htmlfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\inffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\inifile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\JSEFile\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\otffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\pfmfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\regfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\rtffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\ttcfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\ttffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\txtfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBEFile\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBSFile\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\WSFFile\Shell\Print'
)
foreach ($p in $paths) { if (Test-Path -LiteralPath ('Registry::' + $p)) { Remove-ItemProperty -LiteralPath ('Registry::' + $p) -Name 'ProgrammaticAccessOnly' -ErrorAction SilentlyContinue } }")]),
                St("on", "On", set: [("P0", Of("").OrAbsent()), ("P1", Of("").OrAbsent()), ("P2", Of("").OrAbsent()), ("P3", Of("").OrAbsent()), ("P4", Of("").OrAbsent()), ("P5", Of("").OrAbsent()), ("P6", Of("").OrAbsent()), ("P7", Of("").OrAbsent()), ("P8", Of("").OrAbsent()), ("P9", Of("").OrAbsent()), ("P10", Of("").OrAbsent()), ("P11", Of("").OrAbsent()), ("P12", Of("").OrAbsent()), ("P13", Of("").OrAbsent()), ("P14", Of("").OrAbsent()), ("P15", Of("").OrAbsent()), ("P16", Of("").OrAbsent()), ("P17", Of("").OrAbsent()), ("P18", Of("").OrAbsent()), ("P19", Of("").OrAbsent())], effects: [new ScriptEffect(@"$paths = @(
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\AppX4ztfk9wxr86nxmzzq47px0nh0e58b8fw\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\image\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\batfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\cmdfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\docxfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\fonfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\htmlfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\inffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\inifile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\JSEFile\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\otffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\pfmfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\regfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\rtffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\ttcfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\ttffile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\txtfile\shell\print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBEFile\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\VBSFile\Shell\Print',
    'HKEY_LOCAL_MACHINE\SOFTWARE\Classes\WSFFile\Shell\Print'
)
foreach ($p in $paths) { if (Test-Path -LiteralPath ('Registry::' + $p)) { [void](New-ItemProperty -LiteralPath ('Registry::' + $p) -Name 'ProgrammaticAccessOnly' -Value '' -PropertyType String -Force) } }")])], glyph: "\uE749", availability: Availability.Everywhere, apply: ApplyBehavior.None),
    ];
}
