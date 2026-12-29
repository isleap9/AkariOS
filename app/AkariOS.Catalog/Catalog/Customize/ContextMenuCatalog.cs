using static AkariOS.Catalog.Catalog.H;
using static AkariOS.Core.Settings.StateValue;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog.Customize;

/// <summary>Built-in catalog entries converted from the Winhance reference catalog for the context-menu feature.</summary>
internal static class ContextMenuCatalog
{
    public static IReadOnlyList<Setting> All { get; } =
    [
        S("context-menu-classic", "Classic right-click menu", "Uses the full Windows 10-style right-click menu with every option visible instead of the simplified Windows 11 menu. On Windows 11 the classic menu can also be opened with Shift+F10 or Show more options.", "General", "context-menu", section: "customize", order: 10, preference: true, targets: [new RegTarget("__default", ["HKEY_CURRENT_USER\\Software\\Classes\\CLSID\\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\\InprocServer32"], "", RegistryValueType.String), new RegTarget("Redesigned", ["HKEY_CURRENT_USER\\Software\\Classes\\CLSID\\{51668040-5e31-4023-bbe3-149163bd80f1}\\InprocServer32"], "", RegistryValueType.String)], states: [St("on", "On", set: [("__default", Of("")), ("Redesigned", Of(""))], roles: [Rec]),
                St("off", "Off", set: [("__default", Absent), ("Redesigned", Absent)], roles: [Def], fallback: true)], glyph: "\uE774", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: new ApplyBehavior { Restart = new RestartProcess("Explorer") }),
        S("context-menu-ask-copilot", "\"Ask Copilot\" menu entry", "Shows or hides the Ask Copilot entry that the Copilot app adds when you right-click files in File Explorer.", "General", "context-menu", section: "customize", order: 20, preference: true, targets: [new RegTarget("{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Shell Extensions\\Blocked"], "{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", RegistryValueType.String)], states: [St("on", "On", set: [("{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", Absent)], roles: [Def]),
                St("off", "Off", set: [("{CB3B0003-8088-4EDE-8769-8B354AB2FF8C}", Of(""))], roles: [Rec], fallback: true)], glyph: "\uE99A", addedInVersion: "26.09.30", availability: Availability.Everywhere, apply: new ApplyBehavior { Restart = new RestartProcess("Explorer") }),
        S("context-menu-windows-terminal", "\"Open in Windows Terminal\" menu entry", "Shows or hides the Open in Windows Terminal entry when you right-click folders and folder backgrounds in File Explorer.", "General", "context-menu", section: "customize", order: 30, preference: true, targets: [new RegTarget("{9F156763-7844-4DC4-B2B1-901F640F5155}", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Shell Extensions\\Blocked"], "{9F156763-7844-4DC4-B2B1-901F640F5155}", RegistryValueType.String)], states: [St("on", "On", set: [("{9F156763-7844-4DC4-B2B1-901F640F5155}", Absent)], roles: [Rec, Def]),
                St("off", "Off", set: [("{9F156763-7844-4DC4-B2B1-901F640F5155}", Of(""))], fallback: true)], glyph: "\uE756", availability: new Availability { Builds = [BuildRange.Windows11] }, apply: new ApplyBehavior { Restart = new RestartProcess("Explorer") }),
        S("context-menu-compress-to", "\"Compress To\" menu entries", "Adds a Compress To submenu to the classic context menu for compressing files and folders into ZIP, 7z or TAR archives.", "General", "context-menu", section: "customize", order: 40, preference: true, targets: [new RegTarget("ExplorerCommandHandler", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\*\\shell\\CompressToFullMenu_ForOldContextMenu"], "ExplorerCommandHandler", RegistryValueType.String)], states: [St("on", "On", set: [("ExplorerCommandHandler", Of("{7AE6900F-6EB0-44A2-9CA1-DB2F7EF352AF}"))], links: [new Link("context-menu-classic", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

; Credit: ThioJoe - https://github.com/ThioJoe/
; Source: https://gist.github.com/ThioJoe/f4b0799e2f0d95466f4c2bd4e46d1e67

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\CompressToFullMenu_ForOldContextMenu]
""CommandStateSync""=""""
""ExplorerCommandHandler""=""{7AE6900F-6EB0-44A2-9CA1-DB2F7EF352AF}""
""MUIVerb""=""@Windows.UI.FileExplorer.dll,-51797""
""Note""=""Copied from original Command Store command: Windows.CompressTo""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Folder\shell\CompressToFullMenu_ForOldContextMenu]
""CommandStateSync""=""""
""ExplorerCommandHandler""=""{7AE6900F-6EB0-44A2-9CA1-DB2F7EF352AF}""
""MUIVerb""=""@Windows.UI.FileExplorer.dll,-51797""
""Note""=""Copied from original Command Store command: Windows.CompressTo""
")]),
                St("off", "Off", set: [("ExplorerCommandHandler", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\CompressToFullMenu_ForOldContextMenu]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Folder\shell\CompressToFullMenu_ForOldContextMenu]
")])], glyph: "\uE8B7", addedInVersion: "25.04.09", availability: new Availability { Builds = [BuildRange.AtLeast(26100)] }, apply: ApplyBehavior.None),
        S("context-menu-take-ownership", "\"Take Ownership\" menu entry", "Adds a Take Ownership entry to the right-click menu for files, folders and drives that takes ownership and grants full control. Protected system files may need Windows Defender temporarily disabled.", "Files & folders", "context-menu", section: "customize", order: 50, preference: true, targets: [new RegTarget("__default", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\*\\shell\\TakeOwnership"], "", RegistryValueType.String)], states: [St("on", "On", set: [("__default", Of("Take Ownership"))], roles: [Rec], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

; Created by: Shawn Brink
; Created on: January 28, 2015
; Updated on: February 25, 2024
; Tutorial: https://www.tenforums.com/tutorials/3841-add-take-ownership-context-menu-windows-10-a.html

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\TakeOwnership]
[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\runas]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\TakeOwnership]
@=""Take Ownership""
""Extended""=-
""HasLUAShield""=""""
""NoWorkingDirectory""=""""
""NeverDefault""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\TakeOwnership\command]
@=""powershell -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/c takeown /f \\\""%1\\\"" && icacls \\\""%1\\\"" /grant *S-1-3-4:F /t /c /l & pause' -Verb runAs\""""
""IsolatedCommand""=""powershell -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/c takeown /f \\\""%1\\\"" && icacls \\\""%1\\\"" /grant *S-1-3-4:F /t /c /l & pause' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\TakeOwnership]
@=""Take Ownership""
""AppliesTo""=""NOT (System.ItemPathDisplay:=\""C:\\Users\"" OR System.ItemPathDisplay:=\""C:\\ProgramData\"" OR System.ItemPathDisplay:=\""C:\\Windows\"" OR System.ItemPathDisplay:=\""C:\\Windows\\System32\"" OR System.ItemPathDisplay:=\""C:\\Program Files\"" OR System.ItemPathDisplay:=\""C:\\Program Files (x86)\"")""
""Extended""=-
""HasLUAShield""=""""
""NoWorkingDirectory""=""""
""Position""=""middle""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\TakeOwnership\command]
@=""powershell -windowstyle hidden -command \""$Y = ($null | choice).Substring(1,1); Start-Process cmd -ArgumentList ('/c takeown /f \\\""%1\\\"" /r /d ' + $Y + ' && icacls \\\""%1\\\"" /grant *S-1-3-4:F /t /c /l /q & pause') -Verb runAs\""""
""IsolatedCommand""=""powershell -windowstyle hidden -command \""$Y = ($null | choice).Substring(1,1); Start-Process cmd -ArgumentList ('/c takeown /f \\\""%1\\\"" /r /d ' + $Y + ' && icacls \\\""%1\\\"" /grant *S-1-3-4:F /t /c /l /q & pause') -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\runas]
@=""Take Ownership""
""Extended""=-
""HasLUAShield""=""""
""NoWorkingDirectory""=""""
""Position""=""middle""
""AppliesTo""=""NOT (System.ItemPathDisplay:=\""C:\\\"")""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\runas\command]
@=""cmd.exe /c takeown /f \""%1\\\"" /r /d y && icacls \""%1\\\"" /grant *S-1-3-4:F /t /c & Pause""
""IsolatedCommand""=""cmd.exe /c takeown /f \""%1\\\"" /r /d y && icacls \""%1\\\"" /grant *S-1-3-4:F /t /c & Pause""
")]),
                St("off", "Off", set: [("__default", Absent)], roles: [Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\TakeOwnership]
[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\*\shell\runas]
[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\shell\TakeOwnership]
[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Drive\shell\runas]
")])], glyph: "\uE72E", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-firewall", "\"Windows Firewall\" menu entry", "Adds a Windows Firewall submenu to the right-click menu of .exe files with options to allow or block the program and to remove the AkariOS firewall rules created for it.", "Files & folders", "context-menu", section: "customize", order: 60, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\exefile\\shell\\AkariOSFirewall"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Windows Firewall"))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall]
""MUIVerb""=""Windows Firewall""
""Icon""=""FirewallControlPanel.dll,0""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall\shell\01Allow]
""MUIVerb""=""Allow through Windows Firewall""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall\shell\01Allow\command]
@=""powershell -windowstyle hidden -command \""Start-Process cmd -WindowStyle Hidden -Verb runAs -ArgumentList '/c netsh advfirewall firewall delete rule name=\\\""AkariOS allow: %1\\\"" & netsh advfirewall firewall delete rule name=\\\""AkariOS block: %1\\\"" & netsh advfirewall firewall add rule name=\\\""AkariOS allow: %1\\\"" dir=in action=allow program=\\\""%1\\\"" enable=yes & netsh advfirewall firewall add rule name=\\\""AkariOS allow: %1\\\"" dir=out action=allow program=\\\""%1\\\"" enable=yes'\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall\shell\02Block]
""MUIVerb""=""Block in Windows Firewall""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall\shell\02Block\command]
@=""powershell -windowstyle hidden -command \""Start-Process cmd -WindowStyle Hidden -Verb runAs -ArgumentList '/c netsh advfirewall firewall delete rule name=\\\""AkariOS allow: %1\\\"" & netsh advfirewall firewall delete rule name=\\\""AkariOS block: %1\\\"" & netsh advfirewall firewall add rule name=\\\""AkariOS block: %1\\\"" dir=in action=block program=\\\""%1\\\"" enable=yes & netsh advfirewall firewall add rule name=\\\""AkariOS block: %1\\\"" dir=out action=block program=\\\""%1\\\"" enable=yes'\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall\shell\03Remove]
""MUIVerb""=""Remove AkariOS rules""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall\shell\03Remove\command]
@=""powershell -windowstyle hidden -command \""Start-Process cmd -WindowStyle Hidden -Verb runAs -ArgumentList '/c netsh advfirewall firewall delete rule name=\\\""AkariOS allow: %1\\\"" & netsh advfirewall firewall delete rule name=\\\""AkariOS block: %1\\\""'\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\exefile\shell\AkariOSFirewall]
")])], glyph: "\uE72E", addedInVersion: "26.10.16", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-toggle-extensions", "\"Show/Hide Extensions\" menu entry", "Adds a right-click option to quickly show or hide file name extensions in File Explorer. Visible on the classic context menu or under Show more options on Windows 11.", "Files & folders", "context-menu", section: "customize", order: 70, preference: true, targets: [new RegTarget("ExplorerCommandHandler", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\AllFilesystemObjects\\shell\\Windows.ShowFileExtensions"], "ExplorerCommandHandler", RegistryValueType.String)], states: [St("on", "On", set: [("ExplorerCommandHandler", Of("{4ac6c205-2853-4bf5-b47c-919a42a48a16}"))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\AllFilesystemObjects\shell\Windows.ShowFileExtensions]
""CommandStateSync""=""""
""Description""=""@shell32.dll,-37571""
""ExplorerCommandHandler""=""{4ac6c205-2853-4bf5-b47c-919a42a48a16}""
""MUIVerb""=""@shell32.dll,-37570""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Windows.ShowFileExtensions]
""CommandStateSync""=""""
""Description""=""@shell32.dll,-37571""
""ExplorerCommandHandler""=""{4ac6c205-2853-4bf5-b47c-919a42a48a16}""
""MUIVerb""=""@shell32.dll,-37570""
")]),
                St("off", "Off", set: [("ExplorerCommandHandler", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\AllFilesystemObjects\shell\Windows.ShowFileExtensions]
[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Windows.ShowFileExtensions]
")])], glyph: "\uE8A5", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-ps1-edit-run", "\"Edit or Run with\" menu for scripts", "Adds a cascading right-click menu to .ps1 script files with options to run or edit in Windows PowerShell, PowerShell 7, PowerShell ISE and Notepad, including elevated options. PowerShell 7 must be installed separately for its entries.", "Files & folders", "context-menu", section: "customize", order: 80, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\SystemFileAssociations\\.ps1\\Shell\\Edit-Run-with"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Edit or Run with"))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

; Created by: Shawn Brink
; Created on: December 4, 2023
; Tutorial: https://www.elevenforum.com/t/add-edit-or-run-with-to-ps1-file-context-menu-in-windows-11.20366/

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with]
""MUIVerb""=""Edit or Run with""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\001flyout]
""MUIVerb""=""Run with PowerShell""
""Icon""=""powershell.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\001flyout\Command]
@=""\""C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\"" \""-Command\"" \""if((Get-ExecutionPolicy ) -ne 'AllSigned') { Set-ExecutionPolicy -Scope Process Bypass }; & '%1'\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\002flyout]
""MUIVerb""=""Run with PowerShell as administrator""
""HasLUAShield""=""""
""Icon""=""powershell.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\002flyout\Command]
@=""\""C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell.exe\"" \""-Command\"" \""\""& {Start-Process PowerShell.exe -ArgumentList '-ExecutionPolicy RemoteSigned -File \\\""%1\\\""' -Verb RunAs}\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\003flyout]
""MUIVerb""=""Run with PowerShell 7""
""Icon""=""pwsh.exe""
""CommandFlags""=dword:00000020

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\003flyout\Command]
@=""\""C:\\Program Files\\PowerShell\\7\\pwsh.exe\"" \""-Command\"" \""if((Get-ExecutionPolicy ) -ne 'AllSigned') { Set-ExecutionPolicy -Scope Process Bypass }; & '%1'\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\004flyout]
""MUIVerb""=""Run with PowerShell 7 as administrator""
""HasLUAShield""=""""
""Icon""=""pwsh.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\004flyout\Command]
@=""\""C:\\Program Files\\PowerShell\\7\\pwsh.exe\"" \""-Command\"" \""\""& {Start-Process pwsh.exe -ArgumentList '-ExecutionPolicy RemoteSigned -File \\\""%1\\\""' -Verb RunAs}\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\005flyout]
""MUIVerb""=""Edit with PowerShell ISE""
""Icon""=""powershell_ise.exe""
""CommandFlags""=dword:00000020

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\005flyout\Command]
@=""\""C:\\Windows\\System32\\WindowsPowerShell\\v1.0\\powershell_ise.exe\"" \""%1\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\006flyout]
""MUIVerb""=""Edit with PowerShell ISE as administrator""
""HasLUAShield""=""""
""Icon""=""powershell_ise.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\006flyout\Command]
@=""PowerShell -windowstyle hidden -Command \""Start-Process cmd -ArgumentList '/s,/c,start PowerShell_ISE.exe \""\""%1\""\""'  -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\007flyout]
""MUIVerb""=""Edit with PowerShell ISE (x86)""
""Icon""=""powershell_ise.exe""
""CommandFlags""=dword:00000020

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\007flyout\Command]
@=""\""C:\\WINDOWS\\syswow64\\WindowsPowerShell\\v1.0\\powershell_ise.exe\"" \""%1\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\008flyout]
""MUIVerb""=""Edit with PowerShell ISE (x86) as administrator""
""HasLUAShield""=""""
""Icon""=""powershell_ise.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\008flyout\Command]
@=""PowerShell -windowstyle hidden -Command \""Start-Process cmd -ArgumentList '/s,/c,start C:\\WINDOWS\\syswow64\\WindowsPowerShell\\v1.0\\powershell_ise.exe \""\""%1\""\""'  -Verb RunAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\009flyout]
""MUIVerb""=""Edit with Notepad""
""Icon""=""notepad.exe""
""CommandFlags""=dword:00000020

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\009flyout\Command]
@=""\""C:\\Windows\\System32\\notepad.exe\"" \""%1\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\010flyout]
""MUIVerb""=""Edit with Notepad as administrator""
""HasLUAShield""=""""
""Icon""=""notepad.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with\shell\010flyout\Command]
@=""PowerShell -windowstyle hidden -Command \""Start-Process cmd -ArgumentList '/s,/c,start C:\\Windows\\System32\\notepad.exe \""\""%1\""\""'  -Verb RunAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\SystemFileAssociations\.ps1\Shell\Edit-Run-with]
")])], glyph: "\uE756", addedInVersion: "25.04.09", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-repair-menu", "\"Repair and Maintenance\" submenu", "Adds a Repair and Maintenance submenu to the right-click menu on the desktop or folder background. The repair tools enabled below appear inside it.", "Repair & maintenance", "context-menu", section: "customize", order: 90, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Repair and Maintenance"))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance]
""MUIVerb""=""Repair and Maintenance""
""Icon""=""WmiPrvSE.exe""
""Position""=""Bottom""
""SubCommands""=""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, controls: new Dictionary<string, string> { ["context-menu-repair-windows"] = "off", ["context-menu-sfc"] = "off", ["context-menu-dism"] = "off", ["context-menu-chkdsk"] = "off", ["context-menu-restore-point"] = "off", ["context-menu-disk-cleanup"] = "off", ["context-menu-optimize-drives"] = "off", ["context-menu-memory-diagnostic"] = "off", ["context-menu-icon-cache"] = "off" }, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance]
")])], glyph: "\uE90F", addedInVersion: "26.11.10", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-repair-windows", "Repair entry: Repair Windows", "Adds a Repair Windows command to the Repair and Maintenance submenu that repairs the Windows system image with DISM and then runs SFC /SCANNOW as administrator.", "Repair & maintenance", "context-menu", section: "customize", order: 100, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\01RepairWindows"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Repair Windows (DISM + SFC)"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairWindows]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\01RepairWindows]
""MUIVerb""=""Repair Windows (DISM + SFC)""
""Icon""=""WmiPrvSE.exe""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\01RepairWindows\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, DISM /Online /Cleanup-Image /RestoreHealth & sfc /scannow' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\01RepairWindows]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairWindows]
")])], glyph: "\uE90F", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-sfc", "Repair entry: SFC scan", "Adds System File Checker options to the Repair and Maintenance submenu to run SFC /SCANNOW and review the scan details as administrator.", "Repair & maintenance", "context-menu", section: "customize", order: 110, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\02SFC"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("SFC /SCANNOW"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\SFC]

