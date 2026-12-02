@{
    Id          = 'good-entry-two'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture: another entry of the same String.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Dx'; Type = 'String'; Entry = 'Two'; Value = '0'; Default = $null }
}
