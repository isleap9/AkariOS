// Install AkariOS chooser on fake data (phase 2).
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.install = function () {
    var ui = window.AkariUI;
    var phases = [
      ["Restore point", "Creates an AkariOS restore point before the first change."],
      ["Debloat", "Removes the preinstalled apps and optional features on the remove list."],
      ["Privacy & performance", "Applies Akari's privacy and gaming tweaks."],
      ["Drivers", "Prepares graphics drivers with DDU when picked."],
      ["Finish", "Final cleanup and a restart when needed."]
    ]
      .map(function (phase, index) {
        return (
          '<div class="list-row"><div class="row"><span class="badge badge-red">' +
          (index + 1) +
          '</span><div><div class="name">' +
          ui.esc(phase[0]) +
          '</div><div class="sub">' +
          ui.esc(phase[1]) +
          "</div></div></div></div>"
        );
      })
      .join("");

    return (
      '<div class="page page-enter">' +
      ui.pageHeader(
        "Install AkariOS",
        "Pick how much Akari should do. One-click applies the full preset; Guided lets you choose each step."
      ) +
      '<div class="tiles">' +
      '<article class="card tile recommended stagger-item" style="--i:0">' +
      '<div class="tile-icon">' +
      ui.icon("bolt") +
      "</div>" +
      ui.badge("Recommended", "red") +
      "<h3>One-click</h3>" +
      "<p>Five phases, about 20 minutes. Removes bloat and applies the AkariOS preset with your answers.</p>" +
      '<button type="button" class="btn btn-primary" data-action="oneclick">' +
      ui.icon("play") +
      " Start One-click</button>" +
      "</article>" +
      '<article class="card tile stagger-item" style="--i:1">' +
      '<div class="tile-icon">' +
      ui.icon("optimize") +
      "</div>" +
      ui.badge("Step by step", "blue") +
      "<h3>Guided</h3>" +
      "<p>Choose apps to remove, tweaks to apply and review every change before anything runs.</p>" +
      '<button type="button" class="btn btn-ghost" data-nav-to="optimize">' +
      ui.icon("arrow") +
      " Choose changes</button>" +
      "</article>" +
      "</div>" +
      '<div class="section-title">What One-click does <span>sample phases</span></div>' +
      '<section class="panel-list stagger-item" style="--i:2">' +
      phases +
      "</section>" +
      '<div class="warning-box stagger-item" style="--i:3;margin-top:16px">' +
      "Undo covers settings only. Removed Store apps and installed drivers are not restored by Undo." +
      "</div>" +
      "</div>"
    );
  };
})();
