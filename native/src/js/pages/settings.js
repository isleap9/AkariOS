// Settings page on fake data (phase 2).
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.settings = function () {
    var ui = window.AkariUI;
    var Akari = window.Akari;
    var theme = Akari.state.theme || "dark";
    var themeOptions = [
      ["dark", "Dark"],
      ["light", "Light"],
      ["system", "Use system setting"]
    ]
      .map(function (option) {
        return (
          '<option value="' +
          option[0] +
          '"' +
          (theme === option[0] ? " selected" : "") +
          ">" +
          option[1] +
          "</option>"
        );
      })
      .join("");
    return (
      '<div class="page page-enter">' +
      ui.pageHeader("Settings", "Appearance, files, recovery and app information. This screen is a phase 2 preview.") +
      '<div class="grid grid-2">' +
      '<section class="card stagger-item" style="--i:0"><div class="card-head"><div><h3 class="card-title">Appearance</h3>' +
      '<p class="card-sub">Look and motion</p></div>' +
      ui.badge(theme === "light" ? "Light" : theme === "system" ? "System" : "Dark", "red") +
      '</div><div class="stack">' +
      '<div class="row" style="justify-content:space-between"><span>App theme</span>' +
      '<select class="choice" data-theme-select>' +
      themeOptions +
      "</select></div>" +
      '<div class="row" style="justify-content:space-between"><div><div class="name">Animation effects</div>' +
      '<div class="sub muted">Respect the Windows reduced-motion setting too</div></div>' +
      ui.switchHtml("animations", !!Akari.state.toggles.animations) +
      "</div></div></section>" +
      '<section class="card stagger-item" style="--i:1"><div class="card-head"><div><h3 class="card-title">Settings files</h3>' +
      '<p class="card-sub">Import or export your picks</p></div></div>' +
      '<div class="stack"><button type="button" class="btn btn-ghost" data-action="import">Import settings…</button>' +
      '<button type="button" class="btn btn-ghost" data-action="export">Export settings…</button></div></section>' +
      '<section class="card stagger-item" style="--i:2"><div class="card-head"><div><h3 class="card-title">Recovery</h3>' +
      '<p class="card-sub">Restore point and support</p></div></div>' +
      '<div class="stack"><div class="kv"><span>Last restore point</span><span style="color:var(--green)">Ready</span></div>' +
      '<div class="kv"><span>Logs</span><span>akari.log</span></div>' +
      '<button type="button" class="btn btn-ghost" data-action="undo">Undo the last run</button>' +
      '<button type="button" class="btn btn-ghost" data-action="support">Save a support file…</button></div></section>' +
      '<section class="card stagger-item" style="--i:3"><div class="card-head"><div><h3 class="card-title">About</h3>' +
      '<p class="card-sub">AkariOS 2.2.0 · Tauri 2 native preview</p></div>' +
      ui.badge("Phase 2", "blue") +
      '</div><div class="kv"><span>Engine</span><span>Not connected yet</span></div>' +
      '<div class="kv"><span>Changes</span><span>In memory only</span></div>' +
      '<div class="row" style="margin-top:14px"><button type="button" class="btn btn-sm btn-ghost" data-action="updates">Check for updates</button></div></section>' +
      "</div>" +
      "</div>"
    );
  };
})();
