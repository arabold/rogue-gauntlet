# The Evil Sorceress and her risen court

Status: built (2026-12-28), playtest open.

The Evil Sorceress leads a pack of skeletons and raises whoever falls. While she lives the pack never ends, so the hero has to reach her first. Raising replaces neither the ice lance nor the frost nova. It takes the place of the Ice Prison and Mirror Image proposed in the [monster review](monster-review.md#cathedral).

## Why

Alone, she was weak. The [measured](../balance-model.md#measured-threat) hero who takes every blow loses 5% of its health to her at regular speed, a fifth of a standard fight. The [hero bot](../balance-model.md#hero-bot) avoids 93% of her attacks and loses 1.5%. Other casters are as cheap alone; the Arcanist is worth its place because it fights in a coven, and she had no pack.

Prototype fights at depth 22, against her with a Crypt Warrior, a Crossbowman and two Minions, the hero bot striking whatever stands (8 fights each, health refilled, so losses can pass 100%):

| Setup | Health lost | Seconds | Won within 90 s |
| --- | --- | --- | --- |
| No raising, nearest first | 150% | 25 | 8 of 8 |
| Raising, nearest first | 543% | 81 | 3 of 8 |
| Raising, her first | 177% | 29 | 8 of 8 |

The pack fought by the measured hero costs about what a cultist coven does (191% against 201% at regular speed).

## Rules

- **Who rises:** any ally with `MonsterDefinition.CanRise` that dies within 14 m of her, in any pack. The risen can be raised again, without limit. Gatekeepers, thieves, summons, the Skeleton Mage, Medusa and she herself never rise, nor do monsters that lie in wait, such as gargoyle statues and buried zombies: a fresh one would start in hiding again.
- **When:** at once. Raising outranks her other moves, and one cast lifts every body in reach. She finishes a move already under way first. A body stands about 2.5 s after the kill: 1.4 s of cast, 1.2 s of getting up.
- **Bodies wait** where they fell while she lives, and fade as usual when she dies. One pushed off the floor stays dead.
- **Health:** half. Nothing hurts the risen until they stand.
- **When she dies,** everything she raised falls with her. Members never killed fight on.
- **Possessed,** she raises nobody; bodies she already claimed wait until she turns back.
- **Seen and stopped:** she raises her staff over a long wind-up, and the bodies stay where they fell instead of fading. The risen look like any other monster, at half health. The cast never commits, so any hit that makes her flinch stops it; she tries again half a second later. No ground warning: the cast harms nobody by itself.
- **Rewards:** the first kill pays XP and loot; the risen pay nothing.
- **Restless Dead:** a body the hero's curse claims rises through the curse and is not hers. If that echo dies near her, she may raise it. The curse never rolls for the risen.
- **Saving:** a member counts as cleared from its first death. A reloaded floor brings back her, if she lives, and the members never killed; the risen are gone.

## The pack

Skeletons of different kinds: one warrior and two minions. A crossbowman stood with them until save version 220 and made the court too costly. The Garrison's are strength 2 (50–85 health), so the Cathedral gets its own **Crypt** Warrior, Crossbowman and Minion: inherited scenes with their own definition, behavior and combat resources at `BalanceDepth` 22, whose amounts `derive` writes. A recolor through `studio.py variant` sets them apart from the Garrison's.

The court appears in the Cathedral from its second floor, at most one a floor, on two floors of a run.

## Built

`RisenActor` lifts a body for both the curse and the raise; `RaiseFallenSpell` with its `RaiseProfile` claims bodies and raises them; the "Raise the Fallen" action in `evil_sorceress_combat.tres` casts it. A body has one owner at a time: the curse claims first. How to give another monster the move is in the [authoring guide](../monster-authoring-design.md).

Measured, the court costs about what a cultist coven does (threat level 30.5 against 31.2). `measure` never strikes the risen, so the price counts their blows but not the time spent killing them again. Drawn at an ordinary weight, a pack this dear appeared on 4 of 60 Cathedral floors, against 22 for her alone, so its weight is 6.

## Open: playtest

- Can each class reach her behind the pack? The bot's arena has no walls or corridors.
- Does she turn up often enough at weight 6?
