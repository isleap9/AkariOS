# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-extended-hover-time'
    Name        = 'Auto-hide reveal delay'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Sets how long the pointer must stay at a screen edge before an auto-hidden taskbar slides into view. Values range from 1 ms to 400 ms.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ExtendedUIHoverTime'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 1; Label = '1 ms (immediate)' }
        @{ Value = 10; Label = '10 ms (very quick)' }
        @{ Value = 50; Label = '50 ms (quick)' }
        @{ Value = 100; Label = '100 ms (moderate)' }
        @{ Value = 200; Label = '200 ms' }
        @{ Value = 400; Label = '400 ms (default)' }
    )
    Recommended = 50
    Default     = $null
}
