<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="CHANGELOG.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

</div>

# Changelog

## 3.2.1

- Windows Defender and SmartScreen are never held anymore: their cloud protection stays in "Block without asking" mode and after a crash
- If an update is cancelled or fails, Gimbo Wall starts again by itself in the notification area. It also checks for updates once a day, not only at start
- With prompts at the bottom of the screen, a new one goes on top of the stack: the card already open stays where it is, and a click does not hit the new one by mistake

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-15.svg" alt="15 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | When two starts of the protection meet, the second no longer clears one-time allows or adds a second log reader |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The full lockdown no longer cuts connections on the PC itself (127.0.0.1), such as to a local database |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Resetting settings or restoring a backup while protection is still starting no longer switches it off |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Reset settings" also ends a pause of notices and keeps the number of backups, so no older ones are deleted |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | If a shortcut is taken by another program after a reset, the previous one stays active and settings show the right one |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | "Allow again" on a foreign rule asks first, like every other allow |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Newer notices such as "Rules not saved" are sorted by importance instead of last |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | The floating widget shows the same color as the shield and taskbar: orange while starting or simulated, red when protection is off |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Store apps are not counted twice after an update and do not show up again under "New programs" |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Sorting by country places Store apps correctly |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | A download that stalls midway stops after 30 seconds with a message |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Notices the service refreshes are no longer lost |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstall runs the recovery through Gimbo Wall's task instead of running a script from the data folder as admin |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstall deletes the copies made for opening in the editor (GimboWall-Copies) |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | The build stops if the app itself failed to build, instead of making a setup without the app |

</details>

## 3.2.0

- Taskbar badge: while protection is off, a red dot sits on the Gimbo Wall icon, an orange one while starting or without admin rights. When everything is protected, the icon stays as it is
- Reset settings (Settings → System → Clean up): everything back to default, with a confirmation and a backup first. Rules, language, mode, Windows services and the backup folder stay

## 3.1.3

- Foreign allow rules: once you switch one off with "Disable rule", it stays off. When an update of the program creates it again, Gimbo Wall switches it off again right away and says so briefly, with "Allow again" to undo
- Foreign allow rules of Store apps (such as Microsoft Teams or Windows Terminal) are no longer reported as new after an update of the app. The notice shows the app's name instead of the long resource name
- "Apps" and "Uninstall a program" no longer show a comment for Gimbo Wall

## 3.1.2

- New icon without the small G: in the taskbar, Start menu, setup, windows and README. Windows reloads program icons once after the update so the old one does not linger

## 3.1.1

- Prompts: "Allow" and "Always allow" no longer turn grey for a moment every time you move the mouse onto them. The guard now only applies when a foreign window vanishes under a resting pointer or the buttons shift under the pointer
- Windows Defender no longer reports a "threat": Gimbo Wall no longer creates block rules for Defender's own programs (Defender took them for tampering). The default deny still holds them; existing rules go away the next time protection is switched on

## 3.1.0

- Updates are now signed: Gimbo Wall installs an update only when its checksum is signed with the Gimbo key. A hijacked GitHub account alone can no longer ship a fake update

## 3.0.3

- Nothing gets cut off any more: the quick presets in “Edit rule” wrap to a second line when room is short, the statistics cards wrap their title and description, and the widget shows the full network adapter name (very long names shortened with a tooltip)

## 3.0.2

- The details below the connections log close with ✕ again after reopening from the tray and no longer stay behind with an old entry

## 3.0.1

- Switching “Prompts too” in the tray during a running pause now shows in the main window right away (before, a pause until restart only showed it after a restart)

## 3.0.0

