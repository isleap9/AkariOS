# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia), ShortcutsSuffix:
# a naming template so a new shortcut is named "%s" instead of "%s - Shortcut".
@{
    Id          = 'explorer-no-shortcut-suffix'
    Name        = 'No "- Shortcut" suffix on new shortcuts'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'A new shortcut takes the target''s name with no "- Shortcut" added. Shortcuts already made keep their names.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\NamingTemplates'; Name = 'ShortcutNameTemplate'; Type = 'String'; Value = '%s.lnk'; Default = $null }
    )
}
