// ISO Builder wizard preview on fake data (phase 2).
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.iso = function () {
    var ui = window.AkariUI;
    var steps = ["Start", "Windows image", "Components", "Build settings", "Review", "Create ISO"];
    var chips = steps
      .map(function (step, index) {
        var cls = index === 0 ? "step-chip active" : "step-chip";
        return (
          '<span class="' +
          cls +
          '"><span class="badge ' +
          (index === 0 ? "badge-red" : "") +
          '">' +
          (index + 1) +
          "</span>" +
          ui.esc(step) +
          "</span>"
        );
      })
      .join("");
    var modes = [
      ["AkariOS", "Recommended", "Removes bloat, applies the AkariOS preset and sets up the image for gaming."],
      ["Lite", "Trimmed", "A lighter Windows image with fewer bundled components."],
      ["Minimal", "Smallest", "Keeps only what is needed to install and run Windows."],
      ["Custom", "Your picks", "Choose every removal group and image component yourself."]
    ]
      .map(function (mode, index) {
        return (
          '<article class="card hoverable tile' +
          (index === 0 ? " recommended" : "") +
          ' stagger-item" style="--i:' +
          index +
          '"><div class="row" style="width:100%;justify-content:space-between"><div class="tile-icon">' +
          ui.icon(index === 0 ? "sparkles" : "iso") +
          "</div>" +
          ui.badge(mode[1], index === 0 ? "red" : "blue") +
          "</div><h3>" +
          ui.esc(mode[0]) +
          "</h3><p>" +
          ui.esc(mode[2]) +
          "</p></article>"
        );
      })
      .join("");

    return (
      '<div class="page page-enter">' +
      ui.pageHeader(
        "ISO Builder",
        "Build a custom Windows ISO. This preview shows the six-step wizard shell with sample content."
      ) +
      '<div class="steps">' +
      chips +
      "</div>" +
      '<div class="grid grid-2">' +
      modes +
      "</div>" +
      '<div class="section-title">Build summary <span>fake data</span></div>' +
      '<section class="card"><div class="kv"><span>Image</span><span>Windows 11 Pro 24H2 · 26100.1742</span></div>' +
      '<div class="kv"><span>Output</span><span>C:\\AkariISO</span></div>' +
      '<div class="kv"><span>Compression</span><span>Recovery ESD</span></div>' +
      '<div class="row" style="margin-top:16px;justify-content:flex-end">' +
      '<button type="button" class="btn btn-ghost" data-action="back">Back</button>' +
      '<button type="button" class="btn btn-primary" data-action="next">' +
      ui.icon("arrow") +
      " Next</button></div></section>" +
      "</div>"
    );
  };
})();