- New update notice in the style of the requests: coloured head with the logo, “v2.1.12 → v3.0.0 · date”, MB and percent while downloading, then the new features and “and 7 fixes”. Once the update is downloaded the head turns green
- Requests and notices slide in gently, and a thin bar at the bottom shows the time left: red when the request then blocks, otherwise in the accent colour
- “Always allow” turns green when all checks look harmless; when the advice is “Look closer” the button stays neutral
- Quiet mode: when pausing notices in the tray, “Prompts too” also holds the requests. New programs then stay blocked and wait in Notifications for your decision
- Rule list with a “New” filter: shows the rules of the last 7 days, newest first; one click undoes a decision
- Delete confirmations have a red head and a button that says what happens (“Remove”, “Delete”) instead of “OK”

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-7.svg" alt="7 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Paths show as written on disk instead of the way Windows reports them (such as “c:\users\…” in lower case) |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | When the process number is missing, the request no longer shows “PID 0” |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | When the program file is gone, the request and the block notice show a plain program icon instead of an empty tile |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The installed and the new version both carry a “v” |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | “What's new” sits in the window without a box of its own, like in the requests |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | In “Restore backup” the main button comes first, like in every other dialog |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Edit rule” no longer shows “Unknown location” when no connection is known yet |

</details>

## 2.1.12

- Requests and notices without a double frame: a single request is the whole window, with settings and the remaining time in its head. From two requests on, the bar with “Allow all” and “Block all” joins and the cards sit borderless one below the other, split by a line
- Search, copy path and open folder now sit at the end of the path row, so the head has room and “wants to be reachable from outside” no longer wraps
- The details of several requests line up the same way, and the window can also be moved by a request's head

## 2.1.11

- New look for requests and notices: a large program icon in a coloured head (red for inbound connections), below it every detail as a labelled list (target, service, location, signature, publisher, inbound, known, path), larger text and notices at full width
- Destinations always show the IP address next to the name, such as “one.one.one.one (1.1.1.1)”, on the home page, in the connection log, in the statistics and on the rule

## 2.1.10

- The changelog in the settings shows only the current version, all earlier ones sit folded under “Earlier versions”

## 2.1.9

- After switching off or quitting, protection takes hold much faster the next time: Gimbo Wall no longer removes rules that do not exist (each of those calls cost about 20 ms, six per program instead of two)
- If “Open file” in the connection log fails, a message appears instead of nothing

## 2.1.8

- “Internet connection lost” only appears when a second check 5 seconds later fails too, and each check address gets 5 instead of 2.5 seconds

## 2.1.7

- “What's new” in the settings shows only the 5 latest earlier versions, older ones can be expanded
- Tenth and eleventh security review: a swapped unsigned program loses its permission, and the click guard also covers the “Allow program?” dialog

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-7.svg" alt="7 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | When an allowed unsigned program in a folder any program can write to is swapped or suddenly signed, the permission is withdrawn and you are asked again |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs on a drive without its own letter (mounted as a folder) get a prompt instead of staying blocked without a word |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | When the service stops, a pass still running can no longer switch protection back on |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A prompt card that arrives just before the timeout gets at least a minute instead of being blocked after a few seconds |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Allow” in the “Allow program?” dialog is held back while a window of another program lies over it |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Copies for the editor and Explorer (log, portable update) go to their own folder under ProgramData that only admins can write to, so they can no longer be bent onto other files; each new copy replaces the old one |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The path of the last blocked program on the home page shows invisible reversing characters |

</details>

## 2.1.6

- Ninth security review, all findings fixed: “Allow” on a prompt card is held back while a foreign window lies over it
- “Open file” and the portable update work again with the protected data folder

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-17.svg" alt="17 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Allow” on a prompt card is held back while a window of another program lies over it and could paint over the name or signature |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | At most 20 prompt cards at once, further ones wait in the notifications |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A new prompt card no longer resets the countdown of the others, so expired prompts are blocked again |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A new prompt card no longer takes the keyboard, and Enter no longer confirms the “Allow program?” dialog |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Allow in the Traffic tab asks with the path, as everywhere else |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The rule list and the edit dialog show invisible reversing characters in the path, as the prompt card does |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The cap of 200 held programs counts only hold rules really laid and can no longer be filled for good |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A file planted under the data folder's name is moved aside instead of Gimbo Wall silently saving nothing |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The recovery script also restores the inbound setting and respects a Group Policy |
| <picture><img src="https://img.shields.io/badge/Setup-0EA5E9?style=flat-square" alt="Setup"></picture> | Uninstalling shortly after a crash restores the firewall profiles and the Windows notice |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Many block entries no longer push out an unread security warning, read and routine entries go first |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Open file” works again: the editor gets a copy, since it may not read the protected data folder |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The portable update puts the checked ZIP file in Downloads and shows it there |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | “Open” for the default backup folder shows the restore list instead of an Explorer whose “Continue” would have opened the folder to every program |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | A custom backup folder that is a junction or lies inside one is refused |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | Automatic backups keep running after the clock was set ahead |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | Backup times use a colon in every Windows region |

