"""
Design parameters of the Rogue Gauntlet balance model.

Every number the game's balance derives from lives here. `docs/balance-model.md` explains the
model; `simulate.py` turns these parameters into target tables and difficulty estimates, and `derive` writes the
game's values from them.

Conventions: `(a, b)` pairs are values at depth 1 and depth 24, interpolated linearly. Multipliers are
relative to the reference hero or the standard monster at the same depth. Times are seconds.
"""
import json
from pathlib import Path

# Floors of each realm from the surface down (WorldAtlas.Realms, checked by the audit): the Garrison, Prison, Sewer and
# Mines, then the Cathedral, which ends on the Vampire Overlord, and the Sanctum below it, which ends on the Horned
# Demon. Every realm ends on its gatekeeper.
REALMS = [5, 5, 5, 5, 3, 2]
DEPTHS = sum(REALMS)
VICTORY = DEPTHS + 1          # only a run that clears the final floor reaches this milestone
LEVEL_CAP = 25

# --- Difficulty dial: the standard monster against the reference hero ---------------------------
STANDARD = dict(
    hits_to_kill=(5.5, 7.0),   # landed reference sword hits (no crit) to kill a standard monster; misses come on top
    # Standard monster hits (after the hero's armor) to kill the reference hero: few on the first floors, where a weak
    # hero must fear every blow as in Shattered Pixel Dungeon, and more once levels and gear have earned them.
    hits_to_die=(9.0, 20.0),
    spread=0.35,               # damage range is mean * (1 -/+ spread)
    # Ordinary monsters (not gatekeepers) hold at least this many average hits of the heaviest class weapon at their
    # authored depth, so a one-blow kill takes a high roll or a crit instead of being routine. An archetype's own
    # `min_hits` overrides it.
    min_hits=1.25,
)

# How a fight opens: monsters notice the hero `gap` metres away; the hero moves at `hero_speed` (the stat sheet's `BaseSpeed`,
# which `derive` writes) and walks up to shooters at `close_speed`, zig-zagging at two thirds of it; at most `melee_cap` melee
# monsters reach the hero at once.
# `rest` = seconds of exploring between packs, during which mana regenerates (health does not).
# Blows land one at a time: the hero's first `strike` seconds after a monster comes within reach (a swing's contact),
# a monster's first its archetype's `windup` seconds after it does, then each every attack cycle.
# `uptime`: the share of its attack cycles, the first included, an ordinary melee monster actually starts while
# fighting; the hero's footwork and hits keep the rest from starting. Shooters, casters and the gatekeeper attack
# on every cycle. Playtests measured 10-43% before monster attacks committed and hits stopped pushing them back, and
# 46-76% since (61% over three logs, 76% in the one log with the current monster speeds). `playtest` reports it per
# archetype.
# `footwork`: stepping out of reach is most of melee avoidance, so it needs a monster slower than the hero. SKILL's melee
# avoidance holds in full against monsters at most this share of the hero's speed and fades linearly to nothing
# against one as fast as the hero. Fitted to one player's four playtests: rats avoided 64% at 0.56 of the hero's speed
# and 10% at 0.87, with the same bite.
# `ranged`: the metres a hero with a focus or a crossbow fights from, which decides whether a spread shot's side shots
# still strike a lone monster (unmeasured: fit it from a playtest's cast distances).
ENGAGEMENT = dict(gap=4.0, hero_speed=6.0, close_speed=4.0, melee_cap=3, rest=20.0, strike=0.15, uptime=0.75,
                  footwork=0.4, ranged=6.0)

# --- Attributes: what one point buys ----------------------------------------------------------
ATTRIBUTES = dict(
    hp_base=250.0,             # max health at level 1 with 10 Vitality
    hp_per_level=35.0,         # max health per level, before Vitality
    hp_per_vit=0.04,           # max health +4% per Vitality point above 10
    damage_per_str=0.03,       # physical damage +3% per Strength point above 10
    crit_per_dex=0.01,         # critical chance per Dexterity point (crits deal x2)
    spell_per_int=0.03,        # missile and spell damage +3% per Intelligence point above 10
    # Every class affords one first-tier cast from a full pool (Barbarian 55, Knight 59, Rogue 67); the Mage's 95 at
    # Intelligence 15, which prices spells (MAGIC `cap`), stays where it was.
    mana_base=35.0,
    mana_per_int=4.0,
    mana_regen=0.02,           # share of max mana regenerated per second (MAGIC)
)
CRIT_MULTIPLIER = 2.0
HOMING_ASSIST = 0.1           # share of missed attacks a homing projectile still lands
MAGIC_ARMOR_SHARE = 0.0       # share of armor that applies to missiles and spells (0 = magic ignores armor)
# Armor blocks a uniform roll in [0, armor] from a physical hit, but a hit always deals at least `minimum` (a smaller hit
# deals itself), as in Shattered Pixel Dungeon and Dungeon Crawl. The game's ArmorRules holds the same minimum; `audit`
# checks it.
ARMOR = dict(minimum=5.0)

# --- Gear -------------------------------------------------------------------------------------
GEAR = dict(
    # Reference one-handed sword mean hit at depth 1 (a T1 sword rolls 10-25) and its growth per depth: about 3x from tier 1
    # to tier 5, like Shattered Pixel Dungeon's base weapons; quality and affixes add the rest, as Diablo II's magic
    # modifiers do. Armor follows the same curve.
    weapon_hit=(18.5, 1.05),
    found_bonus=(0.0, 0.25),   # quality and affixes on the armor a hero is expected to wear (weapons: WEAPON_SUPPLY)
    tier_lag=1,                # depths before the expected hero wears a newly introduced tier (its band: world.tier_bands)
    # A class's starting weapons are worn (Poor): this share of a tier 1 weapon's damage. The expected hero keeps them
    # until the floors' loot (WEAPON_SUPPLY) likely gave it something better (model.expected_weapon).
    starter=0.7,
    # Wood is a terrible weapon: wooden melee weapons (practice swords, clubs, mallets: the `wooden_weapon` roll table)
    # deal and stagger this share of their kind and tier, 5-10 damage at tier 1. Crossbows, wands and staves are wooden
    # by nature and keep full strength.
    wooden=0.25,
    # Armor of a Normal medium piece, as a share of the reference sword's mean hit at its tier's depth, so armor numbers
    # stay in the weapons' range: a T1 medium body piece holds about 15, a helmet 5 and a shield 10. Body armor holds about three
    # helmets, as in Diablo II; a shield protects without timing, so all its worth is armor: fitted to the Knight with the
    # unmeasured 15% block it replaced.
    slot_armor=dict(body=0.75, helmet=0.25, shield=0.55),
    # Armor weight: `armor` multiplier, `avoid` = the share of landed hits its dodge distance adds or removes, and the
    # body piece's movement `speed` and `dodge` distance factors (helmets keep both). Medium body armor shortens the dodge
    # by a third, heavy halves it and slows its wearer 15%, which costs footwork (ENGAGEMENT) on top. The avoid shares
    # are unmeasured guesses for those rules.
    weight=dict(light=dict(armor=0.65, avoid=+0.05, speed=1.05, dodge=1.0),
                medium=dict(armor=1.0, avoid=-0.05, speed=1.0, dodge=0.67),
                heavy=dict(armor=1.7, avoid=-0.15, speed=0.85, dodge=0.5)),
)

