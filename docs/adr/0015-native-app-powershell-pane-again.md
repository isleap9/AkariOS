# The native app's pane is the PowerShell app's again

Decided 2026-12-06. Native app only. Takes back ADR 0014's pane; the rest of ADR 0014 (the Software page, the setting
rows and pages, Competitive Mode) stays.

After using ADR 0014's grouped pane (a heading per group, every Category its own item), the user found the app
confusing: some 30 items, Categories of one Section spread over several headings, Advanced and Tools mixed in with
Install USB and the ISO Builder.

- **The pane** is the PowerShell app's ($AkariNav): Home, Install AkariOS, Optimize (its overview; Optimize, Customize,
  Hardware, Advanced and Tools under it, each a page of its Categories), Quick toggles, Software, Graphics cards (native
  only), Install USB, ISO Builder; Settings in the footer. No headings.
- **Software** is one item: the page with Windows apps, External apps and Installed apps as tabs. `Windows apps` and
  `External apps` stay as keys (Home's links, the old Downloads and Remove apps) that open it on that tab.
- A Category opens under its Section's item, its crumbs Optimize › Section › Category, as in the PowerShell app.
  Hardware's Input is on its own page again (no Category is joined to another's page).

## Consequences

- The NavigationView has one expanding group again (Optimize): ADR 0013's selection workaround is in use again.
- A new Category needs no place of its own in the pane: its Section's item covers it.
