# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-core-parking-max'
    Name        = 'Maximum unparked CPU cores'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'The maximum percentage of CPU cores allowed to stay active. 100% lets every core be used. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = '0%' }
        @{ Value = '25'; Label = '25%' }
        @{ Value = '50'; Label = '50%' }
        @{ Value = '75'; Label = '75%' }
        @{ Value = '100'; Label = '100%' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '100'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' 'ea062031-0e34-4ff1-9b6d-eb1059334028' @('0', '25', '50', '75', '100') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' 'ea062031-0e34-4ff1-9b6d-eb1059334028' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' 'ea062031-0e34-4ff1-9b6d-eb1059334028' 'Default' }
}