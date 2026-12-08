using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Self-contained visual studies for earth spells; no combat or equipment behavior.</summary>
public partial class EarthSpellVisual : Node3D, IAreaSpellVisual, IGuardVisual, IFallingStrikeVisual
{
	public enum EarthKind { Rockfall, Tremor, Spikes, StoneSkin, Obsidian }
	[Export] public EarthKind Kind { get; set; }
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public EarthGuardVisual Guard { get; set; }
	[Export] public FallingBodyMotion Fall { get; set; }
	public float StartDelay { get => Timeline.StartDelay; set => Timeline.StartDelay = value; }
	public bool Cosmetic { get; set; }
	/// <summary>Seeds the procedural shape of Rockfall's boulder and impact fragments; spawners vary it so a shower's rocks differ.</summary>
	[Export] public ulong ShapeSeed { get; set; }
	[Export] public Shader WaveShader { get; set; }
	/// <summary>Tremor's seismic wave carries its damage; spikes strike as they erupt, so they reach the whole area at once.</summary>
	public AreaFront Front => Kind == EarthKind.Tremor ? Timeline.Front : AreaFront.Instant;
	[Export] public Shader CrackShader { get; set; }
	[Export] public Shader AreaStoneShader { get; set; }
	[Export] public Shader AreaRingShader { get; set; }
	/// <summary>The area's dust puffs, a soft cloud (<c>earth_dust_cloud.tres</c>) copied per cast so its visibility stays its own.</summary>
	[Export] public ShaderMaterial AreaDustMaterial { get; set; }
	/// <summary>Tremor shakes this <see cref="WallDust"/> down the walls its wave reaches; unassigned, the walls stay still.</summary>
	[Export] public PackedScene WallDustBurst { get; set; }
	/// <summary>Bursts along one wall stand at least this far apart, each covering its own stretch.</summary>
	private const float WallDustSpacing = 2.2f;
	private static readonly StringName ProgressKey = "progress";
	private static readonly StringName WaveFrontKey = "wave_front";
	private static readonly StringName TintKey = "tint";
	private readonly List<(float Time, Vector3 Foot, Vector3 Normal)> _wallDust = [];
	private readonly List<Node3D> _rocks = [];
	private readonly List<MeshInstance3D> _rings = [];
	private Node3D _falling;
	private Node3D _fragments;
	private readonly List<GpuParticles3D> _dust = [];
	private StandardMaterial3D _glow;
	private ShaderMaterial _waveMaterial;
	private ShaderMaterial _crackMaterial;
	private ShaderMaterial _areaStoneMaterial, _areaRingMaterial, _areaDustMaterial;
	private StandardMaterial3D _fragmentMaterial;
	private QuadMesh _dustMesh;
	private MeshInstance3D _wave;
	private bool _started;
	private bool _landed;
	private int _level = 1;
	private float _areaRadius;
	public bool IsGuard => Kind is EarthKind.StoneSkin or EarthKind.Obsidian;
	public bool ConfigureGuard(int level, ulong cosmeticSeed)
	{
		if (!IsGuard || Guard == null || Timeline?.Sustained != true) return false;
		ConfigureLevel(level); return true;
	}
	public void FlashGuard() { }
	public AreaVisibility Visibility { get; private set; }
	public float PreviewRadius => _areaRadius > 0 ? _areaRadius : (Kind == EarthKind.Tremor ? 3.5f : 3f) + (_level - 1) * 1.5f;

