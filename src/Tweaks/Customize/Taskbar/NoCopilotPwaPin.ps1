# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-no-copilot-pwa-pin'
    Name        = 'No pinned Copilot web app'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Hides the pinned Copilot web app shortcut from the taskbar, including on builds where Windows pins it automatically.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'CopilotPWAPin'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
