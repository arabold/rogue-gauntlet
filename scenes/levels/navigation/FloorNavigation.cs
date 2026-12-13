using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// Monster navigation over one frozen <see cref="ClearanceGrid"/>: shares chase and flee fields between agents of one
/// size, plans point-to-point routes, and answers clearance queries.
/// Door state is read once per physics frame. Revealing, opening or closing a door can invalidate cached fields.
/// Agents on <see cref="NavigationLayer.Phasing"/> pass discovered doors even while shut. A level owns its floor
/// navigation; standalone arenas may own one over a frozen grid. It never moves an agent.
/// </summary>
/// <remarks>
/// Fields are computed lazily, only for size classes and targets someone asks about, and only as far as the agents
/// asking for them need: the farthest requester since the last build, plus <see cref="NavigationProfile.FieldBoundMargin"/>.
/// Builds run on a worker thread, over the frozen grid and a copy of the gate flags, while agents keep steering by the
/// last finished field. A build is adopted exactly <see cref="NavigationProfile.FieldBuildFrames"/> physics frames
/// after it started, waiting for the worker if it is not done by then, so what agents see never depends on thread
/// timing. A field for a moving target is rebuilt at most every <see cref="NavigationProfile.FieldRefreshFrames"/>;
/// agents close to their target head straight for it, which hides that staleness. A field returned during a physics
/// frame does not change during it and stays intact until two builds later, when its storage is reused.
/// </remarks>
public sealed class FloorNavigation
{
	/// <summary>
	/// Body radii round up to this step, so near-identical bodies share fields. Kept fine: rounding a 0.6 skeleton up to
	/// 0.75 would demand gaps generation never promised.
	/// </summary>
	public const float SizeStep = .05f;

	private readonly GeneratedFloor _floor;
	private readonly IReadOnlyList<Door> _gates;
	private readonly bool[] _openGates;
	private readonly bool _passesGates;
	private readonly List<NavigationComponent> _agents = [];
	private readonly Dictionary<(Node3D Target, float Size), FieldEntry> _fields = [];
	// Per size class, measured on a worker thread once an agent of that size registers or a build needs it.
	private readonly Dictionary<float, Lazy<StepTable>> _steps = [];
	// Cost arrays of retired fields for later builds to fill; only the main thread takes and returns them.
	private readonly Stack<float[]> _buffers = [];
	private ulong _gateFrame = ulong.MaxValue;
	private int _gateVersion;

	/// <summary>One target's shared fields for one size class.</summary>
	private sealed class FieldEntry
	{
		// The last adopted build, which agents steer by; null until the first one lands.
		public FieldBuild Served;
		// The build Served replaced, kept intact until the next adoption so a field handed out just before stays valid.
		public FieldBuild Retired;
		// The build in flight, adopted FieldBuildFrames after it started.
		public FieldBuild Pending;
		// The farthest bound the requests since the last build started need.
		public float Demand;
		// Set once anything flees this target; every build after that includes the flee field, so later retreats find
		// one ready.
		public bool Flees;
		// The gate version under which a requester the bounded search missed asked for a full search; builds under it
		// search fully straight away instead of bounded first.
		public int FullVersion = -1;
	}

	/// <summary>One build of an entry's fields: what it was built for, and its fields once adopted.</summary>
	private sealed class FieldBuild
	{
		public Vector2I Goal;
		public ulong Frame;
		public int Version;
		public float Bound;
		public Task<(FlowField Chase, FlowField Flee)> Work;
		public FlowField Chase;
		public FlowField Flee;
	}

	/// <summary>Navigation over <paramref name="floor"/>'s grid for <paramref name="layer"/>, with live door gates.</summary>
	public FloorNavigation(GeneratedFloor floor, NavigationProfile profile, NavigationLayer layer = NavigationLayer.Ground)
		: this((floor ?? throw new ArgumentNullException(nameof(floor))).ClearanceFor(layer)
			?? throw new ArgumentException($"The floor has no {layer} clearance grid.", nameof(floor)), profile, floor.NavigationGates, layer)
	{
		_floor = floor;
	}

