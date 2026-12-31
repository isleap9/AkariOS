# Runner: Applies or Reverts Tweaks and returns one Outcome per Tweak
# (Applied, Reverted, Already, Skipped, Failed). The GUI and the CLI share it.

# Seconds: how long the change took (Invoke-AkariPlan; 0 = not timed)
function New-AkariOutcome([string]$Id, [string]$Mode, [string]$Outcome, [bool]$Reboot = $false, [string]$Message = '', [double]$Seconds = 0) {
    [pscustomobject]@{ Id = $Id; Mode = $Mode; Outcome = $Outcome; Reboot = $Reboot; Message = $Message; Seconds = $Seconds }
}

# a change run by Invoke-AkariPlan, timed: its Outcome with Seconds
function Invoke-AkariTimedTweak($Tweak, [string]$Mode, $Value = $null) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    $out = Invoke-AkariTweak $Tweak $Mode $Value
    foreach ($o in @($out)) { if ($o -and $o.PSObject.Properties['Seconds']) { $o.Seconds = [Math]::Round($clock.Elapsed.TotalSeconds, 1) } }
    $out
}

# $Value: Apply a Choice to this value instead of its Recommended value
function Invoke-AkariTweak($Tweak, [ValidateSet('Apply', 'Revert')][string]$Mode, $Value = $null) {
    if ($null -ne $Value -and $Tweak.Kind -ne 'Choice') {
        Write-Log "Failed: $($Tweak.Name) (Value is only for Choices)"
        return New-AkariOutcome $Tweak.Id $Mode 'Failed' $false 'Value is only for Choices'
    }
    # Requires (Core\System.ps1): a Tweak that makes no sense on this PC is not run either way
    $why = if ($Tweak.Requires) { Test-AkariRequirement $Tweak } else { $null }
    if ($why) {
        Write-Log "Skipped: $($Tweak.Name) ($why)"
        return New-AkariOutcome $Tweak.Id $Mode 'Skipped' $false $why
    }
    if ($Tweak.Kind -eq 'Action' -and $Mode -eq 'Revert') {
        Write-Log "Skipped: $($Tweak.Name) (Action has no Revert)"
        return New-AkariOutcome $Tweak.Id $Mode 'Skipped' $false 'Action has no Revert'
    }
    $want = if ($Mode -eq 'Apply') { 'Optimized' } else { 'Default' }
    # $AkariTweakDir: the tweak file's folder, for files shipped next to it (e.g. Tweaks\Apps\Install\Files); Detect,
    # Apply and Revert blocks all see it
    $AkariTweakDir = if ($Tweak.Source -and (Test-Path -LiteralPath $Tweak.Source)) { Split-Path $Tweak.Source } else { '' }
    if ($null -ne $Value -and $Mode -eq 'Apply') {
        $cur = try { Get-AkariChoiceValue $Tweak } catch { $null }
        if ($null -ne $cur -and (Test-AkariRegMatch $cur $Value)) {
            Write-Log "Already: $($Tweak.Name)"
            Set-AkariExpected $Tweak $Mode $Value
            return New-AkariOutcome $Tweak.Id $Mode 'Already'
        }
    } elseif ($Tweak.Kind -ne 'Action' -and (Get-AkariState $Tweak) -eq $want) {
        Write-Log "Already: $($Tweak.Name)"
        Set-AkariExpected $Tweak $Mode $Value
        return New-AkariOutcome $Tweak.Id $Mode 'Already'
    } elseif ($Tweak.Kind -eq 'Action' -and $Tweak.Detect -and (& { try { [bool](& ([scriptblock]::Create($Tweak.Detect.ToString()))) } catch { $false } })) {
        # an Action's Detect says it is already done (e.g. the app is already removed)
        Write-Log "Already: $($Tweak.Name)"
        return New-AkariOutcome $Tweak.Id $Mode 'Already'
    }
    # the values as they were, kept on the first change for its details and Undo (Core\Originals.ps1)
    $original = if ($AkariOriginalsPath -and (Get-Command Get-AkariOriginalRows -ErrorAction SilentlyContinue)) { try { Get-AkariOriginalRows $Tweak } catch { $null } }
    try {
        if ($Tweak.Kind -eq 'Choice') {
            $v = if ($Mode -eq 'Revert') { Resolve-AkariDefault $Tweak.Default } elseif ($null -ne $Value) { $Value } else { $Tweak.Recommended }
            if ($Tweak.Value) {
                # a Choice with blocks: Apply sets $AkariValue (the picked value), Revert puts the Windows default back
                $AkariValue = $v
                Invoke-AkariTweakBlock $Tweak.$Mode $Mode
            } else {
                $e = $Tweak.Registry[0]
                if ($null -eq $v) { Remove-Reg $e.Path $e.Name } else { Set-Reg $e.Path $e.Name $v $e.Type }
            }
        } elseif ($Tweak.Registry) {
            Invoke-AkariRegistry $Tweak.Registry $Mode
            # a registry Toggle's After: one more step after the values, both ways ($AkariMode = Apply / Revert),
            # e.g. a scheduled task or a database the values need reset
            if ($Tweak.After) { Invoke-AkariTweakBlock $Tweak.After $Mode }
        } else {
            Invoke-AkariTweakBlock $Tweak.$Mode $Mode
        }
    } catch {
        # a block that can't run now, through no fault of its own, throws 'Skipped: <why>' (the native SkippedException)
        if ("$($_.Exception.Message)" -match '^Skipped: (.+)$') {
            $why = $Matches[1]
            Write-Log "Skipped: $($Tweak.Name) ($why)"
            return New-AkariOutcome $Tweak.Id $Mode 'Skipped' $false $why
        }
        Write-Log "Failed: $($Tweak.Name): $($_.Exception.Message)"
        return New-AkariOutcome $Tweak.Id $Mode 'Failed' $false $_.Exception.Message
    }
    # Core\System.ps1: visual effects take effect now (no sign-out), as in Performance Options (and the native app)
    if ($Tweak.Category -eq 'Visual effects' -and (Get-Command Invoke-AkariVisualEffectsLive -ErrorAction SilentlyContinue)) {
        try { Invoke-AkariVisualEffectsLive } catch { Write-Log "Visual effects live update: $($_.Exception.Message)" }
    }
    if ($Tweak.Kind -eq 'Toggle' -and -not $Tweak.Detect -and -not $Tweak.Registry) { Set-AkariRememberedState $Tweak.Id ($Mode -eq 'Apply') }
    Set-AkariExpected $Tweak $Mode $Value
    if ($null -ne $original) { Add-AkariOriginal $Tweak.Id $original }
    $done = if ($Mode -eq 'Apply') { 'Applied' } else { 'Reverted' }
    Write-Log "${done}: $($Tweak.Name)"
    New-AkariOutcome $Tweak.Id $Mode $done $Tweak.Reboot
}

