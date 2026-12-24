# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings.
@{
    Id          = 'system-black-console'
    Name        = 'Black PowerShell console'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Makes Windows PowerShell open with a black background and light text instead of the stock blue console background.'
    Registry    = @(
        @{ Path = 'HKCU:\Console\%SystemRoot%_System32_WindowsPowerShell_v1.0_powershell.exe'; Name = 'ScreenColors'; Type = 'DWord'; Value = 15; Default = 86 }
    )
}
