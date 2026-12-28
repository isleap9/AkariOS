# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-video-quality-bias'
    Name        = 'Video playback quality bias'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Prioritises smooth video playback over battery life when watching videos. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Favour power saving' }
        @{ Value = '1'; Label = 'Favour playback quality' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '1'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '9596fb26-9850-41fd-ac3e-f7c3c00afd4b' '10778347-1370-4ee0-8bbd-33bdacaade49' @('0', '1') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '9596fb26-9850-41fd-ac3e-f7c3c00afd4b' '10778347-1370-4ee0-8bbd-33bdacaade49' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '9596fb26-9850-41fd-ac3e-f7c3c00afd4b' '10778347-1370-4ee0-8bbd-33bdacaade49' 'Default' }
}