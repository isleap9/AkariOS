# Startup speed (2.0.0)

Goal: AkariOS opens faster, in both apps. Status: done (P1-P8, N1-N5; P9 not done), both suites pass. The PowerShell app goes from about 6.4 s to about 3.4 s before the first draw (about 5.1 s on the first launch after an install or update, while the cache is made). Still to check on the VM with `AKARI_UI_TIMING=1`, both apps, and N3's published exe.

## How it was measured

On the developer's PC, never showing a window (rule 12):

- PowerShell app: a harness ran `Akari.ps1`'s GUI branch on a copy of `src\` in a fresh `powershell -STA`, stage by stage, up to `Show-Page` for Home, without `ShowDialog`. A second pass timed Shell.ps1 one statement at a time (that pass adds about 9 ms per statement, so only its large lines count). Three runs each.
- Native app: a console harness that references `AkariOS.Core` and `AkariOS.Tweaks` (not the App) timed `EmbeddedSourceFiles`, `TweaksAssembly.Codes`, `PsData` and `Loader.Load`. A second harness timed `Host.CreateApplicationBuilder` against a plain `ServiceCollection`.
- Not measured: the time to draw the window, the native app's process start, WinUI's start and its first page. These need the VM: run once with `$env:AKARI_UI_TIMING = 1` (the PowerShell app already logs `UI timing: window loaded ... ms`), and the native app needs the same line (item N5).

## PowerShell app: where the time goes (ms, median of 3)

