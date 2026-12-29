// Phase 4: bridge catalog, live Toggle apply/revert, restore point and log lines.
(function () {
  "use strict";

  var Akari = window.Akari;

  function liveState() {
    if (!Akari.state.live) {
      Akari.state.live = { id: null, state: null, busy: false, logs: [], outcome: "", error: "", restoreDone: false };
    }
    return Akari.state.live;
  }

  function coreApi() {
    return window.__TAURI__ && window.__TAURI__.core ? window.__TAURI__.core : null;
  }

  function pickLiveToggle() {
    if (!Akari.catalog || !Akari.catalog.tweaks) return null;
    var tweaks = Akari.catalog.tweaks;
    var preferred = tweaks.find(function (t) {
      return t.id === "gaming-game-mode" && t.kind === "Toggle" && !t.legacy;
    });
    if (preferred) return preferred;
    return (
      tweaks.find(function (t) {
        return (
          t.kind === "Toggle" &&
          !t.legacy &&
          !t.group &&
          !t.safeMode &&
          t.risk === "Safe" &&
          t.section === "Optimize" &&
          (!t.requires || t.requires.length === 0)
        );
      }) ||
      tweaks.find(function (t) {
        return t.kind === "Toggle" && !t.legacy && !t.safeMode;
      }) ||
      null
    );
  }

  function refreshLiveState() {
    var live = liveState();
    var core = coreApi();
    if (!live.id || !core) return Promise.resolve();
    return core
      .invoke("get_state", { ids: [live.id] })
      .then(function (response) {
        if (response && response.ok && response.data && response.data[0]) {
          live.state = response.data[0].state;
        }
      })
      .catch(function () {});
  }

  function rerenderOptimize() {
    if (Akari.state.page === "optimize" && Akari.render) Akari.render(false);
  }

  function updateLogDom() {
    var element = document.querySelector("[data-live-log]");
    if (!element) return;
    var logs = liveState().logs;
    element.textContent = logs.length
      ? logs.join("\n")
      : "No log lines yet. Apply or revert the Toggle to see the engine log.";
    element.scrollTop = element.scrollHeight;
  }

  function listenLogs() {
    var tauri = window.__TAURI__;
    if (!tauri || !tauri.event || !tauri.event.listen) return;
    tauri.event.listen("bridge-log", function (event) {
      var line = event && event.payload != null ? String(event.payload) : "";
      if (!line) return;
      var live = liveState();
      live.logs.push(line);
      if (live.logs.length > 100) live.logs.shift();
      updateLogDom();
    });
  }

  function loadCatalog() {
    var core = coreApi();
    if (!core) return;
    var live = liveState();
    core
      .invoke("get_catalog")
      .then(function (response) {
        if (!response || !response.ok || !response.data) {
          throw new Error((response && response.error) || "catalog failed");
        }
        Akari.catalog = response.data;
        var tweak = pickLiveToggle();
        if (!tweak) {
          live.error = "No safe Toggle found in the catalogue.";
        } else if (live.id !== tweak.id) {
          live.id = tweak.id;
          live.state = null;
          live.logs = [];
        }
        if (live.id) {
          return refreshLiveState().then(function () {
            rerenderOptimize();
            updateLogDom();
          });
        }
        rerenderOptimize();
      })
      .catch(function (error) {
        live.error = error && error.message ? error.message : String(error);
        rerenderOptimize();
      });
  }

  function toggle() {
    var live = liveState();
    var core = coreApi();
    var tweak = pickLiveToggle();
    if (!core || !live.id || !tweak || live.busy) return;
    var apply = live.state !== "Optimized";
    live.busy = true;
    live.error = "";
    live.outcome = "";
    rerenderOptimize();

    var ensureRestore = function () {
      if (!apply || live.restoreDone) return Promise.resolve(true);
      return core.invoke("restore_point").then(function (response) {
        if (!response || !response.ok) {
          throw new Error((response && response.error) || "restore point failed");
        }
        var data = response.data || {};
        if (!data.ok) {
          var go = window.confirm(
            "Could not create a restore point:\n\n" +
              (data.message || "Unknown error") +
              "\n\nContinue without a restore point?"
          );
          if (!go) return false;
        }
        live.restoreDone = true;
        return true;
      });
    };

    Promise.resolve()
      .then(ensureRestore)
      .then(function (ok) {
        if (!ok) return null;
        return core.invoke(apply ? "apply" : "revert", { ids: [live.id] }).then(function (response) {
          if (!response || !response.ok) {
            throw new Error((response && response.error) || "change failed");
          }
          var outcome = response.data && response.data[0];
          if (outcome) {
            live.outcome =
              outcome.Outcome +
              (outcome.Message ? ": " + outcome.Message : ": " + tweak.name);
          }
          return refreshLiveState();
        });
      })
      .catch(function (error) {
        live.error = error && error.message ? error.message : String(error);
      })
      .then(function () {
        live.busy = false;
        rerenderOptimize();
        updateLogDom();
      });
  }

  function bind(root) {
    root.querySelectorAll("[data-live-switch]").forEach(function (button) {
      button.addEventListener("click", toggle);
    });
    window.setTimeout(updateLogDom, 0);
  }

  window.AkariLive = {
    start: function () {
      listenLogs();
      loadCatalog();
    },
    bind: bind,
    toggle: toggle,
    pickLiveToggle: pickLiveToggle,
    updateLogDom: updateLogDom,
    state: liveState
  };
})();
