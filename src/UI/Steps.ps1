# Steps: the Install AkariOS page (the prototype's PAGES.install). It opens on a chooser: One-click or Guided.
# Guided = Apps -> Tweaks -> Review & Apply (docs\PLAN.md section 4), with a step header and a footer that slides up.
# Nothing changes while choosing: rows write into the Selection, Review lists it, Apply runs it once on the run page,
# then the result (step 3). Also the Legacy page list, Downloads' uninstall and installed read.
# Needs UI\Selection.ps1 and UI\Cards.ps1. Initialize-AkariSteps wires the window elements (called by UI\Shell.ps1).

. "$PSScriptRoot\OneClickLite.ps1"

$AkariSectionOrder = 'Optimize', 'Customize', 'Hardware', 'Advanced'
$AkariSectionHeaders = @{ Hardware = 'Graphics & Hardware' }
$AkariStepNames = 'Apps', 'Tweaks', 'Review & Apply'
# each step's lead under its title
$AkariStepLeads = 'Pick the apps to remove and the apps to install', 'Pick what to change. Hover a row for details.', 'These changes run in one go, after an AkariOS restore point'
# page title and subtitle per step (the last one is the result screen)
$AkariStepHeaders = @(
    , @('Apps', 'Pick the apps to remove and the apps to install')
    , @('Tweaks', 'Pick what to change. Hover a row for details.')
    , @('Review & Apply', 'These changes run in one go, after an AkariOS restore point')
    , @('Done', 'What happened to each change')
)
# 'Choose' (One-click or Guided) or 'Guided' (the steps)
$script:Mode = 'Choose'
$script:Step = 0
$script:Sel = New-AkariSelection
# Tweaks grid: one row entry per Tweak id, the category cards (@{ Card; Size }), the columns in use
$script:TweakRows = [ordered]@{}
$script:TweakCards = @()
# the Sections of the grid: @{ Section; Header; Heading; Grid }
$script:TweakSections = @()
$script:GridCols = 0
$script:TweaksView = $null
# "Show current state": rows start on the State read from this PC (Win11Debloat's "Show currently applied tweaks")
$script:UseState = $true
$script:Outcomes = @()

# the loaded Tweak with id $Id (the first one, ids ignore case), or $null; an index made once, again when
# $script:Tweaks changes size (a scan per row took seconds on the Tweaks step)
$script:TweakIndex = $null; $script:TweakIndexSize = -1; $script:TweakIndexOf = $null
function Find-AkariTweak([string]$Id) {
    if (-not $script:TweakIndex -or $script:TweakIndexSize -ne @($script:Tweaks).Count -or -not [object]::ReferenceEquals($script:TweakIndexOf, $script:Tweaks)) {
        $ix = @{}
        foreach ($t in $script:Tweaks) { if ($null -ne $t.Id -and -not $ix.ContainsKey([string]$t.Id)) { $ix[[string]$t.Id] = $t } }
        $script:TweakIndex = $ix; $script:TweakIndexSize = @($script:Tweaks).Count; $script:TweakIndexOf = $script:Tweaks
    }
    $script:TweakIndex[$Id]
}
# a restore point is made once per GUI session (or reused when one made by AkariOS already exists); no question
$script:RestoreDone = $false

# Sections and Categories shown in the Tweaks step: one-file Toggles, Choices and Actions whose Requires this PC meets
# (Core\System.ps1), plus legacy Toggles not yet ported ($Ported: Tweaks\Ported.psd1; legacy Actions and Groups stay
# on Optimize > Legacy). Pure, no WPF.
function Get-AkariStepGroups($Tweaks, [hashtable]$Ported = @{}) {
    if (-not $Ported) { $Ported = @{} }
    # apps (Section Apps: removals and installs) have their own step; Section OneClick is One-click's own steps; Tools
    # and a Tweak with Guided = $false are the Catalogue's only (Optimize > Advanced, ADR 0005)
    $list = @($Tweaks | Where-Object { $_.Section -notin 'Apps', 'OneClick', 'Tools' -and $_.Guided -ne $false -and -not $_.Group -and (($_.Legacy -and $_.Kind -eq 'Toggle' -and -not $Ported.ContainsKey($_.Id)) -or
        (-not $_.Legacy -and $_.Kind -in 'Toggle', 'Choice', 'Action' -and (-not $_.Requires -or -not (Test-AkariRequirement $_)))) })
    $sections = @($list | ForEach-Object { $_.Section } | Select-Object -Unique)
    $ordered = @($AkariSectionOrder | Where-Object { $_ -in $sections }) + @($sections | Where-Object { $_ -notin $AkariSectionOrder } | Sort-Object)
    foreach ($s in $ordered) {
        $inSec = @($list | Where-Object { $_.Section -eq $s })
        $cats = @($inSec | ForEach-Object { if ($_.Category) { $_.Category } else { 'Not yet ported' } } | Select-Object -Unique)
        $cats = @($cats | Where-Object { $_ -ne 'Not yet ported' } | Sort-Object) + @($cats | Where-Object { $_ -eq 'Not yet ported' })
        $header = if ($AkariSectionHeaders.ContainsKey($s)) { $AkariSectionHeaders[$s] } else { $s }
        [pscustomobject]@{
            Section    = $s
            Header     = $header
            Categories = @(foreach ($c in $cats) {
                $want = if ($c -eq 'Not yet ported') { '' } else { $c }
                [pscustomobject]@{ Name = $c; Ids = @($inSec | Where-Object { "$($_.Category)" -eq $want } | ForEach-Object { $_.Id }) }
            })
        }
    }
}

# the steps of Guided: Apps, Tweaks, Review & Apply; step 3 is the run page, then its result
$AkariFlows = @{ Guided = @(0, 1, 2) }

# the step before (-1) or after (+1) $Step in $Mode's flow, or $null at either end. Pure.
function Get-AkariFlowStep([string]$Mode, [int]$Step, [int]$Dir) {
    $f = @($AkariFlows[$Mode])
    $i = [array]::IndexOf($f, $Step) + $Dir
    if ($i -lt 0 -or $i -ge $f.Count) { return $null }
    $f[$i]
}

# Optimize > Legacy: its pages, in order (Downloads is a page of its own: the Optimize page lists the others)
$AkariLegacyPages = 'Check', 'Refresh', 'Setup', 'Downloads', 'Graphics', 'Windows', 'Hardware', 'Advanced'

# the rows of a Legacy page: legacy tweaks only (ADR 0004), those of page $Page, or every match of $Query. Pure.
function Get-AkariLegacyList($Tweaks, [string]$Page, [string]$Query) {
    $legacy = @($Tweaks | Where-Object { $_.Legacy })
    if ($Query) { return @($legacy | Where-Object { "$($_.Name) $($_.Description)" -like "*$Query*" }) }
    @($legacy | Where-Object { $_.Section -eq $Page })
}

# the footer's Back: Cancel on the first step (the chooser again), else the step before
function Step-AkariBack {
    # the ISO Builder's wizard shares the footer (UI\IsoBuilder.ps1)
    if ($script:Cat -eq 'ISO Builder') { Step-AkariIsoBack; return }
    if ($script:Mode -ne 'Guided') { Select-AkariPage 'Home'; return }
    Push-AkariHistory
    $prev = Get-AkariFlowStep $script:Mode $script:Step -1
    if ($null -ne $prev) { $script:Step = $prev } else { $script:Mode = 'Choose'; $script:Step = 0 }
    Show-Page
}

# the footer's Next: the next step; on Review, Apply asks once, then runs
function Step-AkariForward {
    if ($script:Cat -eq 'ISO Builder') { Step-AkariIsoNext; return }
    switch ($script:Step) {
        2 {
            $n = $script:Sel.Count
            if (-not $n) { return }
            if ($script:Busy) { Show-AkariMessage "$($script:BusyLabel) is still running. Apply these when it is done." 'Info' 'Install AkariOS'; return }
            if (-not (Confirm-AkariDialog 'Akari makes a restore point first. You can switch any Tweak back later in Optimize.' 'Apply' 'Cancel' 'Question' "Apply $n change$(if ($n -ne 1) { 's' })?")) { return }
            Start-AkariApply
        }
        3 { Reset-AkariSteps }
        default { Push-AkariHistory; $script:Step = Get-AkariFlowStep $script:Mode $script:Step 1; Show-Page }
    }
}

function Initialize-AkariSteps {
    $StepBack.Add_Click({ Step-AkariBack })
    $StepNext.Add_Click({ Step-AkariForward })
}

# ---- the Tweaks step's States: read once in the background (Start-AkariTweakStates, from the Apps step on), the view
# built when they are in (Complete-AkariTweakStates); "Reading..." until then. $AkariReadInline: read them at once on
# this thread instead (tests: no dispatcher runs there).
if ($null -eq $AkariReadInline) { $AkariReadInline = $false }
# id -> @{ State; Current } once read, else $null; the job reading them; a Quick select waiting for them; Clear-AkariSteps
# bumps Gen so a read started before it is dropped
$script:TweakStates = $null; $script:TweakStatesJob = $null; $script:QuickPending = $null; $script:TweakStatesGen = 0; $script:StepGroups = $null

# the Tweaks the grid shows (Get-AkariStepGroups), worked out once per States read
function Get-AkariStepTweaks {
    if (-not $script:StepGroups) { $script:StepGroups = @(Get-AkariStepGroups $script:Tweaks $script:Ported) }
    foreach ($g in $script:StepGroups) { foreach ($c in $g.Categories) { foreach ($id in $c.Ids) { Find-AkariTweak $id } } }
}

function Read-AkariTweakState($t) {
    $cur = $null
    if ($t.Kind -eq 'Choice') { try { $cur = Get-AkariChoiceValue $t } catch { } }
    @{ State = (Get-AkariState $t); Current = $cur }
}

