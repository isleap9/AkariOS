# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-energy-saver-policy'
    Name        = 'Energy Saver policy'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Requires    = 'Laptop'
    Description = 'Whether Energy Saver follows your own settings (User controlled) or saves as much power as possible (Aggressive). Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'User controlled' }
        @{ Value = '1'; Label = 'Aggressive' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' '5c5bb349-ad29-4ee2-9d0b-2b25270f7a81' @('0', '1') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' '5c5bb349-ad29-4ee2-9d0b-2b25270f7a81' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' '5c5bb349-ad29-4ee2-9d0b-2b25270f7a81' 'Default' }
}