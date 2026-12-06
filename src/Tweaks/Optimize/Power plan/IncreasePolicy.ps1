# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PERFINCPOL, "Processor performance increase policy" (54533251-82be-4824-96c1-47b60b740d00\465e1f50-b610-473a-ab58-00d1077dc418; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-increase-policy'
    Name        = 'Processor speed-up policy'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'How fast the processor speeds up when it gets busy. Rocket goes straight to full speed. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Ideal' }
        @{ Value = '1'; Label = 'Single step' }
        @{ Value = '2'; Label = 'Rocket' }
        @{ Value = '3'; Label = 'Ideal aggressive' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '2'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '465e1f50-b610-473a-ab58-00d1077dc418' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '465e1f50-b610-473a-ab58-00d1077dc418' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '465e1f50-b610-473a-ab58-00d1077dc418' 'Default' }
}