function Start-AkariTweakStates {
    if ($script:TweakStates -or $script:TweakStatesJob) { return }
    # Actions have no State (Get-AkariState: Unknown): nothing to read
    $list = @(Get-AkariStepTweaks | Where-Object { $_ -and $_.Kind -ne 'Action' })
    if ($AkariReadInline -or -not $list.Count) {
        $m = @{}
        foreach ($t in $list) { $m[$t.Id] = Read-AkariTweakState $t }
        $script:TweakStates = $m
        return
    }
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $shared = [hashtable]::Synchronized(@{ Items = @($list | ForEach-Object { @{ Id = $_.Id; Source = $_.Source; Legacy = [bool]$_.Legacy } }); States = [hashtable]::Synchronized(@{}) })
    # one-file Tweaks from their file, legacy ones from the legacy files (a script block must not cross runspaces)
    $code = @"
`$legacy = `$null
foreach (`$i in `$AkariShared.Items) {
    try {
        if (`$i.Legacy) {
            if (`$null -eq `$legacy) { `$legacy = @{}; foreach (`$x in @(Import-AkariLegacyTweaks $(& $q "$Root\Tweaks"))) { `$legacy[`$x.Id] = `$x } }
            `$t = `$legacy[`$i.Id]
        } else { `$t = Import-AkariTweakFile -Path `$i.Source -TweaksRoot $(& $q "$Root\Tweaks") }
        `$cur = `$null
        if (`$t.Kind -eq 'Choice') { try { `$cur = Get-AkariChoiceValue `$t } catch { } }
        `$AkariShared.States[`$i.Id] = @{ State = (Get-AkariState `$t); Current = `$cur }
    } catch { `$AkariShared.States[`$i.Id] = @{ State = 'Unknown'; Current = `$null } }
}
"@
    $job = Start-AkariJob $code ([System.Collections.Concurrent.ConcurrentQueue[string]]::new()) "$Root\Core" $shared
    $job.Gen = $script:TweakStatesGen
    $script:TweakStatesJob = $job
    $tm = [Windows.Threading.DispatcherTimer]::new()
    $tm.Interval = [TimeSpan]::FromMilliseconds(200)
    $tm.Tag = $job
    $tm.Add_Tick({
        param($s, $a)
        $j = $s.Tag
        if (-not $j.Handle.IsCompleted) { return }
        $s.Stop()
        try { [void]$j.Ps.EndInvoke($j.Handle) } catch { Write-ErrLog "Tweak states: $_" }
        $j.Ps.Dispose(); $j.Rs.Dispose()
        Complete-AkariTweakStates $j
    })
    $tm.Start()
}

# the States are in: the grid is built if its step is showing, and a Quick select that waited for them is picked
function Complete-AkariTweakStates($Job) {
    if ($script:TweakStatesJob -eq $Job) { $script:TweakStatesJob = $null }
    if ($Job.Gen -ne $script:TweakStatesGen) { return }
    $m = @{}
    foreach ($i in $Job.Shared.Items) { $m[$i.Id] = if ($Job.Shared.States.ContainsKey($i.Id)) { $Job.Shared.States[$i.Id] } else { @{ State = 'Unknown'; Current = $null } } }
    $script:TweakStates = $m
    Resume-AkariQuickSelect
    # Show-Page rebuilds the step (clearing the stepper and "Reading..." line it showed meanwhile); Show-AkariSteps alone would append to them
    if ($script:Mode -eq 'Guided' -and $script:Step -eq 1 -and $script:Cat -eq 'Install AkariOS') { Show-Page }
}

# both reads a Quick select needs (the Tweaks' States, the Store packages): started, and true once both are in
function Test-AkariStepsRead {
    Start-AkariTweakStates
    Start-AkariAppxRead
    [bool]($script:TweakStates -and $script:Appx)
}

# a Quick select that waited for the reads, picked once both are in
function Resume-AkariQuickSelect {
    $p = $script:QuickPending
    if (-not $p -or -not $script:TweakStates -or -not $script:Appx) { return }
    $script:QuickPending = $null
    Set-AkariQuickSelect $p
}

# a Tweak's row; its State from the background read (read here when it has none: an Action, or a test)
function New-AkariRowEntry($t) {
    $r = if ($script:TweakStates -and $script:TweakStates.ContainsKey($t.Id)) { $script:TweakStates[$t.Id] } else { Read-AkariTweakState $t }
    $state = $r.State
    $cur = $r.Current
    $e = New-AkariTweakRow $t $state $cur
    switch ($t.Kind) {
        'Choice' {
            $e.Control.Add_SelectionChanged({
                param($s, $a)
                if ($s.SelectedItem) { Set-AkariChoiceTarget ([string]$s.Tag) $(if ($s.SelectedIndex -eq 0) { 'None' } else { $s.SelectedItem.Tag }) }
            })
            $e.Control.Add_LostKeyboardFocus({
                param($s, $a)
                if ($s.IsKeyboardFocusWithin) { return }
                $x = $script:TweakRows[[string]$s.Tag]
                $v = Get-AkariComboValue $x
                if ($null -eq $v) { Set-AkariRowControl $x $x.Shown } else { Set-AkariChoiceTarget ([string]$s.Tag) $v }
            })
        }
        default { $e.Control.Add_Click({ param($s, $a) Step-AkariCheck ([string]$s.Tag) }) }
    }
    $e
}

# puts every row back where it starts (per "Show current state") and drops their changes from the Selection
# (only the Tweak rows': the apps picked in the Apps step stay)
function Reset-AkariTweakRows {
    foreach ($e in $script:TweakRows.Values) {
        $e.Initial = Get-AkariRowStart $e $script:UseState
        $e.Shown = $e.Initial
        Set-AkariRowControl $e $e.Initial
        if ($script:Sel.Contains($e.Tweak.Id)) { $script:Sel.Remove($e.Tweak.Id) }
    }
    # the changes a preset brought for Tweaks with no row here go too
    foreach ($id in @($script:Sel.Keys)) { if ($script:Sel[$id].Hidden) { $script:Sel.Remove($id) } }
    Update-AkariStepFooter
}

# a checkbox was clicked: checked = Apply (after a confirmation when one is needed), unchecked = Revert or no change
function Step-AkariCheck([string]$Id) {
    $e = $script:TweakRows[$Id]
    if ($e.Muted) { return }
    $t = $e.Tweak
    $next = Get-AkariCheckTarget ([bool]$e.Control.IsChecked) $e.Initial
    $q = Get-AkariConfirmText $t $next
    if ($q -and -not (Confirm-AkariDialog $q 'Continue')) {
        Set-AkariRowControl $e $(if ($e.Control.IsChecked) { 'None' } else { 'Optimized' })
        return
    }
    Set-AkariPending $script:Sel $t $e.State $next
    Update-AkariStepFooter
}

# a Choice row picked $Value ('None' = No change)
function Set-AkariChoiceTarget([string]$Id, $Value) {
    $e = $script:TweakRows[$Id]
    if ($e.Muted) { return }
    if ("$Value" -eq 'None') { $same = ("$($e.Shown)" -eq 'None') } else { $same = ("$($e.Shown)" -ne 'None') -and (Test-AkariRegMatch $Value $e.Shown) }
    if ($same) { return }
    $q = if ("$Value" -eq 'None') { $null } else { Get-AkariConfirmText $e.Tweak $Value }
    if ($q -and -not (Confirm-AkariDialog $q 'Continue')) { Set-AkariRowControl $e $e.Shown; return }
    $e.Shown = $Value
    Set-AkariPending $script:Sel $e.Tweak $e.State $Value $e.Current
    Update-AkariStepFooter
}

# ---- Quick select (Core\Presets.ps1): a preset replaces the whole Selection, Apps and Tweaks alike

# the presets the menu lists: built-in (Presets\), Last used, the user's own
function Get-AkariQuickSelectList {
    $all = @(Get-AkariPresets "$Root\Presets")
    # not AkariOS Lite: most of it is One-click Lite's own steps, which Guided doesn't list
    @($all | Where-Object { $_.Builtin -and $_.Name -ne $AkariLitePreset }) + @(Get-AkariLastUsed | Where-Object { $_ }) + @($all | Where-Object { -not $_.Builtin })
}

# puts the Selection on $Preset: every row back where it starts, then the preset's changes checked. Both views are
# built first (they read every State and app once). Wildcards (appx/*, ...) are remembered for the features read later.
function Set-AkariQuickSelect($Preset) {
    # the rows need the States and the apps: picked once both background reads are in (Resume-AkariQuickSelect)
    if (-not (Test-AkariStepsRead)) {
        $script:QuickPending = $Preset
        Add-Log "Quick select: $($Preset.Name), picked once the apps and the current state of each tweak are read"
        return
    }
    [void](Get-AkariAppsView)
    [void](Get-AkariTweaksView)
    $known = @($script:Tweaks) + @($script:AppRows.Values | ForEach-Object { $_.Tweak })
    $plan = Resolve-AkariPreset $Preset $known
    Reset-AkariTweakRows
    foreach ($e in @($script:AppRows.Values)) { Set-AkariAppChecked $e $false }
    $script:Sel = New-AkariSelection
    $byId = @{}; foreach ($i in $plan.Items) { $byId[$i.Id] = $i }
    $wild = @($Preset.Entries | Where-Object { $_.Id -like '*/[*]' } | ForEach-Object { $_.Id.Substring(0, $_.Id.Length - 2) })
    Select-AkariApps ({ param($t) ($t.Group -and $t.Group -in $wild -and -not $t.Keep) -or $byId.ContainsKey($t.Id) }.GetNewClosure())
    foreach ($e in @($script:AppRows.Values | Where-Object { -not (Test-AkariRemoveRow $_) -and $byId.ContainsKey($_.Tweak.Id) })) { Set-AkariAppChecked $e $true }
    $missing = 0
    foreach ($i in $plan.Items) {
        $e = $script:TweakRows[$i.Id]
        if (-not $e) {
            if ($script:AppRows.Contains($i.Id)) { continue }
            # a Toggle or Choice Guided doesn't show (Optimize > Advanced only): selected all the same, listed apart
            # on Review (never an Action, nor One-click's own steps)
            $t = Find-AkariTweak $i.Id
            if ($t -and @(Get-AkariExportTweaks @($t)).Count) { Set-AkariHiddenPending $t $i } else { $missing++ }
            continue
        }
        $t = $e.Tweak
        $target = if ($i.Mode -eq 'Revert') { 'Default' } elseif ($t.Kind -eq 'Choice') { if ($i.ContainsKey('Value')) { $i.Value } else { $t.Recommended } } else { 'Optimized' }
        Set-AkariRowControl $e $(if ($target -eq 'Default' -and $t.Kind -ne 'Choice') { 'None' } elseif ($target -eq 'Default') { Resolve-AkariDefault $t.Default } else { $target })
        if ($t.Kind -eq 'Choice') { $e.Shown = $(if ($target -eq 'Default') { Resolve-AkariDefault $t.Default } else { $target }) }
        Set-AkariPending $script:Sel $t $e.State $(if ($target -eq 'Default' -and $t.Kind -eq 'Choice') { Resolve-AkariDefault $t.Default } else { $target }) $e.Current
    }
    Update-AkariAppsStatus
    Update-AkariStepFooter
    $note = if ($missing -or $plan.Unknown.Count) { " ($($missing + $plan.Unknown.Count) not on this PC or not shown here)" } else { '' }
    Add-Log "Quick select: $($Preset.Name), $($script:Sel.Count) changes$note"
}

# a preset's change to a Tweak with no row on the Tweaks step: its State read now, the change marked Hidden
function Set-AkariHiddenPending($Tweak, $Item) {
    $cur = $null
    if ($Tweak.Kind -eq 'Choice') { try { $cur = Get-AkariChoiceValue $Tweak } catch { } }
    $def = Resolve-AkariDefault $Tweak.Default
    $target = if ($Item.Mode -eq 'Revert') { if ($Tweak.Kind -eq 'Choice') { $def } else { 'Default' } }
              elseif ($Tweak.Kind -eq 'Choice') { if ($Item.ContainsKey('Value')) { $Item.Value } else { $Tweak.Recommended } }
              else { 'Optimized' }
    Set-AkariPending $script:Sel $Tweak (Get-AkariState $Tweak) $target $cur
    if ($script:Sel.Contains($Tweak.Id)) { $script:Sel[$Tweak.Id].Hidden = $true }
}

# saves the current Selection as a user preset (asks for its name)
function Save-AkariQuickSelect {
    if (-not $script:Sel.Count) { Show-AkariMessage 'Pick some changes first, then save them as a preset.'; return }
    $name = Read-AkariText 'A name for this preset:' 'Save' 'Save as preset'
    if (-not $name) { return }
    $path = Save-AkariPreset $name @(Get-AkariPlanItems $script:Sel) 'Saved from Install AkariOS'
    Add-Log "Preset saved: $path"
}

# the Quick select button: a menu of presets, built each time it opens (a preset saved just now is listed)
function New-AkariQuickSelect {
    $b = [Windows.Controls.Button]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Btn')
    $b.Content = 'Quick select ' + [char]0x25BE
    $b.ToolTip = 'Pick a preset: it replaces every pick on the Apps and Tweaks steps'
    $b.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    $b.ContextMenu = [Windows.Controls.ContextMenu]::new()
    $b.Add_Click({
        param($s, $a)
        $m = $s.ContextMenu
        $m.Items.Clear()
        foreach ($p in @(Get-AkariQuickSelectList)) {
            $it = [Windows.Controls.MenuItem]::new()
            $it.Header = $(if ($p.Builtin -and $p.Name -eq 'AkariOS') { 'AkariOS (recommended)' } else { $p.Name })
            $it.ToolTip = $p.Description
            $it.Tag = $p
            $it.Add_Click({ param($x, $y) Set-AkariQuickSelect $x.Tag })
            [void]$m.Items.Add($it)
        }
        [void]$m.Items.Add([Windows.Controls.Separator]::new())
        $save = [Windows.Controls.MenuItem]::new()
        $save.Header = 'Save current as preset' + [char]0x2026
        $save.Add_Click({ Save-AkariQuickSelect })
        [void]$m.Items.Add($save)
        $m.PlacementTarget = $s
        $m.Placement = 'Bottom'
        $m.IsOpen = $true
    })
    $b
}

# the command bar above the Tweaks: Quick select (Presets), Clear selection, Show current state
function New-AkariTweaksToolbar {
    $bar = [Windows.Controls.WrapPanel]::new()
    $bar.Margin = [Windows.Thickness]::new(0, 0, 0, 12)
    $quick = New-AkariQuickSelect
    $clear = New-AkariAppsButton 'Clear selection' 'Undo every pick on this page' { Reset-AkariTweakRows } -Subtle
    $show = [Windows.Controls.CheckBox]::new()
    $show.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Check')
    $show.Content = 'Show current state'
    $show.ToolTip = 'Check the Tweaks already applied on this PC. Unchecking one of them reverts it.'
    $show.IsChecked = $script:UseState
    $show.VerticalAlignment = 'Center'
    $show.Margin = [Windows.Thickness]::new(8, 0, 0, 0)
    $show.Add_Click({ param($s, $a) $script:UseState = [bool]$s.IsChecked; Reset-AkariTweakRows })
    foreach ($x in $quick, $clear, $show) { [void]$bar.Children.Add($x) }
    # the filter box (the native app's): rows by name and description, every Category it matches opened
    $script:TweaksQuery = ''
    $fb = New-AkariFilterBox 'Filter tweaks' 280 { param($q) Set-AkariTweaksFilter $q }
    $fb.Box.Margin = [Windows.Thickness]::new(8, 0, 0, 0); $fb.Box.VerticalAlignment = 'Center'
    [void]$bar.Children.Add($fb.Box)
    $bar
}

# builds the Tweaks view once: an InfoBar, the command bar, then per Section a header and an expander per Category
# (WinUI SettingsExpander; the first two open), whose header says "n of m" picked and follows every change
function Get-AkariTweaksView {
    if ($script:TweaksView) { return $script:TweaksView }
    # the States first: until they are read, a ring and a line saying so (Complete-AkariTweakStates shows the step again)
    if (-not $script:TweakStates) {
        Start-AkariTweakStates
        if (-not $script:TweakStates) { return New-AkariReading ('Reading the current state of each tweak' + [char]0x2026) }
    }
    $script:TweakCards = @()
    $script:TweakSections = @()
    if (-not $script:StepGroups) { $script:StepGroups = @(Get-AkariStepGroups $script:Tweaks $script:Ported) }
    $view = [Windows.Controls.StackPanel]::new()
    $ib = New-AkariInfoBar 'Info' 'Ticked rows are on this PC already' 'Untick one to switch it back, tick one to apply it. Quick select picks the AkariOS setup in one go.'
    [void]$view.Children.Add($ib.Bar)
    [void]$view.Children.Add((New-AkariTweaksToolbar))
    $open = 0
    foreach ($g in $script:StepGroups) {
        $sec = @{ Section = $g.Section; Header = $g.Header }
        $sec.Heading = New-AkariSection $g.Header -First:($g -eq $script:StepGroups[0])
        [void]$view.Children.Add($sec.Heading)
        foreach ($c in $g.Categories) {
            # one-file tweaks: an expander per Category; legacy tweaks: one per old page, "Not yet ported"
            $legacy = ($c.Name -eq 'Not yet ported')
            $title = if ($legacy) { $g.Section } else { $c.Name }
            $ex = New-AkariExpander (Get-AkariCategoryIcon $title) $title "$(@($c.Ids).Count) Tweaks$(if ($legacy) { ', not yet ported' })" ($open -lt 2)
            $open++
            foreach ($id in $c.Ids) {
                $t = Find-AkariTweak $id
                $e = New-AkariRowEntry $t
                $e.Card = $ex.Card
                $script:TweakRows[$id] = $e
                [void]$ex.Body.Children.Add($e.Row)
            }
            $script:TweakCards += @{ Card = $ex.Card; Head = $ex.Head; Count = $ex.Count; Ids = @($c.Ids); Section = $g.Section; Body = $ex.Body }
            [void]$view.Children.Add($ex.Card)
        }
        $script:TweakSections += $sec
    }
    $script:TweaksView = $view
    Reset-AkariTweakRows
    $view
}

# each expander's "n of m": the Tweaks of its Category picked in the Selection
function Update-AkariTweakCounts {
    foreach ($c in $script:TweakCards) {
        $n = @($c.Ids | Where-Object { $script:Sel.Contains($_) }).Count
        $c.Count.Text = "$n of $(@($c.Ids).Count)"
    }
}

# the filter box on the Tweaks step: hide rows that don't match, then expanders left empty, then empty Sections; a
# filter opens every Category it matches. No argument = the box's query ($script:TweaksQuery)
function Set-AkariTweaksFilter($q = $null) {
    if ($null -ne $q) { $script:TweaksQuery = "$q".Trim() }
    $q = $script:TweaksQuery
    if (-not $script:TweaksView) { return }
    foreach ($e in $script:TweakRows.Values) {
        $hit = (-not $q) -or ("$($e.Tweak.Name) $($e.Tweak.Description)" -like "*$q*")
        $e.Row.Visibility = if ($hit) { 'Visible' } else { 'Collapsed' }
    }
    foreach ($c in $script:TweakCards) {
        $any = @($c.Body.Children | Where-Object { $_.Visibility -eq 'Visible' }).Count -gt 0
        $c.Card.Visibility = if ($any) { 'Visible' } else { 'Collapsed' }
        if ($q -and $any -and -not $c.Head.IsChecked) { $c.Head.IsChecked = $true; Set-AkariSize $c.Head.Tag Height 'Auto' Base }
    }
    foreach ($sec in $script:TweakSections) {
        $any = @($script:TweakCards | Where-Object { $_.Section -eq $sec.Section -and $_.Card.Visibility -eq 'Visible' }).Count -gt 0
        $sec.Heading.Visibility = if ($any) { 'Visible' } else { 'Collapsed' }
    }
}

# the footer (.foot): "Step n of 3 . Name", the bar at n / 3, Cancel / Back, and Next ("Apply n changes" on Review)
function Update-AkariStepFooter {
    Update-AkariTweakCounts
    if ($script:Mode -ne 'Guided' -or $script:Step -gt 2) { return }
    $n = $script:Sel.Count
    $StepBack.IsEnabled = $true
    $StepLabel.Text = "Step $($script:Step + 1) of 3 $([char]0x00B7) $($AkariStepNames[$script:Step])"
    Start-AkariMotion $StepFill Fill $null (($script:Step + 1) / 3) -Speed Slow
    $StepBack.Content = if ($script:Step -eq 0) { 'Cancel' } else { 'Back' }
    if ($script:Step -eq 2) { $StepNext.Content = "Apply $n change$(if ($n -ne 1) { 's' })"; $StepNext.IsEnabled = ($n -gt 0) }
    else { $StepNext.Content = 'Next'; $StepNext.IsEnabled = $true }
}

# One-click: the AkariOS preset's Run (Presets\AkariOS.json: preparation, Safe Mode, then the debloat and tweaks, with
# restarts in between: Core\Phases.ps1), in Akari's own console: the window closes and Akari.ps1 starts the Run there
# after ShowDialog returns (no new window). First the choices (Read-AkariOneClickPicks), then the warning built from
# them (Confirm-AkariOneClick); Akari.ps1 applies the picks to the preset (Get-AkariOneClickPreset).

# One-click's questions, each @{ Key; Title; Text; Options = @{ Label; Value; Note }; Selected }, in the order asked:
# the browser (only when the installs list one), Edge, OneDrive, Store apps, Xbox, Windows Security, graphics drivers,
# Windows Update (Security updates only on Pro and higher: $IsHome leaves it out), notifications, IPv6, the theme, the
# wallpaper, the taskbar, animations, the timer resolution service. A laptop starts on Keep my drivers. Pure.
function Get-AkariOneClickQuestions($Browsers, [string]$Chassis = '', [bool]$IsHome = $false) {
    $laptop = ($Chassis -eq 'Laptop')
    $rec = 'Recommended'
    $b = @($Browsers | Where-Object { $_ })
    if ($b.Count) {
        $opts = @($b | ForEach-Object { @{ Label = [string]$_.Name; Value = [string]$_.Id; Note = $(if ($_.Id -eq $AkariOneClickBrowser) { $rec } else { '' }) } }) +
            @{ Label = 'No browser'; Value = ''; Note = '' }
        @{ Key = 'Browser'; Title = 'Browser'; Text = 'Pick a browser to install.'; Options = $opts; Selected = 0 }
    }
    @{ Key = 'KeepEdge'; Title = 'Microsoft Edge'; Selected = 0
       Text = 'AkariOS removes Microsoft Edge (WebView2, which apps need, stays). It stays anyway when Edge is the browser you picked.'
       Options = @(
           @{ Label = 'Remove Microsoft Edge'; Value = $false; Note = $rec }
           @{ Label = 'Keep Microsoft Edge'; Value = $true; Note = '' }) }
    @{ Key = 'KeepOneDrive'; Title = 'OneDrive'; Selected = 0
       Text = 'Keep OneDrive if you sync files or back up your folders with it.'
       Options = @(
           @{ Label = 'Remove OneDrive'; Value = $false; Note = $rec }
           @{ Label = 'Keep OneDrive'; Value = $true; Note = '' }) }
    @{ Key = 'StoreApps'; Title = 'Store apps'; Selected = 0
       Text = 'The Microsoft Store, Photos, Paint, Notepad and the Snipping Tool always stay.'
       Options = @(
           @{ Label = 'Remove every app AkariOS removes'; Value = 'All'; Note = $rec }
           @{ Label = 'Keep the everyday apps (Calculator, Camera, Media Player, Clock, Sound Recorder, Sticky Notes)'; Value = 'Everyday'; Note = '' }
           @{ Label = 'Don''t remove Store apps'; Value = 'None'; Note = '' }) }
    @{ Key = 'KeepXbox'; Title = 'Xbox and Game Pass'; Selected = 0
       Text = 'The Xbox app, Xbox sign-in and the Game Bar are needed for Game Pass and some Microsoft Store games.'
       Options = @(
           @{ Label = 'Remove the Xbox apps'; Value = $false; Note = $rec }
           @{ Label = 'Keep the Xbox apps'; Value = $true; Note = '' }) }
    @{ Key = 'Security'; Title = 'Windows Security'; Selected = 0
       Text = 'Some anti-cheats need virtualization-based security or memory integrity on: leave Windows Security as it is for them.'
       Options = @(
           @{ Label = 'AkariOS optimization'; Value = 'AkariOS'; Note = $rec }
           @{ Label = 'Only turn off virtualization-based security'; Value = 'Vbs'; Note = '' }
           @{ Label = 'Leave Windows Security as it is'; Value = 'Windows'; Note = '' }) }
    @{ Key = 'Drivers'; Title = 'Graphics drivers'; Selected = $(if ($laptop) { 1 } else { 0 })
       Text = 'Display Driver Uninstaller removes the graphics and audio drivers in Safe Mode; you install a fresh graphics driver afterwards. A laptop''s own drivers can be hard to get back.'
       Options = @(
           @{ Label = 'Clean them with DDU'; Value = $true; Note = $(if ($laptop) { '' } else { $rec }) }
           @{ Label = 'Keep my drivers'; Value = $false; Note = $(if ($laptop) { $rec } else { '' }) }) }
    $update = @(@{ Label = 'Pause updates for a year, no driver updates'; Value = 'Paused'; Note = $rec })
    if (-not $IsHome) { $update += @{ Label = 'Security updates only'; Value = 'SecurityOnly'; Note = '' } }
    $update += @{ Label = 'Leave Windows Update as it is'; Value = 'Windows'; Note = '' }
    @{ Key = 'Update'; Title = 'Windows Update'; Selected = 0; Options = $update
       Text = 'Paused, Windows doesn''t update or restart while you play; you update by hand when you choose to.' }
    @{ Key = 'Notifications'; Title = 'Notifications'; Selected = 0
       Text = 'Keep them if you rely on alerts from apps such as Discord, mail or your calendar.'
       Options = @(
           @{ Label = 'Turn notifications off'; Value = $true; Note = $rec }
           @{ Label = 'Keep notifications'; Value = $false; Note = '' }) }
    @{ Key = 'Ipv4Only'; Title = 'IPv6'; Selected = 0
       Text = 'AkariOS turns IPv6 off. Keep it if your internet provider or network needs it.'
       Options = @(
           @{ Label = 'IPv4 only'; Value = $true; Note = $rec }
           @{ Label = 'Keep IPv6 on'; Value = $false; Note = '' }) }
    @{ Key = 'Theme'; Title = 'Theme'; Selected = 0; Text = ''
       Options = @(
           @{ Label = 'AkariOS black theme (dark mode, black accent and lock screen, no transparency)'; Value = 'AkariOS'; Note = $rec }
           @{ Label = 'Dark mode only'; Value = 'Dark'; Note = '' }
           @{ Label = 'Leave the theme as it is'; Value = 'Windows'; Note = '' }) }
    @{ Key = 'Wallpaper'; Title = 'Wallpaper'; Selected = 0; Text = ''
       Options = @(
           @{ Label = 'AkariOS wallpaper'; Value = 'AkariOS'; Note = $rec }
           @{ Label = 'Black wallpaper'; Value = 'Black'; Note = '' }
           @{ Label = 'Leave it as it is'; Value = 'Windows'; Note = '' }) }
    @{ Key = 'Taskbar'; Title = 'Taskbar'; Selected = 0
       Text = 'Either way Widgets, Chat, Copilot and the other extras are hidden.'
       Options = @(
           @{ Label = 'AkariOS taskbar (left aligned, no search or Task view, apps unpinned, every tray icon shown)'; Value = 'AkariOS'; Note = $rec }
           @{ Label = 'Leave the taskbar layout as it is'; Value = 'Windows'; Note = '' }) }
    @{ Key = 'Animations'; Title = 'Animations'; Selected = 0
       Text = 'Windows'' animations, fades and shadows. Off feels snappier; on looks like Windows usually does.'
       Options = @(
           @{ Label = 'Turn animations off'; Value = $true; Note = $rec }
           @{ Label = 'Keep the animations'; Value = $false; Note = '' }) }
    @{ Key = 'TimerResolution'; Title = 'Timer resolution service'; Selected = 0
       Text = 'A small service that keeps the Windows timer at about 0.5 ms for smoother frame pacing. It uses a little more power.'
       Options = @(
           @{ Label = 'Don''t install it'; Value = $false; Note = $rec }
           @{ Label = 'Install the timer resolution service'; Value = $true; Note = '' }) }
}

# the picks (New-AkariOneClickPicks' shape) from each question's picked option index (by Key). Pure.
function ConvertTo-AkariOneClickPicks($Questions, $Picked, [string]$Chassis = '') {
    $p = New-AkariOneClickPicks $Chassis
    $p.Browser = ''
    foreach ($q in @($Questions)) {
        $i = if ($Picked.ContainsKey($q.Key)) { [int]$Picked[$q.Key] } else { [int]$q.Selected }
        $p[$q.Key] = $q.Options[$i].Value
    }
    $p
}

# an option as the dialog shows it: its label, "(Recommended)" after the recommended one. Pure.
function Get-AkariOneClickOptionText($Option) {
    if ($Option.Note) { "$($Option.Label) ($($Option.Note))" } else { [string]$Option.Label }
}

# the summary page: one "- Title: answer" line per question. Pure.
function Get-AkariOneClickSummary($Questions, $Picked) {
    $lines = @('Check your choices. Back changes them; nothing changes on this PC until you start.')
    foreach ($q in @($Questions)) {
        $i = if ($Picked.ContainsKey($q.Key)) { [int]$Picked[$q.Key] } else { [int]$q.Selected }
        $lines += "- $($q.Title): $($q.Options[$i].Label)"
    }
    $lines -join "`n"
}

# the buttons of question $Index of $Count: no Back on the first. Pure.
function Get-AkariOneClickButtons([int]$Index) {
    if ($Index -eq 0) { , @('Cancel', 'Next') } else { , @('Cancel', 'Back', 'Next') }
}

# One-click's choices, one question per dialog (Back / Next), then the summary (Back / Continue); the picks, or $null
# when cancelled. A dialog that can't open = the recommended picks.
function Read-AkariOneClickPicks([string]$Chassis = '', [bool]$IsHome = $false) {
    $questions = @(Get-AkariOneClickQuestions @(Get-AkariOneClickBrowsers $script:Tweaks) $Chassis $IsHome)
    $picked = @{}
    try {
        $i = 0
        while ($true) {
            if ($i -ge $questions.Count) {
                $d = New-AkariDialog (Get-AkariOneClickSummary $questions $picked) 'One-click: your choices' @('Cancel', 'Back', 'Continue') 'None' -Width 560
                $r = Invoke-AkariDialog $d
                if ($r -eq 'Back') { $i = $questions.Count - 1; continue }
                if ($r -ne 'Continue') { return $null }
                break
            }
            $q = $questions[$i]
            $sel = if ($picked.ContainsKey($q.Key)) { [int]$picked[$q.Key] } else { [int]$q.Selected }
            $labels = [string[]]@($q.Options | ForEach-Object { Get-AkariOneClickOptionText $_ })
            $d = New-AkariDialog ([string]$q.Text) "$($q.Title) ($($i + 1) of $($questions.Count))" (Get-AkariOneClickButtons $i) 'None' -Choices $labels -Selected $sel -Width 560
            $r = Invoke-AkariDialog $d
            if ($r -notin 'Back', 'Next') { return $null }
            for ($k = 0; $k -lt $d.Tag.Choices.Count; $k++) { if ($d.Tag.Choices[$k].IsChecked) { $picked[$q.Key] = $k } }
            if ($r -eq 'Back') { $i-- } else { $i++ }
        }
    } catch { Write-ErrLog "Dialog: $($_.Exception.Message)" }
    ConvertTo-AkariOneClickPicks $questions $picked $Chassis
}

# the warning before One-click starts, from the picks (the native LaptopNote for a laptop). Pure.
function Get-AkariOneClickConfirmText($Picks) {
    $lines = @("AkariOS changes a lot of Windows.",
        '- Run it on a fresh install or a PC you can reinstall. Undo (Settings > Recovery) puts settings back; removed apps and drivers stay removed.')
    switch ($Picks.Security) {
        'AkariOS' { $lines += '- Security is reduced on purpose (Defender settings, UAC, memory integrity).' }
        'Vbs' { $lines += '- Virtualization-based security is turned off.' }
    }
    $safe = ($Picks.Security -eq 'AkariOS') -or $Picks.Drivers
    $lines += "- Your PC restarts several times$(if ($safe) { ', once into Safe Mode' }). Save your work and don't interrupt it."
    if ($Picks.Drivers) { $lines += '- Graphics and audio drivers are removed. Install a fresh graphics driver afterwards.' }
    $lines += '- It is tuned for desktops: power saving is turned off.'
    $lines += '- It needs an internet connection.'
    $q = $lines -join "`n"
    if ($Picks.Chassis -eq 'Laptop') { $q += "`n`nThis PC is a laptop: the Ultimate Performance power plan is left out, so your power plan and battery life stay as they are." }
    $q
}

# one confirmation: what the setup will do, then its warning
function Confirm-AkariOneClick($Picks) {
    $t = if ($Picks.Browser) { Find-AkariTweak ([string]$Picks.Browser) }
    $name = if ($t) { [string]$t.Name } else { [string]$Picks.Browser }
    if ($Picks.Lite) {
        $text = (@(Get-AkariLiteSummary $Picks $name) + '' + (Get-AkariLiteConfirmText $Picks)) -join "`n"
        return Confirm-AkariDialog $text 'Start One-click' 'Cancel' 'Warning' 'Start One-click Lite?'
    }
    $text = (@(Get-AkariStandardSummary $Picks $name) + '' + (Get-AkariOneClickConfirmText $Picks)) -join "`n"
    Confirm-AkariDialog $text 'Start One-click' 'Cancel' 'Warning' 'Start One-click Standard?'
}

# One-click with optional picks: the Standard card and the Customize screen call this with theirs; no argument =
# the recommended picks with the chosen browser. Lite picks ($Picks.Lite) run the Lite preset. One confirmation, then
# the install screen in the window.
function Start-AkariOneClick($Picks = $null) {
    $path = if ($Picks -and $Picks.Lite) { "$Root\Presets\AkariOS-Lite.json" } else { "$Root\Presets\AkariOS.json" }
    if (-not (Test-Path $path)) { Show-AkariMessage "Missing: $path" 'Error'; return }
    if ($script:Busy) { Show-AkariMessage "$($script:BusyLabel) is still running. Start One-click when it is done." 'Info' 'One-click'; return }
    $chassis = try { Get-AkariChassis } catch { 'Desktop' }
    $isHome = try { (Get-AkariEdition) -like 'Core*' } catch { $false }
    if ($null -eq $Picks) { $Picks = Get-AkariOneClickDefaultPicks $chassis $isHome }
    if (-not (Confirm-AkariOneClick $Picks)) { return }
    foreach ($n in $(if ($Picks.Lite) { Get-AkariLiteNotes $Picks } else { Get-AkariOneClickNotes $Picks })) { Write-ErrLog $n }
    # the picks, then the install screen in the window (UI\InstallRun.ps1, ADR 0023); the restore point rule is asked
    # here, the job makes the restore point first
    $script:OneClickPicks = $Picks
    $restore = Get-AkariRestoreChoice 'OneClick'
    Write-ErrLog "One-click started: $path"
    Start-AkariInstallRun -Path $path -Picks $Picks -Restore $restore
}

# the recommended picks for Standard: each question on its default, the browser from the chooser's browser row.
function Get-AkariOneClickDefaultPicks([string]$Chassis, [bool]$IsHome) {
    $questions = @(Get-AkariOneClickQuestions @(Get-AkariOneClickBrowsers $script:Tweaks) $Chassis $IsHome)
    $picked = @{}
    foreach ($q in $questions) {
        if ($q.Key -eq 'Browser') {
            for ($i = 0; $i -lt $q.Options.Count; $i++) { if ($q.Options[$i].Value -eq $script:OneClickBrowser) { $picked['Browser'] = $i } }
        } else { $picked[$q.Key] = [int]$q.Selected }
    }
    ConvertTo-AkariOneClickPicks $questions $picked $Chassis
}

# the picks from the Customize screen: each chip's picked option index, the rest on its default.
function Get-AkariOneClickCustomPicks([string]$Chassis, [bool]$IsHome) {
    $questions = @(Get-AkariOneClickQuestions @(Get-AkariOneClickBrowsers $script:Tweaks) $Chassis $IsHome)
    $picked = @{}
    foreach ($q in $questions) {
        if ($q.Key -eq 'Browser') {
            for ($i = 0; $i -lt $q.Options.Count; $i++) { if ($q.Options[$i].Value -eq $script:OneClickBrowser) { $picked['Browser'] = $i } }
        } elseif ($script:OneClickPicked.ContainsKey($q.Key)) { $picked[$q.Key] = [int]$script:OneClickPicked[$q.Key] }
        else { $picked[$q.Key] = [int]$q.Selected }
    }
    ConvertTo-AkariOneClickPicks $questions $picked $Chassis
}

# Lite's questions on this PC, and its picks: the recommended ones, or with what the Customize screen changed
function Read-AkariLiteQuestions([string]$Chassis) {
    $v = try { Get-AkariRegValue 'HKLM:\SYSTEM\CurrentControlSet\Control\PriorityControl' 'Win32PrioritySeparation' } catch { $null }
    Get-AkariLiteQuestions $(if ($null -ne $v) { '0x{0:X2}' -f [int]$v } else { '' }) $Chassis
}
function Get-AkariLiteChosenPicks([string]$Chassis) {
    ConvertTo-AkariLitePicks @(Read-AkariLiteQuestions $Chassis) $script:OneClickLitePicked $script:OneClickBrowser $Chassis
}

# the five phases of One-click, as the chooser explains them
$AkariOneClickPhases = @(
    @('Prepare', 'Allows scripts, makes a restore point, gets the graphics driver cleanup ready'),
    @('Drivers', 'Restarts into Safe Mode and removes graphics drivers with Display Driver Uninstaller'),
    @('Safe Mode', 'Applies the security changes that only work in Safe Mode, then restarts back'),
    @('Debloat and tweaks', 'Removes Store apps and features, applies every AkariOS Tweak, installs your apps'),
    @('Finish', 'Rebuilds performance counters, applies the final registry set, restarts one last time'))

# the Customize screen's question groups (the native app's Standard groups)
$AkariOneClickGroups = @(
    @{ Title = 'Apps'; Keys = @('KeepEdge', 'KeepOneDrive', 'StoreApps', 'KeepXbox') }
    @{ Title = 'Security and drivers'; Keys = @('Security', 'Drivers') }
    @{ Title = 'Windows'; Keys = @('Update', 'Notifications', 'Ipv4Only') }
    @{ Title = 'Look and feel'; Keys = @('Theme', 'Wallpaper', 'Taskbar', 'Animations') }
    @{ Title = 'Extras'; Keys = @('TimerResolution') }
)
if ($null -eq $script:OneClickCustom) { $script:OneClickCustom = $false }
# the setup the Customize screen is for, and what was changed there for each (question Key -> option index)
if (-not $script:OneClickTier) { $script:OneClickTier = 'Standard' }
if ($null -eq $script:OneClickPicked) { $script:OneClickPicked = @{} }
if ($null -eq $script:OneClickLitePicked) { $script:OneClickLitePicked = @{} }
if (-not $script:OneClickBrowser) { $script:OneClickBrowser = $AkariOneClickBrowser }

# a setup's card: its icon tile ($Rec = Acc and an Acc edge), the title and a badge, a line, the facts ticked, its buttons
function New-AkariOneClickCard([string]$Icon, [string]$Title, [string]$Caption, [string]$Text, $Facts, $Actions, [switch]$Rec) {
    $b = [Windows.Controls.Border]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'RowCard')
    $b.Padding = [Windows.Thickness]::new(20)
    $b.Margin = [Windows.Thickness]::new(7)
    if ($Rec) { $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Acc') }
    $sp = [Windows.Controls.StackPanel]::new()
    $hd = [Windows.Controls.WrapPanel]::new()
    $tile = New-AkariBlob $Icon 42 $(if ($Rec) { 'AccT' } else { 'AccText' }) $(if ($Rec) { 'Acc' } else { 'S1' })
    if (-not $Rec) { $tile.BorderThickness = [Windows.Thickness]::new(1); $tile.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line') }
    $tile.Margin = [Windows.Thickness]::new(0, 0, 12, 0)
    [void]$hd.Children.Add($tile)
    $t = New-AkariText $Title 20 'Tx' 'SemiBold'; Set-AkariFont $t 'Display'; $t.VerticalAlignment = 'Center'; [void]$hd.Children.Add($t)
    if ($Caption) {
        $c = New-AkariText $Caption 12 $(if ($Rec) { 'AccText' } else { 'Mu' }) 'SemiBold'; $c.TextWrapping = 'NoWrap'
        $bd = New-AkariCountBadge $c; $bd.Padding = [Windows.Thickness]::new(8, 2, 8, 2); $bd.Margin = [Windows.Thickness]::new(10, 0, 0, 0)
        if (-not $Rec) { $bd.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'S1') }
        [void]$hd.Children.Add($bd)
    }
    [void]$sp.Children.Add($hd)
    $d = New-AkariText $Text 13 'Mu'; $d.Margin = [Windows.Thickness]::new(0, 10, 0, 12); [void]$sp.Children.Add($d)
    foreach ($f in @($Facts)) {
        $row = [Windows.Controls.DockPanel]::new(); $row.Margin = [Windows.Thickness]::new(0, 0, 0, 9)
        $ic = New-AkariIcon 'check' 16 'AccText'; $ic.Margin = [Windows.Thickness]::new(0, 0, 6, 0); $ic.VerticalAlignment = 'Center'
        [void]$row.Children.Add($ic)
        [void]$row.Children.Add((New-AkariText $f 13 'Tx'))
        [void]$sp.Children.Add($row)
    }
    $bar = [Windows.Controls.WrapPanel]::new(); $bar.Margin = [Windows.Thickness]::new(0, 12, 0, 0)
    foreach ($a in @($Actions)) { if ($a) { $a.Margin = [Windows.Thickness]::new(0, 0, 8, 0); [void]$bar.Children.Add($a) } }
    [void]$sp.Children.Add($bar)
    $b.Child = $sp
    $b
}

# one option chip (the Selector's look); Tag = @{ Key; Index; Picked }, Picked = the setup's table it writes into
function New-AkariOneClickChip([string]$Key, [int]$Index, [string]$Text, [bool]$On, $Picked = $script:OneClickPicked) {
    $r = [Windows.Controls.RadioButton]::new()
    $r.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Selector')
    $r.GroupName = "oc-$Key"; $r.Content = $Text; $r.Margin = [Windows.Thickness]::new(0, 0, 8, 8)
    $r.Tag = @{ Key = $Key; Index = $Index; Picked = $Picked }
    $r.IsChecked = $On
    $r.Add_Checked({ param($s, $e) if ($s.IsChecked) { $s.Tag.Picked[[string]$s.Tag.Key] = [int]$s.Tag.Index } })
    $r
}

# the browser row: browser chips (Helium first) and nothing else; the chosen browser is kept for the session
function New-AkariOneClickBrowserRow {
    $browsers = @(Get-AkariOneClickBrowserChips $script:Tweaks $script:OneClickBrowser)
    if (-not $browsers.Count) { return $null }
    $ids = @($browsers | ForEach-Object { [string]$_.Id })
    if ($script:OneClickBrowser -notin $ids) { $script:OneClickBrowser = $ids[0] }
    $b = [Windows.Controls.Border]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'RowCard')
    $b.Margin = [Windows.Thickness]::new(0, 0, 0, 14)
    $sp = [Windows.Controls.StackPanel]::new()
    $t = New-AkariText 'Browser' 15 'Tx' 'SemiBold'; Set-AkariFont $t 'Display'; [void]$sp.Children.Add($t)
    $cap = New-AkariText 'Installed by both setups. Helium is recommended.' 12 'Mu'; $cap.Margin = [Windows.Thickness]::new(0, 2, 0, 8)
    [void]$sp.Children.Add($cap)
    $wp = [Windows.Controls.WrapPanel]::new()
    foreach ($br in $browsers) {
        $r = [Windows.Controls.RadioButton]::new()
        $r.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'BrowserChip')
        $r.GroupName = 'oc-browser'; $r.Content = New-AkariAppIcon $br 24; $r.ToolTip = [string]$br.Name
        [Windows.Automation.AutomationProperties]::SetName($r, [string]$br.Name)
        $r.Tag = [string]$br.Id
        $r.IsChecked = ([string]$br.Id -eq $script:OneClickBrowser)
        $r.Add_Checked({ param($s, $e) if ($s.IsChecked) { $script:OneClickBrowser = [string]$s.Tag } })
        [void]$wp.Children.Add($r)
    }
    [void]$sp.Children.Add($wp)
    $b.Child = $sp
    $b
}

# the browsers the page offers: the native app's four, and the one picked; every browser when the catalogue has none of
# them. Pure
$AkariOneClickBrowserIds = 'install-helium', 'install-google-chrome', 'install-brave', 'install-firefox'
function Get-AkariOneClickBrowserChips($Tweaks, [string]$Current) {
    $all = @(Get-AkariOneClickBrowsers $Tweaks)
    $some = @($all | Where-Object { $_.Id -in $AkariOneClickBrowserIds -or $_.Id -eq $Current } | Sort-Object { $i = [array]::IndexOf($AkariOneClickBrowserIds, [string]$_.Id); if ($i -lt 0) { 99 } else { $i } })
    if ($some.Count) { $some } else { $all }
}

# the Customize screen of $script:OneClickTier: grouped rows of chips, Start / Reset to recommended / Back
function Show-AkariOneClickCustomize {
    $lite = ($script:OneClickTier -eq 'Lite')
    $picked = if ($lite) { $script:OneClickLitePicked } else { $script:OneClickPicked }
    Set-AkariHeader @('Install AkariOS') "Pick what One-click $script:OneClickTier does. Recommended options are already selected."
    $chassis = try { Get-AkariChassis } catch { 'Desktop' }
    $isHome = try { (Get-AkariEdition) -like 'Core*' } catch { $false }
    $browsers = @(Get-AkariOneClickBrowsers $script:Tweaks)
    $browserRow = New-AkariOneClickBrowserRow
    if ($browserRow) { [void]$StepBody.Children.Add($browserRow) }
    [void]$StepBody.Children.Add((New-AkariSection "Customize One-click $script:OneClickTier" -First))
    $questions = @(if ($lite) { Read-AkariLiteQuestions $chassis } else { Get-AkariOneClickQuestions $browsers $chassis $isHome })
    $byKey = @{}; foreach ($q in $questions) { $byKey[$q.Key] = $q }
    $first = $true
    foreach ($grp in $(if ($lite) { $AkariLiteGroups } else { $AkariOneClickGroups })) {
        $rows = @($grp.Keys | Where-Object { $byKey.ContainsKey($_) } | ForEach-Object { $byKey[$_] })
        if (-not $rows.Count) { continue }
        [void]$StepBody.Children.Add((New-AkariSection $grp.Title -First:$first)); $first = $false
        foreach ($q in $rows) {
            $card = [Windows.Controls.Border]::new()
            $card.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'RowCard')
            $row = [Windows.Controls.StackPanel]::new()
            $t = New-AkariText ([string]$q.Title) 15 'Tx' 'SemiBold'; Set-AkariFont $t 'Display'; [void]$row.Children.Add($t)
            if ($q.Text) { $tx = New-AkariText ([string]$q.Text) 12 'Mu'; $tx.Margin = [Windows.Thickness]::new(0, 2, 0, 0); [void]$row.Children.Add($tx) }
            $wp = [Windows.Controls.WrapPanel]::new(); $wp.Margin = [Windows.Thickness]::new(0, 10, 0, 0)
            $sel = if ($picked.ContainsKey($q.Key)) { [int]$picked[$q.Key] } else { [int]$q.Selected }
            for ($i = 0; $i -lt $q.Options.Count; $i++) {
                [void]$wp.Children.Add((New-AkariOneClickChip ([string]$q.Key) $i (Get-AkariOneClickOptionText $q.Options[$i]) ($i -eq $sel) $picked))
            }
            [void]$row.Children.Add($wp)
            $card.Child = $row
            [void]$StepBody.Children.Add($card)
        }
    }
    $bar = [Windows.Controls.StackPanel]::new(); $bar.Orientation = 'Horizontal'; $bar.Margin = [Windows.Thickness]::new(0, 12, 0, 0)
    $start = if ($lite) { New-AkariBarButton 'Start Lite' { Start-AkariOneClick (Get-AkariLiteChosenPicks (Get-AkariChassis)) } 'Accent' }
             else { New-AkariBarButton 'Start One-click' { Start-AkariOneClick (Get-AkariOneClickCustomPicks (Get-AkariChassis) ((Get-AkariEdition) -like 'Core*')) } 'Accent' }
    $reset = New-AkariBarButton 'Reset to recommended' { if ($script:OneClickTier -eq 'Lite') { $script:OneClickLitePicked = @{} } else { $script:OneClickPicked = @{} }; $script:OneClickBrowser = $AkariOneClickBrowser; Show-Page } 'Btn'
    $back = New-AkariBarButton 'Back' { $script:OneClickCustom = $false; Show-Page } 'Ghost'
    foreach ($x in $start, $reset, $back) { $x.Margin = [Windows.Thickness]::new(0, 0, 8, 0); [void]$bar.Children.Add($x) }
    [void]$StepBody.Children.Add($bar)
}

