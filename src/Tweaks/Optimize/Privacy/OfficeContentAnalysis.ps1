# From the native app (ADR 0014, N4). From Microsoft's Microsoft 365 Apps privacy controls (UserContentDisabled: 1 on, 2 off). Missing (Windows default) = not set.
@{
    Id          = 'privacy-office-content-analysis-off'
    Name        = 'Office: no features that analyse your content'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'Group policy for Microsoft 365 Apps: nothing sends your documents to Microsoft to be analysed. Copilot in Word, Excel, PowerPoint, Outlook and OneNote stops working, and so do Designer, Editor and translation.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Policies\Microsoft\office\16.0\common\privacy'; Name = 'UserContentDisabled'; Type = 'DWord'; Value = 2; Default = $null }
    )
}
