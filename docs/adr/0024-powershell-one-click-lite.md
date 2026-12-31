# 0024: One-click Lite in the PowerShell app

Date: 2027-01-01. Status: accepted.

The PowerShell app's Install AkariOS page matches the native one: One-click Standard and One-click Lite side by side, one
browser row for both, a Customize screen each, and a confirmation that lists what the setup will do.

- **Guided stays**, in a card under the two: Import and Check my setup open it, and it is this app's only.
- **One preset file**: `src/Presets/AkariOS-Lite.json`, which the native app embeds too. Guided's Quick select leaves it
  out, since most of it is Lite's own steps.
- **Lite's own steps** are one-file Tweaks in `src/Tweaks/OneClick/Lite`, with the native `LiteTweaks.cs` values (a test
  compares them). They set values other Tweaks own, so the loader's one-owner rule skips Section OneClick, whose Tweaks are
  never listed. Their Defaults are the owning Tweak's, so a Revert goes back to Windows' own value.
- **Skipped from a block**: a block that throws `Skipped: <why>` gets a Skipped Outcome (the native `SkippedException`),
  used while Windows Update holds reserved storage.
- **Gaming Services** is one of the Xbox apps in both apps now: keeping them kept everything but the package Game Pass
  games need.
