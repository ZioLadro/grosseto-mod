# Mod "Grosseto" per Schedule I: seconda parte

Questo prompt estende `prompt-mod-grosseto.md`. Leggilo prima di iniziare: se non lo trovi nella cartella del progetto, chiedimelo. Restano valide tutte le sue regole di lavoro (non inventare API, lavorare a fasi, proteggere i salvataggi, non modificare i file originali). **Dove i due testi sono in contrasto, vale questo.**

Prima di tutto guarda lo stato del progetto: quali fasi sono già fatte, quali no. Poi aggiorna `PLAN.md` integrando i punti qui sotto e **fermati per la mia approvazione**.

## Base tecnica aggiornata

- S1API 3.3.0 supporta la versione 0.4.8 del gioco, sia Mono sia IL2CPP: https://github.com/ifBars/S1API/releases/tag/v3.3.0
- Le note di versione citano regioni di mappa, proprietà, clienti e dealer personalizzati. Verifica nel sorgente cosa offrono davvero e usale al posto di soluzioni scritte da zero.
- Se il gioco installato è 0.4.9 beta o successivo, controlla di nuovo la compatibilità.
- Tutti i numeri qui sotto sono valori iniziali e vanno in `MelonPreferences`.
- "Reputazione" indica il livello di relazione con il singolo cliente, già presente nel gioco. Lo scrivo su scala 0-5: verifica la scala reale e converti le soglie.

## 1. Sblocco dei clienti

- Tutti i clienti nuovi vivono a Grosseto e si sbloccano **con il sistema originale del gioco**: campione gratuito, poi connessioni che presentano altri clienti. Riusa le classi del gioco, non creare un sistema parallelo.
- Devono comparire nell'app Contatti con le loro connessioni, in una regione "Grosseto".
- Disponibili subito, all'arrivo a Grosseto: Fedem, GG, Ciaccino. Gli altri seguono la colonna "Presentato da" nella tabella del punto 2.

**Visite a casa**
- Prima della soglia, il cliente compra solo con gli appuntamenti normali del gioco, in giro per Grosseto.
- A **reputazione 3** con quel cliente si sblocca la visita a casa. Lo sblocco è individuale e viene comunicato con un messaggio del cliente.
- Se la reputazione scende sotto 2,5, le visite si sospendono finché non torna a 3.

## 2. Clienti di Grosseto

Agli otto del primo prompt si aggiungono dodici personaggi. Sono tutti adulti e di fantasia.

| Nome | Personalità | Stile dei messaggi | Qualità richiesta | Budget | Presentato da |
|---|---|---|---|---|---|
| Fedem | Già definito | Già definito | Media | Medio | Disponibile subito |
| GG | Già definito | Già definito | Bassa | Medio | Disponibile subito |
| Ciaccino | Fornaio, sveglio di notte | Orari assurdi, parla di cibo | Bassa | Basso | Disponibile subito |
| Blackmouth | Già definito | Già definito | Media | Medio | Fedem |
| B8 | Già definito | Già definito | Media | Medio | GG |
| Lampo | Fattorino, sempre di corsa | Una o due parole, senza verbi | Bassa | Basso | GG |
| Dude | Già definito | Già definito | Bassa | Medio | Ciaccino |
| Bistecca | Macellaio, compra tanto | TUTTO MAIUSCOLO | Media | Alto | Ciaccino |
| Zanzara | Insistente, scrive di continuo | Molti messaggi corti di fila | Bassa | Basso | Dude |
| Nebbia | Musicista distratto | Frasi lasciate a metà | Media | Basso | Dude |
| Tramontana | Barista schietta | Diretta, ironica | Media | Medio | Blackmouth |
| Zladro | Già definito | Già definito | Media | Medio | Blackmouth |
| Horseman | Già definito | Già definito | Alta | Medio | Bistecca |
| Cinghio | Cacciatore brontolone | Si lamenta sempre, poi compra | Bassa | Medio | Bistecca |
| Tordo | Contadino all'antica | Scrive come in un telegramma | Media | Basso | Horseman |
| Spigola | Pescatrice di Marina | Gergo di mare, meteo | Media | Medio | Zladro |
| Bacco | Oste, compra per le feste | Allegro, tanti punti esclamativi | Media | Alto | Cinghio |
| Morellino | Vignaiolo raffinato | Descrive la merce come un vino | Alta | Alto | Spigola |
| Gyallus | Già definito | Già definito | Alta | Alto | Morellino |
| La Contessa | Nobildonna decaduta | Dà del Lei, tono altezzoso | Altissima | Molto alto | Gyallus |

