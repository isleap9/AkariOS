@{
    Id          = 'z-mask-apart'
    Name        = 'Fixture'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Fixture: other bits of the Binary good-mask owns part of.'
    Registry    = @{ Path = 'HKCU:\Software\AkariTest\Loader'; Name = 'Mask'; Type = 'Binary'; Mask = '10,00'; Value = [byte[]](0x00, 0x00); Default = [byte[]](0x10, 0x00) }
}
