using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Furnishes a room's open floor from its <see cref="InteriorProfile"/>, after the furnishing steps and the floor, the
/// way real rooms are furnished: the widest clearing first takes a centerpiece while the room has centerpieces left,
/// otherwise a piece stands against the wall nearest it, facing into the room, so the middle stays a walkway. Floor
/// features count, so grates, drains and pools already break up a room; pieces never cover a grate or drain but may
/// stand on a rug. No placement cuts a large body off from floor it reached before. Never fails the room.
/// </summary>
public static class InteriorFill
{
	/// <summary>Body radius the interior never cuts off: the largest ordinary walking monsters.</summary>
	public const float BruteRadius = .9f;
	/// <summary>Where nothing fits, points within this distance are skipped for the rest of the pass.</summary>
	private const float SkipRadius = 1.5f;
	/// <summary>A point this close to a symmetry axis stands on it and takes one centered piece.</summary>
	private const float AxisSnap = 1f;
	/// <summary>Pieces at least this share of the largest that fits count as large, and are drawn among for variety.</summary>
	private const float LargeShare = .7f;
	/// <summary>Distance a wall piece keeps from its run's ends: a corner or a doorway's edge.</summary>
	private const float EndClearance = .6f;

	private readonly record struct Image(Vector2 Point, bool FlipX, bool FlipZ);

	/// <summary>Places interior pieces and returns how many groups (a piece and its mirror images) went in.</summary>
	public static int Run(RoomBlueprint room, InteriorProfile profile, RandomNumberGenerator rng)
	{
		if (profile == null) return 0;
		var (mirrorX, mirrorZ) = profile.Arrangement == InteriorArrangement.Symmetric ? SymmetryAxes(room.Footprint) : (false, false);
		var center = room.Interior.GetCenter();
		var skipped = new List<Vector2>();
		int placed = 0, centerpieces = 0;
		// Both fields hold until something is placed: walkways count as floor in use when looking for a clearing, while a
		// centerpiece's lane is measured to solid things only.
		ClearingField clearings = null, lanes = null;
		for (int attempt = 0; attempt < profile.Attempts; attempt++)
		{
			clearings ??= ClearingField.Measure(room);
			var (point, clearance) = clearings.Widest(candidate => skipped.Exists(skip => skip.DistanceTo(candidate) < SkipRadius));
			if (clearance <= profile.Clearing) break;
			var images = Mirrors(point, center, mirrorX, mirrorZ);
			// Wall furniture is not mirrored, so an image may land on something: a mirrored pair, then the piece alone.
			if (centerpieces < profile.CenterpieceCount && profile.Centerpieces.Length > 0
				&& Fallbacks(images).Any(set => TryCenterpiece(room, profile, lanes ??= ClearingField.Measure(room, walkways: false), set, rng)))
				centerpieces++;
			else if (profile.Content.Length == 0 || !Fallbacks(images).Any(set => TryByWall(room, profile, set, rng)))
			{
				skipped.Add(point);
				continue;
			}
			placed++;
			clearings = lanes = null;
		}
		return placed;
	}

	/// <summary>The footprint's own mirror axes: through its middle across X, and across Z.</summary>
	private static (bool X, bool Z) SymmetryAxes(RoomFootprint footprint)
	{
		bool x = true, z = true;
		foreach (var tile in footprint.Tiles)
		{
			x &= footprint.IsFloor(footprint.Width - 1 - tile.X, tile.Y);
			z &= footprint.IsFloor(tile.X, footprint.Length - 1 - tile.Y);
		}
		return (x, z);
	}

	/// <summary>
	/// The point and its mirror images, each with the mirror it went through, so a piece facing one way faces the mirrored
	/// way in its image. A point near an axis is moved onto it and has no image across it.
	/// </summary>
	private static List<Image> Mirrors(Vector2 point, Vector2 center, bool mirrorX, bool mirrorZ)
	{
		bool acrossX = mirrorX && Mathf.Abs(point.X - center.X) >= AxisSnap;
		bool acrossZ = mirrorZ && Mathf.Abs(point.Y - center.Y) >= AxisSnap;
		if (mirrorX && !acrossX) point.X = center.X;
		if (mirrorZ && !acrossZ) point.Y = center.Y;
		var images = new List<Image> { new(point, false, false) };
		if (acrossX) images.Add(new(new Vector2(2 * center.X - point.X, point.Y), true, false));
		if (acrossZ) images.Add(new(new Vector2(point.X, 2 * center.Y - point.Y), false, true));
		if (acrossX && acrossZ) images.Add(new(new Vector2(2 * center.X - point.X, 2 * center.Y - point.Y), true, true));
		return images;
	}

