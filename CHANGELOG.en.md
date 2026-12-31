<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="CHANGELOG.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

</div>

# Changelog

## 3.5.1

- Small display faults fixed: live speed in the rule list, notification symbols, tray menu

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-3.svg" alt="3 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The live speed of an app shows download and upload on two lines, the second value is no longer cut off |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | "Firewall protection restored", "Autostart turned off" and "Rules not saved" have a symbol instead of an empty box |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray menu is a little wider, status and shortcut can be read in full |

</details>

## 3.5.0

- New “Warm” theme: a light background in linen and brown for all windows, prompts and alerts, selectable in the settings

## 3.4.1

- “Inactive” in the rule list works reliably, even with very many connections and after days without the PC
- Traffic and statistics count more precisely: slow traffic, programs that run briefly and programs without a log entry are included

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-9.svg" alt="9 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Inactive” appears after 30 days even when a very large number of connections is logged |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Inactive” stays visible when the PC was off for a few days, and waits when recordings are missing |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Very slow traffic counts in the total per program too |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Programs that run only briefly appear with their data volume |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Programs that transfer data but are not in the log (such as a VPN) can be chosen in the program list |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Damaged data volume files are deleted after 30 days like all others |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | The alert on large uploads no longer appears twice after a crash |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | A large upload just before midnight is reported too |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | A clock that jumps far ahead by mistake no longer costs the log and the data volumes |

</details>

## 3.4.0

- Statistics show how much data each program moves: ranking, timeline and total for the last 30 days
- Statistics compare with the period before, can show a single program, and countries and services lead to their connections
- Rule list: "Inactive" shows allowed programs not seen online for 30 days (from 30 days after the update)
- Optional alert when a program uploads a lot in one day

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-39.svg" alt="39 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Turning protection off restores the earlier Windows Firewall state even if it was not ready at the start |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Your own block of SmartScreen survives the self-check |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A signature only counts if the PC trusts its certificate, not just the user account |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "Allow" from the notifications or the rule list no longer makes a time-limited inbound allow permanent |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Blocks apply at once, even during a sync or next to a waiting one-time allow; withdrawn allows do not come back |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A rules file held for a moment is no longer overwritten with an older state, and switched-off foreign rules stay remembered |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Cleanup no longer removes rules while a different disk has the drive letter |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | One-time allowed programs of a Store app no longer block each other; WebView2 also works with spaces in the program name |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A double click on the flag filters by country; clearing the country filter shows all rules again |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "New" and "Program missing" no longer combine into an empty list, and the live display counts every program of a rule |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Programs on drives unlocked later get their name and icon without a restart |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Blocked connections to the PC itself no longer prompt |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Several tall prompts no longer freeze the app, and on small screens the lowest one can be reached in full too |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Warnings such as "publisher changed" stay next to a prompt, and the newest notice is always visible |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Clicking "Allow" too early no longer closes the notice |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Program updates made while Gimbo Wall is closed are noticed for newly allowed programs too, and reported once |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | "Paused until" names the weekday, and "x hours ago" is right after a clock change too |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Other accounts on the same PC can no longer read the copy of the log |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | An arrow in the column header shows the sort order; Ctrl+C copies the whole entry |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | A closed detail panel no longer opens by itself |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | A failed download of the IPv6 country list is retried at the next start |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Download and upload per program are correct: downloads were missing before, and writing to disk counted as upload |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | File shares, such as copying to a NAS, and Windows network services have their own "System" row |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Traffic to the PC's own network address no longer counts |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | A paused chart keeps its scale and adapter, and a clock set back no longer freezes the display |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | The selected row stays reachable by keyboard although the list refreshes every second |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Invisible characters that disguise files are shown in program names |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | A double click on the widget switches the view exactly once; the throughput window closes on the second click |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | The middle line of the timeline has the right value, empty tooltips are gone |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | "Blocked" is labeled honestly now: "No permission or blocked" instead of "Threats & rules" |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | The mouse wheel no longer changes drop-downs while scrolling |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | Autostart reports problems and is no longer lost when the app runs under another administrator account |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | The shortcut box also takes the current shortcut instead of running it |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A restored allow that ran out no longer opens the program for a moment, and the saved mode also applies when restoring during startup |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray icon comes back after Explorer restarts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A maximized window opens on the screen it was last on |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The search never filters by a single character, and matches take the new color after a theme change |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Copied" appears only when it worked; Esc also closes notices that only have "OK" |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Data sizes use a decimal point in English, and key names are German throughout in the German interface |

</details>

## 3.3.2

