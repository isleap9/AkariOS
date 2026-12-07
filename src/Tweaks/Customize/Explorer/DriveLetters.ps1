# Ported from Raphire's Win11Debloat (MIT) Regfiles/Show_Drive_Letters_Last, Show_Drive_Letters_First,
# Show_Network_Drive_Letters_First and Hide_Drive_Letters: Explorer\ShowDriveLettersFirst, 0 after the drive's name
# (Windows' default), 4 before it, 1 only the network drives' letters first, 2 no letters at all. Missing is Windows'
# own setting: 0 behaves the same as missing, so the Default deletes the value.
@{
    Id          = 'explorer-drive-letters'
    Name        = 'Drive letters in This PC'
    Section     = 'Customize'
    Category    = 'Explorer'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'Where File Explorer shows a drive''s letter: after its name (Windows'' default), before it, only network drives first, or not at all.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer'; Name = 'ShowDriveLettersFirst'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'After the name (Windows default)' }
        @{ Value = 4; Label = 'Before the name' }
        @{ Value = 1; Label = 'Network drives first' }
        @{ Value = 2; Label = 'Hidden' }
    )
    Recommended = 4
    Default     = $null
}
