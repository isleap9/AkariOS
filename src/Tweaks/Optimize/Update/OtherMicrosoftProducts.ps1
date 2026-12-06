# From the native app. Settings > Windows Update > Advanced options' "Receive updates for other Microsoft products" (through
# Akari Dash).
@{
    Id          = 'update-other-products'
    Name        = 'Updates for other Microsoft products'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Windows Update also brings updates for other Microsoft software, such as Office and some Microsoft drivers. Off, each of them updates itself, or not at all.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'; Name = 'AllowMUUpdateService'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
