# From the native app. The Configure Automatic Updates policy NoAutoRebootWithLoggedOnUsers (Microsoft's Windows Update policy
# documentation, through Akari Dash); Windows Home doesn't read it.
@{
    Id          = 'update-no-restart-signed-in'
    Name        = 'No automatic restart while signed in'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Safe'
    Requires    = 'Pro'
    Description = 'Windows waits for you to restart after an update instead of restarting on its own while someone is signed in, also in the middle of a game. The update is only in force once you restart.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU'; Name = 'NoAutoRebootWithLoggedOnUsers'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
