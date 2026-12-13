#requires -Version 5.1
param([switch]$List, [string[]]$Apply, [string[]]$Revert, [string]$Preset, [string]$RevertPreset, [switch]$Resume, [switch]$FirstSignIn, [switch]$DryRun)
# Akari. GUI:  powershell -ExecutionPolicy Bypass -File Akari.ps1
# A Run in phases, after a restart (RunOnce; Core\Phases.ps1):  Akari.ps1 -Resume
# An AkariOS ISO's first sign-in (RunOnce; Core\Iso\Image.ps1):  Akari.ps1 -FirstSignIn
# CLI:  Akari.ps1 -List  |  -Apply id,id  |  -Revert id,id  |  -Preset <name|file.json>  |  -RevertPreset <name|file.json>
#       (all but -List need an elevated shell; -RevertPreset reverts in reverse order and skips Actions)
# A dry run says what -Apply / -Revert / -Preset / -RevertPreset would do and changes nothing (no elevation needed):
#       Akari.ps1 -DryRun -Preset AkariOS
# One AkariOS at a time: a second launch says so and exits (Core\System.ps1's Test-AkariSingleInstance).

# what each setting should be, for the drift check (Core\State.ps1); every branch records its changes
$AkariExpectedPath = Join-Path $env:LOCALAPPDATA 'Akari\expected.json'
# the Run history Undo reads (Core\History.ps1)
$AkariHistoryDir = Join-Path $env:LOCALAPPDATA 'Akari\history'
# each Tweak's values before AkariOS first changed them, for its details and Undo (Core\Originals.ps1)
$AkariOriginalsPath = Join-Path $env:LOCALAPPDATA 'Akari\originals.json'
# the loaded Tweaks, kept between launches while the files are the same (Core\TweaksLoad.ps1; written elevated only,
# Administrators and SYSTEM only)
$AkariTweaksCache = Join-Path $env:ProgramData 'Akari\tweaks-cache.ps1'

# ---- CLI: no relaunch, no WPF
if ($List -or $Apply -or $Revert -or $Preset -or $RevertPreset -or $DryRun) {
    $CoreDir = Join-Path $PSScriptRoot 'Core'
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'Appx', 'Winget', 'AppSetup', 'System', 'Presets', 'Phases', 'Restore', 'History', 'Version') { . "$CoreDir\$f.ps1" }
    $loaded = Get-AkariTweaks (Join-Path $PSScriptRoot 'Tweaks')
    Write-AkariProblems $loaded.Problems { param($m) [Console]::Error.WriteLine($m) }
    if ($List) {
        $loaded.Tweaks | Sort-Object Section, Category, Id | ForEach-Object {
            [pscustomobject]@{ Id = $_.Id; Kind = $_.Kind; Section = $_.Section; Category = $_.Category; Risk = $_.Risk; State = Get-AkariState $_ }
        } | Format-Table -AutoSize | Out-String -Width 200 | Write-Output
        exit 0
    }
    if ($DryRun) {
        # read-only: the plan and each Tweak's State now, nothing changes (no elevation, no restore point, no history)
        if (-not ($Apply -or $Revert -or $Preset -or $RevertPreset)) {
            [Console]::Error.WriteLine('A dry run says what -Apply, -Revert, -Preset or -RevertPreset would do.')
            exit 2
        }
        $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
        if ($Preset -or $RevertPreset) {
            $name = if ($Preset) { $Preset } else { $RevertPreset }
            $p = Find-AkariPreset $name (Join-Path $PSScriptRoot 'Presets')
            if (-not $p) { [Console]::Error.WriteLine("No preset '$name' (built-in, in $AkariPresetDir, or a .json file)."); exit 2 }
            $r = New-AkariPresetRun $p $loaded -Revert:([bool]$RevertPreset)
            foreach ($u in $r.Unknown) { [Console]::Error.WriteLine("Warning: preset $($p.Name): '$u' is not a Tweak here") }
            $items = @($r.Run.Phases | ForEach-Object { $_.Items })
            $what = "preset $($p.Name)"
        } else {
            $mode = if ($Apply) { 'Apply' } else { 'Revert' }
            $ids = if ($Apply) { $Apply } else { $Revert }
            $items = @($ids | ForEach-Object { @{ Id = $_; Mode = $mode } })
            $what = "$($items.Count) $mode"
        }
        Write-Output "Dry run: $what, $($items.Count) change(s); nothing is changed."
        foreach ($l in @(Get-AkariDryRunLines $items $loaded.Tweaks)) { Write-Output $l }
        exit 0
    }
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator')
    if (-not $admin) { [Console]::Error.WriteLine('Run Akari from an elevated PowerShell to Apply or Revert.'); exit 2 }
    # one AkariOS at a time: a CLI Run and the GUI share run.json, expected.json and the history
    if (-not (Test-AkariSingleInstance)) { [Console]::Error.WriteLine('AkariOS is already running: close its window (or its console) and try again.'); exit 3 }
    # Outcome lines are the CLI's output; per-tweak log lines are not repeated
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    if ($Preset -or $RevertPreset) {
        $name = if ($Preset) { $Preset } else { $RevertPreset }
        $p = Find-AkariPreset $name (Join-Path $PSScriptRoot 'Presets')
        if (-not $p) { [Console]::Error.WriteLine("No preset '$name' (built-in, in $AkariPresetDir, or a .json file)."); exit 2 }
        # wildcards (appx/*, capability/*, feature/*) mean what is on this PC; a preset with Phases restarts the PC
        # between them and goes on in Akari's console (Akari.ps1 -Resume)
        $r = New-AkariPresetRun $p $loaded -Revert:([bool]$RevertPreset)
        foreach ($u in $r.Unknown) { [Console]::Error.WriteLine("Warning: preset $($p.Name): '$u' is not a Tweak here") }
        $AkariConsoleBars = $true
        $outcomes = @(Start-AkariPhases $r.Run $r.Tweaks | Where-Object { $_.Outcome })
        Clear-AkariConsoleBar
    } else {
        $mode = if ($Apply) { 'Apply' } else { 'Revert' }
        $ids = if ($Apply) { $Apply } else { $Revert }
        $outcomes = @(Invoke-AkariRun $ids $mode $loaded.Tweaks)
    }
    foreach ($o in $outcomes) {
        $line = '{0,-9} {1}  {2}' -f $o.Outcome, $o.Id, $o.Message
        Write-Output $line
        Write-ErrLog $line
    }
    if ($outcomes | Where-Object { $_.Reboot }) { Write-Output 'Reboot pending' }
    if ($outcomes | Where-Object { $_.Outcome -eq 'Failed' }) { exit 1 }
    exit 0
}

