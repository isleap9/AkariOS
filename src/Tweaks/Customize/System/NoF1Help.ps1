# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# F1HelpPage: an empty per-user registration of the help type library, so F1 no longer opens "How to get help in
# Windows" in the browser. Windows has no such key, so Revert deletes it.
$k = 'HKCU:\Software\Classes\Typelib\{8cec5860-07a1-11d9-b15e-000d56bfe6ee}'
@{
    Id          = 'system-no-f1-help'
    Name        = 'F1 doesn''t open help'
    Section     = 'Customize'
    Category    = 'System'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Pressing F1 on the desktop or in File Explorer no longer opens a "get help" web search in the browser.'
    Registry    = @(
        @{ Path = "$k\1.0\0\win64"; Name = '(default)'; Type = 'String'; Value = ''; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
