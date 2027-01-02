<p align="center">
  <img src="../../MediaDeck/Assets/Square150x150Logo.scale-200.png" width="128" height="128" alt="MediaDeck" />
</p>

<h1 align="center">MediaDeck</h1>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9p4g7d3p2xm4"><img src="https://img.shields.io/badge/Microsoft%20Store-Get%20it-0078d4?logo=microsoft" alt="Microsoft Store" /></a>
  <a href="https://github.com/xm-i/MediaDeck/releases/latest"><img src="https://img.shields.io/github/v/release/xm-i/MediaDeck?label=Download" alt="GitHub Releases" /></a>
  <a href="../../LICENSE"><img src="https://img.shields.io/badge/License-GPLv3-blue.svg" alt="GPL v3" /></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011-0078d4?logo=windows" alt="Windows 10 | 11" />
</p>

<p align="center">
  <a href="../../README.md">English</a> ・
  <a href="README.ja.md">日本語</a> ・
  <a href="README.zh-Hans.md">简体中文</a> ・
  <a href="README.zh-Hant.md">繁體中文</a> ・
  <a href="README.ko.md">한국어</a> ・
  <b>Deutsch</b> ・
  <a href="README.es.md">Español</a> ・
  <a href="README.fr.md">Français</a> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <a href="README.it.md">Italiano</a>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">Website</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: Fotobibliothek durchsuchen, mit einer Tag-Suche eingrenzen und ein Foto öffnen" />
</p>

---

MediaDeck ist eine kostenlose Open-Source-Medienverwaltung für Windows. Geben Sie die Ordner an, in denen Ihre Fotos, Videos, PDFs und ZIP-Dateien bereits liegen, und MediaDeck erstellt daraus eine schnell durchsuchbare Bibliothek auf Ihrem PC. Vergeben Sie Tags nach Ihren Vorstellungen, filtern Sie nach Auflösung, Bewertung oder Datum, sehen Sie auf einer Karte, wo Ihre Fotos entstanden sind, und halten Sie die Bibliothek auch bei Dateiänderungen in Ordnung, selbst bei Zehntausenden Elementen.

## Warum MediaDeck?

- **Ihre Dateien bleiben, wo sie sind.** MediaDeck liest nur die Ordner, die Sie hinzufügen. Nichts wird importiert, kopiert oder hochgeladen, und die Bibliothek (Datenbank und Miniaturansichten) liegt auf Ihrem PC.
- **Schnell, auch bei riesigen Bibliotheken.** Ergebnisse erscheinen schon während des Ladens. Scrollen und Suchen stocken nicht, ob mit 500 oder 50.000 Dateien.
- **Suchen, wie Sie denken.** Geben Sie einen Tag, einen Ordner, ein Album oder einen Ort ein, oder vergleichen Sie Eigenschaften wie `prop.Width >= 3840` oder `prop.Rate > 3`, und kombinieren Sie alles beliebig.
- **Tags, die Schreibvarianten verstehen.** Geben Sie einem Tag eine Aussprache und Aliase (zum Beispiel „Mt. Fuji“, „Fujisan“, „富士山“), und Sie finden ihn mit jeder Variante.
- **Alles an einem Ort.** Fotos (auch RAW und HEIF), Videos, PDFs und ZIP-Archive liegen nebeneinander in derselben Bibliothek.
- **Kostenlos und Open Source** unter der GNU General Public License v3.0, mit einer Benutzeroberfläche in 11 Sprachen.

## Funktionen

### Eine Suche, die mit Ihnen Schritt hält

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Suchleiste mit einem Tag und dem Dialogfeld zum Erstellen einer prop.-Bedingung (Rate ≥ 3)" />

- Suchbedingungen werden zu Bausteinen, die Sie mischen können: Tags, Ordner, Alben, Orte und Stichwörter.
- Bedingungen in einer Zeile werden mit AND verknüpft; mit „+ OR“ hinzugefügte Zeilen werden untereinander mit OR verknüpft. Klicken Sie mit der rechten Maustaste auf eine Bedingung (oder geben Sie ein Wort ein, das mit `-` beginnt), um Treffer auszuschließen.
- Mit `prop.` vergleichen Sie Auflösung, Dateigröße, Bewertung, Datum, Medientyp und mehr.
- Speichern Sie Filter und Sortierungen als Voreinstellungen und wechseln Sie mit einem Klick zwischen ihnen.
- Speichern Sie die aktuelle Suche als intelligentes Album: Es steht in der Albumstruktur und zeigt bei jedem Öffnen die neuesten Ergebnisse.

