"""Build the editable Gilded Full Plate and Greathelm on the shipped Knight bind."""

from math import cos, pi, sin
from pathlib import Path
import json
import sys

from mathutils import Vector


sys.path.insert(0, str(Path(__file__).resolve().parents[2]))

from blender.wearable import outline, rigid, run_job


# Atlas row, column and usable highlight-to-shadow interval for each region.
SWATCHES = {
    "steel": (0, 1, .07, .91),
    "pale steel": (1, 2, .07, .70),
    "gunmetal": (0, 1, .49, .95),
    "gold": (3, 1, .16, .83),
    "gold edge": (3, 1, .06, .51),
    "navy": (3, 2, .60, .95),
    "blue": (2, 6, .63, .95),
    "leather": (0, 7, .26, .86),
    "sole": (0, 7, .72, .95),
    "shadow": (0, 3, .89, .89),
}


def jewel(wearable, name, zone, x, y, z, width, height, color, bone=None):
    points = [(x, y, z + height), (x + width, y, z), (x, y, z - height), (x - width, y, z)]
    return wearable.relief(name, zone, points, color, bone, inset=.18, wall=.012)


def cuirass(wearable):
    chest_bone = rigid("chest")
    hips = rigid("hips")
    spine = rigid("spine")
    wearable.trunk("ArmingCoat", [
        (.39,.302,.296,-.008), (.51,.34,.31,-.01), (.72,.355,.325,-.014),
        (1.02,.365,.306,-.009), (1.211,.329,.267,-.002), (1.261,.185,.179,0),
    ], ["navy","navy","navy","blue","navy","navy"], [hips,hips,spine,chest_bone,chest_bone,chest_bone])
    wearable.trunk("Cuirass", [
        (.735,.349,.348,-.021), (.786,.358,.352,-.023), (.987,.406,.337,-.03),
        (1.115,.388,.31,-.025), (1.204,.285,.253,-.015), (1.239,.186,.178,0),
    ], ["gunmetal","steel","steel","pale steel","gunmetal","gunmetal"], [chest_bone]*6)
    wearable.trunk("Gorget", [
        (1.171,.199,.202,-.015), (1.194,.241,.232,-.017),
        (1.239,.219,.213,-.005), (1.263,.187,.185,0),
    ], ["gunmetal","gold","pale steel","pale steel"], [chest_bone]*4)
    wearable.trunk("ArticulatedFauld", [
        (.615,.367,.355,-.015), (.638,.382,.374,-.017), (.669,.364,.356,-.015),
        (.683,.364,.356,-.015), (.696,.377,.37,-.017), (.729,.368,.353,-.016),
        (.75,.34,.334,-.014),
    ], ["gunmetal","steel","gunmetal","pale steel","steel","gunmetal","gunmetal"], [spine]*7)
    wearable.trunk("LeatherBelt", [
        (.535,.335,.326,-.008), (.55,.354,.34,-.008), (.603,.351,.339,-.008),
        (.617,.333,.321,-.008),
    ], ["sole","leather","leather","leather"], [hips]*4)


def sunburst(wearable):
    wearable.relief("HeraldicShield", "Torso", [
        (-.142,-.349,1.091), (0,-.394,1.125), (.142,-.349,1.091), (.132,-.376,.958),
        (0,-.401,.849), (-.132,-.376,.958),
    ], "navy", "chest", "gold", inset=.095, wall=.067)
    jewel(wearable, "SunBoss", "Torso", 0,-.415,1.015,.047,.042,"gold edge","chest")
    for index in range(8):
        angle = index*pi/4
        vector = Vector((sin(angle), 0, cos(angle)))
        across = Vector((cos(angle), 0, -sin(angle)))
        center = Vector((0,-.417,1.015))
        points = [center+vector*.085, center+vector*.047+across*.009,
                  center+vector*.054, center+vector*.047-across*.009]
        wearable.relief(f"SunRay{index+1}", "Torso", points,"gold","chest",inset=.12,wall=.047)


