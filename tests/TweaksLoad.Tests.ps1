$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'
$Fixtures = Join-Path $PSScriptRoot 'Fixtures\Tweaks'

# the Tweaks' text as the cache writes it: two loads giving the same text loaded the same Tweaks
function Get-TestLoadText($Loaded) {
    Add-AkariTweaksCacheWriter
    [Akari.TweaksCacheWriter]::Build('test', $AkariTweaksCacheVersion, [string[]]$AkariTweakFields, $Loaded.Tweaks, $Loaded.Groups, $Loaded.Problems, $Loaded.Ported)
}

Describe 'The Tweaks cache (Get-AkariTweaks with $AkariTweaksCache)' {
    . "$Core\Loader.ps1"
    Copy-Item $Fixtures "$TestDrive\Tweaks" -Recurse
    $tree = "$TestDrive\Tweaks"
    $AkariTweaksCache = "$TestDrive\cache\tweaks-cache.ps1"
    Mock Test-AkariElevated { $false }

    It 'writes the cache, and a load from it is the same as a fresh load' {
        $fresh = Import-AkariTweakTree (Resolve-Path $tree).ProviderPath
        $first = Get-AkariTweaks $tree
        Test-Path $AkariTweaksCache | Should Be $true
        $cached = Get-AkariTweaks $tree
        (Get-TestLoadText $cached) | Should Be (Get-TestLoadText $fresh)
        (Get-TestLoadText $first) | Should Be (Get-TestLoadText $fresh)
        $cached.Problems.GetType().Name | Should Be 'List`1'
    }

    It 'reads the cache back while nothing changed (its text is what runs)' {
        $key = Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath
        $text = [IO.File]::ReadAllText($AkariTweaksCache)
        $text.StartsWith("# $key") | Should Be $true
        # a mark only the cache has: seen in the result = read from the cache
        $id = @((Get-AkariTweaks $tree).Tweaks)[0].Id
        try {
            [IO.File]::WriteAllText($AkariTweaksCache, $text.Replace("'Id'='$id'", "'Id'='$id-cached'"), [Text.UTF8Encoding]::new($true))
            @((Get-AkariTweaks $tree).Tweaks | Where-Object Id -eq "$id-cached").Count | Should Be 1
        } finally { [IO.File]::WriteAllText($AkariTweaksCache, $text, [Text.UTF8Encoding]::new($true)) }
    }

    It 'keys on content, not write times' {
        $f = @(Get-ChildItem $tree -Recurse -Filter *.ps1)[0].FullName
        $before = Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath
        (Get-Item $f).LastWriteTimeUtc = [DateTime]::UtcNow.AddMinutes(5)
        Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath | Should Be $before
        Read-AkariTweaksCache $AkariTweaksCache $before | Should Not BeNullOrEmpty
    }

    It 'loads again when a file changes, is added or removed' {
        $f = @(Get-ChildItem $tree -Recurse -Filter *.ps1 | Where-Object { $_.Name -eq 'GoodAction.ps1' })[0].FullName
        $before = Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath
        Add-Content $f '# changed'
        $changed = Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath
        $changed | Should Not Be $before
        Set-Content "$tree\added.txt" 'x'
        $added = Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath
        $added | Should Not Be $changed
        Remove-Item "$tree\added.txt"
        Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath | Should Be $changed
        # the stale cache (the '-cached' mark) is not used, and is written again
        @((Get-AkariTweaks $tree).Tweaks | Where-Object { $_.Id -like '*-cached' }).Count | Should Be 0
        [IO.File]::ReadAllText($AkariTweaksCache).StartsWith("# $changed") | Should Be $true
        (Read-AkariTweaksFileHashes $AkariTweaksCache $changed).Count | Should BeGreaterThan 0
    }

    It 'never runs a cache another key wrote' {
        Read-AkariTweaksCache $AkariTweaksCache 'another-key' | Should BeNullOrEmpty
    }

    It 'elevated, never runs a cache the user owns' {
        $key = Get-AkariTweaksKey (Resolve-Path $tree).ProviderPath
        $acl = [IO.File]::GetAccessControl($AkariTweaksCache)
        $acl.SetOwner([Security.Principal.WindowsIdentity]::GetCurrent().User)
        [IO.File]::SetAccessControl($AkariTweaksCache, $acl)
        Read-AkariTweaksCache $AkariTweaksCache $key | Should Not BeNullOrEmpty
        Mock Test-AkariElevated { $true }
        Read-AkariTweaksCache $AkariTweaksCache $key | Should BeNullOrEmpty
    }

    It 'writes no cache when $AkariTweaksCache is unset' {
        $AkariTweaksCache = $null
        @((Get-AkariTweaks $tree).Tweaks).Count | Should BeGreaterThan 0
    }

    It 'writes a value as source that makes it again' {
        Add-AkariTweaksCacheWriter
        $h = @{ b = [string[]]@('x', "it's"); a = [byte[]](1, 2); c = { 'q' # note
}; d = [string][char]0x2019; e = [uint32]4294967295 }
        $v = & ([scriptblock]::Create([Akari.TweaksCacheWriter]::Literal($h)))
        $v.b.GetType().Name | Should Be 'String[]'
        $v.b[1] | Should Be "it's"
        $v.a.GetType().Name | Should Be 'Byte[]'
        & $v.c | Should Be 'q'
        $v.d | Should Be ([string][char]0x2019)
        $v.e | Should Be ([uint32]4294967295)
    }
}

