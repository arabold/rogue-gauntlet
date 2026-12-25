using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The floor space everything standing on the finished floor takes up. Reachability only knows whether an actor fits
/// through a spot, so a prop wider than one could still stand into the furniture around it; here a prop's whole measured
/// footprint, visuals included, is held against its neighbours before it is placed.
/// </summary>
public partial class MapGenerator
{
	/// <summary>Free margin a generated prop keeps to furnishings and other props; it may stand flush against walls.</summary>
	private const float FootprintGap = .1f;

	private readonly record struct Standing(SolidOutline Outline, Rect2 Reach);

	/// <summary>Walls, furnishings and generated props standing on the floor, in generator space.</summary>
	private readonly List<Standing> _standing = [];
	private readonly List<(Node3D Node, Aabb Envelope)> _corridorFurnishings = [];

	/// <summary>Records the walls, doors and furnishings once rooms and corridors are final, before anything else is placed.</summary>
	private void CollectStanding()
	{
		foreach (var outline in StaticOutlines()) AddStanding(outline);
		var toLocal = GlobalTransform.AffineInverse();
		var furnishings = FloorContent.GetChildren().OfType<Room>().SelectMany(room => room.Furnishings).Concat(_corridorFurnishings);
		foreach (var (node, envelope) in furnishings)
			// Wall props the corridors displaced are gone.
			if (IsInstanceValid(node)) AddStanding(CollisionOutlines.FromBox(envelope, toLocal * node.GlobalTransform));
		foreach (var (door, _) in Floor.Doors)
			AddStanding(CollisionOutlines.FromBox(EnvelopeOf(door), toLocal * door.GlobalTransform));
	}

	/// <summary>Leaves out what lies flat enough to walk over, such as rugs: a prop may stand on it.</summary>
	private void AddStanding(SolidOutline outline)
	{
		if (outline.Top <= ClearanceGrid.MinimumBlockingHeight) return;
		_standing.Add(new(outline, CollisionOutlines.Bounds(outline.Polygon).Grow(outline.IsWall ? 0 : FootprintGap)));
	}

	/// <summary>Whether nothing standing on the floor reaches into <paramref name="footprint"/>.</summary>
	private bool IsFootprintFree(SolidOutline footprint)
	{
		var area = CollisionOutlines.Bounds(footprint.Polygon);
		foreach (var (outline, reach) in _standing)
		{
			if (reach.Intersects(area) && outline.Bottom < footprint.Top && outline.Top > footprint.Bottom
				&& CollisionOutlines.Overlap(outline.Polygon, footprint.Polygon, outline.IsWall ? 0 : FootprintGap)) return false;
		}
		return true;
	}

	/// <summary>
	/// Takes <paramref name="footprint"/> for a prop with collision <paramref name="solids"/> when it is free and the
	/// collision cuts nothing off (<see cref="TryBlockReachably"/>). Leaves the floor unchanged on false.
	/// </summary>
	private bool TryClaimFootprint(SolidOutline footprint, IReadOnlyList<SolidOutline> solids)
	{
		if (!IsFootprintFree(footprint) || !TryBlockReachably(solids)) return false;
		AddStanding(footprint);
		return true;
	}

	/// <summary>
	/// Whether a trap plate from <paramref name="scene"/> lies clear of furnishings, in the whole height its spikes shoot up
	/// through: at rest they are drawn below the floor.
	/// </summary>
	private bool IsPlateFree(PackedScene scene, Vector3 point) =>
		IsFootprintFree(CollisionOutlines.FromBox(EnvelopeOf(scene), new Transform3D(Basis.Identity, point)) with
		{
			Bottom = 0, Top = ClearanceGrid.MaximumBlockingHeight,
		});

	/// <summary>
	/// The candidates where <paramref name="nest"/>, turned by <paramref name="heading"/>, stands clear. Nests are measured by
	/// their collision: the resting pose of a roost's bats says nothing about where they hang.
	/// </summary>
	private List<Vector3> NestSpots(PackedScene nest, Basis heading, IEnumerable<Vector3> candidates)
	{
		var body = PropGeometry.FromScene(nest, Basis.Identity, blocking: true).Solids.Aggregate((box, other) => box.Merge(other));
		return [.. candidates.Where(point => IsFootprintFree(CollisionOutlines.FromBox(body, new Transform3D(heading, point))))];
	}

	private readonly Dictionary<string, Aabb> _envelopes = [];

	/// <summary>A prop's measured envelope in its own frame, remembered per scene: placement tries one prop on many spots.</summary>
	private Aabb EnvelopeOf(Node3D prop)
	{
		if (!_envelopes.TryGetValue(prop.SceneFilePath, out var envelope))
			_envelopes[prop.SceneFilePath] = envelope = PropGeometry.FromNode(prop, Basis.Identity, blocking: true).Envelope;
		return envelope;
	}

	private Aabb EnvelopeOf(PackedScene scene)
	{
		if (!_envelopes.TryGetValue(scene.ResourcePath, out var envelope))
			_envelopes[scene.ResourcePath] = envelope = PropGeometry.FromScene(scene, Basis.Identity, blocking: true).Envelope;
		return envelope;
	}
}