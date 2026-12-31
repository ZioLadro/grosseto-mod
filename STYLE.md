# Stile grafico: Hyland Point come modello

Misure prese nel gioco 0.4.9f5 a partita aperta (fase C1): 71.599 oggetti disegnati, 3.091 materiali. Servono a costruire Grosseto con la stessa mano. Hyland Point non viene mai modificata: i suoi materiali si leggono o si copiano.

## Shader e materiali

| Cosa | Shader | Note |
|---|---|---|
| Quasi tutto | `Universal Render Pipeline/Lit` | 2.193 materiali; lucidità e metallo a zero, riflessi e bagliori spenti |
| Muri, pavimenti, legno | `Shader Graphs/WorldspaceUV_New` | 197 materiali su 16.041 oggetti; la texture segue la posizione nel mondo, così la densità è sempre uguale |
| Mattoni, stucchi, intonaci | `Shader Graphs/ScheduleOne_Lit_Triplanar` | |
| Strade e marciapiedi | `Schedule1/Ground Array`, `Schedule1/ScheduleOne_Ground`, `GroundWet` | |
| Terreno | `Universal Render Pipeline/Terrain/Lit` | erba, terra, ghiaia, fondale |
| Cielo | `SkyMat` | nebbia spenta, luce ambiente a tre colori, visibilità 3.000 m |

**A Grosseto:** `Universal Render Pipeline/Lit` con le texture del gioco. Le vie del centro sono oblique e lo shader per posizione deformerebbe i mattoni: le coordinate si calcolano lungo ogni muro, con la stessa densità.

## Densità delle texture

Metri coperti da una ripetizione (1 diviso il valore `_Tiling` del gioco).

| Materiale | Texture del gioco | Metri | A Grosseto |
|---|---|---|---|
| Mattone | `Brick albedo` | 1 | palazzi, chiese, mura |
| Cemento | `concrete` | 1,33 | pietra |
| Marciapiede | `Concrete_Sidewalk_B` | 2,86 | pedana di Piazza Dante, piazze, bordi |
| Masselli | `tilepath` | 1,33 | piazza e spazi tra le case |
| Lastre irregolari | `Granite Crazy Paving` | 1,33 | vie del centro |
| Asfalto | `TCom_AsphaltCloseups` | 1,33 | strade fuori le mura, vialetti in ghiaia |
| Legno | `wood` | 1 | travi |
| Marmo | `marble` | 1 | Duomo, statue |
| Intonaco | `Plaster1` | 3 | case |
| Erba | `Terrain grass` | 2 | prati e campi |
| **Coppi** | nuova, disegnata dalla mod | 1,6 | tetti: nel gioco non esiste nulla di simile |

Le texture sono fotografiche ma sbiadite, quasi grigie: il colore viene dalla tinta del materiale.

## Colori

- Tinte scure e poco sature, componenti per lo più tra 0,25 e 0,6. Esempi: cemento `0.425, 0.39, 0.358`; cotto `0.538, 0.463, 0.449`; legno `0.31, 0.254, 0.208`; marciapiede `0.736, 0.711, 0.692`.
- Cemento e pietra sono le cose più scure; il bianco puro non esiste.
- I colori vivi stanno solo su insegne, manifesti, auto e distributori.
- **A Grosseto:** `Paint.Toned` toglie il 44% della saturazione e scurisce, di più le tinte chiare. Pietra e marmo scendono ancora. Le differenze tra le case restano, senza stonare.

## Proporzioni

- Porte: altezza 2,1 m (mediana, decimo e novantesimo percentile su 1.250 misure).
- Lampione: 4,2 m (strada 6,3 m). Panchina: 1,8 × 0,95 m. Cassonetto: 2,2 × 1,4 m. Paracarro: 1 m. Pubblicità delle fermate: 1,1 × 1,85 m.
- A Grosseto le aperture restano più alte (2,3-2,5 m) e i piani di 2,5-3,1 m: è il carattere del centro storico. Persone, panchine, bidoni e auto sono a grandezza del gioco.

## Arredo e usura

| In tutta Hyland Point | Quanti |
|---|---|
| Panchine | 51 |
| Lampioni | 60 alti e 29 bassi |
| Cassonetti | 26 |
| Bidoni e cestini | circa 50 |
| Barriere stradali | circa 40 pezzi |
| Fermate con pubblicità | 12 |
| Graffiti | circa 50 |

