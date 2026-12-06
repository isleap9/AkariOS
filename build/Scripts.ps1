# Builds AkariOS's individual scripts, like the old AkariOS-Ultimate pack: one self-contained .ps1 per Tweak that runs
# alone (it asks for admin, shows a menu: Apply / Windows default, a Choice's values, an Action's button), made from the
# Tweak's own file and only the Core functions it uses, pasted in. The release ships them as AkariOS-Scripts-<version>.zip
# (.github/workflows/release.yml); nothing it makes is committed. Dev-only, never in the app's zip.
#   powershell -NoProfile -ExecutionPolicy Bypass -File build\Scripts.ps1 [-Out <folder>] [-Zip <file.zip>]
# What gets a script: every one-file Tweak but One-click's own steps (Section OneClick) and the app installs, which are
# one menu, Tweaks\Apps\Install\Installers.ps1; the Remove apps Groups (Store apps, Optional features, Windows features)
# are one script each, listing what is on the PC. Every Files folder under Tweaks is copied to the same place, and
# OneClick\ next to Tweaks\ (two Tweaks read OneClick\img.jpg and the timer resolution service's source from there).
# The scripts' own code: build\Scripts\ (Common.ps1 in every one; Tweak.ps1, Group.ps1, Installers.ps1 the main parts).
param(
    [string]$Out = (Join-Path (Split-Path $PSScriptRoot) 'dist\AkariOS-Scripts'),
    [string]$Zip,
    [string]$Src = (Join-Path (Split-Path $PSScriptRoot) 'src')
)
$ErrorActionPreference = 'Stop'
$Src = (Resolve-Path $Src).Path
$tweaksRoot = Join-Path $Src 'Tweaks'
$templates = Join-Path $PSScriptRoot 'Scripts'
foreach ($f in 'Log', 'Registry', 'System', 'Loader', 'Version') { . (Join-Path $Src "Core\$f.ps1") }

# ---- every Core function and top-level $Akari variable, by name (case-insensitive), in file order: what a script may
# need. Not Compat / Legacy (the legacy tweaks' shims) nor the Unattend Generator.
$AkariScriptSkipFiles = 'Compat.ps1', 'Legacy.ps1', 'Unattend.ps1'
# guarded by Get-Command in the Runner and only for the app's Undo: left out, so every script doesn't carry them
$AkariScriptSkipFunctions = 'Get-AkariOriginalRows', 'Add-AkariOriginal', 'Add-AkariHistoryBefore'
$funcs = [ordered]@{}
$vars = [ordered]@{}
$coreFiles = @(Get-ChildItem (Join-Path $Src 'Core') -Filter *.ps1 | Where-Object { $_.Name -notin $AkariScriptSkipFiles } | Sort-Object Name) +
    @(Get-Item (Join-Path $Src 'Core\Iso\Image.ps1'))
foreach ($file in $coreFiles) {
    $rel = $file.FullName.Substring($Src.Length + 1)
    $lines = [IO.File]::ReadAllLines($file.FullName)
    $ast = [Management.Automation.Language.Parser]::ParseFile($file.FullName, [ref]$null, [ref]$null)
    foreach ($s in $ast.EndBlock.Statements) {
        # the comment lines right above it go with it
        $top = $s.Extent.StartLineNumber - 1
        while ($top -gt 0 -and $lines[$top - 1].TrimStart().StartsWith('#')) { $top-- }
        $pre = if ($top -lt $s.Extent.StartLineNumber - 1) { $lines[$top..($s.Extent.StartLineNumber - 2)] } else { @() }
        $text = (@($pre) + $s.Extent.Text) -join "`r`n"
        if ($s -is [Management.Automation.Language.FunctionDefinitionAst]) {
            if ($s.Name -notin $AkariScriptSkipFunctions) { $funcs[$s.Name] = @{ Text = $text; File = $rel } }
            continue
        }
        # $AkariX = ... or if (-not $AkariX) { $AkariX = ... }
        $assign = $s.Find({ param($a) $a -is [Management.Automation.Language.AssignmentStatementAst] -and $a.Left -is [Management.Automation.Language.VariableExpressionAst] }, $true)
        if (-not $assign) { continue }
        $name = $assign.Left.VariablePath.UserPath -replace '^script:', ''
        if ($name -like 'Akari*' -and -not $vars.Contains($name)) { $vars[$name] = @{ Text = $text; File = $rel } }
    }
}

