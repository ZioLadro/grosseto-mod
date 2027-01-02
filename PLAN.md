# Piano della mod "Grosseto" (Fase 0)

Data dell'analisi: 25 dicembre 2026. Nessun codice della mod è stato scritto.

Legenda delle prove:
- **[A]** firma trovata negli assembly installati sul PC (gioco o S1API 3.3.0)
- **[D]** documentazione o sorgente su GitHub
- **[?]** ipotesi, da provare in gioco

Una firma presente dimostra che il metodo esiste, non che si comporti come serve. Nulla di questo piano è stato provato in gioco.

## 1. Ambiente

| Voce | Valore rilevato | Stato |
|---|---|---|
| Cartella del gioco | `C:\Program Files (x86)\Steam\steamapps\common\Schedule I` | OK |
| Versione | 0.4.8f10 (da `Latest.log`), Unity 2022.3.62f2 | OK |
| Ramo Steam | predefinito, IL2CPP | OK |
| MelonLoader | 0.7.3 Open-Beta, carica già `PrimaMod` senza errori | OK |
| S1API | 3.3.0, installata il 25 dicembre 2026, caricata senza errori | OK |
| S1MAPI | ultima 2.0.1 (23 luglio 2026) | **non installata**, compatibilità 0.4.8 non dichiarata |
| .NET SDK | 8.0.301 | OK |
| Node.js | 26.14.0 | OK, lo userei per lo script della mappa |
| Python | assente | gli script `.py` del modello non funzionano: li sostituirei |
| Git | repository locale creato in Fase 1 | OK |
| Multiplayer | single player e co-op (deciso il 25 dicembre 2026) | OK |

**S1API supporta la 0.4.8**: la 3.3.0 è uscita il 24 dicembre 2026 proprio per questa versione, sia Mono sia IL2CPP [D]. Non serve quindi aspettare, tornare a una versione precedente o scrivere un adattatore completo.

Il gioco 0.4.9 è già in beta (0.4.9f5 su `alternate-beta`) [D]. Quando arriverà sul ramo predefinito, la mod potrebbe rompersi.

## 2. Fattibilità

| Funzione | Giudizio | Motivo principale |
|---|---|---|
| Video poker | Fattibile | Denaro, oggetto posizionabile e negozi hanno API |
| Messaggi e clienti | Fattibile, rischio medio | Interfaccia di vendita riutilizzabile solo con un `Customer` vero |
| Trappole | Fattibile | È logica pura più messaggi |
| Raid | Fattibile, rischio medio-alto | Nessuna API per un raid su una proprietà: va costruito |
| Gatti | Fattibile, rischio medio | Nessun animale nel gioco: modello, animazioni e movimento da creare |
| Mappa di Grosseto | Fattibile, **rischio alto** | NavMesh a runtime, prestazioni, molto lavoro artistico |
| Appartamento | Fattibile, rischio medio | S1API registra proprietà personalizzate, ma l'oggetto va costruito da noi |
| Mappa sul telefono | Fattibile come app separata | Meglio di una modifica alla mappa originale |
| Co-op | Possibile, costo alto | S1API non ha ancora un canale messaggi per le mod (richiesta aperta) [D] |

Non ho trovato funzioni impossibili.

### 2.1 Video poker
- Denaro: `Money.GetCashBalance`, `Money.ChangeCashBalance` [A].
- Portatile: `FurnitureCreator.CreateBuilder()`, con modello, ingombro, prezzo e icona [A][D]. Vendita con `ShopManager.AddToShops` [A].
- Interfaccia: `UIFactory` di S1API [A], mouse e input con `PlayerCamera.FreeMouse`, `LockMouse`, `AddActiveUIElement`, uscita con `GameInput.RegisterExitListener` [A].
- Per una mano interrotta non serve salvare lo stato: la puntata è già scalata. Il salvataggio durante una mano può essere bloccato con `GameLifecycle.AddSaveVeto` [A].

### 2.2 Clienti a domicilio
- NPC: classe `NPC` e `NPCPrefabBuilder` (identità, aspetto, valori del cliente) [A].
- Messaggi con risposte: `NPC.SendTextMessage(testo, Response[], ritardo, rete)` [A]. Copre accetta, rifiuta, altro prezzo e altro orario.
- Movimento: `NPCMovement.SetDestination`, `Warp`, `CanGetTo` [A]. Punto alla porta: `PropertyWrapper.ExteriorSpawnPosition` [A], da controllare proprietà per proprietà [?].
- Scambio: `HandoverScreen.Open_Offer(Customer, …)` e `Open_Contract(Contract, …)` [A]. Richiedono componenti nativi, quindi gli otto NPC devono essere `Customer` veri.
- **Conseguenza:** il gioco genererebbe per loro anche affari normali. Va bloccato con una patch su `Customer.ShouldTryGenerateDeal` e `ShouldTryApproachPlayer` [A], limitata ai nostri NPC.
- **Rischio IL2CPP:** alcuni metodi sono incorporati nel codice compilato e la patch non scatta. È già successo a S1API sulla 0.4.8 [D]. Riserva: impostare ordini minimi e intercettare più a monte; se non basta, finestra di scambio nostra.
- Difetto noto aperto: sulla 0.4.8 i ritratti degli NPC personalizzati non vengono generati [D]. Fornirei icone nostre.
- Difetto noto aperto: `Player.LocalPlayerSpawned` scatta solo al primo salvataggio caricato nella sessione [D]. Userei `GameLifecycle.OnLoadComplete`.

### 2.3 Trappole e raid
- Il numero sconosciuto è un NPC non fisico, con solo messaggi [D].
- "Blocca e segnala": `LevelManager.AddXP` [A].
- Contenuto dei depositi: `StorageInstance.GetItems`, `RemoveItem`, `TryRemoveQuantity` [A].
- `LawManager.CallPolice` e `PoliceStation.Dispatch` mandano agenti contro **il giocatore**, non contro una proprietà [A]. Per il raid userei agenti messi in scena da noi e il sequestro calcolato a parte, senza dipendere da ciò che gli agenti riescono a fare.
- **Transazione:** calcolo dell'elenco, blocco del salvataggio con `AddSaveVeto`, rimozione, registrazione dell'esito, sblocco. Se il gioco si chiude a metà, su disco resta lo stato precedente e il raid si ripete da capo. Il tempo di blocco è di pochi istanti.
- **Prima versione:** sequestro solo dai contenitori. Merce dentro stazioni di lavoro, vasi o in mano ai dipendenti esclusa, per non corrompere le lavorazioni.

### 2.4 Gatti
- Nel gioco non risultano classi per animali [A]. Farei un modello procedurale con parti articolate e animazioni da codice: nessun problema di licenza né AssetBundle da creare con Unity.
- Movimento: `NavMeshAgent` negli esterni; dentro le proprietà va verificato che ci sia NavMesh [?].
- Ciotola: `FurnitureCreator`. Cibo: oggetto venduto con `ShopManager` [A].
- Fuga e ritrovamento "nel centro storico" dipendono dalla mappa, che arriva dopo. Fino alla Fase 6 il gatto si ritrova in una zona della mappa originale. Lo stesso vale per l'adozione.

