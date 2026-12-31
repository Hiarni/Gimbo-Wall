<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <a href="PRIVACY.md">Deutsch</a> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <b>English</b>

</div>

# Privacy · Gimbo Wall

Gimbo Wall runs on your PC and keeps your data on your PC. It has **no account, no telemetry, no analytics and no ads**. It never sends your connection history, rules or settings to its author or to anyone else.

Everything it knows is stored in `%ProgramData%\GimboWall\`: settings, rules, notifications, the connection log, the data volumes, the local country table and backups. Updates are downloaded to `%ProgramData%\GimboWall\Updates\` and removed after updating. The uninstaller restores the firewall policy and removes its scheduled tasks and rules, but it does not delete that folder (only the copies to open in `%ProgramData%\GimboWall-Copies\`). Delete it manually if you want the history gone.

For each connection the log records the time, allowed or blocked, direction, program, destination address and port, process ID, protocol (TCP, UDP or ICMP), local port and what decided (a rule, a prompt, a prompt that timed out, the mode, the lockdown or a temporary allow). It keeps the last 30 days and at most 20 MB; Gimbo Wall deletes older entries by itself. You can clear it at any time in the log or in Settings under “Clean up”.

For the statistics, Gimbo Wall counts how many bytes each program received and sent per hour while it runs with admin rights. Only these totals and when a program last appeared in the log are stored, no contents and no destinations. They are kept in `%ProgramData%\GimboWall\traffic\`, disappear after 30 days and are cleared together with the connection log.

## When Gimbo Wall goes online

These are all the connections Gimbo Wall makes by itself. None of them sends your connection history or rules. Like any request on the internet, the server sees your IP address.

| When | Where | What for | How to turn it off |
|---|---|---|---|
| About 3 seconds after launch, then once a day | `api.github.com` | Check GitHub Releases of `Hiarni/Gimbo-Wall` for a newer version | “Update notifications” in Settings under “System” |
| On launch, and when the log or statistics view opens | `cdn.jsdelivr.net`, with `unpkg.com` as fallback | Download the public IP-to-country table used to label connections. Lookups happen locally; destination IPs are not uploaded | No dedicated setting |
| Every 15 seconds and on network changes | `www.msftconnecttest.com`, `www.google.com`, `cp.cloudflare.com` | Reachability probes for the online indicator | No dedicated setting |

When a connection prompt, the connection log or the statistics show a destination, Gimbo Wall asks the DNS server Windows already uses for its name (reverse DNS). To spot faked names it then checks that this name points back to the same address. That only tells the DNS server the address the program tried to reach and its name.

A link you click yourself (such as to GitHub) is your own action and not a connection the app makes by itself.

## What Gimbo Wall reads on your PC

Gimbo Wall reads the TCP connection table, running processes, network adapters, startup entries and the Windows Firewall policy to show you what is connecting and to apply the rules you approve. That information stays on your screen. It also checks the digital signature of allowed programs and, every 5 minutes, the firewall rules of other programs; the list of rules it already knows is kept in `%ProgramData%\GimboWall`. Any rule that changes the system is created only after your confirmation. The one exception: if another program changes the firewall policy, Gimbo Wall puts its own setting back.

## Questions

Open an issue: https://github.com/Hiarni/Gimbo-Wall/issues