# Uninstalls an app the Downloads page installs (after Chris Titus Tech's winutil, MIT: Invoke-WPFUnInstall): every
# winget id of the Tweak, last first, going on after one fails. Not a Revert (an Action has none): its own Outcome,
# Reverted = uninstalled, Already = not installed, Skipped = nothing winget may uninstall here (no winget id, a per-user
# install, or RemoveWith: the app has its own removal under Remove apps). Nothing an install added is undone.
function Uninstall-AkariApp($Tweak) {
    $skip = if ($Tweak.RemoveWith) { 'has its own removal: use Remove apps' }
            elseif (-not $Tweak.Winget) { "not installed with winget: uninstall it from Windows' Installed apps" }
    if ($skip) {
        Write-Log "Skipped: $($Tweak.Name) ($skip)"
        return New-AkariOutcome $Tweak.Id 'Revert' 'Skipped' $false $skip
    }
    $src = if ($Tweak.WingetSource) { [string]$Tweak.WingetSource } else { 'winget' }
    $ids = @($Tweak.Winget)
    $got = @(); $errors = @()
    for ($i = $ids.Count - 1; $i -ge 0; $i--) {
        try { $got += Uninstall-AkariWingetPackage $ids[$i] $src } catch { $errors += $_.Exception.Message }
    }
    if ($errors.Count) {
        Write-Log "Failed: $($Tweak.Name): $($errors -join '; ')"
        return New-AkariOutcome $Tweak.Id 'Revert' 'Failed' $false ($errors -join '; ')
    }
    if ($got -contains 'Uninstalled' -or $got -contains 'Restart') {
        Write-Log "Uninstalled: $($Tweak.Name)"
        return New-AkariOutcome $Tweak.Id 'Revert' 'Reverted' ($got -contains 'Restart')
    }
    if ($got -contains 'UserOnly') {
        $skip = "installed for this user only: uninstall it from Windows' Installed apps"
        Write-Log "Skipped: $($Tweak.Name) ($skip)"
        return New-AkariOutcome $Tweak.Id 'Revert' 'Skipped' $false $skip
    }
    Write-Log "Already: $($Tweak.Name) (not installed)"
    New-AkariOutcome $Tweak.Id 'Revert' 'Already' $false 'not installed'
}