- Ogni cliente ha aspetto, casa, orari e percorso propri nel centro storico.
- Con 20 clienti, porta il limite a 8 messaggi al giorno e 3 richieste attive. Le visite a casa restano massimo 2 al giorno.
- Verifica con un test che ogni cliente sia raggiungibile seguendo le connessioni.

## 3. Numero sconosciuto

- Tutti i clienti di Grosseto scrivono come **"Numero sconosciuto"** finché non raggiungi la **reputazione massima** (5) con loro. Si vedono solo le ultime tre cifre, per esempio `Numero sconosciuto ...427`.
- Niente nome, ritratto o scheda contatto collegata alla conversazione, notifiche comprese. Nell'app Contatti il cliente è visibile, ma senza alcun legame con il numero.
- Ogni cliente usa un numero stabile: il giocatore può riconoscerlo dalle cifre e dallo stile. Il cliente non si firma mai.
- L'identità si scopre all'incontro. Il messaggio di sblocco delle visite rispetta la stessa regola.
- A reputazione massima il cliente si presenta e il contatto viene salvato **per sempre** con nome e ritratto, anche se la reputazione poi cala. La cronologia si conserva.
- I clienti di Hyland Point restano come nel gioco originale.

**Modifiche alle trappole della polizia**
- Il numero sconosciuto **non è più un indizio**. Valgono gli altri: stile incoerente, prezzo o quantità anomali, domande sospette, linguaggio burocratico, fretta, dettagli sbagliati.
- La polizia scrive da un numero mai visto e finge di essere un cliente già sbloccato per le visite. Per non renderla ovvia, anche un cliente vero può cambiare numero: 5% dei messaggi, al massimo una volta ogni 7 giorni per cliente.
- Le trappole iniziano solo quando almeno 2 clienti hanno le visite a casa sbloccate. Restano validi i limiti di frequenza del primo prompt.
- Chi ha il contatto salvato non può essere imitato con il suo nome salvato: è il vantaggio della reputazione massima.

## 4. Hashish

Nuova categoria di prodotto, trattata come gli altri prodotti del gioco: prezzo, imballaggio, app Prodotti, preferenze dei clienti, vendita tramite dealer, sequestri.

È una meccanica di gioco semplificata: niente temperature, dosi o procedimenti reali nei testi e nell'interfaccia, solo indicatori astratti.

**Scarti**
- Nuovo oggetto "Scarti di weed": raccogliendo una pianta si ottiene 1 scarto per ogni cima, con la stessa qualità della pianta.
- Se il gioco ha già un oggetto equivalente, riusalo.

**Ricetta di un ciclo:** 10 scarti + 5 weed. Entrambi gli ingredienti sono obbligatori.

**Qualità e quantità**
- Assegna un punteggio da 0 a 4 ai livelli di qualità del gioco, dal peggiore al migliore (verifica quali sono).
- `punteggio = 0,6 × media weed + 0,4 × media scarti`, arrotondato al livello più vicino.
- Il livello ottenuto decide sia la qualità sia la resa:

| Punteggio | Qualità dell'hash | Pezzi prodotti |
|---|---|---|
| 0 | Livello peggiore | 2 |
| 1 | Secondo | 3 |
| 2 | Medio | 4 |
| 3 | Quarto | 5 |
| 4 | Livello migliore | 6 |

