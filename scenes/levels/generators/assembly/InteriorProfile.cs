using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>How a room's interior pieces are arranged.</summary>
public enum InteriorArrangement
{
	/// <summary>Each piece goes where there is most room: working rooms, caverns, ruins and irregular rooms.</summary>
	Spacious,
	/// <summary>Pieces are mirrored about the room's own symmetry axes (or stand centered on one): halls, chapels,
	/// libraries. A footprint without symmetry, such as an L, falls back to spacious.</summary>
	Symmetric,
}

/// <summary>
/// A room type's interior: what furnishes the floor its steps leave open, furnished the way real rooms are. Most things
/// stand close to the walls, facing into the room (<see cref="Content"/>); only a few <see cref="Centerpieces"/> (a
/// dining table, a sarcophagus, a statue) take the middle, where there is most room, keeping a <see cref="Lane"/> around
/// them. The pass works on the widest clearing while one is wider than <see cref="Clearing"/>, and never cuts large
/// bodies off. A room type without one keeps its open floor (arenas, yards, passages).
/// </summary>
[Tool, GlobalClass]
public partial class InteriorProfile : Resource
{
	[Export] public InteriorArrangement Arrangement { get; set; }
	/// <summary>The pass keeps furnishing while a floor point lies farther than this from any wall, piece or feature, and
	/// something still fits; by the walls that rarely closes a large room's middle, which stays its walkway.</summary>
	[Export(PropertyHint.Range, "1.5,8,0.25,suffix:m")] public float Clearing { get; set; } = 3f;
	/// <summary>Weighted pieces that stand close to the walls, facing into the room: cabinets, crates, statues, braziers.</summary>
	[Export] public Placeable[] Content { get; set; } = [];
	/// <summary>Weighted pieces that may stand in the open, where there is most room: tables, sarcophagi, statues.</summary>
	[Export] public Placeable[] Centerpieces { get; set; } = [];
	/// <summary>Most centerpieces one room takes (a mirrored set counts once); the rest of its interior stays by the walls.</summary>
	[Export(PropertyHint.Range, "0,8")] public int CenterpieceCount { get; set; } = 1;
	/// <summary>Space a centerpiece keeps to walls, other pieces and features, so large bodies walk around it.</summary>
	[Export(PropertyHint.Range, "1,4,0.1,suffix:m")] public float Lane { get; set; } = 2f;
	/// <summary>Clearings the pass tries before it stops.</summary>
	[Export(PropertyHint.Range, "1,64")] public int Attempts { get; set; } = 48;

	public string[] Validate()
	{
		var errors = new List<string>();
		string name = ResourcePath.GetFile().GetBaseName();
		if (Content.Length + Centerpieces.Length == 0 || Content.Concat(Centerpieces).Any(entry => entry == null))
			errors.Add($"Interior {name}: assign content or centerpieces.");
		if (!float.IsFinite(Clearing) || Clearing <= 0) errors.Add($"Interior {name}: the clearing must be positive.");
		if (!float.IsFinite(Lane) || Lane <= 0) errors.Add($"Interior {name}: the lane must be positive.");
		foreach (var entry in Content.Where(entry => entry != null))
		{
			if (AnchorOf(entry) is { Mount: not PropMount.Floor }) errors.Add($"Interior {name}: {entry.Id} does not stand on the floor; a step hangs it.");
			errors.AddRange(entry.Validate());
		}
		foreach (var entry in Centerpieces.Where(entry => entry != null))
		{
			if (AnchorOf(entry) is { } anchor && (anchor.BackToWall || anchor.Mount != PropMount.Floor))
				errors.Add($"Interior {name}: centerpiece {entry.Id} belongs against a wall, not in the open.");
			errors.AddRange(entry.Validate());
		}
		return errors.ToArray();
	}

	private static Prop AnchorOf(Placeable entry) => entry switch
	{
		Prop prop => prop,
		PropGroup group => group.Anchor.FirstOrDefault() is { } first ? AnchorOf(first) : null,
		_ => null,
	};
}
