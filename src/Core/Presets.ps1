# Presets (docs\PLAN.md section 8): named lists of Tweak ids, built-in (Presets\*.json) or the user's own
# (%LOCALAPPDATA%\Akari\presets\*.json), plus Last used (%LOCALAPPDATA%\Akari\lastused.json, saved after each Guided Run).
# A file: { "Name": "...", "Description": "...", "Tweaks": [ ... ] }. Each entry:
#   "id"                    Apply (a Choice gets its Recommended value)
#   { "id": <value> }       a Choice set to <value>
#   { "id": "Default" }     Revert (back to the Windows Default)
#   "<group>/*"             every Entry of that data-list Group on this PC except its keep-list (appx/*, capability/*, feature/*)
# Or, instead of "Tweaks", "Phases": [ { "Name": "...", "Boot": "Normal" | "SafeMode", "Tweaks": [ ... ] }, ... ]: a Run in steps
# across restarts (Core\Phases.ps1); Entries then lists every phase's entries in order, each with its Phase index.
# Needs Core\Log.ps1 for the warnings.

if (-not $AkariPresetDir) { $AkariPresetDir = "$env:LOCALAPPDATA\Akari\presets" }
if (-not $AkariLastUsedPath) { $AkariLastUsedPath = "$env:LOCALAPPDATA\Akari\lastused.json" }

# one preset file -> @{ Name; Description; Entries (@{ Id; Value; HasValue; Phase }); Phases (@{ Name; Boot }, or none);
# Path; Builtin }, or $null (the warning is logged)
function Read-AkariPreset([string]$Path, [bool]$Builtin = $false) {
    try { $j = Get-Content -LiteralPath $Path -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop }
    catch { Write-Log "Warning: preset $Path could not be read ($($_.Exception.Message))"; return $null }
    $groups = @(if ($j.Phases) { $j.Phases } else { [pscustomobject]@{ Tweaks = $j.Tweaks } })
    $phases = @(); $entries = @()
    for ($k = 0; $k -lt $groups.Count; $k++) {
        if ($j.Phases) {
            $boot = if ("$($groups[$k].Boot)" -eq 'SafeMode') { 'SafeMode' } else { 'Normal' }
            $phases += @{ Name = [string]$groups[$k].Name; Boot = $boot }
        }
        $entries += foreach ($x in @($groups[$k].Tweaks)) {
            if ($x -is [string]) { @{ Id = $x; HasValue = $false; Phase = $k } }
            elseif ($x) { foreach ($p in $x.PSObject.Properties) { @{ Id = $p.Name; Value = $p.Value; HasValue = $true; Phase = $k } } }
        }
    }
    $name = if ($j.Name) { [string]$j.Name } else { [IO.Path]::GetFileNameWithoutExtension($Path) }
    @{ Name = $name; Description = [string]$j.Description; Entries = @($entries); Phases = $phases; Path = $Path; Builtin = $Builtin }
}

# the built-in presets ($BuiltinDir: Akari's Presets\ folder), then the user's, each by name
function Get-AkariPresets([string]$BuiltinDir) {
    foreach ($d in @(@($BuiltinDir, $true), @($AkariPresetDir, $false))) {
        if (-not $d[0] -or -not (Test-Path -LiteralPath $d[0])) { continue }
        Get-ChildItem -LiteralPath $d[0] -Filter *.json -File | Sort-Object Name | ForEach-Object { Read-AkariPreset $_.FullName $d[1] } | Where-Object { $_ }
    }
}

# a preset by name (built-in or the user's, case-insensitive) or by file path, or $null
function Find-AkariPreset([string]$NameOrPath, [string]$BuiltinDir) {
    if ($NameOrPath -match '\.json$' -and (Test-Path -LiteralPath $NameOrPath)) { return Read-AkariPreset (Resolve-Path -LiteralPath $NameOrPath).Path $false }
    @(Get-AkariPresets $BuiltinDir | Where-Object { $_.Name -eq $NameOrPath }) | Select-Object -First 1
}

