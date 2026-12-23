using Godot;

/// <summary>
/// Smoke or vapor rising from a prop, such as a cold brazier's wisp or a goo barrel's fumes: drawn while its world's
/// <see cref="EnvironmentalEffect.Smoke"/> switch is on. Its own visibility stays free for whatever places it, such as
/// a fixture that smolders only while its flame is out.
/// </summary>
[GlobalClass]
public partial class PropSmoke : Node3D
{
	/// <summary>The billboard or particles drawn.</summary>
	[Export] public Node3D Visual { get; set; }

	private WorldLighting _lighting;

	public override void _EnterTree() => _lighting = this.GetAncestorOrNull<ILitWorld>()?.Lighting;

	public override void _Ready()
	{
		this.SubscribeUntilExit(_lighting, world => world.EffectsChanged += ApplyEnabled, world => world.EffectsChanged -= ApplyEnabled);
		ApplyEnabled();
	}

	private void ApplyEnabled()
	{
		if (Visual != null) Visual.Visible = _lighting?.IsEffectEnabled(EnvironmentalEffect.Smoke) != false;
	}
}