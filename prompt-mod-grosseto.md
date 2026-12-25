# Mod "Grosseto" per Schedule I

Sei uno sviluppatore esperto di mod Unity in C# (MelonLoader, Harmony, IL2CPP). Devi creare una mod per **Schedule I** (TVGS), il gioco per PC. Rispondimi in italiano; codice e identificatori in inglese.

## Dati da compilare

- Cartella del gioco: `[ES. C:\Program Files (x86)\Steam\steamapps\common\Schedule I]`
- Versione del gioco (menu principale): `[ES. 0.4.8f10]`
- Ramo Steam: `[predefinito = IL2CPP / "alternate" = Mono]`
- Multiplayer: `[solo single player / anche co-op]`

Se un campo è vuoto, ricavalo dai file del gioco. Se non riesci, chiedimelo.

## Regole di lavoro

1. **Non inventare API.** Prima di usare una classe o un metodo del gioco, di S1API o di S1MAPI, verifica che esista negli assembly installati o nel sorgente. Se non c'è, dimmelo e proponi un'alternativa.
2. **Lavora a fasi**, nell'ordine indicato sotto. A fine fase: compila, lancia i test, dimmi cosa provare in gioco e aspetta il mio esito.
3. **Non modificare i file originali del gioco.** Usa solo DLL, asset e patch Harmony. Non ridistribuire assembly o asset estratti dal gioco.
4. **Proteggi i salvataggi.** Prima dei test in gioco fammi fare una copia dei salvataggi. Rimuovendo la mod, il salvataggio deve restare caricabile.
5. Tu non vedi il gioco: per i problemi in gioco leggi `MelonLoader/Latest.log` e chiedimi screenshot. Non dichiarare funzionante ciò che non è stato provato.
6. Usa git, con un commit per ogni fase completata.

## Base tecnica

- **MelonLoader**: scegli la versione compatibile con il gioco e S1API installati.
- **S1API (fork di ifBars)**: NPC, messaggi, app, denaro, salvataggi. Documentazione: https://ifbars.github.io/S1API/docs/introduction.html
- **S1MAPI**: edifici, interni, mesh procedurali, import GLTF. Sorgente: https://github.com/ifBars/S1MAPI
- **Wiki modding**: https://ifbars.github.io/schedule1-modding-wiki/

**Attenzione:** la 0.4.8 (24 dicembre 2026) ha riscritto i sistemi di messaggistica e di dialogo. Guide, mod ed esempi precedenti possono essere superati. Controlla per prima cosa se S1API supporta la versione installata. Se non la supporta, fermati e dammi le opzioni: aspettare, usare una versione precedente del gioco, oppure scrivere un adattatore.

Architettura:
- Un modulo per funzione (`Map`, `Clients`, `PoliceSting`, `Pets`, `VideoPoker`), ciascuno disattivabile dalla configurazione.
- La logica pura (poker, bisogni dei gatti, generazione dei messaggi) sta in un progetto separato senza dipendenze Unity, con test unitari.
- Gli accessi agli interni del gioco passano da un unico livello di adattamento, così gli aggiornamenti rompono un solo punto.
- Tutti i valori numerici qui sotto sono punti di partenza e vanno in `MelonPreferences`.
- Testi in italiano e inglese, in file di localizzazione.

## Funzione 1: centro storico di Grosseto

Una nuova area esplorabile ispirata al centro storico di Grosseto (Toscana), nello stile grafico del gioco.

**Posizione nel mondo**
- Area aggiuntiva, lontana dalla mappa originale e nella stessa scena. Non sostituire Hyland Point: romperesti missioni, NPC e salvataggi.
- Si raggiunge con un punto di viaggio (fermata del bus) con dissolvenza, andata e ritorno.

**Fonte della pianta**
- Usa i dati OpenStreetMap (Overpass API, centro circa 42.760 N, 11.114 E) per mura, strade, piazze e sagome degli edifici. Verifica il riquadro e i nomi sui dati reali.
- Scrivi uno script che converta i dati in un JSON di layout. Se la rete non è disponibile, chiedimi il file esportato.
- Inserisci nei crediti "© OpenStreetMap contributors" (licenza ODbL).
- Scala iniziale 0,5 rispetto al reale, ma strade e porte devono restare proporzionate al giocatore.

**Elementi riconoscibili, in ordine di priorità**
1. Mura medicee esagonali con i bastioni, percorribili in alto
2. Piazza Dante con il monumento a Leopoldo II ("Canapone") e i portici
3. Duomo di San Lorenzo, con facciata a fasce bianche e rosate, e campanile
4. Palazzo Aldobrandeschi (sede della Provincia)
5. Corso Carducci, la via principale pedonale
6. Porta Nuova e Porta Vecchia
7. Cassero Senese / Fortezza
8. Chiesa e piazza di San Francesco, con il pozzo
9. Vicoli con edifici generici di 2-4 piani: intonaci ocra, crema e rosati, persiane verdi, tetti in coppi