# plan items for a preset: @{ Items = @(@{ Id; Mode; Value }); Unknown = ids not found }. $Tweaks: every Tweak and
# Entry known (for the wildcards: the Entries on this PC). -Revert: the reverse order, every item Revert (the Runner
# skips Actions and reports them). An Entry a wildcard and an id both name runs once. Pure.
function Resolve-AkariPreset($Preset, $Tweaks, [switch]$Revert) {
    $items = [System.Collections.Generic.List[object]]::new()
    $unknown = [System.Collections.Generic.List[string]]::new()
    $seen = @{}
    $index = @{}
    foreach ($t in $Tweaks) { if ($t -and -not $index.ContainsKey([string]$t.Id)) { $index[[string]$t.Id] = $t } }
    # Except: Entry ids a wildcard leaves out (One-click's kept Xbox apps)
    $except = @{}
    foreach ($x in @($Preset.Except)) { if ($x) { $except[[string]$x] = $true } }
    foreach ($e in $Preset.Entries) {
        if ($e.Id -like '*/[*]') {
            $g = $e.Id.Substring(0, $e.Id.Length - 2)
            # nothing found = nothing of that Group on this PC (capability / feature Entries exist only once read)
            $hits = @($Tweaks | Where-Object { $_.Group -eq $g -and -not $_.Keep -and -not $except.ContainsKey([string]$_.Id) })
            foreach ($t in $hits) { if (-not $seen.ContainsKey($t.Id)) { $seen[$t.Id] = $true; $items.Add(@{ Id = $t.Id; Mode = 'Apply'; Phase = [int]$e.Phase }) } }
            continue
        }
        $t = $index[[string]$e.Id]
        if (-not $t) { $unknown.Add($e.Id); continue }
        if ($seen.ContainsKey($t.Id)) { continue }
        $seen[$t.Id] = $true
        $i = @{ Id = $t.Id; Mode = 'Apply'; Phase = [int]$e.Phase }
        if ($e.HasValue) {
            if ("$($e.Value)" -eq 'Default') { $i.Mode = 'Revert' }
            elseif ($t.Kind -eq 'Choice') { if (-not (Test-AkariRegMatch $e.Value $t.Recommended)) { $i.Value = $e.Value } }
        }
        $items.Add($i)
    }
    if ($Revert) {
        $items.Reverse()
        foreach ($i in $items) { $i.Mode = 'Revert'; $i.Remove('Value'); $i.Phase = 0 }
    }
    @{ Items = @($items); Unknown = @($unknown) }
}

# the JSON entries for plan items (what Save writes): Apply = the id, a Choice value = { id: value }, Revert = { id: "Default" }
function ConvertTo-AkariPresetEntries($Items) {
    foreach ($i in $Items) {
        if ($i.Mode -eq 'Revert') { [ordered]@{ $i.Id = 'Default' } }
        elseif ($i.ContainsKey('Value') -and $null -ne $i.Value) { [ordered]@{ $i.Id = $i.Value } }
        else { $i.Id }
    }
}

# writes a user preset (or Last used with -Path $AkariLastUsedPath); returns the file path. $Extra: more top-level
# fields after Tweaks (an export's "Exported" block); readers ignore fields they don't know.
function Save-AkariPreset([string]$Name, $Items, [string]$Description = '', [string]$Path = '', $Extra = $null) {
    if (-not $Path) {
        $safe = ($Name -replace '[\\/:*?"<>|]', '_').Trim()
        if (-not $safe) { throw 'a preset needs a name' }
        $Path = Join-Path $AkariPresetDir "$safe.json"
    }
    New-Item (Split-Path $Path) -ItemType Directory -Force | Out-Null
    $doc = [ordered]@{ Name = $Name; Description = $Description; Tweaks = @(ConvertTo-AkariPresetEntries $Items) }
    if ($Extra) { foreach ($k in $Extra.Keys) { $doc[$k] = $Extra[$k] } }
    [IO.File]::WriteAllText($Path, ($doc | ConvertTo-Json -Depth 5), [Text.UTF8Encoding]::new($false))
    $Path
}

