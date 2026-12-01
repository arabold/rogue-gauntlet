# Monster attack kits

Status: proposed (2026-11-30). Every monster gets a small, readable attack kit drawn from one vocabulary of attack kinds and movement patterns, instead of the overlapping actions monsters collected one by one. [Monster design and authoring](../monster-authoring-design.md) describes the actions, strategies and capabilities this builds on; the [realm monster roster](realm-monster-roster-plan.md) lists the monsters still to come.

## Kit rules

1. **One attack, at most two.** A second attack must do something the first cannot: reach (a charge, a web) or break a guard (a smash). A shooter's or caster's second is a **shove**: fast, weak and knocking the hero back, so it regains its distance instead of standing helpless. Movement (rushes, lunges, swoops, pounces, blinks), ambush openers and one support spell (a heal or a ward) do not count. Gatekeepers may have three.
2. **One payload per attack.** An attack carries at most one status: venom, confusion, blindness, chill, burning, a hold, rust, sap, drain or theft. The payload, not a second attack, makes a monster distinct, and across a realm's cast the payloads differ ([threat variety](realm-monster-roster-plan.md#threat-variety)).
3. **Phases change tempo, not actions.** A gatekeeper's phase speeds its attacks through a per-phase cooldown scale on the combat profile (`CooldownByPhase`, beside the existing `TurnRateByPhase`) and `HealthPhaseCondition` weight modifiers, instead of a second copy of an action.

## Attack kinds

Kinds are a design vocabulary for authoring and review; the code carries no kind field. The monster's body sets reach and timing, and `simulate.py derive` sets damage.

| Kind | What it does | Warning | Examples |
| --- | --- | --- | --- |
| **Bite** | Quick short-reach snap, often with a payload | Small footprint | Rats, snakes, spiders, bats, the soldier ant |
| **Strike** | A plain melee swing: claw, fist, sword, axe | Footprint | Skeletons, zombie, orc warrior, golem |
| **Sweep** | A wide arc that catches a hero circling the attacker | Wide arc | Orc warrior |
| **Smash** | Slow, Heavy or Unblockable, breaks guard | Large footprint | Warden overhead, golem and Minotaur smash |
| **Charge** | A contact run along a locked line (`TravelDistance`), staggering the attacker against walls | Swept lane | Soldier ant, Minotaur, cube engulf |
| **Shot** | A straight projectile | Aim cone narrowing to a lane | Crossbow bolt, javelin, web |
| **Lob** | An arced projectile over cover that lands where the hero stood | Landing marker | Spitting slime, cube goo |
| **Volley** | Three homing darts | Aim cone | Orc shaman |
| **Cast** | A spell (`ICombatSpell`): fireball, frost nova, tremor, gaze, summon | The spell's own warning and wind-up icon | Medusa, the Vampire Overlord |
| **Shove** | A shooter's or caster's close defense | Small footprint | Today only the captain's shield bash knocks back |

The shove is one shared `AttackDefinition` on a shared melee contact, with its knockback set there, as the acid blobs share `acid_blob_slam.tres`; each monster's action names it with its own clip. `MonsterSceneValidator` requires a close-range action of every shooter and caster.

## Movement patterns

Each monster picks one shared pattern (`scenes/enemies/strategies/`), with an optional movement action: **close in** (`close_distance`), **ring** (`engagement_ring`), **bite and dart** (`bite_and_dart`, with a rush, lunge or pounce), **erratic flight** (`erratic_flight`, with a swoop), **keep distance** (`maintain_distance`), **hold** (`hold_position`) and **escape** (`RetreatWhileStrategy`, with a blink).

Keep distance needs two bands, not one per monster: `maintain_distance.tres`, the casters' band, and a long band for bows and javelins. The spearman's band moves to `strategies/` as the long band, and the crossbowman uses it instead of its near-copy. Medusa keeps her own tighter band, which holds her inside her 6 m reach.

## Changes to landed monsters

Only the monsters whose kit changes; *open* marks a choice still to make.

