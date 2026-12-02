# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings: the VRROptimizeEnable=0 entry
# it wrote with gaming-windowed-optimizations' (an Entry row of DirectXUserGlobalSettings; Akari Dash's
# gaming.vrr-optimizations). Revert removes the entry: Windows decides again.
@{
    Id          = 'gaming-vrr-optimizations-off'
    Name        = 'No VRR optimizations for older games'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11'
    Description = 'Windows no longer forces variable refresh rate (G-SYNC, FreeSync) onto older DirectX 10 and 11 games; each game uses it as it sets it. Fewer games stutter or flicker.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences'; Name = 'DirectXUserGlobalSettings'; Type = 'String'; Entry = 'VRROptimizeEnable'; Value = '0'; Default = $null }
    )
}
