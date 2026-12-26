using Godot;
using System;
using System.Collections.Generic;

/// <summary>Captures a conservative radial visibility boundary for one visual-only area cast.</summary>
public sealed class AreaVisibility
{
	public const int DefaultSamples = 1024;
	public const int SmallPatchSamples = 128;
	private const float Padding = .12f;
	private readonly int _samples;
	private readonly float[] _distances;
	private readonly List<(Vector3 Foot, Vector3 Normal)> _walls = [];
	public Vector3 Origin { get; }
	public float Extent { get; }
	/// <summary>The collision layers that bound the area (<see cref="WorldSight.Blockers"/> unless the cast says otherwise).</summary>
	public uint Cover { get; }
	public ImageTexture Texture { get; }
	/// <summary>Where the boundary meets a wall's face, at the origin's height, with the face's outward normal.</summary>
	public IReadOnlyList<(Vector3 Foot, Vector3 Normal)> Walls => _walls;

	private AreaVisibility(World3D world, Vector3 origin, float extent, int samples, uint cover)
	{
		Origin = origin;
		Extent = extent;
		Cover = cover;
		_samples = samples;
		_distances = new float[_samples];
		var image = Image.CreateEmpty(_samples, 1, false, Image.Format.Rf);
		Vector3 start = origin + Vector3.Up;
		using var ray = PhysicsRayQueryParameters3D.Create(start, start, cover);
		using var hit = new PhysicsIntersectRayResult3D();
		for (int i = 0; i < _samples; i++)
		{
			float angle = Mathf.Tau * i / _samples;
			Vector3 direction = new(Mathf.Cos(angle), 0, Mathf.Sin(angle));
			ray.To = start + direction * extent;
			_distances[i] = extent;
			if (world.DirectSpaceState.IntersectRayInto(ray, hit))
			{
				Vector3 position = hit.Position, normal = hit.Normal;
				_distances[i] = Mathf.Max(0, start.DistanceTo(position) - Padding);
				// An upright face of the structure (not a prop) is a wall.
				if (WorldSight.IsWall(hit.ColliderRid, normal))
					_walls.Add((position with { Y = origin.Y }, normal));
			}
			image.SetPixel(i, 0, new Color(_distances[i] / extent, 0, 0));
		}
		Texture = ImageTexture.CreateFromImage(image);
	}

	/// <summary>Captures blockers at cast time. The resulting mask is owned by the effect instance.</summary>
	public static AreaVisibility Capture(World3D world, Vector3 origin, float extent, int samples = DefaultSamples,
		uint cover = WorldSight.Blockers)
	{
		ArgumentNullException.ThrowIfNull(world);
		if (extent <= 0) throw new ArgumentOutOfRangeException(nameof(extent));
		return new AreaVisibility(world, origin, extent, Mathf.Clamp(samples, 16, DefaultSamples), cover);
	}

	/// <summary>Tests a world point against the same conservative samples used by the shaders.</summary>
	public bool Contains(Vector3 point)
	{
		Vector3 offset = point - Origin;
		float angle = Mathf.PosMod(Mathf.Atan2(offset.Z, offset.X), Mathf.Tau);
		int index = Mathf.FloorToInt(angle / Mathf.Tau * _samples) % _samples;
		float limit = Mathf.Min(_distances[index], Mathf.Min(_distances[(index + _samples - 1) % _samples], _distances[(index + 1) % _samples]));
		return new Vector2(offset.X, offset.Z).Length() <= limit;
	}

	/// <summary>Tests the nearest point on a horizontal circular body footprint toward <see cref="Origin"/>.</summary>
	public bool ContainsFootprint(Vector3 center, float bodyRadius)
	{
		Vector3 flat = (center - Origin) with { Y = 0 };
		float distance = flat.Length();
		if (distance <= bodyRadius) return true;
		Vector3 nearest = Origin + flat * ((distance - bodyRadius) / distance);
		return Contains(nearest);
	}

	/// <summary>Binds the boundary to an instance-local compatible shader material.</summary>
	public void Apply(ShaderMaterial material)
	{
		material.SetShaderParameter("area_clip_enabled", true);
		material.SetShaderParameter("area_visibility", Texture);
		material.SetShaderParameter("area_origin", new Vector2(Origin.X, Origin.Z));
		material.SetShaderParameter("area_extent", Extent);
	}
}