# Weapon kinds relative to the reference sword: hit multiplier, seconds per attack, hands, and `spread`: the damage range
# is mean * (1 -/+ spread). Ranges are wide, as in Diablo II and Shattered Pixel Dungeon: daggers +-35%, one-handed
# weapons and crossbows +-40%, two-handed melee +-60%, so a big hit is possible but not routine (Diablo II's Great Axe
# rolls 9-30, Shattered's Greataxe 5-45). Magic foci keep +-25%, a missile's steady damage.
# `cleave` = the chance that each other engaged monster is also struck: every swing hits every monster in its arc
# (scenes/attacks/melee_profiles/), and each one beside the target is in it on its own chance, so a crowd of three can
# all be struck. Twelve playtests (2026-11-13..12-08) give 0.5-0.7 per other monster beside a landed one-handed axe or
# sword swing (120 degrees, 2.5 m), about the same with two monsters close as with three. They predate the traced
# crowd (`attack.crowd`, the monsters within reach as contact opens), so `calibrate` guesses it from the monsters
# that attacked shortly before, and the answer moves with that window; 0.6 stands until a playtest measures it. The
# other kinds scale it by their arc's angle and, below 2.5 m, its reach: two-handed swords slash 140 degrees, daggers
# reach 1.9 m and spears thrust a line at one monster. At most `melee_cap` (ENGAGEMENT) are engaged:
# crowds of four or more attacking within 2 s were 1 in 138 monster attacks, as the hero's attack slots hold
# wind-ups to two at once.
# `darts` split a volley, each dealing `dart_scale` of the hit and homing on its own monster of the pack, the target first
# (AttackDefinition.SpreadsOverTargets), so a lone monster takes them all. One-handed melee kinds share the sword's damage per second and differ
# in hit size (bigger hits cut through armor); two-handed melee kinds trade speed for reach and bigger hits, and deal a
# fifth more a second than one-handers to pay for the shield they give up: a hero fares about the same with either
# (`simulate.py offhand barbarian`), the two-hander striking the crowd harder, the shield asking less of its timing. Ranged
# kinds hit one target and pay for it with `kite` (SKILL). The crossbow holds its aim between shots: `refire` = the share of a shot after which the next one may start,
# raised (the animation profile's RefireStart), so `cycle` is the held-aim shot rate and PerformDuration = cycle / refire.
# Its plain bolts deal 111% of a sword's damage per second, as a bolt hits one monster where a swing catches the crowd beside its target, its
# special bolts (BOLTS) add the burst, and the wand sits the mage at parity. Kinds no class starts with are not in the
# parity runs.
WEAPONS = {
    "sword_1h": dict(hit=1.00, cycle=0.50, hands=1, spread=0.40, cleave=0.60),
    "dagger":   dict(hit=0.72, cycle=0.36, hands=1, spread=0.35, cleave=0.45),
    "axe_1h":   dict(hit=1.15, cycle=0.575, hands=1, spread=0.40, cleave=0.60),
    "blunt_1h": dict(hit=1.30, cycle=0.65, hands=1, spread=0.40, cleave=0.60),
    "sword_2h": dict(hit=1.55, cycle=0.65, hands=2, spread=0.60, cleave=0.65),
    "axe_2h":   dict(hit=1.73, cycle=0.72, hands=2, spread=0.60, cleave=0.60),
    "blunt_2h": dict(hit=2.01, cycle=0.84, hands=2, spread=0.60, cleave=0.60),
    "spear_2h": dict(hit=1.78, cycle=0.70, hands=2, spread=0.60),  # thrusts one target; reach is not modeled
    "crossbow": dict(hit=1.25, cycle=0.56, hands=2, spread=0.40, ranged=True, refire=0.70),
    # A wand fires quick, small volleys and a staff slow, big ones, at the same missile damage a second per point of
    # hit (darts * dart_scale / cycle). Each dart that lands refills mana (MAGIC `mana_on_hit`), so a wand refills it
    # faster: the sustained caster. Spells scale off the focus's hit, so a staff's bigger hit makes it the burst
    # caster; that hit is fitted so a staff Mage fares as a wand Mage (`simulate.py offhand`): two hands give up the
    # off hand, which on a Mage holds no shield (see the roadmap's gear requirements).
    "wand":     dict(hit=1.00, cycle=0.50, hands=1, spread=0.25, ranged=True, homing=True, darts=3, dart_scale=0.20),
    "staff":    dict(hit=1.20, cycle=0.75, hands=2, spread=0.25, ranged=True, homing=True, darts=3, dart_scale=0.30),
}

# Grades of weapon and armor bases, by file stem without a `_t<tier>` suffix, so a base keeps its grade at every tier
# it drops at: `speed` = its attacks a second over its kind's (WEAPONS `cycle`), `power` = its damage a second, or its
# armor, over its tier's curve, and `family` = the requirement family it asks as instead of its kind or weight; a
# missing base or key is 1. Power runs from 0.85 to 1.1 by name (a short or crooked base below, a royal or gilded one
# above), and only where its family has another base at the tier, so the expected hero's tier keeps its curve; a base
# above it asks a floor's growth more per 5% (REQUIREMENTS), one below asks less, so a class without a ring of its
# attribute still finds bases it handles (`audit` notes a tier where it finds none). At tier 5 that takes 0.85, half a
# tier 4 ring being about three points. Magic robes add 15% armor for asking a Mage's Intelligence and Dexterity. `derive` writes a PerformDuration of the kind's cycle / speed and a mean hit of the
# kind's hit * power / speed, and scales poise and knockback per hit alike, so speed alone trades hit size for rate at
# the same damage a second: a quick base's small hits lose more to armor, a slow base's big ones cut through it and
# stagger sooner. Names pick the grade (a stiletto is quick, an executioner's axe slow); quick runs to 1.15 and slow
# to 0.85, as faster swings outrun their clips' reading and slower ones feel stuck. Wooden weapons stay ungraded, as
# their one- and two-point hits have no room to shrink, and wands and staves keep their kinds' speeds, which already
# split them. See docs/specs/gear-requirements-plan.md#speed.
GRADES = {
    # daggers and rapiers (0.36 s)
    "dagger_short": dict(speed=1.1, power=0.9), "stiletto": dict(speed=1.15), "rapier_steel": dict(speed=1.1),
    "dagger_assassin": dict(speed=1.1, power=1.1), "dagger_dirk": dict(speed=0.9), "dagger_fang": dict(power=1.1),
    # one-handed swords (0.5 s)
    "shortsword": dict(speed=1.1, power=0.9), "saber_steel": dict(speed=1.1), "saber_skeleton": dict(speed=1.1, power=0.9),
    "longsword": dict(speed=0.9), "sword_knight": dict(speed=0.9), "sword_royal": dict(power=1.1),
    "sword_sunblade": dict(power=1.1),
    # one-handed axes (0.575 s) and maces (0.65 s)
    "axe_old": dict(power=0.9), "war_axe": dict(speed=0.9), "axe_bearded": dict(power=0.9),
    "axe_executioner": dict(speed=0.85),
    "club_steel": dict(speed=1.1), "hammer": dict(power=0.9), "battle_hammer": dict(speed=0.9),
    "morning_star_iron": dict(speed=0.9, power=0.9), "hammer_royal": dict(power=1.1),
    # two-handed swords (0.65 s), axes (0.72 s), mauls (0.84 s) and spears (0.7 s)
    "claymore_iron": dict(power=0.9), "broadsword": dict(power=0.9), "broadsword_royal": dict(power=1.1),
    "longblade_crescent": dict(speed=1.1), "greatblade_curved": dict(speed=1.1),
    "scythe_iron": dict(speed=0.9), "battleaxe_skeleton": dict(power=0.9), "halberd_steel": dict(power=1.1),
    "double_axe": dict(speed=0.9), "double_axe_royal": dict(speed=0.9), "battleaxe_gilded": dict(power=1.1),
    "great_axe": dict(speed=0.9), "warhammer_stone": dict(speed=0.85, power=0.9), "spear_steel": dict(speed=1.1),
    "trident_storm": dict(power=0.85),
    # variety models beside those bases
    "sword_sickle": dict(speed=1.1, power=0.9), "axe_cleaver": dict(speed=1.1, power=0.9), "axe_war_pick": dict(speed=0.9),
    "club_jawbone": dict(speed=1.1, power=0.9), "sword_falchion": dict(speed=0.9), "dagger_sai": dict(speed=1.1),
    "trident_coral": dict(speed=1.1), "warhammer_anvil": dict(speed=0.85), "greatsword_flamberge": dict(speed=0.9),
    "glaive_moon": dict(speed=1.1),
    # crossbows (0.56 s a held shot)
    "crossbow_2handed": dict(speed=0.9, power=0.9), "crossbow_heavy": dict(speed=0.85, power=1.1),
    "arbalest": dict(speed=0.9), "crossbow_gilded": dict(speed=0.9),
    # wands and staves keep their kinds' speeds
    "wand_crooked": dict(power=0.9), "wand_bone": dict(power=0.9), "wand_ruby": dict(power=1.1),
    "staff_crooked": dict(power=0.9), "staff_skeleton": dict(power=0.9), "staff_bone": dict(power=0.9),
    "staff_emerald": dict(power=1.1), "staff_rune": dict(power=1.1),
    # shields and heavy armor
    "shield_dragon_scale": dict(power=0.85), "shield_aegis_gold": dict(power=1.1),
    "bloodiron_full_plate": dict(power=0.85), "reaver_plate": dict(power=0.85), "gilded_full_plate": dict(power=1.1),
    "bloodiron_cathedral_helm": dict(power=0.85), "cathedral_helm": dict(power=0.85), "horned_helm": dict(power=0.85),
    # the Mage starts in plain cloth, half a leather coat
    "mage_coat": dict(power=0.5),
    # medium helmets: the black bears are lighter pelts, the wolf's and the ram's skull heavier
    "black_bear_hood": dict(power=0.9), "scarred_bear_hood": dict(power=0.9), "winter_wolf_hood": dict(power=1.1),
    "frosthorn_skull": dict(power=1.1),
    # magic robes: light pieces with a caster's look, from tier 3 (REQUIREMENTS `robe`)
    **{robe: dict(power=1.15, family="robe") for robe in (
        "hermit_robe", "regal_vestments", "astrologer_robe", "pyromancer_coat", "pyromancer_turban", "tidescribe_robe",
        "serpentveil_hood", "glacier_hat", "windstag_hood", "midnight_hat")},
}

