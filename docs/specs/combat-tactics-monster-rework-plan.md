# Tactical combat, monster variety & monster spell cleanup

Status: Implemented (2026-12-20, rev 6). Covers weapon differentiation (2H 3rd-step combo guard-breaks and player-only polearm reach), scoped `SuppressWarning` for untelegraphed single-move animal lunges, spear/dormancy fixes across both checks in `EnemyDefenseController`, `TargetDistanceCondition` for distance-gated self-buffs, reusable `StrikeLandingMarker` + `FallingStrikeDelivery` (`LeadTime`, `GroundAtCastOrigin`) + `MeteorStrikeVisual`, rig-verified dodgers, unified life-drain via `HealthEffect`, reworked monster/gatekeeper spell kits, and monster-only VFX cleanup.

Cross-references: [AGENTS.md](../../AGENTS.md), [Combat system](../combat-system.md), [Weapon and attack system](../weapon-attack-system.md), [Balance model](../balance-model.md), [Development roadmap](../development-roadmap.md), [Realm content](../realm-content.md), [Monster catalog](../monster-catalog/README.md), [Monster authoring](../monster-authoring-design.md), [Combat harness](../../scenes/debug/README.md), [Combat effects](combat-effects-review.md), [Four-spell crystal trim](four-spell-crystal-rarity-plan.md), [Realm monster roster](realm-monster-roster-plan.md), [Monster attack kits](monster-attack-kits-plan.md), and [Monster review](monster-review.md).

