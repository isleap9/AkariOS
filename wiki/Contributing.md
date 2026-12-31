# Development & contributing

AkariOS is MIT-licensed and open to contributions: new tweaks, fixes, docs and tests. This page is the quick tour; [`AGENTS.md`](https://github.com/isleap9/AkariOS/blob/main/AGENTS.md) is the full contributor and coding-agent guide.

## The repository

```
src/            what the PowerShell app runs from: Akari.ps1, Core/, UI/, Tweaks/, Presets/, OneClick/, Assets/
tests/          Pester 3.4 suites (they never change this PC: test keys, TestDrive and mocks)
build/          Bootstrap.ps1 (the one-liner), Launcher.cs, Scripts.ps1, Native.ps1, AkariOS-Native.iss, LucideIcons.ps1
app/            the native app: C# WPF on .NET 10, its engine, catalogue and tests
native/         the Rust + Slint UI reference (not built, not shipped)
docs/           PLAN.md, GLOSSARY.md, ADRs (docs/adr) and plans (docs/plans)
site/           the website (GitHub Pages), including the site's copy of this wiki in site/wiki/
wiki/           the source Markdown for this wiki
graphify-out/   the project's knowledge graph
```

`src/` is the engine, the loader, the runner and the PowerShell GUI. `app/` is the native app: the same engine, loader, runner and catalogue in C#, with its own WPF shell. Both apps read the Tweak catalogue and the shared `.psd1` lists (`UI/Categories.psd1`, `UI/SettingGroups.psd1`, `UI/QuickToggles.psd1`, `UI/PowerPresets.psd1`, `Core/Iso/Wizard/*`) so they stay in step.

## Tests

**PowerShell (Pester 3.4):**

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File tests\Run.ps1
```

The suite runs every `tests/*.Tests.ps1` file. It uses `TestDrive:`, test keys under `HKCU:\Software\AkariTest\<guid>` and mocks, so it needs no admin rights and changes nothing on the PC.

**Native (.NET 10):**

```powershell
dotnet test app\AkariOS.Native.sln -c Release --verbosity minimal
```

The native tests include engine, catalogue, view-model, CLI, oracle parity and UI tests. CI runs both suites on every push and pull request (`.github/workflows/tests.yml`).

**Rules for tests:** never launch the GUI or run the CLI on a real PC in tests or by hand; use fixture Tweaks and test keys. System-changing commands (`bcdedit`, `shutdown`, `powercfg`, DISM…) go through one Core wrapper that tests mock; never mock a native command directly. The native app follows the same rule.

## Adding a tweak

1. Create `src/Tweaks/<Section>/<Category>/<TweakName>.ps1` returning a hashtable (see [Tweaks & internals](Tweaks-internals) for the fields). One Tweak per file.
2. Every Toggle and Choice must have a Revert to the stock Windows default. An Action must say why no Default exists.
3. Do not write a registry value another Tweak already owns (Entry and Mask rows count per entry/bit). `tests/Customize.Tests.ps1` checks registry Toggles against `src/OneClick/reg.reg`; mark `AkariOS = $true` and add the id to `src/Presets/AkariOS.json` when it belongs to the AkariOS setup.
4. If it has script blocks, add the C# handler in `app/` (a parity test fails until both apps have it and `app/parity.txt` is empty).
5. If it belongs to a new Category, add its row to `src/UI/Categories.psd1` and the app tests will find it; add it to `src/UI/SettingGroups.psd1` for its setting-page groups.
6. Add its test in `tests/` (Apply, Revert, State detection, and every block through mocked helpers). Run both test suites.
7. Credit the upstream source in `CREDITS.md` when porting a tweak.
8. Update `AGENTS.md` when the layout or a Core API changes (rule 10), and the site/wiki when it is user-facing.

Never copy code from Winhance (PolyForm Shield) or AkariOS-Companion; ideas and layout only.

## The native app

The native app is C# WPF on .NET 10 (`app/AkariOS.App`, engine in `app/AkariOS.Core` / `AkariOS.Engine` / `AkariOS.Catalog`). It has no webview, no HTML/CSS/JS UI and no Rust runtime; the `native/` folder is the design reference only. Its look is the red, black and white UI with Inter and Space Grotesk (see `app/AkariOS.App/Look/Theme.*.xaml`) and Motion tokens. `app/AGENTS.md` explains the projects and how to add pages, tests and tweak handlers. Build the portable exe and installer with:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build\Native.ps1
```

Inno Setup 6 (`ISCC.exe`) is needed for the installer; `-Dev` makes a plain folder publish for testing on a VM. Never run the app on the developer PC (rule 12): test on a VM.

## Website and wiki

- `site/index.html` is the website; `site/assets/` has its CSS, logo and favicon; `site/wiki/` is the docs/wiki HTML.
- `.github/workflows/pages.yml` publishes `site/` to GitHub Pages on every push to `main` that touches it.
- Update the version shown in `site/` (`2.5.0` and the release pill) when the version in `src/Core/Version.ps1` changes; update the tweak/category/app counts in `site/index.html` and `README.md` with big catalogue changes.
- `wiki/*.md` is the source Markdown for the wiki (the GitHub Wiki and the mirrored pages in `site/wiki/`). Keep the sidebar, `Home.md` and the site's copy in step when adding a page.

## Decisions and plans

Architecture decisions are recorded as ADRs in `docs/adr/`; large changes get a plan in `docs/plans/`. Recent ones cover the native app's WPF with the Rust UI (ADR 0020, plan `2026-12-28-native-wpf-rust-ui.md`), the same look in the PowerShell app (ADR 0022), the in-window install screen (ADR 0021 and 0023), features in both apps (ADR 0017), the reworked catalogue, safe Windows update modes, registry parts, startup speed and the ISO wizard. Read them before changing those areas.

## Releases

Releases are made from git tags:

1. Bump `$AkariVersion` in `src/Core/Version.ps1` and update the site/README version.
2. Commit and push `main`.
3. Tag the version and push the tag:

   ```powershell
   git tag -a v2.5.0 -m "AkariOS 2.5.0"
   git push origin v2.5.0
   ```

`.github/workflows/release.yml` runs both test suites, checks the tag matches `$AkariVersion`, and builds:

- `AkariOS-<version>.zip` (the PowerShell app folder plus `LICENSE` and `CREDITS.md`)
- `Akari.ps1` (the one-line installer, filled in with the zip's SHA-256)
- `AkariOS-Scripts-<version>.zip` (the individual scripts)
- `AkariOS-Native-Setup.exe` (the native app's installer)

It creates a draft GitHub release with those assets and notes from the annotated tag. Publishing the draft makes it the latest release for the one-liner, both updaters and the website's version pill.

## License and credit

AkariOS is MIT licensed. AkariOS builds on FR33THY Ultimate and WinSux, Win11Debloat, ZOICWARE and zISO Tweaker, winutil, Sophia Script, Christoph Schneegans' unattend generator, Tiny11 Builder, NVIDIA Profile Inspector, Display Driver Uninstaller, Lucide, Inter and Space Grotesk. `CREDITS.md` lists every ported tweak with its source.
