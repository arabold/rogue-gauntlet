# Audio system

The audio branch uses provisional recordings. The [sound and music plan](specs/audio-system-plan.md) covers the mix, original effects and music, cutscenes and outcome-specific melee sounds.

Audio is presentation over committed gameplay events. Actors, props and UI choose cues; the session's audio scene admits and plays them. [Combat](combat-system.md), [weapon attacks](weapon-attack-system.md) and [monster actions](monster-authoring-design.md) retain execution authority.

## Components and mix

`game_session.tscn` composes `AudioController` and its `MusicController` child into the existing session autoload. Gameplay emits `SignalBus` presentation requests without finding a global audio service. The controller owns pooled positional `WorldSound` voices, centered UI voices, cosmetic randomness, admission limits and scene cleanup.

| Bus | Current use |
| --- | --- |
| Master | Overall volume, optional mono downmix and a peak limiter at -1 dB |
| Music | Non-positional exploration/boss decks, ducked by the Voice bus |
| Effects | Positional gameplay cues |
| UI | Title and run menu feedback |
| Voice | Spoken cutscene narration. Creature vocals stay on Effects. |
| Ambience | Reserved child of Effects; environmental loop coverage remains planned |

Master, Music, Effects, Voice and UI sliders plus mono output are available from Audio on the title screen and on the run menu’s System tab. `AudioPreferences` stores them in `user://audio.cfg`, independently of run saves. Missing settings use defaults; malformed entries are ignored individually, and a save failure preserves the audible adjustment while reporting the failure. Both menus host the same `AudioSettingsPanel` and own Back, so Escape, a controller's cancel and Android's Back all leave the settings before anything behind them.

A compressor on Music listens to the Voice bus and lowers the music by about 8 dB while the narrator speaks, holding through short pauses. Muting Voice also ends the ducking. The limiter only catches rare peaks.

The mix aims for about -18 LUFS over a normal fight. With the provisional recordings at default volumes, the scripted arena fight under boss music measures about -22.5 LUFS and the narrated opening about -22.5. Raise levels as original recordings replace them. To measure, record a scene with Movie Maker and read the capture with `ffmpeg -i capture.avi -af ebur128=peak=true -f null -`.

### Story music

`CutscenePlayer` announces each opening or closing with `SignalBus.StorySequenceStarted`, and `MusicController` plays that `CutsceneSequence.Music`. A sequence without music fades to silence. The opening keeps the exploration loop until its own theme exists. The first level then takes over. Shattering the World-Anchor (`SignalBus.RunVictory`) fades the music out, and the closing plays in silence for now. Whatever the closing plays holds under the Victory Record until the menu.

### Gatekeeper music

Two decks crossfade between loops. Menu entry and level load select exploration and keep an already playing stream running. Assign a looping `MusicProfile` to `MonsterDefinition.BossMusic` in the Inspector to customize a gatekeeper. A missing or invalid theme uses the shared MintoDog battle track.

`RealmEncounterController` reads the designated gatekeeper's theme when its room seals. The boss can wait offstage during exploration. When `ArenaDoors.HeroSealedIn` fires, the controller sends `SignalBus.BossEncounterChanged(level, true, theme)` once, even without an entrance cutscene. The theme continues during the shot and through a skip. The gatekeeper's final `HealthComponent.Died` or encounter teardown ends the battle. `MusicController` accepts changes for the loaded level only. Player death clears that level and fades both decks to silence.

## Cue authoring

`SoundCueProfile` is an editor-enabled configuration Resource under `scenes/audio/sound_cue_profiles/`. It holds clip variants, random pitch range, gain, category, panning strength, attenuation, priority, voice limits and minimum retrigger interval. Variants avoid immediate repetition when there is more than one. Shared profiles have no per-source timers, variant history or gameplay RNG state; the controller owns those.

Null cues are silent. Invalid profiles warn and skip playback without changing gameplay acceptance or outcomes. Short-lived world voices are pooled, respect gameplay pause, and are retired with their owning scene. Admission and per-cue limits keep crowds and repeated contacts bounded.

| Event | Inspector owner | Timing |
| --- | --- | --- |
| Attack preparation | `AttackDefinition.WindUpCue` | Accepted execution starts |
| Creature vocal | `MonsterTimedAction.VoiceCue` | Accepted start of that particular attack or spell |
| Swing, shot or cast | `AttackDefinition.ReleaseCue` | Committed release on the execution clock |
| Weapon defaults | `Weapon.PrimaryReleaseCue` / `SecondaryReleaseCue` | Copied into the prepared attack when it has no explicit release cue |
| Unarmed defaults | `PlayerAttackController.UnarmedPrimaryReleaseCue` / `UnarmedSecondaryReleaseCue` | Selected when generating an unarmed definition |
| Material/defense impact | Target `ImpactSurfaceProfile` sound fields | Resolved damage, block, parry or guard break |
| Death | `MonsterDefinition.DeathCue` -> `DeathComponent` | Actual death, once |
| Steps, dodge, guard raise | `ActorAudioComponent` cue exports | Resolved locomotion/dodge travel or transition into guard |
| Monster dash | `DashProfile.TravelCue` | First actual override displacement after dash acceptance |
| Door/chest/fountain | Prop's optional `OpenCue`, `CloseCue` or `DrinkCue` | Successful operation commits and its motion starts |
| Item pickup/drop | `PlayerInventoryController.PickupCue` / `DropCue` | Inventory operation commits |
| Menu buttons | `UiAudioComponent` | Any button under its root is pressed, including buttons the screen adds later |

