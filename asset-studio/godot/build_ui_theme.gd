extends SceneTree
## Builds the project theme, res://scenes/ui/theme.tres, from the rendered UI kit (assets/ui-kit) and the fonts:
## every default look and Theme Type Variation the interface picks from (see docs/user-interface.md). The theme is
## written whole each time and keeps its UID, so change a look here and rebuild rather than editing the .tres:
##   .agents/skills/godot-mcp/scripts/godot.sh --headless --path "$PWD" --script asset-studio/godot/build_ui_theme.gd
## Run the kit generator first when a look needs a new piece (asset-studio/ui/ui_kit.py, or painted_kit.py for the run
## menu's painted ones), then import.

const PATH := "res://scenes/ui/theme.tres"
const UID := "uid://b0hdi5gdamdfw"
const KIT := "res://assets/ui-kit/"

const INK := Color("120b06")
const RECESS := Color("18110b")
const BRONZE := Color("6b4a22")
const MUTED := Color("cdbb9a")
const GOLD_TEXT := Color("3a2408")
const SHADOW := Color(0, 0, 0, 0.6)
## Words carved into the run menu's wooden plank, on plaques and on the quiet buttons under them.
const PLANK_TEXT := Color("ecd9b2")
const QUIET_TEXT := Color("d9c7a2")
const PAGE_MUTED := Color("b9a98a")

## Every color that carries meaning in play, by meaning (docs/specs/color-scheme-plan.md). Each entry becomes a color
## of the theme's GamePalette type, which code reads through GamePalette (scenes/ui/GamePalette.cs), and the labels and
## bars below are built from the same entries. Shaders and VFX resources cannot read the theme; scripts/palette_audit.py
## lists their colors against these entries.
const PALETTE := {
	# The interface's own text and accents.
	"ui_cream": Color("f7ecd2"),
	"ui_gold": Color("e9c06a"),
	"gold_glint": Color("fff1c1"),
	"gold_shadow": Color("875022"),
	"gold_edge": Color("402412"),
	"harm_text": Color("ff8f7a"),
	"good_text": Color("a9d98a"),
	# Bars. A Vulnerable monster's health fill takes the Vulnerable orange; its poise meter is defense steel.
	"health_fill": Color("c8322b"),
	"mana_fill": Color("2f6fd6"),
	"vulnerable_fill": Color("e0761e"),
	"poise_fill": Color("d6d9e0"),
	# Floating combat numbers, by outcome.
	"number_damage": Color(1, 0.97, 0.92),
	"number_critical": Color(1, 0.82, 0.2),
	"number_vulnerable": Color("ff8c33"),
	"number_defended": Color(0.7, 0.72, 0.78),
	"number_evaded": Color(0.6, 0.82, 1),
	# Costs, refusals and item lines.
	"mana_text": Color("8fb8ff"),
	"refusal": Color(1, 0.35, 0.35),
	"cursed_text": Color("e05252"),
	"uncursed_text": Color(0.7, 0.7, 0.7),
	# Item quality and loot.
	"quality_poor": Color("8f8f8f"),
	"quality_neutral": Color("dfe4ea"),
	"quality_magic": Color("4caf50"),
	"quality_rare": Color("3b82f6"),
	"quality_unique": Color("ff8c1f"),
	"loot_gold": Color("ffcf40"),
	# Element badge tints.
	"element_fire": Color("ff5a24"),
	"element_water": Color("1a8ad6"),
	"element_air": Color("b0f2e4"),
	"element_earth": Color("b8915a"),
	# Arcane, the element nothing resists; also the cast flare of a spell without an element.
	"element_arcane": Color("9e59f2"),
	"element_poison": Color("9ccc2e"),
	# Message feed lines.
	"feed_info": Color(0.89, 0.91, 0.94),
	"feed_discovery": Color(0.22, 0.74, 0.97),
	"feed_experience": Color(0.75, 0.52, 0.99),
	"feed_gold": Color(0.98, 0.8, 0.08),
	"feed_pickup": Color(0.43, 0.91, 0.72),
	"feed_equipment": Color(0.58, 0.77, 0.99),
	"feed_warning": Color(0.98, 0.57, 0.24),
	"feed_error": Color(0.97, 0.44, 0.44),
	"feed_keyword": Color(1, 1, 1),
	# Floor warnings, by whether a block holds: yellow it does, red it does not (Heavy breaks the guard, Unblockable
	# passes it, a gaze is escaped by turning away); whether a red attack can be parried is learned per monster.
	"warning_blockable": Color("ffe14d"),
	"warning_unblockable": Color("ff3b2e"),
	# Weapon feedback and silhouettes.
	"hit_flash": Color(1, 0.42, 0.3),
	# A critical or Vulnerable weapon hit's flash: a pale gold beside the critical number's. Spell hits flash in their element.
	"hit_flash_emphasis": Color(1, 0.88, 0.45),
	"swoosh": Color(0.65, 0.9, 1, 0.7),
	"swoosh_slam": Color(0.92, 0.86, 0.74, 0.85),
	"xray_hostile": Color(1, 0.32, 0.32, 0.85),
	# The floor map: terrain, then markers.
	"map_floor": Color(0.94, 0.83, 0.65, 0.31),
	"map_lake": Color(0.24, 0.52, 0.64, 0.36),
	"map_lava": Color(0.92, 0.34, 0.12, 0.42),
	"map_shore": Color(0.95, 0.83, 0.63, 0.36),
	"map_outline": Color(0.95, 0.83, 0.63, 0.76),
	"map_ink": Color(0.075, 0.06, 0.045, 0.88),
	"map_closed_door": Color(1, 0.62, 0.43, 0.97),
	"map_hero": Color(0.74, 1, 0.88),
	"map_stairs": Color(0.74, 0.9, 1),
	"map_lock": Color(1, 0.66, 0.43),
	"map_loot": Color(1, 0.86, 0.51, 0.89),
}