# ---- Export (M5): this PC's settings as a preset. Import is the GUI's (UI\ImportExport.ps1): a preset file read
# into the Guided Selection.

# the Tweaks an export reads: one-file Toggles and Choices this PC meets (no Legacy, Actions, Group Entries, Apps,
# OneClick or Tools). Pure but for Test-AkariRequirement (Core\System.ps1).
function Get-AkariExportTweaks($Tweaks) {
    @($Tweaks | Where-Object {
        -not $_.Legacy -and -not $_.Group -and $_.Kind -in 'Toggle', 'Choice' -and $_.Section -notin 'Apps', 'OneClick', 'Tools' -and
        (-not $_.Requires -or -not (Test-AkariRequirement $_))
    })
}

# plan items from what a PC has: $Rows = @{ Tweak; State; Value } (Value: a Choice's current value). A Toggle in the
# Optimized State = Apply; a Choice on its Recommended value = Apply, on another of its values (not the Default) =
# Apply with that value. Default, Custom and Unknown Toggles are left out. Pure.
function ConvertTo-AkariExportItems($Rows) {
    foreach ($r in $Rows) {
        $t = $r.Tweak
        if ($t.Kind -eq 'Choice') {
            $v = $r.Value
            if ($null -eq $v -or (Test-AkariRegMatch $v (Resolve-AkariDefault $t.Default))) { continue }
            if (Test-AkariRegMatch $v $t.Recommended) { @{ Id = $t.Id; Mode = 'Apply' }; continue }
            if ($t.Editable -or @($t.Choices | Where-Object { Test-AkariRegMatch $v $_.Value }).Count) { @{ Id = $t.Id; Mode = 'Apply'; Value = $v } }
        }
        elseif ($r.State -eq 'Optimized') { @{ Id = $t.Id; Mode = 'Apply' } }
    }
}

# reads every exportable Tweak's State on this PC (seconds: run it in the background job) -> plan items
function Get-AkariExportItems($Tweaks) {
    $rows = foreach ($t in Get-AkariExportTweaks $Tweaks) {
        $v = $null
        if ($t.Kind -eq 'Choice') { try { $v = Get-AkariChoiceValue $t } catch { } }
        @{ Tweak = $t; State = $(if ($t.Kind -eq 'Choice') { '' } else { Get-AkariState $t }); Value = $v }
    }
    @(ConvertTo-AkariExportItems @($rows))
}

# writes this PC's settings to $Path as a preset (named after the PC, with an "Exported" block: Akari version, Windows
# build, date) -> @{ Path; Count }
function Export-AkariSettings($Tweaks, [string]$Path, [string]$Version = '') {
    $items = @(Get-AkariExportItems $Tweaks)
    $pc = $env:COMPUTERNAME
    $date = (Get-Date).ToString('yyyy-MM-dd HH:mm')
    $extra = [ordered]@{ Exported = [ordered]@{ Computer = $pc; Date = $date; AkariVersion = $Version; WindowsBuild = [string](Get-AkariOSBuild) } }
    $p = Save-AkariPreset "Exported from $pc" $items "Settings exported from $pc on $date" $Path $extra
    @{ Path = $p; Count = $items.Count }
}

# Last used: the plan of the last Guided Run, as a preset named "Last used"; $null when there is none yet
function Get-AkariLastUsed { if (Test-Path -LiteralPath $AkariLastUsedPath) { Read-AkariPreset $AkariLastUsedPath $false } }
function Save-AkariLastUsed($Items) { [void](Save-AkariPreset 'Last used' $Items 'The changes of the last Guided Run' $AkariLastUsedPath) }

# the phases of a Run for a preset's plan items (Resolve-AkariPreset): one per preset phase (empty ones too: a Safe Mode
# phase still takes the PC there and back), or one Normal phase. -Revert: always one phase (the Runner takes SafeMode
# Tweaks to Safe Mode by itself). Pure.
function Get-AkariPresetPhases($Preset, $Items, [switch]$Revert) {
    if ($Revert -or -not $Preset.Phases) { return @{ Name = $Preset.Name; Boot = 'Normal'; Items = @($Items | ForEach-Object { $h = $_.Clone(); $h.Remove('Phase'); $h }) } }
    $out = for ($k = 0; $k -lt @($Preset.Phases).Count; $k++) {
        @{ Name = $Preset.Phases[$k].Name; Boot = $Preset.Phases[$k].Boot; Items = @($Items | Where-Object { [int]$_.Phase -eq $k } | ForEach-Object { $h = $_.Clone(); $h.Remove('Phase'); $h }) }
    }
    $out
}

