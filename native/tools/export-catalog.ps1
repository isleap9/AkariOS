# Builds native/data/catalog.json from src/UI/*.psd1 and the metadata of src/Tweaks/**/*.ps1.
# This is the Rust app's first catalogue snapshot: only the metadata the UI draws (id, name, section,
# category, kind, choices, badges, marks), read from the PowerShell data files as they are.
param(
    [string]$Root = (Join-Path $PSScriptRoot '..\..\src'),
    [string]$Out = (Join-Path $PSScriptRoot '..\data\catalog.json')
)
$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).Path
if (-not [System.IO.Path]::IsPathRooted($Out)) { $Out = [System.IO.Path]::GetFullPath((Join-Path (Get-Location) $Out)) }

function Convert-AstValue($node) {
    if ($null -eq $node) { return $null }
    switch ($node.GetType().Name) {
        'StringConstantExpressionAst' { return $node.Value }
        'ConstantExpressionAst' { return $node.Value }
        'ExpandableStringExpressionAst' { return $node.Value }
        'VariableExpressionAst' {
            switch ($node.VariablePath.UserPath) {
                'true' { return $true }
                'false' { return $false }
                'null' { return $null }
                default { return $null }
            }
        }
        'ArrayLiteralAst' {
            $list = [System.Collections.Generic.List[object]]::new()
            foreach ($e in $node.Elements) { $list.Add((Convert-AstValue $e)) }
            return , $list.ToArray()
        }
        'ArrayExpressionAst' {
            $list = [System.Collections.Generic.List[object]]::new()
            foreach ($st in $node.SubExpression.Statements) {
                $v = Convert-AstValue $st
                if ($null -ne $v) { $list.Add($v) }
            }
            return , $list.ToArray()
        }
        'HashtableAst' {
            $h = [ordered]@{}
            foreach ($kv in $node.KeyValuePairs) {
                $k = Convert-AstValue $kv.Item1
                if ($k -is [string]) { $h[$k] = Convert-AstValue $kv.Item2 }
            }
            return $h
        }
        'ParenExpressionAst' { return Convert-AstValue $node.Pipeline }
        'PipelineAst' {
            if ($node.PipelineElements.Count -eq 1) {
                $el = $node.PipelineElements[0]
                if ($el -is [System.Management.Automation.Language.CommandExpressionAst]) { return Convert-AstValue $el.Expression }
            }
            return $null
        }
        'CommandExpressionAst' { return Convert-AstValue $node.Expression }
        'UnaryExpressionAst' {
            $v = Convert-AstValue $node.Child
            switch ([string]$node.TokenKind) {
                'Not' { return -not [bool]$v }
                'Minus' { return -[int]$v }
                default { return $v }
            }
        }
        'ConvertExpressionAst' { return Convert-AstValue $node.Child }
        'ScriptBlockExpressionAst' { return $null }
        default { return $null }
    }
}

function Parse-File($path) {
    $tokens = $null; $errors = $null
    $ast = [System.Management.Automation.Language.Parser]::ParseFile($path, [ref]$tokens, [ref]$errors)
    return $ast
}

# A hashtable variable assigned in a script (e.g. $AkariSectionIcons = @{ ... })
function Get-ScriptMap($path, [string]$name) {
    $ast = Parse-File $path
    $assign = $ast.Find({
        param($n)
        $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and
        $n.Left -is [System.Management.Automation.Language.VariableExpressionAst] -and
        $n.Left.VariablePath.UserPath -eq $name
    }, $true)
    if (-not $assign) { return $null }
    return Convert-AstValue $assign.Right
}

function Get-ScriptValue($path, [string]$name) {
    $ast = Parse-File $path
    $assign = $ast.Find({
        param($n)
        $n -is [System.Management.Automation.Language.AssignmentStatementAst] -and
        $n.Left -is [System.Management.Automation.Language.VariableExpressionAst] -and
        $n.Left.VariablePath.UserPath -eq $name
    }, $true)
    if (-not $assign) { return $null }
    return Convert-AstValue $assign.Right
}

$version = [string](Get-ScriptValue (Join-Path $Root 'Core\Version.ps1') 'AkariVersion')
$categories = @((Import-PowerShellDataFile (Join-Path $Root 'UI\Categories.psd1')).Categories)
$quick = @((Import-PowerShellDataFile (Join-Path $Root 'UI\QuickToggles.psd1')).Groups)
$catGlyphs = Get-ScriptMap (Join-Path $Root 'UI\Cards.ps1') 'AkariCategoryGlyphs'
$sectionIcons = Get-ScriptMap (Join-Path $Root 'UI\Cards.ps1') 'AkariSectionIcons'
$sectionHeaders = Get-ScriptMap (Join-Path $Root 'UI\Catalogue.ps1') 'AkariCatalogueHeaders'
$sectionOrder = @((Get-ScriptValue (Join-Path $Root 'UI\Catalogue.ps1') 'AkariCatalogueSections'))

