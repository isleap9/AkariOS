# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PERFDECTHRESHOLD, "Processor performance decrease threshold" (54533251-82be-4824-96c1-47b60b740d00\12a0ab44-fe28-4fa9-b3bd-4b64f44960a6; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-decrease-threshold'
    Name        = 'Processor slow-down threshold'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'How idle the processor must be before it slows down. Lower holds its speed longer. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '5'; Label = '5%' }
        @{ Value = '10'; Label = '10%' }
        @{ Value = '20'; Label = '20%' }
        @{ Value = '30'; Label = '30%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '5'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '12a0ab44-fe28-4fa9-b3bd-4b64f44960a6' @('5', '10', '20', '30') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '12a0ab44-fe28-4fa9-b3bd-4b64f44960a6' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '12a0ab44-fe28-4fa9-b3bd-4b64f44960a6' 'Default' }
}