# The Unique sets (scenes/items/unique/unique_sets.tres), by base: what each piece asks, authored instead of derived, so
# that pieces of one set suit different classes and only a hero near the end of the run meets a set's stricter ones. Each
# stands `UNIQUE_POWER` over its tier's curve. They come one set a run, so they are no part of a class's own kit
# (`content.gear_by_kit`) nor of the measured weapon supply.
_ANYONE = dict(STR=15, INT=15)
UNIQUES = {
    "raven_mantle": _ANYONE, "raven_hood": dict(DEX=32, INT=18), "crossbow_raven": dict(STR=20, DEX=32),
    "bonehunter_helm": _ANYONE, "bonehunter_harness": dict(STR=28, DEX=16), "axe_dragonbone": dict(STR=28, DEX=16),
    "dread_helm": _ANYONE, "dread_plate": dict(STR=22, DEX=21), "greatsword_obsidian": dict(STR=22, INT=15),
    "crystal_vestments": _ANYONE, "ice_hood": dict(DEX=19, INT=32), "staff_ice": dict(DEX=19, INT=32),
}
UNIQUE_POWER = 1.2
GRADES |= {base: dict(power=UNIQUE_POWER) for base in UNIQUES}

# The magic economy: a focus's missiles build mana and its spell spends it, as Diablo III's generators and spenders do.
# Each dart that damages a monster restores `mana_on_hit` (AttackDefinition.ManaOnHit on the wand's and staff's
# missiles), and the pool regenerates ATTRIBUTES `mana_regen` of itself a second, so the walk between fights refills
# most of it. Spells scale off the focus's hit like missiles, and their levels follow its tier. Every spell's mana per
# cast comes from one budget: what a cast is worth on an expected `pack` of standard monsters, in focus hits, over
# `budget` focus hits per point of mana. spells.py composes that worth (contacts, burns, crowd control, the punish
# window, the mark) and documents each part; the rates it reads:
# - `spread`: packs stand within this many metres of each other, so a splash reaching r metres beyond the struck
#   monster's body reaches r / spread of the rest (`spells.near`). `projectile`: a Fireball's StrikeRadius.
# - `freeze`: the share of its seconds a frozen monster loses, measured in the combat harness
#   (scenes/debug/combat/scenarios/crowd_control.json, read by `simulate.py calibrate`: a pack of three attacking an
#   untouchable hero, a cast every 5 s, hits landed against a pack without the effect).
# - `deceleration`: a push slides at MovementComponent's 6 m/s², but its hit's interrupt frees the monster to start
#   back while it still slides, so it loses the time of a carry slowing at this rate (fitted to the harness's 0.5, 3 and
#   5 m pushes on orc warriors). `room`: walls cut pushes short; the free run behind monsters on generated floors is
#   exponential with this mean in metres (2,825 monster positions, depths 1-25).
# - `slowed`: a chilled monster's share of its speed (SlowStatusComponent). `chill`: the monster-seconds each chilled
#   second takes, which the harness's standing hero cannot measure directly; the simulator plays the slow itself.
# - `burn_share`: a spell's burn takes this share of the expected Mage's hit at each level a second. `derive` writes it as
#   fixed points (HealthOverTime.PointsByLevel), so no single hit changes it.
# - `zone_presence`: average fraction of a monster pack caught in a standing-ground zone per second (unmeasured).
# - `cast`: the seconds a cast takes (MagicStaff.SecondaryPerformDuration).
# - `cap`: no cast is worth more than this share of the Mage's pool where its level drops, so a full pool holds two;
#   `derive` builds each level to fit it (SPELL_RULES).
# - `lone`: a cast on one monster keeps at least this share of its worth on the pack, and `audit` flags a level below
#   it: aimed spells (`aimed`) and area spells with their mark (`area`).
MAGIC = dict(mana_on_hit=2.0, budget=0.115, cap=0.5, pack=3.0, spread=4.0, freeze=1.0, chill=0.30, burn=0.70,
             burn_share=0.25, slowed=0.5,
             deceleration=16.0, room=5.15, cast=0.36, projectile=0.2, zone_presence=0.15,
             bands=dict(tempo=(0.26, 0.34, 0.40, 0.45, 0.50),
                        control=(0.50, 0.50, 0.50, 0.50, 0.50)),
             damage_band=dict(tempo=(0.50, None), control=(0.15, 0.22)),
             lone=dict(aimed=0.5, area=0.4))

# The level rules (docs/balance-model.md#gear), which `derive` builds every spell's level series from:
# - an area spell reaches `reach` metres at level 1 and at its last level, evenly between (unless a spell overrides `radius`);
# - active effects start at `start_level` (1 by default) and grow by `dose` per level, within `max_dose` caps;
# - a cast is worth its band share of MAGIC `cap` (derive band_cap), and damage per contact fills what the effect and
#   the mark leave, never below the level before; an extra wave or target comes only when that holds;
# - Tempo keeps at least 50% of cast worth in damage (`damage_band["tempo"]`); Control keeps damage in 15–22%
#   (`damage_band["control"]`), growing active effects up to `max_dose` before allowing damage above 22% as fallback.
SPELL_RULES = dict(reach=(8.0, 12.0), dose=0.2, damage=0.5,
                   max_dose=dict(push=5.5, freeze=5.0, chill=8.0, stagger=60.0),
                   steps=dict(DamageScaleByLevel=0.05, RadiusByLevel=0.1, effect=0.1,
                              ZoneRadiusByLevel=0.1, ZoneDurationByLevel=0.1))