### 2.5 Mappa
Dati OpenStreetMap verificati oggi, nel riquadro 42.7555-42.7645 N, 11.1080-11.1200 E:
- 829 edifici e 632 strade.
- I sei bastioni ci sono: Garibaldi, Mulino a Vento, Maiano, Cavallerizza, Rimembranza, Fortezza.
- Trovati anche Piazza Dante, Monumento a Canapone, Cattedrale di San Lorenzo, Palazzo Aldobrandeschi, Corso Carducci, Cassero Senese, chiesa e piazza di San Francesco.
- "Porta Nuova" e "Porta Vecchia" compaiono **due volte** ciascuna. Userei quelle sulle mura (42.7626 N e 42.7586 N) e non le omonime più lontane.
- Il pozzo di San Francesco non è emerso per nome (c'è un "Pozzo della Fortezza"): lo collocherei a mano.
- Il centro misura circa 600 m, quindi circa 300 m in scala 0,5.

Costruzione:
- `NavMeshSurface.BuildNavMesh` e `NavMeshBuilder.UpdateNavMeshDataAsync` sono presenti [A], ma resta da provare che funzionino nel gioco compilato [?]. **È il rischio più grande**: lo proverei con un test minimo già in Fase 1.
- S1MAPI offre mesh, muri, tetti e GLTF, e dichiara di non dipendere dalle classi del gioco [D]. La navigazione degli interni usa però una patch su `NPCMovement.SetDestination` [D], quindi qualche dipendenza c'è.
- S1MAPI usa la licenza **GPL v3**: se distribuisci una mod che la usa, in pratica devi pubblicare anche il sorgente con licenza compatibile. S1API è MIT.
- Difetti noti di S1MAPI: pioggia negli edifici e clienti che a volte rientrano uscendo [D].
- Viaggio: `PlayerMovement.Teleport` [A].
- Appartamento: `PropertyManager.Register(CustomPropertyDefinition)`. `KeepSaveWhenMissing` è attivo di base e conserva i dati se la proprietà manca [A].

## 3. Scelte che propongo rispetto al prompt

1. **Generazione mesh:** usare S1MAPI solo se accetti la GPL v3; altrimenti scrivo un piccolo generatore nostro. Consiglio il generatore nostro: gli edifici generici sono sagome estruse, e si toglie una dipendenza non dichiarata compatibile con la 0.4.8.
2. **Test NavMesh anticipato** alla Fase 1, dietro `DebugMode`. Se fallisce, lo sappiamo prima di costruire la città.
3. **Progetto esistente:** partire da `PrimaMod`, che compila e si carica, rinominandolo `GrossetoMod`. La vecchia DLL va tolta da `Mods`.
4. **Script di layout in Node**, visto che Python manca.
5. **Rimozione della mod:** S1API conserva i dati a parte, ma non è dimostrato che il gioco ignori senza danni un oggetto sconosciuto (portatile, ciotola) in un salvataggio [?]. Lo proverei in Fase 2 su una copia. Riserva: un comando "prepara disinstallazione" che rimuove gli oggetti della mod.

## 4. Architettura

```
GrossetoMod.Core      logica pura, senza Unity (poker, fame, messaggi, indizi, calcolo del sequestro)
GrossetoMod.Tests     test unitari di Core
GrossetoMod           mod MelonLoader
  Game/               unico punto di accesso agli interni del gioco e alle patch Harmony
  Modules/            Map, Clients, PoliceSting, Pets, VideoPoker (ciascuno disattivabile)
  Save/               classi Saveable con numero di versione
  Localization/       it.json, en.json
tools/osm-layout      script Node: OpenStreetMap -> layout.json
```

- I numeri di bilanciamento stanno in `MelonPreferences`; i profili dei clienti in un file JSON.
- Se un modulo fallisce all'avvio viene disattivato con un messaggio nel log, senza fermare gli altri.

## 5. Valori proposti per i clienti

| Cliente | Budget settimanale | Qualità | Preferenza principale | Prezzo offerto rispetto al mercato | Puntualità | Attesa prima di offendersi |
|---|---|---|---|---|---|---|
| GG | 300-700 $ | Moderata | Metanfetamina | 100% | 85% | 40 min |
| Dude | 150-400 $ | Bassa | Marijuana | 95% | 40% | 120 min |
| Horseman | 250-600 $ | Moderata | Funghi | 100% | 90% | 60 min |
| Zladro | 300-900 $ | Bassa | Cocaina | 75%, tratta fino a 100% | 70% | 45 min |
| Gyallus | 800-2000 $ | Molto alta | Cocaina | 125% | 95% | 60 min |
| B8 | 400-900 $ | Alta | MDMA | 110% | 80% | 60 min |
| Blackmouth | 200-500 $ | Bassa | Marijuana | 100% | 65% | 75 min |
| Fedem | 250-500 $ | Moderata | Marijuana | 105% | 100% | 90 min |

I tipi esistono tutti in `DrugType` [A]. Che siano già ottenibili dal giocatore nella 0.4.8 va verificato [?]: un cliente chiederà solo prodotti che il giocatore ha già scoperto.

## 6. Fasi e prove

| Fase | Contenuto | Come la verifichiamo |
|---|---|---|
| 1 | Git, progetto, moduli vuoti, configurazione, test NavMesh | Compila; log d'avvio; un NPC cammina su una piattaforma di prova |
| 2 | Video poker | Test su 2.598.960 mani; denaro corretto; salva e ricarica; prova di rimozione |
| 3 | Fedem, poi gli altri sette | Visita completa, rifiuto, attesa a vuoto; clienti originali intatti |
| 4 | Trappole e raid | Raid forzato; chiusura del gioco a metà; nessuna duplicazione |
| 5 | Gatti | Fame a tempo accelerato; fuga e ritrovamento |
| 6a | Solo Piazza Dante | **Approvazione dello stile con screenshot** |
| 6b-6d | Mura e strade, monumenti, NavMesh e appartamento | FPS misurati nello stesso punto e alla stessa ora, con e senza area |
| 7 | Rifinitura e pacchetto | 30 minuti di gioco senza eccezioni della mod |

Ogni fase si chiude con un commit e aspetta la tua conferma.

## 7. Prima della Fase 1

Decisioni:
1. **Multiplayer:** solo giocatore singolo (consigliato per la prima versione) o anche co-op?
2. **S1MAPI:** generatore nostro (consigliato) o S1MAPI con GPL v3?

Autorizzazioni e preparazione:
3. **Installare S1API 3.3.0 nel gioco**: scaricare lo zip dalla pagina ufficiale https://github.com/ifBars/S1API/releases/tag/v3.3.0 e copiarne le cartelle `Mods`, `Plugins` e `UserLibs`.
4. **Copia dei salvataggi**: `%USERPROFILE%\AppData\LocalLow\TVGS\Schedule I\Saves` contiene `SaveGame_1`, `SaveGame_2` e `SaveGame_3`. La copia va fatta a gioco chiuso, fuori da quella cartella. I test vanno su una partita nuova.
5. **Aggiornamenti di Steam**: impostare "Aggiorna solo all'avvio" riduce, ma non elimina, il rischio di passare alla 0.4.9 a metà lavoro.
6. **OneDrive**: il progetto è in una cartella sincronizzata, che può bloccare file durante la compilazione. Consiglio di spostarlo, per esempio in `C:\Dev\GrossetoMod`.

## 8. Decisioni e stato

**Decisioni del 25 dicembre 2026:** piano approvato con co-op; mesh con un generatore nostro, senza S1MAPI.

**Co-op**
- L'host decide. Un client usa solo i moduli attivi anche sull'host, e nessuno finché l'host non ha risposto con la stessa versione della mod.
- I messaggi passano dalle API Steam già incluse nel gioco (`SteamNetworkingMessages`), su un canale separato. Nessuna libreria aggiuntiva.
- Limite: funziona solo tra giocatori Steam. Il gioco contiene anche una lobby Xbox, che questo canale non raggiunge.
- Tutti i giocatori devono avere la mod: NPC e oggetti nuovi vanno registrati uguali su ogni PC.

**Fase 1: provata in gioco in single player il 25 dicembre 2026**
- Codice in `src/GrossetoMod` (mod) e `src/GrossetoMod.Core` (logica pura, compilata dentro la stessa DLL). Test in `tests/GrossetoMod.Tests`, senza pacchetti esterni.
- `PrimaMod` è rimasto intatto: la mod nuova è un progetto a parte, non una rinomina.
- Dalla versione 0.2.0 la mod richiede S1API 3.3.0.
- Comandi: `dotnet run --project tests/GrossetoMod.Tests` per i test; `dotnet build src/GrossetoMod -c Release` compila e copia la DLL in `Mods` (a gioco chiuso).

Da confermare in gioco:
- [x] la mod si carica e i cinque moduli vuoti si avviano e si fermano
- [x] test NavMesh: `RESULT: OK`, tre percorsi attorno al muro in 7,2-7,7 s, con `NavMeshBuilder` e agente di tipo 0
- [ ] co-op: i due giocatori si riconoscono (servono due PC e due account Steam)

**Fase 2: iniziata**
- [x] regole, pagamenti e mescolata del video poker, con il conteggio di tutte le 2.598.960 mani
- [x] S1API 3.3.0 copiata nel gioco (SHA-256 dello zip verificato); caricata in gioco senza errori
- [x] portatile acquistabile e posizionabile, interfaccia, suoni e animazioni: codice scritto e compilato, versione 0.2.0
- [x] prova in gioco (giocatore singolo, 25 dicembre 2026): registrazione, piazzamento, uso, apertura del poker, salvataggio e ricaricamento
- [ ] conferma dell'utente su aspetto, pagamenti, uscita a metà mano e acquisto in un negozio
- [x] copia del salvataggio caricata senza mod e senza S1API: il gioco segnala solo che non conosce `grossetomod:laptop` e completa il caricamento
- [ ] salvare e ricaricare senza la mod (nella prova la partita non è stata salvata)
- [x] co-op: la mano si calcola sul PC di chi gioca (deciso il 25 dicembre 2026, al posto dell'host indicato nel prompt)

Comandi di prova (solo con `DebugMode`): F6 salva subito la partita, F5 sceglie il cliente di prova, F7 gli fa mandare una richiesta (dopo averla accettata, F7 lo fa partire subito; mentre aspetta, F7 ti dà la merce), F9 test NavMesh, F10 apre il portatile ovunque, F11 aggiunge un portatile e $1000.
Il portatile resta registrato anche con il modulo spento, per non lasciare oggetti sconosciuti nei salvataggi.

Nota: su Schedule I 0.4.8f10 `InteractionPrompt` di S1API 3.3.0 non funziona sugli oggetti creati a runtime (`InteractableObject.Awake` fallisce perché manca `_defaultMessage` e Unity disattiva il componente). Usare `Game/UsePrompt.cs`.
Gli errori interni al gioco finiscono in `Player.log`, non in `Latest.log`: controllare entrambi.

**Fase 3: gli otto clienti ci sono (versione 0.4.0), manca il co-op**
- [x] logica di richieste, trattativa, limiti, attesa e scelta delle confezioni, con test
- [x] Fedem, percorso fino alla porta, consegna, salvataggio: codice scritto e compilato
- [x] prova in gioco (26/12/2026, un giocatore, camper): aspetto, messaggi, arrivo alla porta, consegna, rifiuto, attesa a vuoto
- [x] salvataggio e ricaricamento con richiesta senza risposta e con Fedem alla porta
- [x] caricamento della partita con Fedem senza la mod (senza salvarla)
- [ ] da provare: ricaricamento con visita solo fissata, salvataggio senza la mod, più proprietà, dormire durante una visita, suono del campanello
- [ ] da tenere d'occhio: "Torna dopo" più volte non ha reagito al clic; causa non trovata, non più ripetuto nelle 8 prove della versione finale (Esc ha sempre chiuso)
- [x] altri sette clienti: aspetto, ritratto, testi it/en, valori della tabella; Zladro accetta fino a tre rilanci
- [x] prova in gioco dei sette (26/12/2026, un giocatore, camper): messaggi, arrivo e aspetto di tutti; vendita a Blackmouth e Dude; GG mandato via; trattativa con Zladro; fino a quattro clienti insieme, ognuno al suo posto
- [x] salvataggio e ricaricamento con tre clienti alla porta; caricamento della stessa partita senza la mod (senza salvarla)
- [x] corretto: chi aspetta solo 30 minuti si offendeva mentre stava ancora arrivando
- [ ] non provati in gioco: consegna a GG, Horseman, Zladro, Gyallus e B8 (stesso codice degli altri); prodotti diversi dalla marijuana (nella partita di prova non ci sono)
- [x] attesa di B8 e Gyallus portata da 30 a 60 minuti (deciso il 26/12/2026: 30 secondi reali erano troppo pochi); non riprovata in gioco
- [x] co-op (versione 0.5.0): scritta la trattativa per tutti i giocatori. I messaggi e le risposte li replica il gioco; la mod dell'host dice agli altri chi è alla porta e assegna la vendita a un solo giocatore per volta. Merce e contanti passano sul PC di chi vende
- [x] co-op, controllato su un solo PC: una risposta arrivata dalla funzione di rete del gioco raggiunge la mod dell'host una volta sola; vendita rifiutata se un altro giocatore è arrivato prima, poi concessa; vendita normale in single player
- [ ] co-op, mai provato con due PC: vedi `PROVA-COOP.md`

I clienti non sono `Customer` del gioco, così il gioco non assegna loro affari suoi. Di conseguenza la schermata di vendita originale, che richiede un `Customer`, non è riutilizzabile: la consegna usa una finestra della mod.

**Fase 4: trappole e retata, versione 0.6.0**
- [x] un contatto "Numero sconosciuto" scrive al posto di un cliente: 10 messaggi su 100 sono della polizia (`StingPercent`), altrettanti di clienti veri, così il numero sconosciuto da solo non tradisce la trappola
- [x] almeno due indizi in ogni trappola, zero o uno nei messaggi veri; verifica, blocca e segnala (50 XP se è polizia, relazione −0,3 se è un cliente), ignora, accetta
- [x] niente trappole nei primi 5 giorni, almeno 4 giorni tra due retate
- [x] retata: sirene per 30 secondi, tre agenti, sequestro del 70% della merce e del 50% dei contanti nei contenitori della proprietà scelta, riepilogo con indizi e messaggio
- [x] merce tolta e retata conclusa nello stesso istante, mai durante un salvataggio: nel file ci sono entrambe o nessuna
- [x] prova in gioco (26/12/2026, un giocatore, camper): messaggio, verifica, accettazione, retata; 10 dosi e $500 diventano 3 e $250; uscita senza salvare e ricaricamento: merce tornata e retata di nuovo in programma; riepilogo non letto riproposto dopo il caricamento; segnalazione della polizia (+50 XP)
- [x] prove mancanti (27/12/2026, un giocatore, versione 0.12.1): messaggio vero dal numero sconosciuto, visita e vendita; segnalazione di un cliente vero; "Ignora"; trappola uscita da sola (con `StingPercent` alzato a 50); retata all'ora fissata senza tasto; chiusura e salvataggio durante le sirene; contenitore aperto durante il sequestro; scelta tra camper e appartamento
- [x] partita con il numero sconosciuto caricata senza la mod, senza salvarla
- [ ] volume e suono delle sirene da giudicare a orecchio; il −0,3 di relazione dopo la segnalazione di un cliente vero non è stato riletto
- [ ] co-op: sirene e riepilogo sugli altri PC scritti, mai provati

Il sequestro non tocca stazioni di lavoro, vasi e oggetti in mano ai dipendenti: toglierli lì potrebbe rompere una lavorazione.
Tasti di prova in più: F2 mette 10 dosi e $500 in un contenitore della proprietà più vicina, F3 retata immediata lì, F4 messaggio trappola (dopo averlo accettato, F4 fa partire la retata).

**Fase 5: i gatti, versione 0.7.0**
- [x] Sphinx e Siamese con modelli e animazioni generati dal codice; adozione, nome, casa, "Seguimi", carezze
- [x] ciotola (quattro porzioni) e cibo (una lattina, due porzioni); fame 100→0 in 24 ore di gioco per lo Sphinx e 36 per il Siamese; sotto 50 mangiano da soli dalla ciotola di casa
- [x] un gatto che segue qualcuno torna a mangiare a casa solo sotto 30, se la ciotola ha cibo
- [x] sotto 30 avviso; a 0 debilitato; dopo 24 ore a 0 scappa; tre giorni per ritrovarlo con del cibo; poi muore, o è adottato da altri con `PetsCanDie` spento
- [x] prova in gioco (26/12/2026, un giocatore, camper): adozione, nome, carezza, "Seguimi", cibo dato a mano, ciotola posata, riempita e usata, tutti gli avvisi, fuga, ritrovamento, morte, salvataggio e ricaricamento
- [x] corretto: S1API costruisce i mobili sulla pendola del gioco e ne lascia attivo il collider, invisibile; copriva la ciotola e intralciava il giocatore. Ora si disattiva, anche sul portatile
- [x] partita con ciotole, cibo e portatile caricata senza la mod (senza salvarla): il gioco segnala gli oggetti sconosciuti, li omette e completa il caricamento
- [x] prove mancanti (27/12/2026, un giocatore, versione 0.12.1): ciotola e portatile comprati da Dan, cibo al Gas-Mart; a tasche piene la merce va sul pallet fuori e resta dopo il ricaricamento; `PetsCanDie` spento; gatti che camminano in casa; Sphinx accanto al forno da laboratorio; una notte di sonno; miagolio quando arriva qualcuno e quando torna il giocatore (contato, non ascoltato); ciotola raccolta: il cibo che c'è dentro si perde
- [ ] miagolio e fusa da giudicare a orecchio
- [ ] co-op: scritto, mai provato

Nel camper i personaggi non hanno percorsi: i gatti passeggiano fuori e compaiono alla ciotola per mangiare.
Finché non c'è la nuova zona (Fase 6), i gatti da adottare stanno a Northtown e quelli scappati a Downtown. Un gatto perso non torna più in quella partita.
Il cibo si vende nei due Gas-Mart, la ciotola in sei negozi.
Tasti di prova in più: Pag↓ dà cibo e ciotola e porta dal gatto, Pag↑ fa passare sei ore di fame, Home porta alla ciotola o nella prima proprietà, Fine mette l'orologio a mezzogiorno.

**Fase 6a: Piazza Dante, versione 0.8.0**
- [x] pianta da OpenStreetMap: `tools/osm-layout.mjs` scrive `src/GrossetoMod/Data/map.json` (91 edifici)
- [x] palazzi dal kit modulare; modelli dedicati per Duomo, campanile, Palazzo Aldobrandeschi, Canapone e colonna dei bandi; arredo della piazza
- [x] anteprima senza aprire il gioco: `dotnet run -c Release --project tools/MapPreview -- <cartella>`
- [x] pianta in scala 0,6 e non 0,5: con 0,5 la piazza era troppo stretta rispetto a porte e portici a misura di giocatore
- [x] autobus dal cartellone della pensilina vicino al parcheggio di Downtown, andata e ritorno con dissolvenza
- [x] chi salva a Grosseto viene scritto alla pensilina di Hyland Point: la partita si carica anche senza la mod (provato, senza salvarla)
- [x] prova in gioco (26/12/2026, un giocatore): viaggio, collisioni, portici, barriera invisibile in fondo a una strada, luci serali, gatto che segue fino in piazza
- [x] fotogrammi nello stesso punto, con e senza l'area disegnata: 94 contro 99 a mezzogiorno (−5%); alle 22, 97 contro 101 (−4%) e in una seconda misura 103 contro 115 (−10%)
- [x] **approvazione dello stile**
- [x] prove mancanti (27/12/2026, un giocatore): giro di tutta la barriera, nessun passaggio; coprifuoco in piazza; un poliziotto messo lì vede, insegue e uccide il giocatore, poi si ricarica l'ultimo salvataggio; notte nell'appartamento, risveglio alle 7 in casa
- il meteo del gioco copre solo Hyland Point: dalla 0.17.0 ora e luce del cielo sono le stesse, dalla 0.18.0 anche la pioggia e i suoi rumori. Le nuvole basse restano solo là. Nessuno pattuglia la città, e gli agenti chiamati da Hyland Point non ci arrivano
- [ ] non provato: co-op
- [x] appartamento: Fase 6d
- [x] mappa sul telefono: versione 0.12.0

Tasti di prova in più: Canc porta a Grosseto e ritorno, Backspace mette l'orologio alle 22, F1 misura i fotogrammi con e senza la città.
`PlayerCamera.LookAt` del gioco dopo un teletrasporto lungo finisce per guardare il cielo o il suolo: girare il giocatore con `Teleport` e poi `ResetRotation`.

**Fase 6b: strade e mura, versione 0.9.0**
- [x] pianta di tutto il centro: 281 edifici dentro le mura, 92 subito fuori, 356 strade e sentieri, giardini, alberi; anello delle mura ricomposto dai tratti di OpenStreetMap
- [x] mura con i sei bastioni, percorribili in alto: faccia di mattoni inclinata, parapetto, terrapieno, lampioni, panchine e alberi (alberi e arredo della passeggiata sono inventati); 10 rampe dalla città, messe dove c'è posto
- [x] tre porte a volta (Porta Vecchia, Porta Corsica, passaggio alla Fortezza, nome nostro) e il varco di Porta Nuova, dove le mura non ci sono più: lì il giro in alto si interrompe
- [x] le strade tengono la larghezza della pianta in scala, quasi sempre 2-4 metri tra le case; sotto 1,6 m solo in pochi punti (via Fabio Filzi, via Aldobrandeschi)
- [x] barriera invisibile 14 m oltre le mura; si può uscire e vederle da fuori
- [x] due livelli di dettaglio a quadrati di 24 m, ombre dei particolari solo da vicino, al massimo 14 luci accese; 1,18 milioni di triangoli in tutto, circa 160 mila sempre disponibili da lontano
- [x] prima corsa in autobus: circa 3 secondi di lavoro nel buio della dissolvenza (forme calcolate prima, in sottofondo)
- [x] prova in gioco (27/12/2026, un giocatore): giro dei 39 luoghi noti, tutti raggiungibili a piedi sul NavMesh; una rampa salita a piedi; strade, porte e mura di giorno e di sera; "I'm Stuck" riporta a Hyland Point
- [x] fotogrammi: piazza a mezzogiorno 91 con l'area e 95 senza (−4%); mura a est, 95 e 101 a mezzogiorno (−6%), 101 e 109 alle 22 (−7%); mura a sud alle 22, 87 e 106 (**−18%**, il punto peggiore). Hyland Point, stessa partita: 65 a mezzogiorno, 72 di sera, quindi in assoluto Grosseto resta più veloce della mappa originale
- [x] salvataggio fatto sulle mura: il giocatore è scritto alla pensilina, la partita si carica senza la mod; nessun errore nei log
- [x] strada rimisurata nella 6c. A batteria il driver si ferma a 30 e vale solo la misura sotto carico (Corso Carducci, −8%)
- [x] barriera esterna provata in gioco (27/12/2026)
- [ ] non provato: co-op
- [x] i monumenti fuori dalla piazza: Fase 6c

**Fase 6c: monumenti, versione 0.10.0**
- [x] Fortezza, sul suo bastione: Cassero Senese (pietra, terrazza coperta, doppio arco bianco e nero, stemma di Siena), muro della cittadella con porta e stemma mediceo, casette, cappella di Santa Barbara, piazza d'Armi con il pozzo ottagonale
- [x] San Francesco: facciata, tabernacolo di legno, campanile, chiostro visitabile con il pozzo della Bufala. Nella realtà al chiostro si arriva dall'interno: qui c'è un passaggio aperto ad arco
- [x] pozzo dello Spedale; chiese della Misericordia, di San Pietro e dei Bigi con il convento delle Clarisse; Porta Vecchia in travertino; colori propri per Cassero del Sale e museo
- [x] statue: Andrea da Grosseto, San Francesco, Socci, Garibaldi, Mazzini, obelisco ai caduti con i quattro leoni
- [x] forme da foto e descrizioni di Wikipedia e Wikimedia Commons, guardate e non copiate; misure in pianta da OpenStreetMap, altezze scelte a occhio
- [x] cornici delle finestre senza facce nascoste: da 1,19 a 1,00 milioni di triangoli, stesso aspetto
- [x] prova in gioco (27/12/2026, un giocatore): 54 luoghi su 54 raggiungibili sul NavMesh; porta della Fortezza e arco del chiostro attraversati a piedi; salvataggio nel chiostro, partita caricata senza la mod
- [x] fotogrammi con l'area e senza: Corso Carducci a mezzogiorno 80 e 86 (−7%); mura a sud a mezzogiorno 98 e 101 (−3%), alle 22 101 e 109 (−7%, prima −18%); chiostro alle 22 93 e 100 (−7%)
- [ ] non si entra negli edifici; il Cassero non ha l'interno; i monumenti ai bombardamenti e all'alluvione, fuori dalle mura, mancano
- [ ] non provato: co-op

In più: `DebugTourKey` (Ins) porta da un luogo noto all'altro e controlla i percorsi. L'anteprima accetta `~Nome della via` e `@nome:x,y,z:x,y,z`.

**Fase 6d: appartamento, versione 0.11.0**
- [x] piano terra di una casa di Via Galilei, a circa 40 m da Piazza Dante: ingresso con porta, due stanze, cucina, finestre da cui si vede dentro e fuori
- [x] è una vera proprietà del gioco (`grossetomod_flat`, "Appartamento Via Galilei"): cartello FOR SALE, griglia di 210 caselle per i mobili, elenco delle proprietà, salvataggio
- [x] si compra alla porta premendo E due volte; $15.000 dal conto in banca (`FlatPrice`); decide l'host
- [x] corretto durante la prova: caricando una partita la casa risultava non comprata (il gioco passa da `SetOwned_Server`, non da `SetOwned`), e poi mancava dall'elenco delle proprietà
- [x] corretto nelle retate: gli agenti fuori vista tornavano in commissariato prima di arrivare. Ora il richiamo automatico è sospeso fino alla fine della retata
- [x] prova in gioco (27/12/2026, un giocatore): acquisto, porta, portatile posato, salvataggio e ricaricamento con casa e mobile; Fedem propone l'appartamento e ci arriva a piedi in 62 secondi; in una retata di prova due agenti su tre sono arrivati alla porta entro i 30 secondi, il terzo era a 42 m; 56 luoghi su 56 raggiungibili
- [x] fotogrammi in casa a mezzogiorno: 99 con l'area e 103 senza (−3%)
- [x] partita con la casa caricata senza la mod, senza salvarla
- [ ] **salvare senza la mod cancella la casa e i mobili dentro** (letto nel codice di S1API, non provato)
- [ ] semplificazioni: niente dipendenti, consegne o acqua; cucina solo da vedere; in co-op ognuno apre la propria porta
- [x] prove mancanti (27/12/2026, un giocatore, versione 0.12.1): messaggio di soldi insufficienti, acquisto da Ray (paga una volta sola), sequestro di merce in casa, vendita conclusa alla porta, gatti in casa, scaffale, forni e letto
- [ ] non provato: co-op
- [x] mappa sul telefono: versione 0.12.0

F11 aggiunge anche $20.000 sul conto.

**Fase 6d: mappa sul telefono, versione 0.12.0**
- [x] foglio di Grosseto sopra la mappa del gioco, disegnato dalla stessa pianta della città (`TownChart`): zoom e trascinamento sono quelli del gioco, i suoi segnaposto non vengono toccati
- [x] si apre da sola sulla città in cui si trova il giocatore; un pulsante in alto a destra passa da una mappa all'altra; "Show on map" dai contatti mostra sempre Hyland Point
- [x] giocatori con la direzione, appartamento, fermata dell'autobus, 27 nomi (7 sempre leggibili, gli altri da vicino), attribuzione a OpenStreetMap
- [x] un errore della mappa spegne solo la mappa, non la città
- [x] prova in gioco (27/12/2026, un giocatore): mappa aperta da Hyland Point e da Grosseto, telefono richiuso e riaperto altrove, posizione giusta in piazza, alla porta di casa e ai due pozzi, zoom e trascinamento; partita caricata senza la mod
- [ ] non provati: segnaposto degli altri giocatori in co-op, controller (il pulsante si preme solo con il mouse)
- [x] casa ancora in vendita: si vede evidenziata in blu, senza prezzo (27/12/2026)
- [ ] clienti in visita e gatti non compaiono sulla mappa

**Prove delle Fasi 4, 5 e 6, versione 0.12.1**: errori trovati e corretti
- [x] le notifiche del gioco tagliano il testo a circa 24 lettere: quelle più lunghe ora si leggono intere nel riquadro dei suggerimenti
- [x] agenti ancora a 27-29 m al momento del sequestro: partivano da punti con un percorso troppo lungo. Ora si preferisce un percorso entro 55 m (50 per i visitatori)
- [x] contenitore aperto durante il sequestro: il giocatore restava bloccato con lo schermo sfocato

Anteprima senza il gioco: `dotnet run -c Release --project tools/MapPreview -- <cartella> chart`.

**Fase 7: rifinitura e pacchetto, versione 0.13.0**
- [x] mancanza trovata rileggendo il prompt: i gatti ora si adottano e si ritrovano nel centro di Grosseto, non più a Northtown e Downtown. Con la mappa spenta restano i vecchi posti; i gatti scappati prima dell'aggiornamento restano dov'era stato detto
- [x] in configurazione i numeri ancora fissi nel codice: attesa dei clienti, giorni senza trappole e tra due retate, quote sequestrate, preavviso, premio, fame e fuga dei gatti. Valori predefiniti invariati
- [x] bilanciamento con un anno simulato (`BalanceTests`): chi accetta tutto riceve circa 25 visite e $5.000 a settimana; chi crede a ogni messaggio subisce circa una retata a settimana. Nessun valore cambiato
- [x] moduli spenti uno alla volta e tutti insieme, con salvataggio e ricaricamento: i dati restano, gli altri moduli continuano
- [x] corretto: con la mappa spenta l'appartamento e i mobili andavano persi al primo salvataggio (visto nel codice). Ora la casa esiste sempre, ma clienti, retate e gatti non la scelgono
- [x] corretto: spegnendo la mappa con un cliente atteso nell'appartamento si fermava anche il modulo dei clienti. Ora la visita viene annullata senza penalità
- [x] corretto: caricando con i clienti spenti, S1API rinunciava a crearli perché venivano nascosti troppo presto
- [x] corretto: la DLL conteneva il percorso della cartella di lavoro, con il nome utente
- [x] prova in gioco di 31 minuti (27/12/2026, un giocatore, comandi automatici): 13 consegne, 7 retate, viaggi, trappole, fame dei gatti, 13 salvataggi. Nessuna eccezione della mod in `Latest.log` o in `Player.log`, memoria stabile
- [x] costo della mod: circa 0,25 ms a fotogramma, il 2% del tempo
- [ ] costruire la città ferma il gioco per 3-4 secondi: al primo viaggio, o al caricamento se si possiede l'appartamento
- [x] risolto nella 0.13.1: in certe ore, soprattutto a metà mattina, il gioco manda quasi tutti gli agenti di pattuglia: 5 retate su 7 della prova si sono svolte con sirene e sequestro ma senza agenti alla porta, le altre 2 con uno solo
- [x] DLL finale provata in gioco (28/12/2026, un giocatore) su **Schedule I 0.4.9f5**: Steam ha aggiornato il gioco il 27/12 alle 04:22, dopo le altre prove. Compila senza modifiche. Provati portatile, viaggio, mappa sul telefono, visita e consegna nell'appartamento, retata con tre agenti alla porta, salvataggio e ricaricamento: nessun errore della mod. Fotogrammi 81 con la città e 87 senza (−7%)
- [ ] sulla 0.4.9f5 non ripetuti: 30 minuti di gioco, prova con i moduli spenti, adozione dei gatti, partita caricata senza la mod
- [x] 0.13.1: con la centrale vuota la retata prende gli agenti dalle pattuglie a piedi non viste dai giocatori; alla fine riprendono il giro, o rientrano in centrale se il turno è finito. Provato sulla 0.4.9f5, un giocatore, retata di prova al camper: centrale svuotata apposta, tre agenti di pattuglia alla porta, due hanno ripreso il giro e uno è rientrato
- [x] 0.13.1: l'avviso sui clienti mancanti compare solo se mancano ancora dopo 20 secondi
- [x] `README.md`, `CREDITS.md`, pacchetto con `tools/pack.ps1`
- [ ] non provato: co-op con due PC; per questo la versione non è ancora 1.0

---

# Seconda parte (Fase A: analisi)

Data: 28 dicembre 2026. Fonte: `prompt-mod-grosseto-2.md`, che dove contrasta con il primo prompt prevale. Piano approvato lo stesso giorno, con le cinque scelte proposte. Le firme sono state lette negli assembly del gioco 0.4.9f5 [A] e nel sorgente di S1API 3.3.0 [D]; ciò che è segnato [?] va provato in gioco.

## 9. Punto di partenza

- Fatte le Fasi 1-7 del primo prompt, versione 0.13.1. La mappa con strade e NavMesh esiste: le fasi D, F e G non sono bloccate.
- Il gioco è alla **0.4.9f5**. L'ultima S1API resta la 3.3.0, dichiarata per la 0.4.8. L'analisi automatica del progetto S1API trova 0 modifiche necessarie e 4 da rivedere (segnalazione 550) [D]. La mod attuale ci gira già.
- Restano tutte le funzioni esistenti. Cambiano di sostanza i clienti (oggi non sono clienti veri del gioco) e le trappole.

## 10. Fattibilità, punto per punto

| Punto | Giudizio | Base tecnica |
|---|---|---|
| Hashish come prodotto | Fattibile | `CustomProductDefinitionBuilder` e `ProductKind` di S1API: prezzo, imballaggi, effetti, sezione nell'app Prodotti, salvataggio [D] |
| Miscelazione dell'hash | Fattibile | `ProductMixingProfile` con la mappa degli effetti della marijuana [D] |
| Scarti | Fattibile | Nessun oggetto equivalente nel gioco [A]. Aggancio: `PlantHarvestable.Harvest` [A] |
| Setaccio e presse | Fattibile, rischio medio | S1API non crea stazioni. Mobili nostri con stato e interfaccia propri, come portatile e ciotola |
| Dipendenti alle stazioni | **Non fattibile** in modo affidabile | `EConfigurableType` è un elenco chiuso di 10 tipi e ogni dipendente ha comportamenti scritti per una stazione precisa [A] |
| Clienti con lo sblocco originale | Fattibile, rischio medio | `IsCustomer` di S1API, `WithConnectionsById`; relazione su scala 0-5, la stessa del prompt [A][D] |
| Regione "Grosseto" nei Contatti | Fattibile | `Regions.Register` [D] |
| Appuntamenti in giro per Grosseto | Fattibile, rischio medio | Una regione nuova non ha luoghi di consegna e quindi **nessun affare** [D]: vanno creati noi e aggiunti a `MapRegionData.RegionDeliveryLocations` [A] |
| 70% hash e bonus del 15% | Fattibile, rischio medio | Patch su `Customer.TryGenerateContract` e `GetOrderableProductsWithQuantities`, usate anche dai dealer: il bonus sta in un punto solo [A]. `GetWeightedRandomProduct` non si può toccare: i parametri `out` rompono la chiamata per tutti i clienti |
| Numero sconosciuto | Fattibile | Il gioco ha già i mittenti sconosciuti: `MSGConversation.SetIsKnown` e `IsSenderKnown` [A] |
| Dude cliente e poi dealer | Fattibile, rischio medio-alto | Vedi 10.4 |
| Stazione di polizia | Fattibile per l'edificio, **rischio alto** per agenti e auto | Vedi 10.5 |
| Negozi | Fattibile, rischio medio | S1API non crea negozi: copia a runtime di `ShopInterface` con codice nostro [A] |
| Pioggia a Grosseto | Rischio medio | Il meteo è fatto di `WeatherVolume` legati a Hyland Point [A] |
| Grafica con i materiali del gioco | Fattibile | Copie dei materiali a runtime, mai gli originali. Serve prima l'analisi di Hyland Point |

### 10.1 Hashish
- I livelli di qualità del gioco sono cinque e coincidono con il punteggio 0-4: Trash, Poor, Standard, Premium, Heavenly [A].
- Ogni varietà di weed, miscele del giocatore comprese, genera il suo "Hash + nome" con gli stessi effetti. Il prodotto nasce al primo ciclo ed è ricreato al caricamento.
- Tipo di droga dichiarato al gioco: marijuana. I gusti dei clienti per la weed valgono quindi anche per l'hash e i sequestri lo riconoscono.
- **Conti sulla resa**, con V = valore della weed. I 5 pezzi usati valgono 5V, ogni hash vale 2V, gli scarti raccolti non costano:

| Livello | Pezzi | Ricavo | Con il +1 perfetto | Con il +15% |
|---|---|---|---|---|
| 0 | 2 | 4V: perdita | **6V: guadagno** | 4,6V: perdita |
| 1 | 3 | 6V: guadagno | 8V | 6,9V |
| 2 | 4 | 8V | 10V | 9,2V |
| 3 | 5 | 10V | 12V | 11,5V |
| 4 | 6 | 12V | 14V | 13,8V |

- **Contraddizione nel prompt:** con il minigioco perfetto anche gli ingredienti pessimi rendono. Propongo che il +1 non valga al livello 0.
- Il gioco limita i prezzi a 999 [A]: per varietà sopra i 499 il valore si ferma lì.
- Co-op: S1API controlla che i PC abbiano gli stessi prodotti all'ingresso, ma un hash creato durante la partita va annunciato da noi agli altri [?].

### 10.2 Clienti
- Gli otto attuali diventano clienti veri con lo **stesso identificativo**, così la relazione salvata resta. Gli altri dodici sono nuovi. In tutto venti.
- La tabella del prompt cambia alcuni valori attuali (per esempio la qualità di B8, GG, Blackmouth e Zladro): vale il prompt. Bassa, Media, Alta, Altissima diventano Low, Moderate, High, VeryHigh del gioco.
- Budget settimanali proposti: Basso 150-400 $, Medio 300-700 $, Alto 800-2.000 $, Molto alto 2.000-4.000 $.
- Le connessioni raggiungono tutti e venti da Fedem, GG e Ciaccino: controllato a mano, diventerà un test.
- I limiti (8 messaggi al giorno, 3 richieste attive) contano insieme appuntamenti del gioco, visite e trappole. Chi non ci sta scrive più tardi.
- Tutti lontani dal giocatore restano fermi e invisibili, come oggi: con venti personaggi è la parte da misurare.
- Le visite a casa tenevano la finestra della mod. Dalla 0.44.0 sono appuntamenti del gioco, con la sua consegna (22.8).
- **Dalla mappa spenta:** senza Grosseto questi clienti non hanno dove stare. Il modulo clienti richiederà la mappa.

### 10.3 Numero sconosciuto
- Una conversazione sola per cliente, la sua: a relazione 5 diventa "conosciuta" e la cronologia resta dov'è.
- **Punto non previsto dal prompt:** accettando un appuntamento il gioco scrive il nome del cliente nel diario, sullo schermo e sulla mappa. Così il legame con il numero si scopre subito. Propongo di scrivere il numero anche lì, fino alla consegna.
- Il cambio di numero (5%) e la polizia usano conversazioni di riserva, un piccolo gruppo riutilizzato a turno.
- Un messaggio di Fedem oggi dice "sono Fedem": va riscritto, più un test che nessun testo contenga il nome.

### 10.4 Dude dealer
- Un `Dealer` è un tipo di personaggio, un cliente è un componente aggiunto [A]. S1API accetta un personaggio che sia **entrambe le cose** e vieta solo dealer e fornitore insieme [D]. Prima scelta: **un solo Dude**, creato da subito con i due ruoli e la parte dealer nascosta finché non serve [?]. Relazione, contatto e cronologia restano senza trasferimenti.
- Riserva, se il ruolo nascosto si vede: due personaggi collegati, come dice il prompt.
- **Difetti aperti di S1API sulla 0.4.9** (segnalazione 557): al caricamento un dealer personalizzato può perdere merce, contanti e clienti; resta fermo fuori dalla sua zona; saluta come un dipendente. Le soluzioni sono descritte lì: vanno applicate nella mod e la merce va salvata da noi.

### 10.5 Polizia
- Il gioco tiene un elenco di stazioni e cerca la più vicina: `PoliceStations`, `GetClosestPoliceStation` [A]. La nostra si può aggiungere; se arresto e chiamate la usino da soli va provato [?].
- **Gli agenti in tutto il gioco sono 10** e già non bastano a Hyland Point in certe ore. S1API non ne crea. Prima prova: crearne quattro per Grosseto copiando quelli del gioco. Riserva: prestarli da Hyland Point quando nessun giocatore è lì.
- **Auto:** seguono un grafo stradale di Hyland Point già calcolato [A]. Aggiungere le strade di Grosseto è incerto [?]. Riserva: auto che percorre l'anello esterno su un tracciato nostro, con agenti che scendono e inseguono a piedi.
- Retate nelle case di Grosseto: agenti dalla nuova stazione, a piedi o in auto fino alla porta. Il percorso reale può superare i 30 secondi di preavviso, quindi le sirene dureranno quanto il viaggio, con un massimo configurabile. Le retate a Hyland Point restano come ora.

### 10.6 Salvataggi
- Passaggio dalla prima versione: gatti, casa, relazioni e portatili non cambiano formato. Gli otto clienti già attivi restano sbloccati. Oggi partono da 2,5: propongo di lasciare loro anche le visite a casa, sospese solo se scendono **sotto** 2,5.
- **Rischio nuovo:** appuntamenti e dealer stanno nei file del gioco. Una partita con un appuntamento aperto deve caricarsi anche senza la mod: è una prova obbligatoria delle fasi D e H.
- Togliendo la mod si perdono comunque clienti, hash, stazioni e casa.
- Prima di ogni prova: copia dei salvataggi, e solo lo slot di prova.

## 11. Fasi della seconda parte

Ogni fase: codice, test, prova in gioco, un commit per blocco, poi la tua conferma. Tutti i numeri in configurazione; testi in italiano e inglese; in co-op decide l'host.

| Fase | Contenuto | Prova di fine fase |
|---|---|---|
| **B1** | Scarti, formula di qualità e resa, prodotto hash, prezzo | Test della formula e dei prezzi reali; hash venduto a un cliente di Hyland Point; ricaricamento |
| **B2** | Setaccio e pressa manuale con minigioco | Ciclo completo dalla pianta al pezzo; esito perfetto, medio, scarso |
| **B3** | Pressa automatica con coda, miscelazione dell'hash | Coda durante il sonno e il ricaricamento; hash miscelato e venduto |
| **C1** | Analisi di Hyland Point, `STYLE.md`, Piazza Dante | **4 coppie di screenshot da approvare** |
| **C2** | Resto della mappa: terreno, colline, vegetazione, pubblicità, arredi, pioggia | Fotogrammi con e senza città; approvazione |
| **D1** | Regione, luoghi di consegna, gli otto clienti attuali con lo sblocco originale, migrazione | Vecchio salvataggio caricato senza perdite; campione, appuntamento, consegna |
| **D2** | I dodici nuovi: aspetto, case, orari, testi it/en; 70% hash e bonus | Tutti raggiungibili; bonus una volta sola; fotogrammi con venti clienti |
| **E** | Numero sconosciuto, visite a 3 e sospensione sotto 2,5, trappole nuove | Numero prima e dopo la relazione 5; trappola e cambio di numero vero |
| **F** | Tre negozi, mercato nero, segnaposti | Orari, acquisti, scorte dopo 3 giorni, pattuglia vicina |
| **G1** | Edificio della stazione, riapparizione dopo l'arresto, pattuglie a piedi | Arresto, perquisizione, coprifuoco a Grosseto |
| **G2** | Auto e retate dalla stazione | Agenti alla porta partendo dalla stazione |
| **H** | Dude dealer | Requisiti, assunzione, consegne, ricaricamento con merce e contanti |
| **I** | Bilanciamento, prestazioni, pacchetto, **e le prove della sezione 12** | 30 minuti senza errori |

- Ho lasciato l'ordine del prompt. I tre rischi maggiori li provo **all'inizio** delle loro fasi con un esperimento minimo: ruolo doppio di Dude (in D1, perché ne decide la struttura), agenti aggiuntivi (G1), auto (G2).
- Debug da aggiungere: relazione e sblocco di un cliente, scarti e hash di una data qualità, requisiti di Dude, mercato nero.
- Test da aggiungere: formula di qualità e resa, bonus una volta sola, connessioni, soglie delle visite, visibilità del numero.

**Scelte approvate il 28 dicembre 2026:**
1. Il +1 della pressione perfetta non vale con ingredienti di livello 0.
2. Il numero al posto del nome anche in diario, schermo e mappa, fino alla consegna.
3. I clienti già attivi conservano anche le visite a casa.
4. Dipendenti esclusi dalle tre stazioni.
5. Auto della polizia su tracciato nostro, se il grafo stradale non si può estendere.

### 11.1 Stato: B1 fatta (0.14.0)

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] raccolta a mano: 1 scarto per cima, stessa qualità; nessuno scarto se il weed non entra in inventario; avviso se manca posto
- [x] prezzi reali: OG Kush 38 $, Sour Diesel 40, Green Crack 43, Granddaddy Purple 44, due miscele del giocatore 46 e 48. Il ciclo normale perde solo al livello 0
- [x] hash da tre varietà del gioco e da due miscele: prezzo doppio ed effetti ereditati
- [x] venduto e consegnato a Kyle, cliente di Hyland Point
- [x] ricaricamento: pezzi, qualità, imballaggi, prezzi, messa in vendita e scaffale
- [x] sfuso, bustina, barattolo e mattone; stazione di imballaggio con la bustina; consumo da parte del giocatore
- [x] un hash creato e non salvato non compare in un'altra partita caricata nella stessa sessione
- [x] modulo spento: si carica, gli oggetti già creati restano. Senza la mod e senza S1API: si carica, spariscono solo gli oggetti della mod

Come funziona e limiti:
- I prodotti li conserva S1API nel salvataggio (`Modded/CustomProducts.json`). A ogni caricamento S1API scrive un avviso "asset-free fallback" per ciascuno: è innocuo.
- Il prezzo di un hash già creato non cambia se si modifica `HashPriceMultiplier`.
- Un hash nuovo non è in vendita finché il giocatore non lo attiva nell'app Prodotti.
- Chi entra in co-op dopo una creazione, prima di un ricaricamento, potrebbe essere rifiutato da S1API [?].

### 11.2 Stato: B2 fatta (0.15.0)

Setaccio, pressa manuale e scarti dai botanici. Le due macchine usano a tempo di esecuzione i pezzi delle stazioni originali: finestra a caselle, etichetta delle istruzioni, cursore, modelli e materiali. Niente di originale è modificato o copiato su disco.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] setaccio: 20 scarti alla volta, stessa qualità
- [x] pressa: esito perfetto (6 pezzi), medio (5) e scarso (4) con la stessa qualità; varietà già nota e varietà mai pressata
- [x] oggetti sbagliati rifiutati dalle caselle; avviso se il risultato precedente è diverso
- [x] uscita con Esc; arresto a metà pressatura: gli ingredienti tornano in inventario, poi il gioco sequestra come al solito
- [x] botanico assunto davvero: 12 weed e 12 scarti nello scaffale di destinazione
- [x] posizionamento a mano, salvataggio e ricaricamento delle macchine; vendita solo nelle due ferramenta

