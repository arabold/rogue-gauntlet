/// <summary>
/// What a face of an environment mesh, a monster or an item is made of. The Asset Studio and the KayKit import bake it into the mesh's UV2,
/// as <c>u = kind / 255</c>, with <c>v</c> at 1 where the face stands in water and stays damp in a dry realm, and
/// the game gives each kind its look once (<see cref="MaterialKindProfile"/>). The values are baked into assets: never renumber one, only add new ones.
/// </summary>
public enum MaterialKind
{
	/// <summary>No kind: the face draws plain, with its material's own roughness and metal.</summary>
	None = 0,
	/// <summary>Dressed stone, the default: cut blocks and slabs with flat faces, as in built walls, pillars, stairs
	/// and carved props.</summary>
	Stone = 1,
	StonePolished = 2,
	Brick = 3,
	Earth = 4,
	Wood = 5,
	IronBand = 6,
	IronCast = 7,
	MetalPolished = 8,
	Gold = 9,
	Cloth = 10,
	Leather = 11,
	Rope = 12,
	Bone = 13,
	Wax = 14,
	Paper = 15,
	Ceramic = 16,
	Crystal = 17,
	Plant = 18,
	Slime = 19,
	Pitch = 20,
	Flame = 21,
	Glass = 22,
	Food = 23,
	/// <summary>Rough-hewn stone: split flagstones and other worked stone left coarse, as on dungeon floors.</summary>
	StoneRough = 24,
	/// <summary>Natural rock nobody worked: cave walls, boulders, rubble.</summary>
	Rock = 25,
	/// <summary>Bare skin and hide, also of undead and spirits.</summary>
	Skin = 26,
	/// <summary>Fur, hair and feathers.</summary>
	Fur = 27,
	Scale = 28,
	/// <summary>Horn, claws, hooves, beaks and insect shell.</summary>
	Chitin = 29,
	/// <summary>A wet eyeball, pupil or iris; a glowing eye keeps its glow.</summary>
	Eye = 30,
	/// <summary>Raven feathers and dragon scales: glossy, with a sheen that runs from teal to violet as they turn. Plain feathers
	/// are <see cref="Fur"/>, plain scales <see cref="Scale"/>.</summary>
	Iridescent = 31,
}
