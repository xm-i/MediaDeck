# Versionsverlauf

<p align="center">
  <a href="../../CHANGELOG.md">English</a> ・
  <a href="CHANGELOG.ja.md">日本語</a> ・
  <a href="CHANGELOG.zh-Hans.md">简体中文</a> ・
  <a href="CHANGELOG.zh-Hant.md">繁體中文</a> ・
  <a href="CHANGELOG.ko.md">한국어</a> ・
  <b>Deutsch</b> ・
  <a href="CHANGELOG.es.md">Español</a> ・
  <a href="CHANGELOG.fr.md">Français</a> ・
  <a href="CHANGELOG.pt-BR.md">Português (Brasil)</a> ・
  <a href="CHANGELOG.ru.md">Русский</a> ・
  <a href="CHANGELOG.it.md">Italiano</a>
</p>

## v2.1.0

### Neue Funktionen
- Ansicht „Kalender“ hinzugefügt, die Ihre Dateien nach Datum anzeigt (die Monatsansicht zeigt für jeden Tag eine repräsentative Miniaturansicht und die Anzahl der Dateien, die Jahresansicht stellt die Anzahl durch die Farbintensität dar; zur Wahl stehen Aufnahme-, Erstell-, Änderungs- und Hinzufügedatum)
- Auf GitHub Releases gibt es jetzt auch eine Version mit Installationsprogramm, die Sie durch Ausführen von `Setup.exe` installieren (die ZIP-Datei der Portable-Version ist weiterhin verfügbar)
- Im Web-Viewer können Sie Archive und PDFs jetzt Seite für Seite lesen (sie werden auf der zuletzt gelesenen Seite geöffnet, und die Blätterrichtung ist wählbar)
- Im Web-Viewer können Sie jetzt über Ordner, Tags und Alben suchen sowie nach Bewertung oder mit den in der App gespeicherten Filtern eingrenzen
- Im Web-Viewer können Sie jetzt Fotos als Diashow abspielen und Angaben wie Aufnahmedatum, Tags und Bewertung ansehen
- Im Web-Viewer lassen sich Videos jetzt an der Position fortsetzen, an der Sie in der App aufgehört haben; auch Wiedergabegeschwindigkeit und Sprünge um 10 Sekunden sind verfügbar
- Geräte, die den Web-Viewer zuletzt verwendet haben, werden jetzt aufgelistet und lassen sich einzeln trennen (das Trennen ist möglich, wenn „PIN erforderlich“ eingeschaltet ist)

### Verbesserungen
- Fotos im Web-Viewer folgen beim Wischen jetzt dem Finger und lassen sich durch Aufziehen oder Doppeltippen vergrößern; auch der Wechsel zum vorherigen oder nächsten Foto ist schneller
- Der Web-Viewer behält Suche und Filter jetzt nach dem Neuladen bei und springt nach dem Schließen einer Datei in der Liste zur zuletzt angesehenen Stelle
- Im Web-Viewer bleiben Sie jetzt auch nach einem Neustart der App angemeldet (nach 30 Tagen ohne Nutzung ist eine erneute Anmeldung nötig)
- Während der Anzeige im Web-Viewer wechselt der PC jetzt nicht mehr automatisch in den Energiesparmodus (abschaltbar mit „PC während der Anzeige wach halten“)
- Änderungen an Tabs, Suchbedingungen und Einstellungen werden jetzt laufend automatisch gespeichert, sodass sie bei einem unerwarteten Beenden der App seltener verloren gehen
- Bei Neuinstallationen gehören jetzt auch WebP, PSD und die RAW-Formate gängiger Kameras zu den zu scannenden Dateierweiterungen (wenn Sie von einer älteren Version aktualisieren, fügen Sie sie in den Einstellungen hinzu)
- Beim Öffnen der Ordnerverwaltung werden jetzt sofort die Einstellungen des ersten Ordners angezeigt

