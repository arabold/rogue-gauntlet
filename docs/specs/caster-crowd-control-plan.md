# Caster crowd control: spreading volleys

**Status:** built 2026-12-18, not playtested. The rules live in [weapon attacks](../weapon-attack-system.md) and the
[balance model](../balance-model.md#gear); this plan keeps what is still open. Its other half, a shove on L for every
empty off hand, gave way to the [class moves](../weapon-attack-system.md#class-moves) on 2026-12-25: the Mage regains
room with its protective burst.

## Why

Playtests found the Mage overwhelmed by packs while the melee classes and the Rogue cope. Between casts every class
falls back on its free primary, and only the Mage's was single-target. Each dart of a wand's or staff's missile now homes
on its own monster of the pack.

## Open

- **Keep spreading volleys?** The model says they hurt: they split the free damage across a pack instead of killing one
  monster after another, and the model counts no benefit for a dart's poise on an ordinary monster. The playtest decides.
  Reverting is one flag per missile (`SpreadsOverTargets`) and the dart branch in `simulate.py`.
- The Mage's starting Fireball splashes 0.35–0.56 extra monsters per direct hit against the model's 1.45 (2026-12-05
  playtest); not part of this plan.
