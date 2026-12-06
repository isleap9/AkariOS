# The native app takes Akari-Tool's layout

Decided 2026-12-05. Native app only: the PowerShell app is finished and keeps its layout (ADR 0008, 0011).

The user wants the native app to bring back what they liked in their old app, Akari-Tool (WinUI 3): its grouped
pane, its Software section, its setting pages and Competitive Mode. Plan: `app/PLAN-akari-tool.md` (local).

- **The pane** is grouped under headings, as Akari-Tool's: Home; Software (Windows apps, External apps); Optimize
  (Install AkariOS, Quick toggles, Gaming, Performance, Power, Network, Privacy, Update, Notifications, Graphics cards,
  Graphics settings); Customize (its Categories); Advanced (Advanced and Tools, each a page of its Categories, Install
  USB, ISO Builder); Settings in the footer.
- Each Category in the pane is its own page, not Optimize › Section › Category. A Category with no item opens under
  its Section's item (Advanced's, Tools'); Hardware's Input shows on Customize › Input under its own heading.
- Optimize's overview stays (Home and Install AkariOS link to it) with no item of its own.
- Amends ADR 0008 and 0011 for the native app: the Aurora light, the glass and the motion stay; only the pane and the
  pages' structure change.

## Licence

Akari-Tool's catalogues, model layer and Software view models were built to match Winhance (PolyForm Shield). From
them the native app takes ideas, layout and the list of what exists, never code, ids, names or descriptions (rule 9).
Code the user wrote in Akari-Tool themself (Competitive Mode) can be ported once its history shows it is theirs.

## Consequences

- The pane has no expanding group any more; the NavigationView selection workaround (ADR 0013) stays, unused.
- Downloads' two sections are two items; its tab tells the window which one is selected (`ShellState.Page`).
- A new Category needs a place in the pane (`NavTable.Groups`, or under its Section's item): a test fails otherwise.
