# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# BATACTIONCRIT, "Critical battery action" (e73a048d-bf27-4f12-9731-8b2076e8891f\637ea02f-bbcb-4015-8e2c-a1c7b9c0b546; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-critical-battery-action'
    Name        = 'Critical battery action'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Caution'
    Requires    = 'Laptop'
    Guided      = $false
    Description = 'What the laptop does when the battery is nearly empty. Do nothing lets it run out, and unsaved work is lost. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Do nothing' }
        @{ Value = '1'; Label = 'Sleep' }
        @{ Value = '2'; Label = 'Hibernate' }
        @{ Value = '3'; Label = 'Shut down' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'e73a048d-bf27-4f12-9731-8b2076e8891f' '637ea02f-bbcb-4015-8e2c-a1c7b9c0b546' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'e73a048d-bf27-4f12-9731-8b2076e8891f' '637ea02f-bbcb-4015-8e2c-a1c7b9c0b546' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'e73a048d-bf27-4f12-9731-8b2076e8891f' '637ea02f-bbcb-4015-8e2c-a1c7b9c0b546' 'Default' }
}