# Install AkariOS: the browser row, One-click Standard and Lite (the native app's page), Guided under them (this app only),
# what each setup does in a fold, and the note
function Show-AkariChooser {
    if ($script:OneClickCustom) { Show-AkariOneClickCustomize; return }
    Set-AkariHeader @('Install AkariOS') 'Choose how much AkariOS does, and which browser it installs. A restore point is made first.'
    $browserRow = New-AkariOneClickBrowserRow
    if ($browserRow) { [void]$StepBody.Children.Add($browserRow) }
    $g = [Windows.Controls.Primitives.UniformGrid]::new()
    $g.Columns = 2
    $g.Margin = [Windows.Thickness]::new(-7, -7, -7, 9)
    $oc = New-AkariOneClickCard 'zap' 'One-click Standard' 'Recommended' 'The full AkariOS setup.' @('Driver clean in Safe Mode', 'Debloat, AkariOS tweaks and apps', 'Every restart handled') @(
        (New-AkariBarButton 'Start One-click' { $script:OneClickCustom = $false; Start-AkariOneClick } 'Accent'),
        (New-AkariBarButton 'Customize...' { $script:OneClickTier = 'Standard'; $script:OneClickCustom = $true; Show-Page } 'Ghost')) -Rec
    $lt = New-AkariOneClickCard 'sliders-horizontal' 'One-click Lite' 'Lighter' 'A lighter set of tweaks.' @('Browser, 7-Zip and the C++ runtimes', 'Lite debloat and tweaks', 'No Safe Mode') @(
        (New-AkariBarButton 'Start Lite' { $script:OneClickCustom = $false; Start-AkariOneClick (Get-AkariLiteChosenPicks (Get-AkariChassis)) } 'Btn'),
        (New-AkariBarButton 'Customize...' { $script:OneClickTier = 'Lite'; $script:OneClickCustom = $true; Show-Page } 'Ghost'))
    $gd = New-AkariOneClickCard 'list-checks' 'Guided' 'Pick it yourself' 'For a PC you already use.' @('Pick the apps and tweaks', 'Review everything first', 'Nothing changes until you press Apply') @(
        (New-AkariBarButton 'Choose changes' { Start-AkariGuided } 'Btn'))
    [void]$g.Children.Add($oc); [void]$g.Children.Add($lt)
    [void]$StepBody.Children.Add($g)
    $gd.Margin = [Windows.Thickness]::new(0, 0, 0, 14)
    [void]$StepBody.Children.Add($gd)
    $script:ChooserTiles = $g
    if (Get-Command Update-AkariHomeWidth -ErrorAction SilentlyContinue) { Update-AkariHomeWidth $Layer.ActualWidth }
    # folded until asked for
    foreach ($s in @('Standard', $AkariOneClickPhases), @('Lite', $AkariLitePhases)) {
        $fold = New-AkariFold "What One-click $($s[0]) does" $false '' 14
        $ph = [Windows.Controls.Border]::new()
        $ph.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'RowCard')
        $ph.Margin = [Windows.Thickness]::new(0, 6, 0, 8); $ph.Padding = [Windows.Thickness]::new(18, 14, 18, 8)
        $list = [Windows.Controls.StackPanel]::new()
        for ($i = 0; $i -lt $s[1].Count; $i++) { [void]$list.Children.Add((New-AkariPhaseRow ($i + 1) $s[1][$i][0] $s[1][$i][1])) }
        $ph.Child = $list
        [void]$fold.Body.Children.Add($ph)
        [void]$StepBody.Children.Add($fold.Box)
    }
    $n = [Windows.Controls.Border]::new()
    $n.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'RowCard')
    $n.MinHeight = 0; $n.Margin = [Windows.Thickness]::new(0, 10, 0, 0)
    $n.Child = New-AkariText 'AkariOS changes a lot of Windows. The next step lists what will change; a restore point is made before anything runs. Undo (Settings > Recovery) puts settings back; removed apps and drivers stay removed.' 12 'Mu'
    [void]$StepBody.Children.Add($n)
}

