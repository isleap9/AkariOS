# From ZOICWARE (https://github.com/zoicware/ZOICWARE, MIT) src\zFunctions.psm1, the per-interface TCP tweak in its
# network block: TcpAckFrequency and TcpNoDelay on every adapter. It writes 2 and 1; AkariOS writes 1 and 1, which
# turns delayed ACKs off outright. Both values are Windows' own: missing means Nagle and delayed ACKs on, so Revert
# removes them (Files\Nagle.ps1).
@{
    Id          = 'network-no-nagle'
    Name        = 'No Nagle and no delayed ACKs'
    Section     = 'Optimize'
    Category    = 'Network'
    Risk        = 'Advanced'
    Guided      = $false
    Description = 'Sends small packets at once instead of waiting to fill one, for a game whose ping feels behind what it should be. It costs a little bandwidth and CPU on every connection, and needs a restart. Windows'' own default is on.'
    Detect      = { . "$AkariTweakDir\Files\Nagle.ps1"; Test-AkariNagleOff }
    Apply       = { . "$AkariTweakDir\Files\Nagle.ps1"; Set-AkariNagle $true }
    Revert      = { . "$AkariTweakDir\Files\Nagle.ps1"; Set-AkariNagle $false }
    Reboot      = $true
}
