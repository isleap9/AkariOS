# Catalogue (Optimize > Advanced, ADR 0005): every one-file Tweak on Section > Category pages, each change acting right
# away. This file is the pure part (no WPF): what is listed, the pages, search, the Safe Mode waiting list and the
# restart bar text. The page itself is UI\CataloguePage.ps1. Dot-sourced by Akari.ps1 before UI\Cards.ps1.

# page keys: 'Catalogue:<Section>/<Category>', and the search results page
$AkariCataloguePrefix = 'Catalogue:'
$AkariCatalogueSearch = 'Catalogue:Search'
# Section order in the sidebar; Tools (checks, Refresh, drivers, cleanup) is the Catalogue's own, never in Guided
$AkariCatalogueSections = 'Optimize', 'Customize', 'Hardware', 'Advanced', 'Tools'
$AkariCatalogueHeaders = @{ Hardware = 'Graphics & Hardware' }
# Category pages that also list what is on the PC, under their Tweaks (the search filters that list there): the page
# key -> the function that adds the list (UI\ServicesPage.ps1, UI\TasksPage.ps1, UI\StartupPage.ps1, UI\GamesPage.ps1) and the search box's placeholder
$AkariCatalogueLists = @{
    'Catalogue:Advanced/Services'        = @{ Show = 'Show-AkariServiceList'; Hint = 'Search services' }
    'Catalogue:Advanced/Scheduled tasks' = @{ Show = 'Show-AkariTaskList'; Hint = 'Search tasks' }
    'Catalogue:Tools/Startup'            = @{ Show = 'Show-AkariStartupList'; Hint = 'Search startup apps' }
    'Catalogue:Optimize/Gaming'          = @{ Show = 'Show-AkariGameList'; Hint = 'Search games' }
    'Catalogue:Tools/Cleanup'            = @{ Show = 'Show-AkariDiskList'; Hint = '' }
}

# the Tweaks the Catalogue lists: one-file Toggles, Choices and Actions (no Legacy, no Group Entries, not the Apps or
# OneClick Sections) whose Requires this PC meets
function Get-AkariCatalogueTweaks($Tweaks) {
    # foreach, not Where-Object: this runs over every loaded Tweak (5.1's pipeline is many times slower)
    @(foreach ($t in $Tweaks) {
        if (-not $t.Legacy -and -not $t.Group -and $t.Section -notin 'Apps', 'OneClick' -and $t.Kind -in 'Toggle', 'Choice', 'Action' -and
            (-not $t.Requires -or -not (Test-AkariRequirement $t))) { $t }
    })
}

# Where a Tweak is shown: presentation grouping only (Catalogue.Placement in the native app).
function Get-AkariCataloguePlacement($Tweak) {
    $s = [string]$Tweak.Section; $c = [string]$Tweak.Category
    if ($Tweak.Id -in 'display-mpo-off', 'display-overlay-min-fps-off') { return @('Optimize', 'Gaming') }
    if ($s -eq 'Optimize' -and $c -eq 'Power plan') { return @('Optimize', 'Power') }
    if ($s -eq 'Advanced' -and $c -eq 'Tuning') { return @('Optimize', 'Gaming') }
    if ($s -eq 'Optimize' -and $c -in 'Gaming', 'Performance', 'Network') { return @('Optimize', 'Gaming') }
    return @($s, $c)
}

