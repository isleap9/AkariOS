# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'system-bsod-details'
    Name        = 'Details on blue screens'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Blue screens show the technical stop code and faulting driver details instead of only the sad face and a short message.'
    Registry    = @(
        @{ Path = 'HKLM:\System\CurrentControlSet\Control\CrashControl'; Name = 'DisplayParameters'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