# the ids of the app installs in $Tweaks that are on this PC (the Downloads page's "Show installed"): every winget id
# of the Tweak in winget's list (read once), else its own Detect; an install with neither is never listed. A hint only.
function Get-AkariInstalledApps($Tweaks) {
    $apps = @($Tweaks | Where-Object { -not $_.Group })
    $have = @{}
    foreach ($id in @(Get-AkariInstalledIds @(Get-AkariWingetList) @($apps | ForEach-Object { $_.Winget } | Where-Object { $_ }))) { $have[$id] = $true }
    foreach ($t in $apps) {
        $on = if ($t.Winget) { -not @(@($t.Winget) | Where-Object { -not $have.ContainsKey($_) }).Count }
              elseif ($t.Detect) { try { [bool](& ([scriptblock]::Create($t.Detect.ToString()))) } catch { $false } }
              else { $false }
        if ($on) { $t.Id }
    }
}

# runs one of a tweak's blocks (Apply, Revert, After, Prepare), its output logged; it sees the caller's $AkariTweakDir
# (and a block Choice's $AkariValue) and $AkariMode. Rebuilt from text, so a block loaded in another runspace never runs in that runspace's session state.
# Cmdlet errors stop it (-ErrorAction Stop by default) and throw to the caller; a native tool's stderr (reg.exe,
# powercfg...) is only logged: 5.1 turns it into an error record, and $ErrorActionPreference = 'Stop' would abort on it.
function Invoke-AkariTweakBlock($Block, [string]$Mode) {
    $sb = [scriptblock]::Create($Block.ToString())
    & { $ErrorActionPreference = 'Continue'; $PSDefaultParameterValues = @{ '*:ErrorAction' = 'Stop' }; $AkariMode = $Mode; & $sb } *>&1 |
        ForEach-Object { if ($_ -is [Management.Automation.ErrorRecord] -and "$($_.FullyQualifiedErrorId)" -like 'NativeCommandError*') { "$($_.Exception.Message)" } else { $_ } } |
        Out-String -Stream | ForEach-Object { Write-Log $_ }
}

# a SafeMode Tweak's Prepare: what it needs before the restart into Safe Mode (a download: Safe Mode has no network),
# run in normal mode, once per Run item ($Item.Prepared). $null when it went well or there is none, else its Failed
# Outcome (the item then stays out of Safe Mode).
function Invoke-AkariPrepare($Tweak, $Item) {
    if (-not $Tweak.Prepare -or $Item.Prepared) { return $null }
    $AkariTweakDir = if ($Tweak.Source -and (Test-Path -LiteralPath $Tweak.Source)) { Split-Path $Tweak.Source } else { '' }
    Write-Log "Getting ready for Safe Mode: $($Tweak.Name)"
    try { Invoke-AkariTweakBlock $Tweak.Prepare $Item.Mode }
    catch {
        Write-Log "Failed: $($Tweak.Name): $($_.Exception.Message)"
        return New-AkariOutcome $Tweak.Id $Item.Mode 'Failed' $false $_.Exception.Message
    }
    $Item.Prepared = $true
    $null
}

# a block that restarts the PC or sets the next boot to Safe Mode (legacy bodies: shutdown /r, Restart-Computer,
# bcdedit ... safeboot minimal): nothing after it in the same Run would get to run
$AkariRestartPattern = '(?im)\bshutdown(\.exe)?\s+(/|-)r\b|\bRestart-Computer\b|\bbcdedit\b[^\r\n]*\bsafeboot\s+(minimal|network)\b'