# the whole Catalogue of $Tweaks, worked out once: @{ Tweaks (Get-AkariCatalogueTweaks); Pages (Get-AkariCataloguePages);
# ByPage (page key -> its Tweaks, in load order); Source; Count (the list it was made from and its size: the GUI makes it
# again when they change, Get-AkariCatalogueOf) }. Pure but for Test-AkariRequirement.
function New-AkariCatalogue($Tweaks) {
    $list = Get-AkariCatalogueTweaks $Tweaks
    $bySection = [ordered]@{}
    $byPage = @{}
    foreach ($t in $list) {
        $pl = Get-AkariCataloguePlacement $t
        $sec = [string]$pl[0]; $cat = [string]$pl[1]
        if (-not $bySection.Contains($sec)) { $bySection[$sec] = [System.Collections.Generic.List[string]]::new() }
        $key = "$AkariCataloguePrefix$sec/$cat"
        if (-not $byPage.ContainsKey($key)) { $byPage[$key] = [System.Collections.Generic.List[object]]::new(); $bySection[$sec].Add($cat) }
        $byPage[$key].Add($t)
    }
    $sections = @($bySection.Keys)
    $ordered = @($AkariCatalogueSections | Where-Object { $_ -in $sections }) + @($sections | Where-Object { $_ -notin $AkariCatalogueSections } | Sort-Object)
    $pages = @(foreach ($s in $ordered) {
        $cats = @($bySection[$s] | Sort-Object)
        [pscustomobject]@{
            Section = $s
            Header  = $(if ($AkariCatalogueHeaders.ContainsKey($s)) { $AkariCatalogueHeaders[$s] } else { $s })
            Pages   = @(foreach ($c in $cats) { [pscustomobject]@{ Key = "$AkariCataloguePrefix$s/$c"; Category = $c } })
        }
    })
    @{ Tweaks = $list; Pages = $pages; ByPage = $byPage; Source = $Tweaks; Count = @($Tweaks).Count }
}

# the GUI's Catalogue of $Tweaks (the loaded list, $script:Tweaks): made once, again only when that list is another one
# or its size changed. Page switches and the search use it instead of filtering every Tweak again.
$script:AkariCatalogueMemo = $null
function Get-AkariCatalogueOf($Tweaks) {
    $m = $script:AkariCatalogueMemo
    if (-not $m -or -not [object]::ReferenceEquals($m.Source, $Tweaks) -or $m.Count -ne $Tweaks.Count) {
        $m = New-AkariCatalogue $Tweaks
        $script:AkariCatalogueMemo = $m
    }
    $m
}

# the sidebar: one entry per Section (Header) with its Category pages, in $AkariCatalogueSections order (unknown
# Sections after them, by name; Categories by name). @{ Section; Header; Pages = @(@{ Key; Category }) }
function Get-AkariCataloguePages($Tweaks) { (New-AkariCatalogue $Tweaks).Pages }

# the Tweaks of one page (its key), or every match of $Query (name or description) in sidebar order
function Get-AkariCatalogueList($Tweaks, [string]$Key, [string]$Query) { Find-AkariCatalogueList (New-AkariCatalogue $Tweaks) $Key $Query }

# the same from a Catalogue New-AkariCatalogue made: the search goes page by page, each page in its own order
function Find-AkariCatalogueList($Catalogue, [string]$Key, [string]$Query) {
    if ($Query) {
        $like = "*$Query*"
        return @(foreach ($s in $Catalogue.Pages) { foreach ($p in $s.Pages) {
            foreach ($t in $Catalogue.ByPage[$p.Key]) { if ("$($t.Name) $($t.Description)" -like $like) { $t } }
        } })
    }
    $hit = $Catalogue.ByPage[$Key]
    if ($null -ne $hit) { @($hit) }
}

# a Section's page (the drill-down, Windows 11 Settings' look): its Categories as rows, ordered and grouped as $Info
# says (UI\Categories.psd1's Categories: @{ Section; Category; Group; Line }, shared with the native app). A Category
# missing from $Info goes last, under $AkariCategoryMore, its line its first three Tweaks' names. Pure.
# Returns @(@{ Key; Category; Group ('' = the Section's only group, no heading); Line; Count })
$AkariCategoryMore = 'More'
function Get-AkariCategoryRows($Catalogue, [string]$Section, $Info) {
    $page = @($Catalogue.Pages | Where-Object { $_.Section -eq $Section })[0]
    if (-not $page) { return @() }
    $known = @{}
    $i = 0
    foreach ($r in @($Info)) { if ($r.Section -eq $Section -and -not $known.ContainsKey([string]$r.Category)) { $known[[string]$r.Category] = @{ Order = $i; Row = $r } }; $i++ }
    $rows = @(foreach ($p in $page.Pages) {
        $list = @($Catalogue.ByPage[$p.Key])
        $k = $known[[string]$p.Category]
        $line = if ($k) { [string]$k.Row.Line } else {
            (@($list | Select-Object -First 3 | ForEach-Object { $_.Name }) -join ', ') + $(if ($list.Count -gt 3) { ', ' + [char]0x2026 } else { '' })
        }
        [pscustomobject]@{
            Key = $p.Key; Category = $p.Category; Line = $line; Count = $list.Count
            Group = $(if ($k) { [string]$k.Row.Group } else { $AkariCategoryMore })
            Order = $(if ($k) { $k.Order } else { [int]::MaxValue })
        }
    })
    @($rows | Sort-Object Order, Category | Select-Object Key, Category, Group, Line, Count)
}

