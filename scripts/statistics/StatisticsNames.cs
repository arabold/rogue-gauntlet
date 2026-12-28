using System;
using System.Collections.Generic;
using Godot;

/// <summary>
/// Turns the stable IDs in <see cref="RunStatistics"/> into the names a player knows. It loads the definitions it names,
/// so look up a whole screen inside one <see cref="ResourceCacheGuard.LoadProtected{T}"/>. Content removed since falls
/// back to a readable form of its ID.
/// </summary>
public static class StatisticsNames
{
	private const string CurseDirectory = "res://scenes/items/curse_profiles";
	private const string EnemyDirectory = "res://scenes/enemies", DefinitionSuffix = "_definition.tres", VariantSuffix = "_summoned";

	/// <summary>A trap's scene file is named for its mechanism; these are the names for what the hero met.</summary>
	private static readonly Dictionary<string, string> Traps = new()
	{
		["pressure_plate_spikes"] = "Spike Trap",
		["pendulum_blade"] = "Swinging Blade",
		["wall_spout_slit"] = "Dart Trap",
		["wall_launcher_dart"] = "Dart Trap",
		["wall_spout_gargoyle"] = "Gargoyle Trap",
		["wall_launcher_gargoyle"] = "Gargoyle Trap",
	};

	/// <summary>Definition paths by monster ID, each named <c>ID_definition.tres</c>, so finding one loads no other.</summary>
	private static Dictionary<string, string> _definitions;

	/// <summary>The definition of the monster with <paramref name="id"/>; null when there is none.</summary>
	public static MonsterDefinition Monster(string id)
	{
		_definitions ??= FindDefinitions();
		return _definitions.TryGetValue(id, out string path) ? ResourceLoader.Load<MonsterDefinition>(path) : null;
	}

	/// <summary>
	/// The monster a player takes <paramref name="id"/> for: a summoned variant counts as the monster it is a form of. Only
	/// a variant's definition is loaded, since a long run meets most of the bestiary and loading that would stall the screen.
	/// </summary>
	public static string MainForm(string id) => id.EndsWith(VariantSuffix, StringComparison.Ordinal) ? Monster(id)?.BestiaryId ?? id : id;

	/// <summary>The name of the monster with <paramref name="id"/>, which a summoned variant shares; a nest goes by its scene.</summary>
	public static string OfMonster(string id) => Monster(id)?.DisplayName ?? Readable(id);

	/// <summary>What the hero took damage from or was killed by, such as "Plague Rat", "Spike Trap" or "Volatility".</summary>
	public static string OfSource(DamageCause cause, string id) => cause switch
	{
		DamageCause.Monster => OfMonster(id),
		DamageCause.Trap => Traps.GetValueOrDefault(id.GetFile().GetBaseName()) ?? Readable(id),
		DamageCause.Curse => OfCurse(id),
		_ => OfDefinition(id),
	};

	/// <summary>The name of the curse with <paramref name="id"/>, whose profile is named for it.</summary>
	private static string OfCurse(string id)
	{
		string path = $"{CurseDirectory}/{id}.tres";
		return ResourceLoader.Exists(path) ? ResourceLoader.Load<CurseProfile>(path).DisplayName : Readable(id);
	}

	/// <summary>The name of the item, spell or class move defined at <paramref name="path"/>.</summary>
	public static string OfDefinition(string path)
	{
		if (path == FloorStatistics.Unarmed) return "Bare Hands";
		Resource definition = path.StartsWith("res://", StringComparison.Ordinal) && ResourceLoader.Exists(path) ? ResourceLoader.Load(path) : null;
		return definition switch
		{
			Item item => item.Name,
			SpellDefinition spell => spell.DisplayName,
			_ => Readable(path),
		};
	}

	/// <summary><paramref name="id"/> as words: "bone_nest.tscn" reads "Bone Nest".</summary>
	private static string Readable(string id) => id.GetFile().GetBaseName().Capitalize();

	private static Dictionary<string, string> FindDefinitions()
	{
		var found = new Dictionary<string, string>();
		foreach (string folder in ResourceLoader.ListDirectory(EnemyDirectory))
		{
			if (!folder.EndsWith('/')) continue;
			foreach (string file in ResourceLoader.ListDirectory($"{EnemyDirectory}/{folder}"))
				if (file.EndsWith(DefinitionSuffix, StringComparison.Ordinal))
					found[file[..^DefinitionSuffix.Length]] = $"{EnemyDirectory}/{folder}{file}";
		}
		return found;
	}
}
