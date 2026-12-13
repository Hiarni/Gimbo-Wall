<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="CHANGELOG.en.md">English</a>

</div>

# Änderungen

## 1.1.0

- Oberfläche auf Deutsch: Deutsch und Englisch stehen zur Wahl (statt Englisch und Spanisch), auf deutschem Windows startet Gimbo Wall auf Deutsch
- Sicherheitsprüfung des ganzen Codes, alle Funde behoben (Liste unten)
- Datenordner `%ProgramData%\GimboWall` geschützt: nur Administratoren und das System dürfen darin etwas ändern
- „Signiert“ und „Microsoft“ in den Abfragen nur noch nach echter Prüfung der Windows-Signatur
- Fehlerprotokoll `error.log` im Datenordner; stürzt das Programm ab, gibt es die Firewall sofort wieder frei
- „Erlauben“ öffnet nur noch die Richtung der Anfrage: Die Abfrage zeigt, ob ein Programm auf Verbindungen von außen wartet (mit Ports und Beispielen), und „Auch von außen erreichbar machen“ ist ein eigenes Häkchen. Kommt später doch eine Anfrage von außen, fragt Gimbo Wall nach, statt still zu sperren
- Befristet erlauben in der Regelliste: 15 Minuten, 1 Stunde oder bis Mitternacht, danach fragt das Programm wieder
- Selbstcheck alle 5 Minuten: stellt eine von außen verstellte Firewall wieder her und meldet neue Freigaberegeln anderer Programme (mit Knopf „Regel deaktivieren“)
- Wechselt ein erlaubtes Programm den Herausgeber oder verliert seine Signatur, nimmt Gimbo Wall die Freigabe zurück und sagt Bescheid

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-27.svg" alt="27 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein- und Ausschalten gleichzeitig (etwa Schließen während des Starts) konnte den PC blockiert und ohne Wiederherstellung zurücklassen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gesperrte Programme werden nach dem Wiedereinschalten wieder gesperrt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Schlug „ausgehend blockieren“ fehl, meldete Gimbo Wall trotzdem „Schutz aktiv“ |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Der Schalter im Fenster und im Infobereich springt zurück, wenn das Einschalten fehlschlägt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Systemprogramme (netsh, schtasks, PowerShell, auditpol) werden mit vollem Pfad gestartet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | DNS, Zeitabgleich und DHCP waren für jedes Programm offen (darüber ließen sich Daten hinausschicken), jetzt nur für die Windows-Dienste |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Die eingebettete Browser-Laufzeit WebView2 war pauschal erlaubt, jetzt nur, wenn eine erlaubte App sie nutzt, und nur ausgehend |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein nachgebauter Ordner „WindowsApps“ konnte die Freigabe einer Store-App erben, smartscreen.exe galt an jedem Ort |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Gleichzeitige Regeländerungen konnten sich überschreiben, gelöschte Regeln kamen zurück |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Verbindungen im Aufbau wurden falsch erkannt (falscher TCP-Status) |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Schnell sperren“ konnte nach dem Neustart eines Programms das falsche treffen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Einmal erlauben“ blieb dauerhaft bestehen, jetzt endet es mit dem Programm |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Ein neu erscheinendes Fenster konnte einen Klick auf „Erlauben“ abfangen: die Knöpfe reagieren erst nach 0,8 s, „Alle erlauben“ gilt nur für sichtbare Karten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Zwei Abfragefenster konnten gleichzeitig offen sein, Entscheidungen liefen parallel |
| <picture><img src="https://img.shields.io/badge/Daten-14B8A6?style=flat-square" alt="Daten"></picture> | Dateien wurden über einen festen Zwischennamen gespeichert, den ein anderer Benutzer vorab anlegen konnte; Schreibfehler blieben unbemerkt |
| <picture><img src="https://img.shields.io/badge/Daten-14B8A6?style=flat-square" alt="Daten"></picture> | Kaputte Einstellungen, Regeln oder Mitteilungen wurden stillschweigend überschrieben, jetzt bleibt eine Kopie „.corrupt-…“ |
| <picture><img src="https://img.shields.io/badge/Sicherung-10B981?style=flat-square" alt="Sicherung"></picture> | Wiederherstellen und Leeren liefen weiter, auch wenn die Sicherheitskopie davor fehlschlug |
| <picture><img src="https://img.shields.io/badge/Sicherung-10B981?style=flat-square" alt="Sicherung"></picture> | Eine Sicherung konnte beim Wiederherstellen den Schutz ausschalten oder Netzwerkpfade für Ton und Sicherungsordner setzen |
| <picture><img src="https://img.shields.io/badge/Sicherung-10B981?style=flat-square" alt="Sicherung"></picture> | Alte Sicherungen wurden nach Name statt nach Datum aufgeräumt und konnten die gerade erstellte löschen |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Die geprüfte Update-Datei konnte zwischen Prüfung und Start ausgetauscht werden |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Das Rechtsklick-Menü im Protokoll war immer Spanisch |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | In der Update-Mitteilung standen auf Englisch die deutschen Punkte |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Einstellungen → Allgemein zeigte Teile auf Englisch, wenn Oberflächen- und gespeicherte Sprache auseinanderliefen |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | Der Deinstaller entfernt jetzt auch den optionalen Dienst |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | Autostart mit Adminrechten aus einem Ordner, in den jedes Programm schreiben darf, ist gesperrt (bestehende Aufgaben werden entfernt) |
| <picture><img src="https://img.shields.io/badge/Kleinigkeiten-64748B?style=flat-square" alt="Kleinigkeiten"></picture> | Die Länder-Tabelle wird mit Größengrenze geladen, ein Fehlschlag hängt nicht mehr bis zum Neustart |
| <picture><img src="https://img.shields.io/badge/Kleinigkeiten-64748B?style=flat-square" alt="Kleinigkeiten"></picture> | Zeitangaben im Sperrprotokoll hingen von der Spracheinstellung von Windows ab |

</details>

## 1.0.0

- Gimbo Wall gehört jetzt zur Gimbo-Familie: Fork von CyberWall 2.5.5 (CyberGems, GPL-3.0), Oberfläche und Funktionen unverändert übernommen
- Neuer Name überall: Programm, Fenster, Infobereich, Installer, Dienst, Regeln der Windows-Firewall (`GimboWall-…`) und geplante Aufgaben
- Neues Icon und Logo im Gimbo-Stil (Mauer auf Indigo), neue Bilder im Installer
- Updates kommen von GitHub `Hiarni/Gimbo-Wall` (Setup und portable ZIP, Prüfung mit SHA-256)
- „Über“ und das Menü im Infobereich zeigen die weiteren Gimbo-Apps statt der CyberGems-Apps, der Spenden-Knopf (führte zu CyberGems) ist entfernt
- Eigener Datenordner `%ProgramData%\GimboWall`, Sicherungen heißen jetzt `.gwbackup`
- Setup auf Deutsch und Englisch, mit eigener App-Kennung (stört eine CyberWall-Installation nicht)