	/// <summary>
	/// Navigation over a frozen standalone grid, for arenas without a generated floor; optional <paramref name="gates"/>
	/// match <see cref="ClearanceGrid.AddGate"/> order. Only phasing agents can pass gates without a bound door.
	/// </summary>
	public FloorNavigation(ClearanceGrid grid, NavigationProfile profile, IReadOnlyList<Door> gates = null,
		NavigationLayer layer = NavigationLayer.Ground)
	{
		Grid = grid ?? throw new ArgumentNullException(nameof(grid));
		if (!grid.IsFrozen) throw new ArgumentException("The navigation grid must be frozen.", nameof(grid));
		_gates = gates;
		Profile = profile ?? throw new ArgumentNullException(nameof(profile));
		_openGates = new bool[Grid.GateCount];
		_passesGates = layer == NavigationLayer.Phasing;
	}

	public ClearanceGrid Grid { get; }
	public NavigationProfile Profile { get; }
	/// <summary>Bumped whenever a gate opens or closes; routes planned under an older version are stale.</summary>
	public int GateVersion
	{
		get
		{
			RefreshGates();
			return _gateVersion;
		}
	}
	public IReadOnlyList<NavigationComponent> Agents => _agents;

	public static float SizeClass(float radius) => Mathf.Max(SizeStep, Mathf.Ceil(radius / SizeStep - .001f) * SizeStep);

	/// <summary>
	/// Agents are each other's neighbors for separation. Registering also starts measuring the agent's size class on a
	/// worker thread, so its first field build need not. Idempotent.
	/// </summary>
	public void Register(NavigationComponent agent)
	{
		if (_agents.Contains(agent)) return;
		_agents.Add(agent);
		float size = SizeClass(agent.BodyRadius);
		if (_steps.ContainsKey(size)) return;
		var steps = StepsFor(size);
		Task.Run(() => steps.Value);
	}

	public void Unregister(NavigationComponent agent) => _agents.Remove(agent);

	/// <summary>The room the point lies in, or -1 for corridors, thresholds and void.</summary>
	public int RoomAt(Vector3 point) => _floor?.RoomIdAt(point) ?? -1;

	/// <summary>
	/// The field leading to <paramref name="target"/> for bodies of <paramref name="radius"/>, shared by everyone chasing
	/// it: the last one built, which covers <paramref name="requester"/> whenever the target is reachable from there
	/// within <see cref="NavigationProfile.MaxFieldCost"/> once a build that asked for it lands. Before the first build
	/// lands it reaches nothing.
	/// </summary>
	public FlowField ChaseField(Node3D target, float radius, Vector3 requester) =>
		Entry(target, radius, requester, false, out _).Served?.Chase ?? FlowField.Unbuilt(Grid, SizeClass(radius));

	/// <summary>
	/// Whether the chase field reaches the requester or can recover it from a blocked cell. While the field that settles
	/// it is still being built (none yet, the requester lies past the last one's bound, or that bounded search missed it)
	/// the answer is <paramref name="whenUnknown"/>: acquiring a target waits for the field, a chase under way goes on.
	/// </summary>
	public bool CanReach(Node3D target, float radius, Vector3 requester, bool whenUnknown)
	{
		Entry(target, radius, requester, false, out bool? reaches);
		return reaches ?? whenUnknown;
	}

	/// <summary>
	/// The shared field leading away from <paramref name="threat"/>, covering at least <see cref="NavigationProfile.FleeHorizon"/>
	/// past the requester once a build that asked for it lands. <paramref name="pending"/> while the field that settles
	/// the requester is still being built (the first flee from this threat, or a requester past the last field's bound)
	/// and the requester has room to move at all; the field leads nowhere until then.
	/// </summary>
	public FlowField FleeField(Node3D threat, float radius, Vector3 requester, out bool pending)
	{
		var served = Entry(threat, radius, requester, true, out bool? reaches).Served;
		pending = (reaches == null || (reaches == true && served.Flee == null)) && HasRoomAround(requester, SizeClass(radius));
		return served?.Flee ?? FlowField.Unbuilt(Grid, SizeClass(radius));
	}

