using Godot;

/// <summary>
/// A look: what the player sees and reads of a lasting effect, such as poisoned, frozen or chilled. A
/// <see cref="LastingEffect"/> names the look it shows, <see cref="BuffController"/> reports when a look starts and ends,
/// and presentation (world and screen effects, log lines) maps looks to visuals. Looks are not rules: frozen and webbed
/// look different and obey one Stunned (<see cref="StateEffect"/>), and only <see cref="Harmful"/> and
/// <see cref="PreventsDash"/> belong to the look itself; a target holds one activation per look.
/// The authored <c>.tres</c> file is the identity and is compared by reference, so always reference a condition
/// as an external resource and never embed it: <c>ItemFactory</c>'s deep duplicate copies embedded
/// sub-resources but shares external ones. <see cref="Resource.ResourceName"/> is the display name.
/// </summary>
[Tool]
[GlobalClass]
public partial class StatusCondition : Resource
{
	/// <summary>
	/// An affliction such as poison, forgetfulness, confusion or a hold, which healing ends (<see cref="CureEffect"/>).
	/// Boons such as invisibility and iron skin leave it off.
	/// </summary>
	[Export] public bool Harmful { get; set; }

	/// <summary>
	/// The actor cannot dodge, dash or rush while it shows, whatever stats its source lowers. It sits on the look because
	/// a separate <see cref="StateEffect"/> could not: sharing the look it would merge into the stat change's activation,
	/// and without a look no cure would end it.
	/// </summary>
	[Export] public bool PreventsDash { get; set; }

	/// <summary>Stands for the look on the run menu's Hero page; without one the effect's own kind decides.</summary>
	[Export] public Texture2D Icon { get; set; }
	/// <summary>The element that brings it, whose color its icon takes where what an item does is told.</summary>
	[Export] public DamageElement Element { get; set; }

	/// <summary>The tooltip's verb for an effect showing this look, "Chills"; empty keeps the effect's own.</summary>
	[Export] public string Verb { get; set; } = "";

	/// <summary>
	/// What the hero's message log says when the condition starts on the hero: a warning for an affliction, otherwise
	/// news. Empty starts silently.
	/// </summary>
	[Export] public string StartMessage { get; set; } = "";

	/// <summary>
	/// What the log says each time the condition lands on the hero again while it lasts, in order, the last line repeating
	/// (poison: worse, then much worse). Empty stays silent.
	/// </summary>
	[Export] public string[] WorsenMessages { get; set; } = [];

	/// <summary>What the log says when the condition's last source ends on the hero. Empty ends silently.</summary>
	[Export] public string EndMessage { get; set; } = "";
}