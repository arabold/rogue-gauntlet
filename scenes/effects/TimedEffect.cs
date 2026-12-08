using Godot;

/// <summary>
/// The base of short-lived effect scenes: starts its child particle systems and, after its authored
/// <see cref="Lifetime"/>, returns to <see cref="ScenePool"/> (or frees itself when spawned outside it).
/// </summary>
public partial class TimedEffect : Node3D, IPooledNode
{
	[Export] public float Lifetime { get; set; } = 1.0f;

	private Cooldown _lifetime;

	public override void _Ready()
	{
		StartLifetime();
	}

	public override void _Process(double delta)
	{
		if (_lifetime.Tick(delta))
		{
			ReturnToPoolOrFree();
		}
	}

	public virtual void OnSpawnedFromPool()
	{
		StartLifetime();
	}

	public virtual void OnDespawnedToPool()
	{
		StopParticles(this);
	}

	protected void ReturnToPoolOrFree()
	{
		if (ScenePool.IsTracked(this))
		{
			ScenePool.Despawn(this);
			return;
		}

		QueueFree();
	}

	private void StartLifetime()
	{
		_lifetime.Start(Lifetime);
		StartParticles(this);
	}

	private void StartParticles(Node node)
	{
		if (node is GpuParticles3D particles)
		{
			particles.Restart();
			particles.Emitting = true;
		}

		foreach (Node child in node.GetChildren())
		{
			StartParticles(child);
		}
	}

	private void StopParticles(Node node)
	{
		if (node is GpuParticles3D particles)
		{
			particles.Emitting = false;
		}

		foreach (Node child in node.GetChildren())
		{
			StopParticles(child);
		}
	}
}
