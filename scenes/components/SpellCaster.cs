using Godot;
using System.Collections.Generic;

/// <summary>Owns spells bound to equipped foci and reusable innate spell instances for one actor.</summary>
[GlobalClass]
public partial class SpellCaster : Node
{
	private sealed record BoundSpell(SpellDefinition Definition, ICombatSpell Spell);

	private readonly Dictionary<GodotObject, BoundSpell> _boundSpells = [];
	private readonly Dictionary<ulong, ICombatSpell> _innate = [];
	private readonly RandomNumberGenerator _random = new();

	[Export] public PackedScene CastFlareScene { get; set; }
	/// <summary>
	/// Height above the caster's feet of a flare without a muzzle: an item's cast, or a monster whose weapon has none. Set
	/// it per actor so the flare shows at the hands, not inside a big body or above a small one.
	/// </summary>
	[Export(PropertyHint.Range, "0,6,0.05")] public float CastFlareHeight { get; set; } = 1.15f;

	public void ConfigureRandom(ulong seed) => _random.Seed = seed;

	/// <summary>
	/// A spell was really cast, by the attack that released it, if any, and credited as given: to the caster and the spell,
	/// or to the item it came from. An instant spell's contacts have already landed by then.
	/// </summary>
	public event System.Action<AttackIdentity, DamageCredit> Released;

	public bool IsBoundTo(GodotObject focus) => focus != null && _boundSpells.ContainsKey(focus);

	/// <summary>Whether <paramref name="focus"/> is bound to its own instance of <paramref name="spell"/>.</summary>
	public bool IsBoundTo(GodotObject focus, SpellDefinition spell) =>
		focus != null && _boundSpells.TryGetValue(focus, out var bound) && ReferenceEquals(bound.Definition, spell);

	public bool TryGetSpell(GodotObject focus, out ICombatSpell spell)
	{
		if (focus != null && _boundSpells.TryGetValue(focus, out var bound))
		{
			spell = bound.Spell;
			return true;
		}
		spell = null;
		return false;
	}

	/// <summary>Binds <paramref name="focus"/> to its own instance of <paramref name="spell"/>.</summary>
	public bool Bind(SpellDefinition spell, GodotObject focus)
	{
		if (focus == null) return false;
		Release(focus);
		if (spell?.Instantiate() is not { } instance)
		{
			GD.PushError($"{Name}: {spell?.ResourcePath ?? "missing spell"} has no ICombatSpell scene.");
			return false;
		}
		AddChild((Node)instance);
		_boundSpells[focus] = new BoundSpell(spell, instance);
		return true;
	}

	/// <summary>
	/// The spell instance a source casts: the one bound to <paramref name="source"/> when it is a focus of this
	/// definition, otherwise the actor's innate instance of it (created once per definition).
	/// </summary>
	public bool TryResolve(SpellDefinition definition, GodotObject source, int level, out ICombatSpell spell)
	{
		spell = null;
		if (definition?.IsValidLevel(level) != true) return false;
		spell = source != null && _boundSpells.TryGetValue(source, out var bound) && ReferenceEquals(definition, bound.Definition)
			? bound.Spell : GetOrCreateInnate(definition);
		return spell != null && spell.LevelCount >= level;
	}

	/// <summary>Prepares bound, item or innate activations through the same scene-composed spell and target rules.</summary>
	public bool TryPrepare(SpellDefinition definition, GodotObject source, in SpellCastContext context, out SpellRelease release)
	{
		release = null;
		if (!TryResolve(definition, source, context.Power.Level, out var spell) || !spell.CanCast(in context)) return false;
		release = new SpellRelease(this, definition, spell, context with
		{
			Credit = source is ConsumableItem item ? DamageCredit.Of(item) : DamageCredit.Of(context.Caster, definition.ResourcePath)
		});
		return true;
	}

	/// <summary>Releases an item or other non-combat activation at its existing source-owned commit boundary.</summary>
	public bool CastImmediate(SpellDefinition definition, GodotObject source, in SpellCastContext context)
	{
		return TryPrepare(definition, source, in context, out var release) && Release(release, release.Context, _random);
	}

	/// <summary>
	/// Casts a prepared spell, then shows its cast flare unless <paramref name="showFlare"/> is false: at
	/// <paramref name="flareOrigin"/>, a weapon's muzzle, or else <see cref="CastFlareHeight"/> above the caster.
	/// </summary>
	public bool Release(SpellRelease release, in SpellCastContext context, RandomNumberGenerator random, bool showFlare = true,
		Vector3? flareOrigin = null)
	{
		if (!release.Spell.Cast(in context, random)) return false;
		Released?.Invoke(context.Parent, context.Credit);
		if (showFlare && release.Definition.ShowsCastFlare) PlayCastFlare(in context, release.Definition, flareOrigin);
		return true;
	}

	/// <summary>Spawns the spell's cast flare in its spell's color at <paramref name="origin"/>, or just ahead of the caster.</summary>
	private void PlayCastFlare(in SpellCastContext context, SpellDefinition definition, Vector3? origin = null)
	{
		if ((definition.CastFlare == null && CastFlareScene == null) || !IsInsideTree() || context.Caster is not Node3D caster || !GodotObject.IsInstanceValid(caster))
		{
			return;
		}
		if (!(-caster.GlobalBasis.Z).TryNormalizeHorizontal(out Vector3 forward)) forward = Vector3.Forward;
		Vector3 position = origin ?? caster.GlobalPosition + Vector3.Up * CastFlareHeight + forward * 0.55f;
		if (definition.CastFlare != null) ScenePool.SpawnAt<Node3D>(definition.CastFlare, caster, position, forward);
		else ScenePool.SpawnAt<PooledVfxBurst>(CastFlareScene, caster, position, forward)?.Tint(GamePalette.Spell(definition.Element));
	}

	/// <summary>Returns the actor-local spell instance, creating at most one per definition used by this actor.</summary>
	private ICombatSpell GetOrCreateInnate(SpellDefinition definition)
	{
		ulong id = definition.GetInstanceId();
		if (_innate.TryGetValue(id, out var existing) && existing is GodotObject current && GodotObject.IsInstanceValid(current))
			return existing;
		if (definition.Instantiate() is not { } spell) return null;
		AddChild((Node)spell);
		_innate[id] = spell;
		return spell;
	}

	/// <summary>Cancels cached innate spell effects when their actor dies.</summary>
	public void CancelInnate()
	{
		foreach (var spell in _innate.Values)
		{
			if (spell is not GodotObject node || !GodotObject.IsInstanceValid(node)) continue;
			spell.Cancel();
			if (node is Node scene) scene.QueueFree();
		}
		_innate.Clear();
	}

	/// <summary>Ends the bound spell for <paramref name="focus"/>; other foci are unaffected.</summary>
	public void Release(GodotObject focus)
	{
		if (focus == null || !_boundSpells.TryGetValue(focus, out var bound)) return;
		_boundSpells.Remove(focus);
		bound.Spell.Cancel();
		if (bound.Spell is Node node && IsInstanceValid(node)) node.QueueFree();
	}

	/// <summary>Releases every bound spell and cancels all actor-owned spell effects.</summary>
	public void Clear()
	{
		foreach (var bound in _boundSpells.Values)
		{
			bound.Spell.Cancel();
			if (bound.Spell is Node node && IsInstanceValid(node)) node.QueueFree();
		}
		_boundSpells.Clear();
		CancelInnate();
	}

	public override void _ExitTree() => Clear();
}