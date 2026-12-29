using System.Text;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// Generates AkariOS's own PowerShell removal scripts (standard batch script plus the dedicated Edge and OneDrive
/// scripts). Scripts are deterministic text built from catalog data only; every value that can reach a script is
/// quoted with PowerShell single-quote escaping. Outcome lines use the <see cref="RemovalLog"/> markers.
/// </summary>
public static class RemovalScriptBuilder
{
    public const string StandardScriptName = "BloatRemoval";
    public const string EdgeScriptName = "EdgeRemoval";
    public const string OneDriveScriptName = "OneDriveRemoval";

    public static string ScriptFileName(string scriptName) => scriptName + ".ps1";

    public static string BuildStandard(StandardRemovalPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        var sb = new StringBuilder();
        sb.AppendLine("# AkariOS removal script: standard batch. Generated from the built-in catalog; do not edit by hand.");
        sb.AppendLine("# Removes selected AppX packages (and their provisioned copies), Windows capabilities and optional features.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$ProgressPreference = 'SilentlyContinue'");
        sb.AppendLine("function Write-AkariOS([string]$Text) { Write-Output ('" + RemovalLog.Prefix + "' + $Text) }");
        sb.AppendLine();
        sb.AppendLine("$packages = @(");
        foreach (var package in plan.Packages)
        {
            sb.AppendLine("    " + PsQuote(package));
        }

        sb.AppendLine(")");
        sb.AppendLine("$capabilities = @(" + string.Join(", ", plan.Capabilities.Select(PsQuote)) + ")");
        sb.AppendLine("$optionalFeatures = @(" + string.Join(", ", plan.OptionalFeatures.Select(PsQuote)) + ")");
        sb.AppendLine("$specialApps = @(" + string.Join(", ", plan.SpecialApps.Select(PsQuote)) + ")");
        sb.AppendLine("$includeGameBarRedirect = $" + (plan.IncludeGameBarRedirect ? "true" : "false"));
        sb.AppendLine("$includeCopilot = $" + (plan.IncludeCopilot ? "true" : "false"));
        sb.AppendLine("$includePhotos = $" + (plan.IncludePhotos ? "true" : "false"));
        sb.AppendLine("$includeTeamsKill = $" + (plan.IncludeTeamsKill ? "true" : "false"));
        sb.AppendLine(DedicatedScriptsCommon.BatchHelpers);
        sb.Append(DedicatedScriptsCommon.StandardBody);
        return sb.ToString();
    }

    public static string BuildEdge(bool removeWebView2)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AkariOS removal script: Microsoft Edge" + (removeWebView2 ? " and the WebView2 runtime / Edge Update" : "") + ". Generated from the built-in catalog.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$ProgressPreference = 'SilentlyContinue'");
        sb.AppendLine("function Write-AkariOS([string]$Text) { Write-Output ('" + RemovalLog.Prefix + "' + $Text) }");
        sb.AppendLine("$removeWebView2 = $" + (removeWebView2 ? "true" : "false"));
        sb.Append(DedicatedScriptsCommon.EdgeBody);
        return sb.ToString();
    }

    public static string BuildOneDrive()
    {
        var sb = new StringBuilder();
        sb.AppendLine("# AkariOS removal script: Microsoft OneDrive. Generated from the built-in catalog.");
        sb.AppendLine("$ErrorActionPreference = 'Continue'");
        sb.AppendLine("$ProgressPreference = 'SilentlyContinue'");
        sb.AppendLine("function Write-AkariOS([string]$Text) { Write-Output ('" + RemovalLog.Prefix + "' + $Text) }");
        sb.Append(DedicatedScriptsCommon.OneDriveBody);
        return sb.ToString();
    }

    public static string BuildDedicated(string scriptId, bool removeWebView2) => scriptId switch
    {
        RemovalScriptMarkers.EdgeScriptId => BuildEdge(removeWebView2),
        RemovalScriptMarkers.OneDriveScriptId => BuildOneDrive(),
        _ => throw new ArgumentException($"Unknown removal script id '{scriptId}'.", nameof(scriptId)),
    };

    /// <summary>Quotes a value as a PowerShell single-quoted literal.</summary>
    public static string PsQuote(string value) => "'" + (value ?? "").Replace("'", "''") + "'";
}