- Usura: macchie scure in basso e sotto i cornicioni (`grime stain`), crepe e schizzi a terra (`Decals 0001`, `0013`), erba nelle fughe dei marciapiedi.
- Pubblicità: marche inventate, battute secche, fondo pieno, una sola immagine grande.
- **A Grosseto:** stessi cassonetti, bidoni, panchine, casse, sacchi e auto, copiati a partita aperta (solo forma e materiali); pensilina con la «Cuke»; 13 manifesti, 12 insegne e 4 scritte originali in italiano.

## Regole per le parti nuove

0. Prima le schermate e i comportamenti del gioco: se una cosa esiste già a Hyland Point, a Grosseto funziona allo stesso modo, con la stessa schermata. Una schermata nostra solo dove il gioco non ne ha, copiata dalla più vicina (`PLAN.md`, 22.2).
1. Prima si cerca la texture o l'oggetto nel gioco; si disegna solo quello che manca.
2. Mai cambiare un materiale del gioco: copia, e la copia muore con la città.
3. Texture solo sulle superfici grandi; i dettagli piccoli usano la tavolozza a tinte piatte.
4. Nessun file estratto dal gioco nel progetto o nel pacchetto.
5. Se una texture manca dopo un aggiornamento del gioco, resta la tinta piatta e il log lo dice.

## Banchi e interni

Misure prese nelle stanze di Hyland Point. Le tinte sono quelle del gioco e si usano così come sono (`Paint.Indoors`), senza `Paint.Toned`.

| Cosa | Texture del gioco | Metri | A Grosseto |
|---|---|---|---|
| Pareti | `Plaster_Wall_Painted01` | 2 | tutte; zoccolo verde o grigio nei capannoni |
| Carta da parati | `floral-motif-wallpaper` | 1 | camera dell'appartamento |
| Assi | `Douglas Fir Staggered` | 1,25 | pavimento dell'appartamento, lungo i muri della stanza |
| Piastrelle | `Tile Albedo` | 1 | lavanderia, bar, cucina |
| Cemento | `Concrete_Floor_02` | 1,33 | laboratorio, officina, capannone, autolavaggio |
| Lamiera | `Aluminum sheet` | 1,33 | soffitto e travi del capannone, banchi di lavoro |
| Tavole | `Planks_A` | 2,5 | banchi, zoccolo del bar |
| Legno chiaro | `wood_lighter` | 1 | piani, cassette, battiscopa, travi, telai delle porte |

- Gli oggetti sono copie di quelli del gioco (`Core/Map/Model.cs`): prima gli oggetti dell'inventario e dell'arredo, sempre disponibili, poi i pezzi della mappa. Se uno manca non compare, e il log lo dice.
- Luce bianca al neon nei posti di lavoro, calda nelle case.
- Niente sulle caselle dei mobili, davanti alle porte o dove aspettano i dipendenti: lo controllano i test.
- Disegnati a mano solo dove il gioco non ha nulla: palo del barbiere, specchio, tavola dei tatuaggi, vassoio di anelli, macchina del caffè, vetrinetta, spazzole dell'autolavaggio.
- Ristrutturazione: il catalogo (`Core/Homes/Rooms.cs`) usa solo questi materiali. Le piastrelle per terra hanno la tinta al 76%: sotto i neon di una stanza grande sarebbero tutte bianche.

## Cielo e ora

Il gioco calcola cielo e luce dalla posizione della telecamera, e solo dentro la propria mappa (800 × 800 m). Per chi è a Grosseto la mod gli fa leggere la fermata di Hyland Point: stessa ora, stessa luce, stesso cielo.

## Vegetazione e pioggia

- Erba: forma `Grass_NormalTest`, materiale `InstancedGrass`, un ciuffo ogni 0,7 m circa, visibile entro 50 m come nel gioco. Mai sulle pendenze oltre i 45°.
- Chiome e cespugli: forma `Shrub_LOD1`, materiale `InstancedShrub`. I cipressi usano una copia con il colore a 0,45.
- Forme e materiali si cercano per nome nel gioco che gira e si usano in **copia**. Se mancano, sfere verdi e un avviso nel log.
- Tutto ciò che è a migliaia si disegna a gruppi, senza oggetti. Nei calcoli di ogni fotogramma si usano `System.Numerics` e una copia unica verso il gioco: ogni operazione sui vettori di Unity è una chiamata a IL2CPP.
- Campi: la texture dell'erba, tinta (`Stuff.Crops`), una ripetizione ogni 6 m.
- Pioggia: materiale `RainCapsuleMat`, strisce di 0,75 m, 15 m/s, un po' inclinate; quantità e colore dal meteo del gioco.
