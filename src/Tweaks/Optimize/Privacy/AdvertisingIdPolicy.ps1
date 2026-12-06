# From the native app (ADR 0014, N4). From Microsoft's Privacy policy CSP (DisableAdvertisingId). Missing (Windows default) = not set.
@{
    Id          = 'privacy-advertising-id-off'
    Name        = 'No advertising ID'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Description = 'Group policy: Windows gives apps no advertising ID, so they cannot use it to show you personalised ads, for every user.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AdvertisingInfo'; Name = 'DisabledByGroupPolicy'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
