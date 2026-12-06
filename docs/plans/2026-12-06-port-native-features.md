# Port three native features to the PowerShell app

2026-12-06, after 2.0.0's look (ADR 0016). The user picked three of the native app's own features for the
PowerShell app: the setting pages (ADR 0014's page layout), the Tweak details with Undo for one Tweak, and Disk space.
The Graphics cards page stays native only. This changes the 2026-12-01 rule ("new features native only") for these
three; an ADR records it (0017).

Each part is ported from the native app's behaviour, not its code (C# → PowerShell), with the same file formats and
rules so both apps stay in step. Each lands on its own, tests green, in this order.

Status: all four parts done (2026-12-06), nothing committed. Part 3 kept the cards instead of rows (below).

## 1. Tweak details and Undo for one Tweak (smallest)

Native: `Core/Tweaks/TweakDetails`, `Core/Tweaks/Originals` (`OriginalsStore`), `CatalogueViewModel.ShowDetails` /
`Undo`, `Views/TweakDetailsView`.

- `Core/Originals.ps1` (loaded where a Run runs, like History.ps1): `$AkariOriginalsPath` =
  `%LOCALAPPDATA%\Akari\originals.json` (unset = nothing kept: tests). `Add-AkariOriginal <tweak>`: on a Tweak's
  first Applied / Reverted, when `Test-AkariUndoable`, its rows as they were (`Read-AkariUndoRow`, Entry / Mask parts
  too); never overwritten. `Get-AkariOriginal <id>`, `Remove-AkariOriginal <id>`. `Invoke-AkariPlan` calls it beside
  `Add-AkariHistoryBefore`.
- `Get-AkariTweakDetails <tweak>` (pure, UI/Catalogue.ps1): the rows as lines (`HKLM\…\Key › Name` (`› Entry` for an
  Entry row), Optimized value, Windows default, missing = "not set"); a code Tweak says "Runs a script" and lists
  nothing else; a Choice lists each value's rows.
- UI: a details button on the Catalogue's cards and rows ("What it changes"), a dialog (Dialog.ps1's card, wider):
  the lines, then "Undo my change" when an original is kept → one change through the Catalogue's queue
  (`Kind = 'Undo'`: `Restore-AkariUndoRow` per row, the expected.json entry removed, the original dropped).
- Tests: `tests/Originals.Tests.ps1` (kept once, never overwritten, Undo puts back the exact bytes, Entry / Mask);
  Ui probe for the button and dialog. Native oracle `Export-TweakDetails.ps1` so `TweakDetailsTests` compares the
  lines.

## 2. Disk space on Tools › Cleanup

Native: `Core/Machine/DiskUsage` (`Scan`), `DiskSpaceViewModel`, `Views/DiskSpaceView`.

- `Core/DiskUsage.ps1`: `Get-AkariDiskUsage <root> [<stop>]` → `@{ Folders = @{ Path; Bytes }; Files = @{ Path;
  Bytes } }`: the biggest folders under the drive's root and its 50 biggest files; read only; .NET enumeration
  (`[IO.DirectoryInfo]`), reparse points never followed, unreadable folders skipped, stops when `$AkariShared.Stop`
  is set. Pure `Format-AkariBytes`.
- UI: `$AkariCatalogueLists['Catalogue:Tools/Cleanup']` → `Show-AkariDiskList` under the Cleanup Tweaks: a drive
  pick, Scan / Stop, a ring while it reads (job Kind `DiskScan`, the page stays usable), then two list panels (folders
  with a bar of their share, files), each row with Open (`Open-AkariFolder`, Explorer at the item).
- Tests: `tests/DiskUsage.Tests.ps1` on `TestDrive:` (sizes, order, a junction not followed, an unreadable folder
  skipped, Stop); Ui probe. Native oracle `Export-DiskUsage.ps1` so `DiskUsageTests` compares a scan of a fixture tree.

## 3. The setting pages (ADR 0014's layout)

Native: `CataloguePage` with `SettingRowTemplate`, `CatalogueGroup` (Apply recommended), `TweakCardViewModel.Pill`,
`app/Data/SettingGroups.psd1`.

- `SettingGroups.psd1` moves to `src/UI/SettingGroups.psd1`, shared (the native build embeds it from there, like
  QuickToggles.psd1). Pure `Get-AkariSettingSections <catalogue> <pageKey> <groups>`: the Category's Tweaks in its
  titled sections in order, the rest under More, an unlisted Category = one untitled section; ids this app lacks are
  left out (see the question below).
- A Category page = a heading per section (`New-AkariSettingSection`): its title, "n differ from recommended"
  (`Get-AkariDifferText`), Apply recommended (`Invoke-AkariApplyRecommended`: asks once
  (`Get-AkariApplyRecommendedText`), then every Tweak not on its recommended value, no Advanced or Safe Mode one
  (`Test-AkariApplyRecommended`), through the Catalogue's queue), then the section's cards. Done differently from
  the first draft: the cards stay (no `New-AkariSettingRow`, no `$script:CatRows`), so a card looks the same on
  Home, Quick toggles and in the search; each gains a pill under its description (`Get-AkariSettingPill`, pure:
  Recommended / Windows default / Custom), which replaces the State line at rest. The Catalogue's special lists
  (Services, Tasks, Startup, Games, Disk space) stay under the last section.
- A card on a Category page knows its section (`$e.Section`, cleared by `Add-AkariCard`), and
  `Set-AkariCatalogueCard` updates that heading (`Update-AkariSettingSection`).
- Tests: `tests/Catalogue.Tests.ps1` (sections, More, every listed id named once: the native `SettingRowsTests`'
  rule, run here too), pill, Apply recommended's picks; Ui probes for a Category page.

## 4. The native-only Tweaks move to both apps (the user's answer)

`SettingGroups.psd1` names 70 Tweaks only the native app had (`app/Tweaks/`: 26 power settings, 11 Explorer, 8
Privacy, 8 Update…), plus 63 Akari-Tool app installs. The user chose to move all of them to `src/Tweaks/`, loaded by
both apps: PowerShell-format already; each checked against the PowerShell loader (`Get-AkariTweaks` with no Problems)
and its tests, their helpers (`Files/PowerSetting.ps1`) with them, credited in CREDITS.md; the native app's second
Tweaks root goes (its C# `TweakCode` classes stay where they are). Their "Native app only" header lines go. Done with
part 3, since the setting pages name them.

## Docs

ADR 0017 (these three in both apps), AGENTS.md (Core files, UI files, the shared psd1), `app/AGENTS.md` ("Native
only" lines for these three removed). Version: 2.1.0 or folded into 2.0.0, the user's call at release.
