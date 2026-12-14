"""Additional wings for the guild merchant's full-width stall, Blender 5.3.

blender -b --factory-startup --python-exit-code 1 -P build_wings.py [-- --preview]

HallMerchantWingWest is the stair-side antiques hutch, Council astrolabe and
candlesticks above a travelling merchant's wares and woven goods.
HallMerchantWingEast displays actual tools in three plain raised velvet bays.
These meshes contain no input targets, labels, lights, textures or colliders.
Both have a bottom/centre origin, face Unity +Z, and share a 2.41 x .42 m
footprint. East display shelf top y=1.16, centres x=(-.735,0,.735), z=.015.
Coordinates in the drawing helpers are (x, front, height), in metres.
"""
import sys
from math import cos, pi, sin, tau
from random import Random
from pathlib import Path

import bpy
from mathutils import Vector

# Keep the generation directory clean of intermixed Python caches.
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
import build_stall as shared

from build_stall import (
    UM, WA, OA, HO, IR, BR, AU, LG, TE, CL, LI,
    box, plate, loft, lathe, ring, nail, gem, strip, alembic, ledger, scroll,
)

CU, EG, MB = 'Copper', 'Eggshell', 'Midnight'
shared.PALETTE.update({CU:'BA673D', EG:'CDCBB0', MB:'313A51'})
slots = (-.735,0,.735)


def tube(name, color, pts, radii, *, n=7, axis=(0,0,1), loop=False):
    lines = []
    axes = [Vector(p) for p in pts]
    N = len(pts)
    ref = Vector(axis)
    for k, v in enumerate(axes):
        if loop:
            a,b = axes[(k-1)%N],axes[(k+1)%N]
        else:
            a,b = axes[max(0,k-1)],axes[min(k+1,N-1)]
        d = (b-a).normalized()
        u = ref.cross(d).normalized()
        if u.length < .0001:
            u = Vector((0,1,0)).cross(d).normalized()
        w = d.cross(u)
        r = radii[k] if isinstance(radii, (tuple,list)) else radii
        lines.append([tuple(v+r*(u*cos(tau*i/n)+w*sin(tau*i/n))) for i in range(n)])
    loft(name,color,lines,looped=loop)


def arcband(name, color, x, d, h, r, width, angle0, angle1, n, bevel=0, aspect=1.):
    out, inner = [], []
    for i in range(n+1):
        a=angle0+(angle1-angle0)*i/n
        out.append((x+r*cos(a),h+aspect*r*sin(a)))
        inner.append((x+(r-width)*cos(a),h+aspect*(r-width)*sin(a)))
    plate(name,color,out+inner[::-1],d-.009,d+.009,bevel)


def pottery(name, x,d,h,w,t,shell, outer=BR, *, handles=False):
    p = [(0,.56),(.021,.69),(.127,.82),(.301,1.),(.478,.97),(.576,.81),
         (.654,.62),(.758,.49),(.863,.52),(.889,.64),(.948,.64),(.987,.59)]
    lathe(name,shell,x,d,h,[(a*t,b*w) for a,b in p],12)
    lathe(name,outer,x,d,h+t*.860,[(0,w*.579),(.021,w*.658),(.037,w*.626)],12)
    lathe(name,outer,x,d,h+t*.285,[(0,w*1.003),(t*.105,w*.999)],12)
    lathe(name,HO,x,d,h+t*.95,[(0,w*.50),(.027,w*.536),(.031,w*.49)],9)
    if handles:
        for s in (-1,1):
            pts=[(x+s*w*a,d+.003,h+t*b) for a,b in
                 [(.53,.835),(.83,.852),(1.08,.765),(1.13,.628),(1.01,.50)]]
            tube(name,shell,pts,.013,axis=(0,1,0))


def crate(name,x,d,h,w=.44,depth=.281,z=.286,shade=OA):
    box(name,WA,x,d,h+.5*z,w,depth,z,.007)
    for i in range(3):
        box(name,shade if i%2 else HO,x,d+depth/2+.004,h+(i+.5)*z/3,
            w-.012,.021,z/3-.004,.004)
    for s in (-1,1):
        box(name,UM,x+s*(w/2-.037),d,h+z/2,.052,depth+.052,z+.004,.004)
        for t in (.12,.86):
            nail(name,x+s*(w/2-.037),d+depth/2+.027,h+t*z,.011)
    # Sliding hand-hold set into the middle board rather than a printed mark.
    box(name,UM,x,d+depth/2+.017,h+z*.57,.122,.005,.023,.0019)
    box(name,HO,x,d+depth/2+.018,h+z*.515,.135,.009,.013,.003)


