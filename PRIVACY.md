<div align="center">

<img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1e9-1f1ea.svg" width="18" alt="DE"> <b>Deutsch</b> &nbsp;·&nbsp; <img src="https://cdn.jsdelivr.net/gh/twitter/twemoji@14.0.2/assets/svg/1f1ec-1f1e7.svg" width="18" alt="GB"> <a href="PRIVACY.en.md">English</a>

</div>

# Datenschutz · Gimbo Wall

Gimbo Wall läuft auf deinem PC und behält deine Daten auf deinem PC. Es gibt **kein Konto, keine Telemetrie, keine Analyse und keine Werbung**. Verbindungsverlauf, Regeln und Einstellungen gehen weder an den Entwickler noch an sonst jemanden.

Alles liegt in `%ProgramData%\GimboWall\`: Einstellungen, Regeln, Benachrichtigungen, das Verbindungsprotokoll, die Datenmengen, die Länderliste und Sicherungen. Updates lädt Gimbo Wall nach `%ProgramData%\GimboWall\Updates\` und löscht sie nach dem Aktualisieren wieder. Die Deinstallation stellt die Firewall wieder her und entfernt Aufgaben und Regeln, löscht diesen Ordner aber nicht (nur die Kopien zum Öffnen in `%ProgramData%\GimboWall-Copies\`). Wer den Verlauf loswerden will, löscht ihn von Hand.

Das Verbindungsprotokoll hält je Verbindung fest: Zeit, erlaubt oder blockiert, Richtung, Programm, Ziel-Adresse und Ziel-Port, Prozess-ID, Protokoll (TCP, UDP oder ICMP), lokalen Port und wer entschieden hat (Regel, Abfrage, abgelaufene Abfrage, Modus, Komplettsperre oder befristete Freigabe). Es behält die letzten 30 Tage und höchstens 20 MB, Älteres löscht Gimbo Wall von selbst. Leeren lässt es sich jederzeit im Protokoll oder in den Einstellungen unter „Aufräumen“.

Für die Statistik zählt Gimbo Wall je Programm und Stunde, wie viele Bytes es empfangen und gesendet hat, solange es mit Adminrechten läuft. Gespeichert werden nur diese Summen und wann ein Programm zuletzt im Protokoll stand, keine Inhalte und keine Ziele. Sie liegen in `%ProgramData%\GimboWall\traffic\`, verschwinden nach 30 Tagen und werden mit dem Verbindungsprotokoll geleert.

## Wann Gimbo Wall ins Internet geht

Das sind alle Verbindungen, die Gimbo Wall von sich aus aufbaut. Keine davon schickt Verlauf oder Regeln mit. Wie bei jeder Anfrage im Internet sieht der Server deine IP-Adresse.

| Wann | Wohin | Wozu | Abschalten |
|---|---|---|---|
| Etwa 3 Sekunden nach dem Start, danach einmal am Tag | `api.github.com` | Neue Version unter den Releases von `Hiarni/Gimbo-Wall` suchen | „Update-Hinweise“ in den Einstellungen unter „System“ |
| Beim Start und beim Öffnen von Protokoll oder Statistik | `cdn.jsdelivr.net`, ersatzweise `unpkg.com` | Öffentliche Tabelle „IP-Adresse → Land“ laden, um Verbindungen mit Ländern zu beschriften. Nachgeschlagen wird auf dem PC, Ziel-Adressen werden nicht hochgeladen | keine eigene Einstellung |
| Alle 15 Sekunden und bei Netzwerkwechsel | `www.msftconnecttest.com`, `www.google.com`, `cp.cloudflare.com` | Prüfen, ob das Internet erreichbar ist (Anzeige „online“) | keine eigene Einstellung |

Zeigt eine Verbindungsanfrage, das Verbindungsprotokoll oder die Statistik ein Ziel an, fragt Gimbo Wall dessen Namen (Reverse-DNS) bei dem DNS-Server nach, den Windows ohnehin nutzt. Um gefälschte Namen zu erkennen, prüft es danach, ob dieser Name wieder auf dieselbe Adresse zeigt. Das verrät dem DNS-Server nur die Adresse, mit der sich das Programm verbinden wollte, und ihren Namen.

Ein Link, den du selbst anklickst (etwa zu GitHub), ist deine eigene Aktion und keine Verbindung des Programms.

## Was Gimbo Wall auf dem PC liest

Gimbo Wall liest die TCP-Verbindungstabelle, laufende Prozesse, Netzwerkadapter, Autostart-Einträge und die Einstellungen der Windows-Firewall, um dir zu zeigen, was sich verbindet, und um die Regeln umzusetzen, die du erlaubst. Diese Daten bleiben auf deinem Bildschirm. Dazu prüft es die digitale Signatur erlaubter Programme und alle 5 Minuten die Firewall-Regeln anderer Programme; die Liste der schon bekannten Regeln liegt in `%ProgramData%\GimboWall`. Regeln, die das System ändern, entstehen nur nach deiner Bestätigung. Einzige Ausnahme: Stellt ein anderes Programm die Firewall um, setzt Gimbo Wall seine eigene Einstellung wieder her.

## Fragen

Ein Issue anlegen: https://github.com/Hiarni/Gimbo-Wall/issues