# a phase of One-click in its own row: the number on AccSoft, the name, what it does
function New-AkariPhaseRow([int]$Number, [string]$Name, [string]$Text) {
    $row = [Windows.Controls.Border]::new()
    $row.CornerRadius = [Windows.CornerRadius]::new(12); $row.BorderThickness = [Windows.Thickness]::new(1)
    $row.Padding = [Windows.Thickness]::new(12, 9, 12, 9); $row.Margin = [Windows.Thickness]::new(0, 0, 0, 6)
    $row.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'S1')
    $row.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
    $dp = [Windows.Controls.DockPanel]::new()
    $n = [Windows.Controls.Border]::new()
    $n.Width = 26; $n.Height = 26; $n.CornerRadius = [Windows.CornerRadius]::new(13); $n.Margin = [Windows.Thickness]::new(0, 0, 10, 0); $n.VerticalAlignment = 'Center'
    $n.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'AccSoft')
    $nt = New-AkariText "$Number" 12 'AccText' 'SemiBold'; $nt.HorizontalAlignment = 'Center'; $nt.VerticalAlignment = 'Center'
    $n.Child = $nt
    [void]$dp.Children.Add($n)
    $nm = New-AkariText $Name 14 'Tx' 'SemiBold'; $nm.VerticalAlignment = 'Center'; $nm.Margin = [Windows.Thickness]::new(0, 0, 16, 0); $nm.TextWrapping = 'NoWrap'
    [void]$dp.Children.Add($nm)
    $d = New-AkariText $Text 13 'Mu'; $d.VerticalAlignment = 'Center'
    [void]$dp.Children.Add($d)
    $row.Child = $dp
    $row
}

