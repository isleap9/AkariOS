# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Battery Report" entry. Windows has no
# such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariBatteryReport'
@{
    Id          = 'context-battery-report'
    Name        = 'Add Battery report to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Battery report: Windows writes the battery''s history and health to a page in the temporary folder and opens it. Laptops only; a desktop PC has no battery to report.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Battery report'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'powercfg.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Default = $null
           Value = 'powershell.exe -NoProfile -Command "$o = Join-Path $env:TEMP ''battery-report.html''; powercfg /batteryreport /output $o; Start-Process $o"' }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
