<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="CHANGELOG.en.md">English</a>

</div>

# Änderungen

## 3.2.1

- Windows Defender und SmartScreen werden nie mehr festgehalten: ihr Cloud-Schutz bleibt auch im Modus „Ohne Nachfrage blockieren“ und nach einem Absturz erhalten
- Bricht ein Update ab oder schlägt es fehl, startet Gimbo Wall von selbst wieder im Infobereich. Außerdem sucht es einmal am Tag nach Updates, nicht nur beim Start
- Stehen die Abfragen unten am Bildschirm, kommt eine neue oben in den Stapel: Die schon offene Karte bleibt, wo sie ist, und ein Klick trifft nicht aus Versehen die neue

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-15.svg" alt="15 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Treffen zwei Starts des Schutzes zusammen, leert der zweite keine Einmal-Freigaben mehr und legt keinen zweiten Protokoll-Leser an |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Die Komplettsperre trennt keine Verbindungen auf dem eigenen PC (127.0.0.1) mehr, etwa zu einer lokalen Datenbank |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Einstellungen zurücksetzen oder eine Sicherung zurückspielen, während der Schutz noch startet, schaltet ihn nicht mehr ab |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Einstellungen zurücksetzen“ hebt auch eine Pause der Hinweise auf und behält die Anzahl der Sicherungen, damit keine älteren gelöscht werden |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ist ein Tastenkürzel nach dem Zurücksetzen von einem anderen Programm belegt, bleibt das bisherige aktiv, und die Einstellungen zeigen das richtige |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | „Wieder zulassen“ bei einer fremden Freigabe fragt vorher nach, wie jedes andere Erlauben |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Neuere Meldungen wie „Regeln nicht gespeichert“ werden nach Wichtigkeit sortiert statt ans Ende |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Die schwebende Anzeige hat dieselbe Farbe wie Schild und Taskleiste: orange beim Starten oder simuliert, rot wenn der Schutz aus ist |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Store-Apps zählen nach einem Update nicht doppelt und stehen nicht erneut unter „Neue Programme“ |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Sortieren nach Land ordnet Store-Apps richtig ein |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ein Download, der mittendrin hängen bleibt, bricht nach 30 Sekunden mit einer Meldung ab |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Meldungen, die der Dienst auffrischt, gehen nicht mehr verloren |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation startet die Wiederherstellung über die Aufgabe von Gimbo Wall, statt ein Skript aus dem Datenordner als Admin auszuführen |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation löscht die Kopien zum Öffnen im Editor (GimboWall-Copies) |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Der Bau bricht ab, wenn das Programm selbst nicht gebaut werden konnte, statt ein Setup ohne Programm zu erzeugen |

</details>

## 3.2.0

- Abzeichen in der Taskleiste: Ist der Schutz aus, sitzt ein roter Punkt auf dem Symbol von Gimbo Wall, beim Starten oder ohne Adminrechte ein oranger. Ist alles geschützt, bleibt das Symbol unverändert
- Einstellungen zurücksetzen (Einstellungen → System → Aufräumen): alles auf Standard, mit Rückfrage und vorheriger Sicherung. Regeln, Sprache, Modus, Windows-Dienste und Sicherungsordner bleiben

## 3.1.3

- Fremde Freigaben: Schaltest du eine mit „Regel deaktivieren“ ab, bleibt sie aus. Legt ein Update des Programms sie neu an, schaltet Gimbo Wall sie gleich wieder ab und meldet das kurz, mit „Wieder zulassen“ zum Rückgängigmachen
- Fremde Freigaben von Store-Apps (etwa Microsoft Teams oder Windows Terminal) werden nach einem Update des Programms nicht mehr als neu gemeldet. Statt des langen Ressourcen-Namens steht der Name der App in der Meldung
- Unter „Apps“ bzw. „Programme deinstallieren“ steht bei Gimbo Wall kein Kommentar mehr

## 3.1.2

- Neues Icon ohne das kleine G: in Taskleiste, Startmenü, Setup, Fenstern und README. Windows lädt die Programmsymbole nach dem Update einmal neu, damit nicht das alte stehen bleibt

## 3.1.1

- Abfragen: „Erlauben“ und „Immer erlauben“ werden nicht mehr bei jedem Hinfahren mit der Maus kurz grau. Die Sperre greift nur noch, wenn ein fremdes Fenster unter der ruhenden Maus verschwindet oder sich die Knöpfe unter der Maus verschieben
- Windows Defender meldet keine „Bedrohung“ mehr: Gimbo Wall legt für Defenders eigene Programme keine Sperr-Regeln mehr an (Defender hielt sie für Manipulation). Gesperrt bleiben sie durch die Grundsperre; vorhandene Regeln verschwinden beim nächsten Einschalten

## 3.1.0

- Updates sind jetzt signiert: Gimbo Wall installiert ein Update nur, wenn seine Prüfsumme mit dem Gimbo-Schlüssel unterschrieben ist. Ein übernommenes GitHub-Konto allein kann so kein falsches Update mehr verteilen

## 3.0.3

- Nichts wird mehr abgeschnitten: Die Schnellwahl in „Regel bearbeiten“ bricht bei wenig Platz in eine zweite Zeile um, die Karten der Statistik brechen Titel und Beschreibung um, und das Widget zeigt den Namen der Netzwerkkarte in voller Länge (sehr lange Namen gekürzt mit Tooltip)

## 3.0.2

- Die Details unter dem Verbindungsprotokoll lassen sich nach dem Wiederöffnen aus dem Infobereich wieder mit ✕ schließen und bleiben nicht mehr mit einem alten Eintrag stehen

## 3.0.1

- Schaltest du im Infobereich „Auch Abfragen“ während einer laufenden Pause um, zeigt das Hauptfenster das sofort an (vorher erst nach einem Neustart, bei einer Pause bis zum Neustart)

## 3.0.0

- Neue Update-Meldung im Stil der Abfragen: farbiger Kopf mit Logo, „v2.1.12 → v3.0.0 · Datum“, beim Laden MB und Prozent, darunter die Neuerungen und „und 7 Fehlerbehebungen“. Ist das Update geladen, wird der Kopf grün
- Abfragen und Meldungen gleiten sanft herein, und ein dünner Balken am unteren Rand zeigt die Restzeit: rot, wenn die Abfrage danach blockiert, sonst in der Akzentfarbe
- „Immer erlauben“ wird grün, wenn alle Prüfungen unauffällig sind; heißt die Empfehlung „Genauer ansehen“, bleibt der Knopf neutral
- Ruhemodus: Beim Pausieren der Hinweise im Infobereich lassen sich mit „Auch Abfragen“ auch die Abfragen anhalten. Neue Programme bleiben dann gesperrt und warten unter Benachrichtigungen auf deine Entscheidung
- Regelliste mit Filter „Neu“: zeigt die Regeln der letzten 7 Tage, neueste zuerst; ein Klick macht eine Entscheidung rückgängig
- Rückfragen zum Löschen haben einen roten Kopf und einen Knopf, der sagt, was passiert („Entfernen“, „Löschen“) statt „OK“

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-7.svg" alt="7 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Pfade erscheinen in ihrer echten Schreibweise statt so, wie Windows sie meldet (etwa „c:\users\…“ klein geschrieben) |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Fehlt die Prozessnummer, steht in der Abfrage kein „PID 0“ mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Gibt es die Programmdatei nicht mehr, zeigen Abfrage und Sperr-Meldung ein schlichtes Programmsymbol statt einer leeren Kachel |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Installierte und neue Version stehen einheitlich mit „v“ davor |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | „Das ist neu“ steht ohne eigenen Kasten im Fenster, wie bei den Abfragen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Im Dialog „Sicherung wiederherstellen“ steht der Hauptknopf zuerst, wie in allen anderen Dialogen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Regel bearbeiten“ zeigt keinen „Unbekannten Ort“ mehr, wenn noch keine Verbindung bekannt ist |

