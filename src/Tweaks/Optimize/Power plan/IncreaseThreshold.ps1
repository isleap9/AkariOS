# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PERFINCTHRESHOLD, "Processor performance increase threshold" (54533251-82be-4824-96c1-47b60b740d00\06cadf0e-64ed-448a-8927-ce7bf90eb35d; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-increase-threshold'
    Name        = 'Processor speed-up threshold'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'How busy the processor must be before it speeds up. Lower reacts sooner. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '10'; Label = '10%' }
        @{ Value = '30'; Label = '30%' }
        @{ Value = '60'; Label = '60%' }
        @{ Value = '90'; Label = '90%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '10'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '06cadf0e-64ed-448a-8927-ce7bf90eb35d' @('10', '30', '60', '90') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '06cadf0e-64ed-448a-8927-ce7bf90eb35d' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '06cadf0e-64ed-448a-8927-ce7bf90eb35d' 'Default' }
}
