# Active monster catalog

The tables list every monster the dungeon spawns, realm by realm. Gameplay definitions and policies in Godot Resources are authoritative; this is a reference summary, not a second stat database. See [Monster authoring](../monster-authoring-design.md) for composition, [Level design](../level-design.md#encounters) for encounter budgets and persistence, and [Realm content](../realm-content.md#realm-by-realm) for how each realm's cast grows floor by floor.

The encounter catalog (`scenes/levels/encounters/encounter_catalog.tres`, one file per pack in `packs/`) prices each floor's packs against its budget. Availability lists the depths where a pack's placement introduces it. Placements with an open window return on deeper floors at a third of their weight, together at most a quarter of a floor's draws, until their threat lies more than 6 levels below the floor's depth; thieves always return. Gatekeepers, nests and mimics stay with their realm (`*_encounters.tres`). The realm's second floor turns its first two encounters into destructible nests, and its last floor holds its gatekeeper, if it has one.

Each Role names the monster's spells. They are the monster's own resources, not the hero's ([shared spell definitions](../weapon-attack-system.md#shared-spell-definitions)): one level, no mana, a cooldown on the casting action, one shot with its full splash, no relay through the caster and no Exposed mark.

## Garrison, depths 1–5

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Skeleton Minion](../../scenes/enemies/skeleton/skeleton_minion_definition.tres) | Direct melee | Depths 1–5 |
| [Skeleton Warrior](../../scenes/enemies/skeleton/skeleton_warrior_definition.tres) | Melee with guard holding ground and conditional riposte | Depths 1–5 |
| [Skeleton Crossbowman](../../scenes/enemies/skeleton/skeleton_crossbow_definition.tres) | Projectile-only distance fighter; locks aim 0.6 s before firing | Depths 2–5 |
| [Skeleton Mage](../../scenes/enemies/skeleton/skeleton_mage_definition.tres) | Death Coil physical projectiles, Raise Minion (`skeleton_summoned`) and Enfeeble (`Weakened`) | In warbands from depth 4, bringing two Skeleton Minions |
| [Skeleton Minion, raised](../../scenes/enemies/skeleton/skeleton_summoned_definition.tres) | Brittle skeleton raised by a Skeleton Mage; pays no rewards and scatters with its summoner | Only through Skeleton Mage |
| [Ghoul](../../scenes/enemies/undead/ghoul_definition.tres) | Quick melee skirmisher. Rakes or stuns for 1 s with its rising claw, then backs away | With two buried Zombie Walkers in graveyards and crypts on depths 3–4, fading over the next two floors; returning below, in lower Prison crypts too |
| [Zombie Walker](../../scenes/enemies/undead/zombie_walker_definition.tres) | Slow, sturdy melee pursuer that swipes and bites; its death leaves a rot cloud: gas that swells up for a moment, then poisons whoever stands in it for about four seconds and is harmless once it thins out; clouds of a pack overlap and add up | Buried beside graves and tombs, a whole pack digging itself out together when the hero comes close to one: three in graveyards and crypts on depths 3–5, four or five on depth 4, or two around a Ghoul on depths 3–4, fading over the next two floors; returning below, with packs of three favored again in Prison crypts on depths 9–10 |
| [Plague Rat](../../scenes/enemies/rat/rat_definition.tres) | Venomous bite and single-move lunge, then retreat; bounded low-health override | Alone on depth 1, packs of three on depths 1–2, hordes of five from depth 2, packs and hordes favoring rooms tagged `warrens` or `stores`; and bone nests |
| [Spiderling](../../scenes/enemies/spider/spiderling_definition.tres) | Swarmer: small spider in broods; venomous bite and single-move lunge, then darts back | Alone on depth 2, broods of three on depths 3–4 favoring rooms tagged `ruins`, swarms of five living in ruins on depths 4–5 |
| [Giant Spider](../../scenes/enemies/spider/giant_spider_definition.tres) | As large as the hero: curls her abdomen over her back and shoots harmless webbing that holds the hero fast for 4 s, lunges on a webbed hero and bites with venom, then darts back | Alone or with three spiderlings that swarm a webbed hero, living in ruins, from depth 5 |
| [Forsaken Warden](../../scenes/enemies/forsaken_warden/forsaken_warden_definition.tres) | Gatekeeper: sword and guard with conditional riposte; throws a chain that drags a distant hero all the way in and stuns them; strides round a pillar after a hidden hero | Depth 5 |

