"""Hinged Ironward visor with blind, stepped sight and breathing grooves."""

from forms import ZONE, cap, cuff, plate, rivet


def bascinet(w):
    """Match the fitted Cathedral head clearance and carry the chin into a pointed keel."""
    cap(
        w,
        "HammeredSkull",
        [
            (0.129, 0.495, 0.554, 0.521, 0.132, 0),
            (0.196, 0.514, 0.563, 0.539, 0.101, 0),
            (0.383, 0.541, 0.561, 0.555, 0.041, 0),
            (0.614, 0.553, 0.568, 0.564, 0, 0),
            (0.697, 0.547, 0.550, 0.557, 0, 0),
            (0.945, 0.479, 0.474, 0.493, 0, 0),
            (0.972, 0.455, 0.454, 0.471, 0, 0),
            (1.044, 0.254, 0.251, 0.262, 0, 0),
            (1.070, 0.093, 0.095, 0.093, 0, 0),
        ],
        "iron",
        square=0.72,
        sides=20,
        edge="slate",
        dents=((1.73, 0.39, 0.017, 0.25, 0.13), (-1.16, 0.71, 0.016, 0.20, 0.12)),
        color=lambda row, i, n: "iron" if row < 4 else "steel",
    )
    for name, z, r, pitch in (("Nape", 0.151, 0.513, 0.122), ("Pivot", 0.61, 0.554, 0)):
        cuff(
            w,
            name + "Band",
            [
                (z - 0.055, r - 0.027, r - 0.015, pitch / r),
                (z - 0.041, r + 0.013, r + 0.026, pitch / r),
                (z + 0.040, r + 0.013, r + 0.026, pitch / r),
                (z + 0.055, r - 0.016, r - 0.012, pitch / r),
            ],
            ["bronze", "bronze", "warm iron", "iron"],
            square=0.72,
            sides=20,
            gap=4 if name == "Pivot" else 3,
            nick=0.007,
        )

    # The ridge is a fold in each plate. Keep a narrow flat at its peak.
    def edge(span, z, depth, fall=0.0):
        return [
            (span * t, -depth + 0.245 * abs(span * t) + 0.52 * (span * t) ** 2, z + fall * abs(t))
            for t in (-1, -0.76, -0.5, -0.25, -0.035, 0.035, 0.25, 0.5, 0.76, 1)
        ]

    plate(
        w,
        "ChinKeel",
        [
            edge(0.439, -0.062, 0.612, 0.096),
            edge(0.447, -0.041, 0.628, 0.096),
            edge(0.469, 0.195, 0.627, 0.050),
            edge(0.463, 0.309, 0.618, 0.032),
        ],
        ["slate", "iron", "iron"],
        depth=0.113,
        crease=24,
    )

    # Closed grooves have a recessed floor and four return walls. The rolled lip
    # projects farther than the two vent ribs beneath it.
    def groove(name, half, z, reach, height, rim):
        rings = []
        for width, h, d in (
            (half + rim, height + rim, reach - 0.050),
            (half + rim, height + rim, reach - 0.009),
            (half + rim - 0.009, height + rim - 0.009, reach),
            (half + 0.007, height + 0.007, reach),
            (half, height, reach - 0.010),
            (half - 0.005, height - 0.004, reach - 0.040),
        ):
            rings.append(edge(width, z + h, d, 0.012) + list(reversed(edge(width, z - h, d, 0.012))))
        n = len(rings[0])
        faces, colors = [], []
        for i, color in enumerate(("iron", "steel", "pewter", "iron", "shadow")):
            for j in range(n):
                a = i * n + j
                b = i * n + (j + 1) % n
                faces.append((a, b, b + n, a + n))
                colors.append(color)
        for offset, color in ((0, "iron"), (5 * n, "shadow")):
            for j in range(n // 2 - 1):
                faces.append(tuple(offset + k for k in (j, j + 1, n - 2 - j, n - 1 - j)))
                colors.append(color)
        w.mesh(name, ZONE, [p for ring in rings for p in ring], faces, colors, crease=28)

    groove("RolledSight", 0.395, 0.436, 0.749, 0.052, 0.056)
    groove("UpperBreather", 0.342, 0.286, 0.726, 0.026, 0.034)
    groove("LowerBreather", 0.292, 0.172, 0.708, 0.022, 0.036)
    plate(
        w,
        "VisorFoundation",
        [
            edge(0.408, 0.097, 0.633, 0.027),
            edge(0.454, 0.151, 0.641, 0.019),
            edge(0.474, 0.382, 0.665, 0.014),
            edge(0.465, 0.540, 0.676, 0.011),
        ],
        ["iron", "pewter", "pewter"],
        depth=0.107,
        crease=25,
    )
    plate(
        w,
        "PitchedBrow",
        [
            edge(0.465, 0.505, 0.697, 0.020),
            edge(0.457, 0.641, 0.697, 0.005),
            [(x, y - 0.064 * abs(x) / 0.444, z) for x, y, z in edge(0.444, 0.918, 0.596, -0.185)],
        ],
        ["pewter", "pewter"],
        depth=0.098,
        crease=26,
    )

    for s in (-1, 1):
        # Sweep the side plates back to the pivot and rake the straps toward the jaw.
        plate(
            w,
            f"HingeWing{s}",
            [
                [
                    (s * 0.405, -0.478, 0.124),
                    (s * 0.486, -0.412, 0.195),
                    (s * 0.556, -0.243, 0.393),
                    (s * 0.580, -0.090, 0.529),
                ],
                [
                    (s * 0.462, -0.481, 0.527),
                    (s * 0.510, -0.392, 0.543),
                    (s * 0.561, -0.256, 0.558),
                    (s * 0.583, -0.095, 0.581),
                ],
                [
                    (s * 0.441, -0.448, 0.733),
                    (s * 0.505, -0.362, 0.711),
                    (s * 0.559, -0.268, 0.683),
                    (s * 0.574, -0.090, 0.659),
                ],
            ],
            ["pewter", "pewter"],
            depth=0.073,
        )
        rivet(w, f"Pivot{s}", (s * 0.576, -0.159, 0.599), 0.041, "steel", normal=(s, -0.22, 0))
        plate(
            w,
            f"JawStrap{s}",
            [
                [(s * 0.395, -0.470, 0.015), (s * 0.438, -0.441, 0.029), (s * 0.470, -0.389, 0.047)],
                [(s * 0.442, -0.486, 0.155), (s * 0.478, -0.442, 0.190), (s * 0.508, -0.387, 0.224)],
            ],
            ["bronze"],
            depth=0.099,
        )

    strap = []
    for y, z, dy, dz in [
        (-0.703, 0.526, 1, 0),
        (-0.707, 0.674, 1, 0),
        (-0.606, 0.921, 0.89, -0.45),
        (-0.458, 0.985, 0.42, -0.9),
        (-0.243, 1.045, 0.24, -1),
        (0, 1.073, 0, -1),
        (0.252, 1.042, -0.24, -1),
        (0.455, 0.971, -0.48, -0.88),
        (0.511, 0.910, -1, 0),
        (0.571, 0.672, -1, 0),
    ]:
        strap.append(
            [
                (x, y + dy * d, z + dz * d)
                for x, d in (
                    (-0.067, 0.104),
                    (-0.067, 0),
                    (-0.055, -0.012),
                    (0.055, -0.012),
                    (0.067, 0),
                    (0.067, 0.104),
                )
            ]
        )
    w.bands("BronzeComb", ZONE, strap, ["bronze"] * len(strap), crease=32)
