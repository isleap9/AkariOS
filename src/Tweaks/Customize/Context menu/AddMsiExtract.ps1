# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# MSIExtractContext: "Extract" on .msi files (msiexec's administrative install into "<file> extracted"). Windows has no
# such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\Msi.Package\shell\Extract'
@{
    Id          = 'context-add-msi-extract'
    Name        = 'Add Extract to the .msi menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking an installer (.msi) shows Extract, which unpacks its files into a folder next to it without installing.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = '@shell32.dll,-37514'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = '%SystemRoot%\System32\shell32.dll,-16817'; Default = $null }
        @{ Path = "$k\Command"; Name = '(default)'; Type = 'String'; Value = 'msiexec.exe /a "%1" /qb TARGETDIR="%1 extracted"'; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
