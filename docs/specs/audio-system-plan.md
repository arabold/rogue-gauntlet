# Original sound design

**Remaining work for [PR #96](https://github.com/arabold/rogue-gauntlet/pull/96).** The [audio system](../audio-system.md) describes the playable baseline on `86d2038ee`. Keep the [roadmap](../development-roadmap.md#audio) up to date as each slice lands.

A player should hear the difference between a missed slash, a blade caught in a parry and a blade landing on a coat. A boss should be recognizable by its entrance, moves and death even with music muted. Every attack gets its own authored sound. Replace the prototype effects throughout the game, including movement, props and UI. Compose the six individual themes later.

## Integration checks

- Preserve main's combat timing, animation, resource inheritance, level generation, startup guard and shared debug tools. Keep existing settings, voice limits and the camera listener intact.
- Finish fitting the shared audio settings panel to the title's `MenuPage` and the run menu's System tab. Preserve focus, Back, touch, trade and save-and-quit behavior. Bind UI feedback once, including dynamically populated controls.
- Verify that placeholders still play in the arena and game as the sound assignments change. Test the title, System tab and audio harness alongside them.

Keep the existing recordings playable during migration. Missing cues are silent. Invalid profiles warn and skip. Audio cannot invalidate a monster, change a hit, consume gameplay randomness or delay a cutscene. No save changes or replay of one-shots on load. Update the [system guide](../audio-system.md), authoring guides and roadmap as each change lands.

## What needs a sound

The baseline contains **56 monster definitions**, **53 enemy combat profiles** and **149 action slots** (101 attack, 24 spell, 18 pursuit, 4 blink, 2 dive). It also has 109 weapon resources (81 melee weapons, 9 ranged weapons and 19 magical focuses) under `scenes/items/weapons/`, seven special bolts, 32 spell definitions across all owners and eight curse families. These counts overlap. A slot, a gameplay definition and a recording are different units of work.

Build a coverage report from the actual Resources. Traverse each monster's `Definition.Behavior.Combat.Actions`, including inherited, summoned and shared variants. Include hero weapon/step/technique combinations, missiles, bolts, crystal spells, class actions, immediate casts, effects and encounters. Identify each row by owning asset and action or sub-resource, with timing event, resolved profile, variants and origin. Include world, UI and debug-only references when auditing the branch's 33 cue profiles. This is a generated review list. Godot Resources remain the only runtime catalog.

- Every attack and cast needs a distinct, approved sound, including phase variations and combo finishers. A different pitch on the same generic swish does not count. Identical uses of the same move can share its recording. Review repeated signatures across different moves. Material impacts and incidental layers can be shared.
- Mark optional beats as intentionally quiet when appropriate. Keep hidden enemies, failed checks and undiscovered interactions quiet. Sound supports the visual warning system. No generic aim beep or mandatory roar on every swing.
- Report missing and provisional rows per owner during migration. At sign-off fail the content check on missing attack identities, invalid assets, unapproved sharing or placeholder references. Keep this check separate from runtime validation.

## Monster and boss ownership

Add `RiseCue` and `PhaseCues` alongside `DeathCue` and `BossMusic` on `MonsterDefinition`. Its action owns the performance of each move. Its spawn component owns entrance beats. Never look up a voice by spell, enemy name, bestiary ID or depth. Keep the single `ActorAudioComponent` in the base scene. Assign optional movement, guard and phase dependencies where those capabilities exist. Use `SubscribeUntilExit` with long-lived emitters.

| Gatekeeper | Original entrance and action recordings to audition |
| --- | --- |
| Garrison · Forsaken Warden | Armor lifting from the seat, dust shake and floor strike. Short slash, weighty overhead, Jailer's Chain launch and catch, armored pursuit. |
| Prison · Minotaur | Straining chain and snap, hoof weight, punch, smash, charge, faster frenzy charge, Bellow and pursuit. |
| Sewer · Gelatinous Cube | Puddles drawing together, engulf suction, goo lob, frenzied lob, first Divide and second split. Give the spawned blobs their own smaller arrival. |
| Mines · Stone Golem | Cradle breaking, grinding joints, punch, smash, Seismic Slam and Hurl Boulder with a separate landing. First collapse and reassembly keep the theme running until final death. |
| Cathedral · Vampire Overlord | Mist gathering at the throne, Life Drain, Call Bats, winged transformation, Swooping Bite, Mist Step departure/return and pursuit. |
| Sanctum · Horned Demon | Gate blaze, cleave, Call Imps, Hellfire Rain strikes, Hellfire Wave and pursuit. |

Give each its own death recording and a distinct phase accent where visible. Use `HealthPhaseComponent.PhaseChanged(previous, current)` once for the reached phase, even when one hit crosses several thresholds. For a transformation, synchronize the accent to the actual change of form instead of also playing a threshold sound.

### Music and cutscenes

The [gatekeeper music hook](../audio-system.md#gatekeeper-music) binds the designated boss at spawn and starts its theme on room seal. Verify two distinct temporary `MonsterDefinition.BossMusic` assignments, the shared fallback and an invalid assignment. Keep exploration if neither theme is valid. An identical stream should continue playing across transitions.

```text
ArenaDoors.HeroSealedIn
  RealmEncounterController → BossEncounterChanged(level, true, theme)
  GatekeeperEntrance.Play if available
    Cutscene.Begin → camera approach → OnPerform → PlayEntrance → return
HealthComponent.Died
  release doors → BossEncounterChanged(level, false, null)
  DeathComponent.OnDied → death cue once
DeathComponent.PlayedOut → WayOutOpening.Play → seal breaks → door swings
```

Check duplicate seals, stale ends and non-encounter spawns, including previews, echoes and summons. Player death must win over a simultaneous boss kill. A resumed uncleared floor starts outside and can stage a fresh entrance. Cleared rooms stay quiet. Preserve a dark, spacious metal-inspired exploration mix.

Cutscenes pause the tree. The branch's world voices inherit a pausable root. A normal world request would stall through the shot. Use the following rules for both `GatekeeperEntrance` and `WayOutOpening`.

- After a valid `Cutscene.Begin`, open a presentation interval with `SignalBus.CutsceneChanged(Cutscene shot, bool active)`. During the interval only newly requested shot sounds run through pause. Keep existing gameplay voices paused. Track the shot on each admitted voice and reset process mode and ownership on pool return. Music continues through the shot. A paused menu alone never opens this interval.
- Verify the listener follows the shot and returns to the hero in `EndShot`. Keep camera distance and zoom out of attenuation. Emit entrance cues at the visible model or landmark, using existing time crossings such as `Reaches` and `StrikeContact`. Never schedule a second timeline.
- Stop accepting shot beats and retire remaining shot voices on skip or timeout **before** `Complete` fast-forwards actors and doors. Normal completion allows tails through the return, then releases them. Make teardown idempotent on cancellation and tree exit. Fast-forward, initial seals and restore apply state silently. Give actual slams, seal breaks and leaf swings one owner each in the door path. Suppress ordinary close/open duplicates. Skipping preserves the live boss theme.

## Attacks and impacts

Use the [combat system](../combat-system.md), [weapon executor](../weapon-attack-system.md) and [monster actions](../monster-authoring-design.md). Proposed types below replace the prototype's scattered cue fields directly. Migrate their Inspector assignments, harness and tests together.

| Proposed contract | Responsibility |
| --- | --- |
| `AttackSoundProfile : Resource` | Export `SoundCueProfile` references for `WindUp`, `Release`, `Miss`, `Travel`, `Ground` and `WorldImpact`, plus `HitSoundProfile Hits`. For melee, `Release` is the motion alone. `SwingLeadSeconds` lets it start just before contact. |
| `HitSoundProfile : Resource` | Export a typed map from `ImpactMaterial` to a cue, a default hit and a short `SwingFadeSeconds` for cuts that follow through. Reuse sets for slash, pierce, blunt, bite, claw, bolt and elemental hits. |
| `ImpactSurfaceProfile.Material`, `Armor.ImpactMaterial` | Authored flesh, cloth, leather, metal, bone, stone, wood or goo. A worn chest piece overrides the hero's body material at contact. Empty gear uses the body. Shield/guard responses stay separate. Preserve main's particle and flash assignments. |
| `PreparedAttack.Sounds`, `PreparedAttack.VoiceCue` | Capture the resolved profile and optional monster vocal before acceptance. Keep resources immutable. Put execution flags and history on the running instance. |
| `AttackController.AttackStarted(AttackSoundProfile sounds, SoundCueProfile voice)`, `MeleeMotionStarted(AttackSoundProfile sounds)`, `MeleeWindowClosed(bool interrupted)`, `AttackReleased(AttackSoundProfile sounds)` | Local Godot signals for `ActorAudioComponent`. Melee uses the motion pair. Projectiles and casts use `AttackReleased`. Emit a single close while the original execution is current. |

Use whole-profile selection. Pick the first assigned profile below. Never fill gaps inside a selected profile from another owner. Author external resources in `scenes/audio/attack_sound_profiles/` and `hit_sound_profiles/`. Item exports use observable setters. No string lookup by animation, item name or monster type.

| Action | Resolution order and timing |
| --- | --- |
| Monster weapon or cast | `MonsterTimedAction.Sounds` → effective attack definition's `Sounds` → spell's `Sounds` for casts. Keep `MonsterTimedAction.VoiceCue` independent. Respect `MonsterSpellAction.Cast ?? Spell.Cast` for timing. Keep shared generic cast timing resources free of audio. |
| Hero J/K | Shaped bolt or paired combo step → main weapon's paired profile when eligible → ordinary step → explicit attack → weapon primary/secondary → unarmed defaults for empty hands. A paired swing combines both hands once. Distinguish punch, stab, chop, third-step finisher, leap slam and spin. |
| Crossbow and focus | `CrossbowBolt.Shape` copies the bolt's sound onto the prepared shot. K uses the plain shot path internally. Cover blast, fire, frost, piercing, seeker, shock and triple. Resolve wand/staff J from the actual elemental missile definition and K from the socketed `SpellDefinition.Sounds`. |
| Class move | L normally uses `SpellClassAction.Spell.Sounds` for Rage, Protective Burst or Smoke Bomb, or `ChargeClassAction.Attack.Sounds` for Shield Charge. Only when `Inventory.AllowsOffhandWands` is enabled can L use the off-hand focus. Keep that switch unchanged. |

Resolve the hero's attack from the assigned action and working weapons. A disabled cursed weapon stays visible but can leave the hero fighting bare-handed. For a body impact use the visible chest piece even if disabled. Rejecting equipment or restoring its benefits must never replay a binding.

```text
prepare action → capture Sounds and VoiceCue → AttackController.StartAttack accepts
  AttackStarted → optional wind-up and creature voice
  melee → MeleeMotionStarted once before the first possible target sample
    each resolved contact → decide impact immediately
    final sample → MeleeWindowClosed → possible miss ending
  projectile volley → first valid projectile initialized → AttackReleased once
  timed spell → revalidate → SpellCaster.Release succeeds → AttackReleased once
SpellCaster.CastImmediate → Release succeeds → one spell release at the caster
delivery → DamageContext → HurtBoxComponent → SignalBus.CombatContactResolved
  AudioController selects one outcome at feedback.Position
```

- Preserve the original snapshot across synchronous damage, interruption and recovery handoff. A failed start, canceled wind-up, fizzle or invalid launch cannot sound like a successful release. Do not replay releases per hit-stop tick, shot, bounce, wave or splash target. Immediate casts and timed casts share `Release` internally, so emit at the two successful outer boundaries only.
- Carry `Hits` in `DamageContext` and carry the selected sounds through `SpellCastContext`, scheduled strikes and `Projectile.Initialize`. Clear pooled state on reuse. A projectile in flight keeps the launcher's sound after equipment changes or death. A delayed `TargetedSpell.Strike`, lob or blast owns its landing once, even on empty ground. A direct body hit never also sounds like a wall. Keep travel, real wall collision and `AttackPlayback.GroundContact` independent of rendering and debug toggles.
- Resolve parry, block or guard break first, even with chip damage. For `Damaged`, select attack × current target material → attack default → target damage default for unprofiled hazards. Keep true elemental strikes distinct from a physical hit with an elemental bonus. For full absorption use a ward cue only if `HurtBoxComponent` reports a positive shield spend in `CombatContactFeedback`. Armor absorption alone cannot identify a ward. Suppress routine status ticks and limit lingering fields.
- Coordinate actual displacement with `MovementComponent`. A traveling attack, retreat dash, dodge and pursuit must not each add the same rush sound. Author blink departure and successful arrival, dive, ambush reveal, takeoff and landing on the owning actions or components. A canceled blink has no arrival. Keep stealth and fog rules intact.

### What the player hears on a miss or a hit

Record the **motion** and the **ending** separately. The recording of teeth meeting in empty air contains information that would be wrong on a successful bite. A blade already moving through air can keep going or be cut short. The action clock tells us when the motion starts. Only resolved contact can tell us how it ends.

| Move | Before contact | No contact or clean dodge | Flesh / clothing | Metal / defense |
| --- | --- | --- | --- | --- |
| Bite | Brief intake and jaw rush, no teeth meeting | Dry teeth snap once as the jaws close | Short muffled bite or fabric tug replaces the snap | Teeth scrape plate, or one guard response |
| Slash | One airy blade pass, long enough for full follow-through | Let it finish naturally, no extra miss sample | Shorten the air tail into a cut or cloth rip | Cut the air quickly into a metal strike, or a sharper parry clash |
| Crossbow | Tension, then the string and bolt leaving once | Fly past or strike scenery only where simulated | Bolt embeds with a dull punch | Bolt strikes plate or is blocked. Never cut the string sound when the bolt lands |

Use the same principle for claws, blunt swings and thrusts. Design hit recordings with the material texture baked into a single clip. Do not mix a full miss, a generic hit and a material layer together. Special moves can retain a longer follow-through where the animation carries through the target. No new glancing-hit mechanic.

**Melee timing contract**

1. Start the motion when the attack clock crosses `HitWindowStart - SwingLeadSeconds`, clamped to attack start. Default lead is zero. Audition a short lead on slashes so even a first-frame hit has an approach. Fire once before sampling, including when a tick jumps the whole window. `ActorAudioComponent` forwards `SignalBus.MeleeSoundStarted(AttackIdentity id, Node3D actor, AttackSoundProfile sounds)`. Use typed C# events for the non-Variant identity. `AudioController` tracks the open swing and optional motion voice by ID.
2. On first contact suppress the miss **before** voice admission, shorten only this motion and request the impact immediately. Audition a 10 ms fade for metal and defense, or the profile's soft-cut fade starting at 40 ms for cloth and flesh. A missing, finished or stolen motion voice cannot cancel a hit. Later targets never restart the fade. Dodge or filter leaves the swing open. Absorption, immunity and effect-only contact suppress the miss without inventing damage.
3. On natural window close after the last sample, `SignalBus.MeleeSoundEnded(AttackIdentity id, bool interrupted)` retires the entry and plays `Miss` only if nothing connected. Do not wait through recovery. Never infer a miss from the first empty tick, `ContactCount`, a timer or missing audio. A window crossed in one tick still opens, resolves and closes in that order. A blocked sight line alone is no evidence of a wall strike.
4. Interruption, wall stop or actor exit cancels any pending miss and shortens motion already underway. Interruption before motion stays quiet. If parry cancels the attacker inside damage resolution, the later notification still plays the clash independently. Clear entries on scene exit. Detach stolen voices and kill fades before pool reuse. Projectiles and spells never use this state.

### Keeping a crowd readable

Keep the prototype's **24 world voices, four UI voices and two music decks** as starting budgets. These are configurable game limits. A normal melee attack uses one motion voice and at most one ending per audible contact, briefly overlapping during a fade. Teeth and crunch are mutually exclusive. Bake inseparable sounds together. Creature efforts, extra movement and debris are optional.

- Preserve `SoundCueProfile` retrigger intervals, per-source and global caps. Use the existing priority and distance admission in `AudioController`. Give player defense and incoming damage the highest effective priority, then imminent threats and boss signatures, player attacks, nearby enemies and incidental sounds. Apply context to the request so a shared cue can rank differently on the hero. An eligible low-priority or farther voice gives way first. Drop excess requests immediately, never queue them for later.
- For one sweep or simultaneous splash, audition at most **two ordinary enemy impacts per origin per physics tick**, favoring different materials. Play the first immediately and allow a second distinct material. Group by `DamageContext.Parent` when present, otherwise `ExecutionId`. Never group unrelated default IDs. Keep player contacts, defense and later staggered hits independent. Apply this after resolving each contact and before playing it. Damage, status, death and hit-stop are untouched.
- Verify with a forced low cap and at the normal cap. Show admitted, culled and stolen counts in the existing audio harness. Tune counts and tails by ear before raising limits. For design references see [Ubisoft Québec's combat sound breakdown](https://www.asoundeffect.com/assassins-creed-shadows-game-audio/) and [Epic's concurrency rules](https://dev.epicgames.com/documentation/unreal-engine/sound-concurrency-reference-guide).

## Spells, curses and the rest of the dungeon

| Owner | Audible events and exclusions |
| --- | --- |
| `SpellDefinition`, spell scene and delivery | Separate cast, arrival and contact. Cover Fireball, Chain Lightning, Frost Nova and Tremor at all crystal tiers, elemental missile fans, monster-only casts, summons, beams, drains, wards and support. Time hits to actual strikes and wave arrivals. Cosmetic arcs, canceled pending shots and pooled resets stay silent. |
| `StatusCondition` and `BuffController` | Author start/end accents for meaningful changes such as frozen, burning, poison, blindness, confusion, invisibility and wards. Use first application and final removal, suppress refresh and restore. Keep initial work to one-shots. Any later loop belongs to its active effect and stops on removal, cancellation, pool return or scene exit. |
| `PlayerInventoryController.CursedItemEquipped` and `CurseProfile` | Bind on public equip or socket confirmation. Distinguish the eight families with an exported binding cue. Blight, Burden and Darkness get one onset. Stay quiet on stat reconciliation, unknown pickups and restored gear. Remove Curse has one identical success cue whether the target was secretly cursed or clean. |
| `WeaponCurseReceipt`, `CurseCost`, `CurseComponent` | Bloodthirst follows actual health paid once across a paired hit or volley. Backlash follows actual cast cost even if a later release fizzles. Brittleness sounds on increased cracks. Volatility has separate armed warning and real delayed blast, including after cleansing. Never trigger from a cost preview, refresh or restored stack. |
| `DeathComponent`, `ReviveComponent`, `RisenActor` | A real death plays once per life. Leave, despawn, held-body cleanup and corpse replacement stay quiet. Separate golem collapse/rise from death. Restless Dead and the Sorceress's Raise the Fallen share the successful rise beat. Keep caster release separate from each rise. A blocked return, claim or discarded corpse makes no rise sound. |
| `ActorAudioComponent`, `FloorStyle.Paint`, `GeneratedFloor` | Quiet distance-based steps from resolved grounded travel. Carry material lookup through room merging and corridor fill, including quarter tiles, patches, rugs and crossings. Use the actor fallback in the arena. No steps from sliding against walls, teleporting, knockback or flight. Give large creatures distinctive movement where useful. |
| Props, traps and inventory | Door open/close/slam, chest latch with related wood motion, locks, revealed secrets, fountain drink/drain, pickup/drop, gear, load/socket, use, trade and level-up. Attach to successful commits. Distinguish a sale from a drop. Align pressure plates, spikes, blades, spouts and launchers with the existing trap clock. Sleeping traps stay silent. |
| UI and session | Replace rollover and click, add focus, confirm, back, trade and rejection where helpful. One cue per gesture across input modes. Cover title, Bestiary, run cards, HUD, inventory, shop, depth transition and death. Keep paused menus responsive. Route paused inventory confirmations through centered UI voices so they cannot pile up for unpause. |

## Producing original effects

Keep generation offline in Asset Studio. The [asset rules](../../assets/AGENTS.md) require contributors to be able to clone the raw game assets. Check both commercial use and redistribution of isolated files under the applicable license **before** generating a production batch. Record the terms and model revision with each approved batch.

| Candidate | Decision for the pilot |
| --- | --- |
| [Stable Audio 3 Small SFX](https://huggingface.co/stabilityai/stable-audio-3-small-sfx) | First production candidate for short effects. Verify access, local inference, applicable [Stability license](https://stability.ai/license), output rights and project eligibility. Commit approved audio only. Contributors need no model or account to build. |
| [ElevenLabs SFX v3](https://elevenlabs.io/docs/overview/capabilities/sound-effects) | Explicit model `eleven_text_to_sound_v3` for a private comparison if useful. [ElevenAPI §1.2](https://elevenlabs.io/elevenapi-terms) incorporates service terms. [Sound Effects Exhibit 4](https://elevenlabs.io/creative-terms) restricts making isolated files available. Exclude from the public tree unless separate rights cover that distribution. |
| Google | [Veo](https://deepmind.google/models/veo/) generates sound with video and [Lyria](https://ai.google.dev/gemini-api/docs/music-generation) targets music. Recheck for a dedicated short-effect option with suitable file rights before choosing Google. Theme composition is outside this pass. |

1. Capture the production animation at normal speed and note wind-up, contact window, recovery and actual impact frames. Write one brief per audible event with owner, action, material, duration, attack transient, tail and exclusions. Example for the Warden's overhead motion — heavy blade accelerating through air, dry close perspective, no contact, voice, music or room tail.
2. Start with a small dry-run job list. Show take count and estimated cost before any paid run. Use Asset Studio's `core.ai.load_dotenv` with the project root or an explicitly supplied local env path for worktrees. Never copy keys into recipes, logs, Godot exports or Git. Keep raw takes and failures outside the game tree. Cache by recipe and model, retry only failed jobs, never overwrite an approved take implicitly.
3. Trim silence to the intended transient. Check clicks, clipping, mono compatibility and perceived level beside adjacent cues. Export short positional sounds as mono WAV, retain stereo music, keep tails short. Aim for 3–5 distinct takes on frequently repeated cues, with small pitch variation and no immediate repeats. A single authored entrance accent can have a fixed pitch.
4. Audition in context, then commit approved files, Godot imports, profile references and [attributions](../../assets/ATTRIBUTIONS.json) together. Record model, date, brief, settings, edits and license evidence. Replace Kenney, Artisticdude and swish pack references in batches. Remove unreferenced placeholder packs and manifest entries only after checking gameplay, harnesses and exports. Keep the two existing music tracks.

## Delivery slices

Each slice leaves a playable build. Run the [listening checks](audio-combat-integration-plan.md) as the corresponding work lands.

| Slice | Deliverable and proof | Remaining limit |
| --- | --- | --- |
| 1 · Verify integration | Finish menu integration, test distinct theme assignments and fallback, verify skips and cleared-floor reload, and produce the coverage report. | Shared battle recording and provisional effects. |
| 2 · Prove the sound of contact | Implement the attack and impact contracts. Pilot one rat bite, one sword slash, clothing, flesh, plate, parry and a plain crossbow. Compare miss, early/late hit, interruption and crowded playback with original takes. Approve the provider and timing before volume production. | Other actions retain mapped prototype cues or appear as gaps. |
| 3 · One complete boss | Finish Warden entrance, seal, slash, overhead, chain, pursuit, phases, death and exit in the real room. Verify pause, skip, timeout, camera return and teardown. | Other bosses use the same music hooks and await custom recordings. |
| 4 · Expand by kit | Complete hero attacks, bolts, crystal spells and class moves. Work realm by realm through every monster, spell and the other five bosses. Prove a pooled projectile, delayed spell, split, transformation, revival and summon. | Noncombat and curse work remains. |
| 5 · Finish the game mix | Cover curses, statuses, movement, interactions, traps and UI. Remove provisional audio, enforce coverage and run the complete listening pass. | Original themes, realm ambience and sustained loops remain separate work. |

### Implementation map

```text
~ project.godot, default_bus_layout.tres, scripts/SignalBus.cs, scenes/session/game_session.tscn
~ scenes/audio/{ActorAudioComponent,AudioController,WorldSound,MusicController}.cs
+ scenes/audio/{AttackSoundProfile,HitSoundProfile}.cs and matching profile folders
~ scenes/main/camera/, scenes/menu/, scenes/ui/, scenes/debug/{audio,combat}/
~ scenes/levels/{encounters,generators}/, scenes/levels/{RestlessDead,RisenActor}.cs
~ scenes/enemies/ (base, definitions, action kits, spawn and transformation components)
~ scenes/attacks/, scenes/components/, scenes/effects/combat/, common/combat/
~ scenes/player/, scenes/items/, scenes/magic/, scenes/buffs/, scenes/props/
+ asset-studio/audio/ (briefs, generation and review), assets/custom-sfx/ (approved takes)
~ assets/ATTRIBUTIONS.json, tests/CombatAudioTest.cs
+ tests/{AudioCoverageTest,EncounterAudioTest}.cs
- superseded cue fields, unused effect packs after audit
```

For C# slices run `dotnet build "Rogue Gauntlet.sln"` and the relevant GdUnit suites with `GODOT_BIN`, an isolated short `TMPDIR` and `.runsettings`. Use the guarded test factories, production debug tools and fixed simulation deltas. Validate imports, UID references, inherited scenes, Inspector assignments and scene startup after resource changes. Verify `dotnet build "Rogue Gauntlet.csproj" -c ExportRelease` and an offline clean checkout before sign-off. Headless checks establish selection and timing. A listening pass establishes the mix.
