using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Previews whole floors from the production generator: any floor of any realm, built from the realm's own plans as the
/// game builds it or from any floor profile, with any seed, from a bright top-down overview. Rooms alone, and walking
/// through them, live in the room generation harness.
/// </summary>
public partial class MapGenerationHarness : Node3D
{
	private const string FloorProfilesDir = "res://scenes/levels/generators/floor_profiles";

	/// <summary>The production generator: its realms and room pool are what the harness previews.</summary>
	[Export] public MapGenerator Generator { get; set; }
	[Export] public Airflow Airflow { get; set; }
	[Export] public int SelectedRealm { get; set; }
	/// <summary>The realm's floor to build, from 1; its last floor shows the descent into the next realm.</summary>
	[Export] public int SelectedFloor { get; set; } = 1;
	/// <summary>Index into <see cref="Profiles"/>; -1 builds from the realm's own plans, a gatekeeper floor's boss plan included.</summary>
	[Export] public int SelectedProfile { get; set; } = -1;
	[Export] public Camera3D PreviewCamera { get; set; }
	[Export] public Container Controls { get; set; }
	[Export] public Label Status { get; set; }
	[Export] public uint Seed { get; set; } = 23;

	public string LastError { get; private set; } = "";
	public Realm Realm => Generator.Atlas.Realms[SelectedRealm];
	public IReadOnlyList<(FloorProfile Resource, string Path)> Profiles { get; private set; } = [];

	private OptionButton _floorPicker, _profilePicker, _realmPicker;
	private SpinBox _seedInput;
	private Button _playButton;
	private bool _syncing;
	private bool _regenerationPending;

	public override void _Ready()
	{
		if (Generator == null || PreviewCamera == null || Controls == null || Status == null
			|| Generator.Rooms == null || Generator.Atlas == null || Generator.Atlas.Realms.Length == 0 || Generator.Atlas.Realms.Any(realm => realm == null))
		{
			LastError = "Assign the map generator (with an assembled room pool and its world atlas), camera, controls and status label in the harness scene.";
			GD.PushError(LastError);
			return;
		}
		Profiles = DebugCatalog.Resources<FloorProfile>(FloorProfilesDir);
		SelectedProfile = Mathf.Clamp(SelectedProfile, -1, Profiles.Count - 1);
		SelectedRealm = Mathf.Clamp(SelectedRealm, 0, Generator.Atlas.Realms.Length - 1);
		SelectedFloor = Mathf.Clamp(SelectedFloor, 1, Realm.FloorCount);
		BuildControls();
		SetProcess(false);
		Regenerate();
	}

	private void BuildControls()
	{
		_realmPicker = Picker("Realm", SelectRealm);
		foreach (var realm in Generator.Atlas.Realms) _realmPicker.AddItem($"{realm.Id.Capitalize()} ({Generator.Atlas.FirstDepthOf(realm)}–{Generator.Atlas.LastDepthOf(realm)})");
		_floorPicker = Picker("Floor", index => SelectFloor(index + 1));
		_profilePicker = Picker("Profile", index => SelectProfile(index - 1));
		_profilePicker.AddItem("Realm's plans");
		foreach (var (_, path) in Profiles) _profilePicker.AddItem(path.GetFile().GetBaseName().Replace('_', ' ').Capitalize());

		_seedInput = new SpinBox { MinValue = 0, MaxValue = uint.MaxValue, Step = 1, CustomMinimumSize = new(180, 0) };
		_seedInput.ValueChanged += value => { if (!_syncing) { Seed = (uint)value; RequestRegeneration(); } };
		AddControlRow("Run seed", _seedInput);

		var buttons = new HBoxContainer();
		buttons.AddThemeConstantOverride("separation", 8);
		Controls.AddChild(buttons);
		AddButton(buttons, "Rebuild", RequestRegeneration);
		AddButton(buttons, "Next seed", NextSeed);
		AddButton(Controls, "World report", () => WriteWorldReport());
		_playButton = AddButton(Controls, "Play floor", PlayFloor);
		Controls.AddChild(new Label { Text = "R: next seed" });
	}

