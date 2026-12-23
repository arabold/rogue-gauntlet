using Godot;

/// <summary>Stones a blow through the ground flings up: they tumble, land and rest on the floor before they are gone.</summary>
public static class FlungStones
{
	/// <summary>How the stones fly off a ring; <paramref name="power"/> (0 to 1) throws them higher and larger.</summary>
	public static ParticleProcessMaterial Flight(float power)
	{
		var shrink = new Curve();
		shrink.AddPoint(new Vector2(0, 1)); shrink.AddPoint(new Vector2(.72f, 1)); shrink.AddPoint(new Vector2(1, 0));
		var shades = new Gradient { Offsets = [0, 1], Colors = [new Color(.62f, .6f, .58f), new Color(1.1f, 1.05f, 1)] };
		return new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Ring, EmissionRingAxis = Vector3.Up,
			EmissionRingHeight = .05f, Direction = Vector3.Up, Spread = 26, InitialVelocityMin = 3.2f, InitialVelocityMax = 5f + 2.2f * power,
			RadialVelocityMin = .6f, RadialVelocityMax = 2.1f, Gravity = new Vector3(0, -14, 0), AngleMin = -180f, AngleMax = 180f,
			ParticleFlagRotateY = true, AngularVelocityMin = -480, AngularVelocityMax = 480,
			ScaleMin = .45f, ScaleMax = 1.25f + .85f * power, ScaleCurve = new CurveTexture { Curve = shrink },
			ColorInitialRamp = new GradientTexture1D { Gradient = shades },
			CollisionMode = ParticleProcessMaterial.CollisionModeEnum.Rigid, CollisionBounce = .25f, CollisionFriction = .7f, CollisionUseScale = true };
	}

	/// <summary>Turns <paramref name="flight"/> into a strike's burst: stones break loose around it and tumble outward.</summary>
	public static ParticleProcessMaterial Burst(ParticleProcessMaterial flight, float power)
	{
		var burst = (ParticleProcessMaterial)flight.Duplicate();
		burst.EmissionRingInnerRadius = .85f;
		burst.EmissionRingRadius = 1.65f;
		burst.RadialVelocityMin = 2.8f;
		burst.RadialVelocityMax = 5.4f;
		burst.InitialVelocityMin = 4f;
		burst.InitialVelocityMax = 5.4f + power * 1.8f;
		burst.ScaleMax = 1.3f + .55f * power;
		return burst;
	}

	/// <summary>An idle one-shot emitter that lets its stones go over <paramref name="releaseDuration"/>, all at once at 0.</summary>
	public static GpuParticles3D Emitter(ParticleProcessMaterial process, Mesh stone, int amount, float lifetime, float releaseDuration, float reach) =>
		new() { Amount = amount, Lifetime = lifetime, OneShot = true, Explosiveness = Mathf.Clamp(1 - releaseDuration / lifetime, 0, 1),
			ProcessMaterial = process, DrawPass1 = stone, Position = Vector3.Up * .28f, Emitting = false,
			VisibilityAabb = new Aabb(new Vector3(-reach, -1, -reach), new Vector3(reach * 2, 4, reach * 2)) };

	/// <summary>The floor the stones land on; a little above the plane, where the tiles' tops are.</summary>
	public static GpuParticlesCollisionBox3D Floor(float reach) =>
		new() { Size = new Vector3(reach * 2, .2f, reach * 2), Position = new Vector3(0, -.05f, 0) };
}
