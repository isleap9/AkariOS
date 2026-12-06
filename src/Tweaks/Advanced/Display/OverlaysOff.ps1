# From the native app (ADR 0014, N7). From winutil (MIT, ChrisTitusTech) WPFMultiplaneOverlay "Fully Disabled" (GraphicsDrivers\DisableOverlays = 1, Enabled removes it); missing (Windows' default) = overlays on.
@{
    Id          = 'display-overlays-off'
    Name        = 'Hardware overlays off'
    Section     = 'Advanced'
    Category    = 'Display'
    Risk        = 'Caution'
    Guided      = $false
    Reboot      = $true
    Description = 'Turns off every hardware overlay, not only multiplane ones: can fix flicker and black screens on some GPUs, but costs a little performance and power. Takes effect after a restart.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers'; Name = 'DisableOverlays'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
