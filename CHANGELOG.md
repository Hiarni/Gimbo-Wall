<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="CHANGELOG.en.md">English</a>

</div>

# Änderungen

## 3.5.1

- Kleine Anzeigefehler behoben: Live-Tempo in der Regelliste, Symbole der Benachrichtigungen, Menü im Infobereich

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-3.svg" alt="3 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Das Live-Tempo eines Programms zeigt Laden und Senden untereinander, der zweite Wert wird nicht mehr abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | „Firewall-Schutz wiederhergestellt“, „Autostart ausgeschaltet“ und „Regeln nicht gespeichert“ haben ein Symbol statt eines leeren Kästchens |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Menü im Infobereich ist etwas breiter, Status und Tastenkürzel sind ganz zu lesen |

</details>

## 3.5.0

- Neues Design „Warm“: heller Grund in Leinen und Braun für alle Fenster, Abfragen und Hinweise, wählbar in den Einstellungen

## 3.4.1

- „Inaktiv“ in der Regelliste arbeitet zuverlässig, auch bei sehr vielen Verbindungen und nach Tagen ohne PC
- Datenverkehr und Statistik zählen genauer: auch langsamer Verkehr, kurz laufende Programme und Programme ohne Protokolleintrag

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-9.svg" alt="9 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Inaktiv“ erscheint nach 30 Tagen auch dann, wenn sehr viele Verbindungen protokolliert werden |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Inaktiv“ bleibt sichtbar, wenn der PC einige Tage aus war, und wartet, wenn Aufzeichnungen fehlen |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Auch sehr langsamer Verkehr zählt in der Summe je Programm |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Programme, die nur kurz laufen, erscheinen mit ihrer Datenmenge |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Programme, die Daten übertragen, aber nicht im Protokoll stehen (etwa ein VPN), lassen sich in der Programmauswahl wählen |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Beschädigte Dateien der Datenmengen werden wie alle anderen nach 30 Tagen gelöscht |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Der Hinweis bei großen Uploads kommt nach einem Absturz kein zweites Mal |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Auch ein großer Upload kurz vor Mitternacht wird gemeldet |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Springt die Uhr versehentlich weit vor, gehen Protokoll und Datenmengen nicht verloren |

</details>

## 3.4.0

- Statistik zeigt, wie viele Daten jedes Programm überträgt: Rangliste, Verlauf und Summe der letzten 30 Tage
- Statistik vergleicht mit dem Zeitraum davor, zeigt auf Wunsch nur ein Programm, und Länder und Dienste führen zu ihren Verbindungen
- Regelliste: „Inaktiv“ zeigt erlaubte Programme, die 30 Tage nicht online waren (ab 30 Tagen nach dem Update)
- Auf Wunsch ein Hinweis, wenn ein Programm an einem Tag sehr viel hochlädt

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-39.svg" alt="39 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Ausschalten kommt der frühere Zustand der Windows-Firewall auch dann zurück, wenn sie beim Start noch nicht bereit war |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine eigene Sperre von SmartScreen bleibt nach dem Selbstcheck bestehen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Signatur zählt nur, wenn der PC ihrem Zertifikat vertraut und nicht bloß das Benutzerkonto |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Zulassen“ aus den Benachrichtigungen oder der Regelliste macht eine befristete eingehende Freigabe nicht mehr dauerhaft |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Sperren gelten sofort, auch während eines Abgleichs oder neben einer wartenden Einmal-Freigabe; entzogene Freigaben kommen nicht zurück |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine kurz gesperrte Regeldatei wird nicht mehr mit einem älteren Stand überschrieben, und abgeschaltete fremde Regeln bleiben gemerkt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Aufräumen entfernt keine Regeln mehr, wenn unter dem Laufwerksbuchstaben gerade eine andere Platte steckt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Einmal erlaubte Programme einer Store-App sperren sich nicht mehr gegenseitig; WebView2 klappt auch bei Leerzeichen im Programmnamen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein Doppelklick auf die Flagge filtert nach dem Land; ein aufgehobener Länderfilter zeigt wieder alle Regeln |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Neu“ und „Programm fehlt“ ergeben zusammen keine leere Liste mehr, und die Live-Anzeige zählt alle Programme einer Regel |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Programme auf später entsperrten Laufwerken bekommen Namen und Symbol ohne Neustart |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Geblockte Verbindungen zum eigenen PC fragen nicht mehr nach |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Mehrere hohe Abfragen frieren die App nicht mehr ein, und auf kleinen Bildschirmen ist auch die unterste ganz erreichbar |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Warnungen wie „Herausgeber geändert“ bleiben neben einer Abfrage stehen, und der neueste Hinweis ist immer zu sehen |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Ein zu früher Klick auf „Erlauben“ schließt den Hinweis nicht mehr |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Updates von Programmen bei geschlossener Gimbo Wall werden auch bei neu erlaubten Programmen erkannt und nur einmal gemeldet |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | „Pausiert bis“ nennt den Wochentag, und „vor X Std.“ stimmt auch nach der Zeitumstellung |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Die Kopie des Protokolls können andere Konten am selben PC nicht mehr lesen |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Ein Pfeil im Spaltenkopf zeigt, wonach sortiert ist; Strg+C kopiert den ganzen Eintrag |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Ein geschlossenes Detailfeld springt nicht mehr von selbst auf |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Ein gescheiterter Download der IPv6-Länderliste wird beim nächsten Start wiederholt |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Download und Upload je Programm stimmen: Bisher fehlte der Download, und Schreiben auf die Festplatte zählte als Upload |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Dateifreigaben, etwa Kopieren auf ein NAS, und Netzwerkdienste von Windows haben eine eigene Zeile „System“ |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Verkehr zur eigenen Netzwerkadresse zählt nicht mehr mit |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Ein pausiertes Diagramm behält Maßstab und Adapter, und eine zurückgestellte Uhr hält die Anzeige nicht mehr an |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Die gewählte Zeile bleibt mit der Tastatur erreichbar, obwohl sich die Liste jede Sekunde erneuert |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Unsichtbare Zeichen, mit denen sich Dateien tarnen, sind in Programmnamen zu sehen |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Ein Doppelklick auf das Widget wechselt die Ansicht genau einmal; das Durchsatz-Fenster schließt mit dem zweiten Klick |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Die Mittellinie der Zeitachse trägt den richtigen Wert, leere Hinweisfelder sind weg |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | „Blockiert“ ist jetzt ehrlich beschriftet: „Ohne Freigabe oder gesperrt“ statt „Bedrohungen und Regeln“ |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Das Mausrad ändert beim Scrollen keine Auswahllisten mehr |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Der Autostart meldet Fehler und geht nicht mehr verloren, wenn die App unter einem anderen Administratorkonto läuft |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Das Feld für Tastenkürzel nimmt auch das aktuelle Kürzel auf, statt es auszuführen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine wiederhergestellte, abgelaufene Freigabe öffnet das Programm nicht mehr kurz, und der gesicherte Modus gilt auch beim Wiederherstellen während des Starts |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Nach einem Neustart des Explorers erscheint das Symbol im Infobereich wieder |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein maximiertes Fenster öffnet auf dem Bildschirm, auf dem es zuletzt war |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Suche filtert nie nach einem einzelnen Zeichen, und Treffer nehmen nach einem Designwechsel die neue Farbe an |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Kopiert“ erscheint nur, wenn es geklappt hat; Esc schließt auch Hinweise, die nur „OK“ haben |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Datenmengen haben auf Englisch einen Dezimalpunkt, Tasten heißen auf Deutsch überall „Strg“ und „Entf“ |

</details>

## 3.3.2

