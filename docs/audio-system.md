# Audio system

The audio branch uses provisional sound effects and [original music tracks](music.md). The [sound and music plan](specs/audio-system-plan.md) covers the mix, original effects and music, cutscenes and outcome-specific melee sounds.

Audio is presentation over committed gameplay events. Actors, props and UI choose cues; the session's audio scene admits and plays them. [Combat](combat-system.md), [weapon attacks](weapon-attack-system.md) and [monster actions](monster-authoring-design.md) retain execution authority.

## Components and mix

`game_session.tscn` composes `AudioController` and its `MusicController` child into the existing session autoload. Gameplay asks a cue to play with `cue?.EmitFrom(source)` or `cue?.EmitAt(source, position)`, which reach the controller over `SignalBus`; the cue's own `Category` decides whether it sounds in the world or centered. The controller owns a fixed set of positional `WorldSound` voices, centered UI voices, cosmetic randomness, admission limits and scene cleanup.

| Bus | Current use |
| --- | --- |
| Master | Overall volume, optional mono downmix and a peak limiter at -1 dB |
| Music | Non-positional title, story, exploration and boss decks, ducked by the Voice bus |
| Effects | Positional gameplay cues and the soundtracks of the stories |
| UI | Title and run menu feedback |
| Voice | Spoken cutscene narration. Creature vocals stay on Effects. |
| Ambience | Reserved child of Effects; environmental loop coverage remains planned |

Master, Music, Effects, Voice and Interface sliders plus Stereo and Mono output choices are available from Audio on the title screen and on the run menu’s System tab. `AudioPreferences` stores them in `user://audio.cfg`, independently of run saves. Missing settings use defaults; malformed entries are ignored individually, and a save failure preserves the audible adjustment while reporting the failure. Both menus host the same `AudioSettingsPanel` and own Back, so Escape, a controller's cancel and Android's Back all leave the settings before anything behind them.

A compressor on Music listens to the Voice bus and lowers the music by about 8 dB while the narrator speaks, holding through short pauses. Muting Voice also ends the ducking. The limiter only catches rare peaks.

The mix aims for about -18 LUFS over a normal fight. With the provisional recordings at default volumes, the scripted arena fight under boss music measures about -22.5 LUFS and the narrated opening about -22.5. Raise levels as original recordings replace them. To measure, record a scene with Movie Maker and read the capture with `ffmpeg -i capture.avi -af ebur128=peak=true -f null -`.

### Story music

`CutscenePlayer` announces each opening or closing with `SignalBus.StorySequenceStarted`, and `MusicController` plays that `CutsceneSequence.Music`. A sequence without music fades to silence. The music holds after the last slide or a skip: the opening's until the first level loads, the closing's under the Victory Record until the title. Shattering the World-Anchor (`SignalBus.RunVictory`) fades the music out before the closing begins.

Everything else a story sounds like is one cue, `CutsceneSequence.Soundtrack`, so sounds can cross from one picture to the next. Its category is Story: one stereo clip as long as the story, without a position in the world, because the story has no `AudioListener3D`. `CutscenePlayer` sends it with the story's time at every beat (`SignalBus.StorySoundEmitted`). `AudioController` lets it run on while it matches, jumps along with a short crossfade when the player moves on early, and fades it out when the story ends. A pause holds it together with the pictures and the narrator.

The ending is heard before it is seen: the hero's blow on the World-Anchor plays `WorldAnchor.ShatterCue`, the closing soundtrack's own seconds before its first picture. It keeps playing through the change of scene and fades into the soundtrack, which carries on the same falling stones and light. Both come from one `STORY` recipe, so remix both (`closing anchor`), and keep `ANCHOR_LEAD` in step with `Main.VictoryScreenDelay`.

### Gatekeeper music

