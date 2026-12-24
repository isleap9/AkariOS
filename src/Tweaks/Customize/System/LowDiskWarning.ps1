# From ZOICWARE (https://github.com/zoicware/ZOICWARE, MIT) src\RegTweaks.txt "Disable low disk space checks".
@{
    Id          = 'system-no-low-disk-warning'
    Name        = 'No low disk space warnings'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Stops Explorer from checking free space and showing "low disk space" warnings. Low-space bars still appear in the drives list.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer'; Name = 'NoLowDiskSpaceChecks'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
