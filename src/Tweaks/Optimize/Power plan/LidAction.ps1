# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# LIDACTION, "Lid close action" (4f971e89-eebd-4455-a8de-9e59040e7347\5ca83367-6e45-459f-a27b-476b1d01c936; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-lid-action'
    Name        = 'Closing the lid'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Requires    = 'Laptop'
    Description = 'What closing a laptops lid does. Do nothing keeps it running on an external display. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Do nothing' }
        @{ Value = '1'; Label = 'Sleep' }
        @{ Value = '2'; Label = 'Hibernate' }
        @{ Value = '3'; Label = 'Shut down' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '1'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '4f971e89-eebd-4455-a8de-9e59040e7347' '5ca83367-6e45-459f-a27b-476b1d01c936' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '4f971e89-eebd-4455-a8de-9e59040e7347' '5ca83367-6e45-459f-a27b-476b1d01c936' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '4f971e89-eebd-4455-a8de-9e59040e7347' '5ca83367-6e45-459f-a27b-476b1d01c936' 'Default' }
}
