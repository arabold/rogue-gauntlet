# Measured runs plan

**Status: slice 1 built; the others are open.** Replaces the simulated hero fights in [`simulate.py`](../../scripts/balance/simulate.py) with fights the [hero bot](../balance-model.md#hero-bot) plays in the game. Whole runs, class parity and floor attrition are then added up from those.

## Why

`fight()` is a second, simplified copy of the combat rules. It has to be taught every new move, spell and status by hand, and it drifts: it knows nothing of the class-move upgrades. On the melee playtests from 2026-12-30T18-34 on (155 attacks, six monsters):

| | Attacks avoided | Mean miss per monster |
| --- | --- | --- |
| Players | 30% | |
| Hero bot | 37% | 11% |
| One flat guess for every monster | 29% | 7% |
| `fight()`, regular to expert | 0–11% by monster | 27–28% |

`fight()` also assumes that a quarter of the attacks never start, which this comparison leaves out. The bot is the better base, but not yet a good one: it dodges Giant Bats twice as often as players do (51% against 26%), and its ranged kits fare too well against rats.

## What stays and what goes

| Part | Decision |
| --- | --- |
| Formulas and `derive` (health, armor, damage, poise, gear, supplies) | Stay |
| `measure` and threat levels | Stay: prices keep counting every blow |
| `fight()`, `Live`, `health_lost`, and the parameters only they read | Go |
| `compose_floor` and `params.PACKS` as the source of a run's packs | Go: the game deals the floors. `PACKS` stays only where costs and XP still read it |
| `survival`, `parity`, `fit` | Stay as commands, read measured fights |
| `offhand` | Goes: off-hand wands are switched off in the game |
| `spells` | Goes with `fight()`; returns once a trial can name the bot's crystal |

## Data

**Fights** (`hero_fights.json`), one entry per encounter, class and depth:

- The four starting kits, class move on, against every encounter pack and gatekeeper (71 today).
- At depths spread over the floors the pack appears on, none of those floors more than three from one of them; a floor between takes the nearest. The hero is fitted to the depth, as the arena does already.
- Six fights each, half in the open and half in a 12 m room, since open ground flatters the ranged kits. Gatekeepers have halls and are fought in the open only.
- The same fights without the class move at the first depth, for what the move is worth.
- Every fight is kept, not only the mean: one pack cost the same Knight 17% and 106% of its health, and that spread is what kills runs.
- Each entry carries the party's fingerprint plus one of the hero's side (class, kit, moves, `hero_bot.json`), so only what changed is played again. C# changes still need `--all`.

All of them are about 5,500 fights. The first 552 took 49 seconds on this Mac, long gatekeeper fights included.

**Floors**: `EncounterPacingProbe` already deals seeded floors through the game's own catalog. It gains an output file listing each floor's packs.

## A run

```text
run(class, rng)
  for each depth: a dealt floor
    potions, food and trap damage as today
    for each pack: draw one measured fight of this class at this depth
      lost health comes off the hero; below the drinking point a potion is used
      out of health and potions: the run ends here
```

Two simplifications to know about: a potion adds health without costing time in the fight, and every fight starts with full mana and the class move ready.

## Slices

1. **Measure the fights (built).** `simulate.py fights` saves `hero_fights.json` with rooms, depths and fingerprints. Usable alone: it answers what each class move is worth, upgrades included.
2. **Bring the bot closer to players.** Bats first, then rats against ranged kits. The playtests above are used up by this, so only later ones can confirm it. Goal: a smaller miss than the flat guess.
3. **Runs from measured fights.** The probe's floors, the new `run`, and `survival`, `parity` and `fit` on top. Old and new results side by side once.
4. **Delete the simulation**: `fight()`, its parameters, tests and documentation.

Slice 3 changes no game values. If `fit` then asks for other floor budgets, that is a separate decision: today's budgets are what has been playtested.

## Decided

**One player, not four skill tiers** (2026-12-31). The difficulty targets name novice to expert, but only one was ever measured. Slice 3 replaces them with targets for one typical player, the bot.

## Checks

- A fixed seed gives the same run twice; a class that loses nothing in every fight always wins; one that loses everything dies on depth 1.
- Every pack a dealt floor holds has a measured fight for every class, or the command names what is missing.
- `bot --check` on playtests recorded after slice 2.
