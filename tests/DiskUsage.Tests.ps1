$Root = Join-Path (Split-Path $PSScriptRoot) 'src'
$Core = Join-Path $Root 'Core'

# Disk space (Core\DiskUsage.ps1, the native DiskUsage): a scan of a folder tree under TestDrive:, links not followed,
# Stop keeping what was read, the sizes and shares as text
Describe 'Disk space' {
    . "$Core\DiskUsage.ps1"
    $tree = "$TestDrive\drive"
    function New-File([string]$Path, [int]$Size) { New-Item (Split-Path $Path) -ItemType Directory -Force | Out-Null; [IO.File]::WriteAllBytes($Path, [byte[]]::new($Size)) }
    New-File "$tree\root.bin" 10
    New-File "$tree\Big\a.bin" 3000
    New-File "$tree\Big\deep\b.bin" 2000
    New-File "$tree\Small\c.bin" 1000
    New-Item "$tree\Empty" -ItemType Directory | Out-Null
    # a junction back to Big: not followed, so Big is counted once
    cmd /c mklink /J "$tree\Link" "$tree\Big" | Out-Null

    It 'adds up each folder under the root, biggest first, and lists the biggest files' {
        $s = Get-AkariDiskUsage $tree
        "$($s.Bytes)|$($s.Files)|$($s.Stopped)" | Should Be '6010|4|False'
        (@($s.Folders) | ForEach-Object { "$($_.Name)=$($_.Bytes)/$($_.Files)" }) -join ',' | Should Be 'Big=5000/2,Small=1000/1,Empty=0/0'
        (@($s.LargestFiles) | ForEach-Object { $_.Name }) -join ',' | Should Be 'a.bin,b.bin,c.bin,root.bin'
    }

    It 'keeps only the biggest files' {
        $AkariDiskLargestCount = 2
        (@((Get-AkariDiskUsage $tree).LargestFiles) | ForEach-Object { $_.Name }) -join ',' | Should Be 'a.bin,b.bin'
    }

    It 'stops when asked, keeping what was read' {
        $shared = [hashtable]::Synchronized(@{ Stop = $true })
        $s = Get-AkariDiskUsage $tree $shared
        "$($s.Stopped)|$($s.Files)|$(@($s.Folders).Count)|$($shared.Seen)" | Should Be 'True|1|0|1'
    }

    It 'writes sizes and shares as Explorer does' {
        Format-AkariBytes 512 | Should Be '512 bytes'
        Format-AkariBytes 1536 | Should Match '^1[.,]5 KB$'
        Format-AkariBytes (200MB) | Should Be '200 MB'
        Get-AkariDiskShare 25 100 | Should Be '25 %'
        Get-AkariDiskShare 1 1000 | Should Be '<1 %'
        Get-AkariDiskShare 0 1000 | Should Be '0 %'
        Get-AkariDiskShare 1 0 | Should Be ''
    }
}