# the Core functions and variables $Texts name, and the ones those name, to the end: @{ Functions; Variables }
function Get-AkariScriptNeeds([string[]]$Texts) {
    $needF = @{}; $needV = @{}
    $queue = [Collections.Generic.Queue[string]]::new()
    foreach ($t in $Texts) { $queue.Enqueue($t) }
    while ($queue.Count) {
        # the code without its comments (a comment naming a function doesn't need it); strings count: some hold code
        $tokens = $null
        [void][Management.Automation.Language.Parser]::ParseInput($queue.Dequeue(), [ref]$tokens, [ref]$null)
        $t = (@($tokens | Where-Object { $_.Kind -ne 'Comment' } | ForEach-Object { $_.Text })) -join ' '
        foreach ($m in [regex]::Matches($t, '\b[A-Za-z]+-[A-Za-z]\w*')) {
            $n = $m.Value
            if ($funcs.Contains($n) -and -not $needF.ContainsKey($n)) { $needF[$n] = $true; $queue.Enqueue($funcs[$n].Text) }
        }
        foreach ($m in [regex]::Matches($t, '\$(?:script:|global:)?(Akari\w+)')) {
            $n = $m.Groups[1].Value
            if ($vars.Contains($n) -and -not $needV.ContainsKey($n)) { $needV[$n] = $true; $queue.Enqueue($vars[$n].Text) }
        }
    }
    @{ Functions = $needF; Variables = $needV }
}

# the embedded part of a script: the Tweak file(s), then the Core variables and functions they need, in Core's order
function Get-AkariScriptEmbed([string]$TweakPart, [string[]]$Texts) {
    $need = Get-AkariScriptNeeds $Texts
    $sb = [Text.StringBuilder]::new()
    [void]$sb.AppendLine($TweakPart)
    [void]$sb.AppendLine("# ---- AkariOS's own variables and functions this script uses, as they are in src\Core")
    foreach ($k in $vars.Keys) {
        if (-not $need.Variables.ContainsKey($k)) { continue }
        if ($vars[$k].Text -match '\$PSScriptRoot|\$PSCommandPath') { throw "`$$k ($($vars[$k].File)) is set from its file's own path: a script can't carry it" }
        [void]$sb.AppendLine($vars[$k].Text)
    }
    $file = $null
    foreach ($k in $funcs.Keys) {
        if (-not $need.Functions.ContainsKey($k)) { continue }
        if ($funcs[$k].File -ne $file) { $file = $funcs[$k].File; [void]$sb.AppendLine("`r`n# -- $file") }
        [void]$sb.AppendLine($funcs[$k].Text)
    }
    $sb.ToString()
}

# "$AkariTweakFile = { <the file> }": the Tweak's file as it is, run by the script to get its hashtable
function Get-AkariTweakPart([string]$Path, [string]$Var = '$AkariTweakFile') {
    $rel = $Path.Substring($Src.Length + 1)
    "# ---- the Tweak: $rel, as it is in AkariOS $AkariVersion`r`n$Var = {`r`n$([IO.File]::ReadAllText($Path).TrimEnd())`r`n}`r`n"
}

# the .ps1 helpers in a Tweak's Files folder (dot-sourced by its blocks): their text counts for what it needs, and the
# functions they define are not Core's
function Get-AkariHelperTexts([string]$Dir) {
    $files = Join-Path $Dir 'Files'
    if (-not (Test-Path $files)) { return @() }
    @(Get-ChildItem $files -Recurse -Filter *.ps1 | ForEach-Object { [IO.File]::ReadAllText($_.FullName) })
}