def embroidered_bolt(name,x,d,h,w,depth,t,shade):
    section = [(-.5,-.31),(-.48,-.45),(-.36,-.5),(.32,-.5),(.48,-.38),
               (.50,-.10),(.47,.24),(.35,.48),(-.37,.495),(-.48,.32)]
    loops = [[(x+w*a, d+depth*b+k*.018,h+t*(c+.5)) for b,c in section]
             for a,k in ((-.5,-.28),(-.47,-.16),(-.04,0),(.47,.32),(.5,.38))]
    loft(name,shade,loops)
    # Tied warp belt crosses the bolt over the front fold.
    for s in (-1,1):
        box(name,BR,x+s*w*.33,d+depth*.484,h+t*.45,.036,.013,t*.52,.002)
        box(name,WA,x+s*w*.33,d+.006,h+t*.995,.032,depth*.941,.008,.003)
    for i in range(3):
        j = x+(i-1)*w*.167
        gem(name,LI,j,d+depth*.48-.001,h+t*.45,.034,.042)


def lantern(name,x,d,y,r=.073,shade=BR):
    # Amber glass enclosed by four ribs and a smoke cap, neither lit nor named as sale stock.
    lathe(name,IR,x,d,y,[(0,r*.78),(.012,r),(.029,r),(.040,r*.83)],8,phase=pi/8)
    lathe(name,AU,x,d,y+.035,[(0,r*.72),(.104,r*.68)],8,phase=pi/8)
    for s in (-1,1):
        for t in (-1,1):
            box(name,shade,x+s*r*.61,d+t*r*.61,y+.084,.018,.018,.111,.002)
    lathe(name,shade,x,d,y,[(.13,r*.83),(.14,r),(.155,r),(.168,r*.21)],8,phase=pi/8)
    ring(name,shade,x,d,y+.179,r*.24,.006)


def courier_horn(x,d,h):
    n = "07 | Bronze courier's horn"
    pts = [(x+dx,d+dy,h+dz) for dx,dy,dz in
           [(-.243,0,.215),(-.178,0,.106),(-.088,-.007,.054),
            (.011,.004,.046),(.111,.018,.089),(.151,.038,.161)]]
    tube(n,CU,pts,[.021,.029,.040,.053,.060,.081],axis=(0,1,0),n=11)
    end = Vector(pts[-1])
    vector = (end-Vector(pts[-2])).normalized()
    u=vector.cross(Vector((0,-1,0))).normalized()
    v=u.cross(vector)
    arc=[vector*0.+u*cos(tau*i/14)+v*sin(tau*i/14) for i in range(14)]
    loft(n,BR,[[tuple(end+vector*a+direction*r) for direction in arc]
               for a,r in [(-.013,.079),(.008,.088),(.015,.082),
                           (.015,.066),(.005,.066),(-.009,.070)]],looped=True)
    loft(n,UM,[[tuple(end+vector*a+direction*r) for direction in arc]
               for a,r in [(-.004,.068),(-.001,.068)]])
    for xx,zz in [(x-.143,h+.066),(x+.100,h+.052)]:
        lathe(n,UM,xx,d+.001,h,[(0,.033),(.009,.045),(.018,.031),(zz-h,.022)],7)


