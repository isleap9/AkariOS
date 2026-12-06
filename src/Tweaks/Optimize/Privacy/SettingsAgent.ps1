# From the native app (ADR 0014, N4). From Microsoft's WindowsAI policy CSP (DisableSettingsAgent). Missing (Windows default) = not set.
@{
    Id          = 'privacy-settings-agent-off'
    Name        = 'No AI agent in Settings search'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Group policy: the search box in Settings does not use the AI agent. Windows reads it on Enterprise and Education, in newer builds.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsAI'; Name = 'DisableSettingsAgent'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
