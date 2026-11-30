$Root = Join-Path (Split-Path $PSScriptRoot) 'src'

# every Appx cmdlet is mocked or reached only through a mocked Akari function: no real package is read or removed
Describe 'Appx' {
    . "$Root\Core\Appx.ps1"
    function P($name, [hashtable]$x = @{}) {
        $h = @{ Name = $name; PackageFullName = "${name}_1.0_x64__fake"; IsFramework = $false; IsResourcePackage = $false; NonRemovable = $false; SignatureKind = 'Store' }
        foreach ($k in $x.Keys) { $h[$k] = $x[$k] }
        [pscustomobject]$h
    }
    Mock Get-AkariAppxPackages {
        @(
            P 'Akari.Test.App'
            P 'Akari.Test.App'
            P 'Akari.Test.Framework' @{ IsFramework = $true }
            P 'Akari.Test.System' @{ SignatureKind = 'System' }
            P 'Akari.Test.Fixed' @{ NonRemovable = $true }
            P 'Microsoft.Windows.ShellExperienceHost'
            P 'Microsoft.Windows.CBSPreview'
        )
    }

    It 'lists each removable package once, without frameworks, system, non-removable or never-list packages' {
        (Get-AkariAppxInstalled) -join ',' | Should Be 'Akari.Test.App'
    }

    It 'tells installed from not installed' {
        Test-AkariAppxInstalled 'Akari.Test.App' | Should Be $true
        Test-AkariAppxInstalled 'Akari.Test.Missing' | Should Be $false
    }

    It 'never removes a package Windows needs' {
        Mock Remove-AppxPackage { }
        { Remove-AkariAppx 'Microsoft.Windows.StartMenuExperienceHost' } | Should Throw 'never removed'
        { Remove-AkariAppx 'Microsoft.Windows.CBSPreview' } | Should Throw 'never removed'
        Assert-MockCalled Remove-AppxPackage -Times 0
    }

    It 'removes every copy for all users, then the provisioned copy' {
        Mock Remove-AppxPackage { }
        Mock Get-AppxProvisionedPackage { [pscustomobject]@{ DisplayName = 'Akari.Test.App'; PackageName = 'Akari.Test.App_prov' } }
        Mock Remove-AppxProvisionedPackage { }
        Remove-AkariAppx 'Akari.Test.App'
        Assert-MockCalled Remove-AppxPackage -Times 2 -Exactly -ParameterFilter { $AllUsers -and $Package -eq 'Akari.Test.App_1.0_x64__fake' }
        Assert-MockCalled Remove-AppxProvisionedPackage -Times 1 -Exactly -ParameterFilter { $PackageName -eq 'Akari.Test.App_prov' }
    }

    It 'takes an already-read package list' {
        (Get-AkariAppxInstalled @((P 'Akari.Test.Given'), (P 'Akari.Test.Fw' @{ IsFramework = $true }))) -join ',' | Should Be 'Akari.Test.Given'
    }
}