After: the same harness on the changed `src\` (`Measure-After`: the new order, background load included), median of 3 with the cache made; "cold" = the first launch after an install or update (no cache yet).

| Stage | Before | After | Notes |
|---|---:|---:|---|
| powershell.exe start | 610 | 600 | Twice when Akari.ps1 relaunches itself elevated. Only once through AkariOS.exe. |
| `Write-AkariBanner` | 540 | 200 | About 450 ms of this is `Get-AkariBannerArt` scaling `ascii.txt` character by character. The art is cached now (P4); the first launch still makes it (about 600). |
| WPF assemblies | 14 | 13 | |
| `Add-Type` Dwm | 105 | 0 | A C# compile on every launch. In the background load now (P8). |
| Core, 24 files | 113 | 112 | |
| `Unblock-File` on every file | 130 | 0 | AkariOS.exe already unblocks the folder. In the background load, after the hand-over (P8). |
| **`Get-AkariTweaks`** | **2,200** | **9** (cold 1,220) | Running the 601 files: about 900 ms cold. The checks in `Import-AkariTweakFile`: about 500 ms. Owner index: about 340 ms. The 187 appx Entries: about 200 ms. Listing the files: 65 ms. After: the wait for the background load (P1), which reads the cache (P2: about 0.5 s) while the UI files load. Cold, the Loader runs (P3: about 2.0 s) beside them. |
| `Import-AkariLegacyTweaks` | 85 | 0 | In the background load. |
| `Test-AkariPorted` | 45 | 0 | In the background load. |
| **UI, 22 files** | **1,560** | **1,650** | Shell.ps1 is about 1,200 ms of it: MainWindow.xaml about 400 ms cold, `New-AkariAurora` about 300, the nav items loop about 240, `Set-AkariTheme` about 190, Controls and Icons XAML about 110. Motion.ps1 about 100 (Motion.xaml). IsoBuilder.ps1 about 90 (`$AkariIsoModes` reads the wizard's data files). CataloguePage.ps1 about 55 (InfoBars built when the file loads). After: the Aurora (P5), the InfoBars and `$AkariIsoModes` (P7) save about 0.4 s, but the background load now runs beside this on another core and slows it about as much. |
| **Home (`Show-Page`)** | **970** | **550** | `Get-AkariCatalogueOf` about 300 ms (only for the Tweaks count). The rest is WPF building its first controls (cold). The Catalogue comes from the background load (P6). |
| **Total before the first draw** | **about 6.4 s** | **about 3.4 s** (cold 5.1 s) | Add 0.6 s for the relaunch when Akari.ps1 is started directly. Drawing the window comes on top. |

Off the critical path, but it uses CPU while the window opens:

- Home's stats job runs for about 6.7 s in the background.
- Each job that loads the Tweaks again (the drift check, Export, Undo) costs Core in a runspace (about 50 ms) plus the Loader (about 2.1 s). After: about 0.3 s in all, from the cache.
- After, on a cold launch only: the background load writes the cache (about 3 s, `Save-AkariTweaksCache`) after handing the Tweaks over, while the window opens.

## Native app: what could be measured (ms)

| Stage | Before | After | Notes |
|---|---:|---:|---|
| `EmbeddedSourceFiles` | 3 | 2 | |
| `TweaksAssembly.Codes` | 9 | 10 | |
| `PsData.Parse`, every file | 45 | 45 | |
| **`Loader.Load`** | **155** | **53** | Importing every file takes about 40 ms. Most of the rest comes from `PsSemantics.Like`, which builds a new regex on every call. `EntryRow` calls it for every appx row against every row, so tens of thousands of times. |
| `Host.CreateApplicationBuilder` + `Build` | about 76 | about 16 | A plain `ServiceCollection` takes about 16 ms. |
| `Engine.Loaded` | — | — | Read on the UI thread in `OnLaunched` (to log Problems) before the window is made. After: `LoadInBackground()` (N2). |
| Publish | — | — | `build/Native.ps1` uses `EnableCompressionInSingleFile=true` (the bundle is decompressed at every start) and has no ReadyToRun (all of WinUI and CsWinRT is JIT-compiled). Measure on the VM. |

## Ranked plan

Expected gains are on the critical path. They come from the numbers above, measured on a fast PC; a VM gains more.

### PowerShell app

| # | Item | Gain |
|---|---|---:|
| P1 | **Load the Tweaks in a background runspace** that starts right after Core, while the main thread builds the window. Make the script blocks runspace-free with `.Ast.GetScriptBlock()` before using them. `Loaded` waits only if the load is still running. The CLI, `-Resume` and `-FirstSignIn` stay as they are. | about 2.2 s, all of it while the UI takes longer than the load |
| P2 | **A cache of the Loader's result**, `%LOCALAPPDATA%\Akari\tweaks.cache.ps1`. It holds literals, with script blocks as blocks, plus Groups, Problems and Ported. Its key is every `Tweaks\` file's path, size and write time, together with `Loader.ps1` and `$AkariVersion`. A mismatch means a normal load and a rewrite. Prototype: 0.7–0.9 s cold against 2.2 s. The jobs use it too (drift check, Export, Undo, Home's stats). | 1.3–1.5 s for each job; with P1, it makes sure the load finishes before the UI does |
| P3 | **Make the Loader itself faster** (for a cache miss, and for the tests): owner paths without `-replace` and without pipeline output, the checks without pipelines (`Requires`, block text), and the appx Entries' blocks built more cheaply. | about 0.5 s on a miss |
| P4 | **Cache the banner art** (`Get-AkariBannerArt`), keyed on `ascii.txt`, or make the scaler faster. | about 0.45 s, in every branch |
| P5 | **Defer the Aurora** until after the first draw. It fades in over 1.2 s anyway, so nothing visible changes. | about 0.3 s |
| P6 | **Home's Tweaks count from the background load** (the catalogue is built there too), not `Get-AkariCatalogueOf` on the UI thread. | about 0.3 s |
| P7 | **Defer the work done when the UI files load**: IsoBuilder's `$AkariIsoModes`, CataloguePage's InfoBars, and Motion.xaml read once. | about 0.2 s |
| P8 | **Unblock files once per version and folder** (keep a marker), and run `Add-Type` Dwm in the background runspace (types are shared across the process). | about 0.2 s |
| P9 | Look at the nav items loop and `Set-AkariTheme` (about 0.4 s together) once the rest is done. | up to 0.2 s |

Expected result: about 6.4 s down to about 2.5–3 s before the first draw. Behaviour stays the same.

### Native app

| # | Item | Gain |
|---|---|---:|
| N1 | **`PsSemantics.Like`**: a plain case-insensitive compare when the pattern has no wildcard, and cached regexes otherwise. The Loader goes from about 155 ms to about 50 ms, and it helps `ResolveEntry` too. | about 0.1 s |
| N2 | **Load in the background**: `Engine.Loaded` becomes thread-safe (`Lazy<T>`) and is started with `Task.Run` before the window is made; the Problems are logged from there. | about 0.05–0.15 s |
| N3 | **ReadyToRun, and no single-file compression** in `build/Native.ps1`. The exe grows from 117 MB to about 335 MB; the setup is compressed anyway. | likely the largest native gain (hundreds of ms); to measure on the VM |
| N4 | A plain `ServiceCollection` instead of the generic Host. | about 0.06 s |
| N5 | A `UI timing` line in akari.log for the native app (process start, then window activated, then Home shown), so the VM numbers can be compared. | — |

Not planned: precompiled XAML for the PowerShell app (needs a build step; the XAML is about 0.5 s cold, mostly WPF warming up) and trimming the native app (WinUI, CsWinRT and reflection in DI make it risky for little gain).

## Checks

- Both suites: `tests\Run.ps1` and `dotnet test --solution app\AkariOS.Native.sln`. Add tests for the cache: a hit gives the same Tweaks as a fresh load (every field, and blocks as text), and changing, adding or removing a file means a miss. Add a test that P1's blocks run in the main runspace.
- The user checks the VM with `AKARI_UI_TIMING=1` before and after.

## What was done

- P1: `Start-AkariTweaksLoad` / `Receive-AkariTweaksLoad` / `Wait-AkariTweaksLoad` (Core\TweaksLoad.ps1). The blocks are freed in the background runspace itself (`Reset-AkariBlockBinding`, loops only: a recursive walk over every registry row took about 2.3 s), and the result is handed over before the cache is written.
- P2: the cache is at `%ProgramData%\Akari\tweaks-cache.ps1`, not under `%LOCALAPPDATA%`: Akari runs elevated, and an elevated Akari runs only a cache that Administrators or SYSTEM own (written Administrators and SYSTEM only). Its key covers `Loader.ps1`, `TweaksLoad.ps1` and `Registry.ps1` rather than `$AkariVersion`. The jobs read it through `Start-AkariJob`.
- P3: the owner paths and checks without pipelines, the appx Entries' row lookups skipped when the row is given.
- P4: `Get-AkariBannerArtCached` (`banner.txt` beside akari.log).
- P5: `Initialize-AkariAurora` after `ContentRendered`; the high contrast check stays at once.
- P6: `$script:AkariCatalogueMemo` from the background load.
- P7: `Initialize-AkariCatalogueBars` (on first use) and `Get-AkariIsoModeList` (read when first asked). Motion.xaml was already read once.
- P8: Dwm and Unblock-File in the background load rather than a marker.
- P9: not done (the nav items and `Set-AkariTheme`); the next place to look.
- N1-N5 as planned. N3 (`build/Native.ps1`: `PublishReadyToRun=true`, `EnableCompressionInSingleFile=false`) is not measured: it needs the published exe on the VM.