# a flow's step header (the native app's): a chip per step, its number in a circle and its name; the current one tinted
# with an Acc edge, the done ones edged. $Names: Guided's steps, or another flow's (the ISO Builder). Each chip's Tag =
# Current, Done or ''
function New-AkariStepsHeader([int]$Step, $Names = $AkariStepNames) {
    $wp = [Windows.Controls.WrapPanel]::new(); $wp.Margin = [Windows.Thickness]::new(0, 0, 0, 10)
    for ($i = 0; $i -lt @($Names).Count; $i++) {
        $state = if ($i -eq $Step) { 'Current' } elseif ($i -lt $Step) { 'Done' } else { '' }
        $b = [Windows.Controls.Border]::new()
        $b.CornerRadius = [Windows.CornerRadius]::new(12); $b.BorderThickness = [Windows.Thickness]::new(1)
        $b.Padding = [Windows.Thickness]::new(12, 8, 12, 8); $b.Margin = [Windows.Thickness]::new(0, 0, 8, 8)
        $b.Tag = $state
        $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, $(if ($state -eq 'Current') { 'AccSoft' } else { 'S1' }))
        $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, $(switch ($state) { 'Current' { 'Acc' } 'Done' { 'AccBd' } default { 'Line' } }))
        $sp = [Windows.Controls.StackPanel]::new(); $sp.Orientation = 'Horizontal'
        $n = [Windows.Controls.Border]::new(); $n.Width = 22; $n.Height = 22; $n.CornerRadius = [Windows.CornerRadius]::new(11); $n.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
        $n.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'S2')
        $nt = New-AkariText "$($i + 1)" 11 $(if ($state) { 'AccText' } else { 'Mu' }) 'SemiBold'
        $nt.HorizontalAlignment = 'Center'; $nt.VerticalAlignment = 'Center'; $nt.LineHeight = [double]::NaN
        $n.Child = $nt
        $t = New-AkariText @($Names)[$i] 13 $(if ($state) { 'Tx' } else { 'Mu' }) $(if ($state -eq 'Current') { 'SemiBold' } else { '' })
        $t.VerticalAlignment = 'Center'; $t.TextWrapping = 'NoWrap'
        [void]$sp.Children.Add($n); [void]$sp.Children.Add($t)
        $b.Child = $sp
        [void]$wp.Children.Add($b)
    }
    $wp
}

