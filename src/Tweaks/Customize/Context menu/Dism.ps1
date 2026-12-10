# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "DISM" entry, with its four commands.
# A submenu of the image checks, each in an elevated console. Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariDism'
$a = { param($n, $verb, $arg)
    @{ Path = "$k\shell\$n"; Name = 'MUIVerb'; Type = 'String'; Value = $verb; Default = $null }
    @{ Path = "$k\shell\$n"; Name = 'Icon'; Type = 'String'; Value = 'dism.exe'; Default = $null }
    @{ Path = "$k\shell\$n\command"; Name = '(default)'; Type = 'String'; Value = "powershell.exe -NoProfile -Command `"Start-Process -FilePath cmd.exe -ArgumentList '/s','/k','dism /Online /Cleanup-Image /$arg' -Verb RunAs`""; Default = $null }
}
@{
    Id          = 'context-dism'
    Name        = 'Add DISM to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows a DISM submenu: CheckHealth (is anything wrong), ScanHealth (a deeper scan), RestoreHealth (repairs the image Windows Update reads from) and StartComponentCleanup (drops superseded updates).'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'DISM'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'dism.exe'; Default = $null }
        @{ Path = $k; Name = 'SubCommands'; Type = 'String'; Value = ''; Default = $null }
        & $a '001health' 'Check health (quick)' 'CheckHealth'
        & $a '002scan' 'Scan health (deep)' 'ScanHealth'
        & $a '003repair' 'Restore health (repair)' 'RestoreHealth'
        & $a '004cleanup' 'Clean up the component store' 'StartComponentCleanup'
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
