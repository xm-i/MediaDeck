# Note sulla versione

<p align="center">
  <a href="../../CHANGELOG.md">English</a> ・
  <a href="CHANGELOG.ja.md">日本語</a> ・
  <a href="CHANGELOG.zh-Hans.md">简体中文</a> ・
  <a href="CHANGELOG.zh-Hant.md">繁體中文</a> ・
  <a href="CHANGELOG.ko.md">한국어</a> ・
  <a href="CHANGELOG.de.md">Deutsch</a> ・
  <a href="CHANGELOG.es.md">Español</a> ・
  <a href="CHANGELOG.fr.md">Français</a> ・
  <a href="CHANGELOG.pt-BR.md">Português (Brasil)</a> ・
  <a href="CHANGELOG.ru.md">Русский</a> ・
  <b>Italiano</b>
</p>

## v2.1.0

### Nuove funzionalità
- Aggiunta la visualizzazione “Calendario”, che mostra i file per data (la vista mensile mostra per ogni giorno una miniatura rappresentativa e il numero di file, quella annuale indica il numero di file con l'intensità del colore; è possibile scegliere tra data di acquisizione, di creazione, di modifica o di aggiunta)
- Aggiunta a GitHub Releases una versione con programma di installazione, che si installa eseguendo `Setup.exe` (lo zip della versione Portable resta disponibile)
- Nel Visualizzatore web ora è possibile leggere archivi compressi e PDF una pagina alla volta (si aprono all'ultima pagina letta e si può scegliere il verso di lettura)
- Nel Visualizzatore web ora è possibile sfogliare cartelle, tag e album e filtrare per classificazione o con i filtri salvati nell'app
- Nel Visualizzatore web ora è possibile avviare una presentazione delle foto e consultare informazioni come data di acquisizione, tag e classificazione
- Nel Visualizzatore web ora è possibile riprendere i video dal punto in cui erano stati interrotti nell'app, cambiare la velocità di riproduzione e saltare di 10 secondi
- Ora è possibile vedere i dispositivi che hanno usato di recente il Visualizzatore web e disconnetterli uno alla volta (disponibile quando “Richiedi un PIN” è attivo)

### Miglioramenti
- Nel Visualizzatore web le foto ora seguono il dito durante lo scorrimento e si ingrandiscono allargando le dita o con un doppio tocco; anche il passaggio alla foto precedente o successiva è più rapido
- Il Visualizzatore web ora mantiene la ricerca e i filtri dopo il ricaricamento della pagina e, alla chiusura di un file, porta l'elenco all'ultimo visualizzato
- Il Visualizzatore web ora mantiene l'accesso anche dopo il riavvio dell'app (dopo 30 giorni di inutilizzo è necessario accedere di nuovo)
- Il PC non va più in sospensione automaticamente mentre si usa il Visualizzatore web (si può disattivare con “Mantieni attivo il PC durante la visualizzazione”)
- Le modifiche a schede, condizioni di ricerca e impostazioni vengono ora salvate automaticamente durante l'uso, così è più difficile perderle se l'app si chiude in modo imprevisto
- Nelle nuove installazioni, le estensioni da analizzare comprendono ora WebP, PSD e i formati RAW delle principali fotocamere (se si aggiorna da una versione precedente, aggiungerli alle estensioni da analizzare nelle impostazioni)
- All'apertura di Gestione cartelle vengono ora mostrate subito le impostazioni della prima cartella

### Correzioni di bug
- Corretti i problemi dei file TIFF e RAW delle fotocamere per cui non era possibile leggere informazioni come data di acquisizione e fotocamera, e per cui le dimensioni o la miniatura erano errate o si verificava un errore di lettura (i file già aggiunti si correggono con “Rielabora”; rigenerare le miniature separatamente)
- Corretto un problema del Visualizzatore web per cui non era possibile proseguire dall'ultimo file durante il caricamento del resto dell'elenco
- Corretto un problema del Visualizzatore web per cui, se l'elenco non poteva essere caricato, il caricamento veniva ripetuto senza pause

## v2.0.0

### Nuove funzionalità
- Aggiunte nove lingue di visualizzazione: cinese semplificato, cinese tradizionale, coreano, tedesco, spagnolo, francese, portoghese (Brasile), russo e italiano (11 lingue in totale, con il giapponese e l'inglese)
- Aggiunto il “Visualizzatore web”, che permette di sfogliare la raccolta nel browser di uno smartphone o di un tablet nella stessa rete locale (con connessione tramite codice QR, ricerca, ordinamento e conversione dei video che il browser non può riprodurre; è possibile configurare anche PIN e HTTPS)
- Aggiunto “Confronta affiancate”, che permette di confrontare da 2 a 4 immagini con zoom e spostamento sincronizzati
- Ora è possibile combinare le condizioni di ricerca con OR ed escludere le corrispondenze
- Aggiunti gli album intelligenti, che salvano le condizioni di ricerca e mostrano i risultati più recenti a ogni apertura
- Ora è possibile inserire i tag sotto un tag padre (cercando il tag padre vengono trovati anche i file con i tag figli)
- Aggiunto un elenco “Tag” nel riquadro sinistro, per cercare subito in base al tag selezionato
- Ora è possibile cercare in base a informazioni come data di acquisizione, fotocamera e obiettivo, e ordinare e raggruppare per data di acquisizione e durata
- Ora è possibile scorrere indietro e avanti la cronologia delle ricerche con i pulsanti Indietro e Avanti del mouse o con `Alt+←` / `Alt+→`
- Ora è possibile assegnare la classificazione con i tasti numerici (`1`–`5` per classificare, `0` per nessuna classificazione)
- Ora è possibile rinominare i file (`F2`), spostarli all'interno delle cartelle aggiunte e spostarli nel Cestino direttamente dall'app
- Ora è possibile trascinare i file per aggiungerli agli album, assegnare loro tag, aggiungerli da Esplora file e passarli ad altre app
- Ora è possibile copiare file e immagini dal menu contestuale
- Ora è possibile trascinare una scheda per staccarla in una nuova finestra o spostarla in un'altra finestra
- Nel visualizzatore dettagli ora è possibile ingrandire e spostare le immagini, passare a schermo intero (`F11`), andare al file precedente o successivo (`←` / `→`) e avviare una presentazione (`F5`)
- Nel visualizzatore dettagli ora è possibile sfogliare una alla volta le pagine dei PDF e le immagini contenute negli archivi compressi
- Aggiunti al lettore video la velocità di riproduzione, i salti di 10 secondi, la riproduzione a ciclo continuo, la ripetizione di un intervallo e la scelta della traccia audio e dei sottotitoli
- Ora è possibile riprendere i video di almeno 5 minuti dall'ultima posizione (si può disattivare nelle impostazioni)
- Al passaggio del mouse su un video nella griglia, viene ora riprodotta un'anteprima senza audio (si può disattivare nelle impostazioni)
- Aggiunto “Riproduci dalla posizione della miniatura” al menu contestuale dei video, che avvia la riproduzione dalla scena usata per la miniatura. Per PDF e archivi compressi è possibile scegliere “Mostra dalla pagina della miniatura”, e i programmi esterni che accettano una posizione iniziale si possono aprire allo stesso modo (non disponibile per le miniature create con la v1.2.0 o versioni precedenti; per usarlo, rigenerare la miniatura)
- Aggiunto il supporto per gli archivi compressi 7z e RAR (se si aggiorna da una versione precedente, aggiungerli alle estensioni da analizzare nelle impostazioni)
- Nella mappa ora è possibile elencare i file dell'area visualizzata e impostare la posizione dei file che non ne hanno una (la posizione viene salvata solo nella raccolta e i file non vengono modificati)
- Aggiunte le “Statistiche”, che mostrano numero e dimensioni per tipo, anni di acquisizione, tag più usati e altro
- Aggiunta la “Manutenzione”, dove è possibile eseguire il backup del database e ripristinarlo
- Aggiunta la “Console log”, dove è possibile consultare e copiare i dettagli degli errori

### Miglioramenti
- La licenza passa dalla MIT License alla GNU General Public License v3.0 (le versioni fino alla v1.2.0 restano sotto MIT License)
- Rinnovato il formato di salvataggio della raccolta (al primo avvio viene creato un backup, poi la raccolta viene aggiornata automaticamente; una raccolta aggiornata non può essere aperta con la v1.2.0 o versioni precedenti)
- Ora è possibile nascondere il riquadro sinistro e quello dei dettagli (`Ctrl+B` / `Ctrl+Maiusc+B`), e ordinamento, raggruppamento e filtri restano disponibili anche nelle finestre strette
- La posizione e le dimensioni delle finestre vengono ora memorizzate e ripristinate all'apertura successiva
- Quando sono selezionati più file, il riquadro dei dettagli mostra ora totali, intervalli e numero di file per ogni valore
- Nel rilevamento dei file duplicati ora è possibile confrontare fianco a fianco miniature e informazioni per scegliere quali file conservare
- Le condizioni nella casella di ricerca sono ora più facili da distinguere, e le dimensioni dei file si possono inserire con l'unità di misura, ad esempio “400MB”
- I file nei gruppi di cartelle non compaiono più uno per uno nei risultati della ricerca (si può cambiare con “Mostra il contenuto dei gruppi di cartelle”)
- La rigenerazione in blocco delle miniature ora continua anche dopo la chiusura della finestra e può usare la stessa scena o pagina della miniatura attuale (le miniature create con la v1.2.0 o versioni precedenti vengono ricreate come al momento dell'aggiunta del file, anche se la scena o l'immagine era stata scelta manualmente)
- I file che non è possibile leggere vengono ora aggiunti e contrassegnati con un errore di lettura
- Ora è possibile impostare per ogni cartella se analizzarla automaticamente all'avvio
- Velocizzati il caricamento degli elenchi, l'aggiunta dei file, la modifica in blocco della classificazione e la visualizzazione nel visualizzatore dettagli, e ridotto l'uso della memoria
- L'avanzamento delle attività in background è ora più chiaro, e alla chiusura dell'app le attività vengono interrotte in modo sicuro
- Migliorati l'uso con la sola tastiera e la lettura con le utilità per la lettura dello schermo, e aggiunte spiegazioni alle voci poco chiare
- Date, numeri, dimensioni dei file e note sulla versione nella notifica di aggiornamento seguono ora la lingua di visualizzazione

### Correzioni di bug
- Corretto un problema della versione Portable per cui l'aggiornamento dell'app eliminava i dati della raccolta se la posizione di salvataggio era indicata con un percorso relativo come `--base data`. Non è possibile evitarlo quando si aggiorna dalla v1.2.0: prima di aggiornare, chiudere l'app e spostare la posizione di salvataggio che si trova nella cartella `current` (`current\data` nel caso di `--base data`) nello stesso punto in cui si trova `Update.exe`
- Corretti i problemi della versione Portable per cui un aggiornamento non riuscito poteva essere segnalato come completato e per cui, riavviando l'app con un aggiornamento in sospeso, quella in esecuzione veniva chiusa forzatamente
- Corretto un problema per cui, in presenza di filtri aggiunti, le schede aperte dopo la chiusura di un'altra scheda risultavano vuote
- Corretto un problema per cui le impostazioni potevano tornare ai valori iniziali se all'avvio non era possibile leggere il relativo file
- Corretto un problema per cui un file con un contenuto diverso poteva essere scambiato per un file spostato, assegnando tag e classificazione al file sbagliato
- Corretti i problemi per cui l'app si bloccava rimuovendo una condizione di ricerca con `Backspace` e un numero digitato diventava 0 premendo `Enter`
- Corretto un problema per cui i file senza classificazione non venivano trovati indicando una classificazione pari a 0 nella ricerca o in un filtro
- Corretto un problema per cui i file nelle sottocartelle non venivano trovati cercando in una cartella scelta tra i suggerimenti o situata direttamente nella radice di un'unità
- Corretto un problema per cui video e foto in verticale potevano essere aggiunti come orizzontali (i file già aggiunti si correggono con “Rielabora”)
- Corretti i problemi per cui la creazione di un tag diverso da un altro solo per maiuscole e minuscole causava un errore, l'assegnazione dei tag non riusciva in caso di modifiche contemporanee in un'altra scheda e il numero di utilizzi dei tag non era aggiornato
- Corretto un problema per cui i programmi esterni impostati per i gruppi di cartelle andavano persi al riavvio dell'app
- Corretto un problema per cui poteva non comparire alcun messaggio quando un'operazione eseguita dall'elenco non riusciva
- Corretti i problemi per cui le finestre si aprivano troppo piccole sugli schermi con ridimensionamento elevato, le stelle della classificazione apparivano tagliate nella visualizzazione elenco e il selettore del riquadro sinistro era sempre in inglese
- Ridotto un problema per cui l'uso della memoria continuava ad aumentare eseguendo ripetutamente ricerche o aprendo e chiudendo finestre come le impostazioni

## v1.2.0

### Nuove funzionalità
- Aggiunto il raggruppamento, che mostra i contenuti multimediali suddivisi in gruppi (con un elenco dei gruppi comprimibile in forma di indice, un pulsante per andare a un gruppo e suddivisioni più dettagliate per risoluzione e dimensioni del file)
- Aggiunto l'aggiornamento direttamente dall'app (per la versione Portable e per quella di Microsoft Store, con controllo periodico, possibilità di ignorare una versione e notifica dell'esito)
- Aggiunti i tasti di scelta rapida per le azioni principali (`Enter` per aprire, `Canc` per rimuovere dal database, `Ctrl+F` per passare alla casella di ricerca, `Ctrl+T` per aprire una nuova scheda, `Ctrl+W` per chiudere una scheda)
- Ora è possibile scegliere il colore principale dell'app nelle impostazioni
- Ora è possibile generare miniature nelle dimensioni originali (alta risoluzione) e generare in blocco le miniature di più tipi di media
- Ora è possibile cambiare l'ordine delle opzioni di filtro, ordinamento e raggruppamento
- Aggiunta un'opzione per nascondere il pulsante Chiudi nelle schede
- Il volume e lo stato di disattivazione dell'audio vengono ora mantenuti durante la riproduzione dei video
- Le cartelle e gli album espansi nella struttura ad albero vengono ora salvati e ripristinati per ogni scheda

### Miglioramenti
- Rinnovato l'aspetto di tutta l'app (schede integrate nella barra del titolo, menu riunito in un unico pulsante, ordinamento, raggruppamento e filtri nella stessa barra degli strumenti della casella di ricerca, aspetto e facilità d'uso migliorati per il riquadro dei dettagli, la visualizzazione elenco, le schede della griglia, la barra di stato, l'albero delle cartelle, i tag e le impostazioni)
- Le modifiche alle impostazioni, al riquadro dei dettagli e alla gestione di filtri, ordinamenti e raggruppamenti vengono ora sempre applicate subito e salvate automaticamente
- Aggiunto un messaggio quando la ricerca non dà risultati e uniformata la visualizzazione dei file non trovati in tutte le viste
- Migliorati l'uso da tastiera, l'accessibilità con le utilità per la lettura dello schermo e la visibilità nei temi a contrasto elevato
- Quando l'app è in giapponese, le voci che portano alle impostazioni della lingua riportano ora anche il testo in inglese, per trovarle più facilmente
- Migliorati la velocità di avvio e chiusura, l'uso della memoria durante l'aggiunta di immagini, il raggruppamento dei segnaposto sulla mappa e l'aggiornamento dell'albero delle cartelle durante l'analisi
- Le attività in background hanno ora delle priorità: l'aggiunta di file, l'aggiornamento dei metadati e l'applicazione delle modifiche ai file vengono eseguiti per primi, anche durante l'analisi delle cartelle o la ricerca dei duplicati
- Migliorate la stabilità e la protezione dei dati (backup automatico del database prima degli aggiornamenti, salvataggio più sicuro dei file di impostazioni e di stato con isolamento automatico se danneggiati, eliminazione automatica delle miniature non più usate e notifiche in caso di operazioni non riuscite)
- Quando si invia un feedback, i log non vengono più allegati per impostazione predefinita e i nomi utente presenti nei relativi percorsi vengono nascosti
- Impostate dimensioni minime per la finestra

### Correzioni di bug
- Corretto un problema per cui, dopo il cambio della lingua, un solo riavvio non bastava ad aggiornare tutti i testi
- Corretto un problema per cui l'albero delle cartelle si comprimeva quando l'elenco dei file veniva aggiornato
- Corretti i problemi relativi alla lettura dei metadati di video e immagini, alle proporzioni delle miniature PDF, ai PDF non leggibili e all'aggiunta dei file che si interrompeva quando l'elaborazione dei video non rispondeva
- Corretti i problemi per cui i tag creati nel riquadro dei dettagli non venivano applicati ai file selezionati, i tag visualizzati non erano aggiornati o venivano aggiunti due volte premendo Enter
- Corretti i problemi relativi all'ordine dei gruppi, agli elementi che restavano nel gruppo precedente dopo una modifica e agli elementi duplicati o mancanti quando se ne caricavano altri
- Corretti i problemi relativi alla precisione del rilevamento dei file duplicati, alle condizioni di ricerca non aggiornate dopo la ridenominazione o l'eliminazione di un album e alle condizioni di ordinamento o ai nomi di tag duplicati
- Corretti i problemi relativi al monitoraggio delle cartelle che non riprendeva dopo la disconnessione di un'unità o un errore, all'indicatore di analisi delle cartelle annidate e all'analisi che si interrompeva se una cartella non riusciva
- Corretti i segnaposto mancanti nelle aree della mappa che attraversano la linea internazionale del cambio di data, gli arresti anomali all'apertura di file inaccessibili o alla chiusura delle impostazioni durante la digitazione, le finestre vuote e molti altri problemi di stabilità e traduzione

## Versioni precedenti

Per la v1.1.1 e le versioni precedenti, vedere le note sulla versione in [inglese](../../CHANGELOG.md) o in [giapponese](CHANGELOG.ja.md).
