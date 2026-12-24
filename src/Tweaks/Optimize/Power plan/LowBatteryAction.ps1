# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# BATACTIONLOW, "Low battery action" (e73a048d-bf27-4f12-9731-8b2076e8891f\d8742dcb-3e6a-4b3c-b3fe-374623cdcf06; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-low-battery-action'
    Name        = 'Low battery action'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Requires    = 'Laptop'
    Guided      = $false
    Description = 'Sets what the PC does when the battery reaches its low level: do nothing, sleep, hibernate or shut down. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Do nothing' }
        @{ Value = '1'; Label = 'Sleep' }
        @{ Value = '2'; Label = 'Hibernate' }
        @{ Value = '3'; Label = 'Shut down' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'e73a048d-bf27-4f12-9731-8b2076e8891f' 'd8742dcb-3e6a-4b3c-b3fe-374623cdcf06' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'e73a048d-bf27-4f12-9731-8b2076e8891f' 'd8742dcb-3e6a-4b3c-b3fe-374623cdcf06' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'e73a048d-bf27-4f12-9731-8b2076e8891f' 'd8742dcb-3e6a-4b3c-b3fe-374623cdcf06' 'Default' }
}
