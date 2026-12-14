"""Veilguard's stitched leather, folded cloth and swept silver headgear."""

from math import pi

from forms import ZONE, cap, cord, hood, panel, rivet, wrap


def leather_cap(w):
    # Padded gore panels form a tall cap with a narrow stitched brow and long suspended flaps.
    rows = cap(
        w,
        "TallStitchedLeatherGores",
        [
            (0.680, 0.548, 0.557, 0.528, -0.016, 0.20),
            (0.729, 0.560, 0.570, 0.540, -0.016, 0.195),
            (0.892, 0.522, 0.532, 0.499, -0.055, 0.084),
            (1.075, 0.459, 0.443, 0.417, -0.050, 0),
            (1.192, 0.313, 0.300, 0.301, -0.029, 0),
            (1.230, 0.130, 0.141, 0.155, -0.010, 0),
            (1.237, 0.049, 0.053, 0.054, 0, 0),
        ],
        "leather",
        square=0.80,
        sides=16,
        edge="binding",
        color=lambda row, i, n: "charcoal plum" if i in (3, 4, 11, 12) else "leather",
    )
    cord(
        w,
        "LeatherCrownStitchedJoint",
        [(0, row[0][1] - 0.010, row[0][2] + 0.008) for row in rows[1:]],
        "binding",
        0.016,
    )
    wrap(
        w,
        "PaddedLeatherForehead",
        [
            (0.639, 0.552, 0.602, 0.035),
            (0.665, 0.575, 0.631, 0.028),
            (0.753, 0.566, 0.625, 0.017),
            (0.786, 0.544, 0.583, 0.012),
        ],
        "leather",
        "binding",
        arc=1.18,
    )
    for side in (-1, 1):
        flap = [
            (side * 0.415, -0.384, 0.745),
            (side * 0.537, -0.289, 0.777),
            (side * 0.560, -0.239, 0.641),
            (side * 0.554, -0.212, 0.281),
            (side * 0.486, -0.287, 0.235),
            (side * 0.446, -0.365, 0.326),
        ]
        panel(
            w, f"SquaredPaddedEarflap{side}", flap, "slate", "binding", axis=(side, -0.41, 0), thickness=0.073
        )
        panel(
            w,
            f"LeatherFlapPocket{side}",
            [
                (side * 0.511, -0.349, 0.657),
                (side * 0.589, -0.274, 0.673),
                (side * 0.598, -0.246, 0.536),
                (side * 0.531, -0.325, 0.485),
                (side * 0.494, -0.358, 0.531),
            ],
            "leather",
            "binding",
            axis=(side, -0.30, 0),
        )
    for i in range(-6, 7):
        x = i * 0.059
        cord(
            w,
            f"BrowStitch{i + 7}",
            [(x - 0.009, -0.625 + 0.79 * x * x, 0.752), (x + 0.011, -0.624 + 0.79 * x * x, 0.760)],
            "thread",
            0.009,
        )


def trail_hood(w):
    opening = [
        (0, -0.625, 0.885),
        (0.195, -0.611, 0.825),
        (0.365, -0.549, 0.798),
        (0.470, -0.455, 0.676),
        (0.480, -0.430, 0.451),
        (0.437, -0.475, 0.274),
        (0.297, -0.547, 0.191),
        (0, -0.595, 0.166),
        (-0.297, -0.547, 0.191),
        (-0.437, -0.475, 0.274),
        (-0.480, -0.430, 0.451),
        (-0.470, -0.455, 0.676),
        (-0.365, -0.549, 0.798),
        (-0.195, -0.611, 0.825),
    ]
    sections = [opening, [(x * 1.081, y + 0.039, 0.53 + (z - 0.53) * 1.15) for x, y, z in opening]]
    for y, width, top, bottom in [
        (-0.090, 0.567, 1.115, 0.073),
        (0.187, 0.558, 1.217, 0.082),
        (0.421, 0.470, 1.248, 0.134),
        (0.562, 0.344, 1.187, 0.222),
        (0.629, 0.195, 1.041, 0.351),
    ]:
        sections.append(
            [
                (width * x / 0.480, y, bottom + (top - bottom) * (z - 0.166) / (0.885 - 0.166))
                for x, _, z in opening
            ]
        )
    hood(w, "JoinedPointedTrailHood", sections, "green", "binding")
    cord(w, "WornBevelOfBrow", opening[-3:] + opening[:4], "leather", 0.030, sides=7)
    wrap(
        w,
        "GatheredGreenThroatFold",
        [
            (0.089, 0.440, 0.443, 0.109),
            (0.126, 0.492, 0.517, 0.098),
            (0.194, 0.539, 0.592, 0.115),
            (0.254, 0.525, 0.558, 0.115),
            (0.286, 0.472, 0.514, 0.106),
        ],
        "green",
        "forest",
        arc=1.67,
    )