- "Allow" and "Block" in the notifications apply only to the direction that asked
- Blocks and allows of Store apps apply to the whole app, also after updates
- Blocks are no longer lost when something else works on the rule at the same time
- Using the keyboard: a frame shows what is selected

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-35.svg" alt="35 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The self-check also notices when something opens inbound connections in the Windows Firewall, and restores protection |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The monitoring of blocked connections restarts by itself after a failure; a recovery task that was switched off is set up again |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Turning protection on clears Gimbo Wall's own Windows rules that have no entry or no program any more |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Encrypted DNS also works with the Windows Update switch off |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Blocking, allowing, restricting and removing apply to the whole Store app, also after an update |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A block stays in place even if an allow expires, the publisher is checked or WebView2 is allowed at the same moment |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "Allow once" also holds when the program has just restarted itself |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An unchanged program keeps its allow when its certificate expires |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Decisions made while a virus scanner holds the rules file at start are kept |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The window no longer freezes while many rules are cleaned up or restored, and prompts keep coming |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Programs on mapped network drives are no longer monitored, so a sleeping NAS stays asleep |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | The prompt always names the program that is there now, not an earlier one with the same file name |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Prompts appear at once even after the clock was set back, and stay on their screen when they grow |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Your own MP3 sound no longer stays silent when Windows has no Media Player: the built-in tone plays instead |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | "Allow" and "Block" apply only to the direction that asked: an incoming request no longer opens the way to the internet |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | An open incoming request no longer disappears unseen when the program is already allowed outbound |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Notices about protection and publisher show a shield with "ACTIVE" or "WARNING" instead of "ONLINE" or "OFFLINE" |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Store apps no longer cause false "program changed" notices, and their allow rule is reported as "Store app" |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | If the notifications file is held, neither notifications nor read marks are lost |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | New notifications count as unread while the page is open, and "Later" no longer reports what is already decided |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Searching a large log no longer stutters, and a line torn by a crash no longer slows things down |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Country names also appear when the first start was offline |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | "Average" shows download and upload with the time window, "Active programs" counts past 12 |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | The session total no longer counts a program twice |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | The widget shows its tooltips and no longer shows green while offline |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | With the keyboard a frame shows what is selected; notice position and statistics lists work without a mouse |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | Tab leaves the shortcut boxes and the rule list again |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Turning protection off during a restore no longer turns it back on by itself |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | An older backup no longer lifts the block of an updated Store app; mode and swapped shortcuts are restored correctly |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A click on the title bar no longer shrinks the maximized window, and it stays under the pointer while dragging |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A click on the tray icon works at once also next to maximized windows and brings the window over from another desktop |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A click on the program icon is no longer lost while Gimbo Wall is starting or closing |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The window shows at logon even if the settings file is held, when "Start minimized" is off |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | An update waits until Gimbo Wall has fully closed instead of stopping silently |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | An update found through the bell also shows in Settings and About; autostart stays on after moving to a new portable version |

</details>

## 3.3.1

- Every country shows its real flag (from flag-icons), unknown codes a neutral tile
- Rules of Store apps, WebView2 and Defender follow their updates, allows of system apps apply only to their package
- If a virus scanner holds rules.json or settings.json at start, neither rules nor settings are lost
- Offline network drives and backup folders no longer freeze the window

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-47.svg" alt="47 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a crash while turning on, the PC no longer stays offline while protection shows as off |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The emergency task no longer keeps running, is recreated when missing and no longer overwrites your own firewall profiles |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | When switching between app and service, allowed programs stay online, and open prompts and the latest profiles are kept |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Turning off and quitting no longer freeze the window or wait for a running emergency task, the status shows "off" at once |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Quitting while protection turns on or takes over from the service leaves no orphaned block, and protection starts again next time |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The self-check restores deleted or disabled core rules (DNS, DHCP, time, loopback), its own allow and Windows auditing |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A hanging netsh, PowerShell or auditpol call no longer stalls the firewall |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | After an update of a Store app, WebView2 or Defender, its rule, block and countries move to the new version folder |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Allows of Windows system programs and Store apps apply only to their package and are reliably taken back on block, delete or expiry |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "Allow once" stays limited to its direction, ends cleanly and does not become permanent after a handover, crash or restore |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Blocks, deletions and expiries are no longer undone with the old allow by self-healing, a sync or a simultaneous start |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A swapped program loses its allow even if it locks or holds its own file open, a partly locked signed program no longer loses it by mistake |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A WebView2 allow carries to new versions only for the shared runtime under Program Files, Git helpers only from the right Git folder |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | If rules.json is locked at start, no rules are lost and they are loaded once the file is free, a broken entry no longer costs the rules after it |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "End now", "Make permanent" and "Allow temporarily" act on the current rule and no longer delete a saved decision |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Many inbound blocks no longer hide a program's outbound ones, a reused process ID no longer shows the previous program's data |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The rule list no longer waits for a disconnected network drive, search ignores trailing spaces |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Cards that jump under the pointer lock their buttons briefly so no click hits "Allow" by accident |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | "Allow once" from an old prompt no longer opens a program blocked meanwhile, "Allow all" counts only fully visible cards |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | "Allow anyway" says when it also allows inbound, a timeout blocks only if the setting is still on then |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Notices no longer take focus, stack over each other or the update notice, or close under the pointer |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Deleted or read notifications no longer come back through the service and are not lost when the file is locked |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | With many blocks and simultaneous actions clicks hit the intended card, and opening no longer stalls |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Auto-blocked and changed programs report only once, without an extra Windows notification |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | The context menu and the detail buttons act on the intended program and do what they say |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Large logs scroll, sort and filter smoothly, the selection stays on refresh |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | After a crash or power loss there are no ghost programs or torn lines, a cleared log no longer comes back |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Per-program values stay with a dock, second adapter or VPN and hit the right program after reused process IDs |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | Adapter switches, sleep and clock changes no longer upset chart, totals and lamps, the list does not re-sort under the pointer |
| <picture><img src="https://img.shields.io/badge/Traffic-06B6D4?style=flat-square" alt="Traffic"></picture> | The widget opens on the right screen at its saved place, also with mixed scaling, and runs smoothly |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | "New programs" no longer shows long-known programs after the log is trimmed or an update, time ranges move on at the full hour |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | If settings.json is locked at start, Gimbo Wall waits up to 30 seconds while the service keeps protecting, and nothing is overwritten |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | The autostart switch always shows the right state and no longer freezes, a portable copy no longer takes autostart from the installed one |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | The backup folder is checked in the background, only a full path counts, an empty field uses the default folder |
| <picture><img src="https://img.shields.io/badge/Settings-84CC16?style=flat-square" alt="Settings"></picture> | The Windows Update and Microsoft account switches work and stay set even when saving fails |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Backing up, restoring and resetting no longer freeze the window with a slow or offline backup folder |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | With a locked rules.json or settings.json no empty backup is made, and real ones are not deleted |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Restore and reset no longer run at once, apply settings fully and report a save error, quitting meanwhile has no side effects |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Backups with a wrong time stamp, lower-case names or no usable rules are handled right, pausing "prompts too" no longer pushes backups out |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The window opens maximized after starting in the tray and on the right screen with mixed scaling, size and position are kept |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray icon and hotkey bring a covered window forward instead of hiding it, clicking the program icon shows a running instance at once |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Programs on network drives, also offline mapped ones, no longer freeze the window |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Check again" without internet shows the new result, "online" appears sooner after reconnecting |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The "FAQ" entry is removed, it led nowhere |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The update notice accepts clicks only after a short delay, gives way to prompts and also appears after a notice pause |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | An update reliably waits for the service to stop, replaces nothing while it runs and does not leave it off |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Windows restarts the service after a crash, uninstalling no longer hangs and keeps your own inbound setting |

