# Grosseto, mod per Schedule I: contesto comune

Mod MelonLoader (Harmony, IL2CPP) per Schedule I. `PLAN.md` è il documento principale, `STYLE.md` lo stile grafico, `README.md` quello per chi gioca.

## Quale contesto leggere

Controlla il ramo (`git branch --show-current`) e leggi **solo** la scheda della tua area:

| Ramo | Area | Scheda |
|---|---|---|
| `grafica` | città, modelli, materiali, cielo, prestazioni del disegno | `docs/areas/grafica.md` |
| `gameplay` | regole, economia, prodotti, attività, missioni | `docs/areas/gameplay.md` |
| `logica-npc` | personaggi: dove vanno, che cosa decidono, polizia, banda | `docs/areas/logica-npc.md` |
| `menu-ui` | schermate, telefono, portatile, mappe, testi a schermo | `docs/areas/menu-ui.md` |
| `main` | integrazione e versioni: qui si uniscono i rami | questo file |

Di `PLAN.md` leggi le sezioni indicate nella scheda, non tutto.

## Regole per tutti

- Rispondere in italiano; codice e identificatori in inglese.
- Non inventare API del gioco. Non dire che funziona ciò che non è stato provato.
- Prima il gioco: si usano i suoi sistemi e le sue schermate; le nostre solo dove non ne ha (`PLAN.md` 22.2).
- Si modifica solo Grosseto. Mai cambiare un materiale del gioco: si copia.
- Non modificare i file del gioco, e non mettere nella repo codice decompilato o file estratti.
- Proteggere i salvataggi: copia prima delle prove; senza la mod la partita deve caricarsi.
- Ogni funzione è un modulo che si spegne. Numeri in `MelonPreferences`, testi in it e en, in co-op decide l'host.
- Logica pura in `GrossetoMod.Core`, con test. Il gioco si tocca solo da `Game/`.
- Comandi di debug solo con `DebugMode`.

## Comandi

```powershell
dotnet run --project tests/GrossetoMod.Tests
```

```powershell
dotnet build src/GrossetoMod -c Release -p:Deploy=false
```

Senza `-p:Deploy=false` la build copia la DLL nella cartella `Mods` (a gioco chiuso).

## File comuni

Non sono di un'area sola: `GrossetoMod.cs`, `ModConfig.cs`, `Session.cs`, `Localization/*.json`, `Core/Localization`, `Core/Modules`, `Core/Net`, `Game/GameApi.cs`, `Game/SteamChannel.cs`, `Game/Found.cs`, i file `*Save.cs`, i test `ModuleHostTests` e `NetTests`, `PLAN.md`, `README.md`.

- In un ramo si **aggiunge** soltanto (voci, chiavi, metodi), senza riordinare o riformattare: così i rami si uniscono senza conflitti.
- Un cambio che altera il comportamento di un file comune, o di un file di un'altra area, si segnala nel messaggio di commit.
- I numeri salvati o mandati in rete non si rinumerano mai.

## Come si lavora con i rami

1. Prima di cominciare: `git merge main` nel proprio ramo.
2. Commit piccoli nel ramo. **Il numero di versione non si cambia nei rami**, e non si tocca `compiled/`.
3. A lavoro provato: si unisce il ramo in `main`, uno alla volta, e lì si assegnano versione, sezione di `PLAN.md`, README e pacchetto (`tools/pack.ps1`).
4. Approvazione dell'utente, poi push. Senza approvazione non si pubblica.

Una cartella tiene un ramo solo. Per lavorare a due aree insieme serve un worktree per ognuna, per esempio:

```powershell
git worktree add ..\grosseto-grafica grafica
```

Il gioco installato è uno solo: le prove in gioco si fanno una alla volta.