### Tags mit Aussprache und Aliasen

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Suche mit dem Vorschlag „Mt. Fuji“ neben der Tag-Verwaltung mit Aussprache und Aliasen" />

- Ordnen Sie Tags in Kategorien und geben Sie jedem eine Aussprache und beliebig viele Aliase.
- Ordnen Sie Tags einem übergeordneten Tag unter (zum Beispiel Tier > Katze). Wenn Sie nach dem übergeordneten Tag suchen oder filtern, werden auch Dateien mit den untergeordneten Tags gefunden.
- Fügen Sie im Detailbereich vielen Dateien gleichzeitig Tags hinzu, mit Vorschlägen während der Eingabe.
- Bewerten Sie Dateien, fügen Sie Notizen hinzu und suchen Sie danach.
- Importieren Sie Bewertungen und Stichwörter, die Sie Ihren Fotos in Lightroom, digiKam usw. gegeben haben, aus den Bildern und aus `.xmp`-Dateien. Sie prüfen den Inhalt vor dem Import, und die Originaldateien werden nie verändert.

### Sehen Sie, wo Ihre Fotos entstanden sind

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Kartenansicht mit nach Ort gruppierten Fotomarkierungen" />

- Standortdaten werden automatisch aus Ihren Fotos gelesen.
- Nahe beieinander liegende Fotos werden gruppiert und beim Vergrößern wieder aufgeteilt.
- Suchen Sie nach Adressen oder Ortsnamen.
- Listen Sie alles im aktuellen Kartenausschnitt auf.
- Legen Sie den Ort von Fotos ohne Standortdaten per Rechtsklick auf die Karte fest. Er wird nur in der Bibliothek gespeichert; Ihre Dateien werden nicht verändert.

### Bibliothek gruppieren und direkt zu einer Gruppe springen

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Nach Ordnern gruppiertes Raster mit einklappbarer Gruppenliste an der Seite" />

- Gruppieren Sie nach Datum, Ordner, Auflösung, Dateigröße, Bewertung und mehr.
- Über eine einklappbare Gruppenliste springen Sie auch in großen Bibliotheken zu jeder Gruppe.

### Mit Registerkarten arbeiten, nach Wunsch anzeigen

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Mehrere Registerkarten in der Titelleiste mit Listenansicht und Detailbereich" />

- Raster-, Listen-, Detail-, Karten- und Kalenderansicht, jederzeit umschaltbar.
- Registerkarten und mehrere Fenster wie im Webbrowser. Jede Registerkarte merkt sich ihre eigene Suche, ihre Sortierung und ihr Layout.
- Integrierte Anzeige für Bilder, Videos und PDFs, oder öffnen Sie Dateien in der App Ihrer Wahl.
- Wählen Sie 2 bis 4 Bilder aus und klicken Sie im Kontextmenü auf „Nebeneinander vergleichen“, um sie mit synchronem Zoom und synchroner Position zu vergleichen. Dabei können Sie Bilder direkt bewerten, mit Tags versehen und nacheinander aus dem Vergleich entfernen, bis nur noch eines übrig ist.
- Direkt bei der Miniaturansicht einsteigen: Spielen Sie ein Video ab dem Moment ab, den die Miniaturansicht zeigt, oder öffnen Sie ein PDF oder Archiv auf der dafür verwendeten Seite. Das geht auch mit externen Programmen, die eine Startposition unterstützen.
- Im Raster wird eine Vorschau ohne Ton abgespielt, sobald Sie mit der Maus auf ein Video zeigen. In den Einstellungen können Sie dies deaktivieren.

### Auf dem Smartphone oder Tablet ansehen

- Starten Sie den „Web-Viewer“ über das Menü und scannen Sie den QR-Code. Ihre Bibliothek wird im Browser geöffnet, ohne dass Sie auf dem Gerät eine App installieren müssen.
- Suchen Sie mit Vorschlägen für Tags und Ordner, ändern Sie die Sortierung und sehen Sie sich Fotos und Videos an.
- Formate, die Browser nicht anzeigen können, etwa HEIC, RAW, MKV und WMV, werden direkt umgewandelt.
- Nur Geräte im selben lokalen Netzwerk können eine Verbindung herstellen. Sie können außerdem eine PIN verlangen und HTTPS aktivieren. Verwenden Sie die Funktion nur in einem vertrauenswürdigen Netzwerk, zum Beispiel zu Hause.

