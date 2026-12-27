"""Original heroic, royal and monster shields with reusable raised heraldry.

Color quarters partition the existing face; they are never overlaid paint meshes.
Emblems have real thickness and overlap their structural supports.
"""

import numpy as np
import manifold3d as mf
from core import kit
from items.solid import Assembly, polygon, tube, welded
from prefabs.details.heraldry import crown, lily

HEROIC_KINDS=('heroic_quarters','heroic_sun','wood_simple','iron_tower','royal_crown','royal_lily')
COLORS={'azure':[36,111,177],'ivory':[218,211,184],'crimson':[151,42,43],
        'purple':[92,47,123],'gold':[181,133,51],'pale_wood':[156,111,62]}
MATERIALS={name:{'metallic':0,'roughness':.88,'crease':52} for name in COLORS}
MATERIALS['gold']={'metallic':.50,'roughness':.36,'crease':45}


def outline_for(kind):
    if kind=='iron_tower':return np.array([(-.30,.88),(.30,.88),(.36,.80),(.36,-.80),(.29,-.88),(-.29,-.88),(-.36,-.80),(-.36,.80)])
    if kind=='wood_simple':return np.array([(-.31,.39),(.32,.44),(.34,-.22),(.22,-.39),(-.02,-.48),(-.26,-.38),(-.34,-.22)])
    if kind=='royal_crown':return np.array([(0,.68),(.38,.53),(.40,.28),(.32,-.18),(.16,-.56),(0,-.77),(-.16,-.56),(-.32,-.18),(-.40,.28),(-.38,.53)])
    if kind=='royal_lily':return np.array([(0,.63),(.24,.59),(.43,.42),(.36,.19),(.43,-.03),(.29,-.42),(0,-.61),(-.29,-.42),(-.43,-.03),(-.36,.19),(-.43,.42),(-.24,.59)])
    return np.array([(-.42,.44),(-.17,.48),(0,.54),(.17,.48),(.42,.44),(.37,.17),(.43,-.02),(.30,-.32),(0,-.62),(-.30,-.32),(-.43,-.02),(-.37,.17)])


def heroic_shield(design):
    from items.shieldcraft import section,extrude,finish,fastener,rear_grip,apply_wear
    from prefabs.details.construction import timber_plank
    kind=design['kind'];outline=outline_for(kind);outer=section(outline);inner=outer.offset(-.048)
    a=Assembly()
    if kind=='heroic_quarters':
        # The four volumes exactly partition one plate, with identical face Z.
        for sx,sy,slot in [(-1,1,'azure'),(1,1,'ivory'),(-1,-1,'ivory'),(1,-1,'azure')]:
            region=outer.offset(-.020) ^ section([(0,0),(sx,0),(sx,sy),(0,sy)])
            if not region.is_empty():a.add(extrude(region,.075),slot)
    elif kind=='wood_simple':
        a.add(extrude(outer,.045,-.014),'wood')
        clip=extrude(outer.offset(-.008),.25)
        for i,x in enumerate([-.27,-.135,0,.135,.27]):
            board=timber_plank(.132,1.1,.055,.004,i*.8);board.verts += [x,0,.022]
            v,f=welded(board.verts,board.faces)
            part=mf.Manifold(mf.Mesh(np.asarray(v,np.float32),np.asarray(f,np.uint32))) ^ clip
            if not part.is_empty():a.add(part,'pale_wood' if i==1 else 'wood')
        a.parts=[apply_wear(mf.Manifold.batch_boolean(a.parts,mf.OpType.Add),a,'timber',True)]
        # The rear cross braces and handle are wood joinery, not metal fasteners.
        for y in [-.23,.22]:a.add(kit.bevel_box((.57,.073,.052),.01,'wood',center=(0,y,-.040)),'wood')
        for x in [-.22,.22]:
            for y in [-.23,.22]:fastener(a,x,y,.057,'wood_dark',.023)
        for x in [-.13,.13]:a.add(tube((x,0,-.025),(x,0,-.15),.032,10),'wood')
        a.add(tube((-.15,0,-.15),(.15,0,-.15),.034,12),'wood_dark')
        return finish(a,mf.Manifold.batch_boolean(a.parts,mf.OpType.Add),'v',outline,design.get('fold_degrees',22))
    else:
        body_slot={'heroic_sun':'crimson','iron_tower':'wood_dark','royal_crown':'azure','royal_lily':'purple'}[kind]
        a.add(extrude(outer.offset(-.020),.075),body_slot)
    a.add(extrude(outer-inner,.115),'iron' if kind in ('heroic_quarters','iron_tower') else 'gold')
    if kind=='heroic_sun':
        theta=np.arange(24)*np.pi/12
        radius=np.where(np.arange(24)%2,.135,.215)
        star=np.column_stack([np.cos(theta)*radius,np.sin(theta)*radius])
        a.add(extrude(section(star),.030,.043),'gold')
        a.add(mf.Manifold.sphere(1,16).scale((.094,.094,.034)).translate((0,0,.060)),'gold')
    elif kind=='royal_crown':
        emblem=crown(.42);emblem.verts += [0,.09,.043];a.add(emblem,'gold')
        # A heraldic chevron is a forged appliqué rather than painted strips.
        a.add(polygon([(-.29,-.16),(0,-.39),(.29,-.16),(.27,-.09),(0,-.30),(-.27,-.09)],.025).translate((0,0,.043)),'gold')
    elif kind=='royal_lily':
        emblem=lily(.63);emblem.verts += [0,.03,.043];a.add(emblem,'gold')
    elif kind=='iron_tower':
        for y in [-.53,0,.53]:
            band=polygon([(-.32,y-.07),(.32,y-.07),(.32,y+.06),(-.32,y+.08)],.045).translate((0,0,.047))
            a.add(band,'iron')
            for x in [-.17,.17]:a.add(kit.stud(.060,.061,'steel',4).moved(kit.Frame((x,y,.061),[1,0,0],[0,1,0],[0,0,1])),'steel')
    for i,(x,y) in enumerate(outline*.94):
        if i%2==0:fastener(a,float(x),float(y),.059,'steel' if kind=='heroic_quarters' else 'gold' if kind!='iron_tower' else 'iron',.021)
    rear_grip(a)
    flat=mf.Manifold.batch_boolean(a.parts,mf.OpType.Add)
    return finish(a,flat,'rectangle' if kind=='iron_tower' else 'v',outline,design.get('fold_degrees',22))
