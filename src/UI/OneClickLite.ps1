# One-click's two setups on the Install AkariOS page, Standard and Lite (dot-sourced by Steps.ps1): Lite's questions and
# phases, and what each setup's confirmation says (the native OneClickPicks.LiteQuestions and OneClickText). All pure.

$AkariLitePhases = @(
    @('Prepare', 'Makes a restore point, installs your browser, 7-Zip and the Visual C++ runtimes'),
    @('Debloat and tweaks', 'Removes the lite app list, OneDrive, Xbox and optionally Edge/WebView2; applies the lite script''s privacy, interface, system, services, tasks, power and cleanup settings'))

$AkariLiteGroups = @(
    @{ Title = 'Apps'; Keys = @('Install7Zip', 'RemoveApps', 'RemoveXbox', 'RemoveOneDrive', 'WebView2') }
    @{ Title = 'Privacy'; Keys = @('Location', 'AppPermissions', 'BackgroundApps', 'ClipboardHistory', 'DefenderSamples', 'SharedAccess') }
    @{ Title = 'Interface'; Keys = @('DarkTheme', 'Transparency', 'ShowFiles', 'ExplorerThisPc', 'ClassicContextMenu', 'CleanTaskbar', 'MouseKeys') }
    @{ Title = 'System'; Keys = @('PowerUltimate', 'UsbSuspend', 'Hibernate', 'Priority', 'BitLocker', 'MemoryCompression') }
    @{ Title = 'Cleanup'; Keys = @('CleanTemp', 'ReservedStorage', 'DiskCleanup') }
)