# ---- One-click's own picks on the AkariOS preset (Start-AkariOneClick asks them in one dialog): the browser in place
# of the preset's Helium; how much of Windows Security to change (AkariOS = the preset's two Tweaks, Vbs = only
# virtualization-based security off, Windows = none of them); whether DDU cleans the graphics drivers; whether the
# Xbox apps Game Pass needs stay; the AkariOS wallpaper, a black one or Windows' own; and no Ultimate Performance plan
# on a laptop (no sleep, CPU always at 100%: too much on battery). Then (2026-12-07, asked step by step) Windows Update,
# Edge, OneDrive, notifications, IPv6, the theme, the taskbar, animations, which Store apps go, and the timer
# resolution service (off unless picked).

$AkariOneClickBrowser = 'install-helium'
$AkariOneClickEdge = 'install-microsoft-edge'
$AkariOneClickRemoveEdge = 'remove-edge'
$AkariOneClickPowerPlan = 'power-ultimate-plan'
# the preset's security Tweaks; Vbs drops them and puts security-vbs-off in a normal phase (no Safe Mode)
$AkariOneClickSecurity = @('security-defender-settings', 'security-uac-off')
$AkariOneClickVbs = 'security-vbs-off'
$AkariOneClickDrivers = @('oneclick-ddu-prepare', 'oneclick-ddu-clean')
# Game Pass, Xbox sign-in and the Game Bar: left out of appx/* when the Xbox apps are kept
$AkariOneClickXbox = @('Microsoft.GamingApp', 'Microsoft.XboxIdentityProvider', 'Microsoft.Xbox.TCUI', 'Microsoft.XboxGamingOverlay',
    'Microsoft.XboxGameOverlay', 'Microsoft.XboxSpeechToTextOverlay', 'Microsoft.GamingServices')
$AkariOneClickWallpaper = 'theme-akarios-wallpaper'
$AkariOneClickBlackWallpaper = 'theme-black-wallpaper'
# Windows Update: Paused = the preset's update-mode; SecurityOnly = update-mode's Security updates only in the same
# place (works on Home too: WinMint-style UX deferral methods); Windows = update-mode and the driver block left out
$AkariOneClickUpdate = @('update-mode', 'update-no-driver-updates')
$AkariOneClickUpdateMode = 'update-mode'
$AkariOneClickOneDrive = 'remove-onedrive'
$AkariOneClickNotifications = 'notifications-off'
$AkariOneClickIpv4 = 'network-ipv4-only'
# Theme: Dark keeps only dark mode; Windows leaves all of these out
$AkariOneClickDarkMode = 'theme-dark-mode'
$AkariOneClickBlackTheme = @('theme-black-accent', 'theme-black-lock-screen', 'theme-no-transparency', 'theme-no-signin-blur')
# Taskbar: the layout ones (Windows = left out); the widgets, chat, Copilot and the other hidden extras stay
$AkariOneClickTaskbar = @('taskbar-align-left', 'taskbar-hide-search', 'taskbar-hide-task-view', 'taskbar-unpin-all',
    'taskbar-show-all-tray-icons', 'taskbar-far-corner-desktop', 'taskbar-never-small-icons')
# Animations kept: the visual effects Choice and every visual-* Toggle left out
$AkariOneClickAnimations = 'performance-visual-effects'
# Store apps: Everyday keeps these too (Except); None leaves appx/* out
$AkariOneClickStoreApps = 'appx/*'
$AkariOneClickEveryday = @('Microsoft.WindowsCalculator', 'Microsoft.WindowsCamera', 'Microsoft.ZuneMusic',
    'Microsoft.WindowsSoundRecorder', 'Microsoft.WindowsAlarms', 'Microsoft.MicrosoftStickyNotes')
