# Startup, services & tasks

Three live lists under Optimize show what starts with Windows and what runs in the background. Each row changes right away, one at a time, through the Catalogue's queue with the session's restore point first.

## Startup apps

**Optimize > Tools > Startup** lists every app that starts with Windows, the way Task Manager's Startup apps tab shows them. The page's Tweak, **oneclick-startup-cleanup**, sits above the list and removes all startup entries in one go (an Action).

- **Where they come from:** `HKCU` and `HKLM` `Run` keys (including 32-bit `WOW6432Node`), the per-user and all-users Startup folders. `RunOnce` entries are left out, as Task Manager does.
- **Columns:** name, command, publisher (from the exe's company name), location (Run key or folder, user or machine), and whether it's on.
- **Switch:** turns the entry on or off using Windows' `StartupApproved` values - the same mechanism Task Manager uses. Turning it back on restores the entry exactly as it was.
- **Remove:** deletes the entry (the Run value or the Startup folder file) after asking. It can't be undone.
- **Filters:** All, On, Off, This user, All users. The search box filters by name, command, publisher or location.
- **Refresh** reads the list again. The count line shows how many startup apps there are and how many are on.

## Services

**Optimize > Advanced > Services** lists every Windows service by default only the ones AkariOS, FR33THY and ZOICWARE change; **Show all** shows every service like Windows' Services console.

- Each row shows the service's display name, name, description, status (Running / Stopped), what the AkariOS picks set it to, and its startup type.
- **Startup type:** Automatic, Automatic (delayed start), Manual, Disabled. Changing it writes the service's Start and DelayedAutostart values (or runs as TrustedInstaller when an admin can't change it).
- **Start / Stop** changes the running state.
- **Show all** lists every service, and the startup type drop-down shows the Windows default where AkariOS knows it.
- **Filters:** All, Running, Automatic, Manual, Disabled, Changed. Search matches the name, display name and description.
- **Critical services:** disabling or stopping a service Windows needs (RPC, DCOM, Plug and Play, User Manager, Event Log, audio, network/DHCP/DNS and others) asks first and explains that Windows may not start, sign in or work properly until it is set back (in Safe Mode if needed).
- **Refresh** reads the services again. The list is read once in the background; changes are queued.

The Category's own Tweaks sit above the list: `advanced-services-off` (Choice: AkariOS recommended - most services off except what Windows needs, plus print spooler Manual; Light; Manual; Windows default), FR33THY's all-off Toggle, and the quick switches `services-wifi-off`, `services-bluetooth-off`, `services-vpn-off` and `services-printing-off`.

## Scheduled tasks

**Optimize > Advanced > Scheduled tasks** lists the scheduled tasks that FR33THY and ZOICWARE turn off by default, with who turns them off and why. **Show all** lists every task on this PC, like Task Scheduler.

- Each row has a switch that turns the task on or off right away.
- **Filters:** All, Enabled, Disabled, Windows (`\Microsoft\...`), Apps (tasks apps added, such as updaters).
- The search box filters by task name, folder or description.
- **Refresh** reads the tasks again.
- The Category's Tweak **advanced-remove-scheduled-tasks** sits above the list and removes every task FR33THY and ZOICWARE turn off (an Action; it asks first).

## How changes run

- Lists are read once per session in the background; **Refresh** reads them again.
- A change goes through the same queue as Optimize: one at a time, with the session's restore point first (if there isn't one yet).
- Results show on the row and in **Recent activity**; failures show the reason and go to `akari.log`.
- A service's startup type or a task can be changed back on its row (the startup type drop-down or the task's switch); the row shows the Windows default where AkariOS knows it.

## Related pages

- [Optimize & tweaks](Optimize)
- [Troubleshooting](Troubleshooting)
- [Settings, recovery & undo](Settings-recovery)
