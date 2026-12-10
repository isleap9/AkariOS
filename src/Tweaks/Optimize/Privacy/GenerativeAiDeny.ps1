# From Winhance (PolyForm Shield, ideas only): its Privacy catalogue's "Deny generative AI access". Block app
# permissions and Block apps from the newer permissions already deny the on-device models; this is the other half,
# the generative AI permission Windows 11 24H2 added. Windows has no such values, so Revert deletes them.
@{
    Id          = 'privacy-generative-ai-deny'
    Name        = 'No app may use generative AI'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Description = 'Denies every app the generative AI permission Windows 11 24H2 added, so nothing this PC runs can send text or a picture to an AI model. The policy is a group policy; Pro or higher.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\generativeAI'; Name = 'Value'; Type = 'String'; Value = 'Deny'; Default = 'Allow' }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\AppPrivacy'; Name = 'LetAppsAccessGenerativeAI'; Type = 'DWord'; Value = 2; Default = $null }
    )
}