# $true when running $Tweak in $Mode restarts the PC (or goes into Safe Mode): a block whose text does it (legacy
# bodies, a driver cleaner that restarts). One-file SafeMode Tweaks don't: Core\Phases.ps1 takes them there. Pure.
function Test-AkariRestarts($Tweak, [string]$Mode) {
    # Restarts: an Apply that restarts the PC itself (a driver cleaner run with its own restart switch)
    if ($Tweak.Restarts -and $Mode -eq 'Apply') { return $true }
    $block = if ($Mode -eq 'Revert') { $Tweak.Revert } else { $Tweak.Apply }
    [bool]("$block" -match $AkariRestartPattern)
}

# a Run from a plan: $Items are @{ Id; Mode; Value } (Value optional, Choices only).
# One Outcome per item; a Failed Tweak never stops the Run. Tweaks that restart the PC or go into Safe Mode run last
# (after Explorer's restart), so everything else is done before the PC goes down; the rest keep their order.
# Explorer restarts once when a Tweak with Explorer = $true was Applied or Reverted.
# SafeMode Tweaks outside Safe Mode: once the rest is done, Akari restarts into Safe Mode, runs them there and restarts
# back (Start-AkariPhases); their Outcome says so and needs a restart.
# how far a Run is, for the GUI's status bar: in the background job ($AkariShared, Start-AkariJob) sets Done, Total
# and Step (what runs now); elsewhere (CLI, -Resume) it does nothing
function Set-AkariProgress([int]$Done, [int]$Total, [string]$Step = '') {
    $s = Get-Variable AkariShared -ValueOnly -ErrorAction SilentlyContinue
    if ($s -is [hashtable]) { $s.Step = $Step; $s.Total = $Total; $s.Done = $Done }
    # a console Run (One-click, -Resume) draws the bar at the last line instead (Core\Console.ps1)
    elseif (Get-Command Show-AkariConsoleBar -ErrorAction SilentlyContinue) { Show-AkariConsoleBar 'Run' 'Progress' $Done $Total $Step }
}

# id -> its Tweak (the first one with it): a Run looks hundreds up, and a search through every Tweak each time took seconds
function Get-AkariTweakIndex($Tweaks) {
    $index = @{}
    foreach ($t in $Tweaks) { if ($t -and $t.Id -and -not $index.ContainsKey([string]$t.Id)) { $index[[string]$t.Id] = $t } }
    $index
}

# what a plan would do, without doing it (Akari.ps1 -DryRun): one line per item, 'id  State -> Target' (a Toggle already
# there says its State alone), an Action 'runs', an unmet Requires, an unknown id and an Action Revert say so. Reads States.
function Get-AkariDryRunLines($Items, $Tweaks) {
    $index = Get-AkariTweakIndex $Tweaks
    foreach ($i in @($Items)) {
        $t = $index[[string]$i.Id]
        if (-not $t) { "$($i.Id)  unknown"; continue }
        $need = Test-AkariRequirement $t
        if ($need) { "$($i.Id)  skipped: $need"; continue }
        if ($t.Kind -eq 'Action') {
            "$($i.Id)  $(if ($i.Mode -eq 'Revert') { 'skipped: Action has no Revert' } else { 'runs' })"
            continue
        }
        $to = if ($i.Mode -eq 'Revert') { 'Default' } elseif ($i.Value) { [string]$i.Value } else { 'Optimized' }
        $now = Get-AkariState $t
        if ($now -eq $to) { "$($i.Id)  $now" } else { "$($i.Id)  $now -> $to" }
    }
}