; Created by: Shawn Brink
; Created on: March 12, 2020
; Tutorial: https://www.tenforums.com/tutorials/152128-how-add-sfc-scannow-context-menu-windows-10-a.html

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\02SFC]
""Icon""=""WmiPrvSE.exe""
""MUIVerb""=""SFC /SCANNOW""
""Extended""=-
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\02SFC\shell\001menu]
""HasLUAShield""=""""
""MUIVerb""=""Run SFC /SCANNOW""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\02SFC\shell\001menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, sfc /scannow' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\02SFC\shell\002menu]
""MUIVerb""=""SFC scan details log""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\02SFC\shell\002menu\command]
@=""PowerShell -ExecutionPolicy Bypass (sls [SR] $env:windir\\Logs\\CBS\\CBS.log -s).Line >\""$env:userprofile\\Desktop\\sfcdetails.txt\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\02SFC]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\SFC]
")])], glyph: "\uE721", addedInVersion: "25.04.09", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-dism", "Repair entry: DISM image repair", "Adds DISM options to the Repair and Maintenance submenu to check, scan and repair the Windows system image and clean up old components, each running as administrator.", "Repair & maintenance", "context-menu", section: "customize", order: 120, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\03RepairWindowsImage"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", OneOf("DISM", "Repair Windows Image"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairWindowsImage]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage]
""MUIVerb""=""DISM""
""Icon""=""WmiPrvSE.exe""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\001menu]
""HasLUAShield""=""""
""MUIVerb""=""Check health (quick)""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\001menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, DISM /Online /Cleanup-Image /CheckHealth' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\002menu]
""HasLUAShield""=""""
""MUIVerb""=""Scan health""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\002menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, DISM /Online /Cleanup-Image /ScanHealth' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\003menu]
""HasLUAShield""=""""
""MUIVerb""=""Restore health (repair)""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\003menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, DISM /Online /Cleanup-Image /RestoreHealth' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\004menu]
""HasLUAShield""=""""
""MUIVerb""=""Clean up components""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage\shell\004menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, DISM /Online /Cleanup-Image /StartComponentCleanup' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\03RepairWindowsImage]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairWindowsImage]
")])], glyph: "\uE95E", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-chkdsk", "Repair entry: CHKDSK", "Adds a CHKDSK command to the Repair and Maintenance submenu that prompts for a drive letter and checks the selected disk as administrator.", "Repair & maintenance", "context-menu", section: "customize", order: 130, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\04CHKDSK"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("CHKDSK"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\CHKDSK]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK]
""Icon""=""imageres.dll,-36""
""MUIVerb""=""CHKDSK""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK\shell\001menu]
""HasLUAShield""=""""
""MUIVerb""=""Run CHKDSK (scan only)""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK\shell\001menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/v:on,/s,/k, set /p d=Enter drive letter (e.g. C): & chkdsk !d!:' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK\shell\002menu]
""HasLUAShield""=""""
""MUIVerb""=""Run CHKDSK /F (fix errors)""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK\shell\002menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/v:on,/s,/k, set /p d=Enter drive letter (e.g. C): & chkdsk !d!: /f' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK\shell\003menu]
""HasLUAShield""=""""
""MUIVerb""=""Run CHKDSK /R (locate bad sectors)""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK\shell\003menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/v:on,/s,/k, set /p d=Enter drive letter (e.g. C): & chkdsk !d!: /r' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\04CHKDSK]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\CHKDSK]
")])], glyph: "\uEDA2", addedInVersion: "25.04.09", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-restore-point", "Repair entry: Create restore point", "Adds a Create Restore Point command to the Repair and Maintenance submenu that creates a System Restore point immediately as administrator. System Protection must be enabled for the drive.", "Repair & maintenance", "context-menu", section: "customize", order: 140, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\05CreateRestorePoint"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Create Restore Point"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\CreateRestorePoint]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\05CreateRestorePoint]
""MUIVerb""=""Create Restore Point""
""Icon""=""rstrui.exe""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\05CreateRestorePoint\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process PowerShell -ArgumentList '-NoExit -ExecutionPolicy Bypass -Command $k=''HKLM:\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\SystemRestore''; $old=(Get-ItemProperty $k).SystemRestorePointCreationFrequency; Set-ItemProperty $k SystemRestorePointCreationFrequency 0 -Type DWord; try { Checkpoint-Computer -Description ''AkariOS context menu'' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop; Write-Host ''Restore point created.'' } catch { Write-Host $_.Exception.Message } finally { if ($null -eq $old) { Remove-ItemProperty $k SystemRestorePointCreationFrequency } else { Set-ItemProperty $k SystemRestorePointCreationFrequency $old } }' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\05CreateRestorePoint]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\CreateRestorePoint]
")])], glyph: "\uE81C", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-disk-cleanup", "Repair entry: Disk Cleanup", "Adds Disk Cleanup options to the Repair and Maintenance submenu that open Disk Cleanup or delete temporary user and Windows files. Files in use are skipped.", "Repair & maintenance", "context-menu", section: "customize", order: 150, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\06DiskCleanup"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Disk Cleanup"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\DiskCleanup]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\06DiskCleanup]
""MUIVerb""=""Disk Cleanup""
""Icon""=""cleanmgr.exe""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\06DiskCleanup\shell\001menu]
""MUIVerb""=""Open Disk Cleanup""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\06DiskCleanup\shell\001menu\command]
@=""cleanmgr.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\06DiskCleanup\shell\002menu]
""HasLUAShield""=""""
""MUIVerb""=""Delete temporary files""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\06DiskCleanup\shell\002menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process PowerShell -ArgumentList '-NoExit -ExecutionPolicy Bypass -Command Remove-Item $env:TEMP\\* -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item $env:SystemRoot\\Temp\\* -Recurse -Force -ErrorAction SilentlyContinue; Write-Host ''Temporary files cleaned.''' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\06DiskCleanup]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\DiskCleanup]
")])], glyph: "\uE74D", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-optimize-drives", "Repair entry: Optimize Drives", "Adds an Optimize Drives launcher to the Repair and Maintenance submenu, where you can defragment hard drives and optimise SSDs.", "Repair & maintenance", "context-menu", section: "customize", order: 160, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\07OptimizeDrives"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Optimize Drives"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\OptimizeDrives]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\07OptimizeDrives]
""MUIVerb""=""Optimize Drives""
""Icon""=""dfrgui.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\07OptimizeDrives\command]
@=""dfrgui.exe""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\07OptimizeDrives]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\OptimizeDrives]
")])], glyph: "\uE945", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-memory-diagnostic", "Repair entry: Windows Memory Diagnostic", "Adds a Windows Memory Diagnostic launcher to the Repair and Maintenance submenu, which restarts the PC to test RAM for errors.", "Repair & maintenance", "context-menu", section: "customize", order: 170, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\08MemoryDiagnostic"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Windows Memory Diagnostic"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\MemoryDiagnostic]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\08MemoryDiagnostic]
""MUIVerb""=""Windows Memory Diagnostic""
""Icon""=""mdsched.exe""
""HasLUAShield""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\08MemoryDiagnostic\command]
@=""mdsched.exe""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\08MemoryDiagnostic]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\MemoryDiagnostic]
")])], glyph: "\uE964", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-icon-cache", "Repair entry: Rebuild icon cache", "Adds a Rebuild Icon Cache command to the Repair and Maintenance submenu that clears the icon and thumbnail cache and restarts Explorer to fix blank or wrong icons.", "Repair & maintenance", "context-menu", section: "customize", order: 180, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\RepairAndMaintenance\\shell\\09RebuildIconCache"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Rebuild Icon Cache"))], links: [new Link("context-menu-repair-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RebuildIconCache]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\09RebuildIconCache]
""MUIVerb""=""Rebuild Icon Cache""
""Icon""=""imageres.dll,-1401""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\09RebuildIconCache\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""$p=Get-Process explorer -ErrorAction SilentlyContinue; $p | Stop-Process -Force; $p | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue; Remove-Item $env:LOCALAPPDATA\\IconCache.db -Force -ErrorAction SilentlyContinue; Remove-Item $env:LOCALAPPDATA\\Microsoft\\Windows\\Explorer\\*cache_*.db -Force -ErrorAction SilentlyContinue; Start-Sleep 2; if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer }\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RepairAndMaintenance\shell\09RebuildIconCache]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RebuildIconCache]
")])], glyph: "\uE895", addedInVersion: "26.11.10", uiParentId: "context-menu-repair-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-troubleshooting-menu", "\"Troubleshooting\" submenu", "Adds a Troubleshooting submenu to the right-click menu on the desktop or folder background. The troubleshooting tools enabled below appear inside it.", "Troubleshooting", "context-menu", section: "customize", order: 190, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Troubleshooting"))], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting]
""MUIVerb""=""Troubleshooting""
""Icon""=""msconfig.exe""
""Position""=""Bottom""
""SubCommands""=""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, controls: new Dictionary<string, string> { ["context-menu-restart-explorer"] = "off", ["context-menu-restart-into"] = "off", ["context-menu-network"] = "off", ["context-menu-end-frozen-apps"] = "off", ["context-menu-store-reset"] = "off", ["context-menu-reliability-monitor"] = "off", ["context-menu-battery-report"] = "off" }, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting]
")])], glyph: "\uE95E", addedInVersion: "26.11.10", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-restart-explorer", "Tool entry: Restart Explorer", "Adds a Restart Explorer command to the Troubleshooting submenu that restarts Windows Explorer to recover a frozen taskbar, Start menu or desktop.", "Troubleshooting", "context-menu", section: "customize", order: 200, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\01RestartExplorer"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Restart Explorer"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RestartExplorer]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\01RestartExplorer]
""MUIVerb""=""Restart Explorer""
""Icon""=""explorer.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\01RestartExplorer\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""$p=Get-Process explorer -ErrorAction SilentlyContinue; $p | Stop-Process -Force; $p | Wait-Process -Timeout 5 -ErrorAction SilentlyContinue; Start-Sleep 2; if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer }\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\01RestartExplorer]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RestartExplorer]
")])], glyph: "\uE8B7", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-restart-into", "Tool entry: Restart Into", "Adds a Restart Into submenu to the Troubleshooting submenu for restarting into Advanced startup, UEFI firmware settings, Safe Mode or back to normal mode. Each option asks for confirmation and runs as administrator.", "Troubleshooting", "context-menu", section: "customize", order: 210, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\02RestartInto"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Restart Into"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RestartInto]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto]
""MUIVerb""=""Restart Into""
""Icon""=""shell32.dll,-27""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\001menu]
""HasLUAShield""=""""
""MUIVerb""=""Advanced startup""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\001menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/c, choice /c YN /m \\\""Restart into Advanced startup now\\\"" & if not errorlevel 2 (shutdown /r /o /t 0 || pause)' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\002menu]
""HasLUAShield""=""""
""MUIVerb""=""UEFI firmware settings""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\002menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/c, choice /c YN /m \\\""Restart into the UEFI firmware settings now\\\"" & if not errorlevel 2 (shutdown /r /fw /t 0 || pause)' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\003menu]
""HasLUAShield""=""""
""MUIVerb""=""Safe Mode""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\003menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/c, choice /c YN /m \\\""Restart into Safe Mode now\\\"" & if not errorlevel 2 (bcdedit /set {current} safeboot minimal && shutdown /r /t 0 || pause)' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\004menu]
""HasLUAShield""=""""
""MUIVerb""=""Normal mode (leave Safe Mode)""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto\shell\004menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/c, choice /c YN /m \\\""Turn off Safe Mode and restart now\\\"" & if not errorlevel 2 (bcdedit /deletevalue {current} safeboot && shutdown /r /t 0 || pause)' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\02RestartInto]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\RestartInto]
")])], glyph: "\uE72C", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-network", "Tool entry: Network tools", "Adds network repair commands to the Troubleshooting submenu: flush DNS cache, renew the IP address, reset Winsock and reset TCP/IP, each running as administrator. Restart the PC after resetting Winsock or TCP/IP.", "Troubleshooting", "context-menu", section: "customize", order: 220, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\03NetworkTools"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Network"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\NetworkTools]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools]
""MUIVerb""=""Network""
""Icon""=""shell32.dll,-18""
""SubCommands""=""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\001menu]
""HasLUAShield""=""""
""MUIVerb""=""Flush DNS cache""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\001menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, ipconfig /flushdns' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\002menu]
""HasLUAShield""=""""
""MUIVerb""=""Renew IP address""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\002menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, ipconfig /release & ipconfig /renew' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\003menu]
""HasLUAShield""=""""
""MUIVerb""=""Reset Winsock""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\003menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, netsh winsock reset' -Verb runAs\""""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\004menu]
""HasLUAShield""=""""
""MUIVerb""=""Reset TCP/IP""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools\shell\004menu\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""Start-Process cmd -ArgumentList '/s,/k, netsh int ip reset' -Verb runAs\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\03NetworkTools]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\NetworkTools]
")])], glyph: "\uE774", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-end-frozen-apps", "Tool entry: End frozen apps", "Adds a command to the Troubleshooting submenu that closes every application that is not responding.", "Troubleshooting", "context-menu", section: "customize", order: 230, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\04EndFrozenApps"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("End Apps Not Responding"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\EndFrozenApps]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\04EndFrozenApps]
""MUIVerb""=""End Apps Not Responding""
""Icon""=""taskmgr.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\04EndFrozenApps\command]
@=""cmd /k taskkill /f /fi \""status eq not responding\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\04EndFrozenApps]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\EndFrozenApps]
")])], glyph: "\uE711", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-store-reset", "Tool entry: Reset Microsoft Store cache", "Adds a Reset Microsoft Store Cache command to the Troubleshooting submenu that runs wsreset, which resolves many Store download and update problems.", "Troubleshooting", "context-menu", section: "customize", order: 240, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\05ResetStoreCache"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Reset Microsoft Store Cache"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\ResetStoreCache]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\05ResetStoreCache]
""MUIVerb""=""Reset Microsoft Store Cache""
""Icon""=""wsreset.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\05ResetStoreCache\command]
@=""wsreset.exe""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\05ResetStoreCache]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\ResetStoreCache]
")])], glyph: "\uE719", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-reliability-monitor", "Tool entry: Reliability Monitor", "Adds a Reliability Monitor launcher to the Troubleshooting submenu, showing a timeline of app crashes, Windows errors and updates.", "Troubleshooting", "context-menu", section: "customize", order: 250, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\06ReliabilityMonitor"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Reliability Monitor"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\ReliabilityMonitor]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\06ReliabilityMonitor]
""MUIVerb""=""Reliability Monitor""
""Icon""=""perfmon.exe""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\06ReliabilityMonitor\command]
@=""perfmon.exe /rel""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\06ReliabilityMonitor]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\ReliabilityMonitor]
")])], glyph: "\uE9D2", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: Availability.Everywhere, apply: ApplyBehavior.None),
        S("context-menu-battery-report", "Tool entry: Battery report", "Adds a Battery Report command to the Troubleshooting submenu that generates a report and opens it in the browser, showing the battery's design and current capacity plus its usage history. Shown only on devices with a battery.", "Troubleshooting", "context-menu", section: "customize", order: 260, preference: true, targets: [new RegTarget("MUIVerb", ["HKEY_LOCAL_MACHINE\\SOFTWARE\\Classes\\Directory\\Background\\shell\\Troubleshooting\\shell\\07BatteryReport"], "MUIVerb", RegistryValueType.String)], states: [St("on", "On", set: [("MUIVerb", Of("Battery Report"))], links: [new Link("context-menu-troubleshooting-menu", LinkKind.Requires, "on")], effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\BatteryReport]

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\07BatteryReport]
""MUIVerb""=""Battery Report""
""Icon""=""powercfg.cpl""

[HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\07BatteryReport\command]
@=""PowerShell -ExecutionPolicy Bypass -windowstyle hidden -command \""powercfg /batteryreport /output $env:TEMP\\battery-report.html; Start-Process $env:TEMP\\battery-report.html\""""
")]),
                St("off", "Off", set: [("MUIVerb", Absent)], roles: [Rec, Def], fallback: true, effects: [new RegContentEffect(@"Windows Registry Editor Version 5.00

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\Troubleshooting\shell\07BatteryReport]

[-HKEY_LOCAL_MACHINE\SOFTWARE\Classes\Directory\Background\shell\BatteryReport]
")])], glyph: "\uE83F", addedInVersion: "26.11.10", uiParentId: "context-menu-troubleshooting-menu", availability: new Availability { Hardware = [HardwareRequirement.Battery] }, apply: ApplyBehavior.None)
    ];
}
