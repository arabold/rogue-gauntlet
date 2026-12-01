# Monster attack kits

Status: proposed (2026-11-30). Every monster gets a small, readable attack kit drawn from one shared vocabulary of attack kinds and movement patterns, instead of the overlapping actions monsters collected one by one. [Monster design and authoring](../monster-authoring-design.md) describes the actions, strategies and capabilities this builds on; the [realm monster roster](realm-monster-roster-plan.md) lists the monsters still to come, whose kits are below.

## Kit rules

1. **One attack, sometimes two.** A monster has one attack the hero learns to read. A second attack must do something the first cannot: reach (a charge, a web), a guard break (a smash), or a defense.
2. **Shooters and casters defend themselves.** Their ranged attack comes with a close **shove**: quick, weak and knocking the hero back, so they regain their distance instead of standing helpless.
3. **Movement is not an attack.** Rushes, lunges, swoops, pounces and blinks are damage-free movement (`MonsterDashAction`, `MonsterBlinkAction`) chosen with the movement pattern; they do not count toward the kit.
4. **One support spell at most.** A caster keeps one heal (the balance model's caster support). Buffs belong to a family's leader (the orc captain's rally), not to every caster.
5. **Openers stand apart.** An ambush opener (`OpensAmbush`) is the move a lurker springs out with; it is part of the ambush, not the kit.
6. **Gatekeepers are the exception.** A gatekeeper's signature mechanic and its phases may add attacks, up to three.
7. **One payload per attack.** An attack carries at most one status: venom, confusion, blindness, chill or freeze, burning, a hold, rust, sap, drain or theft. The payload, not a second attack, is what makes a monster distinct, and across a realm's cast the payloads differ (see [threat variety](realm-monster-roster-plan.md#threat-variety)).
8. **Phases modify, not duplicate.** A faster or more frequent attack below half health is the same action with a `HealthPhaseCondition` weight modifier, not a second copy (the Minotaur's `frenzy_charge`, the cube's `frenzied goo lob`). If a phase must also shorten the cooldown, the modifier gains a cooldown scale.

## Attack kinds

Each attack is one of these kinds. The kind fixes its warning, defense traits and role; the monster's body sets reach and timing, and `simulate.py derive` sets damage.

| Kind | What it does | Warning | Examples today |
| --- | --- | --- | --- |
| **Bite** | Quick short-reach snap, often with a status payload (venom, drain) | Small footprint | Rats, snakes, spiders, bats, the soldier ant, the mimic |
| **Strike** | A plain melee swing: claw, fist, sword, axe | Footprint | Skeletons, ghoul, zombie, orc warrior, golem and Minotaur punches, Warden slash |
| **Sweep** | A wide arc that catches a hero circling the attacker | Wide arc | Orc warrior, tentacle |
| **Smash** | Slow, Heavy or Unblockable, breaks guard | Large footprint | Warden overhead, golem and Minotaur smash |
| **Charge** | A contact run along a locked line (`TravelDistance`), staggering the attacker against walls | Swept lane | Soldier ant, Minotaur, Vampire Overlord's swoop, cube engulf |
| **Shot** | A straight projectile, optionally with a status | Aim cone narrowing to a lane | Crossbow bolt, javelin, web |
| **Lob** | An arced projectile over cover that lands where the hero stood, often leaving a patch | Landing marker | Spitting slime, cube goo |
| **Volley** | Three homing darts | Aim cone | Skeleton mage, orc shaman |
| **Cast** | A spell (`ICombatSpell`): fireball, frost nova, tremor, gaze, summon | The spell's own warning and wind-up icon | Medusa, the Warden's tremor, the Vampire Overlord |
| **Shove** | A shooter's close defense: fast, weak, strong knockback | Small footprint | Spearman stab, spitting slime slam |

Animation styles name the motion. Armed humanoids keep the hero's weapon styles (`axe.1h.chop`, `spear.stab`), since they share the KayKit clip table. Creatures use the kind names: `bite`, `strike`, `sweep`, `smash`, `charge`, `shot`, `lob`, `cast`, `shove`. Today's catch-all `melee` style stands for a bite (rats), a strike (skeletons), a punch (golem, Minotaur), a slash (Warden) and a slam (acid blob). Family prefixes such as `ant.bite`, `cube.engulf`, `slime.spit` and `tentacle.sweep` add nothing, because each monster already has its own animation profile.

## Movement patterns

Each monster picks one shared pattern (`scenes/enemies/strategies/`), with an optional movement action:

| Pattern | Strategy | Movement action | Monsters |
| --- | --- | --- | --- |
| **Close in** | `close_distance` | — | Zombie, acid blob, golem, mimic, cube, Warden, Minotaur, soldier ant |
| **Ring** | `engagement_ring` | — | Skeletons, orc warriors and captains |
| **Bite and dart** | `bite_and_dart` | Rush, lunge or pounce | Rats, snakes, spiders, ghoul |
| **Erratic flight** | `erratic_flight` | Swoop | Bats |
| **Keep distance** | `maintain_distance` | — | Shooters and casters |
| **Hold** | `hold_position` | — | Tentacle |
| **Escape** | `RetreatWhileStrategy` | Blink | Nymph, leprechaun |

The keep-distance bands differ only by weapon reach. Today the spearman, crossbowman and Medusa each carry their own copy, and the spearman's and crossbowman's are nearly the same. Proposed: two shared resources, `keep_distance_short` (casters, 4–6.5–9 m) and `keep_distance_long` (bows and javelins, 4.5–8–12 m).

## Landed monsters

| Monster | Archetype | Today | Proposed kit | Change |
| --- | --- | --- | --- | --- |
| Plague rat, sewer rat | Swarmer | Bite (venom), rush | Bite; bite and dart | — |
| Skeleton minion | Fodder | Strike | Strike; ring | — |
| Skeleton warrior | Standard | Strike; guard, dodge, riposte | Strike; ring | — |
| Skeleton crossbowman | Shooter | Shot | Shot, **shove** (crossbow butt) | Add a close defense |
| Skeleton mage | Caster | Missile volley, fireball, regenerate, instant heal, rage | Fireball, **shove** (staff), regenerate | Drop the volley (the shaman's), the instant heal (a second heal) and rage (the leader's buff) |
| Ghoul | Standard | Rake, rising claw | Rake; bite and dart | Merge the two claws |
| Zombie walker | Brute | Body blow | Strike; close in | — |
| Spiderling | Swarmer | Bite (venom), rush | Bite; bite and dart | — |
| Giant spider | Standard | Bite, web, pounce | Bite, web shot; pounce | — |
| Forsaken Warden | Boss | Slash, overhead, tremor | Strike, smash, tremor | — |
| Giant bat | Swarmer | Bite, swoop | Bite (a screech that confuses, open decision 10 of the roster); erratic flight | Add the confusion payload |
| Nymph | Fodder | Jab, kick, blink | Jab (steals); escape | Drop the kick |
| Orc warrior | Standard | Chop, diagonal cut, sweep | Chop, sweep; ring | Drop the diagonal cut, a second chop |
| Orc spearman | Shooter | Javelin, spear stab | Javelin shot, stab shove | — (the model shooter) |
| Orc shaman | Caster | Earth volley, regenerate, haste, instant heal | Earth volley, **shove** (staff), regenerate | Drop haste (the captain's rally leads) and the instant heal |
| Orc captain | Brute | Chop, sweep, shield bash, rally | Chop, shield bash (smash), rally | Drop the sweep (the warrior's) |
| The Minotaur | Boss | Punch, smash, charge, frenzy charge | Strike, smash, charge | Fold the frenzy charge into a phase modifier |
| Sewer tentacle | Standard | Erupt, sweep, slam | Erupt (opener), slam; hold | Drop the sweep: the slam's arc covers the bank |
| Acid blob | Fodder | Slam | Strike; close in | — |
| Spitting slime | Shooter | Spit lob, slam | Lob, slam shove | — |
| Snake | Swarmer | Bite (venom), lunge | Bite; bite and dart | — |
| The Gelatinous Cube | Boss | Engulf, goo lob, frenzied goo lob | Charge (engulf), lob | Fold the frenzied lob into a phase modifier |
| Stone golem | Brute | Punch, smash | Strike, smash | — |
| Soldier ant | Swarmer | Bite, charge | Bite, charge; close in | — |
| Chest mimic | Brute | Chomp, tongue lash | Bite (the lash's reach); close in | Merge the lash into the chomp |
| Medusa | Caster | Gaze, call snakes | Gaze, call snakes, **shove** (hair snakes lash with venom) | Add a close defense; it also gives the balance model a damaging action to derive her from |
| Summoned snake | Fodder | Bite | Bite | — |
| Vampire Overlord | Boss | Fireball, frost nova, swooping bite | Fireball, frost nova, charge (swoop) | — |

## Proposed monsters

| Monster | Archetype | Kit |
| --- | --- | --- |
| Black ant | Standard | A heavy mandible crush that breaks guard (smash); close in, no charge |
| Ant queen | Caster | Call soldier ants (cast), bite shove; keeps her distance |
| Giant rat | Brute | Bite; leads a horde, close in |
| Lichen | Fodder | Touch that sticks the hero (strike with the goo bind) |
| Brood mother | Caster | Call spiderlings (cast), bite shove; keeps her distance |
| Blue jelly | Fodder | None; never moves, freezes whoever melees it (contact retaliation) |
| Rattlesnake | Swarmer | Bite that saps strength, the rattle as its wind-up cue; bite and dart |
| Vampire bat | Swarmer | Bite that drains; erratic flight |
| Gnome | Fodder | Pick strike; flees when hurt |
| Gnome lord | Shooter | Small-crossbow shot, pick shove |
| Gnome king | Caster | Call gnomes (cast), scepter shove |
| Goblin | Fodder | Knife strike |
| Mummy, ancient mummy | Brute | Grab that binds (strike with a hold); close in |
| Aquator | Standard | Touch that rusts armor (strike) |
| Living roots | Standard | Grasp (opener), squeeze while held |
| Piercer | Standard | Drop (opener), bite while it crawls |
| Imp | Swarmer | Claw (strike); blink and flight |
| Horned demon | Brute | Cleave (sweep), fire stomp (cast, a fiery tremor) |
| Gargoyle | Brute | Dive (opener), claw (strike); flight |
| Wraith | Standard | Draining touch (strike); flight |
| Ghost | Fodder | Chilling touch (strike) that slows more with each touch, then freezes; drifts through doors |
| Phantom | Standard | Strike; always invisible |
| Leprechaun | Fodder | Swipe that steals gold; escape |
| Floating eye | Fodder | None; paralyzes whoever melees it (contact retaliation) |
| Gas spore | Fodder | None; bursts on death or beside the hero, confusing everything near |
| Yellow light | Fodder | None; drifts to the hero and bursts into a blinding flash |
| Cultist | Caster | Blinding flash (cast), staff shove, ward allies (support) |

## Shared kits for family tiers

A family's tiers differ in strength, not in moves, yet each tier needs its own combat profile today, because damage is authored on each action (`MinDamage`, `MaxDamage`). The plague rat and the sewer rat carry two copies of one bite and rush, and the coming tiers (black ant, giant rat, vampire bat, gnome lord) would add more. Proposed: a tier shares its family's combat profile, and its definition carries a damage scale that `derive` writes from its archetype and depth.

## Slices

1. **Kit rules on the landed monsters.** The changes in the table above: drop and merge actions, fold phase copies into modifiers, add shoves to the crossbowman, skeleton mage, orc shaman and Medusa, and use the two shared keep-distance bands. Then `simulate.py derive` and `audit`.
   - Verify: a shooter at melee range shoves the hero back and resumes shooting; a phase speeds up the gatekeepers' charge and lob as before; harness scenarios (`combat_smoke.json`) still complete.
2. **Style vocabulary.** Rename creature animation styles to the kind names, in the combat and animation profiles together.
3. **Shared tier kits.** The definition's damage scale and one combat profile per family. Do this before the roster's variants land.

## Open decisions

1. **The skeleton mage's attack.** Fireball (proposed: a readable wind-up icon, and it keeps the mage apart from the shaman's volley) or the fire volley.
2. **The nymph's strike.** The jab (proposed) or the kick, which knocks back and gives her room to run.
3. **Two attacks for the mimic and the tentacle.** Proposed: one each, since the second only repeats the first with more reach.
4. **Phase cooldowns.** Whether weight modifiers are enough to make a phase fiercer, or they also need a cooldown scale.
