# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-nav-recycle-bin'
    Name        = 'Show Recycle Bin in the navigation pane'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Pins the Recycle Bin to the top of the File Explorer navigation pane so it is always one click away.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Classes\CLSID\{645FF040-5081-101B-9F08-00AA002F954E}'; Name = 'System.IsPinnedToNameSpaceTree'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
