<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="README.en.md">English</a>

<img src="docs/icon.png" width="112" alt="Gimbo Wall">

# Gimbo Wall

**Firewall je Programm: Nichts geht ins Internet, bevor du es erlaubst.**

Nachfrage bei jedem neuen Programm · Regeln je Programm und Richtung · Live-Datenverkehr · Verbindungsprotokoll mit Ländern · Statistik · Sicherungen · signierte Updates · Infobereich und schwebende Anzeige

[Download](../../releases/latest) · [Schnellstart](#schnellstart) · [Funktionen](#funktionen) · [Häufige Fragen](#häufige-fragen) · [Änderungen](CHANGELOG.md)

<sub>Windows 10/11 (64 Bit) · Setup oder portable ZIP · ohne eigenen Treiber, nutzt die Windows-Firewall · Oberfläche Deutsch und Englisch · drei Designs</sub>

</div>

![Firewall](docs/screenshots/firewall.png)

> Gimbo Wall stellt die Windows-Firewall auf **„alles blockieren, was nicht erlaubt ist“**. Nach dem ersten Einschalten fragt es
> deshalb bei jedem Programm, das ins Netz will (Modus **Vor dem Verbinden fragen**). Am besten die wichtigsten Programme gleich beim
> ersten Mal mit **Immer erlauben** dauerhaft erlauben.

## Schnellstart

1. **Setup** (empfohlen): `Gimbo-Wall-Setup-v….exe` aus [Releases](../../releases/latest) ausführen. Es installiert unter „Programme“, legt einen Startmenü-Eintrag an und lässt sich unter „Apps“ wieder entfernen (dabei stellt es die Windows-Firewall auf den Ausgangszustand zurück und entfernt seine Regeln und Aufgaben).
   **Portabel**: `Gimbo-Wall-v…-Portable-win-x64.zip` in einen geschützten Ordner wie `C:\Program Files\Gimbo Wall` entpacken und `GimboWall.exe` starten. Aus Downloads oder vom Desktop startet Gimbo Wall nicht, weil dort jedes Programm seine Dateien austauschen könnte. Beide brauchen Administratorrechte, sonst kann keine Firewall Regeln setzen.
2. Beim Start ist der Schutz an und der Modus **Vor dem Verbinden fragen**: Will ein Programm ohne Regel ins Netz, erscheint eine Karte mit Name, Pfad, Ziel und Richtung.
3. **Immer erlauben** für Programme, denen du vertraust, **Blockieren** für den Rest, **Einmal erlauben** zum Ausprobieren (gilt nur für diese Sitzung).
4. Alle Entscheidungen stehen auf der Seite **Firewall** und lassen sich dort umschalten, bearbeiten oder löschen.

> Zeigt Windows eine SmartScreen-Warnung (das Setup hat keine gekaufte Code-Signatur): *Weitere Informationen* → *Trotzdem ausführen*.
> Die Prüfsummen (SHA-256) beider Dateien stehen in den Release-Notizen. Seit 3.1.0 sind sie zusätzlich mit dem Gimbo-Schlüssel signiert; Gimbo Wall installiert nur Updates mit gültiger Signatur.

## Funktionen

| Bereich | Was es tut |
|---|---|
| **Nachfragen** | Blockiert Windows eine Verbindung eines Programms ohne Regel, erscheint sofort eine Karte (Ecke wählbar, auf Wunsch mit einem von zehn Tönen oder eigener Datei): Programm, Pfad, Ziel mit Name und IP, Dienst und Land, Richtung (`↑ ausgehend` / `↓ eingehend`). Erkennt auch kurzlebige Befehlszeilen-Programme wie `curl`, `git`, `ssh` oder `dotnet` innerhalb von Millisekunden. Zeigt, ob das Programm auf Verbindungen von außen wartet (mit Ports); „Erlauben“ öffnet nur die angefragte Richtung, „Auch von außen erreichbar machen“ ist ein eigenes Häkchen. „Einmal erlauben“ endet mit dem Programm. Wartezeit bis unbegrenzt; geschlossene Anfragen kommen auf Wunsch nach einer gewählten Zeit wieder. Hinweise, ob dasselbe Ziel schon andere Programme erreicht haben und ob Programme desselben Herausgebers schon erlaubt sind. Karten gleiten sanft herein, ein Balken zeigt die Restzeit, und „Immer erlauben“ wird grün, wenn alle Prüfungen unauffällig sind. Klickschutz: Verschwindet ein fremdes Fenster unter der ruhenden Maus oder verschieben sich die Karten unter ihr, sind die Erlauben-Knöpfe kurz gesperrt, damit kein Klick versehentlich auf „Erlauben“ landet |
| **Regeln** | Je Programm erlauben oder blockieren, getrennt für ausgehend und eingehend. Liste mit Herausgeber und „Zuletzt aktiv“, Suche (Treffer hervorgehoben), Sortierung, Länder-Filter, Filter „Neu“ (Regeln der letzten 7 Tage) und Schaltern zum schnellen Umschalten; Microsoft-Store-Apps über ihren Paketnamen. Befristet erlauben (15 Minuten, 1 Stunde, bis Mitternacht). Wechselt ein erlaubtes Programm den Herausgeber, wird die Freigabe zurückgenommen; bei unsignierten Programmen in Ordnern, die jedes Programm beschreiben darf, auch dann, wenn die Datei ausgetauscht wird. Regel bearbeiten zeigt die Aktivität der letzten 7 Tage und das zuletzt erreichte Ziel. Die Startseite zeigt die Zahlen von heute und die zuletzt blockierte Verbindung mit „Doch erlauben“ |
| **Modi** | *Vor dem Verbinden fragen*, *Ohne Nachfrage blockieren* (alles ohne Regel still blockieren) und *Komplettsperre* (alles sperren). Der Schalter links oben schaltet den Schutz aus; die Grundregeln für DNS, DHCP, NTP und localhost bleiben dann stehen. DNS, DHCP und Zeitabgleich gelten nur für die zuständigen Windows-Dienste |
| **Windows-Dienste** | Zertifikatsprüfung und Internet-Erkennung von Windows sind immer erlaubt. Der Schalter **Windows Update** (Startseite, Infobereich, Einstellungen → System) lässt Windows Update, Store-Installationen und BITS ins Netz, nur über Port 80 und 443; Achtung: über BITS kann dann jedes Programm Daten laden. Ein zweiter Schalter gilt für Microsoft-Konto und App-Benachrichtigungen. Beide sind anfangs an |
| **Werkzeug-Ketten** | Erlaubt bei Programmpaketen wie Git die nötigen Helfer gleich mit (`git-remote-https.exe`, `ssh.exe` …) |
| **Datenverkehr** | Live-Kurve für Download und Upload (1, 5 oder 10 Minuten), Spitzenwerte, Sitzungsmenge und die Programme mit dem meisten Verkehr, jeweils mit Knopf zum Blockieren. Netzwerkadapter automatisch oder fest wählbar |
| **Verbindungen** | Protokoll aller erlaubten und blockierten Verbindungen der letzten 30 Tage, nach Tagen gruppiert: Zeit, Richtung, Protokoll, Programm, Ziel mit Name und IP und Dienst, Land, Prozess-ID. Ein Klick zeigt Details: wer entschieden hat, lokaler Port, Signatur, Versuche heute. Filter nach Text, Urteil, Richtung und Zeitraum |
| **Statistik** | Verlauf je Stunde oder Tag, Anteil blockiert/erlaubt, die aktivsten Programme, häufigste Zielländer, Dienste und Ziele, meistblockierte und neue Programme; für heute, 24 Stunden, 7 oder 30 Tage oder alles. Ein Klick auf einen Balken oder eine Zeile zeigt die passenden Verbindungen |
| **Textgröße** | Schrift und Bedienelemente in allen Fenstern, Menüs und Anfragen per Schieberegler von 100 bis 150 % vergrößern |
| **Infobereich** | Abzeichen in der Taskleiste, solange der Schutz aus ist oder nur simuliert. Start mit Windows (über die Aufgabenplanung, ohne Rückfrage nach Adminrechten), Schließen in den Infobereich, globale Tastenkürzel. Rechtsklick auf das Symbol: Schutz an/aus, Modus umschalten, Windows Update an/aus, Zahlen von heute, neue Benachrichtigungen, Hinweise pausieren, schwebende Anzeige |
| **Schwebende Anzeige** | Kleines Fenster mit dem Datenverkehr als Kurve, kompakt oder ausführlich, auf Wunsch immer im Vordergrund |
| **Sicherheit beim Absturz** | Solange der Schutz läuft, überwacht eine geplante Aufgabe ein Lebenszeichen. Endet Gimbo Wall unerwartet, setzt sie die Firewall nach spätestens etwa 5 Minuten auf den Windows-Standard zurück (eingehend blockieren, ausgehend erlauben) und entfernt die Sperrregeln von Gimbo Wall. So bleibt der PC nicht dauerhaft ohne Internet. Dazu ein Selbstcheck alle 5 Minuten: Er stellt eine von außen verstellte Firewall wieder her und meldet neue Freigaberegeln anderer Programme; eine abgeschaltete bleibt auch nach einem Update des Programms aus |
| **Sicherungen** | Regeln und Einstellungen als `.gwbackup` mit Prüfsumme, automatisch täglich, wöchentlich oder bei Änderung (1 bis 7 Kopien, Ordner wählbar), vor dem Zurückspielen eine Sicherheitskopie |
| **Aufräumen** | Regeln von Programmen, die es nicht mehr gibt, mit einem Klick entfernen (Filter „Programm fehlt“ in der Regelliste, vorher eine Sicherung), auf Wunsch täglich automatisch; Regeln auf einem gerade fehlenden Laufwerk bleiben. Dazu Benachrichtigungen zu entfernten Programmen, Protokoll leeren, alle Regeln löschen und Einstellungen zurücksetzen an einem Ort (Einstellungen → System) |
| **Benachrichtigungen** | Eigene Mitteilungszentrale (sortierbar, einzeln oder alle schließen), Pause für 15 Minuten, 1 Stunde oder bis zum Neustart, im Infobereich auf Wunsch „Auch Abfragen“ (Ruhemodus: neue Programme bleiben gesperrt und warten hier auf deine Entscheidung); Hinweis, wenn ein erlaubtes Programm aktualisiert wurde |
| **Optional als Dienst** | Nach der Installation mit dem Setup richtet `install.ps1` im Programmordner einen Windows-Dienst ein, der den Schutz übernimmt, solange das Fenster geschlossen ist |
| **Updates** | Prüft GitHub auf eine neue Version (beim Start oder per „Jetzt prüfen“ unter Einstellungen → System, dort auch der Changelog: die aktuelle Version, frühere zugeklappt), zeigt die Neuerungen mit Fortschritt in MB und installiert erst nach Prüfung der SHA-256-Prüfsumme und ihrer Signatur mit dem Gimbo-Schlüssel |
| **Aussehen** | Drei Designs (Gimbo Wall dunkel, Grau, Hell), Windows-11-Fensterrahmen, Deutsch und Englisch |

## So funktioniert es

- **Kein eigener Treiber.** Gimbo Wall installiert nichts im Kernel. Blockierte Verbindungen meldet die Windows Filtering Platform über das Sicherheitsprotokoll (Ereignis 5157), die Entscheidungen werden als Regeln der Windows-Firewall gesetzt (`HNetCfg.FwPolicy2`, ersatzweise `netsh` und PowerShell). Nach einem Windows-Update kann also nichts „kaputtgehen“.
- **Standardmäßig blockiert.** Ein- und ausgehend gilt: Was keine Regel hat, kommt nicht durch. Alle Regeln heißen `GimboWall-…` und lassen sich auch in der Windows-Firewall finden.
- **Verträgt sich mit Windows Defender.** Für Defenders eigene Programme legt Gimbo Wall keine Sperr-Regeln an, weil Defender solche Regeln als Angriff meldet und entfernt. Ohne Freigabe hält sie trotzdem die Grundsperre.
- **Nichts bleibt zurück.** Ausschalten lässt die Grundregeln für DNS, DHCP, NTP und localhost stehen; Deinstallieren setzt die Firewall auf den Windows-Standard zurück (eingehend blockieren, ausgehend erlauben; eine eigene Einstellung von vorher stellt es nicht wieder her) und entfernt Regeln und Aufgaben.
- **Daten bleiben auf dem PC.** Alles liegt in `%ProgramData%\GimboWall\` (Einstellungen, Regeln, Protokoll, Länderliste, Sicherungen, Update-Downloads), nur für Administratoren lesbar; Kopien zum Öffnen im Editor oder Explorer kommen nach `%ProgramData%\GimboWall-Copies\`. Details in [PRIVACY.md](PRIVACY.md).

## Screenshots

<table>
<tr>
<td colspan="2" align="center"><img src="docs/screenshots/prompt.png" width="560" alt="Abfrage"><br><sub><b>Abfrage · Programm, Ziel mit IP, Signatur und Empfehlung</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/traffic.png" alt="Datenverkehr"><br><sub><b>Datenverkehr live · aktivste Programme</b></sub></td>
<td width="50%"><img src="docs/screenshots/connections.png" alt="Verbindungen"><br><sub><b>Verbindungen nach Tagen · Details zur Auswahl</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/statistics.png" alt="Statistik"><br><sub><b>Statistik · Verlauf, Programme und Zielländer</b></sub></td>
<td width="50%"><img src="docs/screenshots/settings.png" alt="Einstellungen"><br><sub><b>Einstellungen · Sprache · Textgröße · Design</b></sub></td>
</tr>
<tr>
<td width="50%"><img src="docs/screenshots/about.png" alt="Über"><br><sub><b>Über · Updates · Links</b></sub></td>
<td width="50%"><img src="docs/screenshots/firewall.png" alt="Regeln"><br><sub><b>Regeln mit Herausgeber und „Zuletzt aktiv“</b></sub></td>
</tr>
</table>

## Tastenkürzel

| Kürzel | Aktion |
|---|---|
| `Alt+Shift+W` | Gimbo Wall aus jedem Programm zeigen oder verstecken (einstellbar) |
| `Alt+Shift+F2` | Schwebende Anzeige zeigen oder verstecken (einstellbar) |
| `Strg+1` … `Strg+4` | Firewall, Datenverkehr, Verbindungen, Statistik |
| `Strg+5` oder `Strg+,` | Einstellungen |
| `Strg+F` | Suche in den Regeln |
| `Enter` / `Entf` | Markierte Regel bearbeiten / entfernen |
| `Strg+C` / `Strg+Umschalt+C` | Pfad / Dateinamen der markierten Regel kopieren |
| `F5` | Regelliste neu laden |
| `Leertaste` oder `P` | Live-Kurve auf der Startseite oder unter Datenverkehr anhalten |
| `Alt+U` | Nach Updates suchen bzw. bereitstehendes Update installieren |
| `Alt+W` | Schwebende Anzeige zeigen oder verstecken |
| `F1` | Über |
| `Alt+M` / `Alt+N` | Menü „Mehr“ / Benachrichtigungen |
| `Alt+F4` | Beenden, auch wenn das X in den Infobereich schließt |

## Häufige Fragen

**Nach dem Einschalten geht bei einem Programm nichts mehr ins Internet.**
Das ist der Sinn der Sache: Ohne Regel wird blockiert. Im Modus *Vor dem Verbinden fragen* kommt beim nächsten Versuch die Karte, sonst auf der Seite
*Verbindungen* den Eintrag suchen und dort erlauben. Wer die Karte weggeklickt hat, findet das Programm auf der Seite *Firewall* unter *Blockiert*.

**Warum braucht Gimbo Wall Administratorrechte?**
Regeln der Windows-Firewall und das Sicherheitsprotokoll lassen sich nur mit Adminrechten ändern bzw. lesen. Ohne sie zeigt das
Programm nur an („simuliert“) und blockiert nichts.

**Was passiert, wenn Gimbo Wall abstürzt?**
Eine geplante Aufgabe (`GimboWall Recovery`) prüft alle 2 Minuten das Lebenszeichen. Fehlt es länger als 3 Minuten, setzt sie die Firewall auf den Windows-Standard zurück (eingehend blockieren, ausgehend erlauben) und entfernt die Sperrregeln von Gimbo Wall. Nach spätestens etwa 5 Minuten ist das Internet also wieder da.
Hattest du vorher eine eigene Einstellung in der Windows-Firewall, setzt du sie danach selbst wieder.

**Kann ich Gimbo Wall zusammen mit CyberWall benutzen?**
Nein, beide steuern dieselbe Windows-Firewall. Vorher CyberWall deinstallieren.

**Warum warnt Windows beim ersten Start (SmartScreen)?**
Gimbo Wall hat keine gekaufte Code-Signatur; die gibt es nicht kostenlos. Ob die Datei echt ist, zeigt die SHA-256-Prüfsumme in den Release-Notizen. Updates aus der App sind zusätzlich mit dem Gimbo-Schlüssel signiert und werden ohne gültige Signatur nicht installiert.

**Welche Sprachen gibt es?**
Deutsch und Englisch, umschaltbar unter Einstellungen → Allgemein. Beim ersten Start richtet sich Gimbo Wall nach der Sprache von Windows.

## Herkunft

Gimbo Wall ist ein Fork von [CyberWall](https://github.com/CyberGems/CyberWall) 2.5.5 von CyberGems und wird seit Dezember 2026
von Hiarni als Teil der Gimbo-Familie weiterentwickelt. Geändert wurden unter anderem Name, Icon, Update-Quelle und Datenordner;
alle Änderungen stehen im [Changelog](CHANGELOG.md) und in der Commit-Historie. Danke an CyberGems für
die Grundlage.

<p align="center"><img src="docs/banner.png" width="760" alt="Gimbo Wall"></p>

## Lizenz und Rechtliches

- [GNU General Public License v3.0](LICENSE). © 2026 Hiarni, auf Grundlage von CyberWall © 2026 CyberGems.
- Bereitgestellt ohne Gewähr. Eine Firewall kann Verbindungen unterbrechen, die du brauchst: Regeln vor dem Einschalten prüfen.
- Microsoft und Windows sind Marken der Microsoft-Unternehmensgruppe. Gimbo Wall steht in keiner Verbindung zu Microsoft oder CyberGems.
