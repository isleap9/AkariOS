# From the native app. Microsoft's OneDrive policy "Prevent users from moving their Windows known folders to OneDrive"
# (through Akari Dash); missing is Windows' default.
@{
    Id          = 'privacy-onedrive-no-folder-backup'
    Name        = 'OneDrive leaves your folders alone'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'For a kept OneDrive, a group policy: it no longer asks to back up Desktop, Documents and Pictures, or moves them into OneDrive. Folders already there stay there.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\OneDrive'; Name = 'KFMBlockOptIn'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