</details>

## 2.1.5

- Eighth security review, all findings fixed: programs without admin rights can no longer open the data folder and so can no longer delete rules through it
- The note on “Windows Update” now says openly that any program can send and receive data through it

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-11.svg" alt="11 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A restore can only switch Windows Update and Microsoft account off, never on, and the allowances follow at once |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Switching twice in quick succession no longer leaves the Windows Update allowance open while the switch shows “off” |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If another tool deletes the Windows Update allowance, the self-check puts it back within 5 minutes |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A program copying itself under thousands of new names can no longer flood the Windows Firewall with rules; open prompts are cleaned up at the next enable |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Programs on network shares are now asked about and logged instead of blocked silently |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An allow for a signed program on a USB stick or memory card no longer covers a forged copy of the same size |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | IPv6 addresses in the rule list show their country and flag again |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | After a crash the recovery task also restores Windows’ blocked-features notice and the firewall profiles |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | If Windows refuses the autostart task you get a message; if it goes missing later, Gimbo Wall creates it again at start |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The widget no longer crashes Gimbo Wall when it is closed with Alt+F4 and opened again |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Switching Windows Update from the tray no longer wipes a backup folder typed but not yet applied |

</details>

## 2.1.4

- Windows Update now really downloads: Windows Update and BITS connect in the name of the signed-in user, so the 2.1.3 allowance never matched. The switch now lets all Windows services reach the web (ports 80 and 443)
- The Windows Update switch on the home page now sits next to the protection switch as its own tile with an icon

## 2.1.3

- Windows Update works again while Gimbo Wall protects. A new switch for it sits on the home page, in the tray menu and in the settings (group “Windows services”)
- Windows certificate checks and internet detection are always allowed, Microsoft account and app notifications by switch. Each of these allowances only applies to its own Windows service

## 2.1.2

- While Gimbo Wall protects, Windows no longer shows its own “Windows Defender Firewall has blocked some features of this app” dialog; afterwards it is back as before

## 2.1.1