</details>

## 2.1.12

- Abfragen und Meldungen ohne doppelten Rahmen: eine einzelne Abfrage ist das ganze Fenster, Einstellungen und Restzeit sitzen in ihrem Kopf. Ab zwei Abfragen kommt die Leiste mit „Alle erlauben“ und „Alle blockieren“ dazu, und die Karten liegen randlos untereinander, getrennt durch eine Linie
- Suchen, Pfad kopieren und Ordner öffnen stehen jetzt am Ende der Pfad-Zeile; dadurch hat der Kopf Platz und „möchte von außen erreichbar sein“ bricht nicht mehr um
- Die Angaben mehrerer Abfragen stehen bündig untereinander, und das Fenster lässt sich auch an der Kopfzeile einer Abfrage verschieben

## 2.1.11

- Neues Aussehen für Abfragen und Meldungen: großes Programmsymbol in einem farbigen Kopf (rot bei eingehenden Verbindungen), darunter alle Angaben als beschriftete Liste (Ziel, Dienst, Land, Signatur, Herausgeber, Eingehend, Bekannt, Pfad), größere Schrift und Meldungen in voller Breite
- Ziele zeigen neben dem Namen immer auch die IP-Adresse, etwa „one.one.one.one (1.1.1.1)“, auf der Startseite, im Verbindungsprotokoll, in der Statistik und bei der Regel

## 2.1.10

- Der Changelog in den Einstellungen zeigt nur noch die aktuelle Version, alle früheren liegen zugeklappt unter „Frühere Versionen“

## 2.1.9

- Nach dem Ausschalten oder Beenden greift der Schutz beim nächsten Einschalten deutlich schneller: Gimbo Wall löscht keine Regeln mehr, die es gar nicht gibt (jeder dieser Aufrufe kostete rund 20 ms, pro Programm bisher sechs statt zwei)
- Scheitert „Datei öffnen“ im Verbindungsprotokoll, erscheint eine Meldung statt nichts

## 2.1.8

- „Internetverbindung getrennt“ kommt erst, wenn auch eine zweite Prüfung 5 Sekunden später scheitert, und jede Prüfadresse hat 5 statt 2,5 Sekunden Zeit

## 2.1.7

- Unter „Neuerungen“ in den Einstellungen stehen nur noch die 5 neuesten früheren Versionen, ältere lassen sich aufklappen
- Zehnte und elfte Sicherheitsprüfung: Ein ausgetauschtes, unsigniertes Programm verliert seine Freigabe, und der Klickschutz gilt auch im Dialog „Programm erlauben?“

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-7.svg" alt="7 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Wird ein erlaubtes, unsigniertes Programm in einem Ordner, den jedes Programm beschreiben darf, ausgetauscht oder plötzlich signiert, wird die Freigabe zurückgenommen und neu gefragt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme auf einem Laufwerk ohne eigenen Buchstaben (als Ordner eingebunden) bekommen eine Abfrage, statt still gesperrt zu bleiben |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Stoppen des Dienstes kann ein noch laufender Durchgang den Schutz nicht mehr wieder einschalten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine Abfragekarte, die kurz vor Ablauf dazukommt, hat mindestens eine Minute Zeit, statt nach wenigen Sekunden gesperrt zu werden |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Erlauben“ im Dialog „Programm erlauben?“ ist gesperrt, solange ein Fenster eines anderen Programms darüber liegt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Kopien für Editor und Explorer (Protokoll, Update der portablen Version) landen in einem eigenen Ordner unter ProgramData, in den nur Admins schreiben dürfen, und lassen sich nicht mehr auf fremde Dateien umbiegen; jede neue Kopie ersetzt die alte |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Pfad beim zuletzt blockierten Programm auf der Startseite zeigt unsichtbare Umkehr-Zeichen sichtbar an |

</details>

## 2.1.6

- Neunte Sicherheitsprüfung, alle Funde sind behoben: „Erlauben“ auf einer Abfragekarte ist gesperrt, solange ein fremdes Fenster darüber liegt
- „Protokoll öffnen“ und das Update der portablen Version funktionieren wieder mit dem geschützten Datenordner

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-17.svg" alt="17 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Erlauben“ auf einer Abfragekarte ist gesperrt, solange ein Fenster eines anderen Programms darüber liegt und Name oder Signatur übermalen könnte |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Höchstens 20 Abfragekarten gleichzeitig, weitere warten unter Benachrichtigungen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine neue Abfragekarte setzt den Countdown der anderen nicht mehr zurück, abgelaufene Abfragen werden wieder gesperrt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine neue Abfragekarte nimmt nicht mehr die Tastatur, und im Dialog „Programm erlauben?“ bestätigt die Eingabetaste nicht mehr |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Erlauben im Reiter „Datenverkehr“ fragt wie überall sonst mit Pfad nach |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Regelliste und Bearbeiten-Dialog zeigen unsichtbare Umkehr-Zeichen im Pfad sichtbar an, wie die Abfragekarte |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Die Grenze von 200 gehaltenen Programmen zählt nur noch wirklich gesetzte Halte-Regeln und lässt sich nicht mehr dauerhaft füllen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Datei mit dem Namen des Datenordners wird beiseitegelegt, statt dass Gimbo Wall still nichts mehr speichert |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Das Notfall-Skript stellt auch die Einstellung für eingehende Verbindungen zurück und beachtet eine Gruppenrichtlinie |
| <picture><img src="https://img.shields.io/badge/Setup-0EA5E9?style=flat-square" alt="Setup"></picture> | Die Deinstallation kurz nach einem Absturz stellt Firewall-Profile und die Windows-Meldung zurück |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Viele Sperr-Meldungen verdrängen keine ungelesene Sicherheitswarnung mehr, zuerst gehen gelesene und einfache Einträge |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Protokoll öffnen“ funktioniert wieder: der Editor bekommt eine Kopie, weil er den geschützten Datenordner nicht lesen darf |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Update der portablen Version legt die geprüfte ZIP-Datei in „Downloads“ und zeigt sie dort |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | „Öffnen“ beim Standard-Sicherungsordner zeigt die Liste zum Wiederherstellen, statt einen Explorer, dessen „Fortsetzen“ den Ordner für alle Programme geöffnet hätte |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | Ein eigener Sicherungsordner, der eine Verknüpfung (Junction) ist oder in einer liegt, wird abgelehnt |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | Nach einer vorgestellten Uhr laufen automatische Sicherungen weiter |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | Uhrzeiten bei Sicherungen haben in jeder Windows-Region einen Doppelpunkt |

