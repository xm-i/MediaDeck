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
