using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A chain of arcs, each landing a focused hit: the first strikes the aimed monster and each later one the nearest
/// unvisited monster within <see cref="ChainBounceRadius"/> of the last, one hop every <see cref="HopInterval"/>. A chain
/// that <see cref="RelaysThroughCaster"/> and runs out of monsters returns to the caster, using up that hop, and strikes
/// again from there as far as the spell's radius, with every monster eligible again; any other chain ends there. The
/// level's shot count is its hops.
/// </summary>
[GlobalClass]
public partial class ChainDelivery : TargetedDelivery
{
	/// <summary>Maximum hop distance in metres between consecutive targets, to the body's edge.</summary>
	[Export] public float ChainBounceRadius { get; set; } = 6.5f;

	/// <summary>
	/// When no unvisited monster lies within hop range, the chain returns to the caster, using up that hop, and strikes
	/// again from there as far as <see cref="TargetedSpellDefinition.Radius"/>, with every monster eligible again. Off for
	/// monsters, whose chain would bounce through the monster.
	/// </summary>
	[Export] public bool RelaysThroughCaster { get; set; }

	/// <summary>Seconds between consecutive hops, so the bounce reads.</summary>
	[Export(PropertyHint.Range, "0,0.5,0.01")] public float HopInterval { get; set; } = .06f;

	public override bool CanShow(Node visual) => visual is LightningArc { Timeline: not null };
	public override bool IsValidLevel(int level) =>
		float.IsFinite(ChainBounceRadius) && ChainBounceRadius > 0 && float.IsFinite(HopInterval) && HopInterval >= 0;
	public override IEnumerable<DescriptionLine> DescribeLevel(int level) => RelaysThroughCaster ? ["Bounces back through you"] : [];

	public override void Release(TargetedVolley volley)
	{
		var cast = volley.Cast;
		var visited = new HashSet<Node3D>();
		Vector3 from = cast.Origin, start = cast.Origin + Vector3.Up;
		bool atCaster = true;
		for (int hop = 0; hop < volley.Shots; hop++)
		{
			float delay = hop * HopInterval;
			Node3D target = hop == 0 ? volley.Candidates.FirstOrDefault()
				: NextTarget(cast.Targets, from, visited, cast.World, atCaster ? volley.Definition.Radius : ChainBounceRadius);
			if (target == null)
			{
				// With nothing aimed at, the first arc still flies ahead.
				if (hop == 0) Arc(volley, start, volley.Ahead(cast.Facing) + Vector3.Up, hop, delay);
				else if (RelaysThroughCaster && !atCaster)
				{
					Arc(volley, start, cast.Origin + Vector3.Up, hop, delay);
					visited.Clear(); from = cast.Origin; start = cast.Origin + Vector3.Up; atCaster = true;
					continue;
				}
				break;
			}
			visited.Add(target);
			Vector3 position = target.GlobalPosition;
			Arc(volley, start, position + Vector3.Up, hop, delay, target);
			volley.ScheduleHit(target, from, position, delay);
			from = position; start = position + Vector3.Up; atCaster = false;
		}
	}

	/// <summary>
	/// Shows the <paramref name="hop"/>-th arc from <paramref name="start"/> to <paramref name="end"/>, striking after
	/// <paramref name="delay"/>; one that strikes a body, <paramref name="struck"/>, leaves its mark on it and the floor.
	/// </summary>
	private static void Arc(TargetedVolley volley, Vector3 start, Vector3 end, int hop, float delay, Node3D struck = null)
	{
		var arc = volley.VisualScene.Instantiate<LightningArc>();
		arc.Configure(start, end, volley.SpellId ^ (ulong)hop * 7919UL, struck);
		arc.ConfigureLevel(volley.Level);
		arc.Timeline.StartDelay = delay;
		// One crack a cast: the hops that follow only snap, and so does a bolt that strikes nobody.
		if (hop > 0 || struck == null) arc.Hush();
		volley.Group.AddChild(arc);
	}

	/// <summary>The nearest targetable, unvisited monster (a nest only without one) in sight of <paramref name="from"/> whose body edge lies within <paramref name="reach"/>.</summary>
	private static Node3D NextTarget(IEnumerable<Node3D> candidates, Vector3 from, HashSet<Node3D> visited, World3D world, float reach) =>
		candidates.Where(candidate => !visited.Contains(candidate) && AttackController.IsTargetable(candidate))
			.Select(candidate => (Target: candidate, Distance: AreaSpellTargets.EdgeDistance(candidate, from)))
			.Where(candidate => candidate.Distance <= reach)
			.OrderBy(candidate => AttackController.IsLastResort(candidate.Target)).ThenBy(candidate => candidate.Distance)
			.FirstOrDefault(candidate => AreaSpellTargets.IsVisible(candidate.Target, world, from)).Target;
}
