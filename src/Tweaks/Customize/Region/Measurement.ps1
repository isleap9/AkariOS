# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'region-measurement-system'
    Name        = 'Measurement system'
    Section     = 'Customize'
    Category    = 'Region'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Chooses whether Windows regional formatting follows the metric system (meters, Celsius) or U.S. customary units (feet, Fahrenheit).'
    Registry    = @{ Path = 'HKCU:\Control Panel\International'; Name = 'iMeasure'; Type = 'String' }
    Choices     = @(
        @{ Value = '0'; Label = 'Metric' }
        @{ Value = '1'; Label = 'US customary' }
    )
    Recommended = '0'
    Default     = $null
}
