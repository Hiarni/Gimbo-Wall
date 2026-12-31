<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="README.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

<img src="docs/icon.png" width="112" alt="Gimbo Wall">

# Gimbo Wall

**A per-app firewall: nothing reaches the internet until you allow it.**

Prompt for every new program · rules per program and direction · live traffic · log with countries · statistics · backups · signed updates

![Version](https://img.shields.io/github/v/release/Hiarni/Gimbo-Wall?label=Version&color=5b6cff)
![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0naHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmcnIHZpZXdCb3g9JzAgMCAyNCAyNCcgZmlsbD0nd2hpdGUnPjxwYXRoIGQ9J00zIDNoMThhMSAxIDAgMCAxIDEgMXYxMmExIDEgMCAwIDEtMSAxaC03djJoM3YySDd2LTJoM3YtMkgzYTEgMSAwIDAgMS0xLTFWNGExIDEgMCAwIDEgMS0xem0xIDJ2MTBoMTZWNXonLz48L3N2Zz4%3D&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-WPF-512bd4?logo=dotnet&logoColor=white)
![License](https://img.shields.io/badge/License-GPL--3.0-f5a623)

[**Download**](../../releases/latest) · [**All versions**](../../releases) · [**Changelog**](CHANGELOG.en.md)

<sub>Windows 10/11 (64-bit) · setup or portable ZIP · uses the Windows Firewall, no driver of its own · German and English · dark, light and warm</sub>

</div>

![Firewall](docs/screenshots/en/firewall.png)

## Quick start

1. Get the [setup or ZIP](../../releases/latest). Unzip the ZIP into a protected folder such as `C:\Program Files\Gimbo Wall`; it won't start from Downloads or the desktop.
2. Run it (admin rights needed). Protection is on, mode **Ask to connect**.
3. When a program wants to go online, a card appears: **Always allow**, **Allow once** or **Block**. Allow your most important programs for good the first time they ask.
4. All decisions are on the **Firewall** page and can be changed there.

> SmartScreen warning: *More info* → *Run anyway*. The SHA-256 checksum in the release notes shows whether the file is genuine.

## Features

| Area | What it does |
|---|---|
| **Prompts** | Card with program, path, signature, destination (name, IP, country) and direction, also for short-lived commands like `git` or `curl`. Click guard against allowing by mistake |
| **Rules** | Allow or block per program and direction, also for a limited time. Search, filters (also for programs inactive for 30 days), Store apps by their package name. Store apps, WebView2 and Defender keep their rule across updates. If a program changes its publisher, the allow is withdrawn |
| **Modes** | *Ask to connect*, *Block without asking*, *Lockdown* |
| **Windows services** | Switches for Windows Update and Microsoft account; DNS, DHCP and time only for the services in charge |
| **Traffic** | Live graph, peaks and the programs with the most traffic |
| **Connections** | Log of the last 30 days with filters, country flags and details for every connection |
| **Statistics** | Timeline, data volume per program (30 days), comparison with the period before, destination countries, services and new programs; also for a single program. Optional alert on large uploads |
| **Self-check** | Restores a firewall changed from outside, deleted core rules (DNS, DHCP, time) and Windows auditing, and reports new allow rules of other programs |
| **Backups** | Back up and restore rules and settings automatically |
| **Tray** | Taskbar badge, quick menu, floating widget, keyboard shortcuts, optionally as a Windows service |
| **Appearance** | Four themes, applied instantly: *Gimbo Wall* and *Gray* are dark, *Light*, and *Warm* with a light linen and brown look. Adjustable text size |
| **Updates** | Signed and verified, changelog built in |

<details>
<summary><b>All features in detail</b></summary>

<br>

**Prompts**
- Every prompt comes with an assessment: publisher or destination already known, signature valid. “Always allow” turns green when nothing looks suspicious.
- Only the direction that asked is allowed. “Also make reachable from outside” is a separate check box.
- With two or more prompts there are **Allow all** and **Block all**.
- “Allow” is locked while another program's window covers the card.
- Timeout from 30 seconds to 1 hour or unlimited, then block if you like. “Ask again” sets when an undecided program may ask again.
- Ten sounds or a file of your own, position and screen selectable.

**Rules**
- Allow for a while: 15 minutes, 1 hour or until midnight, then the previous decision applies again or you are asked.
- “Edit rule” shows publisher, version and the activity of the last 7 days and has presets such as “Standard Client (Outgoing only)”.
- Filters “New” (last 7 days), “Inactive” (not online for 30 days), “Program missing” and by country.
- “Allow anyway” on the start page allows the most recently blocked program with one click.
- Clean-up removes rules of programs that no longer exist, with one click or daily on its own.
- Windows Defender and SmartScreen are allowed from the start, without a prompt.

**Traffic and widget**
- Download and upload per program, graph over 1, 5 or 10 minutes that can be paused, network adapter selectable.
- The floating widget shows speed, graph and session total, also in a compact view.

**Connections**
- Search by program, address, service or country, filters for action, direction and period, every column sortable.
- The details name what decided: rule, prompt, timeout, mode or temporary allow.

**Statistics**
- Everything is clickable and leads to the matching connections: bars in the timeline, programs, destinations, countries and services.
- Data volume per program as ranking, timeline and total, counted with admin rights.

**Notifications**
- The bell lists open decisions, blocked and changed programs, new allow rules of other programs and large uploads (from 1 to 50 GB a day, off at first).
- Allow rules of other programs can be switched off there and stay off, even if an update creates them again.
- **Pause floating alerts** works for 1 to 24 hours or until you turn them back on. With “Prompts too” new programs stay silently blocked and wait under the bell.

**Tray and taskbar**
- The menu switches protection, mode, Windows Update and widget and shows today's numbers.
- Red dot in the taskbar: protection off. Orange dot: still starting or running without admin rights.
- On exit Gimbo Wall asks first if protection would end.
- Alt+Shift+W shows or hides the window, Alt+Shift+F2 the widget; both can be changed.

**Backups and reset**
- Daily, weekly or on every change, and always before deleting, cleaning up and restoring.
- When restoring, rules and settings can be chosen separately.
- “Reset settings” brings back the defaults; rules and mode stay.

**Updates and handling**
- Checks at start and once a day, shows what's new, downloads in the background if you like. Versions can be skipped.
- The changelog is built in and readable without internet.
- Text size from 100 to 150 %. The main window also works entirely by keyboard, with a frame showing what is selected.

</details>

## What works, what doesn't

- **Everything without a rule is blocked**, inbound and outbound. After the first start Gimbo Wall therefore asks about every program.
- **Without admin rights** it only shows ("simulated") and blocks nothing.
- **Not next to another firewall app** such as CyberWall that controls the same Windows Firewall.
- **Windows Update** and the Store run through Windows services; their switch opens only ports 80 and 443, but through BITS any program can then download.

## Reliability

- No driver: the rules are ordinary Windows Firewall rules (`GimboWall-…`), a Windows update can't break anything.
- If Gimbo Wall crashes, a scheduled task resets the firewall to the Windows default within 5 minutes. The PC is not left offline.
- If a virus scanner holds the rules or settings file at start, neither rules nor settings are lost.
- Uninstalling removes rules and tasks and restores the Windows default.
- Updates are installed only with a valid signature of the Gimbo key.
- No account, no telemetry. Connects only to GitHub (updates), jsDelivr or unpkg (country table) and Microsoft, Google or Cloudflare (checking whether the internet is reachable). Details in [PRIVACY.en.md](PRIVACY.en.md).

## Screenshots

<table>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/prompt.png" alt="Prompt"><br><sub><b>Prompt</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/update.png" alt="Update notice"><br><sub><b>Update notice</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/traffic.png" alt="Traffic"><br><sub><b>Traffic</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/connections.png" alt="Connections"><br><sub><b>Connections</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/statistics.png" alt="Statistics"><br><sub><b>Statistics</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/notifications.png" alt="Notifications"><br><sub><b>Notifications</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/edit-rule.png" alt="Edit rule"><br><sub><b>Edit rule</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/backups.png" alt="Restore a backup"><br><sub><b>Restore a backup</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/tray.png" alt="Tray menu"><br><sub><b>Tray menu</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/widget.png" alt="Floating widget"><br><sub><b>Floating widget</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/settings.png" alt="Settings: General"><br><sub><b>Settings: General</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/settings-prompts.png" alt="Settings: Prompts"><br><sub><b>Settings: Prompts</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/settings-alerts.png" alt="Settings: Alerts"><br><sub><b>Settings: Alerts</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/settings-system.png" alt="Settings: System"><br><sub><b>Settings: System</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/en/settings-backups.png" alt="Settings: Backups"><br><sub><b>Settings: Backups</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/en/about.png" alt="About"><br><sub><b>About</b></sub></td>
</tr>
<tr>
<td colspan="2" align="center"><img src="docs/screenshots/en/firewall-warm.png" width="640" alt="“Warm” theme"><br><sub><b>“Warm” theme</b></sub></td>
</tr>
</table>

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Wall"></p>

## License

[GPL-3.0](LICENSE), no warranty: a firewall can cut connections you need. Fork of [CyberWall](https://github.com/CyberGems/CyberWall) 2.5.5 (© CyberGems), developed further by Hiarni. The country table from [ip-location-db](https://github.com/sapics/ip-location-db) is not bundled but downloaded (its terms apply). The country flags come from [flag-icons](https://github.com/lipis/flag-icons) (MIT, © Panayiotis Lipiridis, notice in `LICENSE-flag-icons.txt`). Use only on your own PCs or with permission.

## Building

```powershell
dotnet test GimboWall.slnx -c Release
dotnet publish src/GimboWall.UI/GimboWall.UI.csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish-win64
dotnet publish src/GimboWall.Service/GimboWall.Service.csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish-win64
```

The setup is built by [Inno Setup](https://jrsoftware.org/isinfo.php) 6.5.4 from `GimboWall.iss` (see `.github/workflows/build.yml`).