- „Erlauben“ und „Blockieren“ in der Glocke gelten nur noch für die Richtung, die gefragt hat
- Sperren und Freigaben von Store-Apps gelten für die ganze App und auch nach Updates
- Sperren gehen nicht mehr verloren, wenn gleichzeitig etwas anderes an der Regel arbeitet
- Bedienung mit der Tastatur: ein Rahmen zeigt, was ausgewählt ist

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-35.svg" alt="35 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Der Selbstcheck merkt auch, wenn etwas eingehende Verbindungen in der Windows-Firewall freigibt, und stellt den Schutz wieder her |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Fällt die Überwachung gesperrter Verbindungen aus, startet sie von selbst neu; eine abgeschaltete Notfall-Aufgabe wird neu angelegt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Einschalten räumt Gimbo Wall eigene Windows-Regeln weg, zu denen es keinen Eintrag oder kein Programm mehr gibt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Verschlüsseltes DNS funktioniert auch, wenn der Schalter für Windows Update aus ist |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Sperren, Erlauben, Einschränken und Entfernen gelten bei Store-Apps für die ganze App und auch nach einem Update |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Sperre bleibt bestehen, auch wenn im selben Moment eine Freigabe abläuft, der Herausgeber geprüft oder WebView2 freigegeben wird |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Einmal erlauben“ hält auch, wenn sich das Programm gerade neu gestartet hat |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Läuft das Zertifikat eines unveränderten Programms ab, behält es seine Freigabe |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Entscheidungen, während ein Virenscanner beim Start die Regeldatei festhält, bleiben erhalten |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beim Aufräumen oder Wiederherstellen vieler Regeln friert das Fenster nicht mehr ein, und Abfragen kommen weiter |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Programme auf verbundenen Netzlaufwerken werden nicht mehr überwacht, ein schlafendes NAS bleibt in Ruhe |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Die Abfrage nennt immer das Programm, das jetzt an diesem Ort liegt, nicht ein früheres mit gleichem Dateinamen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Abfragen kommen auch nach einer zurückgestellten Uhr sofort und bleiben auf ihrem Bildschirm, wenn sie größer werden |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Ein eigener MP3-Ton bleibt nicht mehr stumm, wenn Windows den Media Player nicht hat: dann spielt der eingebaute Ton |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | „Erlauben“ und „Blockieren“ gelten nur für die Richtung, die gefragt hat: Eine eingehende Anfrage öffnet nicht mehr den Weg ins Internet |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Eine offene eingehende Anfrage verschwindet nicht mehr ungesehen, wenn das Programm nach außen schon erlaubt ist |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Hinweise zu Schutz und Herausgeber zeigen ein Schild mit „AKTIV“ oder „WARNUNG“ statt „ONLINE“ oder „OFFLINE“ |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Store-Apps lösen keine falsche Meldung „Programm geändert“ mehr aus, und ihre Freigabe wird als „Store-App“ gemeldet |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Ist die Meldungsdatei gerade gesperrt, gehen weder Meldungen noch Gelesen-Markierungen verloren |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Neue Meldungen zählen auch bei offener Seite als ungelesen, und „Später“ meldet nichts mehr, was schon entschieden ist |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Die Suche ruckelt bei großen Protokollen nicht mehr, und eine nach einem Absturz abgerissene Zeile bremst nichts mehr aus |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Ländernamen erscheinen auch, wenn der erste Start ohne Internet war |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | „Durchschnitt“ zeigt Download und Upload samt Zeitfenster, „Aktive Programme“ zählt über 12 hinaus |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Die Sitzungssumme zählt kein Programm mehr doppelt |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Das Widget zeigt seine Tooltips und ohne Internet kein Grün mehr |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Bei Bedienung mit der Tastatur zeigt ein Rahmen, was ausgewählt ist; Hinweisposition und Statistiklisten gehen auch ohne Maus |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Mit Tab kommt man aus den Feldern für Tastenkürzel und aus der Regelliste wieder heraus |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Wer den Schutz während einer Wiederherstellung ausschaltet, bekommt ihn nicht von selbst wieder eingeschaltet |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine ältere Sicherung hebt keine Sperre einer aktualisierten Store-App mehr auf; Modus und getauschte Tastenkürzel werden richtig übernommen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf die Titelleiste verkleinert das maximierte Fenster nicht mehr, und beim Ziehen bleibt es unter dem Mauszeiger |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf das Symbol im Infobereich wirkt auch neben maximierten Fenstern sofort und holt das Fenster von einem anderen Desktop her |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf das Programmsymbol geht nicht mehr verloren, während Gimbo Wall gerade startet oder sich beendet |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Fenster zeigt sich beim Anmelden auch bei gesperrter Einstellungsdatei, wenn „Minimiert starten“ aus ist |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ein Update wartet, bis Gimbo Wall fertig beendet ist, statt still abzubrechen |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ein über die Glocke gefundenes Update steht auch in Einstellungen und Über; nach dem Wechsel der portablen Version bleibt der Autostart an |

</details>

## 3.3.1

- Jedes Land zeigt seine echte Flagge (aus flag-icons), unbekannte Codes eine neutrale Kachel
- Regeln von Store-Apps, WebView2 und Defender ziehen bei Updates mit, Freigaben von System-Apps gelten nur noch für ihr Paket
- Hält ein Virenscanner beim Start rules.json oder settings.json fest, gehen weder Regeln noch Einstellungen verloren
- Offline Netzlaufwerke und Sicherungsordner frieren das Fenster nicht mehr ein

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-47.svg" alt="47 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Absturz mitten im Einschalten bleibt der PC nicht mehr offline, während der Schutz als aus angezeigt wird |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Die Notfall-Aufgabe läuft nicht endlos weiter, wird bei Bedarf neu angelegt und überschreibt keine eigenen Firewall-Profile |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Wechsel zwischen App und Dienst bleiben erlaubte Programme online, offene Abfragen und die zuletzt eingestellten Profile erhalten |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ausschalten und Beenden frieren das Fenster nicht mehr ein und warten nicht auf eine laufende Notfall-Aufgabe, die Anzeige zeigt sofort „aus“ |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beenden während des Einschaltens oder der Übernahme vom Dienst lässt keine Sperre ohne Besitzer zurück, der Schutz startet beim nächsten Mal wieder |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Der Selbstcheck stellt gelöschte oder abgeschaltete Grundregeln (DNS, DHCP, Zeit, Loopback), die eigene Freigabe und die Windows-Überwachung wieder her |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein hängender netsh-, PowerShell- oder auditpol-Aufruf hält die Firewall nicht mehr an |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Nach dem Update einer Store-App, von WebView2 oder Defender ziehen Regel, Sperre und Länder in den neuen Versionsordner mit |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Freigaben von Windows-Systemprogrammen und Store-Apps gelten nur für ihr Paket und werden beim Sperren, Löschen oder Ablaufen sicher zurückgenommen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Einmal erlauben“ bleibt auf seine Richtung begrenzt, endet sauber und wird auch nach Übergabe, Absturz oder Wiederherstellen nicht dauerhaft |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Sperren, Löschen und Ablaufen werden nicht mehr von der Selbstheilung, einem Abgleich oder einem gleichzeitigen Einschalten mit der alten Freigabe überschrieben |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein ausgetauschtes Programm verliert seine Freigabe, auch wenn es die eigene Datei sperrt oder offen hält, ein teilweise gesperrtes signiertes Programm nicht mehr fälschlich |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine WebView2-Freigabe gilt für neue Versionen nur bei der gemeinsamen Laufzeit unter Programme, Git-Begleitprogramme nur aus dem richtigen Git-Ordner |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ist rules.json beim Start gesperrt, gehen keine Regeln verloren und sie werden nachgeladen, sobald die Datei frei ist, ein kaputter Eintrag kostet nicht mehr die Regeln danach |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Jetzt beenden“, „Dauerhaft machen“ und „Zeitweise erlauben“ handeln nach dem aktuellen Stand der Regel und löschen keine gespeicherte Entscheidung mehr |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Viele eingehende Sperren verdecken die ausgehenden eines Programms nicht mehr, eine neu vergebene Prozess-ID zeigt keine Daten des vorigen Programms |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Die Regelliste wartet nicht mehr auf ein getrenntes Netzlaufwerk, die Suche ignoriert Leerzeichen am Ende |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Karten, die unter den Mauszeiger springen, sperren ihre Knöpfe kurz, damit kein Klick ungewollt „Erlauben“ trifft |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Einmal erlauben“ aus einer alten Abfrage öffnet kein inzwischen gesperrtes Programm, „Alle erlauben“ zählt nur ganz sichtbare Karten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Doch erlauben“ sagt, wenn es auch eingehende Verbindungen erlaubt, Zeitablauf sperrt nur, wenn die Einstellung dann noch an ist |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Hinweise nehmen nicht mehr den Fokus, legen sich nicht übereinander oder auf den Update-Hinweis und schließen sich nicht unter dem Mauszeiger |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Gelöschte oder gelesene Meldungen kommen nicht über den Dienst zurück, Meldungen gehen bei gesperrter Datei nicht verloren |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Bei vielen Sperren und gleichzeitigen Aktionen treffen Klicks die gemeinte Karte, das Öffnen stockt nicht mehr |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Automatisch gesperrte und geänderte Programme melden sich nur einmal, ohne zusätzliche Windows-Benachrichtigung |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Kontextmenü und Knöpfe in den Details wirken auf das gemeinte Programm und tun, was darauf steht |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Große Protokolle blättern, sortieren und filtern flüssig, die Auswahl bleibt beim Aktualisieren |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Nach Absturz oder Stromausfall gibt es keine Scheinprogramme oder abgerissenen Zeilen, ein geleertes Protokoll kommt nicht zurück |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Werte pro Programm bleiben bei Dock, zweitem Adapter oder VPN und treffen nach neu vergebenen Prozessnummern das richtige Programm |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Adapterwechsel, Ruhezustand und Uhrumstellung bringen Diagramm, Summen und Lampen nicht mehr durcheinander, die Liste sortiert sich unter dem Mauszeiger nicht um |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-06B6D4?style=flat-square" alt="Datenverkehr"></picture> | Das Widget öffnet auf dem richtigen Bildschirm an der gespeicherten Stelle, auch bei verschiedener Skalierung, und läuft gleichmäßig |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | „Neue Programme“ zeigt nach dem Kürzen des Protokolls oder einem Update keine lange bekannten Programme mehr, Zeiträume rücken zur vollen Stunde weiter |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Ist settings.json beim Start gesperrt, wartet Gimbo Wall bis zu 30 Sekunden, der Dienst schützt solange weiter, und nichts wird überschrieben |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Der Autostart-Schalter zeigt immer den richtigen Stand und friert nicht ein, eine portable Kopie nimmt der installierten den Autostart nicht mehr |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Der Sicherungsordner wird im Hintergrund geprüft, nur ein vollständiger Pfad gilt, ein leeres Feld nimmt den Standardordner |
| <picture><img src="https://img.shields.io/badge/Einstellungen-84CC16?style=flat-square" alt="Einstellungen"></picture> | Die Schalter für Windows Update und Microsoft-Konto wirken und bleiben stehen, auch wenn das Speichern scheitert |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Sichern, Wiederherstellen und Zurücksetzen frieren bei langsamem oder offline Sicherungsordner das Fenster nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Bei gesperrter rules.json oder settings.json entsteht keine leere Sicherung, und echte werden nicht gelöscht |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Wiederherstellen und Zurücksetzen laufen nicht gleichzeitig, wenden Einstellungen ganz an und melden einen Speicherfehler, Beenden währenddessen bleibt folgenlos |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Sicherungen mit falschem Zeitstempel, klein geschriebenem Namen oder ohne brauchbare Regeln werden richtig behandelt, „Auch Abfragen“ pausieren verdrängt keine Sicherungen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Fenster öffnet nach dem Start im Infobereich maximiert und bei verschiedener Skalierung auf dem richtigen Bildschirm, Größe und Lage bleiben gespeichert |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Infobereich-Symbol und Tastenkürzel holen ein verdecktes Fenster nach vorn, statt es auszublenden, ein Klick auf das Programmsymbol zeigt eine laufende Instanz sofort |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Programme auf Netzlaufwerken, auch offline verbundenen, lassen das Fenster nicht mehr hängen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Erneut prüfen“ bei fehlendem Internet zeigt das neue Ergebnis, nach dem Wiederverbinden erscheint „online“ schneller |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Eintrag „Häufige Fragen“ ist entfernt, er führte ins Leere |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Der Update-Hinweis nimmt Klicks erst nach einer kurzen Wartezeit an, weicht Abfragen aus und erscheint auch nach einer Pause der Hinweise |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Ein Update wartet zuverlässig auf das Stoppen des Dienstes, ersetzt nichts, solange er läuft, und lässt ihn nicht abgeschaltet zurück |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Windows startet den Dienst nach einem Absturz neu, die Deinstallation hängt nicht und lässt die eigene Einstellung für eingehende Verbindungen stehen |