# Each spell's base, by SpellDefinition file stem, which the level rules (SPELL_RULES) build its levels from.
SPELL_LEVELS = {
    "fireball":        dict(band="tempo", count=("TargetsByLevel", 1, 3), zone_radius=(2.4, 2.8), zone_duration=5.0, dose=dict(burn=2.0)),
    "chain_lightning": dict(band="tempo", count=("TargetsByLevel", 3), dose=dict(stagger=5.0)),
    "frost_nova":      dict(band="control", radius=(10.0, 10.0), zone_radius=(3.0, 5.0), zone_duration=5.0, dose=dict(chill=1.5, freeze=(2, 2.5))),
    "tremor":          dict(band="control", radius=(10.0, 10.0), zone_radius=(3.0, 5.0), zone_duration=5.0, dose=dict(stagger=(2, 24.0), push=2.5)),
}

# The hero's heavy attack (K) with a melee weapon: a full circle, a leap slam one-handed and a spin two-handed, that
# lands on every engaged monster, breaks its guard and pushes it `push` metres back, priced like a spell's push
# (`spells.push_seconds`); gatekeepers resist the push and lose its poise (POISE `push` a metre) instead. `scale` = its hit over the kind's combo-average hit: the game deals 2.5x the weapon's base hit (Weapon.cs) and
# every melee combo averages 7/6 of it. It takes as long as `swings` of the kind's swings (WEAPONS' `cycle`), so it
# costs every kind the same share of a single target's damage and pays only against packs; it lands `contact` of the
# way in and is ready again `cooldown` seconds after it ends, which go to ordinary swings. It deals `poise` times a
# swing's poise (PlayerAttackController.SecondaryPoiseScale). Ranged weapons have none:
# the crossbow's special bolts and a focus's spell take its key.
HEAVY = dict(scale=2.5 * 6 / 7, swings=2.0, contact=0.6, cooldown=4.0, push=2.5, poise=2.5)

# The class moves (L), free and on a recharge, whatever the hands hold (scenes/player/classes/actions/). `seconds` = the
# move itself and `recharge` = from its end until it is ready again, both kept in step by hand with each action's
# Duration and Recharge. In the share of fights in which the hero thinks of it (SKILL `move`), the simulator uses a move
# whenever it is ready and has a use:
# - war_cry: at a pack or a gatekeeper: `damage` on every hit for `lasts` seconds. Its `seconds` cost no swing while the
#   hero or the monsters close the distance, and are lost to swings in the middle of a fight. Its speed, armor and freedom from interruptions and
#   the seconds monsters cower are not priced;
# - burst: once a melee monster is engaged: pushes each engaged one `push` metres back, as the heavy does, and the ward
#   takes `absorbs` of the hero's health in damage for `lasts` seconds;
# - smoke: once a melee monster is engaged: each engaged one is Vulnerable for `lasts` seconds and loses `held` seconds of
#   its attacks; a gatekeeper is only Vulnerable. Measured in the arena on packs of three skeletons, orcs and rats: all
#   stand inside the cloud, wander in it for 3 s and strike 6.3 times in 6 s instead of 10. Shooters stand outside it;
# - charge: once a melee monster is engaged: `scale` of a hit on each in the lane, thrown `push` metres aside and
#   Vulnerable for `lasts` seconds; a gatekeeper loses the push's poise instead. `lands` = the share of charges that
#   strike anyone, in place of the skill's `efficiency`: 93% of the hero bot's 98 charges at 33 packs did, against 59% of
#   its swings, since the rush sweeps five metres (2026-12-25).
# Each reaches the monster the hero faces and each other engaged one on `reach` (unmeasured for the burst and the charge).
MOVES = dict(
    war_cry=dict(seconds=0.6, recharge=15.0, damage=1.25, lasts=6.0),
    burst=dict(seconds=0.5, recharge=8.0, push=3.0, absorbs=0.10, lasts=3.0, reach=1.0),
    smoke=dict(seconds=0.45, recharge=12.0, held=2.3, lasts=3.0, reach=1.0),
    charge=dict(seconds=0.75, recharge=10.0, scale=0.5, push=2.0, lasts=2.0, reach=0.8, lands=0.93),
)

# The crossbow's special bolts (K): the hero's loaded stack, one bolt a shot (CrossbowBolt.cs), fired at a pack of two or
# more or at a gatekeeper while bolts last. A special shot is a plain shot with a better bolt: it takes WEAPONS'
# crossbow `cycle` and has no cooldown, as the bolts run out (BoltShotAction.cs). Per kind:
# - `scale` = its hit over the crossbow's and `weight` = its share of the bolts found, kept in step by hand with each
#   bolt_<kind>.tres's DamageScale and pools/bolts.tres;
# - `armor` = the share of armor that still applies (an element passes it, as spells do), `chill` and `burn` = seconds
#   its status chills or burns the hit monster (bolt_frost.tres, bolt_fire.tres), as a spell's would, `poise` = its
#   stagger entry's poise on top of a plain bolt's (bolt_shock.tres), `breaks` = that poise breaks any monster but a
#   gatekeeper (whose meter it wears) in one hit, staggering it as a break does, and `homing` = it lands however the
#   hero aims;
# - the rest of a pack: a triple's side bolts fly `fan` degrees off its aim (bolt_triple.tres's SpreadAngle halved) and
#   add `pack` hits of its size on the others, and strike a lone monster too when ENGAGEMENT `ranged` puts it close
#   enough; a blast's burst deals `splash` of the hit to everyone within `radius` metres of its body edge
#   (blast_bolt.tscn's SplashDamageScale and ImpactRadius); a piercing bolt passes through up to `pierce` monsters, each
#   other monster standing in its line at `line` odds (unmeasured).
# `found` = bolts found per floor at depths 1 and 24 (Poisson), from chests, loose loot and crossbowmen, fitted to
# `supply`; shops add more (not modeled). A gatekeeper is met with one floor's bolts. The average bolt is worth about
# 1.34 crossbow hits on one monster and 1.77 on a pack of MAGIC `pack` standard monsters.
BOLTS = dict(
    kinds=dict(
        seeker=dict(scale=1.6, weight=2.0, homing=True),
        triple=dict(scale=1.0, weight=3.0, pack=1.0, fan=12.0),
        blast=dict(scale=1.4, weight=1.5, splash=0.5, radius=2.2),
        fire=dict(scale=1.6, weight=1.5, armor=0.0, element="Fire", burn=2.0),
        frost=dict(scale=1.2, weight=1.5, armor=0.0, element="Water", chill=3.0),
        shock=dict(scale=1.4, weight=1.5, armor=0.0, element="Air", poise=37.5, breaks=True),
        piercing=dict(scale=1.4, weight=1.5, pierce=2),
    ),
    line=0.25,
    found=(4.3, 3.8),
)

