# From the native app (which runs it in C#: AkariOS.Tweaks/Optimize/Gaming/AutoColorManagement.cs). Settings > Display > Advanced display's "Automatically manage color for
# apps" (ElevenForum, through Akari Dash): AutoColorManagementEnabled = 1 in each display's MonitorDataStore subkey;
# missing = Windows decides (its default). Changed outside Settings, it takes effect after a restart.
@{
    Id          = 'gaming-auto-color-management'
    Name        = 'Automatically manage color for apps'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Guided      = $false
    Reboot      = $true
    Description = 'Windows corrects the colours of apps that are not colour managed, so they look right on wide-gamut and HDR displays. Some games can look different with it. Every display Windows has seen.'
    Detect      = {
        $store = 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MonitorDataStore'
        $v = @(Get-ChildItem -LiteralPath $store -ErrorAction SilentlyContinue | ForEach-Object { , (Get-AkariRegValue "$store\$($_.PSChildName)" 'AutoColorManagementEnabled') })
        if (-not $v.Count) { 'Unknown' } elseif (@($v | Where-Object { $_ -ne 1 }).Count -eq 0) { 'Optimized' } elseif (@($v | Where-Object { $null -ne $_ }).Count -eq 0) { 'Default' } else { 'Custom' }
    }
    Apply       = {
        $store = 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MonitorDataStore'
        Get-ChildItem -LiteralPath $store | ForEach-Object { Set-Reg "$store\$($_.PSChildName)" 'AutoColorManagementEnabled' 1 }
    }
    Revert      = {
        $store = 'HKLM:\SYSTEM\CurrentControlSet\Control\GraphicsDrivers\MonitorDataStore'
        Get-ChildItem -LiteralPath $store | ForEach-Object { Remove-Reg "$store\$($_.PSChildName)" 'AutoColorManagementEnabled' }
    }
}
