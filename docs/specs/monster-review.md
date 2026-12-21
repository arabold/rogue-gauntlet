# Monster review: what each monster does

Status: proposed (2026-12-05); the first delivery step, [guards and dodges](#guards-and-dodges) and the orc shaman's heals, is implemented. Every monster asked what it is, and what its blows, signature moves, resistances, defenses and, for gatekeepers, kits should therefore be. This is a behavioral pass, not a balance pass: numbers stay until the [combat effects](combat-effects-review.md#slices) slice 6 derive. Effects come from the [one list](combat-effects-review.md#effects), damage types and resistances follow [its rules](combat-effects-review.md#damage-types-and-resistances), and the casts are the [roster's](realm-monster-roster-plan.md) and the [catalog's](../monster-catalog/README.md).

- **Guards hold their ground and four skirmishers dodge.** The Skeleton Warrior drops its `DodgeComponent` and keeps Guard + riposte; **Succubus** (0.45, 0.14–0.28 s reaction), **Kobold** (0.40, 0.15–0.32 s), **Cultist Zealot** (0.28, 0.20–0.42 s), and **Orc Spearman** (0.22, 0.24–0.45 s) gain `DodgeComponent` + `EnemyDefenseController` (stone `Gargoyle` has no dodge). `Kobold Foreman` holds still while guarding (`MovementSpeedMultiplier = 0`). Projectile observations use the same rolled `ReactionDelayMin..Max` window, so close shots land before the reaction completes while mid/long-range shots may be dodged or guarded.
- **Tactical Variety & Gatekeeper Kits (implemented):** Non-final boss resistances cap at ±50% (Cube Water +75% → +50%; Golem Earth +75% → +50%). `Skeleton Mage` casts Death Coil, Raise Minion (`skeleton_summoned`) and Enfeeble (`Weakened`); `Forsaken Warden` adds P2 Falling Rock (`16 m`, guardable landing ring, `rockfall.tscn`); `Minotaur` keeps separate charges and adds P2 Bellow; `Gelatinous Cube` shares the Acid Blob's acid trail/spit and splits `acid_blob_summoned` pairs once at 1/3 and once at 2/3 health lost; `Stone Golem` replaces Rockfall with radial Seismic Slam + ranged Stone Skin (`>= 4.8 m`); `Vigil Eye` fires an instant Focus Ray beam (`BeamSpell`); `Vampire Overlord` tethers an Arcane `Life Drain` beam beside Call Bats (`bat_summoned`), draining Swooping Bite and Mist Step; `Horned Demon` adds P2 Hellfire Rain (`meteor_strike.tscn`, unblockable landing ring + per-strike Burning Ground); `Medusa` flashes a purple Arcane beam on eye contact. See [monster authoring](../monster-authoring-design.md#independent-capabilities-and-policies) and [combat system](../combat-system.md#spell-warnings).

## Rules

- **A monster does what it is, and only it does that.** A venomous bite poisons, a cold touch chills, a jailer throws a chain. Every move is shaped for its monster: no monster casts a hero spell for want of something better. The few that do (the kobold shaman's Chain Lightning, the sorceress's Ice Lance, the troll's Rockfall) cast it because it is what they are. A regular monster has one or two moves and everything else is a plain hit, so the move reads as the monster's. A gatekeeper has a kit that grows with depth.
- **New shapes, the same effects.** A move's shape is free (a chain, a horn, a flash, a beam); what it does to the hero comes from the one list, so the player reads it the same way everywhere.
- **A blow takes an element only when the blow is that element:** spells, a ghost's cold touch, the demon's burning blade. Steel, teeth, claws and fists stay physical, so armor keeps its worth everywhere. This narrows the effects review's "monster attacks take the element of what they are", which would have let every imp claw pass armor.
- **Resistances follow the body.** A monster made of an element resists it 50%, and one that is the element itself, the fire demon, 100%; one only touched by it, 25%. Its weakness is what undoes it, at the same size: water quenches fire, fire burns the cold dead and dry wood, lightning runs through anything wet, crushing earth shatters bone, frost cracks stone. At most one resistance and one weakness, so the damage number's "Weak" or "Resisted" always has one reason. Most living creatures have neither. Gatekeepers are the exception: each resists several elements as its realm's lesson in carrying another crystal (see [gatekeeper kits](#gatekeeper-kits)).
- **What comes from the ground misses what flies.** Flyers (`NavigationLayer.Air`: bats, the Vigil Eye, wraiths, and imps if they fly) are not touched by stomps, Stone Spears, floor traps, plates, pools, patches or trails, the hero's or a monster's. What falls or flies (Rockfall, Brimstone, Hailstorm, bolts, novas) still hits them. A flyer hovers visibly, so the rule shows itself; earth keeps Rockfall against them.
- **Poison needs no resistance:** only the hero is ever poisoned, so no monster needs an immunity.

Each realm then has an element that pays and, from the Prison on, monsters whose blows are elemental, so both the hero's spells and the resistance affixes on gear matter somewhere:

| Realm | Weak to | Their elemental blows |
| --- | --- | --- |
| Garrison | Earth (skeletons), fire (ghouls, zombies) | — |
| Prison | Fire (ghosts) | Water (ghost), earth (orc shaman) |
| Sewer | Air (slimes, the cube, tentacles) | — |
| Mines | Water (stone golem) | Air (kobold shaman), earth (troll) |
| Cathedral | Fire (wraiths, the sorceress, the Overlord) | Water (sorceress), air (Vigil Eye) |
| Sanctum | Water (imps, succubi, the demon) | Fire (demon) |

## Monsters

"Today" is what a monster does besides plain damage; **bold** marks a new move. Build says what a move needs: **data** (actions, spells, entries and looks that exist), **look** (a new model, recolor or condition look) or **code** (a new capability, listed [below](#new-capabilities)).

### Garrison

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Skeleton Minion | Plain strike | Unchanged: the realm's first fodder stays down when it falls | · earth 25% (bone shatters) | |
| Skeleton Warrior | Guards, dodges, ripostes | Guards and ripostes, no longer dodges ([defenses](#guards-and-dodges)) | · earth 25% | Data |
| Skeleton Crossbowman | Plain bolt | **Aimed shot:** a line on the hero for 1.5 s, then a bolt that staggers; stepping off the line or behind cover spoils it | · earth 25% | Data: aim lock, a line warning |
| Skeleton Mage | Fire missiles, Fireball, Regenerate, Rage, Healing Light | Bone missiles (physical); **Raise Dead:** two minions climb out of the floor beside it, as minions already rise; **Enfeeble:** a curse that takes a quarter off the hero's blows for 6 s (the scroll of weakness's look) | · earth 25% | Data |
| Ghoul | Plain rake and rising claw, then backs off | **The rising claw paralyzes** (Stunned 1 s), the classic ghoul's touch, while its zombie partner walks up; dodges | · fire 25% (dead flesh) | Data |
| Zombie Walker | Plain body blow | **Rot burst:** where it falls it leaves a cloud of rot that poisons whoever stands in it, so the hero finishes it and steps back | · fire 25% | Data: `DeathComponent.DeathEffect`, the slime's pool in green |
| Plague Rat, Spiderling | Venom (35%) | Unchanged | — | |
| Giant Spider | Venom, web (Stunned 2 s), pounce on a webbed hero | **Spins webs:** its web shot also leaves a sticky patch where it lands, slowing whoever crosses it (the cube's goo in the webbed look) | — | Data |

### Prison

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Ghost | Chill touch (Slowed 3 s) | **Cloaked:** it always wears the invisibility cloak, faint cool edges and a shimmer that a keen eye can follow, and like any invisible actor shows no health bar or name; its touch chills (water) | Water 50% · fire 50% | Data: the monster's Invisible switch |
| Giant Bat | Plain bite and swoop | Unchanged: a flyer | — | |
| Nymph | Steals; jab, kick pushes 1.3 m | Unchanged | — | |
| Orc Warrior | Plain | **Bloodlust:** below a third of its health it rages (Rage on itself) | — | Data |
| Orc Spearman | Javelin, stab | Unchanged | — | |
| Orc Shaman | Earth missiles, Haste (Regenerate and Healing Light dropped) | Earth missiles; **Stoneskin:** hardens the most hurt orc (+armor, the stone-skin look) instead of Haste | — | Data |
| Orc Captain | Guard, shield bash, Rage on allies | **War Horn:** his rally is a horn blast that rages the orcs near him and calls every orc within 20 m | — | Code: alarm |

### Sewer

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Sewer Rat | Venom (35%) | Unchanged | — | |
| Acid Blob | Plain slam; poison on whoever hits it in melee | **Acid burn:** its slam eats at the hero's armor, which protects 30% less for 6 s, the acid burn the [roster](realm-monster-roster-plan.md#threat-variety) planned. The gear itself is never harmed: the burn is a condition on the hero, with a look, a message and an end like any other. Up close it spatters acid around it instead of poisoning whoever strikes it: a ring the hero steps out of | Water 50% · air 50% | Data: a stat change on armor; look: corroded |
| Spitting Slime | Spit leaves a poison pool; the blob's slam and skin | Unchanged; its slam burns armor as the blob's does | Water 50% · air 50% | |
| Snake | Venom (60%), lunge, ambush | Unchanged | — | |
| Sewer Tentacle | Plain sweep, slam and erupting opener | **Grasp:** its erupting opener seizes the hero (Stunned) and squeezes (health over time) until its poise breaks or 2 s pass, the roster's planned grasp | Water 25% · air 25% | Code: a hold its source keeps |

### Mines

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Kobold | Plain hatchet | **Flash pot:** throws a pot that bursts in a flash, blinding a hero who faces it for 2 s; turning away saves them, as from a gaze. The Mines' blindness, with the dark floors | — | Code: a gaze at a burst; look: the pot |
| Kobold Shaman | Chain Lightning, staff jab pushes | Unchanged: the one monster that calls lightning | — | |
| Soldier Ant | Plain bite, charge | The charge pushes (about 1.5 m); **Alarm scent:** its bite marks the hero, and every ant within 20 m comes | — | Code: alarm |
| Stone Golem | Punch, smash, revives once | **Hurl Boulder:** tears up a rock and lobs it at a hero out of reach, staggering (the cube's arc and landing ring) | Earth 50% · water 50% | Data; look: the boulder |

### Cathedral

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Vigil Eye | Physical gaze ray; paralyzes whoever hits it in melee | The focus ray hurts (air); **Bewildering Gaze:** confuses the hero for 3 s on a long cooldown, a gaze like the Medusa's (the pupil widens, turning away avoids it). Up close it flares instead of paralyzing whoever strikes it: a ring the hero steps out of | — | Data: `GazeSpell` |
| Medusa | Gaze petrifies (Stunned 2 s); calls snakes | Unchanged | — | |
| Summoned Snake | Plain bite | **The snake's venom**, at the rat's 35% | — | Data |
| Evil Sorceress | Ice Lance chills, Flash Freeze freezes | Ice Lance; **Ice Prison:** an Ice Wall ring around the hero holds them in for 3 s while the court shoots; **Mirror Image:** two copies of her that cast harmless lances and burst at one hit | Water 25% · fire 25% | Code: a wall around the hero; data: the copies are summons |
| Wraith | Scythe sweep that drains half | Plain scythe; **Soul Siphon:** a beam that drains the hero while they stay within 7 m in its sight; breaking sight or distance ends it | Water 50% · fire 50% | Code: a channelled beam |

### Sanctum

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Imp, Summoned Imp | Plain claw; the imp blinks | **Blinks behind the hero** and claws its back, which lands Vulnerable as any hit from behind; flies (open decision) | Fire 50% · water 50% | Code: a blink behind the target |
| Succubus | Dagger stabs drain half; the kiss pulls 3.5 m | Unchanged; dodges | Fire 50% · water 50% | |

### Ambushers

| Monster | Today | Proposed | Resists · weak | Build |
| --- | --- | --- | --- | --- |
| Mimic | Plain chomp and tongue lash | **The tongue lash pulls** the hero 2 m toward the chomp | · fire 25% (a wooden chest) | Data |

After this no monster casts Fireball or Flash Freeze: the skeleton mage raises the dead and the Overlord bleeds the hero instead.

## Gatekeeper kits

A gatekeeper is the realm's exam, so its kit grows with depth: an attack for each range, then a support cast and a call, each phase adding or quickening one. This replaces the [attack kits](monster-attack-kits-plan.md) rule that gatekeepers have at most three attacks; phases now unlock one ability, but never a second copy of an action, so the Minotaur's frenzied charge and the cube's frenzied lob become one action each with the phase tempo (`CooldownByPhase`).

| Gatekeeper | Depth | Today | Kit | Build |
| --- | --- | --- | --- | --- |
| The Forsaken Warden | 5 | Slash, guard-breaking overhead, Tremor from phase 2 | Slash, overhead; **Jailer's Chain** from phase 2 instead of Tremor: a chain thrown at a hero beyond its reach drags them to its sword. A jailer chains; the troll stomps | Data: a pulling bolt, as the succubus's kiss; look: the chain |
| The Minotaur | 10 | Punch, smash, charge, frenzied charge | Punch, smash, charge; **Bellow** at half health: Rage and Haste on itself, the labyrinth ringing | Data |
| The Gelatinous Cube | 15 | Plain engulf, goo lob that holds and digests, slowing trail | **Swallow:** the engulf draws the hero inside, holds and digests; **the lob slows**, as its trail does; **Divide** at half health: two acid blobs bud off | Data |
| The Troll | 20 | Guard-breaking club, Rockfall | Club; Rockfall, its slam bringing the ceiling down; **Stomp** at whatever stands at its heels, so getting behind the slow turner is no free win; **Regenerate** at half health, which a stagger interrupts like any cast | Data |
| The Vampire Overlord | 23 | Fireball; winged at half health: swooping bite, Flash Freeze | **Crimson Lance**, a lance of blood that heals him by half of what it deals; **Bolt of Darkness**, which blinds the hero for 3 s; **Call Bats**, a swarm of three; winged: the swooping bite, **draining** too, and **Mist Step**, a blink in his purple smoke when the hero closes in. Weak to fire 25% | Data and the drain entry; looks: lance, bolt |
| The Horned Demon | 25 | Burning cleave, calls imps | Cleave, imps; **Devour:** seizes an imp beside it and eats it to heal, so killing imps starves it; **Brimstone:** burning stones rain across the room and leave burning ground (which flyers cross unharmed) | Code: devour; data: falling strikes that leave a burning patch |

- **Resistances teach the elements,** each gatekeeper a step harder (non-final monsters capped at ±50%): the Forsaken Warden earth +25% and air −25%; the Minotaur water +35% and fire −35%; the Gelatinous Cube water +50%, earth +25% and air −50%; the Stone Golem earth +50%, fire +25% and water −50%; the Vampire Overlord fire −50% and +25% to everything else; the Horned Demon fire 100%, earth and air +25% and water −50%. Arcane always lands whole.
- **The cube's swap:** a cube engulfs and digests whoever it touches; a glob of goo sticks. Today it stuns the hero from 13 m every 3.5 s below half health while its engulf is a plain hit; after the swap it controls range with slows and closing in is the danger.
- **The Overlord's blood:** the Crimson Lance is physical, a spear of hardened blood that armor stops; the Bolt of Darkness deals nothing and only blinds, so the bats find a hero who cannot see them.
- **Drain becomes an entry.** Today `DrainComponent` feeds on an actor's direct melee hits only, so the lance could not drain. A drain is a Health entry that heals the attacker a share of the hit it rides, beside Health over time's share of the hit, so it needs no new effect: the succubus's dagger, the wraith's siphon and the vampire's lance and bite author it, and the component goes.
- **Summons and copies** (bats, divided blobs, raised minions, mirror images) are summoned definitions on existing scenes, as the demon's imps are imps: no rewards, gone with their caster.

## New capabilities

What the moves above need beyond data, each built once and named by role, never by monster:

| Capability | Users | What it adds |
| --- | --- | --- |
| Alarm | Orc Captain, Soldier Ant | Every ally of the caller's kind within a radius gets the hero as its target and comes |
| Gaze at a burst | Kobold | A thrown burst applies its entries only to a hero facing it, by the gaze's facing rule |
| Grasp | Sewer Tentacle | A hold its source keeps until its poise breaks, it dies or the hold's maximum runs out ([roster](realm-monster-roster-plan.md#capabilities)) |
| Wall around the hero | Evil Sorceress | Ice Wall's ring raised around a target, holding it in instead of holding monsters out |
| Channelled beam | Wraith | A beam that ticks its entries while its target stays in range and sight, ending when either breaks |
| Blink behind | Imp | A blink that lands behind its target instead of within a spread around the caster |
| Devour | The Horned Demon | Consumes a summoned ally in reach and heals by a share of its health |
| Drain entry | Succubus, Wraith, Vampire | A Health entry healing the attacker a share of its hit; `DrainComponent` goes |
| Ground-borne contacts | Every stomp, spear, trap and patch | Built: `GroundBorne` contacts skip `NavigationLayer.Air` flyers |

## Guards and dodges

Implemented except the new dodgers. Only the Skeleton Warrior, the Orc Captain and the Warden guarded, and only the Skeleton Warrior dodged ([roadmap](../development-roadmap.md#combat-design-to-revisit)). Play showed two faults: guards walked at half speed behind a raised guard, and the skeleton dodged 75% of heavy blows, 0.04 s into their wind-up, because its guard share became a dodge whenever a blow broke guards.

- **A shield or a sword guards; a quick, light fighter dodges.** The Skeleton Warrior, the Orc Captain and the Warden guard, and the skeleton no longer dodges. The ghoul and the succubus will dodge, if their rigs have dodge clips; until then no monster dodges.
- **A guard holds its ground.** A raised guard does not move. Once it lowers, when the hits stop or its maximum hold runs out, it rests a second (`EnemyDefenseStrategy.GuardRest`) while the monster closes in open to hits, so a hero shooting from range sees it advance between guards.
- **A blow the guard cannot hold meets the dodge chance alone.** The guard's share stands and takes it, so a heavy blow is the answer to a guard. Bracing instead would turn most heavies into parries, since a guard raised late in a heavy's wind-up holds its parry window over the contact.
- **Reaction time, not a roll on the hit.** Avoidance stays timing, as [combat contact](../combat-system.md#contact-resolution) requires: a monster reacts after a delay drawn per wind-up between `ReactionDelayMin` and `ReactionDelayMax` (0.2–0.45 s; the Warden 0.15–0.35 s). A dodge after the wind-up comes too late; a guard still rises, for the blows that follow. A quick blow from idle (a sword's slash makes contact in about 0.16 s) therefore always lands, and a guarding monster then turtles until a heavy blow, a flank or a pause opens it. The harness's forced defense modes keep their quick reaction, so it shows each defense reproducibly. Once dodgers exist, the harness measures the share of heavy blows each avoids, aiming at roughly a third.

## Delivery

1. **Now** (implemented): guards that hold their ground and rest, reaction time, the dodge chance alone against unguardable blows, and the orc shaman's dropped Regenerate and Healing Light, one of the five one-level doses slice 4 had to move.
2. **Code beside slice 4:** pushes as `PushEffect`s (the mimic's pull, the ant's push, the Warden's chain), the drain entry and ground-borne contacts.
3. **Slice 4's data pass:** the moves marked data, realm by realm, each with its look and priced with the rest of the list, and the ghoul's and succubus's dodges.
4. **New capabilities,** each landing with its first user.
5. **Gatekeeper kits,** one at a time with their looks, once summons are priced ([roster slice 2](realm-monster-roster-plan.md#slices)): `derive` prices a gatekeeper by its first damaging action, so each kit is measured in the harness against its floor's budget share.
6. **Slice 6:** the blow elements and resistances, then the monster derive, which re-priced the three monsters whose blows turned elemental (done).

## Open decisions

1. **Imps fly.** They have wings, and as flyers they would cross pits and shrug off ground spells, which the Sanctum lacks today. Alternative: they keep walking and blinking.
2. **Which moves first.** Every move above is optional on its own; the data ones are cheap, the code ones each a small capability.
