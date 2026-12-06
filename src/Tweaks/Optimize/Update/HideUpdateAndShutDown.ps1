# From the native app. The policy NoAUShutdownOption, "Do not display 'Install Updates and Shut Down'" (Microsoft's Windows
# Update policy documentation, through Akari Dash).
@{
    Id          = 'update-hide-shutdown-option'
    Name        = 'No Update and shut down in the power menu'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    Requires    = 'Pro'
    Guided      = $false
    Description = 'The power menu keeps plain Shut down and Restart while an update waits, so a click never starts a long update by mistake. The update still installs at a later restart.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'; Name = 'NoAUShutdownOption'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
