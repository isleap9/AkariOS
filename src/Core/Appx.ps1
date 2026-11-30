# Appx: the engine side of the Remove tab: Store (AppX) apps (AppxRemove), Optional features (CapabilityRemove) and
# Windows features (FeatureDisable). Thin wrappers over the Appx and DISM cmdlets, so tests mock these functions and
# never touch a real package or feature (AGENTS.md rule 12).

# never listed and never removed: without them Explorer, the taskbar, Start or Settings break (FR33THY keep-list)
$AkariAppxNever = '*CBS*', 'Microsoft.Windows.ShellExperienceHost', 'Microsoft.Windows.StartMenuExperienceHost', 'windows.immersivecontrolpanel'

function Test-AkariAppxNever([string]$Package) {
    foreach ($p in $AkariAppxNever) { if ($Package -like $p) { return $true } }
    $false
}

# the raw package list (all users); a function so tests can mock it
function Get-AkariAppxPackages { @(Get-AppxPackage -AllUsers -ErrorAction SilentlyContinue) }

# names of the removable packages installed for any user: no frameworks, resource or system packages, no never-list.
# $Packages: a list already read with Get-AkariAppxPackages (else it is read now)
function Get-AkariAppxInstalled($Packages = $null) {
    if ($null -eq $Packages) { $Packages = Get-AkariAppxPackages }
    @($Packages | Where-Object {
        -not $_.IsFramework -and -not $_.IsResourcePackage -and -not $_.NonRemovable -and "$($_.SignatureKind)" -ne 'System' -and
        -not (Test-AkariAppxNever $_.Name)
    } | ForEach-Object { $_.Name } | Sort-Object -Unique)
}

# package name -> the path of its app list logo (the Start menu's icon), for the Apps tables. Read from each
# package's AppxManifest.xml: the first app's Square44x44Logo, else the package Logo; of the files Windows made of it,
# an unplated 48 / 32 px one first. Packages with no readable logo are left out; never throws.
function Get-AkariAppxLogos($Packages) {
    $logos = @{}
    foreach ($p in @($Packages)) {
        try {
            if (-not $p.InstallLocation -or $logos.ContainsKey($p.Name)) { continue }
            $m = [xml][IO.File]::ReadAllText((Join-Path $p.InstallLocation 'AppxManifest.xml'))
            $bases = @(@($m.Package.Applications.Application | ForEach-Object { $_.VisualElements.Square44x44Logo }) + $m.Package.Properties.Logo | Where-Object { $_ })
            foreach ($b in $bases) {
                $file = Join-Path $p.InstallLocation $b
                $dir = Split-Path $file
                if (-not [IO.Directory]::Exists($dir)) { continue }
                $stem = [IO.Path]::GetFileNameWithoutExtension($file)
                $found = $null
                foreach ($q in 'targetsize-48_altform-unplated', 'targetsize-32_altform-unplated', 'targetsize-48', 'targetsize-32', 'scale-200', 'scale-100') {
                    $f = Join-Path $dir "$stem.$q.png"
                    if ([IO.File]::Exists($f)) { $found = $f; break }
                }
                if (-not $found -and [IO.File]::Exists($file)) { $found = $file }
                if (-not $found) { $found = @([IO.Directory]::GetFiles($dir, "$stem.*.png")) | Select-Object -First 1 }
                if ($found) { $logos[$p.Name] = $found; break }
            }
        } catch { }
    }
    $logos
}

# ---- a Run's reads: while Invoke-AkariPlan removes several Entries, what is on the PC is read once, not again for
# each one ($AkariAppBatch; $null outside a Run). A Store app not in a read that worked isn't on the PC; a capability or
# feature not in it is checked on the PC. A removal that fails because the item went with another one (a capability
# takes its feature along) counts as done.