**Coerenza grafica**
- Low poly, colori piatti, forme semplici e leggermente caricaturali. Niente fotogrammetria né texture realistiche.
- Riusa a runtime shader e materiali già caricati dal gioco, poi arredi esistenti (lampioni, panchine, cestini).
- Edifici generici da un kit modulare; modelli dedicati solo per i monumenti.
- L'illuminazione deve seguire il ciclo giorno/notte del gioco.
- Prima di costruire tutto, realizza **solo Piazza Dante** e fammi approvare lo stile con uno screenshot.

**Requisiti**
- Collisioni complete, NavMesh funzionante per gli NPC, nessun punto da cui cadere fuori dal mondo.
- Mesh statiche combinate, LOD e disattivazione dell'area quando il giocatore è lontano. Obiettivo: calo di FPS sotto il 15% rispetto alla mappa originale.
- Un appartamento acquistabile nel centro, usabile come proprietà.
- Mappa dell'area sul telefono, se tecnicamente fattibile.

## Funzione 2: nuovi clienti che comprano a casa

Otto nuovi NPC, tutti personaggi di fantasia, adulti, con aspetto distinto:

| Nome | Personalità | Stile dei messaggi |
|---|---|---|
| GG | Sbrigativo, competitivo | Brevissimi, gergo da gamer |
| Dude | Rilassato, sempre in ritardo | Lenti, tanti puntini |
| Horseman | Solitario, modi da buttero maremmano | Asciutti, metafore sui cavalli |
| Zladro | Furbo, tratta sempre sul prezzo | Offerte e controfferte |
| Gyallus | Elegante, esigente sulla qualità | Formali, punteggiatura perfetta |
| B8 | Paranoico, parla in codice | Numeri e abbreviazioni |
| Blackmouth | Chiacchierone, porta pettegolezzi | Lunghi, pieni di voci di paese |
| Fedem | Gentile, fedele, puntuale | Cordiali, con qualche emoji |

Preferenze, budget, qualità richiesta e affidabilità vanno definiti per ciascuno in un file dati. Proponimi tu i valori.

**Flusso**
1. Il cliente scrive sul telefono: prodotto, quantità, offerta, orario.
2. Il giocatore accetta, rifiuta, propone un altro prezzo o un altro orario.
3. Se accetta, sceglie la proprietà. Il cliente arriva a piedi, suona o bussa e aspetta (predefinito: 60 minuti di gioco).
4. Lo scambio avviene alla porta con l'interfaccia di vendita del gioco, se riutilizzabile.
5. L'esito modifica relazione, frequenza dei messaggi e offerte successive. Chi aspetta invano si offende.

Limiti iniziali: massimo 2 richieste attive e 4 messaggi al giorno in totale. Le visite non devono interferire con i clienti e gli affari originali.

## Funzione 3: messaggi trappola della polizia

Ogni tanto un messaggio è della polizia sotto copertura. Il giocatore deve capirlo leggendo.

**Come si presenta**
- Un numero sconosciuto che si finge un nuovo cliente, oppure qualcuno che si spaccia per uno degli otto ("ho cambiato numero").
- Ogni trappola contiene **almeno 2 indizi**, scelti da una lista:
  - stile di scrittura incoerente con il personaggio imitato
  - prezzo troppo alto o quantità anomala
  - domande su indirizzo, scorte, soci o contanti in casa
  - linguaggio burocratico che sfugge ("la sostanza", "il soggetto")
  - fretta insistente, o dettagli sbagliati sugli affari passati
- Anche i clienti veri mostrano a volte **un solo** indizio, così il dubbio resta.
- Il gioco non deve mai rivelare la trappola prima della scelta.

**Azioni del giocatore**
- **Fai una domanda di verifica**: la risposta aggiunge un indizio, a favore o contro.
- **Blocca e segnala**: se era polizia, piccolo premio (esperienza); se era un cliente vero, la relazione peggiora.
- **Ignora**: nessuna conseguenza.
- **Accetta**: se era polizia, scatta il raid.

**Raid**
- All'ora fissata arrivano gli agenti alla proprietà indicata, con un preavviso breve (sirene, circa 30 secondi reali) per salvare qualcosa.
- Sequestro iniziale: 50% dei contanti e 70% della merce **in quella proprietà**. Mai soldi in banca, attrezzature, altre proprietà o gatti.
- Dopo il raid, un riepilogo mostra cosa è stato perso e quali indizi c'erano nel messaggio.
- Frequenza: circa 10% dei messaggi, mai nei primi 5 giorni di gioco con la mod, almeno 4 giorni tra due raid.
- Il raid deve essere transazionale: se il gioco si chiude a metà, al caricamento niente oggetti duplicati o persi due volte.

