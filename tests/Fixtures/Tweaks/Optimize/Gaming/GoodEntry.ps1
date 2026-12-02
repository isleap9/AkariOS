@{
    Id          = 'good-entry'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture: one entry of a String.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Dx'; Type = 'String'; Entry = 'One'; Value = '1'; Default = $null }
}