### Fehlerbehebungen
- Probleme mit TIFF- und Kamera-RAW-Dateien behoben, bei denen Angaben wie Aufnahmedatum und Kamera nicht gelesen wurden und Abmessungen oder Miniaturansicht falsch waren oder ein Lesefehler auftrat (bereits hinzugefügte Dateien lassen sich mit „Erneut analysieren“ korrigieren; erstellen Sie die Miniaturansichten separat neu)
- Problem im Web-Viewer behoben, bei dem Sie von der letzten Datei aus nicht weiterblättern konnten, während der Rest der Liste geladen wurde
- Problem im Web-Viewer behoben, bei dem das Laden ohne Pause wiederholt wurde, wenn die Liste nicht geladen werden konnte

## v2.0.0

### Neue Funktionen
- Neun Anzeigesprachen hinzugefügt: Chinesisch (vereinfacht), Chinesisch (traditionell), Koreanisch, Deutsch, Spanisch, Französisch, Portugiesisch (Brasilien), Russisch und Italienisch (zusammen mit Japanisch und Englisch 11 Sprachen)
- „Web-Viewer“ hinzugefügt, mit dem Sie Ihre Bibliothek im Browser eines Smartphones oder Tablets im selben LAN ansehen können (mit Verbindung per QR-Code, Suche und Sortierung sowie Umwandlung von Videos, die der Browser nicht abspielen kann; PIN und HTTPS lassen sich ebenfalls einrichten)
- „Nebeneinander vergleichen“ hinzugefügt, womit sich 2 bis 4 Bilder mit synchronem Zoom und synchroner Position vergleichen lassen
- Suchbedingungen können jetzt mit OR verknüpft und Treffer ausgeschlossen werden
- Intelligente Alben hinzugefügt, die Suchbedingungen speichern und bei jedem Öffnen die neuesten Ergebnisse zeigen
- Tags können jetzt einem übergeordneten Tag untergeordnet werden (bei der Suche nach dem übergeordneten Tag werden auch Dateien mit den untergeordneten Tags gefunden)
- Im linken Bereich gibt es jetzt eine Liste „Tag“, mit der sich direkt nach dem ausgewählten Tag suchen lässt
- Dateien können jetzt nach Angaben wie Aufnahmedatum, Kamera und Objektiv gesucht sowie nach Aufnahmedatum und Dauer sortiert und gruppiert werden
- Mit den Maustasten für Zurück und Vorwärts oder mit `Alt+←` / `Alt+→` können Sie jetzt durch den Suchverlauf blättern
- Dateien können jetzt mit den Zifferntasten bewertet werden (`1`–`5` für die Bewertung, `0` für keine Bewertung)
- Dateien können jetzt in der App umbenannt (`F2`), innerhalb der hinzugefügten Ordner verschoben und in den Papierkorb verschoben werden
- Per Drag & Drop können Sie Dateien jetzt zu Alben hinzufügen, mit Tags versehen, aus dem Explorer hinzufügen und an andere Apps übergeben
- Dateien und Bilder können jetzt über das Kontextmenü kopiert werden
- Registerkarten können jetzt durch Ziehen in ein neues Fenster gelöst oder in ein anderes Fenster verschoben werden
- In der Detailanzeige können Sie jetzt Bilder zoomen und verschieben, das Vollbild (`F11`) nutzen, zur vorherigen oder nächsten Datei wechseln (`←` / `→`) und eine Diashow (`F5`) starten
- In der Detailanzeige können Sie jetzt die Seiten von PDFs und die Bilder in Archiven einzeln umblättern
- Videoplayer um Wiedergabegeschwindigkeit, Sprünge um 10 Sekunden, Endlosschleife, Wiederholung eines Abschnitts sowie Auswahl von Audiospur und Untertiteln erweitert
- Videos ab 5 Minuten Länge können jetzt an der letzten Position fortgesetzt werden (in den Einstellungen abschaltbar)
- Im Raster wird jetzt eine Vorschau ohne Ton abgespielt, wenn Sie mit der Maus auf ein Video zeigen (in den Einstellungen abschaltbar)
- Das Kontextmenü von Videos enthält jetzt „Ab Position der Miniaturansicht abspielen“, womit die Wiedergabe an der Stelle beginnt, die für die Miniaturansicht verwendet wurde. Bei PDFs und Archiven können Sie „Ab Seite der Miniaturansicht anzeigen“ wählen, und externe Programme, die eine Startposition annehmen, lassen sich auf dieselbe Weise öffnen (nicht verfügbar für Miniaturansichten, die mit v1.2.0 oder älter erstellt wurden; erstellen Sie dafür die Miniaturansicht neu)
- Archive in den Formaten 7z und RAR werden jetzt unterstützt (wenn Sie von einer älteren Version aktualisieren, fügen Sie die Formate in den Einstellungen zu den zu scannenden Dateierweiterungen hinzu)
- In der Karte können Sie jetzt die Dateien im angezeigten Bereich auflisten und für Dateien ohne Standortinformationen einen Ort festlegen (der Ort wird nur in der Bibliothek gespeichert, die Dateien selbst werden nicht verändert)
- „Statistik“ hinzugefügt, die unter anderem Anzahl und Größe nach Typ, Aufnahmejahre und häufig verwendete Tags zeigt
- „Wartung“ hinzugefügt, um die Datenbank zu sichern und wiederherzustellen
- „Protokollkonsole“ hinzugefügt, um Einzelheiten zu Fehlern anzusehen und zu kopieren

