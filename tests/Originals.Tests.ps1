$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'

# A Tweak's values before AkariOS first changed them (Core\Originals.ps1, the native OriginalsStore): kept on the first
# Applied / Reverted only, never overwritten, put back exactly by Undo, then forgotten; "What it changes" reads them.
# Rows under a test key, files under TestDrive:
Describe 'Originals and Tweak details' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Registry', 'Loader', 'State', 'Runner', 'System', 'History') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $AkariTestKey = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $AkariExpectedPath = "$TestDrive\expected.json"
    $AkariOriginalsPath = "$TestDrive\originals.json"
    function Restart-AkariExplorer { }
    $rows = @(
        @{ Path = $AkariTestKey; Name = 'Dw'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = $AkariTestKey; Name = 'Str'; Type = 'String'; Value = 'on'; Default = $null }
        @{ Path = $AkariTestKey; Name = 'Bin'; Type = 'Binary'; Value = [byte[]](1, 2); Default = $null }
    )
    $tog = ConvertTo-AkariTweak @{ Id = 'orig-tog'; Name = 'Rows'; Registry = $rows } 'x' $false
    $code = ConvertTo-AkariTweak @{ Id = 'orig-code'; Name = 'Code'; Apply = { }; Revert = { } } 'x' $false
    $after = ConvertTo-AkariTweak @{ Id = 'orig-after'; Name = 'After'; Registry = @(@{ Path = $AkariTestKey; Name = 'Af'; Type = 'DWord'; Value = 1; Default = $null }); After = { } } 'x' $false
    $entry = ConvertTo-AkariTweak @{ Id = 'orig-entry'; Name = 'Entry'; Registry = @(@{ Path = $AkariTestKey; Name = 'Dx'; Type = 'String'; Entry = 'SwapEffectUpgradeEnable'; Value = '1'; Default = $null }) } 'x' $false

    try {
        It 'keeps the values on the first change only, never overwritten' {
            Set-Reg $AkariTestKey 'Dw' 7 'DWord'
            Set-Reg $AkariTestKey 'Str' 'mine' 'String'
            (Invoke-AkariTweak $tog 'Apply').Outcome | Should Be 'Applied'
            $o = Get-AkariOriginal 'orig-tog'
            @($o.Rows).Count | Should Be 3
            (@($o.Rows | Where-Object { $_.Name -eq 'Dw' })[0]).Data | Should Be 7
            (@($o.Rows | Where-Object { $_.Name -eq 'Bin' })[0]).Exists | Should Be $false
            (Invoke-AkariTweak $tog 'Revert').Outcome | Should Be 'Reverted'
            (Invoke-AkariTweak $tog 'Apply').Outcome | Should Be 'Applied'
            (@((Get-AkariOriginal 'orig-tog').Rows | Where-Object { $_.Name -eq 'Str' })[0]).Data | Should Be 'mine'
        }

        It 'keeps nothing for a Tweak with code, an Already, or without a path' {
            [void](Invoke-AkariTweak $code 'Apply')
            [void](Invoke-AkariTweak $after 'Apply')
            Get-AkariOriginal 'orig-code' | Should Be $null
            Get-AkariOriginal 'orig-after' | Should Be $null
            $AkariOriginalsPath = $null
            Get-AkariOriginalRows $tog | Should Not Be $null
            Get-AkariOriginal 'orig-tog' | Should Be $null
        }

        It 'details: now, optimized, Windows default and before, with Undo while they differ' {
            $d = Get-AkariTweakDetails $tog
            $d.Note | Should Be ''
            $dw = @($d.Rows | Where-Object { $_.Name -eq 'Dw' })[0]
            "$($dw.Now)|$($dw.Applied)|$($dw.Default)|$($dw.Before)" | Should Be '0|0|1|7'
            $bin = @($d.Rows | Where-Object { $_.Name -eq 'Bin' })[0]
            "$($bin.Now)|$($bin.Before)" | Should Be '01 02|Not set'
            $d.UndoWhen | Should Not Be $null
            (Get-AkariTweakDetails $code).Note | Should Be $AkariDetailsAllCode
            (Get-AkariTweakDetails $after).Note | Should Be $AkariDetailsSomeCode
        }

        It 'Undo puts back the exact values, then forgets them' {
            Invoke-AkariOriginalUndo 'orig-tog'
            Get-AkariRegValue $AkariTestKey 'Dw' | Should Be 7
            Get-AkariRegValue $AkariTestKey 'Str' | Should Be 'mine'
            Get-AkariRegValue $AkariTestKey 'Bin' | Should Be $null
            Get-AkariOriginal 'orig-tog' | Should Be $null
            { Invoke-AkariOriginalUndo 'orig-tog' } | Should Throw
        }

        It 'an Entry row keeps and puts back its own entry only' {
            Set-Reg $AkariTestKey 'Dx' 'VRROptimizeEnable=0;SwapEffectUpgradeEnable=0;' 'String'
            (Invoke-AkariTweak $entry 'Apply').Outcome | Should Be 'Applied'
            (Get-AkariTweakDetails $entry).Rows[0].Name | Should Be "Dx $([char]0x203A) SwapEffectUpgradeEnable"
            Set-Reg $AkariTestKey 'Dx' 'VRROptimizeEnable=1;SwapEffectUpgradeEnable=1;' 'String'
            Invoke-AkariOriginalUndo 'orig-entry'
            Get-AkariRegValue $AkariTestKey 'Dx' | Should Be 'VRROptimizeEnable=1;SwapEffectUpgradeEnable=0;'
        }

        It 'sets a file it cannot read aside, never overwriting it' {
            [IO.File]::WriteAllText($AkariOriginalsPath, '{ broken')
            Get-AkariOriginal 'x' | Should Be $null
            Test-Path "$AkariOriginalsPath.bad" | Should Be $true
        }

        It 'formats values as people read them' {
            Format-AkariRegText $null 'DWord' | Should Be 'Not set'
            Format-AkariRegText 4294967295 'DWord' | Should Be '4294967295 (0xFFFFFFFF)'
            Format-AkariRegText (-1) 'DWord' | Should Be '4294967295 (0xFFFFFFFF)'
            Format-AkariRegText 26 'DWord' | Should Be '26'
            Format-AkariRegText '' 'String' | Should Be '(empty)'
            Format-AkariRegText ([string[]]('a', 'b')) 'MultiString' | Should Be 'a, b'
            Format-AkariRegText ([byte[]](1..20)) 'Binary' | Should Match '^01 02 .* 10 .*\(20 bytes\)$'
        }
    } finally {
        Remove-Item -LiteralPath $AkariTestKey -Recurse -Force -ErrorAction SilentlyContinue
    }
}
