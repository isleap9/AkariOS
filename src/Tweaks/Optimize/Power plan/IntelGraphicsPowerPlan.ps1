# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-intel-graphics'
    Name        = 'Intel graphics power plan'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Balances Intel integrated graphics performance against battery life. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Maximum battery life' }
        @{ Value = '1'; Label = 'Balanced' }
        @{ Value = '2'; Label = 'Maximum performance' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '2'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '44f3beca-a7c0-460e-9df2-bb8b99e0cba6' '3619c3f2-afb2-4afc-b0e9-e7fef372de36' @('0', '1', '2') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '44f3beca-a7c0-460e-9df2-bb8b99e0cba6' '3619c3f2-afb2-4afc-b0e9-e7fef372de36' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '44f3beca-a7c0-460e-9df2-bb8b99e0cba6' '3619c3f2-afb2-4afc-b0e9-e7fef372de36' 'Default' }
}