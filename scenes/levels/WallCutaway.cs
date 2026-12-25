using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Cuts down the walls that hide the hero. For every half-metre sample of wall or void near the hero it works out which
/// ground that sample hides from the camera, and cuts it when the hero is close to that ground and can see it: so a wall
/// comes down as the hero steps behind it, and the wall at their back, the next room's and everything in front of them
/// stay whole. The result eases in and out and reaches the surface shaders as the <c>wall_cutaway</c> window texture
/// around the hero (<c>wall_cutaway.gdshaderinc</c>). Nothing but the picture changes: collision, sight, light and
/// shadows keep the whole wall.
/// </summary>
[Tool, GlobalClass]
public partial class WallCutaway : Node
{
	/// <summary>Hidden ground this near the hero, in metres, is uncovered fully.</summary>
	[Export(PropertyHint.Range, "0,8,0.1")] public float InnerRadius { get; set; } = 2f;
	/// <summary>Hidden ground farther from the hero than this stays covered.</summary>
	[Export(PropertyHint.Range, "0,8,0.1")] public float OuterRadius { get; set; } = 4.5f;
	/// <summary>Seconds a wall takes to sink or rise.</summary>
	[Export(PropertyHint.Range, "0.05,2,0.05")] public float FadeSeconds { get; set; } = 0.35f;

	/// <summary>Metres the window reaches past the farthest wall it can cut, for walls still rising behind the hero.</summary>
	private const float WindowMargin = 1f;
	/// <summary>The window's side grows by this many samples, so a tilting camera seldom resizes it.</summary>
	private const int WindowStep = 8;
	private const float HeroHeight = 1.6f;
	/// <summary>How many samples a cut spreads into open ground, taking a wall's torches and a door's lintel with it.</summary>
	private const int Spread = 2;
	private static readonly StringName TextureGlobal = "wall_cutaway", WindowGlobal = "wall_cutaway_window";

	private WallMask _walls;
	private PlayerLookup _hero;
	/// <summary>What hides ground besides <see cref="_walls"/>: door frames, open or not, partitions inside rooms and the
	/// void between rooms, whose black roof hides as much as a wall does.</summary>
	private bool[] _cover;
	/// <summary>Door frames, which also follow the walls beside them.</summary>
	private WallMask _frames;
	/// <summary>
	/// Doors taller than the walls. Each stands or sinks as one piece: <c>Frame</c> samples say how much ground it hides,
	/// and <c>All</c> covers whatever it reaches over, from the ornaments beside the frame to the open leaves behind it.
	/// </summary>
	private (Door Door, int[] Frame, int[] All)[] _tallDoors = [];
	/// <summary>How far a tall door's ornaments reach to each side, its open leaves back and its trim forward, in metres.</summary>
	private const float TallSide = 3.2f, TallBack = 1.9f, TallFront = .9f;
	/// <summary>Where a cut shows broken stone: walls, partitions and the disguises of undiscovered secret doors.</summary>
	private WallMask _stone;
	private SecretDoorComponent[] _secrets = [];
	private float[] _own, _target, _amount;
	private byte[] _pixels = [];
	private Image _image;
	private ImageTexture _texture;
	/// <summary>The square of samples around the hero that the texture holds: all a cut can reach.</summary>
	private Rect2I _window;
	/// <summary>The window the shaders draw with, or null while they draw every wall whole.</summary>
	private Rect2I? _published;
	/// <summary>The part of the window that lies on the floor's sample grid.</summary>
	private Rect2I _view;
	private Vector2 _lastHero, _lastAway;
	private bool _dirty, _easing;
	/// <summary>Fixtures on walls and the sample each hangs at; their flames go out of view with the wall.</summary>
	private (LightFixture Fixture, int Index)[] _fixtures = [];
	private Func<Vector2I, Vector2I, bool> _canCross;

	public override void _Ready() => SetProcess(!Engine.IsEditorHint() && _walls != null);