# ---- a Run in phases goes on after a restart (RunOnce, Core\Phases.ps1); console only, no GUI
if ($Resume) {
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator')
    if (-not $admin) {
        Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -WindowStyle Maximized -File `"$PSCommandPath`" -Resume" -Verb RunAs
        exit
    }
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'Appx', 'Winget', 'AppSetup', 'System', 'Presets', 'Phases', 'Restore', 'History', 'Version') { . "$PSScriptRoot\Core\$f.ps1" }
    Write-AkariBanner 'AkariOS is continuing...'
    $AkariConsoleBars = $true
    $run = Get-AkariRun
    if (-not $run) { Write-Log 'Nothing to continue.'; exit }
    $loaded = Get-AkariTweaks (Join-Path $PSScriptRoot 'Tweaks')
    $status = @(Start-AkariPhases $run (Get-AkariRunTweaks $run $loaded) | Where-Object { $_ -is [string] }) | Select-Object -Last 1
    Clear-AkariConsoleBar; if ($status -ne 'Restarting') { Write-AkariRunSummary $run.Outcomes; Write-AkariConsoleClose }
    exit
}

# ---- an AkariOS ISO's first sign-in (the image's RunOnce value, Core\Iso\Image.ps1): the rest of the AkariOS preset
# in One-click's console; no restore point (a new Windows has nothing to go back to)
if ($FirstSignIn) {
    $admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator')
    if (-not $admin) {
        Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -WindowStyle Maximized -File `"$PSCommandPath`" -FirstSignIn" -Verb RunAs
        exit
    }
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'Appx', 'Winget', 'AppSetup', 'System', 'Presets', 'Phases', 'Restore', 'History', 'Version') { . "$PSScriptRoot\Core\$f.ps1" }
    Write-AkariBanner 'AkariOS is finishing setting up this Windows...'
    $AkariConsoleBars = $true
    $loaded = Get-AkariTweaks (Join-Path $PSScriptRoot 'Tweaks')
    $oneClickPreset = Find-AkariPreset 'AkariOS' (Join-Path $PSScriptRoot 'Presets')
    if (-not $oneClickPreset) { Write-Log 'The AkariOS preset could not be read.'; [void][Console]::ReadLine(); exit }
    # the preset's own picks (no one to ask); a laptop gets no Ultimate Performance plan, as in One-click
    $oneClickPreset = Get-AkariOneClickPreset $oneClickPreset (New-AkariOneClickPicks (Get-AkariChassis))
    Write-Log 'Reading the apps and features on this PC...'
    $r = New-AkariPresetRun $oneClickPreset $loaded
    $r.Run.RegSkip = @(Get-AkariOneClickRegSkip $oneClickPreset.Skip $r.Tweaks)
    $status = @(Start-AkariPhases $r.Run $r.Tweaks | Where-Object { $_ -is [string] }) | Select-Object -Last 1
    Clear-AkariConsoleBar; if ($status -ne 'Restarting') { Write-AkariRunSummary $r.Run.Outcomes; Write-AkariConsoleClose }
    exit
}

