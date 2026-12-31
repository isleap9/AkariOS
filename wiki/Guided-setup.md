# Guided setup

**Guided** is for a PC you already use. It is in the **PowerShell app** (Install AkariOS > Guided > **Choose changes**); the native app no longer has it since 2.5.0. Instead of applying the full One-click preset, you pick the apps to remove, the apps to install and the tweaks to change yourself, review every change, then apply them together in one Run. Nothing changes while you choose.

Guided has three steps: **Apps**, **Tweaks**, and **Review & Apply**.

## Before you start

- Guided runs with administrator rights.
- A System Restore point is made before the first change of the session, unless an AkariOS restore point already exists (it is then reused). See [Settings, recovery & undo](Settings-recovery).
- If you choose Safe Mode tweaks (Defender, UAC, services, scheduled tasks), the Run restarts into Safe Mode to finish them and comes back by itself. Save your work first.
- Installs need an internet connection; winget must work (Downloads can reinstall it from Tools > Fixes > WinGet reinstall if needed).

## Step 1 - Apps

The Apps step has a **Remove** side and an **Install** side. The lists are read from this PC; apps and features that aren't installed are shown dimmed or left out.

### Remove

Use the tabs to switch between four lists:

| Tab | What it lists |
|---|---|
| **Store apps** | Preinstalled Store apps, with their icons, descriptions and risk ratings. The Microsoft Store, Photos, Paint, Notepad, Snipping Tool and the runtimes are on the keep-list and stay. |
| **Optional features** | Windows capabilities such as Windows Media Player Legacy, WordPad, PowerShell ISE, speech and handwriting language packs, OpenSSH Client and more. |
| **Windows features** | Windows features such as .NET Framework 3.5, Internet Explorer 11, Windows Media Player, XPS printing, SMB 1.0 and others. |
| **Legacy apps** | The separate removals: Microsoft Edge, WebView2, OneDrive, Remote Desktop Connection, the old Snipping Tool, GameInput, update health tools and so on. |

Each row has a checkbox, an icon, its name, description, a source label and a risk badge when it needs one. **Only installed** narrows the list to what this PC has.

The toolbar has:

- **Quick select** with **Recommended** (Win11Debloat's Safe pick), **AkariOS** (FR33THY's keep-list and pick) and any preset you saved, to tick many rows at once.
- **Clear selection** to untick everything.
- A search box to filter by name, description or source.
- A count of how many are selected.

### Install

The install tabs show the 290 apps AkariOS can install through winget (and the few that download directly). Use the cards' ticks to choose apps; they are installed after the tweaks in the same Run. See [Downloads](Downloads) for categories, sorting, updating and uninstalling.

## Step 2 - Tweaks

This step lists every one-file Tweak this PC can use, grouped by Section and Category. The same rows appear in Optimize, with the same descriptions, risk badges, restart and Safe Mode marks and live states.

- **Toggle:** tick the row to apply it; leave it unticked to leave it alone. A ticked Toggle whose current state is already optimized is not run again.
- **Choice:** pick **No change**, a value, or the Windows default. The Recommended and Windows default values are marked beside their options.
- **Action:** tick it to run it. Actions are one-shot (installs, cleanups, checks) and say what they do.
- **Risk badges:** **Caution** and **Advanced** changes are marked; Advanced ones lower security or stability on purpose and ask before applying.
- **AkariOS badge:** the setting is part of One-click's AkariOS setup.
- **State:** the live state is read in the background: **Optimized**, **Default**, **Custom** or **Unknown**.

The toolbar has:

- **Quick select**: the built-in presets (including **AkariOS**), **Last used** from your previous Guided Run, and presets you saved from Guided.
- **Save current as preset...** to save the current picks to `%LOCALAPPDATA%\Akari\presets` so they appear in Quick select later.
- **Clear selection**.
- **Show current state** to reset rows to what this PC has now instead of your picks.
- A filter box that opens matching Categories.

Saved presets are the same file format the CLI and Import / Export use; see [Command line & presets](Command-line).

## Step 3 - Review & Apply

Review shows three summary cards: **Apps to remove**, **Apps to install** and **Tweaks to change**. The full lists follow:

- each Store app or feature to remove
- each app to install
- each tweak with its current value and the value it will get (From -> To)
- a note when the plan needs Explorer restarted or a restart, Safe Mode wait or pending reboot
- hidden Advanced settings in an expander, so they are still visible before you apply

Choose **Apply** and confirm once. AkariOS then:

1. makes a restore point if the session doesn't have one yet (an existing AkariOS restore point is reused)
2. runs every change in the background job, one at a time, showing progress and each row's state (Waiting, Working, Applied, Failed or Skipped)
3. restarts Explorer once at the end when a change needs it
4. for Safe Mode tweaks, restarts into Safe Mode, runs them, and restarts back to normal Windows
5. shows the result: counts for Applied, Failed and Skipped, a **Needs attention** list with **Open log**, and the Skipped list

The Run is saved to history: **Settings > Recovery > Undo the last run** can put the changed settings back to your previous values, and Home shows **Since AkariOS** numbers after the next restart. Removed apps and installs cannot be undone, and the review tells you so before you apply.

## Tips

- Start with **Recommended** or the **AkariOS** pick in Apps, then adjust. On a PC you already use, leave out what you still need.
- Use Optimize or Quick toggles for one-off changes: they apply right away instead of building a Guided Run.
- Want to repeat the same choices on another PC? After a Guided Run, **Last used** has your picks; Settings > Export settings saves this PC's current settings; both load in Guided on the other PC. See [Import / Export](Import-Export).
- If Windows changed some of AkariOS's settings after an update, **Settings > Recovery > Check my setup** opens Guided's Tweaks step with those changes ticked so you can review and re-apply them.
