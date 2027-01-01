using Godot;
using System.Collections.Generic;

/// <summary>
/// Instant line-of-sight beam spell fired from the caster's muzzle along its facing. Clips on solid walls/props
/// (<see cref="WorldSight.ClearDistance"/>), strikes the first opposing actor inside the beam cylinder, and spans
/// a pooled camera-facing ribbon visual between muzzle and impact point.
/// </summary>
public partial class BeamSpell : Node, ICombatSpell
{
	[Export] public string SpellName { get; set; } = "Beam";
	[Export] public DamageElement Element { get; set; } = DamageElement.None;
	[Export] public AttackDefenseTraits DefenseTraits { get; set; } = AttackDefenseTraits.Guardable | AttackDefenseTraits.Dodgeable;
	[Export(PropertyHint.Range, "0.5,40,0.1,suffix:m")] public float Range { get; set; } = 18.0f;
	[Export(PropertyHint.Range, "0.05,3,0.05,suffix:m")] public float BeamHalfWidth { get; set; } = 0.45f;
	[Export(PropertyHint.Range, "0,5,0.05,suffix:m")] public float OriginHeight { get; set; } = 1.4f;
	[Export(PropertyHint.Range, "0,5,0.05,suffix:m")] public float TargetHeight { get; set; } = 1.1f;
	[Export] public bool BypassArmor { get; set; }
	[Export] public PackedScene BeamScene { get; set; }
	[Export] public Effect[] Effects { get; set; } = [];

	private readonly List<Node3D> _candidates = [];
	private ulong _sequence;

	public string DisplayName => SpellName ?? "";
	public int LevelCount => 1;
	public DamageDeliveryKind? Delivery => DamageDeliveryKind.Projectile;
	public IEnumerable<DescriptionLine> DescribeLevel(in SpellPower power) => [];
	public AttackWarning Warning(int level) =>
		level == 1 && float.IsFinite(Range) && Range > 0 ? AttackWarning.Aimed(Range, 0f) : default;

	public bool CanCast(in SpellCastContext context) =>
		GodotObject.IsInstanceValid(context.Caster) && context.Caster.IsInsideTree()
		&& context.Power.Level == 1 && float.IsFinite(Range) && Range > 0
		&& BeamScene != null && Effect.AreValid(Effects);

	public void Cancel() { }

	public bool Cast(in SpellCastContext context, RandomNumberGenerator random)
	{
		if (!CanCast(in context) || random == null) return false;
		Node3D caster = context.Caster;
		World3D world = caster.GetWorld3D();
		Vector3 origin = (caster.FindChild("Muzzle", true, false) as Node3D)?.GlobalPosition
			?? caster.GlobalPosition + Vector3.Up * OriginHeight;

		Vector3 forward = ResolveAimForward(caster);
		float verticalSlope = 0f;
		if (GodotObject.IsInstanceValid(context.Target) && context.Target.IsInsideTree())
		{
			float horizDist = Mathf.Max(1f, caster.GlobalPosition.HorizontalDistanceTo(context.Target.GlobalPosition));
			verticalSlope = (context.Target.GlobalPosition.Y + TargetHeight - origin.Y) / horizDist;
		}
		Vector3 dir = (forward + Vector3.Up * verticalSlope).Normalized();

		float maxDist = WorldSight.ClearDistance(world, origin, dir, Range);
		Node3D struck = FindClosestTargetInBeam(caster, world, origin, dir, maxDist, out float struckDist);
		Vector3 end = origin + dir * Mathf.Max(0.1f, struckDist);

		if (struck != null)
		{
			AttackStats hitStats = context.Power.ResolveDamage(1f);
			var (amount, critical) = hitStats.Roll(random);
			var payload = new ContactPayload(Effects ?? [], context.Power.Level, context.Power.EffectScale);
			var contact = payload.Carry(new DamageContext
			{
				ExecutionId = new AttackIdentity(caster.GetInstanceId(), ++_sequence),
				Parent = context.Parent,
				SourceNode = this,
				OwnerNode = caster,
				Credit = context.Credit,
				Faction = HurtBoxComponent.GetDamageSource(caster),
				Random = random,
				DefenseTraits = DefenseTraits,
				DeliveryKind = DamageDeliveryKind.Projectile,
				Element = Element,
				BypassArmor = BypassArmor,
				IncomingDirection = dir,
				Amount = amount,
				Critical = critical
			});
			((ICombatDamageable)struck).ResolveDamage(in contact);
		}

		SpawnBeamVisual(caster, origin, end);
		return true;
	}

