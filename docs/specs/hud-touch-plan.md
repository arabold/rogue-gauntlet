# Landscape touch HUD implementation plan

Implemented and playtested on a Pixel 8a, including pinch zoom and rotation. Remaining device checks cover cutout clearance, suspend and resume, and iPhone playtesting.

The [in-run HUD](../user-interface.md#in-run-screens) already owns the readouts, slots and interaction progress. Add a touch layout to that HUD so the hero receives the same gameplay actions from either layout. Use the mockup as a placement reference. The desktop HUD defines the shipping components, artwork, typography and feedback in both layouts. Apply general readability and feedback improvements to the shared components.

![Landscape HUD with the map and inventory beside gold and four quick slots expanded below inventory](hud_touch_inventory.png)

## 1. Steering and layout

Keep one set of nodes in `scenes/ui/hud.tscn`. Have `Hud.cs` select the arrangement on touchscreen devices, with an Inspector override for preview. Lay out the hand panels around the attack button. On phones, start with the quick slots collapsed. Keep the same vitals, depth, gold, feed and interaction progress controls. Start with desktop theme metrics and adjust anchors, spacing and hit areas for landscape reach, safe-area insets and legibility.

Place a fixed Godot 4.7 `VirtualJoystick` in the lower-left region. Bind the native stick to `touch_move_left`, `touch_move_right`, `touch_move_up` and `touch_move_down` with a radial deadzone on the stick. The separate bindings let the native stick release its input without clearing a held physical direction. Keep its input rectangle local to the stick so the rest of the screen accepts other fingers.

    VirtualJoystick → movement InputMap actions
      → InputComponent._PhysicsProcess → camera-relative direction and analog magnitude
        → existing player movement

Verify partial and full deflection, diagonals, release to rest and desktop movement. Preview the scene on wide and short landscape viewports with safe-area insets.

## 2. Right-thumb controls

| Position | InputMap action | Behavior |
| --- | --- | --- |
| Main hand at thumb rest | primary_action | Preserve press and hold |
| Secondary action to the left | secondary_action | One secondary press |
| Off hand above-left | offhand_action | Preserve offhand press, hold and release |
| Chevrons immediately above-right | dodge | One dodge per press |
| Gold hand higher in the cluster | interact | Show for an actionable focused offer and through its active interaction. Release cancels a channel |
| Four slots revealed by the pouch | quick_item_1 through quick_item_4 | Match the assigned item, count and cooldown |

Keep `HandActionPanel` responsible for both main-hand actions and the offhand panel responsible for its equipped action. Lay out the main hand's two action affordances separately for thumb reach. Both use the panel's existing action state, including individual cooldowns, loaded bolts and mana costs. The offhand reflects the equipped item and available action, including spells. Use the same four `ActionContainer` instances with their `ItemIcon`, quantities, depletion and cooldown indicators in either arrangement.

Use the existing slot treatment with a circular theme variation for the round controls. Keep the quick slots rectangular. Use the kit's dodge and hand icons in the same treatment. Bind touch presses to the visible controls with input-only multitouch hit areas (Godot `TouchScreenButton` with an explicit shape). Hide keyboard glyphs in touch mode. Keep each finger's press through release or cancellation and keep dodge in place when the hand disappears. The native joystick supplies the new visual control.

    TouchScreenButton → InputMap action → InputComponent → PlayerInputController
      → existing weapon, offhand, dodge, quick-item or interaction path

Expose actionable focus from `PlayerInteractionController.SetFocusedNode` as a read-only boolean. Refresh it when the offer changes on the same target as well as when focus moves. The HUD reads it from the current player. The focused offer drives hand availability. Keep blocked-reason feedback and the existing interaction progress display. Suppress the keyboard interaction glyph in touch mode.

Compare both layouts with the same equipped crossbow, offhand spell and depleted quick-item stack. Check the item previews, counts, costs, availability and cooldowns after changing equipment. Test simultaneous steering and attack, held guard while steering, attack-to-dodge, quick-slot consumption and cooldown, and releasing either finger first. Test a blocked door becoming actionable while focused and an interrupted hold interaction.

## 3. Menu, quick items and map

Make the upper-left level badge tappable across its full area. Keep the level number and give it a small menu cue. Open Gear through the existing run-menu entry checks and pause flow. Make the menu’s close action reachable by touch while the HUD is hidden.

Place the folded map and inventory pouch side by side immediately to the right of gold, with the pouch at the far right inside the safe area. A tap on the pouch reveals the four existing quick slots in a single column directly beneath it, slot 1 first. Reserve enough vertical space for slot 4 to clear the combat hit areas on the shortest supported landscape viewport. A second, distinct tap selects a usable slot and collapses the column. Tapping the pouch again dismisses it. Empty or unavailable slots retain their normal feedback. The opening touch cannot activate an item. The game stays live while choosing. Keep the desktop quick slots directly accessible.

Tap the map button to toggle the existing `FloorMapOverlay` over live gameplay. Share its eligibility and dismissal checks with the desktop hold-to-view binding. Keep the map button reachable above the overlay. Opening the map or run menu dismisses the quick slots. Pause, focus loss and HUD teardown reset transient touch state.

Verify opening and closing Gear without a keyboard, both map input modes, and selecting a potion while steering under pressure. Check the two-tap cost on a physical phone before settling the layout.

## 4. Interruptions and device acceptance

Tie touch visibility and input ownership to the HUD's pause, loading, death and scene-exit lifecycle. Clear touch-held actions on interruption and require fresh touches on return. Exercise cancellation on the native joystick and buttons before adding any explicit cleanup they need. Check that touch-to-mouse emulation cannot trigger a second action or click through a menu.

The approved layout has no pause button. Extend the window-close save path in `GameSession._Notification` to handle application suspension for an active run, using the existing interrupted-save rules. Preserve a pre-existing menu pause across resume. Verify on a physical phone by backgrounding during movement or a held action, resuming, and separately terminating the suspended app and continuing the saved run.

Run Debug and ExportRelease builds, import the scenes, and run focused GdUnit4 input and interaction regressions with an isolated test temp directory. On a phone, check two-thumb reach, cutout clearance, overlay contrast on lit floors, and idle controls after interruption.
