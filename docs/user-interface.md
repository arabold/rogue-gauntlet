# User interface

Status: theme, UI kit, front end, depth card, HUD with message feed, floor map, run menu (Gear, Pack, Notes, System, and Buy and Sell for a keeper's trade), death and confirmation implemented. The [UI redesign plan](specs/ui-system-plan.md) holds what remains (credits and settings), and the [logging plan](specs/logging-plan.md) the remaining diagnostic channels.

## Visual language

Storybook fantasy in the manner of recent Zelda remakes, cut to fit the chunky KayKit world: hand-carved warm-brown wood whose edges wander and chip, oversized gold curls that differ from corner to corner, recessed slots that glow ochre when filled and white when selected, a tone-on-tone scroll relief behind full-screen cards, and cream serif titles over curl-ended dividers. The hero stands in a dark oval wherever a screen presents them.

**Four rules shape every screen:**

1. **The game owns the screen.** The depth card and death cover the view. The floor map overlays the live game while held. The run menu is a screen of its own over the paused game.
2. **One grid.** Gaps are multiples of 8 px; screen margins are 32 px for the HUD, 64 px for menus and 128 px for the title column. Every text button is 320 × 64 whatever its label, 16 px from the next; icon buttons are 64 × 64.
3. **Few words.** Labels are one or two words; numbers and icons replace sentences.
4. **Three weights of chrome.** Use bare outlined text and icons for the HUD, a feathered shade or thin outline over the live game, and the carved frame (`FramePanel`) for death and confirmations. The header band titles full-screen lists such as Runs and carries the run menu's tabs. Gold marks what matters (the primary action, a filled slot, a title rule). The selection glow is white.

Fonts ship under `assets/fonts/` with their licenses (SIL OFL 1.1, recorded in [the asset manifest](../assets/ATTRIBUTIONS.json)): **Alegreya** (variable; ExtraBold titles, Bold buttons) for display text and **Alegreya Sans** (Bold, ExtraBold) for body text. The theme asks both for lining figures: their default old-style numerals read as letters in a HUD. The OFL requires each font's `OFL.txt` to ship with the game's credits.

## UI kit

`asset-studio/ui/ui_kit.py` renders every frame, plaque and ornament into `assets/ui-kit/` from signed distance fields lit by one top-left light, supersampled and filtered, so the art is the project's own (CC0) and changes by editing the generator, never the PNGs. Its `WOBBLE`, `CHUNK` and `ASYM` constants set how hand-cut, heavy and uneven the carving is.

| Piece | Use |
| --- | --- |
| `panel_frame` | carved frame with gold inlay and corner curls, translucent interior (9-slice 112) |
| `outline_frame`, `shade` | thin carved outline with small corner curls; feathered dark area (9-slice 64 and 56) |
| `button_*`, `button_primary_*` | wooden and gold plaques with end studs, in normal, hover, pressed and disabled states (9-slice 34 × 26) |
| `slot`, `slot_filled`, `slot_glow` | translucent recessed niche, its ochre filled state and the white selection glow (9-slice 26 and 40) |
| `card`, `ribbon`, `divider` | riveted translucent card, swallowtail tag and scroll-ended rule |
| `header_band`, `backdrop` | horizontally tiling carved header with scalloped curls and 88 px of clear space for a title; tiling scroll-relief backdrop |
| `tab_pennant` | dark swallowtail pennant with a gold hem that hangs from the top edge over the header band and marks the open tab (9-slice 44 sides, 8 top, 70 bottom); its two cloth tones are arguments of the generator |
| `arrow_left`, `arrow_right` | carved gold darts for carousels |
| `icon_*`, `coin` | chunky carved placeholders for the gear slots (helmet, armor, weapon, shield, ring, amulet, bolt); the gold "use" hand and "dodge" darts for touch; the gold coin |

The pieces are rendered at 1× for a 1080p canvas, so they soften slightly when the window scales well above that.

## Theme

`scenes/ui/theme.tres` is the project theme (`gui/theme/custom`), so every control inherits it. `asset-studio/godot/build_ui_theme.gd` writes it whole from the kit and the fonts: change a look there and rebuild (the script's header has the command), rather than editing the `.tres`. Screens pick a look with **Theme Type Variation** in the Inspector, never with per-node style, font, size or color overrides: each role has one look and one size everywhere (every plaque button is 320 × 64, every framed title a `TitleLabel`, every stat value a `ValueLabel`). Plain types keep their defaults:

- **Label:** cream body text with a thin ink outline and a soft drop shadow.
- **Button:** the wooden plaque; hover brightens it and its gold rim, pressing sinks it, and keyboard focus draws the white selection glow.
- **PanelContainer / Panel:** a quiet translucent backing without margins, because most panels here are layout wrappers (item slots, HUD groups).
- **PopupMenu, tooltips:** the inset card, padded clear of its corner rivets, with a lit bronze bar on the entry under the pointer or the keys; **embedded dialogs** (Window/AcceptDialog): the carved frame around title and content; **ProgressBar, scroll bars:** flat wood and bronze tones.

| Variation | Base | Use |
| --- | --- | --- |
| `DisplayLabel`, `TitleLabel`, `HeaderLabel` | Label | serif display text at 120, 64 and 44 px |
| `AccentLabel` | Label | gold serif text for values and names |
| `CaptionLabel`, `SmallCapsLabel`, `WarningLabel` | Label | muted body captions; small caps over values; error and status lines |
| `DangerTitleLabel` | Label | red serif title at the `TitleLabel` size (death screen) |
| `TagLabel` | Label | gold ribbon tag |
| `PrimaryButton` | Button | the screen's main action, a gold plaque |
| `ArrowButton` | Button | the kit's arrow as the button's icon, no plaque |
| `CardButton` | Button | card-sized choices such as run slots |
| `FramePanel`, `DangerPanel` | PanelContainer | carved frame with 96 px of padding; the death screen's red-stained frame |
| `ShadePanel`, `OutlinePanel` | PanelContainer | structure over the live game, kept for the touch HUD and unused so far: a feathered dark area with 56 px of padding; a thin carved outline |
| `CardPanel` | PanelContainer | a translucent inset card inside or over other UI |
| `SlotPanel`, `FilledSlotPanel` | PanelContainer | item niches: empty, and lit ochre for what is worn |
| `SlotButton`, `SlotGlowPanel` | Button, Panel | the button over a niche, which draws nothing; the white selection glow, which the slot shows behind its item |
| `MenuTabBar` | TabBar | the run menu's tab strip on the header band; the open tab sits on the pennant, which its stylebox draws past the band's scallops |
| `ValueLabel`, `BonusLabel` | Label | a stat's value in the serif; the gold bonus gear adds to it |
| `CountLabel` | Label | numbers on the game: bar values, stack counts, costs |
| `WorldLabel`, `CombatWorldLabel` | Label | floating text in the menu buttons' Alegreya serif: one size for item and enemy names, prompts, notices and objectives (32 px); combat numbers, larger because they vanish quickly (64 px) |
| `HealthBar`, `ManaBar` | ProgressBar | colored bar fills |
| `ThinBar`, `CooldownBar` | ProgressBar | a hairline gold bar and a dark progress overlay |

Enemy nameplates use one continuous frame around the HUD's red health fill. For enemies with health phases, straight vertical gaps divide the fill at the authored health thresholds. The segments drain from right to left as health falls. While an enemy's own state makes it [Vulnerable](combat-system.md#facing-and-sneak-attacks) (marked, frozen, staggered or held: `HurtBoxComponent.IsVulnerable`), the fill turns the orange of its damage numbers (the theme's `VulnerableHealthFill` variations) and the bar pulses, so the state reads without telling the two hues apart. Enemies with visible poise have a thin steel meter aligned under the health bar.

Native 3D text is a `WorldLabel3D` (`scenes/components/`): a `Label3D` takes no Control theme, so it reads its font, size and outline from the world-label variation its `ThemeTypeVariation` names, in the editor too, and keeps them read-only. Every world label draws at one pixel size (0.01 m), as the prompt's viewport sprite does, so text of one variation stands the same size everywhere: a 32 px `WorldLabel` is 0.32 m tall. Labels that are interface rather than action (prompts, names, health bars, notices) draw on the `interface` render layer (`VisualHelper.InterfaceRenderLayer`), which the debug **Hide interface** drops from the cameras; combat numbers stay on the default layer.

**Item icons** are the items' own models, shown by one scene in every slot (`scenes/ui/item_icon.tscn`, `ItemIcon`: run menu, HUD hand and quick slots). The icon is a little larger than its niche by its `Overhang`, so the model reaches over the edge, and its `Preview` viewport renders at twice the shown size so it stays sharp when the window scales up. `item_icon.gdshader` draws it with a soft dark halo around the silhouette, which stands it off the niche, a worn slot's gold or the game behind the HUD.

`HSeparator` draws the scroll-ended divider. `LoadingPips` (`scenes/ui/widgets/`) draws a row of hopping gold diamonds.

### Game palette

Every color that carries meaning in play lives in one table, `PALETTE` in `build_ui_theme.gd`. This covers bar fills, damage numbers, costs and refusals, item quality, element badges (fire, earth, air, water and arcane, which also tints the cast flare of a spell without an element), feed lines, floor warnings, weapon feedback, x-ray silhouettes and the floor map. The builder writes each entry as a color of the theme's `GamePalette` type and builds the theme's own labels and bars from the same entries. Code reads them through the static `GamePalette` (`scenes/ui/`), one property per entry it uses, each looked up once in play, plus lookups by quality, element, feed severity and threat tier. There are no color exports or scene copies: to change a color, edit the table and rebuild the theme. A missing entry means the theme was not rebuilt; it is reported once and drawn magenta. Reading the theme needs the engine, in the editor too, so plain-C# code holds no colors.

Shaders and VFX resources cannot read the theme, so they keep their colors in their materials. Each must stay inside its family's band, which `scripts/palette_audit.py` checks. Run from the project root, it prints:
- the palette;
- every saturated color in an element's or status's files that falls outside that family's band;
- every saturated color literal left in gameplay C#.

The meaning of each family and the recoloring under way are in the [color scheme plan](specs/color-scheme-plan.md).

## Front end

`MainMenu` lays its screens over `MenuStage` (`scenes/menu/stage/`): the dungeon's entrance room, assembled by the game's own `RoomAssembler` from a fixed seed, lit like a floor and seen from the game's diagonal, with a hero standing where a run begins and embers drifting through the air. The hero is a `HeroShowcase` (`scenes/player/showcase/`): the class's model wearing its starting kit through the game's own `BoneAttachmentManager`, idling and every few seconds doing something. On the stage that is one of its `Poses` (`ShowcasePose`: a clip, or several in turn) picked at random: a cheer, a look at something in its hand, a reach, picking something up, sitting down for a moment. Without poses, as in the run menu's Gear tab, it shows off what it carries instead: the held weapon's attack at that weapon's speed, a guard with a shield, a cheer otherwise. It follows an inventory, so equipping something shows at once with that item's flourish; it is never a `Player`. The stage keeps the hero right of center; the screens keep to a column on the left over a soft shade. The stage camera's own depth of field (`menu_camera_attributes.tres`) keeps the hero and their gear sharp while the room softens; it is independent of the gameplay [focus blur](screen-effects.md), and its focus distances follow the camera's distance and pitch.

- **Title:** the logo and one button column. The logo (`assets/ui-kit/title_logo.png`, from `asset-studio/ui/title_logo.py`) is a small ROGUE over a large GAUNTLET in chiselled gold with a sword standing behind the G: the display font's own letters turned into distance fields and lit like the kit, rendered at twice its shown size. **Continue** resumes the most recently saved run in progress and names it; without one it is hidden and **New Run** becomes the primary button. **Runs** appears once a slot holds a save.
- **New Run** opens the hero picker, and the run takes the first free slot. Only when all four slots hold runs does it then open Runs to choose one to replace, behind the confirmation; backing out returns to the hero.
- **Runs:** the four slots, so several runs can be played side by side, as `RunCard`s under the header band, each with the run's hero, class, depth and level and, in small type, when it was last saved. A run in progress continues; a fallen one opens its record on the death screen; a free slot starts a run there. A save from another version reads "Old save" and counts as free.
- **Choose Hero** (`CharacterPanel`): arrows either side of the class name, its `Tagline`, one row of stats, Back and Start. The stage shows the selected class.

## In-run screens

- **Touch camera** starts with 16 metres of visible height (desktop uses 20). Spread two fingers on the dungeon to zoom in, pinch to zoom out, or twist to orbit the hero. The camera stays centered on the hero. A 10° twist threshold filters incidental rotation while pinching. Tune `TouchSize` and `TwistThresholdDegrees` on the shared `GameCameraProfile`.
- **Android Back** opens System during gameplay. Pressing Android Back again on System saves and exits. A failed save leaves the menu open. The on-screen Back button still resumes play.
- **Touch scale** uses the root canvas so text, controls and hit areas scale together. Tune `gui/touch/phone_scale` (1.35 for landscape ratios of 1.7 and wider) and `gui/touch/tablet_scale` (1.15 for squarer screens) in `project.godot`. These are aspect ratios, independent of pixel density. World labels and health bars use the same factor through `ConstantScreenSize3D`. The scale is capped to keep at least 1568 × 800 logical pixels for save cards and the title screen. Inventory grids fit between the header and prompts while the action popup keeps full scale and extra padding. Launch with `-- --preview-touch` to exercise the complete touch layout on desktop.
- **Phone rendering** draws the 3D world at 67% resolution without MSAA (`scaling_3d/scale.mobile`, `msaa_3d.mobile` in `project.godot`), while the HUD stays at full resolution. Android frame pacing runs in `pipeline_forced_on` mode (`display/window/frame_pacing/android/swappy_mode=0`). Godot's default mode settles on the lowest rate it can always hold, which locked a Pixel 8a at 20 fps. On that phone these settings lift gameplay from 20 to 36–47 fps.
- **HUD** (`Hud`) keeps the message feed visible when the run menu opens. The level shield fills from the bottom with XP beside the health and mana bars. Its menu button opens Gear. Depth and gold sit at the top right. Interaction progress appears below the hero.
  - Desktop shows both hand slots and four quick slots at the bottom right. The main weapon has two bindings under one model. Keyboard and gamepad prompts follow the last input device. A gold sector drains behind the artwork during recharge.
  - Touch uses the same gold rims and weapon models with separate primary and secondary targets, a contextual hand, dodge and a native joystick. Pause below the shield opens System. Beside the map button, the pouch toggles a column of four quick slots. The column stays open through item use, menus and floor changes until toggled again. The debug menu floats top center in debug builds.

- **Floor map** (`FloorMapOverlay`): hold **Tab** to see an unframed map over the live game. The map follows the gameplay camera's rotation and fits the current floor's [explored walkable tiles](level-design.md#map-occlusion-and-fog-of-war) to the screen with a light translucent fill and hand-drawn walls. Fixed partitions such as prison cell walls use the same thin strokes and appear as their tiles are explored. The fill fades at open edges that lead into unexplored space, which stays blank until explored. A copper stroke shows each discovered closed door and disappears when it opens. A mint ring tracks the hero, blue arrows mark discovered stair landings, amber padlocks mark locked doors, and gold diamonds mark loose loot and unopened treasure chests in explored space. A [mapped floor](level-design.md#map-occlusion-and-fog-of-war) draws every room and corridor its passages reach, closed doors and stair landings included, explored or not, while its loot still waits to be seen and an undiscovered secret door stays wall; under Mind Vision, red dots mark every monster the hero is not kept from seeing (concealed ambushers and invisible monsters stay off).
- **Depth card** (`LoadingScreen`, `scenes/ui/loading/`): an autoload on canvas layer 128, so it survives scene changes and covers everything. It shows the destination ("Depth 3"), a divider, one tip from its exported `Tips` (a hint of ten words at most, never an exact number, starting at a random one and then cycling) and the pips. `GameSession` drives it for every floor load: starting or loading a game, and taking the stairs. `Cover` fades the card in and completes only once it has been drawn; the session then changes or reloads the scene. The first scene loads in the background. Floor generation pauses gameplay and yields between stages so the diamonds can animate. Individual main-thread stages can still hold a frame. The hero's arrival saves the run behind the card, then `Reveal` fades it out over the floor. A death while the card comes up reveals the floor the hero left; a floor that fails to generate returns to the menu, which dismisses the card. See [runs, saving and permadeath](run-lifecycle.md).
- **Run menu** (`RunMenu`, `scenes/ui/menu/`): one full screen over the paused, darkened game, with four tabs (Gear, Pack, Notes, System) on the header band beside the gold count; a keeper's trade shows Buy and Sell there instead. The inventory key opens Gear and the pause key System; Q and E turn the tabs; a dead hero cannot open it. Each tab is a `RunMenuTab` that says what it offers for the selection as `MenuPrompt`s. The footer shows read-only shortcuts for the current selection. Controller input switches the tabs to LB/RB, the quick slots to D-pad symbols and the footer to face buttons. The D-pad navigates the grid, so use the item popup to assign a quick slot. Touch hides the hints and keeps tabs, Back, items and quick slots tappable. Choosing a slot, with the accept key or a click of either button, opens a popup on it listing everything that can be done, the usual choice first and under the keys, so nothing happens before the player has seen what will. Where there is one thing to do (an empty worn slot, a scroll's target) choosing does it. Pointing at a slot selects it, as the arrow keys do, and the selected item's name and lines replace hover tooltips; they sit in a block of fixed height, so nothing moves as the selection changes.
  - **Gear** (`GearTab`): left, the seven worn slots in the hero's shape (helmet; main hand, armor, off hand; ring, amulet, ring) and above each hand its [load](weapon-attack-system.md#loads) while the hand's weapon takes one (a crossbow's loaded bolts, a wand's or staff's crystal), each empty slot showing its carved icon, a two-handed weapon filling both hands; beneath them the four attributes with what gear and buffs add in gold, then damage, armor and crit. Center, the hero as a `HeroShowcase` on the run's inventory, so it wears what is equipped and shows new gear off. Right, every wearable thing in the pack, then the bolt stacks and crystals, worn and loaded ones lit. Standing on a worn slot dims what does not fit it, and only that: the pointer crosses slots on its way to the list. **Choose** on an empty slot moves to the first thing that fits, and gear equipped from there goes into that slot. Otherwise gear goes where it belongs. **Switch** on a load moves to the first other stack or crystal its weapon takes, and **Load** or **Socket** there switches it. Prompts: Equip or Unequip; for what either hand can hold, Main Hand and Off Hand, and once it is worn Unequip and the other hand, so a weapon changes hands without coming off; Drop for what is not worn.
  - **Pack** (`PackTab`): left, one niche per place in the pack with its count, and the four quick slots; right, the selected item large with its name, stack count and lines. Prompts: Drink, Read or Eat (or Equip, with the same hand choice as Gear; Load for crossbow bolts; Socket for a crystal, or Main Hand and Off Hand when both hands hold a wand that takes it), a quick slot by its number key, the popup or a click on the quick slot, Drop. A consumable takes a moment to use, which the paused game cannot play, so using one closes the menu and the hero does it in the world. A scroll that needs a target turns the grid into a choice: what it cannot act on dims, the banner under the header says what it asks for, and choosing an item is the answer.
  - **Notes** (`NotesTab`): the run's log, every message the hero has seen, newest at the bottom and scrollable; see [message feed and notes](#message-feed-and-notes).
  - **System** (`SystemTab`): Resume and Save & Quit.
  - **Buy** and **Sell** (`BuyTab`, `SellTab`): a keeper's trade opens the run menu on these tabs with the run's own tabs hidden. They share the Pack's layout (`ItemGridTab`): left, the keeper's shelf or the pack; right, the selected item with a price line. See [shops](shops.md#trading) for the trading rules.
- **Death** (`DeathScreen`): the one carved frame in a run, naming the class and depth with level, gold and time beneath. The menu shows the same screen for a fallen run's card.
- **Confirmation** (`ConfirmDialog`): a carved frame with a short question, what is at stake, and two buttons; the safe answer holds the focus.

## Message feed and notes

The hero hears about the run the way a classic roguelike reports it: a short line per event, in the HUD's feed and in the run menu's Notes.

- **`GameLog`** (`scripts/logging/GameLog.cs`) is a plain static facade, not an autoload: it gates three channels and hands each entry to the registered sinks. The Player channel is on; Internal (developer narration) and Debug (event IDs with frame and game time) exist but are off and unused so far. Entries carry a category and a severity, which picks the line's color. The console sink prints every entry without markup; the HUD feed and the Notes tab register themselves for their scene lifetime. A sink that throws is detached with a warning instead of breaking gameplay. Logging holds no gameplay state, and entries do not travel through `SignalBus`.
- **`GameNarrator`** (a node in the HUD) is the one owner of player prose. It listens to `SignalBus` notifications that fire only after an operation committed: items used, equipped, unequipped, dropped, picked up or stolen, identity reveals, experience, level-ups, floor arrival and death, buffs starting and ending, and status lines from gameplay such as a spotted trap or secret door. Names come from the same identification-aware display names as the inventory, so a line never reveals more than the hero knows: an unknown potion reads "Drank small murky potion" and then "Small murky potion is Small Potion of Healing". Auto-equipping starting gear and restoring a save stay quiet.
- **Style:** item operations are short past-tense phrases with fitting verbs (wielded a weapon, put on a ring, drank, ate, read); statuses read as classic roguelike sentences ("You feel much worse."). Currency and experience use plain words.
- **Feed** (`HudMessageFeed`): new lines arrive at the bottom, identical consecutive lines merge with a repeat count, and each fades after a few seconds; colors, durations and line count are Inspector exports.
- **Notes** (`NotesTab`): the run's player history, capped at the newest few hundred lines, saved with the run (`SaveGame.Notes`) and restored without replaying the feed.

The debug menu still carries its earlier per-node styles and picks up only the theme's fonts and defaults.
