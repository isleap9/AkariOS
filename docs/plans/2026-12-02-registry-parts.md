# Rows that own part of a value (2026-12-02)

Status: built 2026-12-02 (the user said go). As planned, with these choices: Entry / Mask only on a Toggle's rows (a
Choice's row is refused: none needs one); the VRR entry split out of `gaming-windowed-optimizations` into
`gaming-vrr-optimizations-off` in both apps (AkariOS, so the PowerShell app's AkariOS setup does what it did); Auto HDR
writes `AutoHDREnable=1` (Akari Dash's value: check on the VM what Settings writes).

## The bug

`gaming-windowed-optimizations` writes the whole `DirectXUserGlobalSettings` string
(`SwapEffectUpgradeEnable=1;VRROptimizeEnable=0;`): Apply erases every other entry (`AutoHDREnable`, ones Windows
adds), Revert deletes the value. `performance-visual-effects` writes all 8 bytes of `UserPreferencesMask`: Apply and
Revert overwrite bits no Tweak owns (other effects, ClickLock, menu settings). Both apps.

## The row

A value row may own part of its value. Two forms, never both on one row:

- **Entry** (after Akari Dash's `RegistryEntryLocation`): `Entry = 'SwapEffectUpgradeEnable'` on a `String` row.
  The value is `name=value;name=value;`. Value / Default = the entry's text (`'1'`); Default `$null` = the entry
  removed, and the value deleted when no entry is left. Writing keeps the other entries and their order; a new entry
  goes last. Names compare case-insensitively; parts are trimmed.
  `@{ Path = 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences'; Name = 'DirectXUserGlobalSettings'; Type = 'String'; Entry = 'SwapEffectUpgradeEnable'; Value = '1'; Default = $null }`
- **Mask**: `Mask = '0e,0c,04,00,00,00,00,00'` (hex text, as `ConvertFrom-AkariHex`) on a `Binary` row: the row owns
  those bits only. Written = (current AND NOT mask) OR (Value AND mask); a missing value starts from Default's bytes
  (else Value's). State compares the masked bits only. `performance-visual-effects`' mask = Value XOR Default, so its
  Apply / Revert move exactly the bits they move today, and nothing else.

One Core function per app turns a part row into an ordinary whole-value row for this moment
(`Resolve-AkariPartRow <row> <Mode>` / `RegistryEngine.Resolve`): it reads the value, merges, and returns
`@{ Path; Name; Type; Value }` (Value `$null` = delete). Every writer calls it first, so `Invoke-AkariRegistry`,
`Invoke-AkariRegistryTrusted` (a refused write, the ISO's fallback), `Write-AkariIsoRegistry`, the native `Invoke`,
`InvokeWhole` (its rollback already remembers the whole value) all stay as they are past that line.
One reader (`Get-AkariRowValue <row>` / `RegistryEngine.ReadRow`): the entry's text, or the masked bytes; State,
`Get-AkariChoiceValue` and Drift go through it.

## Everywhere rows are used

| Part | Change |
|---|---|
| Loader (both) | New rules, Errors: Entry only on a `String` value row, no `;` / `=` in the entry name or texts; Mask only on `Binary`, as long as Value and Default; not both. Fields carried on `RegistryRow` (`Entry`, `Mask`). |
| One owner (both) | Key `path\|name\|entry`. Two Entry rows of one value: fine when the entries differ. Two Mask rows: fine when the masks don't overlap. A whole-value row and a part row of the same value clash, either order. |
| State, Choice, Drift | Through the reader above; nothing else changes. |
| Undo / History (both) and native Originals | Supported, not excluded. `UndoRow` gets optional `Entry` / `Mask`; Exists / Data = the entry's text (or the whole bytes); Restore writes back only that entry / those bits. Records without the fields read as today; `Test-AkariUndoable` / `Undoable` unchanged. |
| ISO bake (both) | Supported: the bake writes through the same resolve, into the image's own hive (a fresh image has no value: the entry becomes the whole string). `Test-AkariIsoBakeable` / `IsoWizard` unchanged. |
| Export | Nothing: it reads States. |
| PsData / RowScript | Nothing new: plain keys. |
| reg.reg test (`Customize.Tests`) | An Entry row matches when reg.reg's string holds `name=value`; a Mask row when the masked bits match. |
| Native "What it changes" / search | `DirectXUserGlobalSettings › AutoHDREnable`, and the masked bytes. |

One-click's `oneclick-registry` still imports reg.reg's whole string: One-click is not touched. On a fresh PC it
changes nothing (nothing else is in the string yet).

## Tests

- PowerShell: `tests/Registry.Tests.ps1` (merge, order, last entry deletes the value, mask over existing bits, missing
  value, State), Loader (the new Errors, the owner rules), History (undo of an entry while another Tweak changed a
  neighbour), Iso (bake of an entry row into a test hive), Customize (reg.reg).
- Native: `RegistryEngineTests`, `LoaderTests`, `HistoryTests`, `OriginalsTests`, `IsoWizardTests`.
- Oracles: `RegistryOracleTests` (an entry and a mask row written by one app, read as the same State by the other, the
  neighbours kept), `LoaderOracleTests` (fields and Problems), `HistoryOracleTests` (the record's JSON), the bake oracle.

## Tweaks

1. `gaming-windowed-optimizations` (both, the fix): Entry rows. See the VRR question.
2. `performance-visual-effects` (both, the fix): its UserPreferencesMask row gets `Mask`.
3. Native only, `app/Tweaks/Optimize/Gaming/`: `gaming-auto-hdr` (Entry `AutoHDREnable`), and
   `gaming-auto-color-management` (`AutoColorManagementEnabled` = 1 in each display's `MonitorDataStore` subkey: rows
   per display, so C# `Code`; Windows 11 only; no Tweak shown without display data).

## Order

Core + tests (PowerShell), native engine + tests, oracles, then the Tweaks, then AGENTS.md / app/AGENTS.md. Both
suites before done. No commit until the user says.