</details>

## 3.2.3

- Gimbo Wall asks before exiting when the PC would lose its protection without a running service
- The portable ZIP now holds only the program and the WPF files it needs
- The log filters large amounts of data about twice as fast
- Programs on network shares no longer freeze the window

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-13.svg" alt="13 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Windows Defender from a new platform folder gets its allow instead of a prompt |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Block” no longer hits another card by accident after the cards move |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Info toasts no longer cover an open prompt card, urgent warnings still show |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | In the scrolling stack the height fits cards of different heights |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Prompt card, log and statistics name ports alike |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | After a timed allow, a direction never decided asks again instead of staying blocked |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Allow and Block are only offered for svchost and Defender where they take effect |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Crash recovery also works right away in the night the clocks go back |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Signature check notices are no longer lost on restart |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | A newer version replaces an update already downloaded but not installed |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | “About” also shows the result of the automatic check, a failed check is retried after an hour |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Failures of the automatic backup are written to the error log |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | A cancelled installation restarts the service, so the PC stays protected |

</details>

## 3.2.1

- Windows Defender and SmartScreen are never held anymore, so their cloud protection always keeps working
- After a cancelled or failed update, Gimbo Wall starts again in the tray
- Gimbo Wall checks for updates once a day, not only at start
- With prompts at the bottom of the screen, a new one goes on top, so no click hits it by mistake

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-15.svg" alt="15 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Two overlapping starts of protection no longer clear one-time allows |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Lockdown no longer cuts connections on the PC itself (127.0.0.1) |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Resetting or restoring while protection is starting no longer switches it off |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Reset settings" also ends a pause of notices and keeps older backups |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | If a shortcut is taken after a reset, the previous one stays active |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | "Allow again" on a foreign rule asks first, like every other allow |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Newer notices such as "Rules not saved" are sorted by importance instead of last |
| <picture><img src="https://img.shields.io/badge/Traffic-F59E0B?style=flat-square" alt="Traffic"></picture> | The floating widget shows the same color as the shield and taskbar |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Store apps are not counted twice after an update and do not show up again under "New programs" |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Sorting by country places Store apps correctly |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | A download that stalls midway stops after 30 seconds with a message |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Notices the service refreshes are no longer lost |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstall no longer runs a script from the data folder as admin |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstall deletes the copies made for opening in the editor (GimboWall-Copies) |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | The build no longer makes a setup when the app itself failed to build |

</details>

## 3.2.0

- Taskbar badge: a red dot while protection is off, an orange one while starting or without admin rights
- Reset settings (Settings → System → Clean up), with confirmation and backup; rules and mode stay

## 3.1.3

- Foreign allow rules switched off with "Disable rule" stay off, even when an update creates them again
- Foreign allow rules of Store apps are no longer reported as new after an update and show the app's name
- "Apps" no longer shows a comment for Gimbo Wall

## 3.1.2

- New icon without the small G, everywhere in Windows and in the setup

## 3.1.1

- "Allow" and "Always allow" no longer turn grey for a moment when the mouse moves onto them
- Windows Defender no longer reports a "threat", as Gimbo Wall no longer creates block rules for Defender

## 3.1.0

- Signed updates: Gimbo Wall only installs updates signed with the Gimbo key

## 3.0.3

- Nothing gets cut off anymore: in “Edit rule”, in the statistics and in the floating widget

## 3.0.2

- The details below the connection log close with ✕ again

## 3.0.1

- “Prompts too” in the tray shows in the main window right away during a pause

## 3.0.0

