"""Ironward's five individually formed shells and plate assemblies."""

from math import cos, pi, sin

from forms import cap, cord, cuff, panel, rivet, wrap


def kettle(w):
    # High sidewalls terminate in a thin, almost flat brim. The liner hangs in a leather loop.
    cap(
        w,
        "RaisedIronBowl",
        [
            (0.688, 0.535, 0.542, 0.515, 0, 0),
            (0.737, 0.549, 0.552, 0.527, 0, 0),
            (0.914, 0.508, 0.526, 0.513, -0.015, 0),
            (1.085, 0.413, 0.437, 0.438, -0.022, 0),
            (1.178, 0.277, 0.304, 0.315, -0.029, 0),
            (1.214, 0.091, 0.096, 0.112, 0, 0),
        ],
        "warm iron",
        edge="dark steel",
        dents=((-0.62, 0.945, 0.036, 0.29, 0.14), (1.55, 0.77, 0.023, 0.24, 0.10)),
    )
    cuff(
        w,
        "ThinHammeredKettleBrim",
        [
            (0.676, 0.501, 0.513, -0.044),
            (0.647, 0.708, 0.680, -0.043),
            (0.666, 0.741, 0.713, -0.043),
            (0.704, 0.681, 0.666, -0.042),
            (0.735, 0.520, 0.530, -0.042),
        ],
        ["dark steel", "warm iron", "warm iron", "warm iron", "dark steel"],
        nick=0.024,
    )
    wrap(
        w,
        "HangingLeatherLiner",
        [
            (0.202, 0.409, 0.437, 0.111),
            (0.238, 0.440, 0.473, 0.095),
            (0.474, 0.502, 0.502, 0.051),
            (0.681, 0.514, 0.512, 0),
        ],
        "binding",
        "leather",
        arc=1.68,
        center=pi,
    )
    cord(
        w,
        "BuckledChinLoop",
        [
            (-0.444, -0.267, 0.668),
            (-0.469, -0.342, 0.466),
            (-0.379, -0.479, 0.232),
            (-0.201, -0.563, 0.114),
            (0, -0.589, 0.092),
            (0.202, -0.563, 0.113),
            (0.382, -0.479, 0.232),
            (0.466, -0.342, 0.480),
            (0.442, -0.267, 0.668),
        ],
        "binding",
        0.045,
        sides=7,
    )


def nasal(w):
    # Polygonal panels rise to a forward pitch and meet under the crown strap.
    sections = cap(
        w,
        "PeakedRivetedIronCrown",
        [
            (0.654, 0.553, 0.561, 0.548, 0, 0.068),
            (0.701, 0.563, 0.574, 0.557, -0.018, 0.061),
            (0.883, 0.518, 0.540, 0.506, -0.076, 0),
            (1.050, 0.407, 0.423, 0.397, -0.108, 0),
            (1.163, 0.265, 0.279, 0.271, -0.111, 0),
            (1.244, 0.077, 0.107, 0.091, -0.051, 0),
        ],
        "blue iron",
        square=0.63,
        sides=12,
        edge="iron",
        dents=((0.58, 0.84, 0.028, 0.35, 0.16),),
        color=lambda row, i, n: "slate" if i in (1, 2, 9, 10) else "blue iron",
    )
    cuff(
        w,
        "RivetedForeheadBand",
        [
            (0.626, 0.540, 0.551, -0.013),
            (0.635, 0.592, 0.609, -0.012),
            (0.704, 0.596, 0.608, -0.012),
            (0.736, 0.550, 0.565, -0.012),
        ],
        ["dark steel", "iron", "steel", "blue iron"],
        square=0.71,
    )
    center = [(0, y - 0.017, z + 0.016) for row in sections[1:] for _, y, z in row[:1]]
    center.append((0, 0.075, 1.27))
    cord(w, "CrownJointStrap", center, "steel", 0.052, sides=6)
    panel(
        w,
        "NasalWithBeveledHeel",
        [
            (-0.064, -0.621, 0.719),
            (0, -0.642, 0.778),
            (0.068, -0.621, 0.716),
            (0.071, -0.665, 0.414),
            (0.037, -0.689, 0.329),
            (0, -0.698, 0.304),
            (-0.054, -0.675, 0.358),
        ],
        "steel",
        "dark steel",
        bulge=0.022,
    )
    for side in (-1, 1):
        panel(
            w,
            f"SquaredNapeWing{side}",
            [
                (side * 0.474, -0.340, 0.665),
                (side * 0.576, -0.138, 0.692),
                (side * 0.567, 0.280, 0.646),
                (side * 0.489, 0.355, 0.212),
                (side * 0.442, -0.053, 0.177),
                (side * 0.461, -0.250, 0.328),
            ],
            "blue iron",
            "dark steel",
            axis=(side, 0, 0),
            thickness=0.070,
        )
        for index, angle in enumerate((0.38, 0.72, 1.06)):
            a = side * angle
            rivet(
                w,
                f"BrowPin{side}_{index}",
                (0.594 * sin(a), -0.611 * cos(a), 0.670),
                0.022,
                normal=(sin(a), -cos(a), 0),
            )
