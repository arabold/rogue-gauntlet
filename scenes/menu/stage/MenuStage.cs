using Godot;
using System.Collections.Generic;

/// <summary>The title and hero picker share one set with the opening. The last shot follows the hero
/// through the gate, handing off at the threshold to the depth card or opening story.</summary>
public partial class MenuStage : Node3D, ILitWorld
{
	[Signal] public delegate void DescentFinishedEventHandler();

	[Export] public WorldLighting Lighting { get; set; }
	[Export] public CutsceneDescentGate Gate { get; set; }
	[Export] public Camera3D Camera { get; set; }
	[Export] public HeroShowcase Hero { get; set; }
	[Export] public Node3D Stand { get; set; }
	[Export] public Node3D PortraitLights { get; set; }
	[Export] public MeshInstance3D Shadow { get; set; }

	[ExportGroup("Framing")]
	[Export(PropertyHint.Range, "0.5,0.85,0.01")] public float HeroScreenX { get; set; } = 0.675f;
	[Export(PropertyHint.Range, "2,8,0.1,suffix:m")] public float ViewHeight { get; set; } = 3.54f;
	[Export(PropertyHint.Range, "0.5,4,0.05,suffix:s")] public float DescentSeconds { get; set; } = 2.1f;

	private static readonly StringName Walk = "Walking_A", Run = "Running_A";
	private CameraAttributesPractical _lens;
	private string _heroClassId;
	private Tween _pan;
	private float _picker;
	private float _elapsed;
	private float _startYaw;
	private float _doorEnergy, _rimEnergy;
	private readonly List<(Light3D Light, float Energy)> _portrait = [];
	private bool _walking, _running;
	public bool Descending { get; private set; }

	public override void _Ready()
	{
		_lens = (CameraAttributesPractical)Camera.Attributes.Duplicate();
		Camera.Attributes = _lens;
		foreach (Node child in PortraitLights.GetChildren())
		{
			if (child is Light3D light) _portrait.Add((light, light.LightEnergy));
		}
		_doorEnergy = Gate.DoorGlowLight.LightEnergy;
		_rimEnergy = Gate.RimLight.LightEnergy;
		this.SubscribeUntilExit(GetViewport(), view => view.SizeChanged += Reframe, view => view.SizeChanged -= Reframe);
		ResetStage();
	}

	/// <summary>Return to the title pose, including when a save disappeared during the approach.</summary>
	public void ResetStage()
	{
		_pan?.Kill();
		_picker = _elapsed = 0;
		Descending = false;
		SetProcess(false);
		Hero.AutoFlourish = true;
		if (_heroClassId != null) Hero.PlayIdlePose();
		Hero.Position = Stand.Position;
		Shadow.Position = Hero.Position + Vector3.Up * 0.05f;
		LightGate(0);
		Reframe();
	}

	/// <summary>The figure wears its class's starting kit, independent of the live inventory.</summary>
	public void ShowHero(CharacterClass characterClass)
	{
		if (characterClass == null || characterClass.Id == _heroClassId) return;
		_heroClassId = characterClass.Id;
		Hero.Show(characterClass, HeroShowcase.StartingGear(characterClass));
	}

	/// <summary>Orbit to show the kit from a second angle without moving the figure under the controls.</summary>
	public void FramePicker(bool open)
	{
		float target = open ? 1f : 0f;
		_pan?.Kill();
		if (Mathf.IsEqualApprox(_picker, target)) return;
		_pan = CreateTween().SetTrans(Tween.TransitionType.Sine);
		_pan.TweenMethod(Callable.From<float>(value =>
		{
			_picker = value;
			Reframe();
		}), _picker, target, 0.32);
	}

	public void BeginDescent()
	{
		_pan?.Kill();
		Hero.AutoFlourish = false;
		Hero.PlayIdlePose();
		_startYaw = Hero.RotationDegrees.Y;
		_elapsed = 0;
		_walking = _running = false;
		Descending = true;
		SetProcess(true);
	}

	/// <summary>Game time drives the turn, steps and dolly together even at low frame rates.</summary>
	public override void _Process(double delta)
	{
		_elapsed += (float)delta;
		float t = Mathf.Min(1f, _elapsed / DescentSeconds);
		if (!_walking && t >= 0.08f)
		{
			_walking = true;
			Hero.PlayClip(Walk, true);
		}
		if (!_running && t >= 0.44f)
		{
			_running = true;
			Hero.PlayClip(Run, true);
		}

		float turn = Mathf.SmoothStep(0.06f, 0.41f, t);
		float stride = Mathf.Max(0, t - 0.31f);
		float distance = 0.46f * turn + stride * Mathf.Min(1f, stride * 6f) * 2.7f + Mathf.Max(0, t - 0.46f) * 4.5f;
		Hero.Position = Stand.Position + new Vector3(-0.25f * Mathf.Sin(Mathf.Pi * turn), 0, -distance);
		Hero.RotationDegrees = new Vector3(0, Mathf.Lerp(_startYaw, -180f, turn), 0);
		Shadow.Position = Hero.Position + Vector3.Up * 0.05f;
		LightGate(Mathf.SmoothStep(0, 0.72f, t));
		Reframe();
		if (t >= 1) FinishDescent();
	}

	public void FinishDescent()
	{
		if (!Descending) return;
		Descending = false;
		SetProcess(false);
		EmitSignalDescentFinished();
	}

	private void LightGate(float approach)
	{
		Gate.DoorGlowLight.LightEnergy = Mathf.Lerp(_doorEnergy * 0.53f, _doorEnergy, approach);
		Gate.RimLight.LightEnergy = Mathf.Lerp(_rimEnergy * 0.42f, _rimEnergy, approach);
		foreach (var (light, energy) in _portrait) light.LightEnergy = energy * (1f - approach);
	}

	/// <summary>Use the visible height at the hero's plane so landscape and tablet shots keep the same framing.</summary>
	private void Reframe()
	{
		float approach = Mathf.SmoothStep(0, 0.72f, _elapsed / DescentSeconds);
		float travel = Stand.Position.Z - Hero.Position.Z;
		float yaw = Mathf.Lerp(Mathf.Lerp(15, -6, _picker), 1.9f, approach);
		float pitch = Mathf.Lerp(9 + 4 * _picker, -5.75f, approach);
		float distance = Mathf.Lerp(5.4f + 1.2f * _picker, 4.4f, approach) + travel * 0.68f;
		float height = Mathf.Lerp(ViewHeight + 0.11f * _picker, 4.57f, approach) + travel * 0.31f;
		float x = Mathf.Lerp(HeroScreenX + 0.025f * _picker, 0.49f, approach);
		float lift = Mathf.Lerp(1.27f, 1.66f, approach);
		var basis = new Basis(Vector3.Up, Mathf.DegToRad(yaw)) * new Basis(Vector3.Right, -Mathf.DegToRad(pitch));
		Vector2 size = GetViewport().GetVisibleRect().Size;
		float width = height * size.X / Mathf.Max(size.Y, 1);
		Vector3 target = Hero.Position + Vector3.Up * lift - basis.X * ((x - 0.5f) * width);
		Camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(height / (2 * distance)));
		Camera.Transform = new Transform3D(basis, target + basis.Z * distance);
		_lens.DofBlurFarDistance = distance + 1.1f;
		_lens.DofBlurNearDistance = distance - 1.6f;
		_lens.DofBlurAmount = Mathf.Lerp(0.32f, 0.048f, approach);
		if (_elapsed == 0) Hero.RotationDegrees = new Vector3(0, -27 - 13 * _picker, 0);
	}
}