using Godot;

/// <summary>Small vector helpers shared by placement and navigation.</summary>
public static class VectorExtensions
{
	/// <summary>Turns in degrees a search along a heading tries, straight on first, then ever further aside.</summary>
	public static readonly float[] ClosestTurns = [0f, 45f, -45f, 90f, -90f, 135f, -135f, 180f];

	/// <summary>Normalize a finite, nonzero direction on the horizontal plane.</summary>
	public static bool TryNormalizeHorizontal(this Vector3 direction, out Vector3 normalized)
	{
		normalized = Vector3.Zero;
		if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) || !float.IsFinite(direction.Z)) return false;
		direction.Y = 0;
		float lengthSquared = direction.LengthSquared();
		if (!float.IsFinite(lengthSquared) || lengthSquared < 0.0001f) return false;
		normalized = direction / Mathf.Sqrt(lengthSquared);
		return true;
	}

	/// <summary>The point on the ground plane as floor grids index it: X stays X, Z becomes Y.</summary>
	public static Vector2 Xz(this Vector3 point) => new(point.X, point.Z);

	/// <summary>The vector with its vertical part dropped.</summary>
	public static Vector3 Horizontal(this Vector3 vector) => new(vector.X, 0, vector.Z);

	/// <summary>Distance on the ground plane, ignoring height.</summary>
	public static float HorizontalDistanceTo(this Vector3 from, Vector3 to) =>
		new Vector2(from.X, from.Z).DistanceTo(new Vector2(to.X, to.Z));

	/// <summary>Angle in degrees between two directions on the ground plane; 0 when either has no horizontal extent.</summary>
	public static float HorizontalAngleTo(this Vector3 from, Vector3 to)
	{
		var a = new Vector2(from.X, from.Z);
		var b = new Vector2(to.X, to.Z);
		if (a.LengthSquared() < 0.0001f || b.LengthSquared() < 0.0001f) return 0;
		return Mathf.RadToDeg(Mathf.Abs(a.AngleTo(b)));
	}
}