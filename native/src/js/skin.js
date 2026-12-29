// Icons, menu groups and card decoration. Runs after app.js.
(() => {
  const P = {
    home: 'M3 11l9-7 9 7M5 10v10h14V10', bolt: 'M13 2L4 14h7l-1 8 9-12h-7z', sliders: 'M4 6h10m4 0h2M4 12h2m4 0h10M4 18h12m4 0h0M16 4v4M8 10v4M18 16v4',
    power: 'M12 3v9M7 6a8 8 0 1 0 10 0', down: 'M12 3v12m-5-5l5 5 5-5M4 20h16', usb: 'M12 21V4m-3 3l3-3 3 3M7 10v4l5 3m5-9v4l-5 3',
    disc: 'M12 3a9 9 0 1 0 0 18 9 9 0 0 0 0-18zm0 6a3 3 0 1 0 0 6 3 3 0 0 0 0-6z', gear: 'M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM12 2v3m0 14v3M2 12h3m14 0h3M5 5l2 2m10 10l2 2M19 5l-2 2M7 17l-2 2',
  };
  const icon = (k) => `<svg viewBox="0 0 24 24" aria-hidden="true"><path d="${P[k]}"/></svg>`;
  const pages = { Dashboard: 'home', 'Install AkariOS': 'bolt', Optimize: 'sliders', 'Quick toggles': 'power', Downloads: 'down', 'Install USB': 'usb', 'ISO Builder': 'disc', Settings: 'gear' };
  const groups = { Dashboard: 'Home', 'Install AkariOS': 'Tweaks', Downloads: 'Tools', Settings: 'App' };
  $$('#nav [data-go]').forEach((b) => {
    const name = b.dataset.go;
    if (groups[name]) b.insertAdjacentHTML('beforebegin', `<small>${groups[name]}</small>`);
    b.insertAdjacentHTML('afterbegin', icon(pages[name]));
  });

  const decorate = () => {
    const name = $('#nav [aria-current]')?.dataset.go;
    if (!name) return;
    $('.pill').style.transform = `translateY(${$('#nav [aria-current]').offsetTop}px)`;
    const hero = $('#page .hero');
    if (hero && !$('.hero-icon', hero)) hero.insertAdjacentHTML('afterbegin', `<span class="hero-icon">${icon(pages[name])}</span>`);
  };
  new MutationObserver(decorate).observe($('#page'), { childList: true, subtree: true });
  decorate();
})();