def half_helm(w):
    # Long horizontal lobes and fitted silver face frame mirror the teal half-helm.
    cap(
        w,
        "LongTealPaddedShell",
        [
            (0.541, 0.525, 0.524, 0.564, -0.180, 0.172),
            (0.610, 0.556, 0.546, 0.600, -0.153, 0.160),
            (0.799, 0.546, 0.518, 0.615, -0.060, 0.104),
            (0.977, 0.463, 0.423, 0.576, -0.071, 0.024),
            (1.125, 0.328, 0.307, 0.456, -0.065, 0),
            (1.200, 0.169, 0.178, 0.308, -0.048, 0),
            (1.222, 0.061, 0.075, 0.130, -0.027, 0),
        ],
        "teal",
        square=0.76,
        edge="shadow",
    )

    def face(point, side):
        x, z = point
        return (side * x, -0.724 + 1.07 * x * x, z)

    for side in (-1, 1):
        outline = [
            (0.041, 0.620),
            (0.122, 0.651),
            (0.228, 0.702),
            (0.365, 0.702),
            (0.433, 0.610),
            (0.443, 0.400),
            (0.482, 0.307),
            (0.568, 0.330),
            (0.592, 0.548),
            (0.556, 0.712),
            (0.450, 0.905),
            (0.415, 0.874),
            (0.462, 0.722),
            (0.332, 0.784),
            (0.205, 0.785),
            (0.041, 0.729),
        ]
        points = [face(point, side) for point in outline]
        panel(
            w,
            f"SweptHammeredFaceFrame{side}",
            points,
            "pale",
            "steel",
            axis=(side * 0.36, -1, 0),
            thickness=0.075,
            inset=0.07,
            bulge=0.023,
        )
        cord(w, f"WorkedSilverEdge{side}", points[1:9], "steel", 0.014)
        rivet(w, f"SilverTemplePin{side}", (side * 0.526, -0.428, 0.683), 0.025, normal=(side, -0.65, 0))
    panel(
        w,
        "NoseTip",
        [
            (-0.067, -0.728, 0.732),
            (0.067, -0.728, 0.732),
            (0.087, -0.736, 0.660),
            (0.045, -0.760, 0.563),
            (-0.047, -0.760, 0.563),
        ],
        "pale",
        "steel",
        inset=0.078,
    )
    wrap(
        w,
        "FoldedTealNapeTail",
        [
            (0.083, 0.355, 0.608, 0.162),
            (0.139, 0.424, 0.642, 0.151),
            (0.256, 0.506, 0.623, 0.103),
            (0.335, 0.481, 0.579, 0.077),
        ],
        "teal",
        "shadow",
        arc=1.15,
        center=pi,
    )
    cord(
        w,
        "TealNapeCrease",
        [(0, 0.644, 0.119), (0.138, 0.614, 0.177), (0.247, 0.586, 0.233)],
        "forest teal",
        0.026,
    )


