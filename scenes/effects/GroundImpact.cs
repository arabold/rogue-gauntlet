using Godot;

/// <summary>
/// What a heavy body, fist or stone does to the floor it strikes: dust rolls away and the camera shakes, always both, most blows thud, and
/// a blow that breaks the floor leaves a crater. Everything that lands hard plays one of the shared weights in
/// <c>scenes/effects/ground_impacts/</c>, so equal blows look and feel alike.
/// </summary>
[Tool, GlobalClass]
public partial class GroundImpact : Resource
{
	/// <summary>The tier of an <see cref="IAreaSpellVisual"/> crater.</summary>
	private const int CraterLevel = 3;

	[Export] public CameraShakeProfile Shake { get; set; }
	[Export] public PackedScene Dust { get; set; }
	/// <summary>Optional broken ground, an <see cref="IAreaSpellVisual"/> as wide as the impact.</summary>
	[Export] public PackedScene Crater { get; set; }

	/// <summary>Optional; for the blows that have no sound of their own.</summary>
	[Export] public SoundCueProfile Cue { get; set; }

	public bool IsValid => Shake?.IsValid == true && Dust != null;

	/// <summary>Strike the floor at <paramref name="position"/>; the effects stay there when <paramref name="source"/> moves on.</summary>
	public void Play(Node3D source, Vector3 position, float radius)
	{
		if (!source.IsInsideTree()) return;
		var tree = source.GetTree();
		// Only what a cutscene keeps running strikes while the game is paused, and its effects have to run on with it.
		Node host = tree.Paused ? source : tree.CurrentScene ?? tree.Root;
		Shake.EmitAt(position);
		if (Cue != null) SignalBus.EmitWorldSoundEmitted(Cue, source, position);
		var ring = ScenePool.Spawn<GroundDustRing>(Dust, host);
		ring.GlobalPosition = position;
		ring.ResetPhysicsInterpolation();
		ring.Play(radius);
		if (Crater == null) return;
		var visual = Crater.Instantiate<Node3D>();
		if (visual is not IAreaSpellVisual area || !area.ConfigureArea(CraterLevel, radius)) { visual.Free(); return; }
		host.AddChild(visual);
		visual.GlobalPosition = position;
		area.SetAreaVisibility(AreaVisibility.Capture(source.GetWorld3D(), position, radius, AreaVisibility.SmallPatchSamples));
	}
}