# ---- elevate once, and make sure we are STA (WPF needs it)
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]'Administrator')
$isSta = [Threading.Thread]::CurrentThread.GetApartmentState() -eq 'STA'
if (-not $isAdmin -or -not $isSta) {
    # the console stays visible next to the window: it is Akari's live log (Win11Debloat / Zoicware style)
    Start-Process powershell.exe -ArgumentList "-NoProfile -ExecutionPolicy Bypass -STA -File `"$PSCommandPath`"" -Verb RunAs
    exit
}

# ---- console: launch banner; every log line is printed here while Akari runs
. "$PSScriptRoot\Core\Log.ps1"
. "$PSScriptRoot\Core\Version.ps1"
Write-AkariBanner "AkariOS $AkariVersion is launching..."

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml

$Root = $PSScriptRoot
if (-not $Root) { $Root = Split-Path -Parent $PSCommandPath }
# find the folder that really holds UI\ and Tweaks\ (handles a copy that ended up one level too deep or too high)
foreach ($c in @($Root, (Split-Path -Parent $Root), "$Root\Tweaks")) {
    if ($c -and (Test-Path "$c\UI\MainWindow.xaml") -and (Test-Path "$c\Tweaks")) { $Root = $c; break }
}
# ---- Core: helpers, loader, state and runner (the background job loads the same files)
foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'Legacy', 'Appx', 'Winget', 'AppSetup', 'Restore', 'System', 'Presets', 'Phases', 'Version', 'Update', 'Unattend', 'Iso', 'IsoDownload', 'Support', 'Startup', 'History', 'Games', 'Metrics', 'DiskUsage') { . "$Root\Core\$f.ps1" }
# one AkariOS at a time (Core\System.ps1): a second window would share run.json and the history with this one
if (-not (Test-AkariSingleInstance)) {
    Write-AkariConsoleLine 'AkariOS is already running: close its window first.'
    [void][System.Windows.MessageBox]::Show('AkariOS is already running. Close its window (or its console), then start it again.', 'AkariOS')
    exit 3
}
# the Tweaks, Legacy and the Catalogue read in a runspace of their own while the window is made (Core\TweaksLoad.ps1;
# received before the window shows); it also unblocks the files and compiles the window's Dwm calls
$script:TweaksLoad = Start-AkariTweaksLoad $Root
# the folder an update replaces (the zip's folder, or C:\AkariOS from the one-liner); none when run through iex
$AkariInstallDir = if ($PSScriptRoot) { $Root } else { '' }
# after an update: the previous copy (<folder>.old) and the download folder go
Remove-AkariUpdateLeftover $AkariInstallDir
# an ISO Builder image left mounted (Akari closed or the PC lost power mid-build) is discarded
Clear-AkariIsoLeftover
# covers the whole script, the CLI / -Resume branches above too (a trap applies to its entire scope)
trap { Write-AkariCrash $_ -Wait:$Resume; exit 1 }
$script:Tweaks = [System.Collections.Generic.List[object]]::new()
$script:RowCache   = @{}
$script:Cat    = 'Home'
$script:Busy   = $false
$script:Job    = $null
$script:Queue  = [System.Collections.Concurrent.ConcurrentQueue[string]]::new()

foreach ($need in 'UI\MainWindow.xaml', 'Tweaks') {
    if (-not (Test-Path "$Root\$need")) {
        [void][Windows.MessageBox]::Show("Missing: $Root\$need`n`nAkari.ps1 needs UI, Tweaks and Assets folders next to it.", 'Akari')
        exit
    }
}

# ---- GUI: Guided steps, shell, Legacy rows (UI\*.ps1), then show the window
foreach ($f in 'Motion', 'Dialog', 'Selection', 'Catalogue', 'Cards', 'Apps', 'Steps', 'Pages', 'Shell', 'Rows', 'CataloguePage', 'QuickPage', 'ServicesPage', 'TasksPage', 'StartupPage', 'GamesPage', 'DiskPage', 'About', 'UnattendForm', 'Unattend', 'IsoBuilder', 'ImportExport') { . "$Root\UI\$f.ps1" }

# ---- the Tweaks from the background load (here, if it failed)
$bg = Receive-AkariTweaksLoad $script:TweaksLoad
if ($bg) {
    $loaded = $bg.Loaded
    $script:Tweaks.AddRange($bg.All)
    # the Catalogue it worked out, for this list (UI\Catalogue.ps1 Get-AkariCatalogueOf)
    $bg.Catalogue.Source = $script:Tweaks
    $script:AkariCatalogueMemo = $bg.Catalogue
} else {
    $loaded = Get-AkariTweaks "$Root\Tweaks"
    # legacy Add-Tweak files first (adapter), then the one-file tweaks
    foreach ($t in @(Import-AkariLegacyTweaks "$Root\Tweaks") + @($loaded.Tweaks)) { $script:Tweaks.Add($t) }
    foreach ($p in @(Test-AkariPorted $loaded.Ported $script:Tweaks)) { $loaded.Problems.Add($p) }
}
# the window's Dwm calls (the background load compiles them; here, if it didn't)
if (-not ('Akari.Dwm' -as [type])) { Add-AkariDwmType }
# data-list Groups (the apps list): the Apps step builds Entries for installed apps the data file doesn't list
$script:Groups = @($loaded.Groups)
# legacy ids replaced by one-file Tweaks (Tweaks\Ported.psd1): Guided hides them, Optimize > Legacy keeps them
$script:Ported = $loaded.Ported
[void]$window.ShowDialog()
# the background load's last work (a missed Tweaks cache written, Unblock) finished and disposed
Wait-AkariTweaksLoad $script:TweaksLoad

# ---- One-click: the window closed to hand this console to the AkariOS preset's Run (Core\Phases.ps1 restarts the PC
# between its phases and goes on through Akari.ps1 -Resume)
if ($script:OneClickPath) {
    Write-AkariBanner 'AkariOS One-click is running...'
    $AkariConsoleBars = $true
    # an AkariOS restore point before the first change (unless the window said no); if it fails, the user decides
    if ($script:OneClickRestore) {
        $rp = New-AkariRestorePoint 'AkariOS'
        if (-not $rp.Ok) {
            $go = [Windows.MessageBox]::Show("Akari could not create a restore point:`n`n$($rp.Message)`n`nRun AkariOS One-click without a restore point?", 'Akari', 'YesNo', 'Warning')
            if ($go -ne 'Yes') { Write-Log 'One-click cancelled: no restore point.'; exit }
        }
    }
    # not $preset: that is the -Preset parameter ([string]; names ignore case)
    $oneClickPreset = Read-AkariPreset $script:OneClickPath $true
    if (-not $oneClickPreset) { Write-Log "One-click: $($script:OneClickPath) could not be read."; [void][Console]::ReadLine(); exit }
    # the window's picks (Read-AkariOneClickPicks), and no Ultimate Performance plan on a laptop
    $oneClickPreset = Get-AkariOneClickPreset $oneClickPreset $script:OneClickPicks
    Write-Log 'Reading the apps and features on this PC...'
    $r = New-AkariPresetRun $oneClickPreset $loaded
    # the left-out Tweaks' reg.reg values: oneclick-registry leaves them out (kept in run.json across the restarts)
    $r.Run.RegSkip = @(Get-AkariOneClickRegSkip $oneClickPreset.Skip $r.Tweaks)
    $status = @(Start-AkariPhases $r.Run $r.Tweaks | Where-Object { $_ -is [string] }) | Select-Object -Last 1
    Clear-AkariConsoleBar; if ($status -ne 'Restarting') { Write-AkariRunSummary $r.Run.Outcomes; Write-AkariConsoleClose }
}