Describe 'The incremental Tweaks cache' {
    . "$Core\Loader.ps1"
    $dir = "$TestDrive\Inc"
    Copy-Item $Fixtures "$dir\Tweaks" -Recurse
    $incTree = "$dir\Tweaks"
    $AkariTweaksCache = "$dir\cache\tweaks-cache.ps1"
    Mock Test-AkariElevated { $false }
    $marker = "$dir\ran.txt"
    $forceFile = "$dir\Tweaks\Optimize\Gaming\Counted.ps1"
    $body = "Set-Content '$($marker.Replace("'", "''"))' 'ran'`n@{ Id = 'counted'; Name = 'Counted'; Description = 'A test.'; Section = 'Optimize'; Category = 'Gaming'; Risk = 'Safe'; Registry = @{ Path = 'HKCU:\Software\AkariTest\x'; Name = 'v'; Type = 'DWord'; Value = 1; Default = `$null } }"

    It 'only reads the files whose content changed, reusing the rest' {
        Set-Content $forceFile $body
        Remove-Item $marker -ErrorAction SilentlyContinue
        $r1 = Get-AkariTweaks $incTree
        Test-Path $marker | Should Be $true
        Test-Path "$AkariTweaksCache.hashes" | Should Be $true
        ($r1.Tweaks | Where-Object Id -eq 'counted').Registry[0].Value | Should Be 1
        # a full hit runs nothing
        Remove-Item $marker
        $r2 = Get-AkariTweaks $incTree
        Test-Path $marker | Should Be $false
        ($r2.Tweaks | Where-Object Id -eq 'counted').Registry[0].Value | Should Be 1
        # another file changes: the counted file is reused, not run again, and the result equals a fresh load
        Add-Content "$dir\Tweaks\Optimize\Gaming\GoodAction.ps1" '# changed'
        $r3 = Get-AkariTweaks $incTree
        Test-Path $marker | Should Be $false
        ($r3.Tweaks | Where-Object Id -eq 'counted').Registry[0].Value | Should Be 1
        $fresh = Import-AkariTweakTree (Resolve-Path $incTree).ProviderPath
        (Get-TestLoadText $r3) | Should Be (Get-TestLoadText $fresh)
        # the counted file itself changes: only it runs again
        Set-Content $forceFile $body.Replace('Value = 1', 'Value = 2')
        Remove-Item $marker -ErrorAction SilentlyContinue
        $r4 = Get-AkariTweaks $incTree
        Test-Path $marker | Should Be $true
        ($r4.Tweaks | Where-Object Id -eq 'counted').Registry[0].Value | Should Be 2
        (Read-AkariTweaksFileHashes $AkariTweaksCache (Get-AkariTweaksKey (Resolve-Path $incTree).ProviderPath)).Count | Should BeGreaterThan 0
    }

    It 'reads the tree again when the hashes file is missing or stale, and writes both again' {
        Remove-Item "$AkariTweaksCache.hashes"
        Add-Content $forceFile '# changed'
        $r = Get-AkariTweaks $incTree
        @($r.Tweaks).Count | Should BeGreaterThan 0
        Test-Path "$AkariTweaksCache.hashes" | Should Be $true
        $key = Get-AkariTweaksKey (Resolve-Path $incTree).ProviderPath
        Set-Content "$AkariTweaksCache.hashes" "# another-key`n"
        Add-Content $forceFile '# changed again'
        $r = Get-AkariTweaks $incTree
        @($r.Tweaks).Count | Should BeGreaterThan 0
        (Read-AkariTweaksFileHashes $AkariTweaksCache (Get-AkariTweaksKey (Resolve-Path $incTree).ProviderPath)).Count | Should BeGreaterThan 0
    }
}