**Bug corretto, presente anche nella 0.14.0:** caricando due partite di seguito senza chiudere il gioco, gli scarti potevano sparire dall'inventario. Unity toglieva dalla memoria gli oggetti che nessuno possedeva. Ora tutti gli oggetti della mod restano in memoria.

Limiti:
- Ciò che è nelle caselle appartiene al giocatore e torna in inventario alla chiusura. Se in co-op l'host salva mentre un altro ha la macchina aperta, e il gioco di questo si chiude di colpo, quegli oggetti vanno persi.
- In co-op gli altri non vedono muoversi la macchina, e due giocatori possono usarla insieme.
- Se nel contenitore del botanico resta una sola casella vuota, è riservata al weed: gli scarti che non trovano posto si perdono.

### 11.3 Stato: B3 fatta (0.16.0)

Pressa automatica e hash nella stazione di miscelazione. Il modello è composto con i pezzi della Mixing Station Mk2. 3000 $, dal grado Enforcer, come il Cauldron. Un ciclo dura 60 minuti di gioco, con gli stessi ingredienti della pressa manuale e la resa media.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] coda di due cicli, ritiro dei pezzi mentre lavora, resa e qualità giuste
- [x] varietà diversa rifiutata finché c'è hash dentro, poi accettata
- [x] coda salvata a metà ciclo e proseguita dopo il ricaricamento; coda finita durante il sonno
- [x] la macchina piena non si può riprendere, quella vuota sì (controllo del gioco interrogato direttamente)
- [x] hash OG Kush + Cuke: resta hash, due effetti, 92 $ contro i 46 $ del weed con gli stessi effetti
- [x] la miscela non si confonde con il weed che ha gli stessi effetti, in tutti e due i sensi
- [x] miscela ordinata da una cliente di Hyland Point, consegnata e pagata; ritrovata dopo il ricaricamento
- [x] modulo spento: la partita si carica e si salva, e il contenuto della pressa resta. Senza la mod e senza S1API: si carica senza eccezioni, spariscono solo gli oggetti della mod

Limiti:
- Per la miscela il minigioco della ciotola non è stato completato: l'operazione è stata avviata da codice. Nome, attesa e ritiro sono passati dall'interfaccia vera.
- Retate e perquisizioni non toccano ciò che è dentro la pressa automatica. I dipendenti non la usano.
- Se la pressa viene persa con qualcosa dentro (per esempio salvando senza la mod), il contenuto è perso.
- La parte co-op della pressa ha solo test automatici.

### 11.4 Stato: C1 fatta (0.17.0), stile approvato

Analisi di Hyland Point in `STYLE.md` e Piazza Dante rifatta con quelle misure: texture del gioco su materiali della mod, colori più spenti, coppi disegnati dal codice, insegne e 13 manifesti originali, arredi copiati dal gioco, sporco. Le stesse regole valgono già per vie, mura e monumenti.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] città costruita senza errori e senza texture o oggetti mancanti; 56 luoghi su 56 raggiungibili a piedi
- [x] Hyland Point e Grosseto alla stessa ora, di giorno e di notte
- [x] cielo: fuori dalla mappa del gioco ora e luce si fermavano a quelle dell'arrivo (difetto di tutte le versioni precedenti). Ora seguono quelle di Hyland Point (`Game/TownSky.cs`)
- [x] salvataggio in città e ricaricamento; partita caricata con il modulo Map spento

Fotogrammi con e senza città in Piazza Dante: 80 contro 89 (−10%), 77 contro 87 (−11%), a mezzogiorno. Prima del rifacimento erano tra −4% e −7%.

Limiti lasciati alla C2: prati senza fili d'erba, alberi a pochi poligoni, niente colline all'orizzonte, niente pioggia.

### 11.5 Stato: C2 fatta (0.18.0), approvata

- **Prati**: circa 140.000 ciuffi con la forma e una copia del materiale dell'erba di Hyland Point, solo dove visto dall'alto c'è prato (`Meadow`): non su strade, case, statue, né sulle scarpate ripide. Disegnati a gruppi entro 50 m (`TownWild`).
- **Alberi**: tronchi nostri, chiome fatte con i cespugli del gioco: leccio, pino a ombrello, cipresso (gli stessi cespugli, più scuri). Oltre 60 m chiome semplici. Cespugli sparsi nei prati.
- **Campagna** (`Country`): campi coltivati, balle di fieno, poderi con filari di cipressi, colline fino a 1300 m, basse verso il mare. Solo da guardare: la barriera invisibile resta dov'era.
- **Pioggia** (`Rain`, `TownRain`): quella del gioco cade solo su Hyland Point e i suoi parametri non si leggono da IL2CPP, quindi le gocce sono nostre, con una copia del materiale originale, forti e colorate come dice il meteo del gioco. Tetti, portici e porte riparano. Il rumore è quello del gioco, attutito al coperto.
- **Arredi**: cassonetti, bidoni, sacchi, casse, auto e manifesti in tutta la città (più fitti in centro), cartelloni alle porte.
- **Fotogrammi** a mezzogiorno, con e senza città: Piazza Dante 77/92 e 82/93 (−16% e −13%), mura a sud 63/73 (−14%), Porta Corsica sotto la pioggia 64/84 (−23%). Erba e alberi insieme costano 0,6–0,75 ms. Rimisurati in Fase I, vedi 11.12.

Limiti: niente nuvole basse né pozzanghere; le gocce attraversano le chiome degli alberi.

### 11.6 Stato: D1 e D2 fatte (0.19.0), approvata

I due blocchi sono in un solo commit: i dodici nuovi usano la stessa struttura e gli stessi file degli otto.

- **Regione "Grosseto"** nei Contatti, con le connessioni della tabella del prompt e 14 luoghi di consegna. Sblocco, ordini, appuntamenti e consegne sono quelli del gioco.
- **Venti clienti** (`clients.json`): aspetto, casa con porta a cui bussare, giro della giornata, testi it/en. Un test segue le connessioni da Fedem, GG e Ciaccino fino a tutti gli altri.
- **Visite a casa** dalla relazione 3, sospese sotto 2,5. **Limiti**: 3 richieste aperte, 8 al giorno, 2 visite.
- **Hashish** (`HashTaste`): prima si decide hash o no, poi sceglie il gioco. Il bonus è scritto nel contratto, quindi vale una volta sola anche se consegna un dealer.
- **Migrazione**: gli otto conservano identificatore, sblocco e visite; una relazione tra 2 e 2,5 sale a 2,5.
- Il modulo Clienti richiede il modulo Mappa.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] vecchio salvataggio: gli otto ancora sbloccati
- [x] campione gratuito a Ciaccino dalla finestra del gioco, sblocco, connessioni aggiornate
- [x] consegna e pagamento di weed e hash (Blackmouth, GG, Dude); la consegna è stata chiamata da codice, non dalla finestra
- [x] 300 ordini di prova: 70% hash, prezzo +15% (+16% con l'arrotondamento a 5 $). Kyle, di Hyland Point: 50% e nessun bonus
- [x] visita di GG all'appartamento: arrivo a piedi, vendita alla porta, ritorno al suo giro
- [x] tutte le tappe dei venti raggiungibili; vestiti di tutti e venti; bussare a casa di Bistecca
- [x] salvataggio e ricaricamento con appuntamento, offerta e visita aperti
- [x] mappa spenta: clienti spenti e nascosti, la partita si carica
- [x] **senza la mod e senza S1API, con un appuntamento aperto**: si carica, il gioco scarta l'appuntamento
- [x] fotogrammi in Piazza Dante: 72 con i venti clienti, 76 senza (−6%)

Difetti corretti durante le prove: consegna interrotta (il gioco cerca il meteo del cliente, che in città non esisteva); case in cortili chiusi o a ridosso delle mura; clienti che uscivano di casa dando le spalle.

**Dude con due ruoli: scartato.** Un personaggio insieme cliente e dealer si crea, ma con lo sblocco da cliente risulta subito assunto, perde l'etichetta di cliente e non si appoggia al terreno di Grosseto. In fase H si usa la riserva di 10.4: due personaggi collegati.

Limiti:
- Un dealer di Hyland Point non può raggiungere Grosseto: da risolvere in fase H.
- Il messaggio che avvisa della sospensione delle visite arriva in fase E.

### 11.7 Stato: E fatta (0.20.0), approvata

- **Numero al posto del nome** (`Game/PhoneBook.cs`): ogni cliente di Grosseto scrive da "Numero sconosciuto ...427", con tre cifre fisse e diverse per ognuno (`clients.json`). Niente nome, ritratto o barra della relazione in elenco, conversazione e notifiche; il numero sta anche in diario e schermo. Nei Contatti il cliente si vede, ma niente lo lega al numero.
- **Relazione 5**: il cliente si presenta e resta in rubrica per sempre, con nome e ritratto, anche se poi la relazione cala. I messaggi vecchi restano.
- **Visite**: messaggio del cliente quando si aprono a 3, quando si fermano sotto 2,5 e quando riprendono.
- **Trappole**: la polizia scrive da un numero mai visto fingendosi un cliente già aperto alle visite, di cui cita il vecchio numero. Un numero nuovo non è più un indizio: 5 messaggi su 100 sono di clienti veri con un altro telefono, al massimo uno ogni 7 giorni per cliente. Servono almeno 2 clienti aperti alle visite. Chi è in rubrica non può essere imitato. I limiti di prima restano.
- **Quattro conversazioni di riserva** usate a turno per i numeri nuovi: la quinta prende il posto della più vecchia, che viene svuotata.
- **Scelta** (E approvata così): il cliente che cambia numero lo fa per un messaggio solo (telefono in prestito). Il suo numero resta quello, e gli avvisi di arrivo vengono da lì.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] numero e sagoma vuota in elenco, conversazione, notifica, diario e schermo; clienti di Hyland Point invariati
- [x] presentazione a 5 (GG, Horseman, B8, Gyallus), con i messaggi vecchi ancora lì; GG sceso a 2 resta in rubrica
- [x] visite aperte (Ciaccino), sospese (Fedem, GG) e riprese (GG)
- [x] trappola: domanda di verifica, accettazione, luogo, retata e rapporto dal telefono
- [x] cambio di numero vero (Zladro), con verifica e accettazione; nessuna trappola su chi è in rubrica
- [x] sei trappole di fila: le quattro conversazioni girano e la più vecchia si svuota
- [x] conversazione nascosta, anche dopo il ricaricamento; con la croce provata anche a mano
- [x] salvataggio e ricaricamento con trappola aperta, appuntamento fissato e contatti in rubrica
- [x] **senza la mod e senza S1API**: la partita si carica, i messaggi di Grosseto spariscono
- [x] costo dell'aggiornamento dei nomi: 0,09 ms, due volte al secondo
- [x] DLL finale (29/12/2026): vecchio salvataggio caricato, numeri in elenco, trappola, salvataggio, nessun errore nel log

Difetti corretti durante le prove: cifre tagliate in elenco e notifiche (ora il testo è più piccolo); etichetta verde sopra le cifre; conversazioni vuote in elenco; mouse bloccato sul rapporto della retata aperto durante il caricamento.

Limiti:
- Gli appuntamenti non hanno un segnaposto sulla mappa di Grosseto, solo l'indicazione della via e la bussola.
- Quando un campione gratuito sblocca un cliente il gioco ne mostra nome e ritratto: è l'incontro di persona.

### 11.8 Stato: F fatta (0.21.0), approvata

- **Dove:** Alimentari Maremma (dalla 0.26.0 "Mercato Coperto") in Corso Carducci, Mobili del Corso (dalla 0.27.0 "Il Rigattiere") in Via Caroli (la traversa più vicina con spazio), Il Sottobanco nel vicolo a 58 metri dal Cassero. Sono banchi davanti a una porta (`Core/Map/Stalls.cs`), con venditore, insegna e luce.
- **Schermata:** copia di quella del gioco (`Game/TownShop.cs`), con lo stesso carrello, gli stessi pagamenti e gli stessi lucchetti di grado. Gli originali non cambiano, e i nostri negozi non entrano nel salvataggio del gioco.
- **Merce e prezzi** dei due negozi legali letti dai negozi di Hyland Point, più gli oggetti della mod.
- **Grado del giocatore** (richiesta dell'utente): vale per i lucchetti in tutti e tre i negozi, e decide quali rarità possono uscire al Sottobanco. In co-op il gioco ha un grado solo per tutti.
- **Sottobanco** (`Core/Shops/MarketDesk.cs`): pressa automatica e scarti sempre, più 5 rarità tra 25; mai le stesse due volte di fila, finché ce ne sono altre. La merce cambia ogni 3 notti, mai a metà notte.
- **Pressa automatica** tolta dalle ferramenta quando i negozi sono accesi. Setaccio, pressa manuale, portatile, ciotola e cibo restano anche a Hyland Point.
- **Venditori:** Norma, Ivo e il Talpa. A negozio chiuso stanno in casa, e il banco dice quando riapre.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] apertura e chiusura dei tre negozi secondo l'orario, con i venditori al loro posto
- [x] acquisto dal conto (Alimentari) e in contanti (Sottobanco), con il clic su "Buy"; scarti di qualità bassa
- [x] lucchetti di grado; merce diversa a grado 0 e a grado 3
- [x] agente vicino: schermata chiusa, venditore sparito, chiuso per 60 minuti
- [x] merce rinnovata alla scadenza (scadenza anticipata da codice; il calcolo delle 3 notti è nei test)
- [x] messaggio di Blackmouth e scoperta da soli; segnaposti dei due negozi legali, nessuno per il Sottobanco
- [x] salvataggio e ricaricamento: un oggetto esaurito resta esaurito
- [x] negozi spenti: venditori in casa e pressa automatica di nuovo in ferramenta
- [x] **senza la mod e senza S1API**: la partita si carica e gli oggetti del gioco comprati al Sottobanco restano

Difetti corretti durante le prove: Ivo dentro il muro (spazio dietro il banco troppo stretto); venditore visibile a negozio chiuso dopo il caricamento; nome del negozio tagliato.

Limiti:
- Il Sottobanco apre durante il coprifuoco (21:00-5:00).

### 11.9 Stato: G1 fatta (0.22.0), approvata

- **Stazione** (`Core/Map/PoliceHouse.cs`): un isolato a Porta Nuova, con insegna "POLIZIA", inferriate, due lampade e un piazzale con due volanti. Le volanti copiano la forma di quella del gioco: sono arredo, non si guidano. Segnaposto sulla mappa del telefono.
- **Agenti** (`Game/TownOfficers.cs`): quattro copie degli agenti del gioco, con nome e identità proprie, create a ogni caricamento e mai salvate. Quelli di Hyland Point restano dieci e non vengono toccati.
- **Giri** (`Core/Police/PatrolPlan.cs`): una coppia 9:00-13:00 e 15:00-19:00, più il Corso dalle 20:00 alle 4:00; una seconda coppia 21:00-4:30, che una notte su tre passa dal Sottobanco. Fuori turno stanno in stazione.
- **Chiamate:** se la polizia viene chiamata mentre sei a Grosseto rispondono loro, a piedi. Altrove tutto come prima.
- **Arresto:** il gioco sposta il giocatore a Hyland Point (o in una sua casa, durante il coprifuoco), poi la mod lo porta davanti alla stazione, dietro l'avviso della multa.
- **Navigazione:** la città ora ha il terreno per tutti i modi di camminare del gioco. Prima chi inseguiva o fuggiva restava fermo.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] stazione di giorno e di notte; segnaposto sulla mappa
- [x] turni di giorno e di notte, rientro in stazione a fine turno, ripresa del giro dopo un arresto
- [x] coprifuoco: la pattuglia vede il giocatore, lo raggiunge e lo arresta; riapparizione davanti alla stazione, di giorno e di notte
- [x] perquisizione (avviata da codice) che trova la weed e finisce in arresto
- [x] chiamata alla polizia: partono gli agenti di Grosseto (chiamata da codice)
- [x] pattuglia vera che fa chiudere il Sottobanco
- [x] arresto a Hyland Point invariato
- [x] due caricamenti nella stessa sessione; nessuna traccia degli agenti nel salvataggio
- [x] `EnablePolice` spento: nessun agente in più, riapparizione originale
- [x] **senza la mod e senza S1API**: la partita si carica

Difetti corretti durante le prove: agenti fermi sulla porta se il turno iniziava durante il caricamento; inseguitori fermi (mancava il terreno per chi corre); riapparizione in casa a Hyland Point durante il coprifuoco; "Porta Nuova" sopra "Polizia" sulla mappa.

Limiti:
- In co-op non provata.

### 11.10 Stato: G2 fatta (0.23.0), approvata

