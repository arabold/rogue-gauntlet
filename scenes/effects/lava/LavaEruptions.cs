using Godot;

/// <summary>
/// Keeps an open lava lake alive: now and then a molten blob (<see cref="LavaEruption"/>) bursts out of open lava, arcs
/// and falls back in. Each blob carries a light, so at most <see cref="MaxLive"/> fly at once: the Mobile renderer lights
/// each mesh with at most eight omni lights, which the hero's light and the fixtures already share. Blobs harm no one.
/// </summary>
[GlobalClass]
public partial class LavaEruptions : LavaAmbience
{
	/// <summary>The eruption scene; its root must be a <see cref="LavaEruption"/>.</summary>
	[Export] public PackedScene Eruption { get; set; }
	[ExportGroup("Timing")]
	[Export(PropertyHint.Range, "0.1,30,0.1,suffix:s")] public float MinInterval { get; set; } = .7f;
	[Export(PropertyHint.Range, "0.1,30,0.1,suffix:s")] public float MaxInterval { get; set; } = 2.4f;
	/// <summary>
	/// Most blobs, and so lights, in flight at once. Up to five fixture lights reach the lake around a site on a Sanctum
	/// floor, so two blobs and the hero's light fill the eight a mesh can take.
	/// </summary>
	[Export(PropertyHint.Range, "1,8,1")] public int MaxLive { get; set; } = 2;
	[ExportGroup("Placement")]
	/// <summary>How far from its cell's center a blob may leave or land: the open cell itself, ringed by more lava.</summary>
	[Export(PropertyHint.Range, "0,2,0.05,suffix:m")] public float Scatter { get; set; } = 1.6f;
	[ExportGroup("Flight")]
	/// <summary>How high above the lava a blob peaks.</summary>
	[Export(PropertyHint.Range, "0.2,10,0.05,suffix:m")] public float MinRise { get; set; } = 1.4f;
	[Export(PropertyHint.Range, "0.2,10,0.05,suffix:m")] public float MaxRise { get; set; } = 3.4f;
	/// <summary>How far a blob travels before it falls back in.</summary>
	[Export(PropertyHint.Range, "0,4,0.05,suffix:m")] public float MinHop { get; set; } = .6f;
	[Export(PropertyHint.Range, "0,4,0.05,suffix:m")] public float MaxHop { get; set; } = 2.4f;
	/// <summary>Pulls blobs back down: a flight lasts as long as its rise takes under it, so every arc reads as thrown.</summary>
	[Export(PropertyHint.Range, "1,40,0.5,suffix:m/s²")] public float Gravity { get; set; } = 7f;

	protected override string SeedKey => "basin-eruptions";
	private Cooldown _wait;

	protected override void OnInitialized() => _wait.Start(NextWait());

	public override void _Ready()
	{
		if (Eruption != null) return;
		GD.PushError($"{Name}: assign a LavaEruption Eruption scene.");
		SetProcess(false);
	}

	public override void _Process(double delta)
	{
		if (Random == null || Sites.Count == 0 || !_wait.Tick(delta)) return;
		_wait.Start(NextWait());
		if (InFlight() >= MaxLive || !TryPickSite(out var site)) return;

		// Both ends stay inside the open cell around the site, which more lava rings.
		var cell = new Vector3(Scatter, 0, Scatter);
		Vector3 launch = site + new Vector3(Random.RandfRange(-Scatter, Scatter), 0, Random.RandfRange(-Scatter, Scatter));
		Vector3 hop = Vector3.Forward.Rotated(Vector3.Up, Random.RandfRange(0, Mathf.Tau)) * Random.RandfRange(MinHop, MaxHop);
		Vector3 landing = site + (launch + hop - site).Clamp(-cell, cell);
		float rise = Random.RandfRange(MinRise, MaxRise);
		ScenePool.Spawn<LavaEruption>(Eruption, this).Play(launch, landing, rise, 2 * Mathf.Sqrt(2 * rise / Gravity));
	}

	/// <summary>Blobs still flying or glowing: a finished blob leaves for the pool.</summary>
	private int InFlight()
	{
		int count = 0;
		for (int i = GetChildCount() - 1; i >= 0; i--)
			if (GetChild(i) is LavaEruption) count++;
		return count;
	}

	private float NextWait() => Random.RandfRange(MinInterval, MaxInterval);
}
