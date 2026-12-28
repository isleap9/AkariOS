# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-usb-hub-timeout'
    Name        = 'USB hub selective suspend timeout'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How long idle USB hubs wait before entering selective suspend, in milliseconds. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = '0 ms (immediate)' }
        @{ Value = '50'; Label = '50 ms' }
        @{ Value = '100'; Label = '100 ms' }
        @{ Value = '500'; Label = '500 ms' }
        @{ Value = '1000'; Label = '1 second' }
        @{ Value = '5000'; Label = '5 seconds' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '50'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '2a737441-1930-4402-8d77-b2bebba308a3' '0853a681-27c8-4100-a2fd-82013e970683' @('0', '50', '100', '500', '1000', '5000') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '2a737441-1930-4402-8d77-b2bebba308a3' '0853a681-27c8-4100-a2fd-82013e970683' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '2a737441-1930-4402-8d77-b2bebba308a3' '0853a681-27c8-4100-a2fd-82013e970683' 'Default' }
}