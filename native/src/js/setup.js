// Install AkariOS, Install USB, ISO Builder, Settings.
const flow = { usb: 0, iso: 0 };
const form = (title, fields) => `<section class="card rise" style="--i:1"><h3>${title}</h3>${fields}</section>`;
const steps = (names, at) => `<div class="steps">${names.map((n, i) => `<span class="${i <= at ? 'on' : ''}">${i + 1}. ${n}</span>`).join('')}</div>`;
const pick = (label, options) => `<label class="row">${label}<select class="field">${options.map((o) => `<option>${o}</option>`).join('')}</select></label>`;
const tick = (label, on = true) => `<label class="check"><input type="checkbox" ${on ? 'checked' : ''}>${label}</label>`;
const console_ = `<div class="bar"><i id="progress"></i></div><pre id="log" aria-live="polite">Ready.</pre>`;

Pages['Install AkariOS'] = {
  html: () => UI.hero('Install', 'AkariOS', 'The full setup. The PC restarts between phases.', '<button class="btn" data-install>Start install</button>')
    + steps(['Preparation', 'Safe Mode', 'Debloat and tweaks'], -1) + form('Options', tick('Create a restore point first') + tick('Apply the Ultimate Performance plan') + console_),
};

const wizard = (key, a, b, sub, names, bodies, done) => ({
  html() {
    const at = flow[key];
    return UI.hero(a, b, sub) + steps(names, at) + form(names[at], bodies[at] + (at === names.length - 1 ? console_ : '')
      + `<div class="row end">${at ? `<button class="btn ghost" data-step="${key}" data-by="-1">Back</button>` : ''}${at < names.length - 1
        ? `<button class="btn" data-step="${key}" data-by="1">Next</button>` : `<button class="btn" data-build="${done}">${done}</button>`}</div>`);
  },
});
Pages['Install USB'] = wizard('usb', 'Install', 'USB', 'Make a Windows setup USB', ['Drive', 'Setup answers', 'Write'],
  [pick('USB drive', ['[Your USB drive]']), tick('Skip the Microsoft account') + tick('Skip hardware checks') + tick('Disable BitLocker'), '<p>Everything on the drive will be erased.</p>'], 'Write USB');
Pages['ISO Builder'] = wizard('iso', 'ISO', 'Builder', 'Build your own Windows image', ['Source', 'Mode', 'Build'],
  ['<label class="row">Windows ISO<input type="file" accept=".iso" class="field"></label>', pick('Mode', ['AkariOS', 'Lite', 'Minimal']) + tick('Remove Edge', false) + tick('Remove OneDrive'), '<p>Building takes a while. Keep the PC on.</p>'], 'Build ISO');

Pages.Settings = {
  html: () => UI.hero('App', 'settings', 'AkariOS preferences') + `<div class="grid">
    ${form('Behaviour', tick('Ask before risky tweaks') + tick('Create a restore point before changes'))}
    ${form('Backup', '<p>Save or load your choices as a preset file.</p><div class="row"><button class="btn ghost" data-note="Export">Export</button><button class="btn ghost" data-note="Import">Import</button></div>')}
    ${form('About', '<p>AkariOS, Rust edition. Preview data.</p>')}</div>`,
};
