# Area logica e AI dei personaggi (ramo `logica-npc`)

Chi abita e gira per Grosseto: comparsa, orari, percorsi, decisioni, reazioni, navigazione. Clienti, commessi, fornitori, polizia, Maremmani, autista, sconosciuti, gatti.

**Leggi:** `PLAN.md` 10.2, 10.5, 16.1, 17, 19.2, 22.8, 23.1, 23.7, 23.8, 23.11, 23.12.

## File

- Abitanti: `Core/Clients/` `ClientProfile`, `TownHomes`; `Core/Homes/Doorway`; `Core/Map/Meetings`; `Game/` `Clients`, `ClientBook`, `ClientNpc`, `TownPeople`, `Townsfolk`, `ClerkNpc`, `SkateSeller`, `FattoreNpc`, `SpezialaNpc`, `PartnerNpc`, `PortNpc`, `Recruiter`, `Cornered`, `Doorstep`
- Polizia: `Core/Police/`, `Core/Sting/`, `Core/Map/Lookouts`; `Game/` `TownOfficers`, `Patrols`, `CheckpointDuty`, `PoliceRadio`, `RaidCrew`, `TownCars`, `StrangerNpc`; `Modules/` `PoliceModule`, `AttentionModule`, `StingModule`, `UndercoverModule`
- Banda: `Core/Gang/`; `Game/` `BossNpc`, `RivalNpc`, `GangCrew`, `GangMen`, `GangPockets`, `GangQuest`, `GangShowdown`, `GangThefts`, `GangWriter`; `Modules/GangModule`
- Mezzi e percorsi: `Core/Driver/`, `Core/Map/RoadMap`, `Core/Map/Obstacles`; `Game/` `DriverNpc`, `TownVan`; `Modules/DriverModule`
- Gatti (movimento): `Core/Pets/` `PetMind`, `TownSpots`; `Game/` `Cat`, `CatBrain`, `CatPlaces`
- `Debugging/NavMeshProbe`

## Test

`AttentionTests`, `CarTests`, `ChartTests`, `ClientTests`, `CurfewTests`, `DriverTests`, `GangTests`, `PoliceTests`, `PolicingTests`, `RoundsTests`, `StingTests`

## Confini

- La forma di strade, muri e porte è di `grafica`: se un percorso non passa, si concorda lì.
- Premi, prezzi e quantità sono di `gameplay`.

## Regole dell'area

- L'host muove i personaggi; gli altri lo seguono.
- Agenti, scagnozzi e inseguimenti sono quelli del gioco: Hyland Point ne ha un numero fisso, le copie per Grosseto non devono toglierglieli.
- Gli identificativi dei personaggi nel salvataggio non cambiano.

## Aperti

- Inseguimento e arresto da parte delle tre coppie del coprifuoco: non provati.
- Una notte intera senza saltare le ore: non provata.
- Ronde in tregua: solo se richieste.