# --- Classes ------------------------------------------------------------------------------------
# Classes differ by attributes, kit and defense bonuses only; attributes scale shared curves, so a class's
# strengths keep their proportion at every depth. `growth` = attribute points gained per level.
# `offhand` = what its off hand holds, a shield or a spell's wand by its SpellDefinition stem (`model.hero` names
# other builds). `move` = its class move (MOVES); the reference has none. `uses` = the weapon kinds the class's fight plays: the expected hero wields the strongest of them it
# has found and can handle (REQUIREMENTS).
CLASSES = {
    # The yardstick monsters are derived from; tuned to sit at the class mean.
    "reference": dict(attrs=dict(STR=12, DEX=11, VIT=12, INT=10),
                      growth=dict(STR=0.25, DEX=0.25, VIT=0.25, INT=0.25),
                      weapon="sword_1h", uses=["sword_1h", "axe_1h", "blunt_1h"], armor="medium"),
    # Heavy armor and a shield; pays with low Strength and the heavy armor's lost footwork.
    "knight":    dict(attrs=dict(STR=9, DEX=9, VIT=10, INT=6),
                      growth=dict(STR=0.3, DEX=0.25, VIT=0.3, INT=0.15),
                      weapon="sword_1h", uses=["sword_1h", "axe_1h", "blunt_1h"], armor="heavy", offhand="shield", move="charge"),
    # Two-handed cleaving damage once found; starts with a one-handed axe. No shield, medium armor.
    "barbarian": dict(attrs=dict(STR=12, DEX=7, VIT=10, INT=5),
                      growth=dict(STR=0.45, DEX=0.1, VIT=0.25, INT=0.15),
                      weapon="axe_2h", alternate="axe_1h", uses=["axe_1h", "sword_1h", "blunt_1h", "axe_2h", "sword_2h", "blunt_2h",
                                                                  "spear_2h"],
                      armor="medium", move="war_cry"),
    # Fast dagger crits after crossbow openers; light armor, quick feet.
    "rogue":     dict(attrs=dict(STR=9, DEX=15, VIT=11, INT=8),
                      growth=dict(STR=0.2, DEX=0.5, VIT=0.25, INT=0.15),
                      weapon="dagger", opener="crossbow", uses=["dagger", "sword_1h", "axe_1h", "blunt_1h"],
                      armor="light", bolts=8, move="smoke",
                      profile=dict(crit_per_dex=0.02)),
    # Free homing missiles at range plus mana-limited area spells; frailest body.
    "mage":      dict(attrs=dict(STR=6, DEX=10, VIT=10, INT=15),
                      growth=dict(STR=0.1, DEX=0.1, VIT=0.3, INT=0.5),
                      weapon="wand", spell="fireball", uses=["wand", "staff"], armor="light", move="burst"),
}
# Extra damage per tier above the first, before any affix. The supply probe measures both together.
WEAPON_ELEMENTS = dict(base_per_tier=0.03, bases={
    "sword_flame": "Fire", "warhammer_stone": "Earth", "trident_storm": "Air", "sword_frost": "Water"})

# Elemental resistance on gear: `bases` whose material resists an element (Armor.ResistedElement, a DamageElement) resist
# `base_per_tier` of it for each tier above the first (a tier 1 base resists nothing), under the rolled affixes. The
# model leaves the hero's resistances out (`model.monster_dps`), so they are a side bonus, not priced.
RESISTANCE = dict(base_per_tier=0.05, bases={
    "pyromancer_coat": "Fire", "pyromancer_turban": "Fire", "dragon_scale_mail": "Fire", "shield_dragon_scale": "Fire",
    "emberfall_coat": "Fire", "emberfall_hood": "Fire", "cinderfox_cowl": "Fire", "shield_heroic_sun": "Fire",
    "black_bear_hood": "Earth", "scarred_bear_hood": "Earth", "mossrunner_hood": "Earth", "briar_sage_hat": "Earth", "bloodthorn_cowl": "Earth",
    "shield_scutum_wood": "Earth", "shield_iron_tower": "Earth",
    "tidescribe_robe": "Water", "serpentveil_hood": "Water", "glacier_hat": "Water", "winter_wolf_hood": "Water",
    "frosthorn_skull": "Water",
    "windstag_hood": "Air", "hermit_robe": "Air", "regal_vestments": "Air", "astrologer_robe": "Air"})
# Gear requirements (docs/specs/gear-requirements-plan.md): an item asks what the classes it suits have where its power is
# on the curve, and a hero with less cannot wear it (EquipmentRequirements.cs). Per family
# and attribute, the class an item is meant for at tier 1 and at tier 5, blended a quarter of the way per tier; a
# class's `own` attribute counts `jewelry` of a ring of the tier before, as a ring it may or may not have found. Weapon
# families are the weapon kinds, armor families the weights, and a base may name another (GRADES' `family`).
REQUIREMENTS = dict(
    jewelry=0.5,
    own=dict(knight="STR", barbarian="STR", rogue="DEX", mage="INT"),
    families=dict(
        dagger=dict(DEX=("mage", "mage")),
        sword_1h=dict(STR=("rogue", "rogue")),
        axe_1h=dict(STR=("knight", "knight")),
        blunt_1h=dict(STR=("knight", "knight")),
        sword_2h=dict(STR=("barbarian", "barbarian")),
        axe_2h=dict(STR=("barbarian", "barbarian")),
        blunt_2h=dict(STR=("barbarian", "barbarian")),
        spear_2h=dict(STR=("barbarian", "barbarian")),
        crossbow=dict(DEX=("knight", "rogue")),
        wand=dict(INT=("knight", "mage")),
        staff=dict(INT=("mage", "mage")),
        shield=dict(STR=("mage", "knight")),
        heavy=dict(STR=("knight", "knight"), DEX=("barbarian", "knight")),
        medium=dict(STR=("mage", "rogue")),
        light=dict(),
        robe=dict(INT=("mage", "mage"), DEX=("mage", "mage")),
    ),
    robe_tier=3,  # robes below it are plain light pieces, at the curve
)
SURVIVAL_TOLERANCE = 0.05     # absolute difference from the playable class mean after each gatekeeper
PARITY_TOLERANCE = 0.10        # every class's realm cost (its floors and the gatekeeper) within +-10% of the class mean
MATCHUP_TOLERANCE = 0.25       # floors alone or gatekeepers alone may differ more: classes have favorable matchups

# The burn or poison a monster's attack leaves: the health it takes a second over the mean hit of the first action that
# carries it, by the file that holds the entry. `derive` writes it as fixed points, so a grazing and a heavy blow of one
# attack poison alike. Pools and trails, which have no hit, keep authored points.
LASTING_DAMAGE = dict(rat_combat=0.30, sewer_rat_combat=0.30, giant_rat_combat=0.07, spiderling_combat=0.24,
                      spiderling_brood_combat=0.24, giant_spider_combat=0.17, snake_combat=0.25,
                      snake_summoned_combat=0.25, acid_spatter_combat=0.44, gelatinous_cube_combat=0.24,
                      demon_combat=0.25, demon_hellfire_rain_combat=0.25)

# --- Monster archetypes, relative to the standard monster at the same depth ------------------------
# armor = share of the reference hero's mean hit (it blocks half that on average); kind decides avoidance; support heals
# allies.
# Fodder and swarmers hit softer than the rest, but no longer softly: heavy armor stops most of a bite, light armor does
# not, and a swarmer's venom passes it.
# `windup` = seconds from an attack's start to its contact. It, `cycle` and `speed` time only the simulator's own fights:
# the game's timing and movement are authored, and `derive` never writes them.
# Rats bite in 0.25 s and skeletons strike in 0.35 s (the Normal tier's floor is 0.25 s); shooters, casters and the
# gatekeeper keep their longer, authored tells.
# `radius` = metres of the body's horizontal radius (EnemyBase.BodyRadius), which spells measure their reach to: the
# authored monsters' mean per archetype. `audit` notes a monster more than `RADIUS_TOLERANCE` off its archetype's.
ARCHETYPES = {
    "fodder":   dict(hp=0.55, armor=0.00, damage=0.60, cycle=2.0, windup=0.35, kind="melee", speed=5.0, radius=0.5),
    # Horde dial (2026-12-08): swarmers fall to one or two blows of any class, and the heaviest often fells one outright
    # (`min_hits` 0), so they come cheap and the budget buys hordes of them. They had `hp` 0.36 and the shared `min_hits`.
    "swarmer":  dict(hp=0.22, min_hits=0.0, armor=0.00, damage=0.75, cycle=1.9, windup=0.25, kind="melee", speed=6.5,
                     radius=0.35,
                     status=(0.35, 1.2)),   # venom passes armor, so heavy armor shrugs off less of a swarm
    "standard": dict(hp=1.00, armor=0.10, damage=1.00, cycle=2.2, windup=0.35, kind="melee", speed=4.5, radius=0.5),
    "brute":    dict(hp=1.36, armor=0.35, damage=1.40, cycle=2.5, windup=0.45, kind="melee", speed=4.0, radius=0.6,
                     guard=0.25),
    "shooter":  dict(hp=0.55, armor=0.05, damage=0.95, cycle=3.2, windup=0.63, kind="ranged", speed=4.0, radius=0.55),
    "caster":   dict(hp=0.55, armor=0.00, damage=0.60, cycle=3.3, windup=0.60, kind="homing", speed=3.5, radius=0.5,
                     darts=3, support=dict(heal=0.30, cycle=9.0)),
    "boss":     dict(hp=5.00, armor=0.35, damage=1.10, cycle=2.4, windup=0.51, kind="melee", speed=3.5, radius=0.95,
                     guard=0.25, phases=[(0.65, 1.25), (0.30, 1.55)], area=0.35),
}
RADIUS_TOLERANCE = 0.25

