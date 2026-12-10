# From Winhance (PolyForm Shield, ideas only): its Time, Region and Language catalogue lists the setting. Windows'
# sDecimal (the decimal symbol in numbers), as the Settings app writes it. Windows default is this region's own,
# a comma in most of Europe and a point in the US (Files\RegionFormat.ps1).
@{
    Id          = 'region-decimal'
    Name        = 'Decimal symbol'
    Section     = 'Customize'
    Category    = 'Region'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'The character that separates whole numbers from their fraction in every app: 3,14 or 3.14. Windows default follows this region.'
    Choices     = @(
        @{ Value = 'Default'; Label = 'Windows default' }
        @{ Value = '.'; Label = 'Point (3.14)' }
        @{ Value = ','; Label = 'Comma (3,14)' }
    )
    Recommended = 'Default'
    Default     = 'Default'
    Value       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        $now = Get-AkariRegionValue 'sDecimal'
        if ($now -eq (Get-AkariRegionDefault 'sDecimal')) { 'Default' }
        elseif ($now -in '.', ',') { $now }
        else { $null }
    }
    Apply       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        if ($AkariValue -eq 'Default') { Set-AkariRegionValue 'sDecimal' 'Default' }
        else { Set-AkariRegionValue 'sDecimal' $AkariValue }
    }
    Revert      = { . "$AkariTweakDir\Files\RegionFormat.ps1"; Set-AkariRegionValue 'sDecimal' 'Default' }
}
