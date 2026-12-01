using Godot;

/// <summary>Binds one status to a pose hold and its optional sustained appearance.</summary>
[Tool, GlobalClass]
public partial class HeldStatusProfile : Resource
{
	[Export] public StatusCondition Condition { get; set; }
	[Export] public WorldEffectDefinition Appearance { get; set; }
	[Export] public bool HardLock { get; set; }
}
