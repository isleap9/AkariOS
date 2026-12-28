# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-energy-saver-level'
    Name        = 'Energy Saver at battery level'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Requires    = 'Laptop'
    Description = 'The battery percentage at which Energy Saver turns on automatically. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = '0%' }
        @{ Value = '10'; Label = '10%' }
        @{ Value = '20'; Label = '20%' }
        @{ Value = '30'; Label = '30%' }
        @{ Value = '40'; Label = '40%' }
        @{ Value = '50'; Label = '50%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '30'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' 'e69653ca-cf7f-4f05-aa73-cb833fa90ad4' @('0', '10', '20', '30', '40', '50') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' 'e69653ca-cf7f-4f05-aa73-cb833fa90ad4' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'de830923-a562-41af-a086-e3a2c6bad2da' 'e69653ca-cf7f-4f05-aa73-cb833fa90ad4' 'Default' }
}