/// <summary>Script bodies for the standard, Edge and OneDrive removal scripts (AkariOS originals).</summary>
internal static class DedicatedScriptsCommon
{
    internal const string BatchHelpers = """
        function Invoke-Batch {
            param([string[]]$Items, [scriptblock]$Action, [int]$MaxThreads = 8)
            if (-not $Items -or $Items.Count -eq 0) { return @() }
            $results = @()
            try {
                $pool = [runspacefactory]::CreateRunspacePool(1, [Math]::Max(1, [Math]::Min($MaxThreads, $Items.Count)))
                $pool.Open()
                $jobs = @()
                foreach ($item in $Items) {
                    $ps = [powershell]::Create()
                    $ps.RunspacePool = $pool
                    [void]$ps.AddScript($Action).AddArgument($item)
                    $jobs += [pscustomobject]@{ Pipeline = $ps; Handle = $ps.BeginInvoke() }
                }
                foreach ($job in $jobs) {
                    $r = $job.Pipeline.EndInvoke($job.Handle)
                    if ($r) { $results += $r }
                    $job.Pipeline.Dispose()
                }
                $pool.Close(); $pool.Dispose()
                return $results
            } catch {
                # Runspace pools can be unavailable in constrained sessions; fall back to a sequential loop.
                $fallback = @()
                foreach ($item in $Items) { $fallback += (& $Action $item) }
                return $fallback
            }
        }
        function Invoke-SilentUninstaller([string]$CommandLine, [string]$ExtraArgs) {
            if ([string]::IsNullOrWhiteSpace($CommandLine)) { return $false }
            try {
                $exe = $CommandLine.Trim()
                $existing = ''
                if ($exe -match '^"([^"]+)"\s*(.*)$') { $exe = $Matches[1]; $existing = $Matches[2] } else { $exe = $exe.Trim('"') }
                if (-not (Test-Path -LiteralPath $exe)) { return $false }
                $argLine = ($existing + ' ' + $ExtraArgs).Trim()
                if ($argLine) { Start-Process -FilePath $exe -ArgumentList $argLine -Wait -ErrorAction Stop | Out-Null }
                else { Start-Process -FilePath $exe -Wait -ErrorAction Stop | Out-Null }
                return $true
            } catch {
                return $false
            }
        }
        """;