	public void Initialize(GeneratedFloor floor, WallMask walls)
	{
		if (Engine.IsEditorHint()) return;
		_walls = walls;
		_own = new float[walls.Data.Length];
		_target = new float[walls.Data.Length];
		_amount = new float[walls.Data.Length];
		_frames = new WallMask(floor.Map, floor.DoorFrames);
		_tallDoors = [.. floor.DoorBaselines.Values.Select(pair => pair.Door).Where(door => door.IsTallerThanWalls).Select(TallSamples)];
		var partitions = new WallMask(floor.Map, floor.Partitions);
		_cover = new bool[walls.Data.Length];
		for (int i = 0; i < _cover.Length; i++)
			_cover[i] = _frames.Data[i] != 0 || partitions.Data[i] != 0
				|| !floor.Map.IsExplorable(i % walls.Width / DungeonDiscovery.SamplesPerTile, i / walls.Width / DungeonDiscovery.SamplesPerTile);
		_stone = new WallMask(floor.Map, floor.SolidWalls.Concat(floor.Partitions));
		_secrets = [.. floor.DoorBaselines.Values.Select(pair => pair.Door.Secret).Where(secret => secret is { IsSecret: true })];
		foreach (var secret in _secrets) secret.Connect(SecretDoorComponent.SignalName.Changed, new Callable(this, MethodName.Refresh));
		_window = _view = default;
		_fixtures = [.. floor.LightFixtures.Where(DungeonSurfaceFinish.IsMounted)
			.Select(fixture => (fixture, walls.TryIndex(walls.SampleAt(fixture.GlobalPosition.Xz()), out int index) ? index : -1))
			.Where(mounted => mounted.Item2 >= 0)];
		_canCross = (_, to) => !walls.IsWall(to);
		Refresh();
		SetProcess(true);
	}

	public void Clear()
	{
		Withdraw();
		_walls = null;
		_hero = default;
		_fixtures = [];
		_secrets = [];
		_tallDoors = [];
		SetProcess(false);
	}

	/// <summary>Works the cut out again after a door opened, closed or was discovered.</summary>
	public void Refresh()
	{
		// A disguise breaks like the wall around it, so a cut does not give the secret away.
		_stone?.SetClosedDoors(_secrets.Where(secret => IsInstanceValid(secret) && !secret.IsDiscovered).Select(secret => secret.DisguiseOutline));
		_dirty = true;
	}

	/// <summary>How far the shaders draw the wall at a world position cut: 0 standing, 1 down to the stub.</summary>
	public float AmountAt(Vector3 worldPosition) => Published(worldPosition).R;

	/// <summary>Whether the shaders draw broken stone where a cut meets a world position, rather than an opening.</summary>
	public bool IsStoneAt(Vector3 worldPosition) => Published(worldPosition).G > 0.5f;

	private Color Published(Vector3 worldPosition)
	{
		if (_published is not { } window) return Colors.Black;
		Vector2I sample = _walls.SampleAt(worldPosition.Xz());
		return window.HasPoint(sample) ? _image.GetPixelv(sample - window.Position) : Colors.Black;
	}

	public override void _ExitTree() => Withdraw();

	/// <summary>Stands every wall up again at once, until the next step publishes a cut.</summary>
	private void Withdraw()
	{
		if (_published == null) return;
		_published = null;
		RenderingServer.GlobalShaderParameterSet(WindowGlobal, Vector4.Zero);
		Array.Clear(_amount);
		ShowFlames();
		_dirty = true;
	}

	public override void _Process(double delta)
	{
		if (!GameDebug.WallCutawayEnabled)
		{
			Withdraw();
			return;
		}
		if (_hero.Find(this, delta) is not { } player || GetViewport().GetCamera3D() is not { } camera) return;

		Vector3 toCamera = camera.GlobalBasis.Z;
		// Metres of ground hidden per metre of wall height, straight away from the camera.
		Vector2 away = -toCamera.Xz() / Mathf.Max(toCamera.Y, 0.2f);
		Vector2 hero = player.GetGlobalTransformInterpolated().Origin.Xz();
		// Half a sample of movement is the least that shows; the easing hides the steps.
		if (_dirty || hero.DistanceSquaredTo(_lastHero) > WallMask.SampleSize * WallMask.SampleSize / 4f
			|| away.DistanceSquaredTo(_lastAway) > 0.0001f)
		{
			_dirty = false;
			_lastHero = hero;
			_lastAway = away;
			MoveWindow(hero, away);
			Aim(hero, away);
			_easing = true;
		}
		if (_easing) Ease((float)delta / FadeSeconds);
	}

