# Delivery Optimization: the WinMint-style 4-state Choice. The Windows Update service account's own DownloadMode is
# the Home-safe setting; the policy DODownloadMode locks it on Pro. Default removes both.
@{
    Id          = 'update-delivery-optimization'
    Name        = 'Delivery Optimization'
    Section     = 'Optimize'
    Category    = 'Update'
    Kind        = 'Choice'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Whether Windows shares downloaded updates with other PCs. No sharing (AkariOS): Windows downloads only from Microsoft, never from or to other PCs. LAN devices (1) and LAN and internet devices (3) share more, by policy on Pro; Windows default removes both values.'
    Choices     = @(
        @{ Value = 'Disabled'; Label = 'No sharing, Microsoft only (AkariOS)' }
        @{ Value = 'Default'; Label = 'Windows default' }
        @{ Value = 'LanOnly'; Label = 'Share on the local network only' }
        @{ Value = 'LanAndInternet'; Label = 'Share on the local network and internet' }
    )
    Recommended = 'Disabled'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Get-UpdateDeliveryMode }
    Apply       = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateDeliveryMode $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\UpdateSettings.ps1"; Set-UpdateDeliveryMode 'Default' }
}