</details>

## 2.1.5

- Achte Sicherheitsprüfung, alle Funde sind behoben: Programme ohne Adminrechte können den Datenordner nicht mehr öffnen und darüber keine Regeln mehr löschen
- Der Hinweis bei „Windows Update“ sagt jetzt offen, dass darüber jedes Programm Daten senden und empfangen kann

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-11.svg" alt="11 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Wiederherstellung kann Windows Update und Microsoft-Konto nur noch ausschalten, nie einschalten, und die Freigaben folgen sofort |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Zweimal schnell umschalten lässt die Windows-Update-Freigabe nicht mehr offen, während der Schalter „aus“ zeigt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Löscht ein anderes Werkzeug die Windows-Update-Freigabe, setzt der Selbstcheck sie nach spätestens 5 Minuten neu |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Ein Programm, das sich tausendfach unter neuem Namen kopiert, kann die Windows-Firewall nicht mehr mit Regeln füllen; offene Abfragen räumt das nächste Einschalten auf |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programme von Netzlaufwerken werden jetzt abgefragt und protokolliert statt still gesperrt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Freigabe für ein signiertes Programm auf USB-Stick oder Speicherkarte gilt nicht mehr für eine gefälschte Kopie gleicher Größe |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | IPv6-Adressen in der Regelliste zeigen wieder Land und Flagge |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Nach einem Absturz stellt die Notfall-Aufgabe auch die Windows-Meldung zu blockierten Features und die Firewall-Profile wieder her |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Kann Windows die Autostart-Aufgabe nicht anlegen, gibt es eine Meldung; fehlt sie später, legt Gimbo Wall sie beim Start neu an |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Widget lässt Gimbo Wall nicht mehr abstürzen, wenn es mit Alt+F4 geschlossen und wieder geöffnet wird |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Umschalten von Windows Update im Infobereich löscht keinen eingetippten, noch nicht übernommenen Sicherungsordner mehr |

</details>

## 2.1.4

- Windows Update lädt jetzt wirklich: Windows Update und BITS verbinden sich im Namen des angemeldeten Benutzers, darum griff die Freigabe aus 2.1.3 nie. Der Schalter erlaubt jetzt allen Windows-Diensten Webverbindungen (Port 80 und 443)
- Der Schalter für Windows Update sitzt auf der Startseite jetzt mit Symbol als eigene Kachel neben dem Schutz-Schalter

## 2.1.3

- Windows Update funktioniert wieder, während Gimbo Wall schützt. Neu ist ein Schalter dafür auf der Startseite, im Infobereich-Menü und in den Einstellungen (Gruppe „Windows-Dienste“)
- Zertifikatsprüfung und Internet-Erkennung von Windows sind immer erlaubt, Microsoft-Konto und App-Benachrichtigungen per Schalter. Jede dieser Freigaben gilt nur für ihren eigenen Windows-Dienst

## 2.1.2

- Solange Gimbo Wall schützt, zeigt Windows seine eigene Meldung „Die Windows Defender Firewall hat einige Features dieser App blockiert“ nicht mehr; danach ist sie wieder wie vorher

## 2.1.1

- Sechste und siebte Sicherheitsprüfung, alle Funde sind behoben
- Der Schutz bleibt über Neustart, Absturz und Übergabe an den Dienst erhalten, und ein misslungenes Einschalten wird wiederholt
- Aufräumen löscht keine Regeln für WebView2, Defender oder abgesteckte Laufwerke mehr

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-54.svg" alt="54 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Ein vorab angelegter Datenordner, den ein anderes Programm offen hält, wird nicht benutzt; Gimbo Wall startet erst nach einem Neustart von Windows |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Erlauben“ geht nicht mehr verloren, wenn das Programm genau beim Klicken erneut verbindet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine verlorene Freigabe wird nach 30 Sekunden neu gesetzt |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Herunterfahren übergibt der Dienst den Schutz, statt ihn abzuschalten; jeder Start beginnt geschützt |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Bei einem Absturz übergibt die App an einen laufenden Dienst, statt den PC zu öffnen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Scheitert das Einschalten beim Start, versucht Gimbo Wall es erneut; der Dienst wartet auf die Windows-Firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine von außen geänderte Firewall-Einstellung wird nach spätestens 30 Sekunden statt 5 Minuten zurückgesetzt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Freigabe für „System“ gilt nur noch im lokalen Netz, damit andere Programme sie nicht mitnutzen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Längere Kennung in den Regelnamen, damit kein Programm gezielt eine fremde Freigabe löschen kann |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme mit „core“ im Namen behalten nach dem Abschalten keine Sperre mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Deine ursprünglichen Firewall-Profile werden auch nach einer Übergabe richtig wiederhergestellt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Absturz bleibt die Windows-Überwachung nicht mehr dauerhaft an |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine wiederverwendete Prozessnummer sperrt keine erlaubte Store-App mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programme, die nur mit dem eigenen PC reden, werden nicht mehr abgefragt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Dateinamen können auf der Abfragekarte keine Zeilen oder umgedrehten Text mehr vortäuschen |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Notfall-Aufgabe öffnet den PC nicht mehr, solange Dienst oder App laufen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine befristete Freigabe wird über „Bearbeiten“ nicht mehr dauerhaft, und der Dialog überschreibt keine neueren Entscheidungen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Erlauben“ in Benachrichtigungen und Hinweisen fragt mit vollem Pfad nach |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Schutz einschalten“ in den Benachrichtigungen meldet nur noch echten Erfolg |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | Regeln für WebView2 und Defender werden nach einem Update nicht mehr gelöscht |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | Ein getauschter USB-Datenträger oder eine Verknüpfung auf ein abgestecktes Laufwerk gilt nicht als „Programm fehlt“ |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | Der Hinweis auf fehlende Laufwerke zählt nur noch Laufwerke, die wirklich fehlen |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | „Zuletzt aufgeräumt“ nennt die wirklich entfernten Regeln, und zwei Aufräumläufe überschneiden sich nicht |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Sicherungen vom Aufräumen haben eigene Plätze und verdrängen die Kopie vor „Alle Regeln löschen“ nicht mehr |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Die Sicherung vor dem automatischen Aufräumen friert das Fenster nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein eigener Ton wird als Kopie im geschützten Datenordner abgelegt (WAV oder MP3 bis 2 MB) |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Widget bleibt nach einem Bildschirmwechsel sichtbar und zeigt im Ruhezustand keine alten Kurven |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Statistik: einheitliches Zahlenformat und kein mehrfaches Neuzählen beim Sprachwechsel |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | IPv6-Länder werden nach einem Fehler beim Laden erneut geholt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Nach „Jetzt aktualisieren“ bleibt kein Symbol im Infobereich zurück |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Changelog in den Einstellungen ist beim Öffnen zugeklappt |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Ein Update aus einem alten, eigenen Installationsordner stellt den Dienst auf die neuen Dateien um |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine präparierte Sicherung kann sich nicht mehr als eigene ausgeben oder andere Daten einspielen als die geprüften |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Ein eigener Sicherungsordner muss vor normalen Programmen geschützt sein, sonst nimmt Gimbo Wall den Standardordner |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Wiederherstellen schaltet den Autostart nicht mehr aus |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Kopien vor dem Wiederherstellen verdrängen die Kopie vor „Alle Regeln löschen“ nicht mehr |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Ein misslungenes Wiederherstellen der Regeln meldet den Fehler statt Erfolg |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine langsame Sicherung im Netz hält das Beantworten von Abfragen nicht mehr auf |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf den Text eines Hinweises bringt die App nicht mehr zum Absturz |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Erlauben“ im Verbindungsprotokoll fragt mit Pfad nach |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Fährt die Maus auf eine Abfrage, ist „Erlauben“ kurz gesperrt; ein verschwindendes Fenster kann den Klick nicht umleiten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Viele automatische Sperren auf einmal öffnen höchstens 3 Hinweisfenster |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Alle Regeln löschen“ hat wieder einen Abbrechen-Knopf |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Die gedrückt gehaltene Leertaste schaltet nur noch eine Regel um |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Befristete Freigaben, die erst nach morgen enden, zeigen das Datum |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Doch erlauben“ auf der Startseite trifft immer das angezeigte Programm |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Der Dienst übergibt nur beim Herunterfahren; beim Deinstallieren oder Stoppen stellt er die Firewall wieder her |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine alte Datei mit den ursprünglichen Profilen wird nicht mehr falsch angewendet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Neustart übernimmt Gimbo Wall eine noch bestehende Sperre, der Selbstschutz bleibt an |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Auch per Setup aktualisierte Dienste warten auf die Windows-Firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Freigaben werden nur in der gesperrten Richtung repariert, nicht alle 30 Sekunden neu geschrieben |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Einmal erlauben“ übersteht eine zweite Kopie des Programms |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Sperren einer App beendet keine fremden WebView2-Helfer mit ähnlichem Namen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Protokoll, Statistik und Warnhinweise zeigen Dateinamen und Pfade gefiltert; Shift plus Buchstabe ist kein Tastenkürzel mehr; Länder werden nicht über gleichnamige Dateien geraten |