## Every gap between controls, in px: the theme's own default and the steps beside it, each a variation for rows,
## columns, grids and flows. tests/UiSpacingTest.cs keeps hand-typed gaps out of the scenes.
const DEFAULT_GAP := 8
const GAPS := {
	"GapNone": 0,
	"GapTight": 4,
	"GapWide": 16,
	"GapLarge": 24,
	"GapSection": 40,
}
## The room a MarginContainer leaves around its content: left, top, right, bottom.
const MARGINS := {
	"PadSmall": Vector4i(8, 8, 8, 8),
	"PadMedium": Vector4i(16, 16, 16, 16),
	"PadSides": Vector4i(16, 0, 16, 0),
	# The content of a page's sheet.
	"SheetMargin": Vector4i(48, 32, 48, 32),
	# A sheet that scrolls: its bar stands halfway between the content, which ends at the gutter, and the frame.
	"ScrollSheetMargin": Vector4i(48, 32, 24, 32),
	"ScrollGutter": Vector4i(0, 0, 24, 0),
}

var display: FontVariation
var display_semi: FontVariation
var body: FontVariation
var body_strong: FontVariation


func _init() -> void:
	var theme := Theme.new()
	var tag := TextServerManager.get_primary_interface().name_to_tag("wght")
	var alegreya: FontFile = load("res://assets/fonts/alegreya/Alegreya-Variable.ttf")
	# Both families default to old-style figures, which read as letters in a HUD ("1" as "I", "0" as "o"): every
	# font asks for lining figures instead.
	var lining := {TextServerManager.get_primary_interface().name_to_tag("lnum"): 1}
	display = FontVariation.new()
	display.base_font = alegreya
	display.variation_opentype = {tag: 800}
	display.opentype_features = lining
	display_semi = FontVariation.new()
	display_semi.base_font = alegreya
	display_semi.variation_opentype = {tag: 700}
	display_semi.opentype_features = lining
	body = FontVariation.new()
	body.base_font = load("res://assets/fonts/alegreya-sans/AlegreyaSans-Bold.ttf")
	body.opentype_features = lining
	body_strong = FontVariation.new()
	body_strong.base_font = load("res://assets/fonts/alegreya-sans/AlegreyaSans-ExtraBold.ttf")
	body_strong.opentype_features = lining

	theme.default_font = body
	theme.default_font_size = 28

	_spacing(theme)
	_labels(theme)
	_buttons(theme)
	_front_end(theme)
	_panels(theme)
	_bars(theme)
	_scrollbars(theme)
	_settings(theme)
	_popups(theme)
	_windows(theme)
	_painted(theme)
	for entry: String in PALETTE:
		theme.set_color(entry, "GamePalette", PALETTE[entry])

	var error := ResourceSaver.save(theme, PATH)
	# The saver writes no header UID for a fresh resource; project.godot's gui/theme/custom references this one.
	var text := FileAccess.get_file_as_string(PATH)
	var file := FileAccess.open(PATH, FileAccess.WRITE)
	file.store_string(text.replace('[gd_resource type="Theme" format=3]', '[gd_resource type="Theme" format=3 uid="%s"]' % UID))
	file.close()
	print("saved %s: %s" % [PATH, error_string(error)])
	quit()


## A 9-slice from the kit: `slice` is the texture margin, `content` the inner padding (left, top, right, bottom).
func kit(name: String, slice: Vector4, content: Vector4, tint := Color.WHITE) -> StyleBoxTexture:
	var box := StyleBoxTexture.new()
	box.texture = load(KIT + name + ".png")
	box.texture_margin_left = slice.x
	box.texture_margin_top = slice.y
	box.texture_margin_right = slice.z
	box.texture_margin_bottom = slice.w
	box.content_margin_left = content.x
	box.content_margin_top = content.y
	box.content_margin_right = content.z
	box.content_margin_bottom = content.w
	box.modulate_color = tint
	return box


## The highlight of a focused piece, which repeats that piece's outline: its texture is the piece's with 12 px more on
## every side (FOCUS_PAD in ui_kit.py), so the same slice and that much expansion lay it exactly over the piece. `inset`
## is how far the control showing it sits inside the piece.
func focus(name: String, slice: Vector4, inset := 0) -> StyleBoxTexture:
	var box := kit(name + "_focus", slice + Vector4(12, 12, 12, 12), Vector4(0, 0, 0, 0))
	box.set_expand_margin_all(12 + inset)
	return box


## A button's own words: `lit` is their color while it is hovered, pressed or focused.
func _lettering(theme: Theme, type: String, size: int, color: Color, lit: Color, outline: int) -> void:
	theme.set_font("font", type, display_semi)
	theme.set_font_size("font_size", type, size)
	theme.set_color("font_color", type, color)
	for state in ["font_hover_color", "font_pressed_color", "font_focus_color", "font_hover_pressed_color"]:
		theme.set_color(state, type, lit)
	theme.set_color("font_outline_color", type, INK)
	theme.set_constant("outline_size", type, outline)


func _spacing(theme: Theme) -> void:
	for box in ["HBoxContainer", "VBoxContainer"]:
		theme.set_constant("separation", box, DEFAULT_GAP)
	for grid in ["GridContainer", "HFlowContainer", "VFlowContainer"]:
		_gaps(theme, grid, DEFAULT_GAP, DEFAULT_GAP)
	for step: String in GAPS:
		theme.set_type_variation(step, "Container")
		theme.set_constant("separation", step, GAPS[step])
		_gaps(theme, step, GAPS[step], GAPS[step])
	# Columns of readouts stand apart while their rows stay together.
	theme.set_type_variation("GapColumns", "GridContainer")
	_gaps(theme, "GapColumns", GAPS.GapSection, GAPS.GapTight)
	for pad: String in MARGINS:
		var room: Vector4i = MARGINS[pad]
		theme.set_type_variation(pad, "MarginContainer")
		for side: Array in [["left", room.x], ["top", room.y], ["right", room.z], ["bottom", room.w]]:
			theme.set_constant("margin_" + side[0], pad, side[1])


func _gaps(theme: Theme, type: String, across: int, down: int) -> void:
	theme.set_constant("h_separation", type, across)
	theme.set_constant("v_separation", type, down)


