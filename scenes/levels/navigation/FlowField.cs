using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// A Dijkstra map on a <see cref="ClearanceGrid"/> for one body radius: the cost of reaching a goal from every
/// traversable cell. Walking downhill leads to the goal along the cheapest route, which keeps to the middle of
/// passages because tight cells cost more (<see cref="NavigationCosts"/>). An <see cref="Away"/> field instead leads
/// away from a threat, preferring routes with somewhere to go over dead ends. Immutable once built; many agents of
/// one size share a field. Building one only reads the frozen grid and the gate flags it is given, so it may run on a
/// worker thread.
/// </summary>
public sealed class FlowField
{
	// Each thread reuses one queue: fields rebuild several times a second, and a fresh queue regrows its heap every time.
	[ThreadStatic] private static PriorityQueue<int, float> _queue;

	// Null for a field that reaches nothing.
	private readonly float[] _cost;
	// The moves the field was searched with, which an away field derived from it searches again; null when unbuilt.
	private readonly StepTable _steps;

	private FlowField(ClearanceGrid grid, float radius, StepTable steps, float[] cost, bool isComplete)
	{
		Grid = grid;
		Radius = radius;
		_steps = steps;
		_cost = cost;
		IsComplete = isComplete;
	}

	public ClearanceGrid Grid { get; }
	public float Radius { get; }
	/// <summary>True when the search settled every cell it could reach; otherwise it stopped at its cost bound.</summary>
	public bool IsComplete { get; }

	/// <summary>The whole-grid cost array the field fills, so its owner can recycle it for a later build of the same grid.</summary>
	internal float[] Buffer => _cost;

	/// <summary>Cost to the goal (for an away field: lower is safer); +inf where the search did not reach.</summary>
	public float CostAt(Vector2I cell) => _cost != null && Grid.Contains(cell) ? _cost[Grid.IndexOf(cell)] : float.PositiveInfinity;
	public float CostAt(Vector3 point) => CostAt(Grid.CellAt(point));
	public bool Reaches(Vector2I cell) => float.IsFinite(CostAt(cell));

	/// <summary>Whether the field reaches the cell or offers a recovery step out of a blocked cell.</summary>
	public bool ReachesNear(Vector2I cell, bool[] openGates) => Reaches(cell) || TryDescend(cell, openGates, out _);

	/// <summary>
	/// The neighbor of <paramref name="from"/> with the lowest cost, when it is lower than <paramref name="from"/>'s own.
	/// A body pressed into a blocked cell can recover into a covered neighbor. A traversable cell outside the field
	/// has no step. False also at the goal or at a local minimum such as a cornered flee.
	/// </summary>
	public bool TryDescend(Vector2I from, bool[] openGates, out Vector2I next)
	{
		next = from;
		float best = CostAt(from);
		bool traversable = Grid.IsTraversable(from, Radius, openGates);
		if (traversable && !float.IsFinite(best)) return false;
		foreach (var step in ClearanceGrid.Steps)
		{
			var candidate = from + step;
			float cost = CostAt(candidate);
			if (!(cost < best)) continue;
			if (step.X != 0 && step.Y != 0 && !(Reaches(from + new Vector2I(step.X, 0)) && Reaches(from + new Vector2I(0, step.Y)))) continue;
			if (traversable && !Grid.CanMove(from, candidate, Radius, openGates)) continue;
			best = cost;
			next = candidate;
		}
		return next != from;
	}

	/// <summary>A field that reaches no cell and has no step anywhere, for agents to hold by until a real one is built.</summary>
	public static FlowField Unbuilt(ClearanceGrid grid, float radius) => new(grid, radius, null, null, false);

	/// <summary>
	/// The field leading to <paramref name="goal"/> (snapped to the nearest traversable cell within
	/// <paramref name="snapRadius"/>), searched until costs exceed <paramref name="bound"/>. With no traversable goal
	/// nearby every cell is unreached.
	/// </summary>
	public static FlowField Toward(ClearanceGrid grid, Vector2 goal, float radius, bool[] openGates, NavigationCosts costs,
		float bound, float snapRadius) =>
		Toward(new StepTable(grid, radius, costs), goal, openGates, bound, snapRadius);

	/// <summary>
	/// <see cref="Toward(ClearanceGrid, Vector2, float, bool[], NavigationCosts, float, float)"/> over moves measured
	/// once per body size. <paramref name="buffer"/>, when given, is a whole-grid array the field fills instead of
	/// allocating one.
	/// </summary>
	public static FlowField Toward(StepTable steps, Vector2 goal, bool[] openGates, float bound, float snapRadius, float[] buffer = null)
	{
		var grid = steps.Grid;
		var cost = Prepare(grid, buffer);
		if (!grid.TryFindTraversable(goal, steps.Radius, snapRadius, openGates, out var start))
			return new FlowField(grid, steps.Radius, steps, cost, true);
		var queue = Queue();
		int origin = grid.IndexOf(start);
		cost[origin] = 0;
		queue.Enqueue(origin, 0);
		bool complete = steps.Relax(cost, queue, bound, openGates, null);
		return new FlowField(grid, steps.Radius, steps, cost, complete);
	}

	/// <summary>
	/// The field leading away from <paramref name="chase"/>'s goal: every cell the chase field reached starts at
	/// -<paramref name="coefficient"/> × its chase cost and is relaxed again with the same step costs, so a cell's value
	/// also reflects how far it is from somewhere farther still. Downhill is away from the threat and out of dead ends
	/// rather than into them. Covers only the cells <paramref name="chase"/> reached. <paramref name="buffer"/> works as
	/// for <see cref="Toward(StepTable, Vector2, bool[], float, float, float[])"/>.
	/// </summary>
	public static FlowField Away(FlowField chase, float coefficient, bool[] openGates, float[] buffer = null)
	{
		var grid = chase.Grid;
		if (chase._cost == null) return Unbuilt(grid, chase.Radius);
		var cost = Prepare(grid, buffer);
		var queue = Queue();
		for (int index = 0; index < cost.Length; index++)
		{
			float value = chase._cost[index];
			if (!float.IsFinite(value)) continue;
			cost[index] = -coefficient * value;
			queue.Enqueue(index, cost[index]);
		}
		chase._steps.Relax(cost, queue, float.PositiveInfinity, openGates, chase._cost);
		return new FlowField(grid, chase.Radius, chase._steps, cost, chase.IsComplete);
	}

	/// <summary><paramref name="buffer"/> (or a new whole-grid array) with every cell unreached.</summary>
	private static float[] Prepare(ClearanceGrid grid, float[] buffer)
	{
		int cells = grid.Size.X * grid.Size.Y;
		if (buffer != null && buffer.Length != cells) throw new ArgumentException("The buffer must cover the whole grid.", nameof(buffer));
		var cost = buffer ?? new float[cells];
		Array.Fill(cost, float.PositiveInfinity);
		return cost;
	}

	private static PriorityQueue<int, float> Queue()
	{
		var queue = _queue ??= new PriorityQueue<int, float>();
		queue.Clear();
		return queue;
	}
}