def veil_mask(w):
    # Angular cowl folds, raised upper fin, separate iron temples and a cloth mask.
    cap(
        w,
        "LayeredCharcoalPlumCowl",
        [
            (0.586, 0.535, 0.547, 0.574, -0.180, 0.207),
            (0.642, 0.555, 0.567, 0.584, -0.155, 0.186),
            (0.814, 0.551, 0.543, 0.565, -0.036, 0.082),
            (0.998, 0.497, 0.452, 0.510, -0.012, 0.036),
            (1.125, 0.361, 0.326, 0.408, -0.034, 0),
            (1.193, 0.193, 0.176, 0.245, -0.033, 0),
            (1.212, 0.064, 0.070, 0.083, 0, 0),
        ],
        "charcoal plum",
        square=0.71,
        sides=16,
        edge="shadow",
    )
    wrap(
        w,
        "FoldedCowlScarf",
        [
            (0.041, 0.403, 0.497, 0.093),
            (0.099, 0.469, 0.556, 0.080),
            (0.182, 0.534, 0.591, 0.070),
            (0.231, 0.509, 0.548, 0.082),
            (0.307, 0.475, 0.515, 0.104),
        ],
        "plum",
        "charcoal plum",
        arc=2.05,
    )
    wrap(
        w,
        "CrossWrappedHalfMask",
        [
            (0.150, 0.440, 0.630, 0.101),
            (0.254, 0.524, 0.708, 0.047),
            (0.376, 0.541, 0.707, 0.020),
            (0.451, 0.534, 0.703, -0.035),
            (0.484, 0.510, 0.680, -0.040),
        ],
        "plum",
        "charcoal plum",
        arc=1.22,
    )
    panel(
        w,
        "FoldedDiagonalBrow",
        [
            (-0.508, -0.369, 0.586),
            (-0.346, -0.555, 0.561),
            (-0.158, -0.652, 0.640),
            (0, -0.692, 0.607),
            (0.142, -0.672, 0.651),
            (0.386, -0.546, 0.550),
            (0.532, -0.377, 0.631),
            (0.477, -0.400, 0.752),
            (0.231, -0.590, 0.844),
            (0, -0.655, 0.763),
            (-0.213, -0.580, 0.827),
            (-0.458, -0.431, 0.727),
        ],
        "iron",
        "steel",
        bulge=0.024,
    )
    for side in (-1, 1):
        panel(
            w,
            f"LongRivetedTemplePlate{side}",
            [
                (side * 0.378, -0.477, 0.738),
                (side * 0.528, -0.310, 0.796),
                (side * 0.574, -0.178, 0.755),
                (side * 0.592, -0.174, 0.440),
                (side * 0.504, -0.326, 0.269),
                (side * 0.441, -0.420, 0.346),
            ],
            "dark steel",
            "steel",
            axis=(side, -0.34, 0),
            inset=0.09,
        )
        rivet(w, f"TemplePin{side}", (side * 0.548, -0.290, 0.728), 0.025, normal=(side, -0.52, 0))
    crest = [
        [(-0.115, -0.130, 1.060), (-0.080, -0.146, 1.126), (0.063, -0.151, 1.133), (0.108, -0.112, 1.067)],
        [(-0.109, 0.008, 1.099), (-0.066, -0.013, 1.285), (0.064, -0.026, 1.298), (0.107, 0.009, 1.111)],
        [(-0.088, 0.173, 1.100), (-0.054, 0.149, 1.424), (0.057, 0.140, 1.426), (0.097, 0.161, 1.110)],
        [(-0.077, 0.303, 1.057), (-0.038, 0.281, 1.367), (0.048, 0.269, 1.377), (0.082, 0.292, 1.059)],
    ]
    w.bands(
        "TallFoldedRearCrest", ZONE, crest, ["charcoal plum", "plum", "slate", "charcoal plum"], crease=25
    )


