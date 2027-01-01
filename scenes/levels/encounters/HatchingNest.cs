using Godot;

/// <summary>
/// A nest that hatches once, its whole brood together. Destroyed before that, the brood dies in it and pays for its deaths
/// like any other. The floor remembers the hatching and every hatchling, so those still alive are back on a later visit.
/// </summary>
public abstract partial class HatchingNest : MonsterNest
{
	[Export(PropertyHint.Range, "1,5,1")] public int BroodMin { get; set; } = 1;
	[Export(PropertyHint.Range, "1,5,1")] public int BroodMax { get; set; } = 3;

	/// <summary>Nothing more comes out of it: it hatched or was destroyed.</summary>
	public bool HasHatched { get; private set; }

	private string HatchedId => $"{SourceId}:hatched";
	private string HatchlingId(int index) => $"{SourceId}:hatchling:{index}";

	/// <summary>Makes it the nest of a pack of <paramref name="count"/> monsters, which hatches as many, one more or one fewer.</summary>
	public void Hold(PackedScene monster, int count)
	{
		MinionScene = monster;
		BroodMin = Mathf.Max(1, count - 1);
		BroodMax = count + 1;
	}

	/// <summary>Those that hatched on an earlier visit and still live are back where it stood.</summary>
	protected override void Restore()
	{
		if (HasHatched || !IsCleared(HatchedId)) return;
		Empty();
		OnRestoredEmpty();
		ReleaseHatchlings(entrance: false);
	}

	/// <summary>Bursts and lets its brood out.</summary>
	public void Hatch()
	{
		if (HasHatched || World == null || HealthComponent.IsDead) return;
		Empty();
		Level?.Run.MarkCleared(HatchedId);
		ReleaseCue?.EmitFrom(this);
		OnHatched();
		ReleaseHatchlings(entrance: true);
	}

	/// <summary>Destroyed whole.</summary>
	protected override void OnDestroyed()
	{
		if (HasHatched) return;
		Empty();
		PlayDeath();
		if (Level == null) return;
		Level.Run.MarkCleared(HatchedId);
		int brood = BroodSize();
		for (int i = 0; i < brood; i++) Level.Run.MarkCleared(HatchlingId(i));
		if (Level.ThreatProfile is { } threat)
			SignalBus.EmitXpRewarded(brood * threat.Xp(EncounterCatalog.DefinitionOf(MinionScene)));
	}

	/// <summary>Shows it bursting open for its brood.</summary>
	protected abstract void OnHatched();

	/// <summary>Shows what an earlier visit left of it.</summary>
	protected virtual void OnRestoredEmpty() { }

	protected virtual void Empty()
	{
		HasHatched = true;
		BecomeScenery();
	}

	/// <summary>How many come out of it, the same on every visit.</summary>
	public int BroodSize()
	{
		using var rng = CreateRandom(SourceId);
		return rng.RandiRange(BroodMin, BroodMax);
	}

	private void ReleaseHatchlings(bool entrance)
	{
		if (MinionScene == null) return;
		int brood = BroodSize();
		using var rng = CreateRandom($"{SourceId}:landing");
		float turn = rng.Randf() * Mathf.Tau;
		for (int i = 0; i < brood; i++)
		{
			string id = HatchlingId(i);
			if (IsCleared(id)) continue;
			var side = Vector3.Right.Rotated(Vector3.Up, turn + Mathf.Tau * i / brood);
			Spawn(id, GlobalPosition + side * (BodyRadius + (entrance ? 1f : .4f)), remembered: true, rewards: true, entrance);
		}
	}
}
