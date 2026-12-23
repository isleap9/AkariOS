# Microsoft Store app updates: the Store's own AutoDownload setting plus the policy, in one Toggle.
@{
    Id          = 'update-store-auto-update'
    Name        = 'No automatic Store app updates'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Microsoft Store apps update only when you ask. Writes the Store setting and its policy (the policy locks the switch on Pro).'
    Detect      = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Get-UpdateStoreState }
    Apply       = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateStore $true }
    Revert      = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateStore $false }
}
