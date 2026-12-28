using Godot;

/// <summary>Whom a <see cref="RaiseFallenSpell"/> raises and how they look and return.</summary>
[Tool, GlobalClass]
public partial class RaiseProfile : Resource
{
	/// <summary>How far from the caster an ally may fall and still be raised.</summary>
	[Export(PropertyHint.Range, "1,30,0.5,suffix:m")] public float Radius { get; set; } = 14;
	[Export(PropertyHint.Range, "0.05,1,0.05")] public float ReturnHealth { get; set; } = .5f;
	/// <summary>Seconds a body lies before it can rise, so none gets up while still falling.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float SettleTime { get; set; } = 1;
	/// <summary>Plays on a body for as long as it waits to rise: the hero's warning that it is not over.</summary>
	[Export] public PackedScene BodyEffect { get; set; }
	/// <summary>Worn by the risen until they fall again.</summary>
	[Export] public WorldEffectDefinition RisenEffect { get; set; }

	public bool IsValid => float.IsFinite(Radius) && Radius > 0 && ReturnHealth is > 0 and <= 1
		&& float.IsFinite(SettleTime) && SettleTime >= 0;
}
