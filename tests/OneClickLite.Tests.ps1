$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'
$App = Join-Path (Split-Path $PSScriptRoot) 'app'

# One-click Lite, the native app's: its preset, picks, texts and steps. Registry in HKCU:\Software\AkariTest\<guid> and
# files in TestDrive only; services, tasks, powercfg, DISM, cleanmgr and TrustedInstaller are mocked (AGENTS.md rule 12).

Describe 'One-click Lite''s picks' {
    $AkariPresetDir = "$TestDrive\none"
    foreach ($f in 'Log', 'Registry', 'Loader', 'Presets') { . "$Core\$f.ps1" }
    . "$Root\UI\OneClickLite.ps1"
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $loaded = Get-AkariTweaks (Join-Path $Root 'Tweaks')
    $p = Find-AkariPreset 'AkariOS Lite' (Join-Path $Root 'Presets')
    $ids = { param($x) @($x.Entries | ForEach-Object { $_.Id }) }
    $pick = { param($h) $x = New-AkariLitePicks 'Desktop'; foreach ($k in $h.Keys) { $x[$k] = $h[$k] }; $x }
    $cs = [IO.File]::ReadAllText("$App\AkariOS.Engine\Presets\OneClickPicks.cs")

    It 'names only Tweaks, every Lite step among them (the native app embeds the same file)' {
        $p.Builtin | Should Be $true
        @($loaded.Problems | Where-Object { $_.Level -eq 'Error' }).Count | Should Be 0
        (Resolve-AkariPreset $p $loaded.Tweaks).Unknown -join ',' | Should Be ''
        $lite = @($loaded.Tweaks | Where-Object { $_.Section -eq 'OneClick' -and $_.Category -eq 'Lite' } | ForEach-Object { $_.Id })
        $lite.Count | Should Be 27
        @($lite | Where-Object { $_ -notin (& $ids $p) }) -join ',' | Should Be ''
    }
    It 'writes the values the native app writes' {
        $src = [IO.File]::ReadAllText("$App\AkariOS.Engine\Catalog\LiteTweaks.cs")
        $want = @([regex]::Matches($src, '(?:Dword|Text)\(@"([^"]+)", "([^"]*)", (?:(\d+)|"([^"]*)")\)') | ForEach-Object { "$($_.Groups[1].Value)|$($_.Groups[2].Value)|$($_.Groups[3].Value)$($_.Groups[4].Value.Replace('\\', '\'))" } | Sort-Object)
        $got = @($loaded.Tweaks | Where-Object { $_.Category -eq 'Lite' } | ForEach-Object { $_.Registry } | Where-Object { $_ -and $_.ContainsKey('Name') } | ForEach-Object { "$($_.Path)|$($_.Name)|$($_.Value)" } | Sort-Object)
        $want.Count | Should BeGreaterThan 100
        ($got -join "`n") | Should Be ($want -join "`n")
    }
    It 'the recommended picks are the preset with the picked browser; a laptop keeps its power plan' {
        (& $ids (Get-AkariLitePreset $p (New-AkariLitePicks 'Desktop'))) -join ',' | Should Be ((& $ids $p) -join ',')
        $h = Get-AkariLitePreset $p (& $pick @{ Browser = 'install-helium' })
        (& $ids $h) -join ',' | Should Be ((& $ids $p) -join ',').Replace('install-google-chrome', 'install-helium')
        (& $ids $p) -contains 'install-google-chrome' | Should Be $true
        (Get-AkariLitePreset $p (New-AkariLitePicks 'Laptop')).Skip -join ',' | Should Be 'power-ultimate-plan'
    }
    It 'Edge goes only when another browser is installed, WebView2 only when asked' {
        $w = & $ids (Get-AkariLitePreset $p (& $pick @{ WebView2 = $true }))
        ([array]::IndexOf($w, 'remove-webview2') - [array]::IndexOf($w, 'remove-edge')) | Should Be 1
        foreach ($b in '', 'install-microsoft-edge') {
            $x = & $ids (Get-AkariLitePreset $p (& $pick @{ Browser = $b; WebView2 = $true }))
            @($x | Where-Object { $_ -in 'remove-edge', 'remove-webview2' }).Count | Should Be 0
        }
    }
    It 'keeping the Xbox apps keeps Gaming Services too, in both setups' {
        $x = & $ids (Get-AkariLitePreset $p (& $pick @{ RemoveXbox = $false }))
        @($x | Where-Object { $_ -match 'xbox|gaming' }).Count | Should Be 0
        $x -contains 'appx/Clipchamp.Clipchamp' | Should Be $true
        $AkariOneClickXbox -contains 'Microsoft.GamingServices' | Should Be $true
    }
    It 'every part off leaves only what the lite script does without asking' {
        $off = New-AkariLitePicks 'Desktop'
        foreach ($k in $AkariLiteParts.Keys) { $off[$k] = $false }
        $off.Browser = ''
        (& $ids (Get-AkariLitePreset $p $off)) -join ',' | Should Be 'install-vcredist,lite-privacy,lite-ads,lite-system,lite-services,lite-tasks'
    }
    It 'asks about every part, in the native app''s words, each question in one group' {
        $qs = @(Get-AkariLiteQuestions '0x02' 'Desktop')
        (@($qs | ForEach-Object { $_.Key }) | Sort-Object) -join ',' | Should Be ((@($AkariLiteParts.Keys) + 'WebView2' | Sort-Object) -join ',')
        (@($AkariLiteGroups | ForEach-Object { $_.Keys }) | Sort-Object) -join ',' | Should Be ((@($qs | ForEach-Object { $_.Key }) | Sort-Object) -join ',')
        foreach ($q in $qs) {
            $q.Options[0].Note | Should Be 'Recommended'
            foreach ($s in @($q.Title) + @($q.Options | ForEach-Object { $_.Label }) + $(if ($q.Key -ne 'Priority') { $q.Text })) { $cs.Contains("`"$s`"") | Should Be $true }
        }
        @($qs | Where-Object { $_.Key -eq 'Priority' })[0].Text | Should Match 'value is 0x02\.'
        @(Get-AkariLiteQuestions '' 'Laptop' | Where-Object { $_.Key -eq 'PowerUltimate' }).Count | Should Be 0
    }
    It 'turns the picked options into picks' {
        $qs = @(Get-AkariLiteQuestions '' 'Laptop')
        $x = ConvertTo-AkariLitePicks $qs @{ BitLocker = 1; WebView2 = 1 } 'install-brave' 'Laptop'
        "$($x.Lite)|$($x.Browser)|$($x.BitLocker)|$($x.WebView2)|$($x.Location)|$($x.PowerUltimate)" | Should Be 'True|install-brave|False|True|True|False'
    }
    It 'says what each setup will do' {
        (Get-AkariLiteSummary (& $pick @{ RemoveOneDrive = $false }) 'Helium') -join '/' | Should Be 'This will:/- Install Helium and remove Microsoft Edge (WebView2 stays)/- Apps: install 7-Zip, remove the lite Store app list, remove Xbox and Game Bar/- Settings: apply the lite privacy, interface, system and cleanup tweaks'
        Get-AkariLiteConfirmText (& $pick @{ Browser = '' }) | Should Match 'No browser is installed; Microsoft Edge and WebView2 stay'
        $s = (Get-AkariStandardSummary (New-AkariOneClickPicks 'Desktop') 'Helium') -join '/'
        $s | Should Be ('This will:/- Install Helium and remove Microsoft Edge/- Apps: remove OneDrive, remove the Store apps, remove the Xbox apps/- Security: apply the AkariOS security settings/' +
            '- Drivers: clean the graphics and audio drivers in Safe Mode/- Windows Update: pause for a year/- Interface: notifications off, IPv4 only, AkariOS theme, AkariOS wallpaper, AkariOS taskbar, animations off')
        (Get-AkariLiteNotes (New-AkariLitePicks 'Laptop')) -join '/' | Should Match 'Edge removed, WebView2 kept\..*the power plan is left as it is'
    }
}

Describe 'One-click Lite''s steps' {
    $AkariLogFile = "$TestDrive\akari.log"
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Trusted', 'Registry', 'Loader', 'State', 'Runner', 'System', 'AppSetup') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $tk = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $AkariServicesRoot = "$tk\Services"
    function Load($name) { Import-AkariTweakFile (Join-Path $Root "Tweaks\OneClick\Lite\$name.ps1") (Join-Path $Root 'Tweaks') }
    function Resolve-AkariRegPath([string]$Path) { if ($Path -match '^HKCU:\\(.*)$' -and $Path -notlike "$tk*") { "$tk\$($Matches[1])" } elseif ($Path -match '^HKLM:\\(.*)$') { "$tk\HKLM\$($Matches[1])" } else { $Path } }
    Mock Set-AkariServiceStart { if ($Name -eq 'Fax') { throw 'kept' } }
    Mock Get-AkariTasks { if ($TaskName -eq 'UsbCeip') { throw 'no such task' }; [pscustomobject]@{ Name = $TaskName } }
    Mock Set-AkariTaskEnabled { }
    Mock Invoke-AkariPowerCfg { }
    Mock Invoke-AkariDism { $script:Dism }
    Mock Get-AkariReservedStorage { $script:Reserved }
    Mock Invoke-AkariRegistryTrusted { }
    Mock Run-Trusted { }
    Mock Start-Process { }
    Mock Get-AkariUserFolder { "$TestDrive\Local" }

    try {
        It 'sets the services this PC has; one Windows keeps is only a warning' {
            foreach ($s in 'DiagTrack', 'Fax', 'MapsBroker') { New-Item "$AkariServicesRoot\$s" -Force | Out-Null }
            (Invoke-AkariTweak (Load 'Services') Apply).Outcome | Should Be 'Applied'
            Assert-MockCalled Set-AkariServiceStart -Exactly 3 -Scope It
            Assert-MockCalled Set-AkariServiceStart -Exactly 1 -Scope It -ParameterFilter { $Name -eq 'MapsBroker' -and $StartType -eq 'Manual' }
            ($LogQueue.ToArray() -join "`n") | Should Match 'Warning: service Fax: kept'
        }
        It 'turns off the tasks this PC has' {
            (Invoke-AkariTweak (Load 'Tasks') Apply).Outcome | Should Be 'Applied'
            Assert-MockCalled Set-AkariTaskEnabled -Exactly 8 -Scope It -ParameterFilter { -not $Enabled }
            Assert-MockCalled Set-AkariTaskEnabled -Exactly 1 -Scope It -ParameterFilter { $TaskPath -eq '\Microsoft\Windows\Autochk\' -and $TaskName -eq 'Proxy' }
        }
        It 'location: the values and the service' {
            New-Item "$AkariServicesRoot\lfsvc" -Force | Out-Null
            (Invoke-AkariTweak (Load 'Location') Apply).Outcome | Should Be 'Applied'
            Get-AkariRegValue 'HKLM:\SYSTEM\Maps' 'AutoUpdateEnabled' | Should Be 0
            Assert-MockCalled Set-AkariServiceStart -Exactly 1 -Scope It -ParameterFilter { $Name -eq 'lfsvc' -and $StartType -eq 'Disabled' }
        }
        Context 'a value Windows refuses an admin' {
            Mock Invoke-AkariRegistry { throw 'denied' }
            It 'is written as TrustedInstaller' {
                (Invoke-AkariTweak (Load 'DefenderSamples') Apply).Outcome | Should Be 'Applied'
                Assert-MockCalled Invoke-AkariRegistryTrusted -Exactly 1 -Scope It
            }
        }
        It 'temporary files: only the user''s Temp, a running .NET app''s libraries kept' {
            foreach ($d in '.net\app', 'a[1]') { [void][IO.Directory]::CreateDirectory("$TestDrive\Local\Temp\$d") }
            [IO.File]::WriteAllText("$TestDrive\Local\keep.txt", 'x'); [IO.File]::WriteAllText("$TestDrive\Local\Temp\b.txt", 'x')
            (Invoke-AkariTweak (Load 'CleanTemp') Apply).Outcome | Should Be 'Applied'
            @([IO.Directory]::GetFileSystemEntries("$TestDrive\Local\Temp") | ForEach-Object { [IO.Path]::GetFileName($_) }) -join ',' | Should Be '.net'
            [IO.File]::Exists("$TestDrive\Local\keep.txt") | Should Be $true
        }
        It 'reserved storage: Skipped while Windows Update uses it, Failed on another error, Already when off' {
            $t = Load 'ReservedStorage'
            $script:Reserved = 'Enabled'; $script:Dism = -2146498187
            $o = Invoke-AkariTweak $t Apply
            "$($o.Outcome)|$($o.Message)" | Should Be 'Skipped|reserved storage is in use by Windows Update; try again after the update finishes'
            $script:Dism = 5; (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Failed'
            $script:Dism = 0; (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Applied'
            $script:Reserved = 'Disabled'; (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Already'
        }
        It 'USB suspend and Disk Cleanup run their tools' {
            (Invoke-AkariTweak (Load 'UsbSuspend') Apply).Outcome | Should Be 'Applied'
            Assert-MockCalled Invoke-AkariPowerCfg -Exactly 2 -Scope It
            (Invoke-AkariTweak (Load 'DiskCleanup') Apply).Outcome | Should Be 'Applied'
            Assert-MockCalled Start-Process -Exactly 1 -Scope It -ParameterFilter { $FilePath -like '*cleanmgr.exe' }
        }
        foreach ($n in @(Get-ChildItem (Join-Path $Root 'Tweaks\OneClick\Lite') -Filter *.ps1 | ForEach-Object { $_.BaseName })) {
            $t = Load $n
            if ($t.Kind -ne 'Toggle') { continue }
            It "$n applies and reverts to the Windows default" {
                (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Applied'
                Get-AkariState $t | Should Be 'Optimized'
                (Invoke-AkariTweak $t Revert).Outcome | Should Be 'Reverted'
                Get-AkariState $t | Should Be 'Default'
            }
        }
    } finally { Remove-Item $tk -Recurse -Force -ErrorAction SilentlyContinue }
}