function Invoke-AkariPlan([object[]]$Items, $Tweaks) {
    $explorer = $false
    $now = [System.Collections.Generic.List[object]]::new()
    $last = [System.Collections.Generic.List[object]]::new()
    $safe = [System.Collections.Generic.List[object]]::new()
    # Core\Phases.ps1 (loaded with the Runner everywhere a Run can need Safe Mode)
    $inSafeMode = [bool](Get-Command Test-AkariSafeMode -ErrorAction SilentlyContinue) -and (Test-AkariSafeMode)
    $index = Get-AkariTweakIndex $Tweaks
    foreach ($i in $Items) {
        $t = $index[[string]$i.Id]
        if ($t -and $t.SafeMode -and -not $inSafeMode -and -not ($t.Kind -eq 'Action' -and $i.Mode -eq 'Revert') -and -not (Test-AkariRequirement $t) -and ($t.Kind -eq 'Action' -or (Get-AkariState $t) -ne $(if ($i.Mode -eq 'Revert') { 'Default' } else { 'Optimized' }))) { $safe.Add(@{ Item = $i; Tweak = $t }) }
        elseif ($t -and (Test-AkariRestarts $t $i.Mode)) { $last.Add(@{ Item = $i; Tweak = $t }) } else { $now.Add(@{ Item = $i; Tweak = $t }) }
    }
    # steps: each change now, each Safe Mode Prepare, the one restarting change
    $total = $now.Count + $safe.Count + [Math]::Min(1, $last.Count)
    $done = 0
    # several Store apps, Optional features or Windows features to remove: what is on the PC read once (Core\Appx.ps1)
    $batch = [bool](Get-Command Start-AkariAppBatch -ErrorAction SilentlyContinue)
    $kinds = @($now | Where-Object { $_.Tweak -and $_.Tweak.EntryKind -and $_.Item.Mode -eq 'Apply' } | ForEach-Object { "$($_.Tweak.EntryKind)" } |
        Group-Object | Where-Object { $_.Count -gt 1 } | ForEach-Object { $_.Name })
    $lastAppx = -1
    for ($n = 0; $n -lt $now.Count; $n++) { if ($now[$n].Tweak -and "$($now[$n].Tweak.EntryKind)" -eq 'AppxRemove') { $lastAppx = $n } }
    try {
        if ($batch -and $kinds.Count) {
            $of = { param($kind) @($now | Where-Object { $_.Tweak -and "$($_.Tweak.EntryKind)" -eq $kind -and $_.Item.Mode -eq 'Apply' } | ForEach-Object { $_.Tweak.Package }) }
            Start-AkariAppBatch $kinds @(& $of 'FeatureDisable') @(& $of 'CapabilityRemove')
        }
        for ($n = 0; $n -lt $now.Count; $n++) {
            $i = $now[$n].Item; $t = $now[$n].Tweak
            Set-AkariProgress $done $total $(if ($t) { $t.Name } else { $i.Id })
            $done++
            if (-not $t) { Write-Log "Failed: $($i.Id) (unknown tweak id)"; New-AkariOutcome $i.Id $i.Mode 'Failed' $false 'Unknown tweak id'; continue }
            # X4: the values as they were, for Undo (Core\History.ps1; loaded where a recorded Run runs)
            if ($AkariHistoryFile -and (Get-Command Add-AkariHistoryBefore -ErrorAction SilentlyContinue)) { Add-AkariHistoryBefore $AkariHistoryFile $t }
            $o = Invoke-AkariTimedTweak $t $i.Mode $i.Value
            if ($t.Explorer -and $o.Outcome -in 'Applied', 'Reverted') { $explorer = $true }
            $o
            if ($batch -and $n -eq $lastAppx) { Complete-AkariAppxBatch }
        }
    } finally { if ($batch) { Stop-AkariAppBatch } }
    if ($explorer) { Set-AkariProgress $done $total 'Restarting Explorer'; Restart-AkariExplorer }
    # what the Safe Mode Tweaks need first (normal mode, network up); one whose Prepare failed is not taken there
    foreach ($x in @($safe)) {
        Set-AkariProgress $done $total $x.Tweak.Name
        $done++
        $f = Invoke-AkariPrepare $x.Tweak $x.Item
        if ($f) { $f; [void]$safe.Remove($x) }
    }
    # Safe Mode next: it is the restart, so the restarting Tweaks wait for another Run
    if ($safe.Count) {
        foreach ($x in $last) {
            Write-Log "Skipped: $($x.Tweak.Name) (it restarts the PC: select it again after Safe Mode)"
            New-AkariOutcome $x.Tweak.Id $x.Item.Mode 'Skipped' $false 'restarts the PC: run it after Safe Mode'
        }
        foreach ($x in $safe) {
            $verb = if ($x.Item.Mode -eq 'Revert') { 'Reverted' } else { 'Applied' }
            Write-Log "In Safe Mode: $($x.Tweak.Name)"
            New-AkariOutcome $x.Tweak.Id $x.Item.Mode $verb $true 'in Safe Mode, after the restart'
        }
        $run = New-AkariRun 'Safe Mode' @(
            @{ Name = 'Safe Mode'; Boot = 'SafeMode'; Items = @($safe | ForEach-Object { $_.Item }) }
            @{ Name = 'Back to normal'; Boot = 'Normal'; Items = @() }
        )
        Set-AkariProgress $total $total 'Restarting into Safe Mode'
        [void](Start-AkariPhases $run $Tweaks)
        return
    }
    # only one can run: once it starts the restart, Windows refuses to start anything else ("Access is denied")
    for ($n = 0; $n -lt $last.Count; $n++) {
        $x = $last[$n]
        if ($n -eq 0) {
            Set-AkariProgress $done $total $x.Tweak.Name
            Write-Log "Last: $($x.Tweak.Name) (restarts the PC)"
            Invoke-AkariTimedTweak $x.Tweak $x.Item.Mode $x.Item.Value
        } else {
            Write-Log "Skipped: $($x.Tweak.Name) (it restarts the PC too: select it again after this restart)"
            New-AkariOutcome $x.Tweak.Id $x.Item.Mode 'Skipped' $false 'restarts the PC too: run it after this restart'
        }
    }
}

