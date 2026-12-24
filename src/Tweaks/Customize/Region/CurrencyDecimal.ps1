# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'region-currency-decimal'
    Name        = 'Decimal symbol for currency'
    Section     = 'Customize'
    Category    = 'Region'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Sets the decimal separator used when formatting currency, such as 12.34 or 12,34 in the Region dialog.'
    Registry    = @{ Path = 'HKCU:\Control Panel\International'; Name = 'sMonDecimalSep'; Type = 'String' }
    Choices     = @(
        @{ Value = '.'; Label = '. (dot)' }
        @{ Value = ','; Label = ', (comma)' }
        @{ Value = ' '; Label = 'space' }
        @{ Value = ''''; Label = ''' (apostrophe)' }
    )
    Recommended = '.'
    Default     = $null
}