func _labels(theme: Theme) -> void:
	theme.set_constant("line_spacing", "Label", GAPS.GapTight)
	theme.set_color("font_color", "Label", PALETTE.ui_cream)
	theme.set_color("font_outline_color", "Label", INK)
	theme.set_color("font_shadow_color", "Label", SHADOW)
	theme.set_constant("outline_size", "Label", 4)
	theme.set_constant("shadow_offset_y", "Label", 2)

	# The type scale: display, title and heading in the serif; body, captions and small caps in the sans.
	_label_variation(theme, "DisplayLabel", display, 120, PALETTE.ui_cream, 10)
	_label_variation(theme, "TitleLabel", display, 64, PALETTE.ui_cream, 8)
	_label_variation(theme, "HeaderLabel", display, 44, PALETTE.ui_cream, 6)
	_label_variation(theme, "AccentLabel", display, 32, PALETTE.ui_gold, 5)
	_label_variation(theme, "CaptionLabel", body, 24, MUTED, 4)
	_label_variation(theme, "SmallCapsLabel", body_strong, 20, MUTED, 4)
	_label_variation(theme, "DangerTitleLabel", display, 64, PALETTE.harm_text, 8)
	_label_variation(theme, "WarningLabel", body_strong, 24, PALETTE.harm_text, 4)
	# A stat's value in the serif.
	_label_variation(theme, "ValueLabel", display, 30, PALETTE.ui_cream, 5)
	# Numbers on the game: bar values, stack counts and costs.
	_label_variation(theme, "CountLabel", body_strong, 22, PALETTE.ui_cream, 5)
	# Floating world text in the menu buttons' serif. All of it, item and enemy names, prompts, notices and objectives,
	# shares one size; combat numbers are larger because they vanish within a second.
	_world_label_variation(theme, "WorldLabel", 32, 8)
	_world_label_variation(theme, "CombatWorldLabel", 64, 16)


func _label_variation(theme: Theme, name: String, font: Font, size: int, color: Color, outline: int) -> void:
	theme.set_type_variation(name, "Label")
	theme.set_font("font", name, font)
	theme.set_font_size("font_size", name, size)
	theme.set_color("font_color", name, color)
	theme.set_constant("outline_size", name, outline)


## A WorldLabel3D reads its variation's items straight from the theme, which follows no variation chain, so every
## world variation carries its font, size and outline itself.
func _world_label_variation(theme: Theme, name: String, size: int, outline: int) -> void:
	_label_variation(theme, name, display_semi, size, Color.WHITE, outline)
	theme.set_color("font_outline_color", name, INK)


func _buttons(theme: Theme) -> void:
	# The default is a flat box for the debug tools' many small buttons; the game's own pick a plaque.
	for look: Array in [["normal", Color("3a2c22", 0.9)], ["hover", Color("55412f", 0.95)], ["pressed", Color("6b4a22")],
			["hover_pressed", Color("7a5628")], ["disabled", Color("3a2c22", 0.45)]]:
		var box := _patch(look[1], 3)
		box.content_margin_left = 14
		box.content_margin_right = 14
		box.content_margin_top = 5
		box.content_margin_bottom = 7
		theme.set_stylebox(look[0], "Button", box)
	var outline := _patch(Color.TRANSPARENT, 3)
	outline.set_border_width_all(2)
	outline.border_color = PALETTE.ui_gold
	theme.set_stylebox("focus", "Button", outline)
	_lettering(theme, "Button", 32, PALETTE.ui_cream, PALETTE.ui_cream, 4)
	theme.set_color("font_disabled_color", "Button", Color(MUTED, 0.5))

	# Carousel arrows: the kit's carved dart as the button's icon, with no plaque behind it.
	theme.set_type_variation("ArrowButton", "Button")
	for state in ["normal", "hover", "pressed", "hover_pressed", "disabled"]:
		theme.set_stylebox(state, "ArrowButton", StyleBoxEmpty.new())
	# The dart has its own shape, so it brightens instead of wearing an outline.
	theme.set_stylebox("focus", "ArrowButton", StyleBoxEmpty.new())
	theme.set_color("icon_normal_color", "ArrowButton", Color(0.86, 0.86, 0.86))
	theme.set_color("icon_hover_color", "ArrowButton", Color(1.2, 1.2, 1.2))
	theme.set_color("icon_focus_color", "ArrowButton", Color(1.2, 1.2, 1.2))
	theme.set_color("icon_pressed_color", "ArrowButton", Color(0.7, 0.7, 0.7))

	# Item niches: the slot's panel draws the niche and the item reaches over it, so the button on top draws nothing.
	# The selection highlight is a panel of its own (SlotGlowPanel) that the slot shows behind the item.
	theme.set_type_variation("SlotButton", "Button")
	for state in ["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"]:
		theme.set_stylebox(state, "SlotButton", StyleBoxEmpty.new())
	theme.set_type_variation("SlotGlowPanel", "Panel")
	theme.set_stylebox("panel", "SlotGlowPanel", focus("slot", Vector4(26, 26, 26, 26), 8))

	# The run menu's tab strip on the header plank: serif words, the open one cream on the painted pennant, which hangs
	# from the top edge past the plank's trim: the stylebox draws that far below the tab.
	theme.set_type_variation("MenuTabBar", "TabBar")
	var tab := kit("menu_pennant", Vector4.ZERO, Vector4(34, 0, 34, 0))
	tab.expand_margin_top = 22
	tab.expand_margin_bottom = 76
	tab.expand_margin_left = -4
	tab.expand_margin_right = -4
	var closed := StyleBoxEmpty.new()
	closed.content_margin_left = 34
	closed.content_margin_right = 34
	for state in ["tab_unselected", "tab_hovered", "tab_disabled"]:
		theme.set_stylebox(state, "MenuTabBar", closed)
	theme.set_stylebox("tab_selected", "MenuTabBar", tab)
	theme.set_stylebox("tab_focus", "MenuTabBar", StyleBoxEmpty.new())
	theme.set_font("font", "MenuTabBar", display_semi)
	theme.set_font_size("font_size", "MenuTabBar", 40)
	for state in ["font_unselected_color", "font_disabled_color"]:
		theme.set_color(state, "MenuTabBar", PLANK_TEXT)
	for state in ["font_hovered_color", "font_selected_color"]:
		theme.set_color(state, "MenuTabBar", PALETTE.gold_glint)
	theme.set_color("font_outline_color", "MenuTabBar", INK)
	theme.set_constant("outline_size", "MenuTabBar", 5)
	# A tab's icon is a small marker beside its title, not the 96 px its picture is stored at.
	theme.set_constant("icon_max_width", "MenuTabBar", 30)
	# Back stands on the same plank in the same lettering.
	theme.set_type_variation("PlankButton", "Button")
	for state in ["normal", "hover", "pressed", "hover_pressed", "disabled", "focus"]:
		theme.set_stylebox(state, "PlankButton", StyleBoxEmpty.new())
	_label_variation(theme, "PlankButtonLabel", display_semi, 38, PLANK_TEXT, 5)
	_lettering(theme, "PlankButton", 38, PLANK_TEXT, PALETTE.gold_glint, 5)

	# A save slot: a wooden board that wears a golden frame while it is chosen.
	theme.set_type_variation("CardButton", "Button")
	var corner := Vector4(56, 56, 56, 56)
	for look: Array in [["normal", Color.WHITE], ["hover", Color(1.15, 1.12, 1.08)], ["pressed", Color(0.85, 0.8, 0.75)],
			["hover_pressed", Color(0.85, 0.8, 0.75)], ["disabled", Color(0.7, 0.7, 0.7)]]:
		theme.set_stylebox(look[0], "CardButton", kit("run_card", corner, corner, look[1]))
	theme.set_stylebox("focus", "CardButton", kit("run_card_selected", corner, corner))