- Sixth and seventh security review, every finding is fixed
- Protection stays on across restart, crash and handover to the service, and a failed enable is retried
- Cleanup no longer removes rules for WebView2, Defender or unplugged drives

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-54.svg" alt="54 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A data folder created beforehand and held open by another program is not used; Gimbo Wall starts only after Windows restarts |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow” is no longer lost when the program reconnects right at the click |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A lost allow is applied again after 30 seconds |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | At shutdown the service hands protection over instead of switching it off; every boot starts protected |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | When the app crashes it hands over to a running service instead of opening the PC |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If enabling fails at boot Gimbo Wall tries again; the service waits for Windows Firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A firewall setting changed from outside is restored within 30 seconds instead of 5 minutes |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | An allow for “System” only covers the local network, so other programs cannot ride on it |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Longer tag in rule names, so no program can delete another program's allow on purpose |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs with “core” in their name no longer keep a block after switching off |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Your original firewall profiles are restored correctly after a handover too |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a crash Windows auditing no longer stays on for good |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A reused process ID no longer blocks an allowed Store app |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Programs that only talk to this PC are no longer prompted |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | File names can no longer fake lines or reversed text on the prompt card |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The recovery task no longer opens the PC while the service or app runs |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A timed allow no longer becomes permanent through “Edit”, and the dialog no longer overwrites newer decisions |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Allow” in notifications and toasts asks first and shows the full path |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Turn protection on” in notifications only reports real success |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | Rules for WebView2 and Defender are no longer removed after an update |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | A swapped USB disk or a link to an unplugged drive no longer counts as “Program missing” |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | The missing-drive hint only counts drives that are really missing |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | “Last cleanup” shows the rules really removed, and two cleanup runs no longer overlap |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Cleanup backups have their own slots and no longer push out the copy taken before “Delete all rules” |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | The backup before the automatic cleanup no longer freezes the window |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A custom sound is kept as a copy in the protected data folder (WAV or MP3 up to 2 MB) |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The widget stays visible after a monitor change and shows no old curves while muted |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Statistics: one number format and no repeated recounting on a language change |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | IPv6 countries are fetched again after a failed download |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | After “Update now” no icon is left in the notification area |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The changelog in Settings starts collapsed |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | An update from an old custom install folder points the service at the new files |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A crafted backup can no longer pass as your own or restore other data than the checked data |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A custom backup folder must be protected from normal programs, otherwise Gimbo Wall uses the default folder |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Restoring no longer switches startup off |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Snapshots before a restore no longer push out the one taken before “Delete all rules” |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A failed rule restore shows the error instead of success |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A slow backup to a network folder no longer holds up answering prompts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Clicking the text of a notice no longer crashes the app |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Allow” in the connection log asks first and shows the path |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | When the pointer enters a prompt, “Allow” waits a moment, so a vanishing window cannot redirect the click |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Many automatic blocks at once open at most 3 notice windows |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Delete all rules” has a Cancel button again |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Holding the space bar switches only one rule |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Timed allows that end after tomorrow show the date |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Allow anyway” on the start page always acts on the program shown |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The service hands over only at shutdown; uninstalling or stopping it restores the firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | An old file with the original profiles is no longer applied by mistake |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a restart Gimbo Wall takes over a block still in place, so self-protection stays on |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Services updated by the setup also wait for the Windows Firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Allows are repaired only in the blocked direction, not rewritten every 30 seconds |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow once” survives a second copy of the program |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Blocking an app no longer ends another app's WebView2 helpers with a similar name |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Log, statistics and warnings show file names and paths filtered; Shift plus a letter is no longer a hotkey; countries are no longer guessed from files with the same name |

</details>

## 2.1.0

- Cleanup: remove rules of programs that no longer exist with one click, with a “Program missing” filter in the rule list and optionally every day, always with a backup first
- New “Clean up” group under Settings → System: also notifications about removed programs, clearing the connection log and deleting all rules in one place
- Fifth security review, every finding is fixed
- Programs without admin rights can no longer gain admin rights through setup, the data folder or PowerShell, and the prompt card can no longer be fooled with forged names

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-29.svg" alt="29 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Setup always installs to Program Files; from a folder of your choice Gimbo Wall no longer started after the update |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Launching after setup no longer goes through file associations any program can change |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstalling no longer loads PowerShell modules from your Documents folder |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Another program can no longer block uninstalling by posing as a running Gimbo Wall |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A data folder another account created beforehand is moved aside instead of taken over, so no script runs from it as SYSTEM |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The recovery script is only set up in a properly locked data folder and calls netsh and auditpol by full path |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The service only starts from a folder normal users cannot change |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | At logon Gimbo Wall takes over at once, even while the service is checking every program |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Service notices follow a language change without a restart |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Service notifications are no longer lost when the app saves at the same moment |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Firewall profiles you had switched off stay off after shutdown or an update |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall only uses Windows' own modules for PowerShell |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | An allow for “System” (file sharing, e.g. to a NAS) works again |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ineffective allows for svchost from old backups are removed instead of showing as “allowed” |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow once” for a second copy of a program no longer cuts off the first |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | When Gimbo Wall takes over from the service, rules the service withdrew meanwhile stay withdrawn |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Windows programs no longer count as unsigned when the catalog service is not ready yet at boot |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A rule's country only comes from this program's own connections, not from one with the same file name |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Program names from file details can no longer put extra lines, reversed text or huge names on the card |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Invisible direction characters in a path are shown |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Long server names wrap instead of being cut, so the end with the real domain stays visible |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Target already reached by other programs” is a neutral hint instead of a green check |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Allow anyway” on the start page shows the program's full path |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The rule list no longer re-reads the log on every keystroke |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Many or large files in the backup folder no longer freeze Settings and the restore dialog |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | A profiler variable no longer makes Gimbo Wall refuse to start, which only switched protection off |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | Releases only come from main, actions and Inno Setup are pinned to fixed versions |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | The release notes say the portable version belongs in a protected folder |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | Privacy and README mention reverse DNS in log and statistics and what uninstalling resets |