- New update notice in the style of the prompts, with progress and what's new
- Prompts slide in and show the time left as a bar; “Always allow” turns green when everything looks harmless
- Quiet mode: with “Prompts too” the prompts pause as well, new programs wait in Notifications
- Rule list with a “New” filter for the last 7 days, delete confirmations with a clear button

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-7.svg" alt="7 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Paths show in their real spelling instead of lower case |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | When the process number is missing, the request no longer shows “PID 0” |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | When the program file is gone, the prompt and block notice show a plain program icon |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The installed and the new version both carry a “v” |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | “What's new” sits in the window without a box of its own, like in the requests |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | In “Restore backup” the main button comes first, like in every other dialog |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Edit rule” no longer shows “Unknown location” when no connection is known yet |

</details>

## 2.1.12

- Prompts without a double frame; from two prompts on there are “Allow all” and “Block all”
- Search, copy path and open folder sit at the end of the path row
- Several prompts line up neatly, and the window can be moved by any prompt's head

## 2.1.11

- New look for prompts and notices: large program icon, coloured head and every detail as a list
- Destinations always show the IP address next to the name

## 2.1.10

- The changelog in the settings shows only the current version, earlier ones are folded

## 2.1.9

- After switching off or quitting, protection takes hold much faster the next time
- If “Open file” in the connection log fails, a message appears

## 2.1.8

- “Internet connection lost” only appears when a second check fails too

## 2.1.7

- “What's new” in the settings shows only the 5 latest earlier versions
- Tenth and eleventh security review, all findings fixed

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-7.svg" alt="7 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If an allowed unsigned program in an open folder is swapped, Gimbo Wall asks again |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs on a drive mounted as a folder are prompted instead of silently blocked |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | When the service stops, a pass still running can no longer switch protection back on |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A prompt card that arrives just before the timeout gets at least a minute |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Allow” in the “Allow program?” dialog is held back while a foreign window lies over it |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Copies for the editor and Explorer are kept protected and can no longer be bent onto other files |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The home page shows invisible reversing characters in the path of the last blocked program |

</details>

## 2.1.6

- Ninth security review, all findings fixed
- “Allow” on a prompt card is held back while a foreign window lies over it
- “Open file” and the portable update work again

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-17.svg" alt="17 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Allow” on a prompt card is held back while a foreign window lies over it |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | At most 20 prompt cards at once, further ones wait in the notifications |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A new prompt card no longer resets the countdown of the others |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | New prompt cards don't take the keyboard, and Enter no longer confirms “Allow program?” |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Allow in the Traffic tab asks with the path, as everywhere else |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The rule list and edit dialog show invisible reversing characters in the path |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The cap of 200 held programs can no longer be filled for good |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A file planted under the data folder's name is moved aside, so Gimbo Wall keeps saving |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The recovery script also restores the inbound setting and respects Group Policy |
| <picture><img src="https://img.shields.io/badge/Setup-0EA5E9?style=flat-square" alt="Setup"></picture> | Uninstalling shortly after a crash restores the firewall profiles and the Windows notice |
| <picture><img src="https://img.shields.io/badge/Notifications-6366F1?style=flat-square" alt="Notifications"></picture> | Many block entries no longer push out an unread security warning |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Open file” works again, the editor gets a copy |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The portable update puts the checked ZIP file in Downloads and shows it there |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | “Open” for the default backup folder shows the restore list |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | A custom backup folder that is a junction or lies inside one is refused |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | Automatic backups keep running after the clock was set ahead |
| <picture><img src="https://img.shields.io/badge/Backups-F59E0B?style=flat-square" alt="Backups"></picture> | Backup times use a colon in every Windows region |

</details>

## 2.1.5

- Eighth security review, all findings fixed
- Programs without admin rights can no longer delete rules through the data folder
- The note on “Windows Update” says openly that any program can send data through it

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-11.svg" alt="11 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A restore can only switch Windows Update and Microsoft account off, never on |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Quick toggling no longer leaves Windows Update open while the switch shows “off” |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If another tool deletes the Windows Update allowance, the self-check puts it back |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A program copying itself thousands of times can no longer flood the Windows Firewall with rules |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Programs on network shares are now asked about and logged instead of blocked silently |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An allow for a program on a USB stick no longer covers a forged copy |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | IPv6 addresses in the rule list show their country and flag again |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | After a crash the recovery task also restores the firewall profiles and the Windows notice |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A missing autostart task is reported and created again at start |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The floating widget no longer crashes Gimbo Wall after Alt+F4 and reopening |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Switching Windows Update in the tray no longer wipes a backup folder being typed |

</details>

## 2.1.4

- Windows Update now really downloads: the switch lets all Windows services reach the web (ports 80 and 443)
- The Windows Update switch is its own tile on the home page

## 2.1.3

- Windows Update works again, with its own switch on the home page, in the tray and in the settings
- Certificate checks and internet detection are always allowed, Microsoft account and app notifications by switch

## 2.1.2

- While Gimbo Wall protects, Windows no longer shows its own “… has blocked some features of this app” dialog

## 2.1.1

