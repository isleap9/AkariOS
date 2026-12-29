# Native: Akari-Tool in AkariOS (local, never committed to main)

PowerShell = sets up a fresh PC and is finished: `src/` gets no feature from this plan, only fixes.
Native = where Akari-Tool (`C:\Users\isleap\Documents\GitHub\Akari-Tool`, the user's old WinUI 3 app) comes back.

Decided with the user (2026-12-05):
- Take: the **Software section**, the **settings catalogue** (the old pages' missing settings), **Competitive Mode**.
- Not now: the shader cache cleaner, the playbook bits (ETW autologgers, IFEO, BCD), Home's PC card, Verify / Backup pages
  (AkariOS already has Check my setup, Import / Export and Undo in Settings).
- Navigation: the old tool's grouped pane. Setting pages: the old tool's rows. Sources: written fresh (below).

## The licence rule (rule 9)
Akari-Tool's `Features/*/Catalogs`, its model layer and its Software view models were built to match Winhance
(PolyForm Shield; its own AGENTS.md says some files are 1:1 copies). From those we take **ideas, layout and the list of
what exists**, never code, ids, names or descriptions:
- A setting's values and Windows default come from Microsoft's docs (policy CSP / ADMX reference), winutil (MIT,
  credited), the AkariOS playbook or `OneClick/reg.reg`, or reading a clean VM. One with no such source is left out.
- Our own ids (`privacy-…`, `explorer-…` in AkariOS's style), our own names and descriptions.
- Code we can port as it is: what the user wrote in Akari-Tool themself, not after Winhance. Competitive Mode
  (`Core/Competitive`, `Infrastructure/Services/Competitive*`, `ProcessSuspender`, `ProcessTuning`, `GameDetection`,
  `SteamLibrary`): check its git history first (`git log --follow`) and say so in the batch's notes.

The checklist of missing settings (made 2026-12-05 by registry value against `src/Tweaks` and `app/Tweaks`) is in
`app/akari-tool-missing.tsv`; tick each row off, or mark it "no source", as batches land.

## N1. Navigation (old tool's layout): done 2026-12-05, tests only
The pane becomes grouped, with headings, as Akari-Tool's (`NavigationViewItemHeader`), each Category its own page
instead of Optimize › Section › Category:

| Group | Items |
|---|---|
| (top) | Home |
| SOFTWARE | Windows apps, External apps |
| OPTIMIZE | Install AkariOS, Quick toggles, Gaming (+ Competitive Mode), Performance, Power, Network, Privacy, Update, Notifications, Graphics |
| CUSTOMIZE | Taskbar, Start, Explorer, Context menu, Theme, System, Input, Sound, Accessibility, Apps |
| ADVANCED | Advanced (System, Services, Scheduled tasks, Tuning, Display, Security, Features as its rows), Tools (its Categories as rows), Install USB, ISO Builder |
| footer | Settings |

- `Shell/NavTable.Groups`: headings (not collapsible: WinUI's headers don't), every Category its page (`Catalogue:<Section>/<Category>`
  keeps working for search, Home's links and presets); Hardware › Input joins Customize › Input's page; Hardware ›
  Graphics is its own item, "Graphics settings", under Graphics cards. Compact mode as now.
- Downloads' tabs move the pane's selection (`ShellState.Page`) until N3 replaces the page.
- Tests: every Category has a nav item (as `CategoryInfo`'s test does), routes, search still opens a row.
- ADR 0014 "The native app takes Akari-Tool's layout" (amends 0008 / 0011 for the native app only).

**N1's pane taken back (2026-12-06, ADR 0015).** The grouped pane read as confusing: the pane is the PowerShell app's
again (Home, Install AkariOS, Optimize with its five Sections, Quick toggles, Software, Graphics cards, Install USB, ISO
Builder; Settings in the footer), Categories open under their Section with Optimize › Section › Category crumbs.
Software is one item: Downloads' page with its Windows apps, External apps and Installed apps tabs.

## N2. Setting rows (old tool's look): done 2026-12-05, tests only
As built: the sections are in `app/Data/SettingGroups.psd1` (`@{ Groups = @( @{ Page; Name; Tweaks } ) }`), a listed
Category must name all its Tweaks (`SettingRowsTests`), an unlisted one is one untitled section; rows have no icon and
"What it changes" stays the details button; Apply recommended leaves out Advanced and Safe Mode Tweaks. Power's AC / DC
numbers wait for N8. Search results use the same rows (no bulk button); Quick toggles keep their look.
A Category page = sections with headings, each a card of compact rows, Windows 11 Settings' look:
- Row: icon, name, one-line description; on the right a switch, a dropdown, or for Power a number with AC / DC.
- Pills under the name: **Recommended** (matches AkariOS's value), **Windows default**, **Custom** (neither); the
  marks (restart, Safe Mode, Advanced / Caution) as now. An expander for "What it changes" (`TweakDetailsView`).
- Section header: "n differ from recommended" and **Apply recommended** (asks once, one Run through the change queue).
- Headings come from a native data file, not the Tweak files (`src` stays as it is): `app/Tweaks/Groups.psd1`
  = `@{ '<Section>/<Category>' = @( @{ Name = 'Security'; Tweaks = @('id', …) } … ) }`; a Tweak in no group goes under
  "More" and a test fails (as Categories.psd1). Groups for every existing Category written in this batch.
- `CataloguePageViewModel`: `Groups` of `SettingGroupViewModel` (`Rows`, `DifferCount`, `ApplyRecommendedAsync`);
  `TweakCardViewModel` gains `Pills`; search results use the same rows. Quick toggles keep their own look.

## N3. Software (old tool's Software page): done 2026-12-05, tests only, but More apps
As built: the page stays `DownloadsPage` / `DownloadsViewModel` (titled Software; its DI, nav keys and tests kept), with
Installed apps as a third tab; External apps' sections are the AppTypes (13, then Other and the Store restores) instead
of a new category table, since `src`'s AppTypes already split them that finely; Core's `Tweaks/SoftwareLists` (pure).
Uninstall selected takes installed picks; Update all is in the toolbar. **More apps** (the old catalogue's apps as
native-only install files) is left for its own batch, N3b.
N3b done 2026-12-05, tests only: 63 apps in `app/Tweaks/Apps/Install/` (105 winget ids the old catalogue had and AkariOS
lacked; left out: those AkariOS has under another id or as a Tool, end-of-life .NET runtimes, the C++ runtimes (one
install has them all), registry and PC cleaners (IObit, CCleaner, Wise), Parsec's drivers, Oracle Java, and Mercury, Maxthon,
StartIsBack++, Volume2, Hekasoft Backup, SugarSync, RustDesk (no longer on winget)). Caution = paid, a service or driver,
or changes Explorer / Start.
One page, two tabs (Windows apps / External apps; the two nav items open their tab), replacing Downloads:
- Header with a search box; a **shared toolbar** acting on the open tab: "n selected", Install selected, Uninstall
  selected (Windows apps: Remove selected), Refresh, the view switch **Card / Table / Compact**, **Sort** (Name A–Z,
  Z–A, Installed first, Not installed first), a Select menu (All shown, Installed, Not installed, None).
- Apps in **category sections** one under the other (headings with a count, collapsible), not one category at a time;
  the search filters every section and hides empty ones.
  - Windows apps: Store apps, Optional features, Windows features, Legacy apps (the four Remove lists; restore as now).
  - External apps: AkariOS's categories split finer (Browsers, Communication, Media, Gaming, Development, Utilities,
    Runtimes, Security, Files and disks, Remote access, Documents, Customization; `AppLists.DownloadCategories` + an
    `AppType` → category table), Update all apps in the toolbar's menu.
- Views: Card = the current store cards; Table = name, category, source, state columns (sortable headers);
  Compact = one-line rows with a box. The view and sort are saved in settings.json.
- Kept from the native Downloads: the install queue, states, Installed / Failed / Try again, the icons, the uninstall
  rules (`RemoveWith`, per-user installs).
- More apps: the old catalogue's apps AkariOS lacks, as **native-only** files in `app/Tweaks/Apps/Install/`, each from
  its winget id (`winget show`), our own description; data only. Listed in the checklist.
- Views: `SoftwarePage` (one), `SoftwareViewModel` (tabs, toolbar, `Sections`, `ViewMode`, `SortMode`); Core keeps the
  lists pure (`AppLists.Sections <cards> <query> <sort>`), tested as now with `FakeWinget`.

## N4–N8. The settings catalogue (native-only Tweaks in `app/Tweaks`)
Each batch: the Tweak files (data only where they can be; script blocks get their C# class in `AkariOS.Tweaks` and the
`WithCode` list), their rows in `Groups.psd1`, `NativeTweaksTests` (one owner per value against `src` too), the
checklist ticked, sources noted in each file's header line. No `AkariOS` mark: none joins the AkariOS preset.

| Batch | Page(s) | About | Notes |
|---|---|---|---|
| N4 | Privacy | 40 | Windows AI (Recall snapshots, Settings agent, agent connectors / workspaces, Copilot runtime, nudges), Paint AI, Edge AI policies not in `apps-edge-ai-off`, Office / Word / Excel / OneNote Copilot, advertising ID, speech, inking, Cortana, WiFi Sense, Workplace Join, Developer Mode. Microsoft's policy docs. |
| N5 | Explorer, Context menu | 32 | Full path, compact view, `.lnk`, protected files, check boxes, navigation pane options, separate process, empty drives, thumbnail cache; context entries (SFC, DISM, CHKDSK, Compress To, show extensions). |
| N6 | Taskbar, Start, Theme | 24 | Clock seconds, auto-hide (StuckRects3: a Mask row), badges, flashing, combine buttons (main / other displays: Choices), Aero Peek, Copilot / Recall pins, square corners, shortcut arrow, Spotlight. |
| N7 | Update, Notifications, Gaming / Performance | 30 | Update notifications, restart notifications, push notifications, bell icon; MMCSS Games profile (one Choice), NoLazyMode, overlays, Nagle (per interface: C#), large system cache, TSX, mouse hover time. |
| N8 | Power | 38 | `powercfg` settings on the active plan, AC and DC: display / sleep / hibernate / disk timeouts, USB selective suspend, PCIe link state, processor min / max, boost mode, EPP, increase / decrease policy and thresholds, buttons and lid, battery levels (laptops: `Requires = 'Laptop'`). One C# helper `PowerSettings` (GUID table, read / write through `IPowerCfg`, faked in tests); Default = the plan's own default index. A power plan dropdown at the page's top. |


**N4 done (2026-12-05).** New in `app/Tweaks/Optimize/Privacy`: `privacy-cortana-off` (AllowCortana), `privacy-advertising-id-off`
(AdvertisingInfo policy), `privacy-online-speech-off` (AllowInputPersonalization), `privacy-settings-agent-off` (WindowsAI
DisableSettingsAgent; Enterprise / Education only, Advanced), `privacy-office-optional-experiences-off` and
`privacy-office-content-analysis-off` (Office privacy policies; the second Caution, Advanced); in `app/Tweaks/Customize/Apps`:
`apps-edge-sidebar-off` and four more rows in `apps-edge-ai-off` (Entra page context, the M365 Copilot icon, inline compose,
sharing history with Copilot). Already covered: Recall snapshots (`privacy-copilot-ai`'s DisableAIDataAnalysis), five Edge AI
policies, KFMBlockOptIn. Left out, no Microsoft source or harmful (23 rows, `NOSOURCE` in the checklist): agent connectors /
workspaces, Copilot runtime, IsCopilotAvailable, Copilot nudges, generative AI and Copilot microphone access, Paint's AI,
Edge CopilotCDPPageContext (obsolete) and DevToolsGenAiSettings, Office per-app EnableCopilot and content safety, the inking
dictionary, TIPC, HasAccepted, Wi-Fi Sense (gone since 1803), Workplace Join, DisableLockWorkstation, Developer Mode, the
diagnostics toast.


**N5 done (2026-12-05).** New in `app/Tweaks/Customize/Explorer` (sections Views and selection, Behaviour; one more row in
Navigation pane): `explorer-show-protected-files` (Caution), `-full-path-title`, `-separate-process`, `-icons-only`,
`-no-type-overlay` (Microsoft's MS-GPPREF GlobalFolderOptionsVista), `-compact-view`, `-nav-expand-current`,
`-check-boxes`, `-restore-folders`, `-show-merge-conflicts`, `-keep-thumbnail-cache` (Sophia Script, MIT),
`-show-lnk-extension` (HKCR\lnkfile NeverShowExt, MSDN Magazine). Defaults: the Default profile's values where it holds
one (ShowSuperHidden 0, SeparateProcess 0, IconsOnly 0, ShowTypeOverlay 1, AutoCheckSelect 0, FullPath 0), else missing;
Thumbnail Cache Autorun 3. Already covered: Home's pin, the second removable drives entries, Take Ownership, the .ps1
menu. Left out (16, `NOSOURCE`): the full path in the address bar, always show menus (Microsoft's spec spells it
differently), the Explorer recommendations, cloud states, show all folders, typing in the list (the spec's String
contradicts the DWord), single click (a ShellState bit), encrypted files in colour (Microsoft names ShowCompColor),
hide empty drives, drive letters first (the spec's 1 vs the 4 Windows writes), libraries in the pane, and every added
context entry (SFC, DISM, CHKDSK, Compress To, show / hide extensions): no source for any.

**N6 done (2026-12-05).** New in `app/Tweaks/Customize/Taskbar`: `taskbar-clock-seconds` (Sophia, Win11, System tray), and three registry Choices in Layout, Advanced only (Default $null: missing is Windows' default, Revert deletes it; native tweaks are data only, no Value blocks): `taskbar-combine-buttons` (TaskbarGlomLevel; Sophia and Win11Debloat), `taskbar-combine-other-displays` (MMTaskbarGlomLevel) and `taskbar-other-displays-apps` (MMTaskbarMode; Win11Debloat). Covered: clean Start pins (`start-akarios-pins`), web suggestions (`privacy-web-search-policy`), clean taskbar (`taskbar-unpin-all`), verbose status (`system-verbose-logon`), Aero Peek (`performance-visual-effects`' EnableAeroPeek), Spotlight (`theme-no-desktop-spotlight`; Microsoft's DisableWindowsSpotlightFeatures policy is Enterprise / Education only). Left out, no source in winutil, Sophia, Win11Debloat or Microsoft's docs: auto-hide (StuckRects3), badges, flashing, thumbnail and auto-hide hover delays (ExtendedUIHoverTime), taskbar on other displays (MMTaskbarEnabled), small buttons (Windows 10 only), transparency and OLED transparency, Copilot / Recall pins, DWM effect mode, square corners, shortcut arrow.

**N7 done (2026-12-06).** New: `notifications-no-toasts-policy` (Pro, Advanced only) and `notifications-always-show-bell` (Win11, restart) in `app/Tweaks/Customize/Notifications` (Microsoft's ADMX_WPN and Start policy CSPs; the Category has no SettingGroups sections); in Optimize › Update › Restarts `update-restart-notification`, `update-restart-asap` (Caution, Advanced only; Sophia) and `update-notifications-off` (Pro; Microsoft's Update CSP UpdateNotificationLevel, 1 = restart warnings kept); `gaming-game-bar-tips-off` (Sophia) in Game Bar and recording; `display-overlays-off` (Caution, restart, Advanced only; winutil's "Fully Disabled" DisableOverlays). Covered: latest updates, metered downloads, startup delay, Win32 priority, Games CPU priority / scheduling / SFIO (`gaming-games-priority`), auto colour management, MPO minimum frame rate, show thumbnails (`explorer-icons-only`). Left out, no source: Explorer's whole-file-system search, mouse hover time (Microsoft documents only the SPI call), GPU Priority (Microsoft: not used), Background Only (Windows already False), Clock Rate, Pro Audio, NoLazyMode, Intel TSX and LargeSystemCache (no Microsoft page found), DWM composition policy, NVMe, Nagle (TcpAckFrequency: no doc read; it would also need C# per interface), ClearType, cursor shadow, thumbnail hibernation.

**N8 done (2026-12-06).** 26 power settings in `app/Tweaks/Optimize/Power` (sections Screen and sleep, Processor, Buttons and lid, Battery; USB selective suspend and PCI Express in Devices): Windows' own settings (GUIDs, options and ranges as powercfg /qh prints them), each a Choice with C# (`AkariOS.Tweaks/Optimize/Power/PowerSettings.cs`: one table, one base class) on the active plan, **one value for AC and DC alike** (a dropdown, not the AC / DC numbers first planned: the rows' dropdowns already exist, and a desktop has no battery), `Default` = the plan's own defaults from the registry (`Power\User\Default\PowerSchemes`, else the setting's `DefaultPowerSchemeValues`; Balanced's for a copied plan such as AkariOS's Ultimate); AC and DC that differ and aren't the defaults read as Custom. Recommended follows `power-ultimate-plan`'s values where it sets them. Processor tuning and battery settings are Advanced only; lid and battery `Requires = 'Laptop'`. **No power plan dropdown**: Choices are fixed lists, a PC's plans aren't, and `power-ultimate-plan` deletes the others; plan selection, slideshow, wireless, video, Intel / AMD / ATI and switchable graphics settings counted as covered by `power-ultimate-plan`. Left out: IE's JavaScript timer, When sharing media, Show Hibernate in the power menu (no source).

## N9. Competitive Mode
Port of the user's own Akari-Tool feature, under Gaming:
- A session around one game launch: priority (Above normal / High; never Realtime), I/O priority, Game Focus (suspend
  browsers, chat and media; never launchers, stores, anti-cheat, or the protected list), pause Windows Search and
  SysMain, a performance power plan and no power throttling for the game; all undone when the game exits.
- Every change written to `%LOCALAPPDATA%\AkariOS.Native\competitive.json` before it happens; on launch a leftover
  session asks to put things back; the game not starting in time = everything put back.
- Steam games start through Steam (AppID from the libraries: Core's VDF reader, as the games list); the game picker =
  the per-game list (X5) plus Add a game…; a desktop shortcut per game = `AkariOS-Native.exe --competitive <exe>`
  (windowless, `Cli`).
- Core `Machine/Competitive/` (`CompetitiveOptions`, `CompetitiveSession`, `SessionStore`, the plan of steps, pure),
  every OS call through one interface (`IProcessControl`, `IServiceControl`, `IPowerPlans`, `ISteam`) faked in tests
  (rule 12); App `CompetitiveViewModel` + page. Anti-cheat refusing a priority change = noted, the session goes on.

**N9 done (2026-12-06).** Core `Machine/Competitive/`: `CompetitiveSession.cs` (`CompetitiveOptions`, `CompetitiveGame`,
`CompetitiveState` = competitive.json's record with its owner process, `CompetitiveStore` = competitive.json and
competitive-options.json, `CompetitiveLists`: Game Focus's list (Akari-Tool's less the launchers), the never list
(Windows' own, launchers and stores, anti-cheat), WSearch and SysMain, the plans, the times, `PickPlan`, `Suspends`),
`CompetitiveParts.cs` (`IProcessControl`, `IServiceControl`, `IPowerPlans`, `ISteam`, bundled as `CompetitiveSystem`;
the real ones guarded: ntdll's suspend and I/O priority, SetProcessInformation's power throttling, the game and Steam
started as the user through `UserProcess.Launch`, ServiceStart for startup types, powercfg for plans) and
`CompetitiveMode.cs` (`RunAsync`: the plan (the first of AkariOS's Ultimate, Windows' Ultimate, High performance this PC
has; never one made), Game Focus, the services (Disabled first, then stopped), the start (Steam with its AppID, else the
exe), up to 120 s for the game (240 s while Steam starts), then each of its processes tuned (High = high I/O too;
Above normal leaves I/O alone; a refusal is a note), watched every 3 s until gone 30 s; `End`, `Leftover`, `PutBack`,
`OtherRunning`; delay and clock injected). `GameInfo.AppId` from the appmanifest. App: `CompetitiveViewModel` (a card
over Optimize › Gaming's games list: priority, Game Focus, pause services, performance plan, the session's line, End
session; each game row's Play and desktop shortcut), the leftover question at launch, the window closing ends a
session (and the closing question names it); `AkariOS-Native.exe --competitive <exe>` (`Cli.Competitive`, no window,
akari.log: a leftover put back first). Not a page of its own: the per-game list already is the game picker. Tests
`CompetitiveTests` (Core: whole sessions on fakes; App: shortcut, AppID, leftover lines, the CLI's refusals).

## Order and checks
N1 → N2 (the frame), then N3, then N4–N8 in any order, N9 last. `dotnet test --solution AkariOS.Native.sln` after each.
Never launch the native exe here. The user checks each batch on the VM (Competitive Mode with a real game on their PC);
a short list per batch, nothing more.

## Open
- Release: the native app's version comes from `src/Core/Version.ps1`. A native-only release still bumps it (the
  PowerShell app ships unchanged under the new number), or the native app gets its own version: decide at N1's end.
