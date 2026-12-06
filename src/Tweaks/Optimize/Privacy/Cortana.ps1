# From the native app (ADR 0014, N4). From Microsoft's Experience policy CSP (AllowCortana, Search.admx). Missing (Windows default) = not set.
@{
    Id          = 'privacy-cortana-off'
    Name        = 'Cortana off'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Description = 'Group policy: Cortana is not allowed. Windows Search keeps working on this PC.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Windows Search'; Name = 'AllowCortana'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
