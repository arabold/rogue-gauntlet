/// <summary>
/// What a face of an environment mesh is made of. The Asset Studio and the KayKit import bake it into the mesh's UV2,
/// as <c>u = kind / 255</c> (<see cref="MaterialKindProfile.Carrier"/>), and the game gives each kind its look once
/// (<see cref="MaterialKindProfile"/>). The values are baked into assets: never renumber one, only add new ones.
/// </summary>
public enum MaterialKind
{
	/// <summary>No kind: the face draws plain, with its material's own roughness and metal.</summary>
	None = 0,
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
}
