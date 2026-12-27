using Godot;

/// <summary>
/// Dust breaking loose along a wall's top: streams of grit and a fine veil on one sheet before the face
/// (<c>dust_fall.gdshader</c>), a few pebbles, and the low dust they raise where they land. The mines' rock lets a
/// trickle go now and then and Tremor shakes whole stretches down. Spawn it through <see cref="ScenePool"/>; it returns
/// there once the dust has settled. The scene faces +Z with its origin on the floor.
/// </summary>
[GlobalClass]
public partial class WallDust : Node3D, IPooledNode
{
	/// <summary>The sheet the streams and the veil are drawn on.</summary>
	[Export] public MeshInstance3D Sheet { get; set; }
	/// <summary>Pebbles knocked off the crest with the first streams.</summary>
	[Export] public GpuParticles3D Pebbles { get; set; }
	/// <summary>The dust that rolls away from the wall's foot once the first stream lands.</summary>
	[Export] public GpuParticles3D Bloom { get; set; }
	/// <summary>How far in front of the wall's face the dust falls.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:m")] public float Standoff { get; set; } = .1f;
	/// <summary>When the first stream reaches the floor.</summary>
	[Export(PropertyHint.Range, "0,3,0.05,suffix:s")] public float Landing { get; set; } = 1.2f;
	/// <summary>How long until the last of it has settled.</summary>
	[Export(PropertyHint.Range, "0.5,10,0.1,suffix:s")] public float Duration { get; set; } = 5.4f;

	private static readonly StringName AgeKey = "age";
	private static readonly StringName SeedKey = "seed";
	private static readonly StringName StrengthKey = "strength";
	private float _age;

	/// <summary>Whether dust is still coming down or settling.</summary>
	public bool IsFalling { get; private set; }

	public override void _Ready() => SetProcess(IsFalling);

	/// <summary>
	/// Shakes dust down the wall face through <paramref name="faceFoot"/> (at floor level), facing <paramref name="outward"/>:
	/// from a trickle at a <paramref name="strength"/> of 0 to a whole stretch at 1.
	/// </summary>
	public void Play(Vector3 faceFoot, Vector3 outward, float strength)
	{
		outward = outward.Horizontal().Normalized();
		GlobalTransform = new Transform3D(new Basis(Vector3.Up.Cross(outward), Vector3.Up, outward), faceFoot + outward * Standoff);
		ResetPhysicsInterpolation();
		_age = 0;
		IsFalling = true;
		Sheet.SetInstanceShaderParameter(SeedKey, GD.Randf());
		Sheet.SetInstanceShaderParameter(StrengthKey, strength);
		Sheet.SetInstanceShaderParameter(AgeKey, 0f);
		Pebbles.AmountRatio = Mathf.Lerp(.25f, 1, strength);
		Bloom.AmountRatio = Mathf.Lerp(.35f, 1, strength);
		Pebbles.Restart();
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		bool landed = _age >= Landing;
		_age += (float)delta;
		Sheet.SetInstanceShaderParameter(AgeKey, _age);
		if (!landed && _age >= Landing) Bloom.Restart();
		if (_age >= Duration) ScenePool.Despawn(this);
	}

	public void OnSpawnedFromPool() { }

	public void OnDespawnedToPool()
	{
		IsFalling = false;
		SetProcess(false);
		Pebbles.Emitting = false;
		Bloom.Emitting = false;
	}
}
