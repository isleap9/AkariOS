# Both apps go back to the flat WinUI 3 look; the pane header stays

Decided 2026-12-06, for 2.0.0 (plan `docs/plans/2026-12-06-flat-winui-3.md`). Supersedes ADR 0011 (the Aurora banner)
in both apps, except the two details listed below. ADR 0008 stands again as written, "no glows" included, but for the
pane header's logo glow. The native app's structure (ADR 0013, 0014 as amended by 0015) does not change: only its look.

AkariOS looks as it did in 1.6.0: pages like Windows 11 Settings, a 28 px title with its crumbs, settings cards and
expanders on the layer's own fill, no page light, no bloom, no glass.

**Kept from ADR 0011's shell:**

- **The pane header**: the menu button at the top of the pane, then the 36 px logo over the accent's soft glow,
  "AkariOS" and "Version <x>" (PowerShell: `PaneBtn`, `PaneHead`, `LogoGlow`, `PaneLogo`, `AppVersionRun`; gone in
  compact mode). The version is therefore not in the title bar.
- **The coloured nav icons**: each pane item's icon in its own colour (`Nav<Page>` brushes; the system's text colour in
  high contrast).

## Considered Options

- **Keep the Aurora**: rejected; the user wants the 1.6.0 look back.
- **Revert ee0e9e1's UI files wholesale**: rejected; pages gained features since (Quick toggles, X2 to X7, P4 to P11's
  pages, Settings' sections), so the look is taken off by hand, page by page.

## Consequences

- Back to 1.6.0: the 48 px title bar with Back, the 28 px title, Home's hero card (the AccSoft corner light, the facts
  beside a rule), flat tiles (`ModeCard`), Review's expanders, the Tweak card (Category icon, badges on the right, the id
  after the description, no State line at rest), the switch's label on its left, the 28 px page entrance.
- Gone: `UI/Aurora.ps1`, `tests/Aurora.Tests.ps1`, the theme's `Aurora*`, `Glass`, `GlassStroke`, the `GlassCard` /
  `GlassTile` / `GlassRow` styles, the bloom, the banner's 150 px and 40 px title, `Start-AkariDrift` /
  `Start-AkariFadeIn`. High contrast's nav colours and the glow moved to `Update-AkariContrast` (Shell.ps1).
- Kept, flat: a page's lead line and actions beside its title (`Set-AkariHeader -Lead -Actions`), grouped list panels
  (`New-AkariListPanel`, `ListRow` / `ListButton`: Settings, Quick toggles), the ISO Builder's side panel, Install USB's
  numbered sections and its footer. They carry function, not decoration, and read as Windows 11 Settings.
- Native: `AuroraBackdrop`, `AuroraLight`, `BloomMark`, `RibbonArt`, `PageBanner` and the glass brushes go; cards use
  WinUI's card fill again.