## The gate and journal pages use the same metal, ink and lettering as the HUD at a larger touch scale.
func _front_end(theme: Theme) -> void:
	_painted_plaque(theme, "PlayButton", "plaque_primary_large", 88, GOLD_TEXT, 0, 56)
	_painted_plaque(theme, "MenuPlaque", "plaque_normal_large", 68, PALETTE.ui_cream, 4, 42)
	_label_variation(theme, "PlayLabel", display, 56, GOLD_TEXT, 0)
	_label_variation(theme, "PlayCaption", body, 34, GOLD_TEXT, 0)
	for type in ["PlayLabel", "PlayCaption"]:
		theme.set_color("font_shadow_color", type, Color.TRANSPARENT)
	_label_variation(theme, "PageTitle", display, 54, PALETTE.ui_cream, 5)
	_label_variation(theme, "HeroName", display, 68, PALETTE.ui_gold, 5)
	_label_variation(theme, "MenuText", body, 34, PALETTE.ui_cream, 3)
	_label_variation(theme, "MenuCaption", body_strong, 28, MUTED, 3)
	_label_variation(theme, "MenuAccent", body_strong, 32, PALETTE.ui_gold, 3)
	_label_variation(theme, "MenuValue", display, 40, PALETTE.ui_cream, 4)
	theme.set_type_variation("MenuLink", "ArrowButton")
	theme.set_font("font", "MenuLink", display)
	theme.set_font_size("font_size", "MenuLink", 43)
	theme.set_constant("icon_max_width", "MenuLink", 54)
	theme.set_constant("h_separation", "MenuLink", 18)
	# A link has no outline to follow: the focused one turns gold over a fading underline.
	var underline := StyleBoxTexture.new()
	underline.texture = load(KIT + "link_focus.png")
	theme.set_stylebox("focus", "MenuLink", underline)
	theme.set_color("font_focus_color", "MenuLink", PALETTE.ui_gold)
	theme.set_color("font_hover_color", "MenuLink", PALETTE.ui_gold)
	theme.set_color("font_pressed_color", "MenuLink", PALETTE.ui_gold)
	theme.set_type_variation("PennantButton", "Button")
	# A focused flag lights up as a whole, swallowtail included.
	for look in [["normal", Color.WHITE], ["hover", Color(1.25, 1.25, 1.25)], ["pressed", Color(0.8, 0.8, 0.8)],
			["hover_pressed", Color(0.8, 0.8, 0.8)], ["focus", Color(1.7, 1.6, 1.5)]]:
		var flag := kit("title_pennant", Vector4.ZERO, Vector4(30, 12, 30, 6), look[1])
		flag.expand_margin_bottom = 62
		theme.set_stylebox(look[0], "PennantButton", flag)
	theme.set_constant("icon_max_width", "PennantButton", 32)
	# One of two outputs: the chosen one is the golden plaque.
	_painted_plaque(theme, "OutputButton", "plaque_plain", 22, PALETTE.ui_gold, 0, 34)
	for state in ["pressed", "hover_pressed"]:
		theme.set_stylebox(state, "OutputButton", _plaque_box("plaque_plain_gold", 22))
		theme.set_color("font_" + state + "_color", "OutputButton", GOLD_TEXT)
	var line := StyleBoxLine.new()
	line.vertical = true
	line.color = Color(PALETTE.ui_gold, 0.4)
	line.thickness = 2
	theme.set_type_variation("MenuSeparator", "VSeparator")
	theme.set_stylebox("separator", "MenuSeparator", line)


