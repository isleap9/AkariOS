# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PERFDECPOL, "Processor performance decrease policy" (54533251-82be-4824-96c1-47b60b740d00\40fbefc7-2e9d-4d25-a185-0cfd8574bac6; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-decrease-policy'
    Name        = 'Processor slow-down policy'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'How fast the processor slows down when it gets idle. Single step slows it gently. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Ideal' }
        @{ Value = '1'; Label = 'Single step' }
        @{ Value = '2'; Label = 'Rocket' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '1'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '40fbefc7-2e9d-4d25-a185-0cfd8574bac6' @('0', '1', '2') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '40fbefc7-2e9d-4d25-a185-0cfd8574bac6' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '40fbefc7-2e9d-4d25-a185-0cfd8574bac6' 'Default' }
}
