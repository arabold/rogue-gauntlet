using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public enum BasinKind
{
	None,
	Lake,
	Lava,
}

/// <summary>
/// Data-driven visual and ecological recipe for an open-basin floor plan (underground lake or molten lava sea):
/// liquid shore pieces, bridge pieces, island floor material, optional water-monster habitat, open-island props and
/// optional ambience over the open liquid.
/// </summary>
[Tool]
[GlobalClass]
public partial class BasinProfile : Resource
{
	[Export] public BasinKind Kind { get; set; } = BasinKind.Lake;
	/// <summary>Optional floor material used for open-air islands and shore paths instead of the realm's corridor floor.</summary>
	[Export] public FloorMaterial IslandFloor { get; set; }
	[Export] public MeshLibrary Library { get; set; }
	/// <summary>When true, reachable basin shoreline tiles host water-habitat monsters (e.g. tentacles).</summary>
	[Export] public bool SpawnWaterMonsters { get; set; }

	[ExportGroup("Liquid Pieces")]
	[Export] public string[] Center { get; set; } = [];
	/// <summary>Probability that a deep center tile picks a secondary variant (such as a shoal/basalt outcrop) instead of <see cref="Center"/>[0].</summary>
	[Export(PropertyHint.Range, "0,1,0.02")] public float CenterVariantChance { get; set; } = 0.09f;
	[Export] public string[] Edge { get; set; } = [];
	[Export] public string[] Corner { get; set; } = [];
	[Export] public string[] InnerCorner { get; set; } = [];
	[Export] public string[] Runner { get; set; } = [];
	[Export] public string[] RunnerEnd { get; set; } = [];

	[ExportGroup("Bridge Pieces")]
	[Export] public string[] BridgeStraight { get; set; } = [];
	[Export] public string[] BridgeEnd { get; set; } = [];
	[Export] public string[] BridgeSingle { get; set; } = [];
	[Export] public string[] BridgeTurn { get; set; } = [];
	[Export] public string[] BridgeTee { get; set; } = [];
	[Export] public string[] BridgeCross { get; set; } = [];

	[ExportGroup("Island Dressing")]
	[Export] public Prop[] IslandProps { get; set; } = [];
	[Export(PropertyHint.Range, "0,0.4,0.01")] public float IslandPropDensity { get; set; } = 0.08f;

	[ExportGroup("Docks")]
	/// <summary>Props afloat beside a shore, such as a moored barge; their long side lies along it.</summary>
	[Export] public Prop[] MooredProps { get; set; } = [];
	/// <summary>Props on the shore beside a moored one, their front to the water, such as a crane, preferred in this order; no two docks share one.</summary>
	[Export] public Prop[] QuayProps { get; set; } = [];
	[Export(PropertyHint.Range, "0,4")] public int MaxDocks { get; set; } = 1;
	/// <summary>The chance of each dock up to <see cref="MaxDocks"/>, so not every floor of the plan has one.</summary>
	[Export(PropertyHint.Range, "0,1,0.05")] public float DockChance { get; set; } = .75f;

	[ExportGroup("Ambience")]
	/// <summary>The air over the whole floor, such as a lava sea's embers; unassigned, the realm's stays.</summary>
	[Export] public AtmosphereProfile Atmosphere { get; set; }
	/// <summary>Whether the liquid's heat dries the floor's stone and earth, whatever the realm's <see cref="Realm.Wetness"/>.</summary>
	[Export] public bool DriesFloor { get; set; }
	/// <summary><see cref="LavaAmbience"/> scenes at work over the open lava, such as eruptions and smoke; with none, the basin lies still.</summary>
	[Export] public PackedScene[] Ambience { get; set; } = [];

	public string[] LiquidItems(BasinPieceKind kind) => kind switch
	{
		BasinPieceKind.Center => Center,
		BasinPieceKind.Edge => Edge,
		BasinPieceKind.Corner => Corner,
		BasinPieceKind.InnerCorner => InnerCorner,
		BasinPieceKind.Runner => Runner,
		BasinPieceKind.RunnerEnd => RunnerEnd,
		_ => [],
	};

	public string[] BridgeItems(BridgePieceKind kind) => kind switch
	{
		BridgePieceKind.Straight => BridgeStraight,
		BridgePieceKind.End => BridgeEnd,
		BridgePieceKind.Single => BridgeSingle,
		BridgePieceKind.Turn => BridgeTurn,
		BridgePieceKind.Tee => BridgeTee,
		BridgePieceKind.Cross => BridgeCross,
		_ => [],
	};

	public string[] Validate()
	{
		var errors = new List<string>();
		string name = string.IsNullOrEmpty(ResourcePath) ? "BasinProfile" : ResourcePath;
		if (Kind == BasinKind.None) errors.Add($"{name}: Kind must not be None.");
		if (Library == null) errors.Add($"{name}: assign Library.");
		if (!float.IsFinite(IslandPropDensity) || IslandPropDensity < 0f || IslandPropDensity > 1f)
			errors.Add($"{name}: IslandPropDensity must be in [0, 1].");
		if (!float.IsFinite(CenterVariantChance) || CenterVariantChance < 0f || CenterVariantChance > 1f)
			errors.Add($"{name}: CenterVariantChance must be in [0, 1].");

		if (IslandFloor != null) errors.AddRange(IslandFloor.Validate());

		foreach (BasinPieceKind kind in Enum.GetValues<BasinPieceKind>())
		{
			CheckItems(name, $"Liquid.{kind}", LiquidItems(kind), errors);
		}
		foreach (BridgePieceKind kind in Enum.GetValues<BridgePieceKind>())
		{
			CheckItems(name, $"Bridge.{kind}", BridgeItems(kind), errors);
		}

		foreach (var prop in IslandProps)
		{
			if (prop == null) errors.Add($"{name}: remove empty IslandProps entries.");
			else errors.AddRange(prop.Validate());
		}

		foreach (var prop in MooredProps.Concat(QuayProps))
		{
			if (prop == null) errors.Add($"{name}: remove empty dock props.");
			else errors.AddRange(prop.Validate());
		}
		if (MooredProps.Length > 0 && MooredProps.All(prop => prop != null) && QuayProps.Any(prop => prop?.Mount != PropMount.Floor))
			errors.Add($"{name}: QuayProps stand on the floor.");

		return errors.Where(e => !string.IsNullOrEmpty(e)).ToArray();
	}

	private void CheckItems(string owner, string label, string[] items, List<string> errors)
	{
		if (items == null || items.Length == 0)
		{
			errors.Add($"{owner}: {label} needs at least one item.");
			return;
		}
		if (Library == null) return;
		foreach (string item in items)
		{
			if (string.IsNullOrWhiteSpace(item))
			{
				errors.Add($"{owner}: {label} contains an empty item name.");
				continue;
			}
			int id = Library.FindItemByName(item);
			if (id < 0) errors.Add($"{owner}: item '{item}' is not in {Library.ResourcePath}.");
			else if (Library.GetItemMesh(id) == null) errors.Add($"{owner}: item '{item}' has no mesh.");
		}
	}
}
