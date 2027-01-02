# Area gameplay (ramo `gameplay`)

Che cosa si può fare e con quali regole: vendite, prodotti, macchine, negozi, oggetti, proprietà, missioni, bilanciamento.

**Leggi:** `PLAN.md` 5, 10.1, 11, 13, 16.2, 16.3, 19, 20, 22, 23.2, 23.6, 23.9, 23.10, 23.14.

## File

- Prodotti e lavorazioni: `Core/Hash/`, `Core/Pills/`, `Core/Drugs/`, `Core/Clients/HashTaste`, `Core/Clients/PillTaste`; `Game/` `NewProducts`, `HashProducts`, `PillProducts`, `HeroinProducts`, `DrugBase`, `DrugHighs`, `WeedScraps`, `PoppyItems`, `PoppyWorks`, `StationItems`, `StationRecipes`, `StationTasks`, `AutoPresses`, `PillTask`; `Modules/` `HashModule`, `PillsModule`, `HeroinModule`, `AutoPressing`
- Negozi ed economia: `Core/Shops/`; `Game/` `TownSupplier`, `TownDrops`, `DropBox`, `TownAtm`, `TownRecyclers`, `Sales`, `PackedGoods`; `Modules/` `ShopsModule`, `ShopCounter`, `SupplierModule`, `ServicesModule`, `BusinessModule`, `ExportModule`, `SurgeonModule`, `Core/Export/`, `Core/Looks/`
- Oggetti: `Core/Gear/`, `Core/Phone/`; `Game/` `BagItems`, `BagSlots`, `SmgItem`, `VacuumItem`, `PowerbankItem`, `LaptopItem`, `PetItems`; `Modules/` `BagsModule`, `SmgModule`, `VacuumModule`, `BatteryModule`
- Proprietà e case: `Core/Homes/FlatSale`, `Core/Homes/Rooms`; `Game/` `EstateProperty`, `EstateDoor`, `HomeDeals`, `HomeDoors`, `Evidence`, `TownLadders`, `TownTravel`, `SafePosition`; `Modules/` `EstateDesk`, `RenovationModule`
- Città che reagisce: `Core/Damage/`, `Core/Graffiti/`, `Core/Map/Litter`; `Game/` `LooseThings`, `StreetGlass`, `BulletMarks`, `BurstHydrants`, `TownWalls`, `TownLitter`; `Modules/` `StreetsModule`, `GraffitiModule`, `MuralOrders`
- Clienti, trattative e gatti (regole): `Core/Clients/` `ClientsState`, `GameClock`, `HomeVisits`, `Partnership`; `Core/Pets/` `PetDesk`, `PetsState`, `Luck`; `Modules/` `ClientsModule`, `DealerModule`, `PetsModule`
- Missioni: `Core/Tutorials/`; `Game/` `TutorialFacts`; `Modules/TutorialModule`
- `Data/clients.json`

## Test

`BalanceTests`, `HashTests`, `HighTests`, `PillTests`, `PoppyTests`, `StationTests`, `ShopTests`, `SupplierTests`, `ExportTests`, `GearTests`, `BatteryTests`, `FlatTests`, `DamageTests`, `GraffitiTests`, `MuralTests`, `LitterTests`, `PartnerTests`, `PetTests`, `SurgeryTests`, `TutorialTests`

## Confini

- Come un personaggio si muove o decide è di `logica-npc`; che cosa vende, paga o regala è qui.
- La finestra di una funzione è di `menu-ui`; le sue regole sono qui, in `Core`.

## Regole dell'area

- Prezzi, gradi e condizioni come quelli del gioco; ciò che si compra dipende dal grado.
- Ingredienti e passaggi delle droghe sono di fantasia, come nel gioco.

## Aperti

- Raccolta dei rifiuti con i tasti del gioco: non provata.
- Co-op: mai provato con due PC.
- Missioni introduttive: si aspettano i dettagli dell'utente.
