# Three native-only features, and the native app's Tweaks, go to both apps

Decided 2026-12-06, for 2.0.0 (plan `docs/plans/2026-12-06-port-native-features.md`). Amends the 2026-12-01 rule that
new features go to the native app only and the PowerShell app gets fixes: these features are in both apps now. ADR
0014's setting pages (Akari-Tool's look) apply to the PowerShell app too; its other parts (the native app's pages,
Competitive Mode, the Graphics page) stay native only.

The user found the PowerShell app missing much of what the native one gained since 1.7.0, and picked what to port:

- **What it changes, and Undo**: every Toggle and Choice card has an info button. It opens a dialog with each
  registry value: Now, Optimized or Recommended, Windows default, and Before AkariOS. Its "Undo my change" puts back
  the values from before AkariOS first changed the Tweak. Those values are in `originals.json` next to akari.log, in
  the native `Originals` format, and the Runner records them before a Tweak's first change (`Core/Originals.ps1`).
- **Disk space** (Tools › Cleanup): pick a drive and scan it. The page lists the biggest folders and files, each with
  its share and an Open button. The scan is C# compiled at run time (`Core/DiskUsage.ps1`), runs in its own runspace,
  and can be stopped.
- **The setting pages** (Akari-Tool's look): a Category page's Tweaks in titled sections from
  `src/UI/SettingGroups.psd1`, which both apps read now. A section heading shows "n differ from recommended" and an
  Apply recommended button, and each card has a pill: Recommended, Windows default or Custom. Advanced and Safe Mode
  Tweaks are left out of Apply recommended. The PowerShell app keeps its cards; the native app keeps its rows.

**The native app's own Tweaks move to `src/Tweaks`:** the 69 settings (N3b to N8) and the 63 installs from Akari-Tool's
list, their 58 icons in `src/Assets/Apps`, and their sites in `build/AppIcons.ps1`. `app/Tweaks`, `app/Assets/Apps`
and `app/Data` are gone. Each moved file's first line starts "# From the native app", and the native tests find them by
that line. The installs' types Customization, Security and Files & disks are in both apps' type lists, under Tools.

## Considered Options

- **Port the features but keep the native Tweaks native only**: rejected by the user. The setting pages would name
  Tweaks the PowerShell app doesn't have.
- **The Graphics page (NVML) too**: left native only; it needs NVIDIA's library and a card to test.
- **List panels with rows, as the native page**: not taken. The PowerShell cards stay and only gain the pill, so a
  card looks the same on Home, Quick toggles and in the search.

## Consequences

- The PowerShell app loads 916 Tweaks (was 784: 132 came) with no problems, and Downloads lists 289 installs. Media holds 41,
  so the Winget test's cap per type is 45 now.
- `Get-AkariSettingSections`, `Get-AkariSettingPill`, `Test-AkariApplyRecommended`, `Get-AkariDifferText` and
  `Get-AkariApplyRecommendedText` (UI\Catalogue.ps1, pure) match the native `SettingGroups`,
  `CataloguePageViewModel.Sections`, `TweakCardViewModel.Pill` and `ApplyRecommendedAsync`. `tests/Catalogue.Tests.ps1`
  checks that every listed page names each of its Tweaks once, as `SettingGroupsTests` does.
- New Tweaks from now on go to `src/Tweaks`, for both apps.
- Later the same day (the user's ask: Akari-Tool builds a power plan and switches presets, AkariOS has its own plan
  and many choices): Optimize › Power is two Categories in both apps. **Power** keeps AkariOS's plan, mode, sleep and
  startup switches and device power saving (13 Tweaks). **Power plan** holds the active plan's 26 power setting
  Choices (`src/Tweaks/Optimize/Power plan/`), with presets above them: AkariOS, Balanced and Battery saver
  (`src/UI/PowerPresets.psd1`). A preset sets every Choice of the page through the one queue after one question, and
  the preset the plan is on says In use. The ids don't change, so presets and history files still match.