</details>

## 2.1.0

- Aufräumen: Regeln von Programmen, die es nicht mehr gibt, mit einem Klick entfernen, mit Filter „Programm fehlt“ in der Regelliste und auf Wunsch täglich automatisch, vorher immer eine Sicherung
- Neue Gruppe „Aufräumen“ unter Einstellungen → System: dazu Benachrichtigungen zu entfernten Programmen, Verbindungsprotokoll leeren und alle Regeln löschen an einem Ort
- Fünfte Sicherheitsprüfung, alle Funde sind behoben
- Programme ohne Adminrechte erlangen über Setup, Datenordner oder PowerShell keine Adminrechte mehr, und die Abfragekarte lässt sich nicht mehr mit gefälschten Namen täuschen

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-29.svg" alt="29 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Das Setup installiert immer unter „Programme“; aus einem selbst gewählten Ordner startete Gimbo Wall nach dem Update nicht mehr |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Der Start nach dem Setup geht nicht mehr über Dateizuordnungen, die jedes Programm ändern kann |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation lädt keine PowerShell-Module mehr aus deinem Dokumente-Ordner |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Ein fremdes Programm kann die Deinstallation nicht mehr blockieren, indem es sich als laufende Gimbo Wall ausgibt |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Ein vorab von einem anderen Konto angelegter Datenordner wird beiseitegelegt statt übernommen, damit dort kein Skript als SYSTEM läuft |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Das Notfall-Skript wird nur in einem sicher geschützten Datenordner eingerichtet und ruft netsh und auditpol mit vollem Pfad auf |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Der Dienst startet nur aus einem Ordner, den normale Benutzer nicht ändern können |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Anmelden übernimmt Gimbo Wall sofort, auch wenn der Dienst gerade alle Programme prüft |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Meldungen des Dienstes folgen einem Sprachwechsel ohne Neustart |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Benachrichtigungen des Dienstes gehen nicht mehr verloren, wenn die App gleichzeitig speichert |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ausgeschaltete Firewall-Profile bleiben nach Herunterfahren oder Update ausgeschaltet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall nutzt für PowerShell nur die Module von Windows |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Freigabe für „System“ (Dateifreigaben, z. B. zum NAS) wirkt wieder |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Wirkungslose Freigaben für svchost aus alten Sicherungen werden entfernt, statt als „erlaubt“ zu erscheinen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Einmal erlauben“ für eine zweite Kopie eines Programms schneidet die erste nicht mehr ab |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Übernimmt Gimbo Wall vom Dienst, gelten Regeln, die der Dienst inzwischen zurückgezogen hat |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ist der Windows-Katalogdienst beim Start noch nicht bereit, gelten Windows-Programme nicht mehr als unsigniert |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Das Land einer Regel stammt nur noch aus den Verbindungen dieses Programms, nicht aus einem gleichnamigen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programmnamen aus den Dateiangaben können keine Zeilen, umgedrehten Text oder überlange Namen mehr auf die Karte bringen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Unsichtbare Richtungszeichen im Pfad werden sichtbar angezeigt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Lange Servernamen werden umbrochen statt abgeschnitten, das Ende mit der echten Domain bleibt sichtbar |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Ziel schon von anderen Programmen erreicht“ ist ein neutraler Hinweis statt eines grünen Häkchens |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Trotzdem erlauben“ auf der Startseite zeigt den vollen Pfad des Programms |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Regelliste wertet das Protokoll nicht mehr bei jedem Tastendruck neu aus |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Viele oder große Dateien im Sicherungsordner frieren Einstellungen und Wiederherstellen nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Eine Profiler-Variable lässt Gimbo Wall nicht mehr den Start verweigern, was nur den Schutz abgeschaltet hätte |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Releases kommen nur noch von main, Aktionen und Inno Setup sind auf feste Stände festgelegt |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Die Release-Notizen sagen, dass die portable Version in einen geschützten Ordner gehört |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Datenschutz und README nennen Rückwärts-DNS in Protokoll und Statistik und was die Deinstallation zurücksetzt |

</details>

## 2.0.3

