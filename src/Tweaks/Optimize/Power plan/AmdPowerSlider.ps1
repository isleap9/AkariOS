# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-amd-slider'
    Name        = 'AMD power slider'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Balances performance and battery life on AMD laptops: Battery Saver, Better Battery, Better Performance or Best Performance. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Battery saver' }
        @{ Value = '1'; Label = 'Better battery' }
        @{ Value = '2'; Label = 'Better performance' }
        @{ Value = '3'; Label = 'Best performance' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '3'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'c763b4ec-0e50-4b6b-9bed-2b92a6ee884e' '7ec1751b-60ed-4588-afb5-9819d3d77d90' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'c763b4ec-0e50-4b6b-9bed-2b92a6ee884e' '7ec1751b-60ed-4588-afb5-9819d3d77d90' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'c763b4ec-0e50-4b6b-9bed-2b92a6ee884e' '7ec1751b-60ed-4588-afb5-9819d3d77d90' 'Default' }
}