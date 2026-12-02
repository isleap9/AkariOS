@{
    Id          = 'choice-entry'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture.'
    Kind        = 'Choice'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'CE'; Type = 'String'; Entry = 'One' }
    Choices     = @(
        @{ Value = 0x26; Label = '0x26' }
        @{ Value = 0x28; Label = '0x28' }
    )
    Default     = 2
    Recommended = 0x26
}