# Hit reactions. A monster attack commits at its authored share (usually half) of its wind-up: from there until its
# contact ends, hits no longer stop it, only a poise break does, so the hero must dodge a committed swing. Poise ignores damage and
# armor: each hit removes `hit` times its weapon kind's hit share (WEAPONS' `hit`; a missile its dart's share), `blunt`
# times more for blunt weapons, and a monster's meter holds `hits` such reference hits by archetype (0: no poise; the
# hit recovery of the hurtbox instead). Each break leaves the next meter `growth` larger until `memory` seconds pass
# without one, so staggers cannot be chained. Only the weapon kinds in `knockback` push on a stagger, by that many
# metres; the hero's melee secondary and signature monster attacks author their own.
# A monster that resists knockback (the gatekeepers) takes a push as `push` poise per metre instead
# (PoiseDefinition.ResistedPushPoise; unmeasured, to fit against harness traces). A spell that staggers wears its dose
# off each contact that carries it (an aimed spell's direct hits); other spell contacts deal no poise. The simulator
# gives gatekeepers their meter: a break staggers one for `stagger` seconds (BreakStaggerDuration: the authored
# monsters' mean per archetype, the standard monster's for any not listed), in which it does not attack and is
# Vulnerable (VULNERABLE, the punish window). A second
# of stagger takes `hold` monster-seconds of a monster's attacks, less than a freeze: measured in the combat harness's
# crowd_control scenario, where a skeleton warrior's 1.2 s break took 0.56. `spells.breaks` counts a cast's breaks and
# `spells.break_worth` prices their hold and `spells.punish_worth` the punish window, a freeze's as a stagger's.
POISE = dict(
    hit=10.0,
    blunt=1.3,
    hits=dict(fodder=2, swarmer=0, standard=3, brute=4, shooter=2, caster=2, boss=20),
    growth=0.5,
    memory=10.0,
    knockback=dict(blunt_2h=1.1),
    push=8.0,
    stagger=dict(standard=1.0, brute=1.2, boss=1.4),
    hold=0.47,
)

# Vulnerable, the one damage bonus: every hit on a Vulnerable monster, ticks included, lands `damage` times harder
# (StateEffect.VulnerableDamageScale). A mark (an area spell's Vulnerable entry), a freeze and a stagger make a monster
# Vulnerable, never twice. A cast is worth the extra damage the hero's missiles deal while it lasts: `follow` = the
# share of its seconds they spend firing at a Vulnerable monster, as casts, dodges and walking take the rest and a
# second cast refreshes the mark rather than adding one (unmeasured).
VULNERABLE = dict(damage=1.5, follow=0.5)

# Packs a floor spends its budget on. A pack spawns together in one room; it may appear from `first` to `last`
# depth (0 = to the end). Rats lead: depth 1 opens with small rat groups, depth 2 brings hordes that can overwhelm a
# careless hero with only occasional skeletons, and mixed groups take over from depth 3. From the Prison (depth 6) on,
# swarms are bats, a lone fodder is a leprechaun (the nymph follows from the Sewer), and orc grunts come in pairs and threes. In the Sewer (depth 11)
# rats return in packs and hordes, acid blobs ooze in alone or in twos and threes, snakes lie alone or in pairs, and
# an acid blob keeps watch alone. Soldier ants hunt the Mines in pairs, and a Medusa (whose snakes she calls
# herself) stands alone in the Cathedral. A realm's packs also return on later realms' floors, at a third of their weight
# (each placement's AfterwardsWeight) and together at most a quarter of a floor's draws (EncounterCatalog.ReturningShare),
# until their threat lies too far below the floor's depth (EncounterCatalog.ReturningReach);
# the floor model below plans only each realm's own packs. A pack's `escort` lists the archetypes its leader brings
# (MonsterDefinition.Escort): they spawn around it and count in the pack's cost and the floor's monster cap. Escorted,
# the Garrison's skeleton warband costs more, so it debuts on depth 4; later realms' warbands come without an escort.
# The encounter catalog owns pacing (each placement's weight, window, fade and residence): these packs plan the floors'
# costs and XP, and `simulate.py audit` reports how far each realm floor's archetype mix drifts from theirs.
PACKS = [
    dict(name="rat pack",      first=1, last=0, weight=6, members=["swarmer"] * 3),
    dict(name="rat horde",     first=2, last=0, weight=3, members=["swarmer"] * 5),
    dict(name="fodder pair",   first=1, last=0, weight=2, members=["fodder", "fodder"]),
    dict(name="lone standard", first=1, last=0, weight=2, members=["standard"]),
    dict(name="patrol",        first=2, last=0, weight=2, members=["standard", "fodder"]),
    dict(name="sentry",        first=2, last=0, weight=1, members=["shooter"]),
    dict(name="escorted warband", first=4, last=5, weight=2, members=["standard", "caster"], escort=["fodder", "fodder"]),
    dict(name="warband",       first=6, last=0, weight=2, members=["standard", "standard", "caster"]),
    dict(name="lone zombie",   first=3, last=5, weight=2, members=["brute"]),  # three in graves, at BURIED_SHARE
    dict(name="ghoul and zombie", first=3, last=4, weight=2, members=["standard", "brute"]),
    dict(name="guard post",    first=4, last=0, weight=2, members=["brute", "shooter"]),
    dict(name="vanguard",      first=4, last=0, weight=2, members=["brute", "standard", "shooter"]),
    dict(name="lone fodder",   first=6, last=0, weight=2, members=["fodder"]),
    dict(name="standard pair", first=6, last=0, weight=3, members=["standard"] * 2),
    dict(name="standard trio", first=8, last=0, weight=2, members=["standard"] * 3),
    dict(name="lone swarmer",  first=11, last=0, weight=2, members=["swarmer"]),
    dict(name="swarmer pair",  first=12, last=0, weight=2, members=["swarmer"] * 2),
    dict(name="fodder trio",   first=12, last=0, weight=2, members=["fodder"] * 3),
    dict(name="lone caster",   first=21, last=0, weight=1, members=["caster"]),
]

# The share of its measured fight a pack's buried members cost (MonsterPack.BuriedScene). The measured hero stands among
# them and takes every blow; a real one may pass their graves by, and walks away from slow zombies that rise together.
# An assumption, to be corrected from playtests.
BURIED_SHARE = 0.3