- Vierte Sicherheitsprüfung, alle Funde sind behoben
- Programme ohne Adminrechte können den Dienst nicht mehr zur Abgabe bringen, keinen Code mehr einschleusen und erlaubte Programme nicht mehr unbemerkt austauschen
- Die portable Version startet mit Adminrechten nur noch aus einem geschützten Ordner wie C:\Program Files
- „Schnell sperren“ fragt nach, Grafiken und Listen laufen ruhiger

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-30.svg" alt="30 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Eine ohne Adminrechte gestartete Gimbo Wall bringt den Dienst nicht mehr dazu, den Schutz abzugeben |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Umgebungsvariablen können keinen fremden Code mehr in die Gimbo Wall mit Adminrechten laden |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Mit Adminrechten startet Gimbo Wall nur noch aus einem geschützten Ordner, damit niemand ihre Dateien austauschen kann |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Ist der Datenordner auf einen anderen Ordner umgeleitet, startet Gimbo Wall nicht und richtet kein Notfall-Skript ein |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein Programm mit gefälschtem Elternprozess bekommt keine Freigabe mehr für Edge |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Einmal erlauben“ endet auch, wenn Gimbo Wall das Programm nicht beobachten kann |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Startet während „Einmal erlauben“ eine weitere Kopie desselben Programms, fragt Gimbo Wall für sie nach |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine präparierte Sicherung kann svchost oder System nicht mehr freigeben |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Git-Helfer wie ssh und curl werden nur noch mitfreigegeben, wenn Git unter „Programme“ liegt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Profile, die du inzwischen eingeschaltet hast, schaltet der Dienst beim Herunterfahren nicht mehr aus |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Profile unter einer Gruppenrichtlinie werden beim Ausschalten nicht mehr lokal ausgeschaltet |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Freigaben für Store-Apps gelten nur noch für deren berechnete Kennung, nicht für einen Eintrag in der Registry des Benutzers |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein erlaubtes Programm lässt sich nicht mehr unbemerkt austauschen, auch wenn Größe und Datum gleich bleiben |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Signaturprüfung erlaubter Programme läuft auch, wenn nur der Dienst schützt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Programme mit „GimboWall“ im Pfad sind nicht mehr von der Signaturprüfung ausgenommen |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Gimbo Wall löscht beim Start keinen Ordner mehr, den ein anderes Programm umlenken könnte |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Freigaberegeln, die schon vor Gimbo Wall bestanden und jedes Programm oder einen Benutzerordner erlauben, werden einmal gemeldet |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Engine-Sperre ist auch unter der Windows-Richtlinie „Besitzer = Ersteller“ richtig geschützt |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | „Schnell sperren“ fragt nach, und die Zeilen springen nicht mehr unter der Maus weg |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Die Liste unter Datenverkehr wird nur noch einmal pro Sekunde erneuert, Klicks gehen nicht mehr verloren |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Der Spitzenwert nennt den gewählten Zeitraum statt immer 60 Sekunden |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Die Verkehrsgrafiken zeichnen beim Weiterschieben nicht mehr ständig alles neu |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Das Widget zeigt bei Komplettsperre und offline keine Kurven und Spitzenwerte mehr |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Fenster bleibt nach geänderter Auflösung, Remote-Verbindung oder abgestecktem Monitor erreichbar |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Nach einem Designwechsel haben die Reiter-Symbole die richtige Farbe |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Zeitangaben der Benachrichtigungen werden beim Öffnen aufgefrischt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ohne Internet startet Gimbo Wall keine Namensabfragen mehr |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Update der Länderdaten lässt die Verbindungsliste nicht mehr hängen |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Meldungen des Dienstes erscheinen in deiner Sprache |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Statuszeile sagt, wenn der Gimbo-Wall-Dienst den PC schützt |

</details>

## 2.0.2

- Dritte Sicherheitsprüfung, alle Funde sind behoben
- Programme ohne Adminrechte können sich nicht mehr als WebView2-Helfer freischalten, den Schutz blockieren oder über Gimbo Wall Adminrechte bekommen
- Nach einem Zurücksetzen der Windows-Firewall bleibt der PC online

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-20.svg" alt="20 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein Programm, das sich als WebView2-Helfer ausgibt, bekommt keine Freigabe einer anderen App mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Zurücksetzen der Windows-Firewall stellt der Selbstcheck auch DNS, DHCP und die eigenen Regeln wieder her, statt den PC offline zu lassen |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Ein Programm ohne Adminrechte kann die Übernahme des Schutzes nicht mehr blockieren |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Der Dienst tritt nur noch für die echte Gimbo Wall zur Seite, nicht für eine Datei mit gleichem Namen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Das Notfall-Skript lässt sich nicht mehr durch einen belegten Namen täuschen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Datei öffnen und Ordner zeigen starten kein fremdes Programm mehr mit Adminrechten |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Das Absichern des Datenordners lässt sich nicht mehr auf einen anderen Ordner umlenken |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Entscheidung für Git überschreibt keine eigenen Regeln für Gits curl, ssh und Helfer mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ausschalten stellt auch Firewall-Profile wieder ab, die vorher aus waren |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Freigabe geht nicht mehr an ein anderes Programm, das die Prozessnummer inzwischen übernommen hat |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Einmal erlauben trennt die erste Kopie eines Programms nicht mehr, wenn eine zweite startet |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programme mit „GimboWall“ im Pfad werden normal abgefragt und protokolliert |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beenden während „Alle löschen“ oder „Wiederherstellen“ wartet, bis alle alten Regeln entfernt sind |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Alle löschen“ und „Wiederherstellen“ warten auf einen laufenden Moduswechsel, statt still nichts zu tun |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Fremde Sicherungen in einem eigenen Ordner verhindern keine eigenen automatischen Sicherungen mehr |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Die Update-Prüfung lässt das Fenster nicht mehr kurz hängen |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Der Update-Hinweis zeigt nie den Setup-Absatz statt der Neuerungen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Benachrichtigungen behalten nach einem Neustart ihre letzte Zeit |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Schlafende Netzlaufwerke halten Abfragen nicht mehr auf |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Statistik „Gesamt“ bleibt nach einer falsch gestellten Uhr nicht mehr leer |

</details>

## 2.0.1

