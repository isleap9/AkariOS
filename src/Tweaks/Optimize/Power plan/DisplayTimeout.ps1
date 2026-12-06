# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# VIDEOIDLE, "Turn off display after" (7516b95f-f776-4464-8c53-06167f40cc99\3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-display-timeout'
    Name        = 'Turn off the display after'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How long the PC sits idle before the screen turns off. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Never' }
        @{ Value = '300'; Label = '5 minutes' }
        @{ Value = '600'; Label = '10 minutes' }
        @{ Value = '900'; Label = '15 minutes' }
        @{ Value = '1800'; Label = '30 minutes' }
        @{ Value = '3600'; Label = '1 hour' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '600'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '7516b95f-f776-4464-8c53-06167f40cc99' '3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e' @('0', '300', '600', '900', '1800', '3600') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '7516b95f-f776-4464-8c53-06167f40cc99' '3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '7516b95f-f776-4464-8c53-06167f40cc99' '3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e' 'Default' }
}
