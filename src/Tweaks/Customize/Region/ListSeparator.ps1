# From Winhance (PolyForm Shield, ideas only): its Time, Region and Language catalogue lists the setting. Windows'
# sList (the character that separates list items, which CSV files and Excel follow), as the Settings app writes it.
# Windows default is this region's own: a semicolon in most of Europe, a comma in the US (Files\RegionFormat.ps1).
@{
    Id          = 'region-list-separator'
    Name        = 'List separator'
    Section     = 'Customize'
    Category    = 'Region'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'What separates the fields of a list: the CSV files Excel and Windows save and open. A half-comma import is usually this setting.'
    Choices     = @(
        @{ Value = 'Default'; Label = 'Windows default' }
        @{ Value = ','; Label = 'Comma' }
        @{ Value = ';'; Label = 'Semicolon' }
    )
    Recommended = 'Default'
    Default     = 'Default'
    Value       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        $now = Get-AkariRegionValue 'sList'
        if ($now -eq (Get-AkariRegionDefault 'sList')) { 'Default' }
        elseif ($now -in ',', ';') { $now }
        else { $null }
    }
    Apply       = {
        . "$AkariTweakDir\Files\RegionFormat.ps1"
        if ($AkariValue -eq 'Default') { Set-AkariRegionValue 'sList' 'Default' }
        else { Set-AkariRegionValue 'sList' $AkariValue }
    }
    Revert      = { . "$AkariTweakDir\Files\RegionFormat.ps1"; Set-AkariRegionValue 'sList' 'Default' }
}