$AkariOneClickTimer = 'performance-timer-resolution'
# reg.reg values a left-out Tweak sets through a script block, not Registry rows: '<path>|<name>' (see Get-AkariOneClickRegSkip)
$AkariOneClickRegExtra = @{
    'performance-visual-effects'  = @('HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects|VisualFXSetting')
    'taskbar-never-small-icons'   = @('HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|IconSizePreference')
    'taskbar-show-all-tray-icons' = @('HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer|EnableAutoTray')
    'update-delivery-optimization' = @('HKU:\S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings|DownloadMode')
    'update-no-driver-updates'    = @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata|PreventDeviceMetadataFromNetwork',
                                      'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching|SearchOrderConfig')
    'update-store-auto-update'    = @('HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate|AutoDownload')
}

# the picks that leave the preset as it is (an AkariOS ISO's first sign-in: no one to ask), plus the chassis. Pure.
# The timer resolution service is the exception: One-click installs it only when asked (TimerResolution).
function New-AkariOneClickPicks([string]$Chassis = 'Desktop') {
    @{ Browser = $AkariOneClickBrowser; Chassis = $Chassis; Security = 'AkariOS'; Drivers = $true; KeepXbox = $false; Wallpaper = 'AkariOS'
       Update = 'Paused'; KeepEdge = $false; KeepOneDrive = $false; Notifications = $true; Ipv4Only = $true; Theme = 'AkariOS'
       Taskbar = 'AkariOS'; Animations = $true; StoreApps = 'All'; TimerResolution = $false }
}

# the browsers One-click can install (installs of AppType Browsers): the preset's own first, then by name. Pure.
function Get-AkariOneClickBrowsers($Tweaks) {
    @($Tweaks) | Where-Object { $_.AppType -eq 'Browsers' -and $_.Kind -eq 'Action' } |
        Sort-Object @{ Expression = { $_.Id -ne $AkariOneClickBrowser } }, @{ Expression = { $_.Name } }
}

