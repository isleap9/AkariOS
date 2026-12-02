# Runs a command as TrustedInstaller (one copy only: tweaks call this instead of inlining their own).
function Run-Trusted([String]$command) {
    try { Stop-Service -Name TrustedInstaller -Force -ErrorAction Stop -WarningAction Stop }
    catch { taskkill /im trustedinstaller.exe /f >$null }
    $service = Get-CimInstance -ClassName Win32_Service -Filter "Name='TrustedInstaller'"
    $DefaultBinPath = $service.PathName
    $trustedInstallerPath = "$env:SystemRoot\servicing\TrustedInstaller.exe"
    if ($DefaultBinPath -ne $trustedInstallerPath) { $DefaultBinPath = $trustedInstallerPath }
    $bytes = [System.Text.Encoding]::Unicode.GetBytes($command)
    $base64Command = [Convert]::ToBase64String($bytes)
    sc.exe config TrustedInstaller binPath= "cmd.exe /c powershell.exe -encodedcommand $base64Command" | Out-Null
    sc.exe start TrustedInstaller | Out-Null
    sc.exe config TrustedInstaller binpath= "`"$DefaultBinPath`"" | Out-Null
    try { Stop-Service -Name TrustedInstaller -Force -ErrorAction Stop -WarningAction Stop }
    catch { taskkill /im trustedinstaller.exe /f >$null }
}

# writes HKLM registry rows (Registry.ps1's @{ Path; Name; Type; Value; Default }) as TrustedInstaller, for keys an
# admin can't change (Defender's). $Mode Apply = Value, Revert = Default ($null = delete). A few rows per Run-Trusted
# call: its command goes through a service command line, which has a length limit. HKCU rows are skipped (they belong to
# the real user: Set-Reg them).
function Invoke-AkariRegistryTrusted([hashtable[]]$Entries, [ValidateSet('Apply', 'Revert')][string]$Mode) {
    # each call takes over a second: the rows are kept short, and a key is made once for the rows that follow (s)
    $head = 'function s($k){if(-not(Test-Path -LiteralPath $k)){New-Item -Path $k -Force}}'
    $batch = ''; $made = ''
    foreach ($e in @($Entries | Where-Object { $_.Path -like 'HKLM:\*' })) {
        $k = 'HKLM:\' + $e.Path.Substring(6)
        $v = if ($Mode -eq 'Apply') { $e.Value } else { Resolve-AkariDefault $e.Default }
        # a row owning part of a value: the whole value worked out here (reading needs no TrustedInstaller)
        if (Test-AkariPartRow $e) { $v = Resolve-AkariPartValue $e $v }
        $cmd = if ($null -eq $v) { "Remove-ItemProperty -LiteralPath '$k' -Name '$($e.Name)' -ErrorAction 0" } else {
            $lit = if ($e.Type -eq 'Binary') { '([byte[]](' + (@($v | ForEach-Object { [int]$_ }) -join ',') + '))' } elseif ($e.Type -in 'String', 'ExpandString') { "'$($v -replace "'", "''")'" } else { "$v" }
            "New-ItemProperty -LiteralPath '$k' -Name '$($e.Name)' -Value $lit -PropertyType $($e.Type) -Force"
        }
        if ($batch -and ($batch.Length + $cmd.Length + $k.Length) -gt 1200) { Run-Trusted $batch; $batch = ''; $made = '' }
        if (-not $batch) { $batch = $head }
        if ($null -ne $v -and $made -ne $k) { $batch += "; s '$k'"; $made = $k }
        $batch += "; $cmd"
    }
    if ($batch) { Run-Trusted $batch }
}
