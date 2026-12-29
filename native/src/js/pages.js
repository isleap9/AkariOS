// Dashboard, Optimize, Quick toggles, Downloads.
window.Pages = {};
const view = { section: 'Optimize', category: 'Gaming', query: '', type: 'All', picked: new Set() };

const control = (t) => {
  if (t.k === 'Action') return `<button class="btn ghost" data-run="${t.id}">Run</button>`;
  if (t.k === 'Choice') return `<select class="field" data-choice="${t.id}" aria-label="${esc(t.n)}">${['Windows default', ...(t.ch || ['AkariOS'])].map((c) => `<option ${api.getState(t.id) === c ? 'selected' : ''}>${esc(c)}</option>`).join('')}</select>`;
  return `<button class="switch" role="switch" aria-checked="${!!api.getState(t.id)}" aria-label="${esc(t.n)}" data-toggle="${t.id}"></button>`;
};
const tweakCard = (t, i) => `<article class="card rise" style="--i:${Math.min(i, 14)}">
  <div class="row"><h3>${esc(t.n)}</h3>${control(t)}</div><p>${esc(t.d)}</p>
  <div><span class="badge ${t.r}">${t.r}</span></div></article>`;

Pages.Dashboard = {
  html: () => `${UI.hero('Welcome', 'back', 'Your system at a glance', '<button class="btn" data-go="Optimize">Optimize now</button>')}
    <div class="grid">
      <section class="card rise" style="--i:1;grid-column:span 2"><div class="row"><h3>CPU load</h3><span class="big" id="cpu">0%</span></div>
        <svg class="spark" viewBox="0 0 300 100" preserveAspectRatio="none" role="img" aria-label="CPU load history"><polyline id="line"/></svg><span class="muted" id="proc"></span></section>
      <section class="card rise" style="--i:2"><h3>Memory</h3>
        <div class="liquid"><div class="level" id="level"><svg viewBox="0 0 480 180" aria-hidden="true"><path class="back" d="M0 0 q40 -9 80 0 t80 0 q40 -9 80 0 t80 0 q40 -9 80 0 t80 0 V180 H0 Z"/><path class="front" d="M0 0 q40 -9 80 0 t80 0 q40 -9 80 0 t80 0 q40 -9 80 0 t80 0 V180 H0 Z"/></svg></div>
          <div class="read"><b id="rampct"></b><span>In use</span></div></div>
        <div class="row"><span class="muted">In use</span><b id="ramused"></b></div><div class="row"><span class="muted">Free</span><b id="ramfree"></b></div><div class="row"><span class="muted">Total</span><b id="ramtotal"></b></div></section>
      <section class="card rise" style="--i:3;grid-column:span 2"><h3>System</h3><div id="specs"></div></section>
      <section class="card rise" style="--i:4"><h3>Storage C:</h3><div class="bar"><i id="disk"></i></div><span class="muted" id="disktext"></span></section>
    </div>`,
  mount(root) {
    const hist = Array(40).fill(0);
    const tick = async () => {
      const s = await api.stats();
      if (!root.isConnected) return clearInterval(timer);
      hist.push(s.cpu); hist.shift();
      $('#cpu', root).textContent = `${s.cpu}%`;
      $('#line', root).setAttribute('points', hist.map((v, i) => `${(i / 39) * 300},${100 - v}`).join(' '));
      $('#proc', root).textContent = `${s.processes} processes`;
      const share = s.ram / s.ramTotal;
      $('#rampct', root).textContent = `${Math.round(share * 100)}%`;
      $('#level', root).style.transform = `translateY(${(1 - share) * 100}%)`;
      $('#ramused', root).textContent = `${s.ram} GB`;
      $('#ramfree', root).textContent = `${(s.ramTotal - s.ram).toFixed(1)} GB`;
      $('#ramtotal', root).textContent = `${s.ramTotal} GB`;
      $('#specs', root).innerHTML = [['Operating system', s.os], ['Processor', s.processor], ['Graphics', s.graphics]].map(([k, v]) => `<div class="row"><span class="muted">${k}</span><b>${esc(v)}</b></div>`).join('');
      const used = s.diskUsed / (s.diskUsed + s.diskFree);
      $('#disk', root).style.setProperty('--v', used);
      $('#disktext', root).textContent = `${s.diskUsed} GB used, ${s.diskFree} GB free`;
    };
    const timer = setInterval(tick, 1000);
    tick();
  },
};

Pages.Optimize = {
  html() {
    const all = DATA.tweaks;
    const sections = ['Optimize', 'Customize', 'Hardware', 'Advanced', 'Tools'];
    const cats = [...new Set(all.filter((t) => t.s === view.section).map((t) => t.c))];
    if (!cats.includes(view.category)) view.category = cats[0];
    const q = view.query.toLowerCase();
    const list = q ? all.filter((t) => `${t.n} ${t.d}`.toLowerCase().includes(q)).slice(0, 60) : all.filter((t) => t.s === view.section && t.c === view.category);
    return `${UI.hero(view.section, q ? 'search' : view.category, `${list.length} tweaks`, `<input class="field" id="search" type="search" placeholder="Search all tweaks" aria-label="Search all tweaks" value="${esc(view.query)}">`)}
      ${q ? '' : UI.chips(sections, view.section, 'section') + UI.chips(cats, view.category, 'category')}
      <div class="grid">${list.map(tweakCard).join('') || '<p class="muted">No tweaks match.</p>'}</div>`;
  },
};

Pages['Quick toggles'] = {
  html: () => UI.hero('Quick', 'toggles', 'The switches you use most') + `<div class="grid">${DATA.quick.map(([name, ids], i) => `<section class="card rise" style="--i:${i}"><h3>${name}</h3>${ids.map((id) => DATA.tweaks.find((t) => t.id === id)).filter(Boolean).map((t) => `<div class="row"><span>${esc(t.n)}</span>${control(t)}</div>`).join('')}</section>`).join('')}</div>`,
};

Pages.Downloads = {
  html() {
    const types = ['All', 'Remove', ...new Set(DATA.apps.filter((a) => a[2] === 'Install').map((a) => a[3]))];
    const list = DATA.apps.filter((a) => (view.type === 'All' ? a[2] === 'Install' : view.type === 'Remove' ? a[2] === 'Remove' : a[3] === view.type));
    return `${UI.hero('Down', 'loads', 'Pick apps, then run them together', `<button class="btn" data-queue ${view.picked.size ? '' : 'disabled'}>Run selected (${view.picked.size})</button>`)}
      ${UI.chips(types, view.type, 'type')}<div class="bar" style="margin-bottom:14px"><i id="progress"></i></div>
      <div class="grid">${list.map(([id, n, c], i) => `<label class="card rise check" style="--i:${Math.min(i, 14)};flex-direction:row"><input type="checkbox" data-pick="${id}" ${view.picked.has(id) ? 'checked' : ''}><b>${esc(n)}</b></label>`).join('')}</div>`;
  },
};
