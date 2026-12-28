# Run statistics

Status: all three slices and the end screen are built; PostHog is [later work](#later). This document settles what a run records about itself and where each number comes from.

## Today

- A run and a fallen run's record keep `RunStatistics`, one bucket per depth, and what killed the hero. The [end screen](#end-screen) sums it up after a death and a victory, and the debug menu's Statistics page shows all of it.
- The debug-only `PlaytestRecorder` writes every combat event to JSONL for `simulate.py playtest`. It answers balance questions afterwards, but is off by default, large, and unavailable to the game itself.
- Every hit already passes one place, `HurtBoxComponent.ResolveDamage`, which reports it on `SignalBus.CombatContactResolved` with its outcome and amount.
- Every hit carries a `DamageCredit` naming its source ([below](#naming-the-source-of-a-hit)).

## Decisions

- **Counters, not an event log.** The game keeps a small set of totals in every run and build. The JSONL recording stays the detailed tool for balance work.
- **One bucket per depth.** Every number is recorded for the floor it happened on; the run's numbers are the sum (the largest, for a maximum). Returning to a floor adds to its bucket.
- **Count, total and maximum.** Averages and percentages are computed when shown, so they stay correct when floors are combined.
- **Stable IDs, not names.** Monsters by `MonsterDefinition.Id`, spells and items by definition path. Screens look the names up, but the run notes the names of monsters it met (`MonsterNames`), as finding one later loads its whole definition, loot included.
- **The run owns it.** Statistics are saved with the run and kept in the fallen run's record. A crash loses them back to the last arrival, like the rest of the run.
- **Game time.** Durations count unpaused physics time.

## What is tracked

### Requested

| Statistic | Recorded | Definition |
| --- | --- | --- |
| What killed the hero | Cause, source, means, depth, and the damage of the last 10 s by source | The source of the lethal hit: "Skeleton Archer, by poison". The recap shows when something else did most of the work |
| Damage from each monster type | Hits, total, maximum | Health actually lost, after armor, guard and wards. Status ticks count in the total, not as hits, or poison would drag the average down |
| Damage to each monster type | Hits, total, maximum, kills | As above, so overkill does not count. Summoned variants stay apart in the data and combine under their monster on screen |
| Weapon use | Attacks, landed attacks, damage, kills per weapon | Share of all weapon attacks, per individual item (`Item.InstanceId`), so two axes stay apart. A dual-wield swing counts as a use of both; its damage goes to the main hand |
| Spell use | Casts, damage, kills per spell | A cast counts when it releases. Class moves are marked apart from crystal spells; scrolls count as items used |
| Gold | Found, sold for, spent, stolen, recovered; left at the end | Earned = found + sold for. Gold taken back from a thief is not earned twice |
| Secrets | Secret doors on the floor, found, opened | Missed = not found. Only visited floors count. Hidden trap plates are not secrets |
| Time per floor | Seconds, and seconds in combat | Unpaused, without loading. In combat: within 5 s of a hit given or taken |
| Distance | Meters | Ground speed over time, without pushes; teleports add nothing. Shown as miles at 1 unit = 1 m |
| Deadliness | Attacks, landed attacks | Attacks that hit at least one monster or nest, over attacks that reached their contact moment. A volley or cleave is one attack. Swings at nothing count as misses |
| Dodging | Dodges, threatened dodges, successful dodges, perfect dodges | See below |

**Dodging.** Counting only hits that passed through the roll would miss the usual success, rolling out of reach. A dodge is *threatened* when a monster within 8 m is attacking, or a monster's shot is in flight, as it starts. It is *successful* when none of those attacks hurts the hero; it counts as such from its start and is taken back if one does, so a save in between is whole. Success rate = successful / threatened, so rolling to travel faster does not change it.

### Added

| Group | Statistics | Why |
| --- | --- | --- |
| Other damage | Damage from traps, curses and the hero's own potions, by source | Without it, the monster numbers do not add up to the health lost |
| Defense | Hits blocked, parried, absorbed by a ward | The Knight's counterpart to dodging |
| Close calls | Lowest health; times below 20% and survived | Tension per floor, and a good line on the screen |
| Highlights | Largest hit dealt and taken, with source; critical hits | Screen material |
| Recovery | Health restored; healing items used, and left at death | Dying with five potions is a design signal |
| Loot | Chests opened and present, items picked up, used by type, identified | Loot density per floor |
| Exploration | Share of rooms entered | Tells rushing from exploring; puts missed secrets in context |
| Progress | Hero level on arrival and departure, per depth | Difficulty curve |
| Control lost | Seconds frozen, webbed, stunned or staggered | Frustration that damage does not show |
| Validity | Whether a debug tool changed the run | Keeps cheated runs out of the numbers |

Left out: attacks avoided by walking away, which need every monster attack followed to its end. The JSONL recording already measures them.

## How it is tracked

### Naming the source of a hit

Built in slice 1. A hit carries who caused it, captured when the attack, cast or effect *starts*, so it survives the monster, a weapon swap and a save.

```csharp
public enum DamageCause { Unknown, Hero, Monster, Trap, Curse, Item }

/// Who caused a hit and with what. Plain values: valid after the attacker is gone.
public readonly record struct DamageCredit(DamageCause Cause, string SourceId, string MeansId = "", string InstanceId = "");
```

| Hit | Source | Means |
| --- | --- | --- |
| Hero's weapon | `hero` | Weapon definition, with its instance |
| Hero's spell or class move | `hero` | `SpellDefinition` path |
| Monster's blow, shot or spell | `MonsterDefinition.Id` | Its spell, if any |
| Spikes, darts, blades | The trap's scene | |
| Volatility blast, health costs | The curse's ID | The cursed item |
| Potion or food | The item definition | |

- `DamageContext.Credit` and `EffectContext.Credit` carry it. `AttackController` captures it as an attack starts, `Projectile` keeps it from launch, and spells receive it through `SpellCastContext`.
- `ActiveBuff` keeps the credit of whoever set it, and `ActiveBuffSaveData` saves it. A stronger repeat takes over the credit, as it already takes over the effect.
- Acid trails and lingering fields pass their maker's credit to the effect they hold on the hero.
- `CombatContactFeedback.HealthLost` is what the hit really took; `Damage` includes overkill.
- Curse costs set health directly, so `CurseCost.Pay` reports what it took through the same `HealthComponent.DamageTaken` as a hit. Costs never go below 1 health; of the curses, only a Volatility blast can kill.
- A hit without credit is recorded as `Unknown` and warned about once per kind of source in debug builds. It is never guessed from a node name.

### Recording

```text
RunState.Statistics : RunStatistics            plain C#, saved
└─ Floors[depth] : FloorStatistics
   ├─ MonsterDealt / MonsterTaken / OtherTaken   id → DamageTally(Hits, Total, Max, Kills)
   ├─ Weapons / Spells / ClassMoves              id → UseTally: a DamageTally with Definition, Uses, Landed
   └─ gold, secrets, time, distance, dodges, …
   MonsterNames                                id → name, noted at the first blow
   Death : DeathReport                         null while alive
```

`RunStatisticsObserver`, a node in `main.tscn` beside `BestiaryObserver`, is the only writer. Gameplay code raises events and knows nothing about statistics; harnesses have no observer.

| Source | Feeds |
| --- | --- |
| `SignalBus.CombatContactResolved` | Damage dealt, kills, landed attacks, defense, highlights, dodge results |
| Hero's `AttackController.ContactReached` | Attacks per weapon; one cut short in its wind-up is none |
| Hero's `SpellCaster.Released` | Casts |
| Hero's `DodgeComponent.DodgeStarted`, `DodgePerfected` | Dodges, and the threats at that moment |
| Hero's `HealthComponent.DamageTaken` | Damage taken by source, the lethal hit and the price of curses included |
| `PlayerStats.GoldChanged(amount, reason)` | Gold. A thief carries coins of its own (`stolen_gold.tres`), so they count as recovered even after a save |
| Item signals | Items picked up, used and identified. One the hero dropped or was robbed of is not acquired again, also after a load |
| `SignalBus.DoorOpened` | Secret doors opened, each once |
| Hero's `HealthComponent.Healed` | Health restored |
| Physics tick | Time, distance, rooms entered, lowest health, close calls, control lost |
| `RunState.StatisticsCapturing`, on departure, save, death and victory | Secrets found, chests, rooms and the hero's level: read from the floor and hero, not counted, so they cannot drift |
| `DebugMenu.NoteRunChanged`, called by the debug tools | Validity; the only writer besides the observer |

Order at death: the lethal contact is reported only after `HealthComponent.Died` has already made `GameSession` write the fallen run, so the observer takes the hero's losses from the health component instead:

```text
HurtBoxComponent.ResolveDamage
└─ HealthComponent.TakeDamage(amount, hit)               sets LethalHit
   ├─ DamageTaken                                        the observer records the loss
   └─ Died → SignalBus.PlayerDeath
      └─ GameSession.OnPlayerDeath
         ├─ RunState.CaptureStatistics                   the observer adds the DeathReport from LethalHit
         └─ SaveService.Save(record with Statistics)
└─ CombatContactResolved                                 ignored: the hero is dead
```

Victory ends the recording: what happens while the Anchor breaks is not part of the run.

`SaveGame.Statistics` holds the data in a playable save and in an ended run's record. Play time is the sum of the floors.

### Playtests

`PlaytestRecorder` writes the floor's statistics into its log (`floor.statistics`) on every departure, at death and victory and as it stops, and `damage.resolved` carries the credit. `simulate.py playtest` names monsters by that ID; logs from before fall back to node names. It keeps computing its own skill numbers.

### End screen

`RunSummary` turns the totals into the Statistics page of `DeathScreen`, the same for a death, a victory and a run opened from the menu: how the hero fought on the left, how far they came on the right. For a death, the line under the title says who killed the hero and how. Lines with nothing to tell are left out. Monsters go by the names the run noted. `StatisticsNames` finds everything else by its path or ID, and a monster without a noted name by its definition, the file `<Id>_definition.tres`.

## Slices

1. **Credit.** Done: `DamageCredit` through attacks, projectiles, spells, lasting effects, traps, curses and items, saved with effects; `HealthLost` and the lethal hit.
2. **Statistics.** Done: `RunStatistics`, its observer, saving, the death report and the requested list.
3. **The added list.** Done, with the playtest log, a debug menu page showing the current floor and run, and the end screen.

## Later

- **PostHog.** One event per finished floor and one per ended run fit this structure. Consent, identity, offline queueing and what may be sent are decided there. Nothing here leaves the device.
- **Lifetime records** across runs, which would live beside the bestiary journal.

## Open decisions

The proposals are built. The data holds both sides of the second; changing the first or third needs new counts.

1. **Weapon share by attacks or by time?** Proposed: by attacks, as requested. A dagger swings more than twice as often as a warhammer, so with equal time in hand it shows about 70%.
2. **Is a secret found when it is spotted or when it is opened?** Proposed: spotted. Both are recorded.
3. **Do swings at nothing lower deadliness?** Proposed: yes, the literal hit rate. Swinging while running from room to room lowers it.
