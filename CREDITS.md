# Crediti e licenze

Pianta di Grosseto: © OpenStreetMap contributors, dati disponibili con licenza Open Database License (ODbL) 1.0, https://www.openstreetmap.org/copyright. `map.json` (nel sorgente `src/GrossetoMod/Data/map.json`, nel pacchetto accanto a questo file) è un database derivato e resta sotto la stessa licenza.

Nient'altro nella mod viene da terze parti.

| Risorsa | Origine |
|---|---|
| Gatti (Sphinx e Siamese): modelli, ossa, animazioni | generati dal codice, `Game/CatBody.cs` e `Game/LoftMesh.cs` |
| Grosseto: palazzi, monumenti, strade, mura, alberi, arredo | generati dal codice, `GrossetoMod.Core/Map/` |
| Manifesti, insegne e scritte di Grosseto (`ads.png`) | originali, disegnati in `tools/Ads/ads.html`; i marchi sono inventati; 192 insegne portano il nome di negozi veri di Grosseto (dati OpenStreetMap ed elenchi pubblici, `tools/Ads/signs.js`), ridisegnate da zero: colori e lettere a volte ricordano quelle vere, ma nessun logo e nessuna foto è copiato, e non c'è alcun legame con loro; caratteri installati sul PC di sviluppo, nel pacchetto c'è solo l'immagine |
| Texture di muri e strade, erba, cespugli, gocce di pioggia, bidoni, panchine, auto a Grosseto | presi dal gioco installato mentre gira; nella mod non ce n'è copia |
| Ciotola e portatile | generati dal codice, `Game/PetItems.cs` e `Game/LaptopItem.cs` |
| Icone, ritratti dei contatti, carte | disegnati dal codice, `UI/` |
| Suoni (miagolio, fusa, campanello, sirene, poker) | sintetizzati dal codice, `UI/Sfx.cs` |

Librerie usate ma non distribuite con la mod: MelonLoader, Harmony, S1API.Forked 3.3.0. Nessun file estratto da Schedule I è incluso.