- Zweite Sicherheitsprüfung, alle Funde sind behoben
- Eine abgelaufene Abfrage kann keine Erlaubnis mehr in eine Sperre verwandeln
- Massenänderungen an Regeln laufen im Hintergrund, Sicherungen aus fremden Ordnern sind wieder sichtbar

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-25.svg" alt="25 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine abgelaufene Abfrage überschreibt keine Erlaubnis mehr, die inzwischen anderswo gegeben wurde, und keinen Moduswechsel |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Installierte und portable Version laufen nicht mehr gleichzeitig; ein Nachahmer ohne Adminrechte kann den Start weiter nicht verhindern |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Ein vorab belegter Erkennungsname anderer Art bringt Gimbo Wall beim Start nicht mehr zum Absturz |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Trotzdem erlauben“ auf der Startseite gibt nicht mehr alle Windows-Dienste auf einmal frei |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Beenden geht der Schutz nur an den Dienst, wenn er wirklich läuft |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine befristete Erlaubnis, die im Dialog auf Blockieren gestellt wird, läuft nicht mehr ab und hebt die Sperre nicht mehr auf |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Alle Regeln löschen“ speichert nur noch einmal und behält Einmal-Freigaben |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Moduswechsel, Löschen und Wiederherstellen laufen im Hintergrund, das Fenster friert nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Das Rechtsklick-Menü trifft immer die angeklickte Regel, auch wenn sich die Liste währenddessen ändert |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein Doppelklick auf den Schalter schaltet nicht mehr zweimal und öffnet keinen Dialog |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Sicherungen in einem eigenen Ordner, die nicht auf diesem PC entstanden sind, erscheinen wieder, als fremd markiert und nie vorausgewählt |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine Sicherung, die bei offenem Dialog ausgetauscht wird, wird nicht mehr angewendet |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Konnten wiederhergestellte Einstellungen nicht gespeichert werden, gibt es eine Warnung statt einer Erfolgsmeldung |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine wiederhergestellte Textgröße und Widget-Einstellungen wirken sofort |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Strg+C, Strg+F, Pos1 und Ende wirken nur noch auf dem Reiter Firewall |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Im Feld für globale Tastenkürzel lassen sich alle Kombinationen aufnehmen, ohne dass App-Kürzel auslösen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Länderfilter verschwindet nicht mehr unsichtbar mit der Suchleiste |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Warnung zu einer nicht zurückgesetzten Firewall-Einstellung kommt auch bei minimiertem Start sofort |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Fünf Länderflaggen werden richtig gezeichnet (Honduras, Nicaragua, El Salvador, Puerto Rico, Neuseeland) |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Nach einem Sprachwechsel stimmen die Tagesüberschriften im Verbindungsprotokoll |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Benachrichtigungen werden bei jedem Wiederholungsversuch nicht mehr neu gespeichert |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Die Liste „Aktivste Programme“ sagt ehrlich, dass sie auch Datenträgerzugriffe zählt, und misst auch geschützte Programme |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Der Graph läuft weiter, wenn die Netzwerkverbindung weg ist |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Eine Anmeldeseite im Hotel-WLAN gilt nicht mehr als „online“ |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Programme auf Netzlaufwerken werden nicht mehr alle 30 Sekunden abgefragt |

</details>

## 2.0.0

- Sicherheitsprüfung des ganzen Programms, alle Funde sind behoben
- Programme ohne Adminrechte können Gimbo Wall nicht mehr am Start hindern, den Dienst nicht mehr täuschen und keine Sicherungen unterschieben
- Der Infobereich zeigt den Schutz jetzt genau wie das Hauptfenster, auch wenn Windows die Sperre nicht anwendet
- Neue Meldung, wenn Regeln nicht gespeichert werden konnten

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-27.svg" alt="27 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Ein Programm ohne Adminrechte konnte den Start von Gimbo Wall verhindern, indem es dessen Erkennungsnamen vorher belegte |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme mit „&“ oder „'“ im Pfad wurden nach „Immer erlauben“ für immer still gesperrt, weil der Pfad falsch gelesen wurde |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Infobereich-Menü und -Symbol zeigten „Schutz aktiv“, auch wenn Windows die Sperre gar nicht anwendete (z. B. per Gruppenrichtlinie) |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Schalter im Infobereich-Menü umging die Prüfungen des Hauptfensters: keine Warnung bei Fehlern, falscher Stand, wenn der Dienst schützt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Alle immer erlauben“ erlaubte bei zwei Karten auch eine, die außerhalb des Bildschirms lag |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Der große Servername auf der Abfragekarte wird nur noch gezeigt, wenn er wirklich zur IP gehört; ein fremder Server konnte sich z. B. „update.microsoft.com“ nennen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein gefälschter WebView2-Startparameter konnte einen ausdrücklich gesperrten Edge freischalten |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Beenden der App mit laufendem Dienst war der PC bis zu 5 Sekunden ungeschützt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein fremdes Programm konnte den Dienst glauben lassen, die App laufe, sodass er nicht schützte |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Der Ersatzweg für den Autostart legte seine Aufgabendatei im beschreibbaren Temp-Ordner ab; jetzt im geschützten Datenordner |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Untergeschobene Sicherungen in einem eigenen Sicherungsordner erscheinen nicht mehr in der Liste und verdrängen keine echten |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Konnten Regeln nicht gespeichert werden, ging die Änderung beim nächsten Start still verloren; jetzt gibt es eine Meldung |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beim Entfernen einer Regel wird ihr Originalpfad verwendet, damit die Windows-Regel sicher mit verschwindet |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Erlauben“ im Verbindungsprotokoll erschien auch bei eingehenden Verbindungen, wirkte dort aber nicht |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf eine Rangliste in der Statistik verwarf Zeitraum und Filter und zeigte tausende Einträge |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Store-Apps verloren nach jedem Update „Zuletzt aktiv“ und ihre 7-Tage-Aktivität |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Statistik rechnete im Infobereich alle 5 Sekunden weiter; die Verbindungssuche ruckelte bei großem Protokoll |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Verbindungsprotokoll lädt nach dem Wiederöffnen am nächsten Tag neu |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Regel-Dialog las beim Öffnen manchmal das ganze Protokoll im Vordergrund |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das 7-Tage-Diagramm im Regel-Dialog versprach einen Klick, der nichts tat; sein Tooltip zeigte veraltete Zahlen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Datumsangaben folgen jetzt überall der Sprache von Gimbo Wall statt der Windows-Region |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Abgebrochene Temp-Dateien im Datenordner werden beim Start wieder aufgeräumt |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Die Verlaufsanzeige nach dem Start verbuchte erlaubte Verbindungen als „zuletzt blockiert“ |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Fehlgeschlagene Servernamen-Abfragen blieben bis zum Neustart leer, viele gleichzeitige Abfragen liefen ab |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine selbst eingeschaltete Windows-Überwachung „Filterplattformverbindung“ wurde beim Beenden immer abgeschaltet |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Der Abfrageton konnte gestört klingen, weil sein Speicher zu früh freigegeben wurde |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Etwa 1.000 Zeilen toter oder doppelter Code entfernt, darunter Reste von CyberWall und der spanischen Oberfläche |

</details>

## 1.4.2

- Neue Gruppe „Programm-Update“ unter Einstellungen → System: installierte Version, Stand der letzten Prüfung, „Jetzt prüfen“ und bei einem Update „Jetzt aktualisieren“ mit den Neuerungen
- Der Changelog ist eingebaut: Neuerungen und Fehlerbehebungen jeder Version direkt in den Einstellungen, auch ohne Internet
- Helles Design gedämpft: kein reines Weiß mehr, klarere Ränder, dunklere Nebentexte und sattere Abzeichen

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-2.svg" alt="2 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Diamant-Symbol unter „Über“ und der Eintrag „Webseite“ im Mehr-Menü und im Infobereich führten noch zur Liste aller Gimbo-Apps; entfernt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Im hellen Design war die Beschriftung der gewählten Design-Kachel fast weiß und damit unsichtbar, der Rand der übrigen Kacheln ebenso |

