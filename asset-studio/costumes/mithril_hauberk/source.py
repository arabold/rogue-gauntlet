"""Build the Tier 5 Mithril Hauberk on the shared hero bind."""

import json
from math import cos, pi, sin, tau
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


SWATCHES = {
    "silver": (1, 0, 0.18, 0.84),
    "silver rim": (1, 2, 0.11, 0.71),
    "mithril": (1, 2, 0.24, 0.77),
    "mail shadow": (0, 1, 0.58, 0.96),
    "silver wire": (1, 2, 0.16, 0.67),
    "blue serge": (3, 2, 0.75, 0.96),
    "indigo lining": (3, 2, 0.87, 0.96),
    "blue seam": (1, 2, 0.41, 0.90),
    "pearl": (3, 0, 0.12, 0.75),
    "mantle plate": (1, 2, 0.10, 0.57),
    "leather": (0, 7, 0.29, 0.88),
    "sole": (0, 7, 0.67, 0.95),
}


def ring(wearable, label, zone, point, joint=None, sides=8):
    """A closed triangular-section link with its outer root seated into the backing."""
    vertices = [
        point(sin(tau * i / sides) * radius, cos(tau * i / sides) * radius, lift)
        for radius, lift in ((0.75, 0.008), (1.0, -0.019), (0.91, 0.022))
        for i in range(sides)
    ]
    faces, colors = [], []
    for row, slot in enumerate(("mail shadow", "mithril", "silver wire")):
        a = row * sides
        b = ((row + 1) % 3) * sides
        for j in range(sides):
            k = (j + 1) % sides
            faces.append((a + j, a + k, b + k, b + j))
            colors.append(slot)
    weights = [rigid(joint)] * len(vertices) if joint else None
    wearable.mesh(label, zone, vertices, faces, colors, weights, crease=33)


def profile_surface(profile, angle, z, lift, sides=16):
    """Sample the same ring profile used by the backing so the mail lies on it."""
    index = next(i for i in range(len(profile) - 1) if z <= profile[i + 1][0])
    low, high = profile[index : index + 2]
    t = (z - low[0]) / (high[0] - low[0])
    width, depth, shift = [x + (y - x) * t for x, y in zip(low[1:], high[1:])]
    edge = list(outline(width, depth, sides, 0.80))
    column = angle % tau * sides / tau
    before, after = edge[int(column)], edge[(int(column) + 1) % sides]
    x, y = [x + (y - x) * (column % 1) for x, y in zip(before, after)]
    return x + sin(angle) * lift, y + shift - cos(angle) * lift, z


def shell_rings(profile):
    return [
        [(x, y + shift, z) for x, y in outline(width, depth, 16, 0.80)] for z, width, depth, shift in profile
    ]