| Monster | Today | Kit | Change |
| --- | --- | --- | --- |
| Skeleton crossbowman | Shot | Shot, shove (crossbow butt) | Add a close defense |
| Skeleton mage | Missile volley, fireball, regenerate, instant heal, rage | Fireball, shove (staff), regenerate | Drop the volley (the shaman's), the instant heal (a second heal) and rage (the leader's buff). *Open:* fireball or the fire volley |
| Ghoul | Rake, rising claw | Rake | Merge the two claws |
| Nymph | Jab, kick, blink | Steal (a weak jab); escape | A nuisance, not a fighter: drop the kick, and once her touch lands she runs, whether or not she took anything |
| Orc warrior | Chop, diagonal cut, sweep | Chop, sweep | Drop the diagonal cut, a second chop |
| Orc shaman | Earth volley, regenerate, haste, instant heal | Earth volley, shove (staff), regenerate | Drop haste (the captain's rally leads) and the instant heal |
| Orc captain | Chop, sweep, shield bash, rally | Chop, shield bash, rally | Drop the sweep (the warrior's) |
| Sewer tentacle | Erupt, sweep, slam | Erupt (opener) that grasps, slam | Make it dangerous: its eruption grasps the hero on the bank ([grasp](realm-monster-roster-plan.md#capabilities)), a root it keeps with a squeeze until its poise breaks, while its slams land. Drop the sweep |
| Chest mimic | Chomp, tongue lash | Surprise chomp (opener), chomp | Add a Heavy surprise chomp as the hero tries to open it, with a short creak of the lid as its tell; drop the lash |
| The Gelatinous Cube | Engulf, goo lob, frenzied goo lob | Engulf, lob | Fold the frenzied lob, which differs only in cooldown and weight, into the phase tempo |
| The Minotaur | Punch, smash, charge, frenzy charge | Punch, smash, charge | The frenzy charge also runs shorter and reaches further. Fold it into the phase tempo if playtesting finds tempo alone enough; otherwise it stays a copy |
| Medusa | Gaze, call snakes | Gaze, call snakes, shove (her hair snakes lash with venom) | Add a close defense |

## Proposed monsters

| Monster | Kit |
| --- | --- |
| Black ant | A heavy mandible crush that breaks guard (smash); close in, no charge |
| Ant queen | Call soldier ants (cast), bite shove; keep distance |
| Brood mother | Call spiderlings (cast), bite shove; keep distance |
| Giant rat | Bite; close in at the head of a horde |
| Lichen | Touch that roots the hero (strike) |
| Rattlesnake | Bite that saps strength, the rattle as its wind-up cue; bite and dart |
| Vampire bat | Bite that drains; erratic flight |
| Gnome | Pick strike; flees when hurt |
| Gnome lord | Small-crossbow shot, pick shove |
| Gnome king | Call gnomes (cast), scepter shove |
| Leprechaun | Swipe that steals gold; escape |
| Mummy, ancient mummy | Grab that binds (strike); close in |
| Aquator | Touch that rusts armor (strike) |
| Living roots | Grasp (opener), squeeze while held |
| Piercer | Drop (opener), bite while it crawls |
| Imp | Claw (strike); blink and flight |
| Horned demon | Cleave (sweep), fire stomp (cast, a fiery tremor) |
| Cultist | Blinding flash (a gaze-style cast: turn away to avoid it), staff shove, ward allies (support) |
| Gargoyle | Dive (opener), claw (strike); flight |
| Wraith | Draining touch (strike); flight |
| Ghost | Chilling touch (strike) that slows more with each touch, then freezes; drifts through doors |
| Phantom | Strike; always invisible |
| Floating eye | None; paralyzes whoever melees it |
| Gas spore, yellow light | Its fuse: a self-centred burst (cast) that confuses or blinds the hero, also on death |
| Troll (gatekeeper) | Club smash (smash), sweep; regenerates, and rises again unless the killing blow is fire |

## Family tiers

Tiers keep their own combat profile, as the sewer rat copies the plague rat's: `derive` writes each primary attack's timing from its tier's archetype, and most tiers differ in archetype or payload. A `DamageScale` on the definition, applied in `ActorStatsComponent.ResolveAttack` and written by `derive` like `SpeedScale`, would let tiers of one archetype and payload (the rats, the mummies) share a profile; it waits until a third such tier exists.

## Slice

One pass over the landed monsters: the changes in the table, the shared shove and the validator rule, `CooldownByPhase`, and the shared long band, then one `derive` and `audit`. `derive` takes a monster's first damaging action as its primary attack, so each kit lists its main attack first, and Medusa waits for the roster's summoner balance before her shove lands.

- Verify: a shooter or caster at melee range shoves the hero back and resumes its ranged attack; a gatekeeper's phase speeds its charge or lob; the harness scenarios (`combat_smoke.json`) still complete.