def astrolabe(x,d,h):
    n = "05 | Astrolabe and stand"
    lathe(n,WA,x,d,h,[(0,.095),(.016,.11),(.039,.10),(.068,.05),
                     (.12,.033),(.143,.053)],12)
    box(n,IR,x,d,h+.25,.033,.036,.24,.004)
    y=h+.323
    lathe(n,BR,x,d,y,[(-.028,.164),(-.018,.175),(.017,.179),(.028,.168)],18,face=True)
    lathe(n,LG,x,d+.027,y,[(0,.151),(.006,.151)],18,face=True)
    arcband(n,AU,x,d+.040,y,.135,.009,.10,.10+tau-.002,24)
    for k in range(12):
        a=pi*k/6
        r=.141-k%3*.006
        strip(n,AU,(x+(r-.015)*cos(a), y+(r-.015)*sin(a)),(x+r*cos(a),y+r*sin(a)),
              d+.039,.012,.005)
    plate(n,AU,[(x-.136,y-.087),(x+.011,y+.009),(x+.104,y+.126),
                 (x+.025,y-.018)], d+.047,d+.056)
    for a,b in ((0,0),(.058,.083),(-.079,-.098)):
        nail(n,x+a,d+.056,y+b,.014)
    ring(n,BR,x,d+.014,h+.51,.028,.008)


def red_bag(x,d,h,r=.072):
    n = "06 | Drawstring pouches"
    lathe(n,CL,x,d,h,[(0,r*.64),(.017,r*.88),(.045,r),(.111,r*.72),
          (.132,r*.42),(.151,r*.54),(.159,r*.58),(.164,r*.26)],9,phase=.13)
    lathe(n,LI,x,d,h+.116,[(0,r*.52),(.014,r*.51)],8)
    for s in (-1,1):
        tube(n,LI,[(x+s*a,d+b,h+c) for a,b,c in
                  [(.014,.027,.124),(.031,.048,.129),(.042,.059,.101),
                   (.048,.058,.071)]],.005,axis=(0,1,0),n=5)
    gem(n,BR,x,d+r*.95,h+.057,.036,.041)


def woven(x,d,h,t,r):
    n = "08 | Wicker-bound bales"
    lathe(n,HO,x,d,h,[(0,r*.83),(.014,r*.90),(t*.44,r),(t*.84,r*.92),
                     (t*.89,r*.94),(t*.97,r*.95),(t,r*.73)],14,phase=pi/14)
    for y in (.21,.39,.57,.81,.93):
        lathe(n,WA if y in (.21,.93) else OA,x,d,h+y*t,
              [(0,r*(1.002 if y in (.39,.57) else .942)),(.012,r*(1.002 if y in (.39,.57) else .950))],
              14,phase=pi/14)
    for a in (tau*k/14 for k in range(14)):
        p=[(x+r*f*cos(a),d+r*f*sin(a),h+t*y) for f,y in
           ((.85,.04),(.96,.23),(1.006,.46),(.962,.67),(.961,.94))]
        tube(n,WA,p,.006,n=5,axis=(0,1,0))
    ring(n,UM,x,d+r*.94,h+t*.75,.021,.005)


def arch_slot(name,color,x,h,span,thresh,d1,d2):
    # Flat fabric backplate topped by a modest riven-oak arch.
    rise = span*.25
    border = [(x-span/2,thresh),(x+span/2,thresh)]
    border += [(x+span*.5*cos(i*pi/10),h+rise*sin(i*pi/10)) for i in range(11)]
    plate(name,color,border,d1,d2,.0018)
    return border


