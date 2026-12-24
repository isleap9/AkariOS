# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: displayIconThumb = Explorer\Advanced\ShowTypeOverlay, 1 / 0); the Default profile holds 1.
@{
    Id          = 'explorer-no-type-overlay'
    Name        = 'No file icon on thumbnails'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Removes the small app icon overlay from picture and video thumbnails in File Explorer. Double-click still opens the file in its app.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ShowTypeOverlay'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
