$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'
$Tw = Join-Path $Root 'Tweaks'
$Dir = Join-Path $Tw 'Optimize\Visual effects'

# Optimize > Visual effects: performance-visual-effects (Performance Options' four choices) over one Toggle per
# checkbox. The user's hive is redirected to HKCU:\Software\AkariTest\<guid>; Explorer is never restarted.

Describe 'Visual effects' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Registry', 'Loader', 'State', 'Runner', 'System') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $tk = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    # the registry redirect as a plain function, not a Mock: Pester 3 appends every mocked call to an array (+=), so the
    # thousands of reads a Choice over many services makes grew slower call by call (tens of minutes)
    function Resolve-AkariRegPath([string]$Path) { if ($Path -match '^HKCU:\\(.*)$') { "$tk\$($Matches[1])" } else { throw "not redirected: $Path" } }
    Mock Restart-AkariExplorer { }
    Mock Invoke-AkariVisualEffectsLive { }
    . "$Dir\Files\VisualEffects.ps1"
    . "$Root\UI\Catalogue.ps1"
    $effects = @(Get-VisualEffects)
    $all = (Get-AkariTweaks $Tw).Tweaks
    $page = @($all | Where-Object { $_.Section -eq 'Optimize' -and $_.Category -eq 'Visual effects' })
    $t = Import-AkariTweakFile (Join-Path $Dir '0VisualEffects.ps1') $Tw
    function Value($k, $n) { (Get-ItemProperty -LiteralPath $k -ErrorAction SilentlyContinue).$n }

    try {
        It 'redirects the user hive (guard)' { Resolve-AkariRegPath 'HKCU:\Control Panel\Desktop' | Should Be "$tk\Control Panel\Desktop" }

        It 'has the dropdown first and a Toggle for each of the dialog''s 17 checkboxes' {
            $page[0].Id | Should Be 'performance-visual-effects'
            "$($t.Kind) $($t.Recommended) $($t.Default) AkariOS=$([bool]$t.AkariOS)" | Should Be 'Choice AkariOS Default AkariOS=True'
            $toggles = @($page | Select-Object -Skip 1)
            $toggles.Count | Should Be 17
            @($toggles | Where-Object { $_.Kind -ne 'Toggle' -or $_.Guided -ne $false }).Count | Should Be 0
        }

        It 'Effects.psd1 has each Toggle''s own row, and AkariOff = its AkariOS mark (reg.reg)' {
            $byId = @{}; foreach ($x in $page) { $byId[$x.Id] = $x }
            @($effects.Id | Sort-Object) -join ',' | Should Be (@($page | Select-Object -Skip 1 | ForEach-Object { $_.Id } | Sort-Object) -join ',')
            foreach ($e in $effects) {
                $row = $byId[$e.Id].Registry
                @($row).Count | Should Be 1
                foreach ($k in 'Path', 'Name', 'Type', 'Mask', 'Value', 'Default') { "$($e.Id) $k=$($e.Row[$k])" | Should Be "$($e.Id) $k=$($row[0][$k])" }
                # off in AkariOS: the Toggle applied when Apply turns it off, else left reverted
                $marked = [bool]$byId[$e.Id].AkariOS
                "$($e.Id) $($e.AkariOff)" | Should Be "$($e.Id) $(if ($e.Off -eq 'Apply') { $marked } else { -not $marked })"
            }
        }

        It 'plans each pick both ways (pure)' {
            foreach ($m in 'Default', 'AkariOS', 'Appearance', 'Performance') {
                Find-VisualEffectsMode ([bool[]]@(Get-VisualEffectsWanted $m $effects)) $effects | Should Be $m
            }
            @(Get-VisualEffectsPlan 'Default' $effects | Where-Object { $_ -ne 'Revert' }).Count | Should Be 0
            $mixed = [bool[]]@(Get-VisualEffectsWanted 'Performance' $effects); $mixed[0] = $true; $mixed[1] = $true
            Find-VisualEffectsMode $mixed $effects | Should Be $null
        }

        It 'reads Windows'' default on a clean profile' {
            Get-AkariChoiceValue $t | Should Be 'Default'
            Get-AkariState $t | Should Be 'Default'
        }

        It 'shows each effect Toggle as Windows'' checkbox (on = effect enabled) and applies the matching direction' {
            $byId = @{}; foreach ($x in $page) { $byId[$x.Id] = $x }
            $animate = $byId['visual-animate-controls-off']; $menu = $byId['visual-menu-animation-off']; $save = $byId['visual-save-thumbnails']
            # default mask: effects on; the "off" Toggles store Optimized when the effect is off
            Get-AkariToggleOn $animate 'Default' | Should Be $true
            Get-AkariToggleOn $animate 'Optimized' | Should Be $false
            Get-AkariToggleMode $animate $true | Should Be 'Revert'
            Get-AkariToggleMode $animate $false | Should Be 'Apply'
            # a positive Toggle (Save taskbar thumbnail previews) keeps the ordinary direction
            Get-AkariToggleOn $save 'Optimized' | Should Be $true
            Get-AkariToggleOn $save 'Default' | Should Be $false
            Get-AkariToggleMode $save $true | Should Be 'Apply'
            # pills and Apply recommended follow AkariOS's pick (controls, thumbnails, selection and drag kept on)
            Get-AkariSettingPill $animate 'Default' '' $false '' | Should Be 'Recommended'
            Get-AkariSettingPill $animate 'Optimized' '' $false '' | Should Be 'Custom'
            Get-AkariSettingPill $menu 'Default' '' $false '' | Should Be 'Windows default'
            Get-AkariSettingPill $menu 'Optimized' '' $false '' | Should Be 'Recommended'
            Get-AkariSettingPill $save 'Default' '' $false '' | Should Be 'Recommended'
            Get-AkariApplyRecommendedMode $animate | Should Be 'Revert'
            Get-AkariApplyRecommendedMode $menu | Should Be 'Apply'
            Get-AkariApplyRecommendedMode $save | Should Be 'Revert'
            Get-AkariApplyRecommendedMode ($all | Where-Object { $_.Id -eq 'gaming-game-mode' }) | Should Be 'Apply'
        }

        It 'pushes visual effect changes to the running desktop at once' {
            (Invoke-AkariTweak $t Apply 'Performance').Outcome | Should Be 'Applied'
            Assert-MockCalled Invoke-AkariVisualEffectsLive -Exactly 1 -Scope It
        }

        It 'writes each pick and reads it back, VisualFXSetting as the dialog writes it' {
            Set-Reg 'HKCU:\Control Panel\Desktop' 'UserPreferencesMask' ([byte[]](0x9e, 0x3e, 0x07, 0x80, 0x12, 0x00, 0x00, 0x00)) 'Binary'
            foreach ($p in @(@('Performance', 2), @('Appearance', 1), @('AkariOS', 3))) {
                (Invoke-AkariTweak $t Apply $p[0]).Outcome | Should Be 'Applied'
                Get-AkariChoiceValue $t | Should Be $p[0]
                Value "$tk\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects" 'VisualFXSetting' | Should Be $p[1]
            }
            Get-AkariState $t | Should Be 'Optimized'
            # AkariOS = One-click's reg.reg mask; the bytes outside the effects stay
            ((Value "$tk\Control Panel\Desktop" 'UserPreferencesMask') | ForEach-Object { '{0:x2}' -f $_ }) -join ',' | Should Be '90,12,03,80,12,00,00,00'
            Value "$tk\Control Panel\Desktop" 'FontSmoothing' | Should Be '2'
            (Invoke-AkariTweak $t Revert).Outcome | Should Be 'Reverted'
            Get-AkariChoiceValue $t | Should Be 'Default'
            Value "$tk\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects" 'VisualFXSetting' | Should Be $null
            ((Value "$tk\Control Panel\Desktop" 'UserPreferencesMask') | ForEach-Object { '{0:x2}' -f $_ }) -join ',' | Should Be '9e,3e,07,80,12,00,00,00'
        }

        It 'starts from Windows'' whole value when UserPreferencesMask is cut short or not Binary' {
            # a value cut to five bytes (the master UI effects bit lost) and reg.reg's hex(2), a text value
            foreach ($broken in @(@([byte[]](0x00, 0x12, 0x00, 0x00, 0x00), 'Binary'), @('x', 'ExpandString'))) {
                Set-Reg 'HKCU:\Control Panel\Desktop' 'UserPreferencesMask' $broken[0] $broken[1]
                (Invoke-AkariTweak $t Apply 'AkariOS').Outcome | Should Be 'Applied'
                ((Value "$tk\Control Panel\Desktop" 'UserPreferencesMask') | ForEach-Object { '{0:x2}' -f $_ }) -join ',' | Should Be '90,12,03,80,12,00,00,00'
            }
            Remove-Reg 'HKCU:\Control Panel\Desktop' 'UserPreferencesMask'
            $shadow = $all | Where-Object { $_.Id -eq 'visual-cursor-shadow-off' }
            (Invoke-AkariTweak $shadow Apply).Outcome | Should Be 'Applied'
            ((Value "$tk\Control Panel\Desktop" 'UserPreferencesMask') | ForEach-Object { '{0:x2}' -f $_ }) -join ',' | Should Be '9e,1e,07,80,12,00,00,00'
        }

        It 'reads Custom once one Toggle differs from the pick' {
            (Invoke-AkariTweak $t Apply 'AkariOS').Outcome | Should Be 'Applied'
            $font = $all | Where-Object { $_.Id -eq 'visual-font-smoothing-off' }
            (Invoke-AkariTweak $font Apply).Outcome | Should Be 'Applied'
            Get-AkariState $t | Should Be 'Custom'
        }
    } finally {
        Remove-Item $tk -Recurse -Force -ErrorAction SilentlyContinue
    }
}
