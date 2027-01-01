using Godot;

/// <summary>
/// One piece of something that broke: it flies, tumbles, bounces once or twice, lies still and sinks into the floor.
/// Cosmetic; the burst that throws it steps it and shows it at its <see cref="Pose"/>.
/// </summary>
public sealed class TumblingPiece
{
	private const float Gravity = 17f, SinkSeconds = 1.6f;

	/// <summary>Where it is, in the space of the burst.</summary>
	public required Transform3D Pose { get; set; }
	public required Vector3 Velocity { get; set; }
	/// <summary>How far the piece's middle stays off the floor.</summary>
	public required float Radius { get; init; }
	public required float Spin { get; set; }
	public Vector3 Axis { get; } = RandomAxis();

	/// <summary>Its own size, for a piece that comes to rest on its flattest side; zero for one that stays as it fell.</summary>
	public Vector3 Extent { get; init; }
	private Quaternion? _flat;
	private bool _still;

	/// <summary>How long a piece takes to lie still for <paramref name="rest"/> seconds and be gone.</summary>
	public static float Life(float rest) => rest + SinkSeconds;

	/// <summary>Moves it on by <paramref name="step"/> seconds, over a floor at <paramref name="floor"/>. False while it lies still.</summary>
	public bool Step(float step, float age, float rest, float floor)
	{
		if (_still && age <= rest) return false;
		var (basis, position) = (Pose.Basis, Pose.Origin);
		float ground = floor + Radius;
		if (age > rest) ground -= Radius * 3 * Mathf.SmoothStep(0, 1, (age - rest) / SinkSeconds);
		Velocity += Vector3.Down * Gravity * step;
		position += Velocity * step;
		if (position.Y <= ground)
		{
			position.Y = ground;
			Velocity = Velocity.Y < -2 && age < rest ? new Vector3(Velocity.X * .55f, -Velocity.Y * .28f, Velocity.Z * .55f) : Vector3.Zero;
			Spin *= Velocity == Vector3.Zero ? 0 : .5f;
		}
		if (Velocity != Vector3.Zero || Extent == Vector3.Zero)
		{
			Pose = new Transform3D(new Basis(Axis, Spin * step) * basis, position);
			_still = Velocity == Vector3.Zero;
			return true;
		}
		// It tips over onto its flattest side rather than standing on an edge.
		var size = basis.Scale;
		var turned = basis.Orthonormalized();
		_flat ??= Flat(turned);
		_still = turned.GetRotationQuaternion().AngleTo(_flat.Value) < .01f;
		Pose = new Transform3D(new Basis(turned.GetRotationQuaternion().Slerp(_flat.Value, 1 - Mathf.Exp(-step * 14))).Scaled(size), position);
		return true;
	}

	private Quaternion Flat(Basis turned)
	{
		var side = turned[(int)Extent.MinAxisIndex()];
		var up = side.Y < 0 ? Vector3.Down : Vector3.Up;
		return side.Cross(up).LengthSquared() < .0001f ? turned.GetRotationQuaternion()
			: new Quaternion(side, up) * turned.GetRotationQuaternion();
	}

	public static float Spread(float extent) => (float)GD.RandRange(-extent, extent);
	/// <summary>A unit vector pointing anywhere, every way as likely.</summary>
	public static Vector3 RandomDirection()
	{
		float y = Spread(1), turn = GD.Randf() * Mathf.Tau, across = Mathf.Sqrt(1 - y * y);
		return new Vector3(Mathf.Cos(turn) * across, y, Mathf.Sin(turn) * across);
	}
	public static Vector3 RandomAxis() => new Vector3(Spread(1), Spread(1), Spread(1) + 1.01f).Normalized();
}