# a summary card (.sum .c): the number in Title type, its label in Caption
function New-AkariSumCard([int]$Count, [string]$Label, [string]$Brush = 'Tx') {
    $b = [Windows.Controls.Border]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Panel')
    $b.Margin = [Windows.Thickness]::new(4)
    $sp = [Windows.Controls.StackPanel]::new()
    [void]$sp.Children.Add((New-AkariText "$Count" 28 $Brush))
    [void]$sp.Children.Add((New-AkariText $Label 12 'Mu'))
    $b.Child = $sp
    $b
}
function New-AkariSumRow($Cards) {
    $g = [Windows.Controls.Primitives.UniformGrid]::new()
    $g.Rows = 1
    $g.Margin = [Windows.Thickness]::new(-4, -4, -4, 4)
    foreach ($c in $Cards) { [void]$g.Children.Add($c) }
    # the count cards one under the other under 600 px (the row is the page less its sides)
    $g.Add_SizeChanged({ param($s, $e) if ($e.WidthChanged) { $n = $e.NewSize.Width -lt 528; $s.Rows = if ($n) { 0 } else { 1 }; $s.Columns = if ($n) { 1 } else { 0 } } })
    $g
}

function Show-AkariSteps {
    # the cached views: detached before the body is cleared, so they can be added again
    if ($script:TweaksView -and $script:TweaksView.Parent) { $script:TweaksView.Parent.Children.Remove($script:TweaksView) }
    if ($script:AppsView -and $script:AppsView.Parent) { $script:AppsView.Parent.Children.Remove($script:AppsView) }
    if ($script:Mode -ne 'Guided') { Show-AkariChooser; return }
    if ($script:Step -eq 3) { if ($script:Running) { Show-AkariRun } else { Show-AkariResult }; return }
    Set-AkariHeader @(@('Install AkariOS', 'Install AkariOS'), $AkariStepNames[$script:Step]) $AkariStepLeads[$script:Step]
    [void]$StepBody.Children.Add((New-AkariStepsHeader $script:Step))
    Set-AkariFooter $true
    switch ($script:Step) {
        0 {
            [void]$StepBody.Children.Add((Get-AkariAppsView))
            if ($script:AppsView) { Set-AkariAppsOnly ''; Set-AkariAppsFilter }
            # the Tweaks step's States are read meanwhile, so Next finds them in
            if (-not $AkariReadInline) { Start-AkariTweakStates }
        }
        1 { [void]$StepBody.Children.Add((Get-AkariTweaksView)); Set-AkariTweaksFilter }
        2 { Show-AkariReview }
    }
    Update-AkariStepFooter
}

# Review & Apply: three summary cards, a restart InfoBar when needed, and an expander per kind listing every change
# ("Off -> On", "No change -> Cloudflare"); the changes to Tweaks only Optimize shows (a preset's, an import's) last
function Show-AkariReview {
    $review = @(Get-AkariReviewItems $script:Sel)
    $apps = @($review | Where-Object { $t = Find-AkariTweak $_.Id; (-not $t -and $script:AppRows.Contains($_.Id)) -or ($t -and $t.Section -eq 'Apps') -or $script:AppRows.Contains($_.Id) })
    $rm = @($apps | Where-Object { $e = $script:AppRows[$_.Id]; $e -and (Test-AkariRemoveRow $e) })
    $in = @($apps | Where-Object { $rm -notcontains $_ })
    $tw = @($review | Where-Object { $apps -notcontains $_ })
    [void]$StepBody.Children.Add((New-AkariSumRow @((New-AkariSumCard $rm.Count 'Apps to remove'), (New-AkariSumCard $in.Count 'Apps to install'), (New-AkariSumCard $tw.Count 'Tweaks to apply'))))
    # changes that restart the PC run last (Core\Runner.ps1): say so before Apply
    $note = Get-AkariRestartNote $script:Sel $script:Tweaks
    if ($note) { $ib = New-AkariInfoBar 'Warn' 'Restart needed' $note; $ib.Bar.Margin = [Windows.Thickness]::new(0, 4, 0, 12); [void]$StepBody.Children.Add($ib.Bar) }
    foreach ($k in @(@('trash-2', 'Remove', "$($rm.Count) app$(if ($rm.Count -ne 1) { 's' })", $rm, $false),
                     @('download', 'Install', "$($in.Count) app$(if ($in.Count -ne 1) { 's' }), from winget where possible", $in, $false),
                     @('sliders-horizontal', 'Tweaks', "$($tw.Count) change$(if ($tw.Count -ne 1) { 's' })", $tw, $true))) {
        $ex = New-AkariExpander $k[0] $k[1] $k[2] $k[4]
        if (-not @($k[3]).Count) { [void]$ex.Body.Children.Add((New-AkariExpanderRow (New-AkariText 'Nothing' 14 'Mu') $null 52)) }
        $shownHidden = $false
        foreach ($r in @(@($k[3]) | Where-Object { -not $_.Hidden }) + @(@($k[3]) | Where-Object { $_.Hidden })) {
            if ($r.Hidden -and -not $shownHidden) {
                $shownHidden = $true
                [void]$ex.Body.Children.Add((New-AkariExpanderRow (New-AkariText "Advanced settings (Optimize $([char]0x203A) Advanced)" 14 'Tx' 'SemiBold') $null 52))
            }
            [void]$ex.Body.Children.Add((New-AkariReviewRow $r.Id $r.Name $(if ($k[1] -eq 'Tweaks') { if ($r.From) { "$($r.From) $([char]0x2192) $($r.To)" } else { $r.To } } else { $k[1] }) '' ''))
        }
        [void]$StepBody.Children.Add($ex.Card)
    }
}

# a Review / run / result row inside an expander: the app's icon or the Tweak's Category icon, its name and the change
# (or Outcome) under it, the badges and marks
function New-AkariReviewRow([string]$Id, [string]$Name, [string]$Line, [string]$Icon, [string]$Brush) {
    $t = Find-AkariTweak $Id
    if (-not $t -and $script:AppRows.Contains($Id)) { $t = $script:AppRows[$Id].Tweak }
    $ic = if ($t -and $t.Section -eq 'Apps') { New-AkariAppIcon $t 28 } else { New-AkariIcon $(if ($t) { Get-AkariCategoryIcon $t.Category } else { 'settings' }) 20 'Tx' }
    $ic.Margin = [Windows.Thickness]::new(0, 0, 16, 0)
    [Windows.Controls.DockPanel]::SetDock($ic, 'Left')
    $tx = [Windows.Controls.StackPanel]::new(); $tx.VerticalAlignment = 'Center'
    [void]$tx.Children.Add((New-AkariText $Name 14))
    [void]$tx.Children.Add((New-AkariText $Line 12 $(if ($Brush -eq 'Bad') { 'Bad' } else { 'Mu' })))
    $end = if ($t -and $t.Section -ne 'Apps') { @((New-AkariBadges $t), (New-AkariMarks $t)) } else { $null }
    $row = New-AkariExpanderRow @($ic, $tx) $end 16
    $row.Tag = $Id
    $row
}

# ---- Apply: one Run in the background job, restore point first

# counts per Outcome, in Glossary order, and whether a restart is needed. Pure, no WPF.
# -Uninstall: the Outcomes of an uninstall, whose Reverted reads "uninstalled".
function Get-AkariRunSummary($Outcomes, [switch]$Uninstall) {
    $counts = [ordered]@{}
    foreach ($k in 'Applied', 'Reverted', 'Already', 'Skipped', 'Failed') {
        $n = @($Outcomes | Where-Object { $_.Outcome -eq $k }).Count
        if ($n) { $counts[$k] = $n }
    }
    $text = ($counts.Keys | ForEach-Object { "$($counts[$_]) $(if ($Uninstall -and $_ -eq 'Reverted') { 'uninstalled' } else { $_.ToLower() })" }) -join ', '
    [pscustomobject]@{ Counts = $counts; Text = $text; Reboot = [bool]($Outcomes | Where-Object { $_.Reboot }) }
}

function Confirm-AkariNoRestore([string]$Message) {
    $q = "Akari could not create a restore point:`n$Message"
    Confirm-AkariDialog $q 'Apply anyway' 'Cancel' 'Warning' 'Apply without a restore point?'
}

$AkariFirstRunRestoreMessage = "Welcome to AkariOS! Before making any changes, we recommend protecting your PC.`n`nIt is strongly recommended to create a System Restore point now. It lets you roll back system-level changes AkariOS or Windows make.`n`nIf you skip this, you can still create a restore point later from Optimize > Tools > Create restore point. Creating one now captures the state of your PC before AkariOS is first used."
$AkariFirstRunRestoreDone = "A System Restore point has been created. You can go back to it at any time from Windows' System Restore."

