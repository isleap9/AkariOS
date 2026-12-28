$Core = Join-Path (Join-Path (Split-Path $PSScriptRoot) 'src') 'Core'

Describe 'Resolve-AkariRegPath' {
    . "$Core\Registry.ps1"

    It 'maps HKCU to the real user hive' {
        $script:AkariUserSid = 'S-1-5-21-1-2-3-1001'
        try {
            Resolve-AkariRegPath 'HKCU:\Software\X' | Should Be 'Registry::HKEY_USERS\S-1-5-21-1-2-3-1001\Software\X'
            Resolve-AkariRegPath 'HKEY_CURRENT_USER\Software\X' | Should Be 'Registry::HKEY_USERS\S-1-5-21-1-2-3-1001\Software\X'
        } finally { $script:AkariUserSid = $null }
    }

    It 'leaves other hives alone' {
        Resolve-AkariRegPath 'HKLM:\SOFTWARE\X' | Should Be 'HKLM:\SOFTWARE\X'
    }
}

Describe 'Key rows and Binary values' {
    . "$Core\Registry.ps1"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    # Apply deletes the whole key (and what is in it); Revert recreates it empty
    $rows = [hashtable[]]@(
        @{ Path = "$k\Gone"; Value = $null; Default = 'Key' }
        @{ Path = $k; Name = 'Bin'; Type = 'Binary'; Value = [byte[]](1, 2, 3); Default = $null }
    )

    try {
        It 'reads Default while the key exists and the value is absent' {
            Set-Reg "$k\Gone" 'Inside' 5
            Get-AkariRegistryState $rows | Should Be 'Default'
        }

        It 'Apply deletes the key with its values and writes the Binary value' {
            Invoke-AkariRegistry $rows Apply
            Test-Path "$k\Gone" | Should Be $false
            (Get-AkariRegValue $k 'Bin') -join ',' | Should Be '1,2,3'
            Get-AkariRegistryState $rows | Should Be 'Optimized'
        }

        It 'Revert recreates the key empty and deletes the Binary value' {
            Invoke-AkariRegistry $rows Revert
            Test-Path "$k\Gone" | Should Be $true
            Get-AkariRegValue "$k\Gone" 'Inside' | Should BeNullOrEmpty
            Get-AkariRegValue $k 'Bin' | Should BeNullOrEmpty
            Get-AkariRegistryState $rows | Should Be 'Default'
        }

        It 'reads Custom for other bytes' {
            Set-Reg $k 'Bin' ([byte[]](9, 9)) 'Binary'
            Remove-Item "$k\Gone" -Recurse -Force
            Get-AkariRegistryState $rows | Should Be 'Custom'
        }

        It 'Apply on a key row that wants the key creates it, without touching what is in it' {
            $make = [hashtable[]]@(@{ Path = "$k\Made"; Value = 'Key'; Default = $null })
            Set-Reg "$k\Made" 'Keep' 1
            Invoke-AkariRegistry $make Apply
            Get-AkariRegValue "$k\Made" 'Keep' | Should Be 1
            Invoke-AkariRegistry $make Revert
            Test-Path "$k\Made" | Should Be $false
        }
    } finally { Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'DWords written as hex literals' {
    . "$Core\Registry.ps1"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $rows = [hashtable[]]@(@{ Path = $k; Name = 'C'; Type = 'DWord'; Value = 0xff191919; Default = 0xffd47800 })
    try {
        It 'reads 0xff191919 back as Optimized after Apply, and the Default after Revert' {
            Invoke-AkariRegistry $rows Apply
            Get-AkariRegValue $k 'C' | Should Be 4279834905
            Get-AkariRegistryState $rows | Should Be 'Optimized'
            Invoke-AkariRegistry $rows Revert
            Get-AkariRegistryState $rows | Should Be 'Default'
        }
    } finally { Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'Literal paths and the (default) value' {
    . "$Core\Registry.ps1"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    # siblings a wildcard '*' would also match
    foreach ($s in 'a', 'b') { Set-Reg "$k\$s\shell\pin" 'Keep' 1 }
    $rows = [hashtable[]]@(
        @{ Path = "$k\*\shell\pin"; Name = '(default)'; Type = 'String'; Value = $null; Default = '{guid}' }
        @{ Path = "$k\*\shell\pin"; Value = $null; Default = 'Key' }
    )

    try {
        It 'treats a key named * literally (HKEY_CLASSES_ROOT\* is "all files")' {
            Invoke-AkariRegistry $rows Revert
            Get-AkariRegValue "$k\*\shell\pin" '(default)' | Should Be '{guid}'
            Get-AkariRegistryState $rows | Should Be 'Default'
            Invoke-AkariRegistry $rows Apply
            Test-Path -LiteralPath "$k\*\shell\pin" | Should Be $false
            Get-AkariRegValue "$k\a\shell\pin" 'Keep' | Should Be 1
            Get-AkariRegValue "$k\b\shell\pin" 'Keep' | Should Be 1
            Get-AkariRegistryState $rows | Should Be 'Optimized'
        }

        It 'sets, reads and removes a key''s (default) value' {
            Set-Reg "$k\d" '(default)' '' 'String'
            Get-AkariRegValue "$k\d" '(default)' | Should Be ''
            Remove-Reg "$k\d" '(default)'
            (Get-Item -LiteralPath (Resolve-AkariRegPath "$k\d")).ValueCount | Should Be 0
            Get-AkariRegValue "$k\d" '(default)' | Should BeNullOrEmpty
        }
    } finally { Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'Set-Reg and Get-AkariRegValue' {
    . "$Core\Registry.ps1"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"

    try {
        It 'round-trips a DWord through the detected user hive' {
            Set-Reg $k 'A' 1
            Get-AkariRegValue $k 'A' | Should Be 1
        }

        It 'keeps DWords above 2^31 unsigned' {
            Set-Reg $k 'Big' 4294967295
            Get-AkariRegValue $k 'Big' | Should Be 4294967295
        }

        It 'returns null for a missing value or key' {
            Get-AkariRegValue $k 'Nope' | Should BeNullOrEmpty
            Get-AkariRegValue "$k\NoKey" 'A' | Should BeNullOrEmpty
        }

        It 'reads an ExpandString expanded, a MultiString item by item and Binary as bytes' {
            Set-Reg $k 'Exp' '%SystemRoot%\x' 'ExpandString'
            Get-AkariRegValue $k 'Exp' | Should Be "$env:SystemRoot\x"
            Set-Reg $k 'Multi' ([string[]]('a', 'b')) 'MultiString'
            (@(Get-AkariRegValue $k 'Multi') -join ',') | Should Be 'a,b'
            Set-Reg $k 'Bin' ([byte[]](1, 2, 255)) 'Binary'
            (@(Get-AkariRegValue $k 'Bin') -join ',') | Should Be '1,2,255'
        }

        It 'tells an existing key from a missing one' {
            Get-AkariRegKey $k | Should Be 'Key'
            Get-AkariRegKey "$k\NoKey" | Should BeNullOrEmpty
            Get-AkariRegKey 'HKLM:\SOFTWARE' | Should Be 'Key'
        }

        # the provider takes ~0.4 s per read under HKLM:\SOFTWARE\Classes: HKLM and HKCU reads go through .NET
        It 'reads HKLM and HKCU without the registry provider' {
            Mock Get-ItemProperty { throw 'provider' }
            Mock Test-Path { throw 'provider' }
            Get-AkariRegValue $k 'A' | Should Be 1
            Get-AkariRegValue 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion' 'CurrentBuild' | Should Not BeNullOrEmpty
            Get-AkariRegValue 'Registry::HKEY_LOCAL_MACHINE\SOFTWARE\Classes\NoSuchAkariKey' 'x' | Should BeNullOrEmpty
            Get-AkariRegKey 'HKLM:\SOFTWARE\Classes\*' | Should Be 'Key'
            Assert-MockCalled Get-ItemProperty -Times 0 -Exactly
            Assert-MockCalled Test-Path -Times 0 -Exactly
        }
    } finally { Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'Split-AkariRegPath' {
    . "$Core\Registry.ps1"
    $s = { param($p) $r = Split-AkariRegPath $p; if ($r) { "$($r.Hive)|$($r.Sub)" } else { 'none' } }

    It 'splits provider paths into a hive and a subkey' {
        & $s 'HKLM:\SOFTWARE\Classes\*\shell' | Should Be 'LocalMachine|SOFTWARE\Classes\*\shell'
        & $s 'Registry::HKEY_USERS\S-1-5-21\Software\X\' | Should Be 'Users|S-1-5-21\Software\X'
        & $s 'Registry::HKLM\SYSTEM' | Should Be 'LocalMachine|SYSTEM'
        & $s 'Registry::HKEY_CLASSES_ROOT' | Should Be 'ClassesRoot|'
        & $s 'hklm:\software' | Should Be 'LocalMachine|software'
    }

    It 'leaves other forms to the provider' {
        & $s 'HKLM\SOFTWARE' | Should Be 'none'
        & $s 'HKCU:\Software' | Should Be 'none'
        & $s 'Registry::HKEY_NOPE\X' | Should Be 'none'
        & $s 'C:\Windows' | Should Be 'none'
    }
}

Describe 'Registry entries: State, Apply, Revert' {
    . "$Core\Registry.ps1"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $e = @(
        @{ Path = $k; Name = 'A'; Type = 'DWord'; Value = 0; Default = 1 }
        @{ Path = $k; Name = 'B'; Type = 'DWord'; Value = 0; Default = $null }
    )

    try {
        It 'is Custom while a value with a real Default is missing' {
            Get-AkariRegistryState $e | Should Be 'Custom'
        }

        It 'is Default when values match stock Windows (absent counts for a null Default)' {
            Set-Reg $k 'A' 1
            Get-AkariRegistryState $e | Should Be 'Default'
        }

        It 'is Optimized after Apply' {
            Invoke-AkariRegistry $e Apply
            Get-AkariRegistryState $e | Should Be 'Optimized'
        }

        It 'is Custom after a hand edit' {
            Set-Reg $k 'A' 7
            Get-AkariRegistryState $e | Should Be 'Custom'
        }

        It 'Revert restores Defaults and deletes values Windows does not set' {
            Invoke-AkariRegistry $e Revert
            Get-AkariRegistryState $e | Should Be 'Default'
            Get-AkariRegValue $k 'A' | Should Be 1
            Get-AkariRegValue $k 'B' | Should BeNullOrEmpty
        }

        It 'picks the per-OS Default for this build' {
            $win11 = [Environment]::OSVersion.Version.Build -ge 22000
            $os = @(@{ Path = $k; Name = 'C'; Type = 'DWord'; Value = 0; Default = @{ Win10 = 10; Win11 = 11 } })
            Invoke-AkariRegistry $os Revert
            Get-AkariRegValue $k 'C' | Should Be $(if ($win11) { 11 } else { 10 })
        }
    } finally { Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'DWord 0xFFFFFFFF' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Registry', 'Loader', 'State', 'Runner') { . "$Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"

    try {
        It 'writes DWord 0xFFFFFFFF' {
            { Set-Reg $k 'V' 4294967295 'DWord' } | Should Not Throw
            $raw = (Get-Item $k).GetValue('V')
            [BitConverter]::ToUInt32([BitConverter]::GetBytes([int]$raw), 0) | Should Be 4294967295
        }

        It 'reads a 0xFFFFFFFF Choice as Optimized' {
            $c = ConvertTo-AkariTweak @{ Id = 'max'; Name = 'Max'; Kind = 'Choice'; Recommended = 4294967295; Default = 3670016
                Registry = @{ Path = $k; Name = 'M'; Type = 'DWord' }; Choices = @(@{ Value = 3670016 }, @{ Value = 4294967295 }) } 'x' $false
            (Invoke-AkariTweak $c Apply).Outcome | Should Be 'Applied'
            Get-AkariState $c | Should Be 'Optimized'
        }
    } finally { Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'Real tweak files' {
    foreach ($f in 'Registry', 'Loader') { . "$Core\$f.ps1" }
    $root = Join-Path (Join-Path (Split-Path $PSScriptRoot) 'src') 'Tweaks'

    It 'loads SvcHostSplitThreshold as a Choice' {
        $t = Import-AkariTweakFile "$root\Advanced\Tuning\SvcHostSplitThreshold.ps1" $root
        $t.Kind | Should Be 'Choice'
        $t.Recommended | Should Be 4294967295
    }
}

Describe 'Test-AkariRegMatch' {
    . "$Core\Registry.ps1"
    function Test-Arg($a, $b) { Test-AkariRegMatch $a $b }

    It 'matches a hex literal passed as an argument' {
        Test-Arg 0x28 40 | Should Be $true
    }

    It 'matches multi-string values item by item' {
        Test-AkariRegMatch @('a', 'b') @('a', 'b') | Should Be $true
        Test-AkariRegMatch @('a', 'b') @('a') | Should Be $false
    }
}

Describe 'Rows that own part of a value' {
    . "$Core\Registry.ps1"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $swap = @{ Path = $k; Name = 'Dx'; Type = 'String'; Entry = 'SwapEffectUpgradeEnable'; Value = '1'; Default = $null }
    $vrr = @{ Path = $k; Name = 'Dx'; Type = 'String'; Entry = 'VRROptimizeEnable'; Value = '0'; Default = $null }
    $mask = @{ Path = $k; Name = 'Mask'; Type = 'Binary'; Mask = '0e,0c,04,00'; Value = [byte[]](0x90, 0x12, 0x03, 0x80); Default = [byte[]](0x9e, 0x1e, 0x07, 0x80) }

    It 'parses, sets and removes entries, keeping the others in order (pure)' {
        Get-AkariEntryValue 'A=1; b = 2 ;' 'B' | Should Be '2'
        Get-AkariEntryValue 'A=1;' 'C' | Should Be $null
        Set-AkariEntryValue 'A=1;B=2;' 'a' 5 | Should Be 'A=5;B=2;'
        Set-AkariEntryValue 'A=1;' 'C' '0' | Should Be 'A=1;C=0;'
        Set-AkariEntryValue 'A=1;B=2;' 'A' $null | Should Be 'B=2;'
        Set-AkariEntryValue 'A=1;' 'A' $null | Should Be $null
        Set-AkariEntryValue '' 'A' '1' | Should Be 'A=1;'
    }

    It 'merges and masks bits (pure)' {
        (Merge-AkariMaskBytes ([byte[]](0xff, 0x00)) ([byte[]](0x00, 0xff)) '0f,0f') -join ',' | Should Be '240,15'
        (Get-AkariMaskedBytes ([byte[]](0xff)) '0f,01') -join ',' | Should Be '15,0'
    }

    try {
        It 'Apply sets only its entry; Revert removes only it' {
            Set-Reg $k 'Dx' 'AutoHDREnable=1;' 'String'
            Invoke-AkariRegistry @($swap) 'Apply'
            Invoke-AkariRegistry @($vrr) 'Apply'
            Get-AkariRegValue $k 'Dx' | Should Be 'AutoHDREnable=1;SwapEffectUpgradeEnable=1;VRROptimizeEnable=0;'
            Get-AkariRegistryState @($swap) | Should Be 'Optimized'
            Invoke-AkariRegistry @($swap) 'Revert'
            Get-AkariRegValue $k 'Dx' | Should Be 'AutoHDREnable=1;VRROptimizeEnable=0;'
            Get-AkariRegistryState @($swap) | Should Be 'Default'
            Get-AkariRegistryState @($vrr) | Should Be 'Optimized'
        }

        It 'reads another text of its entry as Custom, and deletes the value with its last entry' {
            Set-Reg $k 'Dx' 'SwapEffectUpgradeEnable=0;' 'String'
            Get-AkariRegistryState @($swap) | Should Be 'Custom'
            Invoke-AkariRegistry @($swap) 'Revert'
            Get-AkariRegValue $k 'Dx' | Should Be $null
        }

        It 'Apply and Revert of a Mask row move only its bits' {
            Set-Reg $k 'Mask' ([byte[]](0xff, 0xff, 0xff, 0xff)) 'Binary'
            Get-AkariRegistryState @($mask) | Should Be 'Default'
            Invoke-AkariRegistry @($mask) 'Apply'
            (Get-AkariRegValue $k 'Mask') -join ',' | Should Be '241,243,251,255'
            Get-AkariRegistryState @($mask) | Should Be 'Optimized'
            Invoke-AkariRegistry @($mask) 'Revert'
            (Get-AkariRegValue $k 'Mask') -join ',' | Should Be '255,255,255,255'
        }

        It 'a missing Mask value starts from Default' {
            Remove-Reg $k 'Mask'
            Invoke-AkariRegistry @($mask) 'Apply'
            (Get-AkariRegValue $k 'Mask') -join ',' | Should Be '144,18,3,128'
        }
    } finally { Remove-Item -LiteralPath $k -Recurse -Force -ErrorAction SilentlyContinue }
}

Describe 'Rows Windows denies reading' {
    . "$Core\Registry.ps1"
    $script:origUse = (Get-Command Use-AkariRegKey).ScriptBlock
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    $rows = [hashtable[]]@(
        @{ Path = $k; Name = 'A'; Type = 'DWord'; Value = 1; Default = 0 }
        @{ Path = "$k\Secret"; Name = 'B'; Type = 'DWord'; Value = 1; Default = 0 }
    )
    try {
        It 'leaves out a row whose key is denied; all denied is Unknown' {
            $script:denyAll = $false
            Set-Reg $k 'A' 1 'DWord'
            Mock Use-AkariRegKey {
                param($Parts, $Read)
                if ($script:denyAll -or $Parts.Sub -like '*\Secret') { throw [System.Security.SecurityException]::new('Access is denied') }
                & $script:origUse $Parts $Read
            }
            Get-AkariRegistryState $rows | Should Be 'Optimized'
            Remove-Reg $k 'A'
            $script:denyAll = $true
            Get-AkariRegistryState $rows | Should Be 'Unknown'
        }
    } finally { $script:denyAll = $false; Remove-Item -LiteralPath $k -Recurse -Force -ErrorAction SilentlyContinue }
}
