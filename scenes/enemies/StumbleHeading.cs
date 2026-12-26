using Godot;

/// <summary>The wandering heading of a confused monster: it drifts toward a new random direction every moment.</summary>
public sealed class StumbleHeading
{
	private const float RetargetSeconds = .7f;
	private const float MaxTurn = Mathf.Pi * .75f;
	private const float TurnRate = Mathf.Pi * 4 / 3;

	private readonly RandomNumberGenerator _random = new();
	private Vector3? _heading;
	private float _turn;
	private double _untilRetarget;

	public void ConfigureRandom(ulong seed) => _random.Seed = seed;

	/// <summary>Forgets the heading, so the next confusion starts from where the body faces then.</summary>
	public void Reset()
	{
		_heading = null;
		_untilRetarget = 0;
	}

	public Vector3 Advance(Vector3 facing, double delta)
	{
		_heading ??= facing.TryNormalizeHorizontal(out var flat) ? flat : Vector3.Forward;
		_untilRetarget -= delta;
		if (_untilRetarget <= 0)
		{
			_turn = _random.RandfRange(-MaxTurn, MaxTurn);
			_untilRetarget = RetargetSeconds;
		}
		float step = Mathf.MoveToward(0, _turn, TurnRate * (float)delta);
		_turn -= step;
		_heading = _heading.Value.Rotated(Vector3.Up, step);
		return _heading.Value;
	}

	/// <summary>Heads another way, off the obstacle ahead.</summary>
	public void TurnAway()
	{
		_heading = _heading?.Rotated(Vector3.Up, _random.RandfRange(Mathf.Pi * .5f, Mathf.Pi * 1.5f));
		_turn = 0;
		_untilRetarget = RetargetSeconds;
	}
}