	/// <summary>Whether a body of <paramref name="size"/> fits in the cell at <paramref name="position"/> or one beside it.</summary>
	private bool HasRoomAround(Vector3 position, float size)
	{
		var cell = Grid.CellAt(position);
		if (Grid.IsTraversable(cell, size, _openGates)) return true;
		foreach (var step in ClearanceGrid.Steps)
			if (Grid.IsTraversable(cell + step, size, _openGates)) return true;
		return false;
	}

	/// <summary>
	/// Route waypoints from <paramref name="from"/> toward <paramref name="to"/> (see <see cref="GridPath.TryFind"/>),
	/// searching at most <paramref name="maxExpansions"/> cells; zero keeps the profile's budget for local pursuit.
	/// </summary>
	public bool TryFindPath(Vector3 from, Vector3 to, float radius, List<Vector2> waypoints, int maxExpansions = 0)
	{
		RefreshGates();
		float size = SizeClass(radius);
		return GridPath.TryFind(Grid, from.Xz(), to.Xz(), size, _openGates, Profile.Costs,
			maxExpansions > 0 ? maxExpansions : Profile.MaxPathExpansions, size + Grid.CellSize * 2, waypoints);
	}

	public bool IsTraversable(Vector3 point, float radius)
	{
		RefreshGates();
		return Grid.IsTraversable(Grid.CellAt(point), SizeClass(radius), _openGates);
	}

	public bool HasClearLine(Vector3 from, Vector3 to, float radius)
	{
		RefreshGates();
		return Grid.HasClearLine(from.Xz(), to.Xz(), SizeClass(radius), _openGates);
	}

	/// <summary>The center of the traversable cell nearest <paramref name="point"/> within <paramref name="searchRadius"/>.</summary>
	public bool TryFindTraversable(Vector3 point, float radius, float searchRadius, out Vector3 result)
	{
		RefreshGates();
		bool found = Grid.TryFindTraversable(point.Xz(), SizeClass(radius), searchRadius, _openGates, out var cell);
		var center = Grid.BestPoint(cell);
		result = found ? new Vector3(center.X, point.Y, center.Y) : point;
		return found;
	}

	/// <summary>
	/// Where an agent at <paramref name="position"/> should head along <paramref name="field"/>: the farthest cell down
	/// the field, within <see cref="NavigationProfile.LookaheadDistance"/>, that it can reach in a clear straight line.
	/// Falls back to the first downhill cell when none is clear (a body pressed into a wall). False when there is no
	/// downhill step: at the goal, or cornered on a flee field.
	/// </summary>
	public bool TrySteer(FlowField field, Vector3 position, out Vector3 point)
	{
		point = position;
		var from = position.Xz();
		var cell = Grid.CellAt(from);
		int steps = Mathf.Max(1, Mathf.CeilToInt(Profile.LookaheadDistance / Grid.CellSize));
		Vector2? first = null, best = null;
		for (int step = 0; step < steps && field.TryDescend(cell, _openGates, out var next); step++)
		{
			cell = next;
			var center = Grid.BestPoint(cell);
			first ??= center;
			if (Grid.HasClearLine(from, center, field.Radius, _openGates)) best = center;
			else if (best != null) break;
		}
		var target = best ?? first;
		if (target == null) return false;
		point = new Vector3(target.Value.X, position.Y, target.Value.Y);
		return true;
	}

