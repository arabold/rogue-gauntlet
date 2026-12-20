# Elemental spell rework: twelve elemental spells, Arcane Ward and standing ground

**Status:** Superseded by [four-spell-crystal-rarity-plan.md](four-spell-crystal-rarity-plan.md) (except monster-only wall slams and pooled standing ground, which remain active). Cuts the 21 active crystals in `scenes/items/loot/pools/crystals.tres` (18 elemental attack spells, 1 ward, 2 Arcane) and the four disabled elemental wards to **15 active crystals** (12 elemental spells plus 3 Arcane: *Arcane Ward*, *Life Drain*, *Possession*). Adds Diablo-style standing ground from Tier 1 by unifying `LingeringAreaField`, `FireWallField` and `GooPatch` through `ScenePool`, builds ground-borne flyer exclusion, enforces Tempo and Signature mana bounds, grants 0–20% passive elemental resistance on wielded crystals, adds monster-only wall-slam poise breaks as a dedicated slice, and moves all 15 spells onto systemic, `derive`-priced 5-tier scaling. Builds on [elemental spells](../weapon-attack-system.md#elemental-spells), [combat effects](combat-effects-review.md), [caster crowd control](caster-crowd-control-plan.md), the [monster review](monster-review.md), the [balance model](../balance-model.md#gear) and the [color scheme](color-scheme-plan.md), and supersedes `docs/specs/elemental-spells-plan.md` (removed).

## Rule amendments and core pillars

- **Preserves "the element suggests the effect; the spell decides it."** Keeps the rule in [combat effects](combat-effects-review.md#rules) rather than claiming exclusive effect ownership per element (Air and Earth both use `Stagger`; Water and Earth both use `Stunned`). Spatial roles separate the elements: **Water** is the sole slowing (`Slowed`) element; **Fire** owns sustained burning ground (`Burning`); **Air** owns displacement (`Push`) and dynamic shocks (`Stagger`); **Earth** owns heavy poise breaks (`Stagger`) and stone lockdown (`Petrified`).
- **Three explicit amendments to prior decisions:**
  1. **Brimstone ([Fire](combat-effects-review.md#fire)):** Switches from `Stagger` to `Burning` (burning ground field) so Fire's Signature owns sustained area denial without cloning Earth's *Rockfall* (`FallingStrikeDelivery` + `Stagger`) or carrying two effects.
  2. **Aimed spells with standing ground ([dose by shape](combat-effects-review.md#rules)):** Adds a third shape rule—an aimed spell carrying a `StandingGroundProfile` (*Fireball*, *Ice Lance*, *Brimstone*) applies its single primary effect on direct hits **and** on walkers entering its standing ground, **without** applying a `Vulnerable` mark, priced explicitly in `scripts/balance/spells.py`. Full area spells continue to apply `Vulnerable` from Level 1.
  3. **Raising `MAGIC["cap"]` (`0.5 → 0.75` for Signature Tiers 2–5):** Revises the 2026-12-07 mana-pool decision that kept Tiers 2–5 at or below 50% of the Mage's pool, giving Signature spells room for larger waves, counts and frost/fire zones while keeping Tier-1 casts affordable (`≤ 45 mana`).
- **Strict one-effect discipline.** Under `damage-first` (≥50% of cast worth is damage), each spell carries **one primary effect**, plus the existing Level-1 `Vulnerable` mark on active area hits; any standing-ground zone carries that same primary effect (*Hailstorm*'s lingering frost floor applies only `Slowed`, not `Vulnerable`). No reactions, no conditional status triggers, and free magic missiles remain effect-free.
- **Per-element viability and flyer coverage.** Most Mages carry one focus (`J` missiles, `K` spell, `L` shove, shield or off-hand). Every crystal handles both packs and solo targets, and every **element** answers flyers (`NavigationLayer.Air` — implemented in Slice 1, since ground-borne flyer exclusion does not exist in code yet). Every flat floor patch (*Fireball*, *Brimstone*, *Ice Lance*, *Hailstorm* floor, *Tremor*, slime/poison puddles) sets `GroundBorne = true` per [monster review](monster-review.md#rules), while *Fire Wall*'s tall flame strip keeps `GroundBorne = false` (preserving its existing flyer-hit test).
- **Gatekeeper design risk (*Petrify*, *Flash Freeze*).** Bosses refuse `Stunned`, `Confused` and `Possessed` via `StateEffect.Incapacitates` and `EnemyBase.ResistsIncapacitation`. Scaling *Petrify*'s `TargetsByLevel` invests more worth into pack control that gatekeepers ignore; `damage-first` guarantees ≥50% armor-piercing elemental damage on every cast, and Slice 4 verifies gatekeeper floors explicitly in `simulate.py audit` and `spells`.
- **Systemic five-tier growth (`derive` decides counts).** Each spell names **at most one** eligible count knob (`TargetsByLevel`, `WavesByLevel`, `CountByLevel`, `BeamsByLevel`) for `derive` to increment only when the band's mana ceiling affords it without shrinking per-contact damage ("every level is felt"). Level-4 and Level-5 visual compositions scale the presentation alongside those series.
- **Monster-only wall slams (`combat-effects-review.md#later`, Slice 5).** Stopping a forced push or knockback on a monster (`Actor is EnemyBase`) against a dungeon wall converts the remaining push distance into poise damage (`remaining * ResistedPushPoise`), turning corridors into a tactical weapon for *Gust*, Shove, Shield Bash and Heavy Attack without exposing the hero's `PoiseComponent` to unpriced wall slams from monster pushes.
- **No speculative v1 scope.** No unused `Ring` shape, no `Everyone` allegiance, and no `SurfaceRegistry` on `ILitWorld`. Terminology uses **frost ground** / **icy ground** rather than "frozen ground" so slow patches never clash with the `Frozen` (`Stunned`) condition.

## Mana economy and the 15-crystal roster

### Three cost bands

Passive mana regeneration (`ATTRIBUTES["mana_regen"] = 0.02`, 2% of max mana per second) stays unchanged so the Mage and off-hand wand builds retain their between-fight recovery. `SPELL_LEVELS` `share=(0.5, 1.0)` in `scripts/balance/params.py` already puts Level-1 aimed spells (*Fireball*, *Ice Lance*, *Lightning Orb*) at ~25% of the Mage's 95-mana pool (24–25 mana) before rising to 50% at Level 2, and `derive` already sets cost equal to worth. The bands therefore change **cast size per tier**, not worth per mana, via two band rules:

| Band | Roster slots | Realm debut | Cost rule | Cadence & trade-offs |
| --- | --- | --- | --- | --- |
| **Tempo** | Slot 1 (1 per element) | Realm 1 | Capped at **~25–30% of Mage pool across all 5 tiers** (instead of 50% from Level 2) | ~2× cast frequency woven with mana-refilling darts; affordable for off-hand hybrid wands. Moving *Chain Lightning* and *Rockfall* from ~49 to ~25 mana roughly halves their per-cast hit and stagger. Repricing *Fireball* shifts `params.py`'s Mage baseline, requiring re-verification of `MAGIC["soak"]`, `MAGIC["chill"]` and parity |
| **Control** | Slot 2 (1 per element + *Arcane Ward*, *Life Drain*) | Realm 1–2 | **~35–50% of Mage pool** (existing ceiling) | Corridor shaping, shoves and panic freezes followed by dart follow-ups |
| **Signature** | Slot 3 (1 per element) | Realm 2–3 | **Tier 1 capped ≤ 45 mana** (45 × 1.2 = 54 ≤ Barbarian's 55-mana pool under `PlayerStats.ManaCostScale`'s +20% unmet-INT penalty); **Tiers 2–5 grow to 55–75% of Mage pool** | Because Realm 2–3 wands drop at Tier 2–3, Signature spells are **Mage-only in practice** unless a hybrid invests in Intelligence; higher ceiling funds larger waves, counts and frost/fire zones |

*Possession* keeps its `derive`-priced cost (~27 mana at Tier 1, scaling naturally with `TargetsByLevel`). Mana remains the sole spell resource (no spell cooldowns in v1).

### Arcane Ward and passive crystal resistance

- **Arcane Ward (`MagicGuardSpell` / `MagicGuardDefinition`).** Absorbs **all** damage types (physical and elemental) up to `CapacityScaleByLevel` and reflects `ReflectionByLevel` as unresisted `DamageElement.Arcane` damage, with no extra status entry. Preserves both the off-hand ward **Brawler** and wand-and-shield **Controller** play styles ([combat effects](combat-effects-review.md#play-styles)) while retiring all five elemental wards (*Ember*, *Frost*, *Stone*, *Storm*, *Thorn*). `MAGIC["soak"]` in `params.py` is refitted to *Arcane Ward* alone, accounting for its unresisted reflection against gatekeepers.
- **Passive crystal resistance (`MagicStaff`).** Reuses the armor material rule (`Armor.ResistedElement`, `RESISTANCE["base_per_tier"] = 0.05` per tier above the first): wielding a wand or staff socketed with an elemental `SpellCrystal` passively grants **0% / 5% / 10% / 15% / 20%** resistance (Tiers 1–5) to that crystal's element (capped at 75%; Arcane crystals grant none). Like armor resistances (`params.py`), this is an **unpriced side bonus** in the balance model—zero-mana elemental utility for mixed rooms, traps and off-hand pairings, not a replacement for physical ward soak.

### Active roster and systemic scaling

With 15 crystals sharing today's crystal drop pool, each crystal drops roughly **40% more often** from **Realm 3 onward** (where all 15 are eligible), which also makes *Life Drain* and *Possession* more common unless Arcane weights are adjusted separately.

| Element | Spell (Band, Realm) | Delivery + standing ground | Primary effect (+ L1 area mark) | `derive`-controlled scaling (`count` = at most 1 key) |
| --- | --- | --- | --- | --- |
| **Fire** | **Fireball** *(Tempo, R1)* | `ProjectileDelivery` + `Circle` (`AppliesStatusOnly`, `GroundBorne`) | `Burning` | `count=("TargetsByLevel", 1)` capped `≤ 2` (max 2 craters/cast), `zone_radius`, `zone_duration` (`+20%/lvl`), burn dose (`HitRadius` stays scalar) |
| **Fire** | **Fire Wall** *(Control, R1–2)* | `StandingGroundDelivery` (`Strip`, direct ticks, `GroundBorne = false`) | `Burning` + mark | `WidthByLevel` (doorway → wall-to-wall), `zone_duration` (`+20%/lvl`), periodic hit, burn dose |
| **Fire** | **Brimstone** *(Signature, R2–3)* | `FallingStrikeDelivery` (hits flyers) + 1 shared `Circle` (`AppliesStatusOnly`, `GroundBorne`) | `Burning` (no `Stagger`, no mark) | Fixed `WavesByLevel` (6), `count=("TargetsByLevel", 2)`, shared `zone_radius` & `zone_duration` (`+20%/lvl`), burn dose; T4–5 debris per [elemental spells](elemental-spells-plan.md) |
| **Water** | **Ice Lance** *(Tempo, R1)* | `TravelingStrikeDelivery` (hits flyers) + `Circle` (`AppliesStatusOnly`, `GroundBorne`) | `Slowed` (Chilled) | `count=("TargetsByLevel", 1)` capped `≤ 2` (max 2 frost patches/cast), `zone_radius`, `zone_duration` (`+20%/lvl`), chill dose |
| **Water** | **Flash Freeze** *(Control, R1)* | `AreaDamageSpell` (hits flyers) | `Stunned` (Frozen) + mark | `count=("WavesByLevel", 1)`, `RadiusByLevel` (`8 → 12 m`), freeze dose |
| **Water** | **Hailstorm** *(Signature, R2–3)* | `FallingShardDelivery` (hits flyers) + `Circle` (`AppliesStatusOnly`, `GroundBorne`, `Slowed` only) | `Slowed` (Chilled) + mark (shards only) | `RadiusByLevel` (`8 → 12 m`), `ShardsPerSecondByLevel`, `zone_duration` (`+20%/lvl`), chill dose |
| **Air** | **Chain Lightning** *(Tempo, R1)* | `ChainDelivery` (hits flyers, relays on solo) | `Stagger` | `count=("TargetsByLevel", 3)`, stagger dose (`ChainBounceRadius` stays scalar) |
| **Air** | **Gust** *(Control, R1–2)* | `AreaDamageSpell` (hits flyers) | `Push` + mark | `RadiusByLevel` (`8 → 12 m`), push dose |
| **Air** | **Tempest** *(Signature, R2–3)* | `WhirlwindSpell` (hits flyers) | `Push` + mark | `count=("CountByLevel", 1)`, `RadiusByLevel` (`8 → 12 m`), push dose |
| **Earth** | **Rockfall** *(Tempo, R1)* | `FallingStrikeDelivery` (hits flyers) | `Stagger` | `count=("WavesByLevel", 2)` (fixed `TargetsByLevel`), stagger dose |
| **Earth** | **Tremor** *(Control, R1–2)* | `AreaDamageSpell` (`GroundBorne`) + 1 `Circle` (`GroundBorne`, direct ticks) | `Stagger` + mark | `count=("WavesByLevel", 1)` (1 initial wave unless `derive` affords more), `RadiusByLevel` (`8 → 12 m`), `zone_radius` & `zone_duration` (`+20%/lvl`), stagger dose |
| **Earth** | **Petrify** *(Signature, R2–3)* | `TargetedSpellDefinition` / `TravelingStrikeDelivery` (hits flyers) | `Stunned` (Petrified) | `count=("TargetsByLevel", 1)`, petrification dose |
| **Arcane** | **Arcane Ward** *(Control, R2)* | `MagicGuardSpell` | Soak + Arcane reflect | `CapacityScaleByLevel`, `ReflectionByLevel` |
| **Arcane** | **Life Drain** *(Control, R2)* | `LifeDrainSpell` | Unresisted drain + heal | `count=("BeamsByLevel", 1)`, `LifeStealFraction`, damage |
| **Arcane** | **Possession** *(Derived, R3)* | `PossessionSpell` | Allegiance turn (boss immune) | Authored/derived `TargetsByLevel`, duration |

### Retired crystals and monster visual isolation

- **Retired:** 7 active crystals (*Ring of Fire*, *Fire Serpent*, *Ember Ward*, *Ice Wall*, *Lightning Orb*, *Thunderstorm*, *Stone Spears*) plus the 4 disabled elemental wards (*Frost*, *Stone*, *Storm*, *Thorn*). Both `crystal_*.tres` and `scenes/magic/spells/*.tres` must be deleted because `scripts/balance/spells.py` loads every `.tres` under `scenes/magic/spells/`.
- **Preserved:** `scenes/buffs/conditions/petrified.tres` (used by *Petrify* and Medusa's gaze) and all monster-shared visual scenes: `fireball_visual.tscn` (Skeleton Mage, Vampire Overlord), `frost_nova.tscn` (Evil Sorceress, Vampire Overlord), `ice_lance.tscn` (Evil Sorceress), `lightning_arc.tscn` (Kobold Shaman), `lightning_ball.tscn` (Cultist), `rockfall.tscn` (Stone Golem) and `tremor.tscn` (Forsaken Warden). Because `MonsterSpellAction.Level` is already fixed at `1`, Slice 6's Level 4–5 hero compositions stay isolated automatically.

## Program design: types, signatures and contracts

### 1. Ground-borne flyer exclusion (Slice 1)

`EnemyBase` exposes flyer status from its navigation layer so ground-borne casts and standing-ground patches skip flyers (`NavigationLayer.Air`):

- `EnemyBase.cs`
  - `public bool IsFlying { get; }` — reads `EnemyBehaviorComponent?.Navigation?.Layer == NavigationLayer.Air`.
- `SpellContactDefinition.cs`
  - `[Export] public bool GroundBorne { get; set; }` — authored `true` on *Tremor* and ground-only patches.
- `AreaSpellTargets.cs`
  - `public static bool IsGroundExcluded(Node3D target, bool groundBorne)` — true when `groundBorne && target is EnemyBase { IsFlying: true }`.
  - `public static void CaptureInto(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, List<Node3D> results, HashSet<Node3D> exclude = null, bool groundBorne = false)`
  - `public static Node3D[] Capture(Node owner, Node3D caster, Vector3 origin, float radius, World3D world, HashSet<Node3D> exclude = null, bool groundBorne = false)`
- `AreaCastLifecycle.cs`
  - `TryCapture(..., bool groundBorne = false)` passes `groundBorne` into `AreaSpellTargets.Capture`; `PendingContact` stores `bool GroundBorne` for expanding-wave sweeps.

### 2. Shared contact-effect helper (`Effect.ApplyDosed`)

- Keeps existing `Effect.ApplyAll(Effect[], IBuffTarget, in EffectContext)` untouched (`EffectBlessing` uses it for undosed fountain blessings).
- Extracts `HurtBoxComponent.ApplyEffects` into `public static void ApplyDosed(IBuffTarget target, HurtBoxComponent hurtBox, in EffectContext context, Effect[] effects, DamageElement contactElement, AttackIdentity executionId)` in `scenes/buffs/Effect.cs`, preserving chance rolls, `effect.DoseElement(contactElement)` resistance dosing, immunity skips (`dose <= 0`), `RidesHit` skipping, and `CombatTrace` `"status.resolved"` logging.
- Both `HurtBoxComponent.ResolveDamageInternal` and `StandingGroundDelivery`'s status-only path call `Effect.ApplyDosed(...)`, never duplicating effect-application logic.

### 3. Unified pooled standing ground (`LingeringAreaField`, `StandingGroundProfile`, `StandingGroundDelivery`)

Folds `FireWallSpell`, `FireWallField`, `FireWallDefinition` and `GooPatch` into `LingeringAreaField` and `StandingGroundDelivery` (zero shims; one pooled floor-patch system spawned through `ScenePool`).

- **Configuration resource (`scenes/magic/shared/StandingGroundProfile.cs`):** holds **only shape, lifetime and flags**—no duplicate damage arrays or burn-hit scalars:
  - `public enum StandingGroundShape { Circle, Strip }`
  - `[Tool, GlobalClass] public partial class StandingGroundProfile : Resource`
    - `[Export] public StandingGroundShape Shape { get; set; }`
    - `[Export] public PackedScene VisualScene { get; set; }` *(uses `ground_overlay.gdshader`)*
    - `[Export] public float[] RadiusByLevel { get; set; }` *(for `Circle`)*
    - `[Export] public float[] WidthByLevel { get; set; }` *(for `Strip`; `0` = wall-to-wall)*
    - `[Export] public float Depth { get; set; }` *(strip depth)*
    - `[Export] public float[] DurationByLevel { get; set; }`
    - `[Export] public float TickInterval { get; set; }`
    - `[Export] public float ContactDamageShare { get; set; } = 1f` *(scales the parent cast's resolved hit for direct-tick patches such as *Tremor*'s quaking ground; `1f` for *Fire Wall*)*
    - `[Export] public bool AppliesStatusOnly { get; set; }`
    - `[Export] public bool HoldWhileInside { get; set; }` *(replaces `GooPatch`'s hold-while-standing behavior for slime/poison puddles)*
    - `[Export] public bool GroundBorne { get; set; }`
    - `[Export] public int MaxPerCast { get; set; } = 1` *(e.g. `2` for *Fireball*/*Ice Lance*, `1` for area/shared zones)*
    - `public bool IsValidLevel(int level)`
- **Delivery strategy (`scenes/magic/shared/deliveries/StandingGroundDelivery.cs`):**
  - `[GlobalClass] public partial class StandingGroundDelivery : LingeringDelivery`
  - `[Export] public StandingGroundProfile Profile { get; set; }`
  - Replaces `FireWallDefinition` and `GooPatch` ticking; handles `Circle` and `Strip` geometry, wall-to-wall strip measurement (`MeasureExtent` moved out of `FireWallField`), and per-target cooldowns.
- **Three contact modes (one field runtime):**
  1. **`AppliesStatusOnly = true` (*Fireball*, *Brimstone*, *Ice Lance*, *Hailstorm* frost floor):** Does **not** call `HurtBoxComponent.ResolveDamageInternal` (avoiding overlapping direct-damage ticks). On `TickInterval`, queries visible non-excluded hostile `IBuffTarget`s and calls `Effect.ApplyDosed` using the **parent cast's resolved hit as-is** for `EffectContext.Hit` (skipping `Vulnerable` entries on *Hailstorm*'s frost floor via a `GroundEffects` / non-mark filter). For Fire craters, `Hit` matches the direct-hit burn strength so `HealthOverTime.HitShare` scales from `SpellPower.Hit` with zero extra fields and zero `ActiveBuff.Reapply` mismatch, priced in `spells.py` as `zone_time * burn_rate`.
  2. **`HoldWhileInside = true` (slime/poison puddles folded from `GooPatch`):** Holds its `LastingEffect[]` via `BuffController.Hold` while an eligible target stands inside (`GroundBorne = true`) and releases on exit or expiry. Exempt from both `StandingGroundCap` and `AreaVisibility.Capture` (retains its cheap radial check), so a Gelatinous Cube's trail (~7 overlapping patches at 2.4 m/s) neither evicts itself nor erases gatekeeper hazards like the Horned Demon's *Brimstone*.
  3. **Direct-contact fields (`AppliesStatusOnly == false && HoldWhileInside == false`: *Fire Wall*, *Tremor* quaking ground):** Resolves contacts through `AreaSpellTargets.Resolve` using `parentHit.Scaled(Profile.ContactDamageShare)` on `TickInterval`. Multiple *Fire Wall*s and *Tremor* zones from the same caster **coexist**, sharing a **per-target tick cooldown per `(casterId, spellKey)`** (queried across active `standing_ground` fields) so overlapping walls/zones from the same caster never double-tick one target.
- **Pooled `LingeringAreaField`, world-owned lifetime & side-partitioned caps (`LingeringAreaField.cs`, `StandingGroundCap.cs`):**
  - `LingeringAreaField` implements `IPooledNode` (`OnSpawnedFromPool`, `OnDespawnedToPool`), spawns via `ScenePool.Spawn<LingeringAreaField>(FieldScene, parent)`, reuses `private readonly List<Node3D> _candidates = [];` via `AreaSpellTargets.CaptureInto(..., _candidates, null, _groundBorne)` (zero per-frame array allocation), and despawns back to `ScenePool` on expiry or eviction.
  - World-owned fields parent to `AreaCastLifecycle.WorldEffectsParent(Node3D caster)` (the active `Level` or `DebugArena` effects node, never `SpellCaster`'s weapon-bound `VisualRoot`), so `MagicStaff.OnUnequipped` / `SpellCaster.Release` never cancels placed standing ground; fields clean up on `DurationByLevel` expiry or floor exit.
  - Every spell-cast standing-ground field (`HoldWhileInside == false`) joins Godot group `LingeringAreaField.StandingGroundGroup` (`"standing_ground"`). Before spawning a new field, `StandingGroundCap.Enforce(SceneTree tree, Node3D caster, int maxPerSide = 6)` partitions by side (`CombatAllegiance.IsPlayerAllied(caster)` vs. `CombatAllegiance.IsMonsterHostile(caster)`) and evicts/despawns the oldest spell field on **that side only**—so hero casts never erase a gatekeeper's *Brimstone* hazard and monster casts never erase the hero's *Fire Wall*.
  - Hero fields keep muted `GamePalette` element colors so monster warning telegraphs remain legible on top; monster-owned fields draw a danger border.
- **Attachment on existing spell definitions:**
  - `TargetedSpellDefinition`, `AreaDamageDefinition` and `LingeringAreaDefinition` add `[Export] public StandingGroundProfile Ground { get; set; }`.

### 4. Budgeted `AreaVisibility`

- `AreaVisibility.cs`
  - `public const int DefaultSamples = 1024;`
  - `public static AreaVisibility Capture(World3D world, Vector3 origin, float extent, int samples = DefaultSamples)` — small standing-ground patches (`extent ≤ 3 m`) pass `128` samples; caster-centered standing ground reuses the parent spell's already-captured `AreaVisibility` (`0` extra raycasts); `HoldWhileInside` puddles skip `AreaVisibility` completely.

### 5. Passive crystal resistance (`MagicStaff`)

- `MagicStaff.cs`
  - `private static readonly float[] CrystalResistanceByTier = [0f, 0.05f, 0.10f, 0.15f, 0.20f];` (`RESISTANCE["base_per_tier"] = 0.05` above Tier 1, matching `Armor.ResistedElement`).
  - Overrides `BuildIntrinsicModifiers()` chaining `foreach (var m in base.BuildIntrinsicModifiers()) yield return m;`, then yielding `StatModifier { Stat = resistStat, Op = ModifierOp.Flat, Value = CrystalResistanceByTier[Tier - 1] }` via `ResistanceRules.Stat(BoundSpell.Element)` when positive (none for Arcane or Tier 1).
  - `EquipableItem.StatModifiers` recomputes on read, so `Socket(crystal)` / `OnChangedWhileWorn` → `RefreshStats(player)` updates `PlayerStats` and item tooltips automatically (clamped at 75%).

### 6. Monster-only wall slams (`MovementComponent` → `HurtBoxComponent` / `PoiseComponent`, Slice 5)

- `MovementComponent.cs`
  - `[Signal] public delegate void WallSlammedEventHandler(float stoppedDistance);`
  - During an active push (`_pushStrength > 0`) on a monster (`Actor is EnemyBase`), if `Actor.MoveAndSlide()` collides with a static wall (`WorldSight.Structure` collider with horizontal normal opposing `_pushDirection`), computes remaining stopped distance `(_pushStrength * _pushStrength) / (2 * PushDeceleration)`, clears `_pushStrength = 0`, and emits `EmitSignalWallSlammed(remaining)`.
- `HurtBoxComponent.cs` / `PoiseComponent.cs`
  - Actor wiring (via `SubscribeUntilExit` on `MovementComponent.WallSlammed`) applies `stoppedDistance * Poise.Definition.ResistedPushPoise` poise damage when `Poise?.IsAvailable == true`—reusing the exact gatekeeper resisted-push conversion so slamming a monster into a corridor wall breaks poise and opens `Vulnerable` while keeping monster pushes on the hero unchanged.

### 7. Balance model extensions (`scripts/balance/spells.py`, `scripts/balance/params.py`)

- Add `StandingGroundDelivery` (and optional `Ground` profile) to `DELIVERIES` and `_KEYS` (`ZoneRadiusByLevel`, `WidthByLevel`, `ZoneDepth`, `DurationByLevel`, `ContactDamageShare`, `AppliesStatusOnly`, `GroundBorne`); no duplicate damage fields on the profile.
- Extend `derive(s)` in `spells.py`:
  - Support `zone_radius` interpolation independently from `RadiusByLevel` (`8 → 12 m` reach rule).
  - Derive `DurationByLevel` using `SPELL_RULES["dose"]` (`+20%` per level: `first * (1 + 0.2 * (level - 1))`, e.g. `5.0 → 9.0 s`, `6.0 → 10.8 s`).
  - Enforce the three band share curves (`tempo`, `control`, `signature`) and Tier-1 Signature cap (`≤ 45 mana`), raising `MAGIC["cap"]` ceiling for Signature Tiers 2–5 (`0.75`).
- Price status-only standing ground via calibrated `expected_zone_time(radius, duration)` × (`burn_rate` without double-counting the direct-hit burn, or `chill_worth`), and direct-contact strips/quakes via calibrated moving-pack touches.
- In Slice 5 (independent of the spell rework), price monster wall-slam poise breaks in `spells.py` / `params.py` alongside `MAGIC["room"]` for pushes (*Gust*, Shove, Heavy Attack).

## Call-stack trees

### A. Aimed cast spawning world-owned standing ground (*Fireball*, *Ice Lance*, *Brimstone*)

1. `PlayerAttackController` / `SpellCaster.Release` → `TargetedSpell.Cast` *(captures `SpellPower`, `World`, `Origin`; invariant: later weapon swaps never mutate `SpellPower`)*
2. `TargetedVolley` → `TargetedDelivery.Release` → direct impact / `AreaSpellTargets.Resolve` *(applies single primary effect via `Effect.ApplyDosed`; zero mark on aimed spells)*
3. Impact callback (when `Definition.Ground != null` and `spawnedCount < Definition.Ground.MaxPerCast`) → `LingeringAreaField.SpawnStandingGround`
   - `StandingGroundCap.Enforce(tree, caster, maxPerSide: 6)` *(invariant: side-partitioned cap evicts only spell-cast fields on the caster's own side; ignores `HoldWhileInside` puddles; hero never erases monster hazards)*
   - `ScenePool.Spawn<LingeringAreaField>(FieldScene, AreaCastLifecycle.WorldEffectsParent(caster))` *(invariant: pooled reuse; field outlives `SpellCaster.Release` on unequip)*
   - `AreaVisibility.Capture(world, hitPos, zoneRadius, samples: 128)` *(or shared parent `AreaVisibility` for caster-centered casts)*
4. `LingeringAreaField._PhysicsProcess(delta)`
   - `AreaSpellTargets.CaptureInto(..., _candidates, null, _groundBorne)` *(invariant: zero heap allocation per tick; skips `EnemyBase { IsFlying: true }` when `groundBorne == true`)*
   - `AppliesStatusOnly`: `Effect.ApplyDosed` on `TickInterval` with parent cast's resolved hit *(no `HurtBoxComponent` hit; no double-tick)*
   - `HoldWhileInside`: `BuffController.Hold` / `RemoveStatuses` *(no visibility capture; outside cap)*
   - Direct-contact: `AreaSpellTargets.Resolve` using `parentHit.Scaled(ContactDamageShare)` gated by shared `(casterId, spellKey)` per-target tick cooldown
5. `Clock >= Duration` or world exit → `LingeringAreaField.End()` → `ScenePool.Despawn(this)`

### B. Socketing or equipping a crystal in `MagicStaff`

1. `Inventory.Load` / `Inventory.Equip` → `MagicStaff.Socket(crystal)` *(invariant: cursed crystal locks weapon)*
2. `MagicStaff.OnChangedWhileWorn(player)`
   - `base.OnChangedWhileWorn(player)` → `RefreshStats(player)` → `RegisterStats` reads `StatModifiers` → `BuildIntrinsicModifiers()` chains `base` and emits tier-scaled `ResistanceRules.Stat(BoundSpell.Element)` (`0..0.20`) → `PlayerStats` clamps at 75% and syncs `HurtBoxComponent.SetResistance`
   - `SpellCaster.Bind(BoundSpell, this)` → cancels old focus-owned projectiles/wards **only** *(invariant: world-parented pooled standing ground stays active)*

## Affected file tree

```text
scenes/
  buffs/
    ~ Effect.cs                                       # Extract shared Effect.ApplyDosed helper (keep ApplyAll untouched)
  components/
    ~ HurtBoxComponent.cs                             # Call Effect.ApplyDosed + handle WallSlammed poise damage (Slice 5)
    ~ MovementComponent.cs                            # Emit WallSlammed(stoppedDistance) for EnemyBase pushes (Slice 5)
    ~ SlimeTrailComponent.cs                          # Spawn pooled LingeringAreaField instead of GooPatch
    - GooPatch.cs                                     # Folded into LingeringAreaField + StandingGroundDelivery
  enemies/
    ~ EnemyBase.cs                                    # Add IsFlying (NavigationLayer.Air)
    gelatinous_cube/
      ~ goo_patch.tscn, slime_trail_patch.tscn        # Switch root to LingeringAreaField + StandingGroundProfile
    slime/
      ~ poison_pool.tscn                              # Switch root to LingeringAreaField + StandingGroundProfile
  items/
    ~ MagicStaff.cs                                   # Chain base.BuildIntrinsicModifiers for 0–20% crystal resistance
    crystals/
      + crystal_arcane_ward.tres                      # Arcane Ward crystal item
      - crystal_ember_ward.tres, crystal_fire_nova.tres, crystal_fire_serpent.tres
      - crystal_ice_wall.tres, crystal_lightning_orb.tres, crystal_stone_spears.tres, crystal_thunderstorm.tres
    loot/pools/
      ~ crystals.tres                                 # 15 active crystals + Flash Freeze in R1
    weapons/
      ~ staff/staff_archmage.tres, staff_crooked.tres, staff_horned.tres, staff_skeleton.tres, wand/wand_carved.tres
  magic/
    ~ AreaVisibility.cs                               # Configurable ray sample count
    arcane/
      + arcane_guard.tscn, arcane_guard_spell.tscn, ~ life_drain_spell.tscn, possession_spell.tscn
    earth/
      + quaking_ground.tscn, ~ petrify_spell.tscn, rockfall_spell.tscn, tremor_spell.tscn
      # Preserve rockfall.tscn (Stone Golem) & tremor.tscn (Warden) at MonsterSpellAction.Level = 1
    fire/
      + burning_ground.tscn, ~ fireball_spell.tscn, fire_wall_spell.tscn, meteor_shower_spell.tscn
      # Preserve fireball_visual.tscn (Skeleton Mage, Vampire Overlord)
    air/
      ~ chain_lightning_spell.tscn, gust_spell.tscn, whirlwind_spell.tscn
      # Preserve lightning_arc.tscn (Kobold Shaman) & lightning_ball.tscn (Cultist)
    water/
      + frost_ground.tscn, ~ ice_lance_spell.tscn, frost_nova_spell.tscn, hailstorm_spell.tscn
      # Preserve frost_nova.tscn (Evil Sorceress, Vampire Overlord) & ice_lance.tscn (Evil Sorceress)
    shared/
      + StandingGroundProfile.cs, StandingGroundCap.cs, deliveries/StandingGroundDelivery.cs, lingering_area_field.tscn
      ~ SpellContactDefinition.cs, AreaSpellTargets.cs, AreaCastLifecycle.cs
      ~ LingeringAreaField.cs, LingeringAreaSpell.cs, TargetedSpell.cs, AreaDamageSpell.cs
      ~ TargetedSpellDefinition.cs, AreaDamageDefinition.cs, LingeringAreaDefinition.cs
      - FireWallDefinition.cs, FireWallField.cs, FireWallSpell.cs
    spells/
      + arcane_ward.tres, ~ (14 kept SpellDefinition .tres files)
      - ember_ward.tres, frost_ward.tres, stone_ward.tres, storm_ward.tres, thorn_ward.tres
      - fire_nova.tres, fire_serpent.tres, ice_wall.tres, lightning_orb.tres, thunderstorm.tres, stone_spears.tres
  debug/
    combat/scenarios/
      + standing_ground_touches.json                  # Moving-pack calibration over patches & strips
      ~ mark_follow.json, ward_absorb.json
    recording/shots/
      ~ battle_open.json, cathedral.json, spell_serpent.json
scripts/
  saves/
    ~ SaveGame.cs                                     # CurrentVersion bump
  balance/
    ~ spells.py, params.py, model.py, crowd_control.py
tests/
  + StandingGroundTest.cs                             # Pooled lifetime, flyer skip, side caps, Fire Wall coexistence, crystal resist
  ~ FireWallSpellTest.cs, LingeringAreaSpellTest.cs   # Rewrite cancel tests for world-owned pooled lifetime
  ~ MagicGuardSpellTest.cs, AreaDamageSpellTest.cs, TargetedSpellTest.cs, SpellWandTest.cs, EquipmentRequirementTest.cs
  ~ GelatinousCubeTest.cs, SpittingSlimeTest.cs, TestFactories.Combat.cs
  ~ PoiseTest.cs                                      # Monster wall-slam poise tests (Slice 5)
docs/
  ~ balance-model.md, weapon-attack-system.md, README.md
  specs/
    ~ combat-effects-review.md, monster-review.md
    - elemental-spells-plan.md                        # Removed once superseded by this rework
```

*(Explicitly preserved: `scenes/buffs/conditions/petrified.tres`, used by *Petrify* and Medusa's gaze.)*

## Implementation slices and verification

### Slice 1 — Foundation: flyer exclusion, unified standing ground and Mobile budget

- Implement `EnemyBase.IsFlying`, `SpellContactDefinition.GroundBorne`, `AreaSpellTargets.IsGroundExcluded` and `CaptureInto(..., groundBorne)`, and extract `Effect.ApplyDosed` (`HurtBoxComponent` + standing ground).
- Implement `StandingGroundProfile`, `StandingGroundDelivery`, `StandingGroundCap` (side-partitioned 6 hero + 6 monster for spell fields; `HoldWhileInside` exempt; shared `(casterId, spellKey)` per-target tick cooldown), pooled `LingeringAreaField` (`ScenePool`, zero-alloc `CaptureInto`, world-owned lifetime, `AppliesStatusOnly` / `HoldWhileInside` / direct-contact), fold `FireWallField` / `FireWallSpell` / `FireWallDefinition` and `GooPatch` into it, and add `AreaVisibility.Capture(..., samples)` (`128` for small patches; parent reuse for caster-centered zones).
- Add `StandingGroundDelivery`, `zone_radius`, `zone_duration` (`+20%/level`) and mana-band logic to `scripts/balance/spells.py` and `params.py`.
- **Verify:** `dotnet build "Rogue Gauntlet.sln"`, `dotnet build "Rogue Gauntlet.csproj" -c ExportRelease`, isolated-`TMPDIR` `dotnet test` (`StandingGroundTest`, `FireWallSpellTest`, `LingeringAreaSpellTest`, `GelatinousCubeTest`, `SpittingSlimeTest`), and generated-floor check of wall clipping and Mobile frame timing.

### Slice 2 — Vertical slice: four Tempo spells, Tempo band, `derive` and crystal resistance

- Rework *Fireball* (`burning_ground.tscn`), *Ice Lance* (`frost_ground.tscn`), *Chain Lightning* and *Rockfall* across Tiers 1–5; add `0 / 5 / 10 / 15 / 20%` passive elemental resistance to `MagicStaff` (`BuildIntrinsicModifiers` + `ResistanceRules.Stat`).
- **Apply the Tempo ~25–30% band and run `derive` on these four spells now** (so *Chain Lightning* and *Rockfall* playtest at ~25 mana rather than 49 mana, and *Fireball* craters are priced), and verify `params.py`'s Mage *Fireball* baseline and class parity (`simulate.py parity`).
- **Verify:** `dotnet build`, targeted `dotnet test` (`SpellWandTest`, `TargetedSpellTest`, `StandingGroundTest`), and Garrison/Prison playtest for corridor feel, flyer coverage and telegraph readability.

### Slice 3 — Control, Signature and Arcane spells, Arcane Ward art and roster deletion

- Rework *Fire Wall*, *Brimstone*, *Flash Freeze* (kept Realm 1), *Hailstorm*, *Gust*, *Tempest*, *Tremor* (`quaking_ground.tscn`), *Petrify*, *Life Drain* and *Possession*; author *Arcane Ward* (`arcane_guard.tscn`, `arcane_guard_spell.tscn`, `arcane_ward.tres`, `crystal_arcane_ward.tres`).
- Update `crystals.tres`, delete all retired crystal and spell `.tres` files while preserving `petrified.tres` and monster-shared visuals, update affected weapons, `mark_follow.json`, `ward_absorb.json`, recording shots, `crowd_control.py`, `model.py`, `docs/` (`balance-model.md`, `weapon-attack-system.md`, `combat-effects-review.md`, `monster-review.md`, `README.md`, removing `elemental-spells-plan.md`), and bump `SaveGame.CurrentVersion`.
- **Verify:** `dotnet build`, `ExportRelease` build, full `dotnet test` suite (`MagicGuardSpellTest`, `AreaDamageSpellTest`, `TargetedSpellTest`, `EquipmentRequirementTest`, `SpellWandTest`), and `godot-mcp` import/UID validation.

### Slice 4 — Harness calibration, `soak` refit and full balance derive

- Run `standing_ground_touches.json`, `ward_absorb.json` and `mark_follow.json` in `simulate.py calibrate`.
- Refit `MAGIC["soak"]` to *Arcane Ward* alone and re-check `MAGIC["chill"]` against the repriced *Fireball* baseline.
- Run `simulate.py derive`, `audit` (checking *Petrify* and *Flash Freeze* gatekeeper floors), `spells`, `offhand` (`knight/arcane_ward`) and `parity`.

### Slice 5 — Wall slams (monsters only) and push/poise pricing

- Implement `MovementComponent.WallSlammed` (`Actor is EnemyBase` only) and `HurtBoxComponent` / `PoiseComponent` poise conversion (`stoppedDistance * ResistedPushPoise`).
- Price wall-stopped push poise breaks in `scripts/balance/spells.py` / `params.py` alongside `MAGIC["room"]`, and verify with `tests/PoiseTest.cs` and `simulate.py derive` / `parity`.

### Slice 6 — Level 4–5 visual polish and acceptance

- Author distinct Level 4–5 compositions across all 15 spells while keeping monsters at `MonsterSpellAction.Level = 1`; validate dark floors, wall clipping and Mobile GPU budgets.

## Later and open decisions

- **Later (deferred follow-ups):**
  - **Casting paid for by fighting (removing passive mana regen):** Revisit setting `ATTRIBUTES["mana_regen"] = 0.0` only together with a replacement mana income source in the same spec (higher `MAGIC["mana_on_hit"]` or larger Mage pool, plus melee mana-on-hit and/or mana potions for off-hand wand builds, since no mana potion exists today and mana fountains appear only 2–3 times per run).
  - **Two-crystal sockets on Staves (`K` and `L`):** Revisit giving two-handed staves a second crystal socket so specialized/combo play works for non-dual-wand Mages.
  - **Short Control/Signature cooldowns:** Evaluate adding 3–6 s cooldowns to Control/Signature spells to allow lower per-cast mana costs.
  - **Environmental interactions & primers:** Fire spells igniting monster slime/poison puddles, *Chain Lightning* extending across Sewer water pools, and optional cross-element surface primers.
- **Open decisions:**
  1. **Monster-cast standing ground:** The Horned Demon's *Brimstone* in [monster review](monster-review.md#gatekeeper-kits) already plans monster-owned burning ground; decide whether other monster casts (Skeleton Mage *Fireball*, Evil Sorceress *Ice Lance*) also emit `HostilesOf(caster)` patches immediately or opt in per monster (bounded by the monster-side 6-zone cap).
  2. **Dual-wand same-element resistance:** Decide whether wielding two crystals of the same element stacks their 0–20% passive resistances (up to the 75% cap) or takes only the higher tier's bonus.
  3. **Arcane crystal drop weight:** Since 15 crystals raise *Life Drain* and *Possession* drop frequency from Realm 3 onward, decide whether to weight Arcane crystals separately—and if so, whether *Arcane Ward* keeps standard weight so Brawler and Controller builds stay accessible.