    internal const string StandardBody = """
        Write-AkariOS 'Started'
        $incomplete = $false
        $gatedPackages = @()

        # ---- Photos: run the OneDrive Photos companion uninstaller before removing the packages --------------
        if ($includePhotos) {
            try {
                $companionKeys = @()
                foreach ($root in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall') {
                    if (Test-Path $root) {
                        foreach ($key in Get-ChildItem $root -ErrorAction SilentlyContinue) {
                            $name = [string]$key.GetValue('DisplayName')
                            if ($key.PSChildName -like '*OneDrive*Photos*' -or $name -like '*OneDrive*Photos*') {
                                $companionKeys += $key.PSPath
                            }
                        }
                    }
                }
                foreach ($keyPath in $companionKeys) {
                    $command = [string](Get-ItemProperty -Path $keyPath -ErrorAction SilentlyContinue).UninstallString
                    if ($command) { [void](Invoke-SilentUninstaller $command '/silent') }
                }
            } catch {
                $incomplete = $true
                Write-AkariOS ('Incomplete: Photos companion cleanup failed: ' + $_.Exception.Message)
            }
            $gatedPackages += 'Microsoft.Windows.Photos', 'Microsoft.OneDrive.Photos'
        }

        # ---- Copilot: remove the Copilot desktop product first; keep the wrapper package when that fails ------
        if ($includeCopilot) {
            $copilotFailed = $false
            $desktopKeys = @(
                'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Copilot',
                'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Copilot'
            )
            foreach ($keyPath in $desktopKeys) {
                if (-not (Test-Path $keyPath)) { continue }
                $command = [string](Get-ItemProperty -Path $keyPath -ErrorAction SilentlyContinue).UninstallString
                $ok = Invoke-SilentUninstaller $command ''
                if (-not $ok) {
                    $copilotFailed = $true
                    Write-AkariOS ('Incomplete: the Copilot desktop uninstaller did not complete (' + $keyPath + ')')
                }
            }
            if ($copilotFailed) {
                $incomplete = $true
                # Keep the consumer wrapper (Microsoft.MicrosoftOfficeHub) so the cleanup can be retried.
                $gatedPackages += 'Microsoft.MicrosoftOfficeHub'
            }
        }
        $packages = @($packages | Where-Object { $gatedPackages -notcontains $_ })

        if ($includeTeamsKill) {
            Get-Process -Name 'ms-teams', 'Teams', 'MSTeams' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        }

        # ---- AppX packages: deprovision first, then remove the installed copies -------------------------------
        $allInstalled = @(Get-AppxPackage -AllUsers -ErrorAction SilentlyContinue)
        $allProvisioned = @(Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue)
        $installedToRemove = @()
        $provisionedToRemove = @()
        foreach ($package in $packages) {
            $installed = @($allInstalled | Where-Object { $_.Name -eq $package })
            $provisioned = @($allProvisioned | Where-Object { $_.DisplayName -eq $package })
            if ($installed.Count -eq 0 -and $provisioned.Count -eq 0) { Write-AkariOS ('Package not found: ' + $package) }
            foreach ($entry in $installed) { $installedToRemove += $entry.PackageFullName }
            foreach ($entry in $provisioned) { $provisionedToRemove += $entry.PackageName }
        }

        $deprovisionResults = Invoke-Batch $provisionedToRemove { param($i) try { Remove-AppxProvisionedPackage -Online -PackageName $i -ErrorAction Stop | Out-Null; @{ Target = $i; Ok = $true; Err = '' } } catch { @{ Target = $i; Ok = $false; Err = $_.Exception.Message } } } 10
        foreach ($r in $deprovisionResults) {
            if ($r.Ok) { Write-AkariOS ('Deprovisioned: ' + $r.Target) } else { Write-AkariOS ('Failed to deprovision ' + $r.Target + ': ' + $r.Err) }
        }

        $removeResults = Invoke-Batch $installedToRemove { param($i) try { Remove-AppxPackage -Package $i -AllUsers -ErrorAction Stop; @{ Target = $i; Ok = $true; Err = '' } } catch { @{ Target = $i; Ok = $false; Err = $_.Exception.Message } } } 10
        foreach ($r in $removeResults) {
            if ($r.Ok) { Write-AkariOS ('Removed: ' + $r.Target) } else { Write-AkariOS ('Failed to remove ' + $r.Target + ': ' + $r.Err) }
        }

        # ---- Capabilities (installed ones whose name matches a selected prefix) ------------------------------
        if ($capabilities.Count -gt 0) {
            $allCapabilities = @(Get-WindowsCapability -Online -ErrorAction SilentlyContinue)
            $capabilityNames = @()
            foreach ($prefix in $capabilities) {
                $found = @($allCapabilities | Where-Object { $_.Name -like ($prefix + '*') -and $_.State -eq 'Installed' })
                if ($found.Count -eq 0) { Write-AkariOS ('Capability not found: ' + $prefix) }
                foreach ($entry in $found) { $capabilityNames += $entry.Name }
            }
            $capabilityNames = @($capabilityNames | Select-Object -Unique)
            $capResults = Invoke-Batch $capabilityNames { param($i) try { Remove-WindowsCapability -Online -Name $i -ErrorAction Stop | Out-Null; @{ Target = $i; Ok = $true; Err = '' } } catch { @{ Target = $i; Ok = $false; Err = $_.Exception.Message } } } 5
            foreach ($r in $capResults) {
                if ($r.Ok) { Write-AkariOS ('Removed capability: ' + $r.Target) } else { Write-AkariOS ('Failed to remove capability ' + $r.Target + ': ' + $r.Err) }
            }
        }

        # ---- Optional features: one disable call for every enabled feature -----------------------------------
        if ($optionalFeatures.Count -gt 0) {
            $enabled = @()
            foreach ($feature in $optionalFeatures) {
                $state = Get-WindowsOptionalFeature -Online -FeatureName $feature -ErrorAction SilentlyContinue
                if ($state -and $state.State -eq 'Enabled') { $enabled += $feature } else { Write-AkariOS ('Feature not enabled: ' + $feature) }
            }
            if ($enabled.Count -gt 0) {
                try {
                    Disable-WindowsOptionalFeature -Online -FeatureName $enabled -NoRestart -ErrorAction Stop | Out-Null
                    foreach ($feature in $enabled) { Write-AkariOS ('Disabled feature: ' + $feature) }
                } catch {
                    $err = $_.Exception.Message
                    foreach ($feature in $enabled) { Write-AkariOS ('Failed to disable feature ' + $feature + ': ' + $err) }
                }
            }
        }

        # ---- Special apps (OneNote): stop processes, then run the registered uninstaller ---------------------
        foreach ($special in $specialApps) {
            if ($special -ne 'OneNote') { continue }
            foreach ($procName in 'OneNote', 'ONENOTE', 'ONENOTEM') { Get-Process -Name $procName -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue }
            $uninstalled = $false
            foreach ($root in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall') {
                if (-not (Test-Path $root)) { continue }
                foreach ($key in Get-ChildItem $root -ErrorAction SilentlyContinue | Where-Object { $_.PSChildName -like 'OneNote*' }) {
                    $command = [string](Get-ItemProperty -Path $key.PSPath -ErrorAction SilentlyContinue).UninstallString
                    if (-not $command) { continue }
                    $extra = if ($command -like '*OfficeClickToRun.exe*') { 'DisplayLevel=False' } else { '/silent' }
                    if (Invoke-SilentUninstaller $command $extra) { $uninstalled = $true }
                }
            }
            if ($uninstalled) { Write-AkariOS 'Removed special app: OneNote' } else { Write-AkariOS 'Failed to remove special app OneNote: no working uninstaller was found' }
        }

        # ---- Game Bar protocol redirects (avoid Store prompts after the overlay is gone) ---------------------
        if ($includeGameBarRedirect) {
            $systray = Join-Path $env:SystemRoot 'System32\systray.exe'
            foreach ($protocol in 'ms-gamebar', 'ms-gamebarservices') {
                try {
                    $key = 'Registry::HKEY_CLASSES_ROOT\' + $protocol
                    if (-not (Test-Path $key)) { New-Item -Path $key -Force | Out-Null }
                    Set-ItemProperty -Path $key -Name '(default)' -Value ('URL:' + $protocol) -ErrorAction Stop
                    New-ItemProperty -Path $key -Name 'URL Protocol' -Value '' -PropertyType String -Force | Out-Null
                    New-ItemProperty -Path $key -Name 'NoOpenWith' -Value '' -PropertyType String -Force | Out-Null
                    $commandKey = $key + '\shell\open\command'
                    if (-not (Test-Path $commandKey)) { New-Item -Path $commandKey -Force | Out-Null }
                    Set-ItemProperty -Path $commandKey -Name '(default)' -Value ('"' + $systray + '"') -ErrorAction Stop
                } catch {
                    Write-AkariOS ('Failed to redirect ' + $protocol + ': ' + $_.Exception.Message)
                }
            }
        }

        if ($incomplete) { Write-AkariOS 'Completed (with incomplete steps)' } else { Write-AkariOS 'Completed' }
        """;