- Sixth and seventh security review, all findings fixed
- Protection stays on across restart, crash and handover to the service
- Cleanup no longer removes rules for WebView2, Defender or unplugged drives

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-54.svg" alt="54 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A data folder created beforehand and held open by another program is not used |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow” is no longer lost when the program reconnects right at the click |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A lost allow is applied again after 30 seconds |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | At shutdown the service hands protection over; every boot starts protected |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | When the app crashes it hands over to a running service instead of opening the PC |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If enabling fails at boot, Gimbo Wall tries again |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A firewall setting changed from outside is restored within 30 seconds |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | An allow for “System” only covers the local network, so other programs cannot ride on it |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Longer tag in rule names, so no program can delete another program's allow on purpose |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs with “core” in their name no longer keep a block after switching off |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Your original firewall profiles are restored correctly after a handover too |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a crash Windows auditing no longer stays on for good |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A reused process ID no longer blocks an allowed Store app |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Programs that only talk to this PC are no longer prompted |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | File names can no longer fake lines or reversed text on the prompt card |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The recovery task no longer opens the PC while the service or app runs |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A timed allow no longer becomes permanent through “Edit” |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Allow” in notifications and toasts asks first and shows the full path |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Turn protection on” in notifications only reports real success |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | Rules for WebView2 and Defender are no longer removed after an update |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | A swapped USB disk or unplugged drive no longer counts as “Program missing” |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | The missing-drive hint only counts drives that are really missing |
| <picture><img src="https://img.shields.io/badge/Cleanup-F97316?style=flat-square" alt="Cleanup"></picture> | “Last cleanup” shows the rules really removed |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Cleanup backups no longer push out the copy taken before “Delete all rules” |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | The backup before the automatic cleanup no longer freezes the window |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | A custom sound is kept as a copy in the protected data folder (WAV or MP3 up to 2 MB) |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The widget stays visible after a monitor change and shows no old curves while muted |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Statistics: one number format and no repeated recounting on a language change |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | IPv6 countries are fetched again after a failed download |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | After “Update now” no icon is left in the notification area |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The changelog in Settings starts collapsed |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | An update from an old custom install folder points the service at the new files |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A crafted backup can no longer pass as your own |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | An unprotected custom backup folder is replaced by the default folder |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Restoring no longer switches startup off |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Snapshots before a restore no longer push out the one taken before “Delete all rules” |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A failed rule restore shows the error instead of success |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A slow backup to a network folder no longer holds up answering prompts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Clicking the text of a notice no longer crashes the app |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Allow” in the connection log asks first and shows the path |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A vanishing window can no longer redirect a click onto “Allow” |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Many automatic blocks at once open at most 3 notice windows |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Delete all rules” has a Cancel button again |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Holding the space bar switches only one rule |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Timed allows that end after tomorrow show the date |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Allow anyway” on the start page always acts on the program shown |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Uninstalling or stopping the service restores the firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | An old file with the original profiles is no longer applied by mistake |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a restart Gimbo Wall takes over a block still in place, so self-protection stays on |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Services updated by the setup also wait for the Windows Firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Allows are repaired only in the blocked direction, not rewritten every 30 seconds |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow once” survives a second copy of the program |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Blocking an app no longer ends another app's WebView2 helpers with a similar name |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Log, statistics and warnings show file names and paths filtered |

</details>

## 2.1.0

- Cleanup: remove rules of programs that no longer exist with one click or automatically every day
- New “Clean up” group under Settings → System
- Fifth security review, all findings fixed
- Programs without admin rights can no longer gain admin rights through Gimbo Wall

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-29.svg" alt="29 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Setup always installs to Program Files, so Gimbo Wall starts after updates |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Launching after setup no longer goes through file associations any program can change |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Uninstalling no longer loads PowerShell modules from your Documents folder |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Another program can no longer pose as Gimbo Wall and block uninstalling |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A data folder another account created beforehand is moved aside instead of taken over |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The recovery script is only set up in a protected data folder |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The service only starts from a folder normal users cannot change |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | At logon Gimbo Wall takes over at once, even while the service is checking every program |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Service notices follow a language change without a restart |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | Service notifications are no longer lost when the app saves at the same moment |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Firewall profiles you had switched off stay off after shutdown or an update |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall only uses Windows' own modules for PowerShell |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | An allow for “System” (file sharing, e.g. to a NAS) works again |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ineffective allows for svchost from old backups are removed |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow once” for a second copy of a program no longer cuts off the first |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | When Gimbo Wall takes over from the service, rules the service withdrew meanwhile stay withdrawn |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Windows programs no longer count as unsigned when the catalog service is not ready at boot |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A rule's country only comes from this program's own connections |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Program names can no longer put extra lines, reversed text or huge names on the card |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Invisible direction characters in a path are shown |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Long server names wrap, so the end with the real domain stays visible |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Target already reached by other programs” is a neutral hint instead of a green check |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “Allow anyway” on the start page shows the program's full path |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The rule list no longer re-reads the log on every keystroke |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Many or large files in the backup folder no longer freeze Settings and the restore dialog |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | A profiler variable can no longer stop Gimbo Wall from starting |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | Releases only come from main, actions and Inno Setup are pinned to fixed versions |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | The release notes say the portable version belongs in a protected folder |
| <picture><img src="https://img.shields.io/badge/Build-78716C?style=flat-square" alt="Build"></picture> | Privacy and README mention reverse DNS and what uninstalling resets |

</details>

## 2.0.3

