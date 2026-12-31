# Class move upgrades

Status: slice 1 (stages, Mage, Rogue) is built and awaits a playtest (2026-12-31); the rest is proposed. The four [class moves](../weapon-attack-system.md#class-moves) gain an effect or a bigger shape at two hero levels, and the Barbarian's Rage opens with a War Cry that scares attackers off.

## Why

- **The moves stand still while everything else grows.** Radius, duration and recharge are the same at level 1 and level 25.
- **They help little late.** The hero bot, playing the same packs with and without the move, saved this share of its health per pack (2026-12-31, margins of 2 to 8 points):

| Floors | Knight | Barbarian (battleaxe) | Rogue (dagger) | Mage (wand) |
| --- | --- | --- | --- | --- |
| 1–5 | 4% | 8% | 7% | 7% |
| 6–13 | 6% | 6% | 11% | 3% |
| 14–20 | 2% | −1% | 8% | 3% |
| 21–25 | 5% | 3% | 10% | 4% |

- **None clearly helps against the late gatekeepers.**
- **The Barbarian has no answer to being swarmed.** Rage makes the hero hit harder, not safer; bats and rats punish that most.

## Rules

1. **Three stages, at hero levels 1, 8 and 16.** The model expects those levels at about floors 8 and 16. Upgrades come by themselves: no points, no choice, nothing to save, since the stage follows from the level.
2. **A stage adds something the player sees:** a new effect or a clearly bigger shape. Damage already grows with the weapon.
3. **The recharge never changes with the stage**, so the rhythm the player learned stays.
4. **Each move keeps its own job:** the Barbarian scares, the Mage throws back, the Rogue disorients and poisons, the Knight breaks through and stuns.
5. **Gatekeepers resist being scared, confused and stunned**, as today. Every move still does something to them: poise, poison, damage or protection.

## The moves

Bold marks what a stage changes, and in stage 1 what differs from today. All values are starting points to measure and play, not results.

### Barbarian: War Cry (replaces Rage on L)

One press: the hero roars, nearby monsters cower, and Rage follows. The Scroll of Rage stays as it is.

| | Stage 1 | Stage 2 | Stage 3 |
| --- | --- | --- | --- |
| Cry reaches | 4 m | **5.5 m** | 5.5 m |
| Monsters cower | 2 s | **2.5 s** | 2.5 s |
| Rage | 6 s: +25% damage, +25% speed, steadfast, **+50% armor** | same | **each kill adds 1 s, at most 4 s a cry** |
| Recharge | **15 s** (today 25 s) | 15 s | 15 s |

- **Cowering:** the monster stops, crouches and neither attacks nor defends. It does not run away, which would scatter the pack and drag a melee hero after it. It is not Vulnerable; that stays with the Rogue and the Knight.
- **Who cowers:** everything but brutes and gatekeepers. A swing or dash that can no longer be interrupted still lands.
- **Armor, not a shield:** armor blocks a fixed amount of each hit, so it helps most against many small bites. At floors 8 and 16, +50% armor takes 20 to 23% off a swarmer's hit and about 15% off a standard monster's. A shield would copy the Mage.

### Mage: Protective Burst

| | Stage 1 | Stage 2 | Stage 3 |
| --- | --- | --- | --- |
| Radius | 3 m | 3 m | **4 m** |
| Push | 3 m | 3 m | **4 m** |
| Damage | none | **half a hit** | **three quarters of a hit** |
| Impact | light dust and shake | **medium, with a slam** | **heavy, with a slam** |
| Shield | 10% of health, 3 s | same | same |
| Recharge | 8 s | 8 s | 8 s |

- **Look:** from stage 2 the air itself explodes: a fast pressure ring and rolling dust.
- **Damage:** half a hit is about 10% of a standard monster's health and 40% of a swarmer's, before armor. It counts as air damage, so air resistance lowers it.
- **No freeze:** Frost Nova already does that.

### Rogue: Smoke Bomb

| | Stage 1 | Stage 2 | Stage 3 |
| --- | --- | --- | --- |
| Cloud radius | 2 m | 2 m | **3 m** |
| Cloud lasts | 3 s | 3 s | **4.5 s** |
| Inside | confused and Vulnerable | **and poisoned** | same |
| Poison | none | **15% of a hit a second, until 2 s after leaving** | same |
| Recharge | 12 s | 12 s | 12 s |

- **Poison ignores armor**, the Rogue's weak spot, and works on gatekeepers. A full stage 2 cloud takes about 12% of a standard monster's health, half of a swarmer's and 3% of a gatekeeper's.
- **It starts weak on purpose:** over all floors, the Rogue's move already saves the most health.
- **Look:** the smoke turns green at stage 2. The hero is not harmed by it.

### Knight: Shield Charge

| | Stage 1 | Stage 2 | Stage 3 |
| --- | --- | --- | --- |
| Distance | 5 m | **6.5 m** | 6.5 m |
| Reach ahead | 2.2 m | **2.6 m** | 2.6 m |
| Damage | half a hit | same | same |
| Struck monsters | thrown 2 m, Vulnerable 2 s | same | **and stunned 1.5 s** |
| Extra poise damage | 20 | 20 | **40** |
| Recharge | 10 s | 10 s | 10 s |

- **Stun, not confusion:** a confused monster wanders off, which is the Rogue's effect; a stunned one stands where a slow hero can reach it.
- **Gatekeepers** cannot be stunned. With the poise their resisted push costs, a stage 3 charge takes 56 of a gatekeeper's 200 poise instead of 36.
- **Speed stays the same**, so the longer charge takes longer.

## Telling the player

- **Level-up:** a log line names the change ("Your smoke turns to poison."), and the move's button flashes once.
- **Description:** the authored text describes the current stage. No screen shows `ClassAction.Description` today; the Gear tab should.

## Code shape

Stages exist (`ClassAction.StageLevels`; a stage is the spell level the move casts at), and what else exists carries most of the rest: `Effect.AmountByLevel` sets an amount per level and a `0` switches an entry off, area and standing-ground values are already per level, and `BurstSpellEffect` already affects both monsters and caster, so it can carry the War Cry.

```csharp
// ClassAction
[Export] public string[] DescriptionByStage { get; set; } = []; // replaces Description

// ChargeClassAction: replaces Attack and Duration's single value.
[Export] public AttackDefinition[] AttackByStage { get; set; } = [];
[Export] public float[] DurationByStage { get; set; } = [];

// StateEffect: a new state, appended; it incapacitates, and brutes resist it as gatekeepers do.
ActorState.Cowering
```

- `EnemyBehaviorComponent` handles cowering beside `IsDisoriented`, without the stumbling. A `cowering` look carries the crouch and its marker.
- `ClassActionComponent` lengthens Rage on the hero's kills through a new `ActiveBuff.Extend(seconds)`. The time already added is saved with Rage.
- `SaveGame.CurrentVersion` rises with the slice that adds the new state and Rage's saved time.

## Balance

- `MOVES` takes a value per stage; the audit checks every authored stage against it. The simulator learns the cry, Rage's armor, the burst's damage, the poison and the stun.
- Monsters are derived against a hero without a move, so no monster changes.
- `simulate.py bot --classes` compares each stage with and without the move. The aim is that late floors save about as much health as early ones, with the classes no further apart than today.
- Measure stage 1 of the War Cry on its own: its shorter recharge, cowering and armor strengthen the Barbarian from floor 1.

## Slices

1. **Stages, Mage and Rogue (built).** The stage rule, the air burst, the poison smoke, log lines and the button flash. Playable: set a hero to level 7, 8 or 16 with the Hero debug tool.
2. **War Cry.** Cowering, Rage's armor and the kills that extend it, with a roar and a pose.
3. **Knight.** The longer charge, the stun and the stronger poise break.
4. **Descriptions and balance.** The Gear tab's text, the model, the bot comparison, and tuning after a playtest of each class.

Each slice ships with tests of what the player gets: the effect is missing one level below its stage and present at it, gatekeepers resist what they should, and a saved Rage continues. Check the shake, the green smoke and frame times on the phone.

## To verify while building

- Whether a stunned monster is still thrown aside, or the stun has to start after the throw.
- Whether every monster has a clip that reads as cowering, flyers above all.
- Whether a heavy shake every 8 s tires the player; the medium one is the fallback.

## Open decisions

- **Brutes:** they ignore the cry in this plan. They could cower from stage 3.
- **Levels 8 and 16:** three smaller steps (6, 12, 18) would spread the rewards out.
- **Off-hand wands** would take L from the class move; they stay switched off.
