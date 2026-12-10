# From Winhance (PolyForm Shield, ideas only): its Time, Region and Language catalogue lists the setting. Windows'
# iFirstDayOfWeek counts Monday as 0 and Sunday as 6; the region's own value is Default (Files\RegionFormat.ps1).
@{
    Id          = 'region-first-day'
    Name        = 'First day of the week'
    Section     = 'Customize'
    Category    = 'Region'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Which day starts the week in the calendar and in the date pickers. Windows default follows this region: Monday for most of Europe, Sunday for the US.'
    Choices     = @(
        @{ Value = 'Default'; Label = 'Windows default' }
        @{ Value = 'Monday'; Label = 'Monday' }
        @{ Value = 'Sunday'; Label = 'Sunday' }
    )
    Recommended = 'Default'
    Default     = 'Default'
    Value       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        $now = Get-AkariRegionValue 'iFirstDayOfWeek'
        if ($now -eq (Get-AkariRegionDefault 'iFirstDayOfWeek')) { 'Default' }
        elseif ($now -eq '0') { 'Monday' }
        elseif ($now -eq '6') { 'Sunday' }
        else { $null }
    }
    Apply       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        switch ($AkariValue) {
            'Monday' { Set-AkariRegionValue 'iFirstDayOfWeek' '0' }
            'Sunday' { Set-AkariRegionValue 'iFirstDayOfWeek' '6' }
            default { Set-AkariRegionValue 'iFirstDayOfWeek' 'Default' }
        }
    }
    Revert      = { . "$AkariTweakDir\Files\RegionFormat.ps1"; Set-AkariRegionValue 'iFirstDayOfWeek' 'Default' }
}
