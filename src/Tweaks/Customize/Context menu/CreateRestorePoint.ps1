# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Create Restore Point" entry.
# Windows has no such key, so Revert deletes it. Checkpoint-Computer needs System Protection on: Tools › Setup ›
# Create a restore point turns it on (Core\Restore.ps1).
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariRestorePoint'
@{
    Id          = 'context-restore-point'
    Name        = 'Add Create restore point to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Create restore point, which makes one before the next change, asking for the administrator''s consent. System Protection has to be on, as Tools › Setup › Create a restore point turns it on.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Create restore point'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'rstrui.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Default = $null
           Value = 'powershell.exe -NoProfile -Command "Start-Process -FilePath powershell.exe -ArgumentList ''-NoProfile'',''-Command'',''Checkpoint-Computer -Description AkariOS -RestorePointType MODIFY_SETTINGS'' -Verb RunAs"' }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
