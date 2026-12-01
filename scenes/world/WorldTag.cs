using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>What a <see cref="WorldTag"/> names: a look a room is built in, a realm, a motif some floors carry, a run feature or a room's character.</summary>
public enum WorldTagKind { Look, Realm, Motif, Feature, Room }

/// <summary>
/// One word of the world's vocabulary: a look (garrison), a realm (prison), a motif (undead), later a run feature or a
/// room's character. Content refers to the tag's resource rather than spelling its name, so a mistyped tag cannot exist
/// and a rename moves every use. Two tags of the same <see cref="Kind"/> and <see cref="Id"/> are the same tag, so a tag
/// reloaded from disk or made in a test compares equal to the authored one, and the garrison look is not the Garrison
/// realm.
/// </summary>
[Tool, GlobalClass]
public partial class WorldTag : Resource, IEquatable<WorldTag>
{
	/// <summary>The tag's stable name; seeded draws keyed by a tag use it, so renaming it changes generation.</summary>
	[Export] public string Id { get; set; } = "";
	[Export] public WorldTagKind Kind { get; set; }

	/// <summary>Whether content tagged with <paramref name="tags"/> suits <paramref name="tag"/>: no tags suit every tag, and no tag (previews) takes everything.</summary>
	public static bool Allows(WorldTag[] tags, WorldTag tag) => tag == null || tags == null || tags.Length == 0 || tags.Contains(tag);

	/// <summary>
	/// Whether content naming <paramref name="motifs"/> appears on a floor carrying <paramref name="carried"/>: any one of
	/// them is enough, content naming none appears everywhere, and no floor (previews, null) takes everything. Rooms'
	/// furnishing steps, wall and floor styles and corridor walls and steps all follow it.
	/// </summary>
	public static bool Suits(WorldTag[] motifs, IReadOnlySet<WorldTag> carried) =>
		carried == null || motifs == null || motifs.Length == 0 || motifs.Any(carried.Contains);

	public bool Equals(WorldTag other) => other is not null && Kind == other.Kind && Id == other.Id;
	public override bool Equals(object obj) => obj is WorldTag other && Equals(other);
	public override int GetHashCode() => System.HashCode.Combine(Kind, Id);
	public override string ToString() => Id;

	public string[] Validate() =>
		string.IsNullOrWhiteSpace(Id) ? [$"{(string.IsNullOrEmpty(ResourcePath) ? nameof(WorldTag) : ResourcePath)}: assign the tag's ID."] : [];
}