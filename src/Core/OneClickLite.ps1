# One-click Lite's picks (the native OneClickPicks' Lite half; dot-sourced by Presets.ps1): the AkariOS Lite preset
# (Presets\AkariOS-Lite.json, the AkariOS lite setup script) with each part it asks about kept or left out. All pure.

$AkariLitePreset = 'AkariOS Lite'
$AkariLiteBrowser = 'install-google-chrome'
$AkariLiteWebView2 = 'remove-webview2'
$AkariLitePriority = 'win32-priority-separation'

# a pick -> what its $false leaves out of the preset; the Store apps (RemoveApps, RemoveXbox) are worked out from their ids
$AkariLiteParts = [ordered]@{
    Install7Zip = @('install-7-zip'); RemoveApps = @(); RemoveXbox = @('lite-xbox', 'lite-xbox-services', 'lite-xbox-tasks')
    RemoveOneDrive = @('remove-onedrive', 'lite-onedrive-policy'); Location = @('lite-location'); AppPermissions = @('lite-app-permissions')
    BackgroundApps = @('lite-background-apps'); ClipboardHistory = @('lite-clipboard-history'); DefenderSamples = @('lite-defender-samples')
    DarkTheme = @('lite-dark-theme'); Transparency = @('lite-transparency'); ShowFiles = @('lite-show-files')
    ExplorerThisPc = @('lite-explorer-this-pc'); ClassicContextMenu = @('lite-classic-context-menu'); CleanTaskbar = @('lite-clean-taskbar')
    MouseKeys = @('lite-mouse-keys'); SharedAccess = @('lite-sharedaccess'); PowerUltimate = @('power-ultimate-plan')
    UsbSuspend = @('lite-usb-suspend'); Hibernate = @('power-hibernate-off'); Priority = @($AkariLitePriority)
    BitLocker = @('lite-bitlocker-prevent', 'performance-bitlocker-off'); MemoryCompression = @('disable-memory-compression')
    CleanTemp = @('lite-clean-temp'); ReservedStorage = @('lite-reserved-storage'); DiskCleanup = @('lite-disk-cleanup')
}

# the recommended picks: every part on (no power plan on a laptop), WebView2 kept. Lite = $true tells them from
# New-AkariOneClickPicks'. Browser = an install Tweak's id, '' = none.
function New-AkariLitePicks([string]$Chassis = 'Desktop') {
    $p = @{ Lite = $true; Browser = $AkariLiteBrowser; Chassis = $Chassis; WebView2 = $false }
    foreach ($k in $AkariLiteParts.Keys) { $p[$k] = $true }
    if ($Chassis -eq 'Laptop') { $p.PowerUltimate = $false }
    $p
}

# the preset with the picks: the browser in Chrome's place; Microsoft Edge removed only when another browser is
# installed (WebView2 too when asked). Skip = the ids left out. A copy: the preset is left alone.
function Get-AkariLitePreset($Preset, $Picks) {
    $browser = [string]$Picks.Browser
    $removeEdge = $browser -and $browser -ne $AkariOneClickEdge
    $xbox = @($AkariOneClickXbox | ForEach-Object { "appx/$_" })
    $drop = @{}
    foreach ($k in $AkariLiteParts.Keys) { if (-not $Picks[$k]) { foreach ($id in $AkariLiteParts[$k]) { $drop[$id] = $true } } }
    $entries = [Collections.Generic.List[object]]::new()
    $skip = [Collections.Generic.List[string]]::new()
    foreach ($e in @($Preset.Entries)) {
        $id = [string]$e.Id
        $x = $e.Clone()
        if ($id -eq $AkariLiteBrowser -and $browser) { $x.Id = $browser; $entries.Add($x); continue }
        $out = if ($id -eq $AkariLiteBrowser) { $true }
               elseif ($id -eq $AkariOneClickRemoveEdge) { -not $removeEdge }
               elseif ($id -in $xbox) { -not $Picks.RemoveXbox }
               elseif ($id -like 'appx/*') { -not $Picks.RemoveApps }
               else { $drop.ContainsKey($id) }
        if ($out) { $skip.Add($id); continue }
        $entries.Add($x)
        if ($id -eq $AkariOneClickRemoveEdge -and $Picks.WebView2) { $entries.Add(@{ Id = $AkariLiteWebView2; HasValue = $false; Phase = $e.Phase }) }
    }
    $p = $Preset.Clone()
    $p.Entries = $entries.ToArray()
    $p.Skip = $skip.ToArray()
    $p
}

# what the picks change, as lines for akari.log
function Get-AkariLiteNotes($Picks) {
    if (-not $Picks.Browser) { 'One-click Lite: no browser installed.'; 'One-click Lite: Microsoft Edge and WebView2 kept.' }
    else {
        "One-click Lite: browser $($Picks.Browser)."
        if ($Picks.Browser -eq $AkariOneClickEdge) { 'One-click Lite: Microsoft Edge kept.' }
        elseif ($Picks.WebView2) { 'One-click Lite: Microsoft Edge and WebView2 removed.' }
        else { 'One-click Lite: Microsoft Edge removed, WebView2 kept.' }
    }
    if ($Picks.Priority) { 'One-click Lite: Win32PrioritySeparation set to 0x26.' } else { 'One-click Lite: Win32PrioritySeparation left as it is.' }
    if ($Picks.PowerUltimate) { 'One-click Lite: the AkariOS Power Plan is used.' } else { 'One-click Lite: the power plan is left as it is.' }
}