</details>

## 3.2.3

- Beim Beenden fragt Gimbo Wall nach, wenn ohne laufenden Dienst der Schutz wegfallen würde
- Die portable ZIP enthält nur noch das Programm und die nötigen WPF-Dateien
- Das Protokoll filtert bei großen Datenmengen etwa doppelt so schnell
- Programme auf Netzwerkfreigaben halten die Oberfläche nicht mehr an

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-13.svg" alt="13 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Windows Defender aus einem neuen Plattform-Ordner bekommt seine Freigabe statt einer Abfrage |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Blockieren“ trifft nach dem Verrutschen der Karten nicht mehr aus Versehen eine andere Karte |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Infomeldungen verdecken keine offene Abfragekarte mehr, dringende Warnungen erscheinen trotzdem |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Im scrollenden Stapel stimmt die Höhe auch bei verschieden hohen Karten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Abfragekarte, Protokoll und Statistik nennen Ports gleich |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Nach einer Zeit-Freigabe fragt eine nie entschiedene Richtung wieder, statt fest gesperrt zu sein |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Erlauben und Blockieren werden für svchost und Defender nur noch angeboten, wo sie auch wirken |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Wiederherstellung nach einem Absturz greift auch in der Nacht der Zeitumstellung sofort |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Meldungen der Signaturprüfung gehen beim Neustart nicht mehr verloren |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Eine neuere Version ersetzt ein schon heruntergeladenes, noch nicht installiertes Update |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | „Über“ zeigt auch das Ergebnis der automatischen Suche, eine gescheiterte Suche wird nach einer Stunde wiederholt |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Fehlschläge der automatischen Sicherung stehen im Fehlerprotokoll |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Eine abgebrochene Installation startet den Dienst wieder, der PC bleibt geschützt |

</details>

## 3.2.1

- Windows Defender und SmartScreen werden nie mehr festgehalten, ihr Cloud-Schutz bleibt immer erhalten
- Nach einem abgebrochenen oder fehlgeschlagenen Update startet Gimbo Wall wieder im Infobereich
- Gimbo Wall sucht einmal am Tag nach Updates, nicht nur beim Start
- Stehen die Abfragen unten am Bildschirm, kommt eine neue oben dazu, damit kein Klick sie aus Versehen trifft

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-15.svg" alt="15 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Zwei gleichzeitige Starts des Schutzes löschen keine Einmal-Freigaben mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Die Komplettsperre trennt keine Verbindungen auf dem eigenen PC (127.0.0.1) mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Zurücksetzen oder Wiederherstellen während des Starts schaltet den Schutz nicht mehr ab |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Einstellungen zurücksetzen“ beendet auch eine Pause der Hinweise und behält ältere Sicherungen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ist ein Tastenkürzel nach dem Zurücksetzen belegt, bleibt das bisherige aktiv |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | „Wieder zulassen“ bei einer fremden Freigabe fragt vorher nach, wie jedes andere Erlauben |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Neuere Meldungen wie „Regeln nicht gespeichert“ werden nach Wichtigkeit sortiert statt ans Ende |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Die schwebende Anzeige zeigt dieselbe Farbe wie Schild und Taskleiste |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Store-Apps zählen nach einem Update nicht doppelt und stehen nicht erneut unter „Neue Programme“ |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Sortieren nach Land ordnet Store-Apps richtig ein |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Ein Download, der mittendrin hängen bleibt, bricht nach 30 Sekunden mit einer Meldung ab |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Meldungen, die der Dienst auffrischt, gehen nicht mehr verloren |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation führt kein Skript aus dem Datenordner mehr als Admin aus |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation löscht die Kopien zum Öffnen im Editor (GimboWall-Copies) |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Der Bau erzeugt kein Setup mehr, wenn das Programm selbst nicht gebaut werden konnte |

</details>

## 3.2.0

- Abzeichen in der Taskleiste: roter Punkt, wenn der Schutz aus ist, oranger beim Starten oder ohne Adminrechte
- Einstellungen zurücksetzen (Einstellungen → System → Aufräumen), mit Rückfrage und Sicherung; Regeln und Modus bleiben

## 3.1.3

- Mit „Regel deaktivieren“ abgeschaltete fremde Freigaben bleiben aus, auch wenn ein Update sie neu anlegt
- Fremde Freigaben von Store-Apps gelten nach einem Update nicht mehr als neu und zeigen den Namen der App
- Unter „Apps“ steht bei Gimbo Wall kein Kommentar mehr

## 3.1.2

- Neues Icon ohne das kleine G, überall in Windows und im Setup

## 3.1.1

- „Erlauben“ und „Immer erlauben“ werden beim Hinfahren mit der Maus nicht mehr kurz grau
- Windows Defender meldet keine „Bedrohung“ mehr, weil Gimbo Wall keine Sperr-Regeln für Defender mehr anlegt

## 3.1.0

- Updates sind signiert: Gimbo Wall installiert nur Updates, die mit dem Gimbo-Schlüssel unterschrieben sind

