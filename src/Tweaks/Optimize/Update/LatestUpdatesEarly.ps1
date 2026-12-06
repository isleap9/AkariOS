# From the native app. Settings > Windows Update's "Get the latest updates as soon as they're available" (through Akari Dash).
@{
    Id          = 'update-latest-early'
    Name        = 'Get the latest updates early'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'This PC gets new features and non-security fixes before the general rollout, the faulty ones included. Settings > Windows Update has the same switch.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'; Name = 'IsContinuousInnovationOptedIn'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