def tassets(wearable):
    for side in (-1, 1):
        for index, z in enumerate((1.052,.997)):
            wearable.relief(f"CuirassFlute{side}_{index}", "Torso", [
                (side*.14,-.351,z+.052), (side*.329,-.249,z+.103),
                (side*.311,-.276,z+.064), (side*.155,-.364,z+.026),
            ], "pale steel","chest","steel",wall=.039)
        prefix = "Right" if side < 0 else "Left"
        wearable.relief(prefix+"Tasset", "Torso", [
            (side*.081,-.35,.546), (side*.329,-.264,.536), (side*.386,-.262,.379),
            (side*.285,-.306,.292), (side*.133,-.351,.315),
        ], "steel","hips","gold",inset=.13,wall=.074)
        wearable.relief(prefix+"TassetFlute", "Torso", [
            (side*.14,-.347,.511), (side*.248,-.333,.496), (side*.3,-.325,.384), (side*.231,-.355,.405),
        ], "pale steel","hips","steel",wall=.033)
    wearable.relief("BlueLivery", "Torso", [
        (-.082,-.372,.559), (.082,-.372,.559), (.113,-.365,.284), (0,-.367,.233),
        (-.113,-.365,.284),
    ], "navy","hips","gold",inset=.10,wall=.061)
    wearable.relief("Buckle", "Torso", [
        (-.081,-.376,.615), (.081,-.376,.615), (.081,-.376,.551), (-.081,-.376,.551),
    ], "leather","hips","gold edge",inset=.21,wall=.042)
    jewel(wearable, "BucklePin","Torso",0,-.399,.582,.019,.028,"gold","hips")


def arm(wearable, name, sign, rows, slots, skin):
    rings = [[(x*sign, y+offset, z+1.1068) for y,z in outline(depth,height,8,.85)]
             for x,depth,height,offset in rows]
    return wearable.bands(name,"Limbs",rings,slots,skin)


def limbs(wearable):
    for sign, side, suffix in ((1,"Left",".l"),(-1,"Right",".r")):
        upper = rigid("upperarm"+suffix)
        forearm = rigid("lowerarm"+suffix)
        hand = rigid("hand"+suffix)
        leg = rigid("upperleg"+suffix)
        shin = rigid("lowerleg"+suffix)
        foot = rigid("foot"+suffix)
        elbow = [("upperarm"+suffix,.52),("lowerarm"+suffix,.48)]
        knee = [("upperleg"+suffix,.44),("lowerleg"+suffix,.56)]

        arm(wearable, side+"Sleeve",sign,[
            (.238,.134,.139,0),(.305,.143,.144,0),(.448,.114,.116,.012),
            (.498,.121,.116,.013),(.699,.087,.088,0),(.766,.082,.078,0),
        ],["navy","navy","gunmetal","navy","navy","navy"],[upper,upper,elbow,forearm,forearm,forearm])
        arm(wearable, side+"Vambrace",sign,[
            (.484,.122,.126,.012),(.517,.15,.144,.009),(.68,.126,.139,0),(.748,.102,.109,0),
        ],["gunmetal","steel","gold","gold"],[forearm]*4)
        arm(wearable, side+"Gauntlet",sign,[
            (.752,.092,.099,0),(.802,.112,.117,0),(.91,.118,.111,-.007),(.952,.088,.084,-.004),
        ],["leather","gunmetal","steel","leather"],[hand]*4)

        def chausses(name,rows,slots,weights):
            rings=[[(sign*.171+x,y+shift,z) for x,y in outline(width,depth,8,.82)]
                   for z,width,depth,shift in rows]
            wearable.bands(side+name,"Limbs",rings,slots,weights)

        chausses("Breeches", [
            (.188,.11,.111,-.003),(.274,.133,.132,-.01),(.31,.133,.142,-.012),(.517,.139,.142,0),
        ],["navy","navy","navy","navy"],[shin,shin,knee,leg])
        chausses("Greave", [
            (.071,.098,.12,-.011),(.146,.134,.147,-.018),(.236,.126,.138,-.018),
            (.276,.11,.134,-.013),
        ],["gunmetal","steel","gold","gunmetal"],[shin]*4)
        wearable.relief(side+"KneeBoss","Limbs",[
            (sign*.17,-.17,.355),(sign*.292,-.159,.297),(sign*.169,-.185,.239),
            (sign*.055,-.16,.297),
        ],"pale steel","lowerleg"+suffix,"gold",wall=.049)
        chausses("Boot", [
            (.008,.122,.198,-.083), (.029,.132,.208,-.086), (.055,.137,.211,-.083),
            (.085,.131,.196,-.073), (.115,.116,.168,-.044), (.155,.102,.145,-.021),
        ], ["sole","gunmetal","steel","pale steel","steel","leather"], [foot]*6)


