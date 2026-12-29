// Performance tweaks: phase 4 wires one real Toggle end to end; the full catalogue follows in phase 5.
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.optimize = function () {
    var ui = window.AkariUI;
    var Akari = window.Akari;
    var live = Akari.state.live || { id: null, state: null, busy: false, logs: [], outcome: "", error: "" };
    var tweak = window.AkariLive ? window.AkariLive.pickLiveToggle() : null;
    var lead =
      "One Toggle is wired through the bridge in this phase: it reads its real Windows state, applies or reverts, " +
      "creates a restore point before the first change, and streams the engine log.";

    if (!tweak) {
      var message = live.error
        ? '<div class="warning-box">' + ui.esc(live.error) + "</div>"
        : '<section class="card"><div class="card-head"><div><h3 class="card-title">Reading the catalogue…</h3>' +
          '<p class="card-sub">Bridge.ps1 is loading Tweaks and legacy entries.</p></div></div></section>';
      return '<div class="page page-enter">' + ui.pageHeader("Performance tweaks", lead) + message + "</div>";
    }

    var state = live.state || "Unknown";
    var on = state === "Optimized";
    var pillClass = state === "Optimized" ? "pill-ok" : state === "Default" ? "pill-default" : "pill-custom";
    var ready = !live.busy && !!live.state;
    var logText = live.logs && live.logs.length
      ? live.logs.join("\n")
      : "No log lines yet. Apply or revert the Toggle to see the engine log.";

    var outcome = "";
    if (live.error) {
      outcome = '<div class="warning-box live-error">' + ui.esc(live.error) + "</div>";
    } else if (live.outcome) {
      outcome = '<div class="live-outcome">' + ui.esc(live.outcome) + "</div>";
    }

    return (
      '<div class="page page-enter">' +
      ui.pageHeader(
        "Performance tweaks",
        lead,
        '<span class="badge badge-red">' + ui.esc(Akari.catalog.count) + " tweaks in catalogue</span>"
      ) +
      '<div class="section-title">Live Toggle <span>bridge phase 4</span></div>' +
      '<article class="card tweak-card live-card">' +
      '<div class="tweak-top"><div><h3 class="tweak-name">' +
      ui.esc(tweak.name) +
      '</h3><p class="tweak-desc">' +
      ui.esc(tweak.description) +
      '</p></div><span class="mono muted">' +
      ui.esc(tweak.id) +
      "</span></div>" +
      '<div class="tweak-meta">' +
      ui.riskBadge(tweak.risk) +
      ui.badge(tweak.section + " / " + tweak.category, "blue") +
      "</div>" +
      '<div class="tweak-control"><span class="pill ' +
      pillClass +
      '">' +
      ui.esc(state) +
      '</span><button type="button" class="switch" role="switch" aria-checked="' +
      (on ? "true" : "false") +
      '" aria-label="Apply or revert ' +
      ui.esc(tweak.name) +
      '" data-live-switch' +
      (ready ? "" : " disabled") +
      "></button></div>" +
      outcome +
      "</article>" +
      '<div class="section-title">Engine log <span>live lines from Bridge.ps1</span></div>' +
      '<section class="card live-log-card"><pre class="live-log" data-live-log>' +
      ui.esc(logText) +
      "</pre></section>" +
      "</div>"
    );
  };
})();
