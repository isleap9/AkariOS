# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: separateProcess = Explorer\Advanced\SeparateProcess, 1 / 0); the Default profile holds 0.
@{
    Id          = 'explorer-separate-process'
    Name        = 'Open folder windows in a separate process'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Each File Explorer window runs apart from the taskbar and desktop, so a folder window that hangs does not take them with it. Uses a little more memory.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'SeparateProcess'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
