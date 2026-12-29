// Downloads / App Store cards on fake data (phase 2).
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.downloads = function () {
    var ui = window.AkariUI;
    var Akari = window.Akari;
    var cards = Akari.apps
      .map(function (app, index) {
        var installed = !!Akari.state.installed[app.id];
        return (
          '<article class="card hoverable app-card stagger-item" style="--i:' +
          index +
          '">' +
          '<div class="row"><div class="app-icon">' +
          ui.esc(app.letter) +
          '</div><div><h3>' +
          ui.esc(app.name) +
          '</h3><p>' +
          ui.esc(app.desc) +
          "</p></div></div>" +
          '<div class="app-card-foot">' +
          ui.badge(app.cat, "blue") +
          '<button type="button" class="btn btn-sm ' +
          (installed ? "btn-ghost" : "btn-primary") +
          '" data-install="' +
          ui.esc(app.id) +
          '">' +
          (installed ? "Installed" : "Install") +
          "</button></div>" +
          "</article>"
        );
      })
      .join("");

    return (
      '<div class="page page-enter">' +
      ui.pageHeader(
        "Downloads",
        "External apps ready to install with one click. Sample store cards for the UI phase.",
        '<input class="input" type="search" placeholder="Search apps" aria-label="Search apps" />'
      ) +
      '<div class="section-title">External apps <span>8 sample apps</span></div>' +
      '<div class="grid grid-4">' +
      cards +
      "</div>" +
      '<div class="section-title">Windows apps <span>Debloat preview</span></div>' +
      '<section class="card stagger-item" style="--i:8">' +
      '<div class="card-head"><div><h3 class="card-title">Pick the preinstalled apps to remove</h3>' +
      '<p class="card-sub">The real list will come from the bridge in a later phase.</p></div>' +
      ui.badge("Windows 11", "blue") +
      '</div><div class="row" style="flex-wrap:wrap">' +
      '<span class="step-chip done">' +
      ui.icon("check") +
      " Xbox Game Bar</span>" +
      '<span class="step-chip done">' +
      ui.icon("check") +
      " Cortana</span>" +
      '<span class="step-chip done">' +
      ui.icon("check") +
      " Microsoft News</span>" +
      '<span class="step-chip">' +
      ui.icon("folder") +
      " Solitaire</span></div>" +
      "</section>" +
      "</div>"
    );
  };
})();
