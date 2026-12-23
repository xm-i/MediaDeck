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