### Ordnung in der Bibliothek halten

| Duplikatsuche | Dateiänderungen überprüfen |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Duplikatsuche mit einer Liste identischer Dateien" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Fenster mit Dateien, die außerhalb von MediaDeck verschoben oder gelöscht wurden" /> |

- Finden Sie identische Dateien, auch wenn ihre Namen abweichen.
- Im Explorer verschobene, umbenannte oder gelöschte Dateien werden erkannt, und Sie entscheiden, welche Änderungen übernommen werden.
- Wählen Sie ein beliebiges Einzelbild eines Videos als Miniaturansicht, oder erstellen Sie viele Miniaturansichten auf einmal neu.
- Unter „Statistik“ sehen Sie Anzahl und Größe nach Typ, Fotos nach Jahr und die am häufigsten verwendeten Tags. Klicken Sie auf einen Eintrag, etwa Dateien ohne Tags, um danach zu suchen.

### Fügt sich nahtlos in Windows ein

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck im hellen und dunklen Design mit verschiedenen Akzentfarben" />

- Fluent Design mit hellem und dunklem Design und wählbarer Akzentfarbe.
- Verfügbar auf Englisch, Japanisch, Chinesisch (vereinfacht und traditionell), Koreanisch, Deutsch, Spanisch, Französisch, brasilianischem Portugiesisch, Russisch und Italienisch.
- Aktualisierung direkt in der App (Microsoft Store-Version und portable Version).

## Unterstützte Dateien

| Typ | Formate |
| --- | --- |
| Bilder | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm und weitere (WebP, PSD und RAW gehören nur bei Neuinstallationen zu den zu scannenden Dateierweiterungen, bestehende Benutzer fügen sie in den Einstellungen hinzu) |
| Videos | MP4, MKV, AVI, MOV, WebM, WMV und weitere Formate, die FFmpeg lesen kann |
| PDF | Seitenvorschau und Miniaturansichten |
| Archive | ZIP, 7z, RAR (ein enthaltenes Bild dient als Miniaturansicht; 7z und RAR gehören nur bei Neuinstallationen zu den zu scannenden Dateierweiterungen, bestehende Benutzer fügen sie in den Einstellungen hinzu) |

## Erste Schritte

**Voraussetzungen:** Windows 10 Version 1809 oder höher oder Windows 11.

1. **Installieren:** Laden Sie MediaDeck aus dem [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4), oder laden Sie die neueste ZIP-Datei von [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) herunter und entpacken Sie sie.
2. **Ordner hinzufügen:** Fügen Sie Ihre Ordner in der „Ordnerverwaltung“ hinzu. MediaDeck scannt sie im Hintergrund, und Sie können sofort loslegen.
3. **Suchen, taggen und entdecken:** Geben Sie etwas in die Suchleiste ein, fügen Sie im Detailbereich Tags hinzu, oder wechseln Sie zur Kartenansicht.

## Tastenkombinationen

