# From the native app. Microsoft's Copilot app policies (through Akari Dash); missing is what Copilot decides.
@{
    Id          = 'privacy-copilot-limits'
    Name        = 'Copilot app: no browsing, no actions'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'For a kept Copilot app, group policies: it opens pages in your browser instead of inside itself, and takes no actions for you.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Copilot'; Name = 'BrowsingEnabled'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Copilot'; Name = 'CopilotCoworkToolActionsEnabled'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
