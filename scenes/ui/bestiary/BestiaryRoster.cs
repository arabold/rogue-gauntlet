using Godot;

/// <summary>The bestiary's pages in encounter order. Loading it loads every monster definition, so it loads only while
/// the bestiary is open.</summary>
[Tool]
[GlobalClass]
public partial class BestiaryRoster : Resource
{
	[Export] public Godot.Collections.Array<BestiaryEntry> Entries { get; set; } = [];
}