@{
    Id          = 'mask-bad-length'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Mask2'; Type = 'Binary'; Mask = '0f'; Value = [byte[]](0x01, 0x00); Default = [byte[]](0x0f) }
}