# Gatekeeper escorts by realm (1 = the Garrison): archetypes that spawn around a realm's gatekeeper
# (MonsterDefinition.Escort), authored for the realm's ordinary monsters, and fight beside it. Like the gatekeeper they
# are outside the floor's pack budget, so its gatekeeper share pays for them.
GATEKEEPER_ESCORTS = {
    1: ["fodder"] * 3,
    2: ["standard"] * 2,
    3: ["shooter"] * 2 + ["standard"] * 2,
    4: ["standard"] * 2,
    5: ["swarmer"] * 3 + ["standard"] * 2,
    6: ["swarmer"] * 2 + ["standard"] * 2,
}
# The spell crystals a hero carries into a gatekeeper fight, each of a different element drawn from the four; its spells
# and missiles take the one most effective against the gatekeeper. `power_scale` mirrors `SpellCrystal.cs`.
CRYSTALS = dict(carried=2, power_scale=dict(Normal=1.00, Magic=1.15, Rare=1.30))

# --- Floors, supplies and experience ------------------------------------------------------------
# Floor attrition: the share of max health a hero of REFERENCE_SKILL loses to a floor without potions, averaged over
# the classes: an ordinary floor and a gatekeeper floor (its packs, traps and gatekeeper). `simulate.py fit` sizes
# FLOOR's budget and gatekeeper share to it; supplies and the arrival odds follow. Chosen 2026-11-14 to keep the
# difficulty playtests liked (ordinary floors cost about 60%) with gatekeeper floors the walls.
ATTRITION = dict(floor=0.60, gatekeeper_floor=0.75)
# Floor traps (spike plates: SpikeBurst): `per_floor` = traps placed per floor (MapGenerator.MinTraps..MaxTraps, audited), `triggers`
# = springs per trap on the hero per floor (measured: 26 over 30 playtest floors of about 1.5 traps), `damage` = a
# spring's physical hit as a share of the expected hero's health, rolled against armor like a blow. `derive` writes a
# trap's damage on depth 1 and per depth. Traps count toward a floor's attrition, so the budget leaves room for them.
TRAPS = dict(per_floor=1.5, triggers=0.58, damage=0.09)
# Plate traps (a concealed plate and the wall launcher across from it: MapGenerator.TriggeredTraps) fill a share of the
# trap slots from `first_depth` (the shallowest profile's FirstDepth): each slot rolls `chance`
# (MapGenerator.TriggeredTrapChance, audited) and a lane fits about `lane_fit` of those (the generated-floor sweep). Of
# their springs `hits` land (estimated: a hero crossing at full speed can clear the lane). A dart is a physical hit of
# `damage` of the expected hero's health; a fireball deals `fire_scale` of it, since armor never absorbs it. `derive`
# writes each launcher's Damage and DamagePerDepth.
LAUNCHERS = dict(first_depth=2, chance=0.35, lane_fit=0.9, hits=0.75, damage=0.055, fire_scale=0.75)
# Trap gauntlets (wall spouts and pendulum blades on one beat in a gauntlet room: TrapGauntlet, GauntletProfile). A run
# deals `per_run` of them (GauntletProfile.MinPerRun..MaxPerRun, audited), one in each equal band of the ordinary floors
# from `first_depth` (its FirstDepth, audited), each guarding its floor's descent; the model spreads them over shop and
# labyrinth floors too, which never hold one. `rooms` counts the gauntlet rooms by hazard (room_types/gauntlets/,
# audited); a run never deals one twice. A crossing takes `hits` hits (estimated: every row has a safe window and the
# hero may wait between rows, so about one misjudged row a crossing; re-measure with `playtest`). A dart is
# a physical hit of `damage["dart"]` of the expected hero's health, a fireball LAUNCHERS `fire_scale` of a dart since
# armor never absorbs it, and a blade's cut `damage["blade"]`. `derive` writes each hazard's Damage and DamagePerDepth.
HAZARDS = dict(per_run=2.5, first_depth=2, hits=1.0, rooms=dict(dart=1, fireball=1, blade=1),
               damage=dict(dart=0.05, blade=0.08))
FLOOR = dict(
    budget=(7.1, 10.7),        # standard-monster equivalents per floor, packs costed as groups (`fit` sizes it)
    boss_budget_share=0.50,    # a boss floor spends this share of the budget before the boss (`fit` sizes it)
    # Horde dials (2026-12-08), written to the threat profile. A floor places at most `max_monsters` ordinary monsters
    # (ThreatProfile.MaximumMonsters), each pack whole, and draws a pack only if its monsters each cost at least
    # `slot_share` of the budget left per free slot, unless no pack that fits does (ThreatProfile.SlotShare). Cheap
    # monsters, such as an earlier realm's returning ones deep down, so cannot fill the slots the budget means for
    # stronger ones. Nests stop releasing while the floor holds `max_alive` living monsters
    # (ThreatProfile.MaximumAliveMonsters; the model plays no nests).
    max_monsters=20,
    slot_share=0.5,
    max_alive=32,
    clear_share=0.9,           # share of each floor's monsters an average hero kills
)
SUPPLY = dict(
    healing_potions=(0.45, 1.0),  # expected healing potions found per floor (Poisson), depths 1 to 24; measured with `supply`
    # Potions heal fixed points, so a size is worth less as the hero's health grows and the next size takes over. A size
    # drops from `intro` to `last` (0 = to the end), healing `heal` of the expected hero's health where it arrives;
    # `weight` is its share among the sizes eligible at a depth. Small potions stop once large ones are near, or late
    # floors fill with potions that heal a tenth of the hero. `derive` writes every potion pool entry's window and the
    # healing potions' weights.
    potion_sizes=dict(small=dict(intro=1, last=12, heal=0.6, weight=1.6),
                      medium=dict(intro=9, last=0, heal=0.7, weight=2.2),
                      large=dict(intro=17, last=0, heal=1.0, weight=2.6)),
    # Strength, Dexterity, Vitality and Intelligence potions raise their attribute for good, a size by its `points`.
    # Every size drops at every depth, a bigger one rarer (`weight` per attribute among all potions). Not sharing the
    # other potions' size bands, they are commoner on floors where one size of those drops. `per_floor` is all four
    # together (Poisson), measured with `supply` before loot pity (about 19 a run; pity keeps the total but flattens it
    # to 0.8, so update this with the next full derive); the expected hero drinks every one, each attribute equally likely. `derive` writes their pool entries' windows and weights and their points.
    attribute_potions=dict(per_floor=(1.0, 0.6),
                           sizes=dict(small=dict(points=1, weight=0.3), medium=dict(points=2, weight=0.15),
                                      large=dict(points=3, weight=0.075))),
    # Expected food per floor (Poisson), depths 1 to 24; measured with `supply`: about 1.3 in the Garrison, about 2 from
    # depth 8 where floors hold more monsters, some realms more (2026-12-13: 4.5 at depth 11).
    food=(1.3, 2.2),
    # Food heals fixed points by its `Portion`, as a share of a level 1 hero's health: minor healing that fades deeper
    # down. Fruit and drinks are small, bread and cheese medium, meat large.
    food_portions=dict(small=0.06, medium=0.10, large=0.15),
    fountain_depths=[5, 12, 19],  # one full heal on these floors (2-3 per run, seeded in game)
    starting_potions=0,        # healing potions every class starts with (equal for parity)
)
# Harmful potions and spoiled food. Poison takes fixed points, as healing gives them, in `poison_ticks` whole ticks over
# `poison_seconds`: a poison potion takes `poison` of what the healing potion of its size gives, spoiled food
# `food_poison` times what its portion heals. Any healing potion cures poison and blindness. Floors take one to three
# minutes with a fight every 20 to 40 s, and a hero can wait out any timer in a cleared room, so a harmful effect lasts
# long enough to reach the next fight: poison still ticks there, blindness and confusion outlast a pack finding the
# hero (Rogue blinds for hundreds of turns; its confusion is short, but it also turns blows, ours only steering), and
# slowness, the most dangerous in a fight, a little less. Rat venom is priced with the rat (ARCHETYPES' `status`).
STATUS = dict(
    poison=0.5,
    food_poison=2.0,
    poison_seconds=20.0,
    poison_ticks=5,
    blindness=dict(small=30, medium=45, large=60),
    confusion=dict(small=30, medium=45, large=60),
    slowness=dict(small=20, medium=30, large=45),
    # Mind Vision shows every monster on the floor for its seconds: a large one about a whole floor (playtest floors took
    # one to three minutes), a small one a fight or two. Unmodeled: the survival simulation does not use it.
    mind_vision=dict(small=45, medium=90, large=180),
)
# Jewelry comes in tiers 1-5 that drop in the gear tier bands. A piece is sized at its tier's on-curve depth as a share of
# the stat it raises: armor against the standard monster's mean hit, health against the hero's, damage against the
# reference weapon's range (added to both ends). Attribute pieces add points that grow by tier. Amulets give more than
# rings. Jewelry counts toward the expected hero's `found_bonus`, like quality and affixes.
JEWELRY = dict(
    slots=dict(ring=1.0, amulet=1.5),
    armor=0.25,                # Protection, a share of the reference sword's mean hit like slot armor
    health=0.10,               # Health
    damage=0.20,               # Savagery
    frailty=-0.20,             # Frailty (always cursed): health lost
    attribute=(2, 1),          # Strength, Dexterity, Vitality, Mind: points at tier 1 and per tier above
)
# Absolute odds per eligible drop. Each family pairs its drawback with the extra benefit for a bargain.
CURSES = dict(
    ordinary=0.15, bargain=0.05, bargain_from_tier=2,
    cleanse_start=0.10, cleanse_step=0.10,
    return_health=0.50,
    families=dict(
        brittleness=(0.20, 0.25),  # armor loss per hit, initial armor bonus
        volatility=(0.10, 1.00),   # full HP per blast, triggering hand damage
        restlessdead=(0.15, 0.20), # return chance, original kill XP
        bloodthirst=(0.005, 0.20),  # full HP per damaging attack, hand damage
        burden=(0.35, 0.15),        # dodge recovery delay, armor
        blight=(0.20, 0.25),        # blocked HP, low-health damage
        darkness=(0.60, 0.30),      # vignette coverage, added crit multiplier
        backlash=(0.015, 0.25),     # full HP per paid cast, mana discount
    ),
)
XP = dict(
    standard_xp=10.0,          # XP of a threat-level-1 standard monster
    growth=1.15,               # XP growth per threat level; below the cost growth, so XP rises slower than danger
    boss_multiplier=2.0,       # gatekeepers pay this much more than their threat suggests
    level_by_depth={1: 2, 24: 25},  # target level after clearing these depths; fits the XP ladder
)

