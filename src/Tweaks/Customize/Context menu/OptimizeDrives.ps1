# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Optimize Drives" entry. Windows has no
# such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariOptimizeDrives'
@{
    Id          = 'context-optimize-drives'
    Name        = 'Add Optimize drives to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Optimize drives, the window that trims an SSD and defragments a hard disk, with the schedule Windows keeps.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Optimize drives'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'dfrgui.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Value = 'dfrgui.exe'; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
