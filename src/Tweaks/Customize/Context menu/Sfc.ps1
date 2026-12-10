# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "SFC /SCANNOW" entry. Windows has no such
# key, so Revert deletes it with everything in it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariSfc'
@{
    Id          = 'context-sfc'
    Name        = 'Add SFC /scannow to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows SFC /scannow, which checks the protected Windows files and repairs the broken ones, in a console of its own. About ten minutes.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'SFC /scannow'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'cmd.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Default = $null
           Value = 'powershell.exe -NoProfile -Command "Start-Process -FilePath cmd.exe -ArgumentList ''/s'',''/k'',''sfc /scannow'' -Verb RunAs"' }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
