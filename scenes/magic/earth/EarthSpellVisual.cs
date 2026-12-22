using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>Tremor’s expanding ridge and the Warden’s falling boulders share dust and wave rendering.</summary>
public partial class EarthSpellVisual : Node3D, IAreaSpellVisual, IFallingStrikeVisual
{
	public enum EarthKind { Rockfall, Tremor }
	[Export] public EarthKind Kind { get; set; }
	[Export] public VisualEffectTimeline Timeline { get; set; }
	[Export] public FallingBodyMotion Fall { get; set; }
	public float StartDelay { get => Timeline.StartDelay; set => Timeline.StartDelay = value; }
	public bool Cosmetic { get; set; }
	/// <summary>Seeds the procedural shape of Rockfall's boulder and impact fragments; spawners vary it so a shower's rocks differ.</summary>
	[Export] public ulong ShapeSeed { get; set; }
	[Export] public Shader WaveShader { get; set; }
	/// <summary>Tremor's seismic wave carries its damage.</summary>
	public AreaFront Front => Kind == EarthKind.Tremor ? Timeline.Front : AreaFront.Instant;
	[Export] public Material StoneMaterial { get; set; }
	/// <summary>Visual-only broken ground at the landing site. It has no lingering spell contacts.</summary>
	[Export] public PackedScene CraterScene { get; set; }
	[Export] public float CraterRadius { get; set; } = 2.2f;
	[Export] public PackedScene ImpactDust { get; set; }
	/// <summary>The area's dust puffs, a soft cloud (<c>earth_dust_cloud.tres</c>) copied per cast so its visibility stays its own.</summary>
	[Export] public ShaderMaterial AreaDustMaterial { get; set; }
	/// <summary>Tremor shakes this <see cref="WallDust"/> down the walls its wave reaches; unassigned, the walls stay still.</summary>
	[Export] public PackedScene WallDustBurst { get; set; }
	/// <summary>Tremor's rolling ridge of heaved stone at its wave front (<c>tremor_lip.gdshader</c>).</summary>
	[Export] public Shader LipShader { get; set; }
	/// <summary>Lit, wall-clipped broken stone for the gravel Tremor's front flings (<c>rubble.gdshader</c>).</summary>
	[Export] public Shader RubbleShader { get; set; }
	/// <summary>Drives Tremor’s dust ring (<c>tremor_dust_bank.gdshader</c>).</summary>
	[Export] public Shader DustBankShader { get; set; }
	/// <summary>Bursts along one wall stand at least this far apart, each covering its own stretch.</summary>
	private const float WallDustSpacing = 2.2f;
	private static readonly StringName ProgressKey = "progress";
	private static readonly StringName WaveFrontKey = "wave_front";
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
	private MeshInstance3D _boulder;
	private Node3D _fragments;
	private ShaderMaterial _waveMaterial;
	private ShaderMaterial _areaDustMaterial;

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
	public AreaVisibility Visibility { get; private set; }
	public float PreviewRadius => _areaRadius > 0 ? _areaRadius : (Kind == EarthKind.Tremor ? 3.5f : 3f) + (_level - 1) * 1.5f;

