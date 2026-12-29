// Small shared helpers.
window.$ = (sel, el = document) => el.querySelector(sel);
window.$$ = (sel, el = document) => [...el.querySelectorAll(sel)];
window.esc = (s) => String(s).replace(/[&<>"']/g, (c) => `&#${c.charCodeAt(0)};`);
window.UI = {
  hero: (a, b, sub, action = '') => `<header class="hero rise"><div><h1>${a} <span>${b}</span></h1><p>${sub}</p></div>${action}</header>`,
  chips: (list, on, attr) => `<div class="tabs">${list.map((x) => `<button class="chip" aria-pressed="${x === on}" data-${attr}="${esc(x)}">${esc(x)}</button>`).join('')}</div>`,
  toast(text) {
    const t = Object.assign(document.createElement('div'), { className: 'toast', textContent: text });
    $('#toasts').append(t);
    setTimeout(() => { t.classList.add('out'); setTimeout(() => t.remove(), 300); }, 2600);
  },
  confirm(title, text) {
    const d = $('#confirm');
    $('h2', d).textContent = title;
    $('p', d).textContent = text;
    d.returnValue = 'no';
    d.showModal();
    return new Promise((res) => d.addEventListener('close', () => res(d.returnValue === 'yes'), { once: true }));
  },
  async busy(btn, work) {
    btn.disabled = true; btn.classList.add('busy');
    try { await work(); return true; }
    catch (e) { console.error(e); UI.toast(`Failed: ${e.message || e}`); return false; }
    finally { btn.disabled = false; btn.classList.remove('busy'); }
  },
};
document.addEventListener('click', (e) => {
  const d = e.target.closest('dialog button');
  if (d) d.closest('dialog').close(d.value);
});