- **Volanti** (`Game/TownCars.cs`): due copie della volante del gioco, create a ogni caricamento e mai salvate, al posto di quelle di arredo. Percorso nostro (`Core/Police/PoliceRoads.cs`, `Drive.cs`): anello esterno di 1.273 m, circa 150 secondi a giro. Alla guida due agenti in più (Pellegrini, Santini).
- **Turni** (`Core/Police/CarPlan.cs`): una 10:00-12:00, 16:00-18:00 e 20:30-4:30; l'altra 22:00-3:30. A fine turno rientrano in piazzale.
- **Inseguimento:** chi guida vede come gli agenti a piedi. Con un ricercato o durante il coprifuoco ferma l'auto, scende, insegue a piedi e poi riprende il giro.
- **Retate a Grosseto:** partono dalla stazione, tre agenti su una volante con i lampeggianti, a piedi se le auto mancano. Il sequestro scatta quando gli agenti sono alla porta, con minimo `RaidWarningSeconds` e massimo `RaidLongestSeconds` (`Core/Police/RaidClock.cs`). A Hyland Point come prima.
- **Arredi:** tolte 15 cose che stavano sulla strada delle volanti (da 193 a 178). Case, negozi e Sottobanco non si sono spostati.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova (retate e ricercato avviati da codice):
- [x] pattuglia di giorno e di notte, due volanti insieme, fari; sosta davanti a chi è in mezzo alla strada; rientro in piazzale in retromarcia
- [x] coprifuoco e ricercato: sosta, inseguimento, arresto, ripresa del giro
- [x] retata in auto: 38 secondi di viaggio, agenti alla porta, sequestro, risalita e rientro
- [x] retata a piedi con `TownCars` a 0: 92 secondi, volanti di arredo al loro posto
- [x] retata a Hyland Point: 30 secondi, agenti di Hyland Point
- [x] il livello di ricercato resta nel viaggio in autobus, nei due sensi
- [x] due caricamenti nella stessa sessione; nessuna traccia di auto e agenti nel salvataggio
- [x] `EnablePolice` spento: nessun agente e nessuna auto creati (dal log)
- [x] **senza la mod e senza S1API**: la partita si carica

Difetti corretti durante le prove: volanti invisibili; volante della retata che rientrava subito; risalita lenta nei vicoli; lampeggianti accesi dopo il sequestro; auto che poteva sparire e riapparire in piazzale davanti al giocatore; tempo annunciato troppo basso per le retate a piedi.

Limiti:
- Ai cinque o sei angoli più stretti la carrozzeria sfiora i muri di 10-30 cm.
- Le volanti non aggirano gli ostacoli e non inseguono in auto.
- In co-op non provata.

### 11.11 Stato: H fatta (0.24.0), approvata

- **Due personaggi collegati** (`Game/PartnerNpc.cs`): Dude cliente e Dude spacciatore, con stesso aspetto, orari e casa. Uno solo in giro alla volta. All'assunzione il secondo prende il posto del primo dove si trova, con relazione, messaggi e posto nei Contatti.
- **Regole** (`Core/Clients/Partnership.cs`): 40 unità e relazione 5, offerta una volta sola, ritardo di 45 minuti, clienti solo della propria città.
- **Vendite contate** sull'host: consegne del gioco, vendite di persona e visite in casa. Campioni gratuiti esclusi.
- **Caricamento:** S1API 3.3.0 applica i dati dello spacciatore prima che possa parlare, si ferma con un errore e perde merce, contanti, clienti, ordini e voci del dialogo. La mod ripete il caricamento quando è pronto; la merce, che S1API non riporta, è in `PartnerSave`.
- **Mappa del telefono:** segnaposto di Dude su Grosseto; «Show on map» apre la mappa giusta.
- **Vecchi salvataggi:** i clienti di Grosseto assegnati a spacciatori di Hyland Point tornano liberi.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova (requisiti completati con il comando di prova, ordini avviati da codice):
- [x] avanzamento sulla scheda; 20 unità vendute di persona contate
- [x] messaggio, contanti insufficienti, assunzione parlando e pagando $2.000, scambio dei due personaggi, cronologia
- [x] elenco dei clienti: solo Grosseto per Dude, solo Hyland Point per Benji
- [x] due consegne ai lati opposti della città nella stessa fascia, partenza in ritardo, 80% incassato; ritiro dei contanti
- [x] ricaricamento con merce, contanti, clienti e un ordine aperto, poi consegnato
- [x] `EnableDealer` spento, salvataggio, riacceso: tutto al suo posto
- [x] **senza la mod e senza S1API**: la partita con Dude assunto si carica

Limiti:
- L'avviso di S1API nel log a ogni caricamento con Dude assunto resta.
- In co-op non provata.

### 11.12 Stato: I fatta (0.25.0), approvata

**Bilanciamento**, con simulazioni del codice vero (`RoundsTests`): 16,7 visite e $4.900-5.900 a settimana dalle visite, 0,88 retate a settimana accettando tutto; Dude perde l'1,1% delle consegne. Nessun valore cambiato.

**Prestazioni**: di giorno 73 fotogrammi al secondo in Piazza Dante e 52 a Hyland Point, di notte 76 e 58, sotto la pioggia forte circa 59 e 52. Aggiornare i moduli costa 0,12 ms in media, 0,53 al massimo.

**Errori trovati e corretti**
- **Partita nuova bloccata** (`FirstClientsPatch`): il gioco accetta il campione gratuito solo da chi conosce già un cliente sbloccato. Fedem, GG e Ciaccino non conoscono nessuno, quindi chi installava la mod per la prima volta non poteva cominciare con i clienti di Grosseto. Finora lo nascondevano gli otto clienti già sbloccati nello slot di prova. Ora i tre accettano.
- **Fisica assente a Grosseto** (`TownPhysics`): il gioco calcola i contatti solo entro 250 m dal centro di Hyland Point. In appartamento gli oggetti dei minigiochi cadevano attraverso il tavolo. Lo spazio ora si allarga con la città (circa 120 ms, una volta al caricamento) e torna com'era quando la città si chiude.
- **Retata bloccata** (`TownCars`): gli agenti scesi dalla volante potevano finire in un cortile chiuso o dover girare attorno all'isolato. Ora scendono su un punto collegato alla porta; la volante si ferma prima solo se la blocca un giocatore.
- **Clienti che chiedono di persona** (`TownPeople`, `ClientRequestsPatch`): il gioco li faceva comparire a Hyland Point, dove restavano. Ora escono da una casa di Grosseto vicina al giocatore, e nessuno cerca un giocatore che sta nell'altra città.
- Agente di Grosseto steso: errore a ogni colpo. Schermata dei negozi: errore alla chiusura. Merce di Dude persa ricaricando in certi casi.

Limiti trovati:
- La finestra di consegna del gioco mostra il nome del cliente anche se ha ancora il numero sconosciuto.
- Con tre ordini nella stessa fascia oraria, o se il giocatore dorme durante una consegna notturna, Dude può perderne uno.
- La luna di sangue esiste solo nella sequenza meteo `debug` del gioco. Forzandola, Grosseto è quasi nera.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Fatte le prove della sezione 12, con questi modi:
- [x] 30,7 minuti di fila a velocità normale, due notti comprese: nessun errore della mod
- [x] da zero: campione offerto a Fedem dalla finestra (rifiutato, 78% di riuscita), poi la catena fatta girare da codice con le regole del gioco. In 9 giorni 17 clienti su 20 con erba normale; Morellino, più esigente, l'ha rifiutata, e senza di lui non si arriva a Gyallus e La Contessa
- [x] visite sospese a 2,4, ancora sospese a 2,8, riprese a 3,1 (relazione cambiata da codice)
- [x] Fedem che cerca il giocatore di persona (richiesta avviata da codice), 5 hash venduti a $380
- [x] Dude: 7 unità vendute in visita e 11 a un appuntamento, contate; il resto con `DebugDealerKey`. Con un appuntamento aperto l'offerta aspetta; assunto bussando a casa sua alle 2 di notte
- [x] hash venduto da Dude: 7 pezzi a $760, cioè $108 l'uno contro $94 senza il 15%
- [x] venditrice colpita (resta al banco) e spaventata (scappa, rientra, il giorno dopo è al banco); venditore steso, tornato il giorno dopo
- [x] senza la mod: caricata, salvata e ricaricata con la mod. Si perde tutto ciò che è della mod; il resto della partita è intatto

## 12. Prove rimaste, da fare alla fine

Deciso il 28 dicembre 2026: si eseguono in Fase I, sulla versione finale. Le prove di funzioni che la seconda parte riscrive sono indicate con la forma nuova.

**In gioco, un giocatore, sulla versione del gioco di quel momento**
- [x] 30 minuti di gioco senza eccezioni della mod
- [x] moduli spenti uno alla volta e tutti insieme, con salvataggio e ricaricamento
- [x] adozione dei gatti, fuga e ritrovamento
- [x] video poker: una mano intera, uscita a metà mano, acquisto del portatile in negozio
- [x] ricaricamento con una visita soltanto fissata; dormire durante una visita; più proprietà
- [x] consegna a tutti i clienti dalla finestra del gioco (in D chiamata da codice, per Blackmouth, GG e Dude) e prodotti diversi dalla marijuana
- [x] D: catena delle presentazioni fino in fondo giocando davvero; visita che si apre a 3 e si ferma sotto 2,5; cliente che chiede di persona a Grosseto; ordine di hash affidato a un dealer (bonus una volta sola)
- [x] E: comparsa naturale di trappole e cambi di numero in più giorni (in E chiamati con i comandi di prova); segnalazione di un cliente vero con il numero nuovo; consegna a un numero non in rubrica, controllando che poi il nome non compaia da nessuna parte
- [x] F: tre notti giocate davvero con cambio di merce; acquisto di arredi da Mobili del Corso; venditore colpito o spaventato che poi torna al banco
- [x] G1: perquisizione decisa da un agente da solo durante il giro; chiamata alla polizia fatta davvero da un passante; agente di Grosseto colpito o steso, che poi torna in servizio; ore di gioco con i giri che si alternano; `TownOfficers` a 0, 1 e 2
- [x] G2: retata vera nata da una trappola nella casa di Grosseto; giocatore o auto del giocatore che blocca a lungo la volante durante la retata (limite di 120 secondi); volante e agente alla guida colpiti; `TownCars` a 1
- [x] H: requisiti raggiunti giocando davvero, senza il comando di prova; tasto `DebugDealerKey` (il comando è stato chiamato solo da codice); vendita a Dude in una visita a casa (il conteggio è coperto solo da un test unitario); più giorni con Dude al lavoro e molti clienti, controllando le consegne mancate; Dude colpito o derubato; assunzione mentre è in casa o ha un appuntamento
- [x] relazione −0,3 dopo la segnalazione di un cliente vero
- [ ] "Torna dopo": in Fase I ha ignorato 5 clic su 6 in una partita, subito dopo che si era aperta la Game Bar di Windows, poi 8 su 8 riusciti con il registro dei clic acceso. Causa probabile la Game Bar, non dimostrata; Esc chiude sempre
- [x] retata con meno di tre agenti disponibili in tutto
- [x] hash: imballaggio di barattoli e mattoni alla stazione (provata solo la bustina), vendita tramite dealer, sequestro durante una perquisizione
- [x] scarti: salvataggio e ricaricamento con scarti sullo scaffale (provati in inventario)
- [x] stazioni: acquisto in negozio e rimozione con ripresa dell'oggetto; shift+clic per spostare gli oggetti; botanico senza destinazione, con le sole provviste, o con contenitore pieno
- [x] pressa automatica: acquisto al Sottobanco con il grado giusto e rifiuto con uno più basso, coda piena (8), rimozione con ripresa dell'oggetto
- [x] miscela di hash: minigioco della ciotola fino in fondo, stazione Mk2, seconda miscela sopra una miscela, chimico assunto

- [x] C2: fulmine sotto la pioggia, senza errori; pioggia vista da dentro la casa comprata. Luna di sangue non raggiungibile nel gioco attuale

**Senza la mod, su una copia**
- [x] caricamento della partita sulla versione del gioco di quel momento
- [x] **salvataggio** senza la mod e ritorno con la mod: si perdono appartamento e mobili, progressi con i clienti, Dude con merce e contanti, gatti, tipi di hashish e oggetti della mod. La mod riparte da capo, senza errori

**Da giudicare dall'utente**
- [ ] suoni del setaccio e della pressa; difficoltà del minigioco della pressa
- [ ] suoni: campanello, sirene, miagolio e fusa
- [ ] aspetto del portatile e pagamenti del poker
- [ ] mappa sul telefono con il controller

**Co-op, servono due PC e due account Steam** (passi in `PROVA-COOP.md`, da aggiornare con le funzioni nuove)
- [ ] scarti e hash: raccolta da client, hash creato con il client collegato (annuncio scritto in B2 e mai provato con due PC), ingresso dopo una creazione
- [ ] E: numeri, nomi in rubrica e conversazioni di riserva visti da chi non è host, anche entrando a partita iniziata
- [ ] F: venditori, scorte e chiusure visti da chi non è host; acquisto di chi non è host; ingresso a partita iniziata
- [ ] G1: agenti di Grosseto visti da chi non è host, anche entrando a partita iniziata; arresto di chi non è host e riapparizione alla stazione
- [ ] G2: volanti, lampeggianti e retata visti da chi non è host; arresto di chi non è host da una volante
- [ ] H: assunzione fatta da chi non è host; scambio dei due Dude, messaggi e contatti visti da entrambi; ingresso a partita iniziata con Dude assunto
- [ ] pressa automatica usata da due giocatori, miscela di hash fatta da chi non è host
- [ ] riconoscimento tra giocatori, clienti, trappole, retate, gatti, casa, mappa e segnaposti

## 13. Richieste del 29 dicembre 2026 (0.26.0), approvate il 30 dicembre 2026

- **Ritratti** (`Game/PhotoStudio.cs`): i clienti di Grosseto sono fotografati con il loro modello, nello stile di quelli del gioco.
- **Insegne** (`Core/Map/RealShops.cs`): 29 nomi di negozi veri dentro le mura, da OpenStreetMap, ognuno vicino al suo posto. Niente loghi e niente grandi catene. "Mobili del Corso" e "Il Sottobanco" restano inventati: nessun negozio di mobili vero trovato in centro.
- **Sottobanco**: oltre alla merce che ruota, tutto quello che vendono Oscar e Stan, con i lucchetti di grado del gioco e +25%. Il Talpa assume dipendenti (`Game/Recruiter.cs`) con la conversazione e i prezzi di Manny.
- **Strade** (`Core/Map/WideStreets.cs`): da circa 3,2 a circa 6,2 metri tra i muri, 7,4 le principali. Arretrano le facciate, al massimo di 2,4 metri; restano stretti solo i vicoli attorno al Duomo e ai monumenti.
- **Proprietà** (`Core/Map/Estate.cs`, `Core/Map/Shed.cs`, `Game/EstateProperty.cs`): laboratorio $25.000, officina $45.000, capannone $80.000, oltre all'appartamento. I codici e gli identificativi in `Estate.cs` finiscono nei salvataggi: non vanno mai cambiati.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] ritratti nei Contatti; insegne; strade di giorno; 67 luoghi su 67 raggiungibili a piedi
- [x] merce del Sottobanco e lucchetti di grado; assunzione dal Talpa fino in fondo
- [x] capannone comprato alla porta; laboratorio e officina con il comando del gioco
- [x] dipendenti dei quattro tipi ai loro posti; un manovale scarica il furgone sullo scaffale (armadietto, paga e percorso assegnati da codice)
- [x] ordine dall'app Deliveries verso il capannone; furgoni alle banchine di capannone e officina
- [x] salvataggio e ricaricamento con proprietà, mobili, dipendenti e furgoni
- [x] retata in auto e visita di un cliente al capannone; segnaposto sulla mappa del telefono
- [x] **senza la mod**: la partita con tutto questo si carica
- [ ] botanico, chimico e addetto alle pulizie al lavoro a Grosseto; assegnazioni con il blocco appunti
- [ ] salvataggio senza la mod con dipendenti e consegne a Grosseto
- [ ] co-op: `PROVA-COOP.md`, passi 41-44

Difetti corretti durante le prove: assumere in una nostra proprietà chiudeva la partita (il gioco manda in rete la proprietà come oggetto di rete, che le nostre non hanno); dipendenti fermi (usano un tipo di navigazione loro); saracinesca attraversata da chiusa; recinti dei giardini in mezzo alle strade allargate; spigolo di una casa sul camminamento delle mura vicino a Porta Vecchia.

## 14. Insegne vere, richiesta del 30 dicembre 2026 (0.27.0), approvata il 30 dicembre 2026

- **Nomi**: tolte tutte le insegne con la sola categoria (BAR, PANIFICIO, ...). `tools/Ads/signs.js` è l'unico elenco: 192 negozi veri, 128 del centro con la loro via e 64 del resto della città. `node tools/signs.mjs` ne scrive `Core/Map/Signs.cs`, `tools/Ads/render.ps1` ridisegna il foglio. Fonti: OpenStreetMap, PagineGialle, PagineBianche, Grosseto Notizie (2018), Il Tirreno e altri giornali locali. Niente grandi catene.
- **Dove** (`Core/Map/RealShops.cs`): ogni nome una volta sola. Prima chi ha una posizione vera, poi gli altri nella loro via, infine quelli di fuori dove c'è posto. Chi resta senza nome non ha insegna: saracinesca abbassata o vetrina vuota.
- **Aspetto**: 34 caratteri e 9 stili (legno, neon, box luminoso, oro, rilievo, ovale...). Le vetrine prendono il colore dell'insegna. Neon e box si accendono di sera.
- **Mobili del Corso** ora è "Il Rigattiere", nome di un negozio vero di Grosseto. Il Sottobanco resta inventato: è il mercato nero.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] insegne di giorno in Corso Carducci, Via San Martino e Piazza Dante; neon e box luminosi di sera; banco del Rigattiere
- [x] 67 luoghi su 67 raggiungibili a piedi
- [x] fluidità (misurata con la 0.27.1): in Corso Carducci 14-15 ms a fotogramma con la città, 12 ms senza
- [ ] co-op

## 15. Muri mancanti e sfarfallii, richiesta del 30 dicembre 2026 (0.27.1), approvata il 30 dicembre 2026

Cercati con due programmi sulla geometria di tutta la città: uno guarda da circa 1.700 punti e segnala dove si vede il retro di una faccia (cioè un muro che manca), l'altro trova colori diversi alla stessa profondità. Poi confermati in gioco.

- **Muri mancanti**: un tratto esterno delle mura presso la Fortezza (nella mappa la linea girava due volte attorno al bastione, `Outline.Untied`); la testata delle mura a Porta Nuova; il lato interno dei parapetti sopra le porte e della cinta della Fortezza (`Facade.Slab`); gli spigoli dei parapetti; una falda di tetto che usciva dalle altre.
- **Superfici alla stessa profondità**: da circa 2.800 a circa 20 metri quadri, in pezzi minuscoli o nascosti. Zoccolo contro vetrine e saracinesche, sentieri contro asfalto, gronde di case vicine.
- **Ombre e luci**: le ombre vicine si spengono un po' più lontano di dove si accendono; quelle degli alberi alle spalle arrivano a 40 metri; i lampioni sfumano invece di accendersi di colpo; le lampade delle proprietà attraversavano i muri e sono accese solo se si è dentro o la porta è aperta.
- **Capannone**: i pilastri stanno tra le finestre, non davanti.

`GlitchTests.cs` ripete le due ricerche a ogni prova. Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] mura da fuori e da sopra, tre porte, Bastione della Rimembranza, Corso Carducci a piedi, capannone e officina, giorno e notte
- [x] 67 luoghi su 67 raggiungibili a piedi
- Resta: a porta aperta la lampada di una proprietà può ancora schiarire il davanzale da fuori (il gioco non dà ombre a queste lampade)

## 16. Coprifuoco, fornitore, riciclaggio, richiesta del 30 dicembre 2026

Ogni parte ha codice, test, prova in gioco, commit e poi la tua conferma. Banda rivale, graffiti, negozi di servizio e missioni introduttive restano dopo, quando avrò i tuoi dettagli.

Dal codice della versione Mono gemella (0.4.9f5, copia locale fuori dal progetto, mai ridistribuita) risulta:
- **Coprifuoco**: il gioco lo attiva solo sopra una certa severità della polizia. I pannelli luminosi stanno in un elenco che il gioco scorre senza controllare se esistono ancora: il nostro va tolto prima di distruggerlo.
- **Nascondigli**: un solo elenco per tutto il gioco, e il fornitore sceglie a caso nella metà più vicina al giocatore. Senza correzione i fornitori di Hyland Point userebbero i nascondigli di Grosseto e viceversa.
- **Attività di copertura**: avviare un riciclaggio passa per la rete. Le nostre proprietà non hanno un oggetto di rete, quindi serve il nostro canale, come per acquisti e assunzioni.
- **Bancomat**: il limite di 10.000 $ a settimana è unico per tutti. Quello di Grosseto lo condivide: comodità, non soldi in più.

| Fase | Contenuto | Prova di fine fase |
|---|---|---|
| **J1** (0.28.0) | Guardie alle porte di notte, pannello del coprifuoco in Piazza Dante | Due porte sorvegliate e una libera, cambio di notte, arresto, coprifuoco spento |
| **J2** (0.29.0) | Fornitore maremmano a credito, nascondigli in città, debito da pagare in un nascondiglio suo | Ordine, ritiro, pagamento, ricaricamento; fornitori di Hyland Point invariati; partita senza mod |
| **J3** (0.30.0) | Bancomat in Piazza Dante, tre attività (bar, lavanderia, autolavaggio) con stazione di riciclaggio | Acquisto, riciclaggio durante il sonno, ricaricamento; limite settimanale comune; partita senza mod |

### 16.1 J1: coprifuoco, approvata il 30 dicembre 2026

- **Regole** (`Core/Police/CurfewPlan.cs`): due guardie per tre porte (Porta Vecchia, Porta Corsica, Porta Nuova), dalle 21:00 alle 5:00. Una porta resta libera e cambia ogni notte. A Porta Vecchia e Porta Corsica la guardia alterna il lato interno e quello esterno ogni 30 minuti.
- **Guardie** (`Game/TownOfficers.cs`): due agenti in più, con il posto di guardia del gioco. Se il coprifuoco non è attivo restano in stazione. `CurfewGuards` da 0 a 2.
- **Pannello** (`Game/CurfewBoards.cs`): copia di quelli del gioco, che ci scrive da solo gli avvisi.
- Le mura restano senza guardie: sono la via per chi vuole evitarle.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] due porte sorvegliate e una libera; la notte dopo cambiano
- [x] cambio di lato ogni 30 minuti a Porta Vecchia
- [x] arresto per violazione del coprifuoco a Porta Nuova, poi la guardia torna al posto
- [x] alba: guardie in stazione, pannello di nuovo su "CURFEW TONIGHT"
- [x] pannello: avviso, conto alla rovescia, scritta rossa a coprifuoco attivo
- [x] coprifuoco spento e riacceso; moduli Mappa e Polizia spenti e riaccesi durante il coprifuoco, nessun errore
- [ ] co-op: `PROVA-COOP.md`, passo 45

Difetto corretto durante le prove: la guardia di Porta Vecchia faceva quasi 300 metri a piedi e arrivava verso l'una. Ora, se nessun giocatore può vederla, compare al suo posto, come fa il gioco con i suoi agenti.

### 16.2 J2: fornitore e nascondigli, approvata il 30 dicembre 2026

- **Il Fattore** (`Game/FattoreNpc.cs`): un fornitore del gioco, creato con S1API. Ordini a credito, debito, promemoria, incontri e consegne sono quelli del gioco. Lo consigliano Horseman e Cinghio. Credito da 150 $ a 1.000 $, secondo la fiducia (`SupplierLeastCredit`, `SupplierMostCredit`). Le sue frasi sono nostre: quelle di riserva del gioco avevano segnaposto vuoti.
- **Merce** (`Core/Shops/FarmGoods.cs`): quattro semi di weed, tre terricci, tre concimi, ai prezzi e ai gradi del gioco.
- **Nascondigli** (`Core/Shops/DeadDrops.cs`, `Game/TownDrops.cs`): nove in città, più la cassetta rossa del Fattore sotto Porta Corsica. Sono copie di quelli del gioco, con 10 posti invece di 5, così l'ordine massimo ci sta tutto. Il Fattore usa solo questi, gli altri fornitori solo i loro, con la stessa regola di scelta del gioco.
- **Modulo spento**: nessuno lo consiglia e lui non prende ordini; quello che è già ordinato o dovuto resta.
- Gli incontri di persona avvengono a Hyland Point, nei quattro posti che il gioco usa per tutti i fornitori.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] i dieci punti visti uno per uno: all'aperto, su muri liberi, raggiungibili
- [x] ordine dal telefono, messaggio con il luogo, missione, ritiro a mano, missione completata
- [x] ordine massimo (100 sacchi, 1.000 $): entra in un nascondiglio
- [x] pagamento in contanti nella cassetta: debito a zero, il resto rimane nella cassetta, fiducia che sale
- [x] salvataggio e ricaricamento con merce da ritirare, ordine in corso e debito
- [x] incontro di persona e acquisto
- [x] ordine ad Albert Hoover: consegnato a Hyland Point; su 300 scelte a caso nessuna a Grosseto
- [x] modulo Fornitore spento durante un ordine; avvio con Mappa e Fornitore spenti, nessun errore
- [x] partita senza mod: si carica, senza Fattore e senza la sua missione
- [x] fiducia 5: consegna ordinata dall'app, furgone alla banchina del capannone con i 20 sacchi
- [ ] co-op: `PROVA-COOP.md`, passo 46