- Fourth security review, all findings fixed
- Programs without admin rights can no longer inject code or swap allowed programs unnoticed
- With admin rights the portable version only starts from a protected folder such as C:\Program Files
- “Quick block” asks first, graphs and lists run more calmly

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-30.svg" alt="30 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A Gimbo Wall started without admin rights no longer makes the service give up protection |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | Environment variables can no longer load foreign code into Gimbo Wall running with admin rights |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | With admin rights Gimbo Wall only starts from a protected folder |
| <picture><img src="https://img.shields.io/badge/Startup-0EA5E9?style=flat-square" alt="Startup"></picture> | If the data folder is redirected, Gimbo Wall does not start and sets up no recovery script |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A program with a faked parent process no longer gets an allow for Edge |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Allow once” also ends when Gimbo Wall cannot watch the program |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Another copy started during “Allow once” gets its own prompt |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A crafted backup can no longer allow svchost or System |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Git helpers such as ssh and curl are only allowed along with Git when Git is under Program Files |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The service no longer turns off profiles you have turned on meanwhile when it shuts down |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Profiles under a Group Policy are no longer turned off locally when switching off |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Allows for Store apps can no longer be redirected through the user's registry |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An allowed program can no longer be swapped unnoticed, even at the same size |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The signature check of allowed programs also runs when only the service protects |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Programs with “GimboWall” in their path are no longer exempt from the signature check |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Gimbo Wall no longer deletes a folder at startup that another program could redirect |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Older allow rules for any program or a user folder are reported once |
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

- Third security review, all findings fixed
- Programs without admin rights can no longer allow themselves or gain admin rights through Gimbo Wall
- After a Windows Firewall reset the PC stays online

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-20.svg" alt="20 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A program posing as a WebView2 helper no longer gets another app's allow |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After a Windows Firewall reset the self-check also restores DNS and DHCP |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | A program without admin rights can no longer block protection from taking over |
| <picture><img src="https://img.shields.io/badge/Service-14B8A6?style=flat-square" alt="Service"></picture> | The service only steps aside for the real Gimbo Wall, not for a file with the same name |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The recovery script can no longer be fooled by a taken name |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Open file and show in folder no longer start another program with admin rights |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Securing the data folder can no longer be redirected to another folder |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A decision for Git no longer overwrites your own rules for Git's curl, ssh and helpers |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Switching off also turns firewall profiles off again that were off before |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | An allow no longer goes to a program that has taken over the process number meanwhile |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Allow once no longer cuts off the first copy of a program when a second one starts |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Programs with “GimboWall” in their path are asked about and logged like any other |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Quitting during “Clear all” or “Restore” waits until all old rules are removed |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Clear all” and “Restore” wait for a running mode switch |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Foreign backups in a custom folder no longer prevent your own automatic backups |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The update check no longer makes the window hang briefly |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The update notice never shows the setup paragraph instead of what's new |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Notifications keep their latest time after a restart |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Sleeping network drives no longer delay prompts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The “All time” statistics no longer stay empty after a wrongly set clock |

</details>

## 2.0.1

- Second security review, all findings fixed
- A timed-out prompt can no longer turn an allow into a block
- Bulk rule changes run in the background, backups from foreign folders are visible again

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-25.svg" alt="25 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A timed-out prompt no longer overrides a newer allow or a mode change |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | The installed and the portable copy no longer run side by side |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | An instance name taken first as another object type no longer crashes Gimbo Wall at start |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | “Allow anyway” on the start page no longer opens up all Windows services at once |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | On exit, protection is only handed to the service when it is really running |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A timed allow switched to “Block” no longer lifts the block later |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Clear all rules” saves only once and keeps one-time allows |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Mode switch, clearing and restoring run in the background, the window no longer freezes |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | The context menu always acts on the clicked rule, even if the list changes |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A double-click on the switch no longer toggles twice and opens no dialog |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Foreign backups in a custom folder are listed again, marked as foreign |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A backup swapped while the dialog is open is no longer applied |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | If restored settings cannot be saved, a warning appears instead of success |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A restored text size and widget options apply at once |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Ctrl+C, Ctrl+F, Home and End only act on the Firewall tab |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The global hotkey field captures every combination without triggering app shortcuts |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The country filter no longer stays active invisibly after the search bar closes |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The warning about a firewall setting not restored also appears on a minimized start |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Five country flags are drawn correctly |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | After a language switch the day headers in the connection log are correct |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Notifications are no longer rewritten on every retry |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | “Most active apps” mentions disk activity too and also measures protected programs |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | The graph keeps moving when the network is gone |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | A hotel Wi-Fi login page no longer counts as “online” |
| <picture><img src="https://img.shields.io/badge/Traffic-3B82F6?style=flat-square" alt="Traffic"></picture> | Programs on network shares are no longer checked every 30 seconds |

</details>

## 2.0.0

