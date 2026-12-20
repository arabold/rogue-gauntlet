# Plan: 4-Spell Core, VFX Integration & Crystal Rarity

**Status:** Implemented (2026-12-20; follows [elemental-spell-rework-plan.md](elemental-spell-rework-plan.md)). Integrates the `codex/spell-art-direction` visual and motion rework, trims the active player spell pool from 15 crystals to **4 core elemental spells** (*Fireball*, *Chain Lightning*, *Flash Freeze*, *Tremor*) with tier-escalating crowd control and standing ground, removes dormant player-only spell classes and orphaned scenes while preserving extra monster spells and shared shaders, drops hidden spell names on crystals (keeping hidden curses), adds **Normal / Magic / Rare crystal rarity** backed by `LootSupplyProbe` crystal supply, and routes halved crystal loot weights into Gold.

---

## 1. Design Goals & Settled Calls

1. **Tight, unmistakable 4-spell player roster:** With one crystal per wand/staff and universal primary magic missiles, 4 high-contrast elemental spells beat 15 overlapping ones—easier to read in play, easier to balance, and realistic to polish visually across Tiers 1–5.
2. **Integrate `codex/spell-art-direction` visuals and timing:** The visual rework branch (`553bada4e..codex/spell-art-direction`) rebuilt all four base spells with dedicated hero scenes, burning ground animation/flames, forked chain lightning with scorch/residue aftermath, fractured-ice Flash Freeze with long linger shards (`FrozenEffect.cs`), rolling stone Tremor wave + visual body-throw jolt (`35d6f2098`), `.agents/skills/game-vfx/SKILL.md`, and spell recording shots.
3. **Long, readable durations & distinct, zero-overlap T1–T5 scaling:** Long visual and status durations are intentional so reworked VFX can be enjoyed and crowd control reads clearly. Each element keeps a distinct identity with zero overlap:
   - *Fireball* (Fire · Tempo, damage-first) scales up to **3 bolts (`1 → 2 → 3`)** where the 2nd and 3rd side bolts deal **50% damage** (`FanDelivery.SecondaryShotDamageScale = 0.5`), keeps its authored projectile visual size constant across T1–T5 (no `LevelVisualScales` ballooning), grows burn duration + damage, and grows each `burning_ground` patch only modestly (`2.4 → 2.8 m`, `MaxPerCast = 3`) since extra bolts already cover more floor.
   - *Chain Lightning* (Air · Tempo, damage-first) stays as designed—scaling chain hops, damage, and light stagger poise across tiers, answering flyers and relaying through the caster on lone targets.
   - *Flash Freeze* (Water · Control, control-first) keeps a **constant `10 m` area reach** across T1–T5 and a **`15–30%` damage band (`damage_range = (0.15, 0.30)`)**, filling the full `50%` Control cap at every tier (never watered down at T1) so even a Tier-1 cast defends a low-armor Mage against packs comparably to a melee cleave while creating space to kill with magic missiles. Long readable lockdown (`~3–4.5 s+` at high tiers, grown upward past target ladders by `derive`) + `Vulnerable` (`4 s`) are the primary payoff: T1 chills (`Slowed`) + leaves `frost_ground`; T2–T5 unlock and lengthen hard **Freeze (`Stunned`)**.
   - *Tremor* (Earth · Control, control-first) keeps a **constant `10 m` area reach** across T1–T5 and the same **`15–30%` damage band (`damage_range = (0.15, 0.30)`)**, spending its full `50%` Control cap on strong escalating **physical Push (`PushEffect`, grown upward by `derive` to fill the control budget)** + dungeon wall slams + visual body-throw jolt (`35d6f2098`) + `Vulnerable` (`4 s`) + **tier-gated Poise-Break Knockdown (`StaggerEffect`)** (T1 pushes + wall slams; T2–T5 push farther and add escalating poise break so high tiers stagger/knock down packs AND break Gatekeeper poise). *Why Poise-Break Knockdown instead of `Stunned` or `Confused`:* keeping `Stunned` exclusive to *Flash Freeze* avoids duplicating hard freeze across two Control spells, while `ConfusionComponent` (`ActorState.Confused`) is player-only today with no monster AI behavior or balance pricing.
