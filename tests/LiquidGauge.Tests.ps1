$Root = Join-Path (Split-Path $PSScriptRoot) 'src'

# The liquid gauge (UI\LiquidGauge.cs, the native app's Controls/LiquidSurface.cs): the simulation stepped without a
# window, as LiquidSurfaceTests does.
Describe 'LiquidGauge.cs (the Memory card and the install screen)' {
    Add-Type -AssemblyName PresentationFramework
    . "$Root\Core\TweaksLoad.ps1"
    Add-AkariDashType "$Root\UI"
    function Step-Liquid($S, [double]$Seconds, [bool]$Active, [double]$X = 0, [double]$Y = 0) {
        for ($t = 0.0; $t -lt $Seconds; $t += 1 / 60) { $S.Update(1 / 60, $Active, $X, $Y, 80, 80, 80, 160) }
    }
    function Get-Most($S) { (0..63 | ForEach-Object { [Math]::Abs($S[$_]) } | Measure-Object -Maximum).Maximum }

    It 'feels the pointer near the circle and lets go when it leaves or the window is not active' {
        $s = [Akari.LiquidSurface]::new()
        Step-Liquid $s 0.5 $true 80 80; $s.Proximity | Should BeGreaterThan 0.95
        Step-Liquid $s 1 $true 80 290; $s.Proximity | Should BeLessThan 0.01
        Step-Liquid $s 0.4 $false 80 80; $s.Proximity | Should Be 0
    }
    It 'sloshes toward a pointer beside the circle' {
        $s = [Akari.LiquidSurface]::new(); Step-Liquid $s 2 $true -30 80
        $l = 0; $r = 0; foreach ($i in 0..31) { $l += $s[$i]; $r += $s[63 - $i] }
        ($l - $r) | Should BeGreaterThan 20
    }
    It 'is pressed down under a pointer inside, then settles' {
        $s = [Akari.LiquidSurface]::new(); Step-Liquid $s 2 $true 80 80
        $s[32] | Should BeLessThan -2
        Step-Liquid $s 6 $false; Get-Most $s | Should BeLessThan 0.25
    }
    It 'a splash pushes the middle down, bounded, and settles' {
        $s = [Akari.LiquidSurface]::new(); $s.Splash(2)
        Step-Liquid $s 0.2 $false; $s[32] | Should BeLessThan -1; Get-Most $s | Should BeLessThan 28.001
        Step-Liquid $s 8 $false; Get-Most $s | Should BeLessThan 0.25
    }
    It 'keeps the native physics: the same constants' {
        $rx = 'const (?:int|double) (\w+) = ([^;]+);'
        $read = { param($f) (@([regex]::Matches((Get-Content $f -Raw), $rx) | ForEach-Object { "$($_.Groups[1].Value)=$($_.Groups[2].Value)" }) -join '|') }
        $ours = & $read "$Root\UI\LiquidGauge.cs"
        $ours | Should Match 'Resolution=64'
        $ours | Should Be (& $read "$Root\..\app\AkariOS.App\Controls\LiquidSurface.cs")
    }
}
