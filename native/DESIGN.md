# AkariOS UI spec (give this file to DeepSeek)

## Stack
- Tauri 2. Rust backend, front end in plain HTML, CSS and JavaScript. No React, no npm bundler.
- Window: 1280x800, minimum 1100x720, custom title bar (`decorations: false`), with minimize, maximize and close buttons and a `data-tauri-drag-region` strip.
- Fonts: Inter (text) and Space Grotesk (headings), bundled as local woff2 files. No network fonts.

## Architecture, rules and build order
See `PLAN.md`. Tweaks stay as PowerShell in the repo's `src/`; Rust runs them and does not rewrite them.

## Colors
    --bg: #0A0A0C;      --sidebar: #0F0F12;   --card: #131316;
    --raised: #222227;  --line: #26262B;      --off: #3F3F46;
    --red: #E11D2E;     --red-fill: #C9182A;  --red-text: #FF3B4A;
    --white: #FFFFFF;   --muted: #A1A1AA;     --selected: #24090D;
Use `--red-fill` behind white text.

## Shape
Sidebar 232px. Page padding 28px 32px. Gap 16 to 20px. Card radius 16px, button radius 10px, buttons 44px high.

## Motion
| Element | Animation |
|---|---|
| Page enter | opacity 0 to 1, translateY 16px to 0, 500ms `cubic-bezier(.2,.8,.2,1)` |
| Card stagger | 35 to 60ms delay per item |
| Sidebar indicator | one red pill that slides, 420ms `cubic-bezier(.34,1.3,.64,1)` |
| Toggle knob | translateX 20px, 320ms `cubic-bezier(.34,1.56,.64,1)` |
| Card hover | translateY -3px, red border and soft red shadow, 280ms |
| Button press | scale .96, 150ms |
| Chart and ring | stroke draw-in, 1.1 to 1.4s ease-out |

Animate `transform` and `opacity` for movement. Honor `prefers-reduced-motion`.
Run slow work (registry, PowerShell, app removal) off the UI thread with async commands, so animations never freeze.

## Pages
The page list is in `PLAN.md`. Values in the mockup are sample data: show only real ones.

## Current UI (overrides anything above that differs)
`native/src/` holds the finished UI; `preview.html` is the same thing in one file. Keep its look and motion. Classic scripts, no bundler: `js/api.js` is the only file that returns fake data.
- Floating sidebar with the Windows profile picture and name only. No account type or admin label, for privacy.
- No glow that follows the pointer.
- Memory is a circular liquid gauge.
- The fonts named above are not bundled yet; add local woff2 files.
