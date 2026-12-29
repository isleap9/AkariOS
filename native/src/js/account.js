// Sidebar account card. Needs <div id="account"></div> in the sidebar.
(() => {
  const root = document.getElementById('account');
  if (!root) return;
  const invoke = window.__TAURI__.core.invoke;
  root.className = 'account is-loading';
  root.innerHTML = `
    <button type="button" class="account-card" aria-expanded="false" aria-controls="account-menu">
      <span class="account-avatar"><span class="account-face"></span><span class="account-dot"></span></span>
      <span class="account-text"><span class="account-name">&nbsp;</span><span class="account-kind">&nbsp;</span></span>
      <svg class="account-chevron" width="16" height="16" viewBox="0 0 16 16" aria-hidden="true"><path d="M4 6l4 4 4-4" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"/></svg>
    </button>
    <div class="account-menu" id="account-menu" inert>
      <button type="button" data-open="settings">Account settings</button>
      <button type="button" data-open="folder">Open user folder</button>
    </div>`;

  const card = root.querySelector('.account-card');
  const menu = root.querySelector('.account-menu');
  const set = (open) => {
    root.classList.toggle('is-open', open);
    card.setAttribute('aria-expanded', String(open));
    menu.inert = !open;
  };
  card.addEventListener('click', () => set(!root.classList.contains('is-open')));
  menu.addEventListener('click', (e) => {
    const target = e.target.dataset.open;
    if (!target) return;
    set(false);
    invoke('account_open', { target }).catch(console.error);
  });
  document.addEventListener('pointerdown', (e) => { if (!root.contains(e.target)) set(false); });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && root.classList.contains('is-open')) { set(false); card.focus(); }
  });

  const show = ({ name, avatar }) => {
    root.querySelector('.account-name').textContent = name;
    root.querySelector('.account-name').title = name;
    const face = root.querySelector('.account-face');
    if (avatar) {
      const img = new Image();
      img.alt = '';
      img.src = avatar;
      face.replaceChildren(img);
    } else {
      face.textContent = name.charAt(0).toUpperCase();
    }
    root.classList.remove('is-loading');
  };
  invoke('account_info').then(show).catch((err) => {
    console.error(err);
    show({ name: 'Windows user', avatar: null });
  });
})();