def common_frame(east):
    n = "01 | Full-width mortised frame"
    # Continuous to the central hutch with flush feet and separated bevels.
    box(n,UM,0,-.19,1.045,2.35,.04,2.09,.004)
    box(n,WA,0,0,.068,2.41,.405,.136,.008)
    box(n,HO,0,0,.118,2.401,.414,.036,.006)
    for s in (-1,1):
        x=s*1.140
        box(n,WA,x,0,1.062,.114,.363,2.124,.007)
        box(n,OA,x,.154,1.110,.103,.041,2.009,.005)
        box(n,UM,x,0,.075,.13,.42,.15,.007)
        for y in (.136,.542,1.104,1.822,2.099):
            box(n,IR,x,.161,y,.113,.057,.060,.004)
            nail(n,x,.191,y,.013)
        for y in (.315,.812,1.48,1.967):
            gem(n,WA,x,.176,y,.074,.265)
            gem(n,BR,x,.183,y,.045,.177)
            gem(n,AU,x,.188,y,.017,.063)
    for y,t,depth,c in [(1.085,.086,.374,WA),(1.141,.038,.394,HO),
                         (1.802,.082,.380,WA),(1.850,.034,.400,OA),
                         (2.104,.051,.378,WA),(2.139,.032,.410,HO)]:
        box(n,c,0,0,y,2.17,depth,t,.005)
    box(n,BR,0,.195,1.153,2.157,.018,.011,.003)
    for x in (-.366,.365):
        box(n,WA,x,-.041,.582,.054,.282,.883,.005)
        box(n,HO,x,.114,.582,.057,.033,.893,.004)
        nail(n,x,.135,.193,.010)
    # A crown of notched oak wedges and decorative brass leaves, not signage.
    n = "02 | Carved baldachin"
    h = 2.245 if east else 2.359
    local=[(-1.16,2.15),(-1.115,2.199),(-.745,2.193),(-.575,2.213),
           (-.394,2.179),(-.193,h-.095),(-.061,h-.018),(0,h)]
    outline = local+[(-x,y) for x,y in local[-2::-1]]+[(1.155,2.085),(-1.155,2.085)]
    plate(n,WA,outline,-.11,.106,.003)
    border=[(-1.055,2.165),(-.72,2.163),(-.583,2.186),(-.401,2.156),(-.176,h-.124),(0,h-.039)]
    leaves = list(zip(border[:-1],border[1:]))
    for a,b in leaves:
        for s in (-1,1):
            if abs(a[1]-b[1]) > .080:
                continue
            strip(n,BR,(s*a[0],a[1]),(s*b[0],b[1]),.106,.013,.006)
    medallion = h - .048
    lathe(n,IR,0,.112,medallion,[(0,.037),(.012,.037)],10,face=True)
    gem(n,AU,0,.129,medallion,.052,.060)
    gem(n,LG if east else CL,0,.135,medallion,.027,.033)
    # Rows of rivets and small angled marquetry hide connector seams.
    for i,x in enumerate((-1.02,-.67,-.34,.34,.67,1.02)):
        gem(n,BR,x,.201,1.800,.058,.028)
        nail(n,x,.201,1.086,.008)
        if i%2:
            gem(n,HO,x,.124,2.104,.092,.027)


def uprights():
    n='03 | Open velvet sales bays'
    for x in slots:
        # The arch is only relief on the back wall, leaving the actual tool shape clear.
        arch_slot(n,LG,x,1.665,.682,1.157,-.17,-.144)
        arch_slot(n,MB,x,1.657,.635,1.157,-.145,-.140)
        for s in (-1,1):
            a=x+s*.328
            box(n,TE,a,-.154,1.400,.020,.045,.475,.003)
            gem(n,BR,a,-.131,1.587,.013,.092)
        box(n,IR,x,-.144,1.772,.489,.018,.026,.003)
    for x in (-.365,.369):
        box(n,WA,x,-.039,1.465,.040,.283,.605,.004)
        box(n,HO,x,.109,1.47,.042,.039,.595,.006)
        for y in (1.215,1.716):
            gem(n,BR,x,.130,y,.029,.048)


