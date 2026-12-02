@{
    Id          = 'entry-bad-type'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Dw'; Type = 'DWord'; Entry = 'One'; Value = 1; Default = $null }
}