	private OptionButton Picker(string title, Action<int> select)
	{
		var picker = new OptionButton();
		picker.ItemSelected += index => { if (!_syncing) select((int)index); };
		AddControlRow(title, picker);
		return picker;
	}

	private void AddControlRow(string title, Control control)
	{
		var row = new HBoxContainer();
		row.AddChild(new Label { Text = title, CustomMinimumSize = new(80, 0) });
		control.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
		row.AddChild(control);
		Controls.AddChild(row);
	}

	private static Button AddButton(Container parent, string title, Action action)
	{
		var button = new Button { Text = title, CustomMinimumSize = new(120, 36), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
		button.Pressed += action;
		parent.AddChild(button);
		return button;
	}

	/// <summary>Where <see cref="WriteWorldReport"/> writes the report.</summary>
	public const string WorldReportPath = "user://world_report.md";

	/// <summary>
	/// Audits the generator's world (<see cref="WorldAudit"/>) and writes its report to <see cref="WorldReportPath"/>: the
	/// gaps, the dead content and what every realm floor can hold. The status line names the file and the counts.
	/// </summary>
	public WorldAudit WriteWorldReport()
	{
		var audit = WorldAudit.OfShippedContent(Generator.Atlas, Generator.Rooms, Generator.MobFactory, Generator.GetParentOrNull<Level>()?.ThreatProfile);
		using (var file = FileAccess.Open(WorldReportPath, FileAccess.ModeFlags.Write)) file.StoreString(audit.Report());
		string path = ProjectSettings.GlobalizePath(WorldReportPath);
		Status.Text = $"World report: {audit.Gaps.Count()} gaps, {audit.Findings.Count(finding => finding.Kind == WorldFindingKind.Dead)} dead · {path}";
		GD.Print($"World report written to {path}");
		return audit;
	}

	/// <summary>Previews another realm, at the same floor of it, with its rooms, corridors and floor plans.</summary>
	public void SelectRealm(int index)
	{
		SelectedRealm = Mathf.Clamp(index, 0, Generator.Atlas.Realms.Length - 1);
		SelectedFloor = Mathf.Clamp(SelectedFloor, 1, Realm.FloorCount);
		RequestRegeneration();
	}

	/// <summary>Previews another floor of the realm, from 1: its schedule, motifs and, on the last, its descent.</summary>
	public void SelectFloor(int floor)
	{
		SelectedFloor = Mathf.Clamp(floor, 1, Realm.FloorCount);
		RequestRegeneration();
	}

	/// <summary>Builds the next floors from another floor profile (its layout, map size and room count), or from the
	/// realm's own plans with -1.</summary>
	public void SelectProfile(int index)
	{
		SelectedProfile = Mathf.Clamp(index, -1, Profiles.Count - 1);
		RequestRegeneration();
	}

	public void NextSeed()
	{
		Seed = unchecked(Seed + 1);
		RequestRegeneration();
	}

	/// <summary>Coalesce UI events so a floor is rebuilt at most once per process frame.</summary>
	private void RequestRegeneration()
	{
		_regenerationPending = true;
		SetProcess(true);
	}

	public override void _Process(double delta)
	{
		if (_regenerationPending) Regenerate();
	}

	/// <summary>Launches the production gameplay scene on the currently previewed run seed, depth, and optional floor profile override.</summary>
	public void PlayFloor()
	{
		if (!string.IsNullOrEmpty(LastError) || Generator == null || GameSession.Instance == null)
		{
			return;
		}
		uint depth = Generator.Atlas.DepthOf(Realm, SelectedFloor);
		FloorProfile profile = SelectedProfile >= 0 ? Profiles[SelectedProfile].Resource : null;
		GameSession.Instance.PlayUnsavedFloor(Seed, depth, profile);
	}

	/// <summary>Generates the selected floor of the selected realm with the production pipeline and frames it.</summary>
	public void Regenerate()
	{
		_regenerationPending = false;
		SetProcess(false);
		LastError = "";
		try
		{
			uint depth = Generator.Atlas.DepthOf(Realm, SelectedFloor);
			Generator.DungeonDepth = depth;
			Generator.Profile = SelectedProfile >= 0 ? Profiles[SelectedProfile].Resource : null;
			Generator.RunSeed = Seed;
			Generator.Seed = RunState.GetLevelSeed(Seed, depth);
			Generator.GenerateMap(false);
			FrameFloor();
			string profileName = Generator.CurrentProfile?.ResourcePath.GetFile().GetBaseName() ?? "custom";
			string rare = Generator.CurrentRealmFloor?.RunRoom is { } room ? $" · run's room {room.Id.Replace('_', ' ')}" : "";
			string descent = Generator.CurrentPlace?.Below is { } below ? $" · leads down to the {below.Id}" : "";
			Status.Text = $"{Realm.Id.Capitalize()} · {profileName} · depth {Generator.DungeonDepth} · Run seed {Seed} · {Generator.Floor.Rooms.Count} rooms{rare}{descent}";
			Airflow?.Bind(Generator);
		}
		catch (InvalidOperationException error)
		{
			LastError = error.Message;
			Status.Text = $"Generation failed: {LastError}";
			GD.PushError(LastError);
		}
		SyncControls();
	}

	private void FrameFloor()
	{
		if (Generator.Map is { } map)
		{
			Rect2? explorableBounds = null;
			for (int x = 0; x < map.Width; x++)
			for (int z = 0; z < map.Height; z++)
			{
				if (!map.IsExplorable(x, z)) continue;
				Vector3 world = map.TileToWorld(x, z);
				var pos = new Vector2(world.X, world.Z);
				explorableBounds = explorableBounds is { } current ? current.Expand(pos) : new Rect2(pos, Vector2.Zero);
			}
			if (explorableBounds is { } found)
			{
				var center = found.GetCenter();
				FrameAt(new Vector3(center.X, 0, center.Y), Mathf.Max(found.Size.X, found.Size.Y) + Room.TileSize + 4);
				return;
			}
			FrameAt(Vector3.Zero, Mathf.Max(map.Width, map.Height) * Room.TileSize + 12);
		}
	}

	/// <summary>Frames <paramref name="extent"/> metres around <paramref name="center"/> beside the control panel.</summary>
	private void FrameAt(Vector3 center, float extent)
	{
		var viewport = GetViewport().GetVisibleRect().Size;
		float aspect = Mathf.Max(1, viewport.X) / Mathf.Max(1, viewport.Y);
		float panelFraction = Mathf.Clamp((Controls.GetCombinedMinimumSize().X + 56) / Mathf.Max(1, viewport.X), 0, .75f);
		float height = Mathf.Max(extent, extent / (aspect * (1 - panelFraction)));
		float targetX = center.X - height * aspect * panelFraction / 2;
		PreviewCamera.Far = Mathf.Max(PreviewCamera.Far, height * 3.5f);
		PreviewCamera.Size = height;
		PreviewCamera.Position = new(targetX, center.Y + height * 1.3f, center.Z + height * .6f);
		PreviewCamera.LookAt(new Vector3(targetX, center.Y, center.Z));
	}

	private void SyncControls()
	{
		if (_realmPicker == null) return;
		_syncing = true;
		_realmPicker.Select(SelectedRealm);
		_floorPicker.Clear();
		for (int floor = 1; floor <= Realm.FloorCount; floor++) _floorPicker.AddItem($"{floor} (depth {Generator.Atlas.DepthOf(Realm, floor)})");
		_floorPicker.Select(SelectedFloor - 1);
		_profilePicker.Select(SelectedProfile + 1);
		_seedInput.SetValueNoSignal(Seed);
		if (_playButton != null) _playButton.Disabled = !string.IsNullOrEmpty(LastError);
		_syncing = false;
	}

	public override void _UnhandledKeyInput(InputEvent input)
	{
		if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.R }) NextSeed();
	}
}