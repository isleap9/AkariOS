# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PERFBOOSTMODE, "Processor performance boost mode" (54533251-82be-4824-96c1-47b60b740d00\be337238-0d82-4146-a960-4f3749d470c7; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-boost-mode'
    Name        = 'Processor boost mode'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Sets how the processor boosts above its base speed: disabled, enabled or aggressive. Applies to the current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Disabled' }
        @{ Value = '1'; Label = 'Enabled' }
        @{ Value = '2'; Label = 'Aggressive' }
        @{ Value = '3'; Label = 'Efficient enabled' }
        @{ Value = '4'; Label = 'Efficient aggressive' }
        @{ Value = '5'; Label = 'Aggressive at guaranteed' }
        @{ Value = '6'; Label = 'Efficient aggressive at guaranteed' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '2'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' 'be337238-0d82-4146-a960-4f3749d470c7' @('0', '1', '2', '3', '4', '5', '6') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' 'be337238-0d82-4146-a960-4f3749d470c7' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' 'be337238-0d82-4146-a960-4f3749d470c7' 'Default' }
}
