$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'
$Tw = Join-Path $Root 'Tweaks'

# update-mode: Windows Update in one Choice. Every hive is redirected to HKCU:\Software\AkariTest\<guid>.

Describe 'Windows Update Choice' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'System', 'Phases') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $tk = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    function Load($rel) { Import-AkariTweakFile (Join-Path $Tw $rel) $Tw }
    # the registry redirect as a plain function, not a Mock: Pester 3 appends every mocked call to an array (+=), so the
    # thousands of reads a Choice over many services makes grew slower call by call (tens of minutes)
    function Resolve-AkariRegPath([string]$Path) {
        if ($Path -match '^HKLM:\\(.*)$') { "$tk\HKLM\$($Matches[1])" } else { throw "not redirected: $Path" }
    }
    Mock Restart-AkariExplorer { }
    Mock Get-AkariOSBuild { 26100 }
    Mock Get-AkariEdition { 'Professional' }
    $t = Load 'Optimize\Update\0UpdateMode.ps1'
    $pol = "$tk\HKLM\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate"
    $ux = "$tk\HKLM\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings"
    function Value($k, $n) { (Get-ItemProperty -LiteralPath $k -ErrorAction SilentlyContinue).$n }

    try {
        It 'is a Choice in Optimize > Update, Paused recommended, the picks in the asked order' {
            "$($t.Id) $($t.Kind) $($t.Section) $($t.Category) $($t.Risk) $($t.Recommended) $($t.Default) AkariOS=$([bool]$t.AkariOS)" | Should Be 'update-mode Choice Optimize Update Caution Paused Default AkariOS=False'
            @($t.Choices | ForEach-Object { $_.Value }) -join ',' | Should Be 'Paused,Default,SecurityOnly,Off'
        }
        It 'comes first in its Category, where Optimize and Guided list it' {
            $all = (Get-AkariTweaks $Tw).Tweaks
            @($all | Where-Object { $_.Section -eq 'Optimize' -and $_.Category -eq 'Update' })[0].Id | Should Be 'update-mode'
        }
        It 'reads Windows'' Default on a clean PC' {
            Get-AkariChoiceValue $t | Should Be 'Default'
            Get-AkariState $t | Should Be 'Default'
        }
        It 'Paused writes a year''s pause and reads back as Optimized' {
            (Invoke-AkariTweak $t Apply 'Paused').Outcome | Should Be 'Applied'
            [datetime]::Parse((Value $ux 'PauseUpdatesExpiryTime')).ToUniversalTime() | Should BeGreaterThan (Get-Date).ToUniversalTime().AddDays(364)
            Value $ux 'PauseQualityUpdatesStartTime' | Should Not BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'Paused'
            Get-AkariState $t | Should Be 'Optimized'
        }
        It 'Security updates only lifts the pause, defers feature updates 365 days, leaves the monthly ones alone' {
            (Invoke-AkariTweak $t Apply 'SecurityOnly').Outcome | Should Be 'Applied'
            Value $ux 'PauseUpdatesExpiryTime' | Should BeNullOrEmpty
            "$(Value $pol 'DeferFeatureUpdates') $(Value $pol 'DeferFeatureUpdatesPeriodInDays')" | Should Be '1 365'
            Value $pol 'DeferQualityUpdates' | Should BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'SecurityOnly'
            Get-AkariState $t | Should Be 'Custom'
        }
        It 'Off writes the block policies and clears the deferral' {
            (Invoke-AkariTweak $t Apply 'Off').Outcome | Should Be 'Applied'
            Value $pol 'WUServer' | Should Be 'http://127.0.0.1'
            Value "$pol\AU" 'NoAutoUpdate' | Should Be 1
            Value $pol 'DeferFeatureUpdates' | Should BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'Off'
        }
        It 'Revert clears every pick' {
            (Invoke-AkariTweak $t Revert).Outcome | Should Be 'Reverted'
            Value $pol 'WUServer' | Should BeNullOrEmpty
            Value "$pol\AU" 'NoAutoUpdate' | Should BeNullOrEmpty
            Get-AkariChoiceValue $t | Should Be 'Default'
        }
        It 'reads the separate Toggles'' values: the pause Toggle as Paused, the block Toggle as Off' {
            [void](Invoke-AkariTweak (Load 'Optimize\Update\PauseUpdates.ps1') Apply)
            Get-AkariChoiceValue $t | Should Be 'Paused'
            [void](Invoke-AkariTweak (Load 'Optimize\Update\PauseUpdates.ps1') Revert)
            [void](Invoke-AkariTweak (Load 'Optimize\Update\BlockWindowsUpdate.ps1') Apply)
            Get-AkariChoiceValue $t | Should Be 'Off'
            [void](Invoke-AkariTweak $t Revert)
        }
        It 'a mix (the 730-day deferral Toggle) is none of its picks, and Windows default clears it' {
            [void](Invoke-AkariTweak (Load 'Optimize\Update\DeferUpdates.ps1') Apply)
            Get-AkariChoiceValue $t | Should BeNullOrEmpty
            Get-AkariState $t | Should Be 'Custom'
            (Invoke-AkariTweak $t Apply 'Default').Outcome | Should Be 'Applied'
            Value $pol 'DeferQualityUpdatesPeriodInDays' | Should BeNullOrEmpty
            Value $pol 'ExcludeUpdateClassifications' | Should BeNullOrEmpty
        }
        It 'an ended pause reads as Windows'' Default' {
            New-Item -Path $ux -Force | Out-Null
            Set-ItemProperty -LiteralPath $ux -Name PauseUpdatesExpiryTime -Value '2020-01-01T00:00:00Z' -Type String
            Get-AkariChoiceValue $t | Should Be 'Default'
            Remove-ItemProperty -LiteralPath $ux -Name PauseUpdatesExpiryTime
        }
        It 'refuses the policy picks on Home, which ignores them, and changes nothing' {
            Mock Get-AkariEdition { 'Core' }
            foreach ($v in 'SecurityOnly', 'Off') {
                (Invoke-AkariTweak $t Apply $v).Outcome | Should Be 'Failed'
                Get-AkariChoiceValue $t | Should Be 'Default'
            }
            (Invoke-AkariTweak $t Apply 'Paused').Outcome | Should Be 'Applied'
            [void](Invoke-AkariTweak $t Revert)
        }
    } finally {
        Remove-Item -LiteralPath $tk -Recurse -Force -ErrorAction SilentlyContinue
    }
}
