# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'power-video-on-battery'
    Name        = 'Full video quality on battery'
    Section     = 'Optimize'
    Category    = 'Power'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Laptop'
    Description = 'Lets videos play at full quality on battery instead of switching to the lower-quality power-saving mode.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\VideoSettings'; Name = 'VideoQualityOnBattery'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
