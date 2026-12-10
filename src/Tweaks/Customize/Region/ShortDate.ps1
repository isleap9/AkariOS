# From Winhance (PolyForm Shield, ideas only): its Time, Region and Language catalogue lists the setting. Windows'
# sShortDate pattern, as the Settings app writes it: yyyy-MM-dd for an ISO date, dd/MM/yyyy for day first,
# M/d/yyyy for month first. Windows default is this region's pattern (Files\RegionFormat.ps1).
@{
    Id          = 'region-short-date'
    Name        = 'Short date format'
    Section     = 'Customize'
    Category    = 'Region'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'How Explorer and the taskbar show a date. ISO (2026-12-10) sorts by name; day first is 10/12/2026, month first is 12/10/2026.'
    Choices     = @(
        @{ Value = 'Default'; Label = 'Windows default' }
        @{ Value = 'yyyy-MM-dd'; Label = 'ISO: 2026-12-10' }
        @{ Value = 'dd/MM/yyyy'; Label = 'Day first: 10/12/2026' }
        @{ Value = 'M/d/yyyy'; Label = 'Month first: 12/10/2026' }
    )
    Recommended = 'Default'
    Default     = 'Default'
    Value       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        $now = Get-AkariRegionValue 'sShortDate'
        if ($now -eq (Get-AkariRegionDefault 'sShortDate')) { 'Default' }
        elseif ($now -in 'yyyy-MM-dd', 'dd/MM/yyyy', 'M/d/yyyy') { $now }
        else { $null }
    }
    Apply       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        if ($AkariValue -eq 'Default') { Set-AkariRegionValue 'sShortDate' 'Default' }
        else { Set-AkariRegionValue 'sShortDate' $AkariValue }
    }
    Revert      = { . "$AkariTweakDir\Files\RegionFormat.ps1"; Set-AkariRegionValue 'sShortDate' 'Default' }
}