$common = [IO.File]::ReadAllText((Join-Path $templates 'Common.ps1')).TrimEnd()
$unresolved = @{}
# a whole script: header lines, then the template with Common and the embedded part in place, CRLF, UTF-8 with a BOM
function Write-AkariScript([string]$Path, [string[]]$Header, [string]$Template, [string]$Embed, [string[]]$Helpers) {
    $body = [IO.File]::ReadAllText((Join-Path $templates $Template))
    $text = (($Header | ForEach-Object { "# $_" }) -join "`r`n") + "`r`n" + $body.Replace('#<AkariOS:Common>', $common).Replace('#<AkariOS:Embed>', $Embed)
    $text = ($text -replace "`r`n", "`n") -replace "`n", "`r`n"
    # an Akari name the script calls but doesn't carry (one its Files helpers define is theirs)
    $own = @{}
    foreach ($n in $AkariScriptSkipFunctions) { $own[$n] = $true }
    foreach ($m in [regex]::Matches(($Helpers + $text) -join "`n", '(?im)^\s*function\s+([\w-]+)')) { $own[$m.Groups[1].Value] = $true }
    $tokens = $null; $errors = $null
    [void][Management.Automation.Language.Parser]::ParseInput($text, [ref]$tokens, [ref]$errors)
    if ($errors) { throw "$Path doesn't parse: $($errors[0].Message)" }
    $code = (@($tokens | Where-Object { $_.Kind -ne 'Comment' } | ForEach-Object { $_.Text })) -join ' '
    foreach ($m in [regex]::Matches($code, '\b[A-Za-z]+-Akari\w*')) { if (-not $own.ContainsKey($m.Value)) { $unresolved[$m.Value] = @($unresolved[$m.Value]) + $Path.Substring($Out.Length + 1) | Where-Object { $_ } } }
    New-Item (Split-Path $Path) -ItemType Directory -Force | Out-Null
    [IO.File]::WriteAllText($Path, $text, [Text.UTF8Encoding]::new($true))
}

# a file name from a Tweak's name (Windows' forbidden characters out)
function Get-AkariScriptName([string]$Name) { (($Name -replace '[\\/:*?"<>|]', ' ') -replace '\s+', ' ').Trim().TrimEnd('.') + '.ps1' }

function Get-AkariScriptUsage([string]$Tail) {
    "Run it: right-click > Run with PowerShell, or: powershell -ExecutionPolicy Bypass -File `"<this file>`"$Tail"
}

# ---- the output folder, made again (only ever one this script made: it has its README.txt)
$Out = [IO.Path]::GetFullPath($Out)
if (Test-Path $Out) {
    if (@(Get-ChildItem $Out -Force).Count -and -not (Test-Path (Join-Path $Out 'README.txt'))) { throw "$Out is not empty and not made by build\Scripts.ps1: pick another -Out" }
    Remove-Item $Out -Recurse -Force
}
New-Item $Out -ItemType Directory -Force | Out-Null
$outTweaks = Join-Path $Out 'Tweaks'

$loaded = Import-AkariTweakTree $tweaksRoot
$errs = @($loaded.Problems | Where-Object { $_.Level -eq 'Error' })
if ($errs.Count) { throw "the Tweaks don't load: $($errs[0].File): $($errs[0].Message)" }

$count = 0; $names = @{}
$installs = [Collections.Generic.List[object]]::new()
foreach ($t in $loaded.Tweaks) {
    if ($t.Group -or $t.Section -eq 'OneClick') { continue }
    if ($t.Section -eq 'Apps' -and $t.Category -eq 'Install') { $installs.Add($t); continue }
    $dir = Join-Path $outTweaks "$($t.Section)\$($t.Category)"
    $name = Get-AkariScriptName $t.Name
    if ($names.ContainsKey("$dir\$name")) { $name = Get-AkariScriptName "$($t.Name) ($($t.Id))" }
    $names["$dir\$name"] = $true
    $usage = switch ($t.Kind) {
        'Toggle' { ' [-Mode Apply|Revert]' }
        'Choice' { " [-Mode Apply -Value <$(@($t.Choices | ForEach-Object { "$($_.Value)" }) -join '|')> | -Mode Revert]" }
        'Action' { ' [-Mode Apply]' }
    }
    $header = @("$($t.Name) ($($t.Id))", $t.Description, '',
        "AkariOS $AkariVersion. Made by build\Scripts.ps1 from src\$($t.Source.Substring($Src.Length + 1)): change the Tweak there, not this file.",
        (Get-AkariScriptUsage $usage))
    $part = Get-AkariTweakPart $t.Source
    $helpers = Get-AkariHelperTexts (Split-Path $t.Source)
    Write-AkariScript (Join-Path $dir $name) $header 'Tweak.ps1' (Get-AkariScriptEmbed $part (@($part, [IO.File]::ReadAllText((Join-Path $templates 'Tweak.ps1'))) + $helpers)) $helpers
    $count++
}

# the Remove apps Groups: one script each (the store Group is a reinstall list: not here)
foreach ($g in $loaded.Groups) {
    if ($g.EntryKind -notin 'AppxRemove', 'CapabilityRemove', 'FeatureDisable') { continue }
    $dir = Join-Path $outTweaks "$($g.Section)\$($g.Category)"
    $header = @("$($g.Name) ($($g.Id))", $g.Description, '',
        "AkariOS $AkariVersion. Made by build\Scripts.ps1 from src\$($g.Source.Substring($Src.Length + 1)): change the Tweak there, not this file.",
        (Get-AkariScriptUsage ' [-All]'))
    $part = Get-AkariTweakPart $g.Source
    Write-AkariScript (Join-Path $dir (Get-AkariScriptName $g.Name)) $header 'Group.ps1' (Get-AkariScriptEmbed $part @($part, [IO.File]::ReadAllText((Join-Path $templates 'Group.ps1')))) @()
    $count++
}

# the app installs: one menu
if ($installs.Count) {
    $dir = Join-Path $outTweaks 'Apps\Install'
    $sb = [Text.StringBuilder]::new()
    [void]$sb.AppendLine("# ---- the apps: src\Tweaks\Apps\Install, as they are in AkariOS $AkariVersion")
    [void]$sb.AppendLine('$AkariTweakFiles = [ordered]@{}')
    foreach ($t in $installs) {
        $rel = $t.Source.Substring($Src.Length + 1)
        [void]$sb.AppendLine("`$AkariTweakFiles['$rel'] = {`r`n$([IO.File]::ReadAllText($t.Source).TrimEnd())`r`n}")
    }
    $part = $sb.ToString()
    $helpers = Get-AkariHelperTexts $dir.Replace($outTweaks, $tweaksRoot)
    $header = @('Installers', "Installs any of AkariOS's $($installs.Count) apps (winget, or AkariOS-Files for the few not on it).", '',
        "AkariOS $AkariVersion. Made by build\Scripts.ps1 from src\Tweaks\Apps\Install: change the apps there, not this file.",
        (Get-AkariScriptUsage ' [-Install <id>,<id>]'))
    Write-AkariScript (Join-Path $dir 'Installers.ps1') $header 'Installers.ps1' (Get-AkariScriptEmbed $part (@($part, [IO.File]::ReadAllText((Join-Path $templates 'Installers.ps1'))) + $helpers)) $helpers
    $count++
}

