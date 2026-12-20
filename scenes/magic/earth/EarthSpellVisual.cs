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
	/// <summary>Tremor's rolling ridge of heaved stone at its wave front (<c>tremor_lip.gdshader</c>).</summary>
	[Export] public Shader LipShader { get; set; }
	/// <summary>Lit, wall-clipped broken stone for the gravel Tremor's front flings (<c>rubble.gdshader</c>).</summary>
	[Export] public Shader RubbleShader { get; set; }
	/// <summary>Rolls Tremor's dust bank out behind its front, drawn as the area's dust puffs (<c>tremor_dust_bank.gdshader</c>).</summary>
	[Export] public Shader DustBankShader { get; set; }
	/// <summary>Bursts along one wall stand at least this far apart, each covering its own stretch.</summary>
	private const float WallDustSpacing = 2.2f;
	private static readonly StringName ProgressKey = "progress";
	private static readonly StringName WaveFrontKey = "wave_front";
	private static readonly StringName TintKey = "tint";
	private static readonly StringName EffectFadeKey = "effect_fade";
	private static readonly StringName FrontRadiusKey = "front_radius";
	private static readonly StringName HeaveKey = "heave";
	/// <summary>How long Tremor's heaved lip takes to settle back into the floor once its front stops.</summary>
	private const float LipSettle = .35f;
	/// <summary>How long Tremor's dust bank drifts on, swelling and thinning, once its front stops.</summary>
	private const float BankDrift = 1.4f;
	private static readonly StringName BankRadiusKey = "bank_radius";
	private static readonly StringName ThicknessKey = "thickness";
	private static readonly StringName PuffSizeKey = "puff_size";
	private static readonly StringName DensityKey = "density";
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
	private ShaderMaterial _lipMaterial, _rubbleMaterial, _bankMaterial;
	private ParticleProcessMaterial _frontGravel;
	/// <summary>Tremor's one-shot emitters, loosed as the visual starts.</summary>
	private readonly List<GpuParticles3D> _startEmitters = [];
	private bool _started;
	private bool _landed;
	private int _level = 1;
	private float TremorPower => (_level - 1f) / (SpellLevels.Max - 1);
	private static readonly StringName CrestKey = "crest";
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
		else if (Kind == EarthKind.Tremor)
		{
			// The wave is stone and dust: a heaved ridge rolling out over a scuffed band, a dust bank and flung gravel
			// trailing it, and a burst of dust where the staff struck. The crater it leaves is the quaking ground's.
			_areaDustMaterial?.SetShaderParameter("brightness", .76f);
			AddWave(PreviewRadius);
			_waveMaterial?.SetShaderParameter("power", TremorPower);
			AddLip(); AddDust(Vector3.Zero, .9f, 10 + _level * 2);
			AddDustBank(); AddGravel();
		}
		else if (Kind == EarthKind.Spikes)
		{
			AddRing(PreviewRadius * .48f); AddRing(PreviewRadius * .8f); AddWave(PreviewRadius); AddDust(Vector3.Zero, PreviewRadius * .65f, 60 + _level * 20);
			int count = 10 + _level * 5;
			for (int i = 0; i < count; i++)
			{
				float angle = Mathf.Tau * i / count, radius = PreviewRadius * (.4f + .45f * ((i * 7 % 11) / 10f));
				float height = 1.4f + (i % 4) * .35f;
				var position = new Vector3(Mathf.Cos(angle) * radius, -.2f, Mathf.Sin(angle) * radius);
				AddSpike(stoneMaterial, position, new Vector3(.5f, height, .5f), angle);
				if (i % 5 == 0) AddDust(position, .7f, 24);
			}
			AddCracks();
		}
		// The first frame draws before _Process, so pose the opening moment now: spikes flat, rings contracted.
		Pose(0, 0);
	}

	/// <summary>Applies the captured obstacle boundary to area surfaces, rocks and dust.</summary>
	public void SetVisibility(AreaVisibility visibility)
	{
		Visibility = visibility;
		foreach (var material in new[] { _waveMaterial, _crackMaterial, _areaStoneMaterial, _areaRingMaterial, _areaDustMaterial, _lipMaterial, _rubbleMaterial })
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
	/// <summary>Tremor's heaved stone ridge: a flat annulus its shader lays out at the front and lifts into tilted slabs.</summary>
	private void AddLip()
	{
		if (LipShader == null) return;
		const int segments = 192, rows = 4;
		var vertices = new Vector3[(segments + 1) * (rows + 1)];
		var uvs = new Vector2[vertices.Length];
		for (int i = 0; i <= segments; i++)
			for (int j = 0; j <= rows; j++)
			{
				vertices[i * (rows + 1) + j] = Vector3.Zero;
				uvs[i * (rows + 1) + j] = new Vector2(j * 2f / rows - 1, (float)i / segments);
			}
		var indices = new int[segments * rows * 6];
		int k = 0;
		for (int i = 0; i < segments; i++)
			for (int j = 0; j < rows; j++)
			{
				int a = i * (rows + 1) + j, b = a + rows + 1;
				indices[k++] = a; indices[k++] = b; indices[k++] = a + 1;
				indices[k++] = a + 1; indices[k++] = b; indices[k++] = b + 1;
			}
		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertices;
		arrays[(int)Mesh.ArrayType.TexUV] = uvs;
		arrays[(int)Mesh.ArrayType.Index] = indices;
		var mesh = new ArrayMesh();
		mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
		_lipMaterial = new ShaderMaterial { Shader = LipShader };
		_lipMaterial.SetShaderParameter("lip_height", Mathf.Lerp(.38f, .85f, TremorPower));
		_lipMaterial.SetShaderParameter("lip_width", Mathf.Lerp(.8f, 1.45f, TremorPower));
		float reach = PreviewRadius + 1;
		// The shader moves every vertex out to the front, so the mesh's own bounds would cull it.
		AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _lipMaterial, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			CustomAabb = new Aabb(new Vector3(-reach, -.2f, -reach), new Vector3(reach * 2, 1.8f, reach * 2)) });
	}

	/// <summary>
	/// The dust bank rolling behind Tremor's front: puffs all loosed at once, each kept at its place in the ring as the
	/// ring rolls outward (see <see cref="PoseFront"/>).
	/// </summary>
	private void AddDustBank()
	{
		if (DustBankShader == null) return;
		int amount = 70 + _level * 12;
		_bankMaterial = new ShaderMaterial { Shader = DustBankShader };
		_bankMaterial.SetShaderParameter("count", amount);
		float reach = PreviewRadius + 3;
		var bank = new GpuParticles3D { Amount = amount, Lifetime = Timeline.Duration - .1f, OneShot = true, Explosiveness = 1, LocalCoords = true,
			ProcessMaterial = _bankMaterial, DrawPass1 = _dustMesh, Emitting = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			VisibilityAabb = new Aabb(new Vector3(-reach, -1, -reach), new Vector3(reach * 2, 5, reach * 2)) };
		AddChild(bank); _startEmitters.Add(bank);
	}

	/// <summary>Gravel the front flings up as it passes, landing and resting on the floor before it is gone.</summary>
	private void AddGravel()
	{
		if (RubbleShader == null) return;
		_rubbleMaterial = new ShaderMaterial { Shader = RubbleShader };
		var shrink = new Curve();
		shrink.AddPoint(new Vector2(0, 1)); shrink.AddPoint(new Vector2(.72f, 1)); shrink.AddPoint(new Vector2(1, 0));
		var shades = new Gradient { Offsets = [0, 1], Colors = [new Color(.62f, .6f, .58f), new Color(1.1f, 1.05f, 1)] };
		var process = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up,
			EmissionRingHeight = .05f, Direction = Vector3.Up, Spread = 26, InitialVelocityMin = 3.2f, InitialVelocityMax = 5f + 2.2f * TremorPower,
			RadialVelocityMin = .6f, RadialVelocityMax = 2.1f, Gravity = new Vector3(0, -14, 0), AngleMin = -180f, AngleMax = 180f,
			ParticleFlagRotateY = true, AngularVelocityMin = -480, AngularVelocityMax = 480,
			ScaleMin = .45f, ScaleMax = 1.25f + .85f * TremorPower, ScaleCurve = new CurveTexture { Curve = shrink },
			ColorInitialRamp = new GradientTexture1D { Gradient = shades },
			CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionBounce = .25f, CollisionFriction = .7f, CollisionUseScale = true };
		var pebble = FacetedRockMesh.Create(new Vector3(.135f, .105f, .115f), ShapeSeed + 11, _rubbleMaterial);
		float travel = Timeline.Duration * Mathf.Clamp(Timeline.WaveFront?.TravelFraction ?? 1, .05f, 1);
		AddGravelEmitter(process, pebble, 42 + _level * 12, 1.65f, travel);
		_frontGravel = process;
		// The first stones break loose at the strike, tumbling across the crater behind the faster front.
		var burst = (ParticleProcessMaterial)process.Duplicate();
		burst.EmissionRingInnerRadius = .85f;
		burst.EmissionRingRadius = 1.65f;
		burst.RadialVelocityMin = 2.8f;
		burst.RadialVelocityMax = 5.4f;
		burst.InitialVelocityMin = 4f;
		burst.InitialVelocityMax = 5.4f + TremorPower * 1.8f;
		burst.ScaleMax = 1.3f + .55f * TremorPower;
		var chips = FacetedRockMesh.Create(new Vector3(.105f, .09f, .145f), ShapeSeed + 23, _rubbleMaterial);
		AddGravelEmitter(burst, chips, 9 + 4 * _level, 1.55f, 0);
		float reach = PreviewRadius + 2;
		// The floor the gravel lands on; a little above the plane, where the tiles' tops are.
		AddChild(new GpuParticlesCollisionBox3D { Size = new Vector3(reach * 2, .2f, reach * 2), Position = new Vector3(0, -.05f, 0) });
	}

	/// <summary>Launch all pieces immediately at the centre, or spread their release over the wave's travel.</summary>
	private void AddGravelEmitter(ParticleProcessMaterial process, Mesh draw, int amount, float lifetime, float releaseDuration)
	{
		float reach = PreviewRadius + 2;
		var emitter = new GpuParticles3D { Amount = amount, Lifetime = lifetime, OneShot = true, Explosiveness = Mathf.Clamp(1 - releaseDuration / lifetime, 0, 1),
			ProcessMaterial = process, DrawPass1 = draw, Position = Vector3.Up * .28f, Emitting = false,
			VisibilityAabb = new Aabb(new Vector3(-reach, -1, -reach), new Vector3(reach * 2, 4, reach * 2)) };
		AddChild(emitter); _startEmitters.Add(emitter);
	}

	public override void _Process(double delta)
	{
		if (!Timeline.Started) return;
		if (!_started)
		{
			_started = true; Visible = true;
			foreach (var emitter in _startEmitters) { emitter.Restart(); emitter.Emitting = true; }
		}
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
		_waveMaterial?.SetShaderParameter(EffectFadeKey, Kind == EarthKind.Tremor ? Timeline.Opacity : 1f);
		if (Kind == EarthKind.Tremor) PoseFront(time, progress);
		float crackStart = Kind == EarthKind.Rockfall ? Fall.FlightTime : .1f;
		_crackMaterial?.SetShaderParameter(ProgressKey, Mathf.Clamp((time - crackStart) / (Timeline.Duration - crackStart), 0, 1));
		float ringAlpha = .8f * (1 - Mathf.SmoothStep(.55f, 1, progress));
		if (_areaRingMaterial != null) _areaRingMaterial.SetShaderParameter(TintKey, new Color(.95f, .55f, .2f, ringAlpha));
		else _glow.AlbedoColor = new Color(1.9f, 1.1f, .4f, ringAlpha);
	}
	/// <summary>Lays Tremor's lip and its front emitters out at the front: heaved while it travels, settling once it stops.</summary>
	private void PoseFront(float time, float progress)
	{
		float reach = Timeline.WaveFront?.At(progress) ?? 0;
		float front = reach * PreviewRadius;
		float travel = Timeline.Duration * Mathf.Clamp(Timeline.WaveFront?.TravelFraction ?? 1, .05f, 1);
		// The ridge loses height as it spreads, and sinks back into the floor once the front comes to rest.
		float heave = Mathf.SmoothStep(0, .05f, time) * (1 - Mathf.SmoothStep(travel, travel + LipSettle, time)) * Mathf.Lerp(1f, .6f, reach);
		_waveMaterial?.SetShaderParameter(CrestKey, heave);
		_lipMaterial?.SetShaderParameter(FrontRadiusKey, front);
		_lipMaterial?.SetShaderParameter(HeaveKey, heave);
		if (_bankMaterial != null)
		{
			// The bank trails the lip, drifts on once the front stops, and swells as it thins away.
			float drift = Mathf.Clamp((time - travel) / BankDrift, 0, 1);
			float swell = Mathf.Clamp(time / (travel + BankDrift), 0, 1);
			float lag = Mathf.Min(front * .32f, 1.1f + .85f * TremorPower);
			_bankMaterial.SetShaderParameter(BankRadiusKey, front - lag + Mathf.Sin(drift * Mathf.Pi * .5f) * lag);
			_bankMaterial.SetShaderParameter(ThicknessKey, (.85f + 1.6f * swell) * (1f + .55f * TremorPower));
			_bankMaterial.SetShaderParameter(PuffSizeKey, (1.75f + 1.3f * swell) * (1f + .43f * TremorPower));
			float density = Mathf.SmoothStep(.03f, .2f, time) * (1 - Mathf.SmoothStep(travel, travel + BankDrift, time));
			_bankMaterial.SetShaderParameter(DensityKey, density * .74f);
		}
		if (_frontGravel != null)
		{
			_frontGravel.EmissionRingRadius = front + .2f;
			_frontGravel.EmissionRingInnerRadius = Mathf.Max(0, front - .3f);
		}
	}

	private void OnRockImpact()
	{
		_landed = true; StartDust(); _fragments.Visible = true;
		if (_wave != null) _wave.Visible = true;
	}
	private void StartDust() { foreach (var dust in _dust) { dust.Restart(); dust.Emitting = true; } }
}
