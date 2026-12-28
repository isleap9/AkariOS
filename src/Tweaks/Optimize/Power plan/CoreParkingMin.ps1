# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-core-parking-min'
    Name        = 'Minimum unparked CPU cores'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'The minimum percentage of CPU cores that stay active and responsive. 100% keeps every core unparked. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = '0%' }
        @{ Value = '5'; Label = '5%' }
        @{ Value = '10'; Label = '10%' }
        @{ Value = '25'; Label = '25%' }
        @{ Value = '50'; Label = '50%' }
        @{ Value = '100'; Label = '100%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '100'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '0cc5b647-c1df-4637-891a-dec35c318583' @('0', '5', '10', '25', '50', '100') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '0cc5b647-c1df-4637-891a-dec35c318583' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '0cc5b647-c1df-4637-891a-dec35c318583' 'Default' }
}