# $Kinds: the Entry kinds with several removals in the Run; $Features: the Windows features it turns off;
# $Capabilities: the Optional features it removes
function Start-AkariAppBatch([string[]]$Kinds, [string[]]$Features = @(), [string[]]$Capabilities = @()) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $b = @{ Apps = @{}; Read = $false; Removed = @{}; Capabilities = @{}; CapabilityNames = @(); CapabilitiesOff = @{}; Features = @{}; FeatureNames = @(); FeaturesOff = $null; Provisioned = $null }
    if ('AppxRemove' -in $Kinds) {
        try { foreach ($p in @(Get-AkariAppxPackages)) { if ($p) { $b.Apps[[string]$p.Name] = @($b.Apps[[string]$p.Name]) + $p } }; $b.Read = $b.Apps.Count -gt 0 } catch { $b.Apps = @{} }
        # removed packages whose provisioned copies go together (Complete-AkariAppxBatch)
        $b.Provisioned = [System.Collections.Generic.List[string]]::new()
    }
    if ('CapabilityRemove' -in $Kinds) {
        $b.CapabilityNames = @($Capabilities | Where-Object { $_ })
        try { foreach ($n in @(Get-AkariCapabilitiesInstalled)) { if ($n) { $b.Capabilities[$n] = $true } } } catch { $b.Capabilities = @{} }
    }
    if ('FeatureDisable' -in $Kinds) { $b.FeatureNames = @($Features | Where-Object { $_ }) }
    $script:AkariAppBatch = $b
    Write-AkariBatchTime "Read what is on the PC ($($Kinds -join ', '))" $sw
}

# how long a batch's own step took, to akari.log only (it is nobody's Outcome)
function Write-AkariBatchTime([string]$What, $Stopwatch) {
    if (Get-Command Write-ErrLog -ErrorAction SilentlyContinue) { Write-ErrLog ("${What}: " + $Stopwatch.Elapsed.TotalSeconds.ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' s') }
}

# every Optional feature of the batch removed in one DISM call; those gone afterwards are done ($b.CapabilitiesOff), the
# others (DISM took only some of them, or none) go one by one with their own error. Once per Run.
function Remove-AkariBatchCapabilities {
    $b = $script:AkariAppBatch
    $names = @($b.CapabilityNames | Where-Object { $b.Capabilities.ContainsKey($_) })
    $b.CapabilityNames = @()
    if ($names.Count -lt 2) { return }
    Write-Log "Removing $($names.Count) optional features"
    $sw = [Diagnostics.Stopwatch]::StartNew()
    try {
        $a = @('/Online', '/Remove-Capability') + @($names | ForEach-Object { "/CapabilityName:$_" }) + @('/NoRestart', '/Quiet')
        $code = Invoke-AkariDism @a
        $on = @(Get-AkariCapabilitiesInstalled)
        # an empty list is a read that failed: some capabilities always stay
        if ($on.Count) { foreach ($n in $names) { if ($n -notin $on) { $b.CapabilitiesOff[$n] = $true } } }
        Write-AkariBatchTime "Optional features in one DISM call: $($b.CapabilitiesOff.Count) of $($names.Count) removed (exit code $code)" $sw
    } catch { Write-Log "Optional features in one call: $($_.Exception.Message)" }
}

# the batch's features that are on, read when its first feature comes up (the capabilities removed before it may have
# taken some along)
function Read-AkariBatchFeatures {
    $b = $script:AkariAppBatch
    if (-not $b -or -not $b.FeatureNames.Count -or $null -ne $b.FeaturesOff) { return }
    $b.FeaturesOff = @{}
    try { foreach ($n in @(Get-AkariFeaturesEnabled)) { if ($n) { $b.Features[$n] = $true } } } catch { $b.Features = @{} }
}

# every feature of the batch turned off in one DISM call (one servicing operation instead of one each); those that are
# off afterwards are done ($b.FeaturesOff), the others are turned off one by one with their own error. Once per Run.
function Disable-AkariBatchFeatures {
    $b = $script:AkariAppBatch
    $names = @($b.FeatureNames | Where-Object { $b.Features.ContainsKey($_) })
    $b.FeatureNames = @()
    if ($names.Count -lt 2) { return }
    Write-Log "Turning off $($names.Count) Windows features"
    try {
        $a = @('/Online', '/Disable-Feature') + @($names | ForEach-Object { "/FeatureName:$_" }) + @('/NoRestart', '/Quiet')
        [void](Invoke-AkariDism @a)
        $on = @(Get-AkariFeaturesEnabled)
        # an empty list is a read that failed: some features always stay on
        if ($on.Count) { foreach ($n in $names) { if ($n -notin $on) { $b.FeaturesOff[$n] = $true } } }
    } catch { Write-Log "Windows features in one call: $($_.Exception.Message)" }
}

