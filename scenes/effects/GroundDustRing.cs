using Godot;

/// <summary>A floor-anchored burst that rolls away from a landing and disperses while still moving.</summary>
[GlobalClass]
public partial class GroundDustRing : GpuParticles3D, IPooledNode
{
	private ShaderMaterial _cloud;
	private ShaderMaterial _bank;
	private float _age;

	public override void _Ready()
	{
		MaterialOverride = _cloud = (ShaderMaterial)MaterialOverride.Duplicate();
		ProcessMaterial = _bank = (ShaderMaterial)ProcessMaterial.Duplicate();
		_bank.SetShaderParameter("count", Amount);
		_cloud.SetShaderParameter("brightness", .76f);
	}

	/// <summary>Scale the whole bank so smaller actors also kick up lower, finer clouds.</summary>
	public void Play(float radius)
	{
		Scale = Vector3.One * (radius / 2.2f);
		Lifetime = Mathf.Clamp(radius * .45f, .42f, 1f);
		// Let the thinning edge travel past the impact radius, still clipped by actual walls.
		AreaVisibility.Capture(GetWorld3D(), GlobalPosition, radius * 2, AreaVisibility.SmallPatchSamples).Apply(_cloud);
		_age = 0;
		Pose(0);
		Restart();
	}

	public override void _Process(double delta)
	{
		_age += (float)(delta / Lifetime);
		if (_age >= 1) ScenePool.Despawn(this);
		else Pose(_age);
	}

	private void Pose(float t)
	{
		_bank.SetShaderParameter("bank_radius", .4f + 2.2f * t * (2 - .55f * t));
		_bank.SetShaderParameter("thickness", .18f + .5f * t);
		_bank.SetShaderParameter("puff_size", .84f + .7f * t);
		_bank.SetShaderParameter("density", .51f * (1 - Mathf.SmoothStep(.22f, 1, t)));
	}

	public void OnSpawnedFromPool() => _age = 0;
	public void OnDespawnedToPool()
	{
		Emitting = false;
		_cloud.SetShaderParameter("area_visibility", default);
	}
}