## 3.0.3

- Nichts wird mehr abgeschnitten: in „Regel bearbeiten“, in der Statistik und in der schwebenden Anzeige

## 3.0.2

- Die Details unter dem Verbindungsprotokoll lassen sich wieder mit ✕ schließen

## 3.0.1

- „Auch Abfragen“ im Infobereich zeigt sich während einer Pause sofort im Hauptfenster

## 3.0.0

- Neue Update-Meldung im Stil der Abfragen, mit Fortschritt und den Neuerungen
- Abfragen gleiten herein und zeigen die Restzeit als Balken; „Immer erlauben“ wird grün, wenn alles unauffällig ist
- Ruhemodus: Mit „Auch Abfragen“ pausieren auch die Abfragen, neue Programme warten unter Benachrichtigungen
- Regelliste mit Filter „Neu“ für die letzten 7 Tage, Rückfragen zum Löschen mit klarem Knopf

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-7.svg" alt="7 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Pfade erscheinen in ihrer echten Schreibweise statt klein geschrieben |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Fehlt die Prozessnummer, steht in der Abfrage kein „PID 0“ mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Fehlt die Programmdatei, zeigen Abfrage und Sperr-Meldung ein schlichtes Programmsymbol |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Installierte und neue Version stehen einheitlich mit „v“ davor |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | „Das ist neu“ steht ohne eigenen Kasten im Fenster, wie bei den Abfragen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Im Dialog „Sicherung wiederherstellen“ steht der Hauptknopf zuerst, wie in allen anderen Dialogen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Regel bearbeiten“ zeigt keinen „Unbekannten Ort“ mehr, wenn noch keine Verbindung bekannt ist |

</details>

## 2.1.12

- Abfragen ohne doppelten Rahmen; ab zwei Abfragen gibt es „Alle erlauben“ und „Alle blockieren“
- Suchen, Pfad kopieren und Ordner öffnen stehen am Ende der Pfad-Zeile
- Mehrere Abfragen stehen bündig untereinander, das Fenster lässt sich an jedem Kopf verschieben

## 2.1.11

- Neues Aussehen für Abfragen und Meldungen: großes Programmsymbol, farbiger Kopf und alle Angaben als Liste
- Ziele zeigen neben dem Namen immer auch die IP-Adresse

## 2.1.10

- Der Changelog in den Einstellungen zeigt nur die aktuelle Version, frühere sind zugeklappt

## 2.1.9

- Der Schutz greift nach dem Ausschalten oder Beenden beim nächsten Einschalten deutlich schneller
- Scheitert „Datei öffnen“ im Verbindungsprotokoll, erscheint eine Meldung

## 2.1.8

- „Internetverbindung getrennt“ erscheint erst, wenn auch eine zweite Prüfung scheitert

## 2.1.7

- „Neuerungen“ in den Einstellungen zeigt nur die 5 neuesten früheren Versionen
- Zehnte und elfte Sicherheitsprüfung, alle Funde sind behoben

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-7.svg" alt="7 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Wird ein erlaubtes, unsigniertes Programm in einem offenen Ordner ausgetauscht, fragt Gimbo Wall neu |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme auf einem als Ordner eingebundenen Laufwerk werden abgefragt statt still gesperrt |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Stoppen des Dienstes kann ein noch laufender Durchgang den Schutz nicht mehr wieder einschalten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine Abfragekarte, die kurz vor Ablauf dazukommt, hat mindestens eine Minute Zeit |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Erlauben“ im Dialog „Programm erlauben?“ ist gesperrt, solange ein fremdes Fenster darüber liegt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Kopien für Editor und Explorer liegen geschützt und lassen sich nicht auf fremde Dateien umbiegen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Startseite zeigt unsichtbare Umkehr-Zeichen im Pfad des zuletzt blockierten Programms an |

</details>

## 2.1.6

- Neunte Sicherheitsprüfung, alle Funde sind behoben
- „Erlauben“ auf einer Abfragekarte ist gesperrt, solange ein fremdes Fenster darüber liegt
- „Protokoll öffnen“ und das Update der portablen Version funktionieren wieder

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-17.svg" alt="17 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Erlauben“ auf einer Abfragekarte ist gesperrt, solange ein fremdes Fenster darüber liegt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Höchstens 20 Abfragekarten gleichzeitig, weitere warten unter Benachrichtigungen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine neue Abfragekarte setzt den Countdown der anderen nicht mehr zurück |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Neue Abfragekarten nehmen nicht die Tastatur, und Enter bestätigt „Programm erlauben?“ nicht mehr |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Erlauben im Reiter „Datenverkehr“ fragt wie überall sonst mit Pfad nach |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Regelliste und Bearbeiten-Dialog zeigen unsichtbare Umkehr-Zeichen im Pfad an |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Die Grenze von 200 gehaltenen Programmen lässt sich nicht mehr dauerhaft füllen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Datei mit dem Namen des Datenordners wird beiseitegelegt, Gimbo Wall speichert weiter |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Das Notfall-Skript stellt auch eingehende Verbindungen zurück und beachtet Gruppenrichtlinien |
| <picture><img src="https://img.shields.io/badge/Setup-0EA5E9?style=flat-square" alt="Setup"></picture> | Die Deinstallation kurz nach einem Absturz stellt Firewall-Profile und die Windows-Meldung zurück |
| <picture><img src="https://img.shields.io/badge/Benachrichtigungen-6366F1?style=flat-square" alt="Benachrichtigungen"></picture> | Viele Sperr-Meldungen verdrängen keine ungelesene Sicherheitswarnung mehr |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Protokoll öffnen“ funktioniert wieder, der Editor bekommt eine Kopie |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Update der portablen Version legt die geprüfte ZIP-Datei in „Downloads“ und zeigt sie dort |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | „Öffnen“ beim Standard-Sicherungsordner zeigt die Liste zum Wiederherstellen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | Ein eigener Sicherungsordner, der eine Verknüpfung (Junction) ist oder in einer liegt, wird abgelehnt |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | Nach einer vorgestellten Uhr laufen automatische Sicherungen weiter |
| <picture><img src="https://img.shields.io/badge/Sicherungen-F59E0B?style=flat-square" alt="Sicherungen"></picture> | Uhrzeiten bei Sicherungen haben in jeder Windows-Region einen Doppelpunkt |

</details>

## 2.1.5

- Achte Sicherheitsprüfung, alle Funde sind behoben
- Programme ohne Adminrechte können über den Datenordner keine Regeln mehr löschen
- Der Hinweis bei „Windows Update“ sagt offen, dass darüber jedes Programm Daten senden kann

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-11.svg" alt="11 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Wiederherstellung kann Windows Update und Microsoft-Konto nur ausschalten, nie einschalten |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Schnelles Umschalten lässt Windows Update nicht mehr offen, während der Schalter „aus“ zeigt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Löscht ein anderes Werkzeug die Windows-Update-Freigabe, setzt der Selbstcheck sie neu |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Ein Programm, das sich tausendfach kopiert, kann die Windows-Firewall nicht mehr mit Regeln fluten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programme von Netzlaufwerken werden jetzt abgefragt und protokolliert statt still gesperrt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Freigabe für ein Programm auf USB-Stick gilt nicht mehr für eine gefälschte Kopie |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | IPv6-Adressen in der Regelliste zeigen wieder Land und Flagge |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Nach einem Absturz stellt die Notfall-Aufgabe auch Firewall-Profile und Windows-Meldung wieder her |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Eine fehlende Autostart-Aufgabe wird gemeldet und beim Start neu angelegt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die schwebende Anzeige lässt Gimbo Wall nach Alt+F4 und erneutem Öffnen nicht mehr abstürzen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Windows Update im Infobereich umschalten löscht keinen eingetippten Sicherungsordner mehr |

</details>

## 2.1.4

- Windows Update lädt jetzt wirklich: der Schalter erlaubt allen Windows-Diensten Webverbindungen (Port 80 und 443)
- Der Schalter für Windows Update ist eine eigene Kachel auf der Startseite

## 2.1.3

- Windows Update funktioniert wieder, mit eigenem Schalter auf Startseite, im Infobereich und in den Einstellungen
- Zertifikatsprüfung und Internet-Erkennung sind immer erlaubt, Microsoft-Konto und App-Benachrichtigungen per Schalter

## 2.1.2

- Solange Gimbo Wall schützt, zeigt Windows keine eigene Meldung „… hat einige Features dieser App blockiert“

## 2.1.1