Difetti corretti durante le prove: le cassette non si vedevano, perché FishNet le credeva parte della mappa di Hyland Point; tre punti erano finiti dentro le proprietà in vendita (ora un test lo impedisce); nell'app delle consegne il Fattore aveva la faccia di Dan.

### 16.3 J3: attività di copertura e bancomat, approvata il 30 dicembre 2026

- **Attività** (`Core/Map/Shed.cs`, `Game/EstateProperty.cs`): lavanderia in Strada Vinzaglio (8.000 $, capienza 4.000), bar in Via Mazzini (15.000 $, 6.500), autolavaggio in Strada Colombo (30.000 $, 9.500). A Hyland Point vanno da 4.000 $ con capienza 2.000 a 80.000 $ con 18.000. Sono attività del gioco: stazione, durata, notifiche e agente immobiliare sono i suoi.
- **Riciclaggio**: la richiesta passa dal nostro canale, perché le nostre proprietà non hanno un oggetto di rete. Decide l'host; se rifiuta, i contanti tornano a chi li ha messi.
- **Stazione**: la mette l'host al primo caricamento, una per locale, e resta nel salvataggio.
- **Bancomat** (`Game/TownAtm.cs`): copia di uno del gioco, a sinistra della porta del palazzo in Piazza Dante. Il limite settimanale è quello comune.
- **Modulo spento** (`EnableBusiness`): niente cartelli né vendite, porte "Chiuso", bancomat nascosto. Quello che è già comprato continua a funzionare.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] i tre locali visti dalla strada e da dentro, con insegna, arredi e stazione
- [x] acquisto alla porta (lavanderia) e dall'agente immobiliare (bar), soldi scalati una volta
- [x] riciclaggio dalla schermata della stazione; importo oltre la capienza rifiutato e restituito
- [x] avanza dormendo come nella lavanderia di Hyland Point, e arriva sul conto una volta sola (2.059 $ + 500 $, più 700 $ in quella del gioco)
- [x] salvataggio e ricaricamento durante il riciclaggio: riprende da dove era, una sola stazione per locale
- [x] versamento al bancomat; il totale della settimana è lo stesso in un bancomat di Hyland Point
- [x] modulo spento in partita e già all'avvio, poi riacceso
- [x] partita senza mod
- [ ] co-op: `PROVA-COOP.md`, passi 47 e 48

Difetti corretti durante le prove: la stazione prendeva i contanti senza avviare nulla; il bancomat non si vedeva, perché il gioco lo credeva parte della mappa di Hyland Point; scritte dello schermo in parte nascoste; a modulo spento restavano il cartello di vendita e la luce del bancomat.

## 17. Banda rivale: i Maremmani, richiesta del 30 dicembre 2026

Scelte tue: nome, tregua con tributo o guerra, imboscate, furti, sconfitta finale con il capo. Il capo è Show Bib: pelle olivastra, occhiaie pesanti, rasta.

| Fase | Contenuto | Prova di fine fase |
|---|---|---|
| **K1** (0.31.0) | Messaggio e incontro con il capo, tributo o guerra, influenza, imboscate | Tregua e guerra complete, ricaricamento, modulo spento, partita senza mod |
| **K2** (0.32.0) | Uomini in giro di notte, loro spacciatore, furti dai nascondigli e a Dude | Furti e difesa, influenza, Hyland Point invariata |
| **K3** (0.34.0) | Missione finale a influenza zero, scontro con il capo, ricompensa, fine della banda | Missione completa e ripetibile dopo un fallimento, banda sparita dopo il ricaricamento |

Aggiunte alla K3, richiesta del 30 dicembre 2026: finita la missione si sbloccano i due gatti; i gatti non possono più morire, solo scappare; con i gatti in una proprietà ogni vendita, di qualunque tipo, vale il 15% in più.

Prima della K3, stessa data: minimappa, la più dettagliata possibile (0.33.0, sezione 18).

Dal codice del gioco: gli uomini del cartello stanno in una riserva comune di cinque, in rete e mai salvati. Li prendiamo in prestito e li restituiamo.

### 17.1 K1: capo, tributo, imboscate, approvata il 30 dicembre 2026

- **Regole** (`Core/Gang`): stato, scadenze, tributo secondo il grado, influenza con i numeri del gioco (100 per un'imboscata vinta, 75 per un cliente).
- **Capo** (`Game/BossNpc.cs`, `Game/Dreadlocks.cs`): si vede solo all'incontro, invincibile. Il gioco non ha i rasta: sono modellati dal codice.
- **Imboscate** (`Game/GangCrew.cs`): dieci vicoli, uomini che compaiono fuori vista, niente se c'è polizia entro 15 m o se sei ricercato. Armi del gioco, da fuoco solo dal terzo grado.
- **Cassetta** (`Game/TributeBox.cs`): in Piazza Innocenzo II. Il resto di una confezione più grande rimane dentro.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Scadenze e avanzamento sono stati accelerati con comandi di prova:
- [x] messaggio del capo, incontro di notte con due uomini, dialogo, sì e no detti di persona
- [x] tributo: quantità insufficiente ignorata, quantità giusta ritirata con il resto
- [x] ritardo, mancato pagamento, invito ignorato, "Non pago più" dal telefono
- [x] imboscate in due vicoli: aggressione, vittoria, influenza 1000, 900, 800; uomini restituiti alla riserva quando ci si allontana
- [x] nuovo cliente in guerra: -75
- [x] influenza e incontro sulla mappa del telefono
- [x] salvataggio e ricaricamento durante la guerra; modulo spento e riacceso
- [x] partita senza mod
- [ ] vittoria combattendo davvero: gli uomini sono stati messi KO con un comando
- [ ] armi da fuoco, e sconfitta del giocatore in un'imboscata
- [ ] messaggio dopo 60 vendite vere: il conteggio è stato riempito dal comando
- [ ] co-op: `PROVA-COOP.md`, passo 49

Difetti corretti durante le prove: rasta minuscoli e girati; il riquadro dell'influenza diceva "Benzies"; bollino da cliente e barra della relazione nella chat del capo; scritta della cassetta illeggibile; influenza fuori vista sulla mappa.

### 17.2 K2: ronde, spacciatore rivale, furti, approvata il 30 dicembre 2026

- **Ronde** (`Game/GangCrew.cs`): due uomini della riserva del cartello, tra le 21:00 e le 4:00. Vista 18 m, 8 m se sei accovacciato. Vinta: -50 e niente ronda fino alla notte dopo.
- **Il Buttero** (`Game/RivalNpc.cs`): sei angoli, uno per sera, dalle 17:00 all'1:00, merce scelta come fa il gioco per gli spacciatori del cartello. Battuto: -100 e via due giorni.
- **Furti** (`Game/GangThefts.cs`): solo cassette di Grosseto con almeno 2 oggetti e $200, ferme da sei ore; per Dude valgono le condizioni e l'esito del gioco.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Orari, scadenze e KO sono stati forzati con comandi di prova:
- [x] spacciatore all'angolo, vendite a clienti sbloccati e non, messaggio del capo, segnaposto
- [x] reagisce a un pugno vero; battuto: influenza, tasche apribili, via due giorni, vendita in corso interrotta
- [x] ronda: cammina, vede il giocatore, aggredisce; battuta -50; giocatore sconfitto, torna dopo tre ore
- [x] imboscata mentre la ronda è in giro
- [x] furto da una cassetta, cassetta del tributo e nascondigli di Hyland Point intatti
- [x] furto a Dude, con merce e contanti mancanti detti da lui
- [x] tregua: con tutto in scadenza non parte niente
- [x] salvataggio e ricaricamento in guerra, anche dopo aver battuto lo spacciatore; modulo spento e riacceso
- [x] partita senza mod
- [ ] vittorie combattendo davvero fino in fondo
- [ ] un furto che lascia Dude senza niente, e uno che respinge: visto solo il messaggio di furto parziale
- [ ] scadenze naturali, senza comandi, per più giorni di gioco
- [ ] co-op: `PROVA-COOP.md`, passo 50

Difetti corretti durante le prove: Il Buttero non reagiva ai pugni; Dude dava la colpa ai Benzies; i biglietti lasciati nelle cassette erano firmati dai Benzies, tolti; contanti rubati a Dude non contati.

### 17.3 K3: la notte di Show Bib (0.34.0), approvata il 30 dicembre 2026

- Con l'influenza a zero il capo scrive di giorno e aspetta al Cassero Senese dalle 21:00 alle 3:00 (`GangDesk`, stati `Showdown` e `Beaten`). Vale anche per i salvataggi che erano già a zero.
- `GangShowdown`: capo con 300 di vita, due uomini, altri tre a metà vita. Persa se per 8 secondi nessun giocatore in piedi è entro 60 m; si riprova la notte dopo.
- `GangQuest`: missione nel diario, mai scritta nel salvataggio del gioco.
- Premio: 500 XP, $500 in tasca al capo, $5.000 nella cassetta, i due gatti.
- Gatti: non muoiono e non vengono più dati via; quelli persi nei vecchi salvataggi si possono ritrovare.
- `Sales`: +15% con almeno un gatto in casa, in una proprietà posseduta. Due gatti non raddoppiano, un gatto che segue il giocatore non conta.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Influenza e colpi al capo dati con i comandi di prova:
- [x] messaggio, segno sulla minimappa, missione nel diario, saluto e scelta del capo
- [x] inizio parlando e inizio con un colpo; rinforzi a metà vita
- [x] sconfitta per morte (con «Load Last Save») e per fuga; ripetuta e vinta
- [x] banda e capo assenti dopo salvataggio e ricaricamento
- [x] premio nella cassetta, ritirato a mano; messaggio di congedo
- [x] gatti nascosti prima della vittoria, presenti dopo; adozione dalla finestra
- [x] +15% su cliente, dealer, visitatori e banco dei pegni, chiamando le funzioni del gioco; normale senza gatto in casa
- [x] modulo spento e riacceso, missione ricaricata a metà
- [x] la stessa partita caricata senza la mod
- [ ] vittoria combattendo davvero, con armi vere: la difficoltà è da giudicare
- [ ] vendita con il bonus fatta dalle finestre del gioco, dall'inizio alla fine
- [ ] soldi presi dalle tasche del capo
- [ ] co-op: `PROVA-COOP.md`, passo 52

Difetti corretti durante le prove: errore se il capo non aveva mai scritto prima; avviso del gioco sopra la minimappa, che ora si sposta sotto; avviso del 15% ripetuto a ogni caricamento.

## 18. Minimappa, richiesta del 30 dicembre 2026 (0.33.0), approvata il 30 dicembre 2026

- **Foto della città** (`Core/Map/AerialView.cs`): disegnata dalla mod a partire dalla stessa forma con cui costruisce Grosseto, 4096 x 4096, 11 cm per punto, con ombre. Si prepara in sottofondo all'avvio: nessuna immagine in più nel pacchetto.
- **Nomi** (`Core/Map/TownNames.cs`, `Core/Map/SmallMap.cs`): 368 scritte, scelte per importanza e senza sovrapporsi.
- **Riquadro** (`UI/CornerMap.cs`): dentro l'interfaccia del gioco. Un suo errore spegne solo la minimappa.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] tre ingrandimenti e spenta con il tasto N; gira con il giocatore, o nord in alto
- [x] nascosta con il telefono aperto e a Hyland Point
- [x] fermata, bancomat, stazione, volanti, proprietà, clienti, ronda e tributo nel punto giusto
- [x] di notte; modulo spento e riacceso; salvataggio e ricaricamento
- [x] tempo per fotogramma: 16-19 ms con e senza, nessuna differenza misurabile
- [ ] nome del bastione camminando sulle mura: provato solo dai test automatici
- [ ] schermi con proporzioni diverse da 16:9
- [ ] co-op: `PROVA-COOP.md`, passo 51

Difetto corretto prima delle prove: ombre lunghe e dritte attraverso i prati.

## 19. Graffiti, richiesta del 30 dicembre 2026

| Versione | Contenuto |
|---|---|
| **0.35.0** | Quindici muri da dipingere con bomboletta, schermata e colori del gioco. 50 XP al primo disegno su ogni muro. Vandalismo se un agente vede. Dal secondo muro della stessa notte la pattuglia cambia giro. Bombolette al Rigattiere. Muri liberi sulle mappe con la bomboletta |
| **0.36.0** | Scritte dei Maremmani: in guerra, ogni 24-48 ore di gioco uno dei loro scrive di notte su un muro e si può fermare. Firma «SB», cinghiale stilizzato, «MAREMMA». Allontanano un poco i clienti della zona. Pulire dà 25 XP e -25 influenza, coprire -50. Battuto Show Bib non scrivono più; quel che resta vale solo XP |
| **0.37.0** | Murales su commissione: un negoziante o un cliente chiede un disegno su un muro preciso, con un colore dominante, entro due giorni. $150-600 secondo il grado. Autorizzato: la polizia non interviene. Si controllano solo colore e superficie coperta |

Fermo: muri di Hyland Point identici, Benzies fuori da Grosseto, nessun conto per l'obiettivo di Steam, partita caricabile senza la mod.

### 19.1 I muri (0.35.0), approvata il 30 dicembre 2026

- `Core/Graffiti/PaintWalls.cs`: elenco dei muri (chiave e numero non cambiano mai) e regola della pattuglia (`PaintWatch`, 20:00-4:00).
- `Game/TownWalls.cs`: copie dei muri del gioco, nella sua lista e nel suo salvataggio. Ci sono sempre, anche a modulo spento, così i disegni non si perdono.
- `Modules/GraffitiModule.cs`: accende i muri, segna quelli liberi, avvisa la pattuglia. Decide l'host.
- Il gioco non scrive nel salvataggio che un muro ha già dato il premio: corretto solo per i muri di Grosseto.
- Il negozio è Il Rigattiere: a Grosseto non c'è una ferramenta con un banco. Due bombolette al giorno, di nuovo piene la mattina.
- Sulla mappa del telefono basta avere la bomboletta con sé: aprendo il telefono la mano si svuota.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] disegno a mano su un muro: schermata, colori, bomboletta consumata, 50 XP
- [x] gli altri quattordici muri guardati da vicino, quasi tutti dipinti con i comandi di prova
- [x] pulizia (con il comando di prova) e muro di nuovo libero
- [x] segni sulla minimappa e sulla mappa del telefono
- [x] arresto per vandalismo con un agente alle spalle
- [x] due muri nella stessa notte: la pattuglia lascia il suo giro e arriva vicino al primo
- [x] Il Rigattiere: due bombolette, esaurite, di nuovo due dopo aver dormito
- [x] salvataggio e ricaricamento: disegni presenti, premio non ripetuto
- [x] modulo spento e riacceso; disegno su un muro di Hyland Point, elenco del gioco intatto
- [x] la stessa partita caricata senza la mod
- [ ] pattuglia seguita fino al secondo muro
- [x] pulizia a mano con il prodotto (provata con la 0.36.0)
- [ ] co-op: `PROVA-COOP.md`, passo 53

Difetto corretto durante le prove: dopo un ricaricamento ogni muro pagava di nuovo i 50 XP.

### 19.2 Le scritte dei Maremmani (0.36.0), approvata il 30 dicembre 2026

- `Core/Graffiti/Writings.cs`: i tre disegni, adattati a ogni muro; quanta vernice basta a coprire (due metri); quali clienti restano a casa (60 metri, 15% per scritta, al massimo 45%, stessa risposta per tutto il giorno).
- `Core/Gang/GangDesk.cs`: quando scrivono e quanta influenza perdono.
- `Game/GangWriter.cs`: un uomo della banda usa il lavoro che il gioco dà ai Benzies, con i nostri disegni. Se in città non c'è nessuno la scritta compare senza di lui. Alla fine riprende i disegni suoi.
- `Game/TownWalls.cs`: a Grosseto pulire o fermare l'uomo non tocca l'influenza dei Benzies; sulle scritte si può dipingere senza pulire.
- `Modules/GraffitiModule.cs`: l'host guarda le scritte: pulite, coperte o solo toccate (in quel caso tornano com'erano).
- Scelte non previste nella proposta: 50 XP e -50 influenza per chi ferma l'uomo; i muri già dipinti non si toccano; una scritta coperta vale come primo disegno sul muro (50 XP).

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] i tre disegni su sei muri; tutti i muri per misura nei test
- [x] di notte l'uomo arriva, scrive, Show Bib avvisa con il nome della via, l'uomo se ne va
- [x] un pugno lo ferma: -50 influenza, 50 XP
- [x] puntino con la bomboletta: la scritta torna com'era; croce grande: -50 influenza, 50 XP
- [x] pulizia a mano: -25 influenza, 25 XP
- [x] nessuno in città: scritta comparsa lo stesso
- [x] clienti che restano a casa in guerra, nessuno dopo la vittoria
- [x] dopo Show Bib: nessuna scritta nuova, pulire dà solo XP
- [x] segni sulla mappa del telefono; modulo spento e riacceso; salvataggio e ricaricamento
- [x] la stessa partita caricata senza la mod
- [ ] co-op: `PROVA-COOP.md`, passo 54

Difetto corretto durante le prove: un uomo riusato continuava a camminare verso la meta dell'incarico precedente mentre "scriveva".

### 19.3 Murales su commissione (0.37.0), approvata il 30 dicembre 2026

- `Core/Graffiti/Murals.cs`: una richiesta per volta, tempi, compenso, e la misura della vernice (`Coat`: quanto muro è coperto e quanto è del colore chiesto, contando solo la vernice che si vede).
- `Modules/MuralOrders.cs`: messaggi, risposte, controllo e pagamento, dentro il modulo Graffiti. Decide l'host; agli altri manda solo muro e colore.
- `Game/MuralSave.cs`: stato nel salvataggio. A modulo spento il tempo non scorre.
- `Game/TownWalls.cs`: il muro ordinato si può riprendere più volte e non è vandalismo.
- Scelte non previste nella proposta: si comincia solo dopo il primo muro dipinto; i clienti chiedono solo se si sono già presentati, gli altri sono «Numero sconosciuto» e saprebbero di trappola; un quarto di muro e metà colore; pagamento sul conto; il bonus del 15% dei gatti non vale, perché non è una vendita; nessuna penale se scade.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] Norma chiede, si accetta dal telefono, il muro compare sulla mappa con il colore
- [x] poca vernice, colore sbagliato, murale buono: tre risposte giuste, $200 sul conto, 50 XP del primo disegno
- [x] agente a quattro metri: nessun reato
- [x] rifiuto, richiesta senza risposta, tempo scaduto
- [x] scritta dei Maremmani sul muro ordinato: coperta e pagata con un disegno solo; la banda non prende un muro ordinato
- [x] tutti i muri già dipinti: la richiesta arriva lo stesso
- [x] salvataggio e ricaricamento con richiesta in sospeso, con i pulsanti; modulo spento e riacceso
- [x] la stessa partita caricata senza la mod
- [ ] un cliente che si è già presentato chiede un murale: visto solo con il filtro sui clienti non ancora attivo
- [ ] co-op: `PROVA-COOP.md`, passo 55

## 20. Negozi di servizi, richiesta del 30 dicembre 2026

Cinque negozi in due versioni: barbiere, vestiti e tatuatore (0.38.0), poi pegni e carrozzeria (0.39.0).

### 20.1 Barbiere, vestiti, tatuatore (0.38.0), approvata il 30 dicembre 2026

- `Core/Map/Stalls.cs`: tre banchi sotto insegne vere già in città; senza tenda, così l'insegna si legge.
- `Modules/ServicesModule.cs`: orari, dialoghi e segni; si spegne con `EnableServices`.
- `Modules/ShopCounter.cs`: la parte in comune con i negozi di Norma, Ivo e Il Talpa.
- `Game/LooksScreen.cs`: apre le schermate del gioco per capelli e tatuaggi. I vestiti usano una copia del negozio `thrifty_threads`.
- Differenze dalla proposta: il tatuatore è Asphalt Ink, negozio vero vicino a Porta Nuova, e non uno inventato in via Garibaldi; i vestiti sono al Centro Confezioni Poli, perché Negozi Poli è a 2,5 metri dal banco di Norma; il banco del barbiere è spostato di poco lungo il muro.
- Lo sfondo delle schermate di barbiere e tatuatore resta la stanza di Hyland Point: è quella del gioco.
- L'erba davanti ai banchi è calpestata.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] i tre commessi arrivano e se ne vanno agli orari giusti; cartello con l'orario quando è chiuso
- [x] taglio $30, tatuaggio $50, berretto $25 nel colore scelto: pagati dal conto; si torna al banco
- [x] anteprima e uscita senza comprare: nessuna spesa
- [x] salvataggio e ricaricamento: restano taglio, tatuaggio e berretto
- [x] modulo spento e riacceso
- [x] Norma, Ivo e Il Talpa come prima, compresa la richiesta di un dipendente (senza assumere)
- [x] la stessa partita caricata senza la mod
- [ ] barba e colore dei capelli: visti nel menu, non comprati
- [ ] co-op: `PROVA-COOP.md`, passo 56

### 20.2 Pegni e carrozzeria (0.39.0), approvata il 30 dicembre 2026

- `Core/Map/PaintShop.cs`: la tettoia fuori le mura, con banco, posto auto e neon accesi anche di giorno. `Core/Map/Stalls.cs`: il banco dei pegni in Strada Vinzaglio, alla porta dove le volanti passano ancora e lontano dalle imboscate.
- `Game/PawnDesk.cs`: la schermata del gioco parla solo con Mick; finché serve Oreste, battute, voce, facce, nome e rabbia vanno a lui. La variabile di Mick non viene toccata.
- `Game/PaintYard.cs`: la schermata di verniciatura del gioco con auto e inquadratura nel nostro piazzale; alla chiusura torna a Marco. L'auto si sposta come nel recupero di Marco.
- `Game/ServicesSave.cs`: ricorda il giorno della lite.
- Nomi e commessi sono inventati. Portare e riportare l'auto non era nella proposta: a Grosseto non arriva nessuna strada.
- Il gioco congela le auto lontane, e la fisica prende il salto di 3 km per velocità: prima di spostarla l'auto va svegliata, se no schizza via.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] senza auto Nedo lo dice; l'auto arriva ferma nel piazzale, si guida fuori e torna a Hyland Point
- [x] verniciatura $100 dal conto; anteprima e uscita senza comprare: nessuna spesa
- [x] salvataggio e ricaricamento: posizione e colore dell'auto restano
- [x] pegni: offerta, rilancio, accordo in contanti, uscita a metà con la merce restituita
- [x] rabbia: Oreste caccia, picchia o no a caso come Mick, poi torna al banco; il rifiuto resta dopo il ricaricamento
- [x] alle 18:00 la schermata aperta si chiude e la merce torna
- [x] Mick e Marco come prima, dopo aver usato i nostri
- [x] segni sulla mappa del telefono, anche di barbiere e vestiti; modulo spento e riacceso
- [x] la stessa partita caricata senza la mod, con l'auto a Grosseto
- [ ] auto con qualcuno a bordo: Nedo dovrebbe rifiutare
- [ ] il giorno dopo la lite Oreste dovrebbe servire di nuovo
- [ ] co-op: `PROVA-COOP.md`, passo 57

## 21. Coerenza grafica di banchi e interni (0.40.0), richiesta del 30 dicembre 2026, approvata il 31 dicembre 2026

Richiesta: gli oggetti sulle bancarelle e gli interni di appartamenti e capannoni, oggetti compresi, come a Hyland Point.