func _panels(theme: Theme) -> void:
	# PanelContainer is mostly a layout wrapper here (item slots, HUD groups), so the default is a quiet backing
	# without margins; framed windows opt in to FramePanel.
	var backing := StyleBoxFlat.new()
	backing.bg_color = Color(INK, 0.55)
	backing.set_corner_radius_all(6)
	theme.set_stylebox("panel", "PanelContainer", backing)
	theme.set_stylebox("panel", "Panel", backing)

	var frame := Vector4(112, 112, 112, 112)
	var inside := Vector4(104, 96, 104, 104)
	theme.set_type_variation("FramePanel", "PanelContainer")
	theme.set_stylebox("panel", "FramePanel", kit("panel_frame", frame, inside))
	theme.set_type_variation("DangerPanel", "PanelContainer")
	theme.set_stylebox("panel", "DangerPanel", kit("panel_frame", frame, inside, Color(1.25, 0.62, 0.55)))
	# In-game structure: a feathered dark area, and a thin carved outline that groups without walling in.
	theme.set_type_variation("ShadePanel", "PanelContainer")
	theme.set_stylebox("panel", "ShadePanel", kit("shade", Vector4(56, 56, 56, 56), Vector4(56, 56, 56, 56)))
	theme.set_type_variation("OutlinePanel", "PanelContainer")
	theme.set_stylebox("panel", "OutlinePanel", kit("outline_frame", Vector4(64, 64, 64, 64), Vector4(36, 32, 36, 32)))
	# Item slots for the HUD and inventory slices: a recessed niche.
	theme.set_type_variation("SlotPanel", "PanelContainer")
	theme.set_stylebox("panel", "SlotPanel", kit("slot", Vector4(26, 26, 26, 26), Vector4(8, 8, 8, 8)))
	# The quality color inside a niche's lip: the slot's own interior in white, drawn from its content box 8 px in.
	theme.set_type_variation("SlotTintPanel", "Panel")
	var tint := kit("slot_tint", Vector4(26, 26, 26, 26), Vector4(0, 0, 0, 0))
	tint.set_expand_margin_all(8)
	theme.set_stylebox("panel", "SlotTintPanel", tint)
	theme.set_type_variation("GildedSlotPanel", "PanelContainer")
	theme.set_stylebox("panel", "GildedSlotPanel", kit("slot_gilded", Vector4(26, 26, 26, 26), Vector4(8, 8, 8, 8)))

	theme.set_type_variation("RoundSlotPanel", "SlotPanel")
	var round_slot := _round_control(Color(INK, 0.84), PALETTE.gold_edge)
	theme.set_stylebox("panel", "RoundSlotPanel", round_slot)
	var shortcut := _round_control(INK, PALETTE.gold_shadow.lightened(0.18))
	shortcut.set_corner_radius_all(7)
	shortcut.set_border_width_all(2)
	theme.set_stylebox("key", "ActionShortcut", shortcut)
	theme.set_stylebox("normal_joystick", "VirtualJoystick", round_slot)
	theme.set_stylebox("pressed_joystick", "VirtualJoystick", _round_control(Color(INK, 0.85), Color(MUTED, 0.76)))
	theme.set_stylebox("normal_tip", "VirtualJoystick", _round_control(Color("46372a"), Color(MUTED, 0.60)))
	theme.set_stylebox("pressed_tip", "VirtualJoystick", _round_control(Color("5b4834"), Color(MUTED, 0.85)))

	# The backdrop under a dialog keeps the page it asks about readable.
	var dim := StyleBoxFlat.new()
	dim.bg_color = Color(INK, 0.6)
	theme.set_type_variation("DimPanel", "Panel")
	theme.set_stylebox("panel", "DimPanel", dim)

	theme.set_stylebox("separator", "HSeparator", kit("divider", Vector4(80, 0, 80, 0), Vector4(0, 20, 0, 20)))
	theme.set_constant("separation", "HSeparator", 40)


func _round_control(fill: Color, rim: Color) -> StyleBoxFlat:
	var box := StyleBoxFlat.new()
	box.bg_color = fill
	box.border_color = rim
	box.set_border_width_all(3)
	box.set_corner_radius_all(256)
	box.corner_detail = 16
	return box


func _bars(theme: Theme) -> void:
	var track := _bar_track()
	theme.set_stylebox("background", "ProgressBar", track)
	theme.set_stylebox("fill", "ProgressBar", _bar_fill(Color("c99a42")))
	theme.set_font("font", "ProgressBar", body_strong)
	theme.set_color("font_color", "ProgressBar", PALETTE.ui_cream)
	theme.set_color("font_outline_color", "ProgressBar", INK)
	theme.set_constant("outline_size", "ProgressBar", 4)
	# A hairline bar for XP and small cooldowns: no frame, a gold fill on a dark track.
	theme.set_type_variation("ThinBar", "ProgressBar")
	var thin_track := StyleBoxFlat.new()
	thin_track.bg_color = Color(RECESS, 0.85)
	thin_track.set_corner_radius_all(3)
	var thin_fill := StyleBoxFlat.new()
	thin_fill.bg_color = PALETTE.ui_gold
	thin_fill.set_corner_radius_all(3)
	theme.set_stylebox("background", "ThinBar", thin_track)
	theme.set_stylebox("fill", "ThinBar", thin_fill)
	for pair in [["HealthBar", PALETTE.health_fill], ["ManaBar", PALETTE.mana_fill]]:
		theme.set_type_variation(pair[0], "ProgressBar")
		theme.set_stylebox("fill", pair[0], _bar_fill(pair[1]))

	# Floating meters share left and right insets. Only the health fill is split into phases.
	var health_frame := track.duplicate() as StyleBoxFlat
	health_frame.set_content_margin_all(3)
	theme.set_type_variation("EnemyHealthFrame", "PanelContainer")
	theme.set_stylebox("panel", "EnemyHealthFrame", health_frame)
	var poise_frame := thin_track.duplicate() as StyleBoxFlat
	poise_frame.content_margin_left = 3
	poise_frame.content_margin_right = 3
	theme.set_type_variation("EnemyPoiseFrame", "PanelContainer")
	theme.set_stylebox("panel", "EnemyPoiseFrame", poise_frame)

	var empty := StyleBoxEmpty.new()
	theme.set_type_variation("EnemyPoiseFill", "ThinBar")
	theme.set_stylebox("background", "EnemyPoiseFill", empty)
	var poise_fill := thin_fill.duplicate() as StyleBoxFlat
	poise_fill.bg_color = PALETTE.poise_fill
	theme.set_stylebox("fill", "EnemyPoiseFill", poise_fill)
	theme.set_type_variation("EnemyHealthFill", "HealthBar")
	theme.set_stylebox("background", "EnemyHealthFill", empty)
	# A Vulnerable monster's fill turns the orange of the bonus every hit now takes (FloatingHealthBar picks it).
	var vulnerable_fill := _bar_fill(PALETTE.vulnerable_fill)
	theme.set_type_variation("VulnerableHealthFill", "EnemyHealthFill")
	theme.set_stylebox("fill", "VulnerableHealthFill", vulnerable_fill)
	for look in [["EnemyHealthFill", theme.get_stylebox("fill", "HealthBar")], ["VulnerableHealthFill", vulnerable_fill]]:
		var base: String = look[0]
		var base_fill := look[1] as StyleBoxFlat
		for ends in [["Left", false, true], ["Center", true, true], ["Right", true, false]]:
			var fill := base_fill.duplicate() as StyleBoxFlat
			if ends[1]:
				fill.corner_radius_top_left = 0
				fill.corner_radius_bottom_left = 0
			if ends[2]:
				fill.corner_radius_top_right = 0
				fill.corner_radius_bottom_right = 0
			theme.set_type_variation(base + ends[0], base)
			theme.set_stylebox("fill", base + ends[0], fill)


