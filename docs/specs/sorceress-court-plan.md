# The Evil Sorceress and her risen court

Status: proposed (2026-12-28). A throwaway prototype was measured and filmed; none of it is in the game. Builds on Restless Dead's bodies (`feat/curse-families`), which must merge first.

The Evil Sorceress leads a pack of skeletons and raises whoever falls. While she lives the pack never ends, so the hero has to reach her first. Raising replaces neither the ice lance nor the frost nova. It takes the place of the Ice Prison and Mirror Image proposed in the [monster review](monster-review.md#cathedral).

## Why

She is alone today, and weak. The [measured](../balance-model.md#measured-threat) hero who takes every blow loses 5% of its health to her at regular speed, a fifth of a standard fight; her threat level is 13.4 on floors from depth 22. The [hero bot](../balance-model.md#hero-bot) avoids 93% of her attacks and loses 1.5%. Other casters are as cheap alone; the Arcanist is worth its place because it fights in a coven, and she has no pack.

Prototype fights at depth 22, against her with a Crypt Warrior, a Crossbowman and two Minions, the hero bot striking whatever stands (8 fights each, health refilled, so losses can pass 100%):

| Setup | Health lost | Seconds | Won within 90 s |
| --- | --- | --- | --- |
| No raising, nearest first | 150% | 25 | 8 of 8 |
| Raising, nearest first | 543% | 81 | 3 of 8 |
| Raising, her first | 177% | 29 | 8 of 8 |

The pack fought by the measured hero costs about what a cultist coven does (191% against 201% at regular speed).

## Rules

- **Who rises:** any ally with `MonsterDefinition.CanRise` that dies within 14 m of her, in any pack. The risen can be raised again, without limit. Gatekeepers, thieves, summons, the Skeleton Mage, Medusa and she herself never rise.
- **When:** at once. Raising outranks her other moves, and one cast lifts every body in reach. She finishes a move already under way first. A body stands about 2.5 s after the kill: 1.4 s of cast, 1.2 s of getting up.
- **Bodies wait** where they fell while she lives, and fade as usual when she dies. One pushed off the floor stays dead.
- **Health:** half. Nothing hurts the risen until they stand.
- **When she dies,** everything she raised falls with her. Members never killed fight on.
- **Seen and stopped:** she raises her staff over a long wind-up while a glow gathers on each body, and the risen keep the echo's look. The cast never commits, so any hit that makes her flinch stops it; she tries again half a second later. No ground warning: the cast harms nobody by itself.
- **Rewards:** the first kill pays XP and loot; the risen pay nothing.
- **Restless Dead:** a body the hero's curse claims rises through the curse and is not hers. If that echo dies near her, she may raise it. The curse never rolls for the risen.
- **Saving:** a member counts as cleared from its first death. A reloaded floor brings back her, if she lives, and the members never killed; the risen are gone.

## The pack

Skeletons of different kinds: one warrior, one crossbowman, two minions. Today's are strength 2 (50–85 health), so the Cathedral gets its own **Crypt** Warrior, Crossbowman and Minion: inherited scenes with their own definition, behavior and combat resources at `BalanceDepth` 22, whose amounts `derive` writes. A recolor through `studio.py variant` sets them apart from the Garrison's.

The court replaces `lone_sorceress` in the same window: the Cathedral from its second floor, at most one a floor, on two floors of a run.

## Contracts

```csharp
// Shared by Restless Dead and the raise: a fresh instance takes a body's place and gets up.
internal static class RisenActor
{
	// Null when the body has no floor under it; the caller then releases the body.
	internal static EnemyBase Raise(IActorSpawnWorld world, EnemyBase body, float healthShare, ulong seed);
}

[Tool, GlobalClass] public partial class RaiseProfile : Resource // Radius, ReturnHealth, BodyEffect, RisenEffect

public partial class RaiseFallenSpell : Node, ICombatSpell
{
	[Export] public RaiseProfile Profile { get; set; }
	internal bool TryClaim(EnemyBase body); // Holds the body; false when out of reach or not raisable.
	// CanCast: a claimed body lies ready. Cancel: releases bodies and drops the risen.
}
```

```text
DeathComponent.OnDied
├─ RestlessDead.OnKill            first claim, on the hero's curse
└─ RaiseFallenSpell.TryClaim      only a body nobody holds → HoldBody
MonsterActionRuntime.Select       "Raise the Fallen": self target, priority above lance and nova
└─ RaiseFallenSpell.Cast          each body → RisenActor.Raise → ReviveComponent.RiseFromDeath
EnemyBase death → SpellCaster.CancelInnate → RaiseFallenSpell.Cancel
```

A body has one owner at a time. The spell must exist before the first death, so it is created when she enters play rather than at her first action check.

## Files

```text
+ scenes/levels/RisenActor.cs                                  from RestlessDead.OnKill
~ scenes/levels/RestlessDead.cs, scenes/components/DeathComponent.cs
+ scenes/magic/shared/RaiseFallenSpell.cs, RaiseProfile.cs
+ scenes/enemies/sorceress/evil_sorceress_raise_spell.{tres,tscn}
~ scenes/enemies/sorceress/evil_sorceress_{combat,definition,animation}.tres
+ scenes/enemies/skeleton/crypt_{warrior,crossbow,minion}.tscn and their definition, behavior, combat
- scenes/levels/encounters/packs/lone_sorceress.tres
+ scenes/levels/encounters/packs/sorceress_court.tres          and the encounter catalog
~ tests/SorceressTest.cs, scripts/balance/threat_measurements.json, hero_bot.json, SaveGame.CurrentVersion
~ docs: monster-authoring-design, monster-catalog, realm-content, monster-review
```

## Slices

1. **Raising.** `RisenActor` shared with the curse, the spell, its action and cues. Tests: a fallen ally stands again at half health without rewards; a hit during the cast stops it; her death drops the risen and releases bodies; a body the curse holds rises once.
2. **The court.** Crypt variants and their recolor, the pack, `derive --only monsters`, then `measure` and `derive --only threat`, and a save version bump. Check floors at depths 22 and 23.
3. **Playtest.** Can each class reach her behind the pack? The bot's arena has no walls or corridors.

## Open decisions

- Do the risen fall with her (proposed), or fight on?
- Pack size: four skeletons (measured), or three?

`measure` never strikes the risen, so the pack's price counts their blows but not the time spent killing them again.
