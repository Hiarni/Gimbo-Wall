<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="CHANGELOG.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

</div>

# Changelog

## 1.2.0

- Six prompt sounds to choose from (chime, two-tone, drop, glass, double beep, soft) or a file of your own, with preview
- Prompt timeout from 30 seconds to 1 hour, or no limit
- “Ask again”: a prompt closed without a decision comes back after 5, 15, 30 or 60 minutes, even if the program does not try again
- Prompt with decision help: a check box shows signature, reachability from outside, destination and path, followed by the verdict “Nothing unusual” or “Take a closer look before you allow”
- On-screen alerts and the update window in the same card style as the prompt
- Home page with a large status line: “Protected” with the number of allowed and blocked programs
- Looks like the other Gimbo apps: settings in tabs (general, prompts, alerts, system, backups), grey icons, indigo accent like the app icon
- “More Gimbo apps” removed (tray menu, About page, setting)
- Tray menu tidied up: settings and help now sit together at the bottom

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-13.svg" alt="13 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Autostart could not be turned on for the installed Gimbo Wall (“Autostart not possible”), and 1.1.0 removed an existing autostart task: the protection of the program folder was misread |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Allow temporarily” on a permanently allowed rule turned it into one that ran out and was then deleted; the entry now only appears on blocked or already time-limited rules |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Windows programs such as ping or notepad were trusted only because of their folder; Gimbo Wall now checks their real signature in the Windows catalog and shows the publisher |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Long program paths on the prompt cut off the program name itself, the path now wraps |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The description in the Notifications header was cut off in German |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Direction, PID and country in the connection list were cut off (“Outbou…”) |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | In a small window the entry count of the connection log disappeared, the search box now gives way |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Setting titles (such as “Widget shortcut”) were cut off in a small window, they now wrap |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The “apps · IPs” line in the statistics and the first-connection alert were cut off |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Help and FAQ always opened the English page, now the one in the interface language; “Changelog” shows the whole history instead of only the newest release |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | With the Windows service running, the home page showed “Protection off” with a green dot; it now shows “Protected” with “Controlled by the service” |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The footer always said “Admin privileges active”, even without admin privileges |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Statistics showed “Outbound (Outbound)”; it now simply reads “Outbound” and “Inbound” |

</details>

## 1.1.0

- German UI: German and English to choose from (instead of English and Spanish), on German Windows Gimbo Wall starts in German
- Security review of the whole code base, every finding fixed (list below)
- Data folder `%ProgramData%\GimboWall` locked down: only administrators and the system may change anything in it
- "Signed" and "Microsoft" in prompts only after a real Windows signature check
- Error log `error.log` in the data folder; if the app crashes, it releases the firewall right away
- "Allow" only opens the direction of the request: the prompt shows whether a program waits for connections from outside (with ports and examples), and "Also make reachable from outside" is a checkbox of its own. If a request from outside comes later, Gimbo Wall asks instead of blocking silently
- Allow for a while from the rule list: 15 minutes, 1 hour or until midnight, then the program asks again
- Self-check every 5 minutes: restores a firewall changed from outside and reports new allow rules of other programs (with a "Disable rule" button)
- If an allowed program changes its publisher or loses its signature, Gimbo Wall withdraws the permission and tells you

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-27.svg" alt="27 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Switching on and off at the same time (for example closing during startup) could leave the PC blocked without recovery |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Blocked programs are blocked again after protection is switched back on |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If "block outbound" failed, Gimbo Wall still reported protection as active |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The switch in the window and the tray flips back when enabling fails |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | System tools (netsh, schtasks, PowerShell, auditpol) are started by their full path |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | DNS, time sync and DHCP were open to every program (a way to send data out), now only for the Windows services |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The embedded browser runtime WebView2 was always allowed, now only when an allowed app uses it, and outbound only |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A fake "WindowsApps" folder could inherit a Store app's allow rule, smartscreen.exe matched anywhere |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Simultaneous rule changes could overwrite each other, deleted rules came back |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Connections being set up were misread (wrong TCP state) |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Quick block could hit the wrong program after a process restarted |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "Allow once" stayed for good, now it ends with the program |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A newly appearing window could catch a click on "Allow": the buttons react after 0.8 s, "Allow all" covers visible cards only |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Two prompt windows could be open at once, decisions ran in parallel |
| <picture><img src="https://img.shields.io/badge/Data-14B8A6?style=flat-square" alt="Data"></picture> | Files were saved through a fixed temp name another user could create first; write errors went unnoticed |
| <picture><img src="https://img.shields.io/badge/Data-14B8A6?style=flat-square" alt="Data"></picture> | Broken settings, rules or notifications were silently overwritten, a ".corrupt-…" copy is now kept |
| <picture><img src="https://img.shields.io/badge/Backup-10B981?style=flat-square" alt="Backup"></picture> | Restore and clear went ahead even when the safety backup before them failed |
| <picture><img src="https://img.shields.io/badge/Backup-10B981?style=flat-square" alt="Backup"></picture> | Restoring a backup could switch protection off or set network paths for the sound and backup folder |
| <picture><img src="https://img.shields.io/badge/Backup-10B981?style=flat-square" alt="Backup"></picture> | Old backups were pruned by name instead of date and could delete the one just created |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The verified update file could be swapped between the check and the launch |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | The right-click menu in the log was always Spanish |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | The update notice showed the German bullets in English |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Settings → General showed parts in English when the UI and the saved language differed |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | The uninstaller now also removes the optional service |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | Autostart with admin rights from a folder any program may write to is refused (existing tasks are removed) |
| <picture><img src="https://img.shields.io/badge/Minor-64748B?style=flat-square" alt="Minor"></picture> | The country table is downloaded with a size limit, a failed load no longer sticks until restart |
| <picture><img src="https://img.shields.io/badge/Minor-64748B?style=flat-square" alt="Minor"></picture> | Timestamps in the block log depended on the Windows language settings |

</details>

## 1.0.0

- Gimbo Wall is now part of the Gimbo family: fork of CyberWall 2.5.5 (CyberGems, GPL-3.0), UI and features carried over unchanged
- New name everywhere: program, windows, tray, installer, service, Windows Firewall rules (`GimboWall-…`) and scheduled tasks
- New icon and logo in the Gimbo style (wall on indigo), new installer artwork
- Updates come from GitHub `Hiarni/Gimbo-Wall` (setup and portable ZIP, verified with SHA-256)
- "About" and the tray menu show the other Gimbo apps instead of the CyberGems apps; the donate button (it led to CyberGems) is gone
- Own data folder `%ProgramData%\GimboWall`, backups are now named `.gwbackup`
- Setup in German and English, with its own app ID (does not interfere with a CyberWall installation)