## The dark track under every bar and slider fill.
func _bar_track() -> StyleBoxFlat:
	var track := StyleBoxFlat.new()
	track.bg_color = RECESS
	track.set_border_width_all(2)
	track.border_color = BRONZE
	track.set_corner_radius_all(8)
	return track


func _bar_fill(color: Color) -> StyleBoxFlat:
	var fill := StyleBoxFlat.new()
	fill.bg_color = color
	fill.set_border_width_all(2)
	fill.border_color = color.lightened(0.35)
	fill.set_corner_radius_all(8)
	return fill


func _scrollbars(theme: Theme) -> void:
	for type in ["VScrollBar", "HScrollBar"]:
		var track := StyleBoxFlat.new()
		track.bg_color = RECESS
		track.set_corner_radius_all(8)
		track.set_content_margin_all(4)
		theme.set_stylebox("scroll", type, track)
		for state in [["grabber", BRONZE], ["grabber_highlight", Color("a77a35")], ["grabber_pressed", PALETTE.ui_gold]]:
			var grabber := StyleBoxFlat.new()
			grabber.bg_color = state[1]
			grabber.set_corner_radius_all(8)
			theme.set_stylebox(state[0], type, grabber)


## Settings rows: a slider's gold fill runs up to a brass knob, and a toggle is a stud that lights up when on.
func _settings(theme: Theme) -> void:
	var track := _bar_track()
	track.set_content_margin_all(8)
	theme.set_stylebox("slider", "HSlider", track)
	for state in [["grabber_area", Color("c99a42")], ["grabber_area_highlight", PALETTE.ui_gold]]:
		var fill := _bar_fill(state[1])
		fill.set_content_margin_all(8)
		theme.set_stylebox(state[0], "HSlider", fill)
	for icon in ["grabber", "grabber_disabled"]:
		theme.set_icon(icon, "HSlider", load(KIT + "slider_gem.png"))
	# Focus follows the rail: the gem lights up and a fine line runs around the track (audio_slider.tscn).
	theme.set_icon("grabber_highlight", "HSlider", load(KIT + "slider_gem_focus.png"))
	var rail := StyleBoxFlat.new()
	rail.draw_center = false
	rail.border_color = PALETTE.gold_glint
	rail.set_border_width_all(2)
	rail.set_corner_radius_all(11)
	rail.shadow_color = Color(PALETTE.ui_gold, 0.35)
	rail.shadow_size = 7
	theme.set_type_variation("SliderGlowPanel", "Panel")
	theme.set_stylebox("panel", "SliderGlowPanel", rail)
	for state in [["checked", PALETTE.ui_gold], ["unchecked", RECESS]]:
		theme.set_icon(state[0], "CheckButton", _knob(state[1]))
		theme.set_icon(state[0] + "_disabled", "CheckButton", _knob(BRONZE))


## A round stud with a dark rim, drawn as a radial gradient so it needs no art of its own.
func _knob(color: Color) -> GradientTexture2D:
	var gradient := Gradient.new()
	gradient.offsets = PackedFloat32Array([0.0, 0.66, 0.72, 0.92, 1.0])
	gradient.colors = PackedColorArray([color.lightened(0.15), color, PALETTE.gold_edge, PALETTE.gold_edge, Color(PALETTE.gold_edge, 0.0)])
	var knob := GradientTexture2D.new()
	knob.gradient = gradient
	knob.width = 36
	knob.height = 36
	knob.fill = GradientTexture2D.FILL_RADIAL
	knob.fill_from = Vector2(0.5, 0.5)
	knob.fill_to = Vector2(1.0, 0.5)
	return knob


func _popups(theme: Theme) -> void:
	# The card's rivets sit in its corners, so the entries keep clear of them.
	theme.set_stylebox("panel", "PopupMenu", kit("card", Vector4(24, 24, 24, 24), Vector4(30, 26, 30, 26)))
	# The entry under the pointer or the keys: a lit bronze bar with a gold edge and brighter text.
	var hover := StyleBoxFlat.new()
	hover.bg_color = Color("8a5f24")
	hover.set_border_width_all(2)
	hover.border_color = PALETTE.ui_gold
	hover.set_corner_radius_all(8)
	hover.expand_margin_left = 6
	hover.expand_margin_right = 6
	theme.set_stylebox("hover", "PopupMenu", hover)
	theme.set_constant("item_start_padding", "PopupMenu", 10)
	theme.set_constant("item_end_padding", "PopupMenu", 10)
	theme.set_font("font", "PopupMenu", body_strong)
	theme.set_font_size("font_size", "PopupMenu", 26)
	theme.set_color("font_color", "PopupMenu", PALETTE.ui_cream)
	theme.set_color("font_hover_color", "PopupMenu", Color("fff6dc"))
	theme.set_color("font_disabled_color", "PopupMenu", Color(MUTED, 0.5))
	theme.set_color("font_outline_color", "PopupMenu", INK)
	theme.set_constant("outline_size", "PopupMenu", 3)
	theme.set_constant("v_separation", "PopupMenu", 10)

	theme.set_stylebox("panel", "TooltipPanel", kit("card", Vector4(24, 24, 24, 24), Vector4(18, 12, 18, 14)))
	theme.set_font("font", "TooltipLabel", body)
	theme.set_font_size("font_size", "TooltipLabel", 24)
	theme.set_color("font_color", "TooltipLabel", PALETTE.ui_cream)


