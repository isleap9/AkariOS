# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: showSuperHidden = Explorer\Advanced\ShowSuperHidden, 1 / 0); the Default profile holds 0.
@{
    Id          = 'explorer-show-protected-files'
    Name        = 'Show protected system files'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Caution'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows Windows'' own protected files (desktop.ini, pagefile.sys and the rest) in File Explorer. Deleting or moving one can break Windows.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ShowSuperHidden'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