def spellward(w):
    # Tall silver lobes follow the open face and connect to the swept crown vanes.
    cap(
        w,
        "SpellwardDeepVioletCrown",
        [
            (0.497, 0.534, 0.498, 0.532, -0.258, 0.168),
            (0.569, 0.564, 0.537, 0.574, -0.215, 0.147),
            (0.740, 0.581, 0.540, 0.579, -0.106, 0.091),
            (0.937, 0.548, 0.535, 0.552, -0.057, 0.032),
            (1.109, 0.467, 0.447, 0.488, -0.030, 0),
            (1.190, 0.373, 0.353, 0.398, -0.018, 0),
            (1.218, 0.233, 0.237, 0.240, 0, 0),
            (1.228, 0.066, 0.079, 0.080, 0, 0),
        ],
        "violet",
        square=0.78,
        edge="shadow",
    )
    for side in (-1, 1):
        front = [
            (side * 0.098, -0.675, 0.605),
            (side * 0.188, -0.651, 0.667),
            (side * 0.306, -0.601, 0.680),
            (side * 0.402, -0.511, 0.600),
            (side * 0.436, -0.467, 0.474),
            (side * 0.385, -0.524, 0.324),
            (side * 0.340, -0.544, 0.188),
            (side * 0.431, -0.452, 0.196),
            (side * 0.558, -0.295, 0.308),
            (side * 0.596, -0.212, 0.548),
            (side * 0.557, -0.295, 0.720),
            (side * 0.426, -0.477, 0.799),
            (side * 0.279, -0.580, 0.787),
            (side * 0.118, -0.678, 0.727),
        ]
        panel(
            w,
            f"SculptedSilverFaceFrame{side}",
            front,
            "pale",
            "steel",
            axis=(side * 0.38, -1, 0),
            inset=0.071,
        )
        cord(w, f"SweptCheekBead{side}", front[1:9], "steel", 0.020)
        for i, y in enumerate((-0.201, 0.198)):
            crest = []
            for x, back, z, gauge, chord in [
                (0.429, y, 0.928, 0.107, 0.118),
                (0.491, y + 0.005, 1.030, 0.095, 0.103),
                (0.542, y + 0.021, 1.160, 0.053, 0.081),
                (0.558, y + 0.060, 1.278, 0.026, 0.051),
                (0.529, y + 0.103, 1.372 if i == 0 else 1.327, 0.009, 0.016),
            ]:
                crest.append(
                    [
                        (side * (x - gauge), back - chord, z),
                        (side * (x + 0.25 * gauge), back - 0.16 * chord, z + 0.020),
                        (side * (x + 0.66 * gauge), back + 0.54 * chord, z),
                        (side * (x - 0.19 * gauge), back + 0.83 * chord, z - 0.012),
                    ]
                )
            w.bands(
                f"SweptSilverVane{side}_{i}",
                ZONE,
                crest,
                ["steel", "steel", "pale", "pale", "pale"],
                crease=38,
            )
        cord(
            w,
            f"SilverCrownBranch{side}",
            [
                (side * 0.091, -0.665, 0.836),
                (side * 0.211, -0.549, 0.926),
                (side * 0.335, -0.361, 1.114),
                (side * 0.457, -0.223, 1.166),
                (side * 0.514, -0.141, 1.126),
            ],
            "steel",
            0.027,
        )
    panel(
        w,
        "CentralCrownBlade",
        [
            (0, -0.738, 0.533),
            (0.090, -0.703, 0.628),
            (0.121, -0.657, 0.876),
            (0.113, -0.539, 1.111),
            (0.048, -0.385, 1.317),
            (0, -0.314, 1.382),
            (-0.049, -0.385, 1.298),
            (-0.113, -0.539, 1.111),
            (-0.121, -0.657, 0.876),
            (-0.090, -0.703, 0.628),
        ],
        "pale",
        "steel",
        inset=0.075,
        bulge=0.032,
    )
    rivet(w, "OvalSilverMoonstoneSetting", (0, -0.667, 0.900), 0.106, "steel")
    rivet(w, "PolishedMoonstone", (0, -0.705, 0.906), 0.073, "moonstone")
