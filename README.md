# Grosseto, mod per Schedule I

Clienti che suonano alla porta, messaggi della polizia, due gatti, un video poker e il centro storico di Grosseto da visitare.

Versione 0.16.0, provata con Schedule I 0.4.8f10 e, più brevemente, 0.4.9f5 (IL2CPP), MelonLoader 0.7.3 e S1API.Forked 3.3.0, in giocatore singolo. **Il co-op è scritto ma non è mai stato provato con due PC.** Con altre versioni del gioco la mod potrebbe non funzionare.

## Installazione

1. **Fai una copia dei salvataggi**: `%USERPROFILE%\AppData\LocalLow\TVGS\Schedule I\Saves`.
2. Installa [MelonLoader](https://melonwiki.xyz) 0.7.3 e avvia il gioco una volta, poi chiudilo.
3. Installa S1API.Forked 3.3.0, seguendo le sue istruzioni.
4. Copia `GrossetoMod.dll` nella cartella `Mods` del gioco.

In co-op tutti devono avere gli stessi file: con versioni diverse la mod si spegne su chi non è host.

## Cosa aggiunge

- **Clienti a domicilio.** Otto clienti, ognuno con gusti, soldi e modi suoi, scrivono sul telefono. Puoi accettare, chiedere di più, rimandare o rifiutare. Se accetti scegli dove, poi il cliente viene alla porta: avvicinati e premi E.
- **Numeri sconosciuti.** Dopo i primi 5 giorni qualche messaggio può venire dalla polizia. Le trappole hanno sempre almeno due indizi. Se accetti, arriva una retata: 30 secondi di sirene, poi la polizia porta via il 70% della merce e il 50% dei contanti nei contenitori di quella proprietà. Se segnali un messaggio della polizia ricevi 50 XP.
- **Gatti.** Uno Sphinx e un Siamese randagi aspettano in centro a Grosseto. Si adottano con E. Serve una ciotola (ferramenta) con del cibo (Gas-Mart): un gatto senza cibo per un giorno scappa, e hai tre giorni per ritrovarlo.
- **Video poker.** Compra il portatile in ferramenta, posalo e premi E.
- **Grosseto.** Il centro storico dentro le mura, in scala ridotta: si raggiunge con l'autobus, dal cartellone della pensilina vicino al parcheggio di Downtown. In Via Galilei c'è un appartamento in vendita a $15.000, che si paga dal conto in banca. La città è anche sulla mappa del telefono.

- **Hashish (in costruzione).** Ogni cima di weed raccolta lascia anche uno scarto, della stessa qualità. Quelli dei botanici finiscono nel contenitore di destinazione del vaso, o in quello delle provviste, se c'è posto. In ferramenta trovi le tre macchine:
  1. **Setaccio**: prepara fino a 20 scarti alla volta. Trascinalo a destra e a sinistra.
  2. **Pressa manuale**: con 5 weed e 10 scarti setacciati fa da 2 a 6 pezzi di hash, secondo la qualità. Metti il pacchetto sotto la piastra, poi tieni nel verde il calore (manopola) e la pressione (leva). Una pressata perfetta dà un pezzo in più, una scarsa uno in meno.
  3. **Pressa automatica** (dal grado Enforcer): stesse dosi, ma mette in coda fino a 8 cicli da un'ora di gioco e lavora da sola, anche mentre dormi. Niente minigioco, quindi niente pezzo in più. Una varietà e una qualità alla volta; va svuotata prima di riprenderla.

  L'hashish vale il doppio del suo weed, ne eredita gli effetti, si imballa, si vende e si usa. Mettilo in vendita dall'app Prodotti. I dipendenti non usano queste macchine. Puoi anche lavorarlo nella stazione di miscelazione del gioco: resta hashish, con gli effetti nuovi e il doppio del prezzo di un weed uguale.

## Impostazioni

`UserData\GrossetoMod.cfg`, nella cartella del gioco. Il file nasce al primo avvio con la mod. **Modificalo a gioco chiuso**: uscendo, il gioco lo riscrive. In co-op per clienti, retate, gatti e casa contano i valori dell'host.

| Voce | Predefinito | Significato |
|---|---|---|
| `Language` | `it` | lingua dei testi: `it` o `en` |
| `EnableMap`, `EnableClients`, `EnablePoliceSting`, `EnablePets`, `EnableVideoPoker`, `EnableHash` | `true` | accende o spegne ogni parte |
| `ClientsMaxActive` | 2 | clienti in ballo insieme |
| `ClientsMessagesPerDay` | 4 | richieste al giorno, al massimo |
| `ClientsWaitPercent` | 100 | attesa alla porta: 100 vale da 40 a 120 minuti di gioco, secondo il cliente |
| `StingPercent` | 10 | messaggi della polizia ogni 100 richieste (altrettanti sono di clienti veri con un numero sconosciuto) |
| `StingQuietDays` | 5 | giorni iniziali senza trappole |
| `DaysBetweenRaids` | 4 | giorni minimi tra due retate |
| `RaidWarningSeconds` | 30 | secondi reali dalle sirene al sequestro |
| `RaidGoodsPercent`, `RaidCashPercent` | 70, 50 | quanto viene sequestrato |
| `ReportReward` | 50 | XP per una segnalazione giusta |
| `SphinxHungerHours`, `SiameseHungerHours` | 24, 36 | ore di gioco da sazio a digiuno |
| `CatRunAwayHours` | 24 | ore a digiuno prima della fuga |
| `CatLostDays` | 3 | giorni per ritrovarlo |
| `PetsCanDie` | `true` | se non lo ritrovi muore; con `false` lo adotta un'altra famiglia |
| `FlatPrice`, `LaptopPrice`, `CatBowlPrice`, `CatFoodPrice` | 15000, 400, 20, 8 | prezzi |
| `HashPriceMultiplier` | 2 | valore dell'hashish rispetto al suo weed; i tipi già creati tengono il loro prezzo |
| `SievePrice`, `ManualPressPrice`, `AutoPressPrice` | 150, 800, 3000 | prezzi delle macchine |
| `AutoPressMinutes`, `AutoPressQueue` | 60, 8 | pressa automatica: minuti di gioco per ciclo e cicli al massimo in coda |
| `SieveSwings`, `ManualPressSeconds` | 10, 12 | durata dei due lavori: passate del setaccio e secondi da tenere nel verde |
| `DebugMode` | `false` | tasti di prova: usali solo su una copia della partita |

Spegnere una parte non cancella i suoi dati: riaccendendola li ritrovi. Con `EnableMap` spento l'appartamento resta tuo con i suoi mobili, ma non ci puoi andare; i gatti che vivevano lì si spostano nella tua prima proprietà.

## Togliere la mod

**Se hai comprato l'appartamento, prima svuotalo.** La partita si carica anche senza la mod, ma appena la salvi l'appartamento e i mobili al suo interno vanno persi, insieme agli oggetti della mod. Fai prima una copia dei salvataggi.

Poi cancella `Mods\GrossetoMod.dll` e, se vuoi, `UserData\GrossetoMod.cfg`.

## Limiti conosciuti

- Non si entra negli edifici di Grosseto, tranne l'appartamento, la Fortezza e il chiostro di San Francesco.
- L'appartamento non ha dipendenti, consegne o acqua.
- A Grosseto non piove e non ci sono pattuglie.
- Clienti in visita e gatti non compaiono sulla mappa del telefono.
- Con il controller il pulsante per cambiare mappa non si può premere.
- Se la centrale è vuota, gli agenti della retata vengono presi dalle pattuglie a piedi che nessun giocatore vede, e alla fine riprendono il giro. Se non ci sono neanche quelle, alla porta arrivano meno di tre agenti o nessuno; sirene e sequestro ci sono comunque.
- Il primo viaggio a Grosseto ferma il gioco per 3-4 secondi. Se possiedi l'appartamento succede al caricamento.
- Le retate non toccano ciò che hai addosso, i vasi e le macchine.

## Se qualcosa non va

Una parte che va in errore si spegne da sola fino al caricamento successivo, le altre continuano. L'errore è in `MelonLoader\Latest.log`, nella cartella del gioco: copialo prima di riavviare, perché ogni avvio lo riscrive.

## Compilare

Serve .NET SDK 8 e il gioco installato con MelonLoader e S1API.

```
dotnet run -c Release --project tests/GrossetoMod.Tests
dotnet build src/GrossetoMod -c Release
```

Il secondo comando copia la DLL in `Mods`; aggiungi `-p:Deploy=false` per non farlo. `tools/pack.ps1` esegue i test e crea il pacchetto in `dist`.

Crediti e licenze: [CREDITS.md](CREDITS.md).

## In English

Clients who come to your door, police stings by text message, two cats, a video poker laptop and the old town of Grosseto (Italy) to visit by bus. Tested in single player with Schedule I 0.4.8f10 and, more briefly, 0.4.9f5 (IL2CPP), MelonLoader 0.7.3 and S1API.Forked 3.3.0; **co-op is written but has never been tested on two PCs**.

Back up your saves, install MelonLoader and S1API.Forked, then copy `GrossetoMod.dll` into the game's `Mods` folder. For English texts set `Language = "en"` in `UserData\GrossetoMod.cfg` while the game is closed. Before removing the mod, empty the flat in Grosseto: saving without the mod deletes the flat and its furniture.
