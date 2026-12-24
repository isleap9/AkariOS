# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'start-hide-account-info'
    Name        = 'Hide account name and picture in Start'
    Section     = 'Customize'
    Category    = 'Start'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Requires    = 'Win11-24H2'
    Description = 'Start no longer shows your account name and picture. This is the Windows 11 24H2 and newer Start setting that replaces the old HideUserTile policy.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'HideUserInformation'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