- `Core/Map/Model.cs`: catalogo degli oggetti presi dal gioco, con misure e verso. `MapMesh.Put` li posa.
- `Game/TownModels.cs`: li copia a partita aperta, forma e materiali, senza script. La mappa del gioco si legge una volta sola, insieme ad auto e panchine.
- `Core/Map/Paint.cs`, `Cover.cs`: otto materiali per interni con le tinte del gioco; i pavimenti seguono i muri della stanza (`MapMesh.Along`).
- `Core/Map/Stalls.cs`, `PaintShop.cs`, `Flat.cs`, `Shed.cs`: banchi e stanze rifatti. Le caselle per i mobili sono le stesse di prima, quindi i salvataggi non cambiano.
- Il banco del tatuatore era sospeso di 5 cm sulla strada: corretto.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] otto banchi, appartamento, laboratorio, officina, capannone, lavanderia, bar e autolavaggio guardati di giorno; bar e pegni anche di notte
- [x] nessun oggetto mancante nel log; caricamento della città come prima (3,6-3,9 secondi)
- [x] dialogo e schermata d'acquisto da Norma, senza comprare
- [x] fluidità nell'appartamento: 54, 63 e 63 fotogrammi al secondo con la città, 67, 71 e 76 senza; con la 0.39.0 erano 55 e 68
- [x] mobili già piazzati al loro posto in appartamento, officina e capannone; dipendenti in fila nel capannone
- [x] la stessa partita caricata senza la mod
- [ ] un punto non si raggiunge a piedi, il muro da dipingere di via Galilei, almeno per i personaggi del gioco: succedeva già con la 0.39.0. Corretto nella 0.57.0
- [ ] co-op

## 22. Funzioni dalla roadmap del gioco, richiesta del 31 dicembre 2026, ordine approvato il 31 dicembre 2026

Fonte: bacheca Trello "Schedule I Roadmap", letta il 31 dicembre 2026. Fuori dal piano, su richiesta: Linux/Steam Deck e le due espansioni della mappa. Restano 17 schede. Le schede hanno quasi solo il titolo: i dettagli qui sotto sono proposte nostre, non quello che faranno gli autori.

[A] = visto nel codice del gioco 0.4.9f5, [D] = documentato da S1API 3.3.0, [N] = nome trovato nei file del gioco, modello ancora da guardare, [?] = da provare per primo.

### 22.1 Giudizio

| Scheda | Giudizio | Base | A Grosseto |
|---|---|---|---|
| Property customisation/renovation | **Fattibile** | Materiali per interni della 0.40.0, stanze disegnate da noi | Pareti, pavimenti e luci a scelta nelle quattro proprietà |
| Plastic surgeon | **Fattibile** | Stesse schermate di barbiere e tatuatore, divise in categorie [A] | Studio con lineamenti e occhi |
| Property heat and raids | **Fattibile** | Retate, sirene e sequestri sono già nostri | Un livello di attenzione per ogni proprietà |
| More police abilities | **Fattibile in parte** | Agenti nostri; taser e manganello già nel gioco [A] | Posti di controllo alle porte, rinforzi, appostamenti |
| Police expansion | **Fattibile in parte** | Otto agenti e due volanti già nostri | Agente in borghese; non aumentano gli agenti di Hyland Point |
| MDMA | **Fattibile, rischio medio** | Come l'hashish: `ProductKindBuilder` [D]. Il tipo esiste nell'elenco del gioco, ma senza mappa degli effetti, quindi non si mescola [A] | Pasticche, con pressa e minigioco |
| Heroin | **Fattibile, rischio medio** | Come sopra: tipo presente, resto assente [A] | Dopo l'MDMA, sulla stessa base |
| Backpacks, duffel bags, fannypacks | **Fattibile, rischio medio** | La barra è fissa a 8 caselle [A]: la borsa sarà un contenitore da aprire, non caselle in più | Marsupio, zaino, borsone |
| Vacuum cleaner | **Fattibile** | Raccoglirifiuti del gioco [A] | Aspira i rifiuti davanti a sé |
| Fishing | **Fattibile, rischio medio** | Nel gioco non c'è nulla [A]; Grosseto non ha acqua | Un tratto di fossato ai piedi delle mura |
| Offshore sales | **Fattibile** | Messaggi, casse e pagamenti già usati da fornitore e nascondigli | Carichi all'ingrosso per il porto, pagati giorni dopo |
| Hireable drivers | **Fattibile in forma ridotta** | I tipi di dipendente sono un elenco chiuso di quattro [A]; le auto seguono già tracciati nostri | Un autista nostro con furgone, non un dipendente del gioco |
| Environmental destruction | **Fattibile in parte** | Oggetti fisici e danni esistono [A]; idrante e foro di proiettile [N] | Vedi 22.3 |
| Machine pistol | **Fattibile, rischio medio-alto** | Caricatore, cadenza e dispersione sono campi dell'arma [A]; il fuoco a raffica no [?] | Venduta al Sottobanco |
| Product manager search/filter/sort | **Fattibile, ma non è Grosseto** | L'app crea le voci in un punto solo [A] | Cambia il telefono in tutta la partita: serve il tuo sì |
| Skateboarding improvements | **Rischio alto** | Fisica scritta a mano, 924 righe [A]; nessuna base per i grind | Al massimo grind su pochi bordi segnati; comandi e telecamera no |
| Visual upgrade | **Non pianificabile** | In lavorazione, contenuto non descritto | I materiali sono copiati a partita aperta: quelli nuovi dovrebbero arrivare da soli |

### 22.2 Regole per tutte

- **Prima il gioco (regola generale del progetto, dal 31 dicembre 2026):** prima di progettare una funzione si guarda come il gioco fa la stessa cosa e si usa quella: appuntamenti, consegna, dialoghi, perquisizioni, chiamate alla polizia, numeri. Logica e schermate nostre solo dove il gioco non ne ha, e allora nello stile della sua schermata più vicina. Per ogni versione qui si scrive che cosa è del gioco, che cosa è nostro e perché.
- **Grafica:** prima il modello o il materiale del gioco, copiato a partita aperta; si disegna solo ciò che manca, a tinte piatte e pochi poligoni come il resto (`STYLE.md`). Schermate: copie di quelle del gioco. Nessun file estratto nella repo o nel pacchetto.
- **Prima di disegnare** si cerca nella mappa un modello adatto. Dai nomi non risultano zaini, borsoni, pesci né mitragliette: probabilmente questi saranno nostri. "Vacuum" esiste [N], forse la colonnina dell'autolavaggio.
- **Solo Grosseto:** negozi, macchine e regole stanno qui. Gli oggetti comprati si possono usare anche a Hyland Point, come già l'hashish.
- **Doppioni:** ogni funzione è un modulo che si spegne. Quando il gioco avrà la sua, spegniamo la nostra e decidiamo che cosa tenere.
- **Salvataggi:** la partita si carica anche senza la mod. Merce nelle borse, prodotti nuovi e scelte di arredo si perdono se si salva senza.
- **Droghe:** ingredienti e passaggi di fantasia, come nel gioco; nessun procedimento reale.
- Numeri in configurazione, testi it/en, in co-op decide l'host, test per la logica. I numeri qui sotto sono punti di partenza.

### 22.3 Versioni

| Versione | Contenuto | Grafica | Prova da fare per prima |
|---|---|---|---|
| **0.41.0** L1 | **Ristrutturazione.** Nelle quattro proprietà un catalogo di pareti, pavimenti e luci, $200-2.000 a stanza; si vede subito, si paga dal conto | Solo tinte e materiali già in `Paint.Indoors` | Cambiare una stanza senza ricostruire la città |
| **0.42.0** L2 | **Chirurgo.** Studio in centro, 9:00-17:00, circa $1.000 a intervento | Banco e interni come gli altri negozi; schermata del barbiere | Quali lineamenti il gioco salva davvero |
| **0.43.0** M1 | **Attenzione.** Da 0 a 100 per proprietà: sale con visite, clienti notturni, spari e agenti che vedono; scende ogni giorno. Sotto 40 niente, da 40 appostamenti, da 70 retata possibile. Si vede sul portatile | Pagina nuova con lo stile del portatile | Simulazione: non più di una retata a settimana in tutto, comprese le trappole |
| **0.44.0** M2 | **Clienti a casa** come appuntamenti del gioco. **Polizia.** Posto di controllo a una porta, che cambia ogni giorno; rinforzi via radio; un agente in borghese che compra per incastrarti, riconoscibile da un indizio | Coni e barriere del gioco; abiti del gioco | Perquisizione al posto di controllo senza bloccare i nostri clienti |
| **0.45.0** N1 | **MDMA.** Base dal Sottobanco, pressa per pasticche con minigioco, colore e stampo a scelta, clienti con gusto proprio | Pressa sulla linea di quelle dell'hashish; pasticca del gioco, se adatta [N] | Prodotto creato, imballato, venduto e ricaricato |
| **0.46.0** N2 | **Eroina.** Prezzo alto, dipendenza alta, multa massima, più attenzione sulla proprietà; pochi clienti la vogliono | Stazione e bustine sulla base delle precedenti | Miscela e sequestro |
| **0.47.0** O1 | **Borse e aspirapolvere.** Marsupio 2 caselle, zaino 4, borsone 6; una sola alla volta. Gli agenti ci guardano dentro | Modelli nostri a tinte piatte, visibili addosso | Contenuto salvato, e perquisizione che lo trova |
| **0.48.0** O2 | **Mitraglietta.** 25 colpi, poca precisione, molto rumore | Modello nostro; mani e animazioni della pistola del gioco | Raffica con il codice dell'arma del gioco; se non regge, si scarta |
| ~~P~~ | **Pesca: scartata** su richiesta dell'utente, 31 dicembre 2026 | | |
| **0.49.0** S1 | **Porte, proprietà e scala degli interni.** Vedi 23.1 | Rubinetto, interruttori e cassonetto del gioco | Rubinetto del gioco copiato in una proprietà nostra e usato da un botanico |
| **0.50.0** S2 | **Eroina dai papaveri**, con la Speziala. Vedi 23.2 | Pianta nostra sugli stadi di quella della coca | Una pianta nuova seminata, salvata e ricaricata |
| **0.51.0** S3 | **Tutorial delle sostanze.** Vedi 23.3 | Missioni e diario del gioco | Una missione guidata che avanza e si salva |
| **0.52.0** Q | **Ambiente.** Fori di proiettile, panchine, bidoni e sedie che si spostano, idranti che si rompono con lo spruzzo, vetrine che si frantumano. Tutto torna a posto il giorno dopo. È vandalismo se un agente vede | Idrante e foro del gioco [N]; schegge nostre | Fluidità, e città ancora percorribile dai personaggi |
| **0.53.0** R1 | **Vendite all'estero.** Un contatto al porto chiede 40-200 pezzi: si consegna in cassa, paga dopo 2-4 giorni il 70-85% del valore, con il rischio che il carico sia sequestrato | Casse e pallet del gioco | Conti: non deve rendere più dei clienti |
| **0.54.0** R2 | **Autista.** $200 al giorno: porta merce fra le tue proprietà di Grosseto e quelle di Hyland Point, e i carichi al porto. Il furgone si vede a Grosseto; il resto del viaggio è simulato, perché non c'è una strada | Furgone del gioco | Merce mai persa né raddoppiata, anche salvando a metà viaggio |

Parti che restano fuori dalla scheda "ambiente": semafori e cabine, che a Grosseto non ci sono; lampioni e recinzioni abbattibili, perché fanno parte dei blocchi unici della città. Si rivedono solo se la 0.52.0 va bene.

In coda, solo se li vuoi:
- **(senza numero)** ricerca, filtri e ordine nell'app Prodotti: utile, ma vale anche a Hyland Point.
- **Grind** su pochi bordi in centro: esperimento breve, con diritto di scartarlo.

### 22.4 Ordine e rischi

- L viene prima perché usa cose appena fatte. M prima delle droghe nuove, così l'eroina ha già le sue conseguenze. R2 dopo R1, perché l'autista serve i carichi.
- I rischi maggiori sono raffica, autista e acqua: ognuno comincia con un esperimento piccolo. Se fallisce si riduce o si scarta, e lo scrivo qui.
- Aggiornamenti del gioco: il codice va ricontrollato a ogni versione, e la bacheca riletta prima di ogni fase.
- Ogni versione: codice, test, prova in gioco e senza la mod, documenti, pacchetto, commit, poi la tua conferma.

**Scelte proposte, da confermare:**
1. Ordine delle versioni come in tabella.
2. Le borse si aprono come un contenitore; non aggiungono caselle alla barra.
3. Autista e agente in borghese sono personaggi nostri, non dipendenti o agenti di Hyland Point.
4. App Prodotti e skateboard restano fuori finché non dici di sì. Il negozio di skate è stato chiesto il 1 gennaio 2027: versione 0.56.0.

### 22.5 Versione 0.41.0, Ristrutturazione (L1): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- `Core/Homes/Rooms.cs`: cinque stanze (due nell'appartamento), otto pareti, sette pavimenti, tre luci, prezzi e regole d'acquisto. Anche tornare all'aspetto di partenza si paga.
- `MapMesh.Mark`: ogni parete, pavimento e zoccolo ha un segno, così `TownWorld.Paint` cambia solo il materiale di quel pezzo, senza ricostruire la città.
- `UI/RenovationScreen.cs`: pezzi della schermata del barbiere del gioco, copiati a partita aperta. `Game/RoomsSave.cs`: scelte salvate.
- Modulo `EnableRenovation`: spento, il campionario non c'è e le stanze già pagate restano come sono.
- Corretto un difetto di prima: negli angoli dell'appartamento il sole passava dal soffitto e disegnava una riga di luce.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] anteprima subito, e la stanza torna com'era se non si compra
- [x] acquisti in camera, laboratorio e officina; soldi scalati dal conto; se non bastano, prezzo rosso e tasto spento
- [x] salvataggio e ricaricamento: le stanze restano come pagate
- [x] fluidità nell'appartamento: 60 fotogrammi al secondo con la città, 67 senza
- [x] modulo spento, e la stessa partita caricata senza la mod
- [x] tutte le finiture guardate almeno in una stanza; luce soffusa comprata nel capannone
- [ ] co-op

### 22.6 Versione 0.42.0, Chirurgo (L2): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- Risposta alla domanda di partenza: il gioco salva tutti i lineamenti (`PlayerAppearance`, in `Appearance.json`), quindi il viso resta anche senza la mod.
- `Core/Looks/Surgery.cs`: 28 interventi in cinque gruppi, solo visi e limiti presenti nel gioco. Niente colore della pelle, sesso e colore degli occhi.
- `UI/CatalogueScreen.cs`: la schermata copiata dal barbiere, ora comune a ristrutturazione e chirurgo. `UI/SurgeryScreen.cs` usa la figura e la stanza dei negozi del gioco.
- Banco in Via Manin, aggiunto per ultimo: nessuna casa di cliente e nessun altro negozio si sposta. Il dottor Ferri e lo Studio Narciso sono inventati.
- Paga e cambia aspetto chi si opera, dal suo PC, come nel barbiere del gioco.
- Modulo `EnableSurgeon`. È l'ultimo posto libero in `ModuleId`: va allargato nella 0.43.0.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] anteprima in tutti e cinque i gruppi; senza pagare si resta come prima
- [x] acquisti di bocca, palpebre e corporatura; doppio clic pagato una volta sola; se i soldi non bastano, prezzo rosso
- [x] salvataggio e ricaricamento; `SurgeryPercent` a 50
- [x] fuori orario il dottore non c'è e il banco dice quando apre
- [x] barbiere del gioco aperto dopo il chirurgo; ristrutturazione riprovata con anteprima e due acquisti
- [x] modulo spento, e la stessa partita caricata senza la mod
- [x] davanti al banco 53 fotogrammi al secondo
- [ ] senza la mod il viso è stato controllato nel salvataggio, non guardato sul personaggio
- [ ] co-op

### 22.7 Versione 0.43.0, Attenzione (M1): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- `Core/Police/Attention.cs`: punti, discesa, soglie 40 e 70, turni degli agenti, decisione della retata una volta al giorno. Nella simulazione, mai due retate in 7 giorni, trappole comprese.
- `Core/Map/Lookouts.cs`: un posto di guardia davanti a ogni proprietà, fuori dalla strada dei furgoni.
- `ModuleId` ora è a 32 bit: c'è posto per altri moduli.
- Portatile, richiesto durante la versione: desktop con icone, finestre e video poker rifatti con caratteri, colori e carte del gioco; Blackjack, Ride the Bus e Slot Machine con le regole del casinò (`Core/Casino`); app del telefono; sfondi; modello di scrivania e computer composto con pezzi del gioco.
- App del telefono (`Game/PhoneApps.cs`): il telefono si apre davvero e la sua app viene spostata nella finestra del portatile, poi torna al suo posto. Nessuna copia.
- Immagini e caratteri si prendono dalla memoria del gioco: nessuno è nel pacchetto.
- La slot rende circa il 132%, come quella del gioco: scelta di coerenza, da rivedere se sbilancia.
- Difetto trovato e corretto: con il giocatore davanti alla porta, l'agente non arrivava mai prima della fine del turno. Ora arriva da dietro un angolo vicino.
- Il resoconto della retata ha lo stesso stile delle altre finestre.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] vendite di giorno (+4), di sera e sotto gli occhi dell'agente (+10); spari, inseguimenti e arresto
- [x] avvisi a 40 e 70, agente davanti alla porta, retata con le cause nel resoconto, livello a 20 dopo
- [x] nessuna seconda retata subito dopo la prima
- [x] salvataggio e ricaricamento dei livelli; pagina con i segnali
- [x] quattro giochi, con vincite a slot, blackjack e primo giro di Ride the Bus; chiusura a metà mano
- [x] sette app del telefono, controfferta compresa; Esc, X e Tab; poi il telefono normale
- [x] sfondo scelto, ritrovato dopo il riavvio; portatile appoggiato, usato con E
- [x] modulo spento, e la stessa partita caricata senza la mod
- [ ] vincita al video poker e giro completo di Ride the Bus: solo nei test automatici
- [ ] app aggiunte da altre mod
- [ ] co-op

### 22.8 Versione 0.44.0, Clienti a casa e Polizia (M2): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

**Clienti a casa.** Erano una nostra copia di qualcosa che il gioco ha già. Ora:
- del gioco: messaggio, Deal / Counter-offer / No, fascia oraria, diario, bussola, saluto, finestra di consegna, pagamento, relazione, scadenza
- nostro: chi viene, a quale porta (`Game/HomeDoors.cs`, `Game/HomeDeals.cs`), le frasi di ogni cliente, i limiti giornalieri
- tolti: `VisitDesk`, `SaleDesk`, `HandoverPlan`, `DoorSaleScreen`, `HomeVisitor`, i loro messaggi di rete e `ClientsWaitPercent`
- il numero sconosciuto della polizia usa lo stesso messaggio con offerta
- l'attenzione scende di 5 al giorno invece di 8, perché le visite sono distribuite in modo diverso. Simulazione: circa 9 visite e 27 appuntamenti in città a settimana, mai più di una retata a settimana

**Polizia.**
- Posto di controllo: `Core/Police/Checkpoints.cs` sceglie la porta e posa barriere e coni senza chiudere il passaggio; `Game/CheckpointDuty.cs`. Perquisizione e controllo dell'auto sono del gioco.
- Radio: `Core/Police/RadioCall.cs`, `Game/PoliceRadio.cs`. Il gesto è quello con cui gli abitanti chiamano la polizia.
- Sconosciuti: `Core/Sting/Strangers.cs`, `Game/StrangerNpc.cs`, `Modules/UndercoverModule.cs`. L'indizio è la cintura della polizia del gioco.

Difetti trovati e corretti:
- Chi guida, per il gioco, resta nel punto in cui è salito: le auto passavano senza controllo, e anche mappe, attenzione e agenti guardavano il posto sbagliato. Ora si usa `GameApi.PositionOf`.
- A Porta Vecchia una barriera entrava nel muro inclinato: il controllo guardava punti troppo distanti. Più fitto, anche nel test.
- Se la visita di uno sconosciuto finiva mentre gli parlavi, «Vendi» non faceva nulla. Ora risponde che deve andare.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] richiesta, controfferta, rifiuto, fascia oraria, cliente alla porta, consegna, pagamento; appuntamento scaduto
- [x] due appuntamenti a casa ritrovati dopo salvataggio e ricaricamento
- [x] numero sconosciuto onesto; trappola con retata e resoconto
- [x] posto di controllo alle tre porte, via la sera; perquisizione pulita e con merce; auto vuota e con merce; abitanti che passano
- [x] chiamata radio riuscita, con due agenti in più, e interrotta
- [x] sconosciuto onesto; agente in borghese, con chiamata riuscita e interrotta
- [x] moduli Clienti e Polizia spenti; la stessa partita, con un appuntamento a casa aperto, caricata senza la mod
- [ ] salvataggi delle versioni più vecchie, oltre allo slot di prova
- [ ] co-op

### 22.9 Versione 0.45.0, MDMA (N1): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- Del gioco: tipo di prodotto MDMA, sezione nell'app Prodotti, effetti e loro prezzo, bustine, barattoli e mattoni, stazione di imballaggio, ordini, consegna, dipendenza, reato di droga pesante, sequestro.
- Nostro: base (`Game/PillBase.cs`), pressa con minigioco (`Core/Pills/PillGame.cs`, `Game/PillTask.cs`, `UI/PillJob.cs`), 36 aspetti (`Core/Pills/PillLook.cs`, `Game/PillModels.cs`), prodotti (`Game/PillProducts.cs`), gusti di sei clienti (`Core/Clients/PillTaste.cs`, `Data/clients.json`), `Modules/PillsModule.cs`.
- Finestra e lavoro delle macchine sono ora in comune con l'hashish (`UI/StationJob.cs`). Il mouse si legge dagli ingressi del gioco.
- La base si vende solo al Sottobanco, non dal Fattore. Passaggi e ingredienti di fantasia.
- Un colore, uno stampo e un ingrediente fanno un prodotto: `grossetomod:mdma/<colore>-<stampo>[-ingrediente]`. Niente miscelazione: il gioco non ha una mappa per l'MDMA.

Difetti trovati e corretti:
- Il caricamento durava fino a 90 secondi: S1API disegnava l'icona di ogni pasticca possibile. Ora si registrano solo quelle esistenti.
- Dopo un ricaricamento tutte le pasticche sembravano stelle rosa: i prodotti salvati nascono per un'altra strada di S1API.
- I clienti di Hyland Point non hanno un'opinione sull'MDMA: cambiarla dava un errore del gioco che chiudeva la connessione, anche in giocatore singolo. **Vale anche per l'eroina (N2).**
- La nostra domanda a un cliente prendeva il tasto 1 a quelle del gioco: ora sta in fondo.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] acquisto della base al Sottobanco e della pressa dal Rigattiere; base e pasticche sequestrate dalla polizia
- [x] minigioco perfetto e sbagliato, con e senza ingrediente; uscita a metà senza perdere la base
- [x] prodotto creato, in mano, usato, imballato in bustina, barattolo e mattone; rifiutato dalla stazione di miscelazione
- [x] su 200 ordini a testa: B8 e Gyallus circa metà pasticche, Fedem nessuna; B8 paga di più la sua «Fulmine blu»
- [x] consegna vera a B8 e a un cliente di Hyland Point; domanda sulla pasticca preferita
- [x] aspetto, vendita e macchine ritrovati dopo salvataggio e ricaricamento, anche due volte nella stessa sessione
- [x] setaccio e pressa manuale dell'hashish, dopo la parte in comune
- [x] modulo spento; la stessa partita caricata senza la mod: le pasticche in tasca restano, con un'icona sbagliata
- [x] pressa automatica dell'hashish, anche lei toccata dalla parte in comune
- [ ] co-op

