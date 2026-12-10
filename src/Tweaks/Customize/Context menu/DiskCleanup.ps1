# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Disk Cleanup" entry, its temporary
# files command included. Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariDiskCleanup'
@{
    Id          = 'context-disk-cleanup'
    Name        = 'Add Disk Cleanup to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows a Disk Cleanup submenu: Windows'' own cleanup with every category it offers, or one click that empties this account''s and Windows'' temporary folders.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Disk Cleanup'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'cleanmgr.exe'; Default = $null }
        @{ Path = $k; Name = 'SubCommands'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = "$k\shell\001open"; Name = 'MUIVerb'; Type = 'String'; Value = 'Open Disk Cleanup'; Default = $null }
        @{ Path = "$k\shell\001open"; Name = 'Icon'; Type = 'String'; Value = 'cleanmgr.exe'; Default = $null }
        @{ Path = "$k\shell\001open\command"; Name = '(default)'; Type = 'String'; Value = 'cleanmgr.exe'; Default = $null }
        @{ Path = "$k\shell\002temp"; Name = 'MUIVerb'; Type = 'String'; Value = 'Delete the temporary files'; Default = $null }
        @{ Path = "$k\shell\002temp\command"; Name = '(default)'; Type = 'String'; Default = $null
           Value = 'powershell.exe -NoProfile -Command "Start-Process -FilePath powershell.exe -ArgumentList ''-NoProfile'',''-Command'',''Remove-Item $env:TEMP\* -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item $env:SystemRoot\Temp\* -Recurse -Force -ErrorAction SilentlyContinue'' -Verb RunAs"' }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