4. **Park Arcane for now & delete dead player-only code cleanly:** Disabling *Arcane Ward*, *Life Drain*, and *Possession* plus deleting unreferenced player-only spell scripts and orphaned scenes avoids maintaining dead code paths (git retains history). Monster actions use `MonsterSpellAction` and share visual/delivery scenes under `scenes/magic/`—keep `scenes/magic/arcane/possession_wave.gdshader` (`vigil_eye_flare.tscn`, `acid_spatter.tscn`), `scenes/buffs/conditions/petrified.tres` (Medusa's gaze), `LingeringAreaField` (`goo_patch.tscn`, `slime_trail_patch.tscn`), and all monster-shared scenes intact.
5. **Element implies spell; rarity & curse drive chase drops:** Every Fire crystal casts *Fireball*, so element immediately tells the player what a crystal casts. Hidden curses stay active, and crystal drops gain **Normal / Magic / Rare** rarity stacked on top of wand/staff rarity.
6. **Settled calls from discussion & review:**
   - **Opt-in Spell Power scaling (`Effect.ScalesWithPower`):** Magic (`+15%`) and Rare (`+30%`) crystals scale spell damage (`Hit`) plus opt-in primary control entries (`StaggerEffect.Poise`, `PushEffect.Metres`, and `StateEffect.Seconds` on Freeze/Chill) instead of damage alone. `HealthOverTime` burn duration stays fixed (burn DPS already scales via `HitShare` of the scaled hit, avoiding quadratic double-scaling) and `Vulnerable` mark duration stays fixed. Passive elemental resistance on `MagicStaff` stays tier-based (`0 / 5 / 10 / 15 / 20%`).
   - **Option 2 drop odds + halved crystal weight → Gold:** Roll crystal rarity over `{Normal, Magic, Rare}` only (skipping `Poor` and `Superior`) via `QualityLadder`, halve `Group_crystals.Weight` across all 6 dungeon loot tables (`loot_crossbowman.tres` needs an explicit `0.5` from its default `1.0`), and add the freed weight directly to `Group_gold.Weight` so all non-gold drop odds remain unchanged.
   - **No `+1`/`+2` corner badge on crystals:** Keep `ItemSlotOverlay`'s corner label reserved for stack counts and `EquipableItem.BonusOverBase`; show crystal rarity via palette color (`Normal` / `Magic` / `Rare`) and detail the bonus in tooltips (`ItemDetailsView`).
   - **No Scroll of Enchantment on crystals / single-crystal staves only:** Keep enchanting on `EquipableItem` only, and keep two-crystal 2H staves deferred.

---

## 2. Reworked 4-Spell Roster, Standing Ground & Monster Isolation

### 2.1 Active Player Pool (4 Crystals, `scenes/items/loot/pools/crystals.tres`)

All four kept entries have no `Placement` gate, so every element drops from Realm 1.

| Element | Spell | Crystal (`scenes/items/crystals/`) | Core Behavior & T1 → T5 Escalation | Standing Ground & Visuals (`codex/spell-art-direction`) |
| --- | --- | --- | --- | --- |
| Fire | *Fireball* (Tempo) | `crystal_fireball.tres` | Aimed splash projectile (`1 → 3` bolts as `derive` allows; main bolt `100%`, 2nd/3rd side bolts `50%` damage, constant projectile visual size); higher `Hit` + longer `Burning` (`HealthOverTime`, `HitShare = 0.25`) per tier | `burning_ground.tscn` (`2.4 → 2.8 m` radius, `5 → 9 s`, `AppliesStatusOnly = true`, `InheritParentEffects = true`, `MaxPerCast = 3`, animated flames) |
| Air | *Chain Lightning* (Tempo) | `crystal_chain_lightning.tres` | Aimed multi-bounce arc (`RelaysThroughCaster = true`, flyer answer); more hops (`TargetsByLevel` `3 → ...`) + higher `Hit` + `StaggerEffect` (`ScalesWithPower = true`) per tier | Forked strikes + `lightning_residue` / `lightning_scorch` aftermath (cosmetic, no standing ground hazard) |
| Water | *Flash Freeze* (Control) | `crystal_frost_nova.tres` | Caster-centered burst (constant `10 m` radius across T1–T5, `damage_range = (0.15, 0.30)`) + `Vulnerable` (`4 s`) + Chill (`Slowed`) at T1–T5 + tier-gated hard **Freeze** (`Stunned`, `ScalesWithPower = true`: `0 s` at T1 chill-only, unlocking at T2 and growing upward inside Control's budget to long Diablo/PoE-style holds) | Reuse existing `scenes/magic/water/frost_ground.tscn` (`hail_frost.gdshader`, `toon_ice_ramp.tres`; `StandingGroundProfile`, `AppliesStatusOnly = true`, `GroundBorne = true`, `RadiusByLevel = 3.0..5.0 m`, `DurationByLevel = 5..9 s`, `InheritParentEffects = false`, `Effects = [StateEffect(Slowed, chilled.tres, ScalesWithPower = true)]`); fractured ice + long shards (`FrozenEffect.cs`) |
| Earth | *Tremor* (Control) | `crystal_tremor.tres` | Caster-centered wave (constant `10 m` radius across T1–T5, `GroundBorne = true`, skips flyers, triggers `35d6f2098` body-throw jolt, `damage_range = (0.15, 0.30)`) + `Vulnerable` (`4 s`) + escalating physical **Push** (`PushEffect`, `ScalesWithPower = true`, grown upward inside Control's budget + wall slams) + tier-gated heavy **Poise-Break Knockdown** (`StaggerEffect`, `ScalesWithPower = true`: `0` at T1 push-only, escalating T2 → T5) | `quaking_ground.tscn` (`RadiusByLevel = 3.0..5.0 m`, `DurationByLevel = 5..9 s`, `ContactDamageShare = 0.25`, `GroundBorne = true`, `InheritParentEffects = false`, `Effects = []` so rubble ticks deal damage without re-pushing or re-staggering every `0.5 s`); rolling stone wave + dust bank + crater |

### 2.2 Required Standing-Ground, Multi-Bolt & Tier-Gating Mechanics

1. **Profile-owned effects on `StandingGroundProfile` (`scenes/magic/shared/StandingGroundProfile.cs`):**
   - Add `[Export] public bool InheritParentEffects { get; set; } = true;` and `[Export] public Effect[] Effects { get; set; } = [];`, with `public Effect[] ResolveEffects(SpellContactDefinition parent) => InheritParentEffects ? (parent?.Effects ?? []) : (Effects ?? []);`.
   - Default `InheritParentEffects = true` preserves *Fireball*'s `burning_ground` (inherits `Burning` `HealthOverTime`).
   - Setting `InheritParentEffects = false` allows:
     - *Flash Freeze*'s `frost_ground` to carry only `[StateEffect(Slowed, chilled.tres, ScalesWithPower = true)]` instead of repeatedly re-freezing or applying `Vulnerable` ticks.
     - *Tremor*'s `quaking_ground` to leave `Effects = []`, so each `0.5 s` rubble tick deals damage without repeatedly pushing or staggering inside the crater.
   - Wire `ResolveEffects` into both `StandingGroundDelivery.ApplyStatusTicks` (`scenes/magic/shared/deliveries/StandingGroundDelivery.cs:188`) and `LingeringAreaField.Resolve` (`scenes/magic/shared/LingeringAreaField.cs:200`, using `Effects` from `Profile` when `_delivery is StandingGroundDelivery`). Validate `Effect.AreValid(Effects)` in `StandingGroundProfile.IsValidLevel`.
2. **Safe zero-amount tier gating via one shared `Effect.ActsAt(int level)` check:**
   - *Critical runtime trap (`scenes/player/ActiveBuff.cs:43-44`):* `LastingEffect.IsValidAmount` allows `0`, and `ActiveBuff.Initialize` treats `seconds <= 0` as `_isPermanent = true`! Without an explicit guard, setting `AmountByLevel = [0, ...]` on Tier-1 `Stunned` would **permanently** freeze a monster at Level 1.
   - Add **one single helper** on `Effect` (`scenes/buffs/Effect.cs`):
     ```csharp
     public bool ActsAt(int level) => AmountByLevel is not { Length: > 0 } || !Mathf.IsZeroApprox(AmountAt(level));
     ```
     (Handles positive durations/amounts, negative pulls, and non-laddered permanent holds with `AmountByLevel = []` and `Seconds = 0`, such as equipment stats and slime puddles.)
   - Call `ActsAt` consistently at all **5** sites:
     1. `Effect.TryApply` (`scenes/buffs/Effect.cs:87`) — return `false` when `!ActsAt(context.Level)`.
     2. `BuffController.ApplyBuff` (`scenes/player/BuffController.cs:118`) — reject when `!effect.ActsAt(context.Level)` (and reject `effect.AmountByLevel is { Length: > 0 } && effect.AmountFor(in context) <= 0f` if a zero dose arrives).
     3. `ContactPayload.Carry` (`scenes/buffs/ContactPayload.cs:21`) — skip `RidesHit` entries when `!effect.ActsAt(Level)`.
     4. `Effect.DescribeAll` (`scenes/buffs/Effect.cs:159`) — skip entries when `!effect.ActsAt(level)` so Level 1 tooltips omit `"Freezes for 0 s"` or `"Staggers: wears 0 poise a hit"`.
     5. `Effect.AnyUseful` (`scenes/buffs/Effect.cs:151`, adding `int level = 0`) — require `effect.ActsAt(level)` so a `0 s` T1 freeze is never counted as useful.
3. **Secondary-bolt damage scaling & constant Fireball size (`FanDelivery.cs` & `ProjectileDelivery.cs`):**
   - Add `[Export(PropertyHint.Range, "0.1,1,0.05")] public float SecondaryShotDamageScale { get; set; } = 1f;` on `FanDelivery` (`scenes/magic/shared/deliveries/FanDelivery.cs`). Forward `float damageScale = i == 0 ? 1f : SecondaryShotDamageScale` (or `shotIndex`) into `Shoot(...)` so the primary aimed bolt deals `100%` of `volley.Hit` and the 2nd/3rd side bolts deal `50%` (`SecondaryShotDamageScale = 0.5` on `fireball_combat.tres`, scaling both direct and splash damage for side bolts).
   - Add `[Export] public bool ScaleVisualByLevel { get; set; } = true;` (set to `false` on *Fireball*'s `ProjectileDelivery` in `fireball_combat.tres`) in `ProjectileDelivery` (`scenes/magic/shared/deliveries/ProjectileDelivery.cs:14,26,46`) so *Fireball* keeps its authored `codex/spell-art-direction` projectile visual size across T1–T5 instead of ballooning via `LevelVisualScales` (`0.9 → 1.95`).

### 2.3 Loot Drop Weight Tuning (`pool_crystals` → `pool_gold`)

- Across all 6 dungeon loot tables (`loot_enemy_common.tres`, `loot_enemy_elite.tres`, `loot_crossbowman.tres`, `loot_chest_common.tres`, `loot_chest_uncommon.tres`, `loot_chest_rare.tres`):
  - Halve `Group_crystals.Weight` (`loot_crossbowman.tres` currently omits `Weight` on `Group_crystals`, defaulting to `1.0`—set it explicitly to `0.5`).
  - Add the exact freed delta directly to `Group_gold.Weight` in each file so table weight totals—and every weapon, armor, potion, scroll, bolt, food, and jewelry drop chance—stay invariant.
  - Re-run `simulate.py supply --save` after trimming to update `weapon_supply.json` and the new `crystal_supply.json`.

### 2.4 Retired Player Spells, Rebound Weapons & Deleted Dormant Code/Scenes

- **Remove player spell & crystal `.tres` files (11 pairs):**
  - `scenes/magic/spells/`: `fire_wall.tres`, `meteor.tres`, `ice_lance.tres`, `hailstorm.tres`, `gust.tres`, `whirlwind.tres`, `rockfall.tres`, `petrify.tres`, `arcane_ward.tres`, `life_drain.tres`, `possession.tres`
  - `scenes/items/crystals/`: `crystal_fire_wall.tres`, `crystal_meteor.tres`, `crystal_ice_lance.tres`, `crystal_hailstorm.tres`, `crystal_gust.tres`, `crystal_whirlwind.tres`, `crystal_rockfall.tres`, `crystal_petrify.tres`, `crystal_arcane_ward.tres`, `crystal_life_drain.tres`, `crystal_possession.tres`
- **Rebind default crystals on the 8 affected weapons under `scenes/items/weapons/`:**
  - `staff/staff_archmage.tres` (`crystal_whirlwind` → `crystal_chain_lightning`)
  - `staff/staff_bone.tres` (`crystal_meteor` → `crystal_fireball`)
  - `staff/staff_horned.tres` (`crystal_meteor` → `crystal_fireball`)
  - `staff/staff_iron.tres` (`crystal_hailstorm` → `crystal_frost_nova`)
  - `staff/staff_emerald.tres` (`crystal_rockfall` → `crystal_tremor`)
  - `wand/wand_crooked.tres` (`crystal_gust` → `crystal_chain_lightning`)
  - `wand/wand_bone.tres` (`crystal_ice_lance` → `crystal_frost_nova`)
  - `wand/wand_bone_t5.tres` (`crystal_ice_lance` → `crystal_frost_nova`)
- **Remove ward save support (`PlayerSaveCodec.cs` & `SaveGame.cs`):**
  - Since `MagicGuardSpell` is deleted, remove ward capacity capture/restore/validation from `scripts/saves/PlayerSaveCodec.cs` (`:17-31`, `:40-41`, `:59`, `:73-84`, `:96-119`) and remove `WardSourceItemInstanceId` / `WardCapacity` from `scripts/saves/SaveGame.cs` (`:100, :105`, covered by the `SaveGame.CurrentVersion` bump).
- **Reference-driven orphan sweep under `scenes/magic/` (replace manual guesswork):**
  - After rewiring *Flash Freeze* to reuse `scenes/magic/water/frost_ground.tscn` (keeping `frost_ground.tscn` and `hail_frost.gdshader` reachable), trimming `crystals.tres`, rebinding the 8 weapons, deleting the 11 retired player spell/crystal `.tres` files, removing the `Strip` shape branch from `StandingGroundDelivery.cs` & `StandingGroundProfile.cs`, and removing `MagicGuardSpell` from `PlayerSaveCodec.cs`:
  - Run a graph reachability audit using **roots = every file in the repo outside `scenes/magic/` EXCEPT `tests/`, plus the 4 active player spells under `scenes/magic/spells/`** (`fireball.tres`, `chain_lightning.tres`, `frost_nova.tres`, `tremor.tres`), and delete **every unreachable `.tscn`, `.tres`, `.gdshader`, and `.cs` under `scenes/magic/`** (plus `.uid` sidecars). Scanning everything outside `scenes/magic/` automatically preserves `scenes/props/` (gargoyle traps using `fireball_visual.tscn`) and `scenes/ui/` (element badges), while excluding `tests/` prevents stale test references (such as `StandingGroundTest` pointing at `fire_wall.tscn`) from keeping retired files alive—tests are updated in the same slice. This sweep removes both newly orphaned assets (`gust.tscn`, `petrify.tscn`, and the 10 dead visual C# scripts: `GuardArcEmitter`, `StormGuardVisual`, `ThunderstormVisual`, `FireBurstMotion`, `FireGuardMotion`, `FireSpellVisual`, `FireSweepMotion`, `RadialFlameRibbon`, `DrainBeamVisual`, `HailPattern`) and previously orphaned ones (`62` newly unreachable + `41` already orphaned resources, **keeping** `frost_ground.tscn` once wired to `frost_nova_definition.tres`).
  - **Exact monster-used keep list:** `ice_lance.tscn`, `frost_nova.tscn`, `lightning_arc.tscn`, `rockfall.tscn`, `tremor.tscn`, `fireball_visual.tscn`, `scenes/magic/arcane/possession_wave.gdshader` (`vigil_eye_flare.tscn`, `acid_spatter.tscn`), `LingeringAreaField.cs` (`goo_patch.tscn`, `slime_trail_patch.tscn`), `scenes/buffs/conditions/petrified.tres` (Medusa), and `ActorState.Possessed` / `possessed.tres` if referenced by AI/status code.
  - **Deleted tests:** `FireWallSpellTest.cs`, `MagicGuardSpellTest.cs`, `LifeDrainSpellTest.cs`, `PossessionSpellTest.cs`, `WhirlwindSpellTest.cs` (and fold any remaining standing-ground assertions from `LingeringAreaSpellTest.cs` into `StandingGroundTest.cs`).

---

## 3. Reusing `main`'s Rarity System (`ItemQuality` & `QualityLadder`)

`EquipableItem` uses `ItemQuality` (`Poor`, `Normal`, `Superior`, `Magic`, `Rare`), `QualityLadder` (`scenes/items/quality/quality_ladder.tres`), `LootRoller`, `GamePalette.Quality(Item)`, and `LootVisuals`. Rather than building a parallel rarity enum or drop curve for crystals, extend `SpellCrystal` to plug into the existing pipeline.

### Drop Odds (Option 2: `{Normal, Magic, Rare}` only)

Using `quality_ladder.tres` (`Normal = 60`, `Magic = 1.48 * (depth - 1)` from floor 2, `Rare = 0.45 * (depth - 4)` from floor 5) while skipping `Poor` and `Superior`:

- **Floor 1:** `100% Normal`
- **Floor 10:** `~78.9% Normal`, `~17.5% Magic`, `~3.6% Rare`
- **Floor 25:** `~57.2% Normal`, `~33.8% Magic`, `~9.0% Rare`

### Code & Resource Architecture

1. **Shared quality display & multiplier on `SpellCrystal` (`scenes/items/crystals/SpellCrystal.cs`):**
   - Add `[Export] public ItemQuality Quality { get; set => SetValue(ref field, value); } = ItemQuality.Normal;`.
   - Add `public static float PowerScale(ItemQuality quality) => quality switch { ItemQuality.Magic => 1.15f, ItemQuality.Rare => 1.30f, _ => 1f };` and `public float SpellPowerScale => PowerScale(Quality);`.
   - Extend `GamePalette.Quality(Item)` (`scenes/ui/GamePalette.cs:95`) to read `SpellCrystal.Quality` alongside `EquipableItem` so ground `LootBeam`, ground nameplates, inventory slots, and tooltip headers color `Normal` (neutral), `Magic` (green), and `Rare` (blue) identically to gear.
   - Leave `ItemSlotOverlay` (`scenes/ui/ItemSlotOverlay.cs`) untouched—crystals show no `+1`/`+2` corner label.
2. **Rolling crystals via `QualityLadder` (`LootRoller.RollCrystal`):**
   - Update `ItemFactory.Create` (`scenes/items/ItemFactory.cs:25`, crystal branch) to call `LootRoller.RollCrystal(crystal, place, rng, policy, quality, cursed)` instead of bare `LootRoller.RollCurse`.
   - Add `QualityLadder.Roll(FloorPlace place, RandomNumberGenerator rng, System.Predicate<ItemQuality> filter = null)` (`filter == null` preserves existing equipment rolls; crystals pass `q => q is ItemQuality.Normal or ItemQuality.Magic or ItemQuality.Rare`).
   - `LootRoller.RollCrystal` (`scenes/items/affixes/LootRoller.cs`):
     - Draws `Quality` via `policy.QualityLadder.Roll(place, rng, IsCrystalQuality)` unless overridden by `quality` (supported by `ItemSpawnTool` and tests).
     - Rolls no `QualityAdjective` and no `AffixFamily` entries.
     - Calls `RollCurse(crystal, place, rng, policy, cursed)` so rolled crystals still carry hidden curses at `policy.CurseChance` (`0.25`), starting with `CurseStatusKnown = false`.
   - Authored definitions and fixed `ItemFactory.Create` calls (when `RollEquipment` is false) stay `ItemQuality.Normal` and uncursed.
3. **Naming & tooltips:**
   - `ItemIdentity.ComposeDisplayName` (`scenes/items/identity/ItemIdentity.cs:57`): since crystal names already follow `"Crystal of Fireball"`, prepend quality when `Magic`/`Rare` (e.g., `"Crystal of Fireball"`, `"Magic Crystal of Fireball"`, `"Rare Crystal of Fireball"`, plus `"Cursed Magic Crystal of Fireball"` once revealed).
   - `ItemDetailsView.DescribeCrystal` (`scenes/ui/ItemDetailsView.cs:162`): show crystal rarity bonus line (`"+15% spell power"` for `Magic`, `"+30% spell power"` for `Rare`) alongside the scaled spell description and known curse lines.

---

## 4. Stacking Crystal Rarity with Wand / Staff Rarity, Plumbing & Socketing

### Multiplicative Spell Power Stacking & End-to-End `ScalesWithPower` Plumbing

- A wand or staff continues rolling its own `Quality`, `MagnitudeScale`, and affixes via `LootRoller.ApplyRoll` (`player.Stats.ResolveAttack(staff)`).
- **Dropped / freshly created staves and wands keep `CrystalQuality = ItemQuality.Normal` (`1.00×`)** even when the weapon itself rolls Magic or Rare, so finding a Magic or Rare crystal in the dungeon is always an upgrade over a dropped staff's socketed crystal.
- Add `[Export] public ItemQuality CrystalQuality { get; set => SetValue(ref field, value); } = ItemQuality.Normal;` on `MagicStaff` (`scenes/items/MagicStaff.cs`) and `public float CrystalPowerScale => SpellCrystal.PowerScale(CrystalQuality);`.
- Wire `EffectScale` end-to-end across all remaining cast sites and effect types:
  1. **`Effect.cs` (`scenes/buffs/Effect.cs`):**
     - Add `[Export] public bool ScalesWithPower { get; set; }`. Enable `ScalesWithPower = true` on:
       - *Chain Lightning*: `StaggerEffect.Poise`
       - *Flash Freeze*: `StateEffect.Seconds` (`Stunned` freeze + `Slowed` chill on burst & `frost_ground`)
       - *Tremor*: `PushEffect.Metres` + `StaggerEffect.Poise`
       Leave `HealthOverTime` (burn DPS already scales via `HitShare` of `Hit`) and `Vulnerable` mark entries (`4 s`) with `ScalesWithPower = false`.
     - Extend `EffectContext` (`:12`) with `float PowerScale = 1f`.
     - In `Effect.ApplyDosed` (`:138`), compute `float resist = ResistanceRules.Share(hurtBox.Resistance(effect.DoseElement(contactElement)));` and pass `Dose = resist * (effect.ScalesWithPower ? context.PowerScale : 1f)` (still skipping when `resist <= 0`).
     - Extend `Carry` (`Effect.Carry(in DamageContext contact, int level, float powerScale = 1f)`) so `StaggerEffect.Carry` scales `AmountAt(level) * (ScalesWithPower ? powerScale : 1f)` and `PushEffect.Carry` scales `AmountAt(level) * (ScalesWithPower ? powerScale : 1f)`.
     - Extend `Describe` / `DescribeAll` to accept `float powerScale = 1f` so tooltips reflect `ScalesWithPower` boosts accurately.
  2. **`SpellPower.cs` (`scenes/magic/SpellPower.cs:9`):** Add `float EffectScale = 1f` to `SpellPower`. `SpellLevels.Describe` / `SpellDefinition.Describe` (`scenes/magic/SpellDefinition.cs:53`) accepts `float effectScale = 1f` (forwarded into `new SpellPower(level, known, EffectScale: effectScale)`).
  3. **`ContactPayload.cs` (`scenes/buffs/ContactPayload.cs:8`):** Add `float EffectScale = 1f` to `ContactPayload`; forward `EffectScale` into `effect.Carry(carried, Level, EffectScale)` (`:21`) and `Describe` (`:30`); forward `PowerScale: contact.Payload.EffectScale` in `HurtBoxComponent` (`scenes/components/HurtBoxComponent.cs:341`).
  4. **`SpellContactDefinition.cs` (`scenes/magic/shared/SpellContactDefinition.cs:31`):** Add `public ContactPayload PayloadAt(in SpellPower power) => new(Effects ?? [], power.Level, power.EffectScale);` and `public static ContactPayload PayloadAt(Effect[] effects, in SpellPower power) => new(effects ?? [], power.Level, power.EffectScale);`.
  5. **Wire `PayloadAt(in SpellPower)` at all 3 surviving cast sites:**
     - `AreaCastLifecycle.TryReleaseWaves` (`scenes/magic/shared/AreaCastLifecycle.cs:98`, passing `power` cleanly—all callers supply `SpellPower`).
     - `LingeringAreaField` (`scenes/magic/shared/LingeringAreaField.cs:109,200`, storing `EffectScale` alongside `Level` and forwarding it to both `Resolve` and `StandingGroundDelivery.ApplyStatusTicks` at `:187`).
     - `TargetedVolley` (`scenes/magic/shared/deliveries/TargetedVolley.cs:21`, passing `_power`—which is already stored on `TargetedVolley`).
  6. **`SpellCastAction.TryPrepare` (`scenes/player/actions/SpellCastAction.cs:52`):** Construct `new SpellPower(_focus.SpellLevel, player.Stats.ResolveAttack(_focus).Scaled(_focus.CrystalPowerScale), EffectScale: _focus.CrystalPowerScale)`.
  7. **Tooltip preview (`ItemDetailsView.DescribeCrystal`, `:162`):** When previewing a loose crystal against a focus (`focus != null`), remove `focus`'s own crystal multiplier if any (`CrystalPowerScale`) and apply `crystal.SpellPowerScale` to `Hit` and `effectScale` so hovering a `Rare` crystal while wielding a `Normal` wand previews the `Rare` crystal's actual output.
- Passive elemental resistance in `MagicStaff.BuildIntrinsicModifiers` stays tier-based (`0 / 5 / 10 / 15 / 20%`). Remove the dead Arcane-resistance mention in `MagicStaff` comments/tests once Arcane is retired.

### Socketing & Swapping (`MagicStaff.Socket` & `Inventory.Load`)

- **`MagicStaff.Socket(SpellCrystal crystal)` (`scenes/items/MagicStaff.cs:47`):**
  - Sets `Crystal = crystal.Definition;` and `CrystalQuality = crystal.Quality;`.
  - Passes curse penalty and reveals curse status on the staff (`CursePenalty = crystal.CursePenalty; RevealCurseStatus();`).
- **`Inventory.Load` (`scenes/player/Inventory.cs:108`, crystal case):**
  - Allow socketing a crystal of the same element when `staff.CrystalQuality != crystal.Quality` (only short-circuit when both `staff.Crystal.DefinitionPath == crystal.DefinitionPath` and `staff.CrystalQuality == crystal.Quality`).
  - Eject the displaced crystal preserving its quality:
    ```csharp
    var ejected = (SpellCrystal)ItemFactory.CopyDefinition(staff.Crystal);
    ejected.Quality = staff.CrystalQuality;
    ejected.CurseStatusKnown = true; // uncursed once swapped from an uncursed staff
    entry.Item = ejected;
    ```
    Replacing `ItemFactory.Create(staff.Crystal)` ensures swapping elements or upgrading never destroys a `Magic` or `Rare` crystal.
- **Scroll of Enchantment** stays `EquipableItem`-only (no crystal enchanting).

### Persistence (`ItemSaveCodec` & `SaveGame`)

- Persist `Quality` on `SpellCrystal` entries and `CrystalQuality` on `MagicStaff` entries in `ItemEntrySaveData` / `ItemSaveCodec` (`scripts/saves/ItemSaveCodec.cs`):
  - Validate `Enum.IsDefined(typeof(ItemQuality), ...)` and allow only `{Normal, Magic, Rare}` on crystals.
- Bump `SaveGame.CurrentVersion` (`scripts/saves/SaveGame.cs`); no legacy migration code per `AGENTS.md`.

---

## 5. Identification & Curse Simplification

- **Remove `IIdentifiable` from `SpellCrystal`:**
  - `SpellCrystal` drops `: IIdentifiable`, `TypeId`, `HasIdentity`, `IdentityCategory`, `TrueName`, `UnidentifiedNameTemplate`, `AppearanceForm`, `UnknownSpellTitle`, and `UnknownSpellLine`.
  - `MagicStaff` drops `public override IIdentifiable HiddenType => Crystal;` and `IdentityTail` simplifies to `BoundSpell?.ItemTitle` (so an **unidentified** Magic/Rare wand reads `"Magic Wand of Fireball"`, while an **identified** one leads with its first prefix affix via `EquipableItem.LeadWord`, e.g. `"Vicious Wand of Fireball"`).
  - Remove `ItemIdentity.IsSpellKnown` (`scenes/items/identity/ItemIdentity.cs`) and its checks in `ItemDetailsView` (`:94, :167`) and `EffectIconDisplay` (`scenes/ui/EffectIconDisplay.cs`).
- **Keep hidden curses on crystals:**
  - `SpellCrystal` keeps `ICursable`, `CursePenalty`, `CurseStatusKnown = false` on rolled drops, and `RevealOwnTraits() => RevealCurseStatus();`.
  - `ItemIdentity.IsFullyIdentified(crystal)` (`scenes/items/identity/ItemIdentity.cs:98`) naturally evaluates to `CurseStatusKnown` (true once curse status is known, false while unrevealed), so Identify and Detect Magic target **crystals whose curse status is unknown** and skip revealed ones cleanly.
  - Update `DetectMagicEffect` (`scenes/buffs/DetectMagicEffect.cs`): remove the `run?.IdentifyItemType(item, IdentificationSource.Sense)` crystal loop and update its description wording from `"curses, spells and magic"` to `"curses and magic"`.
  - Crystal rarity (`Normal` / `Magic` / `Rare`) and its Spell Power bonus stay visible immediately (`GamePalette.Quality`: quality is never hidden).

---

## 6. Balance Model, Supply Probe & Affected Files

### 6.1 Crystal Supply Probe & `crystal_bonus(depth, element)`

- **`scenes/debug/balance/LootSupplyProbe.cs:80-100`:**
  - Extend `Add` so any `SpellCrystal` emits `crystal|{element}|{quality}` (where `element = crystal.Spell?.Element ?? DamageElement.None`) alongside the existing `"SpellCrystal"` total, mirroring `weapon|{path}|{mean}|{element}|{fraction}` at `:86`.
- **`scripts/balance/simulate.py` & `params.py`:**
  - Add `crystal_supply(report)` in `simulate.py` and write `scripts/balance/crystal_supply.json` (`P.CRYSTAL_SUPPLY` in `params.py`) whenever `simulate.py supply --save` runs, alongside `weapon_supply.json`.
- **`scripts/balance/model.py` (`crystal_bonus`):**
  - Compute expected best crystal `PowerScale` (`1.00 / 1.15 / 1.30`) found for the caster's element (`"Fire"` for the Fireball Mage—roughly a quarter of crystal drops after trimming to 4 elements) from cumulative `CRYSTAL_SUPPLY` over depths `1..depth`, matching `expected_weapon`. Apply `crystal_bonus(depth, element)` to `h.spell_hit` and `ScalesWithPower` effects so Mage parity prices crystal rarity stacking on top of wand/staff rarity.

### 6.2 Pricing 4 Spells, Reconciling Slice 0 & Gatekeeper Crystal Swaps (`params.py`, `spells.py`, `simulate.py`)

- **`derive` owns final numeric ladders (overwriting Slice 0 hand-set values) while preserving full Control power:**
  - Slice 0 brings in temporary hand-set numbers from `codex/spell-art-direction` (`frost_nova_definition.tres` `4.0–4.8 s` freeze and `fireball_combat.tres` `2.4–2.8 m` vs. `2.4–3.2 m` burning ground). In Slice 3, **`derive` owns and overwrites** every priced series (`DamageScaleByLevel`, `ManaCostByLevel`, `AmountByLevel`, `ZoneRadiusByLevel`, `ZoneDurationByLevel`)—we never keep unpriced hand-set durations. Using a Control damage ceiling alongside `damage_floor` lets `derive` grow Control effects upward into genuinely long, Diablo/PoE-readable durations (`~3–4.5 s+` freezes and strong T1 chill/push packs) honestly priced inside the `50%` cap.
- **`params.py`:**
  - Trim `SPELL_LEVELS` to the 4 kept spells:
    - `fireball` (`tempo`): `count=("TargetsByLevel", 1, 3)`, `zone_radius=(2.4, 2.8)` (keeping `MaxPerCast = 3` and `SecondaryShotDamageScale = 0.5`), `dose=dict(burn=2.0)`.
    - `chain_lightning` (`tempo`): `count=("TargetsByLevel", 3)`, `dose=dict(stagger=5.0)`.
    - `frost_nova` (`control`): constant `radius=(10.0, 10.0)`, `zone_radius=(3.0, 5.0)`, `zone_duration=5.0`, ordered `dose=dict(chill=3.0, freeze=(2, 2.0))` (so **chill gives way first**, and **Freeze leads upward growth at T2–T5** while Chill grows at T1).
    - `tremor` (`control`): constant `radius=(10.0, 10.0)`, `zone_radius=(3.0, 5.0)`, `zone_duration=5.0`, ordered `dose=dict(stagger=(2, 24.0), push=2.5)` (so **stagger gives way first**, and **Push leads upward growth** to preserve wall slams and gatekeeper poise).
  - Drop retired spell entries, `signature` band (`signature_tier1_mana`), and `MAGIC["soak"]`.
  - **Replace single `SPELL_RULES["damage"]` floor on Control with `damage_band = (0.15, 0.30)` and explicit `max_dose` caps:** Tempo keeps `damage_floor = 0.50` (with no ceiling), while Control enforces **both** a `15%` floor and a **`30%` damage ceiling** inside the existing `50%` Mage mana cap (`control = 0.50`). Define `SPELL_RULES["max_dose"] = dict(push=5.5, freeze=5.0, chill=8.0, stagger=60.0)` so upward growth never pushes enemies absurd distances (where `spells.travel` saturates near `MAGIC["room"] = 5.15 m`) or creates unbounded freezes (keeping Rare `+30%` T5 freezes bounded around `~6.5 s` at most).
- **`spells.py`:**
  - Remove dead retired-spell branches (`DRAIN`, `WHIRLWIND`, `POSSESSION`, `MagicGuardDefinition`, `FLAMES`, `SHARDS`, `WALL`) and `ZoneShape` Strip logic.
  - Read `SecondaryShotDamageScale` (default `1.0`) in `_KEYS`; in `strikes()` for `TargetedSpellDefinition` (`FanDelivery`), weight shot `0` at `1.0` and shots `1..shots-1` at `SecondaryShotDamageScale` (`0.5`) for both direct hits and splashes (so `1 / 2 / 3` Fireball bolts cost `1.0 / 1.5 / 2.0` full hits and fit the Tempo cap cleanly).
  - Update `_read_standing_ground` (`:819`) to read `InheritParentEffects` and `Effects` on `StandingGroundProfile` so *Flash Freeze*'s `frost_ground` exposes its `Slowed` (`chill`) entry to `entries` / `dose` and *Tremor*'s `quaking_ground` leaves `ground_entries = ()` (damage ticks without re-pushing or re-staggering).
  - **Support `(start_level, first)` ladders, two-sided `damage_band`, `max_dose` caps, and fallback in `derive()`:**
    - Accept either scalar `first` (defaults to `start_level = 1`) or `(start_level, first)` in `SPELL_LEVELS[name]["dose"]`: for `level < start_level`, dose is `0.0`; for `level >= start_level`, target dose is `first * (1 + rules["dose"] * (level - start_level))`.
    - Map each `dose` key by effect kind (`chill`, `freeze`, `push`, `stagger`, `burn`) to its matching `Entry` (`AmountByLevel`), writing back to `StandingGroundProfile.Effects` as well as spell `Effects`.
    - **Downward give-way (`rest > (1 - min_damage) * target`):** binary-search the first key in `dose` order down toward its previous-tier value first (`chill` before `freeze`; `stagger` before `push`), then the second key if needed—never modifying `0.0` tiers below `start_level`.
    - **Upward growth (`rest < (1 - max_damage) * target` when a ceiling is set, e.g. Control `0.30`):** grow active (`level >= start_level`) effect(s) **upward past their target ladder** up to `SPELL_RULES["max_dose"][kind]` in reverse give-way order (**primary control first**: `freeze` on T2–T5 *Flash Freeze*, `chill` on T1 *Flash Freeze*, `push` then `stagger` on *Tremor*) via binary search until damage lands in `[min_damage, max_damage]` of `target`. Also allow a secondary effect that inflated at T1 (such as T1 `chill` on *Flash Freeze*) to drop back to its own `first * (1 + 0.2 * (level - 1))` base at `level == start_level` so the newly unlocked primary (`freeze`) claims the Control budget rather than letting T1 chill starve T2 freeze.
    - **Cap-saturated fallback:** if every active effect reaches `SPELL_RULES["max_dose"]` and damage still sits above `max_damage` (e.g., T1 *Tremor*, which has Push only), allow `DamageScaleByLevel` to exceed `max_damage` to fill the remaining `50%` Control cap (and emit a `derive` note) rather than cutting mana cost or watering down T1 horde defense.
- **`simulate.py`:**
  - **Fix gatekeeper crystal swaps (`:276-284`):** Today `fight` picks the least-resisted element among `P.CRYSTALS["carried"]` crystals (`Arcane` removed, leaving the 4 active elements) and keeps *Fireball*'s stats with that element swapped in. With 1 spell per element, swapping from Fire to Water casts ***Flash Freeze*** (`15–30%` damage band, boss `Stunned` immunity), swapping to Earth casts ***Tremor*** (`15–30%` damage band, push → boss poise), and swapping to Air casts ***Chain Lightning***. Look up the swapped element's actual spell via `by_element = {s.element: s for s in SP.catalog().values()}`, pick the carried crystal maximizing single-target boss effectiveness, and recompute `spell`, `spell_mana`, `spell_mark`, `spell_push`, `spell_burns`, `spell_freeze`, `spell_stall`, `spell_chills`, `spell_poise`, `direct_poise`, `area_poise`, and `crystal_bonus(depth, crystal)` so Fire-resistant gatekeepers don't overstate Mage DPS with a Water-element Fireball.
  - Remove the dormant `MagicGuardDefinition` branch (`:302`) and replace `knight/arcane_ward` offhand parity check in `model.py` with `knight/frost_nova` (or remove the ward-only branch).
  - Re-run `simulate.py supply --save`, `simulate.py derive --only spells`, `simulate.py audit --only spells`, `simulate.py parity`, and `simulate.py offhand --cls knight`.

### 6.3 Affected Scenarios, Shots, Docs & Tests

- **Scenarios:**
  - Update `scenes/debug/combat/scenarios/mark_follow.json` (`gust.tres` → `tremor.tres` or `frost_nova.tres`).
  - Update `scenes/debug/combat/scenarios/standing_ground_touches.json` (replace `ice_lance` / `fire_wall` with `fireball` / `tremor` / `frost_nova`).
  - Delete `scenes/debug/combat/scenarios/ward_absorb.json`.
- **Shots (`scenes/debug/recording/shots/`):**
  - Merge `fireball.json`, `chain_lightning.json`, `flash_freeze.json` from `codex/spell-art-direction`.
  - Update `battle_open.json`, `cathedral.json`, `spell_serpent.json`, and `spell_meteor.json` (or replace with a `tremor.json` shot) to use the 4 kept crystals.
- **Docs:**
  - Update `docs/weapon-attack-system.md`, `docs/item-identification-system.md`, `docs/balance-model.md`, `docs/specs/combat-effects-review.md` (replace *"the element suggests the effect; the spell decides it"* with the 4-element / 1-spell model), `docs/specs/elemental-spell-rework-plan.md`, and `docs/README.md`.
- **Tests (`tests/`):**
  - **Delete** tests solely covering removed player-only classes: `FireWallSpellTest.cs`, `MagicGuardSpellTest.cs`, `LifeDrainSpellTest.cs`, `PossessionSpellTest.cs`, `WhirlwindSpellTest.cs` (and merge any lingering standing-ground checks from `LingeringAreaSpellTest.cs` into `StandingGroundTest.cs`).
  - **Update** references to retired spells & Arcane resistance checks:
    - `HiddenSpellTest.cs` (retire unknown-spell identity assertions; verify immediate crystal spell naming + hidden curses).
    - `DetectMagicTest.cs` (verify curse detection on carried/lying crystals without spell-reveal assertions).
    - `InventoryEquipSlotTest.cs:249` (`crystal_ice_lance` → `crystal_frost_nova`).
    - `StandingGroundTest.cs:121` (remove `crystal_life_drain` Arcane resistance assertion; keep elemental crystal resistance check on kept crystals; add *Flash Freeze* `frost_ground` & non-inheriting `quaking_ground` assertions).
    - `SpellWandTest.cs`, `TargetedSpellTest.cs`, `AreaDamageSpellTest.cs`, `FrostNovaCombatTest.cs`, `GustCombatTest.cs`, `EquipmentRequirementTest.cs`, `ItemQualityTest.cs`.
  - **Add tests** covering:
    - Tier-gated `0` entries via `Effect.ActsAt`: Level-1 *Flash Freeze* chills + spawns `frost_ground` without applying permanent `Stunned` (Level 2+ freezes); Level-1 *Tremor* pushes + wall-slams without applying poise stagger (Level 2+ applies escalating stagger alongside push); `Effect.AnyUseful` returns `false` and tooltips omit `0`-amount entries at Level 1.
    - *Fireball* multi-bolt scaling: 2nd and 3rd bolts deal `50%` direct/splash damage (`SecondaryShotDamageScale = 0.5`), spawn up to `3` burning-ground patches (`MaxPerCast = 3`), and keep projectile visual scale constant (`ScaleVisualByLevel = false`).
    - `LootRoller.RollCrystal` rolling `{Normal, Magic, Rare}` via `QualityLadder` (never `Poor`/`Superior`) + hidden curses.
    - `+15%` / `+30%` Spell Power stacking (`ScalesWithPower = true`) across damage (`Hit`), `StaggerEffect.Poise`, `PushEffect.Metres`, and `StateEffect.Seconds` (`AreaCastLifecycle`, `LingeringAreaField`, `TargetedVolley`), without double-scaling *Fireball* burn duration or `Vulnerable` marks.
    - Swapping a `Rare` crystal out of a staff preserves `Rare` quality in inventory, upgrading same-element `Normal → Rare` succeeds, and `ItemSaveCodec` round-trips `Quality` and `CrystalQuality`.
    - `LootSupplyProbe` outputs `crystal|{element}|{quality}` entries accurately.

---

## 7. Implementation Slices

1. **Slice 0 — Integrate `codex/spell-art-direction`:**
   - Merge `codex/spell-art-direction` onto `rework_elemental_spell_combos` (resolving the 1-line overlap in `scenes/magic/shared/AreaCastLifecycle.cs`), bringing in `.agents/skills/game-vfx/SKILL.md`, reworked hero scenes for Fireball, Chain Lightning, Flash Freeze, and Tremor, `35d6f2098` ground-borne body-throw jolt, updated lighting, and new spell recording shots. (Slice 0's hand-set freeze/radius values will be overwritten by `derive` in Slice 3.)
   - Verify with `dotnet build "Rogue Gauntlet.sln"` + `AreaDamageSpellTest` + `WorldEffectLifecycleTest`.
2. **Slice 1 — Crystal Rarity, Spell-Power Plumbing, `Effect.ActsAt` & Identification Cleanup:**
   - Implement `SpellCrystal.Quality` + `PowerScale`, `QualityLadder.Roll` predicate filter, `LootRoller.RollCrystal`, `GamePalette.Quality`, `MagicStaff.CrystalQuality` + `Socket` + `Inventory.Load`, `Effect.ScalesWithPower` + unified `Effect.ActsAt(int level)` gating (`TryApply`, `BuffController.ApplyBuff`, `ContactPayload.Carry`, `DescribeAll`, `AnyUseful`) + `SpellPower.EffectScale` → `PayloadAt(in SpellPower)` across all 3 cast sites (`AreaCastLifecycle`, `LingeringAreaField`, `TargetedVolley`), `StandingGroundProfile.InheritParentEffects`/`Effects`, `FanDelivery.SecondaryShotDamageScale` + `ProjectileDelivery.ScaleVisualByLevel`, `ItemDetailsView` + `ItemIdentity` + `DetectMagicEffect`, and `ItemSaveCodec` + `SaveGame.CurrentVersion` bump.
   - Verify with `Debug` & `ExportRelease` builds and `SpellWandTest`, `ItemQualityTest`, `DetectMagicTest`, `PlayerSaveCodecTest`.
3. **Slice 2 — 4-Spell Rework, Roster Trim, Loot Weights & Reference-Driven Orphan Sweep:**
   - Rework `fireball_combat.tres` (`TargetsByLevel` up to `3`, `SecondaryShotDamageScale = 0.5`, `ScaleVisualByLevel = false`, `2.4–2.8 m` burning ground with `MaxPerCast = 3`), `frost_nova_definition.tres` (constant `10 m` reach, reuse `scenes/magic/water/frost_ground.tscn` + Chill + tier-gated `Stunned` + `Vulnerable`), and `tremor_combat.tres` (constant `10 m` reach, `PushEffect` + tier-gated heavy `StaggerEffect` + `Vulnerable` + non-inheriting `quaking_ground` profile).
   - Trim `crystals.tres` to 4 crystals, halve `Group_crystals.Weight` into `Group_gold.Weight` across all 6 loot tables (`loot_crossbowman.tres` explicit `0.5`), delete the 11 retired player spell/crystal `.tres` files, remove `Strip` from `StandingGroundDelivery`/`StandingGroundProfile`, remove ward save fields/logic from `PlayerSaveCodec.cs` & `SaveGame.cs`, run the reference-driven orphan sweep under `scenes/magic/` (roots = all repo files outside `scenes/magic/` except `tests/`, plus the 4 active spells under `scenes/magic/spells/` — deleting all unreachable `.tscn`, `.tres`, `.gdshader`, and `.cs` files including the 10 dead visual scripts while automatically keeping `scenes/props/` gargoyle fireballs, `scenes/ui/` badges, `frost_ground.tscn`, `possession_wave.gdshader`, `petrified.tres`, `LingeringAreaField`, and all monster visuals), delete dormant spell tests, rebind the 8 weapon defaults, and update scenarios/shots/docs.
   - Verify headless Godot import and affected scene/harness tests.
4. **Slice 3 — Crystal Supply Probe, Balance Re-Derivation & VFX/Suite Verification:**
   - Extend `LootSupplyProbe.cs` + `simulate.py supply --save` (`crystal_supply.json`), add `model.crystal_bonus(depth, element)`, update `params.py` & `spells.py` (`SecondaryShotDamageScale`, constant `10 m` Control reach, `(start_level, first)` + two-sided `damage_range=(0.15, 0.30)` Control upward growth in `derive()` overwriting Slice 0's hand-set ladders, 4-element `CRYSTALS` sampling + actual-spell gatekeeper swaps in `simulate.py`), run `supply --save`, `derive --only spells`, `audit --only spells`, `parity`, and `offhand --cls knight`.
   - Run visual verification following `.agents/skills/game-vfx/SKILL.md` (`WorldEffectLifecycleTest`, `AreaDamageSpellTest`, and spell recording shots), run the full affected GdUnit4 suite, and finish with `Debug` & `ExportRelease` builds.

---

## 8. Open Points for Review

1. **Should `Magic` (`+15%`) / `Rare` (`+30%`) crystal Spell Power show on pickup or hide behind Identify?**
   - *Proposed (visible):* Quality (`Normal` / `Magic` / `Rare`) and its percentage show immediately (green/blue color + `"Magic Crystal of Fireball"` + `+15% spell power`), leaving hidden curses as the sole reason to sense or Identify crystals—avoids making players burn an Identify scroll just to read `+15%`. Confirm if you instead want percentages hidden like weapon affixes until identified or socketed.
2. **Confirm *Tremor*'s tier-gated Poise-Break Knockdown vs. building monster Confusion later:**
   - *Proposed (Poise-Break Knockdown via `StaggerEffect`):* Pairs zero overlap with *Flash Freeze*'s `Stunned` hold with full Gatekeeper synergy (pushes wear Gatekeeper poise too) using existing combat & balance systems, whereas `ActorState.Confused` currently affects only `ConfusionComponent` on the hero. Confirm if this fits your vision for Earth, or whether we should keep *Tremor* at Push + Poise Break now and consider monster Confusion AI as a separate future feature.