# the first opening of the app: ask once to create a restore point, unless an AkariOS restore point already exists
function Start-AkariFirstRunRestore {
    if ([string](Read-AkariSettings).FirstRunRestore -eq 'Done') { return }
    Save-AkariSetting 'FirstRunRestore' 'Done'
    $point = try { Get-AkariRestorePoint } catch { $null }
    if ($point) {
        Write-Log 'An AkariOS restore point is already on this PC; not asking again'
        return
    }
    if (-not (Confirm-AkariDialog $AkariFirstRunRestoreMessage 'Create Restore Point' 'Skip' 'Question' 'System Protection')) {
        Write-Log 'First run: restore point skipped'
        return
    }
    Write-Log 'First run: creating a restore point'
    $rp = New-AkariRestorePoint 'AkariOS'
    if ($rp.Ok) {
        $script:RestoreDone = $true
        Show-AkariMessage $AkariFirstRunRestoreDone 'Info' 'Restore Point Created'
        return
    }
    Write-Log "First run: restore point failed: $($rp.Message)"
    $msg = "Failed to create a System Restore point. You can try again later from Optimize > Tools > Create restore point."
    if ($rp.Message) { $msg += "`n`n$($rp.Message)" }
    Show-AkariMessage $msg 'Error' 'Restore Point Failed'
}

# whether the changes about to run get a restore point first. Downloads (app installs only) never; an existing
# AkariOS restore point is reused without asking; otherwise Install AkariOS, Remove apps and Optimize make one once
# per session ($script:RestoreDone).
function Get-AkariRestoreChoice([string]$Flow) {
    if ($Flow -eq 'Downloads' -or $script:RestoreDone) { return $false }
    $point = try { Get-AkariRestorePoint } catch { $null }
    if ($point) { $script:RestoreDone = $true; return $false }
    $true
}

