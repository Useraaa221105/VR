"""Rindle, a spice broker for the tavern. All dimensions are metres.
Blender 5.3: blender -b --factory-startup --python-exit-code 1 -P build_goblin.py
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
    "Ink": ("242331",0,.7), "Spruce": ("3C7044",0,.84), "Moss": ("78AB55",0,.76),
    "Shoot": ("ABC961",0,.79), "Russet": ("BC6240",0,.76), "Tusks": ("FFE9B5",0,.62),
    "Brass": ("F3B947",.32,.38), "Walnut": ("63362C",0,.72), "Pecan": ("A25A32",0,.69),
    "Plum": ("423749",0,.86), "Sea": ("145D62",0,.78), "Patina": ("279488",0,.72),
    "Wine": ("842936",0,.79), "Cinnamon": ("CB4933",0,.82)
}
I,F,M,L,R,Q,G,D,A,P,T,J,V,C = PALETTE
sections,mats={},{}
HIP = .69
SEAT = .46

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
        m = bpy.data.materials.new("Goblin_" + k + "_" + hexcode)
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


def ear(nm,s):
    # Concave, folded ear with a raised rim. Backwards taper in plan as well as silhouette.
    outer=[(.088,.895),(.119,.872),(.157,.892),(.193,.922),(.265,1.027),
           (.181,.994),(.130,.982),(.096,.961)]
    inner=[(.115,.911),(.125,.899),(.151,.913),(.172,.930),(.228,.998),
           (.174,.969),(.143,.964),(.120,.952)]
    rings=[]
    for trace,amount in [(outer,-.111),(outer,-.138),(inner,-.152),(inner,-.130)]:
        ring=[Vector((x*s,.65*x+amount,z)) for x,z in trace]
        rings.append(ring if s>0 else list(reversed(ring)))
    loft(nm,rings,[M,L,F],(F,R))
    stroke(nm,[(.117*s,-.067,.899,.009),(.140*s,-.061,.935,.009),
               (.166*s,-.043,.951,.003)],M,5,Y)
    if s>0:
        loop(nm,.143,-.043,.872,.018,.028,.0043,G)
        plate(nm,.143,-.055,.898,.008,.008,.009,G)
        jewel(nm,(.143,-.043,.842),(.008,.006,.014),J,5)
    else:
        for x,z in [(.171,.904),(.185,.917)]:
            stroke(nm,[(-x,.65*x-.147,z+.013,.004),(-x-.004,.65*x-.139,z,.004),
                       (-x-.005,.65*x-.11,z-.004,.004)],G,5,X)


def head():
    nm="10 | Skull"
    outline=[(1.,0),(.91,.54),(.56,.89),(0,1),(-.56,.89),(-.91,.54),(-1,0),
             (-.94,-.50),(-.72,-.82),(-.4,-.96),(0,-1),(.4,-.96),(.72,-.82),(.94,-.50)]
    layers=[(.806,-.098,.037,.044),(.823,-.1,.058,.061),(.848,-.094,.074,.079),
            (.886,-.08,.090,.089),(.91,-.067,.114,.095),(.946,-.060,.122,.101),
            (.977,-.055,.123,.104),(1.014,-.053,.113,.105),(1.052,-.053,.086,.087)]
    loft(nm,[[Vector((w*x,y+d*v,z)) for x,v in outline] for z,y,w,d in layers],
         [F,M,M,M,M,M,M,M],(F,M))
    for s in (-1,1):
        ear("11 | Ear and jewellery "+str(s),s)
        nm="12 | Cheeks"
        jewel(nm,(s*.075,-.130,.902),(.035,.025,.023),M)
        for dx,dz in [(0,.005),(.012,0)]:
            plate(nm,s*(.073+dx),-.154+dx*.28,.901+dz,.003,.0024,.0035,F,5)
        nm="13 | Amber eyes"
        x=s*.055
        jewel(nm,(x,-.149,.939),(.040,.021,.031),F,9)
        jewel(nm,(x,-.157,.94),(.032,.018,.0225),Q,9)
        plate(nm,x-s*.003,-.174,.94,.015,.017,.007,G)
        plate(nm,x-s*.003,-.178,.941,.0095,.013,.005,I)
        plate(nm,x-s*.003-.003,-.181,.947,.0035,.0035,.0028,Q,6)
        stroke(nm,[(s*.021,-.171,.945,.004),(.043*s,-.169,.958,.0048),
                   (.067*s,-.166,.96,.0045),(.091*s,-.147,.952,.0025)],I,5,Y)
        shift=.006 if s>0 else -.003
        stroke("14 | Arched brows",[(s*.012,-.173,.963,.006),
                 (s*.046,-.17,.975+shift,.010),(s*.079,-.156,.979+shift,.008),
                 (s*.107,-.116,.964,.002)],I,5,Y)
    nm="15 | Crooked nose"
    stack(nm,[(.868,-.004,-.222,.009,.014),(.881,-.004,-.218,.023,.031),
              (.896,0,-.200,.026,.047),(.925,0,-.178,.020,.036),
              (.958,0,-.161,.015,.023),(.975,0,-.14,.013,.017)],
          [M,L,L,M,M],9)
    for s in (-1,1):
        jewel(nm,(s*.02,-.195,.888),(.013,.019,.011),M,6)
        plate(nm,s*.020,-.212,.885,.0053,.003,.0035,F,6)
    nm="16 | Sly smile"
    stroke(nm,[(-.058,-.155,.858,.002),(-.034,-.168,.85,.0037),
               (.002,-.173,.846,.0045),(.028,-.17,.85,.004),
               (.05,-.16,.857,.003),(.063,-.152,.867,.0018)],I,5,Y)
    for s in (-1,1):
        stroke(nm,[(s*.043,-.164,.844,.006),(.045*s,-.169,.854,.0068),
                   (.040*s,-.17,.87,.0007)],Q,6,X)
    # Dark tufts behind the ears, tapering to the nape.
    nm="17 | Sideburns"
    for s in (-1,1):
        for k in range(2):
            stroke(nm,[(s*(.101-.025*k),-.006+.043*k,.998,.024),
                       (s*(.112-.026*k),-.008+.046*k,.927,.027),
                       (s*(.115-.018*k),.015+.041*k,.858-.013*k,.002)],P,5,Y)
    stack(nm,[(.843,0,.031,.058,.045),(.930,0,.025,.107,.059),
              (1.014,0,.009,.104,.07)],[P,P],10)


def hat():
    nm="18 | Crumpled spice cap"
    stack(nm,[(.994,0,-.048,.122,.114),(1.022,.006,-.046,.136,.121),
              (1.046,.018,-.04,.139,.116),(1.081,.035,-.033,.121,.095),
              (1.103,.045,-.030,.082,.071),(1.111,.057,-.03,.033,.032)],
          [V,V,C,C,C],12)
    stack(nm,[(.992,0,-.052,.124,.113),(1.001,0,-.052,.132,.119),
              (1.021,0,-.051,.132,.118),(1.029,0,-.047,.129,.114)],
          [D,A,D],12)
    for s in (-1,1):
        plate(nm,.047*s,-.161,1.01,.004,.004,.004,G,5)
    nm="19 | Kingfisher feather"
    outline=[(-.081,1.013),(-.091,1.046),(-.112,1.081),(-.149,1.107),
             (-.185,1.13),(-.169,1.095),(-.151,1.082),(-.17,1.085),
             (-.149,1.06),(-.132,1.058),(-.143,1.05)]
    slab(nm,outline,.134,.142,J,T)
    stroke(nm,[(-.078,-.145,1.01,.003),(-.12,-.147,1.067,.0025),
               (-.177,-.143,1.121,.0008)],Q,5,Y)
    plate(nm,-.085,-.145,1.018,.019,.021,.017,G)
    plate(nm,-.085,-.155,1.018,.010,.012,.007,T,4)

def jacket():
    # Tunic, sprigged waistcoat, belt, shoulder cape and loose cravat.
    nm="01 | Waistcoat"
    stack(nm,[(.46,0,.009,.069,.066),(.481,0,.009,.105,.093),
              (.524,0,.003,.114,.095),(.545,0,-.001,.098,.078)],
          [P,P,P],12)
    stack(nm,[(.506,0,.006,.132,.112),(.522,0,.006,.136,.111),
              (.567,0,0,.102,.081),(.623,0,-.003,.091,.070),
              (.696,0,-.012,.127,.079),(.742,0,-.012,.141,.076),
              (.764,0,-.027,.084,.066)],[J,T,T,T,T,T],12)
    stack(nm,[(.733,0,-.025,.055,.052),(.785,0,-.034,.05,.053),
              (.871,0,-.053,.044,.047)],[F,M],9)
    nm="02 | Belt"
    stack(nm,[(.548,0,0,.119,.095),(.554,0,0,.121,.097),
              (.585,0,0,.113,.089),(.589,0,0,.107,.085)],[D,A,D],12)
    plate(nm,0,-.095,.57,.036,.024,.013,G,6)
    plate(nm,0,-.104,.57,.025,.014,.008,D,6)
    nm="03 | Brocade"
    for s in [-1,1]:
        slab(nm,[(s*.013,.615),(s*.056,.664),(s*.082,.734),
                 (s*.029,.744),(s*.012,.704)],.068,.092,J,T)
        stroke(nm,[(s*.013,-.092,.614,.003),(s*.059,-.094,.664,.004),
                   (s*.08,-.091,.734,.003)],G,5,Y)
    for z in [.618,.654,.69]:
        plate(nm,0,-.093,z,.006,.006,.007,G,6)
    nm="04 | Shoulder strap"
    stroke(nm,[(.128,-.013,.751,.017),(.082,-.096,.713,.018),
               (.012,-.105,.656,.018),(-.074,-.083,.591,.018),
               (-.107,-.029,.561,.016)],D,6,Y)
    stroke(nm,[(.125,-.014,.739,.016),(.075,.057,.715,.019),
               (-.018,.079,.652,.019),(-.086,.058,.593,.017),
               (-.106,.006,.573,.018)],D,6,Y)
    plate(nm,.046,-.116,.681,.021,.020,.012,G,4)
    plate(nm,.046,-.124,.681,.011,.011,.008,T,4)
    nm="05 | Capelet"
    stack(nm,[(.701,0,-.002,.164,.090),(.718,0,-.003,.168,.092),
              (.753,0,-.01,.139,.085),(.773,0,-.026,.095,.077)],[T,J,T],12)
    nm="06 | Cravat"
    stack(nm,[(.738,0,-.022,.072,.077),(.753,0,-.028,.103,.092),
              (.778,0,-.029,.104,.089),(.793,0,-.026,.089,.079),
              (.802,0,-.029,.066,.063)],[V,C,V,C],10)
    slab(nm,[(-.068,.763),(.045,.75),(-.033,.676),(-.04,.696),(-.063,.694)],
         .101,.117,V)
    slab(nm,[(-.051,.748),(.037,.753),(-.02,.695)],.114,.121,C)
    plate(nm,-.068,-.104,.741,.021,.022,.017,G)
    plate(nm,-.068,-.115,.741,.011,.012,.009,J,4)
    nm="07 | Satchel"
    stack(nm,[(.491,-.121,.021,.023,.041),(.504,-.129,.021,.032,.062),
              (.566,-.13,.02,.031,.059),(.581,-.125,.02,.021,.056)],
          [D,A,D],8)
    stack(nm,[(.543,-.146,.017,.024,.057),(.569,-.143,.017,.027,.063),
              (.579,-.13,.02,.023,.061)],[D,D],8)
    turn(nm,[(.009,-.005),(.008,.006)],[G],(G,G),7,Vector((-.167,.018,.552)),-X,Z)


def arms():
    for s in [-1,1]:
        nm="20 | Sleeve "+str(s)
        a=(s*.119,-.016,.715)
        b=(s*.177,-.061,.605 if s==1 else .592)
        wrist=(s*(.121 if s==1 else .084),-.178,.664 if s==1 else .615)
        limb(nm,a,b,[(-.12,.03),(.10,.057),(.39,.053),(.64,.046),
                     (.68,.048),(.8,.047),(.84,.037)],[T,T,J,T,V,C],9,up=Y)
        limb(nm,a,b,[(.72,.036),(.98,.035),(1.12,.027)],[M,F],8,up=Y)
        nm="21 | Forearm "+str(s)
        limb(nm,b,wrist,[(-.09,.029),(.07,.038),(.57,.03),(1.09,.024)],[M,M,M])
        limb(nm,b,wrist,[(.21,.041),(.28,.043),(.39,.039),(.84,.033),
                        (.92,.034),(.964,.030)],[D,A,D,G,A])
        p=Vector(b).lerp(Vector(wrist),.54)
        plate(nm,p.x+s*.018,p.y-.03,p.z,.008,.008,.006,G,6)
    nm="22 | Coin purse"
    stack(nm,[(.577,-.022,-.208,.028,.042),(.593,-.019,-.206,.061,.052),
              (.633,-.015,-.206,.062,.054),(.656,-.015,-.206,.042,.039),
              (.673,-.013,-.206,.024,.023),(.688,-.013,-.206,.037,.030)],
          [D,A,A,D,A],9,(D,D))
    turn(nm,[(.029,.661),(.033,.666),(.032,.674),(.028,.678)],
         [D,G,G],(D,D),9,Vector((-.012,-.206,0)))
    stroke(nm,[(.002,-.235,.669,.004),(.02,-.255,.644,.004),
               (.012,-.258,.623,.003)],G,5,Y)
    plate(nm,.012,-.26,.623,.008,.009,.005,G,6)
    nm="23 | Holding hand"
    jewel(nm,(-.073,-.201,.621),(.031,.036,.041),M)
    for i in range(3):
        z=.599+i*.014
        stroke(nm,[(-.085,-.218,z,.009),(-.069,-.239,z+.005,.009),
                   (-.047+.004*i,-.251,z+.001,.007)],M,6,Z)
    stroke(nm,[(-.079,-.208,.643,.013),(-.062,-.226,.655,.012),
               (-.046,-.222,.654,.007)],L,6,Z)
    nm="24 | Testing hand"
    jewel(nm,(.111,-.196,.676),(.032,.031,.035),M)
    for i in range(2):
        z=.66+i*.014
        stroke(nm,[(.12,-.205,z,.01),(.114,-.226,z+.002,.009),
                   (.099,-.229,z+.006,.007)],M,5,Z)
    stroke(nm,[(.112,-.195,.689,.011),(.105,-.2,.713,.010),
               (.095,-.201,.721,.007)],M,6,Y)
    stroke(nm,[(.094,-.204,.674,.011),(.084,-.223,.690,.012),
               (.078,-.231,.706,.008)],L,6,Y)
    nm="25 | The last ducat"
    plate(nm,.087,-.216,.718,.024,.024,.007,G,12)
    plate(nm,.087,-.22,.718,.0165,.0165,.003,A,10)
    plate(nm,.087,-.223,.718,.010,.014,.004,G,4)


def leg(s,standing):
    side="LegL" if s>0 else "LegR"
    nm=side+" | Breeches"
    hip=(s*.077,0,HIP if standing else .52)
    knee=(s*.084,0,.385) if standing else (s*.095,-.286,.508)
    ankle=(s*.085,-.004,.099) if standing else (s*.099,-.323,.221)
    limb(nm,hip,knee,[(-.09,.053),(.07,.063),(.62,.058),
                      (.85,.049),(.99,.050),(1.09,.039)],[P,P,P,P,P],9)
    limb(nm,knee,ankle,[(-.11,.043),(.06,.047),(.24,.04),(.76,.033)],[P,P,P],8)
    limb(nm,knee,ankle,[(.13,.048),(.19,.049),(.22,.042)],[T,J],8)
    x=ankle[0]
    y=ankle[1]
    z=0 if standing else .122
    nm=side+" | Boots"
    stack(nm,[(z+.038,x,y,.046,.048),(z+.109,x,y,.041,.046),
              (z+.219,x,y+.013,.051,.05),(z+.224,x,y+.013,.052,.049)],
          [D,D,A],9)
    stack(nm,[(z+.19,x,y+.012,.053,.057),(z+.20,x,y+.012,.058,.061),
              (z+.234,x,y+.012,.06,.062),(z+.241,x,y+.012,.055,.057)],
          [D,A,D],9)
    stack(nm,[(z+.087,x,y,.045,.048),(z+.092,x,y,.048,.051),
              (z+.115,x,y,.047,.05),(z+.121,x,y,.045,.047)],[D,A,D],9)
    plate(nm,x,y-.051,z+.103,.014,.012,.007,G,6)
    # Bent toe box and welt: long enough to clear the chair, short enough for a tavern table.
    silhouette=[(-.044,.029),(-.047,-.034),(-.03,-.114),(.0,-.15),(.033,-.117),
                (.051,-.054),(.046,.029),(.025,.05),(-.025,.05)]
    rows=[]
    for height,sx,sy,bend in [(0,.96,.94,.009),(.014,1,1,.012),(.024,.98,.98,.011),
                               (.050,.93,.98,.027),(.068,.87,.71,.019),(.091,.75,.34,0)]:
        rows.append([Vector((x+u*sx,y+v*sy,z+height+(bend if v<-.14 else 0)))
                     for u,v in silhouette])
    loft(nm,rows,[I,I,D,A,D],(I,D))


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
    jacket()
    head()
    hat()
    arms()
    if standing:
        for vs,_,_ in sections.values():
            for i,v in enumerate(vs):
                vs[i]=v+Z*(HIP-.52)
    for s in [-1,1]:
        leg(s,standing)


def source(name,standing):
    group=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(group)
    parent=bpy.data.objects.new(name+" | source",None)
    group.objects.link(parent)
    parent.location.x=.39 if standing else -.39
    parent.empty_display_size=.035
    for section,data in sections.items():
        obj=make_mesh(section,data)
        group.objects.link(obj)
        bpy.context.scene.collection.objects.unlink(obj)
        obj.parent=parent


def build(name,standing):
    groups(standing)
    source(name,standing)
    pivots={"GoblinBody":O,"LegL":Vector((.077,0,HIP)),"LegR":Vector((-.077,0,HIP))}
    if not standing:
        pivots={"Goblin":O}
    merged={key:([],[],[]) for key in pivots}
    for section,(vs,fs,cs) in sections.items():
        key=section.split(" | ")[0] if standing else "Goblin"
        if key not in pivots:
            key="GoblinBody"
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
    assert tri<=9000,tri
    print(name,"total triangles",tri,flush=True)
    return imported


def show(poses):
    # Check the seated model on the actual wooden dining chair when available.
    chair=HERE.parents[1]/"Assets/Game/Tavern/Art/Hall/Props/Resources/PodzHallArt/HallChair.fbx"
    if chair.exists():
        bpy.ops.import_scene.fbx(filepath=str(chair),use_image_search=False,use_anim=False)
        poses[0].extend(bpy.context.selected_objects)
    from mathutils import Euler
    for objects,x,y,a in [(poses[0],-.40,-.02,.34),(poses[1],.40,0,-.48)]:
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
    s.render.filepath=str(Path(tempfile.gettempdir())/"Podz_Goblin_Preview.png")
    s.world=bpy.data.worlds.new("Skylight")
    s.world.color=(.48,.52,.62)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.0004))
    slate=bpy.data.materials.new("Backdrop")
    slate.diffuse_color=(.15,.16,.19,1)
    bpy.context.object.data.materials.append(slate)
    target=Z*.665-Y*.12
    bpy.ops.object.camera_add(location=(0,-5,2.24))
    cam=s.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=1.78
    for pos,energy,color,size in [((-2.4,-2.5,3.5),180,(1,.85,.7),2.6),
                                 ((1.8,.95,2.7),185,(.66,.89,1),1.7),
                                 ((1.4,-2,1.3),48,(1,.90,.78),1.6)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


clean()
manifest={name:build(name,standing) for name,standing in [("Goblin",False),("GoblinWalk",True)]}
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=="VIEW_3D":
            view=area.spaces.active
            view.region_3d.view_distance=2.65
            view.region_3d.view_location=(0,-.12,.66)
            view.region_3d.view_rotation=Vector((0,1,-.24)).to_track_quat("-Z","Y")
            view.shading.color_type="MATERIAL"
            view.overlay.show_floor=False
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"Goblin.blend"),check_existing=False)
clean()
poses=[check(name,record) for name,record in manifest.items()]
if "--preview" in sys.argv:
    show(poses)
