# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-wireless-mode'
    Name        = 'Wireless adapter power saving'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How aggressively the wireless adapter saves power. Maximum performance has the least latency. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Maximum performance' }
        @{ Value = '1'; Label = 'Low saving' }
        @{ Value = '2'; Label = 'Medium saving' }
        @{ Value = '3'; Label = 'Maximum saving' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '19cbb8fa-5279-450e-9fac-8a3d5fedd0c1' '12bbebe6-58d6-4636-95bb-3217ef867c1a' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '19cbb8fa-5279-450e-9fac-8a3d5fedd0c1' '12bbebe6-58d6-4636-95bb-3217ef867c1a' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '19cbb8fa-5279-450e-9fac-8a3d5fedd0c1' '12bbebe6-58d6-4636-95bb-3217ef867c1a' 'Default' }
}