# runs a plan in the job: the Selection (Guided: the run page, then the result), or $Plan under $Label (an install, Update
# all apps, Remove apps). -Restore: the flow whose restore point rule applies (none given with a $Plan = no restore point).
# -Kind: Apply (Guided's run page), Install (a Downloads card), Remove (Downloads' Windows apps cards).
function Start-AkariApply($Plan = $null, [string]$Label = '', [string]$Restore = '', [string]$Kind = 'Apply') {
    if ($script:Busy -or -not ($Plan -or $script:Sel.Count)) { return }
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $items = @(if ($Plan) { $Plan } else { Get-AkariPlanItems $script:Sel })
    $skip = if ($Restore) { -not (Get-AkariRestoreChoice $Restore) } elseif ($Plan) { $true } else { -not (Get-AkariRestoreChoice $script:Mode) }
    # X4: a Guided Run keeps a history record, for Settings > Recovery > Undo the last run (Core\History.ps1)
    $history = if ($Kind -eq 'Apply' -and -not $Plan) { 'Guided run' } else { '' }
    $shared = [hashtable]::Synchronized(@{ Plan = $items; SkipRestore = $skip; History = $history })
    # the job loads the tweaks itself: a script block must not cross runspaces
    $code = @"
`$root = $(& $q "$Root\Tweaks")
`$loaded = Get-AkariTweaks `$root
`$all = @(`$loaded.Tweaks) + @(Import-AkariLegacyTweaks `$root)
# apps installed on this PC but missing from the data file: build their Entries again here
`$all += @(`$AkariShared.Plan | ForEach-Object { `$i = `$_.Id; if (-not (`$all | Where-Object { `$_.Id -eq `$i })) { Resolve-AkariEntry `$loaded.Groups `$i } } | Where-Object { `$_ })
if (-not `$AkariShared.SkipRestore) {
    `$AkariShared.Restore = New-AkariRestorePoint 'AkariOS'
    if (-not `$AkariShared.Restore.Ok) { return }
}
`$AkariHistoryFile = if (`$AkariShared.History) { New-AkariHistory `$AkariShared.History } else { '' }
# X6: the numbers before the Run (Core\Metrics.ps1), the first launch after its restart reads them again
if (`$AkariHistoryFile) { Set-AkariHistoryMetrics `$AkariHistoryFile 'Before' (Get-AkariMetrics) }
`$AkariShared.Outcomes = @(Invoke-AkariPlan `$AkariShared.Plan `$all)
if (`$AkariHistoryFile) { Add-AkariHistoryOutcomes `$AkariHistoryFile `$AkariShared.Outcomes }
"@
    $n = $items.Count
    $label = if ($Label) { $Label } else { 'Applying changes' }
    # the page stays usable (the native app's rule): Optimize's changes and Downloads' installs made meanwhile wait for
    # this job (Start-AkariCatalogueNext, Start-AkariInstallNext); Guided's run page has nothing to click
    Set-Busy $true $label $false
    Add-Log "$label ($n)"
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core" $shared
    $script:Job.Label = $label
    $script:Job.Kind = $Kind
    if ($Kind -eq 'Apply') {
        # the run page: a row per change, the restore point first
        $script:RunItems = @(New-AkariRunItems $items (-not $skip))
        $script:Running = $true
        $script:Step = 3
        Show-Page
    }
}

# the run page's rows: @{ Id; Name; Kind; State (wait / run / ok / bad / skip / already); Why; Row; Status }
function New-AkariRunItems($Plan, [bool]$Restore) {
    if ($Restore) { @{ Id = ''; Name = 'Create a restore point'; Kind = 'Preparation'; Icon = 'arrow-reset'; State = 'wait' } }
    foreach ($i in $Plan) {
        $t = Find-AkariTweak $i.Id
        if (-not $t -and $script:AppRows.Contains($i.Id)) { $t = $script:AppRows[$i.Id].Tweak }
        $name = if ($t) { $t.Name } else { $i.Id }
        $kind = if (-not $t) { 'Change' }
                elseif ($t.Section -eq 'Apps' -and $t.Category -eq 'Remove') { $name = "Remove $name"; $(if ($t.Group -eq 'appx') { 'Store app' } elseif ($t.Group) { 'Windows feature' } else { 'App' }) }
                elseif ($t.Section -eq 'Apps') { $name = "Install $name"; $(if ($t.Winget) { 'winget' } else { 'AkariOS download' }) }
                else { "Tweak $([char]0x00B7) $($t.Category)" }
        @{ Id = $i.Id; Name = $name; Plain = $(if ($t) { $t.Name } else { $i.Id }); Kind = $kind; Tweak = $t; State = 'wait' }
    }
}

# a run row's status (.runrow .st): Waiting, the ring and Working, Applied (Ok), Failed (Bad), Skipped, Already
function Set-AkariRunState($It, [string]$State) {
    $It.State = $State
    if (-not $It.Status) { return }
    $s = $It.Status
    $s.Children.Clear()
    $lab, $brush, $icon = switch ($State) {
        'run' { 'Working', 'Mu', '' }
        'ok' { 'Applied', 'Ok', 'circle-check' }
        'bad' { 'Failed', 'Bad', 'error-circle' }
        'skip' { 'Skipped', 'Ter', '' }
        'already' { 'Already', 'Ter', '' }
        default { 'Waiting', 'Ter', '' }
    }
    if ($State -eq 'run') { $r = New-AkariRing 16; $r.Margin = [Windows.Thickness]::new(0, 0, 6, 0); [void]$s.Children.Add($r) }
    if ($icon) { $i = New-AkariIcon $icon 14 $brush; $i.Margin = [Windows.Thickness]::new(0, 0, 6, 0); [void]$s.Children.Add($i) }
    $t = New-AkariText $lab 12 $brush; $t.TextWrapping = 'NoWrap'; $t.VerticalAlignment = 'Center'
    [void]$s.Children.Add($t)
}

# the run page: the overall bar (the current item and the percent), then a row per change that goes Waiting -> Working ->
# Applied / Failed / Skipped, the page scrolling to the current row
function Show-AkariRun {
    Set-AkariHeader @(@('Install AkariOS', 'Install AkariOS'), 'Applying') 'Keep Akari open. Changes apply one after another; Explorer restarts once at the end.'
    $bb = [Windows.Controls.StackPanel]::new(); $bb.Margin = [Windows.Thickness]::new(0, 4, 0, 20)
    $lbl = [Windows.Controls.DockPanel]::new(); $lbl.Margin = [Windows.Thickness]::new(0, 0, 0, 8)
    $script:RunPct = New-AkariText '0%' 12 'Mu'; [Windows.Controls.DockPanel]::SetDock($script:RunPct, 'Right'); [void]$lbl.Children.Add($script:RunPct)
    $script:RunLabel = New-AkariText ('Starting' + [char]0x2026) 12 'Mu'; [void]$lbl.Children.Add($script:RunLabel)
    [void]$bb.Children.Add($lbl)
    $bar = [Windows.Controls.Grid]::new(); $bar.Height = 3
    $tr = [Windows.Controls.Border]::new(); $tr.Height = 1; $tr.VerticalAlignment = 'Center'; $tr.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Track')
    $script:RunFill = [Windows.Shapes.Rectangle]::new(); $script:RunFill.RadiusX = 1.5; $script:RunFill.RadiusY = 1.5
    $script:RunFill.SetResourceReference([Windows.Shapes.Shape]::FillProperty, 'Acc')
    $script:RunFill.RenderTransformOrigin = [Windows.Point]::new(0, 0.5)
    $script:RunFill.RenderTransform = [Windows.Media.ScaleTransform]::new(0, 1)
    [void]$bar.Children.Add($tr); [void]$bar.Children.Add($script:RunFill)
    [void]$bb.Children.Add($bar)
    [void]$StepBody.Children.Add($bb)
    $box = [Windows.Controls.Border]::new()
    $box.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'CategoryCard')
    $sp = [Windows.Controls.StackPanel]::new()
    $first = $true
    foreach ($it in $script:RunItems) {
        $r = [Windows.Controls.Border]::new()
        $r.MinHeight = 44; $r.Padding = [Windows.Thickness]::new(16, 8, 16, 8)
        if (-not $first) { $r.BorderThickness = [Windows.Thickness]::new(0, 1, 0, 0); $r.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Div') }
        $first = $false
        $dp = [Windows.Controls.DockPanel]::new()
        $ic = if ($it.Tweak -and $it.Tweak.Section -eq 'Apps') { New-AkariAppIcon $it.Tweak 28 } elseif ($it.Icon) { New-AkariIcon $it.Icon 16 'Tx' } else { New-AkariIcon $(if ($it.Tweak) { Get-AkariCategoryIcon $it.Tweak.Category } else { 'settings' }) 16 'Tx' }
        $ic.Margin = [Windows.Thickness]::new(0, 0, 12, 0); $ic.VerticalAlignment = 'Center'
        [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$dp.Children.Add($ic)
        $st = [Windows.Controls.StackPanel]::new(); $st.Orientation = 'Horizontal'; $st.Width = 92; $st.HorizontalAlignment = 'Right'; $st.FlowDirection = 'LeftToRight'
        $wrap = [Windows.Controls.Grid]::new(); $wrap.Width = 92; [void]$wrap.Children.Add($st); $st.HorizontalAlignment = 'Right'; $st.VerticalAlignment = 'Center'
        [Windows.Controls.DockPanel]::SetDock($wrap, 'Right'); [void]$dp.Children.Add($wrap)
        $tx = [Windows.Controls.StackPanel]::new(); $tx.VerticalAlignment = 'Center'
        [void]$tx.Children.Add((New-AkariText $it.Name 14))
        [void]$tx.Children.Add((New-AkariText $it.Kind 12 'Ter'))
        [void]$dp.Children.Add($tx)
        $r.Child = $dp
        $it.Row = $r; $it.Status = $st
        Set-AkariRunState $it $it.State
        [void]$sp.Children.Add($r)
    }
    $box.Child = $sp
    [void]$StepBody.Children.Add($box)
}

# the job's progress (the Shell timer): the restore point, then each change as Set-AkariProgress names it
function Update-AkariRunPage($Shared) {
    if (-not $script:Running -or -not $script:RunItems) { return }
    $items = @($script:RunItems)
    $rp = @($items | Where-Object { $_.Kind -eq 'Preparation' })[0]
    if ($rp) {
        if ($null -eq $Shared.Restore -and $rp.State -eq 'wait') { Set-AkariRunState $rp 'run' }
        elseif ($Shared.Restore -and $rp.State -eq 'run') { Set-AkariRunState $rp $(if ($Shared.Restore.Ok) { 'ok' } else { 'bad' }) }
    }
    if (-not $Shared.Total) { return }
    $cur = [string]$Shared.Step
    foreach ($it in $items) {
        if ($it.Kind -eq 'Preparation') { continue }
        if ($cur -and $it.Plain -eq $cur -and $it.State -eq 'wait') {
            foreach ($o in $items) { if ($o -ne $it -and $o.State -eq 'run' -and $o.Kind -ne 'Preparation') { Set-AkariRunState $o 'ok' } }
            Set-AkariRunState $it 'run'
            if ($it.Row -and $it.Row.IsVisible) { $it.Row.BringIntoView() }
            $script:RunLabel.Text = "$($it.Name)$([char]0x2026)"
        }
    }
    $pct = [Math]::Min(1, [double]$Shared.Done / [double]$Shared.Total)
    $script:RunPct.Text = "$([int][Math]::Round($pct * 100))%"
    Start-AkariMotion $script:RunFill Fill $null $pct -Speed Slow
}

# called by the Shell timer when an Apply or Remove job has ended
function Complete-AkariApply($Shared, [string]$Kind = 'Apply') {
    if ($Shared.Restore -and $Shared.Restore.Ok) { $script:RestoreDone = $true }
    if ($null -eq $Shared.Outcomes) {
        # stopped before any change: the restore point failed (or the job itself failed)
        $script:Running = $false
        if ($Kind -eq 'Apply') { $script:Step = 2 }
        if ($Shared.Restore -and -not $Shared.Restore.Ok -and (Confirm-AkariNoRestore $Shared.Restore.Message)) {
            $script:RestoreDone = $true
            if ($Kind -eq 'Remove') { Start-AkariApply @($Shared.Plan) $script:BusyLabel -Kind 'Remove' } else { Start-AkariApply }
        }
        return
    }
    $out = @($Shared.Outcomes)
    $ok = @($out | Where-Object { $_.Outcome -in 'Applied', 'Reverted' }).Count
    $sum = Get-AkariRunSummary $out
    # the apps on this PC changed: read and built again next time
    Clear-AkariAppsView
    if ($Kind -eq 'Remove') {
        $script:RemovingRows = $null
        $script:WinSel = New-AkariSelection
        Add-AkariActivity "Removed $ok app$(if ($ok -ne 1) { 's' })" 'Remove apps' $ok 'trash-2'
        $bad = @($out | Where-Object { $_.Outcome -eq 'Failed' }).Count
        Show-AkariToast 'Removed' $("$ok app$(if ($ok -ne 1) { 's are' } else { ' is' }) gone." + $(if ($bad) { " $bad failed: see the log." } else { '' }))
        return
    }
    $script:Outcomes = $out
    $script:Running = $false
    $script:ResultUninstall = $false
    foreach ($it in @($script:RunItems)) { $o = @($out | Where-Object { $_.Id -eq $it.Id })[0]; if ($o) { $it.Why = $o.Message } }
    # Last used (Quick select): what a Guided Run was asked to do
    try { Save-AkariLastUsed @($Shared.Plan) } catch { Add-Log "Warning: Last used not saved ($($_.Exception.Message))" }
    Add-AkariActivity 'Guided run' 'Install AkariOS' $ok 'wand'
    Show-AkariToast 'All done' "$ok change$(if ($ok -ne 1) { 's' }) applied.$(if ($sum.Reboot) { ' Restart to finish.' })"
    $script:Step = 3
}

# ---- Downloads' own actions (after Chris Titus Tech's winutil, MIT: Invoke-WPFUnInstall, Invoke-WPFInstallUpgrade,
# Invoke-WPFGetInstalled). They act right away, in a job, with no restore point (as the installs).

# what Uninstall asks about these apps: @{ Text; Count }. Count = the apps winget uninstalls; the others are listed
# apart with where to go (RemoveWith: Remove apps; no winget id: Windows' Installed apps). Pure, no WPF.
function Get-AkariUninstallText($Tweaks) {
    $go = @($Tweaks | Where-Object { $_.Winget -and -not $_.RemoveWith })
    $not = @($Tweaks | Where-Object { $_.RemoveWith -or -not $_.Winget } | ForEach-Object {
        "- $($_.Name): $(if ($_.RemoveWith) { 'use Remove apps' } else { "use Windows' Installed apps" })"
    })
    if (-not $go.Count) { return [pscustomobject]@{ Count = 0; Text = "None of these apps can be uninstalled here:`n" + ($not -join "`n") } }
    $text = "Uninstall these apps?`n`n" + (@($go | ForEach-Object { "- $($_.Name)" }) -join "`n")
    if ($go | Where-Object { $_.AppType -eq 'Runtimes' }) { $text += "`n`nOther apps may need these runtimes." }
    if ($not.Count) { $text += "`n`nNot uninstalled here:`n" + ($not -join "`n") }
    [pscustomobject]@{ Count = $go.Count; Text = $text }
}

# Uninstall (a Downloads card's menu): asked first, then one job (Uninstall-AkariApp per app); a toast says how it went
function Start-AkariUninstall($Tweaks) {
    if ($script:Busy) { return }
    $picked = @($Tweaks | Where-Object { $_ })
    if (-not $picked.Count) { return }
    $ask = Get-AkariUninstallText $picked
    if (-not $ask.Count) { Show-AkariMessage $ask.Text 'Info' 'Uninstall'; return }
    if (-not (Confirm-AkariDialog $ask.Text 'Uninstall' 'Cancel' 'Question' 'Uninstall')) { return }
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $shared = [hashtable]::Synchronized(@{ Ids = @($picked | ForEach-Object { $_.Id }) })
    $code = @"
`$all = @((Get-AkariTweaks $(& $q "$Root\Tweaks")).Tweaks)
`$ids = @(`$AkariShared.Ids)
`$out = @()
for (`$n = 0; `$n -lt `$ids.Count; `$n++) {
    `$t = `$all | Where-Object { `$_.Id -eq `$ids[`$n] } | Select-Object -First 1
    if (-not `$t) { continue }
    Set-AkariProgress `$n `$ids.Count `$t.Name
    `$out += Uninstall-AkariApp `$t
}
`$AkariShared.Outcomes = `$out
"@
    $label = "Uninstalling $($picked.Count) app$(if ($picked.Count -ne 1) { 's' })"
    Set-Busy $true $label $false
    Add-Log $label
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core" $shared
    $script:Job.Label = $label
    $script:Job.Kind = 'Uninstall'
}

# called by the Shell timer when the uninstall job has ended: the cards go back to Install, a toast says how it went
function Complete-AkariUninstall($Shared) {
    if ($null -eq $Shared.Outcomes) { return }
    $out = @($Shared.Outcomes)
    $gone = @($out | Where-Object { $_.Outcome -in 'Reverted', 'Already' } | ForEach-Object { $_.Id })
    $script:InstalledIds = @($script:InstalledIds | Where-Object { $_ -notin $gone })
    foreach ($id in $gone) { $e = $script:DlCards[$id]; if ($e) { Set-AkariAppCardState $e '' } }
    $sum = Get-AkariRunSummary $out -Uninstall
    Show-AkariToast 'Uninstall' $sum.Text
}

# Update all apps: the Tools Tweak tools-update-apps (one "winget upgrade --all"), asked with its own Confirm
function Start-AkariUpdateApps {
    if ($script:Busy) { return }
    $t = Find-AkariTweak 'tools-update-apps'
    if (-not $t) { return }
    if ($t.Confirm -and -not (Confirm-AkariDialog $t.Confirm 'Update all' 'Cancel' 'Question' $t.Name)) { return }
    Start-AkariApply @(@{ Id = $t.Id; Mode = 'Apply' }) 'Updating all apps' -Kind 'Install'
}

# which installs are on this PC, read in a job that leaves the page usable (one "winget list", the other apps' Detects);
# remembered, so a Downloads page built later shows them again
function Start-AkariInstalledRead {
    if ($script:Busy) { return }
    $script:ShowInstalled = $true
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $code = @"
`$all = @((Get-AkariTweaks $(& $q "$Root\Tweaks")).Tweaks | Where-Object { `$_.Section -eq 'Apps' -and `$_.Category -eq 'Install' })
`$AkariShared.Ids = @(Get-AkariInstalledApps `$all)
"@
    $label = 'Reading the installed apps'
    Set-Busy $true $label $false -Quiet
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core" ([hashtable]::Synchronized(@{}))
    $script:Job.Label = $label
    $script:Job.Kind = 'AppsInstalled'
}

# called by the Shell timer when that read has ended
function Complete-AkariInstalledRead($Shared) {
    if ($null -ne $Shared.Ids) { Set-AkariAppsInstalled @($Shared.Ids); if ($script:DlView -and $script:DlSort -like '*nstalled first') { Set-AkariDownloadsOrder; Set-AkariDownloadsFilter $false } }
}

# the result page: a success InfoBar, "Restart to finish" with Restart now, Applied / Failed / Skipped cards, then
# Needs attention (each failure with its reason and Open log) and Skipped (with the reason), Done and Open Optimize
function Show-AkariResult {
    Set-AkariHeader @(@('Install AkariOS', 'Install AkariOS'), 'Done') 'What happened to each change'
    $out = @($script:Outcomes)
    $ok = @($out | Where-Object { $_.Outcome -in 'Applied', 'Reverted' })
    $bad = @($out | Where-Object { $_.Outcome -eq 'Failed' })
    $skip = @($out | Where-Object { $_.Outcome -in 'Skipped', 'Already' })
    $sum = Get-AkariRunSummary $out
    $s = New-AkariInfoBar 'Ok' "$($ok.Count) change$(if ($ok.Count -ne 1) { 's' }) applied" $(if ($bad.Count) { "$($bad.Count) failed. See below." } else { 'Everything went through.' })
    [void]$StepBody.Children.Add($s.Bar)
    if ($sum.Reboot) {
        $rb = [Windows.Controls.Button]::new(); $rb.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Accent'); $rb.Content = 'Restart now'
        $rb.Add_Click({ Start-AkariCatalogueRestart })
        $r = New-AkariInfoBar 'Warn' 'Restart to finish' 'Some changes take effect after a restart.' $rb
        [void]$StepBody.Children.Add($r.Bar)
    }
    [void]$StepBody.Children.Add((New-AkariSumRow @((New-AkariSumCard $ok.Count 'Applied' 'Ok'), (New-AkariSumCard $bad.Count 'Failed' 'Bad'), (New-AkariSumCard $skip.Count 'Skipped'))))
    $name = { param($o) $t = Find-AkariTweak $o.Id; if ($t) { $t.Name } else { $o.Id } }
    if ($bad.Count) {
        [void]$StepBody.Children.Add((New-AkariSection 'Needs attention'))
        $st = [Windows.Controls.StackPanel]::new()
        foreach ($o in $bad) {
            $lg = New-AkariBarButton 'Open log' { Open-AkariLogFolder }
            $c = New-AkariSettingsCard 'error-circle' (& $name $o) $(if ($o.Message) { [string]$o.Message } else { 'It failed. Open the log for details.' }) $lg
            [void]$st.Children.Add($c.Card)
        }
        [void]$StepBody.Children.Add($st)
    }
    if ($skip.Count) {
        [void]$StepBody.Children.Add((New-AkariSection 'Skipped'))
        $st = [Windows.Controls.StackPanel]::new()
        foreach ($o in $skip) {
            $why = if ($o.Message) { [string]$o.Message } elseif ($o.Outcome -eq 'Already') { 'Already done.' } else { 'Skipped.' }
            $c = New-AkariSettingsCard 'info' (& $name $o) $why
            [void]$st.Children.Add($c.Card)
        }
        [void]$StepBody.Children.Add($st)
    }
    $bt = [Windows.Controls.StackPanel]::new(); $bt.Orientation = 'Horizontal'; $bt.Margin = [Windows.Thickness]::new(0, 24, 0, 0)
    $done = [Windows.Controls.Button]::new(); $done.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Accent'); $done.Content = 'Done'; $done.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    $done.Add_Click({ Reset-AkariSteps })
    $opt = New-AkariBarButton 'Open Optimize' { Clear-AkariSteps; $script:Mode = 'Choose'; $script:Step = 0; Select-AkariPage 'Optimize' }
    [void]$bt.Children.Add($done); [void]$bt.Children.Add($opt)
    [void]$StepBody.Children.Add($bt)
}

# Done: forget the Selection and the cached steps, back to Home (Install AkariOS opens on its chooser again)
function Reset-AkariSteps {
    Clear-AkariSteps
    $script:Mode = 'Choose'
    $script:Step = 0
    Select-AkariPage 'Home'
}

# forgets the Selection and the Tweaks view (built again, reading every State afresh). The apps view stays, its rows
# unchecked: what is on this PC is the same until a Run (Complete-AkariApply drops it: Clear-AkariAppsView)
function Clear-AkariSteps {
    $script:Sel = New-AkariSelection
    $script:TweakRows = [ordered]@{}
    $script:TweakCards = @()
    $script:TweakSections = @()
    $script:TweaksView = $null
    # the States are read again; a read still running is dropped when it ends
    $script:StepGroups = $null; $script:TweakStates = $null; $script:TweakStatesJob = $null; $script:QuickPending = $null
    $script:TweakStatesGen++
    foreach ($e in @($script:AppRows.Values)) { $e.Muted = $true; try { $e.Control.IsChecked = $false; Set-AkariAppRowLook $e } finally { $e.Muted = $false } }
    $script:AppsPick = $null
    $script:Outcomes = @()
    $script:ResultUninstall = $false
    $script:RunItems = @(); $script:Running = $false
}