- Sechste und siebte Sicherheitsprüfung, alle Funde sind behoben
- Der Schutz bleibt über Neustart, Absturz und Übergabe an den Dienst erhalten
- Aufräumen löscht keine Regeln für WebView2, Defender oder abgesteckte Laufwerke mehr

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-54.svg" alt="54 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Einen vorab angelegten, fremd geöffneten Datenordner benutzt Gimbo Wall nicht |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Erlauben“ geht nicht mehr verloren, wenn das Programm genau beim Klicken erneut verbindet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine verlorene Freigabe wird nach 30 Sekunden neu gesetzt |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Herunterfahren übergibt der Dienst den Schutz, jeder Start beginnt geschützt |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Bei einem Absturz übergibt die App an einen laufenden Dienst, statt den PC zu öffnen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Scheitert das Einschalten beim Start, versucht Gimbo Wall es erneut |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine von außen geänderte Firewall-Einstellung wird nach spätestens 30 Sekunden zurückgesetzt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Freigabe für „System“ gilt nur noch im lokalen Netz, damit andere Programme sie nicht mitnutzen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Längere Kennung in den Regelnamen, damit kein Programm gezielt eine fremde Freigabe löschen kann |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme mit „core“ im Namen behalten nach dem Abschalten keine Sperre mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Deine ursprünglichen Firewall-Profile werden auch nach einer Übergabe richtig wiederhergestellt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Absturz bleibt die Windows-Überwachung nicht mehr dauerhaft an |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine wiederverwendete Prozessnummer sperrt keine erlaubte Store-App mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programme, die nur mit dem eigenen PC reden, werden nicht mehr abgefragt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Dateinamen können auf der Abfragekarte keine Zeilen oder umgedrehten Text mehr vortäuschen |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Notfall-Aufgabe öffnet den PC nicht mehr, solange Dienst oder App laufen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine befristete Freigabe wird über „Bearbeiten“ nicht mehr dauerhaft |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Erlauben“ in Benachrichtigungen und Hinweisen fragt mit vollem Pfad nach |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Schutz einschalten“ in den Benachrichtigungen meldet nur noch echten Erfolg |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | Regeln für WebView2 und Defender werden nach einem Update nicht mehr gelöscht |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | Ein getauschter USB-Datenträger oder abgestecktes Laufwerk gilt nicht als „Programm fehlt“ |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | Der Hinweis auf fehlende Laufwerke zählt nur noch Laufwerke, die wirklich fehlen |
| <picture><img src="https://img.shields.io/badge/Aufr%C3%A4umen-F97316?style=flat-square" alt="Aufräumen"></picture> | „Zuletzt aufgeräumt“ nennt die wirklich entfernten Regeln |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Sicherungen vom Aufräumen verdrängen die Kopie vor „Alle Regeln löschen“ nicht mehr |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Die Sicherung vor dem automatischen Aufräumen friert das Fenster nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein eigener Ton wird als Kopie im geschützten Datenordner abgelegt (WAV oder MP3 bis 2 MB) |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Widget bleibt nach einem Bildschirmwechsel sichtbar und zeigt im Ruhezustand keine alten Kurven |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Statistik: einheitliches Zahlenformat und kein mehrfaches Neuzählen beim Sprachwechsel |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | IPv6-Länder werden nach einem Fehler beim Laden erneut geholt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Nach „Jetzt aktualisieren“ bleibt kein Symbol im Infobereich zurück |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Changelog in den Einstellungen ist beim Öffnen zugeklappt |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Ein Update aus einem alten, eigenen Installationsordner stellt den Dienst auf die neuen Dateien um |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine präparierte Sicherung kann sich nicht mehr als eigene ausgeben |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Ein ungeschützter eigener Sicherungsordner wird durch den Standardordner ersetzt |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Wiederherstellen schaltet den Autostart nicht mehr aus |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Kopien vor dem Wiederherstellen verdrängen die Kopie vor „Alle Regeln löschen“ nicht mehr |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Ein misslungenes Wiederherstellen der Regeln meldet den Fehler statt Erfolg |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine langsame Sicherung im Netz hält das Beantworten von Abfragen nicht mehr auf |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf den Text eines Hinweises bringt die App nicht mehr zum Absturz |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Erlauben“ im Verbindungsprotokoll fragt mit Pfad nach |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Ein verschwindendes Fenster kann einen Klick nicht mehr auf „Erlauben“ umleiten |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Viele automatische Sperren auf einmal öffnen höchstens 3 Hinweisfenster |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Alle Regeln löschen“ hat wieder einen Abbrechen-Knopf |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Die gedrückt gehaltene Leertaste schaltet nur noch eine Regel um |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Befristete Freigaben, die erst nach morgen enden, zeigen das Datum |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Doch erlauben“ auf der Startseite trifft immer das angezeigte Programm |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Deinstallieren oder Stoppen stellt der Dienst die Firewall wieder her |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine alte Datei mit den ursprünglichen Profilen wird nicht mehr falsch angewendet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Neustart übernimmt Gimbo Wall eine noch bestehende Sperre, der Selbstschutz bleibt an |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Auch per Setup aktualisierte Dienste warten auf die Windows-Firewall |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Freigaben werden nur in der gesperrten Richtung repariert, nicht alle 30 Sekunden neu geschrieben |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Einmal erlauben“ übersteht eine zweite Kopie des Programms |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Sperren einer App beendet keine fremden WebView2-Helfer mit ähnlichem Namen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Protokoll, Statistik und Warnhinweise zeigen Dateinamen und Pfade gefiltert an |

</details>

## 2.1.0

- Aufräumen: Regeln von Programmen, die es nicht mehr gibt, mit einem Klick oder täglich automatisch entfernen
- Neue Gruppe „Aufräumen“ unter Einstellungen → System
- Fünfte Sicherheitsprüfung, alle Funde sind behoben
- Programme ohne Adminrechte erlangen über Gimbo Wall keine Adminrechte mehr

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-29.svg" alt="29 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Das Setup installiert immer unter „Programme“, damit Gimbo Wall nach Updates startet |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Der Start nach dem Setup geht nicht mehr über Dateizuordnungen, die jedes Programm ändern kann |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Die Deinstallation lädt keine PowerShell-Module mehr aus deinem Dokumente-Ordner |
| <picture><img src="https://img.shields.io/badge/Setup-64748B?style=flat-square" alt="Setup"></picture> | Ein fremdes Programm kann sich nicht mehr als Gimbo Wall ausgeben und die Deinstallation blockieren |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Ein vorab von einem anderen Konto angelegter Datenordner wird beiseitegelegt statt übernommen |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Das Notfall-Skript wird nur in einem geschützten Datenordner eingerichtet |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Der Dienst startet nur aus einem Ordner, den normale Benutzer nicht ändern können |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Beim Anmelden übernimmt Gimbo Wall sofort, auch wenn der Dienst gerade alle Programme prüft |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Meldungen des Dienstes folgen einem Sprachwechsel ohne Neustart |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Benachrichtigungen des Dienstes gehen nicht mehr verloren, wenn die App gleichzeitig speichert |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ausgeschaltete Firewall-Profile bleiben nach Herunterfahren oder Update ausgeschaltet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall nutzt für PowerShell nur die Module von Windows |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Freigabe für „System“ (Dateifreigaben, z. B. zum NAS) wirkt wieder |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Wirkungslose Freigaben für svchost aus alten Sicherungen werden entfernt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Einmal erlauben“ für eine zweite Kopie eines Programms schneidet die erste nicht mehr ab |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Übernimmt Gimbo Wall vom Dienst, gelten Regeln, die der Dienst inzwischen zurückgezogen hat |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Windows-Programme gelten nicht mehr als unsigniert, wenn der Katalogdienst beim Start noch fehlt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Das Land einer Regel stammt nur noch aus den Verbindungen dieses Programms |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programmnamen bringen keine Zeilen, umgedrehten Text oder überlange Namen mehr auf die Karte |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Unsichtbare Richtungszeichen im Pfad werden sichtbar angezeigt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Lange Servernamen brechen um, das Ende mit der echten Domain bleibt sichtbar |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Ziel schon von anderen Programmen erreicht“ ist ein neutraler Hinweis statt eines grünen Häkchens |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Trotzdem erlauben“ auf der Startseite zeigt den vollen Pfad des Programms |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Regelliste wertet das Protokoll nicht mehr bei jedem Tastendruck neu aus |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Viele oder große Dateien im Sicherungsordner frieren Einstellungen und Wiederherstellen nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Eine Profiler-Variable kann den Start von Gimbo Wall nicht mehr verhindern |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Releases kommen nur noch von main, Aktionen und Inno Setup sind auf feste Stände festgelegt |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Die Release-Notizen sagen, dass die portable Version in einen geschützten Ordner gehört |
| <picture><img src="https://img.shields.io/badge/Bau-78716C?style=flat-square" alt="Bau"></picture> | Datenschutz und README nennen Rückwärts-DNS und was die Deinstallation zurücksetzt |