func _windows(theme: Theme) -> void:
	# Embedded dialogs (the debug tools'): the frame also wraps the title bar, so it extends above the content.
	var frame := kit("panel_frame", Vector4(112, 112, 112, 112), Vector4(0, 0, 0, 0))
	frame.expand_margin_left = 64
	frame.expand_margin_right = 64
	frame.expand_margin_bottom = 60
	frame.expand_margin_top = 114
	theme.set_stylebox("embedded_border", "Window", frame)
	theme.set_stylebox("embedded_unfocused_border", "Window", frame)
	theme.set_font("title_font", "Window", display)
	theme.set_font_size("title_font_size", "Window", 34)
	theme.set_color("title_color", "Window", PALETTE.ui_cream)
	theme.set_color("title_outline_modulate", "Window", INK)
	theme.set_constant("title_outline_size", "Window", 6)
	theme.set_constant("title_height", "Window", 52)
	var empty := StyleBoxEmpty.new()
	empty.set_content_margin_all(8)
	theme.set_stylebox("panel", "AcceptDialog", empty)
	theme.set_constant("buttons_separation", "AcceptDialog", 18)


## The run menu's Inventory and Hero pages: the painted pieces (asset-studio/ui/painted_kit.py) and the larger lettering
## that stands on them. Pieces without a slice are shown whole, near the size they were painted for.
func _painted(theme: Theme) -> void:
	var whole := Vector4.ZERO
	# A gear niche: its panel, the frame of the chosen one, and the outlines saying where an item would go (gold) and
	# what would come off for it (red).
	theme.set_type_variation("GearSlotPanel", "PanelContainer")
	theme.set_stylebox("panel", "GearSlotPanel", kit("gear_slot", whole, Vector4(9, 9, 9, 9), Color(1, 1, 1, 0.96)))
	theme.set_type_variation("EmptyGearSlotPanel", "GearSlotPanel")
	theme.set_stylebox("panel", "EmptyGearSlotPanel", kit("gear_slot", whole, Vector4(9, 9, 9, 9), Color(1, 1, 1, 0.45)))
	theme.set_type_variation("GearGlowPanel", "Panel")
	var chosen := kit("gear_slot_selected", whole, whole)
	chosen.set_expand_margin_all(17)
	theme.set_stylebox("panel", "GearGlowPanel", chosen)
	var round_glow := StyleBoxFlat.new()
	round_glow.draw_center = false
	round_glow.border_color = PALETTE.ui_gold
	round_glow.set_border_width_all(4)
	round_glow.set_corner_radius_all(256)
	round_glow.corner_detail = 16
	round_glow.set_expand_margin_all(9)
	theme.set_type_variation("RoundGlowPanel", "Panel")
	theme.set_stylebox("panel", "RoundGlowPanel", round_glow)
	theme.set_type_variation("GearTintPanel", "Panel")
	# The quality's color fills the niche up to its rim: past the panel's inset of 9, short of the 4 px rim itself.
	var tint := _patch(Color.WHITE, 11)
	tint.set_expand_margin_all(5)
	theme.set_stylebox("panel", "GearTintPanel", tint)
	for outline: Array in [["GearHintPanel", Color("ffe9b8", 0.75)], ["GearLosePanel", PALETTE.harm_text]]:
		var rim := StyleBoxFlat.new()
		rim.draw_center = false
		rim.border_color = outline[1]
		rim.set_border_width_all(3)
		rim.set_corner_radius_all(17)
		rim.set_expand_margin_all(14)
		theme.set_type_variation(outline[0], "Panel")
		theme.set_stylebox("panel", outline[0], rim)
	# The round marks on a niche: an unidentified item, a cursed one.
	for disc: Array in [["UnknownDisc", PALETTE.ui_gold, Color("2a1606"), 26], ["CursedDisc", Color("a3231f"), Color("ffe3dc"), 26]]:
		var face := _patch(disc[1], 18)
		theme.set_type_variation(disc[0], "PanelContainer")
		theme.set_stylebox("panel", disc[0], face)
		_label_variation(theme, disc[0] + "Label", display, disc[3], disc[2], 0)
		theme.set_constant("shadow_offset_y", disc[0] + "Label", 0)

	# The bestiary's niches are wider than high, so their corners keep their shape.
	theme.set_type_variation("WideSlotPanel", "PanelContainer")
	theme.set_stylebox("panel", "WideSlotPanel", kit("gear_slot", Vector4(26, 26, 26, 26), Vector4(8, 8, 8, 8)))
	theme.set_type_variation("WideSlotGlowPanel", "Panel")
	var wide := kit("gear_slot_selected", Vector4(44, 44, 44, 44), whole)
	wide.set_expand_margin_all(15)
	theme.set_stylebox("panel", "WideSlotGlowPanel", wide)

	theme.set_type_variation("ItemPanel", "PanelContainer")
	theme.set_stylebox("panel", "ItemPanel", kit("item_panel", Vector4(40, 40, 40, 40), whole))
	theme.set_type_variation("CurseRibbon", "PanelContainer")
	theme.set_stylebox("panel", "CurseRibbon", kit("curse_ribbon", Vector4(18, 0, 14, 0), Vector4(32, 0, 38, 6)))
	theme.set_type_variation("CurseBar", "PanelContainer")
	var bar := _patch(Color("a3231f", 0.4), 7)
	bar.content_margin_left = 12
	bar.content_margin_right = 12
	bar.content_margin_top = 4
	bar.content_margin_bottom = 6
	theme.set_stylebox("panel", "CurseBar", bar)

	# Plaques: the gold one is the press the accept key makes, the wooden ones the others, the quiet pair throws away.
	# The plain ones have no points at their sides, for buttons that stand close together.
	for plaque: Array in [["GoldPlaque", "plaque_primary", 55, GOLD_TEXT, 0], ["WoodPlaque", "plaque_normal", 55, PALETTE.ui_gold, 4],
			["QuietPlaque", "plaque_quiet", 22, QUIET_TEXT, 4], ["PlainPlaque", "plaque_plain", 22, PALETTE.ui_gold, 4],
			["PlainGoldPlaque", "plaque_plain_gold", 22, GOLD_TEXT, 0]]:
		_painted_plaque(theme, plaque[0], plaque[1], plaque[2], plaque[3], plaque[4], 36)
		_label_variation(theme, plaque[0] + "Label", display_semi, 29, plaque[3], plaque[4])
	for bright in ["GoldPlaqueLabel", "PlainGoldPlaqueLabel"]:
		theme.set_constant("shadow_offset_y", bright, 0)
		theme.set_color("font_shadow_color", bright, Color.TRANSPARENT)

	# The vitals: a framed channel with the fill inside it.
	for vital: Array in [["FramedHealthBar", PALETTE.health_fill], ["FramedManaBar", PALETTE.mana_fill]]:
		theme.set_type_variation(vital[0], "ProgressBar")
		theme.set_stylebox("background", vital[0], _patch(RECESS, 3))
		var fill := _patch(vital[1], 2)
		fill.border_width_top = 3
		fill.border_color = Color(vital[1]).lightened(0.25)
		theme.set_stylebox("fill", vital[0], fill)
	theme.set_type_variation("VitalsFrame", "Panel")
	theme.set_stylebox("panel", "VitalsFrame", kit("vitals_frame", Vector4(20, 0, 20, 0), whole))

	# Lettering of both pages: what is measured is muted, what it comes to is cream.
	_label_variation(theme, "PageNameLabel", display, 52, PALETTE.ui_cream, 6)
	_label_variation(theme, "PageHeadingLabel", display, 28, PALETTE.ui_gold, 5)
	_label_variation(theme, "PageLabel", body, 29, PAGE_MUTED, 3)
	_label_variation(theme, "PageHarmLabel", body, 29, PALETTE.harm_text, 3)
	_label_variation(theme, "PageNoteLabel", body, 25, PAGE_MUTED, 3)
	_label_variation(theme, "PageNoteHarmLabel", body, 25, PALETTE.harm_text, 3)
	_label_variation(theme, "PageValueLabel", display, 33, PALETTE.ui_cream, 4)
	_label_variation(theme, "PageOldValueLabel", display_semi, 31, PAGE_MUTED, 4)
	_label_variation(theme, "PageGainLabel", display, 33, PALETTE.good_text, 4)
	_label_variation(theme, "PageLossLabel", display, 33, PALETTE.harm_text, 4)
	_label_variation(theme, "PageBonusLabel", display, 27, PALETTE.ui_gold, 4)
	_label_variation(theme, "PageStateLabel", display_semi, 27, PALETTE.ui_gold, 4)
	_label_variation(theme, "PageStateValueLabel", display, 28, PALETTE.ui_cream, 4)
	_label_variation(theme, "RibbonLabel", display_semi, 26, Color("ffe6dc"), 3)


