# Shared by One-click Lite's steps (the native LiteServices, LiteTasks, LiteLocation). A service or task this Windows
# lacks is left out; one Windows keeps is a warning in the log, as in the lite script.

# rows written as admin, one Windows refuses as TrustedInstaller
function Set-LiteRegistry([hashtable[]]$Rows) {
    foreach ($r in $Rows) {
        try { Invoke-AkariRegistry @($r) Apply } catch { Invoke-AkariRegistryTrusted @($r) Apply }
    }
}

# $Services: name -> startup type
function Set-LiteServices($Services) {
    foreach ($n in @($Services.Keys)) {
        if (-not (Test-Path -LiteralPath "$AkariServicesRoot\$n")) { continue }
        try { Set-AkariServiceStart $n $Services[$n] } catch { "Warning: service ${n}: $($_.Exception.Message)" }
    }
}

function Disable-LiteTasks([string[]]$Tasks) {
    foreach ($t in $Tasks) {
        $at = $t.LastIndexOf('\') + 1
        $path = $t.Substring(0, $at); $name = $t.Substring($at)
        try { $found = @(Get-AkariTasks $path $name) } catch { continue }
        if (-not $found.Count) { continue }
        try { Set-AkariTaskEnabled $path $name $false } catch { "Warning: task ${t}: $($_.Exception.Message)" }
    }
}