- Valore base: 2 volte quello della varietà di weed usata. Con ingredienti pessimi il ciclo deve essere in perdita, con ingredienti medi o migliori in guadagno: verificalo con un test sui prezzi reali del gioco.
- L'hash eredita gli effetti della weed usata e il suo nome ("Hash" + varietà). In un ciclo si usa una sola varietà. Si può lavorare nella stazione di miscelazione, se il sistema del gioco lo permette.

**Stazioni**
1. **Setaccio**: prepara gli scarti. Breve interazione manuale, come le altre stazioni del gioco.
2. **Pressa a caldo manuale**: unisce scarti setacciati e weed. Minigioco: tenere due indicatori, calore e pressione, nella zona verde per alcuni secondi. Esito perfetto: +1 pezzo. Esito scarso: -1 pezzo, minimo 1. La qualità non cambia.
3. **Pressa automatica**: più costosa, si sblocca più avanti, lavora più cicli in coda senza minigioco e senza bonus.

- Le stazioni si comprano, si posizionano e si salvano come quelle originali. Se fattibile, falle usare ai dipendenti; altrimenti segnalalo in `PLAN.md`.
- Modelli, suoni e animazioni nello stile delle stazioni esistenti.

**Preferenze**
- I clienti di Grosseto preferiscono l'hash alla weed: lo chiedono in circa il 70% degli ordini, se il giocatore lo vende.
- Pagano l'hash il **15% in più** del suo valore di mercato. Il bonus si applica una volta sola, anche se vende un dealer.
- La weed resta accettata a prezzo normale. A Hyland Point l'hash si vende senza bonus.

## 5. Dude come dealer

- Condizioni: **reputazione massima** con Dude e **40 unità** vendute a lui, contate dal suo sblocco. L'avanzamento è visibile nella sua scheda.
- Quando sono soddisfatte, Dude ti scrive e propone di lavorare per te. Accetti parlandogli di persona e pagando una quota iniziale di $2.000.
- Usa il sistema dealer del gioco: assegnazione clienti, inventario, contanti da ritirare, commissione del 20%.
- Serve **solo clienti di Grosseto**. Carattere: è affidabile ma lento, e consegna con un po' di ritardo.
- Da dealer smette di essere un cliente e la sua conversazione prosegue nello stesso contatto.
- **Rischio tecnico:** cliente e dealer potrebbero essere tipi di NPC diversi, non convertibili a runtime. Verificalo in fase di analisi. In quel caso usa due NPC collegati con lo stesso aspetto, uno solo attivo alla volta, e trasferisci reputazione e cronologia. Il giocatore non deve accorgersene.

## 6. Stazione di polizia

- Un edificio in stile grossetano vicino a Porta Nuova, con insegna generica "Polizia", auto parcheggiate, ingresso e luci notturne. Niente stemmi o loghi reali.
- Pattuglie a piedi nel centro e in auto fuori dalle mura, più frequenti di notte. Riusa agenti, ricercato, perquisizioni e arresto del gioco.
- Se vieni arrestato a Grosseto, riappari davanti a questa stazione.
- I raid partono da qui: agenti e auto fanno il percorso reale fino alla proprietà.
- Il livello di ricercato resta quando si viaggia tra Grosseto e Hyland Point.

## 7. Negozi

| Negozio | Dove | Orario | Vende |
|---|---|---|---|
| Alimentari Maremma | Corso Carducci | 7:00-20:00 | Ingredienti per le miscele, cibo per gatti e ciotole |
| Mobili del Corso | Traversa del Corso | 9:00-19:00 | Arredi, contenitori, portatile, setaccio e pressa manuale |
| Il Sottobanco (mercato nero) | Vicolo vicino al Cassero | 22:00-4:00 | Pressa automatica, scarti di bassa qualità, oggetti rari |

