# Area grafica (ramo `grafica`)

Come è fatto e come si vede Grosseto: forme, materiali, oggetti, cielo, vegetazione, suoni d'ambiente, prestazioni del disegno.

**Leggi:** `STYLE.md` per intero; `PLAN.md` 2.5, 14, 15, 21, 23.4, 23.5, 23.13, 23.14.

## File

- `Core/Map/`: `Ads`, `Canapone`, `Cathedral`, `Churches`, `Country`, `Cover`, `Covered`, `Facade`, `Flat`, `Fortress`, `Furniture`, `Hall`, `Hydrants`, `Ladders`, `MapLayout`, `MapMesh`, `Meadow`, `Memorials`, `Model`, `Monuments`, `OldTown`, `Outline`, `Paint`, `PaintShop`, `PiazzaDante`, `PortCrates`, `ProvincePalace`, `Rain`, `Rampart`, `RealShops`, `Recyclers`, `RoofTiles`, `Shed`, `ShopWindow`, `Signs`, `SkateShack`, `Stalls`, `StreetLife`, `Streets`, `TownHouse`, `WallSpots`, `WideStreets`, `Estate`, `PoliceHouse`
- `Game/`, città: `TownWorld`, `TownPlan`, `TownSkin`, `TownSky`, `TownRain`, `TownWild`, `TownProps`, `TownModels`, `TownPhysics`, `TownGulls`, `TownShutter`, `Fittings`, `CurfewBoards`, `BoardPrices`
- `Game/`, modelli: `Shapes`, `LoftMesh`, `MeltedMesh`, `BagModels`, `PillModels`, `PoppyModels`, `ScrapModels`, `StationModels`, `StationPieces`, `CatBody`, `Dreadlocks`, `Shawl`, `OwnFace`
- `Modules/MapModule`
- `Debugging/FrameMeter`, `tools/`, `Data/map.json`, `Data/ads.png`

## Test

`MapTests`, `ModelTests`, `GlitchTests`, `RoofTests`, `RoomTests`, `CountryTests`, `PlayedTown`

## Confini

- Spostare porte, banchi o strade cambia case dei clienti, ronde e percorsi delle auto: si segnala a `logica-npc` e si rifanno i suoi test (`CarTests`, `RoundsTests`, `ClientTests`).
- Un oggetto nuovo che si compra o si usa è di `gameplay`; qui c'è solo il suo aspetto.

## Regole dell'area

- Prima il modello o il materiale del gioco, copiato a partita aperta; si disegna solo ciò che manca.
- Provare anche le prestazioni, pure in una partita appena iniziata (grado zero), con il gioco caricato del tutto.

## Da controllare

- Le sedie del bar in Piazza Dante in una foto di prova sembravano un groviglio scuro: non verificato.
- I versi dei gabbiani non sono stati ascoltati.
- A Hyland Point la mod costa ancora circa 4 ms a fotogramma.
