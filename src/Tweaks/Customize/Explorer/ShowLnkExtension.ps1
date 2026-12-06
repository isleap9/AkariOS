# From the native app (ADR 0014, N5). From Microsoft's MSDN Magazine (November 2000, "Windows 2000 Registry"): HKCR\lnkfile's
# NeverShowExt (an empty String) hides .lnk on shortcuts even with extensions shown; Windows has it, so Revert writes it back.
@{
    Id          = 'explorer-show-lnk-extension'
    Name        = 'Show .lnk on shortcuts'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'With file extensions shown, shortcuts show theirs too (Game.lnk), so a shortcut can''t pass for the program itself. Desktop and Start menu shortcuts show it as well.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Classes\lnkfile'; Name = 'NeverShowExt'; Type = 'String'; Value = $null; Default = '' }
    )
}
