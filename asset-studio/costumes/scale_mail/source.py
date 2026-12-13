"""Build the Tier 3 Scale Mail on the shipped Barbarian bind."""

import json
from math import cos, pi, sin, tau
from pathlib import Path
import sys


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


SWATCHES = {
    "steel": (0, 1, .08, .75),
    "ridge": (0, 1, .07, .64),
    "rolled edge": (0, 1, .25, .70),
    "iron": (0, 0, .24, .92),
    "backing": (0, 7, .21, .74),
    "skin": (1, 1, .12, .61),
    "leather": (0, 7, .19, .79),
    "dark hide": (0, 7, .52, .94),
    "wear": (0, 4, .42, .91),
    "trim": (1, 1, .47, .83),
    "blue cloth": (2, 6, .65, .95),
}

# Each scale starts with a broad riveted edge and tapers around its raised central keel.
SCALE_OUTLINE = [(-.47,.50), (.47,.50), (.54,.27), (.43,-.22), (0,-.60), (-.43,-.22), (-.54,.27)]


def plate(wearable, name, zone, point, joint):
    """Build a closed scale whose hidden back follows the supporting garment."""
    border = [point(u, v, -.018) for u, v in SCALE_OUTLINE]
    outside = [point(u, v, .020 - .035 * v) for u, v in SCALE_OUTLINE]
    vertices = border + outside + [point(0,.22,.029), point(0,-.27,.041)]
    count = len(border)
    upper, lower = 2 * count, 2 * count + 1
    faces = [tuple(reversed(range(count)))]
    slots = ["iron"]
    for i in range(count):
        j = (i + 1) % count
        faces.append((i, j, j + count, i + count))
        slots.append("rolled edge")
    faces.extend([
        (7,8,upper), (8,9,upper), (9,10,lower,upper), (10,11,lower),
        (11,12,lower), (12,13,upper,lower), (13,7,upper),
    ])
    slots.extend(["steel", "steel", "steel", "steel", "ridge", "ridge", "ridge"])
    wearable.mesh(name, zone, vertices, faces, slots, [rigid(joint)] * len(vertices), crease=30)


def torso(wearable):
    chest, spine, hips = (rigid(name) for name in ("chest", "spine", "hips"))
    waist = [("chest", .33), ("spine", .67)]
    wearable.trunk("PaddedHarness", [
        (.407,.311,.310,.004), (.526,.345,.338,.002), (.717,.359,.352,-.008),
        (.935,.392,.355,-.008), (1.095,.391,.346,-.006), (1.203,.338,.302,0), (1.251,.180,.190,0),
    ], ["dark hide","dark hide","backing","backing","backing","backing","dark hide"],
        [hips,hips,spine,waist,chest,chest,chest])

    profile = [
        (.604,.337,.342,-.010), (.699,.358,.356,-.011), (.889,.402,.367,-.010),
        (1.094,.406,.357,-.010), (1.186,.367,.320,-.007), (1.214,.305,.276,-.003),
    ]
    rings = [[(x, y + shift, z) for x,y in outline(width, depth, 16, .80)] for z,width,depth,shift in profile]
    wearable.bands("ScaleBacking", "Torso", rings, ["dark hide","backing","backing","backing","iron","backing"],
                   [chest] * len(rings), crease=43)

    def backing_surface(angle, z, lift):
        index = next(i for i in range(len(rings)-1) if z <= profile[i+1][0])
        low, high = profile[index][0], profile[index+1][0]
        height_mix = (z - low) / (high - low)
        column = (angle % tau) * len(rings[0]) / tau
        a, b = int(column), (int(column)+1) % len(rings[0])
        across = column % 1
        xy = []
        for axis in range(2):
            left = rings[index][a][axis] * (1 - height_mix) + rings[index+1][a][axis] * height_mix
            right = rings[index][b][axis] * (1 - height_mix) + rings[index+1][b][axis] * height_mix
            xy.append(left * (1 - across) + right * across)
        return xy[0] + lift * sin(angle), xy[1] - lift * cos(angle), z

    # Install the low course first so the upper tips ride over the visible face of the next course.
    courses = [
        (.766,.635,.247,[-.62,0,.62]),
        (.910,.56,.260,[-.79,-.265,.265,.79]),
        (1.059,.675,.259,[-.64,0,.64]),
    ]
    for face, rotation in (("Chest", 0), ("Back", pi)):
        for row, (z, width, height, angles) in enumerate(courses, start=1):
            for column, angle in enumerate(angles, start=1):
                def point(u, v, lift):
                    return backing_surface(rotation + angle + width*u, z + height*v, lift)
                plate(wearable, f"{face}Scale{row}_{column}", "Torso", point, "chest")

    wearable.trunk("LeatherNeckBand", [
        (1.175,.351,.311,-.009), (1.199,.354,.317,-.009),
        (1.232,.314,.286,-.004), (1.257,.229,.221,0),
    ], ["dark hide","leather","leather","dark hide"], [chest] * 4)
    wearable.trunk("WideWarBelt", [
        (.516,.338,.345,0), (.538,.373,.375,-.005), (.625,.374,.371,-.007), (.651,.352,.351,0),
    ], ["dark hide","leather","wear","dark hide"], [hips]*4)
    wearable.relief("HammeredBeltClasp", "Torso", [
        (-.107,-.386,.630), (.102,-.386,.630), (.107,-.393,.555), (0,-.396,.527), (-.107,-.393,.555),
    ], "iron", "hips", "ridge", inset=.18, wall=.033)
    wearable.relief("DyedFrontFall", "Torso", [
        (-.089,-.379,.542), (.089,-.379,.542), (.126,-.399,.262),
        (0,-.406,.288), (-.126,-.399,.262),
    ], "blue cloth", "hips", "blue cloth", inset=.12, wall=.052)

    for sign, side, thigh in ((1,"Left","upperleg.l"),(-1,"Right","upperleg.r")):
        angles = [.31 + (pi-.58) * i/13 for i in range(14)]
        skirt, skin = [], []
        for z,width,depth,fold,amount in [
            (.554,.356,.355,0,0), (.448,.391,.377,.22,.03),
            (.312,.445,.409,.90,.17), (.275,.442,.411,1,.19)
        ]:
            skirt.append([(sign*width*sin(angle), -depth*cos(angle)+.006,
                           z+fold*(.045*cos(5*angle)+.038*sin(angle))) for angle in angles])
            skin.append([[("hips",1-amount),(thigh,amount)]]*len(angles))
        wearable.lined_cloth(side+"LeatherHipGuard", skirt, ["dark hide","leather","trim"],
                             skin, "dark hide", thickness=.091)