	private void MoveWindow(Vector2 hero, Vector2 away)
	{
		Rect2I left = _view;
		// The farthest wall that can be cut hides ground at the edge of the hero's radius: a lower camera sees farther.
		float reach = ReachOf(Door.WallHeight);
		// Only a tall door close enough to be cut needs the larger window.
		foreach (var (door, _, _) in _tallDoors)
			if (door.GlobalPosition.Xz().DistanceTo(hero) < ReachOf(door.Height)) reach = ReachOf(door.Height);
		int size = Mathf.CeilToInt(2f * reach / WallMask.SampleSize / WindowStep) * WindowStep;
		_window = new Rect2I(_walls.SampleAt(hero) - Vector2I.One * (size / 2), Vector2I.One * size);
		_view = _window.Intersection(new Rect2I(0, 0, _walls.Width, _walls.Height));
		// A wall outside the window is drawn whole, so it stands again at once.
		for (int y = left.Position.Y; y < left.End.Y; y++)
		for (int x = left.Position.X; x < left.End.X; x++)
			if (!_view.HasPoint(new Vector2I(x, y))) _amount[y * _walls.Width + x] = 0f;

		float ReachOf(float height) => away.Length() * height + OuterRadius + WindowMargin;
	}

	/// <summary>Sets how far every sample of the window should be cut.</summary>
	private void Aim(Vector2 hero, Vector2 away)
	{
		float slope = away.Length();
		Vector2 direction = away.Normalized();
		Vector2 head = hero + away * HeroHeight;
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			_target[index] = _own[index] = IsSolid(index) ? CutOf(_walls.CenterOf(x, y), hero, head, direction, slope * Door.WallHeight) : 0f;
		}
		// Open ground and door frames beside a cut wall follow it, so what hangs on the wall and a doorway's ends go with it.
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			float cut = _own[index];
			if (cut == 0f) continue;
			for (int ny = Math.Max(y - Spread, _view.Position.Y); ny <= Math.Min(y + Spread, _view.End.Y - 1); ny++)
			for (int nx = Math.Max(x - Spread, _view.Position.X); nx <= Math.Min(x + Spread, _view.End.X - 1); nx++)
			{
				int near = ny * _walls.Width + nx;
				if (!IsSolid(near) || _frames.Data[near] != 0) _target[near] = Math.Max(_target[near], cut);
			}
		}
		foreach (var (door, frame, all) in _tallDoors)
		{
			// Only the hero behind it brings it down: seen from its front it stays whole, also while it opens.
			float cut = 0f;
			if ((hero - door.GlobalPosition.Xz()).Dot(direction) > 0f)
				foreach (int index in frame) cut = Math.Max(cut, CutOf(CenterOf(index), hero, head, direction, slope * door.Height));
			foreach (int index in all)
				if (_view.HasPoint(new Vector2I(index % _walls.Width, index / _walls.Width))) _target[index] = cut;
		}
	}

	private (Door, int[], int[]) TallSamples(Door door)
	{
		Vector3 origin = door.GlobalPosition;
		var toDoor = door.GlobalTransform.AffineInverse();
		Vector2I center = _walls.SampleAt(origin.Xz());
		int reach = Mathf.CeilToInt(new Vector2(TallSide, TallBack).Length() / WallMask.SampleSize) + 1;
		List<int> all = [];
		for (int z = center.Y - reach; z <= center.Y + reach; z++)
		for (int x = center.X - reach; x <= center.X + reach; x++)
		{
			if (!_walls.TryIndex(new Vector2I(x, z), out int index)) continue;
			Vector2 at = CenterOf(index);
			Vector3 local = toDoor * new Vector3(at.X, origin.Y, at.Y);
			if (Math.Abs(local.X) < TallSide && local.Z > -TallBack && local.Z < TallFront) all.Add(index);
		}
		return (door, [.. all.Where(index => _frames.Data[index] != 0)], [.. all]);
	}

	private Vector2 CenterOf(int index) => _walls.CenterOf(index % _walls.Width, index / _walls.Width);

	/// <summary>How far to cut the sample at <paramref name="at"/>, which hides the ground from there to
	/// <paramref name="hidden"/> metres along <paramref name="direction"/>.</summary>
	private float CutOf(Vector2 at, Vector2 hero, Vector2 head, Vector2 direction, float hidden)
	{
		if (NearestSquared(0f) >= OuterRadius * OuterRadius) return 0f;
		float step = WallMask.SampleSize / 2f, distance = step;
		while (distance < hidden && IsSolid(at + direction * distance)) distance += step;
		if (distance >= hidden) return 0f;
		distance += 0.1f;
		float near = NearestSquared(distance);
		if (near >= OuterRadius * OuterRadius || !CanSee(hero, at + direction * distance)) return 0f;
		return Mathf.SmoothStep(OuterRadius, InnerRadius, MathF.Sqrt(near));

		// Squared distance from the hidden ground, starting `from` metres behind the sample, to the hero's feet or head.
		float NearestSquared(float from) => Math.Min(DistanceSquared(hero - at, from), DistanceSquared(head - at, from));
		float DistanceSquared(Vector2 point, float from) =>
			point.DistanceSquaredTo(direction * Math.Clamp(point.Dot(direction), from, Math.Max(from, hidden)));
	}

	private bool CanSee(Vector2 hero, Vector2 point) => DungeonDiscovery.HasSight(
		(hero - _walls.Origin) / WallMask.SampleSize, (point - _walls.Origin) / WallMask.SampleSize, _canCross);

	/// <summary>Moves every sample toward its target and uploads the window if that changed it; stops once all have
	/// arrived.</summary>
	private void Ease(float step)
	{
		bool moving = false, changed = _published != _window;
		int size = _window.Size.X;
		if (_pixels.Length != 2 * size * size) _pixels = new byte[2 * size * size];
		else if (changed) Array.Clear(_pixels);
		for (int y = _view.Position.Y; y < _view.End.Y; y++)
		for (int x = _view.Position.X; x < _view.End.X; x++)
		{
			int index = y * _walls.Width + x;
			float amount = _amount[index] = Mathf.MoveToward(_amount[index], _target[index], step);
			moving |= amount != _target[index];
			int pixel = 2 * ((y - _window.Position.Y) * size + x - _window.Position.X);
			byte cut = (byte)(amount * 255f + 0.5f), stone = _stone.Data[index];
			// The stone changes on its own when a secret door is found.
			changed |= _pixels[pixel] != cut || _pixels[pixel + 1] != stone;
			_pixels[pixel] = cut;
			_pixels[pixel + 1] = stone;
		}
		_easing = moving;
		if (!changed) return;
		ShowFlames();
		_image ??= new Image();
		_image.SetData(size, size, false, Image.Format.Rg8, _pixels);
		if (_texture?.GetWidth() == size) _texture.Update(_image);
		else RenderingServer.GlobalShaderParameterSet(TextureGlobal, _texture = ImageTexture.CreateFromImage(_image));
		if (_published == _window) return;
		_published = _window;
		Vector2 corner = _walls.Origin + (Vector2)_window.Position * WallMask.SampleSize;
		float scale = 1f / (size * WallMask.SampleSize);
		RenderingServer.GlobalShaderParameterSet(WindowGlobal, new Vector4(corner.X, corner.Y, scale, scale));
	}

	/// <summary>Hides the flames on cut walls and shows the others.</summary>
	private void ShowFlames()
	{
		foreach (var (fixture, index) in _fixtures)
			if (IsInstanceValid(fixture)) fixture.FlameHidden = _amount[index] > 0.3f;
	}

	/// <summary>Wall, partition, door frame, closed door or void: what hides the ground behind it.</summary>
	private bool IsSolid(int index) => _cover[index] || _walls.Data[index] != 0;

	private bool IsSolid(Vector2 at) => !_walls.TryIndex(_walls.SampleAt(at), out int index) || IsSolid(index);
}
