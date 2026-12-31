# Downloads

**Downloads** installs the apps you need through winget, updates them all, uninstalls what you pick, and puts back the Store apps, optional features and Windows features that the debloat removed. The native app calls this page **Downloads** too (its internal page key is Software).

Downloads has two sections under a selector bar: **Windows apps** and **External apps**. Each card shows the app's own icon, name, type or source, description, and a tick. Clicking anywhere on a card selects it.

## External apps

The **External apps** section lists 290 apps: browsers, game launchers, communication, media, dev tools, runtimes and utilities.

- **Categories:** All, Gaming, Browsers, Communication, Media, Tools, Development. Each filter maps the underlying app types (for example Gaming = game launchers and gaming & hardware; Development = runtimes, dev tools and languages & SDKs).
- **Search** filters by name or description.
- **Sort** and **View** change the card order and grid density.
- **Select** cards and click the accent **Install (n)** button, or press **Update all apps** in the header to run `winget upgrade --all`.
- Apps install one after another; each card shows Waiting / Installing with a progress line, then Installed. A failed install says why and has **Try again**.
- Installed apps show an action menu: **Uninstall** (right-click or the "..." button). The row's app source is added under its name; a Caution install's warning is shown in the card.
- **Restore removed apps** is the last category: the Store apps whose removal entries exist, installable back from the Microsoft Store. It is also where a removed Store app can be put back from **Windows apps**.

Installs through winget run without elevation prompts (winget runs where needed). Some apps download directly from the AkariOS-Files release when winget doesn't carry them. Apps with extra setup steps (browser policies, startup entries, shortcuts, updater removal) run those automatically as part of the install.

**Update all apps** runs winget's `upgrade --all --include-unknown`. If an update needs a restart, AkariOS says so; otherwise it reports how many updated.

## Windows apps

The **Windows apps** section is the Remove apps page inside Downloads. It lists what you can remove, and what has been removed can be installed again here:

- **Store apps** — preinstalled Store apps, each with its icon, name, description and risk; removed ones are marked **Removed** and show **Install** when they can come back from the Store.
- **Optional features** — Windows capabilities (Language packs, Media Player Legacy, IE mode, WordPad and more).
- **Windows features** — Windows features (XFS printing, Work Folders, .NET 3.5 and others).
- **Legacy apps** — Edge, WebView2, OneDrive, Remote Desktop Connection, the old Snipping Tool and other separate removals.

Use the list's selector bar to switch between them. Each list has:

- **Select recommended** (Win11Debloat's Safe pick for Store apps; the keep-lists for the others), **AkariOS** (FR33THY's pick) and **Clear**.
- **Only installed** to show only what this PC has.
- A search box and a **Remove (n)** button.
- On each card: **Installed** with a Remove tick, **Removed** with **Install** when it can be put back, or "Can't be put back here" for features that Windows doesn't reinstall from the Store.

Selecting cards and pressing **Remove (n)** asks for confirmation with the names, then starts one removal job after the restore point. Advanced items ask first. Each card leaves the list as its removal finishes. Removed Store apps can be brought back from the same lists via **Install**; they are queued with the install job.

## How changes run

- Installs and removals run one at a time in the background job; the rest of the app stays usable while they run.
- Installs **do not** make a restore point (apps are not settings); removals from Windows apps do follow the session's restore point rule.
- The results appear as toasts and in **Recent activity**; errors go to `akari.log`.
- Removing a Store app removes it for every user and its provisioned copy; the Microsoft Store, Photos, Paint, Notepad, Snipping Tool and the runtimes stay on the keep-list.

## Troubleshooting app installs

- If winget is missing or broken, use **Optimize > Tools > Fixes > WinGet reinstall**, or install/update **App Installer** from the Microsoft Store.
- Some portable packages (CPU-Z, OCCT, O&O ShutUp10++) installed from an elevated account are installed for every user automatically so the app can open them; apps that are per-user say so if they can't be installed this way.
- An app whose install asks for a reboot reports it; finish the reboot before using the app.
- Microsoft Store re-registration and Store products go through the Store first, then winget, then `wsreset -i`.

## Related pages

- [Remove apps](Remove-apps)
- [Guided setup](Guided-setup) (PowerShell app: install picks in the same Run as changes)
- [Import / Export](Import-Export) (apps are not part of an exported settings file)
- [Troubleshooting](Troubleshooting)
