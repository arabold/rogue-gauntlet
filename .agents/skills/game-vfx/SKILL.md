---
name: game-vfx
description: Direct, prototype and review Rogue Gauntlet spell effects from an in-game reference frame through a matched gameplay recording.
---

# Rogue Gauntlet spell art direction

Start with a player decision. For Flash Freeze, the player should see who stopped, how long they can safely move, and when each enemy can attack again.

## Make the reference

1. Use the [gameplay recorder](../gameplay-video/SKILL.md) with a fixed seed, lens, light and input timeline. Start with [Flash Freeze](../../../scenes/debug/recording/shots/flash_freeze.json). Keep takes outside the project.
2. Check the contact sheet. Pick a settled frame before anticipation with clear hands, feet and floor between targets. Check the full resolution image for clipping, overlapping silhouettes and HUD remnants.
3. Give the artist or video model that frame and a timed brief. Keep the camera and cast fixed. Ask for one activation with distinct preparation, release, contact, hold and recovery. Vary one feature per take. See the [Flash Freeze brief](flash-freeze.md).
4. Compare the studies at normal speed and paused at contact, mid-hold and recovery. Reject camera tricks, altered characters and motion that hides contact. Record the chosen timings and shapes in game units and frames at 60 fps.

## Rebuild and review

- Prototype motion and silhouette before detailing materials. Use meshes for thickness, surface shaders for spreading patterns, flipbooks for turbulent volumes and sparse particles for debris.
- Give the brightest moment to contact. Let nearby stone and actors catch the light. Leave dark gaps so the player remains readable.
- Separate active area, actor status and cosmetic residue. Drive contact and release from actual gameplay events. Time changes belong in gameplay data and should be tested separately. Check monster uses of shared scenes.
- Follow project conventions for pooling, ground overlays and world lighting. Test on a generated floor, at normal camera size, in darkness and with overlapping casts. Check a resisted target, early death and reuse for stale visuals.
- Record the same shot again. Compare first contact, affected actors, recovery and cleanup against the baseline. Measure frame cost during overlap on the target renderer before generalizing the technique.

## Flash Freeze comparison

The first study uses the Sewer cistern, seed 3, with five stationary skeleton warriors. Let their entrance animations finish before selecting the still. Take it 192 frames after SHOT_START (3.2 s), just before the level-one cast at 3.6 s. The camera is closer than normal play to show the ice. Check the finished effect at default zoom too.

The reference uses the lighting from main at 85d9e90c7 (ambient energy 0.45, overhead energy 0.036). Keep that exposure through the study. Judge the pulse by how it lights the wall near the torch and how quickly the warm light becomes visible again.
