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

	/// <summary>Seconds between consecutive waves when <see cref="WavesByLevel"/> exceeds 1.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.01")] public float WaveInterval { get; set; } = .45f;

	public override bool IsArea => true;
	public override bool Splashes => true;
	public override bool SpawnsGroundAtCastOrigin => true;
	public int WavesAt(int level) => SpellLevels.WavesAt(WavesByLevel, level);
	public override bool CanShow(Node visual) => visual is IFallingStrikeVisual { CanFall: true };
	public override bool IsValidLevel(int level) => SpellLevels.IsValidWaves(WavesByLevel, WaveInterval, level - 1);
	public override IEnumerable<string> DescribeLevel(int level) => WavesAt(level) is > 1 and var waves ? [$"{waves} waves"] : [];

	public override void Release(TargetedVolley volley)
	{
		var candidates = volley.Candidates;
		int count = volley.Shots, level = volley.Level;
		var cosmetic = new RandomNumberGenerator { Seed = volley.SpellId ^ volley.NextSequence() * 7919UL };
		int waves = WavesAt(level), debrisPerWave = Mathf.Max(2, level + 1);
		for (int wave = 0; wave < waves; wave++)
		{
			float waveDelay = wave * WaveInterval;
			GenerationRandom.Shuffle(candidates, volley.Cast.Random);
			for (int i = 0; i < count; i++)
			{
				Node3D target = i < candidates.Count ? candidates[i] : null;
				Vector3 position = target?.GlobalPosition ?? volley.ClearSpot(cosmetic);
				volley.ScheduleStrike(position, Drop(volley, volley.VisualScene, position, i, waveDelay, wave, cosmetic: false));
			}
			if (volley.DebrisScene != null)
				for (int i = 0; i < debrisPerWave; i++)
					Drop(volley, volley.DebrisScene, volley.ClearSpot(cosmetic), count + i, waveDelay, wave, cosmetic: true);
		}
	}

	/// <summary>
	/// Drops the <paramref name="index"/>-th fall of a wave from <paramref name="scene"/> onto <paramref name="floor"/>
	/// after <paramref name="delay"/> and returns when it lands; a scene that cannot fall shows nothing.
	/// </summary>
	private static double Drop(TargetedVolley volley, PackedScene scene, Vector3 floor, int index, float delay, int wave, bool cosmetic)
	{
		Node node = scene.Instantiate();
		if (node is not IFallingStrikeVisual falling) { node?.Free(); return 0; }
		// The spell's running count varies each cast's shapes, the wave and index each fall's.
		ulong shapeSeed = volley.SpellId ^ (volley.Sequence << 8) ^ (ulong)(wave * 31 + index + 1) * 7919UL;
		return falling.Drop(volley.Group, floor, new FallingStrike(volley.Level, delay, index, cosmetic, shapeSeed, volley.Visibility));
	}
}
