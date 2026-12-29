// The ONLY file that talks to the backend. Replace each mock with an invoke() call, one at a time.
(() => {
  const wait = (ms) => new Promise((r) => setTimeout(r, ms));
  const state = new Map();
  const choiceLabels = new Map();
  const tauri = window.__TAURI__;
  const rand = (a, b) => Math.round(a + Math.random() * (b - a));
  if (!tauri) window.__TAURI__ = { core: { invoke: async (cmd) => (cmd === 'account_info' ? { name: 'sleepy', avatar: null } : null) } };
  const invoke = (cmd, args) => window.__TAURI__.core.invoke(cmd, args);

  function check(response) {
    if (!response || !response.ok) throw new Error((response && response.error) || 'Bridge error');
    const item = Array.isArray(response.data) ? response.data[0] : null;
    if (item && item.Outcome === 'Failed') throw new Error(item.Message || 'Change failed');
    return item;
  }

  function mapTweak(t) {
    const labels = new Map();
    const choices = (t.choices || []).map((c) => {
      const value = String(c.value != null ? c.value : c.label != null ? c.label : '');
      const label = String(c.label || value);
      if (value) labels.set(label, value);
      return label || value;
    }).filter(Boolean);
    if (labels.size) choiceLabels.set(t.id, labels);
    return {
      id: t.id,
      n: t.name || t.id,
      s: t.section || '',
      c: t.category || '',
      k: t.kind || 'Toggle',
      r: t.risk || 'Safe',
      d: t.description || '',
      ch: choices,
      cf: t.confirm || '',
    };
  }

  function stateValue(item) {
    if (!item) return false;
    const tweak = DATA.tweaks.find((t) => t.id === item.id);
    if (tweak && tweak.k === 'Choice') {
      if (item.value == null || item.value === '') return 'Windows default';
      const raw = String(item.value);
      const labels = choiceLabels.get(item.id);
      if (labels) {
        for (const [label, value] of labels.entries()) if (value === raw) return label;
      }
      return raw;
    }
    return item.state === 'Optimized';
  }

  async function refreshState(id) {
    const response = await invoke('get_state', { ids: [id] });
    if (response && response.ok && Array.isArray(response.data) && response.data[0]) {
      state.set(id, stateValue(response.data[0]));
    }
  }

  async function init() {
    const response = await invoke('get_catalog');
    if (!response || !response.ok || !response.data) {
      throw new Error((response && response.error) || 'Could not load the catalogue');
    }
    const sections = ['Optimize', 'Customize', 'Hardware', 'Advanced', 'Tools'];
    const list = (response.data.tweaks || [])
      .filter((t) => !t.legacy && !t.group && ['Toggle', 'Choice', 'Action'].includes(t.kind) && sections.includes(t.section))
      .map(mapTweak);
    if (!list.length) throw new Error('The bridge returned no tweaks');
    DATA.tweaks = list;
    const ids = list.map((t) => t.id);
    const states = await invoke('get_state', { ids });
    if (states && states.ok && Array.isArray(states.data)) {
      for (const item of states.data) state.set(item.id, stateValue(item));
    }
    return true;
  }

  window.api = {
    ready: null,
    stats: async () => {
      const response = await invoke('get_system_info');
      const data = response && response.ok && response.data ? response.data : {};
      return {
        cpu: Number(data.cpuLoad) || 0,
        ram: Number(data.ramUsedGb) || 0,
        ramTotal: Number(data.ramTotalGb) || 0,
        processes: Number(data.processes) || 0,
        diskUsed: Number(data.diskUsedGb) || 0,
        diskFree: Number(data.diskFreeGb) || 0,
        os: data.os || '',
        processor: data.cpu || '',
        graphics: data.gpu || '',
      };
    },
    getState: (id) => {
      if (state.has(id)) return state.get(id);
      const tweak = DATA.tweaks.find((t) => t.id === id);
      return tweak && tweak.k === 'Choice' ? 'Windows default' : false;
    },
    setState: async (id, value) => {
      const tweak = DATA.tweaks.find((t) => t.id === id);
      if (tweak && tweak.k === 'Choice') {
        const labels = choiceLabels.get(id);
        const raw = labels && labels.has(value) ? labels.get(value) : value;
        const response = value === 'Windows default'
          ? await invoke('revert', { ids: [id] })
          : await invoke('apply', { ids: [id], value: raw });
        check(response);
        await refreshState(id);
        return;
      }
      const response = value
        ? await invoke('apply', { ids: [id] })
        : await invoke('revert', { ids: [id] });
      check(response);
      await refreshState(id);
    },
    run: async (id) => {
      const response = await invoke('apply', { ids: [id] });
      check(response);
      await refreshState(id);
    },
    restorePoint: async () => {
      const response = await invoke('restore_point');
      if (!response || !response.ok) throw new Error((response && response.error) || 'Restore point failed');
      const data = response.data || {};
      if (!data.ok) throw new Error(data.message || 'Restore point failed');
    },
    win: (action) => tauri?.window.getCurrentWindow()[action](),
  };

  window.api.ready = init();
})();
