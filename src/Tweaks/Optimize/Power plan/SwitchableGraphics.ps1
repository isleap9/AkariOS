# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-switchable-graphics'
    Name        = 'Switchable graphics GPU preference'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Chooses integrated graphics for battery life or the dedicated GPU for performance on hybrid-graphics laptops. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Maximise battery life' }
        @{ Value = '1'; Label = 'Favour power saving' }
        @{ Value = '2'; Label = 'Maximise performance' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '2'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'e276e160-7cb0-43c6-b20b-73f5dce39954' 'a1662ab2-9d34-4e53-ba8b-2639b9e20857' @('0', '1', '2') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'e276e160-7cb0-43c6-b20b-73f5dce39954' 'a1662ab2-9d34-4e53-ba8b-2639b9e20857' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'e276e160-7cb0-43c6-b20b-73f5dce39954' 'a1662ab2-9d34-4e53-ba8b-2639b9e20857' 'Default' }
}