@{
    Id          = 'z-mask-clash'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture: a bit good-mask already owns.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Mask'; Type = 'Binary'; Mask = '01,80'; Value = [byte[]](0x00, 0x00); Default = [byte[]](0x01, 0x80) }
}