	/// <summary>Sets the presentation tier before the scene enters the tree.</summary>
	public void ConfigureLevel(int level) => _level = Mathf.Clamp(level, 1, SpellLevels.Max);
	/// <summary>Configure an earth area effect to the combat definition's radius before entering the tree.</summary>
	public bool ConfigureArea(int level, float radius)
	{
		if (Kind != EarthKind.Tremor || Timeline == null || Timeline.Sustained || !float.IsFinite(Timeline.Duration) || Timeline.Duration <= 0
			|| WaveShader == null || Timeline.WaveFront == null || AreaDustMaterial == null
			|| !float.IsFinite(radius) || radius <= 0) return false;
		ConfigureLevel(level); _areaRadius = radius; return true;
	}
	public void SetAreaVisibility(AreaVisibility visibility) => SetVisibility(visibility);
	/// <summary>Rockfall's boulder falls; the other earth visuals do not.</summary>
	public bool CanFall => Kind == EarthKind.Rockfall && Fall?.Body != null && Timeline != null;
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
		if (StartDelay > 0) Visible = false;
		if (AreaDustMaterial != null)
		{
			_areaDustMaterial = (ShaderMaterial)AreaDustMaterial.Duplicate();
			_areaDustMaterial.SetShaderParameter("brightness", .76f);
			AddDustBank();
		}
		if (Kind == EarthKind.Rockfall)
		{
			_boulder = new MeshInstance3D { Mesh = FacetedRockMesh.Create(new Vector3(1.09f, 1.12f, 1f), ShapeSeed, StoneMaterial, 3) };
			Fall.Body.AddChild(_boulder);
			Fall.Impact += OnRockImpact;
			AddWave(CraterRadius); AddFragments();
		}
		else if (Kind == EarthKind.Tremor)
		{
			AddWave(PreviewRadius);
			_waveMaterial?.SetShaderParameter("power", TremorPower);
			AddLip(); AddGravel();
		}
		Pose(0, 0);
	}

	/// <summary>Applies the captured obstacle boundary to area surfaces, rocks and dust.</summary>
	public void SetVisibility(AreaVisibility visibility)
	{
		Visibility = visibility;
		foreach (var material in new[] { _waveMaterial, _lipMaterial, _rubbleMaterial })
			if (material != null) visibility.Apply(material);
		// Airborne dust keeps drifting beyond the damage boundary as it dissipates.
		if (_areaDustMaterial != null)
			AreaVisibility.Capture(GetWorld3D(), visibility.Origin, PreviewRadius + 3, AreaVisibility.SmallPatchSamples).Apply(_areaDustMaterial);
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

	private void AddWave(float radius)
	{
		if (WaveShader == null) return;
		_waveMaterial = new ShaderMaterial { Shader = WaveShader };
		_wave = new MeshInstance3D { Mesh = new PlaneMesh { Size = Vector2.One * radius * 2 }, MaterialOverride = _waveMaterial, Position = Vector3.Up * .06f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = Kind != EarthKind.Rockfall };
		AddChild(_wave);
	}
	private void AddFragments()
	{
		_fragments = new Node3D { Name = "Fragments" };
		AddChild(_fragments);
		var shapes = new Mesh[3];
		for (int i = 0; i < shapes.Length; i++) shapes[i] = FacetedRockMesh.Create(new Vector3(.55f, .45f, .5f), ShapeSeed + (ulong)i + 1, StoneMaterial);
		for (int i = 0; i < 13; i++)
			_fragments.AddChild(new MeshInstance3D { Mesh = shapes[i % shapes.Length] });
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

	/// <summary>One continuous ring of rolling dust, released at the slam or when a rock lands.</summary>
	private void AddDustBank()
	{
		if (DustBankShader == null) return;
		int amount = 90 + _level * 16;
		_bankMaterial = new ShaderMaterial { Shader = DustBankShader };
		_bankMaterial.SetShaderParameter("count", amount);
		float reach = PreviewRadius + 3;
		var bank = new GpuParticles3D { Amount = amount, Lifetime = Timeline.Duration - .1f, OneShot = true, Explosiveness = 1, LocalCoords = true,
			ProcessMaterial = _bankMaterial, DrawPass1 = new QuadMesh { Size = Vector2.One, Material = _areaDustMaterial }, Emitting = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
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
		if (Kind == EarthKind.Rockfall) PoseRock(time);
		float waveProgress = Kind == EarthKind.Rockfall ? Mathf.Clamp((time - Fall.FlightTime) / .48f, 0, 1) : progress;
		_waveMaterial?.SetShaderParameter(ProgressKey, waveProgress);
		_waveMaterial?.SetShaderParameter(WaveFrontKey, Timeline.WaveFront?.At(waveProgress) ?? 0);
		_waveMaterial?.SetShaderParameter(EffectFadeKey, Kind == EarthKind.Tremor ? Timeline.Opacity : 1f);
		if (Kind == EarthKind.Tremor) PoseFront(time, progress);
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
			float drift = Mathf.Clamp((time - travel * .7f) / (BankDrift + travel * .3f), 0, 1);
			float swell = Mathf.Clamp(time / (travel + BankDrift), 0, 1);
			float lag = Mathf.Min(front * .19f, 1.1f + .85f * TremorPower);
			_bankMaterial.SetShaderParameter(BankRadiusKey, front - lag + drift * (lag + 1.65f));
			_bankMaterial.SetShaderParameter(ThicknessKey, (.37f + .78f * swell) * (1f + .55f * TremorPower));
			_bankMaterial.SetShaderParameter(PuffSizeKey, (1.42f + 1.1f * swell) * (1f + .43f * TremorPower));
			float density = Mathf.SmoothStep(.03f, .2f, time) * (1 - Mathf.SmoothStep(travel, travel + BankDrift, time));
			_bankMaterial.SetShaderParameter(DensityKey, density * .62f);
		}
		if (_frontGravel != null)
		{
			_frontGravel.EmissionRingRadius = front + .2f;
			_frontGravel.EmissionRingInnerRadius = Mathf.Max(0, front - .3f);
		}
	}

	/// <summary>Loose grit trails the tumbling stone. Reuse those pieces for the outward spray at impact.</summary>
	private void PoseRock(float time)
	{
		float age = Mathf.Max(0, time - Fall.FlightTime);
		if (age >= 2.2f) { _fragments.Visible = false; return; }
		if (!_landed) _boulder.Rotation = new Vector3(time * 2.4f, 0, time * 1.2f);
		int count = _fragments.GetChildCount();
		for (int i = 0; i < count; i++)
		{
			var piece = _fragments.GetChild<Node3D>(i);
			float angle = Mathf.Tau * i / count + Mathf.DegToRad(ShapeSeed % 360);
			Vector3 outward = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			if (_landed)
			{
				// Five heavy shards tumble a short distance. Chips travel further and settle sooner.
				bool heavy = i % 3 == 0;
				float size = heavy ? .82f + .105f * (i % 5) : .22f + .07f * (i % 4);
				float flight = (heavy ? .38f : .52f) + .043f * (i % 4);
				float t = age / flight;
				float roll = Mathf.Min(t / 1.6f, 1);
				float arc = t < 1 ? t * (1 - t) : Mathf.Max(0, (t - 1) * (1.34f - t));
				float travel = (heavy ? .75f : 1.45f) + .18f * (i % 5);
				float sink = Mathf.SmoothStep(heavy ? 1.3f : .8f, 2.15f, age);
				float height = size * (.33f - sink) + 10 * flight * flight * arc;
				piece.Position = outward * (.32f + travel * roll * (2 - roll)) + Vector3.Up * height;
				piece.Scale = Vector3.One * size;
				piece.Rotation = new Vector3(roll * (3 + i % 4), angle, roll * 4);
			}
			else
			{
				float lag = (i * 7 % count) / (float)count;
				piece.Position = Fall.Body.Position + outward * (.55f + .4f * lag) + Vector3.Up * (.35f + lag * time * 4);
				piece.Scale = Vector3.One * (.22f - .15f * lag);
				piece.Rotation = new Vector3(time * 6, angle, time * 5);
			}
		}
	}

	private void OnRockImpact()
	{
		_landed = true;
		PoseRock(Fall.FlightTime);
		if (_wave != null) _wave.Visible = true;
		if (Cosmetic) return;
		var visibility = AreaVisibility.Capture(GetWorld3D(), GlobalPosition, CraterRadius, AreaVisibility.SmallPatchSamples);
		SetVisibility(visibility);
		ScenePool.SpawnAt<GroundDustRing>(ImpactDust, this, GlobalPosition)?.Play(CraterRadius);
		if (CraterScene == null) return;
		var crater = CraterScene.Instantiate<QuakingGroundVisual>();
		crater.Timeline.Duration = Timeline.Duration - Fall.FlightTime;
		if (!crater.ConfigureArea(_level, CraterRadius)) { crater.Free(); return; }
		AddChild(crater);
		crater.SetVisibility(visibility);
	}
}