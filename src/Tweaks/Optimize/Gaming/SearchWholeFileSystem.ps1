# Keep Explorer search to indexed locations.
@{
    Id          = 'gaming-search-whole-file-system'
    Name        = 'Search only indexed locations'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Description = 'Keeps Explorer search to indexed locations instead of scanning the entire file system. Full-drive search is more complete, but much slower and heavier on the disk.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Search\Preferences'; Name = 'WholeFileSystem'; Type = 'DWord'; Value = 0; Default = $null }
    )
}