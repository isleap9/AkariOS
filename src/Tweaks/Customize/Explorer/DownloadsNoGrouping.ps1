# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# FolderGroupBy: the Downloads folder type's top view set to no grouping, sorted by name. Windows has no such key, so
# Revert deletes it. On Apply, After also forgets the views Explorer already saved for Downloads (its Bags), so the
# folder opens ungrouped at once.
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\FolderTypes\{885a186e-a440-4ada-812b-db871b942259}'
$v = "$k\TopViews\{00000000-0000-0000-0000-000000000000}"
@{
    Id          = 'explorer-downloads-no-grouping'
    Name        = 'Downloads not grouped by date'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'The Downloads folder lists files by name and date as plain rows instead of grouping them under Today, Yesterday, Last week and other headings.'
    Registry    = @(
        @{ Path = $v; Name = 'ColumnList'; Type = 'String'; Value = 'System.Null'; Default = $null }
        @{ Path = $v; Name = 'GroupBy'; Type = 'String'; Value = 'System.Null'; Default = $null }
        @{ Path = $v; Name = 'LogicalViewMode'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = $v; Name = 'Name'; Type = 'String'; Value = 'NoName'; Default = $null }
        @{ Path = $v; Name = 'Order'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = $v; Name = 'PrimaryProperty'; Type = 'String'; Value = 'System.ItemNameDisplay'; Default = $null }
        @{ Path = $v; Name = 'SortByList'; Type = 'String'; Value = 'prop:System.ItemNameDisplay'; Default = $null }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
    After       = {
        if ($AkariMode -ne 'Apply') { return }
        $bags = Resolve-AkariRegPath 'HKCU:\Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags'
        foreach ($bag in @(Get-ChildItem -LiteralPath $bags -ErrorAction SilentlyContinue)) {
            $view = Join-Path $bag.PSPath 'Shell\{885A186E-A440-4ADA-812B-DB871B942259}'
            if (Test-Path -LiteralPath $view) { Remove-Item -LiteralPath $view -Recurse -Force }
        }
    }
}
