// Dashboard: live Windows info from the bridge, with neutral placeholders until it loads.
(function () {
  "use strict";

  function gb(value) {
    if (value == null) return "\u2014";
    return Number(value).toFixed(1).replace(/\.0$/, "") + " GB";
  }

  window.Akari.pages = window.Akari.pages || {};
  window.Akari.pages.home = function () {
    var sys = window.Akari.state.system || null;
    var ringOffset = sys ? (339.3 * (1 - (sys.ramPercent || 0) / 100)).toFixed(1) : "339.3";
    var diskWidth = sys ? (sys.diskPercent || 0) + "%" : "0%";
    var chartPath =
      "M4 145 C55 143 92 137 135 139 C182 141 212 136 246 126 C278 116 300 121 328 111 " +
      "C358 100 378 116 400 125 C428 136 438 122 455 98 C472 74 486 58 504 64 C522 70 536 78 556 73";

    return (
      '<div class="page page-enter">' +
      '<section class="dash-hero stagger-item" style="--i:0">' +
      "<div><h1>Welcome <span>back</span></h1><p>Your system at a glance</p></div>" +
      '<button type="button" class="btn btn-primary" data-action="cleanup">Run cleanup</button>' +
      "</section>" +
      '<div class="dash-top">' +
      '<section class="card dash-card stagger-item" style="--i:1">' +
      '<div class="dash-card-head"><h2>CPU load</h2><span class="dash-percent" data-sys="cpu-load">' +
      (sys ? sys.cpuLoad + "%" : "\u2014") +
      "</span></div>" +
      '<div class="cpu-chart">' +
      '<svg viewBox="0 0 560 170" preserveAspectRatio="none" aria-label="CPU load graph">' +
      '<line x1="0" y1="40" x2="560" y2="40" class="chart-grid" />' +
      '<line x1="0" y1="85" x2="560" y2="85" class="chart-grid" />' +
      '<line x1="0" y1="130" x2="560" y2="130" class="chart-grid" />' +
      '<path class="chart-line" data-sys="cpu-chart" d="' +
      chartPath +
      '" />' +
      "</svg>" +
      "</div>" +
      '<div class="cpu-stats">' +
      '<div><span>Cores / threads</span><strong data-sys="cores-threads">' +
      (sys ? sys.cores + " / " + sys.threads : "\u2014") +
      "</strong></div>" +
      '<div><span>RAM in use</span><strong data-sys="ram-in-use">' +
      (sys ? gb(sys.ramUsedGb) : "\u2014") +
      "</strong></div>" +
      '<div><span>Processes</span><strong data-sys="processes">' +
      (sys ? sys.processes : "\u2014") +
      "</strong></div>" +
      "</div>" +
      "</section>" +
      '<section class="card dash-card stagger-item" style="--i:2">' +
      '<div class="dash-card-head"><h2>Memory</h2></div>' +
      '<div class="memory-ring">' +
      '<svg viewBox="0 0 140 140" aria-label="Memory usage">' +
      '<circle cx="70" cy="70" r="54" class="ring-track" />' +
      '<circle cx="70" cy="70" r="54" class="ring-fill" data-sys="mem-ring" style="stroke-dashoffset:' +
      ringOffset +
      '" />' +
      "</svg>" +
      '<div class="memory-value" data-sys="mem-percent">' +
      (sys ? sys.ramPercent + "%" : "\u2014") +
      "</div>" +
      "</div>" +
      '<div class="memory-foot" data-sys="mem-foot">' +
      (sys ? gb(sys.ramUsedGb) + " of " + gb(sys.ramTotalGb) : "\u2014") +
      "</div>" +
      "</section>" +
      "</div>" +
      '<div class="dash-bottom">' +
      '<section class="card dash-card stagger-item" style="--i:3">' +
      '<div class="dash-card-head"><h2>System</h2></div>' +
      '<div class="dash-kv"><span>Operating system</span><strong data-sys="os">' +
      (sys ? window.AkariUI.esc(sys.os) : "\u2014") +
      '</strong></div><div class="dash-kv"><span>Processor</span><strong data-sys="cpu">' +
      (sys ? window.AkariUI.esc(sys.cpu) : "\u2014") +
      '</strong></div><div class="dash-kv"><span>Graphics</span><strong data-sys="gpu">' +
      (sys ? window.AkariUI.esc(sys.gpu) : "\u2014") +
      "</strong></div>" +
      "</section>" +
      '<section class="card dash-card stagger-item" style="--i:4">' +
      '<div class="dash-card-head"><h2 data-sys="disk-title">Storage ' +
      (sys ? window.AkariUI.esc(sys.diskLetter) : "C:") +
      '</h2><span data-sys="disk-head">' +
      (sys ? sys.diskPercent + "% used" : "\u2014") +
      "</span></div>" +
      '<div class="storage-bar"><span data-sys="disk-bar" style="width:' +
      diskWidth +
      '"></span></div>' +
      '<div class="storage-foot"><span data-sys="disk-used">' +
      (sys ? Math.round(sys.diskUsedGb) + " GB used" : "\u2014") +
      '</span><span data-sys="disk-free">' +
      (sys ? Math.round(sys.diskFreeGb) + " GB free" : "\u2014") +
      "</span></div>" +
      "</section>" +
      "</div>" +
      "</div>"
    );
  };
})();