# --- Player skill, measured in combat-arena playtests (`simulate.py calibrate`) ------------------------
# avoid = share of a monster's attacks the hero avoids (moving away, dodging, interrupting), melee against a
# monster slow enough for full footwork (ENGAGEMENT); efficiency = share of the hero's attacks that land, swings at
# nothing included; potion_at = health share that triggers a potion; potion_known = share of found healing potions
# the hero can identify and use.
# Preliminary: "skilled" is one developer's profile. Avoidance comes from the combat arena (2026-11-12: 79% of melee
# and 69% of ranged attacks over ~110 monster attacks, against slow monsters); efficiency from four floor playtests
# (2026-11-14: 60% of 452 swings, where packs crowd the hero's swings). The other tiers keep their earlier spacing,
# with the share of hits let through and the hit rate scaled to match. Homing uses the ranged scale: the measured 92%
# mostly reflected weak Skeleton Mage casts, not skill. `kite`: a hero whose main weapon is ranged backs off between shots from a melee
# monster slower than itself, so this share of the melee hits avoidance lets through never land, scaled by how much
# slower the monster is (`1 - its speed / hero_speed`); rats outrun the hero and cannot be kited.
# Unmeasured: record a playtest with a ranged class to fit it.
# `move`: the share of fights in which the hero uses its class move at all (MOVES). One player used it in 18 of 60 fights
# over the recordings of 2026-12-25 to 30, trying things out without a strategy and dying as early as the novice does, so
# that is the novice tier's; the other tiers' spacing is unmeasured.
# `react`: the seconds from a monster attack's start by which half of the tier's reactions have stepped, dodged or
# guarded (REACTION).
SKILL = {
    "novice":  dict(avoid=dict(melee=0.51, ranged=0.35, homing=0.27, area=0.35),
                    efficiency=0.42, potion_at=0.20, potion_known=0.5, kite=0.2, react=0.50, move=0.3),
    "regular": dict(avoid=dict(melee=0.67, ranged=0.55, homing=0.43, area=0.55),
                    efficiency=0.53, potion_at=0.30, potion_known=0.8, kite=0.4, react=0.44, move=0.5),
    "skilled": dict(avoid=dict(melee=0.79, ranged=0.69, homing=0.55, area=0.69),
                    efficiency=0.60, potion_at=0.35, potion_known=0.95, kite=0.5, react=0.38, move=0.65),
    "expert":  dict(avoid=dict(melee=0.88, ranged=0.80, homing=0.67, area=0.80),
                    efficiency=0.64, potion_at=0.40, potion_known=1.0, kite=0.6, react=0.32, move=0.8),
}

# --- Human reaction ------------------------------------------------------------------------------
# A person avoids only the attacks whose tell they act on in time, so a quick wind-up lands more often than a
# telegraphed one. A hero's reactions to an attack's start spread normally around its tier's `react` by `spread`; SKILL's
# avoid shares hold at the wind-ups they were measured against (`measured_at`: the arena's skeletons, crossbowmen and
# mages of 2026-11-12) and scale with the share of reactions in time at any other. Fitted to one skilled player's
# playtests of 2026-11-12 to 14: the same skeletons' blows were avoided 69% at a 0.52 s wind-up and 41% at 0.35 s, the
# Warden's 90% at 0.86 s (half the reactions by 0.37-0.39 s, spread 0.20-0.35 s). The other tiers are spaced 0.06 s
# apart, unmeasured; `calibrate` reports avoidance by wind-up to fit them. Area attacks keep their measured share.
REACTION = dict(spread=0.25, measured_at=dict(melee=0.52, ranged=0.63, homing=0.66))
REFERENCE_SKILL = "regular"

# Difficulty targets: probability of reaching a floor or clearing the final gatekeeper.
# Proposed reading of "hard like Rogue/NetHack/Shattered Pixel Dungeon"; tune them like any other parameter.
TARGETS = {
    "novice":  {2: 0.75, 3: 0.35, 4: 0.03},   # most die on depths 1-3; the first gatekeeper stops nearly all
    "regular": {4: 0.40, 7: 0.10},            # beating the first gatekeeper is an achievement
    "skilled": {4: 0.85, 13: 0.35, VICTORY: 0.03},
    "expert":  {13: 0.85, VICTORY: 0.35},          # experts win about a third of their runs
}
TARGET_TOLERANCE = 0.10        # absolute probability slack before a target is flagged
AUDIT_TOLERANCE = 0.10         # relative difference before `simulate.py audit` flags an authored value

# Weapons the floors drop per depth, measured from the game's own loot by `simulate.py supply --save`: for each depth,
# [kind, physical hit per swing, expected count per floor, tier, base, element, bonus fraction]. Re-measure after loot,
# encounter or weapon changes.
WEAPON_SUPPLY_PATH = Path(__file__).with_name("weapon_supply.json")
WEAPON_SUPPLY = {int(depth): entries for depth, entries in json.loads(WEAPON_SUPPLY_PATH.read_text())["depths"].items()}
CRYSTAL_SUPPLY_PATH = Path(__file__).with_name("crystal_supply.json")
CRYSTAL_SUPPLY = ({int(depth): entries for depth, entries in json.loads(CRYSTAL_SUPPLY_PATH.read_text())["depths"].items()}
                  if CRYSTAL_SUPPLY_PATH.exists() else {})
