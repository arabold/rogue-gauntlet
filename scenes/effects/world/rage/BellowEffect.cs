using Godot;
using System.Linq;

/// <summary>
/// A roar and the angry breath after it: <see cref="Voice"/> leaves the mouth once, turned the way the actor faces, and
/// <see cref="Breath"/> follows the actor's nostrils (<see cref="WorldEffectHost.BreathAnchors"/>).
/// </summary>
[GlobalClass]
public partial class BellowEffect : WorldEffectInstance
{
	/// <summary>One emitter per nostril, blowing along its own +Z, also listed in <see cref="WorldEffectInstance.Emitters"/>.</summary>
	[Export] public GpuParticles3D[] Breath { get; set; } = [];
	/// <summary>What the roar throws out, such as its shock waves; it keeps its heading.</summary>
	[Export] public Node3D Voice { get; set; }

	private WorldEffectHost _actor;

	public override void Start(WorldEffectHost host, uint seed)
	{
		_actor = host;
		// An actor without nostrils to breathe from keeps the rest of the look.
		var silent = Breath.Skip(host.BreathAnchors.Length).ToArray();
		foreach (var emitter in silent) emitter.Visible = false;
		Emitters = [.. Emitters.Except(silent)];
		if (Voice != null)
		{
			if (host.BreathAnchors.Length > 0)
				Voice.GlobalPosition = host.BreathAnchors.Aggregate(Vector3.Zero, (sum, anchor) => sum + anchor.GlobalPosition) / host.BreathAnchors.Length;
			if (host.SurfaceController?.Target is { } model) Voice.Rotation = new Vector3(0, model.Rotation.Y, 0);
		}
		base.Start(host, seed);
	}

	protected override void ApplyVisuals()
	{
		base.ApplyVisuals();
		if (_actor == null) return;
		for (int i = 0; i < Mathf.Min(Breath.Length, _actor.BreathAnchors.Length); i++)
			Breath[i].GlobalTransform = new Transform3D(_actor.BreathAnchors[i].GlobalBasis.Orthonormalized().Scaled(GlobalBasis.Scale), _actor.BreathAnchors[i].GlobalPosition);
	}
}