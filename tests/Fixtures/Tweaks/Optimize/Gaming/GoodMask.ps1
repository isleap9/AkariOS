@{
    Id          = 'good-mask'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture: some bits of a Binary.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Mask'; Type = 'Binary'; Mask = '0f,00'; Value = [byte[]](0x01, 0x00); Default = [byte[]](0x0f, 0x00) }
}