	/// <summary>Every image, then each mirrored pair with the original, then the original alone.</summary>
	private static IEnumerable<List<Image>> Fallbacks(List<Image> images)
	{
		yield return images;
		if (images.Count == 1) yield break;
		if (images.Count > 2)
			foreach (var image in images.Skip(1).Where(image => !(image.FlipX && image.FlipZ)))
				yield return [images[0], image];
		yield return [images[0]];
	}

	/// <summary>
	/// The largest centerpiece that fits every image with a lane around it: those nearly as large as the largest are drawn
	/// balanced (so a hall does not repeat one table), then the rest from large to small, each turned along the room's long
	/// axis or across it.
	/// </summary>
	private static bool TryCenterpiece(RoomBlueprint room, InteriorProfile profile, ClearingField lanes, List<Image> images, RandomNumberGenerator rng)
	{
		if (images.Any(image => lanes.At(image.Point) <= profile.Lane)) return false;
		float alongRoom = room.Footprint.Length >= room.Footprint.Width ? 0 : Mathf.Pi / 2;
		var fits = new List<(Placeable Content, IReadOnlyList<(PlacementPlan, Transform3D)> Placements, float Size)>();
		foreach (var content in profile.Centerpieces)
		{
			var plan = content.Compose(room, rng);
			if (plan.IsEmpty) continue;
			foreach (float yaw in new[] { alongRoom, alongRoom + Mathf.Pi / 2 })
			{
				// Quarter turns and their mirror images all cover the same axis-aligned footprint.
				var bounds = new Transform3D(new Basis(Vector3.Up, yaw), Vector3.Zero) * plan.Bounds();
				var size = new Vector2(bounds.Size.X, bounds.Size.Z);
				if (images.All(image => KeepsLane(lanes, new Rect2(image.Point - size / 2, size), profile.Lane)))
					fits.Add((content, images.Select(image => (plan, Centered(plan, image.Point, Mirrored(yaw, image)))).ToList(), size.Length()));
			}
		}
		return TryLargestFirst(room, fits, images[0].Point, rng);
	}

	/// <summary>
	/// The largest wall piece that stands against the wall run nearest each image, facing into the room, as close to the
	/// image along the run as the furniture already there allows; mirrored images face their own walls, at mirrored spots.
	/// </summary>
	private static bool TryByWall(RoomBlueprint room, InteriorProfile profile, List<Image> images, RandomNumberGenerator rng)
	{
		var runs = images.Select(image => NearestRun(room, image.Point)).ToList();
		if (runs.Any(run => run == null)) return false;
		var fits = new List<(Placeable Content, IReadOnlyList<(PlacementPlan, Transform3D)> Placements, float Size)>();
		foreach (var content in profile.Content)
		{
			var plan = content.Compose(room, rng);
			if (plan.IsEmpty) continue;
			var bounds = plan.Bounds();
			float size = new Vector2(bounds.Size.X, bounds.Size.Z).Length();
			// Spots step out from the image's own along the run, the same offset for every image so mirrors stay mirrored.
			foreach (float offset in WallOffsets)
			{
				var placements = new List<(PlacementPlan, Transform3D)>();
				for (int index = 0; index < images.Count; index++)
				{
					var run = runs[index].Value;
					float width = room.WidthAlong(plan, run);
					float along = RoomBlueprint.AlongRun(run, new Vector3(images[index].Point.X, 0, images[index].Point.Y)) - width / 2
						+ (images[index].FlipX || images[index].FlipZ ? -offset : offset);
					if (along < EndClearance || along + width > run.LengthUnits - EndClearance) break;
					placements.Add((plan, room.AgainstWall(plan, run, along)));
				}
				if (placements.Count == images.Count) fits.Add((content, placements, size - Mathf.Abs(offset) * .01f));
			}
		}
		return TryLargestFirst(room, fits, images[0].Point, rng);
	}

	/// <summary>Offsets along a wall run tried for a wall piece, nearest the clearing first.</summary>
	private static readonly float[] WallOffsets = [0, -1, 1, -2, 2, -3, 3, -4.5f, 4.5f];

