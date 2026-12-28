# Memory integrity (HVCI) as its own Toggle, like WinMint's Gaming & Performance security setting.
# Off = 0 / 0 / 0; Windows default = Enabled 1, Locked absent, WasEnabledBy 2. Needs VBS and a restart.
@{
    Id          = 'gaming-memory-integrity'
    Name        = 'Memory integrity (HVCI)'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Caution'
    Reboot      = $true
    Confirm     = 'Turning off memory integrity reduces system security. Select it anyway?'
    Description = 'Prevents malicious code from running inside high-security kernel processes (HVCI). Turning it off can help gaming performance but reduces system security. Needs virtualization-based security (VBS) and a restart.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'; Name = 'Enabled'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'; Name = 'Locked'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity'; Name = 'WasEnabledBy'; Type = 'DWord'; Value = 0; Default = 2 }
    )
}