- Security review of the whole program, all findings fixed
- Programs without admin rights can no longer tamper with startup, the service or backups
- The tray shows protection exactly like the main window
- New notification when rules could not be saved

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-27.svg" alt="27 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | A taken instance name can no longer stop Gimbo Wall from starting |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs with "&" or "'" in their path are no longer silently blocked after "Always allow" |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray only shows "Protection active" when Windows really enforces the block |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The switch in the tray menu checks and warns like the main window |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | "Always allow all" no longer allows a card that is off screen |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | The big server name on the prompt card only shows when it really belongs to the IP |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A faked WebView2 start parameter no longer unlocks a blocked Edge |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Closing the app while the service runs keeps the PC protected throughout |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A foreign program can no longer make the service believe the app is running |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | The autostart fallback keeps its task file in the protected data folder |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Planted backups no longer show in the list or push out real ones |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | When rules cannot be saved, a notification appears instead of a silent loss |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Removing a rule reliably removes the Windows rule too |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Allow" in the connection log only appears where it works |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Clicking a ranking in the statistics keeps period and filter |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Store apps keep "Last active" and their 7-day activity after an update |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The statistics no longer recalculate in the tray, and the connection search no longer stutters |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The connection log reloads when reopened on the next day |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The rule dialog reads the log in the background when opening |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The 7-day chart in the rule dialog shows current numbers and no dead click |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Dates now follow Gimbo Wall's language everywhere instead of the Windows region |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Leftover temp files in the data folder are cleaned up at start again |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | The history after a start no longer counts allowed connections as "last blocked" |
| <picture><img src="https://img.shields.io/badge/Log-F59E0B?style=flat-square" alt="Log"></picture> | Failed server name lookups are retried instead of staying empty until restart |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A Windows audit setting you turned on yourself stays on at exit |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | The prompt sound no longer sounds garbled |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | About 1,000 lines of dead or duplicate code removed |

</details>

## 1.4.2

- New "Program update" group under Settings → System, with "Check Now" and "Update now"
- The changelog is built in and readable in the settings, even offline
- Light theme toned down: no pure white anymore, firmer edges and contrast

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-2.svg" alt="2 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Website" and the diamond icon no longer lead to the list of all Gimbo apps |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | In the light theme the caption and border of the theme tiles are visible again |

</details>

## 1.4.0

- Text size slider from 100 to 150 %
- Tidier tray menu with a mode switch and today's numbers
- Home page and "Edit rule" show numbers, last connections and the activity of the last 7 days
- Clickable statistics, and prompts show whether publisher and destination are already known

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-8.svg" alt="8 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | For inbound connections the detail panel shows the remote side and own port correctly |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | In the light theme the allowed count is easy to read |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | The track behind the percentage bars is visible in every theme |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Buttons in the connection detail panel are clearly visible in the light theme |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Gray text in the light theme has more contrast |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The tray menu no longer shows the technical "WFP" badge |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | English statistics headings use one consistent case |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | "1 entry" instead of "1 entries" |

</details>

## 1.3.0

- Ten new prompt sounds and adjustable text size
- Connections with a detail panel, a list grouped by day and filters for direction and period
- Statistics with a timeline, top destinations and new programs; the log keeps 30 days
- Clearer rule list and consistent right-click menus

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-12.svg" alt="12 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | A right-click in the connection log opens its own menu, not the rule menu |
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | The log menu acts on the clicked row |
| <picture><img src="https://img.shields.io/badge/Connections-6366F1?style=flat-square" alt="Connections"></picture> | IPv6 addresses are stored with brackets, so the port splits off reliably |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | "30 days" and "All" really cover the whole period |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | The statistics no longer silently clear the connection log |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | Statistics only count when there are new entries, in the background |
| <picture><img src="https://img.shields.io/badge/Statistics-F97316?style=flat-square" alt="Statistics"></picture> | No Spanish leftover "ev." after the numbers |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Changing a rule keeps its creation date, version and publisher |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | "Block" on the traffic page asks first and is hidden for programs already blocked |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Shortcut fields no longer accept pasted text |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The "More" menu no longer repeats entries |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Names in the tray match the tabs |

</details>

## 1.2.0