Two decks crossfade between loops. The title selects `MenuMusic` and level load selects exploration; an already playing stream keeps running. Assign a looping `MusicProfile` to `MonsterDefinition.BossMusic` in the Inspector to customize a gatekeeper. A missing or invalid theme uses the shared [battle track](music.md#current-tracks).

`RealmEncounterController` reads the designated gatekeeper's theme when its room seals. The boss can wait offstage during exploration. When `ArenaDoors.HeroSealedIn` fires, the controller sends `SignalBus.BossEncounterChanged(level, true, theme)` once, even without an entrance cutscene. The theme continues during the shot and through a skip. The gatekeeper's final `HealthComponent.Died` or encounter teardown ends the battle. `MusicController` accepts changes for the loaded level only. Player death clears that level and fades both decks to silence.

## Cue authoring

Every sound is an exported field on the object that makes it, so it can be swapped in the Inspector; no code names a sound. `SoundCueProfile` is an editor-enabled configuration Resource. Where its file lives follows from who uses it:

- A sound only one monster family makes sits in a `sounds/` folder beside that family's scenes (`scenes/enemies/minotaur/sounds/`), so a monster folder carries everything the monster needs.
- The soundtracks of the stories are in `scenes/cutscenes/sounds/`.
- Sounds several owners share, and those of the hero, spells and props, are in `scenes/audio/sound_cue_profiles/`. Move a monster's sound there once something else uses it.

A cue holds clip variants, random pitch range, gain, category, panning strength, attenuation, priority, voice limits, minimum retrigger interval and `Chance`, how often it is heard at all. For crowds, `MinIntervalGlobalSeconds` makes all sources share one wait (`step_claws`), and `CrowdDropDb` starts a cue quieter for each of its voices still sounding, so the first blast of a volley leads. Beside the hero a sound plays at `LoudestDb` whatever its gain, so a cue that must stay small there needs a lower one; a large `UnitSize` with a low `LoudestDb` carries a warning across a room without booming up close. Variants avoid immediate repetition when there is more than one. Shared profiles have no per-source timers, variant history or gameplay RNG state; the controller owns those.

Null cues are silent. Invalid profiles warn and skip playback without changing gameplay acceptance or outcomes. World voices are used again and again, respect gameplay pause, and stop with their scene. Admission and per-cue limits keep crowds and repeated contacts bounded.

| Event | Inspector owner | Timing |
| --- | --- | --- |
| Attack preparation | `AttackDefinition.WindUpCue` | Accepted execution starts |
| Creature vocal | `MonsterTimedAction.VoiceCue` | Accepted start of that particular attack or spell |
| Swing, shot or cast | `AttackDefinition.ReleaseCue` | Committed release on the execution clock; a melee attack's `ReleaseCueLead` plays it that much before contact, so claws are heard to swing and then strike |
| Blow of its own | `AttackDefinition.LandedBlow` | A landed blow whose attack matters more than what it strikes: its `LandedBlow` cue replaces the target surface's sound (`minotaur_crash`, `werewolf_crash`, `bite_hit`, `bite_hit_large`) |
| Weapon defaults | `Weapon.PrimaryReleaseCue` / `SecondaryReleaseCue` | Copied into the prepared attack when it has no explicit release cue |
| Unarmed defaults | `PlayerAttackController.UnarmedPrimaryReleaseCue` / `UnarmedSecondaryReleaseCue` | Selected when generating an unarmed definition |
| Material/defense impact | Target `ImpactSurfaceProfile` sound fields | Resolved damage, block, parry or guard break |
| Death | `MonsterDefinition.DeathCue` -> `DeathComponent` | Actual death, once |
| Hero steps, dodge, guard raise | `ActorAudioComponent` cue exports | Resolved locomotion/dodge travel or transition into guard |
| Monster steps | `MonsterDefinition.FootstepCue`, one per `StepDistance` | Resolved locomotion; empty for monsters that fly, glide or slither |
| Actor effects (level-up, rage, healing, curses, frost) | `WorldEffectDefinition.StartCue` | The effect starts; silent when a save restores it |
| Ice breaking apart | `WorldEffectDefinition.EndCue` | A sustained effect lets go. With `LetsGoOnDeath` that includes its actor's death |
| Blasts, bolts and pools | `EffectSoundComponent` in the effect's scene | The effect appears or its timeline starts, once per spawn |
| Leap, rush, dive | `MonsterPursuitAction.TravelCue`, `MonsterDiveAction.TravelCue` | The monster sets off |
| Monster entrance | Cues on its `SpawnAnimationComponent` (`GatherCue`, `SeepCue`, `SplitCue`, `DiveCue`, `StirCue`, `ShakeCue`, `LungeCue`, `SnapCue`, `RoarCue`, `KnockCue`), `GateBlaze` and `RockBurst`; a staged walk uses the monster's `FootstepCue` | The moment the animation shows it, also while the cutscene pauses the game |
| Getting back up | `ReviveComponent.RiseCue` | A downed monster starts to rise |
| Handling an item: pickup, drop, equip, use | `Item.Sounds`, an `ItemSoundProfile` items of one make share (`scenes/items/sound_profiles/`); an empty cue falls back to `PlayerInventoryController.DefaultSounds` | The inventory operation commits; a use sounds as it starts |
| What a scroll does | `Scroll.EffectCue`; empty where the effect sounds by itself (ward, rage, teleport, invisibility, summoning) | The scroll takes effect; reading makes no sound, so nothing covers this one |
| Theft | `TheftComponent.StealCue` | The loot changes hands |
| Buying and selling | `ShopComponent.TradeCue`, a UI cue, because a deal is not tied to a place | The trade commits |
| Hero's death | `HeroVoiceComponent.DeathCue`, `FallCue` | The hero cries out and goes down |
| Rush into a wall | `AttackDefinition.WallImpact` (a `GroundImpact`) | A charge ends at a wall or solid prop |
| Traps | `PlatePressComponent.PressCue`, `SpikeBurst.SpringCue`, `PendulumBlade.SwingCue`, `TrapShotComponent.FireCue` | The part moves or fires |
| Monster dash | `DashProfile.TravelCue` | First actual override displacement after dash acceptance |
| Door/chest/fountain | Prop's optional `OpenCue`, `CloseCue` or `DrinkCue` | Successful operation commits and its motion starts |
| Garrison gate closing behind a new hero | `ClosingDoorLightBeam.CloseCue`, `SlamCue` | The leaves start to swing; the leaves meet |
| Lock giving way | `Door.UnlockCue` | A key or lockpick opens the lock, just before `OpenCue` |
| Hidden trap or secret door found | `DiscoveryPulse.RevealCue` in the prop's scene | The glow starts; silent when stepping on the trap or a save reveals it |
| Rare or Unique item found | `LootableItem.RareCue`, `UniqueCue` | It is first seen on screen, or lands when it drops; silent when the hero puts it down or a save brings it back |
| Monster nest | `MonsterNest.StirCue` | It starts to swell: its brood is heard inside, the warning before each release |
| | `ReleaseCue` | It bursts open for its brood, once for all that come together; each monster adds its own `SplitCue` |
| | `DyingCue`, then `DestroyedCue` | Its throes begin with the killing blow; it breaks apart. A small nest that hatches also breaks |
| Menu buttons | `UiAudioComponent` | Any button under its root is pressed, including buttons the screen adds later |

### Coverage report

`scripts/audio_coverage.gd` lists every attack, cast, death, impact, step, prop and menu beat with the profile it resolves to, and marks it original, provisional, quiet or missing. It reads the authored resources with the game's own fallbacks. Run it after assigning cues:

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

The Warden has a slash, an overhead with a distinct wind-up and a projectile release for Jailer's Chain. The skeleton mage's spells use their spell releases. Every rat squeaks as it starts a bite or a pounce, the giant rat deeper: that is the only warning, and the approach before it is silent on purpose. The landed bite is the target's confirmed impact. Its rush is a travelling attack. Rats make no footstep or rush sound: a pack's claws drowned out its squeaks and bites. The Vampire Overlord's retreat is a dash. Its `DashProfile.TravelCue` plays only on actual movement, so cancellation or a blocked dash can stay silent.

## Contacts, movement and positioning

`AudioController` consumes `CombatContactResolved` once and selects the target's material/outcome/element cue at the resolved position. Actors and projectiles do not replay that impact. Separate defenders in a volley or area effect retain distinct contacts, bounded by voice limits; evaded, rejected, dead and absorbed contacts produce no damage impact. Death remains a separate body vocal.

Player steps accumulate actual grounded locomotion distance. Pushing into walls, teleports, falling, knockback and override travel do not earn steps. A generated floor supplies the local `FloorMaterial.FootstepCue`; other worlds use the actor's generic fallback. The current floor palette maps stone to concrete, wood to wooden steps and earth/dirt to grass-like steps. A monster brings its own footfall instead, whatever the floor.

`GameCameraRig` explicitly owns an `AudioListener3D`, with an exported listening height. It follows the hero and the view's orientation in gameplay and the combat arena. During a staged shot it moves with the interpolated focus. Rotation changes stereo direction. Zoom leaves source distance and loudness unchanged. Personal cues use narrow panning, world sources retain positional attenuation, and exploration gating avoids revealing unknown dungeon content. Music and UI remain non-positional.

## Audition and tuning

Use the [combat arena](combat-harness.md) and its shared debug menu for weapon, either-hand spell, monster action, contact and interruption timing. Use `scenes/debug/audio/audio_harness.tscn` for individual clips, stereo/distance, pause, music and voice limits. It finds every cue in the shared folder, the story's and the monsters' `sounds/` folders by itself.

Most current sound effects come from the acquired packs recorded in [asset attributions](../assets/ATTRIBUTIONS.json) and are provisional. Sounds that need several recordings at once, such as a shield block or collapsing bones, are layered by `scripts/mix_sounds.py` into `assets/mixed-sounds/`; change its recipes, never the files. `HALLS` names the sounds that ring through a great stone hall, such as the double doors at the threshold and between the realms. Its `STORY` recipes lay out a whole story over time, with place recordings from `assets/freesound-ambience/`. A pack only the recipes use carries a `.gdignore`, so Godot neither imports nor ships it; remove that file before a cue points at one of its recordings directly. Spells, class moves and the level-up are built from recorded spells (`assets/lentikula-spell-impacts/`, `assets/ahtu20-magic-sampler/`); the sampler's originals stay out of Git, so read its `provenance.txt` before rebuilding the mixes that use it. The sword swing, clashes and the crossbow start from recordings of real weapons (`assets/stillnorth-medieval-weapons/` and the smaller packs beside it), trimmed to single strikes. The older Kenney and RPG recordings have almost nothing above 4 kHz and sound muffled alone, so a recipe that uses them adds noise or a bright recording for the edge. For the same reason `world_sound.tscn` turns off Godot's distance low-pass filter: distance only lowers the volume.

Where no recording fits, `scripts/generate_sounds.py` makes takes from a text prompt with Stable Audio 3 on this machine; the good ones are cut into `assets/stable-audio/` and layered like recordings. The shield block, all swings but the one-handed sword's, the claws, small bites, blows on the hero, the generic pickup, the stun and parts of the guard break, the Warden's chain, the pendulum and the lightning strike come from there. Check a recording for clicks and clipping before using it: several axe and dagger swings crackled, and a clipped one sounds like a broken speaker. The model is good at wood, metal, chains and debris, weaker at air. Its license has conditions for a commercial release (`assets/stable-audio/provenance.txt`).

Fit an effect's sound to its picture:

- A pause holds the world sounds already playing, except from a source that keeps processing, such as a boss or the slamming doors in an entrance cutscene. A sound asked for during a pause, such as equipping an item in the menu, plays at once.
- `EffectSoundComponent` sounds on the first frame of its scene. An effect that is placed ahead and set off later needs a cue of its own, played when it starts.
- Look at the effect frame by frame first. The recipe helper `hit` puts a recording's loudest moment where the picture has its own: healing swells until the energy reaches the hero.
- No swooshes: no air or wind noise on blows, throws, charges or casts. A monster's blow is heard through its growl, stone or cloth and through its `GroundImpact.Cue`, which sounds whenever it strikes the floor, also on a miss.
- Never generate tones or melodies. Players hear them as chimes or arcade notes. The exceptions are recorded bells: the level-up's and enchantment's church bell, and the chime of a Rare or Unique find (`loot_rare`, `loot_unique`), struck almost together so that no tune forms.
- Build two or three options and compare them on the same gameplay clip.

A magic missile leaves and lands as its element: each elemental missile attack has its own `ReleaseCue` (`cast_fire`, `cast_ice`, `cast_earth`, `cast_lightning`), arcane ones use the weapon's `magic_missile_release`, and each `magic_missile_impact_*` scene overrides the base impact's cue. A volley's hits land within a few frames, so at most two are heard at once. Shots and casts are short bursts without a breath or gust. A slowed actor makes no sound of its own, because the same look serves every slow, Tremor's included; the spell or blow is what is heard. Chain Lightning zaps once, on the first body it strikes (`lightning_strike`), opening softly and without a boom, which would read as a gunshot; later hops, and a bolt that strikes nobody, only snap (`lightning_snap`). Whoever catches fire does so quietly (`catch_fire`).

Monsters have no human-like grunts and no idle sounds, which would pile up on a crowded floor. Beasts growl as they draw back, each kind with a throat of its own: `beast_growl` for Minotaur and troll, and `werewolf_growl`, `ghoul_growl`, `gargoyle_growl`, `mimic_growl` and `demon_growl`; those that come in packs skip some. The biggest attacks roar instead: the werewolf's smash (`werewolf_roar`) and, deeper and after a stamp, the Minotaur's charges (`minotaur_charge`). The zombie moans (`zombie_moan`). A bite is heard when it lands, not when it misses: `bite_hit`, or the deeper `bite_hit_large` for the zombie, mimic, werewolf and vampire. What lies in wait is heard giving itself away (`AmbushComponent.WakeCue`): a statue cracks and bursts (`statue_burst`), the tentacle breaks the water (`water_burst`), the rattlesnake rattles (`snake_rattle`), the snake hisses (`snake_hiss`) and the chest mimic's lid snaps open over a growl (`mimic_snap`); a buried zombie's entrance brings its own `earth_rise`. Snakes and spiders are otherwise silent; only the giant spider chatters (`spider_chatter`), to announce its pounce: the chatter lasts as long as the crouch, so lengthen it if the wind-up grows. Claws sound without any blade (`claw_swipe`), and the hero's own surface (`impact_surface_profiles/hero.tres`) answers a hit with `hit_hero`, a body blow with no blade in it either, since teeth and maces strike the hero too. Two roar: an orc as it rages or rallies (`orc_roar`, slowed beast recordings, at a `Chance` below 1), and the Minotaur as he breaks free and bellows (`minotaur_roar`, a real roar nearly as recorded, and at full length in `minotaur_break_free` when he tears loose; prefer such a recording to a slowed grunt). A rat's squeak stays far below the other sounds, because ears are most sensitive at its pitch and rats come in packs. Also, skeletons attack without a rattle: only their swing is heard. A heavy attacker is announced by its armor (`armor_windup`, or the Warden's heavier `warden_armor_windup`) and falls in it (`warden_death`).

A monster dies with a body dropping, never a rattle or a voice (spirits, which have no body, howl instead): `body_fall` for most, skeletons and orcs included, and the same thud lower for large ones (`giant_fall`). Humanoids in armor or with a heavy metal weapon add mail, plate and the dropped weapon (`armor_fall`), a lighter version of the Warden's. Keep it dry: noise under a fall reads as hissing air. Only a body that is not flesh and bone sounds of what it is made of (`goo_splash`, `stone_crumble`, `spirit_fade`); a rat also squeaks. The cue starts with the killing blow, so the recipe waits for the fall: 0.4 s, or 1 s for a large body.

The hero has a voice only for what really hurts (`HeroVoiceComponent`): a short grunt when a trap's spikes or blade strike (`hero_ouch`), a strained cry when a hit staggers (`hero_strain`) and a last one at death (`hero_death`). It plays on top of the blow's own sound. Small hits, arrows, fire and poison stay without one. The Barbarian's War Cry (`war_cry`) is the orcs' roar at a higher pitch: animal on purpose, since human shouts sounded like pain.

A cursed item crackles and howls as it takes hold (`curse`), on top of the equip sound: when it is put on, and when a cursed crystal goes into a staff. The wraith uses that howl, deep and without the crackle, as it reaches for the hero, and it sinks away when it dies. The ghost is sad rather than scary: it cries, and the cry sinks when it dies (`ghost_howl`, `wraith_howl` and their `_death` cues).

Remove Curse is a ghost's cry, long and dying away (`curse_lifted`). Enchantment gathers light and rings one bell (`enchant`), shorter than a new level. Identify and Magic Mapping use the glimmer of a found secret (`reveal_secret`). The Nymph laughs as she steals (`nymph_laugh`).

Food sounds the way it is eaten: a quick bite for fruit (`eat_crisp`), chewing for meat and cheese (`eat_chewy`), a bite and then chewing for bread (`eat_crusty`). A new food points its `Sounds` at `food_crisp`, `food_chewy` or `food_crusty`.

Near death a heartbeat (`heartbeat`) sounds in time with the red pulse on screen and grows louder with it (see [screen effects](screen-effects.md#gameplay-wiring)). It stops when the hero heals, dies or pauses. A change to the pulse's two peaks in `near_death.gdshader` needs the same change in the recipe.

Melee weapons share three swings by weight: `attack_release_light` for daggers and fists, `attack_release` for one-handed swords and spears, and `attack_release_heavy` for axes, blunt weapons and two-handed blades. Skeletons and other monsters with one-handed weapons swing with `monster_swing`, shorter and lighter, so a fight tells the two sides apart. Hits follow the target's `ImpactSurfaceProfile`: flesh, bone, goo, stone or armor. The hero takes a low thud (`hit_hero`); the sharp crack is left to bone. Steel rings only where there is steel: on armor (the Warden, orc warrior, orc captain and cultist bulwark), a guard and a parry; give a new monster in metal the armor surface. Only solid blows sound on the surface: status ticks and lingering fields are silent there, and a spell is heard through its own impact. Keep `MaxVoicesPerSource` above 1 on a contact cue with a long tail, or quick repeated hits on one target are dropped while the first still rings.

The [implementation plan](specs/audio-system-plan.md) covers remaining integration and original recordings. The [listening checklist](specs/audio-combat-integration-plan.md) pairs automated timing checks with in-game auditions.
