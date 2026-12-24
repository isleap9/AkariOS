# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\4 Context Menu. The per-user CLSID key overrides the
# new menu's handler; Revert deletes it again (an empty key left behind would keep the classic menu).
# Windows 11 26H2's redesigned menu (late 2026 updates) has a second handler: on builds that can have it, After writes
# the same override for it and Detect checks it too (Files\ClassicMenu.ps1). Revert deletes it on every build.
@{
    Id          = 'explorer-classic-context-menu'
    Name        = 'Classic right-click menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11'
    Explorer    = $true
    Description = 'Right-click shows the complete Windows context menu at once instead of hiding most commands behind "Show more options".'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32'; Name = '(default)'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}'; Value = 'Key'; Default = $null }
    )
    After       = {
        . "$AkariTweakDir\Files\ClassicMenu.ps1"
        if ($AkariMode -eq 'Revert') { Invoke-AkariRegistry $ClassicMenuNewRows Revert }
        elseif (Test-ClassicMenuNew (Get-AkariBuildRevision)) { Invoke-AkariRegistry $ClassicMenuNewRows Apply }
    }
    Detect      = {
        . "$AkariTweakDir\Files\ClassicMenu.ps1"
        Get-AkariRegistryState (Get-ClassicMenuRows @(
            @{ Path = 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32'; Name = '(default)'; Type = 'String'; Value = ''; Default = $null }
            @{ Path = 'HKCU:\Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}'; Value = 'Key'; Default = $null }
        ))
    }
}
