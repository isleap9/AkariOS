# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\29 Power Plan (One-click does the same).
@{
    Id          = 'power-fast-startup-off'
    Name        = 'Fast startup off'
    Section     = 'Optimize'
    Category    = 'Power'
    Risk        = 'Safe'
    AkariOS     = $true
    Reboot      = $true
    Description = 'Turns off Fast Startup (hybrid shutdown), so Shut down closes the kernel and drivers cleanly and the next startup starts everything fresh.'
    Registry    = @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\Session Manager\Power'; Name = 'HiberbootEnabled'; Type = 'DWord'; Value = 0; Default = 1 }
}