def east():
    common_frame(True)
    uprights()
    n='04 | Wool, cargo and stoneware'
    crate(n,-.756,-.007,.137,.516,.274,.344)
    crate(n,-.757,-.026,.487,.443,.245,.268,WA)
    box(n,MB,-.737,-.009,.862,.556,.348,.05,.006)
    box(n,BR,-.737,.162,.859,.442,.017,.021,.003)
    for x,d,h,w,z in ((-.903,-.019,.892,.127,.125),(-.787,.073,.892,.086,.095),
                      (-.663,-.002,.892,.126,.120),(-.536,.041,.893,.077,.094)):
        alembic(x,d,h,z,w*.454,(LG if x>-.78 else CL))
    for y,w,c in ((.138,.555,CL),(.261,.604,LG),(.384,.536,LI),(.507,.454,TE),
                  (.630,.364,CL),(.753,.323,MB)):
        embroidered_bolt(n,.014,-.002,y,w,.325,.119,c)
    red_bag(-.112,.024,.870,.063)
    woven(.101,-.041,.870,.163,.092)
    pottery(n,.556,-.027,.135,.101,.448,LG,BR,handles=True)
    pottery(n,.825,-.033,.135,.165,.563,EG,CU,handles=True)
    pottery(n,.955,.077,.135,.079,.249,CL,BR)
    box(n,WA,.755,0,.768,.610,.367,.062,.003)
    tube(n,CU,[(.607,.037,.885),(.543,.045,.897),(.508,.041,.951),(.485,.039,1.009)],
         [.031,.028,.022,.020],n=7,axis=(0,1,0))
    lathe(n,CU,.694,.023,.799,[(0,.104),(.027,.122),(.091,.129),(.145,.099),
          (.21,.061),(.211,.047),(.169,.044)],12)
    tube(n,BR,[(.778,.047,.984),(.824,.081,.994),(.897,.078,.967),(.906,.057,.884),
               (.803,.047,.843)],.013,n=7,axis=(0,1,0))
    for x,d,y,r,t,c in ((.967,-.015,.798,.07,.199,LG),(.959,.109,.800,.046,.115,LI),
                        (.477,-.019,.798,.042,.143,CL)):
        alembic(x,d,y,t,r,c)
    top=1.867
    lantern('05 | Lantern and sealed travel jars',-.79,.037,top,.074,CU)
    for x,d,t,r,c in ((-.98,-.034,.202,.064,MB),(-.565,-.043,.206,.079,LG),
                       (-.385,.054,.117,.056,EG),(.266,.043,.143,.050,CL),
                       (.402,-.011,.177,.069,TE),(.522,.063,.111,.048,MB)):
        alembic(x,d,top,t,r,c)
    for x in (-.142,-.033,.076):
        scroll(x,-.097,top+.050,.047)
    for z,w,c in ((top,.477,LG),(top+.089,.42,CL)):
        embroidered_bolt('06 | Top linens',.815,.018,z,w,.311,.086,c)


def west():
    common_frame(False)
    n = '03 | Velvet antiquities niches'
    for x,c in zip(slots,(LG,MB,LG)):
        arch_slot(n,c,x,1.648,.682,1.157,-.171,-.127)
        # Repeat the arch in gold only as a thin inset decoration.
        arcband(n,BR,x,-.124,1.610,.319,.014,0,pi,12,aspect=.42)
        for s in (-1,1):
            box(n,WA,x+s*.326,-.140,1.403,.021,.047,.470,.004)
            gem(n,BR,x+s*.326,-.113,1.31,.012,.111)
    # Decorative archaeology and weights, no dummy items in the real sales bays.
    astrolabe(0,-.016,1.16)
    courier_horn(.732,-.024,1.16)
    lathe('07 | Bronze courier\'s horn',WA,.595,-.029,1.16,
          [(0,.050),(.019,.06),(.035,.045)],10)
    lathe('07 | Bronze courier\'s horn',WA,.829,-.037,1.16,
          [(0,.046),(.019,.055),(.035,.039)],10)
    pottery('04 | Imperial pottery',-.740,-.032,1.16,.131,.425,TE,BR,handles=True)
    red_bag(-.516,.042,1.161,.065)
    lathe('04 | Imperial pottery',IR,-.967,-.011,1.16,
          [(0,.065),(.012,.074),(.039,.067),(.095,.055),(.099,.041),(.064,.035)],10)
    for x in (-.233,.219):
        scroll(x,-.101,1.209,.046)
    n='09 | Counterweights, map cases, and rugs'
    for y,w,c in ((.139,.622,MB),(.238,.551,CL),(.337,.525,TE),(.436,.459,LG),
                  (.535,.391,WA)):
        embroidered_bolt(n,-.734,-.004,y,w,.342,.096,c)
    for x in (-.920,-.80,-.68,-.56):
        scroll(x,-.107,.685,.060)
    for x in (-.841,-.732,-.618):
        scroll(x,-.107,.79,.055)
    woven(-.204,-.017,.138,.354,.121)
    woven(.078,-.017,.138,.451,.147)
    woven(-.178,-.015,.503,.299,.138)
    crate(n,.138,-.045,.584,.318,.252,.295,WA)
    pottery(n,.544,-.036,.136,.107,.339,EG,CU,handles=True)
    pottery(n,.931,-.037,.137,.090,.459,TE,BR,handles=True)
    box(n,WA,.73,.006,.430,.38,.306,.540,.004)
    for xi in (.597,.678,.76,.841):
        ledger(xi,-.012,.700,.080,.309-abs(.73-xi)*.35,(CL,TE,UM,LG)[int((xi-.590)*12)])
    for y,w in ((.25,.382),(.512,.375),(.646,.375)):
        box(n,BR,.731,.160,y,w,.031,.035,.004)
    for x,d in ((.452,.025),(.975,.027)):
        red_bag(x,d,.8,.070)
        tube(n,LI,[(x-.018,d+.018,.919),(x-.018,d+.020,.963),
                   (x+.012,d+.007,1.014),(x+.010,d-.005,1.049)],.004,n=5,
             axis=(0,1,0))
    top=1.867
    for x,d,h,t,c in ((-.825,.014,top,.177,TE),(-.659,.012,top,.184,CL),
                      (-.501,.009,top,.146,MB),(.479,-.003,top,.172,LG),
                      (.672,.021,top,.178,TE)):
        pottery(n,x,d,h,.063,t,c,BR)
    lantern('10 | Hooded lantern and papers',.881,.029,top,.081)
    for x in (-.331,-.220,-.111):
        scroll(x,-.108,top+.045,.048)
    for x in (.128,.235,.345):
        scroll(x,-.096,top+.042,.041)