Describe 'The background load (Start- / Receive-AkariTweaksLoad)' {
    . "$Core\Log.ps1"
    . "$Core\Loader.ps1"
    $AkariLogFile = "$TestDrive\akari.log"
    $AkariTweaksCache = "$TestDrive\tweaks-cache.ps1"

    It 'frees a script block from the runspace that made it' {
        $rs = [runspacefactory]::CreateRunspace(); $rs.Open()
        $ps = [powershell]::Create(); $ps.Runspace = $rs
        [void]$ps.AddScript({ $probe = 'there'; [pscustomobject]@{ Detect = { $probe }; Actions = @(@{ Block = { $probe } }); Map = @{ Run = { $probe } } } })
        $made = $ps.Invoke()[0]
        $ps.Dispose(); $rs.Dispose()
        $probe = 'here'
        Reset-AkariBlockBinding $made
        & $made.Detect | Should Be 'here'
        & $made.Actions[0].Block | Should Be 'here'
        & $made.Map.Run | Should Be 'here'
    }

    It 'frees them in the runspace that made them too: they bind where they first run' {
        $rs = [runspacefactory]::CreateRunspace(); $rs.Open()
        $rs.SessionStateProxy.SetVariable('ResetCode', ${function:Reset-AkariBlockBinding}.ToString())
        $ps = [powershell]::Create(); $ps.Runspace = $rs
        [void]$ps.AddScript({
            $probe = 'there'
            ${function:Reset-AkariBlockBinding} = [scriptblock]::Create($ResetCode)
            $o = [pscustomobject]@{ Detect = { $probe } }
            Reset-AkariBlockBinding $o
            $o
        })
        $made = $ps.Invoke()[0]
        $ps.Dispose(); $rs.Dispose()
        $probe = 'here'
        & $made.Detect | Should Be 'here'
    }

    It 'loads the real Tweaks, Legacy and the Catalogue in a runspace, and writes the cache' {
        $job = Start-AkariTweaksLoad $Root
        $r = Receive-AkariTweaksLoad $job
        Wait-AkariTweaksLoad $job
        $job.Disposed | Should Be $true
        $r | Should Not BeNullOrEmpty
        @($r.All).Count | Should BeGreaterThan 300
        @($r.All | Where-Object Legacy).Count | Should BeGreaterThan 0
        @($r.Loaded.Tweaks).Count | Should BeGreaterThan 300
        $r.Catalogue.Tweaks | Should Not BeNullOrEmpty
        Test-Path $AkariTweaksCache | Should Be $true
    }

    It 'gives $null when the load failed' {
        Receive-AkariTweaksLoad $null | Should BeNullOrEmpty
    }
}