### Verbesserungen
- Lizenz von der MIT License zur GNU General Public License v3.0 geändert (Versionen bis einschließlich v1.2.0 bleiben unter der MIT License)
- Speicherformat der Bibliothek erneuert (beim ersten Start wird eine Sicherung erstellt und die Bibliothek anschließend automatisch aktualisiert; eine aktualisierte Bibliothek kann mit v1.2.0 oder älter nicht mehr geöffnet werden)
- Der linke Bereich und der Detailbereich können jetzt ausgeblendet werden (`Strg+B` / `Strg+Umschalt+B`), und Sortierung, Gruppierung und Filter sind auch in schmalen Fenstern verfügbar
- Position und Größe der Fenster werden jetzt gespeichert und beim nächsten Öffnen wiederhergestellt
- Wenn mehrere Dateien ausgewählt sind, zeigt der Detailbereich jetzt Summen, Bereiche und die Anzahl je Wert an
- In der Duplikatsuche können Sie jetzt Miniaturansichten und Angaben nebeneinander vergleichen und auswählen, welche Dateien Sie behalten möchten
- Bedingungen im Suchfeld sind jetzt besser zu unterscheiden, und Dateigrößen können mit Einheit eingegeben werden, zum Beispiel „400MB“
- Dateien in Ordnergruppen werden in den Suchergebnissen nicht mehr einzeln angezeigt (umschaltbar mit „Inhalt von Ordnergruppen anzeigen“)
- Das Neuerstellen mehrerer Miniaturansichten läuft jetzt auch nach dem Schließen des Fensters weiter und kann dieselbe Stelle oder Seite wie die aktuelle Miniaturansicht verwenden (mit v1.2.0 oder älter erstellte Miniaturansichten werden wie beim Hinzufügen der Datei neu erstellt, auch wenn Sie die Stelle oder das Bild selbst ausgewählt hatten)
- Dateien, die nicht gelesen werden können, werden jetzt ebenfalls hinzugefügt und als Lesefehler gekennzeichnet
- Für jeden Ordner lässt sich jetzt festlegen, ob er beim Start automatisch gescannt wird
- Laden von Listen, Hinzufügen von Dateien, Ändern mehrerer Bewertungen und Anzeige in der Detailanzeige beschleunigt und Speicherverbrauch verringert
- Der Fortschritt von Hintergrundaufgaben ist jetzt besser zu erkennen, und beim Beenden der App werden sie sicher angehalten
- Bedienung nur mit der Tastatur und Sprachausgabe verbessert und Erläuterungen zu schwer verständlichen Einträgen hinzugefügt
- Datumsangaben, Zahlen, Dateigrößen und die Versionshinweise in der Update-Benachrichtigung richten sich jetzt nach der Anzeigesprache

