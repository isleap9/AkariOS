# Ported from AkariOS-Ultimate (FR33THY Ultimate) 8 Advanced\11 Mpo. Its Off option also turned off the windowed
# game optimizations (SwapEffectUpgradeEnable=0): that value belongs to gaming-windowed-optimizations.
@{
    Id          = 'display-mpo-off'
    Name        = 'Turn off multiplane overlay (MPO)'
    Section     = 'Advanced'
    Category    = 'Display'
    Risk        = 'Caution'
    Reboot      = $true
    Description = 'Turns off Multiplane Overlay (MPO) on every display, which can stop flicker, black screens and stutter on some GPUs at a small cost in GPU power and performance. Takes effect after a restart.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\Dwm'; Name = 'OverlayTestMode'; Type = 'DWord'; Value = 5; Default = $null }
    )
}
