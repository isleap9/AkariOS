# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-lock-position-size'
    Name        = 'Lock taskbar position and size'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Requires    = 'Win11-26H2'
    Description = 'Locks the taskbar to the bottom at its default size and disables the position and size options. Windows 11 26H2.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Explorer'; Name = 'DisableTaskbarPosition'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Explorer'; Name = 'DisableTaskbarSize'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
