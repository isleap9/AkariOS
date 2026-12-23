# No drivers from Windows Update: the non-policy Device Metadata and DriverSearching values (Home and Pro) plus the
# WinMint-style policy rows (Pro also locks optional, featured and recommended updates). Merged from the two old
# Optimize > Update driver cards.
@{
    Id          = 'update-no-driver-updates'
    Name        = 'No drivers from Windows Update'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Caution'
    AkariOS     = $true
    Description = 'Windows Update stops replacing your drivers (keep the GPU driver you installed). The Device Metadata and DriverSearching values work on Home and Pro; the policy rows also hold back optional and featured updates on Pro. Install drivers yourself (Tools > Drivers).'
    Detect      = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Get-UpdateDriverState }
    Apply       = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateDrivers $true }
    Revert      = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateDrivers $false }
}
