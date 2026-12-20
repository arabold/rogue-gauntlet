using Godot;
using System.Collections.Generic;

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
		visual is WaterSpellVisual { RingAtRadius: true } water && water.ConfigureArea(level, radius);

	public override DamageContext Contact(in DamageContext contact) => contact with { ForcedPush = RepelPush };
	public override Contacts Start(LingeringAreaField field) => new Repels(this, field);

	/// <summary>Each enemy's next allowed repel.</summary>
	private sealed class Repels(RepellingWallDelivery delivery, LingeringAreaField field) : Contacts
	{
		private readonly Dictionary<Node3D, double> _nextRepel = [];
		private readonly List<Node3D> _due = [];

		public override void Tick(IReadOnlyList<Node3D> targets, float delta)
		{
			_due.Clear();
			for (int i = 0; i < targets.Count; i++)
			{
				Node3D target = targets[i];
				if (!_nextRepel.TryGetValue(target, out double next) || field.Clock >= next) _due.Add(target);
			}
			if (_due.Count > 0) field.Resolve(_due, field.Cast.Origin, target => _nextRepel[target] = field.Clock + delivery.RepelSeconds);
		}
	}
}