$tweaks = [System.Collections.Generic.List[object]]::new()
$skipped = 0
$files = Get-ChildItem -LiteralPath (Join-Path $Root 'Tweaks') -Recurse -File -Filter '*.ps1' | Sort-Object FullName
foreach ($f in $files) {
    $rel = $f.FullName.Substring((Join-Path $Root 'Tweaks').Length).TrimStart('\')
    $parts = $rel -split '\\'
    # one-file tweaks only: <Section>/<Category>/<file>.ps1 (helper files under Files/ are skipped)
    if ($parts.Count -ne 3) { continue }
    $ast = Parse-File $f.FullName
    $hts = $ast.FindAll({ param($n) $n -is [System.Management.Automation.Language.HashtableAst] }, $true)
    $d = $null
    foreach ($ht in $hts) {
        $v = Convert-AstValue $ht
        if ($v -is [System.Collections.IDictionary] -and $v.Contains('Id')) { $d = $v; break }
    }
    if (-not $d) { continue }
    if (-not $d -or -not $d.id) { $skipped++; continue }
    $kind = if ($d.kind) { [string]$d.kind } else { 'Toggle' }
    if ($kind -notin 'Toggle', 'Choice', 'Action') { $kind = 'Toggle' }
    $choices = @()
    if ($kind -eq 'Choice' -and $d.choices) {
        foreach ($c in @($d.choices)) {
            if ($c -is [System.Collections.IDictionary]) {
                $choices += [ordered]@{ value = [string]$c.Value; label = if ($c.Label) { [string]$c.Label } else { [string]$c.Value } }
            }
        }
    }
    $risk = [string]$d.risk
    if ($risk -notin 'Safe', 'Caution', 'Advanced') { $risk = 'Safe' }
    $desc = if ($d.description) { [string]$d.description } else { '' }
    $markSafe = [bool]$d.SafeMode
    $markReboot = [bool]$d.Restarts
    [string[]]$req = @(if ($d.requires) { @($d.requires) | ForEach-Object { [string]$_ } })
    [object[]]$choiceList = @($choices)
    $tweaks.Add([ordered]@{
        id          = [string]$d.id
        name        = if ($d.name) { [string]$d.name } else { [string]$d.id }
        description = $desc
        section     = if ($d.section) { [string]$d.section } else { $parts[0] }
        category    = if ($d.category) { [string]$d.category } else { $parts[1] }
        kind        = $kind
        risk        = $risk
        akarios     = [bool]$d.AkariOS
        guided      = if ($null -ne $d.Guided) { [bool]$d.Guided } else { $true }
        requires    = $req
        choices     = $choiceList
        default     = if ($null -ne $d.default) { [string]$d.default } else { '' }
        recommended = if ($null -ne $d.recommended) { [string]$d.recommended } else { '' }
        button      = if ($d.button) { [string]$d.button } else { '' }
        appType     = if ($d.appType) { [string]$d.appType } else { '' }
        safeMode    = $markSafe
        reboot      = $markReboot
        needsReboot = [bool]$d.Reboot
    })
}

# Sections in the catalogue's order (plus any extra sections the Tweak files name, by name).
$seen = [System.Collections.Generic.HashSet[string]]::new()
$sections = [System.Collections.Generic.List[object]]::new()
foreach ($s in @($sectionOrder) + @($tweaks | ForEach-Object { $_.section } | Sort-Object -Unique)) {
    if (-not $seen.Add([string]$s)) { continue }
    $n = @($tweaks | Where-Object { $_.section -eq $s }).Count
    if ($n -eq 0) { continue }
    $cats = @($tweaks | Where-Object { $_.section -eq $s } | ForEach-Object { $_.category } | Sort-Object -Unique)
    $sections.Add([ordered]@{
        section = [string]$s
        header  = if ($sectionHeaders.Contains($s)) { [string]$sectionHeaders[$s] } else { [string]$s }
        icon    = if ($sectionIcons.Contains($s)) { [string]$sectionIcons[$s] } else { 'settings' }
        count   = $n
        categories = @($cats)
    })
}

$groupsRaw = @((Import-PowerShellDataFile (Join-Path $Root 'UI\SettingGroups.psd1')).Groups)
$groupList = @()
foreach ($g in $groupsRaw) {
    $groupList += [ordered]@{ page = [string]$g.Page; name = [string]$g.Name; tweaks = @([string[]]@($g.Tweaks)) }
}

$categoryList = @()
foreach ($c in $categories) {
    $icon = if ($catGlyphs.Contains($c.Category)) { [string]$catGlyphs[$c.Category] } else { 'settings' }
    $categoryList += [ordered]@{
        section = [string]$c.Section; category = [string]$c.Category; group = [string]$c.Group; line = [string]$c.Line; icon = $icon
    }
}

$quickList = @()
foreach ($g in $quick) {
    $quickList += [ordered]@{
        name = [string]$g.Name; icon = [string]$g.Icon; column = [int]$g.Column; tweaks = @($g.Tweaks | ForEach-Object { [string]$_ })
    }
}

$data = [ordered]@{
    version    = $version
    sections   = @($sections)
    categories = @($categoryList)
    settingGroups = @($groupList)
    quickGroups = @($quickList)
    tweaks     = @($tweaks)
}
$json = $data | ConvertTo-Json -Depth 8 -Compress
[System.IO.File]::WriteAllText($Out, $json, [System.Text.UTF8Encoding]::new($false))
Write-Host "Catalog: $($tweaks.Count) tweaks, $($sections.Count) sections, $($categoryList.Count) category rows, $($quickList.Count) quick groups -> $Out ($([math]::Round($json.Length/1KB)) KB)"
