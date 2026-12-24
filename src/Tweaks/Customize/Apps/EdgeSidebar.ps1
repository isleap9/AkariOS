# From the native app (ADR 0014, N4). From Microsoft's Edge policy reference (HubsSidebarEnabled). Missing (Windows default) = not set.
@{
    Id          = 'apps-edge-sidebar-off'
    Name        = 'Microsoft Edge: no sidebar'
    Section     = 'Customize'
    Category    = 'Apps'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'For a kept Microsoft Edge, a group policy removes the sidebar on the right of the window, including its search, shopping and tools pane.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Policies\Microsoft\Edge'; Name = 'HubsSidebarEnabled'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