## Funzione 4: due gatti

- **Sphinx**: senza pelo, magro, orecchie grandi. Affettuoso, segue il giocatore, ha fame più in fretta e cerca posti caldi.
- **Siamese**: crema con estremità scure, occhi azzurri. Indipendente e molto vocale: miagola quando ha fame o arriva qualcuno.

**Comportamento**
- Si adottano nella nuova area e vivono in una proprietà scelta dal giocatore, che può dare loro un nome.
- Stati: vagabondare, dormire, seguire, mangiare, chiedere cibo. Si possono accarezzare.
- Modelli low poly con rig semplice e animazioni base. Usa modelli con licenza adatta alla ridistribuzione, oppure creali proceduralmente. Annota le licenze in `CREDITS.md`.

**Fame**
- Ciotola come oggetto posizionabile; cibo per gatti acquistabile in un negozio.
- Fame da 100 a 0: lo Sphinx si svuota in 24 ore di gioco, il Siamese in 36.
- Sotto 30: miagolii e notifica sul telefono. A 0: gatto debilitato, con avviso chiaro.
- Dopo 24 ore a 0 **scappa**. Si può ritrovare entro 3 giorni nel centro storico, attirandolo con il cibo.
- Se non viene ritrovato, è perso. Con l'opzione `PetsCanDie` attiva (predefinito: sì) **muore**, comunicato con un messaggio sobrio e senza scene esplicite; se disattivata, viene adottato da un'altra famiglia.
- La fame avanza solo con il tempo di gioco, mai a gioco chiuso.

## Funzione 5: video poker sul portatile

- Un computer portatile acquistabile e posizionabile. Interagendo si apre un'interfaccia a schermo intero in stile desktop, con l'icona del video poker.
- Variante **Jacks or Better**: mazzo da 52 carte, 5 carte, si scelgono quelle da tenere, un solo cambio.
- Puntata da 1 a 5 gettoni; valore del gettone $5, $25 o $100. Usa solo il denaro del gioco.
- Tabella dei pagamenti per gettone:

| Mano | Paga |
|---|---|
| Scala reale | 250 (800 con 5 gettoni) |
| Scala colore | 50 |
| Poker | 25 |
| Full | 9 |
| Colore | 6 |
| Scala | 4 |
| Tris | 3 |
| Doppia coppia | 2 |
| Coppia di J o superiore | 1 |

- Mescolata Fisher-Yates con generatore uniforme. Nessuna manipolazione nascosta delle probabilità.
- Puntata scalata prima della distribuzione. Chiudere a metà mano non rimborsa e non duplica denaro.
- Tasti 1-5 per tenere le carte, Spazio per distribuire/cambiare, Esc per uscire. Suoni e animazioni brevi.
- **Test obbligatorio:** valuta tutte le 2.598.960 mani di 5 carte. I conteggi attesi sono: scala reale 4, scala colore 36, poker 624, full 3.744, colore 5.108, scala 10.200, tris 54.912, doppia coppia 123.552, coppia J o superiore 337.920.

## Salvataggi e co-op

- Salva stato dei gatti, relazioni, messaggi attivi, raid programmati e proprietà, con un numero di versione dei dati.
- Se la co-op è richiesta: l'host decide messaggi, raid, fame e risultati del poker; i client ricevono lo stato. Se è solo single player, disattiva la mod con un avviso nelle partite co-op.

## Fasi

0. **Analisi**: verifica versioni e API, elenca cosa è fattibile, rischioso o impossibile. Scrivi `PLAN.md` e **fermati per la mia approvazione**.
1. **Scheletro**: progetto, compilazione, copia automatica in `Mods/`, configurazione, un log all'avvio.
2. **Video poker** (indipendente dal resto, verifica interfaccia e denaro).
3. **Clienti a domicilio**, iniziando da Fedem e poi gli altri sette.
4. **Trappole e raid**.
5. **Gatti**.
6. **Mappa**: Piazza Dante come prova di stile, poi mura e strade, poi monumenti, poi NavMesh e appartamento. Fino ad allora le altre funzioni usano la mappa originale.
7. **Rifinitura**: bilanciamento, prestazioni, test di salvataggio e caricamento, `README.md`, `CREDITS.md`, pacchetto finale.

Aggiungi comandi di debug, attivi solo con `DebugMode`: forzare un messaggio di un cliente, una trappola, un raid, impostare la fame, andare a Grosseto.

## La mod è finita quando

- Compila senza errori e `Latest.log` non contiene eccezioni della mod dopo 30 minuti di gioco.
- Tutti i test unitari passano.
- Ogni funzione sopravvive a salvataggio, uscita e ricaricamento.
- Ogni modulo si può disattivare senza rompere gli altri.
- Ho confermato in gioco ogni fase.

Inizia dalla **Fase 0** e non scrivere codice della mod prima della mia approvazione.
