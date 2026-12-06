# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: fullPath = Explorer\CabinetState\FullPath, 1 / 0); 0 is Windows' default (see explorer-folder-options).
@{
    Id          = 'explorer-full-path-title'
    Name        = 'Full path in the title'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'File Explorer''s tab and window title show the whole path of the open folder, not only its name.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\CabinetState'; Name = 'FullPath'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
