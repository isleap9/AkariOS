# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) RestorePreviousFolders; missing (Windows default) = off.
@{
    Id          = 'explorer-restore-folders'
    Name        = 'Reopen folder windows at sign-in'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Reopens the File Explorer windows that were left open when you signed out or restarted at the next sign-in.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'PersistBrowsers'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