    internal const string EdgeBody = """
        Write-AkariOS 'Started'
        $exitCodes = @()
        $uninstalled = $false

        # Edge's setup uninstaller only runs when the legacy Edge stub folder exists. Newer Windows builds no longer
        # ship it, so create it for the run and remove it again afterwards when we created it.
        $legacyEdgePath = Join-Path $env:SystemRoot 'SystemApps\Microsoft.MicrosoftEdge_8wekyb3d8bbwe'
        $createdLegacyStub = $false
        if (-not (Test-Path -LiteralPath $legacyEdgePath)) {
            try {
                New-Item -Path $legacyEdgePath -ItemType Directory -Force -ErrorAction Stop | Out-Null
                New-Item -Path (Join-Path $legacyEdgePath 'MicrosoftEdge.exe') -ItemType File -Force -ErrorAction Stop | Out-Null
                $createdLegacyStub = $true
            } catch { }
        }

        function Stop-EdgeRelated {
            foreach ($service in 'edgeupdate', 'edgeupdatem') { Stop-Service -Name $service -Force -ErrorAction SilentlyContinue }
            $names = @('MicrosoftEdgeUpdate', 'msedge', 'Resume', 'CrossDeviceResume')
            if ($removeWebView2) { $names += @('msedgewebview2', 'WidgetService', 'Widgets', 'WidgetBoard') }
            Get-Process -Name $names -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
        }

        # ---- 1. Run every registered "Microsoft Edge" uninstaller (normal setup.exe or Enterprise MSI) -----------
        $candidates = New-Object System.Collections.Generic.List[string]
        $queuedExes = @()
        foreach ($root in @('HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall')) {
            if (-not (Test-Path -LiteralPath $root)) { continue }
            foreach ($key in Get-ChildItem -LiteralPath $root -ErrorAction SilentlyContinue) {
                $entry = Get-ItemProperty -Path $key.PSPath -ErrorAction SilentlyContinue
                if (-not $entry -or $entry.DisplayName -ne 'Microsoft Edge' -or -not $entry.UninstallString) { continue }
                $command = [string]$entry.UninstallString
                if ($command -match '(?i)msiexec') {
                    if ($command -match '\{[0-9A-Fa-f\-]{36}\}') { $candidates.Add('MSI:' + $Matches[0]) }
                    continue
                }
                $existing = ''
                $exe = $command.Trim()
                if ($exe -match '^"([^"]+)"\s*(.*)$') { $exe = $Matches[1]; $existing = $Matches[2].Trim() } else { $exe = $exe.Trim('"') }
                if (Test-Path -LiteralPath $exe) {
                    $candidates.Add('EXE:' + $exe + '|' + $existing)
                    $queuedExes += $exe.ToLowerInvariant()
                }
            }
        }
        # Fall back to the setup.exe inside each install location when no uninstall entry was usable.
        foreach ($base in @(${env:ProgramFiles(x86)}, $env:ProgramFiles, $env:LOCALAPPDATA)) {
            if (-not $base) { continue }
            $appRoot = Join-Path $base 'Microsoft\Edge\Application'
            if (-not (Test-Path -LiteralPath $appRoot)) { continue }
            foreach ($versionDir in Get-ChildItem -LiteralPath $appRoot -Directory -ErrorAction SilentlyContinue) {
                $setup = Join-Path $versionDir.FullName 'Installer\setup.exe'
                if ((Test-Path -LiteralPath $setup) -and ($queuedExes -notcontains $setup.ToLowerInvariant())) {
                    $candidates.Add('EXE:' + $setup + '|')
                    $queuedExes += $setup.ToLowerInvariant()
                }
            }
        }

        foreach ($candidate in $candidates | Select-Object -Unique) {
            Stop-EdgeRelated
            if ($candidate.StartsWith('MSI:')) {
                $guid = $candidate.Substring(4)
                try {
                    $msi = Start-Process -FilePath (Join-Path $env:SystemRoot 'System32\msiexec.exe') -ArgumentList @('/x', $guid, '/qn', '/norestart') -Wait -PassThru -ErrorAction Stop
                    $exitCodes += $msi.ExitCode
                    $uninstalled = $true
                } catch {
                    $exitCodes += -1
                }
                continue
            }

            $body = $candidate.Substring(4)
            $parts = $body.Split('|', 2)
            $exe = $parts[0]
            $existing = if ($parts.Length -gt 1) { $parts[1] } else { '' }
            if ([string]::IsNullOrWhiteSpace($existing)) { $existing = '--uninstall --system-level --verbose-logging' }
            $extra = ''
            if ($existing -notmatch '--force-uninstall') { $extra += ' --force-uninstall' }
            if ($existing -notmatch '--silent') { $extra += ' --silent' }
            $argLine = ($existing + $extra).Trim()
            try {
                $proc = Start-Process -FilePath $exe -ArgumentList $argLine -Wait -PassThru -ErrorAction Stop
                $exitCodes += $proc.ExitCode
                $uninstalled = $true
            } catch {
                $exitCodes += -1
            }
        }

        # ---- 2. Remove leftover Edge files so the browser is gone even when the uninstaller leaves remnants -------
        Stop-EdgeRelated
        $edgeFolders = @()
        if (${env:ProgramFiles(x86)}) { $edgeFolders += (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge') }
        if ($env:ProgramFiles) { $edgeFolders += (Join-Path $env:ProgramFiles 'Microsoft\Edge') }
        if ($env:LOCALAPPDATA) { $edgeFolders += (Join-Path $env:LOCALAPPDATA 'Microsoft\Edge') }
        foreach ($dir in $edgeFolders) {
            if (Test-Path -LiteralPath $dir) {
                Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
                if (Test-Path -LiteralPath $dir) {
                    # Files may be held briefly by a restarted process; try once more after stopping it.
                    Stop-EdgeRelated
                    Start-Sleep -Seconds 1
                    Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue
                }
            }
        }

        # ---- 3. Shortcuts and the leftover AppX registration ----------------------------------------------------
        foreach ($root in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('CommonDesktopDirectory'), [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('CommonPrograms'))) {
            if (-not $root) { continue }
            Get-ChildItem -Path $root -Filter '*Edge*.lnk' -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
        }

        try {
            $edgePackages = @(Get-AppxPackage -AllUsers -Name 'Microsoft.MicrosoftEdge.Stable' -ErrorAction SilentlyContinue)
            foreach ($pkg in $edgePackages) { Remove-AppxPackage -Package $pkg.PackageFullName -AllUsers -ErrorAction SilentlyContinue }
            $provisionedEdge = @(Get-AppxProvisionedPackage -Online -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -eq 'Microsoft.MicrosoftEdge.Stable' })
            foreach ($pkg in $provisionedEdge) { Remove-AppxProvisionedPackage -Online -PackageName $pkg.PackageName -ErrorAction SilentlyContinue | Out-Null }
        } catch { }
        if ($createdLegacyStub -and (Test-Path -LiteralPath $legacyEdgePath)) { Remove-Item -LiteralPath $legacyEdgePath -Recurse -Force -ErrorAction SilentlyContinue }

        # ---- 4. Registry keys that keep Edge listed -------------------------------------------------------------
        foreach ($regPath in @(
            'HKLM:\SOFTWARE\Microsoft\Edge',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Edge',
            'HKCU:\SOFTWARE\Microsoft\Edge',
            'HKLM:\SOFTWARE\Clients\StartMenuInternet\Microsoft Edge',
            'HKLM:\SOFTWARE\WOW6432Node\Clients\StartMenuInternet\Microsoft Edge',
            'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe',
            'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge',
            'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft Edge')) {
            if (Test-Path -LiteralPath $regPath) { Remove-Item -LiteralPath $regPath -Recurse -Force -ErrorAction SilentlyContinue }
        }

        # ---- 5. Update tasks; WebView2 variant also removes EdgeUpdate / WebView2 / EdgeCore ---------------------
        Get-ScheduledTask -TaskName 'MicrosoftEdgeUpdateTaskMachineCore*' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue
        Get-ScheduledTask -TaskName 'MicrosoftEdgeUpdateTaskMachineUA*' -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue

        if ($removeWebView2) {
            foreach ($service in 'edgeupdate', 'edgeupdatem') {
                if (Get-Service -Name $service -ErrorAction SilentlyContinue) {
                    Stop-Service -Name $service -Force -ErrorAction SilentlyContinue
                    & (Join-Path $env:SystemRoot 'System32\sc.exe') delete $service | Out-Null
                }
            }
            $webViewFolders = @()
            if (${env:ProgramFiles(x86)}) {
                $webViewFolders += (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeUpdate')
                $webViewFolders += (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeWebView')
                $webViewFolders += (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\EdgeCore')
            }
            if ($env:ProgramData) { $webViewFolders += (Join-Path $env:ProgramData 'Microsoft\EdgeUpdate') }
            for ($attempt = 1; $attempt -le 5; $attempt++) {
                $left = @($webViewFolders | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
                if ($left.Count -eq 0) { break }
                Get-Process -Name 'MicrosoftEdgeUpdate', 'msedgewebview2', 'SearchHost', 'WidgetService', 'Widgets', 'WidgetBoard' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
                Start-Sleep -Seconds 2
                foreach ($folder in $left) { Remove-Item -LiteralPath $folder -Recurse -Force -ErrorAction SilentlyContinue }
            }
            foreach ($regPath in @(
                'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate',
                'HKLM:\SOFTWARE\Microsoft\EdgeUpdate',
                'HKCU:\SOFTWARE\Microsoft\EdgeUpdate',
                'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft EdgeWebView',
                'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Microsoft EdgeWebView')) {
                if (Test-Path -LiteralPath $regPath) { Remove-Item -LiteralPath $regPath -Recurse -Force -ErrorAction SilentlyContinue }
            }
        }

        # ---- 6. Legacy "open web search" stub: keep links from handing back to a missing Edge --------------------
        if (-not $removeWebView2) {
            try {
                $stub = Join-Path $env:SystemRoot 'System32\cmd.exe'
                $ifeo = 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\ie_to_edge_stub.exe'
                if (-not (Test-Path $ifeo)) { New-Item -Path $ifeo -Force | Out-Null }
                Set-ItemProperty -Path $ifeo -Name 'Debugger' -Value ($stub + ' /c exit 0') -ErrorAction Stop
            } catch {
                Write-AkariOS ('Failed to set the legacy link redirect: ' + $_.Exception.Message)
            }
        }

        # ---- 7. Report what actually happened (the completion line is logged by AkariOS) --------------------------
        $leftover = @()
        if (${env:ProgramFiles(x86)}) { $leftover += (Join-Path ${env:ProgramFiles(x86)} 'Microsoft\Edge\Application\msedge.exe') }
        if ($env:ProgramFiles) { $leftover += (Join-Path $env:ProgramFiles 'Microsoft\Edge\Application\msedge.exe') }
        if ($env:LOCALAPPDATA) { $leftover += (Join-Path $env:LOCALAPPDATA 'Microsoft\Edge\Application\msedge.exe') }
        $leftover = @($leftover | Where-Object { $_ -and (Test-Path -LiteralPath $_) })
        $codeText = if ($exitCodes.Count -gt 0) { ($exitCodes -join ',') } else { 'none' }
        if ($leftover.Count -gt 0) {
            Write-AkariOS ('Completed (Edge files remain; uninstallers run: ' + $candidates.Count + '; exit codes: ' + $codeText + ')')
        } else {
            Write-AkariOS ('Completed (uninstallers run: ' + $candidates.Count + '; exit codes: ' + $codeText + ')')
        }
        """;