# a Safe Mode Tweak was switched to $Mode (Apply / Revert) while its State is $State: it waits for Safe Mode, or, when
# that is where it already is (switched back before the restart), leaves the waiting list. $Pending: id -> @{ Mode;
# Value }. $Value: a Choice value other than Recommended, $Current: the Choice's value now.
function Set-AkariSafePending([hashtable]$Pending, $Tweak, [string]$State, [string]$Mode, $Value = $null, $Current = $null) {
    $done = if ($null -ne $Value) { $null -ne $Current -and (Test-AkariRegMatch $Current $Value) }
            else { ($Mode -eq 'Apply' -and $State -eq 'Optimized') -or ($Mode -eq 'Revert' -and $State -eq 'Default') }
    if ($done) { $Pending.Remove($Tweak.Id) } else { $Pending[$Tweak.Id] = @{ Mode = $Mode; Value = $Value } }
}

# the lines of the restart bar: Explorer changes and changes that need a PC restart, by count
function Get-AkariRestartBarText([int]$Explorer, [int]$Reboot) {
    $s = { param($n) if ($n -eq 1) { '' } else { 's' } }
    @(
        if ($Explorer) { "Explorer needs a restart to show $Explorer change$(& $s $Explorer)." }
        if ($Reboot) { "A restart finishes $Reboot change$(& $s $Reboot)." }
    )
}

# the State line of a card. $Busy: 'Waiting', 'Running', 'Reading' or ''
function Get-AkariCatalogueStateText($Tweak, [string]$State, [string]$Busy, [bool]$SafePending) {
    if ($Busy -eq 'Reading') { return 'Reading' + [char]0x2026 }
    if ($Busy -eq 'Waiting') { return 'Waiting' + [char]0x2026 }
    if ($Busy -eq 'Running') { return 'Applying' + [char]0x2026 }
    if ($SafePending) { return 'Waiting for Safe Mode' }
    if ($Tweak.Kind -eq 'Action') { return '' }
    switch ($State) { 'Optimized' { 'Optimized' } 'Default' { 'Windows default' } 'Custom' { 'Custom value' } default { 'State unknown' } }
}

# ---- the setting pages' sections (Akari-Tool's look, ADR 0014; both apps since ADR 0017): UI\SettingGroups.psd1, shared
# with the native app's Shell/SettingGroups and CataloguePageViewModel.Sections