</details>

## 2.0.3

- Fourth security review, every finding is fixed
- Programs without admin rights can no longer make the service hand over, inject code or swap allowed programs unnoticed
- With admin rights the portable version only starts from a protected folder such as C:\Program Files
- “Quick block” asks first, graphs and lists run more calmly

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-30.svg" alt="30 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A Gimbo Wall started without admin rights no longer makes the service give up protection |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | Environment variables can no longer load foreign code into Gimbo Wall running with admin rights |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | With admin rights Gimbo Wall only starts from a protected folder, so nobody can swap its files |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | If the data folder is redirected to another folder, Gimbo Wall does not start and sets up no recovery script |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A program with a faked parent process no longer gets an allow for Edge |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Allow once” also ends when Gimbo Wall cannot watch the program |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | If another copy of the same program starts during “Allow once”, Gimbo Wall asks about it |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A crafted backup can no longer allow svchost or System |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Git helpers such as ssh and curl are only allowed along with Git when Git is under Program Files |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The service no longer turns off profiles you have turned on meanwhile when it shuts down |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Profiles under a Group Policy are no longer turned off locally when switching off |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Allows for Store apps only apply to their computed identity, not to an entry in the user's registry |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An allowed program can no longer be swapped unnoticed, even when size and date stay the same |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The signature check of allowed programs also runs when only the service protects |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Programs with “GimboWall” in their path are no longer exempt from the signature check |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Gimbo Wall no longer deletes a folder at startup that another program could redirect |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Allow rules that existed before Gimbo Wall and allow any program or a user folder are reported once |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The engine lock is also protected correctly under the Windows policy “owner = creator” |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | “Quick block” asks first, and the rows no longer jump away under the mouse |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | The traffic list is only refreshed once a second, clicks are no longer lost |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | The peak value names the chosen time window instead of always 60 seconds |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | The traffic graphs no longer redraw everything all the time while sliding |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | The widget no longer shows curves and peaks during killswitch or offline |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The window stays reachable after a resolution change, remote session or unplugged monitor |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | After a theme switch the tab icons have the right color |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The times of notifications are refreshed when opened |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Without internet Gimbo Wall no longer starts name lookups |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A country data update no longer makes the connection list hang |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Notices from the service appear in your language |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The status line says when the Gimbo Wall service protects the PC |

</details>

## 2.0.2

