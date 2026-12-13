"""Ironward great helm with a raised comb, split bevor and continuous gilt sight."""

from forms import ZONE, cap, cuff, plate


def cathedral(w):
    """The dark skirt rises at the nape. A tapered upper can carries the arched comb."""
    cap(
        w,
        "CathedralShell",
        [
            (0.133, 0.526, 0.551, 0.531, 0.152, 0),
            (0.211, 0.534, 0.558, 0.537, 0.065, 0),
            (0.374, 0.551, 0.573, 0.555, 0.025, 0),
            (0.626, 0.564, 0.587, 0.572, 0, 0),
            (0.710, 0.562, 0.581, 0.571, 0, 0),
            (0.953, 0.489, 0.505, 0.497, 0, 0),
            (1.050, 0.463, 0.483, 0.475, 0, 0),
            (1.069, 0.445, 0.466, 0.458, 0, 0),
            (1.077, 0.280, 0.289, 0.289, 0, 0),
        ],
        "pewter",
        square=0.85,
        sides=20,
        opening=(1, 1, 3),
        dents=((1.83, 0.47, 0.021, 0.22, 0.15), (-1.28, 0.77, 0.012, 0.18, 0.09)),
        color=lambda row, i, n: "gunmetal" if row < 3 else "pewter",
    )
    for name, z, r, pitch in (
        ("Skirt", 0.143, 0.526, 0.152),
        ("Temple", 0.678, 0.564, 0),
        ("Crown", 0.955, 0.489, 0),
    ):
        cuff(
            w,
            name + "Moulding",
            [
                (z - 0.029, r - 0.017, r + 0.003, pitch / r),
                (z - 0.021, r + 0.012, r + 0.032, pitch / r),
                (z + 0.017, r + 0.012, r + 0.032, pitch / r),
                (z + 0.029, r - 0.010, r + 0.010, pitch / r),
            ],
            ["bronze", "champagne", "champagne", "iron"],
            square=0.85,
            sides=20,
            gap=1 if name == "Skirt" else 0,
            nick=0.008,
        )
    comb = []
    for i in range(11):
        t = (i - 5) / 5
        y = 0.457 * t
        z = 1.163 - 0.104 * t * t
        comb.append(
            [
                (x, y, h)
                for x, h in (
                    (-0.085, 1.03),
                    (-0.085, z - 0.015),
                    (-0.071, z),
                    (0.071, z),
                    (0.085, z - 0.015),
                    (0.085, 1.03),
                )
            ]
        )
    w.bands("VaultedComb", ZONE, comb, ["pewter"] * len(comb), crease=30)

    # Fit the concept's sight to the shared head frame, retaining the crown and hem.
    def face(x, z, lift=0):
        return (
            x,
            -0.640 + 0.140 * abs(x) + 0.46 * x * x + 0.32 * max(0, z - 0.69) - lift,
            z,
        )

    for s in (-1, 1):

        def row(start, end, z, lift=0, count=8):
            return [
                face(s * (start + (end - start) * i / count), z(i / count), lift) for i in range(count + 1)
            ]

        # The brow falls steeply from the point of the nasal, then levels at the temples.
        def arch(t):
            return 0.725 + 0.225 * (1 - t) ** 3

        plate(
            w,
            f"Arch{s}",
            [
                row(0.0, 0.501, lambda t: 0.531 + 0.026 * t),
                row(0.0, 0.501, lambda t: arch(t) - 0.024),
                row(0.0, 0.501, arch, 0.006),
            ],
            ["pewter", "champagne"],
            depth=0.118,
        )
        plate(
            w,
            f"UpperFillet{s}",
            [
                row(0, 0.453, lambda t: 0.492 + 0.024 * t, 0.014),
                row(0, 0.453, lambda t: 0.535 + 0.024 * t, 0.014),
            ],
            ["champagne"],
            edge="bronze",
        )
        plate(
            w,
            f"SightEnd{s}",
            [row(0.412, 0.455, lambda t: z, 0.013, 2) for z in (0.380, 0.553)],
            ["champagne"],
            edge="bronze",
        )
        plate(
            w,
            f"Temple{s}",
            [row(0.454, 0.501, lambda t: z, 0, 2) for z in (0.352, 0.556)],
            ["pewter"],
            depth=0.114,
        )
        plate(
            w,
            f"LowerFillet{s}",
            [row(0.106, 0.453, lambda t: z + 0.026 * t, 0.014) for z in (0.325, 0.367)],
            ["champagne"],
            edge="bronze",
        )
        plate(
            w,
            f"SplitBinding{s}",
            [
                row(x, x + 0.038, lambda t: z, 0.014, 2)
                for z, x in ((-0.060, 0.016), (0.122, 0.042), (0.326, 0.068), (0.367, 0.068))
            ],
            ["champagne"] * 3,
            edge="bronze",
        )
        # The outer edge sweeps inward below the sight and returns into the foot binding.
        cheeks = []
        for z, left, right, rise in (
            (-0.055, 0.053, 0.220, 0.055),
            (0.100, 0.075, 0.241, 0.014),
            (0.198, 0.088, 0.271, 0.008),
            (0.260, 0.096, 0.326, 0.010),
            (0.300, 0.101, 0.425, 0.024),
            (0.327, 0.104, 0.501, 0.034),
        ):
            # Fold the outer wing back from a ridge that runs down to the hem.
            ridge = min(right - 0.016, left + 0.090)
            cheeks.append(
                [
                    face(s * x, z + rise * t, lift)
                    for x, t, lift in (
                        (left, 0, 0),
                        (ridge, 0.36, 0.012),
                        ((right + ridge) * 0.5, 0.7, -0.009),
                        (right, 1, -0.027),
                    )
                ]
            )
        plate(w, f"Cheek{s}", cheeks, ["pewter"] * 5, depth=0.111, crease=20)
        plate(
            w,
            f"Foot{s}",
            [row(0.053, 0.225, lambda t: z + 0.047 * t, 0.022, 3) for z in (-0.063, -0.018)],
            ["champagne"],
            depth=0.083,
            edge="bronze",
        )
    # Separate folded nasal with a high central arris and tapered shield point.
    nose = []
    for height, width, depth, rise in (
        (0.233, 0.050, 0.703, 0.042),
        (0.500, 0.058, 0.694, 0),
        (0.755, 0.130, 0.672, -0.018),
        (0.948, 0.012, 0.590, -0.016),
    ):
        nose.append(
            [
                (u * width, -depth + abs(u) * (0.007 + 0.46 * width), height + rise * abs(u))
                for u in (-1, -0.88, 0, 0.88, 1)
            ]
        )
    plate(w, "Keystone", nose, ["pale"] * 3, depth=0.078, edge="bronze", crease=45)