# a Category page's sections: @(@{ Title; Tweaks }) in order. Each group listed for the page with its Tweaks in the
# group's order (none here = left out), then the rest under More; none listed = one section with no title. $Groups =
# the psd1's Groups (@{ Page = 'Optimize/Gaming'; Name; Tweaks }). Pure.
function Get-AkariSettingSections($List, [string]$Key, $Groups) {
    $page = if ($Key.StartsWith($AkariCataloguePrefix)) { $Key.Substring($AkariCataloguePrefix.Length) } else { $Key }
    $all = @($List)
    $listed = @($Groups | Where-Object { $_.Page -eq $page })
    if (-not $listed.Count) { return @{ Title = ''; Tweaks = $all } }
    $byId = @{}
    foreach ($t in $all) { $byId[$t.Id] = $t }
    $used = @{}
    $out = [Collections.Generic.List[object]]::new()
    foreach ($g in $listed) {
        $mine = @(foreach ($id in @($g.Tweaks)) { if ($byId.ContainsKey($id) -and -not $used.ContainsKey($id)) { $used[$id] = $true; $byId[$id] } })
        if ($mine.Count) { $out.Add(@{ Title = [string]$g.Name; Tweaks = $mine }) }
    }
    $left = @($all | Where-Object { -not $used.ContainsKey($_.Id) })
    # More only beside titled sections: none of them on this PC = the page's one untitled section
    if ($left.Count) { $out.Add(@{ Title = $(if ($out.Count) { $AkariCategoryMore } else { '' }); Tweaks = $left }) }
    if (-not $out.Count) { $out.Add(@{ Title = ''; Tweaks = @() }) }
    $out.ToArray()
}

# ---- Visual effects Toggles (Performance Options' checkboxes, the native TweakCardViewModel). Windows shows
# whether an effect is on, while the one-file "off" Toggles store the state that turns it off (Apply = off,
# Revert = Windows default on), and explorer-icons-only stores IconsOnly = 1 (thumbnails off). Their cards show the
# real Windows checkbox and apply the matching direction; visual-save-thumbnails is a positive Toggle. Pure.

function Test-AkariVisualEffectToggle($Tweak) {
    [bool]($Tweak -and $Tweak.Kind -eq 'Toggle' -and $Tweak.Category -eq 'Visual effects')
}
function Test-AkariVisualEffectInverted($Tweak) {
    (Test-AkariVisualEffectToggle $Tweak) -and ($Tweak.Id -like '*-off' -or $Tweak.Id -eq 'explorer-icons-only')
}
# $true when the effect is on for the Toggle's State now
function Get-AkariToggleOn($Tweak, [string]$State) {
    if ($State -eq 'Unknown') { return $false }
    if (Test-AkariVisualEffectInverted $Tweak) { return $State -ne 'Optimized' }
    $State -eq 'Optimized'
}
# the Tweak Mode that leaves the Toggle ($On = on in Windows) so
function Get-AkariToggleMode($Tweak, [bool]$On) {
    if (Test-AkariVisualEffectInverted $Tweak) { if ($On) { 'Revert' } else { 'Apply' } }
    else { if ($On) { 'Apply' } else { 'Revert' } }
}
# whether AkariOS's recommended value leaves a Toggle on
function Get-AkariToggleDesiredOn($Tweak) {
    if (Test-AkariVisualEffectInverted $Tweak) { return -not [bool]$Tweak.AkariOS }
    if (Test-AkariVisualEffectToggle $Tweak) { return [bool]$Tweak.AkariOS }
    $true
}
# the Mode an Apply recommended queues for a Tweak
function Get-AkariApplyRecommendedMode($Tweak) {
    if ($Tweak.Kind -ne 'Toggle') { return 'Apply' }
    Get-AkariToggleMode $Tweak (Get-AkariToggleDesiredOn $Tweak)
}

# a setting's pill, where it stands at rest: Recommended (Optimized), Windows default, Custom, or '' (an Action, busy,
# failed, waiting for Safe Mode, a State not read). The native TweakCardViewModel.Pill. Pure.
function Get-AkariSettingPill($Tweak, [string]$State, [string]$Busy, [bool]$SafePending, [string]$Error) {
    if ($Tweak.Kind -eq 'Action' -or $Busy -or $SafePending -or $Error) { return '' }
    if (Test-AkariVisualEffectToggle $Tweak) {
        if ($State -eq 'Unknown') { return '' }
        if ((Get-AkariToggleOn $Tweak $State) -eq (Get-AkariToggleDesiredOn $Tweak)) { return 'Recommended' }
        if ($State -eq 'Default') { return 'Windows default' }
        return 'Custom'
    }
    switch ($State) { 'Optimized' { 'Recommended' } 'Default' { 'Windows default' } 'Custom' { 'Custom' } default { '' } }
}

