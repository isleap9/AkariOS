# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Reliability Monitor" entry.
# Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariReliability'
@{
    Id          = 'context-reliability-monitor'
    Name        = 'Add Reliability Monitor to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Reliability Monitor, a day-by-day graph of the crashes, failed installs and errors this PC logged, with the details behind each one.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Reliability Monitor'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'perfmon.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Value = 'perfmon.exe /rel'; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