# the preset with the picks (New-AkariOneClickPicks' shape): Browser = an install Tweak's id, '' = none (the preset's
# browser left out), Edge keeps Edge (its removal left out); Security AkariOS / Vbs / Windows; Drivers $false leaves
# DDU out; KeepXbox puts the Xbox apps in Except (Resolve-AkariPreset leaves them out of appx/*); Wallpaper AkariOS /
# Black / Windows; Chassis Laptop leaves the power plan out; Update Paused / SecurityOnly / Windows; KeepEdge,
# KeepOneDrive; Notifications and Ipv4Only $false leave those out; Theme AkariOS / Dark / Windows; Taskbar AkariOS /
# Windows; Animations $false; StoreApps All / Everyday / None; TimerResolution $false leaves the service out. A pick
# missing = the preset's. A phase left with nothing goes (no restart into Safe Mode for nothing), the later ones
# renumbered. Skip = the ids left out or replaced (their reg.reg values: Get-AkariOneClickRegSkip). A copy: the preset
# and its entries are left alone. Pure.
function Get-AkariOneClickPreset($Preset, $Picks) {
    $browser = [string]$Picks.Browser
    $drop = @{}
    $swap = @{}
    if ($browser -eq $AkariOneClickEdge) { $drop[$AkariOneClickRemoveEdge] = $true }
    if ($Picks.Chassis -eq 'Laptop') { $drop[$AkariOneClickPowerPlan] = $true }
    if ($Picks.Security -and $Picks.Security -ne 'AkariOS') {
        foreach ($id in $AkariOneClickSecurity) { $drop[$id] = $true }
    }
    if ($null -ne $Picks.Drivers -and -not $Picks.Drivers) { foreach ($id in $AkariOneClickDrivers) { $drop[$id] = $true } }
    if ($Picks.Wallpaper -eq 'Black') { $swap[$AkariOneClickWallpaper] = $AkariOneClickBlackWallpaper }
    elseif ($Picks.Wallpaper -eq 'Windows') { $drop[$AkariOneClickWallpaper] = $true }
    if ($Picks.Update -eq 'Windows') { foreach ($id in $AkariOneClickUpdate) { $drop[$id] = $true } }
    elseif ($Picks.Update -eq 'SecurityOnly') { $swap[$AkariOneClickUpdate[0]] = @{ Id = $AkariOneClickUpdateMode; HasValue = $true; Value = 'SecurityOnly' } }
    if ($Picks.KeepEdge) { $drop[$AkariOneClickRemoveEdge] = $true }
    if ($Picks.KeepOneDrive) { $drop[$AkariOneClickOneDrive] = $true }
    if ($null -ne $Picks.Notifications -and -not $Picks.Notifications) { $drop[$AkariOneClickNotifications] = $true }
    if ($null -ne $Picks.Ipv4Only -and -not $Picks.Ipv4Only) { $drop[$AkariOneClickIpv4] = $true }
    if ($Picks.Theme -in 'Dark', 'Windows') { foreach ($id in $AkariOneClickBlackTheme) { $drop[$id] = $true } }
    if ($Picks.Theme -eq 'Windows') { $drop[$AkariOneClickDarkMode] = $true }
    if ($Picks.Taskbar -eq 'Windows') { foreach ($id in $AkariOneClickTaskbar) { $drop[$id] = $true } }
    $noAnimations = ($null -ne $Picks.Animations -and -not $Picks.Animations)
    if ($noAnimations) { $drop[$AkariOneClickAnimations] = $true }
    if ($Picks.StoreApps -eq 'None') { $drop[$AkariOneClickStoreApps] = $true }
    if (-not $Picks.TimerResolution) { $drop[$AkariOneClickTimer] = $true }

    $entries = [Collections.Generic.List[object]]::new()
    $skip = [Collections.Generic.List[string]]::new()
    $placed = $false
    foreach ($e in @($Preset.Entries)) {
        if ($e.Id -eq $AkariOneClickBrowser) {
            if ($browser -and -not $placed) { $x = $e.Clone(); $x.Id = $browser; $entries.Add($x) }
            $placed = $true
            continue
        }
        if ($browser -and $e.Id -eq $browser) { if (-not $placed) { $entries.Add($e.Clone()) }; $placed = $true; continue }
        if ($swap.ContainsKey($e.Id)) {
            $x = $e.Clone(); $s = $swap[$e.Id]
            if ($s -is [hashtable]) { foreach ($k in $s.Keys) { $x[$k] = $s[$k] } } else { $x.Id = $s }
            $skip.Add($e.Id); $entries.Add($x); continue
        }
        if ($drop.ContainsKey($e.Id) -or ($noAnimations -and $e.Id -like 'visual-*')) { $skip.Add($e.Id); continue }
        $entries.Add($e.Clone())
    }
    if ($browser -and -not $placed) { $entries.Insert(0, @{ Id = $browser; HasValue = $false; Phase = 0 }) }
    if ($Picks.Security -eq 'Vbs') {
        $vbsPhase = 0
        if ($Preset.Phases) {
            $normal = @()
            for ($k = 0; $k -lt @($Preset.Phases).Count; $k++) { if ([string]$Preset.Phases[$k].Boot -ne 'SafeMode') { $normal += $k } }
            if ($normal.Count) { $vbsPhase = $normal[-1] }
        }
        $entries.Add([pscustomobject]@{ Id = $AkariOneClickVbs; HasValue = $false; Phase = $vbsPhase })
    }
    $p = $Preset.Clone()
    if ($Preset.Phases) {
        $map = @{}
        $kept = [Collections.Generic.List[object]]::new()
        for ($k = 0; $k -lt @($Preset.Phases).Count; $k++) {
            if (@($entries | Where-Object { [int]$_.Phase -eq $k }).Count) { $map[$k] = $kept.Count; $kept.Add($Preset.Phases[$k]) }
        }
        foreach ($e in $entries) { $e.Phase = $map[[int]$e.Phase] }
        $p.Phases = $kept.ToArray()
    }
    $p.Entries = $entries.ToArray()
    $keep = @()
    if ($Picks.KeepXbox) { $keep += $AkariOneClickXbox }
    if ($Picks.StoreApps -eq 'Everyday') { $keep += $AkariOneClickEveryday }
    if ($keep.Count) { $p.Except = @(@($Preset.Except | Where-Object { $_ }) + @($keep | ForEach-Object { "appx/$_" })) }
    $p.Skip = $skip.ToArray()
    $p
}

