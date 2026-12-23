# Caster crowd control: spreading volleys, a shove for every free hand and a guard for paired weapons

**Status:** built 2026-12-18, not playtested. The rules live in [weapon attacks](../weapon-attack-system.md#shove),
[combat](../combat-system.md#dodge-guard-and-parry) and the [balance model](../balance-model.md#gear); this plan keeps
what is still open.

## Why

Playtests found the Mage overwhelmed by packs while the melee classes and the Rogue cope. Between casts every class
falls back on its free primary, and only the Mage's was single-target, while L did nothing for a staff, a lone wand
(the Mage's starting kit), a crossbow or two melee weapons. Making every spell a crowd spell was rejected: it fixes the
casts, not the gaps between them, and worsens the spells' waste on a lone monster.

## What was built

- **L by the off hand:** a shield, light, wand or melee weapon there brings its own action (two melee weapons guard), a
  two-handed melee weapon guards, and an empty off hand shoves whatever the main hand holds (since 2026-12-19; first
  only beside a ranged main hand).
- **The shove:** a frontal half circle 2.2 m deep that pushes monsters 3 m back for half the weapon's hit, no mana, 4 s
  cooldown; a staff sweeps, a two-handed crossbow jabs with its stock, any one-handed weapon or bare hands kick.
- **The shield bash** (2026-12-19): a shield throws the same shove from inside its guard on a fresh L press while it is
  recharged, so the shield is no weaker a choice than the free kick and a caster able to carry one gains it. The guard
  and its parry rise at once; the parry keeps its own rearm, not the bash's 4 s. Not yet priced by the balance model.
- **Spreading volleys:** each dart of a wand's or staff's missile homes on its own monster of the pack.

## Model results

Survival parity (`simulate.py parity`, 300 runs per class), the Mage's victory odds against the class mean:

| Build | Mage | Class mean |
| --- | --- | --- |
| Before | 35.3% | 42.8% |
| Shove only | 58.3% | 48.6% |
| Spreading darts only | 17.0% | 38.2% |
| Both (as built) | 42.3% | 44.6% |

The shove carries the gain. Spreading costs the Mage more than half its odds on its own: it splits the free damage
across a pack instead of killing one monster after another, and the model counts no benefit for a dart's poise on an
ordinary monster (only spells stagger them; weapon staggers show up as `uptime`). Both together land at parity only
because the spread's cost cancels the shove's gain.

## Open

- **Keep spreading volleys?** The model says they hurt; the playtest decides. Reverting is one flag per missile
  (`SpreadsOverTargets`) and the dart branch in `simulate.py`; without them the shove alone puts the Mage about ten
  points over the mean, which a later derive would trade back.
- **Re-derive:** not run. Whether to re-derive after the playtest is the user's call, since the model and the
  playtests disagree about the Mage.
- **The shove's look:** whether each hand's motion reads (`staff.sweep`, `crossbow.bash`, `unarmed.kick`) needs a look
  in the combat harness; the contact windows of the two new bindings are copied from the clips' existing styles.
- The Mage's starting Fireball splashes 0.35–0.56 extra monsters per direct hit against the model's 1.45 (2026-12-05
  playtest); not part of this plan.
