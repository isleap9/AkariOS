# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'network-no-ics-control'
    Name        = 'Others can''t control a shared connection'
    Section     = 'Optimize'
    Category    = 'Network'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Turns off Internet Connection Sharing''s ability for other network users to change or stop a connection you are sharing.'
    Registry    = @(
        @{ Path = 'HKLM:\System\ControlSet001\Control\Network\SharedAccessConnection'; Name = 'EnableControl'; Type = 'DWord'; Value = 0; Default = 1 }
    )
}
