# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'gaming-hags'
    Name        = 'Hardware-accelerated GPU scheduling'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    AkariOS     = $true
    Reboot      = $true
    Description = 'Enables Hardware-Accelerated GPU Scheduling (HAGS), letting the graphics card manage its own scheduling for lower latency on supported GPUs and drivers.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers'; Name = 'HwSchMode'; Type = 'DWord'; Value = 2; Default = $null }
    )
}
