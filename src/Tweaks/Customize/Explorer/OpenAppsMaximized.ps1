# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-open-apps-maximized'
    Name        = 'Open apps maximized'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Requires    = 'Win11-24H2'
    Description = 'Makes newly opened app windows start maximized so they fill the screen immediately. Apps that remember their own size can still change it. Windows 11 24H2 and newer.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Accessibility'; Name = 'MaximizeWindowsByDefault'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