def hauberk(wearable):
    hips, spine, chest = (rigid(joint) for joint in ("hips", "spine", "chest"))
    waist = [("spine", 0.67), ("chest", 0.33)]
    wearable.trunk(
        "PaddedFoundation",
        [
            (0.373, 0.321, 0.312, 0),
            (0.523, 0.345, 0.337, 0.003),
            (0.722, 0.362, 0.350, -0.009),
            (0.952, 0.389, 0.352, -0.010),
            (1.113, 0.392, 0.345, -0.010),
            (1.205, 0.338, 0.300, -0.005),
            (1.251, 0.180, 0.193, 0),
        ],
        [
            "indigo lining",
            "indigo lining",
            "mail shadow",
            "mail shadow",
            "mail shadow",
            "indigo lining",
            "indigo lining",
        ],
        [hips, hips, spine, waist, chest, chest, chest],
    )
    vest = [
        (0.615, 0.352, 0.356, -0.010),
        (0.709, 0.367, 0.365, -0.010),
        (0.901, 0.408, 0.376, -0.010),
        (1.093, 0.407, 0.359, -0.012),
        (1.193, 0.367, 0.322, -0.005),
        (1.229, 0.302, 0.278, 0),
    ]
    wearable.bands(
        "MailVestBacking",
        "Torso",
        shell_rings(vest),
        ["indigo lining", "mail shadow", "mail shadow", "mail shadow", "mithril", "mail shadow"],
        [chest] * len(vest),
    )
    for label, offset in (("Front", 0), ("Back", pi)):
        for row, (height, centers) in enumerate(
            [
                (0.723, [-0.84, -0.42, 0, 0.42, 0.84]),
                (0.824, [-1.05, -0.63, -0.21, 0.21, 0.63, 1.05]),
                (0.927, [-0.84, -0.42, 0, 0.42, 0.84]),
                (1.030, [-0.63, -0.21, 0.21, 0.63]),
            ],
            start=1,
        ):
            for i, angle in enumerate(centers, start=1):
                lean = 0.095 if (row + i) % 2 else -0.095

                def point(u, v, lift):
                    return profile_surface(
                        vest, angle + offset + u * 0.230 + v * lean, height + v * 0.064, lift
                    )

                ring(wearable, f"{label}Mail{row}_{i}", "Torso", point, "chest", sides=6)

    mantle(wearable)

    wearable.trunk(
        "IndigoBelt",
        [
            (0.515, 0.345, 0.351, -0.003),
            (0.538, 0.374, 0.376, -0.008),
            (0.619, 0.373, 0.374, -0.006),
            (0.639, 0.354, 0.352, 0),
        ],
        ["indigo lining", "leather", "blue seam", "leather"],
        [hips] * 4,
    )
    wearable.relief(
        "SilverBuckle",
        "Torso",
        [
            (-0.090, -0.383, 0.621),
            (0.093, -0.383, 0.621),
            (0.103, -0.390, 0.548),
            (0, -0.397, 0.531),
            (-0.098, -0.390, 0.548),
        ],
        "mithril",
        "hips",
        "pearl",
        inset=0.22,
        wall=0.033,
    )

    for sign, side, thigh in ((1, "Left", "upperleg.l"), (-1, "Right", "upperleg.r")):
        angles = [0.235 + (pi - 0.44) * i / 15 for i in range(16)]
        tails, skin = [], []
        for z, w, d, fold, weight in [
            (0.555, 0.353, 0.353, 0, 0),
            (0.449, 0.389, 0.381, 0.16, 0.06),
            (0.309, 0.435, 0.421, 0.84, 0.16),
            (0.248, 0.457, 0.434, 1, 0.21),
            (0.219, 0.455, 0.428, 1, 0.22),
        ]:
            tails.append(
                [
                    (
                        sign * w * sin(angle),
                        -d * cos(angle) - 0.004,
                        z + fold * (0.052 * sin(angle) + 0.027 * cos(angle * 7)),
                    )
                    for angle in angles
                ]
            )
            skin.append([[("hips", 1 - weight), (thigh, weight)]] * len(angles))
        wearable.lined_cloth(
            side + "SplitSergeSkirt",
            tails,
            ["blue serge", "blue serge", "mithril", "silver rim"],
            skin,
            "indigo lining",
            thickness=0.083,
        )

    wearable.relief(
        "PaleFrontFall",
        "Torso",
        [
            (-0.087, -0.385, 0.545),
            (0.087, -0.385, 0.545),
            (0.102, -0.407, 0.285),
            (0, -0.425, 0.223),
            (-0.102, -0.407, 0.285),
        ],
        "indigo lining",
        "hips",
        "silver rim",
        inset=0.13,
        wall=0.067,
    )


def mantle(wearable):
    """Seat overlapping shoulder panels and a pointed back panel against the mail."""
    panels = (
        ("BackMantlePanel", 2.02, tau - 2.02, 0),
        ("LeftMantlePanel", 0.54, 2.17, 1),
        ("RightMantlePanel", tau - 2.17, tau - 0.54, -1),
    )
    for name, first, last, side in panels:
        columns = 12 if side else 16
        angles = [first + (last - first) * i / columns for i in range(columns + 1)]
        rows, skin = [], []
        for width, depth, height, drop, reach, follow in [
            (0.255, 0.320, 1.222, 0.02, 0.00, 0.00),
            (0.371, 0.410, 1.212, 0.05, 0.04, 0.14),
            (0.558, 0.466, 1.167, 0.10, 0.12, 0.34),
            (0.618, 0.482, 1.109, 0.13, 0.19, 0.46),
            (0.605, 0.475, 1.087, 0.14, 0.20, 0.46),
        ]:
            points, weights = [], []
            for angle in angles:
                lateral = sin(angle)
                front = max(0, cos(angle))
                rear = max(0, -cos(angle))
                if side:
                    # Let the front of each panel rake down toward the chest.
                    rake = front * drop + rear * drop * 0.56
                    z = height - rake + 0.052 * lateral**2
                    x = width * lateral
                    y = -(depth - 0.082 * rear) * cos(angle) + 0.010
                else:
                    z = height - 0.031 - reach * rear**5
                    x = (width - 0.115) * lateral
                    y = -depth * cos(angle) + 0.016
                shoulder = "shoulder_cap.l" if lateral >= 0 else "shoulder_cap.r"
                blend = follow * abs(lateral) ** 3
                points.append((x, y, z))
                weights.append([("chest", 1 - blend), (shoulder, blend)])
            rows.append(points)
            skin.append(weights)

        wearable.lined_cloth(
            name,
            rows,
            ["mithril", "mantle plate", "mantle plate", "silver rim"],
            skin,
            "mail shadow",
            thickness=0.038,
        )