- Third security review, every finding is fixed
- Programs without admin rights can no longer allow themselves as a WebView2 helper, block protection or gain admin rights through Gimbo Wall
- After a Windows Firewall reset the PC stays online

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-20.svg" alt="20 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A program posing as a WebView2 helper no longer gets another app's allow |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a Windows Firewall reset the self-check also restores DNS, DHCP and its own rules instead of leaving the PC offline |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A program without admin rights can no longer block protection from taking over |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The service only steps aside for the real Gimbo Wall, not for a file with the same name |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The recovery script can no longer be fooled by a taken name |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Open file and show in folder no longer start another program with admin rights |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Securing the data folder can no longer be redirected to another folder |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A decision for Git no longer overwrites your own rules for Git's curl, ssh and helpers |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Switching off also turns firewall profiles off again that were off before |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An allow no longer goes to another program that has taken over the process number meanwhile |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Allow once no longer cuts off the first copy of a program when a second one starts |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Programs with “GimboWall” in their path are asked about and logged like any other |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Quitting during “Clear all” or “Restore” waits until all old rules are removed |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Clear all” and “Restore” wait for a running mode switch instead of silently doing nothing |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Foreign backups in a custom folder no longer prevent your own automatic backups |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The update check no longer makes the window hang briefly |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The update notice never shows the setup paragraph instead of what's new |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Notifications keep their latest time after a restart |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Sleeping network drives no longer delay prompts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The “All time” statistics no longer stay empty after a wrongly set clock |

</details>

## 2.0.1

- Second security review, every finding is fixed
- A timed-out prompt can no longer turn an allow into a block
- Bulk rule changes run in the background, backups from foreign folders are visible again

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-25.svg" alt="25 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A timed-out prompt no longer overrides an allow given elsewhere meanwhile, or a mode change |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | The installed and the portable copy no longer run side by side; a look-alike without admin rights still cannot stop the start |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | An instance name taken first as another object type no longer crashes Gimbo Wall at start |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow anyway” on the start page no longer opens up all Windows services at once |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | On exit, protection is only handed to the service when it is really running |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A temporary allow switched to block in the dialog no longer expires and lifts the block |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Clear all rules” saves only once and keeps one-time allows |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Mode switch, clearing and restoring run in the background, the window no longer freezes |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The context menu always acts on the clicked rule, even if the list changes meanwhile |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A double-click on the switch no longer toggles twice and opens no dialog |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Backups in a custom folder that were not made on this PC are listed again, marked as foreign and never preselected |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A backup swapped while the dialog is open is no longer applied |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | If restored settings cannot be saved, a warning appears instead of a success message |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A restored text size and widget options apply at once |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Ctrl+C, Ctrl+F, Home and End only act on the Firewall tab |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The global hotkey field captures every combination without triggering app shortcuts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The country filter no longer stays active invisibly after the search bar closes |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The warning about a firewall setting that was not restored also appears at once on a minimized start |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Five country flags are drawn correctly (Honduras, Nicaragua, El Salvador, Puerto Rico, New Zealand) |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | After a language switch the day headers in the connection log are correct |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Notifications are no longer rewritten on every retry |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | The “Most active apps” list honestly says it counts disk activity too, and also measures protected programs |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | The graph keeps moving when the network is gone |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | A hotel Wi-Fi login page no longer counts as “online” |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | Programs on network shares are no longer checked every 30 seconds |

</details>

## 2.0.0

- Security review of the whole program, every finding is fixed
- Programs without admin rights can no longer stop Gimbo Wall from starting, fool the service or plant backups
- The tray now shows protection exactly like the main window, also when Windows does not enforce the block
- New notification when rules could not be saved

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-27.svg" alt="27 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | A program without admin rights could stop Gimbo Wall from starting by taking its instance name first |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs with "&" or "'" in their path stayed silently blocked after "Always allow" because the path was read wrongly |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray menu and icon showed "Protection active" even when Windows did not enforce the block (e.g. by Group Policy) |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The switch in the tray menu bypassed the main window's checks: no warning on errors, wrong state while the service protects |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | "Always allow all" also allowed a second card that was off screen |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | The big server name on the prompt card is only shown when it really belongs to the IP; a foreign server could call itself e.g. "update.microsoft.com" |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A faked WebView2 start parameter could unlock an explicitly blocked Edge |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Closing the app while the service runs left the PC unprotected for up to 5 seconds |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A foreign program could make the service believe the app was running, so it did not protect |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | The autostart fallback put its task file into the writable temp folder; now it uses the protected data folder |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Planted backups in a custom backup folder no longer show in the list and no longer push out real ones |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | When rules could not be saved, the change was silently lost at the next start; now there is a notification |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Removing a rule uses its original path so the Windows rule reliably goes with it |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Allow" in the connection log also appeared for inbound connections, where it did nothing |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Clicking a ranking in the statistics dropped period and filter and showed thousands of entries |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Store apps lost "Last active" and their 7-day activity after every update |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The statistics kept recalculating every 5 seconds in the tray; the connection search stuttered with a large log |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The connection log reloads when reopened on the next day |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The rule dialog sometimes read the whole log in the foreground when opening |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The 7-day chart in the rule dialog promised a click that did nothing; its tooltip showed stale numbers |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Dates now follow Gimbo Wall's language everywhere instead of the Windows region |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Leftover temp files in the data folder are cleaned up at start again |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | The history after a start counted allowed connections as "last blocked" |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Failed server name lookups stayed empty until restart, many lookups at once timed out |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A Windows "Filtering Platform Connection" audit you turned on yourself was always turned off on exit |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | The prompt sound could be garbled because its memory was released too early |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | About 1,000 lines of dead or duplicate code removed, including leftovers of CyberWall and the Spanish interface |

