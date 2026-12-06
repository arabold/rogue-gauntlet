using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A ring of crystals that stays where it was cast and, once they stand, hits every enemy inside and shoves it
/// <see cref="RepelPush"/> back out, again every <see cref="RepelSeconds"/> while one keeps pushing in.
/// </summary>
[GlobalClass]
public partial class RepellingWallDelivery : LingeringDelivery
{
	/// <summary>An enemy inside the ring is hit again at most this often while it stays.</summary>
	[Export] public float RepelSeconds { get; set; } = .8f;

	/// <summary>Metres each hit shoves an enemy back out of the ring.</summary>
	[Export(PropertyHint.Range, "0,10,0.1,suffix:m")] public float RepelPush { get; set; } = 1.1f;

	public override string ContactName => "repel";
	public override bool IsValidLevel(int level) => float.IsFinite(RepelSeconds) && RepelSeconds > 0 && float.IsFinite(RepelPush) && RepelPush >= 0;

	public override bool ConfigureVisual(VisualEffectInstance visual, int level, float radius) =>
		visual is WaterSpellVisual { Area: true, Crystals: not null, Timeline: not null } water && water.ConfigureArea(level, radius);

	public override DamageContext Contact(in DamageContext contact) => contact with { ForcedPush = RepelPush };
	public override Contacts Start(LingeringAreaField field) => new Repels(this, field);

	/// <summary>Each enemy's next allowed repel.</summary>
	private sealed class Repels(RepellingWallDelivery delivery, LingeringAreaField field) : Contacts
	{
		private readonly Dictionary<Node3D, double> _nextRepel = [];

		public override void Tick(Node3D[] targets, float delta, float radius)
		{
			var due = targets.Where(target => !_nextRepel.TryGetValue(target, out double next) || field.Clock >= next).ToArray();
			if (due.Length > 0) field.Resolve(due, field.Cast.Origin, target => _nextRepel[target] = field.Clock + delivery.RepelSeconds);
		}
	}
}
