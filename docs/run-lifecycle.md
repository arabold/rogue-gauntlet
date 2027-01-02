# Runs, saving and permadeath

A run starts from the menu in one of four save slots with a chosen [class](character-classes.md), opens with the [storybook and 3D entrance cutscenes](cutscenes.md), descends floor by floor through six realms over 25 depths with a [shop](shops.md) on the first floor of each realm after the first, and ends either when the hero dies or when they defeat the Horned Demon on Depth 25 and shatter the [World-Anchor](cutscenes.md). [Game design](game-design.md#core-gameplay-loop) owns the full run structure.

## When a run saves

There is no save on demand. `GameSession` writes the run to its slot only:

- **On arrival at a floor:** the first floor of a new run and every floor reached by stairs, behind the [depth card](user-interface.md#in-run-screens) before it reveals the floor. Arrival is the one regular checkpoint; saving more often would need a cheaper capture first.
- **When the player leaves the game:** **Save & Quit** on the run menu's System tab, and closing the window (`NotificationWMCloseRequest`, which macOS also sends for Cmd+Q). Leaving abandons the hero's current action before capturing, since loading restores a neutral stance anyway. A save that fails keeps the player in the game.

Between leaving a floor and arriving on the next, a save writes the hero as captured on departure, without a position, so loading places them at the next floor's arrival. There is no quit without saving: reloading an earlier arrival is not a way out of a bad fight. A forced quit (a crash or killed process) still falls back to the last arrival.

## Death

The hero's death (`HealthComponent.Died`) emits `SignalBus.PlayerDeath`. The session then, at once:

- replaces the slot's save with a record of the fallen run: `SaveGame.Outcome` becomes `RunOutcome.Died`, keeping the seed, class, depth reached, the hero's final stats (level, gold) and the run's [statistics](specs/run-statistics-plan.md) (what killed the hero, time played in unpaused game time, tallies per floor), and dropping the floors and inventory. If that write fails, the slot is deleted instead, so the run can never resume;
- marks the run over (`IsRunOver`), after which nothing saves it and stairs no longer travel. A death while the depth card comes up for the stairs stays on the floor it left.

Monsters finish the attack they are in, then drop the dead hero as a target and wander off.

After a short delay (`Main.DeathScreenDelay`) the gameplay scene pauses under the death screen, which reports the record, its cause of death and [statistics](specs/run-statistics-plan.md#end-screen), and returns to the menu. The near-death red stays behind it but its heartbeat stops ([screen effects](screen-effects.md#gameplay-wiring)). The run menu cannot open over a dead hero.

In the menu's Runs screen, a fallen run's card reads "Fell on Depth N". Pressing it opens the same death screen instead of the run; `GameSession.LoadGame` refuses any save that is not in progress. A new run takes the first free slot; when all four hold runs, the player picks one to replace after a confirmation ([front end](user-interface.md#front-end)). Because the record keeps the seed and class, restarting the same run from depth 1 (`StartNewGame(slot, classId, seed)`) is possible without new save data.

Running `main.tscn` directly, without a game, shows the same death screen but writes nothing. The debug **Restore health** revives the hero before the screen appears; in a real game the run stays over.

## Victory

Defeating the Horned Demon on Depth 25 unseals the Anchor Chamber (`anchor_chamber`), where interacting with the `WorldAnchor` emits `SignalBus.RunVictory` and freezes gameplay for the shatter climax. `GameSession` handles `RunVictory` identically to death's non-resumable persistence:

- it snapshots the hero's worn armor for the Closing Dawn bookend (`VictoryInventory`) and overwrites the slot with `SaveGame.Outcome = RunOutcome.Won` (depth 25, seed, class, stats and the run's statistics), setting `IsRunOver` so nothing can resume or overwrite it;
- after the chamber climax delay, an active run plays `closing_dawn_cutscene.tres` and presents the Victory Record, with the same statistics, on `DeathScreen`, whose dismissal returns to the main menu;
- in the menu's Runs screen, a victorious slot displays `"Conquered Depth 25"` and opens its Victory Record when selected.

## Saves and versions

What a save contains, and why floors are saved as deviations from their seed, is in [randomness and seeds](randomness-and-seeds.md#saved-world-differences). Saves carry `SaveGame.CurrentVersion`; any other version requires a new run and is never migrated.

`RunLifecycleTest` covers these paths against a scratch save folder (`SaveService.SaveDirectory`) instead of the real slots.
