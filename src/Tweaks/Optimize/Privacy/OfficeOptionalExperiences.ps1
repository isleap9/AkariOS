# From the native app (ADR 0014, N4). From Microsoft's Microsoft 365 Apps privacy controls: no optional
# connected experiences (ControllerConnectedServicesEnabled: 2) and no content analysis / Copilot in Office
# (UserContentDisabled: 2). Missing (Windows default) = not set.
@{
    Id          = 'privacy-office-optional-experiences-off'
    Name        = 'Office: no connected experiences or content analysis'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'Group policy for Microsoft 365 Apps: optional online features are off, nothing sends documents to Microsoft to be analysed, and Copilot in Word, Excel, PowerPoint, Outlook and OneNote, Designer, Editor and translation stop working.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Policies\Microsoft\office\16.0\common\privacy'; Name = 'ControllerConnectedServicesEnabled'; Type = 'DWord'; Value = 2; Default = $null }
        @{ Path = 'HKCU:\Software\Policies\Microsoft\office\16.0\common\privacy'; Name = 'UserContentDisabled'; Type = 'DWord'; Value = 2; Default = $null }
    )
}
