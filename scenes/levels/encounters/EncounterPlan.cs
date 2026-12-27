using Godot;

/// <summary>
/// A floor's special encounters from its realm's <see cref="RealmEncounterProfile"/>, decided once by its mob factory before generation places anything. Generation resolves
/// the gatekeeper site and applies the nest and gatekeeper scenes to spawn points; the level's encounter controller only
/// reads it to seal the gatekeeper's room. <see cref="GatekeeperId"/> marks a gatekeeper floor even when its scene is
/// missing, so a misconfigured floor is reported.
/// </summary>
public sealed record EncounterPlan(RealmEncounterProfile Definition, PackedScene Nest, PackedScene Gatekeeper, string GatekeeperId)
{
	/// <summary>The space the gatekeeper needs around it.</summary>
	public LargeActorFitProfile GatekeeperFit => Definition.GatekeeperFit;
}