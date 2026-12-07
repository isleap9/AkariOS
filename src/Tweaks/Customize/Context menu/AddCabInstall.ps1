# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# CABInstallContext: "Install" on .cab files (DISM /Add-Package, as administrator). Shown while Windows opens .cab files
# itself (another app taking them over hides it). Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\CABFolder\Shell\runas'
@{
    Id          = 'context-add-cab-install'
    Name        = 'Add Install to the .cab menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking an update package (.cab) shows Install, which adds it to Windows with DISM as administrator.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = '@shell32.dll,-10210'; Default = $null }
        @{ Path = $k; Name = 'HasLUAShield'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = "$k\Command"; Name = '(default)'; Type = 'String'; Value = 'cmd /c DISM.exe /Online /Add-Package /PackagePath:"%1" /NoRestart & pause'; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