</details>

## 2.0.3

- Vierte Sicherheitsprüfung, alle Funde sind behoben
- Programme ohne Adminrechte können keinen Code mehr einschleusen und erlaubte Programme nicht unbemerkt austauschen
- Mit Adminrechten startet die portable Version nur aus einem geschützten Ordner wie C:\Program Files
- „Schnell sperren“ fragt nach, Grafiken und Listen laufen ruhiger

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-30.svg" alt="30 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Eine ohne Adminrechte gestartete Gimbo Wall bringt den Dienst nicht mehr dazu, den Schutz abzugeben |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Umgebungsvariablen können keinen fremden Code mehr in die Gimbo Wall mit Adminrechten laden |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Mit Adminrechten startet Gimbo Wall nur aus einem geschützten Ordner |
| <picture><img src="https://img.shields.io/badge/Start-0EA5E9?style=flat-square" alt="Start"></picture> | Ist der Datenordner umgeleitet, startet Gimbo Wall nicht und richtet kein Notfall-Skript ein |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein Programm mit gefälschtem Elternprozess bekommt keine Freigabe mehr für Edge |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Einmal erlauben“ endet auch, wenn Gimbo Wall das Programm nicht beobachten kann |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine weitere Kopie während „Einmal erlauben“ wird eigens abgefragt |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine präparierte Sicherung kann svchost oder System nicht mehr freigeben |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Git-Helfer wie ssh und curl werden nur noch mitfreigegeben, wenn Git unter „Programme“ liegt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Profile, die du inzwischen eingeschaltet hast, schaltet der Dienst beim Herunterfahren nicht mehr aus |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Profile unter einer Gruppenrichtlinie werden beim Ausschalten nicht mehr lokal ausgeschaltet |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Freigaben für Store-Apps lassen sich nicht mehr über die Registry des Benutzers umlenken |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein erlaubtes Programm lässt sich nicht mehr unbemerkt austauschen, auch bei gleicher Größe |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Signaturprüfung erlaubter Programme läuft auch, wenn nur der Dienst schützt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Programme mit „GimboWall“ im Pfad sind nicht mehr von der Signaturprüfung ausgenommen |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Gimbo Wall löscht beim Start keinen Ordner mehr, den ein anderes Programm umlenken könnte |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ältere Freigaberegeln für jedes Programm oder einen Benutzerordner werden einmal gemeldet |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Die Engine-Sperre ist auch unter der Windows-Richtlinie „Besitzer = Ersteller“ richtig geschützt |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | „Schnell sperren“ fragt nach, und die Zeilen springen nicht mehr unter der Maus weg |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-F59E0B?style=flat-square" alt="Datenverkehr"></picture> | Die Liste unter Datenverkehr erneuert sich einmal pro Sekunde, Klicks gehen nicht mehr verloren |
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
- Programme ohne Adminrechte können sich nicht mehr freischalten oder über Gimbo Wall Adminrechte bekommen
- Nach einem Zurücksetzen der Windows-Firewall bleibt der PC online

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-20.svg" alt="20 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein Programm, das sich als WebView2-Helfer ausgibt, bekommt keine Freigabe einer anderen App mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach einem Zurücksetzen der Windows-Firewall stellt der Selbstcheck auch DNS und DHCP wieder her |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Ein Programm ohne Adminrechte kann die Übernahme des Schutzes nicht mehr blockieren |
| <picture><img src="https://img.shields.io/badge/Dienst-14B8A6?style=flat-square" alt="Dienst"></picture> | Der Dienst tritt nur für die echte Gimbo Wall zur Seite, nicht für eine gleichnamige Datei |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Das Notfall-Skript lässt sich nicht mehr durch einen belegten Namen täuschen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Datei öffnen und Ordner zeigen starten kein fremdes Programm mehr mit Adminrechten |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Das Absichern des Datenordners lässt sich nicht mehr auf einen anderen Ordner umlenken |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Entscheidung für Git überschreibt keine eigenen Regeln für Gits curl, ssh und Helfer mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ausschalten stellt auch Firewall-Profile wieder ab, die vorher aus waren |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine Freigabe geht nicht mehr an ein Programm, das die Prozessnummer inzwischen übernommen hat |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Einmal erlauben trennt die erste Kopie eines Programms nicht mehr, wenn eine zweite startet |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Programme mit „GimboWall“ im Pfad werden normal abgefragt und protokolliert |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beenden während „Alle löschen“ oder „Wiederherstellen“ wartet, bis alle alten Regeln entfernt sind |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Alle löschen“ und „Wiederherstellen“ warten auf einen laufenden Moduswechsel |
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
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Eine abgelaufene Abfrage überschreibt keine neuere Erlaubnis und keinen Moduswechsel mehr |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Installierte und portable Version laufen nicht mehr gleichzeitig |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Ein vorab belegter Erkennungsname anderer Art bringt Gimbo Wall beim Start nicht mehr zum Absturz |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | „Trotzdem erlauben“ auf der Startseite gibt nicht mehr alle Windows-Dienste auf einmal frei |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Beenden geht der Schutz nur an den Dienst, wenn er wirklich läuft |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Eine befristete Erlaubnis, die auf „Blockieren“ gestellt wird, hebt die Sperre später nicht mehr auf |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Alle Regeln löschen“ speichert nur noch einmal und behält Einmal-Freigaben |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Moduswechsel, Löschen und Wiederherstellen laufen im Hintergrund, das Fenster friert nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Das Rechtsklick-Menü trifft immer die angeklickte Regel, auch wenn sich die Liste ändert |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein Doppelklick auf den Schalter schaltet nicht mehr zweimal und öffnet keinen Dialog |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Fremde Sicherungen in einem eigenen Ordner erscheinen wieder, als fremd markiert |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine Sicherung, die bei offenem Dialog ausgetauscht wird, wird nicht mehr angewendet |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Lassen sich wiederhergestellte Einstellungen nicht speichern, gibt es eine Warnung statt Erfolg |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine wiederhergestellte Textgröße und Widget-Einstellungen wirken sofort |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Strg+C, Strg+F, Pos1 und Ende wirken nur noch auf dem Reiter Firewall |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Feld für globale Tastenkürzel nimmt alle Kombinationen auf, ohne App-Kürzel auszulösen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Länderfilter verschwindet nicht mehr unsichtbar mit der Suchleiste |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Warnung zu einer nicht zurückgesetzten Firewall-Einstellung kommt auch bei minimiertem Start |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Fünf Länderflaggen werden richtig gezeichnet |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Nach einem Sprachwechsel stimmen die Tagesüberschriften im Verbindungsprotokoll |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Benachrichtigungen werden bei jedem Wiederholungsversuch nicht mehr neu gespeichert |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | „Aktivste Programme“ nennt auch Datenträgerzugriffe und misst geschützte Programme mit |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Der Graph läuft weiter, wenn die Netzwerkverbindung weg ist |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Eine Anmeldeseite im Hotel-WLAN gilt nicht mehr als „online“ |
| <picture><img src="https://img.shields.io/badge/Datenverkehr-3B82F6?style=flat-square" alt="Datenverkehr"></picture> | Programme auf Netzlaufwerken werden nicht mehr alle 30 Sekunden abgefragt |

</details>

## 2.0.0

