using Godot;

/// <summary>Maps an attack style to one actor rig's clip and normalized contact window.</summary>
[GlobalClass]
public partial class AttackAnimationBinding : Resource
{
	[Export] public StringName Style { get; set; } = "";
	/// <summary>Semantic dual-wield style on this rig when paired with an off-hand melee weapon.</summary>
	[Export] public StringName DualWieldStyle { get; set; } = "";
	[Export] public StringName Clip { get; set; } = "";
	/// <summary>Optional preparation pose/clip played before contact; Clip then plays from release through recovery.</summary>
	[Export] public StringName WindUpClip { get; set; } = "";
	[Export(PropertyHint.Range, "0,1,0.01")] public float ContactStart { get; set; } = 0.3f;
	[Export(PropertyHint.Range, "0,1,0.01")] public float ContactEnd { get; set; } = 0.7f;
	/// <summary>
	/// Share of the clip from which the next shot may cut the recovery short, before the clip lowers the weapon: a
	/// crossbow stays raised between shots and the next one skips the raise (<see cref="AttackController.CanRefire"/>).
	/// 0 for clips that never refire; otherwise at or after the contact.
	/// </summary>
	[Export(PropertyHint.Range, "0,1,0.01")] public float RefireStart { get; set; }

	/// <summary>
	/// How hard the clip strikes the floor, at a normalized execution time independent of damage and spell release. Every
	/// clip whose fists or feet come down on the floor needs one.
	/// </summary>
	[Export] public GroundImpact Ground { get; set; }
	[Export(PropertyHint.Range, "0.01,1,0.01")] public float GroundContact { get; set; } = .5f;
	[Export(PropertyHint.Range, "0,6,0.05,suffix:m")] public float GroundOffset { get; set; }
	[Export(PropertyHint.Range, "0.1,4,0.05,suffix:m")] public float GroundRadius { get; set; } = 1f;

	/// <summary>Reject incomplete or ambiguous bindings before accepting an action.</summary>
	public bool IsValid => !string.IsNullOrWhiteSpace(Style) && !string.IsNullOrWhiteSpace(Clip)
		&& float.IsFinite(ContactStart) && float.IsFinite(ContactEnd)
		&& ContactStart >= 0 && ContactEnd >= ContactStart && ContactEnd <= 1
		&& (Ground == null || Ground.IsValid)
		&& (string.IsNullOrWhiteSpace(WindUpClip) || ContactStart > 0)
		&& float.IsFinite(RefireStart) && (RefireStart == 0 || (RefireStart >= ContactEnd && RefireStart < 1));
}