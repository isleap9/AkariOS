# build\Scripts.ps1: the individual scripts, made from a fixture Tweaks tree (src\Core copied beside it) and run with
# arguments in a child PowerShell. They only write under HKCU:\Software\AkariTest and TestDrive; the Group and the
# Installers scripts are only made, never run (they would remove apps or call winget).
$Repo = Split-Path $PSScriptRoot
$Root = Join-Path $Repo 'src'

Describe 'Individual scripts' {
    $src = "$TestDrive\src"
    $out = "$TestDrive\out"
    $k = "HKCU:\Software\AkariTest\$([guid]::NewGuid())"
    New-Item "$src\Tweaks" -ItemType Directory -Force | Out-Null
    Copy-Item "$Root\Core" "$src\Core" -Recurse
    $file = {
        param($rel, $text)
        New-Item (Split-Path "$src\Tweaks\$rel") -ItemType Directory -Force | Out-Null
        Set-Content "$src\Tweaks\$rel" $text
    }
    & $file 'Optimize\Gaming\Toggle.ps1' "@{ Id = 'test-toggle'; Name = 'Test toggle'; Section = 'Optimize'; Category = 'Gaming'; Risk = 'Safe'; Description = 'A test.'
        Registry = @{ Path = '$k'; Name = 'T'; Type = 'DWord'; Value = 0; Default = `$null } }"
    & $file 'Optimize\Gaming\Choice.ps1' "@{ Id = 'test-choice'; Name = 'Test: choice?'; Section = 'Optimize'; Category = 'Gaming'; Risk = 'Safe'; Description = 'A test.'; Kind = 'Choice'
        Registry = @{ Path = '$k'; Name = 'C'; Type = 'DWord' }
        Choices = @(@{ Value = 1; Label = 'One' }, @{ Value = 2; Label = 'Two' }, @{ Value = 3; Label = 'Three' }); Recommended = 2; Default = 1 }"
    & $file 'Tools\Check\Action.ps1' "# Action: a test`n@{ Id = 'test-action'; Name = 'Test action'; Section = 'Tools'; Category = 'Check'; Risk = 'Safe'; Description = 'A test.'; Kind = 'Action'
        Apply = { . `"`$AkariTweakDir\Files\Helper.ps1`"; Write-TestFlag } }"
    & $file 'Tools\Check\Files\Helper.ps1' "function Write-TestFlag { Set-Content `$env:AKARI_TEST_FILE 'ran' }"
    & $file 'Apps\Install\App.ps1' "# Action: an install`n@{ Id = 'install-test'; Name = 'Test app'; Section = 'Apps'; Category = 'Install'; Risk = 'Safe'; Description = 'A test.'; Kind = 'Action'; AppType = 'Tools'; Winget = 'Test.App' }"
    & $file 'Apps\Remove\Appx.ps1' "@{ Id = 'appx'; Name = 'Store apps'; Section = 'Apps'; Category = 'Remove'; Risk = 'Safe'; Description = 'A test.'; Kind = 'Group'; EntryKind = 'AppxRemove'; Entries = @(@{ Name = 'Test.Nothing' }) }"
    & $file 'OneClick\Finish\Step.ps1' "# Action: One-click's own`n@{ Id = 'test-oneclick'; Name = 'One-click step'; Section = 'OneClick'; Category = 'Finish'; Risk = 'Safe'; Description = 'A test.'; Kind = 'Action'; Apply = { } }"

    $env:AKARI_SCRIPT_NO_ELEVATE = '1'
    $env:AKARI_TEST_FILE = "$TestDrive\flag.txt"
    $run = { param($rel) & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$out\Tweaks\$rel" @args | Out-Null; $LASTEXITCODE }
    try {
        & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$Repo\build\Scripts.ps1" -Src $src -Out $out | Out-Null

        It 'makes one script per Tweak, named after it, and leaves One-click and the installs out' {
            Test-Path "$out\Tweaks\Optimize\Gaming\Test toggle.ps1" | Should Be $true
            Test-Path "$out\Tweaks\Optimize\Gaming\Test choice.ps1" | Should Be $true
            Test-Path "$out\Tweaks\Tools\Check\Test action.ps1" | Should Be $true
            Test-Path "$out\Tweaks\OneClick" | Should Be $false
            Test-Path "$out\Tweaks\Apps\Install\Test app.ps1" | Should Be $false
            Test-Path "$out\README.txt" | Should Be $true
        }

        It 'makes the Installers menu and a script per Remove apps Group, both parsing' {
            foreach ($p in 'Apps\Install\Installers.ps1', 'Apps\Remove\Store apps.ps1') {
                $errors = $null
                [void][Management.Automation.Language.Parser]::ParseFile("$out\Tweaks\$p", [ref]$null, [ref]$errors)
                @($errors).Count | Should Be 0
            }
        }

        It 'carries the Core functions it uses and not the rest' {
            $text = Get-Content "$out\Tweaks\Optimize\Gaming\Test toggle.ps1" -Raw
            $text | Should Match 'function Invoke-AkariTweak\b'
            $text | Should Match 'function Set-Reg\b'
            $text | Should Not Match 'function Start-AkariPhases\b'
            $text | Should Not Match 'function New-AkariUnattend\b'
        }

        It 'Applies and Reverts a Toggle without the menu' {
            & $run 'Optimize\Gaming\Test toggle.ps1' -Mode Apply | Should Be 0
            (Get-ItemProperty $k).T | Should Be 0
            & $run 'Optimize\Gaming\Test toggle.ps1' -Mode Revert | Should Be 0
            (Get-ItemProperty $k).PSObject.Properties['T'] | Should BeNullOrEmpty
        }

        It "sets a Choice's value, and its Windows default on Revert" {
            & $run 'Optimize\Gaming\Test choice.ps1' -Mode Apply -Value 3 | Should Be 0
            (Get-ItemProperty $k).C | Should Be 3
            & $run 'Optimize\Gaming\Test choice.ps1' -Mode Apply | Should Be 0
            (Get-ItemProperty $k).C | Should Be 2
            & $run 'Optimize\Gaming\Test choice.ps1' -Mode Revert | Should Be 0
            (Get-ItemProperty $k).C | Should Be 1
        }

        It 'runs an Action, which reads its Files folder next to the script' {
            Test-Path "$out\Tweaks\Tools\Check\Files\Helper.ps1" | Should Be $true
            & $run 'Tools\Check\Test action.ps1' -Mode Apply | Should Be 0
            Get-Content $env:AKARI_TEST_FILE | Should Be 'ran'
        }

        It 'loads every app in the Installers script (an unknown id installs nothing)' {
            & $run 'Apps\Install\Installers.ps1' -Install 'install-nothing' | Should Be 0
        }

        It 'refuses an output folder it did not make' {
            New-Item "$TestDrive\other\keep.txt" -ItemType File -Force | Out-Null
            # Scripts.ps1's refusal is stderr: Pester's ErrorActionPreference Stop would make it a terminating error here
            $ErrorActionPreference = 'Continue'
            & powershell.exe -NoProfile -ExecutionPolicy Bypass -File "$Repo\build\Scripts.ps1" -Src $src -Out "$TestDrive\other" 2>&1 | Out-Null
            Test-Path "$TestDrive\other\keep.txt" | Should Be $true
        }
    } finally {
        Remove-Item $k -Recurse -Force -ErrorAction SilentlyContinue
        Remove-Item Env:\AKARI_SCRIPT_NO_ELEVATE, Env:\AKARI_TEST_FILE -ErrorAction SilentlyContinue
    }
}