- Sicherheitsprüfung des ganzen Programms, alle Funde sind behoben
- Programme ohne Adminrechte können Start, Dienst und Sicherungen nicht mehr manipulieren
- Der Infobereich zeigt den Schutz genau wie das Hauptfenster
- Neue Meldung, wenn Regeln nicht gespeichert werden konnten

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-27.svg" alt="27 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Ein belegter Erkennungsname kann den Start von Gimbo Wall nicht mehr verhindern |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme mit „&“ oder „'“ im Pfad werden nach „Immer erlauben“ nicht mehr still gesperrt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Infobereich zeigt „Schutz aktiv“ nur noch, wenn Windows die Sperre wirklich anwendet |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Schalter im Infobereich-Menü prüft und warnt wie das Hauptfenster |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Alle immer erlauben“ erlaubt keine Karte mehr, die außerhalb des Bildschirms liegt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Der große Servername auf der Abfragekarte erscheint nur noch, wenn er wirklich zur IP gehört |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein gefälschter WebView2-Startparameter schaltet einen gesperrten Edge nicht mehr frei |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Beenden der App mit laufendem Dienst bleibt der PC durchgehend geschützt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein fremdes Programm kann den Dienst nicht mehr glauben lassen, die App laufe |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Der Ersatzweg für den Autostart legt seine Aufgabendatei im geschützten Datenordner ab |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Untergeschobene Sicherungen erscheinen nicht mehr in der Liste und verdrängen keine echten |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Können Regeln nicht gespeichert werden, gibt es eine Meldung statt eines stillen Verlusts |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beim Entfernen einer Regel verschwindet die Windows-Regel sicher mit |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Erlauben“ im Verbindungsprotokoll erscheint nur noch, wo es auch wirkt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Ein Klick auf eine Rangliste in der Statistik behält Zeitraum und Filter |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Store-Apps behalten nach einem Update „Zuletzt aktiv“ und ihre 7-Tage-Aktivität |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Statistik rechnet im Infobereich nicht mehr, die Verbindungssuche ruckelt nicht mehr |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Verbindungsprotokoll lädt nach dem Wiederöffnen am nächsten Tag neu |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Der Regel-Dialog liest das Protokoll beim Öffnen im Hintergrund |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das 7-Tage-Diagramm im Regel-Dialog zeigt aktuelle Zahlen und keinen leeren Klick mehr |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Datumsangaben folgen jetzt überall der Sprache von Gimbo Wall statt der Windows-Region |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Abgebrochene Temp-Dateien im Datenordner werden beim Start wieder aufgeräumt |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Die Verlaufsanzeige nach dem Start verbucht erlaubte Verbindungen nicht mehr als „zuletzt blockiert“ |
| <picture><img src="https://img.shields.io/badge/Protokoll-F59E0B?style=flat-square" alt="Protokoll"></picture> | Fehlgeschlagene Servernamen-Abfragen werden wiederholt statt bis zum Neustart leer zu bleiben |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine selbst eingeschaltete Windows-Überwachung bleibt beim Beenden an |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Der Abfrageton klingt nicht mehr gestört |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Etwa 1.000 Zeilen toter oder doppelter Code entfernt |

</details>

## 1.4.2

- Neue Gruppe „Programm-Update“ unter Einstellungen → System, mit „Jetzt prüfen“ und „Jetzt aktualisieren“
- Der Changelog ist eingebaut und auch ohne Internet in den Einstellungen lesbar
- Helles Design gedämpft: kein reines Weiß mehr, klarere Ränder und Kontraste

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-2.svg" alt="2 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Webseite“ und das Diamant-Symbol führen nicht mehr zur Liste aller Gimbo-Apps |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Im hellen Design sind Beschriftung und Rand der Design-Kacheln wieder sichtbar |

</details>

## 1.4.0

- Textgröße per Schieberegler von 100 bis 150 %
- Aufgeräumtes Infobereich-Menü mit Modus-Umschalter und den Zahlen von heute
- Startseite und „Regel bearbeiten“ zeigen Zahlen, letzte Verbindungen und Aktivität der letzten 7 Tage
- Statistik zum Anklicken, und Abfragen zeigen, ob Herausgeber und Ziel schon bekannt sind

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-8.svg" alt="8 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | Bei eingehenden Verbindungen zeigt der Detailbereich Gegenstelle und eigenen Port richtig |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Im hellen Design ist die Erlaubt-Zahl gut lesbar |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Die Leiste hinter den Prozentbalken ist in jedem Design zu sehen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Knöpfe im Detailbereich der Verbindungen sind im hellen Design gut zu sehen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Grauer Text im hellen Design hat mehr Kontrast |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Das Infobereich-Menü zeigt kein Technik-Abzeichen „WFP“ mehr |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Englische Überschriften der Statistik sind einheitlich geschrieben |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | „1 Eintrag“ statt „1 Einträge“ |

</details>

## 1.3.0

- Zehn neue Töne für Abfragen und einstellbare Textgröße
- Verbindungen mit Detailbereich, Liste nach Tagen und Filtern für Richtung und Zeitraum
- Statistik mit Verlauf, häufigsten Zielen und neuen Programmen; das Protokoll hält 30 Tage
- Übersichtlichere Regelliste und einheitliche Rechtsklick-Menüs

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-12.svg" alt="12 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | Ein Rechtsklick im Verbindungsprotokoll öffnet das eigene Menü, nicht das der Regeln |
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | Das Menü im Protokoll wirkt auf die angeklickte Zeile |
| <picture><img src="https://img.shields.io/badge/Verbindungen-6366F1?style=flat-square" alt="Verbindungen"></picture> | IPv6-Adressen werden mit Klammern gespeichert, der Port lässt sich sicher abtrennen |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | „30 Tage“ und „Alles“ zeigen wirklich den ganzen Zeitraum |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Die Statistik löscht nicht mehr unbemerkt das Verbindungsprotokoll |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Die Statistik zählt nur bei neuen Einträgen und im Hintergrund |
| <picture><img src="https://img.shields.io/badge/Statistik-F97316?style=flat-square" alt="Statistik"></picture> | Kein spanischer Rest „ev.“ mehr hinter den Zahlen |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Beim Ändern einer Regel bleiben Anlagedatum, Version und Herausgeber erhalten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Blockieren“ im Datenverkehr fragt nach und fehlt bei schon blockierten Programmen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | In die Felder für Tastenkürzel lässt sich kein beliebiger Text mehr einfügen |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Menü „Mehr“ führt keine doppelten Einträge mehr |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Die Namen im Infobereich passen zu den Reitern |

</details>

## 1.2.0

