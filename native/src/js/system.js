// Live Windows system info for the Dashboard (phase 3 bridge `system` command).
(function () {
  "use strict";

  var Akari = window.Akari;

  function formatGb(value) {
    if (value == null) return "\u2014";
    return Number(value).toFixed(1).replace(/\.0$/, "") + " GB";
  }

  function chartPath(history) {
    if (!history.length) return "";
    var points = history.map(function (value, index) {
      var x = history.length === 1 ? 280 : 4 + (index * 552) / (history.length - 1);
      var y = 152 - Math.max(0, Math.min(100, value)) * 1.22;
      return { x: x, y: y };
    });
    var d = "M " + points[0].x.toFixed(1) + " " + points[0].y.toFixed(1);
    for (var i = 0; i < points.length - 1; i++) {
      var p0 = points[i - 1] || points[i];
      var p1 = points[i];
      var p2 = points[i + 1];
      var p3 = points[i + 2] || p2;
      var c1x = p1.x + (p2.x - p0.x) / 6;
      var c1y = p1.y + (p2.y - p0.y) / 6;
      var c2x = p2.x - (p3.x - p1.x) / 6;
      var c2y = p2.y - (p3.y - p1.y) / 6;
      d +=
        " C " +
        c1x.toFixed(1) +
        " " +
        c1y.toFixed(1) +
        " " +
        c2x.toFixed(1) +
        " " +
        c2y.toFixed(1) +
        " " +
        p2.x.toFixed(1) +
        " " +
        p2.y.toFixed(1);
    }
    return d;
  }

  function setSys(name, text) {
    document.querySelectorAll('[data-sys="' + name + '"]').forEach(function (element) {
      element.textContent = text;
    });
  }

  function updateSystemDom(data) {
    var history = Akari.state.cpuHistory || (Akari.state.cpuHistory = []);
    history.push(Number(data.cpuLoad) || 0);
    if (history.length > 28) history.shift();
    setSys("cpu-load", (Number(data.cpuLoad) || 0) + "%");
    setSys("cores-threads", data.cores + " / " + data.threads);
    setSys("ram-in-use", formatGb(data.ramUsedGb));
    setSys("processes", String(data.processes));
    setSys("mem-percent", data.ramPercent + "%");
    setSys("mem-foot", formatGb(data.ramUsedGb) + " of " + formatGb(data.ramTotalGb));
    setSys("os", data.os || "\u2014");
    setSys("cpu", data.cpu || "\u2014");
    setSys("gpu", data.gpu || "\u2014");
    setSys("disk-title", "Storage " + (data.diskLetter || "C:"));
    setSys("disk-head", data.diskPercent + "% used");
    setSys("disk-used", Math.round(data.diskUsedGb) + " GB used");
    setSys("disk-free", Math.round(data.diskFreeGb) + " GB free");
    var ring = document.querySelector('[data-sys="mem-ring"]');
    if (ring) ring.style.strokeDashoffset = (339.3 * (1 - (data.ramPercent || 0) / 100)).toFixed(1);
    var bar = document.querySelector('[data-sys="disk-bar"]');
    if (bar) bar.style.width = (data.diskPercent || 0) + "%";
    var path = document.querySelector('[data-sys="cpu-chart"]');
    if (path && history.length > 1) path.setAttribute("d", chartPath(history));
    var restore = document.getElementById("restore-status");
    if (restore && data.restorePoint) restore.textContent = data.restorePoint;
  }

  function loadSystemInfo() {
    var core = window.__TAURI__ && window.__TAURI__.core;
    if (!core || !core.invoke) return;
    core
      .invoke("get_system_info")
      .then(function (response) {
        if (response && response.ok && response.data) {
          Akari.state.system = response.data;
          updateSystemDom(response.data);
        }
      })
      .catch(function () {});
  }

  var timer = null;
  window.AkariSystem = {
    start: function () {
      loadSystemInfo();
      if (!timer) timer = window.setInterval(loadSystemInfo, 5000);
    },
    load: loadSystemInfo,
    updateDom: updateSystemDom
  };
})();
