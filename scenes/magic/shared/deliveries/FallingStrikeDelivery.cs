using Godot;
using System.Collections.Generic;

/// <summary>
/// Strikes falling on monsters anywhere within the spell's reach. Each wave drops one strike on each of up to the
/// level's count of shuffled monsters and the rest on random clear spots, where they still strike whoever stands there,
/// plus cosmetic debris (<see cref="TargetedSpell.DebrisScene"/>). Each strike lands when its visual's fall does
/// (<see cref="IFallingStrikeVisual"/>).
/// </summary>
[GlobalClass]
public partial class FallingStrikeDelivery : TargetedDelivery
{
	/// <summary>Number of staggered waves released per cast at each level; empty releases one wave.</summary>
	[Export] public int[] WavesByLevel { get; set; } = [];

	/// <summary>Lock one point at a time. Each landing aims the next warning at the same target if still in sight and reach.</summary>
	[Export] public bool RetargetOnImpact { get; set; }

	/// <summary>Seconds between consecutive waves when <see cref="WavesByLevel"/> exceeds 1.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.01")] public float WaveInterval { get; set; } = .45f;

	/// <summary>Lead delay added before each fall so <see cref="LandingMarkerScene"/> has time to warn on the floor.</summary>
	[Export(PropertyHint.Range, "0,5,0.05,suffix:s")] public float LeadTime { get; set; }

	/// <summary>Optional <see cref="StrikeLandingMarker"/> scene spawned at each non-cosmetic strike point.</summary>
	[Export] public PackedScene LandingMarkerScene { get; set; }

	/// <summary>When false, standing ground spawns under each strike landing spot instead of the caster origin.</summary>
	[Export] public bool GroundAtCastOrigin { get; set; } = true;

	/// <summary>Defense traits for point strikes (drives both contact resolution and landing ring threat tint).</summary>
	[Export] public AttackDefenseTraits DefenseTraits { get; set; } = AttackDefenseTraits.Guardable;

	public override bool IsArea => true;
	public override bool Splashes => true;
	public override bool SpawnsGroundAtCastOrigin => GroundAtCastOrigin;
	public override bool MarksLandingSpots => LandingMarkerScene != null;
	public override AttackDefenseTraits PointDefenseTraits => DefenseTraits;
	public int WavesAt(int level) => SpellLevels.WavesAt(WavesByLevel, level);
	public override bool CanShow(Node visual) => visual is IFallingStrikeVisual { CanFall: true };
	public override bool IsValidLevel(int level) => SpellLevels.IsValidWaves(WavesByLevel, WaveInterval, level - 1)
		&& float.IsFinite(LeadTime) && LeadTime >= 0;
	public override IEnumerable<DescriptionLine> DescribeLevel(int level) => WavesAt(level) is > 1 and var waves ? [$"{waves} waves"] : [];

	public override void Release(TargetedVolley volley)
	{
		if (RetargetOnImpact)
		{
			if (volley.Candidates.Count > 0) Pursue(volley, volley.Candidates[0], 0);
			return;
		}
		var candidates = volley.Candidates;
		int count = volley.Shots, level = volley.Level;
		var cosmetic = new RandomNumberGenerator { Seed = volley.SpellId ^ volley.NextSequence() * 7919UL };
		int waves = WavesAt(level), debrisPerWave = Mathf.Max(2, level + 1);
		for (int wave = 0; wave < waves; wave++)
		{
			float waveDelay = wave * WaveInterval;
			float strikeDelay = waveDelay + LeadTime;
			GenerationRandom.Shuffle(candidates, volley.Cast.Random);
			for (int i = 0; i < count; i++)
			{
				Node3D target = i < candidates.Count ? candidates[i] : null;
				Vector3 position = target?.GlobalPosition ?? volley.ClearSpot(cosmetic);
				double impact = Drop(volley, volley.VisualScene, position, i, strikeDelay, wave, cosmetic: false);
				volley.ScheduleStrike(position, impact);
				if (LandingMarkerScene != null)
				{
					var marker = ScenePool.Spawn<StrikeLandingMarker>(LandingMarkerScene, volley.Group);
					marker.Show(position, volley.Definition.HitRadius, waveDelay, Mathf.Max(0.1f, (float)impact - waveDelay), DefenseTraits.ThreatTier());
				}
			}
			if (volley.DebrisScene != null)
				for (int i = 0; i < debrisPerWave; i++)
					Drop(volley, volley.DebrisScene, volley.ClearSpot(cosmetic), count + i, strikeDelay, wave, cosmetic: true);
		}
	}

	/// <summary>Each aim commits immediately. Moving escapes that hit, and leaving the caster's reach ends the rain.</summary>
	private void Pursue(TargetedVolley volley, Node3D target, int wave)
	{
		var cast = volley.Cast;
		if (!cast.IsCasterAlive(checkHealth: true) || !AreaSpellTargets.IsEligible(target, cast.World, cast.Caster.GlobalPosition)
			|| !AreaSpellTargets.Reaches(target, cast.Caster.GlobalPosition, volley.Definition.Radius)) return;

		Vector3 position = target.GlobalPosition;
		double impact = Drop(volley, volley.VisualScene, position, 0, LeadTime, wave, cosmetic: false);
		if (impact <= 0) return;
		if (LandingMarkerScene != null && LeadTime > 0)
		{
			var marker = ScenePool.Spawn<StrikeLandingMarker>(LandingMarkerScene, volley.Group);
			marker.Show(position, volley.Definition.HitRadius, 0, LeadTime, DefenseTraits.ThreatTier());
		}
		volley.ScheduleStrike(position, impact, onLanding: wave + 1 < WavesAt(volley.Level)
			? () => Pursue(volley, target, wave + 1) : null);
	}

	private static readonly Dictionary<PackedScene, bool> PooledVisuals = [];

	/// <summary>
	/// Drops the <paramref name="index"/>-th fall of a wave from <paramref name="scene"/> onto <paramref name="floor"/>
	/// after <paramref name="delay"/> and returns when it lands; a scene that cannot fall shows nothing.
	/// </summary>
	private static double Drop(TargetedVolley volley, PackedScene scene, Vector3 floor, int index, float delay, int wave, bool cosmetic)
	{
		Node node = IsPooledVisual(scene) ? ScenePool.Spawn<Node>(scene, volley.Group) : scene.Instantiate();
		if (node is not IFallingStrikeVisual falling)
		{
			if (ScenePool.IsTracked(node)) ScenePool.Despawn(node);
			else node?.Free();
			return 0;
		}
		// The spell's running count varies each cast's shapes, the wave and index each fall's.
		ulong shapeSeed = volley.SpellId ^ (volley.Sequence << 8) ^ (ulong)(wave * 31 + index + 1) * 7919UL;
		return falling.Drop(volley.Group, floor, new FallingStrike(volley.Level, delay, index, cosmetic, shapeSeed, volley.Visibility));
	}

	private static bool IsPooledVisual(PackedScene scene)
	{
		if (scene == null) return false;
		if (PooledVisuals.TryGetValue(scene, out bool pooled)) return pooled;
		Node probe = scene.Instantiate();
		pooled = probe is IPooledNode;
		probe.Free();
		PooledVisuals[scene] = pooled;
		return pooled;
	}
}