- Sechs Töne für Abfragen oder eine eigene Datei, Wartezeit bis 1 Stunde oder unbegrenzt
- „Erneut fragen“ und Entscheidungshilfe mit Prüfkasten und Einschätzung in der Abfrage
- Aussehen wie die anderen Gimbo-Apps, mit Einstellungen in Reitern und großer Statuszeile
- Tiefenprüfung des ganzen Programms, alle Funde sind behoben

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-50.svg" alt="50 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Autostart lässt sich bei installiertem Gimbo Wall wieder einschalten |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Befristet erlauben“ macht aus einer dauerhaft erlaubten Regel keine ablaufende mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Windows-Programme werden an ihrer echten Signatur erkannt statt an ihrem Ordner |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Lange Programmpfade brechen in der Abfrage um, der Programmname bleibt sichtbar |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Beschreibung im Kopf der Benachrichtigungen wird nicht mehr abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Richtung, PID und Land in der Verbindungsliste werden nicht mehr abgeschnitten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Bei kleinem Fenster bleibt die Zahl der Einträge im Verbindungsprotokoll sichtbar |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Titel in den Einstellungen brechen bei kleinem Fenster um, statt abgeschnitten zu werden |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | „Programme · IPs“ in der Statistik und der Hinweis zur ersten Verbindung sind vollständig |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Hilfe und häufige Fragen öffnen die Seite in der Sprache der Oberfläche |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Schützt der Dienst, zeigt die Startseite „Geschützt“ statt „Schutz aus“ |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Fußzeile meldet „Administratorrechte aktiv“ nur noch mit Adminrechten |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Die Statistik zeigt schlicht „Ausgehend“ und „Eingehend“ |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine Abfrage von svchost.exe sperrt nie mehr den ganzen Windows-Diensthost samt DNS und DHCP |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programm und Dienst steuern die Firewall nie mehr gleichzeitig, erlaubte Regeln bleiben |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ist die Windows-Firewall aus oder übersteuert, schaltet Gimbo Wall sie ein oder warnt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach dem Ruhezustand löscht die Notfall-Wiederherstellung keine Sperren mehr |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Beim Wechsel zwischen Programm und Dienst bleibt der PC durchgehend geschützt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Nach Aus und Ein bleiben zurückgehaltene Programme mit offener Abfrage gesperrt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Ein Programm mit dem Namen einer Defender-Datei wird nicht mehr ohne Abfrage erlaubt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Programme auf einem zweiten Laufwerk oder frischen USB-Stick bekommen den richtigen Pfad |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Verbindungen von außen werden als eingehend abgefragt und in der richtigen Richtung freigegeben |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Eine gesperrte Store-App trennt kein gleichnamiges anderes Programm mehr |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Nach „Befristet erlauben“ einer gesperrten Regel kommt die Sperre nach Ablauf zurück |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Speichern“ im Bearbeiten-Fenster ändert Befristung und Richtung nicht mehr ungewollt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Nach dem Schließen des Programms speichert der Dienst keine veraltete Regelliste mehr |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Modus-Auswahl zeigt nach dem Start den echten Modus, die Komplettsperre bleibt |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Leertaste schaltet Schalter und Regeln um, statt das Diagramm anzuhalten |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Die Auswahl bleibt beim Aktualisieren stehen, Strg+C kopiert den richtigen Pfad |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Einstellungen und Wiederherstellen frieren das Fenster nicht mehr ein |
| <picture><img src="https://img.shields.io/badge/Oberfl%C3%A4che-D946EF?style=flat-square" alt="Oberfläche"></picture> | Update-Knopf im hellen Design, Sortierung der PID und Suche mit einem Zeichen stimmen |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | „None“, „Offline“, „Unknown“ und „apps“ sind übersetzt |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Wird ein erlaubtes Programm in der laufenden Sitzung ausgetauscht, endet die Freigabe |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Nach einer Entscheidung kommt für dasselbe Programm keine zweite Abfrage mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Erneut fragen“ schweigt bei Komplettsperre und ausgeschaltetem Schutz |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | „Unauffällig“ erscheint erst nach allen Prüfungen, das Fenster stockt nicht mehr |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Karten ändern nach dem Klickschutz nicht mehr ihre Höhe |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Ein unbekanntes Design aus einer Sicherung lässt Gimbo Wall nicht mehr abstürzen |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine Sicherung kann keinen Netzwerkpfad mehr einschleusen und den Schutz abschalten |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine Sicherung nur mit Einstellungen löscht beim Wiederherstellen keine Regeln mehr |
| <picture><img src="https://img.shields.io/badge/Sicherungen-10B981?style=flat-square" alt="Sicherungen"></picture> | Eine kurz gesperrte Datei gilt nicht mehr als kaputt und wird nicht überschrieben |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Die portable Version lädt beim Update das ZIP, statt still eine zweite Kopie zu installieren |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Updates landen im geschützten Datenordner, alte werden gelöscht |
| <picture><img src="https://img.shields.io/badge/Update-3B82F6?style=flat-square" alt="Update"></picture> | Links öffnen den Browser ohne Administratorrechte |
| <picture><img src="https://img.shields.io/badge/Autostart-0EA5E9?style=flat-square" alt="Autostart"></picture> | Die Autostart-Prüfung beachtet auch Besitzer und übergeordnete Ordner |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | install.ps1 richtet den Dienst nur aus einem geschützten Ordner ein und meldet Fehler ehrlich |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Updates lassen Autostart, Desktop-Symbol und einen laufenden Dienst, wie sie waren |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Die Deinstallation klappt auch mit laufendem Dienst und lässt keine Überwachung an |
| <picture><img src="https://img.shields.io/badge/Installer-14B8A6?style=flat-square" alt="Installer"></picture> | Unter „Installierte Apps“ steht die Version nur noch in den Details |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gimbo Wall erlaubt nur noch sich selbst, nicht jede „GimboWall*.exe“ in seinem Ordner |

</details>

## 1.1.0

- Oberfläche auf Deutsch und Englisch statt Englisch und Spanisch
- Sicherheitsprüfung des ganzen Codes, alle Funde sind behoben; der Datenordner ist geschützt
- „Erlauben“ öffnet nur die Richtung der Abfrage, Erreichbarkeit von außen ist ein eigenes Häkchen
- Befristet erlauben und ein Selbstcheck alle 5 Minuten, der fremde Freigaben meldet

<details>
<summary><picture><img align="absmiddle" src="https://cdn.jsdelivr.net/gh/Hiarni/Gimbo-Wall@main/docs/badges/fix-de-27.svg" alt="27 Fehlerbehebungen – Liste anzeigen"></picture></summary>

<br>

| Bereich | Was jetzt besser ist |
|:--|:--|
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gleichzeitiges Ein- und Ausschalten lässt den PC nicht mehr blockiert zurück |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Gesperrte Programme werden nach dem Wiedereinschalten wieder gesperrt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Schlägt „ausgehend blockieren“ fehl, meldet Gimbo Wall nicht mehr „Schutz aktiv“ |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Der Schalter im Fenster und im Infobereich springt zurück, wenn das Einschalten fehlschlägt |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | Systemprogramme (netsh, schtasks, PowerShell, auditpol) werden mit vollem Pfad gestartet |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | DNS, Zeitabgleich und DHCP sind nur noch für die Windows-Dienste offen |
| <picture><img src="https://img.shields.io/badge/Firewall-EF4444?style=flat-square" alt="Firewall"></picture> | WebView2 ist nur noch erlaubt, wenn eine erlaubte App es nutzt, und nur ausgehend |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Ein nachgebauter Ordner „WindowsApps“ erbt keine Freigabe einer Store-App mehr |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Gleichzeitige Regeländerungen überschreiben sich nicht mehr |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | Verbindungen im Aufbau werden richtig erkannt |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Schnell sperren“ trifft nach dem Neustart eines Programms das richtige |
| <picture><img src="https://img.shields.io/badge/Regeln-8B5CF6?style=flat-square" alt="Regeln"></picture> | „Einmal erlauben“ endet mit dem Programm |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Ein neu erscheinendes Fenster kann keinen Klick auf „Erlauben“ mehr abfangen |
| <picture><img src="https://img.shields.io/badge/Abfragen-EC4899?style=flat-square" alt="Abfragen"></picture> | Es ist nur noch ein Abfragefenster gleichzeitig offen |
| <picture><img src="https://img.shields.io/badge/Daten-14B8A6?style=flat-square" alt="Daten"></picture> | Dateien werden sicher gespeichert, Schreibfehler fallen auf |
| <picture><img src="https://img.shields.io/badge/Daten-14B8A6?style=flat-square" alt="Daten"></picture> | Von kaputten Einstellungen, Regeln oder Mitteilungen bleibt eine Kopie „.corrupt-…“ |
| <picture><img src="https://img.shields.io/badge/Sicherung-10B981?style=flat-square" alt="Sicherung"></picture> | Wiederherstellen und Leeren brechen ab, wenn die Sicherheitskopie davor fehlschlägt |
| <picture><img src="https://img.shields.io/badge/Sicherung-10B981?style=flat-square" alt="Sicherung"></picture> | Eine Sicherung kann beim Wiederherstellen weder den Schutz ausschalten noch Netzwerkpfade setzen |
| <picture><img src="https://img.shields.io/badge/Sicherung-10B981?style=flat-square" alt="Sicherung"></picture> | Alte Sicherungen werden nach Datum aufgeräumt, die neueste bleibt |
| <picture><img src="https://img.shields.io/badge/Updates-3B82F6?style=flat-square" alt="Updates"></picture> | Die geprüfte Update-Datei lässt sich zwischen Prüfung und Start nicht mehr austauschen |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Das Rechtsklick-Menü im Protokoll folgt der gewählten Sprache |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Die Update-Mitteilung zeigt die Punkte in der richtigen Sprache |
| <picture><img src="https://img.shields.io/badge/Sprache-F59E0B?style=flat-square" alt="Sprache"></picture> | Einstellungen → Allgemein zeigt alles in der gewählten Sprache |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | Der Deinstaller entfernt jetzt auch den optionalen Dienst |
| <picture><img src="https://img.shields.io/badge/Installer-0EA5E9?style=flat-square" alt="Installer"></picture> | Autostart mit Adminrechten aus einem Ordner, in den jedes Programm schreiben darf, ist gesperrt |
| <picture><img src="https://img.shields.io/badge/Kleinigkeiten-64748B?style=flat-square" alt="Kleinigkeiten"></picture> | Die Länder-Tabelle wird mit Größengrenze geladen, ein Fehlschlag hängt nicht mehr bis zum Neustart |
| <picture><img src="https://img.shields.io/badge/Kleinigkeiten-64748B?style=flat-square" alt="Kleinigkeiten"></picture> | Zeitangaben im Sperrprotokoll hängen nicht mehr von der Windows-Sprache ab |

</details>

## 1.0.0

- Gimbo Wall ist ein Fork von CyberWall (CyberGems, GPL-3.0), Oberfläche und Funktionen unverändert
- Neuer Name, neues Icon und eigener Datenordner `%ProgramData%\GimboWall`
- Updates kommen von GitHub `Hiarni/Gimbo-Wall`, geprüft mit SHA-256
- Setup auf Deutsch und Englisch, stört eine CyberWall-Installation nicht