def limbs(wearable):
    for sign, side, suffix in ((1, "Left", ".l"), (-1, "Right", ".r")):
        upper, lower, hand = (rigid(joint + suffix) for joint in ("upperarm", "lowerarm", "hand"))
        thigh, shin, foot = (rigid(joint + suffix) for joint in ("upperleg", "lowerleg", "foot"))
        elbow = [("upperarm" + suffix, 0.52), ("lowerarm" + suffix, 0.48)]
        knee = [("upperleg" + suffix, 0.43), ("lowerleg" + suffix, 0.57)]

        def sleeve(label, rows, slots, bones):
            rings = [
                [(sign * x, y + offset, z + 1.1068) for y, z in outline(depth, height, 10, 0.84)]
                for x, depth, height, offset in rows
            ]
            wearable.bands(side + label, "Limbs", rings, slots, bones)

        sleeve(
            "FittedMailSleeve",
            [
                (0.215, 0.143, 0.146, 0),
                (0.324, 0.154, 0.148, -0.006),
                (0.432, 0.132, 0.133, 0.010),
                (0.493, 0.123, 0.126, 0.012),
                (0.611, 0.120, 0.124, 0.005),
                (0.748, 0.094, 0.097, 0),
            ],
            ["mail shadow", "mithril", "mail shadow", "mithril", "mail shadow", "indigo lining"],
            [upper, upper, elbow, lower, lower, lower],
        )
        sleeve(
            "SilverCuff",
            [
                (0.620, 0.125, 0.125, 0.006),
                (0.652, 0.141, 0.143, 0.002),
                (0.703, 0.132, 0.133, 0),
                (0.753, 0.104, 0.108, 0),
            ],
            ["blue seam", "silver", "silver rim", "indigo lining"],
            [lower] * 4,
        )
        sleeve(
            "IndigoGlove",
            [
                (0.741, 0.088, 0.091, 0),
                (0.795, 0.106, 0.112, 0),
                (0.907, 0.114, 0.106, -0.008),
                (0.950, 0.084, 0.081, -0.010),
            ],
            ["indigo lining", "leather", "indigo lining", "leather"],
            [hand] * 4,
        )

        def leg(label, rows, slots, bones):
            rings = [
                [(sign * 0.171 + x, y + shift, z) for x, y in outline(width, depth, 10, 0.8)]
                for z, width, depth, shift in rows
            ]
            wearable.bands(side + label, "Limbs", rings, slots, bones)

        leg(
            "SergeTrouser",
            [
                (0.13, 0.098, 0.103, 0.006),
                (0.235, 0.113, 0.114, 0),
                (0.292, 0.122, 0.121, -0.004),
                (0.335, 0.127, 0.125, -0.005),
                (0.512, 0.134, 0.142, 0),
            ],
            ["indigo lining", "blue serge", "blue serge", "blue serge", "indigo lining"],
            [shin, shin, knee, thigh, thigh],
        )
        leg(
            "SilverToeBoot",
            [
                (0.012, 0.122, 0.189, -0.069),
                (0.038, 0.135, 0.208, -0.076),
                (0.081, 0.129, 0.184, -0.056),
                (0.133, 0.106, 0.137, -0.017),
                (0.193, 0.119, 0.122, 0.003),
                (0.218, 0.112, 0.117, 0.004),
            ],
            ["sole", "leather", "silver rim", "blue seam", "silver", "leather"],
            [foot] * 6,
        )


def model(wearable):
    hauberk(wearable)
    limbs(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="barbarian",
        stem="mithril_hauberk",
        swatches=SWATCHES,
        budgets={"Torso": 3650, "Limbs": 1700},
        names=("MithrilHauberk_Armor", "MithrilHauberkDisplay"),
        model=model,
    )