</details>

## 1.4.0

- Textgröße per Schieberegler von 100 bis 150 % in 5er-Schritten
- Infobereich-Menü aufgeräumt: Modus direkt umschalten, Zahlen von heute im Kopf, Zahl der neuen Benachrichtigungen; die drei Seiten-Einträge sind entfallen
- Startseite zeigt die Zahlen von heute und die zuletzt blockierte Verbindung mit „Doch erlauben“
- Regel bearbeiten zeigt die Aktivität der letzten 7 Tage, das zuletzt erreichte Ziel und springt zu allen Verbindungen des Programms
- Die Anfrage zeigt, ob Programme desselben Herausgebers schon erlaubt sind und wie viele andere Programme das Ziel schon erreicht haben
- Statistik zum Anklicken: ein Balken im Verlauf zeigt die Verbindungen dieser Stunde oder dieses Tages, eine Zeile in den Ranglisten die Verbindungen des Programms oder Ziels
- Leere Seiten erklären, was dort erscheint; bei einem Filter ohne Treffer gibt es „Filter zurücksetzen“
- Helles Design mit besseren Kontrasten

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-8.svg" alt="8 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | Bei eingehenden Verbindungen stand im Detailbereich der Absender unter „Ziel“ und der eigene Port unter „Von“; jetzt „Gegenstelle“ und „An Port 443 (HTTPS)“ |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Im hellen Design war die Erlaubt-Zahl in Mintgrün kaum lesbar |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Die Leiste hinter den Prozentbalken war in keinem Design zu sehen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Knöpfe im Detailbereich der Verbindungen waren im hellen Design kaum zu sehen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Grauer Text im hellen Design hatte zu wenig Kontrast |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Infobereich-Menü zeigte noch das Technik-Abzeichen „WFP“ |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Englische Überschriften der Statistik waren teils klein-, teils großgeschrieben |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | „1 Einträge“ statt „1 Eintrag“ |

</details>

## 1.3.0

- Zehn neue Töne für Anfragen: Marimba, Kalimba, Kristall, E-Piano, Harfe, Aufstieg, Blubb, Sonar, Glöckchen, Klopfen
- Textgröße einstellbar (100 bis 150 %) für alle Fenster, Menüs und Anfragen; die kleinsten Schriften sind größer
- Verbindungen mit Detailbereich: wer entschieden hat, Ziel mit Hostname und Dienst, Protokoll, lokaler Port, Signatur und Versuche heute; Liste nach Tagen, Filter für Richtung und Zeitraum
- Statistik mit Verlauf je Stunde oder Tag, häufigsten Diensten und Zielen, meistblockierten und neuen Programmen
- Das Verbindungsprotokoll hält 30 Tage (höchstens 20 MB) und speichert zusätzlich Protokoll, lokalen Port und wer entschieden hat
- Regelliste übersichtlicher: Name groß, darunter Herausgeber und Pfad, neue Spalte „Zuletzt aktiv“
- Rechtsklick-Menüs aufgeräumt und einheitlich: Erlauben oder Blockieren, befristet erlauben, Verbindungen zeigen, Regel öffnen, Filter, Adresse nachschlagen; Enter bearbeitet, Entf entfernt
- Regel bearbeiten zeigt Details: angelegt am, Herausgeber, Version, befristet bis und was danach gilt
- Die Anfrage zeigt den Hostnamen als Ziel
- Kopfzeile ohne Technik-Abzeichen, Fußzeile mit Schutzstatus und Zahl der Regeln; Menü „Mehr“ nur noch mit Hilfe, Updates, Über und Beenden

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-12.svg" alt="12 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | Ein Rechtsklick im Verbindungsprotokoll öffnete das Menü der Regeln, und dessen Befehle wirkten auf die Regel, die auf der Firewall-Seite markiert war |
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | Das Menü im Protokoll wirkte auf die zuvor markierte Zeile statt auf die angeklickte |
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | IPv6-Adressen wurden ohne Klammern gespeichert, der Port ließ sich nicht sicher abtrennen |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | „30 Tage“ und „Alles“ zeigten meist nur wenige Tage, weil das Protokoll nach 4000 Einträgen gekürzt wurde |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | „Zurücksetzen“ in der Statistik löschte unbemerkt das ganze Verbindungsprotokoll; Löschen geht jetzt nur noch unter Verbindungen |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Die Statistik las und zählte das Protokoll alle 5 Sekunden im Vordergrund; jetzt nur bei neuen Einträgen und im Hintergrund |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Spanischer Rest „ev.“ hinter den Zahlen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beim Ändern einer Regel gingen Anlagedatum, Version und Herausgeber verloren |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Blockieren“ im Datenverkehr sperrte ohne Rückfrage und erschien auch bei schon blockierten Programmen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | In die Felder für Tastenkürzel ließ sich über den Rechtsklick beliebiger Text einfügen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Menü „Mehr“ führte Einträge doppelt, die schon als Reiter oder Knopf da sind, und „…“ ohne Fenster dahinter |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Infobereich: „Hilfe“ stand in „Hilfe“, „verstecken“ statt „ausblenden“, Namen wichen von den Reitern ab |

</details>

## 1.2.0

