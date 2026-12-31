$Root = Join-Path (Split-Path $PSScriptRoot) 'src'

# The in-window Install AkariOS screen (UI\InstallRun.ps1, ADR 0023), in a child STA PowerShell (no window): the
# overlay is built, a shared Run's progress and outcomes update it, and Start-AkariInstallRun starts the GUI job.
Describe 'InstallRun.ps1 (the in-window Install AkariOS screen)' {
    $probe = "$TestDrive\installrun.ps1"
    Set-Content $probe -Value @'
param($Root)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework
$env:AKARI_MOTION = 'off'
. "$Root\Core\TweaksLoad.ps1"
. "$Root\UI\Motion.ps1"
. "$Root\UI\Cards.ps1"
$res = [Windows.Controls.StackPanel]::new()
foreach ($f in 'Theme.Dark', 'Controls', 'Icons') { $res.Resources.MergedDictionaries.Add((Get-AkariXaml "$Root\UI\$f.xaml")) }
$Shell = [Windows.Controls.Grid]::new()
function Set-Busy([bool]$b, [string]$l = '', [bool]$Lock = $true, [switch]$Quiet) { $script:BusyCalls += , @($b, $l) }
function Show-Page { $script:Shown = $true }
function Find-AkariTweak([string]$Id) { @{ Name = "Tweak $Id" } }
$script:BusyCalls = @(); $script:Shown = $false
. "$Root\UI\InstallRun.ps1"
$ov = New-AkariInstallOverlay
[void]$res.Children.Add($ov.Root)
$shared = [hashtable]::Synchronized(@{
    Path = 'X:\Akari\Presets\AkariOS.json'; Picks = $null; SkipRestore = $false; AkariPath = 'X:\Akari\Akari.ps1'; Resume = $false
    Phase = 0; PhaseName = 'One'; PhaseBoot = 'Normal'; PhaseTotal = 2; Done = 1; Total = 2; Step = 'Apply thing'; Restarting = 0; RestartingAt = [DateTime]::MinValue
    Run = @{ Next = 1; Phases = @(@{ Name = 'One'; Boot = 'Normal'; Items = @(@{ Id = 'a' }, @{ Id = 'b' }) }, @{ Name = 'Two'; Boot = 'SafeMode'; Items = @(@{ Id = 'c' }) }); Outcomes = @(@{ Id = 'a'; Outcome = 'Applied'; Message = '' }) }
    Status = ''; Error = ''; Complete = $false
})
$script:InstallRun = @{ Shared = $shared; Ui = $ov; Active = $true }
Update-AkariInstallRun
"progress=$($ov.GaugeText.Text)|$($ov.Gauge.Percent)|$($ov.Phases.Children.Count)|$($ov.Step.Text)|$($ov.Applied.Text)|$($ov.Already.Text)|$($ov.Skipped.Text)|$($ov.Failed.Text)|$($ov.Recent.Children.Count)|$($ov.Close.Visibility)"
$shared.Done = 2; $shared.Phase = 1; $shared.PhaseName = 'Two'; $shared.Run.Next = 2
$shared.Run.Outcomes = @($shared.Run.Outcomes) + @(@{ Id = 'b'; Outcome = 'Failed'; Message = 'bad' }, @{ Id = 'c'; Outcome = 'Already'; Message = '' })
$shared.Status = 'Stopped'; $shared.Complete = $true
Update-AkariInstallRun
"stopped=$($ov.GaugeText.Text)|$($ov.Heading.Text)|$($ov.Step.Text)|$($ov.Failed.Text)|$($ov.Error.Visibility)|$($ov.Error.Text -match 'Tweak b: bad')|$($ov.Close.Visibility)|$($ov.Close.Content)|$($script:InstallRun.Active)"
# Done state with no failures: Open AkariOS button, no error
$shared.Error = ''; $shared.Status = 'Done'
$script:InstallRun.Active = $true
Complete-AkariInstallRun $null
"done=$($ov.Heading.Text)|$($ov.GaugeText.Text)|$($ov.Close.Content)|$($ov.Error.Visibility)|$($script:RestoreDone)"
# Start-AkariInstallRun builds the overlay, starts the job with the shared state and cleans up on Close
$script:StartArgs = $null
function Start-AkariJob([string]$Code, $Queue, [string]$CoreDir, [hashtable]$Shared) { $script:StartArgs = @{ Code = $Code; Shared = $Shared; CoreDir = $CoreDir }; @{ Handle = [pscustomobject]@{ IsCompleted = $false }; Shared = $Shared } }
$script:InstallRun = $null
Start-AkariInstallRun -Path 'X:\Akari\Presets\AkariOS.json' -Picks @{ Browser = 'install-helium' } -Restore $true
$j = $script:Job; $s = $j.Shared
"start=$($j.Kind)|$($script:InstallOverlay.Root.Visibility)|$($s.Path)|$($s.Picks.Browser)|$($s.SkipRestore)|$($s.Resume)|$($s.Complete)|$($script:StartArgs.Code -match 'Start-AkariPhases')|$($script:StartArgs.Code -match 'Run\.Window = \$true')"
Close-AkariInstallRun
"close=$($script:InstallOverlay.Root.Visibility)|$($null -eq $script:InstallRun)|$($script:Shown)|$($script:Mode)|$($script:Step)"
'@
    $out = @{}
    & powershell -NoProfile -STA -ExecutionPolicy Bypass -File $probe -Root $Root 2>&1 | ForEach-Object {
        $l = "$_"; $i = $l.IndexOf('='); if ($i -gt 0) { $out[$l.Substring(0, $i)] = $l.Substring($i + 1) } else { $out['error'] += $l }
    }
    It 'runs without errors' { $out['error'] | Should BeNullOrEmpty }
    It 'draws the gauge fill, phase strip, step, counters and recent outcomes from the shared Run' {
        $out.progress | Should Be '33%|33|2|Apply thing|Applied 1|Already set 0|Skipped 0|Failed 0|1|Collapsed'
    }
    It 'shows the Stopped result with the failures and Open AkariOS' {
        $out.stopped | Should Be '100%|Stopped in Safe Mode|Stopped in Safe Mode|Failed 1|Visible|True|Visible|Open AkariOS|False'
    }
    It 'shows Done and marks the restore point as done' {
        $out.done | Should Be 'All done|100%|Open AkariOS|Collapsed|True'
    }
    It 'Start-AkariInstallRun covers the shell and starts the InstallRun job with the shared state' {
        $out.start | Should Be 'InstallRun|Visible|X:\Akari\Presets\AkariOS.json|install-helium|False|False|False|True|True'
    }
    It 'Close-AkariInstallRun hides the overlay and returns to the page' {
        $out.close | Should Be 'Collapsed|True|True|Choose|0'
    }
}
