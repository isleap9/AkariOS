$here = $PSScriptRoot
$Root = Join-Path (Split-Path $here) 'src'

# The Quick toggles page's data and pure parts (UI\QuickToggles.psd1, UI\QuickPage.ps1), and the services-*-off Toggles'
# blocks on mocks: no WPF, no real service.
Describe 'Quick toggles' {
    $src = Get-Content "$Root\UI\QuickPage.ps1" -Raw
    . ([scriptblock]::Create($src.Substring(0, $src.IndexOf('# ---- rows'))))
    foreach ($f in 'Registry', 'System', 'Loader') { . "$Root\Core\$f.ps1" }
    $loaded = Get-AkariTweaks "$Root\Tweaks"
    $groups = @((Import-PowerShellDataFile "$Root\UI\QuickToggles.psd1").Groups)

    It 'lists every id once, each a Toggle' {
        $ids = @($groups | ForEach-Object { $_.Tweaks })
        @($ids | Select-Object -Unique).Count | Should Be $ids.Count
        $bad = @($ids | Where-Object { $id = $_; @($loaded.Tweaks | Where-Object { $_.Id -eq $id -and $_.Kind -eq 'Toggle' }).Count -ne 1 })
        ($bad -join ', ') | Should Be ''
    }
    It 'names icons that exist, in two columns' {
        $icons = Get-Content "$Root\UI\Icons.xaml" -Raw
        foreach ($g in $groups) {
            $key = 'Ic.' + $g.Icon + '"'
            "$($g.Name) $($icons.Contains($key)) $($g.Column -in 0, 1)" | Should Be "$($g.Name) True True"
        }
    }
    It 'leaves out what this PC has not, and empty panels' {
        $t = @([pscustomobject]@{ Id = 'a'; Kind = 'Toggle' }, [pscustomobject]@{ Id = 'c'; Kind = 'Choice' })
        $g = @(Get-AkariQuickGroups @(@{ Name = 'One'; Icon = 'zap'; Column = 0; Tweaks = @('a', 'b', 'c') }, @{ Name = 'Two'; Icon = 'zap'; Column = 1; Tweaks = @('b') }) $t)
        "$($g.Count) $($g[0].Name) $(@($g[0].Tweaks).Count)" | Should Be '1 One 1'
    }
    It 'counts what is on, and says a State only when the switch can not' {
        Get-AkariQuickCount @('Optimized', 'Default', 'Custom') | Should Be '1 of 3 on'
        Test-AkariQuickState 'Optimized' '' $false '' | Should Be $false
        Test-AkariQuickState 'Custom' '' $false '' | Should Be $true
        Test-AkariQuickState 'Unknown' 'Reading' $false '' | Should Be $false
        Test-AkariQuickState 'Default' '' $true '' | Should Be $true
        Test-AkariQuickState 'Default' '' $false 'no' | Should Be $true
    }

    Context 'the services-*-off Toggles' {
        $starts = @{ Spooler = 2; PrintNotify = 3 }
        $calls = [Collections.Generic.List[string]]::new()
        Mock Get-AkariRegKey { $starts.ContainsKey((Split-Path $Path -Leaf)) }
        Mock Get-AkariRegValue { $starts[(Split-Path $Path -Leaf)] }
        Mock Set-AkariServiceStart { $calls.Add("$Name $StartType"); $starts[$Name] = switch ($StartType) { 'Disabled' { 4 } 'Automatic' { 2 } default { 3 } } }
        Mock Invoke-AkariServiceControl { $calls.Add("$Op $Name"); if ($Name -eq 'PrintNotify') { throw 'busy' } }
        $t = @($loaded.Tweaks | Where-Object { $_.Id -eq 'services-printing-off' })[0]
        $AkariTweakDir = "$Root\Tweaks\Advanced\Services"

        It 'disable and stop the services this Windows has, and put them back' {
            & $t.Detect | Should Be 'Default'
            $said = & $t.Apply
            "$said" | Should Match 'PrintNotify stops at the next restart'
            & $t.Detect | Should Be 'Optimized'
            [void](& $t.Revert)
            & $t.Detect | Should Be 'Default'
            ($calls -join ',') | Should Be 'Spooler Disabled,PrintNotify Disabled,Stop Spooler,Stop PrintNotify,Spooler Automatic,PrintNotify Manual,Start Spooler'
        }
        It 'are Custom when only some are off' {
            $starts.Spooler = 4
            & $t.Detect | Should Be 'Custom'
            $starts.Spooler = 2
        }
    }
}