### Coverage report

`scripts/audio_coverage.gd` lists every attack, cast, death, impact, step, prop and menu beat with the profile it resolves to, and marks it original, provisional, quiet, missing or without a cue field. It reads the authored resources with the game's own fallbacks. Run it after assigning cues:

```bash
scripts/godot.sh --headless --path "$PWD" --script scripts/audio_coverage.gd -- /tmp/audio_coverage.csv
```

## Attack preparation and release

`AttackController` publishes local `AttackStarted(definition, voiceCue)` and `AttackReleased(definition)` signals. `ActorAudioComponent` subscribes and converts them to positional cue requests. Its attack, movement, dodge, dash and guard dependencies are independently optional. A missing locomotion capability cannot disable combat audio; resolved movement is sampled after the mover at `CombatPhysics.Commit`.

Preparation owns a copied `AttackDefinition`. Explicit attack/spell release cues win, then the acting weapon's relevant fallback. Unarmed attacks use their explicit defaults. The accepted snapshot carries these cue references and the selected monster action's optional vocal, so release never re-reads current equipment. Authored Resources remain unchanged.

Release follows the shared clock:

- Melee releases once when its contact interval first overlaps a tick, even when the swing misses or the tick skips the entire interval.
- A projectile volley releases once after its first projectile initializes. Later staggered shots do not replay the cast cue.
- A spell releases only when its existing cast operation succeeds. Target revalidation or a fizzle cannot play a success sound. Instant spell contacts can report their impacts inside `Cast` before the release notification, within the same simulation tick.
- Cancellation before commitment produces no release. Interrupting recovery keeps already released projectiles/effects and short audio tails. Hit-stop does not retrigger the cue.

These signals do not depend on VFX, trails, warning visibility or debug drawing. A synchronous contact may interrupt a caster; a successful cast still reports its original snapshot and execution processing stops if ownership changed.

### Paired melee and either-hand spells

Paired melee uses one main-weapon execution and one main-weapon release cue. The off-hand damage contribution creates no additional swing or impact. Each combo step and secondary technique keeps its ordinary execution boundary.

`SpellCastAction` resolves cues from its own focus. J fires the main focus's free missile volley and K casts its crystal spell. L normally performs the class action. With `Inventory.AllowsOffhandWands` enabled, an off-hand wand can use L and its own fallback cue. Recovery handoff starts a new execution without replaying the old release. Hand choice does not impose left/right panning.

### Monster actions

Author mechanical cues on the definitions referenced by `MonsterAttackAction.Attack`, including sub-resources inside `*_combat.tres`. Shared spell mechanics live on `SpellDefinition.Cast`. Author an optional creature voice on each `MonsterTimedAction`; healing and buffs do not inherit a generic attack vocal.

The Warden has a slash, an overhead with a distinct wind-up and a projectile release for Jailer's Chain. The skeleton mage's Death Coil has a vocal. Raise Minion and Enfeeble use their spell releases. The rat's bite uses its creature vocal and the target's confirmed impact. Its rush is a travelling attack with a release cue. The Vampire Overlord's retreat is a dash. Its `DashProfile.TravelCue` plays only on actual movement, so cancellation or a blocked dash can stay silent.

## Contacts, movement and positioning

`AudioController` consumes `CombatContactResolved` once and selects the target's material/outcome/element cue at the resolved position. Actors and projectiles do not replay that impact. Separate defenders in a volley or area effect retain distinct contacts, bounded by voice limits; evaded, rejected, dead and absorbed contacts produce no damage impact. Death remains a separate body vocal.

Player steps accumulate actual grounded locomotion distance. Pushing into walls, teleports, falling, knockback and override travel do not earn steps. A generated floor supplies the local `FloorMaterial.FootstepCue`; other worlds use the actor's generic fallback. The current floor palette maps stone to concrete, wood to wooden steps and earth/dirt to grass-like steps. Monster footsteps remain unauthored.

`GameCameraRig` explicitly owns an `AudioListener3D`, with an exported listening height. It follows the hero and the view's orientation in gameplay and the combat arena. During a staged shot it moves with the interpolated focus. Rotation changes stereo direction. Zoom leaves source distance and loudness unchanged. Personal cues use narrow panning, world sources retain positional attenuation, and exploration gating avoids revealing unknown dungeon content. Music and UI remain non-positional.

## Audition and tuning

Use the [combat arena](combat-harness.md) and its shared debug menu for weapon, either-hand spell, monster action, contact and interruption timing. Use `scenes/debug/audio/audio_harness.tscn` for individual clips, stereo/distance, pause, music and voice limits. Its exported `Cues` array is an audition list, not a parallel gameplay catalog.

All current recordings come from the acquired packs recorded in [asset attributions](../assets/ATTRIBUTIONS.json). New missile/spell, support-bubble and Tremor-thud mappings are provisional. The Warden overhead uses lower-pitched, stronger swishes. These defaults establish distinct editable roles; they need listening at normal speed and combat density.

The [implementation plan](specs/audio-system-plan.md) covers remaining integration and original recordings. The [listening checklist](specs/audio-combat-integration-plan.md) pairs automated timing checks with in-game auditions.
