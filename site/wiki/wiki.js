/* AkariOS Wiki: sidebar toggle, search, "On this page" TOC, heading anchors, code copy,
   live version/stars. No dependencies. */
(() => {
  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];

  /* ---- Sidebar: collapsible on desktop, drawer on mobile ---- */
  const html = document.documentElement;
  const menuBtn = $('#docsMenu');
  const scrim = $('#navScrim');
  const desktop = window.matchMedia('(min-width: 961px)');
  const KEY = 'akari-wiki-nav-collapsed';
  try { if (desktop.matches && localStorage.getItem(KEY) === '1') html.classList.add('docs-nav-collapsed'); } catch {}
  const setExpanded = () => {
    if (!menuBtn) return;
    const open = desktop.matches
      ? !html.classList.contains('docs-nav-collapsed')
      : document.body.classList.contains('docs-nav-open');
    menuBtn.setAttribute('aria-expanded', open ? 'true' : 'false');
  };
  const closeDrawer = () => { document.body.classList.remove('docs-nav-open'); setExpanded(); };
  if (menuBtn) {
    menuBtn.addEventListener('click', () => {
      if (desktop.matches) {
        html.classList.toggle('docs-nav-collapsed');
        try { localStorage.setItem(KEY, html.classList.contains('docs-nav-collapsed') ? '1' : '0'); } catch {}
      } else {
        document.body.classList.toggle('docs-nav-open');
      }
      setExpanded();
    });
    setExpanded();
  }
  if (scrim) scrim.addEventListener('click', closeDrawer);
  $$('.docs-sidebar a').forEach(a => a.addEventListener('click', () => { if (!desktop.matches) closeDrawer(); }));
  desktop.addEventListener('change', () => { closeDrawer(); setExpanded(); });

  /* ---- On this page + heading anchors ---- */
  const tocList = $('#tocList');
  const heads = $$('.docs-content h2[id]');
  heads.forEach(h => {
    const a = document.createElement('a');
    a.className = 'anchor';
    a.href = '#' + h.id;
    a.setAttribute('aria-label', 'Link to this section');
    a.textContent = '#';
    h.append(a);
  });
  if (tocList && heads.length) {
    tocList.innerHTML = heads.map(h => {
      const label = [...h.childNodes].filter(n => !(n.nodeType === 1 && n.classList.contains('anchor'))).map(n => n.textContent).join('').trim();
      return `<li><a href="#${h.id}">${label.replace(/&/g, '&amp;').replace(/</g, '&lt;')}</a></li>`;
    }).join('');
    const links = $$('a', tocList);
    const spy = () => {
      const y = scrollY + 120;
      let cur = heads[0];
      for (const h of heads) { if (h.getBoundingClientRect().top + scrollY <= y) cur = h; }
      links.forEach(a => a.classList.toggle('is-active', a.getAttribute('href') === '#' + cur.id));
    };
    addEventListener('scroll', spy, { passive: true });
    spy();
  }

  /* ---- Copy buttons on code blocks ---- */
  $$('.docs-content pre').forEach(pre => {
    const code = pre.querySelector('code');
    if (!code) return;
    const btn = document.createElement('button');
    btn.type = 'button';
    btn.className = 'copy-code-btn';
    btn.textContent = 'Copy';
    btn.addEventListener('click', async () => {
      const txt = code.textContent;
      try { await navigator.clipboard.writeText(txt); }
      catch { const t = document.createElement('textarea'); t.value = txt; document.body.append(t); t.select(); document.execCommand('copy'); t.remove(); }
      btn.textContent = 'Copied';
      setTimeout(() => { btn.textContent = 'Copy'; }, 1600);
    });
    pre.append(btn);
  });

  /* ---- Search ---- */
  const SEARCH = [
    { t: 'Overview', p: 'Overview', h: 'index.html', d: 'AkariOS documentation, the wiki, start here, what is in the docs, planned pages, coming soon' },
    { t: 'Get started', p: 'Overview', h: 'index.html#get-started', d: 'Basics and One-click, how to install and run AkariOS' },
    { t: 'The app, page by page', p: 'Overview', h: 'index.html#app-pages', d: 'Optimize, Quick toggles, Downloads, Remove apps, per-game settings, startup, services, disk, Install USB, ISO Builder, Import Export, Settings' },
    { t: 'Reference', p: 'Overview', h: 'index.html#reference', d: 'Command line, settings, recovery, undo, troubleshooting, contributing' },
    { t: 'What is AkariOS?', p: 'Basics', h: 'basics.html#what', d: 'debloat optimize Windows 10 22H2 Windows 11 gaming open source MIT PowerShell WPF native WinUI 3 tweaks' },
    { t: 'Requirements', p: 'Basics', h: 'basics.html#requirements', d: 'Windows 10 22H2 Windows 11 Home Pro LTSC IoT PowerShell 5.1 administrator account internet connection fresh install' },
    { t: 'Installing AkariOS', p: 'Basics', h: 'basics.html#install', d: 'one-line install iwr Akari.ps1 portable zip AkariOS.exe individual scripts native app installer SmartScreen antivirus' },
    { t: 'Tweak vocabulary', p: 'Basics', h: 'basics.html#vocabulary', d: 'Tweak Toggle Choice Action Group Entry Apply Revert Default State Risk Preset Phase Run Outcome Optimized Custom Unknown' },
    { t: 'Safety first', p: 'Basics', h: 'basics.html#safety', d: 'restore point revert to default undo previous values risk badges Safe Caution Advanced actions cannot be undone' },
    { t: "What's in the app", p: 'Basics', h: 'basics.html#pages', d: 'Home Install AkariOS Optimize Downloads Install USB ISO Builder Settings pages of the app' },
    { t: 'Settings and logs', p: 'Basics', h: 'basics.html#logs', d: 'LOCALAPPDATA Akari akari.log state.json expected.json history settings.json games.json ProgramData update' },
    { t: 'Command line', p: 'Basics', h: 'basics.html#cli', d: 'Akari.ps1 -List -Apply -Revert -Preset -RevertPreset CLI PowerShell presets JSON' },
    { t: 'Before you start', p: 'One-click', h: 'one-click.html#before', d: 'fresh install internet connection laptop plugged in save work graphics driver restore point' },
    { t: 'The questions One-click asks', p: 'One-click', h: 'one-click.html#questions', d: 'browser Edge OneDrive Store apps Xbox Game Pass Windows Security DDU graphics drivers Windows Update notifications IPv6 theme wallpaper taskbar animations timer resolution service' },
    { t: 'Worth knowing about the choices', p: 'One-click', h: 'one-click.html#options', d: 'Edge WebView2 Store apps keep Microsoft Store Photos Paint Notepad Snipping Tool VBS memory integrity anti-cheat DDU audio drivers laptop' },
    { t: 'The final warning', p: 'One-click', h: 'one-click.html#warning', d: 'warning before One-click starts restarts Safe Mode power saving internet connection laptop note Ultimate Performance' },
    { t: 'What happens when it runs', p: 'One-click', h: 'one-click.html#phases', d: 'five phases Prepare Drivers Safe Mode Debloat and tweaks Finish AkariOS preset restarts RunOnce run.json' },
    { t: 'What your answers change', p: 'One-click', h: 'one-click.html#answers', d: 'browser kept Edge OneDrive Store apps Xbox Windows Security VBS DDU Windows Update theme wallpaper taskbar animations laptop Ultimate Performance' },
    { t: 'After One-click', p: 'One-click', h: 'one-click.html#after', d: 'automatic restarts Safe Mode fresh graphics driver restore Store apps undo run history logs support file Since AkariOS' },
    { t: 'If something goes wrong', p: 'One-click', h: 'one-click.html#help', d: 'troubleshooting nothing happens after restart failed Safe Mode tweak waits Safe Mode support file issue Discord' },
    { t: 'Coming soon', p: 'Coming soon', h: 'coming-soon.html', d: 'planned pages wiki in progress tweak catalogue changing' },
    { t: 'Using the app (planned pages)', p: 'Coming soon', h: 'coming-soon.html#using', d: 'Guided setup Optimize Quick toggles Downloads Remove apps per-game settings startup services tasks disk space Install USB ISO Builder Import Export' },
    { t: 'Power user and reference (planned pages)', p: 'Coming soon', h: 'coming-soon.html#reference', d: 'command line presets settings recovery undo tweaks internals troubleshooting contributing' },
    { t: 'Available now', p: 'Coming soon', h: 'coming-soon.html#now', d: 'Basics One-click read what is ready' }
  ];
  const input = $('#docsSearch'), panel = $('#searchResults');
  let hits = [], sel = 0;
  const esc = s => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  const hl = (text, terms) => {
    let out = esc(text);
    for (const term of terms) {
      if (!term) continue;
      const re = new RegExp('(' + term.replace(/[.*+?^${}()|[\]\\]/g, '\\$&') + ')', 'gi');
      out = out.replace(re, '<mark>$1</mark>');
    }
    return out;
  };
  const closeSearch = () => { if (panel) { panel.classList.remove('active'); panel.innerHTML = ''; } hits = []; };
  const renderSearch = () => {
    if (!panel || !input) return;
    const q = input.value.trim().toLowerCase();
    if (!q) { closeSearch(); return; }
    const terms = q.split(/\s+/).filter(Boolean);
    hits = SEARCH.map(e => {
      const text = (e.t + ' ' + e.p + ' ' + e.d).toLowerCase();
      if (!terms.every(t => text.includes(t))) return null;
      let score = 0;
      for (const t of terms) { if (e.t.toLowerCase().includes(t)) score += 4; if (e.d.toLowerCase().includes(t)) score += 1; }
      return { ...e, score };
    }).filter(Boolean).sort((a, b) => b.score - a.score).slice(0, 8);
    sel = 0;
    if (!hits.length) {
      panel.innerHTML = '<div class="search-none">No matches. Try “One-click”, “DDU”, “restore point” or “keyboard”.</div>';
      panel.classList.add('active');
      return;
    }
    panel.innerHTML = hits.map((e, i) => `<a class="search-result${i === 0 ? ' active' : ''}" href="${e.h}" role="option"><span class="sr-head"><span class="sr-title">${hl(e.t, terms)}</span><span class="sr-page">${esc(e.p)}</span></span><span class="sr-snippet">${hl(e.d, terms)}</span></a>`).join('');
    panel.classList.add('active');
  };
  const moveSel = d => {
    if (!hits.length) return;
    sel = (sel + d + hits.length) % hits.length;
    $$('.search-result', panel).forEach((el, i) => el.classList.toggle('active', i === sel));
    const active = $$('.search-result', panel)[sel];
    if (active) active.scrollIntoView({ block: 'nearest' });
  };
  if (input && panel) {
    input.addEventListener('input', renderSearch);
    input.addEventListener('focus', () => { if (input.value.trim()) renderSearch(); });
    input.addEventListener('keydown', e => {
      if (e.key === 'ArrowDown') { e.preventDefault(); moveSel(1); }
      else if (e.key === 'ArrowUp') { e.preventDefault(); moveSel(-1); }
      else if (e.key === 'Enter') { if (hits[sel]) { e.preventDefault(); location.href = hits[sel].h; } }
      else if (e.key === 'Escape') { input.value = ''; closeSearch(); input.blur(); }
    });
    document.addEventListener('click', e => { if (!e.target.closest('.search-container')) closeSearch(); });
    document.addEventListener('keydown', e => {
      if (e.key === '/' && !/^(INPUT|TEXTAREA|SELECT)$/.test(document.activeElement.tagName) && !e.ctrlKey && !e.metaKey && !e.altKey) {
        e.preventDefault(); input.focus(); input.select();
      }
      if (e.key === 'Escape') closeDrawer();
    });
  } else {
    document.addEventListener('keydown', e => { if (e.key === 'Escape') closeDrawer(); });
  }

  /* ---- Live release version and GitHub stars ---- */
  fetch('https://api.github.com/repos/isleap9/AkariOS/releases/latest').then(r => r.ok ? r.json() : null).then(r => {
    if (!r || !r.tag_name) return;
    const v = 'v' + r.tag_name.replace(/^v/, '');
    $$('.ver').forEach(e => e.textContent = v);
  }).catch(() => {});
  fetch('https://api.github.com/repos/isleap9/AkariOS').then(r => r.ok ? r.json() : null).then(r => {
    if (!r || !r.stargazers_count) return;
    const s = $('#stars');
    if (s) { s.textContent = '★ ' + r.stargazers_count.toLocaleString(); s.style.display = 'inline'; }
  }).catch(() => {});
})();
