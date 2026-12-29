# Native 1.8.0: Graphics cards (local, never committed to main)

PowerShell = sets up a fresh PC; native = looks after the PC you live on. New features go native; PowerShell gets fixes.

## Done (2026-12-01, tests only: never run on real hardware)
1. Graphics page: facts, PCIe link, live numbers, Restart card.
2. Settings A: power limit, core clock limit, try for 15 s / Keep / Go back / Driver defaults.
3. Settings B: core and memory offsets (page limits: core -300..300, memory -500..1500 MHz).

4. Storage: Optimize > Tools > Cleanup, under the disconnected devices: a drive's biggest folders and files, read only.
5. Five Windows Update Tweaks (Optimize > Update): no automatic restart while signed in, no Update and shut down,
   latest updates early, other Microsoft products, metered downloads.

## Done in 1.9.0 (2026-12-02, tests only)
- Saved profiles per card and a profile at sign-in (a scheduled task; turned off by itself when the PC stops within a
  minute after setting it).
- Fan speed: every fan at a set speed (30 % at least), through NVML's documented fan calls; in profiles too.
- Fan curve: four points (40, 55, 70, 85 °C), run by a windowless AkariOS process now and at every sign-in.

## Not done, on purpose
- Voltage curve (undocumented NVAPI). AMD: dropped (the user, 2026-12-02).

## Check on a real NVIDIA card (save your work first; close Afterburner)
1. Open Graphics cards: numbers move and match nvidia-smi. Nothing has changed (nvidia-smi -q -d POWER).
2. Power limit down to 200 W, Try settings, wait 15 s: nvidia-smi says 250 W again.
3. The same, Keep: 200 W. Driver defaults: 250 W.
4. Limit core clock to 2400, Keep, run a game: the clock stays at or below it. Driver defaults: back to normal.
5. Core +15: it asks first. Keep, run a game, Driver defaults.
6. Try settings, then close the window, Close anyway: the earlier values are back.
7. Restart card: black for a moment, then the page reads the card again.
8. Restart the PC after Keep: the driver's own settings are back.

## Check on the VM (no NVIDIA card)
1. Graphics cards opens, says no card was found or lists the card without settings.
2. Optimize > Tools > Cleanup > Storage: Scan C:, Stop works, the folders and files add up, Open shows the folder.
3. Optimize > Update: the five new Tweaks apply and revert (Windows Update > Advanced options shows the three switches move);
   the two policies only on Pro.

## Next (1.9.0; Auto HDR, VRR and auto colour management done 2026-12-02, plan docs/plans/2026-12-02-registry-parts.md)
Auto HDR / VRR as Toggles with the part-of-a-value fix (`DirectXUserGlobalSettings`); Windows Update controls.