# Lite's questions, Get-AkariOneClickQuestions' shape (the browser is the page's own row): the first option is the
# recommended one. $Priority = Win32PrioritySeparation now, as text ('' = not set). A laptop gets no power plan question.
function Get-AkariLiteQuestions([string]$Priority = '', [string]$Chassis = '') {
    $now = if ($Priority) { $Priority } else { 'not set' }
    $rows = @(
        , @('Install7Zip', '7-Zip', 'Install 7-Zip?', 'Install 7-Zip', 'Don''t install it')
        , @('RemoveApps', 'Store apps', 'Remove the lite setup''s Store app list?', 'Remove the listed apps', 'Don''t remove Store apps')
        , @('RemoveXbox', 'Xbox and Game Bar', 'Remove Xbox, Game Bar and Game Pass support? Game Pass and Xbox sign-in will stop working.', 'Remove the Xbox apps', 'Keep the Xbox apps')
        , @('RemoveOneDrive', 'OneDrive', 'Remove OneDrive?', 'Remove OneDrive', 'Keep OneDrive')
        , @('Location', 'Location', 'Turn off location?', 'Turn off location', 'Keep location on')
        , @('AppPermissions', 'App permissions', 'Block Store apps from accounts, contacts, calendar, email, calls and messages?', 'Block those permissions', 'Leave them')
        , @('BackgroundApps', 'Background apps', 'Stop Store apps running in the background?', 'Block background apps', 'Keep background apps')
        , @('ClipboardHistory', 'Clipboard history', 'Turn off clipboard history (Win+V)?', 'Turn it off', 'Keep it on')
        , @('DefenderSamples', 'Defender samples', 'Stop Microsoft Defender sending samples (weaker malware detection)?', 'Stop sending samples', 'Keep sending samples')
        , @('DarkTheme', 'Theme', 'Turn on dark theme?', 'Turn on dark mode', 'Leave the theme')
        , @('Transparency', 'Transparency', 'Turn off transparency?', 'Turn transparency off', 'Keep transparency')
        , @('ShowFiles', 'File Explorer', 'Show file extensions and hidden files?', 'Show them', 'Leave them')
        , @('ExplorerThisPc', 'Explorer home', 'Open File Explorer to This PC, without Home, Gallery and folder auto-discovery?', 'Open This PC', 'Leave Explorer as it is')
        , @('ClassicContextMenu', 'Context menu', 'Use the classic right-click menu?', 'Classic right-click menu', 'Keep the Windows 11 menu')
        , @('CleanTaskbar', 'Taskbar', 'Clean the taskbar (no search or Task View, centered icons, End task on right-click)?', 'Clean the taskbar', 'Leave the taskbar layout')
        , @('MouseKeys', 'Mouse and keyboard', 'Turn off mouse acceleration, the Sticky Keys shortcut and Num Lock at startup?', 'Turn them off', 'Leave them')
        , @('SharedAccess', 'Mobile hotspot', 'Disable SharedAccess (this breaks Mobile hotspot)?', 'Disable it', 'Keep Mobile hotspot')
        , @('PowerUltimate', 'Power plan', 'Switch to the AkariOS Power Plan (Ultimate Performance tuning)?', 'Use the AkariOS Power Plan', 'Keep my power plan')
        , @('UsbSuspend', 'USB selective suspend', 'Turn off USB selective suspend?', 'Turn it off', 'Keep it')
        , @('Hibernate', 'Hibernation', 'Turn off hibernation and Fast Startup?', 'Turn them off', 'Keep them')
        , @('Priority', 'Win32PrioritySeparation', "Windows' CPU scheduling value is $now. Change it to 0x26 (short, variable CPU quanta with a 3:1 foreground boost) or leave it as it is?", 'Change to 0x26', 'Leave it as it is')
        , @('BitLocker', 'BitLocker', 'Decrypt all BitLocker drives? Your files lose this protection.', 'Decrypt the drives', 'Keep BitLocker')
        , @('MemoryCompression', 'Memory compression', 'Turn off memory compression (no FPS gain expected)?', 'Turn it off', 'Keep it')
        , @('CleanTemp', 'Temporary files', 'Delete temporary files?', 'Delete them', 'Keep them')
        , @('ReservedStorage', 'Reserved storage', 'Disable reserved storage?', 'Disable it', 'Keep it')
        , @('DiskCleanup', 'Disk Cleanup', 'Run Disk Cleanup?', 'Run Disk Cleanup', 'Don''t run it')
        , @('WebView2', 'WebView2', 'Microsoft Edge WebView2 is used by some apps (Teams, Widgets, some launchers). Remove it too when Microsoft Edge is removed?', 'Keep WebView2', 'Remove WebView2 too')
    )
    foreach ($r in $rows) {
        if ($r[0] -eq 'PowerUltimate' -and $Chassis -eq 'Laptop') { continue }
        # WebView2 is the one part whose recommended answer is no
        $yes = ($r[0] -ne 'WebView2')
        @{ Key = $r[0]; Title = $r[1]; Text = $r[2]; Selected = 0
           Options = @(@{ Label = $r[3]; Value = $yes; Note = 'Recommended' }, @{ Label = $r[4]; Value = (-not $yes); Note = '' }) }
    }
}

# Lite's picks (New-AkariLitePicks' shape) from each question's picked option index (by Key)
function ConvertTo-AkariLitePicks($Questions, $Picked, [string]$Browser, [string]$Chassis = '') {
    $p = New-AkariLitePicks $Chassis
    $p.Browser = $Browser
    foreach ($q in @($Questions)) {
        $i = if ($Picked -and $Picked.ContainsKey($q.Key)) { [int]$Picked[$q.Key] } else { [int]$q.Selected }
        $p[$q.Key] = $q.Options[$i].Value
    }
    $p
}

