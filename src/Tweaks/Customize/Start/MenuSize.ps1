# From WinMint's Customize catalog: the size the Windows 11 24H2/25H2/26H2 Start menu opens at.
# Small is the AkariOS pick (the old Compact new Start menu's size).
@{
    Id          = 'start-menu-size'
    Name        = 'Start menu size'
    Section     = 'Customize'
    Category    = 'Start'
    Kind        = 'Choice'
    Risk        = 'Safe'
    AkariOS     = $true
    Requires    = 'Win11-24H2'
    Explorer    = $true
    Description = 'Sets how large the Start menu opens: Automatic (Windows picks a size for the screen), Small or Large. Windows 11 24H2 and newer.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Start'; Name = 'StartMenuSize'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'Automatic (Windows default)' }
        @{ Value = 1; Label = 'Small' }
        @{ Value = 2; Label = 'Large' }
    )
    Recommended = 1
    Default     = $null
}
