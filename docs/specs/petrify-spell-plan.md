# Petrify

A new Earth spell for one monster: a stone shard flies at the aimed monster and turns it to stone. The Mage's area
spells crush packs but waste mana on a lone monster ([combat roles](combat-roles-plan.md)); Petrify is the answer to
the one monster that matters, such as a caster at the back or a brute. It takes the place the switched-off
Stone and Thorn Wards left in Earth's spells ([weapon and attack system](../weapon-attack-system.md#elemental-spells)).

## What it does

- **Aimed, one target.** Petrify flies a `TravelingStrikeDelivery` like Ice Lance and Lightning Orb: the forward cone
  picks the monster, the shard flies, and the strike lands when the flight arrives. One shot at every level, and no
  splash (`SplashDamageScale` 0): it petrifies one monster and only that one. A monster that leaves the shard's
  `HitRadius` before it lands escapes it.
- **Stunned with the petrified look.** Its one entry is a `StateEffect` (`Stunned`) showing `conditions/petrified.tres`,
  the look Medusa's gaze already puts on the hero. Stunned is already the rule wanted: the monster cannot act, and it is
  Vulnerable, so every hit on it lands half again (`StateEffect.VulnerableDamageScale`). No new state, rule or bonus.
- **A small hit.** The shard deals a little damage; most of a cast's worth is the hold. `derive` decides the split from
  the level rules, as for every spell.
- **Resisted by earth.** Its seconds are an Earth effect's dose, so an Earth-resistant monster (golems) is held for
  less and one resisting 50% not at all ([resistances](../combat-system.md)); an Earth-weak one is held longer.
- **Tooltip.** "Petrifies for N s", from the look's verb, and the hit's damage, as other spells describe themselves.

## What it needs

- **Definition.** `scenes/magic/earth/petrify_combat.tres` (`TargetedSpellDefinition`, Element Earth, `TargetsByLevel`
  1 at every level, a `TravelingStrikeDelivery` without `SplashOnImpact`) and `petrify_spell.tscn` on the
  `targeted_spell.tscn` base; `scenes/magic/spells/petrify.tres` with the aimed badge.
- **Visual.** `petrify.tscn`, a `TravelingEffectVisual`: a tumbling faceted stone shard (`FacetedRockMesh`) with an ochre
  dust trail, and an impact that cracks and dusts the floor at the monster's feet. Earth's existing shaders and dust
  (`EarthDust`) supply the parts; colors come from the earth band of the palette.
- **The look on monsters.** Monsters show only frost today: `enemy_base.tscn`'s `FrozenStatusComponent` gets a
  `HeldStatusProfile` for petrified (the hero's `stone_skin` appearance) in `AdditionalHolds`, so a petrified monster
  turns grey stone and freezes its pose. Check the appearance on several rigs (KayKit humanoid, large brute, creature,
  flyer) in the combat harness before it ships, as the hero's look was only made for the hero.
- **Balance.** `SPELL_LEVELS["petrify"]` with a dose base of about 3 s at level 1, priced as a freeze
  (`STATE_KINDS`); `derive` writes its seconds, hit and mana. A single-target spell keeps its whole worth on a lone
  monster, so `audit` raises no lone-monster note.
- **Drops.** A Crystal of Petrification (`crystal_earth.tscn`, no new art) joins `crystals.tres` at the tier
  `derive` prices it near; `SaveGame.CurrentVersion` goes up, as the loot pool changes.
- **Tests.** One runtime case in the combat harness: a Petrify cast at a monster holds it Stunned under the petrified
  look for the derived seconds, a hit on it then lands half again, and it acts again afterwards. The existing targeted
  spell suites cover aiming, escaping and cancelling.

## Gatekeepers

A gatekeeper is never petrified: bosses shrug off every state that takes them out of the fight, Stunned and Confused
([held statuses](../stats-and-itemization.md#buffs-and-status-conditions)), and the shard's small hit still lands.
`audit` prices Petrify on a gatekeeper by that hit alone and notes it, as it does Frost Nova's; Petrify is for the
monsters around one.