# the reg.reg values oneclick-registry leaves out because their Tweaks are: '<path>|<name>' (a key row: '<path>|'),
# from each skipped Tweak's Registry rows and $AkariOneClickRegExtra. Pure.
function Get-AkariOneClickRegSkip($Skip, $Tweaks) {
    $index = @{}
    foreach ($t in @($Tweaks)) { if ($t -and -not $index.ContainsKey([string]$t.Id)) { $index[[string]$t.Id] = $t } }
    $out = [Collections.Generic.List[string]]::new()
    foreach ($id in @($Skip | Where-Object { $_ })) {
        foreach ($x in @($AkariOneClickRegExtra[$id])) { if ($x) { $out.Add($x) } }
        $t = $index[[string]$id]
        if (-not $t) { continue }
        foreach ($r in @($t.Registry | Where-Object { $_ -and $_.Path })) { $out.Add("$($r.Path)|$(if ($r.ContainsKey('Name')) { $r.Name })") }
    }
    @($out | Select-Object -Unique)
}

# what the picks change, as lines for akari.log. Pure.
function Get-AkariOneClickNotes($Picks) {
    if ($Picks.Browser) { "One-click: browser $($Picks.Browser)." } else { 'One-click: no browser installed.' }
    if ($Picks.Browser -eq $AkariOneClickEdge) { 'One-click: Microsoft Edge kept (remove-edge left out).' }
    switch ($Picks.Security) {
        'Vbs' { 'One-click: Windows Security: only virtualization-based security off (security-vbs-off).' }
        'Windows' { 'One-click: Windows Security left as it is.' }
    }
    if ($null -ne $Picks.Drivers -and -not $Picks.Drivers) { 'One-click: graphics drivers kept (no DDU).' }
    if ($Picks.KeepXbox) { 'One-click: the Xbox apps are kept.' }
    switch ($Picks.Wallpaper) {
        'Black' { 'One-click: black wallpaper.' }
        'Windows' { 'One-click: the wallpaper is left as it is.' }
    }
    switch ($Picks.Update) {
        'SecurityOnly' { 'One-click: Windows Update gets security updates only.' }
        'Windows' { 'One-click: Windows Update is left as it is.' }
    }
    if ($Picks.KeepEdge) { 'One-click: Microsoft Edge kept.' }
    if ($Picks.KeepOneDrive) { 'One-click: OneDrive kept.' }
    if ($null -ne $Picks.Notifications -and -not $Picks.Notifications) { 'One-click: notifications kept.' }
    if ($null -ne $Picks.Ipv4Only -and -not $Picks.Ipv4Only) { 'One-click: IPv6 kept.' }
    switch ($Picks.Theme) {
        'Dark' { 'One-click: dark mode only (no black accent, lock screen or transparency change).' }
        'Windows' { 'One-click: the theme is left as it is.' }
    }
    if ($Picks.Taskbar -eq 'Windows') { 'One-click: the taskbar layout is left as it is.' }
    if ($null -ne $Picks.Animations -and -not $Picks.Animations) { 'One-click: animations and visual effects kept.' }
    switch ($Picks.StoreApps) {
        'Everyday' { 'One-click: everyday Store apps kept (Calculator, Camera, Snipping Tool, Media Player...).' }
        'None' { 'One-click: no Store apps removed.' }
    }
    if ($Picks.TimerResolution) { 'One-click: the timer resolution service is installed.' }
    if ($Picks.Chassis -eq 'Laptop') { 'One-click: this PC is a laptop, the Ultimate Performance power plan is left out.' }
}

# One-click Lite: its own preset and picks
. "$PSScriptRoot\OneClickLite.ps1"