# the provisioned copies of the packages removed so far, in one read (once the Run's last Store app is done)
function Complete-AkariAppxBatch {
    $b = $script:AkariAppBatch
    if (-not $b -or $null -eq $b.Provisioned -or -not $b.Provisioned.Count) { return }
    $names = $b.Provisioned.ToArray(); $b.Provisioned.Clear()
    try { Remove-AkariProvisioned $names } catch { Write-Log "Provisioned copies of the removed apps: $($_.Exception.Message)" }
}

function Stop-AkariAppBatch {
    try { Complete-AkariAppxBatch } finally { $script:AkariAppBatch = $null }
}

# the provisioned copies of $Packages (a new user would get them back)
function Remove-AkariProvisioned([string[]]$Packages) {
    Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -in $Packages } |
        ForEach-Object { Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName -ErrorAction SilentlyContinue | Out-Null }
}

function Test-AkariAppxInstalled([string]$Package) {
    if ($script:AkariAppBatch -and $script:AkariAppBatch.Apps.ContainsKey($Package)) { return $true }
    # not there at the read; one removed in this Run is looked up again (another Tweak may ask whether it is back)
    if ($script:AkariAppBatch -and $script:AkariAppBatch.Read -and -not $script:AkariAppBatch.Removed.ContainsKey($Package)) { return $false }
    [bool](Get-AkariAppxPackages | Where-Object { $_.Name -eq $Package } | Select-Object -First 1)
}

# removes the package for every user, then its provisioned copy (so a new user doesn't get it back)
function Remove-AkariAppx([string]$Package) {
    if (Test-AkariAppxNever $Package) { throw "$Package is needed by Windows and is never removed" }
    $b = $script:AkariAppBatch
    $read = $true
    if ($b -and $b.Apps.ContainsKey($Package)) {
        $copies = @($b.Apps[$Package] | Where-Object { $_ })
        $b.Apps.Remove($Package); $b.Removed[$Package] = $true
        try {
            foreach ($p in $copies) { Remove-AppxPackage -Package $p.PackageFullName -AllUsers -ErrorAction Stop }
            $read = $false
        } catch { }   # the Run's list may be older than the PC (gone with another app, updated): read it again
    }
    if ($read) {
        foreach ($p in @(Get-AkariAppxPackages | Where-Object { $_.Name -eq $Package })) {
            Remove-AppxPackage -Package $p.PackageFullName -AllUsers -ErrorAction Stop
        }
    }
    # in a Run of several: all the provisioned copies in one go
    if ($b -and $null -ne $b.Provisioned) { $b.Provisioned.Add($Package) } else { Remove-AkariProvisioned @($Package) }
}

# ---- Optional features (Windows capabilities) and Windows features (optional features): engine side of
# CapabilityRemove and FeatureDisable. Read and changed only through these functions (tests mock them).

# names of the capabilities installed on this PC (full names, with their version: 'App.StepsRecorder~~~~0.0.1.0')
function Get-AkariCapabilitiesInstalled {
    # LimitAccess: Windows Update isn't asked (what is installed is on the PC)
    @(Get-WindowsCapability -Online -LimitAccess -ErrorAction SilentlyContinue | Where-Object { "$($_.State)" -eq 'Installed' } |
        ForEach-Object { $_.Name } | Sort-Object -Unique)
}

function Test-AkariCapabilityInstalled([string]$Name) {
    if ($script:AkariAppBatch -and $script:AkariAppBatch.Capabilities.ContainsKey($Name)) { return $true }
    "$((Get-WindowsCapability -Online -Name $Name -ErrorAction SilentlyContinue | Select-Object -First 1).State)" -eq 'Installed'
}