- Sechs Töne für Anfragen zur Auswahl (Glocke, Zweiklang, Tropfen, Glas, Doppelpiep, Sanft) oder eine eigene Datei, mit Probehören
- Wartezeit der Anfrage von 30 Sekunden bis 1 Stunde oder unbegrenzt
- „Erneut fragen“: Eine ohne Entscheidung geschlossene Anfrage kommt nach 5, 15, 30 oder 60 Minuten wieder, auch wenn das Programm es nicht noch einmal versucht
- Anfrage mit Entscheidungshilfe: ein Prüfkasten zeigt Signatur, Erreichbarkeit von außen, Ziel und Pfad, darunter die Einschätzung „Unauffällig“ oder „Genauer ansehen, bevor du erlaubst“
- Hinweise am Bildschirm und das Update-Fenster im selben Kartenstil wie die Anfrage
- Startseite mit großer Statuszeile: „Geschützt“ mit der Zahl erlaubter und blockierter Programme
- Aussehen wie die anderen Gimbo-Apps: Einstellungen in Reitern (Allgemein, Anfragen, Hinweise, System, Sicherungen), graue Symbole, Akzentfarbe Indigo wie das App-Symbol
- „Weitere Gimbo-Apps“ entfernt (Infobereich, Über-Seite, Einstellung)
- Menü im Infobereich aufgeräumt: Einstellungen und Hilfe stehen zusammen unten
- Tiefenprüfung des ganzen Programms: Firewall-Dienst, Regeln, Anfragen, Sicherungen, Update und Installer, alle Funde behoben (Liste unten)

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-50.svg" alt="50 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Autostart ließ sich bei installiertem Gimbo Wall nicht einschalten („Autostart nicht möglich“), und 1.1.0 entfernte eine vorhandene Autostart-Aufgabe: Der Schutz des Programmordners wurde falsch erkannt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Befristet erlauben“ bei einer dauerhaft erlaubten Regel machte daraus eine ablaufende Regel, die danach gelöscht wurde; der Eintrag erscheint nur noch bei gesperrten oder schon befristeten Regeln |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Windows-Programme wie ping oder notepad galten nur wegen ihres Ordners als vertrauenswürdig; jetzt prüft Gimbo Wall ihre echte Signatur im Windows-Katalog und zeigt den Herausgeber |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Lange Programmpfade auf der Abfrage schnitten ausgerechnet den Programmnamen ab, jetzt bricht der Pfad um |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Beschreibung im Kopf der Benachrichtigungen war auf Deutsch abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Richtung, PID und Land in der Verbindungsliste waren abgeschnitten („Ausgehen…“) |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Bei kleinem Fenster verschwand die Zahl der Einträge im Verbindungsprotokoll, jetzt gibt die Suchzeile Platz ab |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Titel in den Einstellungen (etwa „Tastenkürzel für das Widget“) wurden bei kleinem Fenster abgeschnitten, jetzt brechen sie um |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Zeile „Programme · IPs“ in der Statistik und der Hinweis zur ersten Verbindung wurden abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Hilfe und häufige Fragen öffneten immer die englische Seite, jetzt die in der Sprache der Oberfläche; „Changelog“ zeigt den ganzen Verlauf statt nur das neueste Release |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Lief der Windows-Dienst, zeigte die Startseite „Schutz aus“ mit grünem Punkt; jetzt „Geschützt“ mit „Vom Dienst gesteuert“ |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Fußzeile meldete immer „Administratorrechte aktiv“, auch ohne Adminrechte |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Die Statistik zeigte „Ausgehend (Outbound)“ und auf Englisch „Outbound (Outbound)“; jetzt nur noch „Ausgehend“ und „Eingehend“ |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Anfrage von svchost.exe sperrte den Windows-Diensthost ganz: DNS, DHCP und Zeitabgleich fielen für alle Programme aus, eine Remotedesktop-Verbindung riss ab. Der Diensthost wird nie mehr pauschal gesperrt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programm und Dienst konnten gleichzeitig glauben, die Firewall zu steuern; dabei gingen erlaubte Regeln verloren |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | War die Windows-Firewall selbst ausgeschaltet oder per Gruppenrichtlinie übersteuert, zeigte Gimbo Wall trotzdem „Geschützt“; jetzt schaltet es sie wieder ein oder warnt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach dem Ruhezustand konnte die Notfall-Wiederherstellung bei laufendem Schutz alle Sperren löschen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Wechsel zwischen Programm und Dienst stand der PC kurz offen, und gab das Programm nach einer Minute auf, schützte niemand mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach Aus und Ein wurden zurückgehaltene Programme nicht mehr gesperrt, solange ihre Anfrage offen war |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein Programm mit dem Namen einer Defender-Datei in einem beliebigen Ordner „Windows Defender“ wurde ohne Anfrage erlaubt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme auf einem zweiten Laufwerk (etwa Volume 10 statt 1) oder einem frischen USB-Stick bekamen den falschen Pfad |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Angenommene Verbindungen von außen wurden als ausgehend abgefragt, die Freigabe öffnete dann die falsche Richtung |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine gesperrte Store-App trennte auch die Verbindungen eines gleichnamigen anderen Programms |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Befristet erlauben“ bei einer gesperrten Regel löschte die Sperre nach Ablauf; jetzt kommt die Sperre zurück |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Speichern“ im Bearbeiten-Fenster machte eine befristete Freigabe dauerhaft und eine Richtung, die beim ersten Versuch fragen sollte, zur stillen Sperre |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Nach dem Schließen des Programms konnte der Dienst eine veraltete Regelliste speichern und die Regeln der ganzen Sitzung löschen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Modus-Auswahl zeigte nach jedem Start „Fragen“; Schutz aus und wieder an hob dann still die Komplettsperre auf |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Leertaste hielt das Diagramm an, statt Schalter und Regeln umzuschalten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Nach jedem Aktualisieren sprang die Auswahl auf die erste Zeile, Strg+C kopierte dann den falschen Pfad |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Einstellungen hingen beim Öffnen, und die Wiederherstellung einer Sicherung fror das Fenster einige Sekunden ein |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Update-Knopf blieb im hellen Design dunkel, die PID-Spalte sortierte als Text, die Suche mit einem Zeichen behielt den alten Filter |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | „None“, „Offline“, „Unknown“ und „apps“ standen in der deutschen Oberfläche noch auf Englisch |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Wurde ein in der laufenden Sitzung erlaubtes Programm später ausgetauscht, blieb die Freigabe bestehen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Kurz nach einer Entscheidung kam für dasselbe Programm eine zweite Anfrage |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Erneut fragen“ zeigte die Anfrage auch bei Komplettsperre oder ausgeschaltetem Schutz |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Die Anfrage zeigte „Unauffällig“, bevor alles geprüft war, und die Signaturprüfung großer Programme ließ das Fenster stocken |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Karten änderten nach dem Klickschutz noch ihre Höhe, die Knöpfe rutschten unter den Mauszeiger |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Ein unbekanntes Design aus einer Sicherung ließ Gimbo Wall bei jedem Start abstürzen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine Sicherung konnte einen Netzwerkpfad über einen Umweg einschleusen und den Schutz still auf „Aus“ stellen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine Sicherung nur mit Einstellungen löschte beim Wiederherstellen alle Regeln |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine kurz gesperrte Datei (Virenscanner, Sicherungsprogramm) galt als kaputt und wurde mit Leerwerten überschrieben |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Die portable Version installierte beim Update still eine zweite Kopie unter „Programme“; jetzt lädt sie das ZIP |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Updates wurden in einen Ordner geladen, den jedes Programm ändern kann, und nie gelöscht; jetzt im geschützten Datenordner, alte werden entfernt |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Links öffneten den Browser mit Administratorrechten |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Die Autostart-Prüfung übersah den Besitzer des Ordners und übergeordnete Ordner, die andere umbenennen konnten |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | install.ps1 richtete den Dienst mit Systemrechten auch aus einem beschreibbaren Ordner ein und meldete Erfolg, auch wenn es scheiterte |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Jedes Update schaltete Autostart und das Desktop-Symbol wieder ein und ließ einen laufenden Dienst gestoppt zurück |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Deinstallation mit laufendem Dienst brach ab, und nach einem Absturz blieb eine Windows-Überwachung eingeschaltet |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Unter „Installierte Apps“ stand die Version im Namen; sie steht jetzt nur in den Details, wie bei den anderen Gimbo-Apps |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall erlaubte jede Datei „GimboWall*.exe“ in seinem Ordner, nicht nur sich selbst |

</details>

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
