# Curse playtests

The [eight families](../stats-and-itemization.md#ordinary-curses-and-dark-bargains) share the [hero feedback](../user-interface.md) used for HP loss and inventory effects. Use normal runs to tune the tradeoffs.

## Natural encounters


Play normal runs and record when a binding matters, how long it lasts and why a player chooses to keep or cleanse a bargain. Check whether the player finds, identifies or can afford Remove Curse. Track ordinary curses separately because eligible items can also use Enchantment. Watch for duplicate cures, delayed needs and displaced loose loot under the [dedicated pity roll](../stats-and-itemization.md#loot-pity).

## What to look for

Use item instance, family and variant to match playtest events. Compare `curse.hp_cost` with enemy damage and count `curse.clamp` separately. Use natural drops to check exposure.

- **Martial heroes** should try a single weapon, paired weapons, a crossbow and Knight charge against one enemy and a pack. Compare fast and heavy attacks. At 12–27 damaging attacks a single Bloodthirst costs 6–13.5% of maximum HP per floor. Two cursed hands could double it. If that dominates the run, trial a shared cost per attack.
- **Mages** should compare four to eight paid casts (6–12% HP), weaving free missiles, mana saved and interruption behavior. Watch whether reduced mana cost increases cast volume enough to make Backlash self-defeating.
- For **defense and jewelry**, run Burden through a dodge-heavy encounter, try Blight at full and partial health, and check Darkness on a dark floor and phone. Record damage taken, healing wasted, lost capacity, combat time and whether the advantage changed a choice. Track Blight's initial clamp separately from ongoing attrition.
- Treat 5–12% extra maximum HP spent per ordinary floor as a starting reference for recurring costs. Tune the drawback first, then the benefit. Investigate any bargain that is always kept or always cleansed in normal runs. These sessions find problems and cannot establish population rates.

Separate blast triggers, escapes and actual damage from HP payments. Track hits at each armor stack, recovery, eligible kills, successful returns, blocked spawns and extra XP. Check these questions in normal play.

- Can a heavy melee hero escape after committing? At 12–27 damaging attacks expect roughly 2–5 warnings from a fresh weapon. If every blast lands, adjust the escape window first. Compare ranged safety and enemy damage before increasing the reward.
- Does retreating for four seconds feel worthwhile? Compare damage at each stack with the same hit at full armor. Watch for unavoidable chains and whether a bargain is always better in short fights.
- At 20 eligible kills expect three returns and about 1.5 extra enemies' worth of HP for equal foes. Check whether the extra XP changes level timing and whether the second life remains legible in crowds.
- Can players distinguish their own HP loss from outgoing damage and explain the change from Inventory? Check a busy phone fight and equipping Blight while paused.

Keep **Clamor** pending hearing AI, **Leadfoot** for a later slowdown trial, **Overload** for burst casting and **Instability** for a benefit tied to the hazardous cast.
