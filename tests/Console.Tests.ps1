$Core = Join-Path (Join-Path (Split-Path $PSScriptRoot) 'src') 'Core'

Describe 'Console colours and formatting' {
    . "$Core\Log.ps1"

    It 'gives a 24-bit escape for a known colour, nothing for an unknown one' {
        Get-AkariConsoleEscape 'Logo' | Should Be "$([char]27)[38;2;255;45;58m"
        Get-AkariConsoleEscape 'Nope' | Should Be ''
    }

    It 'formats usage as used / total (GiB) with a percent' {
        Format-AkariUsage 3.42GB 8GB | Should Be '3.42 GiB / 8.00 GiB (43%)'
        Format-AkariUsage 0 0 | Should Be '0.00 GiB / 0.00 GiB (0%)'
    }

    It 'formats uptime in days, hours and minutes, dropping the empty parts' {
        Format-AkariUptime ([TimeSpan]::FromMinutes(10)) | Should Be '10 mins'
        Format-AkariUptime ([TimeSpan]::FromMinutes(1)) | Should Be '1 min'
        Format-AkariUptime (New-TimeSpan -Days 2 -Hours 0 -Minutes 5) | Should Be '2 days, 5 mins'
        Format-AkariUptime ([TimeSpan]::FromSeconds(30)) | Should Be 'less than a minute'
    }

    It 'formats a download as done / total MB, or just done without a size' {
        Format-AkariDownloaded 3.21MB 13.13MB | Should Be '3.21 MB / 13.13 MB'
        Format-AkariDownloaded 3.21MB 0 | Should Be '3.21 MB'
    }
}

Describe 'Get-AkariFetchLines (the banner''s facts)' {
    . "$Core\Log.ps1"
    $now = [datetime]'2026-12-07 10:00:00'
    $facts = @{ Is64 = $true; Threads = 16; Product = 'Windows 10 Pro'; Release = '26H2'; Build = '26300'; Ubr = 9974
        Maker = 'ASUS'; Model = 'System Product Name'; BoardMaker = 'ASUSTeK'; Board = 'TUF B550'
        Cpu = 'AMD Ryzen 7 5800X 8-Core Processor'; CpuMHz = 3800; Gpus = @('NVIDIA GeForce RTX 5070')
        Resolution = '1920x1080'; MemTotal = 8GB; MemFree = 4GB; Drive = 'C:'; DiskTotal = 100GB; DiskFree = 40GB
        Boot = $now.AddMinutes(-36); Installed = [datetime]'2026-10-20' }

    It 'renames Windows 10 to 11 on build 22000+, shows release and bitness' {
        $l = Get-AkariFetchLines $facts $now
        ($l | Where-Object { $_.Label -eq 'OS' }).Value | Should Be 'Windows 11 Pro 26H2 [64-bit]'
    }

    It 'drops a firmware placeholder model but keeps a real one' {
        ((Get-AkariFetchLines $facts $now) | Where-Object { $_.Label -eq 'Host' }).Value | Should Be 'ASUS'
        $real = $facts.Clone(); $real.Model = 'TUF Gaming'
        ((Get-AkariFetchLines $real $now) | Where-Object { $_.Label -eq 'Host' }).Value | Should Be 'ASUS TUF Gaming'
    }

    It 'adds the CPU clock and threads, and the usage lines' {
        $l = Get-AkariFetchLines $facts $now
        ($l | Where-Object { $_.Label -eq 'CPU' }).Value | Should Be 'AMD Ryzen 7 5800X 8-Core Processor @ 3.8 GHz (16 threads)'
        ($l | Where-Object { $_.Label -eq 'Memory' }).Value | Should Be '4.00 GiB / 8.00 GiB (50%)'
        ($l | Where-Object { $_.Label -eq 'Disk (C:)' }).Value | Should Be '60.00 GiB / 100.00 GiB (60%)'
        ($l | Where-Object { $_.Label -eq 'Uptime' }).Value | Should Be '36 mins'
    }

    It 'numbers a second GPU and leaves out a fact that was not read' {
        $two = $facts.Clone(); $two.Gpus = @('Intel UHD', 'NVIDIA RTX 5070'); $two.Remove('Resolution')
        $l = Get-AkariFetchLines $two $now
        ($l | Where-Object { $_.Label -eq 'GPU' }).Value | Should Be 'Intel UHD'
        ($l | Where-Object { $_.Label -eq 'GPU 2' }).Value | Should Be 'NVIDIA RTX 5070'
        @($l | Where-Object { $_.Label -eq 'Resolution' }).Count | Should Be 0
    }
}

Describe 'ConvertTo-AkariBarLine (the progress bar)' {
    . "$Core\Log.ps1"

    It 'fills the bar to the percentage and shows it' {
        $seg = ConvertTo-AkariBarLine 'Working' 1 4 '' 100
        $text = (@($seg | ForEach-Object { $_.Text }) -join '')
        $text | Should Match '25%'
        @($seg | Where-Object { $_.Text -match [char]0x2588 }).Count | Should BeGreaterThan 0
        @($seg | Where-Object { $_.Text -match [char]0x2591 }).Count | Should BeGreaterThan 0
    }

    It 'shows no percentage without a total' {
        (@((ConvertTo-AkariBarLine 'D' 5 0 '' 100) | ForEach-Object { $_.Text }) -join '') | Should Not Match '%'
    }

    It 'cuts the detail with an ellipsis to fit the width' {
        $seg = ConvertTo-AkariBarLine 'D' 1 2 ('x' * 200) 100
        $text = (@($seg | ForEach-Object { $_.Text }) -join '')
        $text.Length | Should BeLessThan 101
        $text | Should Match ([char]0x2026)
    }
}

Describe 'ConvertTo-AkariBannerRows (logo beside the facts)' {
    . "$Core\Log.ps1"
    $art = @('..  ..', '..  ..', '......')
    $lines = @(@{ Label = 'OS'; Value = 'Windows 11' }, @{ Label = 'CPU'; Value = 'Ryzen' })

    It 'puts the user@pc header, a rule and the facts beside the logo when it fits' {
        $rows = ConvertTo-AkariBannerRows $art $lines 'me' 'PC' 120
        $flat = @($rows | ForEach-Object { (@($_ | ForEach-Object { $_.Text }) -join '') })
        ($flat -join "`n") | Should Match 'me@PC'
        # the facts sit on the same rows as the logo (side by side), so a row carries both
        @($flat | Where-Object { $_ -match 'Windows 11' }).Count | Should Be 1
        @($flat | Where-Object { $_ -match 'Windows 11' })[0] | Should Match ([char]0x2588)
    }

    It 'stacks the logo over the facts when the width is too small' {
        $rows = ConvertTo-AkariBannerRows $art $lines 'me' 'PC' 20
        $flat = @($rows | ForEach-Object { (@($_ | ForEach-Object { $_.Text }) -join '') })
        # no row has both a logo block and a fact value
        @($flat | Where-Object { $_ -match [char]0x2588 -and $_ -match 'Windows 11' }).Count | Should Be 0
    }
}
