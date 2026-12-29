// Install USB form preview on fake data (phase 2).
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.usb = function () {
    var ui = window.AkariUI;
    return (
      '<div class="page page-enter">' +
      ui.pageHeader(
        "Install USB",
        "Write an autounattend.xml and copy setup files to a USB drive. Form preview with sample fields.",
        '<button type="button" class="btn btn-sm btn-ghost" data-action="reset">Reset to defaults</button>'
      ) +
      '<div class="grid grid-2">' +
      '<section class="card stagger-item" style="--i:0"><div class="card-head"><div><h3 class="card-title">1. Drive</h3>' +
      '<p class="card-sub">No removable drive found in this preview.</p></div>' +
      ui.badge("Waiting", "blue") +
      '</div><div class="form-field"><label>Setup USB</label>' +
      '<select class="choice"><option>No USB drive detected</option></select></div>' +
      '<div class="row" style="margin-top:14px"><button type="button" class="btn btn-sm btn-ghost" data-action="refresh">' +
      ui.icon("refresh") +
      " Refresh</button></div></section>" +
      '<section class="card stagger-item" style="--i:1"><div class="card-head"><div><h3 class="card-title">2. Setup choices</h3>' +
      '<p class="card-sub">Sample fields from the Unattend Generator.</p></div></div>' +
      '<div class="stack"><div class="form-field"><label>Computer name</label>' +
      '<input class="input" type="text" value="AKARI-PC" /></div>' +
      '<div class="form-field"><label>Language</label>' +
      '<select class="choice"><option>English (United States)</option><option>English (United Kingdom)</option></select></div>' +
      '<div class="form-field"><label>Time zone</label>' +
      '<select class="choice"><option>(UTC+00:00) UTC</option><option>(UTC+01:00) Amsterdam, Berlin, Paris</option></select></div>' +
      '<div class="form-field"><label>Local account</label>' +
      '<input class="input" type="text" value="Akari" /></div></div></section>' +
      "</div>" +
      '<div class="row" style="margin-top:18px;justify-content:flex-end">' +
      '<button type="button" class="btn btn-ghost" data-action="folder">Save to a folder…</button>' +
      '<button type="button" class="btn btn-primary" data-action="usb">Save to USB</button>' +
      "</div>" +
      "</div>"
    );
  };
})();
