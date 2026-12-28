# Keep JPEG desktop wallpapers at full quality.
@{
    Id          = 'gaming-wallpaper-compression'
    Name        = 'Keep desktop wallpapers at full quality'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'Stops Windows from compressing JPEG desktop wallpapers to save disk space. Restart Explorer to apply.'
    Registry    = @(
        @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'JPEGImportQuality'; Type = 'DWord'; Value = 100; Default = $null }
    )
}