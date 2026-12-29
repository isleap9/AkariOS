# Live Windows system info for the dashboard.

function Get-BridgeSystemInfo {
    $os = $null
    try { $os = Get-CimInstance Win32_OperatingSystem -ErrorAction Stop | Select-Object -First 1 } catch { }
    $cpus = @()
    try { $cpus = @(Get-CimInstance Win32_Processor -ErrorAction Stop) } catch { }
    $gpus = @()
    try { $gpus = @(Get-CimInstance Win32_VideoController -ErrorAction Stop | Where-Object { $_.Name }) } catch { }
    $disk = $null
    try { $disk = Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$env:SystemDrive'" -ErrorAction Stop | Select-Object -First 1 } catch { }

    $cpuName = ''
    $cores = 0
    $threads = 0
    $loadValues = @()
    foreach ($c in $cpus) {
        if (-not $cpuName -and $c.Name) { $cpuName = ([regex]::Replace([string]$c.Name, '\s+', ' ')).Trim() }
        $cores += [int]$c.NumberOfCores
        $threads += [int]$c.NumberOfLogicalProcessors
        if ($null -ne $c.LoadPercentage) { $loadValues += [double]$c.LoadPercentage }
    }
    $cpuLoad = if ($loadValues.Count -gt 0) { [int][math]::Round(($loadValues | Measure-Object -Average).Average) } else { 0 }

    $gpuName = (@($gpus | ForEach-Object { ([string]$_.Name).Trim() } | Where-Object { $_ } | Select-Object -Unique) -join ' + ')

    $memTotalKb = if ($os -and $os.TotalVisibleMemorySize) { [double]$os.TotalVisibleMemorySize } else { 0 }
    $memFreeKb = if ($os -and $os.FreePhysicalMemory) { [double]$os.FreePhysicalMemory } else { 0 }
    $memUsedKb = [math]::Max([double]0, $memTotalKb - $memFreeKb)
    $memPercent = if ($memTotalKb -gt 0) { [int][math]::Round($memUsedKb / $memTotalKb * 100) } else { 0 }

    $diskLetter = if ($disk) { [string]$disk.DeviceID } else { [string]$env:SystemDrive }
    $diskSize = if ($disk -and $disk.Size) { [double]$disk.Size } else { 0 }
    $diskFree = if ($disk -and $disk.FreeSpace) { [double]$disk.FreeSpace } else { 0 }
    $diskUsed = [math]::Max([double]0, $diskSize - $diskFree)
    $diskPercent = if ($diskSize -gt 0) { [int][math]::Round($diskUsed / $diskSize * 100) } else { 0 }

    $processes = 0
    try { $processes = @(Get-Process -ErrorAction SilentlyContinue).Count } catch { }

    $restore = $null
    try { $restore = Get-AkariRestorePoint } catch { }
    $restoreText = if ($restore) { 'AkariOS restore point ready' } else { 'No restore point yet' }

    $osName = if ($os -and $os.Caption) { ([string]$os.Caption) -replace '^Microsoft\s+', '' } else { 'Windows' }
    [ordered]@{
        os            = $osName
        cpu           = $cpuName
        gpu           = $gpuName
        cores         = $cores
        threads       = $threads
        cpuLoad       = $cpuLoad
        ramUsedGb     = [math]::Round($memUsedKb / 1MB, 1)
        ramTotalGb    = [math]::Round($memTotalKb / 1MB, 1)
        ramPercent    = $memPercent
        processes     = $processes
        diskLetter    = $diskLetter
        diskUsedGb    = [math]::Round($diskUsed / 1GB, 0)
        diskFreeGb    = [math]::Round($diskFree / 1GB, 0)
        diskPercent   = $diskPercent
        restorePoint  = $restoreText
    }
}
