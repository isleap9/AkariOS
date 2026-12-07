# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# UseStoreOpenWith: the "Look for an app in the Microsoft Store" item is kept out of the Open with dialog.
@{
    Id          = 'explorer-no-store-open-with'
    Name        = 'No "Look in the Store" in Open with'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The "Look for an app in the Microsoft Store" option is removed from the Open with dialog, so unknown file types don''t send you to the Store.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Policies\Microsoft\Windows\Explorer'; Name = 'NoUseStoreOpenWith'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
