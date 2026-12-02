# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings. Only its own entry of
# DirectXUserGlobalSettings, which also holds VRR (gaming-vrr-optimizations-off), Auto HDR and others: an Entry row.
@{
    Id          = 'gaming-windowed-optimizations'
    Name        = 'Optimizations for windowed games'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11'
    Description = 'Windowed and borderless games present like fullscreen ones (lower latency). The other graphics settings in the same value, such as Auto HDR, stay as they are.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences'; Name = 'DirectXUserGlobalSettings'; Type = 'String'; Entry = 'SwapEffectUpgradeEnable'; Value = '1'; Default = $null }
    )
}