- Six prompt sounds or a file of your own, prompt timeout up to 1 hour or no limit
- “Ask again” and decision help in the prompt with a check box and a verdict
- Looks like the other Gimbo apps, with settings in tabs and a large status line
- Deep audit of the whole program, all findings fixed

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-50.svg" alt="50 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Autostart can be turned on again for the installed Gimbo Wall |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | “Allow temporarily” no longer turns a permanently allowed rule into one that runs out |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Windows programs are trusted by their real signature, not their folder |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Long program paths wrap in the prompt, so the program name stays visible |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The description in the Notifications header is no longer cut off |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Direction, PID and country in the connection list are no longer cut off |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | In a small window the entry count of the connection log stays visible |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Setting titles wrap in a small window instead of being cut off |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | “apps · IPs” in the statistics and the first-connection alert show in full |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Help and FAQ open the page in the interface language |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | With the service protecting, the home page shows “Protected” instead of “Protection off” |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The footer only says “Admin privileges active” with admin privileges |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Statistics simply show “Outbound” and “Inbound” |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A prompt for svchost.exe never blocks the whole Windows service host with DNS and DHCP anymore |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The app and the service never control the firewall at once, so allowed rules stay |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If Windows Firewall is off or overridden, Gimbo Wall turns it back on or warns |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After sleep the emergency recovery no longer removes blocks |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Handing over between the app and the service keeps the PC protected throughout |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | After off and on, held programs with an open prompt stay blocked |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A program named like a Defender file is no longer allowed without a prompt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programs on a second volume or a freshly plugged USB stick get the right path |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Inbound connections are asked about as inbound and allowed in the right direction |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | A blocked Store app no longer cuts another program with the same file name |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | After “Allow temporarily” on a blocked rule, the block returns when it runs out |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Saving the edit dialog no longer changes the time limit or direction by accident |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | After closing the app the service no longer saves an outdated rule list |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The mode selector shows the real mode after start, so lockdown stays |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Space toggles switches and rules instead of pausing the chart |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The selection stays put on refresh, so Ctrl+C copies the right path |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | Settings and restoring a backup no longer freeze the window |
| <picture><img src="https://img.shields.io/badge/Interface-D946EF?style=flat-square" alt="Interface"></picture> | The update button in the light theme, PID sorting and one-letter search work right |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | “None”, “Offline”, “Unknown” and “apps” are translated in the German interface |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | If an allowed program is swapped during the session, its allow ends |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | After a decision no second prompt appears for the same program |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Ask again” stays quiet in lockdown and with protection off |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | “Looks fine” only appears after all checks, and the window no longer stutters |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Cards no longer change height after the click guard |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | An unknown theme from a backup no longer crashes Gimbo Wall |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A backup can no longer sneak in a network path and switch protection off |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | Restoring a backup with only settings no longer deletes all rules |
| <picture><img src="https://img.shields.io/badge/Backups-10B981?style=flat-square" alt="Backups"></picture> | A file locked for a moment no longer counts as corrupt and is not overwritten |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | The portable version downloads the ZIP when updating instead of installing a second copy |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Updates go to the protected data folder, old ones are deleted |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Links open the browser without administrator rights |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | The autostart check also covers the folder owner and parent folders |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | install.ps1 only sets up the service from a protected folder and reports failures honestly |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Updates keep autostart, the desktop icon and a running service as they were |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Uninstalling works with the service running and leaves no audit setting on |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Installed apps show the version only in the details |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall only allows itself, not any “GimboWall*.exe” in its folder |

</details>

## 1.1.0

- Interface in German and English instead of English and Spanish
- Security review of the whole code base, all findings fixed; the data folder is locked down
- "Allow" only opens the direction of the prompt, reachability from outside is a checkbox of its own
- Allow for a while, and a self-check every 5 minutes that reports foreign allow rules

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-en-27.svg" alt="27 bug fixes – Show list"></picture></summary>

<br>

| Area | What is better now |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Switching on and off at the same time no longer leaves the PC blocked |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Blocked programs are blocked again after protection is switched back on |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | If "block outbound" fails, Gimbo Wall no longer reports protection as active |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | The switch in the window and the tray flips back when enabling fails |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | System tools (netsh, schtasks, PowerShell, auditpol) are started by their full path |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | DNS, time sync and DHCP are only open to the Windows services |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | WebView2 is only allowed when an allowed app uses it, and outbound only |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | A fake "WindowsApps" folder no longer inherits a Store app's allow rule |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Simultaneous rule changes no longer overwrite each other |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Connections being set up are recognized correctly |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | Quick block hits the right program after a process restart |
| <picture><img src="https://img.shields.io/badge/Rules-8B5CF6?style=flat-square" alt="Rules"></picture> | "Allow once" ends with the program |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | A newly appearing window can no longer catch a click on "Allow" |
| <picture><img src="https://img.shields.io/badge/Prompts-EC4899?style=flat-square" alt="Prompts"></picture> | Only one prompt window is open at a time |
| <picture><img src="https://img.shields.io/badge/Data-14B8A6?style=flat-square" alt="Data"></picture> | Files are saved safely, and write errors are noticed |
| <picture><img src="https://img.shields.io/badge/Data-14B8A6?style=flat-square" alt="Data"></picture> | Broken settings, rules or notifications are kept as a ".corrupt-…" copy |
| <picture><img src="https://img.shields.io/badge/Backup-10B981?style=flat-square" alt="Backup"></picture> | Restore and clear stop when the safety backup before them fails |
| <picture><img src="https://img.shields.io/badge/Backup-10B981?style=flat-square" alt="Backup"></picture> | Restoring a backup can neither switch protection off nor set network paths |
| <picture><img src="https://img.shields.io/badge/Backup-10B981?style=flat-square" alt="Backup"></picture> | Old backups are pruned by date, so the newest one stays |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | The verified update file can no longer be swapped between check and launch |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | The right-click menu in the log follows the chosen language |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | The update notice shows the bullets in the right language |
| <picture><img src="https://img.shields.io/badge/Language-F59E0B?style=flat-square" alt="Language"></picture> | Settings → General shows everything in the chosen language |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | The uninstaller now also removes the optional service |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | Autostart with admin rights from a folder any program may write to is refused |
| <picture><img src="https://img.shields.io/badge/Minor-64748B?style=flat-square" alt="Minor"></picture> | The country table is downloaded with a size limit, a failed load no longer sticks until restart |
| <picture><img src="https://img.shields.io/badge/Minor-64748B?style=flat-square" alt="Minor"></picture> | Timestamps in the block log no longer depend on the Windows language |

</details>

## 1.0.0

- Gimbo Wall is a fork of CyberWall (CyberGems, GPL-3.0), UI and features unchanged
- New name, new icon and its own data folder `%ProgramData%\GimboWall`
- Updates come from GitHub `Hiarni/Gimbo-Wall`, verified with SHA-256
- Setup in German and English, does not interfere with a CyberWall installation
