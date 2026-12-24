# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'explorer-typing-behavior'
    Name        = 'Typing in a folder view'
    Section     = 'Customize'
    Category    = 'Explorer'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Chooses whether typing in a folder jumps to the matching file or folder, or moves your text into the search box.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TypeAhead'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'Jump to the typed item' }
        @{ Value = 1; Label = 'Type into the search box' }
    )
    Recommended = 0
    Default     = $null
}
