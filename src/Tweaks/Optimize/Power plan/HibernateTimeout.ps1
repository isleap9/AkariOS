# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# HIBERNATEIDLE, "Hibernate after" (238c9fa8-0aad-41ed-83f4-97be242c8f20\9d7815a6-7ee4-497e-8888-515a05f02364; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-hibernate-timeout'
    Name        = 'Hibernate after'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How long the PC sleeps before it hibernates. Only matters with hibernation on. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Never' }
        @{ Value = '3600'; Label = '1 hour' }
        @{ Value = '10800'; Label = '3 hours' }
        @{ Value = '21600'; Label = '6 hours' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '238c9fa8-0aad-41ed-83f4-97be242c8f20' '9d7815a6-7ee4-497e-8888-515a05f02364' @('0', '3600', '10800', '21600') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '238c9fa8-0aad-41ed-83f4-97be242c8f20' '9d7815a6-7ee4-497e-8888-515a05f02364' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '238c9fa8-0aad-41ed-83f4-97be242c8f20' '9d7815a6-7ee4-497e-8888-515a05f02364' 'Default' }
}
