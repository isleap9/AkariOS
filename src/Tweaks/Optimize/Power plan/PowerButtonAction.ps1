# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# PBUTTONACTION, "Power button action" (4f971e89-eebd-4455-a8de-9e59040e7347\7648efa3-dd9c-4e3e-b566-50f929386280; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-button-action'
    Name        = 'Power button'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Sets what pressing the PC''s physical power button does: sleep, shut down, hibernate or do nothing. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Do nothing' }
        @{ Value = '1'; Label = 'Sleep' }
        @{ Value = '2'; Label = 'Hibernate' }
        @{ Value = '3'; Label = 'Shut down' }
        @{ Value = '4'; Label = 'Turn off the display' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '3'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '4f971e89-eebd-4455-a8de-9e59040e7347' '7648efa3-dd9c-4e3e-b566-50f929386280' @('0', '1', '2', '3', '4') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '4f971e89-eebd-4455-a8de-9e59040e7347' '7648efa3-dd9c-4e3e-b566-50f929386280' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '4f971e89-eebd-4455-a8de-9e59040e7347' '7648efa3-dd9c-4e3e-b566-50f929386280' 'Default' }
}