def pauldrons(wearable):
    for sign, side, suffix in ((1,"Left",".l"),(-1,"Right",".r")):
        shoulder = rigid("shoulder_cap"+suffix)
        for tier, (x, width, depth, low, tall) in enumerate([
            (.393,.221,.234,1.175,.217), (.456,.166,.209,1.108,.115), (.535,.122,.174,1.064,.101),
        ]):
            rings=[]
            for rx, ry, h, shift in [
                (.9,.91,0,0),(1,1,.013,0),(.975,.985,.028,0),
                (.77,.82,tall*.65,-.036),(.34,.53,tall,-.069),
            ]:
                rings.append([(sign*(x+dx+shift),dy,low+h-dx*.19)
                              for dx,dy in outline(width*rx,depth*ry,8,.9)])
            wearable.bands(f"{side}Pauldron{tier+1}","Limbs",rings,
                  ["gunmetal","gold","steel","pale steel","steel"],[shoulder]*5)


def greathelm(wearable):
    zone="Greathelm"
    rows=[
        (.233,.472,.466,.01),(.278,.523,.504,.004),(.51,.545,.52,.007),
        (.681,.532,.524,.006),(.866,.471,.456,.008),
        (1.008,.328,.341,.019),(1.06,.099,.108,.027),
    ]
    wearable.trunk("CrownShell",rows,
          ["gunmetal","steel","steel","steel","pale steel","steel","pale steel"],None,zone)

    def visor(name, xs, rows, slots, wall=.035):
        """Keep the visor's ridge and cheek planes faceted across its width."""
        front = [(x,y,z) for heights,depths in rows for x,y,z in zip(xs,depths,heights,strict=True)]
        vertices=front+[(x,y+wall,z) for x,y,z in front]
        n=len(front)
        stride=len(xs)
        faces=[]
        colors=[]
        for row in range(len(rows)-1):
            for j in range(stride-1):
                a=row*stride+j
                faces.append((a,a+1,a+stride+1,a+stride))
                colors.append(slots[row])
                faces.append((a+n,a+n+stride,a+n+stride+1,a+n+1))
                colors.append(slots[row])
        boundary=list(range(stride))
        boundary += [i*stride+stride-1 for i in range(1,len(rows))]
        boundary += list(range(n-2,n-stride-1,-1))
        boundary += [i*stride for i in range(len(rows)-2,0,-1)]
        for a,b in zip(boundary,boundary[1:]+boundary[:1]):
            faces.append((b,a,a+n,b+n))
            colors.append(slots[0])
        wearable.mesh(name, zone, vertices, faces, colors, crease=32)
    x=(-.502,-.392,-.239,0,.239,.392,.502)
    visor("VisorShadow",x,[
        ((.417,.437,.458,.462,.458,.437,.417),(-.231,-.405,-.498,-.563,-.498,-.405,-.231)),
        ((.665,.650,.644,.648,.644,.650,.665),(-.23,-.404,-.517,-.576,-.517,-.404,-.23)),
    ],["shadow"])
    bevor = [
        ((.228,.147,.102,.012,.102,.147,.228),(-.209,-.376,-.477,-.613,-.477,-.376,-.209)),
        ((.269,.201,.157,.071,.157,.201,.269),(-.233,-.396,-.499,-.649,-.499,-.396,-.233)),
        ((.534,.518,.526,.541,.526,.518,.534),(-.258,-.443,-.559,-.693,-.559,-.443,-.258)),
        ((.572,.567,.562,.573,.562,.567,.572),(-.241,-.426,-.545,-.677,-.545,-.426,-.241)),
    ]
    visor("Bevor", x, bevor, ["gold", "steel", "pale steel"])
    visor("Brow",x,[
        ((.636,.616,.604,.606,.604,.616,.636),(-.236,-.416,-.535,-.661,-.535,-.416,-.236)),
        ((.667,.651,.655,.688,.655,.651,.667),(-.246,-.432,-.553,-.672,-.553,-.432,-.246)),
        ((.729,.716,.729,.826,.729,.716,.729),(-.216,-.397,-.518,-.571,-.518,-.397,-.216)),
    ],["gold edge","steel"])
    visor("NapeGuard", (-.44, -.295, 0, .295, .44), [
        ((.246,.227,.217,.227,.246),(.295,.425,.493,.425,.295)),
        ((.274,.253,.243,.253,.274),(.305,.449,.52,.449,.305)),
        ((.338,.323,.316,.323,.338),(.303,.446,.525,.446,.303)),
    ], ["gold", "gunmetal"], wall=-.038)

    def vent_point(px, z):
        """Seat a vent on the sloping front panel in its own local depth."""
        segment = next(i for i in range(len(x) - 1) if x[i] <= px <= x[i + 1])
        across = (px - x[segment]) / (x[segment + 1] - x[segment])

        def sample(values):
            return values[segment] * (1 - across) + values[segment + 1] * across

        lower, upper = bevor[1:3]
        lower_z, upper_z = sample(lower[0]), sample(upper[0])
        height = (z - lower_z) / (upper_z - lower_z)
        y = sample(lower[1]) * (1 - height) + sample(upper[1]) * height
        return px, y - .008, z

    for sign in (-1, 1):
        for index in (1,2,3):
            center = sign * (.034 + index * .081)
            z=.299+index*.038
            wearable.relief(f"BreathingVent{sign}_{index}",zone,[
                vent_point(center - .016, z + .071), vent_point(center + .015, z + .081),
                vent_point(center + .022, z - .054), vent_point(center - .009, z - .065),
            ],"shadow",inset=.10,wall=.032)
        side="Right" if sign < 0 else "Left"
        wearable.relief(side+"TemplePlate",zone,[
            (sign*.419,-.401,.5),(sign*.522,-.26,.434),(sign*.545,-.194,.239),
            (sign*.469,-.302,.147),(sign*.431,-.402,.217),
        ],"gunmetal",edge="gold",inset=.16,wall=.052)
        jewel(wearable, side+"VisorPin",zone,sign*.46,-.366,.471,.030,.033,"gold edge")


