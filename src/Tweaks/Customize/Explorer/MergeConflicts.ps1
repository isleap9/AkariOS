# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) MergeConflicts; missing (Windows default) = hidden.
@{
    Id          = 'explorer-show-merge-conflicts'
    Name        = 'Ask about folder merge conflicts'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Copying a folder onto one with the same name asks about each file that is in both, instead of merging the folders without asking.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'HideMergeConflicts'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