## Prison, depths 6–10

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Giant Bat](../../scenes/enemies/bat/giant_bat_definition.tres) | Swarmer that flies on the air grid over water, pits and low solids; bites and swoops, darting erratically so it never holds still | Depths 6–10 and 16–20, and bat roosts; favor caverns |
| [Orc Warrior](../../scenes/enemies/orc/orc_warrior_definition.tres) | Armored melee grunt: chop, diagonal and sweep swings, plus self Bloodlust below 35% health (+25% damage and speed for 20 s) | Depths 6–10 |
| [Orc Spearman](../../scenes/enemies/orc/orc_spearman_definition.tres) | Skirmisher and shooter: keeps his distance throwing javelins, stabs up close, and occasionally sidesteps attacks | Sentries from depth 6, guard posts from depth 7, vanguards from depth 8 |
| [Orc Shaman](../../scenes/enemies/orc/orc_shaman_definition.tres) | Caster: earth missile volleys; Haste on nearby orcs | In warbands from depth 8 |
| [Orc Captain](../../scenes/enemies/orc/orc_captain_definition.tres) | Brute: morning-star chops and sweeps, shield guard, bash and riposte; rallies nearby orcs with Rage (+25% damage and speed for 30 s) | Guard posts from depth 7, vanguards from depth 8 |
| [Ghost](../../scenes/enemies/undead/ghost_definition.tres) | Slow, pale drifter that passes through discovered closed doors and walls with walkable floor on both sides. Its chilling touch slows the hero for 3 s | Pairs from depth 7, returning below; favors rooms tagged `graves`, `crypt` and `cells` |
| [The Minotaur](../../scenes/enemies/minotaur/minotaur_definition.tres) | Gatekeeper: punches, guard-breaking smash and lane-warned charge (`Water +35% · Fire −35%`); below half health adds Bellow (`Rage` + `Haste`) and frenzy charges | Depth 10 |

## Sewer, depths 11–15

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Nymph](../../scenes/enemies/nymph/nymph_definition.tres) | Thief: jabs and kicks; her first damaging hit steals a pack item, then she runs and blinks away and vanishes with it unless killed first | From depth 11 to the Cathedral, favoring rooms tagged `water`; at most one a floor on three floors of a run |
| [Sewer Rat](../../scenes/enemies/rat/sewer_rat_definition.tres) | The plague rat's scene with Sewer-strength stats, in packs and hordes | Packs from depth 11, hordes from depth 12, favoring rooms tagged `warrens`, then `stores` |
| [Acid Blob](../../scenes/enemies/slime/acid_blob_definition.tres) | Keeps its distance and spits acid. Bursts at close range and can slam while recovering. Its pools and movement trail poison the hero. | Alone from depth 11, pairs and slime vats from 12, trios from 13 |
| [Giant Rat](../../scenes/enemies/rat/giant_rat_definition.tres) | Brute on the plague rat's scene at the hero's size, in brown fur: a venomous bite and a rush, leading three sewer rats | Hordes from depth 13, favoring rooms tagged `warrens`, then `stores` |
| [Snake](../../scenes/enemies/snake/snake_definition.tres) | Coiled, concealed ambusher that wakes within 3.5 m; venomous bite and lunge | Alone on depths 11–20, in pairs on depths 13–15 |
| [Sewer Tentacle](../../scenes/enemies/tentacle/sewer_tentacle_definition.tres) | Water ambusher: follows the hero along the bank under water, given away only by faint bubbles, then erupts straight into a slam aimed where the hero is heading; slams and sweeps, over railings too, then dives: to another bank of its water after a few seconds, or to follow again once the hero leaves its reach; once, when badly hurt, it flees to a far bank and ambushes again from there | One per room with water, from depth 11 |
| [The Gelatinous Cube](../../scenes/enemies/gelatinous_cube/gelatinous_cube_definition.tres) | Gatekeeper: slow (`Water +50% · Earth +25% · Air −50%`); lobs acid globs (`spit_glob`) over cover, engulfs up close, drags a poisoning `AcidTrailComponent` slick and splits two acid blobs at 1/3 and again at 2/3 health lost | Depth 15 |
| [Acid Blob, divided](../../scenes/enemies/slime/acid_blob_summoned_definition.tres) | Acid blob budded off a weakened Gelatinous Cube; pays no rewards and leaves with it | Only through Gelatinous Cube |

## Mines, depths 16–20

