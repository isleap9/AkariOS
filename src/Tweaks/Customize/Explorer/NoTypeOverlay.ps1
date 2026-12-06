# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: displayIconThumb = Explorer\Advanced\ShowTypeOverlay, 1 / 0); the Default profile holds 1.
@{
    Id          = 'explorer-no-type-overlay'
    Name        = 'No file icon on thumbnails'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Picture and video thumbnails in File Explorer lose the small icon of the app that opens them.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ShowTypeOverlay'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