### 22.10 Versione 0.46.0, eroina (N2) e chimici: fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- Del gioco: tipo di prodotto Eroina, stazione di chimica con la sua finestra e le sue mani, forno e martello, chimico con appunti e tempi, stazione di miscelazione, bustine, barattoli e mattoni, ordini, reato di droga pesante, multa e sequestro.
- Nostro: base in tre qualità (`Core/Pills/BaseGrade.cs`, `Game/DrugBase.cs`), ricette aggiunte alla stazione (`Game/StationRecipes.cs`), copie ridipinte dei recipienti (`Game/StationPieces.cs`), prodotto e miscele (`Game/HeroinProducts.cs`), `Modules/HeroinModule.cs`, attenzione (`Core/Police/Attention.cs`), scritte degli appunti (`Game/ClipboardPaper.cs`).
- **La qualità la decide la base**, come lo pseudo per la metanfetamina: scadente, normale o pregiata. Il chimico non la cambia mai, come nel gioco. A mano la pressa per pasticche la alza o la abbassa di uno.
- Ogni pasticca pressata una volta diventa una ricetta per la stazione e per i chimici: 5 basi (e l'additivo) per 10 pezzi, 8 ore.
- Eroina: 1 base, 1 Chili, 1 Flu Medicine, 10 ore; poi 6 ore di forno per 10 pezzi, circa 200 $ l'uno. Passaggi e ingredienti di fantasia.
- Il gioco non ha una mappa di miscelazione per l'eroina: si usa quella della metanfetamina. Gli effetti su chi la usa sono quelli della cocaina.
- Base per eroina al Sottobanco dal grado Bagman, sempre presente. La vogliono B8, Zladro e Contessa.
- Ogni vendita d'eroina in casa dà 8 punti di attenzione in più.

Difetti trovati e corretti:
- S1API rilegge solo due stati legali: la miscela d'eroina, salvata come droga pesante, spariva al ricaricamento. Ora si salva come sostanza illegale e torna pesante al caricamento.
- Le ricette arrivavano dopo le stazioni salvate: una cottura in corso si perdeva. Ora si registrano prima.
- Bustina e barattolo sembravano vuoti: S1API riscrive la grandezza del modello.
- Basi ed eroina liquida, in mano e sugli scaffali, mostravano oggetti ed etichette del gioco.
- A Grosseto le scritte degli appunti di gestione sparivano a pezzi nel foglio, per la distanza dal centro della mappa. Riguardava ogni dipendente, non solo i chimici.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Merce, ore e assegnazioni date con comandi di prova; il resto con le mani o dai personaggi:
- [x] chimico: pasticche da base pregiata (Premium) e scadente (Poor), eroina dalla stazione al forno allo scaffale
- [x] scelta della ricetta dagli appunti e dalla finestra della stazione
- [x] eroina fatta a mano alla stazione, con la temperatura tenuta da un comando di prova
- [x] pressa a mano con base pregiata e colpi sbagliati: qualità Standard
- [x] miscela alla Mk II, ritrovata dopo due ricaricamenti, anche nella stessa sessione
- [x] salvataggio con stazione e forno in funzione: entrambi finiscono
- [x] vendita a Zladro per strada e alla porta di casa (attenzione da 0 a 15), e a un cliente di Hyland Point
- [x] basi al Sottobanco: quelle per eroina assenti al grado 3, presenti dopo; acquisto
- [x] arresto con 25 dosi: 780 $ di multa e sequestro
- [x] la stessa partita caricata senza la mod: si carica e si gioca; nel log un errore di Il2CppInterop e quelli attesi per personale e mobili di Grosseto
- [x] moduli Pasticche ed Eroina spenti
- [ ] retata provocata dall'eroina; posto di controllo con eroina addosso
- [ ] co-op

### 22.11 Versione 0.47.0, borse e aspirapolvere (O1): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- Del gioco: negozio di vestiti con scelta del colore, pagina Personaggio, finestra dei contenitori, perquisizione, sequestro e verbale d'arresto, salvataggio dell'inventario, macchina delle immagini, raccoglirifiuti con i suoi gesti.
- Nostro, perché il gioco non ha borse: i tre modelli (`Game/BagModels.cs`, `Game/Shapes.cs`), la casella in più sul personaggio (`Game/BagItems.cs`), le caselle della borsa (`Game/BagSlots.cs`), le immagini scattate nel gioco (`Game/ItemPhotos.cs`), l'aspirapolvere (`Game/VacuumItem.cs`), `Modules/BagsModule.cs` e `Modules/VacuumModule.cs`.
- Il contenuto sta in coda all'inventario del giocatore, nelle caselle da 10 a 15: si salva con il resto. Senza la mod il gioco scarta quelle caselle.
- Una borsa piena non si toglie. I contanti non ci entrano.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Parte di merce, rifiuti e spostamenti data con comandi di prova:
- [x] acquisto del marsupio colorato al negozio, indossato a mano; le tre borse viste addosso
- [x] oggetti dentro e fuori, contanti rifiutati, borsa piena che non si toglie
- [x] borsa e serbatoio ritrovati dopo salvataggio e riavvio del gioco
- [x] perquisizione di una pattuglia con merce solo nella borsa: la trova; al posto di controllo la schermata mostra la borsa; arresto con sequestro e multa
- [x] aspirapolvere: aspira, si ferma a 60, si svuota
- [x] moduli spenti e riaccesi: borsa e contenuto restano, B non apre
- [x] la stessa partita caricata senza la mod: si carica; borsa, contenuto e aspirapolvere mancano; tornano rimettendo la mod se non si è salvato
- [x] acquisto dell'aspirapolvere dal Rigattiere
- [ ] tasto destro dell'aspirapolvere premuto a mano: provato solo con un comando di prova
- [ ] pulsanti di categoria del negozio di vestiti: le borse si sono viste nell'elenco completo
- [ ] co-op

### 22.12 Versione 0.48.0, mitraglietta (O2): fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- Prova fatta per prima, come da tabella: la raffica con il codice dell'arma del gioco. 25 colpi in meno di 4 secondi sulla pistola, nessun errore, fotogramma più lento 41 ms. Regge, quindi si tiene.
- Del gioco: la pistola M1911 con mani, gesti, mira, ricarica, fiammata, bossoli, suoni, colpi, danni, reati, caricatore e salvataggio; il lucchetto del grado nel negozio.
- Nostro, perché il gioco non ha un'arma automatica: il modello e il caricatore da 25 (`Game/SmgItem.cs`), la raffica (`Modules/SmgModule.cs`: finché il tasto è premuto l'arma del gioco riceve un «colpo in coda»), i numeri (`Core/Gear/BurstGun.cs`).
- Equilibrio: danno al secondo più della pistola ma meno del doppio, colpi deboli, dispersione da 5 a 14 gradi. Prezzo e grado stanno tra la pistola (Enforcer) e il fucile (Block Boss).
- Rumore: gli spari del gioco si sentono da 25 metri; il primo di ogni raffica da 45.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Denaro, grado e spostamenti dati con comandi di prova; tiro e acquisto con le mani:
- [x] raffica con il tasto tenuto, si ferma quando lo lasci; caricatore vuoto; ricarica con R, i caricatori si consumano
- [x] una persona colpita da circa 14 metri perde 22 di salute e scappa; la polizia indaga sugli spari
- [x] al Sottobanco con il lucchetto prima del grado giusto; poi comprata con due caricatori
- [x] modulo spento: un colpo per clic
- [x] la stessa partita caricata senza la mod: si carica, arma e caricatori mancano; rimettendo la mod senza aver salvato tornano, con i colpi rimasti
- [ ] suono giudicato a orecchio
- [ ] co-op

## 23. Richieste del 31 dicembre 2026

Pesca scartata. Prima di riprendere con ambiente, estero e autista si fanno tre versioni.

### 23.1 Versione 0.49.0 (S1): porte, proprietà, scala: fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

- **Porte.** Difetto visto dall'utente: un membro della banda è passato attraverso una porta. Causa: i personaggi seguono il NavMesh e non toccano i collider; la nostra anta si apriva da sola solo per i dipendenti. Come nel gioco (`DoorController`), si apre a ogni personaggio che passa e si richiude. Chi non deve entrare non deve avere un percorso che attraversa la casa. Si controllano tutte le porte che si aprono.
- **Proprietà come le vanilla.** Mancano: rubinetto, interruttori della luce, area dove i pulitori portano i sacchi; nell'appartamento anche dipendenti e consegne. Si usano i pezzi del gioco.
- **Scala.** Misure di porte, soffitti, banchi, mobili e arredi messe a confronto con le stesse del gioco e con l'altezza del giocatore; si corregge ciò che è fuori misura.

Fatta il 31 dicembre 2026.

- Porte (`Core/Homes/Doorway.cs`): si aprono a chi le attraversa, non a chi passa lungo il muro, e restano aperte se qualcuno è fermo sulla soglia. In un locale non tuo un blocco ferma solo te. Le imboscate della banda non nascono più dentro le case.
- Del gioco, copiati a partita avviata (`Game/Fittings.cs`): rubinetto o lavello con il riempimento dell'annaffiatoio, interruttore, cassonetto, `PropertyDisposalArea`. Lo stato delle luci sta nel salvataggio del gioco, tra gli interruttori della proprietà.
- Nostro, perché le copie non hanno un oggetto di rete: due correzioni al rubinetto e una all'interruttore, e il messaggio che porta le luci agli altri giocatori. Il cassonetto delle proprietà si svuota ogni notte, come quelli delle proprietà del gioco.
- Appartamento: due dipendenti. Senza banchina, come stanza del motel e sweatshop.
- Scala: soffitti di laboratorio, lavanderia e bar da 3,2 a 2,9 m (nel gioco da 2,5 a 2,85). In misura naturale jukebox, casellario, condizionatori, lavatrici, orologio del capannone e pensili della cucina. Porte 1,1 × 2,2 m contro 1,05 × 2,10: restano.
- Trovati e corretti durante la prova: una fessura tra il muro sulla strada e quello di fianco nel laboratorio, dove l'angolo non è retto; le lampade spente per chi guardava dentro da una porta aperta.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Proprietà, dipendente, sacchi e spostamenti dati con comandi di prova; rubinetto, interruttore e spinta contro la porta con le mani:
- [x] un addetto alle pulizie dell'appartamento entra, prende il sacco, esce e lo butta nel cassonetto; la porta si apre prima di lui e si richiude
- [x] un'abitante entra ed esce da un locale in vendita; spingendo per 7 secondi contro la porta aperta non si entra
- [x] lavello: annaffiatoio riempito; interruttore: spegne solo la sua stanza
- [x] salvataggio con una luce spenta e ricaricamento; un salvataggio vecchio parte con le luci accese
- [x] i quattro cassonetti si svuotano di notte
- [x] guardati gli interni di tutte le proprietà e di bar e lavanderia
- [x] la stessa partita caricata senza la mod
- [ ] un membro della banda durante un'imboscata vera
- [ ] rubinetti di laboratorio, officina e capannone usati con le mani (sono la stessa copia, vista al suo posto)
- [ ] co-op

### 23.2 Versione 0.50.0 (S2): eroina dai papaveri: fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

Scelte dell'utente, una domanda alla volta:
1. Si parte da papaveri coltivati nei vasi del gioco.
2. Tre lavorazioni: essiccatoio, calderone (base), forno (eroina).
3. La qualità viene dalla pianta e dall'essiccatoio.
4. I semi li vende un fornitore nuovo, la **Speziala**: anziana erborista, scialle, capelli grigi raccolti, modi da nonna e lingua tagliente.
5. Si sblocca con i contatti: due clienti di Grosseto danno il suo numero.
6. Valore poco sopra la cocaina, circa 200 $; pochi clienti, più attenzione della polizia.
7. I dipendenti fanno tutta la catena: botanici per piante ed essiccatoio, chimici per calderone e forno.
8. La base di oggi non si vende più; quella già nelle partite resta e si può finire. Gli id salvati non cambiano.

Passaggi di fantasia, come nel gioco.

Fatta il 31 dicembre 2026.

- **Del gioco, usati così come sono:** vasi, semina, annaffiatura, raccolta, additivi, essiccatoio, calderone, forno, martello, appunti di gestione, botanici e chimici; per la Speziala messaggi, credito, nascondigli, incontri e consegne dei fornitori.
- **Nostro, perché il gioco non ce l'ha:** seme, capsula e base come oggetti (copie di quelli della coca, con altri id), la pianta e le capsule modellate in `Game/PoppyModels.cs`, lo scialle.
- **Correzioni al gioco, e perché:** il calderone conosce solo la foglia di coca, quindi accetta anche le capsule, una sostanza alla volta, e ricorda cosa cuoce (`Game/PoppyWorks.cs`); l'essiccatoio accetta le capsule; due scritte che parlavano di foglie.
- **Salvataggio:** cosa cuoce nel calderone e le capsule appese stanno in un file nostro (`grossetomod_poppy`): senza la mod il gioco si bloccherebbe su un essiccatoio con un oggetto sconosciuto.
- **Numeri:** 12 capsule per pianta, 20 capsule per 10 basi, seme a 180 $, eroina a 202 $ contro i 150 della cocaina.
- **Vecchia base:** tolta dal Sottobanco; la sua ricetta si vede solo se ne resta in tasca, in un contenitore o in una stazione di chimica.
- **Speziala:** Fattore e Speziala dividono lo stesso codice (`Game/TownSupplier.cs`). La presentano B8 e ZLadro. Lavora solo con l'eroina accesa.
- Trovati e corretti durante la prova: il seme scelto negli appunti si perdeva, perché il gioco lo trasmette con il nome interno, e il botanico non riseminava; i vasi già piazzati non offrivano il papavero; un paio di occhiali inesistente; il petto che bucava lo scialle.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Tempo, crescita e merci dati con comandi di prova; raccolta (una capsula su 12) e calderone (tutto) con le mani:
- [x] fasi della pianta, fiori, capsule mature, raccolta con le forbici e la sua scritta
- [x] essiccatoio: capsule appese, qualità salita fino a Premium
- [x] calderone a mano: 20 capsule e benzina nella pentola, avvio; le 10 basi viste uscire da altre cotture
- [x] botanico: annaffia, raccoglie, porta all'essiccatoio, prende il seme e semina; chimico: calderone, forno, eroina finita portata sullo scaffale
- [x] Speziala: aspetto, sblocco, ordine di semi arrivato nel nascondiglio, incontro, conto, cassetta
- [x] salvataggio e ricaricamento con piante, essiccatoio e due calderoni al lavoro
- [x] eroina spenta e riaccesa: niente si perde; la ricetta vecchia sparisce senza base e torna con la base
- [x] la stessa partita caricata senza la mod, con papaveri, essiccatoio e calderone anche in una proprietà di Hyland Point: si carica e si gioca, i vasi restano vuoti; nel log due errori attesi per i semi sconosciuti
- [ ] il numero della Speziala dato da B8 o ZLadro in una conversazione vera (provato con un comando)
- [ ] il banco del Sottobanco guardato senza la base (coperto dai test automatici)
- [ ] forno e martello usati con le mani sulla base di papavero
- [ ] la qualità Premium seguita fino al pezzo finito
- [ ] co-op

### 23.3 Versione 0.51.0 (S3): tutorial: fatta il 31 dicembre 2026, approvata il 31 dicembre 2026

Come quelli del gioco, che insegna la metanfetamina e i funghi con una missione a passi nel diario: una per hashish, MDMA ed eroina. Parte quando hai il fornitore o il primo ingrediente, segna sulla bussola dove andare e avanza quando fai il passo. In partite dove la sostanza è già stata prodotta non parte.

Fatta il 31 dicembre 2026.

- **Del gioco, usati così come sono:** missioni, Diario, elenco a sinistra, tondino con la stella, suoni e animazioni, bussola, «Show on map», XP. I passi hanno lo stesso tono di «We Need To Cook» e «Vibin' on the 'Cybin». Come quelle, aspettano la fine delle prime missioni («On the Grind»), o il secondo grado.
- **Nostro, perché il gioco non ce l'ha:** il controllo dei passi. Il gioco conta gli acquisti solo per i propri oggetti; il nostro guarda ogni mezzo secondo le tasche e una proprietà alla volta, e smette quando non c'è più niente da imparare (`Core/Tutorials`, `Game/TutorialFacts.cs`).
- **Passi:** hashish 4 (setaccio, setacciare, pressa, pressare), pasticche 3 (base, pressa, pressare), eroina 8 (semi, semina, raccolta, calderone, benzina, cottura, forno, cottura). Quello che hai già conta subito; un prodotto più avanti spunta i passi prima.
- **XP:** 100, 150 e 300; il gioco ne dà 150 per la metanfetamina e 300 per i funghi.
- **Bussola:** ferramenta più vicina o Rigattiere, Oscar, Sottobanco; se sei nell'altra città, la fermata dell'autobus.
- **Salvataggio:** i passi fatti stanno in un file nostro (`grossetomod_tutorials`); le missioni non entrano mai in quelli del gioco, quindi senza la mod non resta niente.
- **Co-op:** decide l'host; gli altri gli dicono cosa hanno in tasca, e ognuno ha le proprie pagine nel Diario.
- Trovato e corretto durante la prova: minimappa e mappa del telefono di Grosseto non segnavano nessuna missione del Diario, perché l'elenco di quelle attive il gioco non lo riempie mai. Ora segnano tutte quelle che segui.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Oggetti e tempo dati con comandi di prova:
- [x] partita con le tre sostanze già fatte: non parte niente
- [x] partita all'inizio: con il primo scarto non parte finché durano le prime missioni, poi sì
- [x] le tre missioni insieme, ogni passo spuntato, fine con animazione e XP giusti
- [x] bussola, minimappa, mappa, Diario e «Show on map», a Hyland Point e a Grosseto
- [x] salvataggio e ricaricamento a metà, compresa una missione tolta dallo schermo
- [x] tutorial spento e riacceso, e anche solo l'hashish: riprendono da dove erano
- [x] la stessa partita caricata senza la mod
- [ ] una missione seguita dall'inizio alla fine senza comandi di prova: hashish e pasticche finali li ha creati un comando, non le presse
- [ ] co-op

### 23.4 Versione 0.51.1: interni a confronto con Hyland Point: fatta il 31 dicembre 2026, approvata il 1 gennaio 2027

Chiesta da chi gioca: mancava il tastierino per salvare, gli interruttori non si vedevano, in cucina c'erano cose per aria e mobili senza una parte.

- **Del gioco:** il citofono che salva, con il suo suono, la luce, l'attesa di un minuto e il divieto per chi non è host. È accanto all'interruttore, come a Hyland Point, in appartamento, laboratorio, officina e capannone. Le attività del gioco non ce l'hanno, e quindi neanche le nostre.
- **Interruttori:** c'erano, ma girati verso il muro: si vedeva solo il retro della placca.
- **Cucina:** l'altezza del bancone comprendeva il rubinetto, e barattolo, spruzzino, tazza e piastrelle stavano 13 cm troppo in alto. Bancone e pensile del gioco hanno solo il davanti, perché stanno in una nicchia: fianchi e fondo sono nostri.
- **Finiture:** battiscopa e fascia dipinta anche sul muro della strada e sul divisorio, telaio interno alle porte, travi in legno liscio, supporti per le tende. Tolti due condizionatori da esterno appesi dentro.
- I test ora controllano il citofono come gli interruttori, e l'altezza vera del piano della cucina.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] le sette proprietà fotografate prima e dopo, accanto a motel e bungalow del gioco
- [x] interruttore della camera spento a mano, e salvataggio dal citofono dell'appartamento
- [x] il citofono si vede nelle altre tre proprietà
- [ ] salvare da laboratorio, officina e capannone (stesso oggetto)
- [ ] co-op: a chi non è host il citofono deve dire che può farlo solo l'host

### 23.5 Versione 0.52.0 (Q): ambiente: fatta il 31 dicembre 2026, approvata il 1 gennaio 2027

Le strade di Grosseto sentono i colpi, e la mattina dopo sono come nuove.

- **Del gioco, usati così come sono:** panchine, bidoni, sedie, casse e sacchi diventano oggetti trascinabili come i fusti e le sedie di Hyland Point («Pick up», trascinare, lanciare, urti, rumori, invio agli altri giocatori). Idrante e sedia sono i modelli del gioco; il foro è quello dei suoi bancomat rotti; acqua e suono sono quelli dei suoi rubinetti.
- **Stesse regole dei bancomat e dei distributori:** si rompe con un proiettile o con un colpo di forza 150 (mazza carica), è vandalismo se un agente vede, si ripara quando tutti dormono, e non entra nel salvataggio.
- **Nostro, perché il gioco non ce l'ha:** vetrine che si frantumano (buco, bordo e schegge, uguali per tutti i giocatori), l'idrante che salta via, e i fori sui muri (`Core/Damage`, `Game/StreetGlass.cs`, `BurstHydrants.cs`, `BulletMarks.cs`, `LooseThings.cs`).
- **Quantità:** 687 vetri, 14 idranti contro i muri e lontani fra loro, 138 oggetti che si spostano. Fori: al massimo 80, poi spariscono i più vecchi. Spostare le cose non è reato, come nel gioco.
- **Resta fermo:** cassonetti, auto, tabelloni, casse delle bancarelle, perché altre cose ci stanno sopra o ci passano accanto.
- Trovato e corretto durante la prova: panchine contro sedie, sacchi troppo vicini, sedie sul gradino della pedana e sacchi dentro il sagrato saltavano da soli appena liberi. Ora un test controlla che niente parta dentro qualcos'altro.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova:
- [x] vetrina rotta con il revolver, idrante rotto con il revolver e con la mazza, foro su un muro
- [x] panchina presa e trascinata; niente si muove da solo al caricamento
- [x] un agente che guarda arresta, e il verbale riporta «Vandalism» (agente messo lì e colpo dato con comandi di prova)
- [x] riparazione dopo una notte intera (addormentati con il comando del gioco `forcesleep`, non dal letto)
- [x] parte spenta e riaccesa; stesso tempo per fotogramma, 18,0 ms, in Piazza Dante a cose ferme
- [x] la stessa partita, salvata con vetrina e idrante rotti, caricata senza la mod: parte; il gioco scrive nel suo log che non trova i dipendenti delle nostre proprietà
- [x] la DLL del pacchetto caricata in gioco
- [x] un personaggio mandato contro una sedia e una panchina spostate: non si blocca, ci passa attraverso, perché il suo percorso è calcolato con le cose al loro posto
- [ ] co-op

### 23.6 Versione 0.53.0 (R1): vendite all'estero: fatta il 1 gennaio 2027, approvata il 1 gennaio 2027

Il Nostromo, dal porto, compra a casse intere. Si consegna fuori Porta Vecchia e i soldi arrivano con la nave.

