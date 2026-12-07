# explorer-classic-context-menu's helpers (ClassicMenu.ps1, dot-sourced by its blocks). Windows 11's redesigned
# right-click menu (KB5127936, 2026-10-28, builds 26100 / 26200 / 26300 .9818 and later; 28000 on Arm) is a second
# handler, {51668040-...}, that the old {86ca1aa0-...} override doesn't reach: it gets the same empty InprocServer32.
# Microsoft turns the new menu on gradually, so every PC on those builds gets the key (it does nothing until then).
$ClassicMenuNewRows = @(
    @{ Path = 'HKCU:\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}\InprocServer32'; Name = '(default)'; Type = 'String'; Value = ''; Default = $null }
    @{ Path = 'HKCU:\Software\Classes\CLSID\{51668040-5e31-4023-bbe3-149163bd80f1}'; Value = 'Key'; Default = $null }
)

# a build and its update revision ('26300.9974') that can have the new menu. Pure.
function Test-ClassicMenuNew([string]$BuildRevision) {
    $b, $u = "$BuildRevision".Split('.')
    $b = [int]$b; $u = [int]$u
    ($b -ge 28000) -or ($b -ge 26100 -and $u -ge 9818)
}

# the rows this PC needs: the old override, and the new menu's where it can exist
function Get-ClassicMenuRows($Rows) {
    if (Test-ClassicMenuNew (Get-AkariBuildRevision)) { @($Rows) + $ClassicMenuNewRows } else { @($Rows) }
}