</details>

## 1.4.2

- New "Program update" group under Settings → System: installed version, time of the last check, "Check Now" and, when an update is out, "Update now" with what's new
- The changelog is built in: what's new and the fixes of every version right in the settings, even offline
- Light theme toned down: no pure white anymore, firmer edges, darker secondary text and richer badges

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-2.svg" alt="2 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The diamond icon under About and the "Website" entry in the More menu and the tray still led to the list of all Gimbo apps; removed |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | In the light theme the caption of the selected theme tile was almost white and so invisible, and so was the border of the other tiles |

</details>

## 1.4.0

- Text size with a slider from 100 to 150 % in steps of 5
- Tidier tray menu: switch the mode directly, today's numbers in the header, count of new notifications; the three page entries are gone
- The home page shows today's numbers and the last blocked connection with "Allow anyway"
- Edit rule shows the activity of the last 7 days and the last destination, and jumps to all connections of the program
- The prompt shows whether programs of the same publisher are already allowed and how many other programs already reached the destination
- Clickable statistics: a bar in the timeline shows the connections of that hour or day, a row in the rankings the connections of that program or destination
- Empty pages explain what will appear there; a filter without matches offers "Reset filter"
- Light theme with better contrast

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-8.svg" alt="8 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | For inbound connections the detail panel showed the caller under "Destination" and the own port under "From"; now "Remote side" and "To port 443 (HTTPS)" |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | In the light theme the allowed count in mint green was hard to read |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | The track behind the percentage bars was invisible in every theme |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Buttons in the connection detail panel were barely visible in the light theme |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Gray text in the light theme had too little contrast |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray menu still showed the technical "WFP" badge |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | English statistics headings mixed sentence case and title case |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | "1 entries" instead of "1 entry" |

</details>

## 1.3.0

- Ten new sounds for prompts: marimba, kalimba, crystal, electric piano, harp, rise, bubble, sonar, little bell, knock
- Adjustable text size (100 to 150 %) for every window, menu and prompt; the smallest text is larger
- Connections with a detail panel: who decided, destination with host name and service, protocol, local port, signature and attempts today; list grouped by day, filters for direction and period
- Statistics with a timeline per hour or day, top services and destinations, most blocked and new programs
- The connection log keeps 30 days (at most 20 MB) and also stores the protocol, the local port and who decided
- Clearer rule list: large name with publisher and path below, new column "Last active"
- Right-click menus tidied up and consistent: allow or block, allow for a while, show connections, open rule, filters, look up address; Enter edits, Del removes
- Edit rule shows details: created, publisher, version, allowed until and what applies afterwards
- The prompt shows the host name as the destination
- Title bar without technical badge, footer with protection status and rule count; the "More" menu only has help, updates, about and exit

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-12.svg" alt="12 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | A right-click in the connection log opened the rule menu, and its commands acted on the rule selected on the Firewall page |
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | The log menu acted on the previously selected row instead of the one clicked |
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | IPv6 addresses were stored without brackets, so the port could not be split off reliably |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | "30 days" and "All" usually covered only a few days because the log was cut after 4000 entries |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | "Reset" on the statistics page silently cleared the whole connection log; clearing is now only on Connections |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Statistics read and counted the log every 5 seconds on the UI thread; now only when there are new entries, in the background |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Spanish leftover "ev." after the numbers |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Changing a rule lost its creation date, version and publisher |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Block" on the traffic page blocked without asking and also showed for programs that were already blocked |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Any text could be pasted into the shortcut fields through the right-click menu |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The "More" menu repeated entries that already exist as tabs or buttons, with "…" but no window behind them |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Tray: "Help" inside "Help", and names that differed from the tabs |

