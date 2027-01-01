using Godot;

/// <summary>
/// A fire of a boss's arena that burns only while the battle lasts: out until the room seals, it grows and dies with the
/// <see cref="WorldLighting.Tension"/> of its world. Flame and light are both optional, so many flames can share one light.
/// </summary>
[GlobalClass]
public partial class ArenaFire : Node3D
{
	[Export] public GpuParticles3D Flame { get; set; }
	[Export] public FlickeringLight Light { get; set; }

	private WorldLighting _lighting;
	private float _energy;

	public override void _Ready()
	{
		_energy = Light?.Energy ?? 0f;
		_lighting = this.GetAncestorOrNull<ILitWorld>()?.Lighting;
		if (_lighting != null)
			this.SubscribeUntilExit(_lighting, world => world.TensionChanged += Burn, world => world.TensionChanged -= Burn);
		Burn(_lighting?.Tension ?? 0f);
	}

	private void Burn(float strength)
	{
		bool burning = strength > 0f;
		if (Flame != null)
		{
			Flame.Emitting = burning;
			Flame.AmountRatio = Mathf.Max(.1f, strength);
		}
		if (Light == null) return;
		// A light at zero energy still costs its culling.
		Light.Visible = burning;
		Light.Energy = _energy * strength;
	}
}
