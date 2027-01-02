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
  <a href="README.de.md">Deutsch</a> ・
  <a href="README.es.md">Español</a> ・
  <a href="README.fr.md">Français</a> ・
  <a href="README.pt-BR.md">Português (Brasil)</a> ・
  <a href="README.ru.md">Русский</a> ・
  <b>Italiano</b>
</p>

<p align="center">
  <a href="https://mediadeck.xm-i.net">Sito web</a>
</p>

<p align="center">
  <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/hero.webp" width="900" alt="MediaDeck: esplorare una raccolta di foto, restringerla con una ricerca per tag e aprire una foto" />
</p>

---

MediaDeck è un gestore multimediale gratuito e open source per Windows. Basta indicare le cartelle in cui si trovano già foto, video, PDF e file ZIP per creare sul PC una raccolta veloce e facile da consultare. È possibile assegnare tag a piacere, filtrare per risoluzione, classificazione o data, vedere su una mappa dove sono state scattate le foto e tenere in ordine la raccolta quando i file cambiano, anche con decine di migliaia di elementi.

## Perché MediaDeck?

- **I file restano dove sono.** MediaDeck si limita a leggere le cartelle aggiunte. Nulla viene importato, copiato o caricato online, e la raccolta (database e miniature) resta sul PC.
- **Veloce anche con raccolte enormi.** I risultati compaiono già durante il caricamento, quindi lo scorrimento e la ricerca non si bloccano, con 500 file come con 50.000.
- **Cercare come si pensa.** È possibile digitare un tag, una cartella, un album o un luogo, oppure confrontare proprietà come `prop.Width >= 3840` o `prop.Rate > 3`, e combinare il tutto liberamente.
- **Tag che capiscono le varianti.** Assegnando a un tag una pronuncia e degli alias (ad esempio “Monte Fuji”, “Fujisan”, “富士山”), lo si trova con uno qualsiasi di essi.
- **Tutto in un unico posto.** Foto (anche RAW e HEIF), video, PDF e archivi ZIP stanno fianco a fianco nella stessa raccolta.
- **Gratuito e open source** con licenza GNU General Public License v3.0 e interfaccia in 11 lingue.

## Funzionalità

### Una ricerca che tiene il passo

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/search.webp" width="800" alt="Barra di ricerca con un tag e la finestra di dialogo per creare una condizione prop. (Rate ≥ 3)" />

- Le condizioni di ricerca diventano elementi da combinare: tag, cartelle, album, luoghi e parole chiave.
- Le condizioni di una riga sono combinate con AND; le righe aggiunte con “+ OR” sono combinate con OR. Fare clic con il pulsante destro del mouse su una condizione (o digitare una parola che inizia con `-`) per escludere le corrispondenze.
- Iniziare con `prop.` per confrontare risoluzione, dimensione del file, classificazione, date, tipo di file multimediale e altro.
- Filtri e ordinamenti si possono salvare come set di impostazioni, da cambiare con un clic.
- La ricerca corrente si può salvare come album intelligente: compare nell'albero degli album e mostra i risultati più recenti a ogni apertura.

### Tag con pronuncia e alias

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/tags.webp" width="800" alt="Ricerca che suggerisce il tag Mt. Fuji, accanto alla gestione tag con la pronuncia e gli alias" />

- I tag si organizzano in categorie e ognuno può avere una pronuncia e un numero qualsiasi di alias.
- I tag si possono inserire sotto un tag padre (ad esempio Animale > Gatto). Cercando o filtrando per tag padre vengono trovati anche i file con i tag figli.
- Dal riquadro dei dettagli si possono aggiungere tag a molti file insieme, con suggerimenti durante la digitazione.
- È possibile assegnare classificazioni e note ai file e usarle nella ricerca.
- È possibile importare le classificazioni e le parole chiave assegnate alle foto in Lightroom, digiKam ecc., lette dalle immagini e dai file `.xmp`. Prima si verifica cosa verrà aggiunto e i file originali non vengono mai modificati.

### Vedere dove sono state scattate le foto

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/map.webp" width="800" alt="Vista mappa con le foto raggruppate per posizione" />

- I dati sulla posizione vengono letti automaticamente dalle foto.
- Le foto vicine sono raggruppate e si separano ingrandendo la mappa.
- È possibile cercare per indirizzo o nome del luogo.
- È possibile mostrare in un elenco tutto ciò che si trova nell'area corrente della mappa.
- Per le foto senza posizione, è possibile impostarla facendo clic con il pulsante destro del mouse sulla mappa. Viene salvata solo nella raccolta; i file non vengono modificati.

### Raggruppare la raccolta e passare subito a un gruppo

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/grouping.webp" width="800" alt="Griglia raggruppata per cartella con un elenco di gruppi comprimibile a lato" />

- Raggruppamento per data, cartella, risoluzione, dimensione del file, classificazione e altro.
- Un elenco di gruppi comprimibile permette di passare a uno qualsiasi di essi anche nelle raccolte di grandi dimensioni.

### Lavorare a schede, con la vista preferita

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/views.webp" width="800" alt="Più schede nella barra del titolo, con la vista elenco e il riquadro dei dettagli" />