	private static Vector3 ResolveAimForward(Node3D caster)
	{
		var controller = caster.GetNodeOrNull<AttackController>("AttackController")
			?? caster.GetNodeOrNull<AttackController>("PlayerAttackController");
		if (controller is { HasCommittedFacing: true } && controller.CommittedFacing.TryNormalizeHorizontal(out var committed))
			return committed;
		return (-caster.GlobalBasis.Z).TryNormalizeHorizontal(out var forward) ? forward : Vector3.Forward;
	}

	private Node3D FindClosestTargetInBeam(Node3D caster, World3D world, Vector3 origin, Vector3 dir, float maxDist, out float bestAlong)
	{
		CombatAllegiance.CollectHostileCandidates(caster.GetTree(), caster, _candidates);
		Node3D struck = null;
		bestAlong = maxDist;
		Vector2 originXz = origin.Xz();
		Vector2 dirXz = dir.Xz();
		float dirXzLenSq = dirXz.LengthSquared();
		Vector2 rayXz = dirXzLenSq > 0.0001f ? dirXz / Mathf.Sqrt(dirXzLenSq) : Vector2.Zero;

		foreach (Node3D candidate in _candidates)
		{
			if (candidate is not ICombatDamageable || !AttackController.IsLivingTarget(candidate) || candidate.GetWorld3D() != world)
				continue;
			Vector3 center = candidate.GlobalPosition + Vector3.Up * TargetHeight;
			float along = (center - origin).Dot(dir);
			if (along <= 0f || along > bestAlong) continue;

			Vector2 toCandidateXz = candidate.GlobalPosition.Xz() - originXz;
			float projXz = toCandidateXz.Dot(rayXz);
			if (projXz < 0f) continue;

			float perpDist = (toCandidateXz - rayXz * projXz).Length();
			float bodyRadius = AreaSpellTargets.BodyRadius(candidate);
			if (perpDist > BeamHalfWidth + bodyRadius) continue;

			Vector3 hitPoint = origin + dir * along;
			if (Mathf.Abs(hitPoint.Y - center.Y) > 1.3f) continue;
			if (!WorldSight.IsClear(world, origin, hitPoint)) continue;

			struck = candidate;
			bestAlong = along;
		}
		return struck;
	}

	private void SpawnBeamVisual(Node3D caster, Vector3 start, Vector3 end)
	{
		Node parent = AreaCastLifecycle.WorldEffectsParent(caster) ?? caster.GetParent();
		if (BeamScene == null || parent == null) return;
		Vector3 delta = end - start;
		float length = delta.Length();
		if (length < 0.05f) return;
		Vector3 along = delta / length;
		Vector3 view = caster.GetViewport().GetCamera3D()?.GlobalBasis.Z ?? Vector3.Back;
		Vector3 across = view.Cross(along);
		if (across.IsZeroApprox()) across = Vector3.Up.Cross(along);
		across = across.Normalized();
		var basis = new Basis(along * length, across, along.Cross(across));
		var beam = ScenePool.Spawn<Node3D>(BeamScene, parent);
		beam.GlobalTransform = new Transform3D(basis, (start + end) * 0.5f);
		beam.ResetPhysicsInterpolation();
	}
}