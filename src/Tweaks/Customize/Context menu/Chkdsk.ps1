# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "CHKDSK" entry, without its drive prompt:
# the system drive is what a desktop menu entry is for. Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariChkdsk'
$a = { param($n, $verb, $arg)
    @{ Path = "$k\shell\$n"; Name = 'MUIVerb'; Type = 'String'; Value = $verb; Default = $null }
    @{ Path = "$k\shell\$n"; Name = 'Icon'; Type = 'String'; Value = 'cmd.exe'; Default = $null }
    @{ Path = "$k\shell\$n\command"; Name = '(default)'; Type = 'String'; Default = $null
       Value = "powershell.exe -NoProfile -Command `"Start-Process -FilePath cmd.exe -ArgumentList '/s','/k',('chkdsk ' + `$env:SystemDrive + ' /$arg') -Verb RunAs`"" }
}
@{
    Id          = 'context-chkdsk'
    Name        = 'Add CHKDSK to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows a CHKDSK submenu for the system drive: check it, fix its errors (/F, which usually runs at the next start), or look for bad sectors (/R, an hour or more).'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'CHKDSK'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'cmd.exe'; Default = $null }
        @{ Path = $k; Name = 'SubCommands'; Type = 'String'; Value = ''; Default = $null }
        & $a '001check' 'Check the system drive' 'scan'
        & $a '002fix' 'Fix its errors (F)' 'f'
        & $a '003sectors' 'Look for bad sectors (R, slow)' 'r'
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