Explicit policy amendments from earlier specs:
- Amends [combat-system.md](../combat-system.md): allows fast, normal-threat single-move animal lunges (`Travels = true`, `SuppressWarning = true`) to omit the floor carpet warning while keeping Heavy/Unblockable melee (`Minotaur` Charge, stationary `Werewolf` Rending Smash), travelling Normal-threat attacks without `SuppressWarning` (`Black Ant` Charge, `Gelatinous Cube` Engulf, `Vampire Overlord` Swooping Bite), spells, and ranged attacks telegraphed.
- Amends [weapon-attack-system.md](../weapon-attack-system.md): 2H weapon combos gain `BreaksGuard` on their 3rd-step finisher in addition to `K` Heavy Attack (`K` remains the sole on-demand guard-breaker for all weapons), and polearms gain visually honest player-only melee reach (`3.6 m`–`3.9 m`).
- Amends [combat-effects-review.md](combat-effects-review.md#damage-types-and-resistances): caps non-final-boss monster resistances at `±50%` (aligning `Stone Golem` data at Earth `+50%` with line 129's own text) while keeping `Horned Demon` Fire `+100%`.
- Amends [monster-review.md](monster-review.md): softens "only one monster uses each effect" from a hard ban to a guideline, allowing faction-coherent overlap like **Orc Warrior** self-Bloodlust (`Rage`) alongside **Orc Captain**'s ally `Rage` rally; replaces Jailer's Chain with Forsaken Warden's **Falling Rock**, replaces Stone Golem's Rockfall with **Seismic Slam + Stone Skin**, uses rig-verified dodge placements instead of Ghoul dodge, and caps non-final resistances at `±50%`.

---

## 1. Design Pillars & Settled Decisions

- **Soft counters, never hard locks.** Every tactical archetype has valid **Melee**, **Ranged**, and **Magic** answers; no monster requires a specific element or weapon to defeat. Plain physical melee blows and bolts keep `DamageElement.None` (meeting `Armor`, bypassing elemental resistance); hybrid physical/elemental bolts are deferred.
- **2H 3rd-step combo finisher vs. guards and ripostes (`K` Heavy Attack stays the on-demand breaker).** `EnemyDefenseStrategy.Choose` skips raising a guard whenever `guardSafe == false` (`BreaksGuard` on an attack). Making *every* 2H primary swing break guards would stop monsters from guarding at all. Adding `[Export] public bool BreaksGuard { get; set; }` on `AttackComboStep` and enabling it on the **3rd-step finisher** (`1.8×` poise scale, `1.3×` duration scale) of all four 2H combos (`scenes/attacks/combos/{axe_2h,blunt_2h,sword_2h,spear_2h}.tres`) preserves enemy guard behavior cleanly:
  - Steps 1–2 keep `guardSafe == true`, so guarding monsters raise their guard normally, roll their block riposte (`RiposteChance`: `Skeleton Warrior` `0.70`, `Orc Captain` `0.60`, `Kobold Foreman` `0.50`, `Cultist Bulwark` `0.55`), and parry during the opening `0.21 s` window (a parry interrupts the hero and resets the combo).
  - Blocked swings do **not** cancel the hero's combo (`AttackController.cs` only cancels on `TryInterruptForParry`).
  - When a monster **keeps its guard up** without riposting (e.g., if `RiposteChance` fails), step 3 (`BreaksGuard = true`) shatters the raised guard (`GuardComponent.BreakGuard`, interrupting and staggering it).
  - When a monster **wins its riposte roll** (`EnemyDefenseController.Counter`), its counter begins on the next physics step and strikes at `~0.3 s` — *before* step 3 finishes step 2's recovery plus its `1.3×` finisher wind-up. Against `Skeleton Warrior`, the riposte's `15` poise does not interrupt the hero (`20` poise), so the combo continues and step 3 lands on the Skeleton recovering from its riposte with its guard down.
  - Note on `L` Shove vs. `K` Heavy Attack: `PlayerAttackController.TryPrepareShove` uses default traits without `BreaksGuard` (so raised guards block Shove and skip its push), and 2H melee weapons map `L` to Weapon Guard rather than Shove — **`K` Heavy Attack is the sole on-demand guard-breaker** for all weapons.
- **Visually honest, player-only polearm reach (plus defense threat-distance matching).** `scenes/attacks/melee_profiles/thrust.tres` (`3.2 m`) is shared with `orc_spearman_combat.tres`, so modifying it in place would lengthen monster spears too. Create player-only `player_spear_thrust.tres` (`Reach = 3.9 m`, `Width = 1.1`) for spears/tridents and `polearm_chop.tres` (`Reach = 3.6 m`) for halberds/scythes, and scale both distance checks in `EnemyDefenseController` dynamically by incoming melee reach so `3.9 m` pokes still trigger dodges/guards:

  | Family | Cycle (`params.py`) | Poise | Visual length (`.glb`) | Reach (`MeleeAttackProfile`) | Guard-Break | Tactical Role |
  | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
  | **Dagger** | `0.36 s` | `6–8` | `0.96 m` (`dagger_short.glb`) | `1.9 m` (`dagger.tres`) | `K` Heavy Attack | Fast hit/recovery vs. `Dodge` skirmishers & flanking |
  | **1H Sword / Axe** | `0.50–0.575 s` | `11–13.5` | `1.28 m` (`sword_common.gltf.glb`) | `2.5 m` (`slash_1h` / `chop_1h`) | `K` Heavy Attack | Balanced 1H paired with shield or off-hand wand |
  | **1H Blunt** | `0.65 s` | `15–18.5` | `~1.3 m` | `2.5 m` (`chop_1h`) | `K` Heavy Attack | High poise wear while keeping an off hand |
  | **2H Sword / Axe** | `0.65–0.72 s` | `14–19` | `2.52 m` (`greatblade_curved.glb`) | `3.1 m` (`slash_2h` / `chop_2h`) | **`K` + Combo step 3** | Wide cleave + heavy finisher guard-break |
  | **2H Blunt** | `0.84 s` | `26–27.5` | `2.12 m` (`warhammer_sledge.glb`) | `3.1 m` (`chop_2h`) | **`K` + Combo step 3** | Highest poise shatter & armor crusher |
  | **2H Polearm — Spear / Trident** | `0.70 s` | `15–16` | `3.04–3.32 m` (`spear_steel.glb` / `trident_storm.glb`) | **`3.9 m`** (`player_spear_thrust.tres`, narrow `Width = 1.1`) | **`K` + Combo step 3** | Out-spacing pokes across rot/slime hazards & `2.5–3.1 m` swings |
  | **2H Polearm — Halberd / Scythe** | `0.72 s` | `17–19` (`scythe_iron`: `17`) | `2.92 m` (`halberd_steel.glb`) | **`3.6 m`** (`polearm_chop.tres`, replacing `slash_2h` on scythe) | **`K` + Combo step 3** | Mid-long sweeping reach + finisher guard-break |

- **Scoped `SuppressWarning` for animal lunges.** Add `[Export] public bool SuppressWarning { get; set; }` (`false` by default) on `AttackDefinition`, checked directly inside `AttackController.IsPlainSwing(AttackDefinition def)` as `(!def.Travels || def.SuppressWarning)`. Because `ThreatTier == AttackThreatTier.Normal`, `!def.IsRanged`, `MeleeVolume != Radial`, and `WarnsPlainSwings` stay intact, `SuppressWarning` can never hide a Heavy/Unblockable warning or override the debug toggle. Enable `SuppressWarning = true` only on fast animal single-move lunges (`Plague Rat`, `Sewer Rat`, `Giant Rat`, `Spiderling`, `Giant Spider`, `Snake`, `Rattlesnake`, `Giant Bat`, `Werewolf` Pounce); keep `Black Ant`'s `3.8 m` Charge, `Minotaur` Charge, `Gelatinous Cube` Engulf, and `Vampire Overlord` Swooping Bite telegraphed.
- **Keep all 50 authored monsters.** Defer dungeon encounter-population trimming/rebalancing to the roadmap. Differentiate **Soldier Ant** (`14 HP`, fast swarmer bite, drops Charge) from **Black Ant** (`59 HP`, armored charger keeping telegraphed `Charge`), keep **Sewer Rat** (Depth-13 Sewer swarmer), and keep **Leprechaun** (Mines thief, keeping `TheftComponent` intact).
- **Verified rig-only defenses & first active dodgers.** Today no monster `.tres` sets `DodgeChance > 0` (`Skeleton Warrior` has `DodgeComponent` wired, but `GuardChance = 0.75` and `DodgeChance = 0`). The five added dodgers (`Orc Spearman`, `Kobold`, `Cultist Zealot`, `Gargoyle`, `Succubus`) are the game's first active dodging monsters:
  - Verified all 5 `.glb` rigs contain all five default `DefenseAnimationProfile` clips (`Dodge_Backward`, `Dodge_Forward`, `Dodge_Left`, `Dodge_Right`, `Idle`) required by `humanoid_dodge.tres` / `humanoid_defense_animation.tres` and `MonsterSceneValidator`.
  - Each adds `DodgeComponent` (`DodgeDef = humanoid_dodge.tres`), `EnemyDefenseController`, and its own `*_defense.tres` (`EnemyDefenseStrategy` with `GuardChance = 0`, `GuardChance + DodgeChance <= 1`).
  - `ghoul`, `zombie_walker`, `wraith`, `troll`, `werewolf` lack dodge/block clips and keep no `Guard`/`Dodge`.
  - Dormant ambushers (`Enemy?.AmbushComponent?.IsDormant == true`) never defend before waking, so `gargoyle_statue.tscn` (inheriting `gargoyle.tscn`) stays still until awakened.
  - `gargoyle.glb` and `imp` lack flight clips, so **defer Gargoyle/Imp flight** to the roadmap; keep the 3 existing flyers (`Giant Bat`, `Vigil Eye`, `Wraith`).
- **Gatekeeper resistance ramp with lowered caps & counter-weaknesses.** Maintain the realm-by-realm step-up progression while capping non-final bosses at **±50%** and pairing every resistance with a weakness:
  - **Forsaken Warden** (Garrison): Earth `+25%` · Air `−25%`
  - **The Minotaur** (Prison): Water `+35%` · Fire `−35%`
  - **The Gelatinous Cube** (Sewer): Water `+50%` *(down from `+75%`)*, Earth `+25%` · Air `−50%`
  - **The Stone Golem** (Mines): Earth `+50%` *(down from `+75%`)*, Fire `+25%` · Water `−50%`
  - **Vampire Overlord** (Cathedral): Earth/Air/Water `+25%` · Fire `−50%`
  - **Horned Demon** (Sanctum Final Boss): Fire `+100%` (sole elemental immunity), Earth/Air `+25%` · Water `−50%`

---

## 2. Program Design: Types, Contracts & Call Stacks

### 2.1 Combo Finisher Guard-Break, Aim-Assist, `SuppressWarning` & `EnemyDefenseController`
- `scenes/attacks/AttackComboStep.cs`:
  - `[Export] public bool BreaksGuard { get; set; }` (default `false`; set `true` on the `finisher` step of `axe_2h.tres`, `blunt_2h.tres`, `sword_2h.tres`, `spear_2h.tres`).
- `scenes/player/PlayerAttackController.cs`:
  - In `TryPrepareWeaponAttack(Weapon weapon, out PreparedAttack attack, ...)`: after resolving `step`, if `step?.BreaksGuard == true && !attack.Definition.IsRanged`, OR `AttackDefenseTraits.BreaksGuard` onto `attack.Definition.DefenseTraits` (duplicating first if `Definition` is still a shared custom asset).
- `scenes/attacks/AttackDefinition.cs`:
  - Under `[ExportGroup("Travel")]`: `[Export] public bool SuppressWarning { get; set; }` (default `false`; intended for normal-threat beast lunges).
- `scenes/attacks/AttackController.cs`:
  - Update `IsPlainSwing(AttackDefinition def)`:
    ```csharp
    private static bool IsPlainSwing(AttackDefinition def) => !def.IsRanged && (!def.Travels || def.SuppressWarning)
        && def.ThreatTier == AttackThreatTier.Normal && def.MeleeContact.Volume != MeleeVolume.Radial;
    ```
  - In `FindMeleeAimAssistTarget()` / `WithinMeleeAimAssist(Node3D target, float reach)`: resolve reach from the active weapon/definition's `MeleeContact?.Reach ?? MeleeAimAssistRange` and compare `offset.Length() > Mathf.Max(MeleeAimAssistRange, reach)` so `3.9 m` spears auto-face targets across their full reach.
- `scenes/enemies/EnemyDefenseController.cs`:
  - **Dormant ambush guard (`_PhysicsProcess`):** Return early when `Enemy?.AmbushComponent?.IsDormant == true` so dormant ambushers (`gargoyle_statue.tscn` inheriting `gargoyle.tscn`) never dodge or guard before waking.
  - **Spear threat range (both checks!):** Extract `private float EffectiveMeleeThreatRange(AttackController attackCtrl, float margin = 0f)` returning `Mathf.Max(MeleeThreatDistance, (attackCtrl?.CurrentAttack?.MeleeContact?.Reach ?? 0f) + 1.0f) + margin`. Replace **both** `dist > MeleeThreatDistance` in `UpdateMeleeThreatObservation` (`margin: 0f`, line 331) **and** `dist > MeleeThreatDistance + 0.5f` in `TryExecuteMeleeDefense` (`margin: 0.5f`, line 398) so pokes noticed at `~4.5 m` still execute after the reaction delay instead of being dropped at `4.3 m`.

### 2.2 Unified Life-Drain via `HealthEffect` (Retiring `DrainComponent`)
`DrainComponent` listens only to `AttackController.ContactDamaged` (direct melee hits only), blocking projectiles (`Vampire Overlord` Blood Lance) and spells from draining. Moving drain into `HealthEffect` unifies all delivery paths and retires `DrainComponent.cs`.
- `scenes/buffs/Effect.cs`:
  - `public readonly record struct EffectContext(int Level = 0, float Hit = 0, Node Origin = null, DamageSourceFlags Faction = DamageSourceFlags.None, RandomNumberGenerator Random = null, float? Dose = null, float PowerScale = 1f, float Dealt = 0);`
- `scenes/buffs/HealthEffect.cs`:
  - `[Export] public bool HealsAttacker { get; set; }`
  - `[Export(PropertyHint.Range, "0,2,0.01")] public float HitShare { get; set; }`
  - **Contracts & invariants:**
    - `IsValid` / `IsValidAmount`: when `HealsAttacker` is true, require `float.IsFinite(HitShare) && HitShare > 0` and permit `Points == 0`; when false, keep non-zero `Points` validation.
    - `DoseElement(DamageElement contact)`: return `DamageElement.None` when `HealsAttacker` is true (`Dose = 1.0`) so resistance is never applied twice on post-mitigation `Dealt`.
    - `Apply(IBuffTarget target, in EffectContext context)`: when `HealsAttacker` is true, return `false` if `context.Dealt <= 0` or `context.Origin is not IBuffTarget { Health: { IsDead: false } health }`; otherwise call `health.Heal(context.Dealt * HitShare * PowerFactor(context.PowerScale))` and log `"drain.healed"` to `CombatTrace`.
    - `IsUsefulOn(IBuffTarget target)`: return `true` when `HealsAttacker` is true.
    - `Describe(int level = 0, AttackStats hit = default, int hits = 1, float powerScale = 1f)`: when `HealsAttacker` is true, return `$"Heals the attacker for {HitShare * PowerFactor(powerScale):0%} of damage dealt"` (never `"Deals 0 damage"`).
- `scenes/components/HurtBoxComponent.cs`:
  - Pass `finalDamage` into `ApplyEffects(in DamageContext contact, DamageSourceFlags attackerFaction, RandomNumberGenerator random, float finalDamage)` and construct `EffectContext(..., Dealt: finalDamage)`.
  - Invariant: `ApplyEffects` only executes when `!isDefended && !lethal`, preserving "blocked, parried, or dodged hits drain nothing."
- Delete `scenes/components/DrainComponent.cs`, remove it from `wraith.tscn` and `succubus.tscn`, and author `HealthEffect(HealsAttacker = true, HitShare = 0.5)` inline on their attacks.

### 2.3 `TargetDistanceCondition` & Slice 2 Authored Contracts
- **New condition (`scenes/enemies/actions/TargetDistanceCondition.cs`):** Self-targeted monster actions (`SelfTargetSelector`) pass `MonsterAction.IsInPosition` only when `MinimumRange <= 0` (`MonsterAction.cs:78`), so they cannot use `MinimumRange` to detect a kiting hero. Add:
  ```csharp
  [Tool]
  [GlobalClass]
  public partial class TargetDistanceCondition : MonsterActionCondition
  {
      [Export(PropertyHint.Range, "0,40,0.1,suffix:m")] public float MinimumDistance { get; set; }
      [Export(PropertyHint.Range, "0,40,0.1,suffix:m")] public float MaximumDistance { get; set; } = 40f;
      [Export] public bool RequireLineOfSight { get; set; } = true;
      public override bool IsMet(EnemyContext context, Node3D target);
      public override void Validate(MonsterValidationContext context);
  }
  ```
  - **Contract:** `IsMet` requires `GodotObject.IsInstanceValid(context.Target)`, `context.HorizontalTargetDistance` in `[MinimumDistance, MaximumDistance]`, and `!RequireLineOfSight || context.HasLineOfSightToTarget()`. `Validate` checks `MinimumDistance >= 0 && MaximumDistance >= MinimumDistance`.
- **Skeleton Crossbowman Aimed Shot (`scenes/enemies/skeleton/skeleton_crossbow_combat.tres`):** Extend wind-up (`Duration = 1.8 s`, `HitWindowStart = 1.1 s`, `ProjectileAimLockDuration = 0.6 s`, `PoiseDamage = 20`), using the existing ranged aim-line warning (`0.5 s` tracking then `0.6 s` locked aim so a clean sidestep avoids it).
- **Ghoul Paralyzing Claw (`scenes/enemies/undead/ghoul_combat.tres`):** Rising Claw adds `StateEffect(State = ActorState.Stunned, Seconds = 1.0, Look = res://scenes/buffs/conditions/paralyzed.tres)`.
- **Zombie Rot Cloud (`scenes/enemies/undead/rot_cloud.tscn`):** Standalone `LingeringAreaField` scene in `IsHoldPatch` mode (`HoldRadius = 1.6 m`, `HoldLifetime = 5.0 s`, applying `Poisoned`) with its own muted green/rot gas ground-overlay/particle visual (**not** inheriting `poison_pool.tscn`'s slime puddle mesh). Wired onto `zombie_walker.tscn`'s `DeathComponent.DeathEffect` (`DeathEffectHeight = 0.0f`).
- **Acid Blob / Spitting Slime Corrode (`+ scenes/buffs/conditions/corroded.tres`):** Slam adds `StatChange` with `StatModifier(StatType.Armor, ModifierOp.Percent, -0.30)`, `Seconds = 6.0`, `Look = res://scenes/buffs/conditions/corroded.tres`.
- **Orc Warrior Bloodlust (`scenes/enemies/orc/orc_warrior_combat.tres`):** Self-targeted `MonsterSpellAction` (`SelfTargetSelector` + `HealthBelowCondition < 0.35`, `Cooldown = 14.0 s`) applying `Rage` `StatChange` (shared Orc faction identity beside Orc Captain's rally).
- **Kobold Foreman Guard Fix (`scenes/enemies/kobold/kobold_foreman_guard.tres`):** Set `MovementSpeedMultiplier = 0.0` so the Foreman holds ground like all other guards.
- **Troll Interruptible Regenerate (`scenes/enemies/troll/troll_combat.tres`):** `MonsterSpellAction` with `SelfTargetSelector`, `HealthBelowCondition < 0.7`, `Cooldown = 12.0 s`, and a cast wind-up of **`HitWindowStart = 1.8 s`** (`Duration = 2.2 s`) applying `HealthOverTime` (5 s self-heal). Because the Troll carries poise (`40`), only a **poise break** or a **push** (not an ordinary light flinch) cancels the cast wind-up before the HoT lands — zero new C# code required.

### 2.4 Reusable Per-Strike Landing Rings, `MeteorStrikeVisual`, Summons & Slice 3 Kits

**Reusable Per-Strike Landing Rings (`FallingStrikeDelivery` + `StrikeLandingMarker`):**
Today `TargetedSpell.Warning` (`TargetedSpell.cs:23`) returns `AttackWarning.Circle(Definition.Radius)` centred on the caster whenever `Delivery.IsArea` is true, and `rockfall.tscn`'s `FallingBodyMotion.FlightTime` is only `0.26 s`, leaving almost no dodge window if used as the sole warning. Meanwhile `FallingStrikeDelivery.SpawnsGroundAtCastOrigin` returns `true`, which places any standing ground at the caster's feet instead of under each strike.
- `scenes/magic/shared/deliveries/TargetedDelivery.cs`:
  - `public virtual bool MarksLandingSpots => false;`
- `scenes/magic/shared/deliveries/FallingStrikeDelivery.cs`:
  - `[Export] public PackedScene LandingMarkerScene { get; set; }`
  - `[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float LeadTime { get; set; }` (default `0`; set `0.9` on Warden Falling Rock and Demon Hellfire Rain so the ring fills over `~1.16 s` (`0.9 s` lead + `0.26 s` crisp fall)).
  - `[Export] public bool GroundAtCastOrigin { get; set; } = true;`
  - `public override bool MarksLandingSpots => LandingMarkerScene != null;`
  - `public override bool SpawnsGroundAtCastOrigin => GroundAtCastOrigin;` (`true` by default; set `false` on Horned Demon Hellfire Rain so `TargetedSpell.cs:70` spawns Burning Ground under every strike spot).
  - In `Release(TargetedVolley volley)`: compute `float strikeDelay = waveDelay + LeadTime;`, pass `strikeDelay` to `Drop` (strikes and cosmetic debris), and for each non-cosmetic strike (`ScheduleStrike(position, impact)`), if `LandingMarkerScene != null`, spawn `StrikeLandingMarker` from `ScenePool` and call `Show(position, volley.Definition.HitRadius, delay: waveDelay, duration: Mathf.Max(0.1f, (float)impact - waveDelay))`.
- `scenes/magic/shared/TargetedSpell.cs`:
  - In `Warning(int level)`: return `default` when `Definition.Delivery.MarksLandingSpots` is true (suppressing the caster-centred circle).
- `+ scenes/combat/StrikeLandingMarker.cs` & `+ scenes/combat/strike_landing_marker.tscn` (`[GlobalClass] public partial class StrikeLandingMarker : Node3D, IPooledNode`):
  - Renders a pooled `MeshInstance3D` ground circle using `scenes/combat/attack_indicator.gdshader` (`shape_mode = 4`, matching `goo_glob.tscn`'s `LandingMarker` visuals and `ground_overlay.gdshaderinc`), waits `delay` seconds, scales to `HitRadius`, fills `fill_progress` `0 → 1` over `duration`, and returns to `ScenePool` when complete.

**Falling Fire Visual for Hellfire Rain (`MeteorStrikeVisual`):**
`FallingStrikeDelivery.CanShow` accepts only `IFallingStrikeVisual` (today implemented only by `EarthSpellVisual`). Wrap `FallingMeteorVisual` (`scenes/magic/fire/FallingMeteorVisual.cs`) in a dedicated `IFallingStrikeVisual` adapter (leaving `lava_eruption.tscn` untouched):
- `+ scenes/magic/fire/MeteorStrikeVisual.cs` (`[GlobalClass] public partial class MeteorStrikeVisual : Node3D, IFallingStrikeVisual`):
  - `[Export] public FallingMeteorVisual Meteor { get; set; }`
  - `public bool CanFall => Meteor?.Timeline != null && Meteor.Fall != null;`
  - `public double Drop(Node parent, Vector3 floor, in FallingStrike strike)`: places node at `floor`, scales cosmetic debris smaller (`0.6×`), sets `Meteor.Timeline.StartDelay = strike.Delay`, adds under `parent` (`SpellEffectGroup`), and returns `strike.Delay + Meteor.Fall.FlightTime`.
  - **Lifetime & `LandingImpact` invariant:** Assign `Meteor.VisualRoot = this` (the root `MeteorStrikeVisual` `Node3D`) so `FallingMeteorVisual.Spawn` (`VisualRoot.GetParent()`) spawns `LandingImpact` as a **sibling under `SpellEffectGroup`** rather than a child of `MeteorStrikeVisual`. Keep `VisualEffectTimeline.FreeOnCompletion = true` (`Duration = FlightTime + FadeAfterImpact`, `~0.85 s`) so `MeteorStrikeVisual` frees itself cleanly once faded while the sibling `fireball_impact.tscn` finishes and returns to `ScenePool` independently before `SpellEffectGroup` frees itself.
- `+ scenes/magic/fire/meteor_strike.tscn`: composes `MeteorStrikeVisual` + `FallingMeteorVisual` (with `LandingImpact = res://scenes/magic/fireball/fireball_impact.tscn`, **not** a child node of the scene) + `VisualEffectTimeline` (`FreeOnCompletion = true`) + `FallingBodyMotion` (`FlightTime = 0.26 s`).

**Three Summoned Monster Scenes** (mirroring `imp_summoned.tscn` and `snake_summoned.tscn`: `RewardsEnabled = false`, `Xp = 0`, auto-freed with summoner):
- `+ scenes/enemies/skeleton/skeleton_summoned.tscn` + `skeleton_summoned_definition.tres` (inherits `skeleton_minion.tscn`; for `Skeleton Mage` Raise Minion).
- `+ scenes/enemies/bat/bat_summoned.tscn` + `bat_summoned_definition.tres` (inherits `giant_bat.tscn`; for `Vampire Overlord` Call Bats).
- `+ scenes/enemies/slime/acid_blob_summoned.tscn` + `acid_blob_summoned_definition.tres` (inherits `acid_blob.tscn`; for `Gelatinous Cube` Divide).

**Slice 3 Spell & Boss Action Contracts** *(every new move ships with working visuals in Slice 3)*:
- **Skeleton Mage (`scenes/enemies/skeleton/skeleton_mage_combat.tres`):** Replace Fireball, Heal, Regen, and Rage with:
  - **Bone Bolt:** `MonsterAttackAction` (`IsRanged = true`, `DamageElement.None`, physical bone projectile).
  - **Raise Minion:** `MonsterSpellAction` using `SummonSpell` spawning 1–2 `skeleton_summoned.tscn`.
  - **Enfeeble:** `MonsterSpellAction` (`HostileTargetSelector`) using `SpellDefinition` + **`ApplySpellEffect`** (matching `medusa_gaze_spell.tres` so no damage scale is required, avoiding `TargetedSpellDefinition`'s `DamageScaleByLevel > 0` check) applying the canonical `Weakened` `StatChange` (`Modifiers = [StatModifier(StatType.Strength, ModifierOp.Flat, -4), StatModifier(StatType.Speed, ModifierOp.Percent, -0.15)]`, `Seconds = 6.0`, `Look = res://scenes/buffs/conditions/weakened.tres`) so `weakened.tres` means the exact same effect everywhere.
- **Forsaken Warden — Falling Rock (`scenes/enemies/forsaken_warden/forsaken_warden_combat.tres`):** Replace P2 `Tremor` with `MonsterSpellAction` (`TargetedSpellDefinition`, `Radius = 16.0 m`, `TargetsByLevel = [1]`, `HitRadius = 2.2 m`, `FallingStrikeDelivery` with `LeadTime = 0.9 s`, `GroundAtCastOrigin = true`, `LandingMarkerScene = strike_landing_marker.tscn`, `StaggerEffect`, `rockfall.tscn` visual).
- **Minotaur (`scenes/enemies/minotaur/minotaur_combat.tres`):** Keep existing `charge` and P2 `frenzy_charge` as **separate** actions (preserving their distinct durations `2.2 s / 1.8 s`, turn rates `90 / 140`, wall staggers `1.8 s / 1.4 s`, ranges `5–14 m / 4–16 m`, and weights `0.8 / 1.4` without letting `CooldownByPhase` alter Punch/Smash); add P2 **Bellow** (`MonsterSpellAction` with `SelfTargetSelector` + `HealthPhaseCondition(MinimumPhase = 1)` using `ApplySpellEffect` granting `Rage` + `Haste` `StatChange` buffs).
- **Gelatinous Cube (`scenes/enemies/gelatinous_cube/gelatinous_cube_combat.tres`):** Keep `goo lob` and P2 `frenzied goo lob` **separate** (so profile-wide `CooldownByPhase` does not speed up `Engulf` or `Divide`); add P2 **Divide** (`MonsterSpellAction` with `HealthPhaseCondition(MinimumPhase = 1)` + `SummonSpell` spawning 2 `acid_blob_summoned.tscn`).
- **Stone Golem — Seismic Slam + Stone Skin (`scenes/enemies/golem/stone_golem_combat.tres`):**
  - **Seismic Slam (`MonsterAttackAction`):** Close/mid-range radial melee slam (`MeleeVolume.Radial`, `Reach = 5.5 m`, uses `stone_golem.glb`'s `Melee_2H_Slam` clip, `StaggerEffect` + `BreaksGuard`).
  - **Stone Skin (`MonsterSpellAction`):** `SelfTargetSelector` (`MinimumRange = 0`, `TargetDistanceCondition(MinimumDistance = 4.8)`) casting `StatChange` (+Armor with `scenes/buffs/conditions/stone_skin.tres`) when kited outside melee reach. Unique to Stone Golem (`Orc Shaman` keeps its existing `Haste` buff).
- **Vampire Overlord — Vampire Kit (`scenes/enemies/vampire_overlord/`):** Drop Fireball & Flash Freeze:
  - **Blood Lance:** Physical `MonsterSpellAction` projectile (`DamageElement.None` + `HealthEffect(HealsAttacker=true, HitShare=0.5)`), using a crimson-tinted lance projectile scene.
  - **Call Bats:** `SummonSpell` spawning 2–3 `bat_summoned.tscn`.
  - **P2 Swooping Bite:** Keeps `TravelDistance = 4.85`, adds `HealthEffect(HealsAttacker=true, HitShare=0.5)`, remains telegraphed.
  - **P2 Mist Step:** `MonsterBlinkAction` in `vampire_overlord_smoke.tscn`.
- **Horned Demon — P2 Hellfire Rain (`scenes/enemies/demon/demon_combat.tres`):** `MonsterSpellAction` (`TargetedSpellDefinition`, `FallingStrikeDelivery` with `LeadTime = 0.9 s`, `GroundAtCastOrigin = false`, `LandingMarkerScene = strike_landing_marker.tscn`, `VisualScene = meteor_strike.tscn`, `Ground = StandingGroundProfile` leaving Burning Ground under every strike landing spot).

### 2.5 Call-Stack Trees

**A. 2H 3rd-Step Combo Finisher vs. Guard / Riposte**
```text
Step 1 & Step 2 (guardSafe == true)
 └─ GuardComponent.TryEvaluate(contact)
     ├─ ParryWindowOpen (0..0.21 s) => DamageOutcome.Parried (resets combo)
     └─ Else => DamageOutcome.Blocked (combo continues) -> EnemyDefenseController rolls RiposteChance
         ├─ Riposte won => EnemyDefenseController.Counter strikes at ~0.3 s (hero 20 poise withstands 15 poise;
         │                 step 3 lands later on the recovering monster with its guard down)
         └─ Riposte not rolled (guard stays up) => Step 3 (BreaksGuard == true) triggers GuardComponent.BreakGuard
```

**B. Scoped `SuppressWarning` & Per-Strike `LandingMarkerScene`**
```text
Melee / Monster Attacks (AttackController.StartAttack)
 └─ IsPlainSwing(def): !IsRanged && (!Travels || SuppressWarning) && ThreatTier == Normal && Volume != Radial
     ├─ true  (fast beast lunge with SuppressWarning, or plain swing) => warning omitted (unless WarnsPlainSwings)
     └─ false (Heavy/Unblockable, Cube Engulf, Black Ant/Minotaur Charge, Vampire Swoop, spells, ranged) => indicator active

Falling Strike Spells (TargetedSpell + FallingStrikeDelivery.Release)
 └─ MarksLandingSpots == true => TargetedSpell.Warning suppresses caster circle
     └─ For each strike at position => drop delayed by LeadTime; ScenePool.Spawn(StrikeLandingMarker) fills HitRadius ring over LeadTime + FlightTime
```

**C. Unified Life-Drain (`HealthEffect`)**
```text
HurtBoxComponent.ResolveDamage(contact)
 ├─ Resolves Guard/Dodge/Parry, Armor, Resistance, Ward -> finalDamage
 └─ [invariant] !isDefended && !lethal => ApplyEffects(..., finalDamage)
     └─ Effect.ApplyDosed(..., context with Dealt = finalDamage)
         └─ HealthEffect [HealsAttacker = true, HitShare = 0.5]
             ├─ DoseElement => None (dose = 1.0; no double mitigation)
             └─ context.Origin is IBuffTarget attacker => attacker.Health.Heal(Dealt * HitShare)
```

---

## 3. Roster, Tactics & Monster Spell Summary (By Realm)

| Realm | Monster | Changes | Counterplay Focus |
| :--- | :--- | :--- | :--- |
| **Garrison** *(d1–5)* | **Skeleton Warrior** | Remove `DodgeComponent`; keep `Guard` + riposte. | Pure early **Guard** lesson (`K` Heavy Attack, 2H step-3 finisher, flank). |
| | **Skeleton Crossbowman** | Aimed shot wind-up (`Duration = 1.8 s`, `HitWindowStart = 1.1 s`, `ProjectileAimLockDuration = 0.6 s`, `Poise = 20`) using existing ranged aim-line warning. | Read aim lock & sidestep or break LOS. |
| | **Skeleton Mage** | Drop Fireball, Heal, Regen, Rage → **Bone Bolt** (phys), **Raise Minion** (`skeleton_summoned`), **Enfeeble** (`ApplySpellEffect`, `weakened.tres`). | Priority caster; removes Depth-2 Fireball. |
| | **Ghoul** | Rising Claw applies `ActorState.Stunned` (`1.0 s`, `paralyzed.tres` look). | Out-space with spear or punish before it closes. |
| | **Zombie Walker** | `DeathEffect = rot_cloud.tscn` (`Height = 0`). | Step back on kill; spear/ranged/spells ignore cloud. |
| | **Plague Rat / Spiderling / Giant Spider** | Replace `rush`/`Pounce` dashes with `Travels` lunges (`SuppressWarning = true`). | Fluid single-move beast pressure. |
| | **Forsaken Warden** *(Boss)* | Keep Slash, Overhead, `Guard`; replace P2 `Tremor` with **Falling Rock** (`Radius = 16 m`, `LeadTime = 0.9 s`, `StrikeLandingMarker`, `rockfall.tscn`). | Anti-kiting rock drop with landing rings; unique to Warden. |
| **Prison** *(d6–10)* | **Orc Warrior** | Add **Bloodlust** (`Rage` self-buff below 35% HP). | Burst finish once wounded; Orc warband identity. |
| | **Orc Spearman** | Add `DodgeComponent` (`0.40` via `orc_spearman_defense.tres`); keep `thrust.tres` (`3.2 m`) untouched. | Early **Dodge** skirmisher (fast 1H/Dagger, Seeker bolt, spells). |
| | **Orc Shaman** | Keep Earth volley + **Haste** ally buff (no duplicate Stone Skin). | Priority speed-buffer. |
| | **Giant Bat** | Replace `Swoop` dash with flying `Travels` lunge (`SuppressWarning = true`). | Aerial swarmer (`FLYER`). |
| | **Mimic** | Tongue lash applies negative `PushEffect` (−2 m pull). | Shield/dash reaction. |
| | **The Minotaur** *(Boss)* | Keep separate `charge` + P2 `frenzy_charge`; add P2 **Bellow** (`Rage` + `Haste`); tune resistances (`Water +35% · Fire −35%`). | Telegraphed charge bait + Prison resistance step. |
| **Sewer** *(d11–15)* | **Sewer Rat / Giant Rat / Snake** | Replace `rush`/`Lunge` dashes with `Travels` lunges (`SuppressWarning = true`). | Faster Sewer pack pressure. |
| | **Acid Blob / Spitting Slime** | Slam adds **Corrode** (`corroded.tres`, `StatType.Armor −30%`, 6 s); keep poison pool & spatter. | Rewards **3.9 m Spear** out-spacing, crossbows, Air spells. |
| | **Gelatinous Cube** *(Boss)* | Cap Water `+75% → +50%` (Air `−50%`, Earth `+25%`); keep separate lobs & telegraphed `Engulf`; P2 **Divide** (`acid_blob_summoned`). | Spatial hazard exam without locking Water mages. |
| **Mines** *(d16–20)* | **Soldier Ant / Black Ant** | Differentiate: `Soldier Ant` drops Charge (fast swarmer bite); `Black Ant` keeps **telegraphed** `Charge` (`SuppressWarning = false`). | Swarmers vs. armored telegraphed charger. |
| | **Kobold** | Add `DodgeComponent` (`0.45` via `kobold_defense.tres`). | Nimble packmates guarding Foreman/Shaman. |
| | **Kobold Foreman** | Fix `kobold_foreman_guard.tres` `MovementSpeedMultiplier = 0.0`. | Stationary shielded brute (`3.5 Arm`) for Heavy/combo breaks. |
| | **Rattlesnake** | Replace `Lunge` dash with `Travels` weakening bite (`SuppressWarning = true`). | Fast ambusher. |
| | **Troll** | Add **Regenerate** (`HitWindowStart = 1.8 s` cast wind-up applying 5 s `HealthOverTime`). | Poise break (Troll poise 40) or push interrupts wind-up. |
| | **The Stone Golem** *(Boss)* | Cap Earth `+75% → +50%` (Fire `+25%`, Water `−50%`); replace `rockfall` with **Seismic Slam** + **Stone Skin** (`TargetDistanceCondition >= 4.8 m`); keep `Revive` (no Guard). | Unique Stone Skin vs. passive kiting + heavy slam. |
| **Cathedral** *(d21–23)* | **Cultist Zealot** | Add `DodgeComponent` (`0.35` via `cultist_zealot_defense.tres`). | Agile zealot beside shielded `Cultist Bulwark` (`Cultist Arcanist` casts). |
| | **Medusa / Snake** | Give `scenes/enemies/snake/snake_summoned_combat.tres` 35% venom. | Rewards clearing adds while avoiding Gaze. |
| | **Gargoyle** | Add `DodgeComponent` (`0.35` via `gargoyle_defense.tres`); stay grounded (`EnemyDefenseController` skips dormant `gargoyle_statue`). | Agile stone fighter (flight deferred). |
| | **Wraith** | Migrate `DrainComponent` → `HealthEffect(HealsAttacker=true, HitShare=0.5)`. | Flying drain threat starved by blocking/dodging. |
| | **Werewolf** | Convert `Pounce` to untelegraphed `Travels` claw (`SuppressWarning = true`); keep `Rending Smash` telegraphed (Heavy melee). | Fast pounce vs. readable smash. |
| | **Vampire Overlord** *(Boss)* | Drop Fireball & Flash Freeze → **Blood Lance** (phys projectile + 50% drain), **Call Bats** (`bat_summoned`), P2 draining **Swooping Bite**, **Mist Step** blink. Keep Fire `−50%`, Earth/Air/Water `+25%`. | Lore-fit vampire kit; removes hero-spell duplicates. |
| **Sanctum** *(d24–25)* | **Imp** | Keep grounded + `Blink` & claw (flight deferred). | Blinking swarmer. |
| | **Succubus** | Migrate `DrainComponent` → `HealthEffect(HealsAttacker=true, HitShare=0.5)`; add `DodgeComponent` (`0.45` via `succubus_defense.tres`). | Nimble draining duelist. |
| | **Horned Demon** *(Final Boss)* | Keep Fire `+100%`, Water `−50%`, Burning Cleave, `Call Imps`; add P2 **Hellfire Rain** (`StrikeLandingMarker`, `LeadTime = 0.9 s`, `GroundAtCastOrigin = false`, `meteor_strike.tscn`, Burning Ground). | Final boss arena denial. |

---

## 4. Legacy Monster & Trap VFX Disposition

| Legacy Asset | Hero Spell Usage (Verified) | Monster / Trap Usage After Slice 3 | Slice 4 Disposition |
| :--- | :--- | :--- | :--- |
| `scenes/magic/fireball/fireball_visual.tscn` | **Used by hero** (`scenes/magic/fire/fireball_projectile.tscn` inherits it) | `wall_launcher_gargoyle.tscn`, `wall_spout_gargoyle.tscn` | **KEEP** (hero dependency). Optionally migrate traps later; **never delete**. |
| `scenes/magic/air/lightning_arc.tscn` | **Used by hero** (`chain_lightning_arc.tscn` & `chain_lightning_spell.tscn`) | `kobold_shaman_chain_lightning_spell.tscn` | **KEEP** (hero dependency). |
| `scenes/magic/earth/rockfall.tscn` | None | `forsaken_warden` Falling Rock (moved from Stone Golem in Slice 3) | **KEEP** until replaced with a bespoke ceiling-collapse visual. |
| `scenes/magic/water/frost_nova.tscn` | Rebuilt hero *Flash Freeze* | `evil_sorceress_frost_nova_spell.tscn` | **KEEP** (Level-1 clamped rebuilt visual). |
| `scenes/magic/water/ice_lance.tscn` | None | `evil_sorceress_ice_lance_spell.tscn` | Replace with lean projectile on new Water shaders, then **delete**. |
| `scenes/magic/air/lightning_ball.tscn` | None | `cultist_lightning_orb_spell.tscn` | Rebuild on new Air lightning shaders, then **delete**. |
| `scenes/magic/arcane/possession_wave.gdshader` | None | `vigil_eye_flare.tscn`, `acid_spatter.tscn` | Move shader to `scenes/effects/shaders/radial_wave.gdshader`, update the 2 refs, **delete `scenes/magic/arcane/`**. |

---

## 5. Balance Model Limits, Saves & Verification

- **What `scripts/balance/` models vs. doesn't:**
  - `model.py` and `simulate.py` **do** price monster HP, armor, DPS, threat levels, pack parity, and class parity across depths (`derive --only monsters`, `audit --only monsters`, `parity`). Update `content.py` if needed so `HealthEffect(HealsAttacker=true)` and new boss/caster moves are priced cleanly.
  - `model.py` **does not** model monster `Dodge`, polearm `Reach`, or 2H 3rd-hit combo guard-break/riposte interplay. Do **not** rely on `parity`/`audit` alone for Slices 1–2 — verify dodge evasion share, spear spacing, and 3-hit combo guard/riposte behavior directly in **combat-harness GdUnit4 tests** and playtesting.
- **Saves:** Bump `SaveGame.CurrentVersion` in Slices 2 and 3 when re-derived monster definitions or encounter threat budgets change.
- **Affected & new GdUnit4 tests (`tests/`):**
  - Update: `AttackIndicatorReuseTest.cs` (verify `IsPlainSwing` + `SuppressWarning = true` omits warnings on fast animal lunges while keeping Heavy/Unblockable, `Black Ant` Charge, `Cube` Engulf, `Vampire` Swoop, and `WarnsPlainSwings` intact), `SuccubusTest.cs` and `WraithTest.cs` (`HealthEffect` drain heals on unblocked hits and heals `0` when defended).
  - Add:
    - 2H 3-step combo tests covering both: (a) **guarded hold (`RiposteEnabled = false`) -> step 3 returns `DamageOutcome.GuardBroken`** and (b) **normal riposte (`RiposteEnabled = true`) -> riposte lands (`~0.3 s`, 15 vs. 20 poise) without breaking the combo, and step 3 lands unblocked on the recovering monster with its guard down**.
    - `3.9 m` player spear landing outside `3.1 m` swings (without changing `Orc Spearman` `3.2 m`) **and** `EnemyDefenseController` reacting to the spear's wind-up at `~4.5 m` centre-to-centre across **both** observation and execution checks.
    - Dormant `gargoyle_statue.tscn` not dodging/guarding before awakening, then dodging normally once awake.
    - `TargetDistanceCondition` gating Stone Golem `Stone Skin` to `>= 4.8 m`.
    - `StrikeLandingMarker` spawning at strike points for `LeadTime + FlightTime` while `TargetedSpell.Warning` suppresses the caster-centred circle; `GroundAtCastOrigin = false` placing standing ground under each strike.
    - `Zombie Walker` spawning `rot_cloud.tscn` on death; `Troll` Regenerate wind-up (`HitWindowStart = 1.8 s`) interrupted by poise break/push; `Skeleton Crossbowman` sidestepping `0.6 s` aim lock; `Forsaken Warden` Falling Rock; `Stone Golem` Seismic Slam + Stone Skin; `Vampire Overlord` Blood Lance drain; `Horned Demon` Hellfire Rain leaving Burning Ground.

---

## 6. Affected File Tree & Slices

```text
~ scenes/attacks/AttackComboStep.cs                                     # +BreaksGuard
~ scenes/attacks/combos/{axe_2h,blunt_2h,sword_2h,spear_2h}.tres        # finisher BreaksGuard = true
~ scenes/attacks/AttackDefinition.cs                                    # +SuppressWarning
~ scenes/attacks/AttackController.cs                                    # IsPlainSwing(!Travels || SuppressWarning); aim-assist reach
~ scenes/player/PlayerAttackController.cs                               # propagate step.BreaksGuard to AttackDefinition
~ scenes/enemies/EnemyDefenseController.cs                            # dormancy guard; EffectiveMeleeThreatRange in both checks
+ scenes/attacks/melee_profiles/player_spear_thrust.tres                # Reach = 3.9 (leaves thrust.tres 3.2 for Orc Spearman)
+ scenes/attacks/melee_profiles/polearm_chop.tres                       # Reach = 3.6 (Halberd/Scythe)
~ scenes/items/weapons/polearm/{spear_steel*,trident_storm*,halberd_steel,scythe_iron}.tres
~ scenes/buffs/Effect.cs                                                # +Dealt on EffectContext
~ scenes/buffs/HealthEffect.cs                                          # +HealsAttacker, +HitShare, Describe()
~ scenes/components/HurtBoxComponent.cs                                 # pass finalDamage into ApplyEffects
- scenes/components/DrainComponent.cs                                   # retired into HealthEffect
+ scenes/buffs/conditions/corroded.tres                                 # Acid Blob / Spitting Slime armor-corrosion look

~ scenes/magic/shared/TargetedSpell.cs                                  # skip caster circle when Delivery.MarksLandingSpots
~ scenes/magic/shared/deliveries/{TargetedDelivery,FallingStrikeDelivery}.cs  # +MarksLandingSpots, +LandingMarkerScene, +LeadTime, +GroundAtCastOrigin
+ scenes/combat/{StrikeLandingMarker.cs,strike_landing_marker.tscn}     # pooled per-strike landing ring (attack_indicator shader)
+ scenes/magic/fire/{MeteorStrikeVisual.cs,meteor_strike.tscn}          # IFallingStrikeVisual adapter for Horned Demon Hellfire Rain

+ scenes/enemies/actions/TargetDistanceCondition.cs                     # self-cast target distance check (Stone Golem Stone Skin)
+ scenes/enemies/undead/rot_cloud.tscn                                  # standalone Zombie death gas field (1.6 m, 5 s)
+ scenes/enemies/skeleton/{skeleton_summoned.tscn,skeleton_summoned_definition.tres}
+ scenes/enemies/bat/{bat_summoned.tscn,bat_summoned_definition.tres}
+ scenes/enemies/slime/{acid_blob_summoned.tscn,acid_blob_summoned_definition.tres}
+ scenes/enemies/{orc/orc_spearman_defense,kobold/kobold_defense,cultist/cultist_zealot_defense,gargoyle/gargoyle_defense,succubus/succubus_defense}.tres
~ scenes/enemies/kobold/kobold_foreman_guard.tres                       # MovementSpeedMultiplier = 0.0
~ scenes/enemies/skeleton/{skeleton_warrior.tscn,skeleton_crossbow_combat.tres,skeleton_mage_combat.tres}
~ scenes/enemies/orc/{orc_spearman.tscn,orc_spearman_combat.tres,orc_warrior_combat.tres}
~ scenes/enemies/kobold/{kobold.tscn,kobold_combat.tres}
~ scenes/enemies/cultist/{cultist_zealot.tscn,cultist_zealot_combat.tres}
~ scenes/enemies/gargoyle/{gargoyle.tscn,gargoyle_combat.tres}
~ scenes/enemies/succubus/{succubus.tscn,succubus_combat.tres}
~ scenes/enemies/undead/{wraith.tscn,wraith_combat.tres,zombie_walker.tscn,ghoul_combat.tres}
~ scenes/enemies/mimic/chest_mimic_combat.tres
~ scenes/enemies/snake/{snake_summoned_combat.tres,snake_summoned_definition.tres}
~ scenes/enemies/{rat,spider,snake,bat,werewolf}/*_combat.tres          # single-move Travels lunges (SuppressWarning = true)
~ scenes/enemies/{ant,slime,troll,golem,minotaur,gelatinous_cube,forsaken_warden,vampire_overlord,demon}/*
~ scripts/saves/SaveGame.cs                                             # bump CurrentVersion on Slices 2 & 3
~ scripts/balance/{content,params}.py
~ docs/{combat-system,weapon-attack-system,development-roadmap,monster-catalog/README}.md
~ docs/specs/{combat-effects-review,monster-review}.md
~ tests/{AttackIndicatorReuseTest,SuccubusTest,WraithTest}.cs
```

### Delivery Slices (Independently Verifiable)
1. **Slice 1 — Weapon Tuning & Core C# Seams:** `AttackComboStep.BreaksGuard` on 2H finishers, `player_spear_thrust.tres` (`3.9 m`) + `polearm_chop.tres` (`3.6 m`) + aim-assist reach fix (leaving `thrust.tres` at `3.2 m` for `Orc Spearman`), `EnemyDefenseController` spear threat-distance scaling (both checks) & dormant ambush early-return, `AttackDefinition.SuppressWarning` in `IsPlainSwing`, `TargetDistanceCondition.cs`, `StrikeLandingMarker` + `FallingStrikeDelivery` (`LandingMarkerScene`, `LeadTime`, `GroundAtCastOrigin`), `MeteorStrikeVisual.cs`, unified `HealthEffect` life-drain + `Describe()` fix + delete `DrainComponent`, `kobold_foreman_guard.tres` `0.0` speed fix, and update `docs/combat-system.md` + `docs/weapon-attack-system.md`.
   - *Verify:* `ExportRelease` + `Debug` builds; `SuccubusTest`, `WraithTest`, `AttackIndicatorReuseTest`, plus new harness tests for 2H 3-step combo (`GuardBroken` with `RiposteEnabled=false` and riposte survival + guard-down finisher with `RiposteEnabled=true`), `3.9 m` spear vs. `3.2 m` Orc Spearman, `EnemyDefenseController` reacting to `3.9 m` pokes at `~4.5 m`, dormant `gargoyle_statue` not dodging, `TargetDistanceCondition`, and `StrikeLandingMarker` + `LeadTime`.
2. **Slice 2 — Monster Tactical Variety:** Rig-verified `DodgeComponent` + `*_defense.tres` additions (`Orc Spearman`, `Kobold`, `Cultist Zealot`, `Gargoyle`, `Succubus`), remove `Skeleton Warrior` dodge, `Skeleton Crossbowman` aimed shot wind-up, single-move beast lunges (`SuppressWarning = true`), `Soldier Ant` vs. `Black Ant` split (`Black Ant` keeps telegraphed `Charge`), `Zombie` `rot_cloud.tscn` with its own gas look, `Ghoul` stun (`paralyzed.tres`), `Orc Warrior` Bloodlust, `Troll` `HitWindowStart = 1.8 s` Regenerate, `Slime` Corrode (`corroded.tres`), `Mimic` pull, `Medusa` `snake_summoned` venom, `±50%` non-final resistance cap; bump `SaveGame.CurrentVersion`; update `docs/specs/combat-effects-review.md`, `docs/specs/monster-review.md`, and `docs/development-roadmap.md`.
   - *Verify:* `dotnet build`; `MonsterSceneValidator` + combat-harness tests (dodger evasion rates across all 5 rigs, Crossbowman aim-lock sidestep, Zombie `rot_cloud.tscn`, Troll poise/push wind-up interrupt, untelegraphed beast lunges hitting cleanly); `simulate.py derive --only monsters` + `audit`.
3. **Slice 3 — Monster Spells, Summons & Gatekeeper Kits:** `skeleton_summoned` / `bat_summoned` / `acid_blob_summoned` scenes + `meteor_strike.tscn` + working visuals for all new casts: `Skeleton Mage` (Bone Bolt / Raise Minion / `ApplySpellEffect` Enfeeble), `Forsaken Warden` (Falling Rock at `16 m` using `LeadTime = 0.9 s` + `StrikeLandingMarker` + `rockfall.tscn`), `Minotaur` (separate `charge` + `frenzy_charge`, P2 `Bellow`, `Water +35% / Fire −35%`), `Gelatinous Cube` (`Divide` + separate lobs + telegraphed `Engulf`), `Stone Golem` (`Seismic Slam` + `TargetDistanceCondition`-gated `Stone Skin`), `Vampire Overlord` (`Blood Lance` + `Call Bats` + draining `Swooping Bite` + `Mist Step`), `Horned Demon` (P2 `Hellfire Rain` with `LeadTime = 0.9 s` + `GroundAtCastOrigin = false` + `StrikeLandingMarker` + `meteor_strike.tscn` + Burning Ground); bump `SaveGame.CurrentVersion`; update `docs/monster-catalog/README.md` and `docs/specs/monster-review.md`.
   - *Verify:* `dotnet build`; boss/caster harness tests (Warden Falling Rock landing ring, Golem Slam + `>= 4.8 m` Stone Skin, Vampire Blood Lance drain, Demon Hellfire Rain per-strike Burning Ground); `simulate.py derive --only monsters` + `audit` + `parity`.
4. **Slice 4 — Monster-Only Legacy VFX Cleanup:** Replace `ice_lance.tscn` and `lightning_ball.tscn`, relocate `possession_wave.gdshader` → `scenes/effects/shaders/radial_wave.gdshader`, delete `scenes/magic/arcane/` and only those monster-only legacy scenes (keeping `fireball_visual.tscn`, `lightning_arc.tscn`, `frost_nova.tscn`, and `rockfall.tscn`).
   - *Verify:* `SpellVisualContractTest`, headless `godot-mcp` import/UID validation, and zero broken `res://` reference check.

---

## 7. Deferred to Roadmap

The following items are intentionally out of scope for this plan and will be recorded in [development-roadmap.md](../development-roadmap.md) under *Combat design to revisit* in Slice 2:
- **Gargoyle & Imp flight** (`Navigation.Layer = 1`, `Gravity = 0`), waiting on flight/hover animations for both rigs and grounded handling of `gargoyle_statue.tscn`.
- **Dungeon encounter population & pack diversity pass** ([realm-monster-roster-plan.md](realm-monster-roster-plan.md)) to rebalance pack weights so dominant packs don't crowd out other realm monsters.
- **Hybrid physical/elemental crossbow bolts** (splitting special bolts between armor-checked physical damage and resistance-checked elemental damage).
- **Balance model coverage gaps** (modeling monster `Dodge`, polearm `Reach`, and 2H combo-finisher guard/riposte pressure in `scripts/balance/model.py`).