def check_bays(obj):
    # Brute-force geometric guard so later decoration edits cannot occupy product space.
    # Filter triangles using the same coordinate convention as the advertised Unity slots.
    for f in obj.data.polygons:
        pts=[obj.matrix_world @ obj.data.vertices[k].co for k in f.vertices]
        lo,hi = [Vector([q(v[k] for v in pts) for k in range(3)]) for q in (min,max)]
        for x in slots:
            bay = ((x-.290,x+.290),(-.160,.130),(1.16001,1.759))
            assert any(hi[k]<=a or lo[k]>=b for k,(a,b) in enumerate(bay)), (x,f.index,lo,hi)
    print('East wing: all three .58 m x .29 m x .599 m tool envelopes unobstructed.',flush=True)


def render(modules):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 8
    sc.cycles.max_bounces = 3
    sc.cycles.use_denoising = True
    sc.render.resolution_x = 1792
    sc.render.resolution_y = 768
    sc.render.resolution_percentage = 100
    sc.render.filepath = str(shared.SRC/'MerchantWings.png')
    sc.world = bpy.data.worlds.new('Soft grey sky')
    sc.world.color = (.26,.33,.44)
    bpy.ops.mesh.primitive_plane_add(size=100, location=(0,0,-.0004))
    stage = bpy.data.materials.new('Studio stone')
    stage.diffuse_color = (.061,.063,.074,1)
    bpy.context.object.data.materials.append(stage)
    for obj,pos in zip(modules,(-2.106,0,2.106)):
        obj.location = (pos,0,0)
    aim=Vector((0,0,1.18))
    bpy.ops.object.camera_add(location=(.3,-12,3.85))
    cam=sc.camera=bpy.context.object
    cam.data.type='ORTHO'
    cam.data.ortho_scale=7.16
    cam.rotation_euler=(aim-cam.location).to_track_quat('-Z','Y').to_euler()
    for p,w,c,s in [((-3,-3.5,4.1),440,(1.,.76,.52),4.5),
                      ((4,-1.5,3.9),350,(.72,.85,1.),3.5),
                      ((1.5,3,4.5),290,(.95,.82,1.),4)]:
        bpy.ops.object.light_add(type='AREA',location=p)
        light=bpy.context.object
        light.data.energy,light.data.color,light.data.size=w,c,s
        light.rotation_euler=(aim-light.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.render.render(write_still=True)


def build(name, make, nominal_height):
    shared.build(name, make)
    actual_top = max(v.z for verts,_,_ in shared.parts.values() for v in verts)
    assert nominal_height-.004 <= actual_top <= nominal_height+.0001, actual_top
    return actual_top


if __name__ == '__main__':
    e=build('HallMerchantWingEast', east, 2.245)
    w=build('HallMerchantWingWest', west, 2.359)
    shared.reset()
    east_mesh=shared.verify('HallMerchantWingEast',1.205,.21,e)
    west_mesh=shared.verify('HallMerchantWingWest',1.205,.21,w)
    check_bays(east_mesh)
    if '--preview' in sys.argv:
        center_mesh=shared.verify('HallMerchantShelf',.89,.195,2.08)
        render([east_mesh,center_mesh,west_mesh])
