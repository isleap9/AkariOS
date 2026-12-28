# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-cooling-policy'
    Name        = 'System cooling policy'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Whether Windows slows the processor first (passive) or speeds up the fans first (active) when the PC gets hot. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Passive' }
        @{ Value = '1'; Label = 'Active' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '1'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '94d3a615-a899-4ac5-ae2b-e4d8f634367f' @('0', '1') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '94d3a615-a899-4ac5-ae2b-e4d8f634367f' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '54533251-82be-4824-96c1-47b60b740d00' '94d3a615-a899-4ac5-ae2b-e4d8f634367f' 'Default' }
}