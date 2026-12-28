# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-sharing-media'
    Name        = 'When sharing media'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Whether the PC may sleep while sharing media over the network: let it sleep, keep it awake, or use Away Mode. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Let the PC sleep' }
        @{ Value = '1'; Label = 'Keep the PC awake' }
        @{ Value = '2'; Label = 'Allow Away Mode' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '1'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '9596fb26-9850-41fd-ac3e-f7c3c00afd4b' '03680956-93bc-4294-bba6-4e0f09bb717f' @('0', '1', '2') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '9596fb26-9850-41fd-ac3e-f7c3c00afd4b' '03680956-93bc-4294-bba6-4e0f09bb717f' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '9596fb26-9850-41fd-ac3e-f7c3c00afd4b' '03680956-93bc-4294-bba6-4e0f09bb717f' 'Default' }
}