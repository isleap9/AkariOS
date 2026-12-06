# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) ThumbnailCacheRemoval: Autorun 0 = Windows'
# automatic maintenance leaves the thumbnail cache, 3 = it may empty it (Sophia's Enable, as on a stock PC).
@{
    Id          = 'explorer-keep-thumbnail-cache'
    Name        = 'Keep the thumbnail cache'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Windows'' automatic maintenance no longer empties the thumbnail cache, so big picture and video folders don''t have to make their previews again. Disk Cleanup can still clear it.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\Thumbnail Cache'; Name = 'Autorun'; Type = 'DWord'; Value = 0; Default = 3 }
        @{ Path = 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\VolumeCaches\Thumbnail Cache'; Name = 'Autorun'; Type = 'DWord'; Value = 0; Default = 3 }
    )
}
