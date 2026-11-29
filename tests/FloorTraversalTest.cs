namespace RogueGauntlet.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using GdUnit4;
using static GdUnit4.Assertions;

/// <summary>
/// Walking actors cross every walkable floor tile, the seams between copies of it and the steps between different
/// tiles of one footprint, without touching anything steep enough to count as a wall. Floor detail is visual; a lip
/// that stops a rat while navigation and the generator call the floor walkable strands monsters in place.
/// </summary>
[TestSuite]
[RequireGodotRuntime]
public partial class FloorTraversalTest
{
	private const string FloorLibrary = "res://scenes/levels/dungeon/FloorMeshLibrary.tres";
	private const float RowSpacing = 12f;
	private const float Speed = 6f;
	private const int Copies = 3;
	/// <summary>Body radius and height of the smallest (rat) and a medium (skeleton) walking actor.</summary>
	private static readonly (float Radius, float Height)[] Bodies = [(.35f, .75f), (.6f, 2f)];

	private readonly List<(CharacterBody3D Body, string Row, float Radius, float Goal)> _walkers = [];
	private int _row;

	/// <summary>
	/// Every walkable tile collides as one flat box covering its footprint, all at one height, so seams between tiles are
	/// flush. Bodies only meet colliders, so tiles that share one are walked once: copies of each collider in a row, and
	/// the different colliders of each footprint side by side in both directions. All rows are walked at once.
	/// </summary>
	[TestCase]
	public async Task WalkingActorsCrossEveryFloorTileWithoutWallContacts()
	{
		var library = TestFactories.Load<MeshLibrary>(FloorLibrary);
		var walkable = library.GetItemList().Where(item => IsWalkableFloor(library, item)
			&& library.GetItemShapes(item).Count > 0).ToArray();
		var tops = new HashSet<float>();
		foreach (int item in walkable)
		{
			string name = library.GetItemName(item);
			var shapes = library.GetItemShapes(item);
			AssertInt(shapes.Count).OverrideFailureMessage($"{name}: one collider").IsEqual(2);
			AssertBool(shapes[0].AsGodotObject() is BoxShape3D).OverrideFailureMessage($"{name}: a box collider").IsTrue();
			var box = (BoxShape3D)shapes[0].AsGodotObject();
			var offset = shapes[1].AsTransform3D().Origin;
			var footprint = Footprint(library, item);
			AssertBool(box.Size.X >= footprint.X - .01f && box.Size.Z >= footprint.Y - .01f)
				.OverrideFailureMessage($"{name}: collider {box.Size} does not cover its {footprint} footprint").IsTrue();
			tops.Add(Mathf.Snapped(offset.Y + box.Size.Y / 2, .001f));
		}
		AssertArray(tops.ToArray()).OverrideFailureMessage($"Walkable floor tops differ: {string.Join(", ", tops)}").HasSize(1);

		var root = new Node3D();
		var floor = new GridMap { MeshLibrary = library, CellSize = Vector3.One, CellCenterX = false, CellCenterY = false, CellCenterZ = false };
		root.AddChild(floor);
		var colliders = walkable.GroupBy(item => (Footprint(library, item), Collider(library, item))).Select(group => group.First()).ToArray();
		foreach (int item in colliders) AddRow(root, floor, library, Enumerable.Repeat(item, Copies).ToArray());
		// Different colliders of one footprint side by side: the steps between their walkable heights, up and down.
		foreach (var group in colliders.GroupBy(item => Footprint(library, item)).Where(group => group.Count() > 1))
		{
			AddRow(root, floor, library, group.ToArray());
			AddRow(root, floor, library, group.Reverse().ToArray());
		}
		TestFactories.AddToSceneTree(root);
		var tree = root.GetTree();
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
		await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);

		var blocked = new SortedSet<string>();
		float longest = _walkers.Max(w => w.Goal - w.Body.Position.X);
		int frames = Mathf.CeilToInt(longest / Speed * Engine.PhysicsTicksPerSecond * 1.25f) + 30;
		for (int frame = 0; frame < frames && _walkers.Any(w => w.Body.Position.X < w.Goal); frame++)
		{
			await tree.ToSignal(tree, SceneTree.SignalName.PhysicsFrame);
			foreach (var (body, row, radius, goal) in _walkers)
			{
				if (body.Position.X >= goal) continue;
				body.Velocity = new Vector3(Speed, body.IsOnFloor() ? 0 : body.Velocity.Y - .5f, 0);
				body.MoveAndSlide();
				// Contacts steeper than the body's floor angle are walls: they stop movement.
				for (int i = 0; i < body.GetSlideCollisionCount(); i++)
					if (body.GetSlideCollision(i).GetAngle(0, body.UpDirection) > body.FloorMaxAngle) blocked.Add($"{row} (r={radius})");
			}
		}
		var stranded = _walkers.Where(w => w.Body.Position.X < w.Goal).Select(w => $"{w.Row} (r={w.Radius})").ToArray();
		AssertArray(blocked.ToArray()).OverrideFailureMessage($"Wall contacts on: {string.Join("; ", blocked)}").IsEmpty();
		AssertArray(stranded).OverrideFailureMessage($"Stranded on: {string.Join("; ", stranded)}").IsEmpty();
	}

	/// <summary>Lays <paramref name="items"/> in a row along +X, one walker per body size crossing all of them.</summary>
	private void AddRow(Node3D root, GridMap floor, MeshLibrary library, int[] items)
	{
		var bounds = library.GetItemMesh(items[0]).GetAabb();
		int step = Mathf.Max(1, Mathf.RoundToInt(bounds.Size.X));
		string row = string.Join(" > ", items.Select(library.GetItemName));
		foreach (var (radius, height) in Bodies)
		{
			int z = Mathf.RoundToInt(_row++ * RowSpacing);
			for (int index = 0; index < items.Length; index++) floor.SetCellItem(new Vector3I(index * step, 0, z), items[index]);
			var body = new CharacterBody3D { CollisionLayer = 0, CollisionMask = 1 };
			body.AddChild(new CollisionShape3D { Shape = new CapsuleShape3D { Radius = radius, Height = height }, Position = Vector3.Up * height / 2 });
			float start = bounds.Position.X + radius + .1f;
			body.Position = new Vector3(start, .3f, z + bounds.GetCenter().Z);
			root.AddChild(body);
			_walkers.Add((body, row, radius, start + (items.Length - 1) * step));
		}
	}

	private static Vector2I Footprint(MeshLibrary library, int item)
	{
		var size = library.GetItemMesh(item).GetAabb().Size;
		return new Vector2I(Mathf.RoundToInt(size.X), Mathf.RoundToInt(size.Z));
	}

	/// <summary>The item's collision as physics sees it: its shapes and their placement.</summary>
	private static string Collider(MeshLibrary library, int item)
	{
		var shapes = library.GetItemShapes(item);
		return string.Join("|", Enumerable.Range(0, shapes.Count / 2)
			.Select(i => $"{shapes[2 * i].AsGodotObject().GetInstanceId()}@{shapes[2 * i + 1].AsTransform3D().Origin.Snapped(Vector3.One * .001f)}"));
	}

	/// <summary>Foundations are raised structure and deep sunken basins line a pit; every other floor item is walked on.</summary>
	private static bool IsWalkableFloor(MeshLibrary library, int item) =>
		!library.GetItemName(item).StartsWith("floor_foundation_")
		&& library.GetItemMesh(item) is { } mesh && mesh.GetAabb().Position.Y >= -.5f;
}