# what the confirmation says Standard will do, before its warning; $Name = the browser's name
function Get-AkariStandardSummary($Picks, [string]$Name) {
    'This will:'
    if (-not $Picks.Browser) { '- Install no browser' }
    elseif ($Picks.Browser -eq $AkariOneClickEdge) { "- Install $Name and keep Microsoft Edge" }
    else { "- Install $Name and $(if ($Picks.KeepEdge) { 'keep' } else { 'remove' }) Microsoft Edge" }
    $store = switch ($Picks.StoreApps) { 'All' { 'remove the Store apps' } 'Everyday' { 'keep the everyday Store apps' } default { 'keep the Store apps' } }
    "- Apps: $(if ($Picks.KeepOneDrive) { 'keep' } else { 'remove' }) OneDrive, $store, $(if ($Picks.KeepXbox) { 'keep' } else { 'remove' }) the Xbox apps"
    switch ($Picks.Security) {
        'Vbs' { '- Security: only virtualization-based security is turned off' }
        'Windows' { '- Security: leave Windows Security as it is' }
        default { '- Security: apply the AkariOS security settings' }
    }
    if ($Picks.Drivers) { '- Drivers: clean the graphics and audio drivers in Safe Mode' } else { '- Drivers: keep the graphics and audio drivers' }
    switch ($Picks.Update) {
        'SecurityOnly' { '- Windows Update: security updates only' }
        'Windows' { '- Windows Update: leave it as it is' }
        default { '- Windows Update: pause for a year' }
    }
    $look = @(
        $(if ($Picks.Notifications) { 'notifications off' } else { 'notifications kept' })
        $(if ($Picks.Ipv4Only) { 'IPv4 only' } else { 'IPv6 kept' })
        $(switch ($Picks.Theme) { 'AkariOS' { 'AkariOS theme' } 'Dark' { 'dark mode only' } default { 'theme left as it is' } })
        $(switch ($Picks.Wallpaper) { 'AkariOS' { 'AkariOS wallpaper' } 'Black' { 'black wallpaper' } default { 'wallpaper left as it is' } })
        $(if ($Picks.Taskbar -eq 'AkariOS') { 'AkariOS taskbar' } else { 'taskbar layout left as it is' })
        $(if ($Picks.Animations) { 'animations off' } else { 'animations kept' })
        $(if ($Picks.TimerResolution) { 'timer resolution service' })
    ) | Where-Object { $_ }
    "- Interface: $($look -join ', ')"
}

# the same for Lite
function Get-AkariLiteSummary($Picks, [string]$Name) {
    'This will:'
    if (-not $Picks.Browser) { '- Install no browser; keep Microsoft Edge and WebView2' }
    elseif ($Picks.Browser -eq $AkariOneClickEdge) { '- Install Microsoft Edge; keep WebView2' }
    elseif ($Picks.WebView2) { "- Install $Name and remove Microsoft Edge and WebView2" }
    else { "- Install $Name and remove Microsoft Edge (WebView2 stays)" }
    $apps = @(
        $(if ($Picks.Install7Zip) { 'install 7-Zip' })
        $(if ($Picks.RemoveApps) { 'remove the lite Store app list' })
        $(if ($Picks.RemoveXbox) { 'remove Xbox and Game Bar' })
        $(if ($Picks.RemoveOneDrive) { 'remove OneDrive' })
    ) | Where-Object { $_ }
    if ($apps) { "- Apps: $($apps -join ', ')" }
    '- Settings: apply the lite privacy, interface, system and cleanup tweaks'
}

# the warning before Lite starts, from its picks
function Get-AkariLiteConfirmText($Picks) {
    $edge = if (-not $Picks.Browser) { '- No browser is installed; Microsoft Edge and WebView2 stay.' }
            elseif ($Picks.Browser -eq $AkariOneClickEdge) { '- Microsoft Edge is the browser; it stays.' }
            elseif ($Picks.WebView2) { '- Microsoft Edge and WebView2 are removed.' }
            else { '- Microsoft Edge is removed; WebView2 stays.' }
    @('AkariOS Lite changes a lighter set of Windows settings.'
      '- Run it on a fresh install or a PC you can reinstall. Undo (Settings > Recovery) puts settings back; removed apps stay removed.'
      '- Your PC needs a restart when it finishes. Save your work and don''t interrupt it.'
      '- It needs an internet connection.'
      $edge
      $(if ($Picks.Priority) { '- Win32PrioritySeparation is set to 0x26.' } else { '- Win32PrioritySeparation is left as it is.' })
      $(if ($Picks.PowerUltimate) { '- The AkariOS Power Plan is used.' } else { '- The power plan is left as it is.' })) -join "`n"
}
