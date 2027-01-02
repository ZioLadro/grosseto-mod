# Area menu e UI (ramo `menu-ui`)

Tutto ciò che si apre o si legge sullo schermo: finestre, portatile e i suoi giochi, telefono, mappe, diario, prompt, ritratti, testi.

**Leggi:** `PLAN.md` 2.1, 18, 22.2, 22.7, 23.3, 23.11; `STYLE.md` «Regole per le parti nuove».

## File

- `UI/` per intero: `AttentionView`, `AutoPressScreen`, `BlackjackView`, `CardView`, `CasinoWindow`, `CatScreen`, `CatalogueScreen`, `CornerMap`, `Debts`, `InfluencePopup`, `LaptopScreen`, `Look`, `PhoneFace`, `PhoneMap`, `PhoneWindow`, `PillJob`, `Portrait`, `RaidReportScreen`, `RenovationScreen`, `RideTheBusView`, `Sfx`, `Siren`, `SlotView`, `StationJob`, `StationScreen`, `StationSlots`, `SuitSprites`, `SurgeryScreen`, `TownQuests`, `Ui`, `VideoPokerView`, `Wallpapers`
- Schermate copiate dal gioco: `Game/` `TownShop`, `PawnDesk`, `PaintYard`, `LooksScreen`, `PhoneApps`, `Workbench`
- Pagine, prompt e immagini: `Game/` `ExportPage`, `TutorialPage`, `HiddenTalk`, `UsePrompt`, `ReachBox`, `ClipboardPaper`, `PlayerControl`, `PhotoStudio`, `ItemPhotos`, `CasinoPieces`
- Giochi del portatile: `Core/Casino/`, `Core/Poker/`; `Modules/VideoPokerModule`
- Mappe: `Core/Map/` `SmallMap`, `TownChart`, `TownNames`, `AerialView`

## Test

`CasinoTests`, `PokerTests`, `SmallMapTests`, `LocalizationTests`

## Confini

- Regole, prezzi e stato stanno in `gameplay` o `logica-npc`: la schermata li legge e non li ricalcola.

## Regole dell'area

- Prima la schermata del gioco; se non c'è, la si copia dalla più vicina, con i suoi font e le sue forme (`Look`).
- Ogni testo in `it.json` e `en.json`.
- Finestre nostre: il giocatore si ferma e il mouse si libera (`PlayerControl`), Esc chiude.

## Aperti

- Ricerca e filtro nell'app prodotti: solo dopo il sì dell'utente.