	/// <summary>Sets the presentation tier before the scene enters the tree.</summary>
	public void ConfigureLevel(int level) { _level = Mathf.Clamp(level, 1, SpellLevels.Max); Guard?.ConfigureLevel(_level); }
	/// <summary>Configure an earth area effect to the combat definition's radius before entering the tree.</summary>
	public bool ConfigureArea(int level, float radius)
	{
		if (Kind is not (EarthKind.Tremor or EarthKind.Spikes) || Timeline == null || Timeline.Sustained || !float.IsFinite(Timeline.Duration) || Timeline.Duration <= 0
			|| WaveShader == null || Timeline.WaveFront == null || AreaStoneShader == null || AreaRingShader == null || AreaDustMaterial == null
			|| !float.IsFinite(radius) || radius <= 0) return false;
		ConfigureLevel(level); _areaRadius = radius; return true;
	}
	public void SetAreaVisibility(AreaVisibility visibility) => SetVisibility(visibility);
	/// <summary>Rockfall's boulder falls; the other earth visuals do not.</summary>
	public bool CanFall => Kind == EarthKind.Rockfall && Fall != null && Timeline != null;
	/// <summary>Drops Rockfall's boulder, its shape seeded per fall and its wave's falls staggered slightly.</summary>
	public double Drop(Node parent, Vector3 floor, in FallingStrike strike)
	{
		ConfigureLevel(strike.Level); StartDelay = strike.Delay + strike.Index * .04f; Cosmetic = strike.Cosmetic;
		ShapeSeed = strike.ShapeSeed;
		if (strike.Cosmetic) Scale *= .55f;
		parent.AddChild(this); GlobalPosition = floor;
		return StartDelay + Fall.FlightTime;
	}
	public override void _Ready()
	{
		if (IsGuard) { Guard?.Build(); SetProcess(false); return; }
		if (StartDelay > 0) Visible = false;
		var stone = new StandardMaterial3D { AlbedoColor = new Color(.33f, .26f, .19f), Roughness = .9f };
		bool area = Kind is EarthKind.Tremor or EarthKind.Spikes;
		if (area && AreaStoneShader != null) _areaStoneMaterial = new ShaderMaterial { Shader = AreaStoneShader };
		if (area && AreaRingShader != null) _areaRingMaterial = new ShaderMaterial { Shader = AreaRingShader };
		if (area && AreaDustMaterial != null) _areaDustMaterial = (ShaderMaterial)AreaDustMaterial.Duplicate();
		Material stoneMaterial = _areaStoneMaterial ?? (Material)stone;
		_dustMesh = new QuadMesh { Size = Vector2.One, Material = _areaDustMaterial ?? (Material)EarthDust.Material(.4f) };
		_glow = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, AlbedoColor = new Color(1f, .88f, .66f, .6f) };
		if (Kind == EarthKind.Rockfall)
		{
			_falling = new Node3D(); AddChild(_falling);
			Fall.ConfigureBody(_falling); Fall.Impact += OnRockImpact;
			_falling.AddChild(new MeshInstance3D { Mesh = FacetedRockMesh.Create(new Vector3(.62f, .7f, .56f), ShapeSeed, stone, 2) });
			AddRing(1.2f); AddWave(2.8f); AddDust(Vector3.Zero, 1.2f, 48); AddCracks(); AddFragments();
		}
		else if (Kind is EarthKind.Tremor or EarthKind.Spikes)
		{
			AddRing(PreviewRadius * .48f); AddRing(PreviewRadius * .8f); AddWave(PreviewRadius); AddDust(Vector3.Zero, PreviewRadius * .65f, 60 + _level * 20);
			int count = Kind == EarthKind.Spikes ? 10 + _level * 5 : 0;
			for (int i = 0; i < count; i++)
			{
				float angle = Mathf.Tau * i / count, radius = PreviewRadius * (.4f + .45f * ((i * 7 % 11) / 10f));
				float height = 1.4f + (i % 4) * .35f;
				var position = new Vector3(Mathf.Cos(angle) * radius, -.2f, Mathf.Sin(angle) * radius);
				AddSpike(stoneMaterial, position, new Vector3(.5f, height, .5f), angle);
				if (i % 5 == 0) AddDust(position, .7f, 24);
			}
			if (Kind == EarthKind.Spikes) AddCracks();
		}
		// The first frame draws before _Process, so pose the opening moment now: spikes flat, rings contracted.
		Pose(0, 0);
	}

	/// <summary>Applies the captured obstacle boundary to area surfaces, rocks and dust.</summary>
	public void SetVisibility(AreaVisibility visibility)
	{
		Visibility = visibility;
		foreach (var material in new[] { _waveMaterial, _crackMaterial, _areaStoneMaterial, _areaRingMaterial, _areaDustMaterial })
			if (material != null) visibility.Apply(material);
		PlanWallDust(visibility);
	}

	/// <summary>
	/// Plans Tremor's dust down the walls inside its area: the nearest walls first, one burst per stretch of wall,
	/// each loosed as the seismic wave reaches it and finished before the visual ends.
	/// </summary>
	private void PlanWallDust(AreaVisibility visibility)
	{
		_wallDust.Clear();
		if (Kind != EarthKind.Tremor || WallDustBurst == null) return;
		int budget = 3 + _level;
		foreach (var (foot, normal) in visibility.Walls.OrderBy(wall => wall.Foot.HorizontalDistanceTo(visibility.Origin)))
		{
			if (_wallDust.Count >= budget) break;
			if (_wallDust.Any(planned => planned.Foot.HorizontalDistanceTo(foot) < WallDustSpacing)) continue;
			float arrival = Front.Arrival(foot.HorizontalDistanceTo(visibility.Origin) / PreviewRadius);
			_wallDust.Add((Mathf.Min(arrival, Timeline.Duration * .9f), foot, normal));
		}
	}

	/// <summary>Looses the planned wall dust the wave has reached, beside this visual so it outlasts it.</summary>
	private void LooseWallDust(float time)
	{
		for (int i = _wallDust.Count - 1; i >= 0; i--)
		{
			if (time < _wallDust[i].Time) continue;
			var (_, foot, normal) = _wallDust[i];
			_wallDust.RemoveAt(i);
			ScenePool.Spawn<WallDust>(WallDustBurst, GetParent()).Play(foot, normal);
		}
	}

	private void AddSpike(Material material, Vector3 position, Vector3 size, float angle)
	{
		Vector3 outward = new Vector3(position.X, 0, position.Z).Normalized();
		var rock = new MeshInstance3D { Mesh = FacetedSpikeMesh.Create(size, angle, material, SpikeShape.Pointed), Position = position, Basis = new Basis(Vector3.Up.Cross(outward), .3f) };
		AddChild(rock); _rocks.Add(rock);
	}

	private void AddWave(float radius)
	{
		if (WaveShader == null) return;
		_waveMaterial = new ShaderMaterial { Shader = WaveShader };
		_wave = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * radius * 2 }, MaterialOverride = _waveMaterial, Position = Vector3.Up * .06f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = Kind != EarthKind.Rockfall };
		AddChild(_wave);
	}
	private void AddCracks()
	{
		if (CrackShader == null) return;
		_crackMaterial = new ShaderMaterial { Shader = CrackShader };
		int count = Kind == EarthKind.Spikes ? _rocks.Count + 1 : 1;
		var instances = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = new PlaneMesh { Size = Vector2.One * 3f }, InstanceCount = count };
		for (int i = 0; i < count; i++)
		{
			Vector3 position = i == 0 ? Vector3.Zero : _rocks[i - 1].Position;
			position.Y = .09f;
			var transform = new Transform3D(new Basis(Vector3.Up, i * 1.7f), position);
			instances.SetInstanceTransform(i, transform);
			instances.SetInstanceCustomData(i, new Color(i == 0 ? 0 : new Vector2(position.X, position.Z).Length() / PreviewRadius, 0, 0));
		}
		AddChild(new MultiMeshInstance3D { Multimesh = instances, MaterialOverride = _crackMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
	}
	private void AddFragments()
	{
		_fragments = new Node3D { Name = "ImpactFragments", Visible = false };
		AddChild(_fragments);
		_fragmentMaterial = new StandardMaterial3D { AlbedoColor = new Color(.33f, .26f, .19f), Roughness = .9f, Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
		var shapes = new Mesh[3];
		for (int i = 0; i < shapes.Length; i++) shapes[i] = FacetedRockMesh.Create(new Vector3(.55f, .45f, .5f), ShapeSeed + (ulong)i + 1, _fragmentMaterial);
		for (int i = 0; i < 7; i++)
			_fragments.AddChild(new MeshInstance3D { Mesh = shapes[i % shapes.Length], Scale = Vector3.One * (.22f + .07f * (i % 3)) });
	}
	private void AddRing(float radius)
	{
		var mesh = new TorusMesh { InnerRadius = radius * .95f, OuterRadius = radius, Rings = 20, RingSegments = 4 };
		var ring = new MeshInstance3D { Mesh = mesh, MaterialOverride = _areaRingMaterial ?? (Material)_glow, Position = new Vector3(0, .08f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(ring); _rings.Add(ring);
	}
	private void AddDust(Vector3 position, float radius, int amount)
	{
		var fade = new Gradient { Offsets = [0, .15f, .65f, 1], Colors = [new Color(1, 1, 1, 0), new Color(1, 1, 1, 1), new Color(1, 1, 1, .65f), new Color(1, 1, 1, 0)] };
		var spread = new Curve { MaxValue = 2f };
		spread.AddPoint(new Vector2(0, .55f));
		spread.AddPoint(new Vector2(.45f, 1.05f));
		spread.AddPoint(new Vector2(1, 1.45f));
		var particle = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Sphere, EmissionSphereRadius = radius, Direction = Vector3.Up, Spread = 70, InitialVelocityMin = .5f, InitialVelocityMax = 2.0f, AngleMin = -180f, AngleMax = 180f, Gravity = new Vector3(0, .35f, 0), DampingMin = 1.4f, DampingMax = 2.6f, ScaleMin = .85f, ScaleMax = 1.65f, ScaleCurve = new CurveTexture { Curve = spread }, ColorRamp = new GradientTexture1D { Gradient = fade } };
		var dust = new GpuParticles3D { Amount = amount, Lifetime = 1.3, OneShot = true, Explosiveness = .85f, ProcessMaterial = particle, DrawPass1 = _dustMesh, Position = position + Vector3.Up * .25f, Emitting = false };
		AddChild(dust); _dust.Add(dust); dust.Emitting = Kind == EarthKind.Tremor;
	}
	public override void _Process(double delta)
	{
		if (!Timeline.Started) return;
		if (!_started) { _started = true; Visible = true; }
		Pose(Timeline.Elapsed, Timeline.Progress);
		LooseWallDust(Timeline.Elapsed);
	}
	/// <summary>Applies the animated state at a moment of the effect.</summary>
	private void Pose(float time, float progress)
	{
		if (Kind == EarthKind.Rockfall)
		{

			if (_landed)
			{
				float impact = Mathf.Clamp((time - Fall.FlightTime) / 1.45f, 0, 1);
				_fragmentMaterial.AlbedoColor = new Color(.33f, .26f, .19f, 1 - Mathf.SmoothStep(.45f, 1, impact));
				for (int i = 0; i < _fragments.GetChildCount(); i++)
				{
					var fragment = (Node3D)_fragments.GetChild(i);
					float angle = Mathf.Tau * i / _fragments.GetChildCount();
					float distance = impact * (1.1f + .2f * (i % 3));
					fragment.Position = new Vector3(Mathf.Cos(angle) * distance, .15f + 1.2f * impact * (1 - impact), Mathf.Sin(angle) * distance);
					fragment.Rotation = new Vector3(impact * 4, angle, impact * 3);
					fragment.Scale = Vector3.One * (.22f + .07f * (i % 3)) * (1 - Mathf.SmoothStep(.45f, 1, impact));
				}
			}
			foreach (var ring in _rings) ring.Visible = _landed;
		}
		else
		{
			float erupt = Kind == EarthKind.Spikes ? Mathf.Clamp((time - .10f) / .16f, 0, 1) : Mathf.Clamp(time / .16f, 0, 1);
			if (Kind == EarthKind.Spikes && time >= .10f && !_landed) { _landed = true; StartDust(); }
			float shrink = 1 - Mathf.SmoothStep(.65f, 1, progress);
			foreach (var rock in _rocks) rock.Scale = new Vector3(1, erupt * shrink, 1);
		}
		foreach (var ring in _rings) { float scale = Mathf.Lerp(.35f, 1, Mathf.Clamp(progress * 2, 0, 1)); ring.Scale = new Vector3(scale, 1, scale); }
		float waveProgress = Kind == EarthKind.Rockfall ? Mathf.Clamp((time - Fall.FlightTime) / 1.3f, 0, 1) : progress;
		_waveMaterial?.SetShaderParameter(ProgressKey, waveProgress);
		_waveMaterial?.SetShaderParameter(WaveFrontKey, Timeline.WaveFront?.At(waveProgress) ?? 0);
		float crackStart = Kind == EarthKind.Rockfall ? Fall.FlightTime : .1f;
		_crackMaterial?.SetShaderParameter(ProgressKey, Mathf.Clamp((time - crackStart) / (Timeline.Duration - crackStart), 0, 1));
		float ringAlpha = .8f * (1 - Mathf.SmoothStep(.55f, 1, progress));
		if (_areaRingMaterial != null) _areaRingMaterial.SetShaderParameter(TintKey, new Color(.95f, .55f, .2f, ringAlpha));
		else _glow.AlbedoColor = new Color(1.9f, 1.1f, .4f, ringAlpha);
	}
	private void OnRockImpact()
	{
		_landed = true; StartDust(); _fragments.Visible = true;
		if (_wave != null) _wave.Visible = true;
	}
	private void StartDust() { foreach (var dust in _dust) { dust.Restart(); dust.Emitting = true; } }
}
