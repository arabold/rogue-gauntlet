using Godot;

/// <summary>
/// Tremor's quaking ground: the crater its slam leaves, a sunken disc of broken flagstones ringed by heaved slabs and
/// scattered pebbles, breathing dust while it quakes. The ground scales to the area; the debris and dust under
/// <see cref="Meters"/> keep their size and are laid out for the area's radius.
/// </summary>
public partial class QuakingGroundVisual : ScaledAreaVisual
{
	/// <summary>Holds the debris and dust in metres, undoing the root's stretch to the area.</summary>
	[Export] public Node3D Meters { get; set; }
	/// <summary>Dust breathing out of the crater while it quakes; one of the timeline's emitters.</summary>
	[Export] public GpuParticles3D Breath { get; set; }
	/// <summary>Lit, wall-clipped broken stone for the debris (<c>rubble.gdshader</c>).</summary>
	[Export] public Shader RubbleShader { get; set; }
	/// <summary>Heaved slabs on the rim per metre of radius.</summary>
	[Export(PropertyHint.Range, "0,20,0.5")] public float SlabsPerMetre { get; set; } = 5f;
	/// <summary>Pebbles strewn over the crater per metre of radius.</summary>
	[Export(PropertyHint.Range, "0,20,0.5")] public float PebblesPerMetre { get; set; } = 6f;
	/// <summary>How long the debris takes to heave up out of the floor when the staff strikes.</summary>
	[Export(PropertyHint.Range, "0.01,1,0.01,suffix:s")] public float HeaveTime { get; set; } = .16f;
	/// <summary>How far the debris sinks into the floor as the ground fades.</summary>
	[Export(PropertyHint.Range, "0,1,0.01,suffix:m")] public float SinkDepth { get; set; } = .3f;
	/// <summary>Stones the blow flings out of the crater, tumbling across the floor; 0 for ground that only quakes.</summary>
	[Export(PropertyHint.Range, "0,60,1")] public int FlungStoneCount { get; set; }
	/// <summary>Length of the largest flung stones' unscaled shape.</summary>
	[Export(PropertyHint.Range, "0.05,0.6,0.01,suffix:m")] public float FlungStoneSize { get; set; } = .2f;
	private static readonly StringName AgeKey = "age";
	private float _radius;
	private float _power;
	private Node3D _debris;
	private GpuParticles3D _flung;

	public override bool ConfigureArea(int level, float radius)
	{
		if (Meters == null || !base.ConfigureArea(level, radius)) return false;
		_radius = radius;
		_power = Mathf.Clamp((level - 1f) / (SpellLevels.Max - 1), 0f, 1f);
		Meters.Scale = new Vector3(AuthoredRadius / radius, 1, AuthoredRadius / radius);
		if (Breath?.ProcessMaterial is ParticleProcessMaterial process)
		{
			var laidOut = (ParticleProcessMaterial)process.Duplicate();
			laidOut.EmissionRingRadius = radius * .85f;
			laidOut.EmissionRingInnerRadius = radius * .2f;
			Breath.ProcessMaterial = laidOut;
		}
		return true;
	}

	/// <summary>Clips the crater at walls and lays out its debris where the area is open.</summary>
	public override void SetVisibility(AreaVisibility visibility)
	{
		base.SetVisibility(visibility);
		if (_debris == null && RubbleShader != null && _radius > 0) BuildDebris(visibility);
	}

	public override void _Process(double delta)
	{
		if (Timeline == null || !Timeline.Started) return;
		Timeline.SetShaderParameter(AgeKey, Timeline.Elapsed);
		if (_flung != null) { _flung.Restart(); _flung.Emitting = true; _flung = null; }
		if (!IsInstanceValid(_debris)) return;
		float heave = Mathf.SmoothStep(0, HeaveTime, Timeline.Elapsed);
		float sink = Timeline.Progress > Timeline.FadeOutStart ? 1 - Timeline.Opacity : 0;
		_debris.Position = Vector3.Down * SinkDepth * (1 - heave + sink);
	}

	/// <summary>Slabs heaved up on the rim, leaning outward, and pebbles strewn over the crater, seeded by where it lies.</summary>
	private void BuildDebris(AreaVisibility visibility)
	{
		var random = new RandomNumberGenerator { Seed = (uint)GD.Hash(visibility.Origin) };
		var material = new ShaderMaterial { Shader = RubbleShader };
		visibility.Apply(material);
		int slabs = Mathf.RoundToInt(SlabsPerMetre * _radius), pebbles = Mathf.RoundToInt(PebblesPerMetre * _radius);
		var instances = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
			Mesh = FacetedRockMesh.Create(new Vector3(.1f, .07f, .09f), (ulong)random.Randi(), material), InstanceCount = slabs + pebbles };
		int placed = 0;
		for (int i = 0; i < slabs + pebbles; i++)
		{
			bool slab = i < slabs;
			float angle = random.RandfRange(0, Mathf.Tau);
			float distance = _radius * (slab ? random.RandfRange(.74f, .98f) : Mathf.Sqrt(random.RandfRange(.04f, 1.05f)));
			var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			Vector3 position = outward * distance;
			if (!visibility.Contains(visibility.Origin + position)) continue;
			Vector3 size = slab
				? new Vector3(random.RandfRange(2.2f, 3.6f), random.RandfRange(.75f, 1.1f), random.RandfRange(1.8f, 2.8f))
				: Vector3.One * random.RandfRange(.5f, 1.15f);
			if (slab) size *= new Vector3(1 + .35f * _power, 1 + .9f * _power, 1 + .28f * _power);
			// A slab levered up by the quake leans away from the centre; pebbles lie as they fell.
			var basis = new Basis(Vector3.Up, random.RandfRange(0, Mathf.Tau));
			if (slab) basis = new Basis(Vector3.Up.Cross(outward).Normalized(), random.RandfRange(.15f, .5f + .28f * _power)) * basis;
			position.Y = slab ? random.RandfRange(0, .06f) : .03f;
			instances.SetInstanceTransform(placed, new Transform3D(basis.Scaled(size), position));
			float shade = random.RandfRange(.78f, 1.12f);
			instances.SetInstanceColor(placed, new Color(shade, shade, shade));
			placed++;
		}
		instances.VisibleInstanceCount = placed;
		_debris = new Node3D { Name = "Debris" };
		_debris.AddChild(new MultiMeshInstance3D { Multimesh = instances, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
		Meters.AddChild(_debris);
		if (FlungStoneCount > 0) AddFlungStones(visibility, (ulong)random.Randi());
		_debris.Position = Vector3.Down * SinkDepth;
	}

	private void AddFlungStones(AreaVisibility visibility, ulong shape)
	{
		var flight = FlungStones.Burst(FlungStones.Flight(_power), _power);
		// They break loose inside the crater, so its rim shows them leaving.
		flight.EmissionRingInnerRadius = _radius * .2f;
		flight.EmissionRingRadius = _radius * .7f;
		float reach = _radius + 4;
		// They tumble well past the crater, so only the walls out there clip them.
		var material = new ShaderMaterial { Shader = RubbleShader };
		AreaVisibility.Capture(GetWorld3D(), visibility.Origin, reach, AreaVisibility.SmallPatchSamples, visibility.Cover).Apply(material);
		var stone = FacetedRockMesh.Create(new Vector3(.75f, .62f, 1f) * FlungStoneSize, shape, material);
		_flung = FlungStones.Emitter(flight, stone, FlungStoneCount, 1.7f, 0, reach);
		Meters.AddChild(_flung);
		Meters.AddChild(FlungStones.Floor(reach));
	}
}
