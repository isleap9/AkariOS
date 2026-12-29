# Paste this into DeepSeek

Read native/PLAN.md, native/DESIGN.md, AGENTS.md and docs/GLOSSARY.md.

native/src/ already holds the finished UI. Do not redesign or rewrite it. native/preview.html shows how it must look.
Work only inside native/. The repo's top-level src/ is read-only.

Do this first, then stop:
1. Set up or keep the Tauri 2 project so it loads native/src (withGlobalTauri true).
2. Register account::account_info and account::account_open from src-tauri/src/account.rs.
3. Allow window minimize, toggle-maximize, close and start-dragging in the capabilities.
4. Reconnect api.stats() in js/api.js to real system data (reuse the previous Rust commands if the git history has them).
5. Run cargo check, fix all errors, and tell me how to test.

After I confirm, continue with PLAN.md from phase 3, one phase per session, replacing one mock in js/api.js at a time.
Before coding each step, list the files you will create or change.