Describe 'A Run that removes several apps and features reads them once' {
    $AkariLogFile = "$TestDrive\akari.log"; $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Registry', 'Loader', 'State', 'Runner', 'System', 'Appx') { . "$Root\Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()
    function Pk($name) { [pscustomobject]@{ Name = $name; PackageFullName = "${name}_1"; IsFramework = $false; IsResourcePackage = $false; NonRemovable = $false; SignatureKind = 'Store' } }
    function Entry($kind, $name) { New-AkariEntry ([pscustomobject]@{ Id = 'g'; EntryKind = $kind; Section = 'Apps'; Category = 'Remove'; Risk = 'Safe'; KeepNames = @() }) @{ Name = $name } }
    function Plan($entries) { @(Invoke-AkariPlan @($entries | ForEach-Object { @{ Id = $_.Id; Mode = 'Apply' } }) $entries) }
    $script:onPc = @()
    Mock Get-AkariAppxPackages { $script:reads++; $script:onPc[[Math]::Min($script:reads, $script:onPc.Count) - 1] | ForEach-Object { Pk $_ } }
    Mock Remove-AppxPackage { if ($Package -eq 'Akari.Gone_1') { throw 'not found' }; if ($Package -eq 'Akari.Stuck_1') { throw 'refused' } }
    Mock Get-AppxProvisionedPackage { 'Akari.A', 'Akari.B', 'Akari.Other', 'Akari.Stuck' | ForEach-Object { [pscustomobject]@{ DisplayName = $_; PackageName = "${_}_prov" } } }
    Mock Remove-AppxProvisionedPackage { }
    Mock Get-AkariCapabilitiesInstalled { 'Cap.A', 'Cap.B' }
    Mock Get-WindowsCapability { }
    Mock Remove-WindowsCapability { }
    Mock Get-AkariFeaturesEnabled { 'Feat-A', 'Feat-B' }
    Mock Get-WindowsOptionalFeature { }
    Mock Disable-WindowsOptionalFeature { }
    Mock Invoke-AkariDism { 0 }

    It 'reads the packages and the provisioned list once, and removes both copies' {
        $script:reads = 0; $script:onPc = @(, @('Akari.A', 'Akari.B'))
        $o = Plan @((Entry 'AppxRemove' 'Akari.A'), (Entry 'AppxRemove' 'Akari.B'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Applied'
        Assert-MockCalled Get-AkariAppxPackages -Exactly 1 -Scope It
        Assert-MockCalled Remove-AppxPackage -Exactly 2 -Scope It
        Assert-MockCalled Get-AppxProvisionedPackage -Exactly 1 -Scope It
        Assert-MockCalled Remove-AppxProvisionedPackage -Exactly 2 -Scope It
        Assert-MockCalled Remove-AppxProvisionedPackage -Exactly 0 -Scope It -ParameterFilter { $PackageName -eq 'Akari.Other_prov' }
        $script:AkariAppBatch | Should BeNullOrEmpty
    }
    It 'reads again when a removal fails: still there = Failed, its provisioned copy stays' {
        $script:reads = 0; $script:onPc = @(, @('Akari.A', 'Akari.Stuck'))
        $o = Plan @((Entry 'AppxRemove' 'Akari.A'), (Entry 'AppxRemove' 'Akari.Stuck'))
        ($o | ForEach-Object { "$($_.Outcome) $($_.Message)".Trim() }) -join ',' | Should Be 'Applied,Failed refused'
        Assert-MockCalled Remove-AppxProvisionedPackage -Exactly 1 -Scope It
    }
    It 'takes an app gone meanwhile as done' {
        $script:reads = 0; $script:onPc = @(@('Akari.A', 'Akari.Gone'), @('Akari.B'))
        $o = Plan @((Entry 'AppxRemove' 'Akari.A'), (Entry 'AppxRemove' 'Akari.Gone'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Applied'
    }
    It 'checks capabilities and features one by one only when the list lacks them' {
        $o = Plan @((Entry 'CapabilityRemove' 'Cap.A'), (Entry 'CapabilityRemove' 'Cap.B'), (Entry 'CapabilityRemove' 'Cap.No'), (Entry 'FeatureDisable' 'Feat-A'), (Entry 'FeatureDisable' 'Feat-B'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Applied,Already,Applied,Applied'
        Assert-MockCalled Get-WindowsCapability -Exactly 1 -Scope It
        Assert-MockCalled Get-WindowsOptionalFeature -Exactly 0 -Scope It
        Assert-MockCalled Remove-WindowsCapability -Exactly 2 -Scope It
        Assert-MockCalled Disable-WindowsOptionalFeature -Exactly 2 -Scope It
    }
    It 'takes a feature or capability that went with another one as done, and one still there as Failed' {
        Mock Disable-WindowsOptionalFeature { throw 'Feature name is unknown.' }
        Mock Remove-WindowsCapability { throw 'gone' }
        Mock Get-WindowsOptionalFeature { if ($FeatureName -eq 'Feat-B') { [pscustomobject]@{ State = 'Enabled' } } }
        $o = Plan @((Entry 'FeatureDisable' 'Feat-A'), (Entry 'FeatureDisable' 'Feat-B'), (Entry 'CapabilityRemove' 'Cap.A'), (Entry 'CapabilityRemove' 'Cap.B'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Failed,Applied,Applied'
    }
    It 'takes an app the read lacks as not on the PC, without reading again; a read that failed decides nothing' {
        $script:reads = 0; $script:onPc = @(, @('Akari.A'))
        $o = Plan @((Entry 'AppxRemove' 'Akari.No1'), (Entry 'AppxRemove' 'Akari.A'), (Entry 'AppxRemove' 'Akari.No2'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Already,Applied,Already'
        $script:reads | Should Be 1
        Mock Get-AkariAppxPackages { $script:reads++; if ($script:reads -eq 1) { throw 'busy' }; Pk 'Akari.A'; Pk 'Akari.B' }
        $script:reads = 0
        $o = Plan @((Entry 'AppxRemove' 'Akari.A'), (Entry 'AppxRemove' 'Akari.B'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Applied'
    }
    It 'turns the features off in one DISM call; one it could not turn off goes on its own' {
        $script:reads = 0
        Mock Get-AkariFeaturesEnabled { $script:reads++; if ($script:reads -eq 1) { 'Feat-A', 'Feat-B', 'Feat-C', 'Keep' } else { 'Feat-C', 'Keep' } }
        Mock Disable-WindowsOptionalFeature { throw 'permanent' }
        Mock Get-WindowsOptionalFeature { if ($FeatureName -eq 'Feat-C') { [pscustomobject]@{ State = 'Enabled' } } }
        $o = Plan @((Entry 'CapabilityRemove' 'Cap.A'), (Entry 'FeatureDisable' 'Feat-A'), (Entry 'FeatureDisable' 'Feat-B'), (Entry 'FeatureDisable' 'Feat-C'), (Entry 'FeatureDisable' 'Feat-Gone'))
        ($o | ForEach-Object { "$($_.Outcome) $($_.Message)".Trim() }) -join ',' | Should Be 'Already,Applied,Applied,Failed permanent,Already'
        Assert-MockCalled Invoke-AkariDism -Exactly 1 -Scope It
        Assert-MockCalled Invoke-AkariDism -Exactly 1 -Scope It -ParameterFilter { ($Arguments -join ' ') -eq '/Online /Disable-Feature /FeatureName:Feat-A /FeatureName:Feat-B /FeatureName:Feat-C /NoRestart /Quiet' }
        Assert-MockCalled Disable-WindowsOptionalFeature -Exactly 1 -Scope It
        $o[1].Reboot | Should Be $true
    }
    It 'turns them off one by one when the list cannot be read again' {
        $script:reads = 0
        Mock Get-AkariFeaturesEnabled { $script:reads++; if ($script:reads -eq 1) { 'Feat-A', 'Feat-B' } }
        Mock Disable-WindowsOptionalFeature { }
        $o = Plan @((Entry 'FeatureDisable' 'Feat-A'), (Entry 'FeatureDisable' 'Feat-B'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Applied'
        Assert-MockCalled Disable-WindowsOptionalFeature -Exactly 2 -Scope It
    }
    It 'removes the optional features in one DISM call; one it left goes on its own' {
        $script:reads = 0
        Mock Get-AkariCapabilitiesInstalled { $script:reads++; if ($script:reads -eq 1) { 'Cap.A', 'Cap.B', 'Cap.C', 'Keep' } else { 'Cap.C', 'Keep' } }
        Mock Remove-WindowsCapability { throw 'permanent' }
        Mock Get-WindowsCapability { if ($Name -eq 'Cap.C') { [pscustomobject]@{ State = 'Installed' } } }
        $o = Plan @((Entry 'CapabilityRemove' 'Cap.A'), (Entry 'CapabilityRemove' 'Cap.B'), (Entry 'CapabilityRemove' 'Cap.C'), (Entry 'CapabilityRemove' 'Cap.Gone'))
        ($o | ForEach-Object { "$($_.Outcome) $($_.Message)".Trim() }) -join ',' | Should Be 'Applied,Applied,Failed permanent,Already'
        Assert-MockCalled Invoke-AkariDism -Exactly 1 -Scope It
        Assert-MockCalled Invoke-AkariDism -Exactly 1 -Scope It -ParameterFilter { ($Arguments -join ' ') -eq '/Online /Remove-Capability /CapabilityName:Cap.A /CapabilityName:Cap.B /CapabilityName:Cap.C /NoRestart /Quiet' }
        Assert-MockCalled Remove-WindowsCapability -Exactly 1 -Scope It
    }
    It 'removes them one by one when the list cannot be read again' {
        $script:reads = 0
        Mock Get-AkariCapabilitiesInstalled { $script:reads++; if ($script:reads -eq 1) { 'Cap.A', 'Cap.B' } }
        Mock Remove-WindowsCapability { }
        $o = Plan @((Entry 'CapabilityRemove' 'Cap.A'), (Entry 'CapabilityRemove' 'Cap.B'))
        ($o | ForEach-Object { $_.Outcome }) -join ',' | Should Be 'Applied,Applied'
        Assert-MockCalled Remove-WindowsCapability -Exactly 2 -Scope It
    }
    It 'reads nothing up front for a single one' {
        [void](Plan @((Entry 'CapabilityRemove' 'Cap.A')))
        Assert-MockCalled Get-AkariCapabilitiesInstalled -Exactly 0 -Scope It
    }
    It 'times each change' {
        $slow = ConvertTo-AkariTweak @{ Id = 'slow'; Name = 'slow'; Kind = 'Action'; Apply = { Start-Sleep -Milliseconds 300 } } 'x' $false
        (Plan @($slow))[0].Seconds -ge 0.2 | Should Be $true
    }
}

Describe 'Get-AkariAppxLogos' {
    . "$Root\Core\Appx.ps1"
    # a fake package folder: its manifest and the logo files Windows would have made
    function Pkg([string]$Name, [string]$AppLogo, [string]$PkgLogo, [string[]]$Files) {
        $dir = Join-Path $TestDrive $Name
        New-Item "$dir\Assets" -ItemType Directory -Force | Out-Null
        $ve = if ($AppLogo) { "<uap:VisualElements Square44x44Logo=`"$AppLogo`" />" } else { '' }
        Set-Content "$dir\AppxManifest.xml" -Value @"
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10" xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
  <Properties><Logo>$PkgLogo</Logo></Properties>
  <Applications><Application Id="App">$ve</Application></Applications>
</Package>
"@
        foreach ($f in $Files) { Set-Content "$dir\Assets\$f" -Value 'png' }
        [pscustomobject]@{ Name = $Name; InstallLocation = $dir }
    }
    $logos = Get-AkariAppxLogos @(
        Pkg 'Akari.Unplated' 'Assets\List.png' 'Assets\Store.png' @('List.scale-100.png', 'List.targetsize-48_altform-unplated.png', 'Store.scale-100.png')
        Pkg 'Akari.Scaled' 'Assets\List.png' 'Assets\Store.png' @('List.scale-100.png', 'List.scale-200.png')
        Pkg 'Akari.StoreLogo' '' 'Assets\Store.png' @('Store.scale-150.png')
        Pkg 'Akari.None' 'Assets\List.png' 'Assets\Store.png' @()
        [pscustomobject]@{ Name = 'Akari.NoFolder'; InstallLocation = (Join-Path $TestDrive 'missing') }
        [pscustomobject]@{ Name = 'Akari.NoLocation'; InstallLocation = $null }
    )

    It 'takes the unplated 48 px app list logo first' { Split-Path -Leaf $logos['Akari.Unplated'] | Should Be 'List.targetsize-48_altform-unplated.png' }
    It 'else the biggest scale it knows' { Split-Path -Leaf $logos['Akari.Scaled'] | Should Be 'List.scale-200.png' }
    It 'falls back to the package logo, any scale' { Split-Path -Leaf $logos['Akari.StoreLogo'] | Should Be 'Store.scale-150.png' }
    It 'leaves out packages with no logo file, folder or location, without throwing' {
        ($logos.Keys | Sort-Object) -join ',' | Should Be 'Akari.Scaled,Akari.StoreLogo,Akari.Unplated'
    }
}

Describe 'Runner: an Action whose Detect says done' {
    $AkariStatePath = "$TestDrive\state.json"
    foreach ($f in 'Log', 'Registry', 'Loader', 'State', 'Runner') { . "$Root\Core\$f.ps1" }
    $LogQueue = [Collections.Concurrent.ConcurrentQueue[string]]::new()

    It 'is Already and does not run Apply' {
        $t = ConvertTo-AkariTweak @{ Id = 'gone'; Name = 'Gone'; Kind = 'Action'; Detect = { $true }; Apply = { throw 'must not run' } } 'x' $false
        (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Already'
    }

    It 'runs Apply when Detect says not done' {
        $t = ConvertTo-AkariTweak @{ Id = 'here'; Name = 'Here'; Kind = 'Action'; Detect = { $false }; Apply = { } } 'x' $false
        (Invoke-AkariTweak $t Apply).Outcome | Should Be 'Applied'
    }
}

Describe 'The real app list' {
    . "$Root\Core\Loader.ps1"
    $r = Get-AkariTweaks "$Root\Tweaks"
    $apps = @($r.Tweaks | Where-Object { $_.Group -eq 'appx' })

    It 'loads the appx Group with its Entries and no Errors' {
        @($r.Problems | Where-Object { $_.Level -eq 'Error' }).Count | Should Be 0
        $apps.Count | Should BeGreaterThan 100
    }

    It 'marks the FR33THY keep-list' {
        (@($apps | Where-Object { $_.Keep }) | ForEach-Object { $_.Package }) -contains 'Microsoft.Windows.Photos' | Should Be $true
        ($apps | Where-Object { $_.Package -eq 'Clipchamp.Clipchamp' }).Keep | Should Be $false
    }

    It 'lists no package from the never-list' {
        . "$Root\Core\Appx.ps1"
        @($apps | Where-Object { Test-AkariAppxNever $_.Package }).Count | Should Be 0
    }

    It 'has the four parts of FR33THY''s debloat: Store apps, optional features, Windows features, legacy apps' {
        ($r.Groups | ForEach-Object { $_.EntryKind } | Sort-Object) -join ',' | Should Be 'AppxRemove,CapabilityRemove,FeatureDisable,StoreInstall'
        $legacy = @($r.Tweaks | Where-Object { $_.Section -eq 'Apps' -and $_.Category -eq 'Remove' -and -not $_.Group } | ForEach-Object { $_.Id } | Sort-Object)
        $legacy -join ',' | Should Be 'remove-brlapi,remove-edge,remove-gameinput,remove-onedrive,remove-remote-desktop-connection,remove-snipping-tool-legacy,remove-update-for-x64,remove-update-health-tools,remove-webview2'
    }

    It 'removes Edge and WebView2 separately: the AkariOS pick takes Edge, WebView2 only when checked by hand' {
        $edge = $r.Tweaks | Where-Object { $_.Id -eq 'remove-edge' }
        $wv = $r.Tweaks | Where-Object { $_.Id -eq 'remove-webview2' }
        $edge.Keep | Should Be $false
        $wv.Keep | Should Be $true
        $wv.Confirm | Should Match 'WebView2'
    }

    It 'builds a feature found on the PC as an Entry: named from the catalogue, kept by FR33THY''s keep-list, restart needed' {
        $cap = Resolve-AkariEntry $r.Groups 'capability/App.StepsRecorder~~~~0.0.1.0'
        $cap.Name | Should Be 'Steps Recorder'
        $cap.Keep | Should Be $false
        $cap.Reboot | Should Be $true
        "$($cap.Apply)" | Should Be "Remove-AkariCapability 'App.StepsRecorder~~~~0.0.1.0'"
        "$($cap.Detect)" | Should Be "-not (Test-AkariCapabilityInstalled 'App.StepsRecorder~~~~0.0.1.0')"
        $vbs = Resolve-AkariEntry $r.Groups 'capability/VBSCRIPT~~~~'
        $vbs.Keep | Should Be $true
        $vbs.Risk | Should Be 'Advanced'
        $f = Resolve-AkariEntry $r.Groups 'feature/WorkFolders-Client'
        $f.Name | Should Be 'Work Folders Client'
        "$($f.Apply)" | Should Be "Disable-AkariFeature 'WorkFolders-Client'"
        (Resolve-AkariEntry $r.Groups 'feature/Windows-Defender-Default-Definitions').Keep | Should Be $true
        (Resolve-AkariEntry $r.Groups 'feature/Some-Unknown-Feature').Risk | Should Be 'Caution'
    }

    It 'keeps Defender for Endpoint (Windows 11 won''t remove it: 0x800f0825)' {
        (Resolve-AkariEntry $r.Groups 'capability/Microsoft.Windows.Sense.Client~~~~').Keep | Should Be $true
    }

    It 'names each WCF feature on its own (no two Entries called "WCF Services")' {
        (Resolve-AkariEntry $r.Groups 'feature/WCF-Services45').Name | Should Be 'WCF Services'
        (Resolve-AkariEntry $r.Groups 'feature/WCF-TCP-PortSharing45').Name | Should Be 'WCF TCP Port Sharing'
        (Resolve-AkariEntry $r.Groups 'feature/WCF-HTTP-Activation45').Name | Should Be 'WCF-HTTP-Activation45'
    }

    It 'does not load the feature catalogues as Tweaks of their own' {
        @($r.Tweaks | Where-Object { $_.Group -in 'capability', 'feature' }).Count | Should Be 0
    }
}