	/// <summary>
	/// The horizontal direction toward the roomiest traversable spot within about a unit: where a stalled body
	/// side-steps to get free of whatever holds it. Zero when nothing nearby is roomier than where it stands.
	/// </summary>
	public Vector3 RoomiestDirection(Vector3 position, float radius)
	{
		RefreshGates();
		float size = SizeClass(radius);
		var from = position.Xz();
		var center = Grid.CellAt(from);
		int reach = Mathf.Max(1, Mathf.CeilToInt(1f / Grid.CellSize));
		float best = Grid.ClearanceAt(center);
		var target = from;
		for (int x = -reach; x <= reach; x++)
		for (int z = -reach; z <= reach; z++)
		{
			var cell = center + new Vector2I(x, z);
			float clearance = Grid.ClearanceAt(cell);
			if (clearance <= best || !Grid.IsTraversable(cell, size, _openGates)) continue;
			best = clearance;
			target = Grid.BestPoint(cell);
		}
		var direction = target - from;
		return direction.LengthSquared() < .0001f ? Vector3.Zero : new Vector3(direction.X, 0, direction.Y).Normalized();
	}

	/// <summary>
	/// The entry for <paramref name="target"/>'s fields at this size: adopts a build that is due, records what the
	/// requester needs, and starts a build when the served one is stale or does not settle the requester. Reports whether
	/// the served chase field reaches the requester, or null while that is unknown.
	/// </summary>
	private FieldEntry Entry(Node3D target, float radius, Vector3 requester, bool flee, out bool? reaches)
	{
		RefreshGates();
		float size = SizeClass(radius);
		var goal = target.GlobalPosition;
		var goalCell = Grid.CellAt(goal);
		ulong frame = Engine.GetPhysicsFrames();
		if (!_fields.TryGetValue((target, size), out var entry))
		{
			ForgetFreedTargets();
			_fields[(target, size)] = entry = new FieldEntry();
		}
		if (entry.Pending != null && frame >= entry.Pending.Frame + (ulong)Profile.FieldBuildFrames) Adopt(entry);

		float extra = flee ? Profile.FleeHorizon : 0;
		float straight = BoundFor(goal.HorizontalDistanceTo(requester), extra);
		float demand = straight;
		bool missed = false;
		reaches = null;
		var served = entry.Served;
		if (served != null)
		{
			var cell = Grid.CellAt(requester);
			float cost = served.Chase.CostAt(cell);
			// A requester on a detour needs the bound its route takes, not only its straight-line one.
			if (float.IsFinite(cost)) demand = Mathf.Max(demand, Mathf.Min(Profile.MaxFieldCost, cost + Profile.FieldBoundMargin + extra));
			if (served.Chase.ReachesNear(cell, _openGates)) reaches = true;
			else if (served.Chase.IsComplete || served.Bound >= Profile.MaxFieldCost) reaches = false;
			// Within the bound yet unreached: only a full search can tell a long detour from no route at all.
			else if (served.Bound >= straight)
			{
				missed = true;
				if (served.Version == _gateVersion) entry.FullVersion = _gateVersion;
			}
		}
		entry.Demand = Mathf.Max(entry.Demand, demand);
		entry.Flees |= flee;

		bool stale = served == null || served.Version != _gateVersion || missed
			|| (served.Goal != goalCell && frame - served.Frame >= (ulong)Profile.FieldRefreshFrames)
			|| (!served.Chase.IsComplete && served.Bound < straight)
			|| (flee && served.Flee == null);
		if (stale && entry.Pending == null) Build(entry, goal, goalCell, size, frame);
		return entry;
	}

