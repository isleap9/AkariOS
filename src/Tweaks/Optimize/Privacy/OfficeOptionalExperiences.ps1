# From the native app (ADR 0014, N4). From Microsoft's Microsoft 365 Apps privacy controls (ControllerConnectedServicesEnabled: 1 on, 2 off). Missing (Windows default) = not set.
@{
    Id          = 'privacy-office-optional-experiences-off'
    Name        = 'Office: no optional connected experiences'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Description = 'Group policy for Microsoft 365 Apps: the optional online features (3D Maps, online pictures and the like) are off, and so are the Copilot features that count as optional.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Policies\Microsoft\office\16.0\common\privacy'; Name = 'ControllerConnectedServicesEnabled'; Type = 'DWord'; Value = 2; Default = $null }
    )
}