### Fehlerbehebungen
- Problem der Portable-Version behoben, bei dem ein Update der App die Daten der Bibliothek löschte, wenn der Speicherort mit einem relativen Pfad wie `--base data` angegeben war. Beim Update von v1.2.0 lässt sich das nicht verhindern. Beenden Sie daher vor dem Update die App, und verschieben Sie den Speicherort aus dem Ordner `current` (bei `--base data` ist das `current\data`) an denselben Ort wie `Update.exe`
- Probleme der Portable-Version behoben, bei denen ein fehlgeschlagenes Update als erfolgreich gemeldet werden konnte und die laufende App zwangsweise beendet wurde, wenn die App bei einem noch ausstehenden Update erneut gestartet wurde
- Problem behoben, bei dem nach dem Schließen einer Registerkarte neu geöffnete Registerkarten leer blieben, wenn Filter angelegt waren
- Problem behoben, bei dem die Einstellungen auf die Standardwerte zurückgesetzt werden konnten, wenn die Einstellungsdatei beim Start nicht gelesen werden konnte
- Problem behoben, bei dem eine Datei mit anderem Inhalt für eine verschobene Datei gehalten werden konnte und Tags und Bewertung dadurch der falschen Datei zugeordnet wurden
- Probleme behoben, bei denen die App beim Entfernen einer Suchbedingung mit `Rücktaste` einfror und eine eingegebene Zahl beim Drücken von `Enter` zu 0 wurde
- Problem behoben, bei dem Dateien ohne Bewertung nicht gefunden wurden, wenn in der Suche oder im Filter die Bewertung 0 angegeben war
- Problem behoben, bei dem Dateien in Unterordnern nicht gefunden wurden, wenn in einem Ordner aus den Suchvorschlägen oder direkt unter einem Laufwerk gesucht wurde
- Problem behoben, bei dem im Hochformat aufgenommene Videos und Fotos als Querformat hinzugefügt werden konnten (bereits hinzugefügte Dateien lassen sich mit „Erneut analysieren“ korrigieren)
- Probleme behoben, bei denen das Erstellen eines Tags, dessen Name sich nur in der Groß- und Kleinschreibung unterschied, einen Fehler auslöste, das Hinzufügen von Tags bei gleichzeitigen Änderungen in einer anderen Registerkarte fehlschlug und die Verwendungsanzahl von Tags veraltet blieb
- Problem behoben, bei dem die für Ordnergruppen eingestellten externen Programme nach einem Neustart der App verloren gingen
- Problem behoben, bei dem fehlgeschlagene Aktionen in der Liste ohne jede Meldung bleiben konnten
- Probleme behoben, bei denen Fenster auf Bildschirmen mit hoher Skalierung zu klein geöffnet wurden, die Bewertungssterne in der Listenansicht abgeschnitten waren und die Umschaltung im linken Bereich immer auf Englisch angezeigt wurde
- Problem verringert, bei dem der Speicherverbrauch bei wiederholtem Suchen oder wiederholtem Öffnen und Schließen von Fenstern wie den Einstellungen immer weiter anstieg

## v1.2.0

### Neue Funktionen
- Gruppierung hinzugefügt, mit der Medien in Gruppen angezeigt werden (mit ausblendbarer Gruppenliste als Inhaltsverzeichnis, Schaltfläche zum Springen sowie feiner Unterteilung nach Auflösung und Dateigröße)
- Updates direkt in der App hinzugefügt (für die Portable-Version und die Microsoft Store-Version, mit regelmäßiger Suche nach Updates, Überspringen einer Version und Benachrichtigung über das Ergebnis)
- Tastenkombinationen für häufige Aktionen hinzugefügt (`Enter` zum Öffnen, `Entf` zum Entfernen aus der Datenbank, `Strg+F` für das Suchfeld, `Strg+T` für eine neue Registerkarte, `Strg+W` zum Schließen einer Registerkarte)
- Die Akzentfarbe der App kann jetzt in den Einstellungen ausgewählt werden
- Miniaturansichten können jetzt in Originalgröße (hohe Auflösung) und für mehrere Medientypen auf einmal erstellt werden
- Die Reihenfolge der Filter-, Sortier- und Gruppierungsoptionen kann jetzt geändert werden
- Option zum Ausblenden der Schließen-Schaltfläche auf Registerkarten hinzugefügt
- Lautstärke und Stummschaltung bleiben bei der Videowiedergabe jetzt erhalten
- Der aufgeklappte Zustand der Ordner- und Albumstruktur wird jetzt für jede Registerkarte gespeichert und wiederhergestellt

