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
- **a Grosseto non piove mai**: il meteo del gioco copre solo Hyland Point e il cielo resta sereno. Nessuno pattuglia la città, e gli agenti chiamati da Hyland Point non ci arrivano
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
- [ ] in certe ore, soprattutto a metà mattina, il gioco manda quasi tutti gli agenti di pattuglia: 5 retate su 7 della prova si sono svolte con sirene e sequestro ma senza agenti alla porta, le altre 2 con uno solo
- [x] DLL finale provata in gioco (28/12/2026, un giocatore) su **Schedule I 0.4.9f5**: Steam ha aggiornato il gioco il 27/12 alle 04:22, dopo le altre prove. Compila senza modifiche. Provati portatile, viaggio, mappa sul telefono, visita e consegna nell'appartamento, retata con tre agenti alla porta, salvataggio e ricaricamento: nessun errore della mod. Fotogrammi 81 con la città e 87 senza (−7%)
- [ ] sulla 0.4.9f5 non ripetuti: 30 minuti di gioco, prova con i moduli spenti, adozione dei gatti, partita caricata senza la mod
- [x] 0.13.1: con la centrale vuota la retata prende gli agenti dalle pattuglie a piedi non viste dai giocatori; alla fine riprendono il giro, o rientrano in centrale se il turno è finito. Provato sulla 0.4.9f5, un giocatore, retata di prova al camper: centrale svuotata apposta, tre agenti di pattuglia alla porta, due hanno ripreso il giro e uno è rientrato
- [x] 0.13.1: l'avviso sui clienti mancanti compare solo se mancano ancora dopo 20 secondi
- [x] `README.md`, `CREDITS.md`, pacchetto con `tools/pack.ps1`
- [ ] non provato: co-op con due PC; per questo la versione non è ancora 1.0