The Stone Golem guards the Mines' last floor and bat roosts are the realm's nests. Giant bats and lone snakes have placements of their own here, beside the kobolds, ants and trolls; the [roster plan](../specs/realm-monster-roster-plan.md) proposes the rest of the cast.

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Troll](../../scenes/enemies/troll/troll_definition.tres) | Brute bigger than the hero that guards its room or hunts in pairs: heavy, guard-breaking club swings and an interruptible Regenerate cast | Alone from depth 17, with two bats from depth 18, in pairs from depth 19; favors caverns |
| [Soldier Ant](../../scenes/enemies/ant/soldier_ant_definition.tres) | Fast swarmer that closes in and snaps its mandibles up close | Pairs from depth 16, favoring rooms tagged `caverns` (caverns, ore chambers, lake and crystal caverns) |
| [Black Ant](../../scenes/enemies/ant/black_ant_definition.tres) | The soldier ant's larger, black-plated tier: telegraphed charge and mandible bite | Alone or leading two soldier ants from depth 18, favoring caverns |
| [Rattlesnake](../../scenes/enemies/snake/rattlesnake_definition.tres) | The snake's sandy tier with a rattle on its tail: lies coiled until the hero comes within 4.5 m, rattles for half a second, then bites and lunges; half its bites sap 4 Strength and 15% speed for 8 s | Alone or in pairs from depth 19, favoring rooms tagged `ruins` |
| [Kobold](../../scenes/enemies/kobold/kobold_definition.tres) | Scrappy mine scavenger with a hatchet: closes in with its band and chops | Pairs from depth 16, bands with a shaman from depth 17 or a foreman from depth 18, favoring the mine workings (`workings`) |
| [Kobold Foreman](../../scenes/enemies/kobold/kobold_foreman_definition.tres) | Larger mine leader with a pickaxe and wooden shield: chops, sweeps, guards and shield bashes | Leading bands with a kobold and shaman from depth 18, favoring the mine workings (`workings`) |
| [Kobold Shaman](../../scenes/enemies/kobold/kobold_shaman_definition.tres) | Caster with a kobold staff: keeps its distance and calls chain lightning, crackling like the Mines' crystals, onto the hero; jabs a hero who closes in back out of reach | With kobolds from depth 17, favoring the mine workings (`workings`) |
| [Kobold Slinger](../../scenes/enemies/kobold/kobold_slinger_definition.tres) | Shooter in blue-grey scales: keeps its distance and slings stones | With a kobold from depth 16, in pairs from depth 17, favoring the mine workings (`workings`) |
| [Leprechaun](../../scenes/enemies/kobold/leprechaun_definition.tres) | Thief: a small kobold in green with gold trim that darts in and jabs; its first hit steals half the hero's gold, then it runs and blinks away and vanishes with it unless killed first, dropping the coins | Alone from depth 16, at most one a floor on three floors of a run; a rare visitor in the Prison from depth 8, favoring the mine workings (`workings`) |
| [The Stone Golem](../../scenes/enemies/golem/stone_golem_definition.tres) | Gatekeeper (`Earth +50% · Fire +25% · Water −50%`): punches, guard-breaking smash, boulders lobbed at a distant hero, radial Seismic Slam that throws the hero back 3 m and stuns them for 0.8 s, and revives once from rubble | Depth 20 |

## Cathedral, depths 21–23