- Viste griglia, elenco, dettagli, mappa e calendario, da cambiare in qualsiasi momento.
- Schede e più finestre come in un browser web. Ogni scheda ricorda la propria ricerca, l'ordinamento e il layout.
- Visualizzatori integrati per immagini, video e PDF, oppure apertura dei file nell'app preferita.
- Selezionando da 2 a 4 immagini e scegliendo “Confronta affiancate” dal menu contestuale, si possono confrontare con zoom e spostamento sincronizzati. Senza uscire dal confronto è possibile classificarle, aggiungere tag o rimuovere le candidate una alla volta fino all'ultima.
- Si può partire direttamente dalla miniatura: riprodurre un video dal momento mostrato nella miniatura o aprire un PDF o un archivio alla pagina usata per crearla. Lo stesso vale per i programmi esterni che accettano una posizione iniziale.
- Basta passare il mouse su un video nella griglia per riprodurne un'anteprima senza audio. L'opzione si può disattivare nelle impostazioni.

### Sfogliare la raccolta da telefono o tablet

- Avviare il “Visualizzatore web” dal menu e scansionare il codice QR. La raccolta si apre nel browser, senza installare alcuna app sul dispositivo.
- È possibile cercare con suggerimenti di tag e cartelle, cambiare l'ordinamento e guardare foto e video.
- I formati che i browser non possono mostrare, come HEIC, RAW, MKV e WMV, vengono convertiti al momento.
- Possono connettersi solo i dispositivi della stessa rete locale. È inoltre possibile richiedere un PIN e attivare HTTPS. Usare la funzione solo su una rete attendibile, come quella di casa.

### Tenere in ordine la raccolta

| Rilevamento file duplicati | Conferma sincronizzazione file |
| :---: | :---: |
| <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/duplicates.webp" width="400" alt="Rilevamento file duplicati con un elenco di file identici" /> | <img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/file-sync.webp" width="400" alt="Finestra con i file spostati o eliminati al di fuori di MediaDeck" /> |

- Trova i file identici anche quando hanno nomi diversi.
- I file spostati, rinominati o eliminati in Esplora file vengono rilevati, e si sceglie quali modifiche applicare.
- È possibile scegliere qualsiasi fotogramma di un video come miniatura o rigenerare le miniature in blocco.
- In “Statistiche” si vedono numero e dimensioni per tipo, foto per anno e tag più usati. Fare clic su una voce, ad esempio i file senza tag, per cercarla.

### Perfettamente a suo agio in Windows

<img src="https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/appearance.webp" width="800" alt="MediaDeck con i temi chiaro e scuro e diversi colori principali" />

- Design Fluent con temi chiaro e scuro e colore principale a scelta.
- Disponibile in inglese, giapponese, cinese semplificato, cinese tradizionale, coreano, tedesco, spagnolo, francese, portoghese brasiliano, russo e italiano.
- Aggiornamento direttamente dall'app (versione Microsoft Store e versione portabile).

## File supportati

| Tipo | Formati |
| --- | --- |
| Immagini | JPEG, PNG, GIF, BMP, TIFF, WebP, HEIF/HEIC, PSD, RAW (CR2, CR3, NEF, ARW, DNG, ORF, RW2, RAF, PEF), ICO, PCX, Netpbm e altri (WebP, PSD e RAW sono inclusi nelle estensioni da analizzare solo nelle nuove installazioni, quindi chi usa già MediaDeck deve aggiungerli nelle impostazioni) |
| Video | MP4, MKV, AVI, MOV, WebM, WMV e altri formati leggibili da FFmpeg |
| PDF | Anteprima delle pagine e miniature |
| Archivi compressi | ZIP, 7z, RAR (come miniatura viene usata un'immagine contenuta nell'archivio; 7z e RAR sono inclusi nelle estensioni da analizzare solo nelle nuove installazioni, quindi chi usa già MediaDeck deve aggiungerli nelle impostazioni) |

## Per iniziare

**Requisiti:** Windows 10 versione 1809 o successiva, oppure Windows 11.

