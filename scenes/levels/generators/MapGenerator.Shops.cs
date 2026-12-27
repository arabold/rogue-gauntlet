using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Generation-time shops: the keepers the floor's realm stands near the arrival.</summary>
public partial class MapGenerator
{
	/// <summary>How far a keeper stands from the access keys placed before it.</summary>
	private const float KeeperSpacing = 2.5f;

	/// <summary>
	/// Stands each of the realm's keepers for this floor as a solid prop: beside the stall in the shop's own room, or
	/// without one in the arrival's room, nearest the spot its placement names ahead of the arrival. Runs after access, so a keeper stands where the hero can walk
	/// without keys, and before loot, which keeps its spacing from the keeper's spot in <paramref name="placedPoints"/>.
	/// False when a keeper finds no spot, so the attempt is retried: a seed never loses its shop.
	/// </summary>
	private bool PlaceShops(List<Vector3> placedPoints)
	{
		if (CurrentRealm == null || FloorContent == null) return true;
		foreach (ShopPlacementProfile placement in Atlas.ShopsAt(DungeonDepth))
		{
			var keeper = placement.KeeperScene.Instantiate<Shopkeeper>();
			string[] problems = keeper.Shop == null ? ["its keeper scene needs a shop component."]
				: keeper.Shop.Profile?.Validate() ?? ["assign the shop a profile."];
			if (problems.Length > 0)
			{
				keeper.Free();
				throw new InvalidOperationException($"Shop {placement.Id}: {string.Join(" ", problems)}");
			}
			if (TryPlaceKeeper(keeper, placement, placedPoints) is not Vector3 placed)
			{
				keeper.Free();
				GD.Print($"No spot for shop {placement.Id}.");
				return false;
			}
			placedPoints.Add(placed);
		}
		return true;
	}

	/// <summary>The room this floor's shop trades in, which the layout places like a headline; null without a shop.</summary>
	private RoomDefinition ShopRoom() =>
		Atlas?.ShopsAt(DungeonDepth).Select(placement => placement.Room).FirstOrDefault(room => room?.SupportsLook(CurrentRealm?.Look) == true);

	private Vector3? TryPlaceKeeper(Shopkeeper keeper, ShopPlacementProfile placement, List<Vector3> placedPoints)
	{
		keeper.Name = placement.Id;
		keeper.Shop.Id = placement.Id;
		Vector3 landing = Floor.Arrival.LandingPosition;
		string persistentId = $"depth:{DungeonDepth}:shop:{placement.Id}";
		var doorClearances = DoorClearances();
		var spots = StallSpots(placement, placedPoints)
			.Select(spot => (spot.Point, Yaw: FacingYaw(Vector3.Zero, spot.Front), ShopRoom: Floor.RoomIdAt(spot.Point)))
			.Concat(KeeperSpots(placement, placedPoints).Select(point => (Point: point, Yaw: FacingYaw(point, landing), ShopRoom: -1)));
		foreach (var (point, yaw, shopRoom) in spots)
		{
			if (!TryPlaceSolidProp(keeper, point, yaw, persistentId, doorClearances)) continue;
			Floor.AddShop(keeper.Shop, point, shopRoom);
			return point;
		}
		return null;
	}

	/// <summary>Where a keeper stands about their stall, in its own space (front +Z): at either end of the counter, or before it.</summary>
	private static readonly Vector3[] StallOffsets =
		[new(2.6f, 0, .6f), new(-2.6f, 0, .6f), new(2.6f, 0, 1.2f), new(-2.6f, 0, 1.2f), new(1.5f, 0, 2.1f), new(-1.5f, 0, 2.1f), new(2.6f, 0, 2.2f), new(-2.6f, 0, 2.2f)];

	/// <summary>
	/// The spots beside the shop's stall that the hero reaches without keys, each with the way the stall faces; none on a
	/// floor whose layout had no space for the shop's room. A stall with its back to the camera (which looks along -Z) hides
	/// whoever stands beside it behind the near wall, so there the spots before the counter come first.
	/// </summary>
	private IEnumerable<(Vector3 Point, Vector3 Front)> StallSpots(ShopPlacementProfile placement, List<Vector3> placedPoints)
	{
		if (placement.Room == null || placement.Stall == null) yield break;
		var accessible = Floor.FreelyAccessibleTiles();
		foreach (var stall in RoomBlueprint.PropsById(FloorContent, placement.Stall.Id))
		foreach (var offset in StallOffsets.OrderBy(offset => stall.GlobalBasis.Z.Z < -.5f ? -offset.Z : offset.Z))
		{
			Vector3 point = (stall.GlobalTransform.Orthonormalized() * offset) with { Y = 0 };
			if (accessible.Contains(Map.WorldToTile(point)) && !IsBlockedLootPoint(point, placedPoints, KeeperSpacing, .1f))
				yield return (point, stall.GlobalBasis.Z);
		}
	}

	/// <summary>
	/// Free room tiles the hero reaches without keys, under the loot rules except the arrival's wider clearance: the
	/// arrival's room first, each nearest the point <see cref="ShopPlacementProfile.DistanceFromArrival"/> ahead of it.
	/// </summary>
	private IOrderedEnumerable<Vector3> KeeperSpots(ShopPlacementProfile placement, List<Vector3> placedPoints)
	{
		Vector3 landing = Floor.Arrival.LandingPosition;
		Vector3 heading = (Floor.Arrival.WorldAutoWalkDirection with { Y = 0 }).Normalized();
		Vector3 preferred = landing + heading * placement.DistanceFromArrival;
		var accessible = Floor.FreelyAccessibleTiles();
		int arrivalRoom = Floor.RoomIdAt(landing);
		return GetSolidPropTiles().Select(tile => tile.Point)
			.Where(point => accessible.Contains(Map.WorldToTile(point))
				&& !IsBlockedLootPoint(point, placedPoints, KeeperSpacing, Math.Max(.1f, placement.MinimumDistanceFromArrival)))
			.OrderBy(point => Floor.RoomIdAt(point) != arrivalRoom)
			.ThenBy(point => heading == Vector3.Zero
				? Math.Abs(point.HorizontalDistanceTo(landing) - placement.DistanceFromArrival)
				: point.HorizontalDistanceTo(preferred));
	}

	/// <summary>The yaw, in degrees, that turns a character's model front (+Z) from <paramref name="from"/> toward <paramref name="target"/>.</summary>
	private static float FacingYaw(Vector3 from, Vector3 target) =>
		Mathf.RadToDeg(Mathf.Atan2(target.X - from.X, target.Z - from.Z));
}