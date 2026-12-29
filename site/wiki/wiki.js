/* AkariOS Wiki: sidebar toggle, search, "On this page" TOC, heading anchors, code copy,
   live version/stars. No dependencies. */
(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];

  /* ---- Sidebar: collapsible on desktop, drawer on mobile ---- */
  const html = document.documentElement;
  const menuBtn = $('#docsMenu');
  const scrim = $('#navScrim');
  const desktop = window.matchMedia('(min-width: 961px)');
  const KEY = 'akari-wiki-nav-collapsed';
  try { if (desktop.matches && localStorage.getItem(KEY) === '1') html.classList.add('docs-nav-collapsed'); } catch {}
  const setExpanded = () => {
    if (!menuBtn) return;
    const open = desktop.matches
      ? !html.classList.contains('docs-nav-collapsed')
      : document.body.classList.contains('docs-nav-open');
    menuBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
  };
  const closeDrawer = () => { document.body.classList.remove('docs-nav-open'); setExpanded(); };
  if (menuBtn) {
    menuBtn.addEventListener('click', () => {
      if (desktop.matches) {
        html.classList.toggle('docs-nav-collapsed');
        try { localStorage.setItem(KEY, html.classList.contains('docs-nav-collapsed') ? '1' : '0'); } catch {}
      } else {
        document.body.classList.toggle('docs-nav-open');
      }
      setExpanded();
    });
    setExpanded();
  }
  if (scrim) scrim.addEventListener('click', closeDrawer);
  $$('.docs-sidebar a').forEach(a => a.addEventListener('click', () => { if (!desktop.matches) closeDrawer(); }));
  desktop.addEventListener('change', () => { closeDrawer(); setExpanded(); });

  /* ---- On this page + heading anchors ---- */
  const tocList = $('#tocList');
  const heads = $$('.docs-content h2[id]');
  heads.forEach(h => {
    const a = document.createElement('a');
    a.className = 'anchor';
    a.href = '#' + h.id;
    a.setAttribute('aria-label', 'Link to this section');
    a.textContent = '#';
    h.append(a);
  });
  if (tocList && heads.length) {
    tocList.innerHTML = heads.map(h => {
      const label = [...h.childNodes].filter(n => !(n.nodeType === 1 && n.classList.contains('anchor'))).map(n => n.textContent).join('').trim();
      return `<li><a href="#${h.id}">${label.replace(/&/g, '&amp;').replace(/</g, '&lt;')}</a></li>`;
    }).join('');
    const links = $$('a', tocList);
    const spy = () => {
      const y = scrollY + 120;
      let cur = heads[0];
      for (const h of heads) { if (h.getBoundingClientRect().top + scrollY <= y) cur = h; }
      links.forEach(a => a.classList.toggle('is-active', a.getAttribute('href') === '#' + cur.id));
    };
    addEventListener('scroll', spy, { passive: true });
    spy();
  }

  /* ---- Copy buttons on code blocks ---- */
  $$('.docs-content pre').forEach(pre => {
    const code = pre.querySelector('code');
    if (!code) return;
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'copy-code-btn';
    btn.textContent = 'Copy';
    btn.addEventListener('click', async () => {
      const txt = code.textContent;
      try { await navigator.clipboard.writeText(txt); }
      catch { const t = document.createElement('textarea'); t.value = txt; document.body.append(t); t.select(); document.execCommand('copy'); t.remove(); }
      btn.textContent = 'Copied';
      setTimeout(() => { btn.textContent = 'Copy'; }, 1600);
    });
    pre.append(btn);
  });

  /* ---- Search ---- */
  const SEARCH = [
    { t: "Get started", p: "Overview", h: "index.html#get-started", d: "Basics, One-click, Native app, Guided setup" },
    { t: "Features", p: "Overview", h: "index.html#features", d: "Optimize and tweaks, Quick toggles, Downloads, Remove apps, per-game settings, startup services tasks, disk space, Install USB, ISO Builder, Import Export" },
    { t: "Reference", p: "Overview", h: "index.html#reference", d: "Settings recovery undo, Command line presets, Tweaks internals, Troubleshooting, Contributing" },
    { t: "What's new in 2.4.0", p: "Overview", h: "index.html#whats-new", d: "2.4.0 native app released again, first-run restore point, visual effects fixes, tests in CI and releases" },
    { t: "Overview", p: "Overview", h: "index.html", d: "AkariOS documentation, wiki, start here, install, pages, reference, what is new in 2.4.0" },
    { t: "Basics", p: "Basics", h: "basics.html", d: "Welcome to AkariOS. This page covers what the app is, how to get it running, how it keeps your PC recoverable, and what each part of the app does." },
    { t: "What is AkariOS?", p: "Basics", h: "basics.html#what-is-akarios", d: "AkariOS is a Windows debloat and optimization tool built for gaming. It: removes preinstalled Store apps, optional features, Windows features and legacy apps you don't wa" },
    { t: "Requirements", p: "Basics", h: "basics.html#requirements", d: "| | | |---|---| | Windows | Windows 10 22H2 or Windows 11 (Home, Pro, LTSC, IoT) | | PowerShell | Windows PowerShell 5.1 (built into Windows) for the PowerShell app | | N" },
    { t: "Installing AkariOS", p: "Basics", h: "basics.html#installing-akarios", d: "Open PowerShell and paste: iwr 'https://github.com/isleap9/AkariOS/releases/latest/download/Akari.ps1' -useb | iex It asks for administrator rights, downloads the latest " },
    { t: "Tweak vocabulary", p: "Basics", h: "basics.html#tweak-vocabulary", d: "AkariOS uses a small, consistent set of words throughout the app and this wiki: | Term | Meaning | |---|---| | Tweak | One change to Windows, defined in its own file and " },
    { t: "Safety first", p: "Basics", h: "basics.html#safety-first", d: "AkariOS is built so you can see, undo and repeat every change: Restore point first. The first time you open AkariOS it offers once to create a System Restore point. Befor" },
    { t: "What's in the app", p: "Basics", h: "basics.html#whats-in-the-app", d: "The PowerShell app has these pages: | Page | What it does | |---|---| | Home | Start One-click or Guided, see \"Since AkariOS\" before/after metrics, quick settings and rec" },
    { t: "Settings and logs", p: "Basics", h: "basics.html#settings-and-logs", d: "The PowerShell app keeps its settings, presets, logs and run history in %LOCALAPPDATA%\\Akari, so they survive updates: akari.log - the app's log (the previous log is kept" },
    { t: "Command line", p: "Basics", h: "basics.html#command-line", d: "The GUI and the command line share the same engine. From an elevated PowerShell in the app folder: .\\Akari.ps1 -List # every tweak id .\\Akari.ps1 -Apply id1,id2 # apply t" },
    { t: "Next steps", p: "Basics", h: "basics.html#next-steps", d: "Ready to set up a fresh PC? Read One-click. Want to pick every change yourself? Read Guided setup. Trying the other app? Read Native app. Looking for a reference? Use the" },
    { t: "One-click", p: "One-click", h: "one-click.html", d: "One-click is the full AkariOS setup in one go, recommended for a fresh Windows install. It removes bloat, tunes Windows, cleans and reinstalls graphics drivers, handles the trip th" },
    { t: "Before you start", p: "One-click", h: "one-click.html#before-you-start", d: "Use a fresh install or a PC you can reinstall. Remove anything you can't afford to lose first. Connect to the internet. Windows Update and Store changes, the browser, run" },
    { t: "The questions One-click asks", p: "One-click", h: "one-click.html#the-questions-one-click-asks", d: "One-click asks a series of simple questions, one dialog each. Back changes a previous answer; Next moves on; Cancel on any step stops everything and nothing is changed. T" },
    { t: "The warning before it starts", p: "One-click", h: "one-click.html#the-warning-before-it-starts", d: "After the summary, AkariOS shows a final warning built from your answers. It reminds you to: run it on a fresh install or a PC you can reinstall that Undo puts settings b" },
    { t: "What happens when it runs", p: "One-click", h: "one-click.html#what-happens-when-it-runs", d: "One-click runs the built-in AkariOS preset (src/Presets/AkariOS.json) in Akari's own console window, after the app window closes. The native app does the same: its window" },
    { t: "After One-click", p: "One-click", h: "one-click.html#after-one-click", d: "Restarts are automatic. Your PC may restart several times. Don't shut it down or interrupt it; it picks up where it left off. Computer restarts into Safe Mode on purpose." },
    { t: "If something goes wrong", p: "One-click", h: "one-click.html#if-something-goes-wrong", d: "Nothing happens after a restart: make sure you don't power off during a phase; the run resumes from %ProgramData%\\Akari\\run.json through the Akari.ps1 -Resume RunOnce ent" },
    { t: "Native app", p: "Native app", h: "native-app.html", d: "The native app (AkariOS-Native.exe) is AkariOS as a C# WPF application on .NET 10. It has its own engine and catalogue, needs no PowerShell engine, and uses no webview. Its red, bl" },
    { t: "Installing and updating", p: "Native app", h: "native-app.html#installing-and-updating", d: "Download AkariOS-Native-Setup.exe from Releases. The installer puts the app in C:\\Program Files\\AkariOS, adds an AkariOS Start menu shortcut and offers a desktop shortcut" },
    { t: "What the native app has", p: "Native app", h: "native-app.html#what-the-native-app-has", d: "| Page | What it does | |---|---| | Home (Dashboard) | Live CPU load chart, memory gauge, system and storage cards, Since AkariOS before/after numbers, update and drift b" },
    { t: "What is shared and what differs", p: "Native app", h: "native-app.html#what-is-shared-and-what-differs", d: "Shared between the apps: the same Tweak catalogue, ids, states, risk levels and presets (a test keeps the two apps' tweak lists equal) built-in and user presets in %LOCAL" },
    { t: "Where the native app keeps its files", p: "Native app", h: "native-app.html#where-the-native-app-keeps-its-files", d: "The native app has its own data folders; presets are shared with the PowerShell app: | Path | Contents | |---|---| | %LOCALAPPDATA%\\AkariOS.Native | akari.log (and akari." },
    { t: "Command line", p: "Native app", h: "native-app.html#command-line", d: "The native exe has the same CLI as Akari.ps1, with double-dash switches: AkariOS-Native.exe --list AkariOS-Native.exe --apply id1,id2 AkariOS-Native.exe --revert id1,id2 " },
    { t: "Guided setup", p: "Guided setup", h: "guided-setup.html", d: "Guided is for a PC you already use. Instead of applying the full One-click preset, you pick the apps to remove, the apps to install and the tweaks to change yourself, review every " },
    { t: "Before you start", p: "Guided setup", h: "guided-setup.html#before-you-start", d: "Guided runs with administrator rights. A System Restore point is made before the first change of the session, unless an AkariOS restore point already exists (it is then r" },
    { t: "Step 1 - Apps", p: "Guided setup", h: "guided-setup.html#step-1-apps", d: "The Apps step has a Remove side and an Install side. The lists are read from this PC; apps and features that aren't installed are shown dimmed or left out. Use the tabs t" },
    { t: "Step 2 - Tweaks", p: "Guided setup", h: "guided-setup.html#step-2-tweaks", d: "This step lists every one-file Tweak this PC can use, grouped by Section and Category. The same rows appear in Optimize, with the same descriptions, risk badges, restart " },
    { t: "Step 3 - Review & Apply", p: "Guided setup", h: "guided-setup.html#step-3-review-and-apply", d: "Review shows three summary cards: Apps to remove, Apps to install and Tweaks to change. The full lists follow: each Store app or feature to remove each app to install eac" },
    { t: "Tips", p: "Guided setup", h: "guided-setup.html#tips", d: "Start with Recommended or the AkariOS pick in Apps, then adjust. On a PC you already use, leave out what you still need. Use Optimize or Quick toggles for one-off changes" },
    { t: "Optimize & tweaks", p: "Optimize & tweaks", h: "optimize.html", d: "Optimize is the tweak catalogue: every change AkariOS can make, grouped like Windows 11 Settings, with each setting's live state on this PC. Changes apply right away, one at a time" },
    { t: "How the Optimize pages work", p: "Optimize & tweaks", h: "optimize.html#how-the-optimize-pages-work", d: "Sections: Optimize, Customize, Hardware (shown as Graphics & Hardware), Advanced and Tools. Open a Section to see its Categories, then open a Category. Cards: each Tweak " },
    { t: "Optimize", p: "Optimize & tweaks", h: "optimize.html#optimize", d: "Gaming gathers the tweaks that affect play: game mode and scheduling, Game Bar and recording, display and graphics, startup and background work, network, input and access" },
    { t: "Customize", p: "Optimize & tweaks", h: "optimize.html#customize", d: "| Category | What it covers | |---|---| | Taskbar | Left alignment, position, size, lock, multi-display, unpin, small icons, search/Task view/Widgets/news/Copilot/Chat/Me" },
    { t: "Hardware", p: "Optimize & tweaks", h: "optimize.html#hardware", d: "Graphics: MSI mode, P0 state, open display settings, NVIDIA settings and HDCP off, NVIDIA Resizable BAR force, AMD settings and ULPS off, Intel settings. Input: mouse pol" },
    { t: "Advanced", p: "Optimize & tweaks", h: "optimize.html#advanced", d: "Advanced holds the changes that need a decision: most are Advanced only (left out of Guided unless asked) and some are Safe Mode changes that only work in Safe Mode. | Ca" },
    { t: "Tools", p: "Optimize & tweaks", h: "optimize.html#tools", d: "| Category | Groups | |---|---| | Setup | Create a restore point, activation, Home to Pro, update all apps. | | Drivers | Latest NVIDIA, AMD and Intel drivers, DDU clean," },
    { t: "Risk badges", p: "Optimize & tweaks", h: "optimize.html#risk-badges", d: "| Badge | Meaning | |---|---| | Safe | No trade-offs for most PCs. | | Caution | Read the description first; some apps or setups may need it. | | Advanced | Lowers securi" },
    { t: "Related pages", p: "Optimize & tweaks", h: "optimize.html#related-pages", d: "Optimize's live pages Per-game settings Disk space Quick toggles Settings, recovery & undo Tweaks & internals" },
    { t: "Quick toggles", p: "Quick toggles", h: "quick-toggles.html", d: "Quick toggles puts the switches gamers reach for most on one page. Each one applies the moment you flip it, and each is the same Tweak as its card in Optimize with the same State, " },
    { t: "The groups", p: "Quick toggles", h: "quick-toggles.html#the-groups", d: "| Group | Switches | |---|---| | Gaming | Game Mode, Game DVR off, Hardware GPU scheduling (HAGS), Multiplane overlay off, Fullscreen exclusive | | System | Background ap" },
    { t: "How it works", p: "Quick toggles", h: "quick-toggles.html#how-it-works", d: "Each row shows the switch, the setting's name and its live state in a pill: Recommended, Windows default or Custom value. Toggling a switch queues the change right away, " },
    { t: "Notes on the switches", p: "Quick toggles", h: "quick-toggles.html#notes-on-the-switches", d: "Game DVR: turns Game DVR and background recording off. Game Mode and Game Bar stay independent. HAGS: hardware-accelerated GPU scheduling; needs a restart on most PCs. Mu" },
    { t: "Related pages", p: "Quick toggles", h: "quick-toggles.html#related-pages", d: "Optimize & tweaks Startup, services & tasks Guided setup Settings, recovery & undo" },
    { t: "Downloads", p: "Downloads", h: "downloads.html", d: "Downloads installs the apps you need through winget, updates them all, uninstalls what you pick, and puts back the Store apps, optional features and Windows features that the deblo" },
    { t: "External apps", p: "Downloads", h: "downloads.html#external-apps", d: "The External apps section lists 290 apps: browsers, game launchers, communication, media, dev tools, runtimes and utilities. Categories: All, Gaming, Browsers, Communicat" },
    { t: "Windows apps", p: "Downloads", h: "downloads.html#windows-apps", d: "The Windows apps section is the Remove apps page inside Downloads. It lists what you can remove, and what has been removed can be installed again here: Store apps — prein" },
    { t: "How changes run", p: "Downloads", h: "downloads.html#how-changes-run", d: "Installs and removals run one at a time in the background job; the rest of the app stays usable while they run. Installs do not make a restore point (apps are not setting" },
    { t: "Troubleshooting app installs", p: "Downloads", h: "downloads.html#troubleshooting-app-installs", d: "If winget is missing or broken, use Optimize > Tools > Fixes > WinGet reinstall, or install/update App Installer from the Microsoft Store. Some portable packages (CPU-Z, " },
    { t: "Related pages", p: "Downloads", h: "downloads.html#related-pages", d: "Remove apps Guided setup (install picks in the same Run as changes) Import / Export (apps are not part of an exported settings file) Troubleshooting" },
    { t: "Remove apps", p: "Remove apps", h: "remove-apps.html", d: "Remove apps is the removal side of Downloads > Windows apps and of Guided's Apps step. It removes preinstalled Store apps, optional features, Windows features and the separate lega" },
    { t: "The four lists", p: "Remove apps", h: "remove-apps.html#the-four-lists", d: "| List | What it removes | Notes | |---|---|---| | Store apps | Preinstalled Store apps (UWP/MSIX packages) for every user and their provisioned copy. | Names, descriptio" },
    { t: "Selecting and removing", p: "Remove apps", h: "remove-apps.html#selecting-and-removing", d: "Each row has a checkbox, a 28 px icon, its name and description, a Caution or Advanced badge when it needs one, and the source (Store, Windows, FR33THY and so on). Checke" },
    { t: "Putting things back", p: "Remove apps", h: "remove-apps.html#putting-things-back", d: "Store apps removed here appear in Downloads > Windows apps as Removed with an Install button. Install reinstalls them from the Microsoft Store through winget. Removed Sto" },
    { t: "One-click and Guided", p: "Remove apps", h: "remove-apps.html#one-click-and-guided", d: "One-click uses the appx/, capability/ and feature/ wildcards plus the non-keep legacy removals from the AkariOS preset, adjusted by its Store apps, Xbox, Edge and OneDriv" },
    { t: "Related pages", p: "Remove apps", h: "remove-apps.html#related-pages", d: "Downloads Guided setup One-click Optimize & tweaks (Advanced > Features)" },
    { t: "Per-game settings", p: "Per-game settings", h: "per-game-settings.html", d: "Optimize > Gaming has a list of the games installed on this PC. Each game has three switches that apply right away, and the native app adds Competitive Mode." },
    { t: "Finding games", p: "Per-game settings", h: "per-game-settings.html#finding-games", d: "AkariOS looks for games in: Steam — the Steam library folders (libraryfolders.vdf) and each app's manifest. Epic Games — the launcher's installed manifests. GOG — GOG's g" },
    { t: "The three switches", p: "Per-game settings", h: "per-game-settings.html#the-three-switches", d: "Each switch writes one registry value; turning it off removes that value or puts back the default: | Switch | What it sets | |---|---| | High-performance GPU | HKCU\\Softw" },
    { t: "Competitive Mode (native app)", p: "Per-game settings", h: "per-game-settings.html#competitive-mode-native-app", d: "In the native app, Optimize > Gaming shows a Competitive Mode card above the game list: Options: CPU priority (High or Above normal), turn on Game Mode focus, pause backg" },
    { t: "Related pages", p: "Per-game settings", h: "per-game-settings.html#related-pages", d: "Optimize & tweaks Install USB Troubleshooting" },
    { t: "Startup, services & tasks", p: "Startup, services & tasks", h: "startup-services-tasks.html", d: "Three live lists under Optimize show what starts with Windows and what runs in the background. Each row changes right away, one at a time, through the Catalogue's queue with the se" },
    { t: "Startup apps", p: "Startup, services & tasks", h: "startup-services-tasks.html#startup-apps", d: "Optimize > Tools > Startup lists every app that starts with Windows, the way Task Manager's Startup apps tab shows them. The page's Tweak, oneclick-startup-cleanup, sits " },
    { t: "Services", p: "Startup, services & tasks", h: "startup-services-tasks.html#services", d: "Optimize > Advanced > Services lists every Windows service by default only the ones AkariOS, FR33THY and ZOICWARE change; Show all shows every service like Windows' Servi" },
    { t: "Scheduled tasks", p: "Startup, services & tasks", h: "startup-services-tasks.html#scheduled-tasks", d: "Optimize > Advanced > Scheduled tasks lists the scheduled tasks that FR33THY and ZOICWARE turn off by default, with who turns them off and why. Show all lists every task " },
    { t: "How changes run", p: "Startup, services & tasks", h: "startup-services-tasks.html#how-changes-run", d: "Lists are read once per session in the background; Refresh reads them again. A change goes through the same queue as Optimize: one at a time, with the session's restore p" },
    { t: "Related pages", p: "Startup, services & tasks", h: "startup-services-tasks.html#related-pages", d: "Optimize & tweaks Troubleshooting Settings, recovery & undo" },
    { t: "Disk space", p: "Disk space", h: "disk-space.html", d: "Optimize > Tools > Cleanup > Disk space shows what fills a drive: its biggest folders and files, scanned in the background. It is read only: nothing is deleted from this page, and " },
    { t: "Using it", p: "Disk space", h: "disk-space.html#using-it", d: "1. Pick a drive. The system drive comes first; fixed and removable drives that are ready are listed. 2. Press Scan. The scan runs in its own runspace, so you can keep usi" },
    { t: "Notes", p: "Disk space", h: "disk-space.html#notes", d: "The scan reads metadata only; it doesn't modify or delete anything. Sizes are approximate and can change while Windows writes to the drive. To actually clean up, use the " },
    { t: "Related pages", p: "Disk space", h: "disk-space.html#related-pages", d: "Optimize & tweaks Troubleshooting" },
    { t: "Install USB", p: "Install USB", h: "install-usb.html", d: "Install USB generates an autounattend.xml answer file for a Windows install USB. It is a full port of Christoph Schneegans' unattend generator (MIT): the same sections, field names" },
    { t: "Saving the file", p: "Install USB", h: "install-usb.html#saving-the-file", d: "At the top of the page is the drive bar: Drive: removable drives and others that have sources\\install.wim or .esd on them are found first; drives without Windows setup ar" },
    { t: "The form", p: "Install USB", h: "install-usb.html#the-form", d: "The form has the generator's sections as expanders. The first one is open at start; each header says Default or Changed from the default. A branch's fields only apply whi" },
    { t: "Using the file", p: "Install USB", h: "install-usb.html#using-the-file", d: "Copy autounattend.xml to the root of a Windows install USB (next to the sources folder from the Windows ISO). Windows Setup reads it at startup and applies your choices. " },
    { t: "Related pages", p: "Install USB", h: "install-usb.html#related-pages", d: "ISO Builder Basics One-click" },
    { t: "ISO Builder", p: "ISO Builder", h: "iso-builder.html", d: "ISO Builder makes a custom Windows 11 ISO: it removes the Store apps, features and Windows AI you don't want, can add this PC's drivers, adds an answer file, and can bake AkariOS i" },
    { t: "Before you start", p: "ISO Builder", h: "iso-builder.html#before-you-start", d: "Windows 11 only. An ISO whose edition is older than build 22000 is refused. A work folder on an NTFS drive with at least 25 GB free. The default is C:\\AkariISO; Desktop, " },
    { t: "The six steps", p: "ISO Builder", h: "iso-builder.html#the-six-steps", d: "Pick a mode: | Mode | What it does | Keeps | |---|---|---| | AkariOS (recommended) | The AkariOS setup out of the box: One-click's app removals done in the image, its reg" },
    { t: "What a mode's build does", p: "ISO Builder", h: "iso-builder.html#what-a-modes-build-does", d: "The steps run in order: mount the ISO and export the edition to install.wim; add this PC's drivers (if picked); remove the picked Store apps, features, capabilities and p" },
    { t: "Related pages", p: "ISO Builder", h: "iso-builder.html#related-pages", d: "Install USB One-click Troubleshooting Command line & presets" },
    { t: "Import / Export", p: "Import / Export", h: "import-export.html", d: "Import / Export saves this PC's AkariOS settings to a JSON file and loads them on another PC. Both are in Settings > Settings files (and the Home tile in the PowerShell app). Apps " },
    { t: "Export", p: "Import / Export", h: "import-export.html#export", d: "Settings > Settings files > Export settings asks where to save the file and writes a preset named after this PC, for example Exported from MYPC.json. It contains: one Tog" },
    { t: "Import", p: "Import / Export", h: "import-export.html#import", d: "Settings > Settings files > Import settings (or the Home tile in the PowerShell app) asks for a file: an exported settings file or any AkariOS preset. AkariOS reads the f" },
    { t: "The preset file", p: "Import / Export", h: "import-export.html#the-preset-file", d: "A preset is a small JSON file: { \"Name\": \"Exported from MYPC\", \"Description\": \"Settings exported from MYPC on 2026-12-29 10:00\", \"Tweaks\": [ \"gaming-game-mode\", \"gaming-h" },
    { t: "Related pages", p: "Import / Export", h: "import-export.html#related-pages", d: "Guided setup Command line & presets Settings, recovery & undo" },
    { t: "Settings, recovery & undo", p: "Settings, recovery & undo", h: "settings-recovery.html", d: "Settings is the gear item in the sidebar (called Settings in the PowerShell app and Settings in the native app). It holds Appearance, Settings files, Recovery and About. Its page h" },
    { t: "Appearance", p: "Settings, recovery & undo", h: "settings-recovery.html#appearance", d: "In the PowerShell app: App theme: Light, Dark, Use system setting. Switching cross-fades and follows Windows' theme changes while set to system. Accent colour: Akari crim" },
    { t: "Settings files", p: "Settings, recovery & undo", h: "settings-recovery.html#settings-files", d: "Import settings and Export settings: see Import / Export. Exported files are presets and can be loaded on another PC through Guided." },
    { t: "Recovery", p: "Settings, recovery & undo", h: "settings-recovery.html#recovery", d: "Opens Windows' System Restore dialog. Opens the log folder. The log is akari.log (the PowerShell app keeps the older half as akari.log.1 when it reaches 2 MB). The native" },
    { t: "About and updates", p: "Settings, recovery & undo", h: "settings-recovery.html#about-and-updates", d: "Shows the version, the last update check's status, Update now when a newer release is available, Check for updates, and What's new (the release notes, shortened). The upd" },
    { t: "First-run restore point", p: "Settings, recovery & undo", h: "settings-recovery.html#first-run-restore-point", d: "The first time you open either app, after the window paints, it shows a dialog titled System Protection offering Create Restore Point or Skip: Create Restore Point makes " },
    { t: "Where your data lives", p: "Settings, recovery & undo", h: "settings-recovery.html#where-your-data-lives", d: "PowerShell app: | Path | Contents | |---|---| | %LOCALAPPDATA%\\Akari\\akari.log (and .1) | App and run log | | %LOCALAPPDATA%\\Akari\\state.json | Remembered tweak states | " },
    { t: "Keyboard shortcuts", p: "Settings, recovery & undo", h: "settings-recovery.html#keyboard-shortcuts", d: "Ctrl+F or Ctrl+E opens the search and focuses it (and opens the pane when compact); Enter opens the results or selected suggestion. Alt+Left goes back in page history (th" },
    { t: "Related pages", p: "Settings, recovery & undo", h: "settings-recovery.html#related-pages", d: "Troubleshooting Command line & presets Import / Export Native app" },
    { t: "Command line & presets", p: "Command line & presets", h: "command-line.html", d: "The GUI and the command line share the same engine. The PowerShell app's CLI is Akari.ps1; the native app has the same commands in AkariOS-Native.exe with double-dash switches. Bot" },
    { t: "PowerShell app", p: "Command line & presets", h: "command-line.html#powershell-app", d: ".\\Akari.ps1 -List .\\Akari.ps1 -Apply id1,id2 .\\Akari.ps1 -Revert id1,id2 .\\Akari.ps1 -Preset AkariOS .\\Akari.ps1 -Preset .\\my-settings.json .\\Akari.ps1 -RevertPreset my-s" },
    { t: "Native app", p: "Command line & presets", h: "command-line.html#native-app", d: "AkariOS-Native.exe (installed in C:\\Program Files\\AkariOS) accepts the same commands with double-dash switches: AkariOS-Native.exe --list AkariOS-Native.exe --apply id1,i" },
    { t: "Presets", p: "Command line & presets", h: "command-line.html#presets", d: "A preset is a JSON file with a name, an optional description and a list of Tweaks: { \"Name\": \"My preset\", \"Description\": \"What it changes\", \"Tweaks\": [ \"gaming-game-mode\"" },
    { t: "Individual scripts", p: "Command line & presets", h: "command-line.html#individual-scripts", d: "AkariOS-Scripts-<version>.zip contains one self-contained .ps1 script per one-file Tweak (not One-click steps), one Installers.ps1 menu for app installs, and one script e" },
    { t: "Examples", p: "Command line & presets", h: "command-line.html#examples", d: "What would the AkariOS preset change right now? .\\Akari.ps1 -DryRun -Preset AkariOS Apply a few tweaks and revert one .\\Akari.ps1 -Apply gaming-game-mode,gaming-hags,win3" },
    { t: "Related pages", p: "Command line & presets", h: "command-line.html#related-pages", d: "Import / Export Guided setup One-click Tweaks & internals" },
    { t: "Tweaks & internals", p: "Tweaks & internals", h: "tweaks-internals.html", d: "AkariOS is built around a small engine and a data-driven catalogue: every Tweaks is a file that returns a PowerShell hashtable, and the GUI, the CLI, the presets and the individual" },
    { t: "Tweak files", p: "Tweaks & internals", h: "tweaks-internals.html#tweak-files", d: "One file per Tweak, at src/Tweaks/<Section>/<Category>/<Name>.ps1 (data-list Groups have one data file instead). A Tweak returns a hashtable with an Id, Name, Section, Ca" },
    { t: "Loading and rules", p: "Tweaks & internals", h: "tweaks-internals.html#loading-and-rules", d: "The loader reads src/Tweaks//.ps1, validates each file (has an Id, a Kind, a Revert path for Toggle / Choice, a known Requirement, no duplicate id, no registry overlap) a" },
    { t: "State, Run and outcomes", p: "Tweaks & internals", h: "tweaks-internals.html#state-run-and-outcomes", d: "Get-AkariState reads a Toggle: Optimized (matches Apply), Default (matches stock Windows), Custom (readable, neither) or Unknown (can't read). A Run takes a list of items" },
    { t: "Phases and restarts", p: "Tweaks & internals", h: "tweaks-internals.html#phases-and-restarts", d: "A Run with phases is saved to run.json in %ProgramData%\\Akari (native: %ProgramData%\\AkariOS.Native). Before a phase that ends in a restart, AkariOS sets Windows' Safe Bo" },
    { t: "Phases of One-click", p: "Tweaks & internals", h: "tweaks-internals.html#phases-of-one-click", d: "The built-in AkariOS preset has three phases: Preparation (Normal), Safe Mode: Windows Security, UAC and drivers (Safe Mode) and Debloat and tweaks (Normal). The engine i" },
    { t: "Import / Export, history and originals", p: "Tweaks & internals", h: "tweaks-internals.html#import-export-history-and-originals", d: "Export reads the States of one-file Toggles and Choices (not Actions, Entries, Apps, OneClick or Tools) and writes a preset with the applied Toggles and non-default Choic" },
    { t: "The individual scripts and Unattend / ISO data", p: "Tweaks & internals", h: "tweaks-internals.html#the-individual-scripts-and-unattend-iso-data", d: "build/Scripts.ps1 builds AkariOS-Scripts-<version>.zip: it reads every one-file Tweak, finds the Core functions and variables it calls, and writes a self-contained .ps1 w" },
    { t: "Related pages", p: "Tweaks & internals", h: "tweaks-internals.html#related-pages", d: "Optimize & tweaks Command line & presets Development & contributing Basics" },
    { t: "Troubleshooting", p: "Troubleshooting", h: "troubleshooting.html", d: "Most problems leave a clear line in the log and can be fixed from the app. This page covers the common ones. For a bug report, save a support file first (see below)." },
    { t: "First steps for any problem", p: "Troubleshooting", h: "troubleshooting.html#first-steps-for-any-problem", d: "1. Settings > Recovery > Save a support file saves a zip of the logs, state, settings, run record and system.txt with your names removed. Attach it to an issue: https://g" },
    { t: "Installation and startup", p: "Troubleshooting", h: "troubleshooting.html#installation-and-startup", d: "AkariOS.exe, AkariOS-Native-Setup.exe and the native exe are not code-signed. Click More info, then Run anyway. If you downloaded the zip, right-click the zip > Propertie" },
    { t: "Restore points and safety", p: "Troubleshooting", h: "troubleshooting.html#restore-points-and-safety", d: "The first-run offer and the per-session restore point show the failure reason. Common causes: System Protection couldn't be enabled, not enough disk space for shadow copi" },
    { t: "Changes, States and Undo", p: "Troubleshooting", h: "troubleshooting.html#changes-states-and-undo", d: "Open the log for the error. On Optimize, the card shows the failure and can be retried; in a Run, the result lists it under Needs attention with Open log. Typical causes:" },
    { t: "Apps and Store", p: "Troubleshooting", h: "troubleshooting.html#apps-and-store", d: "1. Open Optimize > Tools > Fixes > WinGet reinstall to reinstall/update App Installer. The app also tries Install-AkariAppInstaller automatically when winget doesn't work" },
    { t: "ISO Builder and Install USB", p: "Troubleshooting", h: "troubleshooting.html#iso-builder-and-install-usb", d: "Only Windows 11 images (build 22000 and newer) are accepted. The output folder must be on an NTFS drive with about 25 GB free. Desktop and Documents may be blocked by Con" },
    { t: "Graphics drivers (DDU)", p: "Troubleshooting", h: "troubleshooting.html#graphics-drivers-ddu", d: "One-click can remove your graphics and audio drivers in Safe Mode with Display Driver Uninstaller. After the run, Windows uses a basic display driver until you install a " },
    { t: "Native app specifics", p: "Troubleshooting", h: "troubleshooting.html#native-app-specifics", d: "No Legacy page: the old frozen AkariOS-Ultimate scripts are only in the PowerShell app. Graphics cards page shows no live numbers or tuning: NVIDIA's library (NVML) is ne" },
    { t: "Where to get help", p: "Troubleshooting", h: "troubleshooting.html#where-to-get-help", d: "GitHub Issues: attach the support file and say what you did. Discord: ask for help. Releases: changelog, older versions and checksums." },
    { t: "Development & contributing", p: "Development & contributing", h: "contributing.html", d: "AkariOS is MIT-licensed and open to contributions: new tweaks, fixes, docs and tests. This page is the quick tour; AGENTS.md is the full contributor and coding-agent guide." },
    { t: "The repository", p: "Development & contributing", h: "contributing.html#the-repository", d: "src/ what the PowerShell app runs from: Akari.ps1, Core/, UI/, Tweaks/, Presets/, OneClick/, Assets/ tests/ Pester 3.4 suites (they never change this PC: test keys, TestD" },
    { t: "Tests", p: "Development & contributing", h: "contributing.html#tests", d: "PowerShell (Pester 3.4): powershell -NoProfile -ExecutionPolicy Bypass -File tests\\Run.ps1 The suite runs every tests/.Tests.ps1 file. It uses TestDrive:, test keys under" },
    { t: "Adding a tweak", p: "Development & contributing", h: "contributing.html#adding-a-tweak", d: "1. Create src/Tweaks/<Section>/<Category>/<TweakName>.ps1 returning a hashtable (see Tweaks & internals for the fields). One Tweak per file. 2. Every Toggle and Choice mu" },
    { t: "The native app", p: "Development & contributing", h: "contributing.html#the-native-app", d: "The native app is C# WPF on .NET 10 (app/AkariOS.App, engine in app/AkariOS.Core / AkariOS.Engine / AkariOS.Catalog). It has no webview, no HTML/CSS/JS UI and no Rust run" },
    { t: "Website and wiki", p: "Development & contributing", h: "contributing.html#website-and-wiki", d: "site/index.html is the website; site/assets/ has its CSS, logo and favicon; site/wiki/ is the docs/wiki HTML. .github/workflows/pages.yml publishes site/ to GitHub Pages " },
    { t: "Decisions and plans", p: "Development & contributing", h: "contributing.html#decisions-and-plans", d: "Architecture decisions are recorded as ADRs in docs/adr/; large changes get a plan in docs/plans/. Recent ones cover the native app's WPF with the Rust UI (ADR 0020, plan" },
    { t: "Releases", p: "Development & contributing", h: "contributing.html#releases", d: "Releases are made from git tags: 1. Bump $AkariVersion in src/Core/Version.ps1 and update the site/README version. 2. Commit and push main. 3. Tag the version and push th" },
    { t: "License and credit", p: "Development & contributing", h: "contributing.html#license-and-credit", d: "AkariOS is MIT licensed. AkariOS builds on FR33THY Ultimate and WinSux, Win11Debloat, ZOICWARE and zISO Tweaker, winutil, Sophia Script, Christoph Schneegans' unattend ge" }
  ];
  const input = $('#docsSearch'), panel = $('#searchResults');
  let hits = [], sel = 0;
  const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  const hl = (text, terms) => {
    let out = esc(text);
    for (const term of terms) {
      if (!term) continue;
      const re = new RegExp('(' + term.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + ')', 'gi');
      out = out.replace(re, '<mark>$1</mark>');
    }
    return out;
  };
  const closeSearch = () => { if (panel) { panel.classList.remove('active'); panel.innerHTML = ''; } hits = []; };
  const renderSearch = () => {
    if (!panel || !input) return;
    const q = input.value.trim().toLowerCase();
    if (!q) { closeSearch(); return; }
    const terms = q.split(/\s+/).filter(Boolean);
    hits = SEARCH.map(e => {
      const text = (e.t + ' ' + e.p + ' ' + e.d).toLowerCase();
      if (!terms.every(t => text.includes(t))) return null;
      let score = 0;
      for (const t of terms) { if (e.t.toLowerCase().includes(t)) score += 4; if (e.d.toLowerCase().includes(t)) score += 1; }
      return { ...e, score };
    }).filter(Boolean).sort((a, b) => b.score - a.score).slice(0, 8);
    sel = 0;
    if (!hits.length) {
      panel.innerHTML = '<div class="search-none">No matches. Try “One-click”, “DDU”, “restore point” or “keyboard”.</div>';
      panel.classList.add('active');
      return;
    }
    panel.innerHTML = hits.map((e, i) => `<a class="search-result${i === 0 ? ' active' : ''}" href="${e.h}" role="option"><span class="sr-head"><span class="sr-title">${hl(e.t, terms)}</span><span class="sr-page">${esc(e.p)}</span></span><span class="sr-snippet">${hl(e.d, terms)}</span></a>`).join('');
    panel.classList.add('active');
  };
  const moveSel = d => {
    if (!hits.length) return;
    sel = (sel + d + hits.length) % hits.length;
    $$('.search-result', panel).forEach((el, i) => el.classList.toggle('active', i === sel));
    const active = $$('.search-result', panel)[sel];
    if (active) active.scrollIntoView({ block: 'nearest' });
  };
  if (input && panel) {
    input.addEventListener('input', renderSearch);
    input.addEventListener('focus', () => { if (input.value.trim()) renderSearch(); });
    input.addEventListener('keydown', e => {
      if (e.key === 'ArrowDown') { e.preventDefault(); moveSel(1); }
      else if (e.key === 'ArrowUp') { e.preventDefault(); moveSel(-1); }
      else if (e.key === 'Enter') { if (hits[sel]) { e.preventDefault(); location.href = hits[sel].h; } }
      else if (e.key === 'Escape') { input.value = ''; closeSearch(); input.blur(); }
    });
    document.addEventListener('click', e => { if (!e.target.closest('.search-container')) closeSearch(); });
    document.addEventListener('keydown', e => {
      if (e.key === '/' && !/^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement.tagName) && !e.ctrlKey && !e.metaKey && !e.altKey) {
        e.preventDefault(); input.focus(); input.select();
      }
      if (e.key === 'Escape') closeDrawer();
    });
  } else {
    document.addEventListener('keydown', e => { if (e.key === 'Escape') closeDrawer(); });
  }

  /* ---- Live release version and GitHub stars ---- */
  fetch('https://api.github.com/repos/isleap9/AkariOS/releases/latest').then(r => r.ok ? r.json() : null).then(r => {
    if (!r || !r.tag_name) return;
    const v = 'v' + r.tag_name.replace(/^v/, '');
    $$('.ver').forEach(e => e.textContent = v);
  }).catch(() => {});
  fetch('https://api.github.com/repos/isleap9/AkariOS').then(r => r.ok ? r.json() : null).then(r => {
    if (!r || !r.stargazers_count) return;
    const s = $('#stars');
    if (s) { s.textContent = '★ ' + r.stargazers_count.toLocaleString(); s.style.display = 'inline'; }
  }).catch(() => {});
})();
