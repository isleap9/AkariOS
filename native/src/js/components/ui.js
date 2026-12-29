// Shared phase 2 components and small interaction bindings on fake data.
(function () {
  "use strict";

  var paths = {
    home: '<path d="M3 10.5 12 3l9 7.5"/><path d="M5 9.5V21h5v-6h4v6h5V9.5"/>',
    install: '<path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M4 20h16"/>',
    optimize: '<path d="M4 6h10"/><path d="M18 6h2"/><circle cx="16" cy="6" r="2"/><path d="M4 12h2"/><path d="M10 12h10"/><circle cx="8" cy="12" r="2"/><path d="M4 18h9"/><path d="M17 18h3"/><circle cx="15" cy="18" r="2"/>',
    quick: '<path d="M13 2 4 14h7l-1 8 9-12h-7z"/>',
    downloads: '<path d="M12 3v11"/><path d="m8 10 4 4 4-4"/><path d="M5 19h14"/>',
    usb: '<path d="M12 21V7"/><path d="m9 10 3-3 3 3"/><circle cx="12" cy="4" r="1.5"/><path d="M8 15h8"/>',
    iso: '<circle cx="12" cy="12" r="8"/><circle cx="12" cy="12" r="2"/><path d="M12 4a8 8 0 0 1 8 8"/>',
    settings: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .34 1.88l.06.06-2.83 2.83-.06-.06A1.7 1.7 0 0 0 15 19.4a1.7 1.7 0 0 0-1 .6 1.7 1.7 0 0 0-.4 1.1V21h-4v-.09a1.7 1.7 0 0 0-.4-1.1 1.7 1.7 0 0 0-1-.6 1.7 1.7 0 0 0-1.88.34l-.06.06-2.83-2.83.06-.06A1.7 1.7 0 0 0 4.6 15a1.7 1.7 0 0 0-.6-1 1.7 1.7 0 0 0-1.1-.4H3v-4h.09A1.7 1.7 0 0 0 4 9.2a1.7 1.7 0 0 0 .6-1 1.7 1.7 0 0 0-.34-1.88l-.06-.06 2.83-2.83.06.06A1.7 1.7 0 0 0 9 4.6a1.7 1.7 0 0 0 1-.6 1.7 1.7 0 0 0 .4-1.1V3h4v.09A1.7 1.7 0 0 0 15 4.8a1.7 1.7 0 0 0 1 .6 1.7 1.7 0 0 0 1.88-.34l.06-.06 2.83 2.83-.06.06A1.7 1.7 0 0 0 19.4 9a1.7 1.7 0 0 0 .6 1 1.7 1.7 0 0 0 1.1.4H21v4h-.09a1.7 1.7 0 0 0-1.1.4 1.7 1.7 0 0 0-.41.6z"/>',
    shield: '<path d="M12 3 4 6v6c0 5 3.5 8 8 9 4.5-1 8-4 8-9V6z"/><path d="m9 12 2 2 4-4"/>',
    bolt: '<path d="M13 2 4 14h7l-1 8 9-12h-7z"/>',
    sparkles: '<path d="m12 3 1.8 4.7L18 9.5l-4.2 1.8L12 16l-1.8-4.7L6 9.5l4.2-1.8z"/><path d="m19 15 .8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z"/>',
    monitor: '<rect x="3" y="4" width="18" height="13" rx="2"/><path d="M8 21h8M12 17v4"/>',
    check: '<path d="m5 12 4 4L19 6"/>',
    cpu: '<rect x="6" y="6" width="12" height="12" rx="2"/><path d="M9 2v4M15 2v4M9 18v4M15 18v4M2 9h4M2 15h4M18 9h4M18 15h4"/>',
    clock: '<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',
    folder: '<path d="M3 7a2 2 0 0 1 2-2h5l2 2h7a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>',
    arrow: '<path d="M5 12h14"/><path d="m13 6 6 6-6 6"/>',
    refresh: '<path d="M20 11a8 8 0 1 0-2.3 5.7"/><path d="M20 4v7h-7"/>',
    play: '<path d="m8 5 11 7-11 7z"/>'
  };

  function icon(name) {
    return '<svg viewBox="0 0 24 24" aria-hidden="true">' + (paths[name] || paths.sparkles) + "</svg>";
  }

  function esc(value) {
    return String(value == null ? "" : value)
      .replace(/&/g, "&amp;")
      .replace(/</g, "&lt;")
      .replace(/>/g, "&gt;")
      .replace(/"/g, "&quot;");
  }

  function badge(text, tone) {
    var cls = "badge" + (tone ? " badge-" + tone.toLowerCase() : "");
    return '<span class="' + cls + '">' + esc(text) + "</span>";
  }

  function riskBadge(risk) {
    var tone = risk === "Safe" ? "safe" : risk === "Caution" ? "caution" : "advanced";
    return badge(risk, tone);
  }

  function switchHtml(id, on) {
    return (
      '<button type="button" class="switch" role="switch" aria-checked="' +
      (on ? "true" : "false") +
      '" aria-label="Toggle" data-toggle="' +
      esc(id) +
      '"></button>'
    );
  }

  function pill(text, kind) {
    var cls = kind === "ok" ? "pill-ok" : kind === "custom" ? "pill-custom" : "pill-default";
    return '<span class="pill ' + cls + '" data-pill="' + esc(text) + '">' + esc(text) + "</span>";
  }

  function pageHeader(title, lead, actions) {
    return (
      '<header class="page-header"><div><h1>' +
      esc(title) +
      "</h1><p>" +
      esc(lead) +
      "</p></div>" +
      (actions ? '<div class="page-actions">' + actions + "</div>" : "") +
      "</header>"
    );
  }

  function tweakCard(tweak, index) {
    var isOn =
      tweak.kind === "choice"
        ? true
        : tweak.kind === "action"
          ? false
          : !!window.Akari.state.toggles[tweak.id];
    var control = "";
    if (tweak.kind === "toggle") {
      var isCustom = tweak.state === "Custom";
      control =
        '<div class="tweak-control"><span class="pill ' +
        (isCustom ? "pill-custom" : isOn ? "pill-ok" : "pill-default") +
        '" data-pill-for="' +
        esc(tweak.id) +
        '">' +
        (isCustom ? "Custom" : isOn ? "Recommended" : "Windows default") +
        "</span>" +
        switchHtml(tweak.id, isOn) +
        "</div>";
    } else if (tweak.kind === "choice") {
      var options = tweak.choices
        .map(function (option) {
          var selected = window.Akari.state.choices[tweak.id] === option ? " selected" : "";
          return '<option value="' + esc(option) + '"' + selected + ">" + esc(option) + "</option>";
        })
        .join("");
      control =
        '<div class="tweak-control"><span class="muted">Choice</span><select class="choice" data-choice="' +
        esc(tweak.id) +
        '">' +
        options +
        "</select></div>";
    } else {
      control =
        '<div class="tweak-control"><span class="muted">One-shot Action</span><button type="button" class="btn btn-sm btn-primary" data-action="' +
        esc(tweak.id) +
        '">Run</button></div>';
    }
    return (
      '<article class="card hoverable tweak-card stagger-item" style="--i:' +
      index +
      '">' +
      '<div class="tweak-top"><div><h3 class="tweak-name">' +
      esc(tweak.name) +
      '</h3><p class="tweak-desc">' +
      esc(tweak.desc) +
      '</p></div><span class="mono muted">' +
      esc(tweak.id) +
      "</span></div>" +
      '<div class="tweak-meta">' +
      riskBadge(tweak.risk) +
      (tweak.state === "Optimized" ? badge("AkariOS", "red") : "") +
      '</div>' +
      control +
      "</article>"
    );
  }

  function bindInteractions(root) {
    var Akari = window.Akari;
    root.querySelectorAll("[data-toggle]").forEach(function (button) {
      button.addEventListener("click", function () {
        var id = button.getAttribute("data-toggle");
        var next = !Akari.state.toggles[id];
        Akari.state.toggles[id] = next;
        button.setAttribute("aria-checked", next ? "true" : "false");
        var pillEl = root.querySelector('[data-pill-for="' + id + '"]');
        if (pillEl && !pillEl.classList.contains("pill-custom")) {
          pillEl.textContent = next ? "Recommended" : "Windows default";
          pillEl.className = "pill " + (next ? "pill-ok" : "pill-default");
        }
        var row = button.closest(".list-row");
        if (row) {
          var sub = row.querySelector(".sub");
          if (sub) sub.textContent = next ? "On" : "Off";
        }
      });
    });

    root.querySelectorAll("select[data-choice]").forEach(function (select) {
      select.addEventListener("change", function () {
        var id = select.getAttribute("data-choice");
        Akari.state.choices[id] = select.value;
      });
    });

    root.querySelectorAll("[data-action]").forEach(function (button) {
      button.addEventListener("click", function () {
        var original = button.textContent;
        button.textContent = "Queued";
        button.disabled = true;
        setTimeout(function () {
          button.textContent = original;
          button.disabled = false;
        }, 900);
      });
    });

    root.querySelectorAll("[data-install]").forEach(function (button) {
      button.addEventListener("click", function () {
        var id = button.getAttribute("data-install");
        Akari.state.installed[id] = !Akari.state.installed[id];
        button.textContent = Akari.state.installed[id] ? "Installed" : "Install";
        if (Akari.state.installed[id]) {
          button.classList.remove("btn-primary");
          button.classList.add("btn-ghost");
        } else {
          button.classList.add("btn-primary");
          button.classList.remove("btn-ghost");
        }
      });
    });

    root.querySelectorAll("[data-nav-to]").forEach(function (button) {
      button.addEventListener("click", function () {
        window.Akari.navigate(button.getAttribute("data-nav-to"));
      });
    });
  }

  window.AkariUI = {
    icon: icon,
    esc: esc,
    badge: badge,
    riskBadge: riskBadge,
    switchHtml: switchHtml,
    pill: pill,
    pageHeader: pageHeader,
    tweakCard: tweakCard,
    bindInteractions: bindInteractions
  };
})();