def crest(wearable):
    zone = "Greathelm"
    for sign in (-1, 1):
        side = "Right" if sign < 0 else "Left"
        crest = []
        for z, center_x, y, width, raise_by in [
            (.687,.063,-.542,.049,.026), (.793,.068,-.48,.049,.053),
            (.915,.072,-.416,.047,.066), (1.036,.073,-.247,.042,.061),
            (1.11,.073,-.123,.021,.018),
        ]:
            crest.append([
                (sign*(center_x-width), y+.037, z-.01),
                (sign*(center_x-width*.32), y-raise_by, z+.017),
                (sign*(center_x+width), y-raise_by*.36, z),
                (sign*(center_x+width*.83), y+.047, z-.018),
            ])
        wearable.bands(side+"Crest", zone, crest, ["gold","gold","gold edge","gold edge","gold"])


def model(wearable):
    cuirass(wearable)
    sunburst(wearable)
    tassets(wearable)
    limbs(wearable)
    pauldrons(wearable)
    greathelm(wearable)
    crest(wearable)


if __name__ == "__main__":
    run_job(
        json.loads(Path(sys.argv[-1]).read_text()),
        donor="knight",
        stem="gilded_full_plate",
        swatches=SWATCHES,
        budgets={"Torso": 1500, "Limbs": 3500, "Greathelm": 1200},
        helmet="Greathelm",
        names=("GildedFullPlate_Armor", "GildedFullPlateDisplay", "GildedGreathelmWorn", "GildedGreathelmDisplay"),
        model=model,
    )
