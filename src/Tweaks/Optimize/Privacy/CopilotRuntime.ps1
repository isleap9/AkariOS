# From Winhance (PolyForm Shield, ideas only): its Privacy catalogue's "Disable Copilot Runtime", "Copilot
# unavailable" and "Disable Copilot nudges". Copilot and AI off (privacy-copilot-ai) turns the shell policy off; this
# stops the runtime underneath it. None of the three exists on a stock Windows, so Revert deletes them.
@{
    Id          = 'privacy-copilot-runtime-off'
    Name        = 'Copilot runtime off'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Description = 'What Copilot and AI off (privacy-copilot-ai) leaves: the runtime apps load to run Copilot on this PC, Copilot itself in the shell and the prompts Windows shows to bring it back. The policy is a group policy; Pro or higher.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name = 'AllowCopilotRuntime'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\Shell\Copilot'; Name = 'IsCopilotAvailable'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ShowCopilotNudges'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