The Vampire Overlord guards the Cathedral's last floor. It has no nests or mimics yet: Medusa, the Vigil Eye, wraiths, Gargoyles, the Evil Sorceress's court, the Cathedral cultists and the Werewolf are its own packs so far, and the rest of each floor's budget goes to the earlier realms' monsters that still return there until the rest of its [planned cast](../specs/realm-monster-roster-plan.md) lands.

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Medusa](../../scenes/enemies/medusa/medusa_definition.tres) | Elite caster that keeps her distance: calls two small snakes, then a telegraphed gaze that turns a hero still facing her to stone for 2 s | Depths 21–23, at most one a floor on two floors of a run, favoring chapels and shrines (`shrine`) |
| [Snake, summoned](../../scenes/enemies/snake/snake_summoned_definition.tres) | Small snake Medusa calls; venomous bite (35% poison), pays no rewards and leaves with her | Only through Medusa |
| [Gargoyle](../../scenes/enemies/gargoyle/gargoyle_definition.tres) | Roaming or disguised among statues, wakes its formation together | From depth 22 through the Sanctum |
| [Evil Sorceress](../../scenes/enemies/sorceress/evil_sorceress_definition.tres) | Caster and leader of a risen court: raises every ally that falls near her, again and again at half health, until she dies and the risen fall with her; any flinch stops the cast. Keeps her distance behind an ice lance, and a frost nova freezes a hero who closes within 3 m | With a Crypt Warrior and two Crypt Minions from depth 22, at most one a floor on two floors of a run |
| [Crypt Warrior](../../scenes/enemies/skeleton/crypt_warrior_definition.tres), [Crypt Crossbowman](../../scenes/enemies/skeleton/crypt_crossbow_definition.tres), [Crypt Minion](../../scenes/enemies/skeleton/crypt_minion_definition.tres) | The Garrison's skeletons at Cathedral strength, in pale bone and the court's red | In the Evil Sorceress's court; the Crossbowman has no encounter at present |
| [Vigil Eye](../../scenes/enemies/eye/vigil_eye_definition.tres) | Caster that hovers at range on the air grid and fires an instant focus beam after its aim locks; when the hero is close it blinks and flares, paralyzing whoever stays in the ring for 1.5 s | Depths 21–23, at most one a floor, favoring chapels and shrines (`shrine`) |
| [Wraith](../../scenes/enemies/undead/wraith_definition.tres) | Floats over pits on the air grid; draws back its scythe for a broad sweep, and every hit heals it by half the damage dealt | Alone from depth 21, in pairs from depth 22; favors rooms tagged `crypt` |
| [Cultist Zealot](../../scenes/enemies/cultist/cultist_zealot_definition.tres) | Standard melee cultist with a gilded mace: closes in with chops and wide sweeps | Pairs and patrols from depth 21, favoring chapels and shrines (`shrine`) |
| [Cultist Bulwark](../../scenes/enemies/cultist/cultist_bulwark_definition.tres) | Elite shield-bearer with a morning star and iron tower shield: guards and parries incoming swings and answers with a riposte or shield bash | Cathedral patrols and covens from depth 21, favoring chapels and shrines (`shrine`) |
| [Cultist Arcanist](../../scenes/enemies/cultist/cultist_arcanist_definition.tres) | Caster with a horned staff: hurls traveling lightning orbs at range or up close, and shields allies with an arcane ward | Cathedral patrols and covens from depth 21, favoring chapels and shrines (`shrine`) |
| [Werewolf](../../scenes/enemies/werewolf/werewolf_definition.tres) | Elite brute: closes across half a hall with a telegraphed pounce lunge before tearing in with one- and two-handed claw swipes, a grab and bite, and an uninterruptible rending smash | Alone from depth 22, at most one a floor on two floors of a run |
| [The Vampire Overlord](../../scenes/enemies/vampire_overlord/vampire_overlord_definition.tres) | Gatekeeper: tethers a draining Arcane Life Drain beam, calls summoned bats, flies over low obstacles after a distant or hidden hero, and slips behind a close one with Mist Step; at half health transforms into a winged form adding draining Swooping Bites | Depth 23 |
| [Giant Bat, summoned](../../scenes/enemies/bat/bat_summoned_definition.tres) | Lesser bat called by the Vampire Overlord; pays no rewards and leaves with him | Only through Vampire Overlord |

## Sanctum, depths 24–25

The Horned Demon guards the Sanctum's last floor. Imp flocks and succubi are its own packs so far; the rest of each floor's budget goes to returning monsters, mostly the Cathedral's. It has no nests or mimics.

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Imp](../../scenes/enemies/demon/imp_definition.tres) | Swarmer: a small winged demon that blinks around the hero, claws and darts away | Flocks of three from depth 24, at most two flocks a floor |
| [Succubus](../../scenes/enemies/succubus/succubus_definition.tres) | Standard: nimble dodger; from a few strides a telegraphed kiss pulls the hero 3.5 m to her side and enfeebles them for 4 s, and each dagger stab heals her by half the damage it deals | Alone from depth 24, at most one a floor |
| [Imp, summoned](../../scenes/enemies/demon/imp_summoned_definition.tres) | A lesser imp the Horned Demon calls; claws, pays no rewards and leaves with it | Only through the Horned Demon |
| [The Horned Demon](../../scenes/enemies/demon/demon_definition.tres) | Final gatekeeper twice the hero's height: a burning greatsword cleave, calls up to two imps, and in phase 2 calls Hellfire Rain meteors with unblockable landing rings leaving Burning Ground (`Fire +100% · Water −50%`) | Depth 25 |

## In any realm from the Prison on

| Monster definition | Role | Availability |
| --- | --- | --- |
| [Mimic](../../scenes/enemies/mimic/chest_mimic_definition.tres) | Waits disguised as a real chest; wakes when opened, lingered beside or hit, then bites and lashes | Each placed chest at depths 6–20 has a 15% chance |

Stats, rewards and policy tuning live in the linked definitions and Resources. The [balance model](../balance-model.md#game-content) derives each monster's health, armor and damage from its archetype and `BalanceDepth`, and its threat level from measured fights; there is no automatic depth scaling or monster level.

Use the [Asset Studio character catalog](../../asset-studio/catalogs/characters/README.md) for published monster models and previews, including the [rat](../../asset-studio/catalogs/characters/beasts/rat/lineup.png) and [Warden](../../asset-studio/catalogs/characters/bosses/forsaken_warden/lineup.png). The gameplay roster above is separate from the art catalog: Studio art for future monsters does not automatically add them to encounters.

The four skeleton variants use KayKit models; their linked gameplay definitions select the active scenes. The crossbowman reuses the skeleton rig with its own visible crossbow and animation. Skeleton models are KayKit CC0; Studio sources retain their own recorded provenance in [attributions](../../assets/ATTRIBUTIONS.json).