def limbs(wearable):
    for sign, side, suffix in ((1,"Left",".l"),(-1,"Right",".r")):
        shoulder_joint = "shoulder_cap" + suffix
        shoulder, upper, forearm, hand = (rigid(joint + suffix) for joint in
                                          ("shoulder_cap","upperarm","lowerarm","hand"))
        thigh, shin, foot = (rigid(joint + suffix) for joint in ("upperleg","lowerleg","foot"))
        elbow = [("upperarm"+suffix,.50),("lowerarm"+suffix,.50)]
        knee = [("upperleg"+suffix,.43),("lowerleg"+suffix,.57)]

        def arm(part, rows, slots, weights):
            rings = [[(sign*x,y+shift,z+1.1068) for y,z in outline(depth,height,10,.83)]
                     for x,depth,height,shift in rows]
            wearable.bands(side+part,"Limbs",rings,slots,weights)

        arm("UpperArm", [
            (.217,.137,.141,0), (.319,.155,.154,-.005), (.433,.135,.136,.009),
            (.493,.121,.120,.012), (.660,.100,.101,0),
        ], ["skin"]*5,[upper,upper,elbow,forearm,forearm])
        arm("HideWrap", [
            (.540,.118,.127,.010), (.589,.140,.139,.006), (.644,.133,.133,.002),
            (.713,.111,.115,0), (.759,.094,.094,0),
        ], ["dark hide","leather","wear","dark hide","dark hide"],[forearm]*5)
        arm("Glove", [
            (.742,.088,.091,0), (.798,.104,.112,0), (.906,.114,.105,-.010), (.949,.083,.081,-.010),
        ], ["dark hide","leather","dark hide","dark hide"],[hand]*4)

        # The saddle is tapered above the arm. All three scales are carried by the same shoulder hinge.
        pad = []
        for width,depth,z,x in [
            (.174,.207,1.134,.412), (.202,.226,1.163,.414), (.188,.214,1.219,.398),
            (.148,.181,1.286,.372), (.075,.104,1.327,.337),
        ]:
            pad.append([(sign*(x+a),b,z-.19*a) for a,b in outline(width,depth,10,.88)])
        wearable.bands(side+"ShoulderBacking","Limbs",pad,
                       ["dark hide","dark hide","backing","backing","leather"],[shoulder]*5)

        for number,(y0,reach,run,yspan,height) in enumerate([
            (-.133,.498,.243,.173,1.265), (.130,.493,.243,.173,1.264), (0,.434,.277,.245,1.327),
        ],start=1):
            def point(u,v,lift):
                x = reach - run*v
                y = y0 + yspan*u
                z = height + .35*run*v - .34*abs(y) - .18*abs(u)*yspan + lift
                return sign*x,y,z
            plate(wearable,side+f"ShoulderScale{number}","Limbs",point,shoulder_joint)

        def leg(part, rows, slots, weights):
            rings = [[(sign*.171+x,y+shift,z) for x,y in outline(width,depth,10,.82)]
                     for z,width,depth,shift in rows]
            wearable.bands(side+part,"Limbs",rings,slots,weights)

        leg("Trousers", [
            (.130,.098,.102,.005), (.231,.115,.112,.000), (.292,.123,.120,-.006),
            (.336,.121,.123,-.007), (.512,.135,.138,0),
        ], ["backing","dark hide","dark hide","dark hide","backing"],[shin,shin,knee,thigh,thigh])
        leg("StrappedBoot", [
            (.012,.119,.187,-.070), (.036,.133,.210,-.075), (.087,.127,.190,-.061),
            (.138,.107,.136,-.015), (.196,.116,.122,.005), (.236,.107,.113,.006),
        ], ["dark hide","leather","dark hide","wear","dark hide","leather"],[foot]*6)


def model(wearable):
    torso(wearable)
    limbs(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="barbarian",
        stem="scale_mail",
        swatches=SWATCHES,
        budgets={"Torso": 2100, "Limbs": 2100},
        names=("ScaleMail_Armor", "ScaleMailDisplay"),
        model=model,
    )
