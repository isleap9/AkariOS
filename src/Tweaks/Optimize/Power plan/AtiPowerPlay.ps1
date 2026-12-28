# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-ati-powerplay'
    Name        = 'ATI PowerPlay profile'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Power management for older AMD Radeon graphics cards: maximum battery life, balanced or maximum performance. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Maximum battery life' }
        @{ Value = '1'; Label = 'Balanced' }
        @{ Value = '2'; Label = 'Maximum performance' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '2'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice 'f693fb01-e858-4f00-b20f-f30e12ac06d6' '191f65b5-d45c-4a4f-8aae-1ab8bfd980e6' @('0', '1', '2') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'f693fb01-e858-4f00-b20f-f30e12ac06d6' '191f65b5-d45c-4a4f-8aae-1ab8bfd980e6' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice 'f693fb01-e858-4f00-b20f-f30e12ac06d6' '191f65b5-d45c-4a4f-8aae-1ab8bfd980e6' 'Default' }
}