# Apply recommended may set it with the others: one of AkariOS's own settings, off its value, not Advanced, not Safe
# Mode (the native CanApplyRecommended). Pure.
function Test-AkariApplyRecommended($Tweak, [string]$Pill) {
    [bool]$Tweak.AkariOS -and $Pill -in 'Windows default', 'Custom' -and $Tweak.Risk -ne 'Advanced' -and -not $Tweak.SafeMode
}

# a section heading's count: '' with no pill shown, else All as recommended / 1 differs / n differ. Pure.
function Get-AkariDifferText([int]$Pills, [int]$Differ) {
    if (-not $Pills) { return '' }
    switch ($Differ) { 0 { 'All as recommended' } 1 { '1 differs from recommended' } default { "$Differ differ from recommended" } }
}

# Apply recommended's question: the names (12, then "and n more"), Caution named. Pure.
function Get-AkariApplyRecommendedText($Tweaks) {
    $all = @($Tweaks)
    $names = @($all | Select-Object -First 12 | ForEach-Object { "- $($_.Name)" })
    if ($all.Count -gt 12) { $names += "- and $($all.Count - 12) more" }
    $text = "$($all.Count) setting$(if ($all.Count -ne 1) { 's' }) change to AkariOS's recommended value:`n`n" + ($names -join "`n")
    if (@($all | Where-Object { $_.Risk -eq 'Caution' }).Count) { $text += "`n`nSome of these are marked Caution: read them first." }
    $text
}

# ---- Optimize > Power plan's presets (UI\PowerPresets.psd1, shared with the native app's Shell/PowerPresets): build
# the plan setting by setting, or set every Choice of the page from a preset at once

# the value a preset gives a Choice: its own entry, else its All; 'Recommended' / 'Default' = the Tweak's. Pure.
function Get-AkariPowerPresetValue($Preset, $Tweak) {
    $v = if ($Preset.Values -and $Preset.Values.ContainsKey($Tweak.Id)) { $Preset.Values[$Tweak.Id] } else { $Preset.All }
    if ($v -eq 'Recommended') { return $Tweak.Recommended }
    if ($v -eq 'Default') { return Resolve-AkariDefault $Tweak.Default }
    $v
}

# the changes a preset makes: @(@{ Id; Mode; Value }) for each Choice of $Tweaks not on its value yet ($Current: id ->
# its Choice value as read, $null = not read: changed too). Mode Revert for the Default, Apply for the rest (Value
# $null = Recommended). Pure.
function Get-AkariPowerPresetPlan($Preset, $Tweaks, [hashtable]$Current) {
    foreach ($t in @($Tweaks | Where-Object { $_.Kind -eq 'Choice' })) {
        $want = Get-AkariPowerPresetValue $Preset $t
        if ($Current.ContainsKey($t.Id) -and $null -ne $Current[$t.Id] -and (Test-AkariRegMatch $Current[$t.Id] $want)) { continue }
        if (Test-AkariRegMatch $want (Resolve-AkariDefault $t.Default)) { @{ Id = $t.Id; Mode = 'Revert'; Value = $null } }
        elseif (Test-AkariRegMatch $want $t.Recommended) { @{ Id = $t.Id; Mode = 'Apply'; Value = $null } }
        else { @{ Id = $t.Id; Mode = 'Apply'; Value = $want } }
    }
}

# the preset the page's Choices are on now ($Current as above, every one read), or ''. Pure.
function Get-AkariPowerPresetActive($Presets, $Tweaks, [hashtable]$Current) {
    $choices = @($Tweaks | Where-Object { $_.Kind -eq 'Choice' })
    if (-not $choices.Count) { return '' }
    foreach ($t in $choices) { if (-not $Current.ContainsKey($t.Id) -or $null -eq $Current[$t.Id]) { return '' } }
    foreach ($p in @($Presets)) { if (-not @(Get-AkariPowerPresetPlan $p $choices $Current).Count) { return [string]$p.Name } }
    ''
}