### Verbesserungen
- Design der gesamten App überarbeitet (Registerkarten in der Titelleiste, Menü in einer einzigen Schaltfläche, Sortierung, Gruppierung und Filter in derselben Symbolleiste wie das Suchfeld sowie Verbesserungen an Detailbereich, Listenansicht, Rasterkarten, Statusleiste, Ordnerstruktur, Tags und Einstellungen)
- Änderungen in den Einstellungen, im Detailbereich und in der Filter-, Sortier- und Gruppierungsverwaltung werden jetzt einheitlich sofort übernommen und automatisch gespeichert
- Hinweis für leere Suchergebnisse hinzugefügt und die Anzeige nicht gefundener Dateien in allen Ansichten vereinheitlicht
- Tastaturbedienung, Barrierefreiheit (z. B. mit Sprachausgabe) und Lesbarkeit in Designs mit hohem Kontrast verbessert
- In der japanischen Anzeige sind die Einträge vom Einstellungsmenü bis zu den Spracheinstellungen jetzt zusätzlich auf Englisch beschriftet, damit die Spracheinstellungen leichter zu finden sind
- Leistung beim Starten und Beenden, Speicherbedarf beim Hinzufügen von Bildern, Zusammenfassung der Kartenmarkierungen und Aktualisierung der Ordnerstruktur während des Scannens verbessert
- Hintergrundaufgaben haben jetzt Prioritäten: Das Hinzufügen von Dateien, das Aktualisieren von Metadaten und das Übernehmen von Dateiänderungen werden auch während eines Ordnerscans oder der Duplikatprüfung bevorzugt ausgeführt
- Zuverlässigkeit und Schutz der Daten verbessert (automatische Sicherung der Datenbank vor Updates, sichereres Speichern der Einstellungs- und Statusdateien mit automatischer Absicherung bei Beschädigung, automatisches Löschen nicht mehr benötigter Miniaturansichten und Fehlermeldungen bei fehlgeschlagenen Aktionen)
- Beim Senden von Feedback werden Protokolle standardmäßig nicht mehr angehängt, und Benutzernamen in den Protokollpfaden werden unkenntlich gemacht
- Mindestgröße für Fenster festgelegt

### Fehlerbehebungen
- Problem behoben, bei dem nach dem Ändern der Sprache ein einzelner Neustart nicht ausreichte, um alle Texte zu aktualisieren
- Problem behoben, bei dem die Ordnerstruktur beim Aktualisieren der Dateiliste zugeklappt wurde
- Probleme mit dem Auslesen von Video- und Bildmetadaten, dem Seitenverhältnis von PDF-Miniaturansichten, nicht lesbaren PDF-Dateien und dem Abbruch des Hinzufügens bei nicht reagierender Videoverarbeitung behoben
- Probleme behoben, bei denen im Detailbereich neu erstellte Tags nicht zu den ausgewählten Dateien hinzugefügt wurden, die Tag-Anzeige veraltet blieb oder Tags beim Drücken von Enter doppelt hinzugefügt wurden
- Probleme mit der Reihenfolge von Gruppen, mit Elementen, die nach dem Bearbeiten in der alten Gruppe blieben, und mit doppelten oder fehlenden Elementen beim Laden weiterer Ergebnisse behoben
- Probleme mit der Genauigkeit der Duplikatsuche, mit veralteten Suchbedingungen nach dem Umbenennen oder Löschen von Alben und mit doppelten Sortierbedingungen oder Tag-Namen behoben
- Probleme mit der Ordnerüberwachung nach getrennten Laufwerken oder Fehlern, mit der Scananzeige bei verschachtelten Ordnern und mit dem Abbruch des gesamten Scans bei Fehlern in einzelnen Ordnern behoben
- Fehlende Kartenmarkierungen in Bereichen über die Datumsgrenze hinweg, Abstürze beim Öffnen nicht zugänglicher Dateien oder beim Schließen der Einstellungen während einer Eingabe, leere Fenster sowie viele weitere Stabilitäts- und Übersetzungsprobleme behoben

## Ältere Versionen

Informationen zu v1.1.1 und früheren Versionen finden Sie im [englischen](../../CHANGELOG.md) oder [japanischen](CHANGELOG.ja.md) Versionsverlauf.
