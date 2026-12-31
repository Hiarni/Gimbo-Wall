<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="README.en.md">English</a>

<img src="docs/icon.png" width="112" alt="Gimbo Wall">

# Gimbo Wall

**Firewall je Programm: Nichts geht ins Internet, bevor du es erlaubst.**

Nachfrage bei jedem neuen Programm · Regeln je Programm und Richtung · Live-Datenverkehr · Protokoll mit Ländern · Statistik · Sicherungen · signierte Updates

![Version](https://img.shields.io/github/v/release/Hiarni/Gimbo-Wall?label=Version&color=5b6cff)
![Windows](https://img.shields.io/badge/Windows-10%2F11-0078d4?logo=data:image/svg%2Bxml;base64,PHN2ZyB4bWxucz0naHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmcnIHZpZXdCb3g9JzAgMCAyNCAyNCcgZmlsbD0nd2hpdGUnPjxwYXRoIGQ9J00zIDNoMThhMSAxIDAgMCAxIDEgMXYxMmExIDEgMCAwIDEtMSAxaC03djJoM3YySDd2LTJoM3YtMkgzYTEgMSAwIDAgMS0xLTFWNGExIDEgMCAwIDEgMS0xem0xIDJ2MTBoMTZWNXonLz48L3N2Zz4%3D&logoColor=white)
![.NET](https://img.shields.io/badge/.NET_10-WPF-512bd4?logo=dotnet&logoColor=white)
![Lizenz](https://img.shields.io/badge/Lizenz-GPL--3.0-f5a623)

[**Herunterladen**](../../releases/latest) · [**Alle Versionen**](../../releases) · [**Änderungen**](CHANGELOG.md)

<sub>Windows 10/11 (64 Bit) · Setup oder portable ZIP · nutzt die Windows-Firewall, kein eigener Treiber · Deutsch und Englisch · dunkel, hell und warm</sub>

</div>

![Firewall](docs/screenshots/firewall.png)

## Schnellstart

1. [Setup oder ZIP](../../releases/latest) laden. Das ZIP in einen geschützten Ordner wie `C:\Program Files\Gimbo Wall` entpacken; aus Downloads oder vom Desktop startet es nicht.
2. Starten (Adminrechte nötig). Der Schutz ist an, Modus **Vor dem Verbinden fragen**.
3. Will ein Programm ins Netz, erscheint eine Karte: **Immer erlauben**, **Einmal erlauben** oder **Blockieren**. Die wichtigsten Programme gleich beim ersten Mal dauerhaft erlauben.
4. Alle Entscheidungen stehen auf der Seite **Firewall** und lassen sich dort ändern.

> SmartScreen-Warnung: *Weitere Informationen* → *Trotzdem ausführen*. Ob die Datei echt ist, zeigt die SHA-256-Prüfsumme in den Release-Notizen.

## Funktionen

| Bereich | Was es tut |
|---|---|
| **Nachfragen** | Karte mit Programm, Pfad, Signatur, Ziel (Name, IP, Land) und Richtung, auch für kurzlebige Befehle wie `git` oder `curl`. Klickschutz gegen versehentliches Erlauben |
| **Regeln** | Je Programm und Richtung erlauben oder blockieren, auch befristet. Suche, Filter (auch für 30 Tage inaktive Programme), Store-Apps über ihren Paketnamen. Store-Apps, WebView2 und Defender behalten ihre Regel über Updates. Wechselt ein Programm den Herausgeber, wird die Freigabe zurückgenommen |
| **Modi** | *Vor dem Verbinden fragen*, *Ohne Nachfrage blockieren*, *Komplettsperre* |
| **Windows-Dienste** | Schalter für Windows Update und Microsoft-Konto; DNS, DHCP und Zeit nur für die zuständigen Dienste |
| **Datenverkehr** | Live-Kurve, Spitzenwerte und die Programme mit dem meisten Verkehr |
| **Verbindungen** | Protokoll der letzten 30 Tage mit Filtern, Länderflaggen und Details zu jeder Verbindung |
| **Statistik** | Verlauf, Datenmenge je Programm (30 Tage), Vergleich mit dem Zeitraum davor, Zielländer, Dienste und neue Programme; auch für ein einzelnes Programm. Auf Wunsch ein Hinweis bei großen Uploads |
| **Selbstcheck** | Stellt eine von außen verstellte Firewall, gelöschte Grundregeln (DNS, DHCP, Zeit) und die Windows-Überwachung wieder her und meldet neue Freigaben anderer Programme |
| **Sicherungen** | Regeln und Einstellungen automatisch sichern und zurückspielen |
| **Infobereich** | Abzeichen in der Taskleiste, Schnellmenü, schwebende Anzeige, Tastenkürzel, optional als Windows-Dienst |
| **Aussehen** | Vier Designs, wirkt sofort: *Gimbo Wall* und *Grau* dunkel, *Hell*, und *Warm* mit hellem Grund in Leinen und Braun. Textgröße einstellbar |
| **Updates** | Signiert und geprüft, Changelog eingebaut |

<details>
<summary><b>Alle Funktionen im Einzelnen</b></summary>

<br>

**Abfragen**
- Jede Abfrage enthält eine Einschätzung: Herausgeber oder Ziel schon bekannt, Signatur gültig. „Immer erlauben“ wird grün, wenn alles unauffällig ist.
- Erlaubt wird nur die Richtung, die gefragt hat. „Auch von außen erreichbar machen“ ist ein eigenes Häkchen.
- Ab zwei Abfragen gibt es **Alle erlauben** und **Alle blockieren**.
- „Erlauben“ ist gesperrt, solange ein fremdes Fenster über der Karte liegt.
- Wartezeit von 30 Sekunden bis 1 Stunde oder unbegrenzt, danach auf Wunsch blockieren. „Erneut fragen“ legt fest, wann ein unentschiedenes Programm wieder fragt.
- Zehn Töne oder eine eigene Datei, Position und Bildschirm wählbar.

**Regeln**
- Befristet erlauben: 15 Minuten, 1 Stunde oder bis Mitternacht, danach gilt wieder die vorige Entscheidung oder es wird gefragt.
- „Regel bearbeiten“ zeigt Herausgeber, Version und die Aktivität der letzten 7 Tage und hat Vorlagen wie „Normales Programm (nur ausgehend)“.
- Filter „Neu“ (letzte 7 Tage), „Inaktiv“ (30 Tage nicht online), „Programm fehlt“ und nach Land.
- „Doch erlauben“ auf der Startseite gibt das zuletzt blockierte Programm mit einem Klick frei.
- Aufräumen entfernt Regeln von Programmen, die es nicht mehr gibt, mit einem Klick oder täglich von selbst.
- Windows Defender und SmartScreen sind von Anfang an erlaubt, ohne Nachfrage.

**Datenverkehr und Widget**
- Download und Upload je Programm, Kurve über 1, 5 oder 10 Minuten zum Anhalten, Netzwerkadapter wählbar.
- Das schwebende Widget zeigt Tempo, Kurve und Summe der Sitzung, auch in einer kompakten Ansicht.

**Verbindungen**
- Suche nach Programm, Adresse, Dienst oder Land, Filter für Aktion, Richtung und Zeitraum, jede Spalte sortierbar.
- Die Details nennen, wer entschieden hat: Regel, Abfrage, abgelaufene Zeit, Modus oder befristete Freigabe.

**Statistik**
- Alles ist anklickbar und führt zu den passenden Verbindungen: Balken im Verlauf, Programme, Ziele, Länder und Dienste.
- Datenmenge je Programm als Rangliste, Verlauf und Summe, gezählt mit Adminrechten.

**Benachrichtigungen**
- Unter der Glocke stehen offene Entscheidungen, blockierte und geänderte Programme, neue Freigaben anderer Programme und große Uploads (ab 1 bis 50 GB am Tag, anfangs aus).
- Fremde Freigaben lassen sich dort abschalten und bleiben aus, auch wenn ein Update sie neu anlegt.
- **Hinweise pausieren** geht für 1 bis 24 Stunden oder bis du sie wieder einschaltest. Mit „Auch Abfragen“ bleiben neue Programme still blockiert und warten unter der Glocke.

**Infobereich und Taskleiste**
- Das Menü schaltet Schutz, Modus, Windows Update und Widget und zeigt die Zahlen von heute.
- Roter Punkt in der Taskleiste: Schutz aus. Oranger Punkt: startet noch oder läuft ohne Adminrechte.
- Beim Beenden fragt Gimbo Wall nach, wenn dadurch der Schutz wegfällt.
- Alt+Shift+W zeigt oder versteckt das Fenster, Alt+Shift+F2 das Widget; beide sind änderbar.

**Sicherungen und Zurücksetzen**
- Täglich, wöchentlich oder bei jeder Änderung, dazu immer vor dem Löschen, Aufräumen und Wiederherstellen.
- Beim Wiederherstellen sind Regeln und Einstellungen einzeln wählbar.
- „Einstellungen zurücksetzen“ stellt den Standard her; Regeln und Modus bleiben.

**Updates und Bedienung**
- Sucht beim Start und einmal am Tag, zeigt die Neuerungen, lädt auf Wunsch im Hintergrund. Versionen lassen sich überspringen.
- Der Changelog ist eingebaut und auch ohne Internet lesbar.
- Textgröße von 100 bis 150 %. Das Hauptfenster geht auch ganz mit der Tastatur, ein Rahmen zeigt, was ausgewählt ist.

</details>

## Was geht, was nicht

- **Blockiert wird alles ohne Regel**, ein- und ausgehend. Nach dem ersten Einschalten fragt Gimbo Wall daher bei jedem Programm.
- **Ohne Adminrechte** zeigt es nur an („simuliert“) und blockiert nichts.
- **Nicht neben einer anderen Firewall-App** wie CyberWall, die dieselbe Windows-Firewall steuert.
- **Windows Update** und Store laufen über Windows-Dienste; der Schalter dafür öffnet nur Port 80 und 443, über BITS kann dann aber jedes Programm laden.

## Darauf ist Verlass

- Kein Treiber: Die Regeln sind normale Windows-Firewall-Regeln (`GimboWall-…`), ein Windows-Update kann nichts zerstören.
- Stürzt Gimbo Wall ab, setzt eine geplante Aufgabe die Firewall nach spätestens 5 Minuten auf den Windows-Standard zurück. Der PC bleibt nicht ohne Internet.
- Hält ein Virenscanner beim Start die Regel- oder Einstellungsdatei fest, gehen weder Regeln noch Einstellungen verloren.
- Deinstallieren entfernt Regeln und Aufgaben und stellt den Windows-Standard wieder her.
- Updates werden nur mit gültiger Signatur des Gimbo-Schlüssels installiert.
- Kein Konto, keine Telemetrie. Verbindet sich nur mit GitHub (Updates), jsDelivr bzw. unpkg (Ländertabelle) und Microsoft, Google oder Cloudflare (Prüfung, ob das Internet erreichbar ist). Details in [PRIVACY.md](PRIVACY.md).

## Screenshots

<table>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/prompt.png" alt="Abfrage"><br><sub><b>Abfrage</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/update.png" alt="Update-Meldung"><br><sub><b>Update-Meldung</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/traffic.png" alt="Datenverkehr"><br><sub><b>Datenverkehr</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/connections.png" alt="Verbindungen"><br><sub><b>Verbindungen</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/statistics.png" alt="Statistik"><br><sub><b>Statistik</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/notifications.png" alt="Benachrichtigungen"><br><sub><b>Benachrichtigungen</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/edit-rule.png" alt="Regel bearbeiten"><br><sub><b>Regel bearbeiten</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/backups.png" alt="Sicherung wiederherstellen"><br><sub><b>Sicherung wiederherstellen</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/tray.png" alt="Menü im Infobereich"><br><sub><b>Menü im Infobereich</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/widget.png" alt="Schwebendes Widget"><br><sub><b>Schwebendes Widget</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/settings.png" alt="Einstellungen: Allgemein"><br><sub><b>Einstellungen: Allgemein</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/settings-prompts.png" alt="Einstellungen: Anfragen"><br><sub><b>Einstellungen: Anfragen</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/settings-alerts.png" alt="Einstellungen: Hinweise"><br><sub><b>Einstellungen: Hinweise</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/settings-system.png" alt="Einstellungen: System"><br><sub><b>Einstellungen: System</b></sub></td>
</tr>
<tr>
<td width="50%" align="center"><img src="docs/screenshots/settings-backups.png" alt="Einstellungen: Sicherungen"><br><sub><b>Einstellungen: Sicherungen</b></sub></td>
<td width="50%" align="center"><img src="docs/screenshots/about.png" alt="Über"><br><sub><b>Über</b></sub></td>
</tr>
<tr>
<td colspan="2" align="center"><img src="docs/screenshots/firewall-warm.png" width="640" alt="Design „Warm“"><br><sub><b>Design „Warm“</b></sub></td>
</tr>
</table>

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Wall"></p>

## Lizenz

[GPL-3.0](LICENSE), ohne Gewähr: Eine Firewall kann Verbindungen unterbrechen, die du brauchst. Fork von [CyberWall](https://github.com/CyberGems/CyberWall) 2.5.5 (© CyberGems), weiterentwickelt von Hiarni. Die Ländertabelle von [ip-location-db](https://github.com/sapics/ip-location-db) wird nicht mitgeliefert, sondern geladen (deren Bedingungen gelten). Die Länderflaggen stammen aus [flag-icons](https://github.com/lipis/flag-icons) (MIT, © Panayiotis Lipiridis, Hinweis in `LICENSE-flag-icons.txt`). Nur auf eigenen PCs oder mit Erlaubnis verwenden.

## Bauen

```powershell
dotnet test GimboWall.slnx -c Release
dotnet publish src/GimboWall.UI/GimboWall.UI.csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish-win64
dotnet publish src/GimboWall.Service/GimboWall.Service.csproj -c Release -r win-x64 --self-contained true -p:DebugType=none -o publish-win64
```

Das Setup baut [Inno Setup](https://jrsoftware.org/isinfo.php) 6.5.4 aus `GimboWall.iss` (siehe `.github/workflows/build.yml`).