	/// <summary>
	/// Starts building <paramref name="entry"/>'s fields on a worker thread, as far as the requests since the last build
	/// need (or fully, when one was missed under this gate version), with a flee field once anything fled its target.
	/// </summary>
	private void Build(FieldEntry entry, Vector3 goal, Vector2I goalCell, float size, ulong frame)
	{
		float bound = entry.FullVersion == _gateVersion ? Profile.MaxFieldCost : Mathf.Min(Profile.MaxFieldCost, entry.Demand);
		bool flee = entry.Flees;
		var steps = StepsFor(size);
		var gates = (bool[])_openGates.Clone();
		float coefficient = Profile.FleeCoefficient, snapRadius = size + Grid.CellSize * 2;
		var from = goal.Xz();
		float[] chaseBuffer = TakeBuffer(), fleeBuffer = flee ? TakeBuffer() : null;
		entry.Pending = new FieldBuild
		{
			Goal = goalCell,
			Frame = frame,
			Version = _gateVersion,
			Bound = bound,
			Work = Task.Run(() =>
			{
				var chase = FlowField.Toward(steps.Value, from, gates, bound, snapRadius, chaseBuffer);
				return (chase, flee ? FlowField.Away(chase, coefficient, gates, fleeBuffer) : null);
			}),
		};
		entry.Demand = 0;
	}

	/// <summary>Serves the pending build (waiting for its worker if needed) and recycles the build before the one it replaces.</summary>
	private void Adopt(FieldEntry entry)
	{
		var build = entry.Pending;
		(build.Chase, build.Flee) = build.Work.GetAwaiter().GetResult();
		build.Work = null;
		entry.Pending = null;
		Recycle(entry.Retired);
		entry.Retired = entry.Served;
		entry.Served = build;
	}

	/// <summary>The size class's moves, measured once by whichever worker first needs them.</summary>
	private Lazy<StepTable> StepsFor(float size)
	{
		if (_steps.TryGetValue(size, out var steps)) return steps;
		var grid = Grid;
		var costs = Profile.Costs;
		return _steps[size] = new Lazy<StepTable>(() => new StepTable(grid, size, costs));
	}

	private float[] TakeBuffer() => _buffers.TryPop(out var buffer) ? buffer : null;

	private void Recycle(FieldBuild build)
	{
		if (build?.Chase?.Buffer is { } chase) _buffers.Push(chase);
		if (build?.Flee?.Buffer is { } flee) _buffers.Push(flee);
	}

	/// <summary>Drops the fields of targets that were freed, such as dead summons, and recycles their storage.</summary>
	private void ForgetFreedTargets()
	{
		List<(Node3D, float)> freed = null;
		foreach (var (key, entry) in _fields)
		{
			if (GodotObject.IsInstanceValid(key.Target)) continue;
			(freed ??= []).Add(key);
			Recycle(entry.Served);
			Recycle(entry.Retired);
		}
		if (freed == null) return;
		foreach (var key in freed) _fields.Remove(key);
	}

	/// <summary>
	/// A search bound for an agent <paramref name="distance"/> from the goal: detours around walls run longer than the
	/// straight line, and tight cells cost up to (1 + CenterBias) per unit.
	/// </summary>
	private float BoundFor(float distance, float extra) =>
		Mathf.Min(Profile.MaxFieldCost, distance * 1.5f * (1 + Profile.CenterBias * .25f) + Profile.FieldBoundMargin + extra);

	/// <summary>Current open/closed gate flags (refreshed once per physics frame), for diagnostics such as <see cref="NavigationDebugOverlay"/>.</summary>
	internal bool[] CurrentOpenGates()
	{
		RefreshGates();
		return _openGates;
	}

	/// <summary>Reads every gate once per physics frame; a change bumps <see cref="GateVersion"/>.</summary>
	private void RefreshGates()
	{
		ulong frame = Engine.GetPhysicsFrames();
		if (frame == _gateFrame) return;
		_gateFrame = frame;
		bool changed = _gateVersion == 0;
		for (int gate = 0; gate < _openGates.Length; gate++)
		{
			Door door = _gates != null && gate < _gates.Count ? _gates[gate] : null;
			bool open = GodotObject.IsInstanceValid(door) ? door.IsDiscovered && (_passesGates || door.IsOpen) : _passesGates;
			changed |= open != _openGates[gate];
			_openGates[gate] = open;
		}
		if (changed) _gateVersion++;
	}

}
