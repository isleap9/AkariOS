# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-energy-saver-brightness'
    Name        = 'Energy Saver screen brightness'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Requires    = 'Laptop'
    Description = 'How bright the screen stays while Energy Saver is active, as a percentage of normal brightness. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = '0%' }
        @{ Value = '25'; Label = '25%' }
        @{ Value = '50'; Label = '50%' }
        @{ Value = '70'; Label = '70%' }
        @{ Value = '100'; Label = '100%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '70'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' '13d09884-f74e-474a-a852-b6bde8ad03a8' @('0', '25', '50', '70', '100') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' '13d09884-f74e-474a-a852-b6bde8ad03a8' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' '13d09884-f74e-474a-a852-b6bde8ad03a8' 'Default' }
}