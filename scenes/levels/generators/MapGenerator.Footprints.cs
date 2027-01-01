using System;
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

	/// <summary>Something standing on the floor, the gap props keep to it, and its bounds grown by that gap.</summary>
	private readonly record struct Standing(SolidOutline Outline, float Gap, Rect2 Reach);

	/// <summary>Walls, furnishings and generated props standing on the floor, in generator space.</summary>
	private readonly List<Standing> _standing = [];

	/// <summary>Records the walls, doors and room furnishings once rooms and corridors are final, before anything else is
	/// placed. The corridors' own furnishings are recorded as they are built.</summary>
	private void CollectStanding()
	{
		foreach (var outline in StaticOutlines()) AddStanding(outline);
		var toLocal = GlobalTransform.AffineInverse();
		foreach (var (node, envelope) in FloorContent.GetChildren().OfType<Room>().SelectMany(room => room.Furnishings))
			// Wall props the corridors displaced are gone.
			if (IsInstanceValid(node)) AddStanding(CollisionOutlines.FromBox(envelope, toLocal * node.GlobalTransform));
		foreach (var (door, _) in Floor.Doors)
			// Measured one by one: a secret door carries its own wall disguise.
			AddStanding(CollisionOutlines.FromBox(PropGeometry.FromNode(door, Basis.Identity, blocking: true).Envelope, toLocal * door.GlobalTransform));
	}

	/// <summary>Leaves out what lies flat enough to walk over, such as rugs: a prop may stand on it.</summary>
	private void AddStanding(SolidOutline outline)
	{
		if (outline.Top <= ClearanceGrid.MinimumBlockingHeight) return;
		float gap = outline.IsWall ? 0 : FootprintGap;
		_standing.Add(new(outline, gap, CollisionOutlines.Bounds(outline.Polygon).Grow(gap)));
	}

	/// <summary>Whether nothing standing on the floor reaches into <paramref name="footprint"/>.</summary>
	private bool IsFootprintFree(SolidOutline footprint)
	{
		var area = CollisionOutlines.Bounds(footprint.Polygon);
		foreach (var (outline, gap, reach) in _standing)
		{
			if (reach.Intersects(area) && outline.Bottom < footprint.Top && outline.Top > footprint.Bottom
				&& CollisionOutlines.Overlap(outline.Polygon, footprint.Polygon, gap)) return false;
		}
		return true;
	}

	/// <summary>
	/// Takes <paramref name="footprint"/> for a prop with collision <paramref name="solids"/> when it is free and the
	/// collision cuts nothing off (<see cref="TryBlockReachably"/>). Leaves the floor unchanged on false. Collecting the
	/// solids is the costly part, so callers trying many spots ask <see cref="IsFootprintFree"/> first.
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
		IsFootprintFree(CollisionOutlines.FromBox(GeometryOf(scene).Envelope, new Transform3D(Basis.Identity, point)) with
		{
			Bottom = 0, Top = ClearanceGrid.MaximumBlockingHeight,
		});

	/// <summary>
	/// The candidates where <paramref name="nest"/>, turned by <paramref name="heading"/>, stands clear. Nests are measured by
	/// their collision: the resting pose of a roost's bats says nothing about where they hang.
	/// </summary>
	private List<Vector3> NestSpots(PackedScene nest, Basis heading, IEnumerable<Vector3> candidates)
	{
		var geometry = GeometryOf(nest);
		// Eggs block nobody, so they have no collision to measure.
		var body = geometry.Solids.Count > 0 ? geometry.Solids.Aggregate((box, other) => box.Merge(other)) : geometry.Envelope;
		return [.. candidates.Where(point => IsFootprintFree(CollisionOutlines.FromBox(body, new Transform3D(heading, point))))];
	}

	private readonly Dictionary<string, PropGeometry> _geometries = [];

	private PropGeometry GeometryOf(Node3D prop) =>
		GeometryOf(prop.SceneFilePath, () => PropGeometry.FromNode(prop, Basis.Identity, blocking: true));

	private PropGeometry GeometryOf(PackedScene scene) =>
		GeometryOf(scene.ResourcePath, () => PropGeometry.FromScene(scene, Basis.Identity, blocking: true));

	/// <summary>A scene's measurements in its own frame, remembered by path: placement tries one prop on many spots.</summary>
	private PropGeometry GeometryOf(string path, Func<PropGeometry> measure)
	{
		if (!_geometries.TryGetValue(path, out var geometry)) _geometries[path] = geometry = measure();
		return geometry;
	}
}