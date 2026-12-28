# Windows power setting on the active plan, plugged in and on battery alike.
@{
    Id          = 'power-usb3-link-pm'
    Name        = 'USB 3 link power management'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'How aggressively USB 3.0 ports enter low-power link states when idle. Off has the least latency. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Off' }
        @{ Value = '1'; Label = 'Minimal saving' }
        @{ Value = '2'; Label = 'Moderate saving' }
        @{ Value = '3'; Label = 'Maximum saving' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '2a737441-1930-4402-8d77-b2bebba308a3' 'd4e98f31-5ffe-4ce1-be31-1b38b384c009' @('0', '1', '2', '3') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '2a737441-1930-4402-8d77-b2bebba308a3' 'd4e98f31-5ffe-4ce1-be31-1b38b384c009' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '2a737441-1930-4402-8d77-b2bebba308a3' 'd4e98f31-5ffe-4ce1-be31-1b38b384c009' 'Default' }
}