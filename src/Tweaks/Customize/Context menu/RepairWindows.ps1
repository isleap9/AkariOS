# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Repair Windows (DISM + SFC)" entry.
# Right-clicking the desktop runs DISM's repair and then SFC in one elevated console, so the output stays readable.
# Windows has no such key, so Revert deletes it with everything in it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariRepairWindows'
@{
    Id          = 'context-repair-windows'
    Name        = 'Add Repair Windows to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Repair Windows, which runs DISM''s RestoreHealth and then SFC in one console, asking for the administrator''s consent. Both repair the files Windows needs; it takes ten to thirty minutes.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Repair Windows (DISM + SFC)'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'powershell.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Default = $null
           Value = 'powershell.exe -NoProfile -Command "Start-Process -FilePath cmd.exe -ArgumentList ''/s'',''/k'',''DISM /Online /Cleanup-Image /RestoreHealth & sfc /scannow'' -Verb RunAs"' }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