# a Run with one Mode for every id (CLI)
function Invoke-AkariRun([string[]]$Ids, [ValidateSet('Apply', 'Revert')][string]$Mode, $Tweaks) {
    Invoke-AkariPlan @($Ids | ForEach-Object { @{ Id = $_; Mode = $Mode } }) $Tweaks
}

# GUI: runs $Code in a background runspace with Core loaded; log lines go to $Queue.
# $Shared (a synchronized hashtable) is $AkariShared in the job: it hands objects back (Outcomes, States).
# The caller polls Handle.IsCompleted, then calls Ps.EndInvoke and disposes Ps and Rs.
function Start-AkariJob([string]$Code, $Queue, [string]$CoreDir, [hashtable]$Shared = $null) {
    $rs = [runspacefactory]::CreateRunspace()
    $rs.Open()
    $rs.SessionStateProxy.SetVariable('LogQueue', $Queue)
    $rs.SessionStateProxy.SetVariable('AkariShared', $Shared)
    # where Invoke-AkariTweak records what each setting should be (State.ps1, X3)
    $rs.SessionStateProxy.SetVariable('AkariExpectedPath', $AkariExpectedPath)
    $rs.SessionStateProxy.SetVariable('AkariHistoryDir', $AkariHistoryDir)
    $rs.SessionStateProxy.SetVariable('AkariOriginalsPath', $AkariOriginalsPath)
    # Get-AkariTweaks' cache (Core\TweaksLoad.ps1): a job that loads the Tweaks reads it too
    $rs.SessionStateProxy.SetVariable('AkariTweaksCache', $AkariTweaksCache)
    $ps = [powershell]::Create()
    $ps.Runspace = $rs
    $pre = (@('Log', 'Compat', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'Legacy', 'Restore', 'Appx', 'Winget', 'AppSetup', 'System', 'Phases', 'Presets', 'Iso', 'IsoDownload', 'Startup', 'History', 'Games', 'Metrics', 'DiskUsage') | ForEach-Object { ". '$CoreDir\$_.ps1'" }) -join "`n"
    $wrapped = $pre + "`ntry {`n& {`n" + $Code + "`n} *>&1 | Out-String -Stream | ForEach-Object { if (`$_.Trim()) { Write-Log `$_ } }`n} catch { Write-Log ('Error: ' + `$_.Exception.Message) }"
    [void]$ps.AddScript($wrapped)
    @{ Ps = $ps; Rs = $rs; Handle = $ps.BeginInvoke(); Shared = $Shared }
}
