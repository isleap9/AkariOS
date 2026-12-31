# Remove apps

**Remove apps** is the removal side of Downloads > Windows apps and of Guided's Apps step (PowerShell app). It removes preinstalled Store apps, optional features, Windows features and the separate legacy app removals you don't want. What you remove can be installed again where Windows or the Store allows it.

Open it from **Downloads > Windows apps**, or use the Remove part of **Guided setup**.

## The four lists

| List | What it removes | Notes |
|---|---|---|
| **Store apps** | Preinstalled Store apps (UWP/MSIX packages) for every user and their provisioned copy. | Names, descriptions and risk levels come from Win11Debloat's list. The keep-list keeps the Microsoft Store, Photos, Paint, Notepad, Snipping Tool, Calculator, the runtimes and the frameworks apps need. |
| **Optional features** | Windows optional features (capabilities) through DISM: language speech/OCR/handwriting, Media Player Legacy, IE mode, WordPad, OpenSSH Client, PowerShell ISE, Fax & Scan and more. | A capability that isn't on this Windows is left out. |
| **Windows features** | Windows features through DISM: .NET Framework 3.5, Internet Explorer 11, Media Features, XPS/PDF printing, Work Folders, SMB 1.0, WCF bits, SMB Direct and others. | Features on the keep-list (Search, Defender, .NET 4.8, DirectPlay) are not offered for removal. |
| **Legacy apps** | Separate removals shipped as Actions: Microsoft Edge, WebView2 Runtime, OneDrive, Remote Desktop Connection, the old Snipping Tool, GameInput, Update Health Tools, the Update for x64, Brlapi, and Edge Update where it applies. | Each says why it is separate. Edge and WebView2 are separate so you can keep WebView2 while removing Edge. |

## Selecting and removing

- Each row has a checkbox, a 28 px icon, its name and description, a **Caution** or **Advanced** badge when it needs one, and the source (Store, Windows, FR33THY and so on). Checked rows are tinted.
- **Only installed** hides what this PC doesn't have.
- The toolbar's **Quick select** has **Select recommended** (Win11Debloat's Safe pick for Store apps, keep-lists for features), **AkariOS** (FR33THY's pick) and **Clear**. **Remove (n)** starts the removal.
- **Remove (n)** asks for confirmation with the names and starts one Job after the session's restore point.
- A Store app removal removes it for every user and its provisioned copy; the next Store app in the batch reuses one app-package list read.
- Optional features are removed in one DISM call where possible; Windows features are turned off in one DISM call and read back to confirm. Items that are already gone count as done.
- Legacy removals run their Action's own Detect, Apply and Revert. Edge and WebView2 removal share the Edge Update cleanup: whichever goes last removes Edge Update.
- **Advanced** removals ask first and explain the trade-off (for example removing WebView2 breaks apps and Windows pages that need it until it is installed again).

## Putting things back

- **Store apps** removed here appear in **Downloads > Windows apps** as **Removed** with an **Install** button. Install reinstalls them from the Microsoft Store through winget. Removed Store apps also appear in Download's **Restore removed apps** category.
- **Optional features and Windows features** are not reinstalled from this page. Use **Optimize > Advanced > Features** for the features AkariOS supports turning on (.NET 3.5, Hyper-V, Sandbox, WSL, Legacy Media, NFS, OpenSSH Server), or Windows' **Turn Windows features on or off**.
- **Legacy apps** can be installed again from Downloads (for example Edge, WebView2 Runtime, OneDrive, Remote Desktop Connection) or Windows' own installers.
- Removals are **not** undone by Settings > Recovery > Undo the last run: Undo covers settings. The confirmation says so before you remove anything.

## One-click and Guided

- **One-click** uses the `appx/*`, `capability/*` and `feature/*` wildcards plus the non-keep legacy removals from the AkariOS preset, adjusted by its Store apps, Xbox, Edge and OneDrive answers.
- **Guided** uses the same lists in its Apps step; only the rows you tick are removed.
- The Store apps and features removed during One-click are the same ones this page shows, so you can review the result and reinstall anything you still need.

## Related pages

- [Downloads](Downloads)
- [Guided setup](Guided-setup)
- [One-click](One-click)
- [Optimize & tweaks](Optimize) (Advanced > Features)
