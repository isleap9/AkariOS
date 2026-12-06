# From the native app. Windows keeps Auto HDR as the AutoHDREnable entry of DirectXUserGlobalSettings, beside the
# windowed-games and VRR entries (through Akari Dash's gaming.auto-hdr): an Entry row, so the others stay. Revert
# removes the entry: Windows' default (off).
@{
    Id          = 'gaming-auto-hdr'
    Name        = 'Auto HDR'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Guided      = $false
    Description = 'DirectX 11 and 12 games made for normal (SDR) displays are shown in HDR on an HDR display. It costs a little GPU time; it does nothing without HDR turned on in Display settings.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences'; Name = 'DirectXUserGlobalSettings'; Type = 'String'; Entry = 'AutoHDREnable'; Value = '1'; Default = $null }
    )
}
