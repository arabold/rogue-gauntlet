using Godot;

/// <summary>One thing acting on the hero: its picture, its name and what it does, with the harm in red.</summary>
public partial class EffectReadout : HBoxContainer
{
	[Export] public GearSlotPanel Slot { get; set; }
	[Export] public TextureRect Icon { get; set; }
	[Export] public Label NameLabel { get; set; }
	[Export] public Label Lines { get; set; }
	[Export] public Label Harm { get; set; }

	/// <summary>Shows <paramref name="effect"/>: a curse by the gear it sits in, anything else by <paramref name="icon"/>.</summary>
	internal void Show(HeroEffect effect, LineIcon icon)
	{
		Slot.Selectable = false;
		Slot.Button.MouseFilter = MouseFilterEnum.Ignore;
		Slot.SetItem(effect.Gear, false);
		Slot.ThemeTypeVariation = Slot.FilledLook;
		Icon.Texture = effect.Gear == null ? icon.Texture : null;
		Icon.SelfModulate = icon.Tint;
		NameLabel.Text = effect.Name;
		Lines.Text = string.Join("\n", effect.Lines);
		Lines.Visible = Lines.Text.Length > 0;
		Harm.Text = effect.Harm;
		Harm.Visible = Harm.Text.Length > 0;
	}
}