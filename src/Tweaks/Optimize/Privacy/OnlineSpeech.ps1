# From the native app (ADR 0014, N4). From Microsoft's Privacy policy CSP (AllowInputPersonalization, Regional and Language Options). Missing (Windows default) = not set.
@{
    Id          = 'privacy-online-speech-off'
    Name        = 'No online speech recognition'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Description = 'Group policy: speech is not sent to Microsoft for recognition. Voice typing and dictation that need the cloud stop working.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\InputPersonalization'; Name = 'AllowInputPersonalization'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