| Taste | Aktion |
| --- | --- |
| `Enter` | Ausgewählte Datei öffnen |
| `F2` | Ausgewählte Datei umbenennen (Bewertung und Tags bleiben erhalten) |
| `Entf` | Ausgewählte Dateien aus der Bibliothek entfernen (die Dateien selbst bleiben erhalten) |
| `Strg+F` | Zur Suchleiste wechseln |
| `Strg+T` | Neue Registerkarte |
| `Strg+W` | Registerkarte schließen |
| `Strg+B` | Linken Bereich ein- oder ausblenden |
| `Strg+Umschalt+B` | Detailbereich ein- oder ausblenden |
| `Enter` / `Strg+Enter` | Nur nach dem im linken Bereich usw. ausgewählten Wert suchen / ihn zu den Suchbedingungen hinzufügen (auch mit Klick / Strg+Klick) |
| `Alt+←` / `Alt+→` | Im Suchverlauf zurück / vor |
| `←` / `→` | Vorherige / nächste Datei in der Detailanzeige |
| `Umschalt+←` / `Umschalt+→` | Video in der Detailanzeige 5 Sekunden zurück / vor |
| `F11` | Vollbildvorschau in der Detailanzeige (Beenden mit `F11` oder `Esc`) |
| `F5` | Diashow ab der aktuellen Datei in der Detailanzeige (`Leertaste` zum Anhalten, `Esc` zum Beenden) |
| `PageUp` / `PageDown` | Seiten eines PDFs oder ZIP-/7z-/RAR-Archivs in der Detailanzeige umblättern (auch mit dem Mausrad) |
| `←` / `→` | In der Vergleichsansicht das Bild wechseln, das bewertet und mit Tags versehen wird (Schließen mit `Esc`) |
| `Esc` | Von einer in MediaDeck geöffneten Datei zur Liste zurückkehren (dort gelten auch die Tasten der Detailanzeige) |
| `1`–`5` / `0` | Ausgewählte Dateien im Raster, in der Liste, in der Detailanzeige (auch im Vollbild und in der Diashow) und in der Vergleichsansicht bewerten / auf „Nicht bewertet“ zurücksetzen (auch mit dem Ziffernblock) |
| `F1` | Liste der Tastenkombinationen öffnen |
| `Strg+,` | Einstellungen öffnen |
| `Strg+1`–`Strg+8` / `Strg+9` | Zur 1. bis 8. Registerkarte von links / zur letzten Registerkarte wechseln |
| `Strg+Umschalt+1`–`Strg+Umschalt+5` | Ansicht wechseln (in der Reihenfolge der Schaltflächen unten rechts) |
| `Strg+R` | Mit den aktuellen Bedingungen erneut suchen |
| `Strg++` / `Strg+-` | Größere / kleinere Miniaturansichten |
| `Umschalt+Entf` | In den Papierkorb verschieben |
| `Strg+C` / `Strg+Umschalt+C` | Dateien kopieren / Dateipfade kopieren |
| `Strg+E` | Ordner öffnen |
| `Strg+M` | In einen anderen Ordner verschieben |
| `Strg+D` | Nebeneinander vergleichen |
| `F` | Zu Favoriten hinzufügen / aus Favoriten entfernen |
| `Leertaste` | Video wiedergeben / anhalten (während einer Diashow: Diashow anhalten / fortsetzen) |
| `M` | Video stummschalten / Stummschaltung aufheben |
| `,` / `.` | Video ein Bild zurück / vor |

## Einstellungen und Befehlszeilenoptionen

Die Einstellungen werden beim ersten Start angelegt und lassen sich in der App ändern: gescannte Ordner und Dateitypen, Anzahl der auf einmal geladenen Elemente, externe Programme je Medientyp (zum Beispiel VLC), Anzeige und Größe der Miniaturansichten, Akzentfarbe und Anzeigesprache. Dateien werden in MediaDeck geöffnet, sofern für den Medientyp kein externes Programm als Standard festgelegt ist.

Um die Bibliothek in einem bestimmten Ordner abzulegen (Einstellungen, Statusdateien, Miniaturansichten und Datenbank werden darin gespeichert), starten Sie MediaDeck mit `--base`:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

`--base <path>`, `--base=<path>` und `/base:<path>` sind gleichermaßen möglich.

## Feedback

Sie haben einen Fehler gefunden oder eine Idee? Senden Sie Feedback aus der App, oder erstellen Sie ein [Issue](https://github.com/xm-i/MediaDeck/issues).

## Lizenz

MediaDeck wird unter der [GNU General Public License v3.0](../../LICENSE) (GPL-3.0-only) veröffentlicht. Den Quellcode jeder Version erhalten Sie in diesem Repository und über die [Release-Tags](https://github.com/xm-i/MediaDeck/tags).

Versionen bis einschließlich v1.2.0 wurden unter der MIT License veröffentlicht und bleiben unter dieser Lizenz.

Die von MediaDeck verwendeten Bibliotheken und ihre Lizenzen sind in [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md) aufgeführt.

Die Beispielfotos und -videos in den Screenshots stammen von [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 oder gemeinfrei). Urheber und Lizenzen stehen in [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

## Entwicklung

Technologien, Projektstruktur und Build-Anleitung finden Sie in der [englischen README](../../README.md#development). Die Regeln für Mitwirkende und KI-Assistenten stehen in [AGENTS.md](../../AGENTS.md) (auf Japanisch).
