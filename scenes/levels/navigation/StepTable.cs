using System.Collections.Generic;
using Godot;

/// <summary>
/// One body size's moves on a <see cref="ClearanceGrid"/>, precomputed so a <see cref="FlowField"/> search reads
/// a move mask and a cost multiplier per cell instead of re-measuring clearance on every step. Moves are measured with
/// every gate open; searches still check the gates they are given. A snapshot of the grid as it stands; over a frozen
/// grid it never changes, so builds on worker threads share it.
/// </summary>
public sealed class StepTable
{
	// Per cell: bit s is set when a body may move to the neighbor at ClearanceGrid.Steps[s] with every gate open.
	private readonly byte[] _moves;
	// Per cell the body fits in: the step cost multiplier for entering it (NavigationCosts.Multiplier of its clearance).
	private readonly float[] _entry;
	// Index offsets of ClearanceGrid.Steps.
	private readonly int[] _offsets;

	public StepTable(ClearanceGrid grid, float radius, NavigationCosts costs)
	{
		Grid = grid;
		Radius = radius;
		int cells = grid.Size.X * grid.Size.Y;
		_moves = new byte[cells];
		_entry = new float[cells];
		_offsets = new int[ClearanceGrid.Steps.Length];
		for (int step = 0; step < _offsets.Length; step++) _offsets[step] = grid.IndexOf(ClearanceGrid.Steps[step]);
		// Whether the body fits in each cell, measured once rather than again for every move into or beside it.
		var fits = new bool[cells];
		for (int index = 0; index < cells; index++) fits[index] = grid.IsTraversable(grid.CellOf(index), radius, null);
		bool Fits(Vector2I cell) => grid.Contains(cell) && fits[grid.IndexOf(cell)];
		for (int index = 0; index < cells; index++)
		{
			if (!fits[index]) continue;
			var cell = grid.CellOf(index);
			_entry[index] = costs.Multiplier(grid.ClearanceAt(cell), radius);
			int moves = 0;
			for (int step = 0; step < ClearanceGrid.Steps.Length; step++)
			{
				// The moves ClearanceGrid.CanMove allows: into a fitting cell, past two fitting cells on a diagonal, and
				// through a shared sample with room for the body.
				var to = cell + ClearanceGrid.Steps[step];
				if (!Fits(to) || (step >= 4 && !(Fits(new Vector2I(to.X, cell.Y)) && Fits(new Vector2I(cell.X, to.Y))))) continue;
				if (grid.CanStep(cell, to, radius)) moves |= 1 << step;
			}
			_moves[index] = (byte)moves;
		}
	}

	public ClearanceGrid Grid { get; }
	public float Radius { get; }

	/// <summary>
	/// Dijkstra relaxation from the cells already in <paramref name="queue"/>, over the cells <paramref name="domain"/>
	/// reached when it is given, through the gates <paramref name="openGates"/> leaves open (null: all). Steps cost what
	/// <see cref="NavigationCosts.StepCost"/> charges. True when the queue ran dry, false once costs exceeded
	/// <paramref name="bound"/>.
	/// </summary>
	public bool Relax(float[] cost, PriorityQueue<int, float> queue, float bound, bool[] openGates, float[] domain)
	{
		float straight = Grid.CellSize, diagonal = Grid.CellSize * Mathf.Sqrt2;
		bool gated = openGates != null && Grid.GateCount > 0;
		while (queue.TryDequeue(out int index, out float settled))
		{
			if (settled > cost[index]) continue;
			if (settled > bound) return false;
			int moves = _moves[index];
			for (int step = 0; moves != 0; step++, moves >>= 1)
			{
				if ((moves & 1) == 0) continue;
				int next = index + _offsets[step];
				if (domain != null && !float.IsFinite(domain[next])) continue;
				if (gated && !PassesGates(index, step, next, openGates)) continue;
				float candidate = settled + (step < 4 ? straight : diagonal) * _entry[next];
				if (candidate >= cost[next]) continue;
				cost[next] = candidate;
				queue.Enqueue(next, candidate);
			}
		}
		return true;
	}

	/// <summary>The gate checks <see cref="ClearanceGrid.CanMove"/> makes: the target cell's, and a diagonal's two side cells'.</summary>
	private bool PassesGates(int index, int step, int next, bool[] openGates)
	{
		if (!Grid.IsGateOpen(next, openGates)) return false;
		if (step < 4) return true;
		var offset = ClearanceGrid.Steps[step];
		return Grid.IsGateOpen(index + offset.X, openGates) && Grid.IsGateOpen(index + offset.Y * Grid.Size.X, openGates);
	}
}