using Godot;

/// <summary>
/// A painted plaque of the run menu: its key and its words side by side in the middle, however wide the plaque is. The
/// words take the look named after the plaque's ("GoldPlaque" and "GoldPlaqueLabel").
/// </summary>
public partial class PlaqueButton : ShortcutButton
{
	[Export] public Label Caption { get; set; }

	private static readonly StringName Gold = "GoldPlaque", Wood = "WoodPlaque", FontColor = "font_color";

	public void Look(StringName variation)
	{
		ThemeTypeVariation = variation;
		Caption.ThemeTypeVariation = variation + "Label";
		// The key takes the words' ink on the bright plaque; a controller's buttons keep their own colors.
		Hint.SelfModulate = variation == Gold && !KeyBinding.GamepadActive ? Caption.GetThemeColor(FontColor) : Colors.White;
	}

	/// <summary>Offers <paramref name="caption"/> on <paramref name="action"/>'s key; without one it is only for the pointer.</summary>
	public void Offer(string caption, StringName action, bool enabled = true)
	{
		Caption.Text = caption;
		Disabled = !enabled;
		// A disabled plaque is dark whatever its look, so the gold one's dark words give way to the wooden one's.
		Caption.ThemeTypeVariation = (enabled || ThemeTypeVariation != Gold ? ThemeTypeVariation : Wood) + "Label";
		Caption.Modulate = new Color(1, 1, 1, enabled ? 1 : 0.6f);
		ShowShortcut(action);
		Hint.Visible &= enabled;
		Show();
	}
}