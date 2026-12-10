# From Winhance (PolyForm Shield, ideas only): its Time, Region and Language catalogue lists the setting. The values
# are Windows' own Control Panel\International ones, as the Windows 11 Settings app writes them (24-hour: sShortTime
# 'HH:mm', sTimeFormat 'HH:mm:ss', iTime '1'). Revert puts this region's own patterns back (Files\RegionFormat.ps1).
@{
    Id          = 'region-clock-24h'
    Name        = '24-hour clock'
    Section     = 'Customize'
    Category    = 'Region'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'The taskbar clock and the dates in Explorer read 18:42 instead of 6:42 PM. Off puts this region''s own time format back.'
    Detect      = { . "$AkariTweakDir\Files\RegionFormat.ps1"; (Get-AkariRegionValue 'sShortTime') -eq 'HH:mm' }
    Apply       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        Set-AkariRegionValue 'sShortTime' 'HH:mm'
        Set-AkariRegionValue 'sTimeFormat' 'HH:mm:ss'
        Set-AkariRegionValue 'iTime' '1'
    }
    Revert      = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        foreach ($n in 'sShortTime', 'sTimeFormat', 'iTime') { Set-AkariRegionValue $n 'Default' }
    }
}
