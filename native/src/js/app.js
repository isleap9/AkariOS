// Navigation and every user action.
(() => {
  const win = window.__TAURI__?.window?.getCurrentWindow?.();
  const bar = $('.titlebar');
  if (win && bar) {
    bar.addEventListener('mousedown', (e) => {
      if (e.button !== 0 || e.detail > 1 || e.target.closest('.winbtns')) return;
      e.preventDefault();
      win.startDragging().catch(() => {});
    });
    bar.addEventListener('dblclick', (e) => {
      if (e.target.closest('.winbtns')) return;
      win.toggleMaximize().catch(() => {});
    });
  }
  const icons = ['Dashboard', 'Install AkariOS', 'Optimize', 'Quick toggles', 'Downloads', 'Install USB', 'ISO Builder', 'Settings'];
  const nav = $('#nav'), page = $('#page');
  let current = 'Dashboard';
  nav.insertAdjacentHTML('beforeend', icons.map((n) => `<button data-go="${n}">${n}</button>`).join(''));

  function render(keepScroll = false) {
    const y = page.scrollTop;
    const root = document.createElement('div');
    root.innerHTML = Pages[current].html();
    if (keepScroll) $$('.rise', root).forEach((e) => e.classList.remove('rise'));
    page.replaceChildren(root);
    page.scrollTop = keepScroll ? y : 0;
    Pages[current].mount?.(root);
    $$('[data-go]', nav).forEach((b, i) => {
      if (b.dataset.go !== current) return b.removeAttribute('aria-current');
      b.setAttribute('aria-current', 'page');
      $('.pill', nav).style.transform = `translateY(${b.offsetTop}px)`;
    });
  }

  const tweak = (id) => DATA.tweaks.find((t) => t.id === id);
  const allowed = async (t) => (t.r !== 'Advanced' && !t.cf) || UI.confirm(t.n, t.cf || t.d);
  let restored = false;
  async function restore() {
    if (restored) return;
    try {
      await api.restorePoint();
      restored = true;
      $('#restore b').textContent = 'Ready';
    } catch (e) {
      const go = await UI.confirm('Restore point failed', `${e.message || e}\n\nContinue without a restore point?`);
      if (!go) throw new Error('Cancelled');
      restored = true;
      $('#restore b').textContent = 'Skipped';
    }
  }
  async function progress(names) {
    const bar = $('#progress', page), log = $('#log', page);
    for (let i = 0; i < names.length; i++) {
      if (log) { log.textContent += `\n${names[i]}...`; log.scrollTop = log.scrollHeight; }
      await api.run(names[i]);
      bar?.style.setProperty('--v', (i + 1) / names.length);
    }
  }

  document.addEventListener('click', async (e) => {
    const el = e.target.closest('button');
    if (!el || el.closest('dialog, #account')) return;
    const d = el.dataset;
    if (d.win) return api.win(d.win);
    if (d.go) { current = d.go; return render(); }
    if (d.section) { view.section = d.section; return render(); }
    if (d.category) { view.category = d.category; return render(); }
    if (d.type) { view.type = d.type; return render(); }
    if (d.step) { flow[d.step] += Number(d.by); return render(); }
    if (d.note) return UI.toast(`${d.note} is not connected yet`);
    if (d.toggle) {
      const t = tweak(d.toggle), on = el.getAttribute('aria-checked') !== 'true';
      if (on && !(await allowed(t))) return;
      // the switch moves only after the backend confirms
      if (await UI.busy(el, async () => { await restore(); await api.setState(t.id, on); })) {
        el.setAttribute('aria-checked', on);
        UI.toast(`${t.n}: ${on ? 'applied' : 'reverted'}`);
      }
    }
    if (d.run) {
      const t = tweak(d.run);
      if (await allowed(t) && await UI.busy(el, async () => { await restore(); await api.run(t.id); })) UI.toast(`${t.n}: done`);
    }
    if ('queue' in d) {
      const ids = [...view.picked];
      if (!(await UI.confirm('Run selected apps', `${ids.length} app actions will run.`))) return;
      if (await UI.busy(el, () => progress(ids))) { view.picked.clear(); render(true); UI.toast('All done'); }
    }
    if ('install' in d || d.build) {
      const name = d.build || 'Install AkariOS';
      if (!(await UI.confirm(name, 'This changes a lot and cannot be stopped halfway. Continue?'))) return;
      const names = d.build ? ['Preparing', 'Copying files', 'Applying settings', 'Finishing'] : ['Preparation', 'Safe Mode', 'Debloat and tweaks'];
      if (await UI.busy(el, async () => { await restore(); await progress(names); })) {
        $$('.steps span', page).forEach((s) => s.classList.add('on'));
        UI.toast(`${name}: finished (preview)`);
      }
    }
  });

  document.addEventListener('change', async (e) => {
    const { pick, choice } = e.target.dataset;
    if (pick) {
      view.picked[e.target.checked ? 'add' : 'delete'](pick);
      const b = $('[data-queue]', page);
      b.disabled = !view.picked.size;
      b.textContent = `Run selected (${view.picked.size})`;
    }
    if (choice) {
      await restore();
      await api.setState(choice, e.target.value);
      UI.toast(`${tweak(choice).n}: ${e.target.value}`);
    }
  });
  document.addEventListener('input', (e) => {
    if (e.target.id !== 'search') return;
    view.query = e.target.value;
    render(true);
    const s = $('#search'); s.focus();
  });
  render();
  api.ready.then(
    () => render(),
    (e) => {
      console.error(e);
      UI.toast(`Failed to load catalogue: ${e.message || e}`);
      render();
    }
  );
})();
