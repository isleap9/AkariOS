# AkariOS Power Plan: an untouched copy of Windows' Ultimate Performance plan (e9a42b02-...), renamed
# "AkariOS Power Plan" and made active. Other power plans are left alone; Revert removes only the AkariOS plan.
# powercfg only through Invoke-AkariPowerCfg (Core\System.ps1).
$akariPlan = 'AkariOS Power Plan'
$ultimate = 'e9a42b02-d5df-448d-aa00-03f14749eb61'
$balanced = '381b4222-f694-41f0-9685-ff5bb260df2e'
@{
    Id          = 'power-ultimate-plan'
    Name        = 'AkariOS Power Plan'
    Section     = 'Optimize'
    Category    = 'Power'
    Risk        = 'Safe'
    AkariOS     = $true
    Description = 'Creates AkariOS Power Plan as an untouched copy of Windows Ultimate Performance and makes it active. Your other power plans are left alone.'
    Detect      = {
        $a = (Invoke-AkariPowerCfg '/getactivescheme') -join ' '
        if ($a -match 'AkariOS Power Plan') { 'Optimized' }
        elseif ($a -match '381b4222-f694-41f0-9685-ff5bb260df2e') { 'Default' }
        else { 'Custom' }
    }
    Apply       = {
        $guidPattern = '[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}'
        $list = @(Invoke-AkariPowerCfg '/list')
        $plan = ''
        foreach ($line in $list) { if ($line -match '\(AkariOS Power Plan\)' -and $line -match $guidPattern) { $plan = $Matches[0].ToLowerInvariant() } }
        if (-not $plan) {
            $before = @(foreach ($line in @(Invoke-AkariPowerCfg '/list')) { if ($line -match $guidPattern) { $Matches[0].ToLowerInvariant() } })
            $out = @(Invoke-AkariPowerCfg '/duplicatescheme' 'e9a42b02-d5df-448d-aa00-03f14749eb61')
            foreach ($line in $out) { if ($line -match $guidPattern -and $Matches[0].ToLowerInvariant() -ne 'e9a42b02-d5df-448d-aa00-03f14749eb61' -and $Matches[0].ToLowerInvariant() -notin $before) { $plan = $Matches[0].ToLowerInvariant(); break } }
            if (-not $plan) {
                foreach ($line in @(Invoke-AkariPowerCfg '/list')) { if ($line -match $guidPattern -and $Matches[0].ToLowerInvariant() -notin $before) { $plan = $Matches[0].ToLowerInvariant(); break } }
            }
        }
        if (-not $plan) { throw 'Windows did not create the AkariOS Power Plan.' }
        [void](Invoke-AkariPowerCfg '/changename' $plan 'AkariOS Power Plan' 'A copy of Windows Ultimate Performance.')
        [void](Invoke-AkariPowerCfg '/setactive' $plan)
    }
    Revert      = {
        $guidPattern = '[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}'
        foreach ($line in @(Invoke-AkariPowerCfg '/list')) { if ($line -match '\(AkariOS Power Plan\)' -and $line -match $guidPattern) { [void](Invoke-AkariPowerCfg '/delete' $Matches[0].ToLowerInvariant()) } }
        [void](Invoke-AkariPowerCfg '/setactive' '381b4222-f694-41f0-9685-ff5bb260df2e')
    }
}