- Riusa l'interfaccia, il carrello e i pagamenti dei negozi originali. Ingredienti e arredi hanno gli stessi prezzi di Hyland Point.
- Il **mercato nero** non è segnato sulla mappa. Si scopre da un pettegolezzo di Blackmouth a reputazione 2, oppure trovandolo da soli. Accetta solo contanti, cambia assortimento ogni 3 giorni e ha prezzi più alti del 25%. Una pattuglia vicina lo fa chiudere per un'ora di gioco.
- Ogni negozio ha un venditore, un'insegna, un interno o un banco e il segnaposto sulla mappa (tranne il mercato nero). Nomi e marchi sono inventati.

## 8. Coerenza grafica con Hyland Point

**Vincolo assoluto:** si modifica solo Grosseto. Hyland Point deve restare identica. Non modificare mai i materiali condivisi del gioco: crea copie, così le modifiche non si propagano.

1. **Analizza prima Hyland Point** e scrivi `STYLE.md`: shader e materiali usati, densità delle texture, palette e saturazione, altezza e proporzioni di porte e piani, densità degli arredi, usura delle superfici.
2. **Texture**: per muri, asfalto, marciapiedi, legno e metallo usa i materiali del gioco caricati a runtime. Le texture nuove (intonaci, coppi, facciata del Duomo) seguono la stessa densità e la stessa palette.
3. **Terreno**: stessi materiali di erba, terra e strada, stessa vegetazione dove possibile. Aggiungi pini e cipressi nello stesso stile. Oltre le mura, colline o campagna a bassa definizione: niente bordi del mondo visibili.
4. **Cielo**: usa quello del gioco, con lo stesso ciclo giorno/notte, meteo, nebbia e luci. Niente skybox separato né post-processing dedicato.
5. **Pubblicità**: cartelloni, manifesti, insegne e adesivi. Riusa a runtime alcuni di quelli del gioco e aggiungi almeno 10 grafiche originali con marchi inventati, in italiano, con lo stesso umorismo. Esempi: sagra del cinghiale, spray antizanzare, autoscuola improbabile.
6. **Arredi e degrado**: cassonetti, graffiti, lampioni, panchine e auto parcheggiate con densità simile a Hyland Point.

Il centro storico deve restare riconoscibile, ma sembrare fatto dagli stessi autori del gioco.

**Verifica:** chiedimi 4 coppie di screenshot, Hyland Point e Grosseto alla stessa ora: strada di giorno, strada di notte, terreno, facciata con pubblicità. Correggi finché non approvo.

## Fasi

Inseriscile nel piano esistente senza rifare ciò che funziona già.

- **A. Analisi**: API, tipi NPC cliente/dealer, prodotti e stazioni personalizzate, negozi. Aggiorna `PLAN.md` e fermati.
- **B. Hashish**: scarti, setaccio, pressa manuale, prodotto, poi pressa automatica. Provabile senza Grosseto.
- **C. Grafica**: `STYLE.md` e adeguamento di Piazza Dante, poi del resto della mappa.
- **D. Clienti**: sblocco originale, i 20 clienti, preferenze e bonus del 15%.
- **E. Messaggi**: numero sconosciuto, visite a reputazione 3, trappole aggiornate.
- **F. Negozi**.
- **G. Stazione di polizia**, pattuglie e raid dalla stazione.
- **H. Dude dealer**.
- **I. Bilanciamento**, salvataggi e prestazioni.

Le fasi D, F e G richiedono strade e NavMesh di Grosseto: se la mappa non esiste ancora, completa prima la Fase 6 del primo prompt.

**Salvataggi:** se ne esiste già uno creato con la prima versione della mod, migralo senza perdere gatti, relazioni e proprietà. Per i clienti già attivi, conserva lo sblocco.

**Comandi di debug da aggiungere:** impostare la reputazione di un cliente, sbloccare un cliente, ottenere scarti e hash di una data qualità, completare i requisiti di Dude, aprire il mercato nero.

**Test unitari da aggiungere:** formula di qualità e resa dell'hash, bonus del 15% applicato una volta sola, connessioni tra clienti, soglie di sblocco e sospensione delle visite, visibilità del numero prima e dopo la reputazione massima.

Inizia dalla **Fase A** e non scrivere codice prima della mia approvazione.
