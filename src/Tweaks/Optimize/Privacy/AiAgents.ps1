# From Winhance (PolyForm Shield, ideas only): its Privacy catalogue's "Disable Agent Connectors", "Disable Agent
# Workspaces" and "Disable Remote Agent Connectors" (the agents Windows 11 26H2 adds), in one Toggle. The Settings
# agent is privacy-settings-agent-off. Windows has no such values, so Revert deletes them.
@{
    Id          = 'privacy-ai-agents-off'
    Name        = 'AI agent connectors off'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Description = 'Turns off the connectors and workspaces an AI agent uses to reach your apps and files, and the remote connectors that reach beyond this PC. Group policies; Pro or higher.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name = 'DisableAgentConnectors'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name = 'DisableAgentWorkspaces'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name = 'DisableRemoteAgentConnectors'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