</details>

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
- Deep audit of the whole program: firewall service, rules, prompts, backups, update and installer, every finding fixed (list below)

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-50.svg" alt="50 bug fixes – Show list"></picture></summary>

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
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A prompt for svchost.exe blocked the Windows service host entirely: DNS, DHCP and time sync failed for every program and a Remote Desktop session dropped. The service host is never blocked wholesale anymore |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The app and the service could both believe they controlled the firewall, and allowed rules got lost |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | With Windows Firewall itself turned off or overridden by Group Policy, Gimbo Wall still showed “Protected”; it now turns it back on or warns |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After sleep, the emergency recovery could remove every block while protection was running |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Handing over between the app and the service left the PC open for a moment, and if the app gave up after a minute nobody protected it |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After turning protection off and on, held programs were no longer blocked while their prompt was open |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A program named like a Defender file inside any folder called “Windows Defender” was allowed without a prompt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs on a second volume (such as volume 10 instead of 1) or a freshly plugged USB stick got the wrong path |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Accepted inbound connections were asked about as outbound, so allowing opened the wrong direction |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A blocked Store app also cut the connections of another program with the same file name |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Allow temporarily” on a blocked rule deleted the block when it ran out; the block now comes back |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Saving the edit dialog made a time-limited allow permanent and turned a direction that should ask on first use into a silent block |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | After closing the app, the service could save an outdated rule list and wipe the rules of the whole session |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The mode selector showed “Ask” after every start, so turning protection off and on silently lifted lockdown |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Space paused the chart instead of toggling switches and rules |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | After every refresh the selection jumped to the first row, so Ctrl+C copied the wrong path |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Settings froze when opening, and restoring a backup froze the window for a few seconds |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The update button stayed dark in the light theme, the PID column sorted as text, and a one-letter search kept the old filter |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | “None”, “Offline”, “Unknown” and “apps” were still English in the German interface |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | When a program allowed during the running session was later swapped, its allow stayed in place |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Right after a decision, a second prompt appeared for the same program |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Ask again” showed the prompt even in lockdown or with protection off |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | The prompt said “Looks fine” before everything was checked, and checking the signature of large programs made the window stutter |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Cards still changed height after the click guard, sliding buttons under the pointer |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | An unknown theme from a backup made Gimbo Wall crash on every start |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A backup could sneak in a network path by a detour and silently set protection to “Off” |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Restoring a backup with only settings deleted all rules |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A file locked for a moment (antivirus, backup tool) counted as corrupt and was overwritten with defaults |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | The portable version silently installed a second copy under Program Files when updating; it now downloads the ZIP |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Updates were downloaded to a folder any program can change and never deleted; they now go to the protected data folder and old ones are removed |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Links opened the browser with administrator rights |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | The autostart check missed the folder owner and parent folders others could rename |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | install.ps1 set up the SYSTEM service even from a writable folder and reported success when it failed |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Every update turned autostart and the desktop icon back on and left a running service stopped |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Uninstalling with the service running aborted, and after a crash a Windows audit setting stayed on |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Installed apps showed the version in the name; it is now only in the details, like the other Gimbo apps |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall allowed any “GimboWall*.exe” file in its folder, not just itself |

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
