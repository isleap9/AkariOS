# Quick toggles

**Quick toggles** puts the switches gamers reach for most on one page. Each one applies the moment you flip it, and each is the same Tweak as its card in Optimize with the same State, risk and Revert. A Tweak this PC can't use is left out.

Open Quick toggles from the sidebar, or **See all** in Home's Quick settings.

## The groups

| Group | Switches |
|---|---|
| **Gaming** | Game Mode, Game DVR off, Hardware GPU scheduling (HAGS), Multiplane overlay off, Fullscreen exclusive |
| **System** | Background apps off, Fast startup off, Hibernate off, Memory compression off (`mmagent` off) |
| **Security** | Virtualization-based security off (VBS), UAC off, Microsoft Defender off |
| **Connections** | Wi-Fi services off, Bluetooth services off, VPN services off, Printing services off |
| **Desktop** | Notifications off, Notification center off, Transparency off, Minimize animation off, Lock screen off, Clipboard history |

## How it works

- Each row shows the switch, the setting's name and its live state in a pill: **Recommended**, **Windows default** or **Custom value**.
- Toggling a switch queues the change right away, like Optimize, with the session's restore point first.
- **Advanced** switches (VBS off, UAC off, Defender off) ask before they run and tell you what they turn off. Read them first: some anti-cheats and Windows features need security features on.
- **Safe Mode** switches (for example Defender or some service switches) show a **Safe Mode** mark. When switched outside Safe Mode they wait in a bar; **Restart into Safe Mode** asks once, then restarts into Safe Mode to apply them and comes back.
- Click a row's name to open its full card in Optimize, with **What it changes** and Undo.

## Notes on the switches

- **Game DVR:** turns Game DVR and background recording off. Game Mode and Game Bar stay independent.
- **HAGS:** hardware-accelerated GPU scheduling; needs a restart on most PCs.
- **Multiplane overlay (MPO):** turning it off can fix flicker or stutter on some displays, at the cost of a little power efficiency.
- **Fullscreen exclusive:** stops Windows' fullscreen optimizations and sends games to exclusive fullscreen when they ask for it.
- **Memory compression:** frees a little CPU by not compressing memory pages; costs some free RAM.
- **Services groups:** use the Services switches for Wi-Fi/Bluetooth/VPN/printing. They change the services' startup types to what AkariOS recommends and can be reverted from the same switch.
- **Defender off** disables real-time protection, Defender's services and drivers and its menu entries. Revert puts Defender's defaults back (or use the Windows Security choices in One-click / Guided first).

## Related pages

- [Optimize & tweaks](Optimize)
- [Startup, services & tasks](Startup-services-tasks)
- [Guided setup](Guided-setup)
- [Settings, recovery & undo](Settings-recovery)
