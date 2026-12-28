# Audio listening and acceptance

Use this checklist with the [sound and music plan](audio-system-plan.md). The [current system](../audio-system.md) has provisional cues and room-triggered music. The checks below describe the intended result as each slice lands.

## First listening session

Use the [combat arena](../combat-harness.md) and its shared debug menu. Start with music muted, repeat with music enabled, and listen at normal speed. Use slow motion to locate a timing problem, then return to normal speed to judge it. Listen once without watching the screen and identify the outcome before checking the trace.

| Exercise | Pass condition |
| --- | --- |
| Rat bites empty space, then a dodging hero | The dry snap coincides with jaw closure. No impact. |
| Rat bites cloth, flesh and plate | The jaws close into a muffled tug, crunch or scrape. No dry snap underneath or after the impact. |
| Slash misses, connects early, connects late | The full pass is longest. An early solid hit cuts it short. A late hit preserves more motion. A soft cut can follow through. No delayed second hit. |
| Block, parry, guard break, full ward | One distinct response, including when a parry interrupts the attacker. No body hit under a clash. Ordinary absorption cannot sound like a ward. A ward that breaks and lets damage through sounds like the hit. |
| Ordinary, then critical hit on the same target | The critical is clearly heavier, with one impact rather than two. |
| Cancel before motion, interrupt mid-swing, cross the window in one tick | No motion on early cancellation. A started pass fades on interruption without a miss ending. A large tick cannot lose or repeat an ending. |
| Hit several targets in a spin | One motion. The first contact changes its tail once. A group can sound heavier without six identical impacts. Every defender still takes its own resolved result. |
| Crossbow misses, hits a wall, hits armor | The string is independent of flight time. Only a real collision gets a landing sound. The shooter can switch gear before impact. |

Record the owner, move, outcome, material, contact frame and what sounded early, late, loud or unclear. Approve this set before generating the rest of the roster.

## Regression passes

| Exercise | Listen and observe |
| --- | --- |
| Hero equipment | Empty hands, combos, paired weapons, hand swap, slam, spin, special bolts and class moves. Denied gear makes no equip sound. A disabled primary uses bare hands while a disabled but visible breastplate still sounds like metal. Test off-hand casting separately with its existing switch enabled. |
| Spell delivery | Try missile fans, all four crystals, a beam, a lob, a delayed strike, a summon and a support cast. One release per successful cast, including immediate use. No success on failed revalidation. No cosmetic bounce hits, phantom pooled sounds or extra cast per wave. |
| All six gatekeepers | Use generated rooms. Approach from outside, enter, watch, skip during approach and again during performance on a fresh run. Check entrance beats with a paused world, phase changes, final death, way-out shot and seal release. Try both a custom theme assignment and shared fallback. |
| Encounter interruptions | Test threshold death, missing landmark, timeout, teardown, save and return before and after the kill. Expect silence after player death, no hallway theme, no stale shot voices, and one transition per encounter. A golem rising, a vampire transforming or a cube splitting keeps its theme. |
| Other monsters | Check pursuit, retreat, blink interruption, ambush, dive, flight, support, summons and possession. Try the Sorceress with fallen allies and Restless Dead. Distinguish real deaths, downed actors, successful returns and silent removals. |
| Curses and conditions | Exercise each ordinary binding and bargain, a cursed crystal, an unknown clean and cursed Remove Curse target, paired payment, Volatility after cleansing and restored cracks or wards. No secret information from audio. No replay on load or every status tick. |
| World and UI | Compare floor boundaries, rush, standstill, doors, chest, fountain, traps, pickup, drop, trade and item use. Check mouse, controller and touch navigation, title menu and System settings. A paused transaction sounds once and stays quiet on resume. |

| Near death | Drop below the threshold, heal, drop again, pause and die. The heartbeat follows the screen's pulse, stops each time and never hides a wind-up. Loading a hurt hero plays no onset. |
| Story cutscenes | Watch, advance slides early and skip, for every class. Narration stays clear over the music, nothing carries into the next beat, and captions keep their timing with audio muted. |
| The ending | Kill the Demon, try the anchor, shatter it, watch or skip the closing, then return to the menu. No exploration music after the shatter. The closing music holds under the Victory Record. Repeat with the closing cutscene disabled. |
| Music | Walk from one realm into the next, reload within a realm, win and lose a gatekeeper fight. Each change crossfades once. Every loop passes its seam three times unnoticed and stays pleasant for ten minutes. |

## Mix and automation

Use `scenes/debug/audio/audio_harness.tscn` for direct audition, panning, distance, voice pressure and music fades. Keep loadouts and monster selection in the combat arena. Verify headphone, speaker and mono listening at low volume. Rotate, zoom and stage the camera. Direction follows the shot and returns to the hero. Zoom alone leaves levels constant. Verify mute, persisted levels, rapid transitions and scene release.

Repeat crowded combat with four world voices, then the normal 24. Fill them with low-priority motion, force an incoming hit and parry, then reuse a stolen voice immediately. Verify the critical cue wins, no rejected hit turns into a miss, an old fade cannot stop a new sound, and music and UI retain their own budgets.

Measure loudness on a Movie Maker capture of a normal fight, a crowded fight and a narrated cutscene against the plan's targets. The limiter should be idle in the normal fight.

On the Android phone, repeat the first listening session and the crowded fight on the speaker and on headphones. Check that attacks sound immediate, frame time holds, and leaving the app, taking a call or locking the screen silences the game and resumes cleanly.

Extend `CombatAudioTest` with observed requests and outcomes, including a late contact after an empty tick, synchronous interruption and pooled reuse. Add `EncounterAudioTest` for the room, music and cutscene lifecycle, including `RunVictory` and both story sequences, and `AudioCoverageTest` for missing production assignments. Run alongside the relevant main suites, including `GatekeeperEntranceTest`, `GolemReviveTest`, `ClassActionTest`, `SpellWandTest`, `EquipmentRequirementTest`, `CurseCombatTest` and `ItemCurseTest`. Headless event counts cannot establish audible timing or mix quality.