func _patch(color: Color, radius: int) -> StyleBoxFlat:
	var patch := StyleBoxFlat.new()
	patch.bg_color = color
	patch.set_corner_radius_all(radius)
	return patch


## How far each plaque's side ornaments reach past its frame, in texture pixels. They hang outside the button, so the
## frames of plain and ornamented buttons line up.
const PLAQUE_OVERHANG := {"plaque_primary": 10, "plaque_normal": 11, "plaque_disabled": 11, "plaque_quiet": 0, "plaque_plain": 0, "plaque_plain_gold": 0,
	"plaque_primary_large": 16, "plaque_normal_large": 14}


func _plaque_box(texture: String, slice: int, tint := Color.WHITE) -> StyleBoxTexture:
	var overhang: int = PLAQUE_OVERHANG[texture]
	var ends := slice if overhang == 0 else 0
	var box := kit(texture, Vector4(slice, ends, slice, ends), Vector4(slice - overhang, 0, slice - overhang, 0), tint)
	box.expand_margin_left = overhang
	box.expand_margin_right = overhang
	return box


## A painted plaque in every state, with the lettering of its own text. A PlaqueButton's words are a label instead, so
## they can stand beside their key: its look is the plaque's name with "Label" behind it.
func _painted_plaque(theme: Theme, type: String, texture: String, slice: int, text: Color, outline: int, font_size: int) -> void:
	theme.set_type_variation(type, "Button")
	theme.set_stylebox("normal", type, _plaque_box(texture, slice))
	theme.set_stylebox("hover", type, _plaque_box(texture, slice, Color(1.14, 1.12, 1.08)))
	theme.set_stylebox("pressed", type, _plaque_box(texture, slice, Color(0.84, 0.82, 0.8)))
	theme.set_stylebox("hover_pressed", type, _plaque_box(texture, slice, Color(0.84, 0.82, 0.8)))
	theme.set_stylebox("disabled", type, _plaque_box("plaque_disabled", slice) if texture in ["plaque_primary", "plaque_normal"]
		else _plaque_box(texture, slice, Color(1, 1, 1, 0.45)))
	if PLAQUE_OVERHANG[texture] == 0:
		theme.set_stylebox("focus", type, focus("plaque_plain", Vector4.ONE * slice))
	else:
		var highlight := kit(texture + "_focus", Vector4(slice + 12, 0, slice + 12, 0), Vector4.ZERO)
		highlight.set_expand_margin_all(12)
		highlight.expand_margin_left += PLAQUE_OVERHANG[texture]
		highlight.expand_margin_right += PLAQUE_OVERHANG[texture]
		theme.set_stylebox("focus", type, highlight)
	_lettering(theme, type, font_size, text, text, outline)
