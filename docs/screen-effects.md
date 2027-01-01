# Screen effects

Full-screen overlays cover the play focus, darkness, blindness, poison, near death and a curse taking hold. Each effect is a reusable scene under `scenes/effects/screen/`: a `canvas_item` shader reads the screen texture, and a C# component exposes one 0–1 `Intensity`. Effects on the actors themselves are [world effects](world-effects.md).

## Composition

- `ScreenEffect` (`Control`) owns `Intensity` and `FadeTo`/`FadeIn`/`FadeOut`. At zero it hides itself, so an idle effect costs nothing. `Motion` scales a shader's `motion` uniform (the near-death heartbeat); `StopMotion` fades it to zero and keeps the look, even while the game is paused, since shader time keeps running then; `ResumeMotion` undoes it. Its exported `Surface` is a full-rect `ColorRect` whose `ShaderMaterial` is local to scene, so each instance has its own parameters.
- Each effect scene has a `BackBufferCopy` before its surface, so stacked effects see the output of the effects drawn before them.
- `screen_effects.tscn` is a `CanvasLayer` with `layer = -1` and the `ScreenEffectsLayer` script. It draws over the 3D world but under the default canvas (HUD, menus), so the UI stays readable. The order is focus blur → Darkness curse → unlit floor → blindness → poison → near death → curse.
- Look parameters (tint, tilt, pulse strength, …) are shader uniforms, tuned on each effect scene's material in the Inspector. Code only drives intensity and runtime context.

| Effect | Scene | Driven by |
| --- | --- | --- |
| Focus blur | `focus_blur_effect.tscn` | Off by default (`Intensity = 0.0`) across all environments (desktop and mobile) to avoid the per-frame `BackBufferCopy` and blur pass. Can be enabled via `VisualEffectsTool` (**Visual effects → Focus blur**, which sets `Intensity` to `0.5`) or by setting `Intensity` directly to apply a mild blur outside a clear ellipse around the play area. |
| Darkness curse | `darkness_vignette.tscn` | Jewelry darkens the edges of the world view. Coverage follows the viewport and stays independent of lighting and zoom. |
| Unlit floor | `blindness_effect.tscn` (`BlindnessScreenEffect`) | `DarknessScreenEffectDriver`: an unlit dark floor, where the hero holds no torch or lamp. It shares the blindness sight radius, keeps a little more color, and closes at once when the light goes out and opens over `FadeOutTime` when one is equipped. Blindness still applies with a light. |
| Blindness | `blindness_effect.tscn` (`BlindnessScreenEffect`) | `StatusScreenEffectDriver` on `blinded`. `Focus` is the bound player; `SightRadius` is set in world units and re-projected every frame. |
| Poison | `poison_effect.tscn` | `StatusScreenEffectDriver` on `poisoned` at full intensity and `confused` at a faint one |
| Near death | `near_death_effect.tscn` | `HealthScreenEffectDriver`. Below the health threshold the world drains toward grey under a faint red wash, sparing vivid reds and yellows so attack warnings stay clear, while the edge turns red and beats. |
| Curse | `curse_effect.tscn` | `CurseScreenEffectDriver`: a brief flash when the player equips a cursed item (`PlayerInventoryController.CursedItemEquipped`) |

## Gameplay wiring

`Main` calls `ScreenEffectsLayer.Bind(player)` when the player spawns, and the combat and room harnesses do the same. The layer sets the darkness and blindness focus points and hands the player's health, statuses, light and inventory controller to its drivers, which sync to the new player's state at once.

- `HealthScreenEffectDriver` maps health to an effect. The effect stays off above `Threshold` and reaches full intensity at zero health. It stays on at death, but the heart stops: the pulse fades out and the red holds. When the [death screen](run-lifecycle.md#death) appears, `Main` calls `ScreenEffectsLayer.StopMotion`, which stills whatever still moves.
- `HeartbeatScreenEffect` (near death) counts the beat itself (`Rate`) and passes it to the shader as `beat_phase`, so its sound (`BeatCue`) falls on the pulse. The beat is as loud as the pulse is strong: nearly silent when the red first shows, at full volume just before death. It holds while the game is paused.
- `StatusScreenEffectDriver` maps `Conditions` (condition → intensity) to an effect and follows the strongest active one. It fades up (`FadeInTime`) when a condition starts or a stronger one takes over, and fades down (`FadeOutTime`) after one ends. This is how confusion shows a faint version of the poison overlay without a separate effect.
- `DarknessScreenEffectDriver` follows `PlayerLight`'s unlit-darkness signal (see [portable lights](stats-and-itemization.md#portable-light-equipment)).

Status sources never touch effects. An effect entry names the look it shows (`LastingEffect.Look`), and `BuffController` notifies observers whenever its activations change (see [status conditions](stats-and-itemization.md#buffs-and-status-conditions)). Poison potions, poisoned food and venom carry `poisoned`, Potions of Blindness `blinded` and Potions of Confusion `confused`, all under `scenes/buffs/conditions/`. Each overlay therefore appears exactly when its status applies; an unidentified potion or a poisoned apple reveals nothing before it is used. Curing blindness fades its overlay out.

To give a status a screen effect: create its look `.tres` under `scenes/buffs/conditions/`, set it on the entries that impose it, then add the condition to an existing driver's `Conditions`, or add the effect scene and a new `StatusScreenEffectDriver` to `screen_effects.tscn` and list the driver in `StatusDrivers`. No code is needed.

Two states act through actor components rather than screen effects: `ConfusionComponent` turns the hero's movement off course while Confused, and `SlowStatusComponent` halves the hero's speed while Slowed (Potions of Slowness).

## Harness

Run `scenes/debug/effects/screen_effect_harness.tscn` with F6. It runs the real gameplay scene, whose `Main` binds the player to its layer, and adds a panel:

- `1`–`4` or the buttons fade blindness, poison, near death or the curse in or out; the sliders set intensity directly.
- "Player health" sets the player's real health, exercising the near-death driver end to end.
- The "Apply …" buttons apply the real buffs of a Poison, Blindness, Confusion, Slowness and Healing potion. "Clear buffs" removes all buffs, so the drivers fade their effects out.

`ScreenEffectWiringTest` covers the same binding and triggers automatically. Check the shader look with the harness, because headless renders are blank.