function Remove-AkariCapability([string]$Name) {
    $b = $script:AkariAppBatch
    $read = $b -and $b.Capabilities.ContainsKey($Name)
    if ($read) {
        if ($b.CapabilityNames.Count) { Remove-AkariBatchCapabilities }
        $b.Capabilities.Remove($Name)
        if ($b.CapabilitiesOff.ContainsKey($Name)) { return }
    }
    try { Remove-WindowsCapability -Online -Name $Name -ErrorAction Stop | Out-Null }
    catch { if (-not $read -or (Test-AkariCapabilityInstalled $Name)) { throw } }
}

# names of the Windows features turned on
function Get-AkariFeaturesEnabled {
    @(Get-WindowsOptionalFeature -Online -ErrorAction SilentlyContinue | Where-Object { "$($_.State)" -eq 'Enabled' } |
        ForEach-Object { $_.FeatureName } | Sort-Object -Unique)
}

function Test-AkariFeatureEnabled([string]$Name) {
    Read-AkariBatchFeatures
    if ($script:AkariAppBatch -and $script:AkariAppBatch.Features.ContainsKey($Name)) { return $true }
    "$((Get-WindowsOptionalFeature -Online -FeatureName $Name -ErrorAction SilentlyContinue | Select-Object -First 1).State)" -eq 'Enabled'
}

function Disable-AkariFeature([string]$Name) {
    $b = $script:AkariAppBatch
    $read = $b -and $b.Features.ContainsKey($Name)
    if ($read) {
        if ($b.FeatureNames.Count) { Disable-AkariBatchFeatures }
        $b.Features.Remove($Name)
        if ($b.FeaturesOff.ContainsKey($Name)) { return }
    }
    try { Disable-WindowsOptionalFeature -Online -FeatureName $Name -NoRestart -WarningAction SilentlyContinue -ErrorAction Stop | Out-Null }
    catch {
        # 0x800F080C: Windows no longer knows the feature (Media.WindowsMediaPlayer's removal takes WindowsMediaPlayer)
        if (-not $read) { throw }
        if ($_.Exception.HResult -ne -2146498548 -and (Test-AkariFeatureEnabled $Name)) { throw }
    }
}

# ---- turning them on (Advanced > Features, winutil W2)

# a Windows feature's state as DISM names it (Enabled, Disabled, EnablePending, DisabledWithPayloadRemoved...), $null
# when this Windows has no such feature
function Get-AkariFeatureState([string]$Name) {
    $f = Get-WindowsOptionalFeature -Online -FeatureName $Name -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($f) { "$($f.State)" } else { $null }
}

# turns a Windows feature on with the features it needs, no restart; $Source (a Windows setup's sources\sxs) = its
# files from there, never from Windows Update
function Enable-AkariFeature([string]$Name, [string]$Source = '') {
    $p = @{ Online = $true; FeatureName = $Name; All = $true; NoRestart = $true; WarningAction = 'SilentlyContinue'; ErrorAction = 'Stop' }
    if ($Source) { $p.Source = $Source; $p.LimitAccess = $true }
    Enable-WindowsOptionalFeature @p | Out-Null
}

# a capability's state (Installed, NotPresent...), $null when this Windows has no such capability
function Get-AkariCapabilityState([string]$Name) {
    $c = Get-WindowsCapability -Online -Name $Name -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($c) { "$($c.State)" } else { $null }
}

# adds a capability (its files come from Windows Update)
function Add-AkariCapability([string]$Name) { Add-WindowsCapability -Online -Name $Name -ErrorAction Stop | Out-Null }

# the first <drive>\sources\sxs (a mounted Windows ISO or a setup USB stick), $null when no drive has one. $Roots: the
# drives' roots (default: every ready drive)
function Find-AkariWindowsSource([string[]]$Roots = @([IO.DriveInfo]::GetDrives() | Where-Object { $_.IsReady } | ForEach-Object { $_.RootDirectory.FullName })) {
    foreach ($r in $Roots) {
        $sxs = Join-Path $r 'sources\sxs'
        if (Test-Path -LiteralPath $sxs -PathType Container) { return $sxs }
    }
    $null
}
