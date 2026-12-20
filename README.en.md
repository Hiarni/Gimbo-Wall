<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="README.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="112" alt="Gimbo Wall">

# Gimbo Wall

**A per-app firewall: nothing reaches the internet until you allow it.**

Prompt for every new program · rules per program and direction · live traffic · connection log with countries · statistics · backups · signed updates · tray and floating widget

[Download](../../releases/latest) · [Quick start](#quick-start) · [Features](#features) · [FAQ](#faq) · [Changelog](CHANGELOG.en.md)

<sub>Windows 10/11 (64-bit) · setup or portable ZIP · no driver of its own, uses the Windows Firewall · UI in German and English · three themes</sub>

</div>

![Firewall](docs/screenshots/en/firewall.png)

> Gimbo Wall switches the Windows Firewall to **"block everything that is not allowed"**. After it is turned on for the first
> time it therefore asks about every program that wants to go online (mode **Ask to connect**). Allow your most important
> programs with **Always allow** the first time they ask.

## Quick start

1. **Setup** (recommended): run `Gimbo-Wall-Setup-v….exe` from [Releases](../../releases/latest). It installs to Program Files, adds a Start menu entry and can be removed under "Apps" (which restores the Windows Firewall to its default and removes its rules and tasks).
   **Portable**: unzip `Gimbo-Wall-v…-Portable-win-x64.zip` into a protected folder such as `C:\Program Files\Gimbo Wall` and run `GimboWall.exe`. It does not start from Downloads or the desktop, because any program could swap its files there. Both need administrator rights, without them no firewall can set rules.
2. On start the protection is on and the mode is **Ask to connect**: when a program without a rule tries to go online, a card shows its name, path, destination and direction.
3. **Always allow** for programs you trust, **Block** for the rest, **Allow once** to try something out (this session only).
4. All decisions are listed on the **Firewall** page, where you can switch, edit or delete them.

> If Windows shows a SmartScreen warning (the setup has no purchased code signature): *More info* → *Run anyway*.
> The SHA-256 checksums of both files are listed in the release notes. Since 3.1.0 they are also signed with the Gimbo key; Gimbo Wall installs only updates with a valid signature.

## Features

| Area | What it does |
|---|---|
| **Prompts** | When Windows blocks a connection of a program without a rule, a card appears right away (corner of your choice, optionally with one of ten sounds or a file of your own): program, path, destination with name and IP, service and country, direction (`↑ outbound` / `↓ inbound`). Short-lived command-line tools such as `curl`, `git`, `ssh` or `dotnet` are caught within milliseconds. Shows whether the program waits for connections from outside (with ports); "Allow" opens only the requested direction, "Also make reachable from outside" is a checkbox of its own. "Allow once" ends with the program. Timeout up to no limit; closed prompts can come back after a time you choose. Hints whether other programs already reached the same destination and whether programs of the same publisher are already allowed. Cards slide in gently, a bar shows the time left, and "Always allow" turns green when all checks look harmless. Click guard: if a foreign window vanishes under the resting pointer or the cards shift under it, the allow buttons are held off for a moment so no click lands on "Allow" by accident |
| **Rules** | Allow or block per program, separately for outbound and inbound. List with publisher and "Last active", search (matches highlighted), sorting, country filter, a "New" filter (rules of the last 7 days) and switches; Microsoft Store apps by their package name. Allow for a while (15 minutes, 1 hour, until midnight). If an allowed program changes its publisher, the permission is withdrawn; for unsigned programs in folders any program can write to, also when the file is swapped. Edit rule shows the activity of the last 7 days and the last destination. The home page shows today's numbers and the last blocked connection with "Allow anyway" |
| **Modes** | *Ask to connect*, *Block without asking* (silently block everything without a rule) and *Lockdown* (block everything). The switch at the top left turns protection off; the core rules for DNS, DHCP, NTP and localhost stay in place. DNS, DHCP and time sync only apply to the responsible Windows services |
| **Windows services** | Windows certificate checks and internet detection are always allowed. The **Windows Update** switch (home page, tray, Settings → System) lets Windows Update, Store installs and BITS online, on ports 80 and 443 only; note that any program can then load data through BITS. A second switch covers the Microsoft account and app notifications. Both start switched on |
| **Tool chains** | Allows the helpers of suites such as Git together with the main program (`git-remote-https.exe`, `ssh.exe` …) |
| **Traffic** | Live download and upload graph (1, 5 or 10 minutes), peaks, session totals and the programs with the most traffic, each with a block button. Network adapter automatic or fixed |
| **Connections** | Log of all allowed and blocked connections of the last 30 days, grouped by day: time, direction, protocol, program, destination with name, IP and service, country, process ID. A click shows details: who decided, local port, signature, attempts today. Filter by text, verdict, direction and period |
| **Statistics** | Timeline per hour or day, blocked/allowed share, the most active programs, top destination countries, services and destinations, most blocked and new programs; for today, 24 hours, 7 or 30 days or all time. A click on a bar or a row shows the matching connections |
| **Text size** | Makes text and controls 100 to 150 % larger in every window, menu and prompt, with a slider |
| **Tray** | Taskbar badge while protection is off or only simulated. Start with Windows (via Task Scheduler, no UAC prompt), close to tray, global shortcuts. Right-click the icon: protection on/off, switch mode, Windows Update on/off, today's numbers, new notifications, pause alerts, floating widget |
| **Floating widget** | Small window with the traffic graph, compact or detailed, optionally always on top |
| **Crash safety** | While protection is on, a scheduled task watches a heartbeat. If Gimbo Wall stops unexpectedly, it resets the firewall to the Windows default (block inbound, allow outbound) within about 5 minutes and removes the Gimbo Wall block rules, so the PC is not left without internet for good. Plus a self-check every 5 minutes: it restores a firewall changed from outside and reports new allow rules of other programs; one you switched off stays off even after an update of the program |
| **Backups** | Rules and settings as `.gwbackup` with checksum, automatically daily, weekly or on change (1 to 7 copies, folder of your choice), a safety copy before every restore |
| **Clean up** | Remove rules of programs that no longer exist with one click (“Program missing” filter in the rule list, a backup first), optionally every day; rules on a drive that is currently missing stay. Also notifications about removed programs, clearing the log, deleting all rules and resetting the settings in one place (Settings → System) |
| **Notifications** | Built-in notification center (sortable, dismiss one or all), pause for 15 minutes, 1 hour or until restart, in the tray optionally "Prompts too" (quiet mode: new programs stay blocked and wait here for your decision); notice when an allowed program was updated |
| **Optional service** | After installing with the setup, `install.ps1` in the program folder sets up a Windows service that keeps protecting while the window is closed |
| **Updates** | Checks GitHub for a new version (at startup or with "Check Now" under Settings → System, which also shows the changelog: the current version, earlier ones folded), shows what's new with progress in MB and installs only after verifying the SHA-256 checksum and its signature with the Gimbo key |
| **Look** | Three themes (Gimbo Wall dark, Gray, Light), Windows 11 window frame, German and English |

## How it works

- **No driver of its own.** Gimbo Wall installs nothing in the kernel. Blocked connections are reported by the Windows Filtering Platform through the security log (event 5157), decisions are applied as Windows Firewall rules (`HNetCfg.FwPolicy2`, falling back to `netsh` and PowerShell). Nothing can "break" after a Windows update.
- **Blocked by default.** Inbound and outbound: whatever has no rule does not get through. All rules are named `GimboWall-…` and can be found in the Windows Firewall too.
- **Gets along with Windows Defender.** Gimbo Wall creates no block rules for Defender's own programs, because Defender reports such rules as an attack and removes them. Without an allow rule the default deny still holds them.
- **Nothing left behind.** Turning it off keeps the core rules for DNS, DHCP, NTP and localhost; uninstalling resets the firewall to the Windows default (block inbound, allow outbound; a custom setting from before is not restored) and removes rules and tasks.
- **Data stays on your PC.** Everything lives in `%ProgramData%\GimboWall\` (settings, rules, log, country table, backups, update downloads), readable by administrators only; copies to open in an editor or Explorer go to `%ProgramData%\GimboWall-Copies\`. Details in [PRIVACY.en.md](PRIVACY.en.md).

## Screenshots

<table>
<tr>
<td colspan="2" align="center"><img src="docs/screenshots/en/prompt.png" width="560" alt="Prompt"><br><sub><b>Prompt · program, destination with IP, signature and advice</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/traffic.png" alt="Traffic"><br><sub><b>Live traffic · most active programs</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/connections.png" alt="Connections"><br><sub><b>Connections by day · details for the selection</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/statistics.png" alt="Statistics"><br><sub><b>Statistics · timeline, programs and countries</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/settings.png" alt="Settings"><br><sub><b>Settings · language · text size · theme</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/en/about.png" alt="About"><br><sub><b>About · updates · links</b></sub></td>
<td width="50%"><img src="docs/screenshots/en/firewall.png" alt="Rules"><br><sub><b>Rules with publisher and "Last active"</b></sub></td>
</tr>
</table>

## Keyboard shortcuts

| Shortcut | Action |
|---|---|
| `Alt+Shift+W` | Show or hide Gimbo Wall from any program (configurable) |
| `Alt+Shift+F2` | Show or hide the floating widget (configurable) |
| `Ctrl+1` … `Ctrl+4` | Firewall, Traffic, Connections, Statistics |
| `Ctrl+5` or `Ctrl+,` | Settings |
| `Ctrl+F` | Search the rules |
| `Enter` / `Del` | Edit / remove the selected rule |
| `Ctrl+C` / `Ctrl+Shift+C` | Copy path / file name of the selected rule |
| `F5` | Reload the rule list |
| `Space` or `P` | Pause the live graph on the home page or under Traffic |
| `Alt+U` | Check for updates or install a pending one |
| `Alt+W` | Show or hide the floating widget |
| `F1` | About |
| `Alt+M` / `Alt+N` | More menu / notifications |
| `Alt+F4` | Exit, even when the X closes to the tray |

## FAQ

**After turning it on, a program can no longer go online.**
That is the point: without a rule it is blocked. In *Ask to connect* mode the card appears on the next attempt; otherwise find
the entry on the *Connections* page and allow it there. If you dismissed the card, the program is listed under *Blocked*.

**Why does Gimbo Wall need administrator rights?**
Windows Firewall rules and the security log can only be changed or read with admin rights. Without them the app only displays
("simulated") and blocks nothing.

**What happens if Gimbo Wall crashes?**
A scheduled task (`GimboWall Recovery`) checks the heartbeat every 2 minutes. If it is older than 3 minutes, the task resets the firewall to the Windows default (block inbound, allow outbound) and removes the Gimbo Wall block rules, so internet access is back within about 5 minutes.
If you had your own Windows Firewall policy before, set it again afterwards.

**Can I use Gimbo Wall together with CyberWall?**
No, both control the same Windows Firewall. Uninstall CyberWall first.

**Why does Windows warn on first start (SmartScreen)?**
Gimbo Wall has no purchased code signature; there is none for free. The SHA-256 checksum in the release notes shows whether the file is genuine. Updates from within the app are also signed with the Gimbo key and are not installed without a valid signature.

**Which languages are there?**
German and English, switchable under Settings → General. On first launch Gimbo Wall follows the Windows display language.

## Origin

Gimbo Wall is a fork of [CyberWall](https://github.com/CyberGems/CyberWall) 2.5.5 by CyberGems and has been developed further by
Hiarni as part of the Gimbo family since December 2026. Among other things, the name, icon, update source and data folder
have changed; every change is in the [changelog](CHANGELOG.en.md) and the commit history. Thanks to CyberGems for the base.

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Wall"></p>

## License and legal

- [GNU General Public License v3.0](LICENSE). © 2026 Hiarni, based on CyberWall © 2026 CyberGems.
- Provided without warranty. A firewall can interrupt connections you need: review your rules before turning it on.
- Microsoft and Windows are trademarks of the Microsoft group of companies. Gimbo Wall is not affiliated with Microsoft or CyberGems.
