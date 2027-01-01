using Godot;

/// <summary>
/// A pooled one-shot burst in layers: this node's particles, those of its children (mist, small debris) and optional
/// <see cref="Sheets"/>, quads whose shader draws a splash or a flash over its own short life. <see cref="Play"/> aims
/// them all along a blow and sets how much of them flies.
/// </summary>
public partial class HitEffect : GpuParticles3D, IPooledNode
{
	private static readonly StringName AgeParam = "age";
	private static readonly StringName SeedParam = "seed";
	private static readonly RandomNumberGenerator Cosmetic = new();

	/// <summary>Shader quads with <c>age</c> (0 to 1) and <c>seed</c> instance uniforms.</summary>
	[Export] public MeshInstance3D[] Sheets { get; set; } = [];
	[Export(PropertyHint.Range, "0.02,1,0.01,suffix:s")] public float SheetDuration { get; set; } = .3f;
	/// <summary>How long the sheets are at full share; <see cref="Play"/> scales the whole burst down for a lighter blow.</summary>
	[Export(PropertyHint.Range, "0.1,6,0.05,suffix:m")] public float SheetLength { get; set; } = 2.4f;

	/// <summary>Hard material springs back off the struck face; off, the burst flies on along the blow.</summary>
	[Export] public bool SpringsBack { get; set; }

	private Timer _timer;
	private GpuParticles3D[] _layers = [];
	private bool _isActive;
	private float _sheetAge;

	public override void _Ready()
	{
		OneShot = true;
		_timer = GetNode<Timer>("Timer");
		_timer.Timeout += OnTimerExpired;
		_layers = [.. System.Linq.Enumerable.OfType<GpuParticles3D>(GetChildren())];
		foreach (var sheet in Sheets) sheet.Scale = Vector3.One * SheetLength;
		StartEffect();
	}

	/// <summary>
	/// Bursts at <paramref name="position"/> with -Z along <paramref name="direction"/>, throwing the
	/// <paramref name="share"/> (0 to 1) of the authored particles, less far for a smaller share.
	/// </summary>
	public void Play(Vector3 position, Vector3 direction, float share)
	{
		direction = direction.LengthSquared() > .0001f ? direction.Normalized() : Vector3.Forward;
		Vector3 up = Mathf.Abs(direction.Y) > .98f ? Vector3.Right : Vector3.Up;
		share = Mathf.Clamp(share, 0, 1);
		// The scale carries over to the particles' speed and the sheets, not to the size of each particle.
		GlobalTransform = new Transform3D(Basis.LookingAt(direction, up).Scaled(Vector3.One * Mathf.Lerp(.5f, 1, share)), position);
		ResetPhysicsInterpolation();
		SetShare(share);
		StartEffect();
	}

	/// <summary>Starts at full strength, unturned, for a spawner that only places the burst.</summary>
	public void OnSpawnedFromPool()
	{
		Basis = Basis.Identity;
		SetShare(1);
		StartEffect();
	}

	private void SetShare(float share)
	{
		AmountRatio = share;
		foreach (var layer in _layers) layer.AmountRatio = share;
	}

	public void OnDespawnedToPool()
	{
		_isActive = false;
		Emitting = false;
		foreach (var layer in _layers) layer.Emitting = false;
		_timer?.Stop();
	}

	public override void _Process(double delta)
	{
		_sheetAge += (float)delta;
		float age = Mathf.Min(1, _sheetAge / SheetDuration);
		foreach (var sheet in Sheets)
		{
			sheet.Visible = age < 1;
			sheet.SetInstanceShaderParameter(AgeParam, age);
		}
		if (age >= 1) SetProcess(false);
	}

	private void StartEffect()
	{
		_isActive = true;
		Restart();
		Emitting = true;
		foreach (var layer in _layers)
		{
			layer.Restart();
			layer.Emitting = true;
		}
		_sheetAge = 0;
		foreach (var sheet in Sheets)
		{
			sheet.Visible = true;
			sheet.SetInstanceShaderParameter(AgeParam, 0f);
			sheet.SetInstanceShaderParameter(SeedParam, Cosmetic.Randf());
		}
		SetProcess(Sheets.Length > 0);
		_timer?.Start();
	}

	private void OnTimerExpired()
	{
		if (!_isActive)
		{
			return;
		}

		if (ScenePool.IsTracked(this))
		{
			ScenePool.Despawn(this);
			return;
		}

		QueueFree();
	}
}
