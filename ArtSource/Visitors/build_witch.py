"""Eda, an apothecary for the tavern. All dimensions are metres.
Blender 5.3: blender -b --factory-startup --python-exit-code 1 -P build_witch.py
Pass -- --preview to render the actual imported FBXs to a temporary contact sheet.
A character faces -Y. Both scene roots refer to the floor directly below the hip.
"""
import bpy, bmesh, sys, tempfile
from pathlib import Path
from math import cos, sin, tau, pi
from mathutils import Vector, Matrix
if not bpy.app.background:
    raise RuntimeError("Run in a fresh Blender background session with -b")
HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / "Assets/Game/Tavern/Art/Visitors/Resources/PodzVisitorArt"
ART.mkdir(exist_ok=True, parents=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
PALETTE = {
    "Ink": ("272330",0,.76), "Smoke": ("373342",0,.81),
    "Damson": ("59365E",0,.77), "Fig": ("8B4675",0,.82),
    "Moss": ("526C43",0,.82), "Linden": ("95B461",0,.68),
    "OldGold": ("E6AF56",.30,.42), "Chestnut": ("613B32",0,.68),
    "Leather": ("A46239",0,.73), "Skin": ("D99B73",0,.78),
    "Sienna": ("9D534A",0,.78), "Apricot": ("D57A60",0,.84),
    "Linen": ("F9ECCC",0,.70), "Silver": ("CCC7CC",0,.79),
    "Ash": ("777485",0,.78), "Elixir": ("259681",.04,.31),
    "Glint": ("76E6B8",0,.29)
}
I,B,V,P,F,L,G,D,A,S,R,C,Q,W,H,J,U = PALETTE
sections,mats={},{}
HIP = .885
SEAT = .46
LIFT = HIP - .535
NECK = Vector((0,-.033,1.006))
WAIST = Vector((0,0,.642))
SHOULDER = Vector((.155,-.005,.907))

def clean():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0
    sections.clear()
    mats.clear()


def lin(s):
    def convert(n):
        c = int(n, 16) / 255
        return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    return tuple(convert(s[i:i+2]) for i in (0,2,4)) + (1.0,)


def material(k):
    if k not in mats:
        hexcode, metal, rough = PALETTE[k]
        m = bpy.data.materials.new("Witch_" + k + "_" + hexcode)
        m.diffuse_color = lin(hexcode)
        m.metallic, m.roughness = metal, rough
        if not m.node_tree:
            m.use_nodes = True
        p = m.node_tree.nodes.get("Principled BSDF")
        p.inputs["Base Color"].default_value = lin(hexcode)
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough
        mats[k] = m
    return mats[k]


def direction(a):
    return X*cos(a) + Y*sin(a)


def loft(name, rings, colors, caps=None):
    """Join cross sections CCW about the line of travel. No caps -> cyclic profile."""
    vertices, faces, pigments = sections.setdefault(name, ([], [], []))
    n = len(rings[0])
    start = len(vertices)
    for ring in rings:
        assert len(ring) == n
        vertices.extend(ring)
    assert len(colors) == len(rings) - (caps is not None)
    for j, c in enumerate(colors):
        l, u = start+j*n, start+(j+1)%len(rings)*n
        for i in range(n):
            k = (i+1) % n
            faces.append((l+i, l+k, u+k, u+i))
            pigments.append(c if isinstance(c, str) else c[i])
    if caps is not None:
        faces.extend([tuple(reversed(range(start, start+n))),
                      tuple(range(len(vertices)-n, len(vertices)))])
        pigments.extend(caps)


def turn(name, profile, colors, caps=None, n=24, center=O, axis=Z, up=X, ratio=1, phase=0):
    u, v = up.normalized(), axis.normalized().cross(up).normalized()
    assert abs(axis.dot(u)) < .0001
    vectors = [u*cos(tau*i/n+phase) + v*(ratio*sin(tau*i/n+phase)) for i in range(n)]
    loft(name, [[center + axis*z + w*r for w in vectors] for r,z in profile], colors, caps)


def sweep(name, path, colors, up, n=6, cap=I):
    rings = []
    for i, (p,r) in enumerate(path):
        w = (path[min(i+1,len(path)-1)][0] - path[max(0,i-1)][0]).normalized()
        side = w.cross(up).normalized()
        vert = side.cross(w)
        rings.append([p + (vert*cos(tau*j/n) + side*sin(tau*j/n))*r for j in range(n)])
    loft(name, rings, colors, (cap,cap))



def slab(name, outline, lo, hi, color, edge=None, *, x=X, y=Z, bevel=0, glint=None):
    """Extrude a polygon in a local 2D plane. Default XZ, positive distance faces -Y."""
    normal = x.cross(y).normalized()
    if sum(a*d-b*c for (a,b),(c,d) in zip(outline,outline[1:]+outline[:1])) < 0:
        outline = list(reversed(outline))
    border = [x*u+y*v for u,v in outline]
    rings = [[p + normal*z for p in border] for z in (lo,hi-bevel)]
    colors = [edge or color]
    if bevel:
        ring = []
        for i,p in enumerate(border):
            n1 = normal.cross(p-border[i-1]).normalized()
            n2 = normal.cross(border[(i+1)%len(border)]-p).normalized()
            ring.append(p+normal*hi+(n1+n2)*bevel/(1+n1.dot(n2)))
        rings.append(ring)
        colors.append(glint or color)
    loft(name,rings,colors,(edge or color,color))



def stack(nm,rows,colors,n=10,caps=None):
    # Cross sections specified as (z, centre x, centre y, radius x, radius y).
    rings=[]
    for z,x,y,w,d in rows:
        rings.append([Vector((x+w*cos(tau*i/n),y+d*sin(tau*i/n),z)) for i in range(n)])
    loft(nm,rings,colors,caps or (colors[0],colors[-1]))


def jewel(nm,xyz,dim,c,n=7):
    x,y,z=xyz
    w,d,h=dim
    stack(nm,[(z+h*f,x,y,w*r,d*r) for f,r in
              [(-.95,.37),(-.46,.9),(.26,1),(.85,.59)]],[c]*3,n)


def stroke(nm,points,c,n=6,up=Z):
    sweep(nm,[(Vector((x,y,z)),r) for x,y,z,r in points],[c]*(len(points)-1),up,n,c)


def limb(nm,start,end,rings,colors,n=8,up=X):
    a,b=Vector(start),Vector(end)
    tangent=(b-a).normalized()
    v=tangent.cross(up).normalized()
    u=v.cross(tangent)
    assert abs(u.length-1)<.001
    loft(nm,[[a.lerp(b,t)+(u*cos(tau*i/n)+v*sin(tau*i/n))*r for i in range(n)]
             for t,r in rings],colors,(colors[0],colors[-1]))


def plate(nm,x,y,z,r,h,depth,c,n=8):
    turn(nm,[(r*.87,-depth*.5),(r,0),(r*.85,depth*.5)],
         [c,c],(c,c),n,Vector((x,y,z)),-Y,X,h/r)


def loop(nm,x,y,z,a,b,r,c,count=12):
    # Brass wire loop in the plane of the face.
    rings=[]
    for i in range(count):
        t=i*tau/count
        center=Vector((x+a*cos(t),y,z+b*sin(t)))
        radial=X*cos(t)+Z*sin(t)
        rings.append([center+r*(radial*cos(j*tau/5)+Y*sin(j*tau/5)) for j in range(5)])
    loft(nm,rings,[c]*count)



def diamond(nm,x,z,w,h,y,c):
    slab(nm,[(x,z+h),(x+w,z),(x,z-h),(x-w,z)],-y-.003,-y+.003,c)


def face():
    main="Head | 01 Warm complexion"
    outline=[(1,0),(.89,.56),(.5,.9),(0,1),(-.5,.9),(-.89,.56),(-1,0),
             (-.92,-.5),(-.72,-.81),(-.38,-.967),(0,-1),(.38,-.967),(.72,-.81),(.92,-.5)]
    layers=[(1.002,-.082,.027,.037),(1.019,-.079,.051,.059),
            (1.049,-.068,.074,.077),(1.087,-.059,.094,.087),
            (1.114,-.056,.104,.092),(1.158,-.05,.103,.101),
            (1.203,-.044,.104,.103),(1.244,-.042,.096,.091),
            (1.274,-.041,.065,.062)]
    loft(main,[[Vector((w*u,y+d*v,z)) for u,v in outline] for z,y,w,d in layers],
         [R,S,S,S,S,S,S,S],(R,S))
    nm="Head | 02 Profile"
    stack(nm,[(1.071,0,-.190,.006,.009),(1.081,0,-.179,.015,.024),
              (1.096,0,-.168,.019,.036),(1.129,0,-.148,.014,.024),
              (1.16,0,-.135,.01,.018)],[C,S,S,S],8)
    for s in [-1,1]:
        jewel(nm,(s*.014,-.165,1.089),(.010,.016,.009),S,6)
        plate(nm,s*.015,-.179,1.086,.0038,.002,.002,R,5)
        jewel(nm,(s*.061,-.127,1.096),(.025,.012,.015),C,8)
        stroke(nm,[(s*.031,-.145,1.076,.0016),(s*.042,-.14,1.067,.0019),
                   (s*.047,-.135,1.054,.0009)],R,4,Y)
        for j in range(2):
            stroke(nm,[(s*.066,-.135,1.129-j*.005,.0013),
                       (s*(.079+j*.003),-.124,1.129-j*.007,.0008)],R,4,Y)
        jewel(nm,(s*.097,-.024,1.095),(.017,.018,.032),S,7)
        plate(nm,s*.103,-.042,1.079,.008,.008,.006,G)
        stroke(nm,[(s*.103,-.042,1.079,.0025),(s*.109,-.045,1.056,.002)],G,5,Y)
        jewel(nm,(s*.109,-.045,1.048),(.008,.007,.015),J,6)
        nm="Head | 03 Gentle gaze"
        x=s*.043
        jewel(nm,(x,-.143,1.135),(.023,.010,.013),Q,8)
        plate(nm,x-s*.002,-.153,1.135,.0095,.011,.004,F)
        plate(nm,x-s*.002,-.155,1.134,.0058,.008,.003,I)
        plate(nm,x-s*.002-.002,-.157,1.138,.0023,.0023,.002,Q,5)
        stroke(nm,[(s*.019,-.152,1.136,.0018),(s*.033,-.154,1.146,.0025),
                   (s*.052,-.148,1.147,.003),(s*.072,-.137,1.138,.0011)],I,5,Y)
        offset=.004 if s<0 else 0
        stroke(nm,[(.013*s,-.154,1.158,.0024),(.032*s,-.154,1.169+offset,.0056),
                   (.055*s,-.146,1.17+offset,.0047),(.077*s,-.128,1.159,.001)],H,5,Y)
        nm="Head | 04 Reading glasses"
        loop(nm,s*.045,-.165,1.119,.031,.026,.0024,G,14)
        stroke(nm,[(s*.075,-.165,1.126,.0024),(s*.09,-.126,1.128,.0025),
                   (s*.103,-.032,1.124,.002)],G,5,Z)
    stroke(nm,[(-.014,-.165,1.123,.0024),(0,-.179,1.13,.0024),
               (.014,-.165,1.123,.0024)],G,5,Z)
    nm="Head | 05 Smile"
    stroke(nm,[(-.038,-.138,1.061,.0015),(-.019,-.146,1.051,.003),
               (0,-.148,1.049,.004),(.023,-.145,1.054,.0028),
               (.042,-.137,1.064,.0013)],R,6,Y)
    plate(nm,-.054,-.137,1.086,.003,.003,.0026,D,6)
    for z in (1.181,1.188):
        stroke(nm,[(-.034,-.146,z,.0006),(0,-.150,z-.003,.0011),
                   (.034,-.146,z,.0006)],C,4,Y)


def hair():
    nm="Head | 06 Silver waves"
    stack(nm,[(.948,0,.034,.051,.041),(.988,0,.037,.088,.066),
              (1.097,0,.029,.105,.073),(1.195,0,-.003,.116,.091),
              (1.24,0,-.011,.118,.087)],[H,H,H,W],10)
    for s in [-1,1]:
        for j in range(3):
            x=s*(.081-.036*j)
            stroke(nm,[(x,.034,1.196,.039),(x+s*.01,.065,1.075,.039),
                       (x+s*.008,.061,.99,.032),(x-s*.016,.041,.941,.004)],
                   W if j%2 else H,6,Y)
        stroke(nm,[(s*.017,-.115,1.241,.038),(s*.061,-.119,1.209,.034),
                   (s*.094,-.084,1.170,.024),(s*.101,-.079,1.129,.009)],W,7,Y)
        stroke(nm,[(s*.046,-.112,1.226,.032),(s*.092,-.082,1.197,.030),
                   (s*.114,-.038,1.139,.018),(s*.11,-.023,1.094,.004)],H,7,Y)
        stroke(nm,[(s*.085,-.064,1.170,.017),(s*.091,-.092,1.115,.011),
                   (s*.081,-.088,1.07,.002)],W,6,Y)
    nm="Head | 07 Plait"
    path=[(-.086,.02,1.086),(-.108,-.009,1.033),(-.112,-.055,.995),
          (-.118,-.089,.964),(-.109,-.106,.94),(-.108,-.116,.91)]
    for i,(x,y,z) in enumerate(path):
        jewel(nm,(x+.007*(-1)**i,y,z),(.026-i*.0015,.026-i*.001,.039-i*.002),W if i%2 else H,7)
    turn(nm,[(.016,.888),(.020,.896),(.019,.910)],[G,G],(D,G),8,Vector((-.107,-.12,0)))
    stroke(nm,[(-.107,-.119,.896,.015),(-.113,-.12,.879,.019),
               (-.125,-.115,.856,.003)],W,6,Y)


def hat():
    nm="Head | 08 Swept brim"
    n=24
    def brim(radius,height):
        result=[]
        for i in range(n):
            a=i*tau/n
            x=radius*cos(a)
            y=radius*.815*sin(a)
            ripple=(.032*sin(2*a+.2)-.048*sin(a)-.022*cos(a))*(radius/.30)**2
            result.append(Vector((x-.008,y-.037,1.224+height+ripple)))
        return result
    loft(nm,[brim(.115,-.016),brim(.211,-.016),brim(.296,-.018),
             brim(.307,-.012),brim(.310,.003),brim(.292,.009),brim(.192,.009),
             brim(.117,.019)],[I,B,P,V,P,V,V,B])
    nm="Head | 09 Crooked crown"
    stack(nm,[(1.219,0,-.038,.157,.135),(1.252,0,-.034,.156,.135),
              (1.287,-.009,-.029,.139,.123),(1.321,-.018,-.019,.135,.116),
              (1.338,-.025,-.018,.117,.104),(1.376,-.035,-.015,.103,.090),
              (1.427,-.041,-.015,.080,.074),(1.449,-.03,-.018,.078,.067),
              (1.473,-.014,-.018,.066,.057)],[B,V,V,B,V,V,B,V],12)
    stroke(nm,[(-.006,-.017,1.439,.068),(.046,-.019,1.488,.053),
               (.111,-.016,1.513,.032),(.166,-.018,1.506,.023),
               (.214,-.031,1.465,.005)],V,9,Y)
    nm="Head | 10 Ribbon and star"
    stack(nm,[(1.245,0,-.033,.159,.141),(1.252,0,-.034,.161,.142),
              (1.293,-.010,-.029,.150,.132),(1.302,-.014,-.026,.145,.128)],
          [G,F,L],12)
    plate(nm,.005,-.173,1.272,.032,.029,.013,G,8)
    plate(nm,.005,-.182,1.272,.021,.020,.010,I,8)
    diamond(nm,.005,1.272,.010,.016,-.190,U)
    stroke(nm,[(.211,-.031,1.47,.0028),(.211,-.031,1.422,.002)],G,5,X)
    star=[(.211,1.438),(.217,1.409),(.233,1.401),(.216,1.395),
          (.211,1.370),(.205,1.395),(.188,1.401),(.205,1.409)]
    slab(nm,star,.026,.036,G)
    nm="Head | 11 Fresh herbs"
    for dx,dz,c in [(-.099,.053,F),(-.086,.103,L),(-.039,.114,F),(.018,.072,L)]:
        x,z=-.096,1.261
        tip=(x+dx,z+dz)
        a=(x+.63*dx,z+.63*dz)
        slab(nm,[(x,z),(a[0]+.016,a[1]-.009),tip,(a[0]-.016,a[1]+.009)],.146,.154,c)
        stroke(nm,[(x,-.155,z,.002),(tip[0],-.155,tip[1],.0004)],G,4,Y)
    for dx,dz,c in [(-.015,.006,P),(.005,.017,C),(.014,0,V),(-.007,-.006,P)]:
        jewel(nm,(-.096+dx,-.156,1.267+dz),(.013,.011,.014),c,6)

def body(standing):
    nm="LowerBody | 01 Apron"
    stack(nm,[(SEAT,0,.008,.095,.076),(.486,0,.004,.136,.104),
              (.555,0,.003,.145,.11),(.619,0,.003,.125,.094),(.659,0,0,.106,.087)],
          [V,V,V,B],12)
    nm="LowerBody | 02 Belt and case"
    stack(nm,[(.591,0,.004,.141,.109),(.599,0,.004,.146,.11),
              (.641,0,.004,.129,.101),(.65,0,0,.121,.093)],
          [D,A,D],12)
    plate(nm,0,-.101,.62,.032,.022,.016,G,8)
    plate(nm,0,-.111,.62,.022,.013,.008,D,8)
    diamond(nm,0,.62,.011,.007,-.117,G)
    stack(nm,[(.511,.145,.008,.020,.041),(.526,.149,.008,.036,.055),
              (.593,.147,.008,.034,.054),(.612,.141,.008,.023,.046)],
          [D,A,D],8)
    stack(nm,[(.566,.158,.005,.03,.051),(.60,.154,.005,.034,.055),
              (.609,.147,.006,.028,.048)],[D,D],8)
    turn(nm,[(.011,-.005),(.010,.004)],[G],(G,G),6,Vector((.187,.005,.58)),X,Z)
    nm="UpperBody | 01 Plum robe"
    stack(nm,[(.618,0,0,.113,.091),(.678,0,.001,.105,.083),
              (.760,0,-.005,.122,.095),(.827,0,-.017,.147,.113),
              (.884,0,-.015,.162,.103),(.913,0,-.016,.157,.091),
              (.943,0,-.018,.086,.072)],[V,V,V,P,V,V],12)
    stack(nm,[(.915,0,-.023,.06,.064),(.99,0,-.035,.051,.055),
              (1.058,0,-.046,.046,.048)],[R,S],10)
    nm="UpperBody | 02 Lacing"
    for s in (-1,1):
        stroke(nm,[(s*.022,-.084,.648,.005),(s*.034,-.098,.745,.007),
                   (s*.059,-.124,.831,.010)],D,5,Y)
    for j in range(3):
        z=.662+j*.037
        y=-.091-.009*j
        width=.024+.005*j
        for s in [-1,1]:
            stroke(nm,[(s*width,y,z,.0027),(-s*(width+.004),y-.01,z+.035,.0027)],G,5,Y)
    nm="UpperBody | 03 Moss mantle"
    def fold(r,d,z,ripple):
        pts=[]
        for j in range(20):
            a=j*tau/20
            pts.append(Vector((r*cos(a),d*sin(a)-.020,z+ripple*(.42*cos(a*10)+sin(a)*.15))))
        return pts
    loft(nm,[fold(.205,.123,.831,.036),fold(.219,.129,.836,.036),fold(.221,.13,.851,.036),
             fold(.204,.126,.889,.013),fold(.176,.113,.930,.008),
             fold(.106,.085,.961,0),fold(.063,.066,.967,0)],
         [B,G,L,F,F,L],(F,F))
    nm="UpperBody | 04 Cowl and pin"
    stack(nm,[(.928,0,-.025,.089,.080),(.944,0,-.023,.129,.102),
              (.961,0,-.029,.112,.093),(.981,0,-.034,.093,.079),
              (.993,0,-.026,.076,.073)],[V,P,V,P],12)
    plate(nm,0,-.148,.881,.036,.035,.018,G,10)
    plate(nm,0,-.159,.881,.026,.026,.012,D,10)
    plate(nm,0,-.168,.881,.018,.022,.009,J,6)
    plate(nm,-.006,-.174,.889,.005,.005,.003,U,5)
    for s in [-1,1]:
        slab(nm,[(s*.003,.88),(s*.019,.784),(s*.031,.794),(s*.046,.772),
                 (s*.03,.874)],.132,.143,F)
    if not standing:
        nm="LowerBody | 03 Gathered skirt"
        # Horizontal fabric over the lap curls down in front of the knees.
        flight=[(-.060,.602,.130),(-.115,.603,.155),(-.267,.583,.17),
                (-.353,.552,.172),(-.422,.497,.176),(-.437,.414,.18),
                (-.435,.349,.184),(-.435,.326,.186),(-.43,.316,.186)]
        rings=[]
        for i,(y,z,width) in enumerate(flight):
            y0,z0,_=flight[max(0,i-1)]
            y1,z1,_=flight[min(i+1,len(flight)-1)]
            out=Vector((0,y1-y0,z1-z0)).normalized().cross(X)
            edge=[]
            for j in range(11):
                t=(j-5)/5
                rise=.009*(-1)**j-.023*abs(t)**3
                edge.append(Vector((t*width,y,z))+out*rise)
            rings.append([p-.022*out for p in edge]+list(reversed(edge)))
        pleats=[B]*11+[P,V,V,B,V,P,V,V,B,P]+[B]
        loft(nm,rings,[pleats]*6+[G,V],(B,V))


def arm(s,standing):
    prefix=("ArmL" if s>0 else "ArmR") if standing else "UpperBody"
    nm=prefix+" | 05 Sleeve"
    a=(.155*s,-.005,.907)
    b=(s*.222,-.046,.688)
    wrist=(.166,-.154,.787) if s>0 else ((-.226,-.07,.516) if standing else (-.139,-.166,.662))
    limb(nm,a,b,[(-.11,.036),(.08,.058),(.34,.062),(.74,.05),
                 (.91,.046),(1.11,.041)],[V,P,V,P,V],9,up=Y)
    limb(nm,b,wrist,[(-.16,.046),(.16,.05),(.57,.046),(.70,.050),
                     (.78,.053),(.82,.044),(.91,.036),(.97,.034)],
         [V,V,P,G,P,B,G],9)
    limb(nm,b,wrist,[(.93,.031),(1.08,.025)],[S],8)
    if s<0:
        nm=prefix+" | 06 Resting hand"
        if standing:
            jewel(nm,(-.228,-.074,.483),(.027,.035,.045),S,7)
            for j in range(3):
                y=-.097+j*.018
                stroke(nm,[(-.235,y,.47,.011),(-.226,y,.438,.010),
                           (-.215,y,.433,.007)],S,5,Y)
            stroke(nm,[(-.23,-.091,.492,.012),(-.216,-.114,.47,.012),
                       (-.202,-.115,.457,.007)],S,5,X)
        else:
            jewel(nm,(-.116,-.18,.639),(.035,.04,.026),S,8)
            for j in range(3):
                x=-.131+j*.018
                stroke(nm,[(x,-.198,.642,.011),(x+.018,-.225,.621,.010),
                           (x+.028,-.23,.603,.007)],S,6,X)
            stroke(nm,[(-.102,-.181,.642,.012),(-.073,-.196,.636,.011),
                       (-.062,-.205,.619,.006)],S,5,X)
            plate(nm,-.098,-.223,.626,.009,.008,.006,G,6)
        return
    nm=prefix+" | 06 Apothecary flask"
    x,y=.120,-.194
    stack(nm,[(.773,x,y,.025,.021),(.787,x,y,.045,.041),
              (.814,x,y,.05,.045),(.845,x,y,.041,.039),(.865,x,y,.019,.019),
              (.887,x,y,.019,.019),(.891,x,y,.024,.024),(.903,x,y,.023,.023)],
          [J,J,J,U,J,G,G],10)
    turn(nm,[(.016,.899),(.017,.916),(.015,.921)],[A,D],(D,A),8,Vector((x,y,0)))
    turn(nm,[(.044,.830),(.047,.833),(.045,.840)],[F,G],(J,J),10,Vector((x,y,0)))
    plate(nm,.106,-.233,.847,.006,.011,.004,Q,6)
    plate(nm,.116,-.233,.859,.003,.004,.003,Q,6)
    nm=prefix+" | 07 Cradling hand"
    jewel(nm,(.164,-.18,.794),(.033,.038,.03),S,7)
    for j in range(3):
        z=.777+.014*j
        stroke(nm,[(.169,-.189,z,.01),(.162,-.216,z+.005,.010),
                   (.144,-.229,z+.002,.008)],S,6,Z)
    stroke(nm,[(.145,-.176,.792,.013),(.134,-.165,.817,.012),
               (.119,-.161,.829,.007)],S,5,X)


def leg(s,standing):
    key=("LegL" if s>0 else "LegR") if standing else "LowerBody"
    nm=key+" | Riding trousers"
    hip=(s*.086,0,HIP if standing else .535)
    knee=(s*.088,.005,.475) if standing else (s*.085,-.338,.47)
    ankle=(s*.089,-.006,.107) if standing else (s*.093,-.381,.107)
    limb(nm,hip,knee,[(-.08,.063),(.04,.068),(.59,.065),
                       (.83,.059),(1,.051),(1.07,.042)],[B,B,B,B,B],9)
    limb(nm,knee,ankle,[(-.12,.041),(.08,.049),(.35,.047),(.76,.037)],[B,B,B],8)
    if standing:
        nm=key+" | Split robe"
        folds = [V,P,V,V,P,V,P,V,P,V]
        stack(nm,[(.489,.093*s,.005,.09,.100),(.501,.093*s,.005,.09,.106),
                  (.523,.092*s,.005,.090,.106),(.58,.091*s,.006,.087,.103),
                  (.748,.083*s,.004,.081,.09),(.874,.08*s,.004,.077,.080),
                  (.924,.083*s,.005,.070,.079)],
              [P,G,folds,folds,folds,folds],10,(P,V))
    nm=key+" | Leather boots"
    x,y,_=ankle
    stack(nm,[(.045,x,y,.050,.054),(.102,x,y,.046,.053),(.24,x,y+.010,.054,.059),
              (.279,x,y+.011,.059,.062)],[D,D,A],9)
    stack(nm,[(.237,x,y+.01,.058,.061),(.248,x,y+.01,.063,.067),
              (.29,x,y+.011,.068,.066),(.299,x,y+.012,.063,.061)],
          [B,A,D],9)
    stack(nm,[(.096,x,y,.049,.055),(.102,x,y,.054,.060),
              (.128,x,y,.052,.059),(.133,x,y,.050,.055)],[B,A,D],9)
    diamond(nm,x,.116,.015,.015,y-.061,G)
    for z in [.155,.188,.221]:
        stroke(nm,[(x-.022,y-.046,z-.012,.003),(x,y-.056,z-.003,.003),
                   (x+.023,y-.046,z+.006,.003)],A,5,Y)
    outline=[(-.047,.035),(-.052,-.045),(-.039,-.130),(-.009,-.168),
             (.029,-.141),(.053,-.063),(.048,.039),(.024,.06),(-.025,.06)]
    rows=[]
    for z,rx,ry,curl in [(0,.97,.91,.023),(.023,1.,1.,.031),(.035,.99,.99,.032),
                         (.058,.94,.97,.036),(.078,.90,.7,.026),(.104,.82,.34,.008)]:
        rows.append([Vector((x+u*rx,y+v*ry,z+(curl if v<-.15 else 0))) for u,v in outline])
    loft(nm,rows,[I,B,D,D,D],(I,D))


def make_mesh(name, data):
    vertices, faces, colors = data
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    assert not mesh.validate(), "invalid topology: " + name
    palette = list(dict.fromkeys(colors))
    for k in palette:
        mesh.materials.append(material(k))
    for face, color in zip(mesh.polygons, colors):
        face.material_index = palette.index(color)
    mesh.update()
    check = bmesh.new()
    check.from_mesh(mesh)
    assert all(edge.is_manifold and edge.is_contiguous for edge in check.edges), name
    assert all(face.calc_area() > 1e-10 for face in check.faces), name
    assert check.calc_volume(signed=True) > 0.0, name
    check.free()
    obj = bpy.data.objects.new(name,mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def extents(obj):
    p = [obj.matrix_world @ v.co for v in obj.data.vertices]
    return [tuple(round(f(v[i] for v in p),5) for i in range(3)) for f in (min,max)]



def groups(standing):
    sections.clear()
    body(standing)
    face()
    hair()
    hat()
    for side in [-1,1]:
        arm(side,standing)
    if standing:
        for vs,_,_ in sections.values():
            for i,v in enumerate(vs):
                vs[i]=v+Z*LIFT
    for side in [-1,1]:
        leg(side,standing)


def source(name,standing):
    group=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(group)
    parent=bpy.data.objects.new(name+" | source",None)
    group.objects.link(parent)
    parent.location.x=.46 if standing else -.46
    parent.empty_display_size=.035
    for section,data in sections.items():
        obj=make_mesh(section,data)
        group.objects.link(obj)
        bpy.context.scene.collection.objects.unlink(obj)
        obj.parent=parent


def build(name,standing):
    groups(standing)
    source(name,standing)
    rise=LIFT if standing else 0
    pivots={"Head":NECK+Z*rise,"UpperBody":WAIST+Z*rise,"LowerBody":O}
    if standing:
        for side,s in [("L",1),("R",-1)]:
            pivots["Leg"+side]=Vector((.086*s,0,HIP))
            pivots["Arm"+side]=Vector((SHOULDER.x*s,SHOULDER.y,SHOULDER.z+rise))
    merged={key:([],[],[]) for key in pivots}
    for section,(vs,fs,cs) in sections.items():
        key=section.split(" | ")[0]
        verts,faces,colors=merged[key]
        size=len(verts)
        faces.extend(tuple(size+v for v in f) for f in fs)
        verts.extend(v-pivots[key] for v in vs)
        colors.extend(cs)
    bpy.ops.object.select_all(action="DESELECT")
    output=[]
    for part,data in merged.items():
        obj=make_mesh(part,data)
        obj.location=pivots[part]
        output.append(obj)
        obj.select_set(True)
    bpy.context.view_layer.objects.active=output[0]
    bpy.context.view_layer.update()
    asset=str(ART/(name+".fbx"))
    bpy.ops.export_scene.fbx(filepath=asset,check_existing=False,
        use_selection=True,object_types={"MESH"},global_scale=1.0,
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    results={obj.name:(extents(obj),tuple(obj.location)) for obj in output}
    for obj in output:
        mesh=obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        bpy.data.meshes.remove(mesh)
    return results


def check(name,expect):
    bpy.ops.import_scene.fbx(filepath=str(ART/(name+".fbx")),use_image_search=False,
        use_anim=False,mtl_name_collision_mode="REFERENCE_EXISTING")
    imported=list(bpy.context.selected_objects)
    assert set(o.name for o in imported)==set(expect),(name,[o.name for o in imported])
    for obj in imported:
        bbox,pivot=expect[obj.name]
        assert obj.type=="MESH" and (obj.location-Vector(pivot)).length<.0001,(obj.name,obj.location,pivot)
        assert all(abs(a-b)<.00002 for k,row in enumerate(extents(obj)) for a,b in zip(row,bbox[k])),obj.name
        assert all(len(face.vertices)==3 for face in obj.data.polygons),obj.name
        print("FBX OK",name,obj.name,extents(obj),"pivot",list(round(n,4) for n in obj.location),
              "tris",len(obj.data.polygons),"slots",len(obj.data.materials),flush=True)
    tri=sum(len(o.data.polygons) for o in imported)
    assert tri<=10500,tri
    print(name,"total triangles",tri,flush=True)
    for obj in imported:
        obj.name=name+" "+obj.name
    return imported


def show(poses):
    # Check the seated model on the actual wooden dining chair when available.
    chair=HERE.parents[1]/"Assets/Game/Tavern/Art/Hall/Props/Resources/PodzHallArt/HallChair.fbx"
    if chair.exists():
        bpy.ops.import_scene.fbx(filepath=str(chair),use_image_search=False,use_anim=False)
        poses[0].extend(bpy.context.selected_objects)
    for objects,x,y,a in [(poses[0],-.48,-.02,.32),(poses[1],.48,0,-.44)]:
        mat=Matrix.Translation((x,y,0))@Matrix.Rotation(a,4,'Z')
        for obj in objects:
            obj.matrix_world=mat@obj.matrix_world
    s=bpy.context.scene
    s.render.engine="CYCLES"
    s.cycles.device="CPU"
    s.cycles.samples=6
    s.cycles.max_bounces=3
    s.cycles.use_denoising=True
    s.render.resolution_x,s.render.resolution_y=1320,1120
    s.render.resolution_percentage=100
    s.render.filepath=str(Path(tempfile.gettempdir())/"Podz_Witch_Preview.png")
    s.world=bpy.data.worlds.new("Skylight")
    s.world.color=(.48,.52,.62)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.0004))
    slate=bpy.data.materials.new("Backdrop")
    slate.diffuse_color=(.15,.16,.19,1)
    bpy.context.object.data.materials.append(slate)
    target=Z*.956-Y*.12
    bpy.ops.object.camera_add(location=(0,-5,2.28))
    cam=s.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=2.54
    for pos,energy,color,size in [((-2.4,-2.5,3.5),180,(1,.85,.7),2.6),
                                 ((1.8,.95,2.7),185,(.66,.89,1),1.7),
                                 ((1.4,-2,1.3),48,(1,.90,.78),1.6)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


clean()
manifest={name:build(name,standing) for name,standing in [("Witch",False),("WitchWalk",True)]}
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=="VIEW_3D":
            view=area.spaces.active
            view.region_3d.view_distance=3.10
            view.region_3d.view_location=(0,-.12,.94)
            view.region_3d.view_rotation=Vector((0,1,-.24)).to_track_quat("-Z","Y")
            view.shading.color_type="MATERIAL"
            view.overlay.show_floor=False
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"Witch.blend"),check_existing=False)
clean()
poses=[check(name,record) for name,record in manifest.items()]
if "--preview" in sys.argv:
    show(poses)
