using Godot;

/// <summary>
/// Identity of a gameplay status such as poisoned or blinded. A <see cref="Buff"/> declares the condition it
/// imposes, <see cref="BuffController"/> reports when a condition starts and ends, and presentation (screen
/// effects, later HUD icons) maps conditions to visuals. Gameplay and presentation react to the condition
/// rather than to buff classes.
/// The authored <c>.tres</c> file is the identity and is compared by reference, so always reference a condition
/// as an external resource and never embed it: <c>ItemFactory</c>'s deep duplicate copies embedded
/// sub-resources but shares external ones. <see cref="Resource.ResourceName"/> is the display name.
/// </summary>
[Tool]
[GlobalClass]
public partial class StatusCondition : Resource
{
	/// <summary>
	/// An affliction such as poison, blindness, confusion or a hold, which healing ends (<see cref="Buff.CuresAfflictions"/>).
	/// Boons such as invisibility and iron skin leave it off.
	/// </summary>
	[Export] public bool Harmful { get; set; }

	/// <summary>
	/// What the hero's message log says when the condition starts on the hero: a warning for an affliction, otherwise
	/// news. Empty starts silently.
	/// </summary>
	[Export] public string StartMessage { get; set; } = "";

	/// <summary>
	/// What the log says instead of <see cref="StartMessage"/> when an escalating buff (<see cref="Buff.EscalatesTo"/>)
	/// deepens a lesser step into this condition. Empty falls back to <see cref="StartMessage"/>.
	/// </summary>
	[Export] public string DeepenMessage { get; set; } = "";

	/// <summary>
	/// What the log says each time the condition lands on the hero again while it lasts, in order, the last line repeating
	/// (poison: worse, then much worse). Empty stays silent.
	/// </summary>
	[Export] public string[] WorsenMessages { get; set; } = [];

	/// <summary>What the log says when the condition's last source ends on the hero. Empty ends silently.</summary>
	[Export] public string EndMessage { get; set; } = "";
}