# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-javascript-timer'
    Name        = 'JavaScript timer frequency'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How often JavaScript timers fire in Internet Explorer and apps using its engine: less often saves power, full rate is smoother. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Maximum power saving' }
        @{ Value = '1'; Label = 'Maximum performance' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '1'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '02f815b5-a5cf-4c84-bf20-649d1f75d3d8' '4c793e7d-a264-42e1-87d3-7a0d2f523ccd' @('0', '1') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '02f815b5-a5cf-4c84-bf20-649d1f75d3d8' '4c793e7d-a264-42e1-87d3-7a0d2f523ccd' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '02f815b5-a5cf-4c84-bf20-649d1f75d3d8' '4c793e7d-a264-42e1-87d3-7a0d2f523ccd' 'Default' }
}