# ---- what the scripts read next to them
foreach ($files in Get-ChildItem $tweaksRoot -Recurse -Directory -Filter Files) {
    if ($files.Parent.Name -eq 'Files') { continue }
    $to = Join-Path $outTweaks $files.FullName.Substring($tweaksRoot.Length + 1)
    New-Item (Split-Path $to) -ItemType Directory -Force | Out-Null
    Copy-Item $files.FullName $to -Recurse -Force
}
if (Test-Path (Join-Path $Src 'OneClick')) { Copy-Item (Join-Path $Src 'OneClick') (Join-Path $Out 'OneClick') -Recurse -Force }
foreach ($f in 'LICENSE', 'CREDITS.md') { $p = Join-Path (Split-Path $Src) $f; if (Test-Path $p) { Copy-Item $p $Out } }
[IO.File]::WriteAllText((Join-Path $Out 'README.txt'), @"
AkariOS ${AkariVersion}: individual scripts

One script per AkariOS tweak, made from the app's own tweak files. Each one runs on its own: right-click it and pick
Run with PowerShell. It asks for administrator rights, shows what the tweak does and what it is set to now, then a
menu: Apply or Windows default (a choice lists its values; an action runs). Every one can be run without the menu too:
the second comment line at its top says how.

Tweaks\<Section>\<Category>\  the tweaks, as the app's Optimize pages group them
Tweaks\Apps\Install\Installers.ps1  every app the app can install, as one menu
Tweaks\Apps\Remove\  Store apps, Optional features and Windows features list what is on this PC

Keep the folders as they are: some scripts read files next to them (the Files folders, OneClick\).
A tweak that needs Safe Mode restarts the PC into it, runs there, and restarts back.
There is no uninstaller: the Windows default option of each tweak is how to undo it.

https://github.com/isleap9/AkariOS
"@.Replace("`n", "`r`n").Replace("`r`r", "`r"), [Text.UTF8Encoding]::new($false))

if ($unresolved.Count) { Write-Warning "Akari names a script calls but doesn't carry:`n$(@($unresolved.Keys | Sort-Object | ForEach-Object { "$_ ($(@($unresolved[$_]).Count) scripts, e.g. $(@($unresolved[$_])[0]))" }) -join "`n")" }
Write-Host "$count scripts in $Out"
if ($Zip) {
    if (Test-Path $Zip) { Remove-Item $Zip -Force }
    Compress-Archive $Out $Zip
    Write-Host "Zipped to $Zip"
}
