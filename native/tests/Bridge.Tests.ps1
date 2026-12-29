# Pester 3.4 tests for native/bridge/Bridge.ps1: protocol, catalog count and state reads.
$script:Here = Split-Path -Parent $PSScriptRoot
$script:Bridge = Join-Path $script:Here 'bridge\Bridge.ps1'
$script:Root = [IO.Path]::GetFullPath((Join-Path $script:Here '..\src'))

function Start-BridgeProcess([string]$ExtraArgs = '') {
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = 'powershell.exe'
    $psi.Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File `"$($script:Bridge)`" -Root `"$($script:Root)`" -NoCache -NoInstanceCheck $ExtraArgs"
    $psi.UseShellExecute = $false
    $psi.RedirectStandardInput = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.CreateNoWindow = $true
    $proc = New-Object System.Diagnostics.Process
    $proc.StartInfo = $psi
    [void]$proc.Start()
    $proc
}

function Send-BridgeCommand([System.Diagnostics.Process]$Process, [string]$Json) {
    $Process.StandardInput.WriteLine($Json)
    $Process.StandardInput.Flush()
    while ($true) {
        $line = $Process.StandardOutput.ReadLine()
        if ($null -eq $line) {
            $err = $Process.StandardError.ReadToEnd()
            throw "Bridge closed stdout. stderr: $err"
        }
        if ($line.StartsWith('@@AKARI@@')) {
            return ($line.Substring(9) | ConvertFrom-Json)
        }
    }
}

function Send-BridgeCommandWithLogs([System.Diagnostics.Process]$Process, [string]$Json) {
    $Process.StandardInput.WriteLine($Json)
    $Process.StandardInput.Flush()
    $logs = New-Object System.Collections.Generic.List[string]
    while ($true) {
        $line = $Process.StandardOutput.ReadLine()
        if ($null -eq $line) {
            $err = $Process.StandardError.ReadToEnd()
            throw "Bridge closed stdout. stderr: $err"
        }
        if ($line.StartsWith('@@AKARI@@')) {
            return @{ Response = ($line.Substring(9) | ConvertFrom-Json); Logs = $logs.ToArray() }
        }
        $logs.Add($line)
    }
}

function Stop-BridgeProcess([System.Diagnostics.Process]$Process) {
    if ($Process -and -not $Process.HasExited) {
        try { $Process.StandardInput.Close() } catch { }
        if (-not $Process.WaitForExit(3000)) { try { $Process.Kill() } catch { } }
    }
}

Describe 'AkariOS bridge: catalog and state only' {
    BeforeAll {
        $script:Proc = Start-BridgeProcess
    }
    AfterAll {
        if ($script:Proc -and -not $script:Proc.HasExited) {
            try { $script:Proc.StandardInput.Close() } catch { }
            if (-not $script:Proc.WaitForExit(3000)) { try { $script:Proc.Kill() } catch { } }
        }
    }

    It 'answers ping' {
        $r = Send-BridgeCommand $script:Proc '{"id":1,"cmd":"ping"}'
        $r.ok | Should Be $true
        $r.data | Should Be 'pong'
    }

    It 'returns the catalog with the same count as Akari.ps1 -List plus legacy entries' {
        $r = Send-BridgeCommand $script:Proc '{"id":2,"cmd":"catalog"}'
        $r.ok | Should Be $true
        $r.data.version | Should Not BeNullOrEmpty
        $r.data.count | Should Be ($r.data.oneFileCount + $r.data.legacyCount)
        @($r.data.tweaks).Count | Should Be $r.data.count
        $r.data.legacyCount | Should BeGreaterThan 0
        $r.data.catalogueCount | Should BeGreaterThan 0

        $code = @"
`$Root = '$($script:Root)'
`$AkariTweaksCache = `$null
`$Core = Join-Path `$Root 'Core'
. (Join-Path `$Core 'Registry.ps1')
. (Join-Path `$Core 'Loader.ps1')
. (Join-Path `$Core 'Legacy.ps1')
`$l = Get-AkariTweaks (Join-Path `$Root 'Tweaks')
`$legacy = @(Import-AkariLegacyTweaks (Join-Path `$Root 'Tweaks'))
[ordered]@{ oneFile = @(`$l.Tweaks).Count; legacy = `$legacy.Count } | ConvertTo-Json -Compress
"@
        $raw = & powershell.exe -NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -Command $code
        $expected = ($raw -join "`n") | ConvertFrom-Json
        $r.data.oneFileCount | Should Be ([int]$expected.oneFile)
        $r.data.legacyCount | Should Be ([int]$expected.legacy)
        $r.data.count | Should Be ([int]$expected.oneFile + [int]$expected.legacy)
        $r.data.tweaks | Where-Object { $_.legacy } | Measure-Object | Select-Object -ExpandProperty Count | Should Be ([int]$expected.legacy)
    }

    It 'returns live system info for the dashboard' {
        $r = Send-BridgeCommand $script:Proc '{"id":6,"cmd":"system"}'
        $r.ok | Should Be $true
        $r.data.os | Should Not BeNullOrEmpty
        $r.data.cores | Should BeGreaterThan 0
        $r.data.threads | Should BeGreaterThan 0
        $r.data.ramTotalGb | Should BeGreaterThan 0
        $r.data.diskPercent | Should BeGreaterThan 0
        $r.data.processes | Should BeGreaterThan 0
    }

    It 'returns states for requested Tweak ids' {
        $r = Send-BridgeCommand $script:Proc '{"id":3,"cmd":"state","ids":["gaming-game-mode","display-mpo-off"]}'
        $r.ok | Should Be $true
        @($r.data).Count | Should Be 2
        foreach ($item in @($r.data)) {
            $item.id | Should Not BeNullOrEmpty
            $item.state | Should BeOfType [string]
            (@('Optimized', 'Default', 'Custom', 'Unknown') -contains $item.state) | Should Be $true
        }
    }

    It 'rejects unknown Tweak ids' {
        $r = Send-BridgeCommand $script:Proc '{"id":4,"cmd":"state","ids":["not-a-real-tweak-id"]}'
        $r.ok | Should Be $false
        $r.error | Should Match "unknown Tweak id"
    }

    It 'rejects unknown commands' {
        $r = Send-BridgeCommand $script:Proc '{"id":5,"cmd":"bogus","ids":["gaming-game-mode"]}'
        $r.ok | Should Be $false
        $r.error | Should Match "unknown command"
    }
}

Describe 'AkariOS bridge: apply and revert a Toggle' {
    BeforeAll {
        $script:Fixture = Join-Path $PSScriptRoot 'Fixtures\Tweaks'
        $script:TestKey = "HKCU:\Software\AkariTest\BridgeTest-$([guid]::NewGuid().ToString('N'))"
        New-Item -Path $script:TestKey -Force | Out-Null
        Set-ItemProperty -Path $script:TestKey -Name 'Value' -Type DWord -Value 0
        $env:AKARI_BRIDGE_TEST_KEY = $script:TestKey
        $script:TempDir = Join-Path $env:TEMP "AkariBridgeTest-$([guid]::NewGuid().ToString('N'))"
        New-Item -ItemType Directory -Path $script:TempDir -Force | Out-Null
        $script:Extra = "-TweaksRoot `"$($script:Fixture)`" -StateDir `"$($script:TempDir)`""
        $script:ApplyProc = Start-BridgeProcess $script:Extra
    }
    AfterAll {
        Stop-BridgeProcess $script:ApplyProc
        if ($script:TestKey -and (Test-Path $script:TestKey)) { Remove-Item -Path $script:TestKey -Recurse -Force }
        if ($script:TempDir -and (Test-Path $script:TempDir)) { Remove-Item -Path $script:TempDir -Recurse -Force }
        Remove-Item Env:\AKARI_BRIDGE_TEST_KEY -ErrorAction SilentlyContinue
    }

    It 'reads the Default state before apply' {
        $r = Send-BridgeCommand $script:ApplyProc '{"id":10,"cmd":"state","ids":["test-toggle"]}'
        $r.ok | Should Be $true
        $r.data[0].state | Should Be 'Default'
    }

    It 'applies the Toggle, writes the registry, streams the log and persists across a restart' {
        $result = Send-BridgeCommandWithLogs $script:ApplyProc '{"id":11,"cmd":"apply","ids":["test-toggle"]}'
        $result.Response.ok | Should Be $true
        $result.Response.data[0].Outcome | Should Be 'Applied'
        ($result.Logs -join "`n") | Should Match 'Applied: Test toggle'
        (Get-ItemProperty -Path $script:TestKey -Name 'Value').Value | Should Be 1

        Stop-BridgeProcess $script:ApplyProc
        $script:ApplyProc = Start-BridgeProcess $script:Extra
        $state = Send-BridgeCommand $script:ApplyProc '{"id":12,"cmd":"state","ids":["test-toggle"]}'
        $state.data[0].state | Should Be 'Optimized'
    }

    It 'reverts the Toggle back to Default' {
        $result = Send-BridgeCommandWithLogs $script:ApplyProc '{"id":13,"cmd":"revert","ids":["test-toggle"]}'
        $result.Response.ok | Should Be $true
        $result.Response.data[0].Outcome | Should Be 'Reverted'
        ($result.Logs -join "`n") | Should Match 'Reverted: Test toggle'
        (Get-ItemProperty -Path $script:TestKey -Name 'Value').Value | Should Be 0
        $state = Send-BridgeCommand $script:ApplyProc '{"id":14,"cmd":"state","ids":["test-toggle"]}'
        $state.data[0].state | Should Be 'Default'
    }

    It 'rejects an unknown Tweak id on apply' {
        $r = Send-BridgeCommand $script:ApplyProc '{"id":15,"cmd":"apply","ids":["missing-toggle"]}'
        $r.ok | Should Be $false
        $r.error | Should Match "unknown Tweak id"
    }
}
