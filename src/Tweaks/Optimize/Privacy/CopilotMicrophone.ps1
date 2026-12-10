# From Winhance (PolyForm Shield, ideas only): its Privacy catalogue's "Deny Copilot microphone". Windows keeps a
# consent value per app, so Revert deletes the two Copilot ones rather than putting a default back.
@{
    Id          = 'privacy-copilot-microphone-deny'
    Name        = 'Copilot may not use the microphone'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Description = 'Denies Copilot and the Microsoft 365 app the microphone, so a Copilot window or a meeting in Teams can''t listen in. The microphone stays on for every other app.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\Microsoft.Copilot_8wekyb3d8bbwe'; Name = 'Value'; Type = 'String'; Value = 'Deny'; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\microphone\Microsoft.MicrosoftOfficeHub_8wekyb3d8bbwe'; Name = 'Value'; Type = 'String'; Value = 'Deny'; Default = $null }
    )
}