- **Del gioco, usati così come sono:** messaggi con risposte; diario, bussola, mappa e tempo che resta, come nelle consegne in blocco del cartello; un nascondiglio del gioco fa da contenitore (20 posti, finestra e salvataggio suoi); pallet e casse di legno sono i suoi modelli; il valore è quello di mercato del gioco, non il prezzo chiesto dal giocatore.
- **Nostro, perché il gioco non ce l'ha:** il contatto, le regole, il viaggio e il sequestro (`Core/Export`, `Modules/ExportModule.cs`, `Game/PortNpc.cs`, `ExportPage.cs`). Il cartello del gioco paga subito il 65% e vale solo a Hyland Point.
- **A Grosseto non c'è il porto e Hyland Point non si tocca:** la cassa sta davanti a una saracinesca sulla strada fuori Porta Vecchia, con il posto per il furgone della 0.54.0.
- **Regole:** dal grado 3 e con almeno un cliente in città; da 40 a 200 dosi, scelte perché il carico valga da $4.000 a $12.000 secondo il grado; 8 ore per rispondere, 4 giorni per riempire, da 2 a 4 di viaggio; paga dal 70% (qualità peggiore) all'85% (migliore); sequestro 10%, fino al 25% con l'attenzione della polizia al massimo; almeno 3 giorni fra un carico e l'altro. Prodotti troppo cari per arrivare a 40 dosi non vengono chiesti. Finché i soldi sono nella cassa non arriva un'altra richiesta.
- **Conti:** al grado massimo, accettando tutto e consegnando subito, circa $7.600 a settimana, contro circa $12.400 dai clienti di Grosseto. Un test controlla che resti sotto l'80%.
- **Il sequestro si decide alla partenza** ed è nel salvataggio: ricaricare non lo cambia. Con la parte spenta il tempo non passa.
- Trovato durante la prova: mettendo in un contenitore una cosa che c'è già, il codice del gioco ne toglie invece di aggiungerne. I soldi vanno quindi sempre in un posto vuoto, qui e nella cassetta dei Maremmani.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Richieste, arrivo della nave, sequestro e scadenza anticipati con comandi di prova, e buona parte delle dosi messa nella cassa allo stesso modo:
- [x] messaggio con ritratto e risposte; «Ci sto» e «Non stavolta» con il clic
- [x] missione nel diario con il tempo che resta, sulla bussola e sulla mappa del telefono («Show on map»)
- [x] 75 dosi su 80 non partono; con 85 ne prendono 80 e una confezione resta
- [x] carico in mare salvato e ritrovato dopo il riavvio; anche la richiesta senza risposta e la roba nella cassa
- [x] pagamento di $4.430 nella cassa, e missione chiusa quando li si prende
- [x] sequestro: solo il messaggio, niente soldi, missione fallita
- [x] scadenza saltata: missione «Expired» e messaggio
- [x] parte spenta e riaccesa con un carico accettato
- [x] spia del nascondiglio accesa di notte quando c'è qualcosa dentro
- [x] la stessa partita, salvata con roba nella cassa, caricata senza la mod: parte; il gioco scrive nel suo log che non riesce a caricare alcuni oggetti
- [x] la DLL del pacchetto caricata in gioco
- [ ] un carico intero con i tempi veri, senza comandi
- [ ] co-op

### 23.7 Versione 0.54.0 (R2): autista: fatta il 1 gennaio 2027, approvata il 1 gennaio 2027

Gasolio ha un furgone. Gli si scrive dove caricare e dove portare la roba.

- **Del gioco, usati così come sono:** il furgone è il Veeper (16 posti, baule, porte, fari, suoni); si ferma nei posti di carico delle proprietà come i furgoni dei negozi, e i magazzinieri lo riempiono e lo svuotano con le rotte del blocco note; gli ordini usano il pulsante «Send Message» e le risposte dei messaggi; i $200 escono dal conto.
- **Nostro, perché il gioco non ce l'ha:** il contatto, le regole e i percorsi in città (`Core/Driver`, `Modules/DriverModule.cs`, `Game/TownVan.cs`, `DriverNpc.cs`). Nel gioco nessuno porta la roba da una proprietà all'altra, e i posti di carico permettono solo di togliere la roba da un furgone: mentre il nostro si carica, li usiamo al contrario.
- **Regole:** dal grado 3 e con Officina o Capannone; si paga al primo ordine di ogni giorno; 60 minuti di gioco nella stessa città, 180 fra le due. Serve un posto per i furgoni: Officina (1) e Capannone (2) a Grosseto; a Hyland Point quelli che hanno già un posto di carico. Laboratorio e appartamento non ne hanno.
- **In strada si vede solo a Grosseto,** e solo se qualcuno è in città. A Hyland Point compare al suo posto, come i furgoni dei negozi. Entra di muso, esce in retromarcia e aspetta chi gli sta davanti. Chi guida non si vede: il gioco nasconde tutti quelli che salgono su un veicolo.
- **La roba:** il furgone non è nel salvataggio del gioco, il contenuto sta nel nostro. Con roba a bordo Gasolio non si può mandare via; se la cassa del porto è piena, il resto rimane nel furgone e lo dice. Con la parte spenta la roba aspetta nel salvataggio. Togliendo la mod, quello che è sul furgone in quel momento non c'è più: conviene svuotarlo prima.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Ore anticipate con comandi di prova, e parte degli ordini e della merce data allo stesso modo:
- [x] primo messaggio con ritratto; ordini dal telefono con il clic, fino alla cassa del porto
- [x] arrivo in orario e ripartenza da Officina e Capannone, di giorno e di notte con i fari
- [x] in retromarcia e in strada si ferma finché ho il passo davanti
- [x] baule aperto con E e riempito a mano
- [x] un magazziniere carica il furgone da uno scaffale e poi lo svuota (rotta data con un comando, non dal blocco note)
- [x] salvato e ricaricato a metà viaggio: nella cassa 10 e 2 pezzi, quelli caricati
- [x] parte spenta e riaccesa con 27 pezzi a bordo: sempre 27. Trovato qui un errore, corretto: il furgone non veniva tolto
- [x] viaggio dal Bungalow di Hyland Point al Capannone
- [x] $200 una volta al giorno; senza soldi non parte e lo scrive
- [x] posto occupato: avvisa e aspetta; cassa del porto piena: tiene la roba
- [x] la stessa partita, salvata con roba sul furgone, caricata senza la mod
- [x] la DLL del pacchetto caricata in gioco
- [x] posto dei furgoni scelto dal blocco note come destinazione di una rotta. Il gioco lo chiama con un numero in più di quello a terra, anche a Hyland Point
- [ ] un magazziniere con armadietto e paga che segue da solo quella rotta
- [ ] gli altri posti di carico di Hyland Point
- [ ] co-op

### 23.8 Versione 0.55.0: correzioni e regole nuove: fatta il 1 gennaio 2027, approvata il 1 gennaio 2027

Chiesta il 1 gennaio 2027. La seconda parte (negozio di skate, macchinette per la spazzatura, scalette) è la 0.56.0.

- **Mouse bloccato dopo setaccio e presse:** la telecamera tornava al suo posto in un quarto di secondo, e finché si muove il gioco ignora chi le chiede di riprendere a guardare. Ora è la telecamera stessa a farlo quando arriva.
- **Maremmani sulle mura:** ronde su tutto il giro delle mura, spacciatore sui cinque bastioni, nove imboscate su undici in cima. Restano in città solo chi scrive sui muri e chi ruba dalle cassette, perché muri e cassette sono lì.
- **Via i numeri sconosciuti e i messaggi trappola:** tolti del tutto, con i cambi di numero e le segnalazioni. I clienti hanno nome e ritratto da subito, come a Hyland Point. Gli sconosciuti per strada restano: non scrivono messaggi.
- **Retate, del gioco:** sirena delle volanti, inseguimento, arresto, perquisizione, verbale e multa. **Nostro:** quando arriva la retata, chi sta dentro o a meno di 12 metri dalla porta, e una regola per i posti dove gli agenti non possono entrare, come il camper: se restano alla porta per 7 secondi e sei ancora dentro, ti prendono.
- **Conseguenza:** ora le retate nascono solo dall'attenzione della polizia. Con quella parte spenta non ne arrivano.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Ore, merce e inizio di retate e imboscate con comandi di prova:
- [x] errore del mouse riprodotto con la vecchia chiamata; visuale libera dopo setaccio, pressa manuale, pressa automatica e pressa per pasticche, e uscendo a metà del setaccio
- [x] ronda in cima alle mura; imboscata in cima, con l'inseguimento lungo il camminamento
- [x] un cliente sale dalla rampa e compra dallo spacciatore sul Bastione Garibaldi
- [x] clienti con nome e ritratto nei messaggi; una partita con le vecchie conversazioni si carica senza errori
- [x] retata al Capannone in auto: arresto, verbale, multa, uscita davanti alla stazione, resoconto dopo il verbale
- [x] retata al camper di Hyland Point: sirena del gioco che si avvicina, arresto anche restando chiusi dentro
- [x] retata dove non c'è nulla: solo la perquisizione
- [x] lontano dalla porta al momento del sequestro: nessun arresto
- [x] fuga a inseguimento iniziato: ricercato, rinforzi, poi ti perdono e si apre il resoconto
- [x] partita salvata durante una retata e ricaricata: ricomincia dalle sirene
- [x] la stessa partita caricata senza la mod
- [x] la DLL del pacchetto caricata in gioco
- [ ] una retata nata con i tempi veri, senza comandi
- [ ] co-op

### 23.9 Versione 0.56.0: negozio di skate, macchinette e scalette: fatta il 1 gennaio 2027, approvata il 1 gennaio 2027

- **Negozio di skate, del gioco:** container, interno, tavole esposte, cartellini, saracinesca con l'orario, dialogo di vendita, prezzi, pagamento e trofeo. **Nostro:** il posto (fondo di Via Mazzini), il commesso, la scritta, la porta di ferro. La saracinesca è una copia che segue quella di Hyland Point, perché l'orario è lo stesso.
- **Macchinette, del gioco:** sono copie dell'originale, registrate in rete come il bancomat. Il gioco non ne salva lo stato e nemmeno noi. Anche la scritta «Keep Hyland Point beautiful» è la sua. **Nostro:** i sei posti, contro un muro, lontani da portoni, finestre e manifesti.
- **Scalette, del gioco:** modello, salita, velocità e rumore. **Nostro:** i dieci posti e l'altezza. I tetti ora reggono il giocatore, ma sono fuori dai percorsi: nessun altro sale.
- **Cortili chiusi:** ce ne sono parecchi tra le case, e dal tetto ci si può cadere. Solo dopo una caduta da un tetto, e se a piedi non si esce, dopo 5 secondi si torna alla scaletta più vicina.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Ore, spostamenti e spazzatura con comandi di prova:
- [x] tavola comprata da Brando in contanti, con il dialogo del gioco
- [x] saracinesca aperta di giorno e chiusa dopo le 18
- [x] macchinetta: sportello, quattro pezzi, pulsante, $5 incassati, di nuovo pronta
- [x] due scalette salite con i tasti, camminata sul tetto; da una anche la discesa
- [x] caduta in un cortile chiuso: fuori dopo 5 secondi; caduta in strada: non succede nulla
- [x] negozi spenti e riaccesi: Brando vende ancora. Trovato qui un errore, corretto: la scelta chiudeva il dialogo
- [x] tutte le macchinette e le scalette guardate sul posto; spostate quelle davanti a portoni, manifesti e lampioni
- [x] partita salvata con la tavola comprata, caricata senza la mod: la tavola resta
- [x] la DLL del pacchetto caricata in gioco
- [ ] le altre otto scalette, viste ma non salite (i test controllano che finiscano al bordo del tetto)
- [ ] co-op

Il muro da dipingere «galilei» (dalla 0.35.0) era in un cortile chiuso fra quattro case, e a piedi non si raggiungeva: spostato nella 0.57.0.

### 23.10 Versione 0.57.0: effetti, scarti e nomi: fatta il 1 gennaio 2027, approvata il 1 gennaio 2027

- **Effetti, del gioco:** i momenti in cui iniziano e finiscono, durata, filtri dell'immagine, palpebre, pupille, espressioni, battito, distorsione della musica, pila delle velocità. **Nostro:** quali valori usare per MDMA, eroina e hashish, la pulsazione a tempo con il battito e le palpebre che calano, perché il gioco ha effetti solo per le sue cinque droghe.
- **Persone:** occhi ed espressione cambiano con tutte e tre. MDMA: passo ×1,15 e lavoro ×1,1. Eroina: ×0,7 e ×0,75. Hashish: passo ×0,8, come la weed.
- **Scarti, del gioco:** il modello è quello che cade a terra quando tagli la weed. **Nostro:** il colore secco dei Sifted Scraps.
- **Nomi:** sostanze e ingredienti in inglese, come il resto del gioco. Le macchine e i testi restano in italiano. I prodotti già salvati cambiano nome da soli, le miscele con un nome scelto dal giocatore no.
- **Muro di Via Galilei:** spostato di 12 metri nella stessa via. Ora a piedi si raggiungono tutti i 109 punti controllati.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Merce, spostamenti e ore con comandi di prova:
- [x] pasticca consumata con il mouse: effetto, battito e passo
- [x] eroina e hashish sul giocatore, inizio e fine; i valori tornano quelli di prima (avviati e tolti con un comando)
- [x] le tre sostanze su un personaggio: occhi ed espressione; su due dipendenti: passo e lavoro, e ritorno a 1 (con un comando)
- [x] scarti nelle due versioni: icona, in mano, modello da scaffale, setaccio
- [x] nomi dei prodotti già salvati
- [x] muro di Via Galilei dipinto a mano
- [x] partita salvata durante l'effetto dell'eroina, caricata senza la mod
- [x] eroina consumata con il mouse: dopo 2 minuti finisce da sola e tutto torna com'era
- [x] partita salvata e ricaricata con la mod: nomi, scarti e disegno sul muro restano
- [x] la DLL del pacchetto caricata in gioco
- [ ] la fine naturale di MDMA e hashish, 4 e 3 minuti: usa lo stesso meccanismo
- [ ] un cliente o un dipendente che consuma da solo
- [ ] co-op

### 23.11 Versione 0.58.0: nomi, notte dei Maremmani e batteria: fatta e approvata il 1 gennaio 2027

- **Nomi:** anche le macchine della mod hanno il nome inglese (Laptop, Sieve, Manual Press, Automatic Press, Pill Press, Street Vacuum). Borse, armi e oggetti per i gatti restano in italiano.
- **Maremmani, regola:** ronde, spacciatore, imboscate, furti e scritte solo tra le 17:00 e le 4:00. L'incontro con Show Bib resta tra le 21:00 e le 3:00.
- **Tasche, del gioco:** inventario dei personaggi, schermata per frugarli, prodotti e qualità degli spacciatori del cartello. **Nostro:** quanta merce e quanti soldi secondo l'ora. Le vendite si vedono ogni 30 minuti di gioco, mai con un giocatore a meno di 4 metri.
- **Batteria, del gioco:** il telefono, la sua barra in alto con carattere e colori, le notifiche, il cerchio e il suggerimento di quando si consuma qualcosa. **Nostro:** la carica, la sua icona, lo schermo spento, perché il gioco non ha niente di simile.
- **Scelte dell'utente:** powerbank riutilizzabile; da spento è bloccato tutto tranne la torcia; powerbank in vendita nelle due città. È un'altra aggiunta accettata a Hyland Point, e la batteria vale ovunque.
- **Powerbank:** copia del caricatore della pistola, l'oggetto del gioco che porta un numero. Si riempie solo nelle tasche del giocatore.
- **Co-op:** ogni giocatore ha la sua carica; le salva tutte l'host, con i messaggi 35 e 36.
- **Minimappa:** resta anche a telefono spento, perché non fa parte del telefono.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Ore, spostamenti e carica iniziale con comandi di prova:
- [x] Maremmani: nessuno alle 16:28, ronda e spacciatore dalle 17:03, via alle 4:00
- [x] tasche lette alle 17, 19:30, 22, 24, 1:30 e 3:35: spacciatore da 23 dosi e $63 a 3 dosi e $1.118, un uomo da 11 dosi e $20 a 2 dosi e $335
- [x] consumo nel tempo, avviso e telefono che si spegne
- [x] da spento: icone, numeri e tasto della mappa bloccati; pagina Personaggio e torcia funzionano
- [x] mappa e messaggi aperti dal Laptop con il telefono spento
- [x] ricarica nel camper a Hyland Point e nell'appartamento a Grosseto: 2 ore
- [x] powerbank usato con il mouse, vuotato in parte e riempito di nuovo in casa
- [x] powerbank comprato con il mouse al Gas-Mart; presente nell'elenco del Mercato Coperto
- [x] carica e powerbank salvati e ricaricati
- [x] partita salvata con powerbank caricata senza la mod: il telefono torna quello del gioco, i powerbank si perdono
- [x] `Battery` spento e riacceso nel menu della mod, con la carica conservata
- [x] tasche di un uomo battuto aperte e svuotate con il mouse: $21 e 6 dosi di Meth. Il gioco lascia frugare solo dal lato della schiena, anche a Hyland Point
- [ ] una notte intera senza saltare le ore
- [ ] co-op

### 23.12 Versione 0.59.0: coprifuoco, ronde, alone dei clienti e appartamento in regalo: fatta e approvata il 1 gennaio 2027

- **Polizia nel coprifuoco, del gioco:** orario del coprifuoco (21:00-5:00), agenti, giri a piedi, controlli, inseguimento e arresto. **Nostro:** tre coppie in più con tre giri, a nord e sotto le mura a est e a ovest, lontane dal Sottobanco. Escono solo se il coprifuoco è attivo. Voce `CurfewOfficers`.
- **Maremmani, del gioco:** lo scagnozzo del cartello, il suo aspetto, le tasche, il combattimento. Il gioco ne ha 5 in tutto, usati anche a Hyland Point. **Nostro:** dieci copie solo per le mura, in quattro gruppi da 3 e da 2 uomini, ad almeno 120 metri quando compaiono, tutti nello stesso verso: così non si ammassano. Attacca un gruppo alla volta, e ogni gruppo ha il suo riposo. Voce `GangPatrols`.
- **Influenza:** un gruppo battuto toglie 25 e non più 50, perché adesso sono quattro.
- **Ronde solo in guerra**, come prima: in tregua i Maremmani non girano.
- **Alone, del gioco:** il segno «Potential Customer» con ritratto, scritta e colore, e la regola di chi si vede. **Nostro:** lo mettiamo sulla mappa di Grosseto, e vale subito per i clienti che non hanno bisogno di presentazioni, che nel gioco non esistono.
- **Appartamento di Via Galilei:** del primo che arriva, cioè di tutti i giocatori, 3 secondi dopo l'arrivo. Chi l'aveva comprato non riceve rimborsi. Con `FlatGift` a `false` si compra come prima.
- **Salvataggio:** le copie degli scagnozzi hanno il nome di quelli del gioco, così nella partita non resta niente di sconosciuto.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Orari, spostamenti e colpi con comandi di prova:
- [x] coprifuoco attivo: le tre coppie nuove escono alle 21:05 dalla stazione e fanno i loro giri; 16 agenti in città, stazione compresa
- [x] ronde alle 19:05 e alle 21:05: 10 uomini in quattro gruppi; i 5 del gioco restano liberi per imboscate e Hyland Point
- [x] un gruppo attacca a vista; battuto, toglie 25 e non torna per la notte; gli altri tre continuano. Lo stesso se vince lui, con 3 ore di riposo
- [x] tasche di un uomo delle ronde aperte con il tasto del gioco: 6 dosi e $130
- [x] aloni sulla mappa di Grosseto uguali a quelli di Hyland Point, con nome e «Potential Customer» al passaggio del mouse; spariscono quando il cliente si sblocca
- [x] appartamento assegnato 3 secondi dopo il primo arrivo, con avviso, segno di casa sulla mappa e interno illuminato
- [x] `FlatGift` a `false`: cartello «For sale» e nessun regalo
- [x] fotogrammi alle 21:30 in Piazza Dante: 17,1 ms con tutti, 16,9 ms senza polizia e Maremmani
- [x] partita salvata con ronde e agenti fuori, caricata senza la mod; gli errori sono solo i dipendenti di Grosseto, che si perdono come già scritto nel README
- [ ] inseguimento e arresto da parte delle coppie nuove
- [ ] una notte intera senza saltare le ore
- [ ] co-op

### 23.13 Versione 0.60.0: prestazioni: fatta e approvata il 1 gennaio 2027

- **Sintomo:** scatti continui nella partita vera dell'utente, appena iniziata, a Hyland Point come a Grosseto.
- **Causa, nostra:** finché il grado è zero, i tutorial aspettano la fine della missione del gioco «On the Grind» e la cercavano fra tutti gli oggetti del mondo due volte al secondo. Ogni ricerca costa da 84 a 105 ms con il portatile in carica, fino a 170 ms a batteria. Lo slot di prova aveva già un grado più alto, perciò le misure precedenti non lo mostravano.
- **Rimedio:** `Found<T>` cerca una volta e ricorda. Usato anche per le tasche e le armi dei Maremmani, che facevano una ricerca simile a ogni comparsa.
- **Porte dei posti in vendita:** oltre i 90 metri si aggiornano 4 volte al secondo e non a ogni fotogramma.
- **Del gioco:** niente è cambiato. Nessun elemento della città è stato tolto o semplificato.
- **Fisica:** allargata fino a Grosseto costa circa 0,8 ms a fotogramma a Hyland Point. Resta così: senza, gli oggetti sciolti della città cadrebbero nel vuoto.
- **Regola per le misure:** provare anche una partita appena iniziata, con grado zero.

Misure sulla 0.4.9f5, copia della partita dell'utente, portatile in carica, profilo «Silent»:

| Dove | Versione | Fotogrammi al secondo | Fotogramma peggiore |
|---|---|---|---|
| Piazza Dante | 0.59.0 | 45-47 | 124-141 ms |
| Piazza Dante | 0.60.0 | 62-65 | 33-49 ms |
| Hyland Point | 0.60.0 | 45-46 | 33-58 ms |
| Hyland Point | senza mod | 54-57 | 33-66 ms |

A batteria, con la 0.59.0, erano 20-25 in tutte e due le città.

- [x] ricerca misurata a parte: da 84-105 ms a 0,03-0,07 ms
- [x] i tutorial partono appena la missione del gioco è completata; modulo spento e riacceso
- [x] porta dell'appartamento: scritta, apertura, chiusura, lampade, un cliente che entra
- [x] tasche e armi dei Maremmani riempite come prima
- [x] coprifuoco alle 22:30 in Piazza Dante: 55-58 fotogrammi al secondo
- [x] DLL del pacchetto provata senza strumenti di prova: nessun errore nel registro. A Hyland Point la mod costa ancora circa 4 ms a fotogramma rispetto al gioco da solo
- [ ] la 0.60.0 a batteria
- [ ] co-op

### 23.14 Versione 0.61.0: negozio di coltivazione, spazzatura e gabbiani: fatta e approvata il 2 gennaio 2027

- **Il Germoglio, del gioco:** schermata, carrello, pagamenti, gradi, merce e prezzi. L'elenco si legge dai due ferramenta di Hyland Point (coltivazione, confezioni, attrezzi, stazioni), con vasi, lampade e rastrelliere di Oscar. **Nostro:** il banco in Via Aldobrandeschi, l'insegna, la commessa Ersilia, l'orario 8:00-20:00. Gli arredi restano al Rigattiere.
- **Posto del negozio:** scelto per ultimo, a città finita, lontano dalle strade delle auto della polizia. Nessun cliente ha cambiato casa.
- **Spazzatura, del gioco:** gli oggetti, le probabilità di ciascuno, la raccolta, l'invio agli altri giocatori, il salvataggio, e la regola di un quinto per notte. **Nostro:** i punti e il momento. Il gioco riempie grandi rettangoli, che qui coprirebbero soprattutto l'interno delle case. Voce `LitterMost`.
- **Limite del gioco:** oltre 2000 rifiuti ne cancella uno a caso. Noi ci fermiamo a 1900 in tutto.
- **Collisioni:** il terreno è sottile e alcune sigarette lo attraversavano durante gli scatti del gioco. Dentro Grosseto i rifiuti usano le collisioni continue di Unity.
- **Gabbiani, del gioco:** stormo, uccelli, volo, versi. **Nostro:** tre copie a 24 metri d'altezza, accese solo quando il giocatore è in città. Voce `GullFlocks`.

Provata in gioco sulla 0.4.9f5, un giocatore, slot di prova. Spostamenti, acquisti, pulizia e notte con comandi di prova:
- [x] Ersilia al banco, insegna, 32 articoli in lista; comprati vasi e una lampada, con i soldi scalati dal conto
- [x] primo riempimento: 398 pezzi; toltine 150, la notte ne riporta 80
- [x] salvataggio e ricarica: i rifiuti restano dov'erano e le strade non si riempiono di nuovo
- [x] 600 pezzi di prova con le collisioni continue: nessuno attraversa il terreno
- [x] gabbiani sopra Piazza Dante
- [x] fotogrammi in Piazza Dante con rifiuti e gabbiani: 62-64 al secondo, come nella 0.60.0 (62-65); a Hyland Point 48
- [x] lo stesso salvataggio si apre senza la mod; gli errori sono solo i dipendenti di Grosseto, come prima
- [x] con tasti e mouse: dialogo con Ersilia, carrello, ordine rifiutato a tasche piene, bustina comprata
- [ ] raccogliere i rifiuti con i tasti del gioco
- [ ] i versi dei gabbiani: non ascoltati
- [ ] co-op