    internal const string OneDriveBody = """
        Write-AkariOS 'Started'

        # Stop the sync client and its helper processes first.
        Get-Process -Name 'OneDrive', 'OneDriveSetup', 'FileCoAuth', 'FileSyncHelper' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue

        # Run OneDrive's own uninstaller from the usual install locations.
        $uninstalled = $false
        $setupCandidates = @(
            (Join-Path $env:SystemRoot 'SysWOW64\OneDriveSetup.exe'),
            (Join-Path $env:SystemRoot 'System32\OneDriveSetup.exe'),
            (Join-Path $env:LOCALAPPDATA 'Microsoft\OneDrive\OneDriveSetup.exe'),
            (Join-Path $env:LOCALAPPDATA 'Microsoft\OneDrive\Update\OneDriveSetup.exe')
        )
        foreach ($setup in $setupCandidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -Unique) {
            try {
                Start-Process -FilePath $setup -ArgumentList '/uninstall' -Wait -ErrorAction Stop | Out-Null
                $uninstalled = $true
            } catch {
                Write-AkariOS ('Failed to run the OneDrive uninstaller at ' + $setup + ': ' + $_.Exception.Message)
            }
        }

        # Remove the per-user client folder and shortcuts. Files in the user's synced OneDrive folder are left alone.
        $oneDriveDirs = @((Join-Path $env:LOCALAPPDATA 'Microsoft\OneDrive'))
        if ($env:ProgramFiles) { $oneDriveDirs += (Join-Path $env:ProgramFiles 'Microsoft OneDrive') }
        if (${env:ProgramFiles(x86)}) { $oneDriveDirs += (Join-Path ${env:ProgramFiles(x86)} 'Microsoft OneDrive') }
        foreach ($dir in $oneDriveDirs) {
            if ($dir -and (Test-Path -LiteralPath $dir)) { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
        }
        foreach ($root in @([Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('CommonDesktopDirectory'), [Environment]::GetFolderPath('Programs'), [Environment]::GetFolderPath('CommonPrograms'))) {
            if (-not $root) { continue }
            Get-ChildItem -Path $root -Filter '*OneDrive*.lnk' -Recurse -ErrorAction SilentlyContinue | Remove-Item -Force -ErrorAction SilentlyContinue
        }

        # Unregister the OneDrive update, reporting and startup tasks.
        foreach ($taskName in @('OneDrive Standalone Update Task*', 'OneDrive Reporting Task*', 'OneDrive Startup Task*')) {
            Get-ScheduledTask -TaskName $taskName -ErrorAction SilentlyContinue | Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue
        }

        # Remove the per-user client settings and the Explorer namespace registration.
        foreach ($regPath in @(
            'HKCU:\Software\Microsoft\OneDrive',
            'HKCU:\Software\Classes\CLSID\{018D5C66-4533-4307-9B53-224DE2ED1FE6}',
            'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace\{018D5C66-4533-4307-9B53-224DE2ED1FE6}')) {
            if (Test-Path $regPath) { Remove-Item -Path $regPath -Recurse -Force -ErrorAction SilentlyContinue }
        }

        if ($uninstalled) { Write-AkariOS 'Completed' } else { Write-AkariOS 'Completed (OneDrive uninstaller was not found or did not run)' }
        """;
}
