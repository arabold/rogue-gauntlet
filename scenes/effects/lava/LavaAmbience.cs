using System.Collections.Generic;
using Godot;

/// <summary>
/// Something that happens now and then over an open lava lake, near the middle of the view. The generator's basin pass
/// hands it the lake's open cells, well clear of shores and bridges. Only explored lava takes part, so nothing gives away
/// what the fog still hides. Purely cosmetic: every roll comes from the floor's cosmetic stream, so layout, loot and
/// saves never notice it.
/// </summary>
[GlobalClass]
public abstract partial class LavaAmbience : Node3D
{
	[ExportGroup("Placement")]
	/// <summary>How far from the view's center a site may lie, which keeps the effect where the hero looks.</summary>
	[Export(PropertyHint.Range, "2,60,0.5,suffix:m")] public float Reach { get; set; } = 16f;

	/// <summary>The open cells' centers, on the lava surface.</summary>
	public IReadOnlyList<Vector3> Sites => _sites;

	/// <summary>The cosmetic stream; null until <see cref="Initialize"/>.</summary>
	protected RandomNumberGenerator Random { get; private set; }
	/// <summary>Names this effect's own cosmetic stream, so adding one never changes another's rolls.</summary>
	protected abstract string SeedKey { get; }

	private Vector3[] _sites = [];
	private readonly List<Vector3> _candidates = [];
	private FloorDiscovery _discovery;

	/// <summary>Plays over <paramref name="sites"/>, rolling on the cosmetic stream of <paramref name="floorSeed"/>.</summary>
	public void Initialize(Vector3[] sites, ulong floorSeed)
	{
		_sites = sites ?? [];
		Random = GenerationRandom.Create(floorSeed, GenerationRandom.Cosmetic, SeedKey);
		OnInitialized();
	}

	protected virtual void OnInitialized() { }

	public override void _EnterTree() => _discovery = this.GetAncestorOrNull<Level>()?.Discovery;

	/// <summary>Whether a site in view may be picked now.</summary>
	protected virtual bool Accepts(Vector3 site) => true;

	/// <summary>Picks an explored site in view near its center, where the hero is looking.</summary>
	protected bool TryPickSite(out Vector3 site)
	{
		site = default;
		if (GetViewport().GetCamera3D() is not { } camera) return false;
		Vector3 center = camera.ViewCenterAt(GlobalPosition.Y);
		// Not ExplorationVisibility, which hides everything until exploration starts: a level that never explores, such
		// as the map harness's, shows its lava at work.
		bool fogged = _discovery?.RevealedTiles != null;
		_candidates.Clear();
		foreach (var candidate in _sites)
		{
			if ((center - candidate).Xz().LengthSquared() > Reach * Reach
				|| fogged && !_discovery.IsRevealedAt(candidate)
				|| !camera.IsPositionInFrustum(candidate + Vector3.Up) || !Accepts(candidate)) continue;
			_candidates.Add(candidate);
		}
		if (_candidates.Count == 0) return false;
		site = _candidates[Random.RandiRange(0, _candidates.Count - 1)];
		return true;
	}
}
