# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PROCTHROTTLEMIN, "Minimum processor state" (54533251-82be-4824-96c1-47b60b740d00\893dee8e-2bef-41e0-89c6-b55d0929964c; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-processor-min'
    Name        = 'Minimum processor state'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'The lowest speed the processor drops to, as a share of its full speed. 100% keeps it ready, at the cost of more power and heat. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = '0%' }
        @{ Value = '5'; Label = '5%' }
        @{ Value = '50'; Label = '50%' }
        @{ Value = '100'; Label = '100%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '100'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '893dee8e-2bef-41e0-89c6-b55d0929964c' @('0', '5', '50', '100') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '893dee8e-2bef-41e0-89c6-b55d0929964c' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '893dee8e-2bef-41e0-89c6-b55d0929964c' 'Default' }
}