1. **Installare** MediaDeck dal [Microsoft Store](https://apps.microsoft.com/detail/9p4g7d3p2xm4), oppure scaricare lo zip più recente da [GitHub Releases](https://github.com/xm-i/MediaDeck/releases) ed estrarlo.
2. **Aggiungere le cartelle** in “Gestione cartelle”. MediaDeck le analizza in background e si può iniziare subito a sfogliarle.
3. **Cercare, assegnare tag ed esplorare.** Digitare nella barra di ricerca, aggiungere tag dal riquadro dei dettagli o passare alla vista mappa.

## Scelte rapide da tastiera

| Tasto | Azione |
| --- | --- |
| `Enter` | Apri il file selezionato |
| `F2` | Rinomina il file selezionato (classificazione e tag vengono mantenuti) |
| `Canc` | Rimuovi i file selezionati dalla raccolta (i file stessi vengono mantenuti) |
| `Ctrl+F` | Vai alla barra di ricerca |
| `Ctrl+T` | Nuova scheda |
| `Ctrl+W` | Chiudi la scheda |
| `Ctrl+B` | Mostra o nascondi il riquadro sinistro |
| `Ctrl+Maiusc+B` | Mostra o nascondi il riquadro dei dettagli |
| `Enter` / `Ctrl+Enter` | Cerca solo il valore selezionato nel riquadro sinistro ecc. / aggiungilo alle condizioni di ricerca (anche con clic / Ctrl+clic) |
| `Alt+←` / `Alt+→` | Indietro / avanti nella cronologia delle ricerche |
| `←` / `→` | File precedente / successivo nel visualizzatore dettagli |
| `Maiusc+←` / `Maiusc+→` | Indietro / avanti di 5 secondi in un video nel visualizzatore dettagli |
| `F11` | Anteprima a schermo intero nel visualizzatore dettagli (`F11` o `Esc` per uscire) |
| `F5` | Presentazione dal file corrente nel visualizzatore dettagli (`Barra spaziatrice` per la pausa, `Esc` per terminare) |
| `PageUp` / `PageDown` | Sfoglia le pagine di un PDF o di un archivio ZIP / 7z / RAR nel visualizzatore dettagli (anche con la rotellina del mouse) |
| `←` / `→` | Cambia l'immagine da classificare e taggare nella vista di confronto (`Esc` per chiudere) |
| `Esc` | Torna all'elenco da un file aperto in MediaDeck (funzionano anche i tasti del visualizzatore dettagli) |
| `1`–`5` / `0` | Classifica i file selezionati / riportali a senza classificazione nella griglia, nell'elenco, nel visualizzatore dettagli (anche a schermo intero e nella presentazione) e nella vista di confronto (anche con il tastierino numerico) |
| `F1` | Apri l'elenco delle scelte rapide da tastiera |
| `Ctrl+,` | Apri le impostazioni |
| `Ctrl+1`–`Ctrl+8` / `Ctrl+9` | Passa alla scheda da 1 a 8 a partire da sinistra / all'ultima scheda |
| `Ctrl+Maiusc+1`–`Ctrl+Maiusc+5` | Cambia visualizzazione (nell'ordine dei pulsanti in basso a destra) |
| `Ctrl+R` | Ripeti la ricerca con le condizioni correnti |
| `Ctrl++` / `Ctrl+-` | Miniature più grandi / più piccole |
| `Maiusc+Canc` | Sposta nel Cestino |
| `Ctrl+C` / `Ctrl+Maiusc+C` | Copia i file / copia i percorsi dei file |
| `Ctrl+E` | Apri cartella |
| `Ctrl+M` | Sposta in un'altra cartella |
| `Ctrl+D` | Confronta affiancate |
| `F` | Aggiungi ai preferiti / rimuovi dai preferiti |
| `Barra spaziatrice` | Riproduci / metti in pausa il video (durante una presentazione, metti in pausa / riprendi la presentazione) |
| `M` | Disattiva / riattiva l'audio del video |
| `,` / `.` | Indietro / avanti di un fotogramma in un video |

## Impostazioni e opzioni della riga di comando

Le impostazioni vengono create al primo avvio e si possono modificare nell'app: cartelle e tipi di file analizzati, numero di elementi per caricamento, programmi esterni per tipo di file multimediale (ad esempio VLC), visualizzazione e dimensioni delle miniature, colore principale e lingua di visualizzazione. I file si aprono in MediaDeck, a meno che un programma esterno non sia predefinito per il tipo di file multimediale.

Per tenere la raccolta in una cartella specifica (che conterrà impostazioni, file di stato, miniature e database), avviare MediaDeck con `--base`:

```powershell
MediaDeck.exe --base C:\MediaDeckData
```

Sono accettate le forme `--base <path>`, `--base=<path>` e `/base:<path>`.

## Feedback

Si è trovato un bug o si ha un'idea? Inviare un feedback dall'app o aprire una [issue](https://github.com/xm-i/MediaDeck/issues).

## Licenza

MediaDeck è distribuito con licenza [GNU General Public License v3.0](../../LICENSE) (GPL-3.0-only). Il codice sorgente di ogni versione è disponibile in questo repository e nei relativi [tag di rilascio](https://github.com/xm-i/MediaDeck/tags).

Le versioni fino alla v1.2.0 inclusa sono state distribuite con MIT License e restano sotto tale licenza.

Le librerie usate da MediaDeck e le relative licenze sono elencate in [THIRD-PARTY-NOTICES.md](../../THIRD-PARTY-NOTICES.md).

Le foto e i video di esempio negli screenshot provengono da [Wikimedia Commons](https://commons.wikimedia.org/) (CC BY, CC BY-SA, CC0 o pubblico dominio). Autori e licenze sono elencati in [credits.csv](https://raw.githubusercontent.com/wiki/xm-i/MediaDeck/images/credits.csv).

## Sviluppo

Tecnologie, struttura del progetto e istruzioni di compilazione si trovano nel [README in inglese](../../README.md#development). Le regole per collaboratori e assistenti IA si trovano in [AGENTS.md](../../AGENTS.md) (in giapponese).