	/// <summary>
	/// Tries the candidates from large to small, with a balanced draw among those nearly as large as the largest first.
	/// A set stands only if a large body still reaches all the floor it reached from <paramref name="start"/>.
	/// </summary>
	private static bool TryLargestFirst(RoomBlueprint room,
		List<(Placeable Content, IReadOnlyList<(PlacementPlan, Transform3D)> Placements, float Size)> fits, Vector2 start, RandomNumberGenerator rng)
	{
		if (fits.Count == 0) return false;
		float largest = fits.Max(fit => fit.Size);
		var first = room.Pick(fits.Where(fit => fit.Size >= largest * LargeShare).Select(fit => fit.Content).Distinct().ToList(), rng);
		var reached = room.Grid.Reachable([start], radius: BruteRadius);
		foreach (var (content, placements, _) in fits.OrderByDescending(fit => fit.Content == first).ThenByDescending(fit => fit.Size))
		{
			int newPieces = room.Pieces.Count;
			if (!room.TryPlaceTogether(placements, () => KeepsLargeBodiesMoving(room, start, reached, newPieces))) continue;
			room.RecordUse(content);
			return true;
		}
		return false;
	}

	/// <summary>Whether a large body still reaches every cell it <paramref name="reached"/>, apart from under the new pieces.</summary>
	private static bool KeepsLargeBodiesMoving(RoomBlueprint room, Vector2 start, bool[] reached, int newPieces)
	{
		var now = room.Grid.Reachable([start], radius: BruteRadius);
		var covered = room.Pieces.Skip(newPieces).Select(piece => RoomBlueprint.XZ(piece.Envelope).Grow(BruteRadius + room.Grid.CellSize)).ToList();
		for (int index = 0; index < reached.Length; index++)
		{
			if (!reached[index] || now[index]) continue;
			var cell = room.Grid.CellCenter(room.Grid.CellOf(index));
			if (!covered.Exists(area => area.HasPoint(cell))) return false;
		}
		return true;
	}

	/// <summary>The wall run whose face lies nearest <paramref name="point"/> on the room's side; null without walls.</summary>
	private static WallRun? NearestRun(RoomBlueprint room, Vector2 point)
	{
		WallRun? best = null;
		float bestDistance = float.MaxValue;
		var at = new Vector3(point.X, 0, point.Y);
		foreach (var run in room.WallRuns)
		{
			if ((at - run.LineStart).Dot(run.Inward) <= 0) continue;
			float along = Mathf.Clamp(RoomBlueprint.AlongRun(run, at), 0, run.LengthUnits);
			float distance = RoomBlueprint.XZ(run.LineStart + run.Tangent * along).DistanceTo(point);
			if (distance >= bestDistance) continue;
			bestDistance = distance;
			best = run;
		}
		return best;
	}

	/// <summary>
	/// Whether a piece over <paramref name="area"/> keeps <paramref name="lane"/> to everything around it: every point of
	/// its outline, sampled at the field's spacing, lies at least that far from anything.
	/// </summary>
	private static bool KeepsLane(ClearingField field, Rect2 area, float lane)
	{
		// The field reads distances between half-metre cell centers; half a cell absorbs that sampling, and prop envelopes
		// already reach past the visible mesh.
		lane -= ClearingField.Cell / 2;
		int stepsX = Mathf.Max(1, Mathf.CeilToInt(area.Size.X / ClearingField.Cell));
		int stepsZ = Mathf.Max(1, Mathf.CeilToInt(area.Size.Y / ClearingField.Cell));
		for (int i = 0; i <= stepsX; i++)
		{
			float x = area.Position.X + area.Size.X * i / stepsX;
			if (field.At(new Vector2(x, area.Position.Y)) < lane || field.At(new Vector2(x, area.End.Y)) < lane) return false;
		}
		for (int i = 0; i <= stepsZ; i++)
		{
			float z = area.Position.Y + area.Size.Y * i / stepsZ;
			if (field.At(new Vector2(area.Position.X, z)) < lane || field.At(new Vector2(area.End.X, z)) < lane) return false;
		}
		return true;
	}

	/// <summary>A yaw seen in the image's mirror: flipping X negates it, flipping Z turns it to face back.</summary>
	private static float Mirrored(float yaw, Image image)
	{
		if (image.FlipX) yaw = -yaw;
		if (image.FlipZ) yaw = Mathf.Pi - yaw;
		return yaw;
	}

	/// <summary>Stands the plan turned by <paramref name="yaw"/> with its bounds centered on <paramref name="point"/>.</summary>
	private static Transform3D Centered(PlacementPlan plan, Vector2 point, float yaw)
	{
		var basis = new Basis(Vector3.Up, yaw);
		var center = (new Transform3D(basis, Vector3.Zero) * plan.Bounds()).GetCenter();
		return new Transform3D(basis, new Vector3(point.X - center.X, 0, point.Y - center.Z));
	}
}
