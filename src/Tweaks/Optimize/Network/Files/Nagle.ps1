# Helpers for Optimize\Network\NoNagle.ps1 (dot-sourced by its blocks). Windows keeps the two TCP values under each
# network interface, so a change walks the interfaces that carry an address. Missing = Nagle and delayed ACKs on,
# which is how Windows ships: Revert removes the values rather than writing 0.
$AkariNagleRoot = 'HKLM:\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces'

# Every interface with an address (static or DHCP), as the path to write: the root as written, so a Core helper
# resolves it once (a test's redirect covers the listing too, and the paths stay single-resolved).
function Get-AkariNagleKeys {
    foreach ($k in @(Get-ChildItem (Resolve-AkariRegPath $AkariNagleRoot) -ErrorAction SilentlyContinue)) {
        $p = "$AkariNagleRoot\$($k.PSChildName)"
        $ip = Get-AkariRegValue $p 'DhcpIPAddress'
        if (-not $ip) { $ip = Get-AkariRegValue $p 'IPAddress' }
        if ($ip) { $p }
    }
}

# Both values are 1 on every interface with an address.
function Test-AkariNagleOff {
    $keys = @(Get-AkariNagleKeys)
    if (-not $keys.Count) { return $false }
    foreach ($p in $keys) {
        if ((Get-AkariRegValue $p 'TcpAckFrequency') -ne 1) { return $false }
        if ((Get-AkariRegValue $p 'TCPNoDelay') -ne 1) { return $false }
    }
    $true
}

# On: both values written as 1. Off: removed, so Windows behaves as it ships.
function Set-AkariNagle([bool]$On) {
    foreach ($p in @(Get-AkariNagleKeys)) {
        foreach ($n in 'TcpAckFrequency', 'TCPNoDelay') {
            if ($On) { Set-Reg $p $n 1 'DWord' } else { Remove-Reg $p $n }
        }
    }
}
