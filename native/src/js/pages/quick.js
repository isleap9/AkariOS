// Quick toggles page on fake data (phase 2).
(function () {
  "use strict";

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.quick = function () {
    var ui = window.AkariUI;
    var Akari = window.Akari;
    var on = 0;
    var total = 0;
    Akari.quickGroups.forEach(function (group) {
      group.tweaks.forEach(function (id) {
        total += 1;
        if (Akari.state.toggles[id]) on += 1;
      });
    });

    var panels = Akari.quickGroups
      .map(function (group, groupIndex) {
        var rows = group.tweaks
          .map(function (id) {
            var info = Akari.quickInfo(id);
            var checked = !!Akari.state.toggles[id];
            return (
              '<div class="list-row"><div><div class="name">' +
              ui.esc(info.name) +
              '</div><div class="sub">' +
              ui.esc(info.desc) +
              '</div></div><div class="row">' +
              ui.badge("AkariOS", "red") +
              ui.switchHtml(id, checked) +
              "</div></div>"
            );
          })
          .join("");
        return (
          '<section class="card stagger-item" style="--i:' +
          groupIndex +
          ';padding:0;overflow:hidden"><div class="card-head" style="margin:0;padding:16px 16px 12px;border-bottom:1px solid var(--line)">' +
          '<div class="row"><span class="stat-icon">' +
          ui.icon(group.icon) +
          '</span><div><h3 class="card-title">' +
          ui.esc(group.name) +
          '</h3><p class="card-sub">' +
          group.tweaks.length +
          " toggles</p></div></div>" +
          ui.badge("Quick", "red") +
          "</div>" +
          rows +
          "</section>"
        );
      })
      .join("");

    return (
      '<div class="page page-enter">' +
      ui.pageHeader(
        "Quick toggles",
        "Fast switches for the settings people change most. Changes here only live in this preview.",
        '<span class="badge badge-safe">' + on + " of " + total + " on</span>"
      ) +
      '<div class="grid grid-2">' +
      panels +
      "</div>" +
      "</div>"
    );
  };
})();
