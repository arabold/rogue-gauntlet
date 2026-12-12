using System.Collections.Generic;
using Godot;

/// <summary>
/// Keeps an open lava lake alive: now and then a molten blob (<see cref="LavaEruption"/>) bursts out of open lava near
/// the middle of the view, arcs and falls back in. The generator's basin pass hands it the lake's open cells, well
/// clear of shores and bridges. Each blob carries a light, so at most <see cref="MaxLive"/> fly at once: the Mobile
/// renderer lights each mesh with at most eight omni lights, which the hero's light and the fixtures already share.
/// Only explored lava erupts, so blobs never give away what the fog still hides. Purely cosmetic: blobs harm no one,
/// and every roll comes from the floor's cosmetic stream, so layout, loot and saves never notice them.
/// </summary>
[GlobalClass]
public partial class LavaEruptions : Node3D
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
	/// <summary>How far from the view's center a blob may burst out, which keeps blobs where the hero looks.</summary>
	[Export(PropertyHint.Range, "2,60,0.5,suffix:m")] public float Reach { get; set; } = 16f;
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

	/// <summary>The open cells' centers, on the lava surface, that blobs burst out of.</summary>
	public IReadOnlyList<Vector3> Sites => _sites;

	private Vector3[] _sites = [];
	private readonly List<Vector3> _candidates = [];
	private RandomNumberGenerator _random;
	private FloorDiscovery _discovery;
	private Cooldown _wait;

	/// <summary>Erupts from <paramref name="sites"/>, rolling on the cosmetic stream of <paramref name="floorSeed"/>.</summary>
	public void Initialize(Vector3[] sites, ulong floorSeed)
	{
		_sites = sites ?? [];
		_random = GenerationRandom.Create(floorSeed, GenerationRandom.Cosmetic, "basin-eruptions");
		_wait.Start(NextWait());
	}

	public override void _EnterTree() => _discovery = this.GetAncestorOrNull<Level>()?.Discovery;

	public override void _Ready()
	{
		if (Eruption != null) return;
		GD.PushError($"{Name}: assign a LavaEruption Eruption scene.");
		SetProcess(false);
	}

	public override void _Process(double delta)
	{
		if (_random == null || _sites.Length == 0 || !_wait.Tick(delta)) return;
		_wait.Start(NextWait());
		if (InFlight() >= MaxLive || GetViewport().GetCamera3D() is not { } camera || !TryPickSite(camera, out var site)) return;

		// Both ends stay inside the open cell around the site, which more lava rings.
		var cell = new Vector3(Scatter, 0, Scatter);
		Vector3 launch = site + new Vector3(_random.RandfRange(-Scatter, Scatter), 0, _random.RandfRange(-Scatter, Scatter));
		Vector3 hop = Vector3.Forward.Rotated(Vector3.Up, _random.RandfRange(0, Mathf.Tau)) * _random.RandfRange(MinHop, MaxHop);
		Vector3 landing = site + (launch + hop - site).Clamp(-cell, cell);
		float rise = _random.RandfRange(MinRise, MaxRise);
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

	private float NextWait() => _random.RandfRange(MinInterval, MaxInterval);

	/// <summary>Picks an explored site in view near its center, where the hero is looking.</summary>
	private bool TryPickSite(Camera3D camera, out Vector3 site)
	{
		Vector3 center = camera.ViewCenterAt(GlobalPosition.Y);
		// Not ExplorationVisibility, which hides everything until exploration starts: a level that never explores, such
		// as the map harness's, shows its lava erupting.
		bool fogged = _discovery?.RevealedTiles != null;
		_candidates.Clear();
		foreach (var candidate in _sites)
		{
			if ((center - candidate).Xz().LengthSquared() > Reach * Reach
				|| fogged && !_discovery.IsRevealedAt(candidate)
				|| !camera.IsPositionInFrustum(candidate + Vector3.Up)) continue;
			_candidates.Add(candidate);
		}
		site = _candidates.Count > 0 ? _candidates[_random.RandiRange(0, _candidates.Count - 1)] : default;
		return _candidates.Count > 0;
	}
}