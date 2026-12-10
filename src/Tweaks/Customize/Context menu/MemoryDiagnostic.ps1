# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Windows Memory Diagnostic" entry.
# Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariMemoryDiagnostic'
@{
    Id          = 'context-memory-diagnostic'
    Name        = 'Add Memory Diagnostic to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Memory Diagnostic, which tests the RAM at the next start and reports what it finds, for a PC that crashes or restarts on its own.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Windows Memory Diagnostic'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'mdsched.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Value = 'mdsched.exe'; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
