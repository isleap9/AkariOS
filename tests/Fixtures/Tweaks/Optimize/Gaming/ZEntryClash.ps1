@{
    Id          = 'z-entry-clash'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture: the entry good-entry already owns.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Dx'; Type = 'String'; Entry = 'one'; Value = '0'; Default = $null }
}
