"""Blender 5.3: tavern hall props in metres. Run in a *background* session only:
  blender -b --factory-startup --python-exit-code 1 -P build_hall.py
Add -- --preview to render a studio contact sheet of the reimported FBX models.
Only files in this folder and the corresponding Hall art folder are written.
"""
import sys
from pathlib import Path
from math import sin, cos, pi, tau
import bpy
import bmesh
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Use blender -b; this builder resets its own background scene.")
HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / "Assets/Game/Tavern/Art/Hall/Props/Resources/PodzHallArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
# Artist-facing names retain a literal sRGB swatch for runtime material remapping.
PALETTE = {
    "Soot": ("25222A",.03,.90), "Iron": ("393A3D",.47,.53),
    "Steel": ("7A858B",.44,.50), "Brass": ("CD9546",.45,.36),
    "Heartwood": ("683921",0,.75), "Walnut": ("885033",0,.78),
    "Oak": ("A4683E",0,.76), "Honey": ("BE8450",0,.73),
    "Umber": ("482C23",0,.78), "Lime": ("AA9F91",0,.87),
    "Slate": ("736B69",0,.87), "Clay": ("918480",0,.89),
    "Ember": ("D34C22",0,.70), "Flame": ("FF8B28",0,.70),
    "Core": ("FFE39A",0,.70), "Wine": ("873434",.02,.70),
    "Cream": ("F2DEC0",0,.72), "Latte": ("D1A271",0,.76)
}
S,I,P,G,D,W,A,H,U,L,R,C,E,F,K,V,Q,T = PALETTE
sections = {}
mats = {}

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
        m = bpy.data.materials.new("Hall_" + k + "_" + hexcode)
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


def rect(cx,cy,w,h,c=0):
    a,b = cx-w/2,cy-h/2
    u,v = cx+w/2,cy+h/2
    if not c:
        return [(a,b),(u,b),(u,v),(a,v)]
    return [(a+c,b),(u-c,b),(u,b+c),(u,v-c),(u-c,v),(a+c,v),(a,v-c),(a,b+c)]


def block(name,c,size,color,cut=0,bevel=0,edge=None):
    x,y,z = c
    w,d,h = size
    slab(name,rect(x,z,w,h,cut),-y-d/2,-y+d/2,color,edge,bevel=bevel)


def plank(name,c,size,color,cut=.012,bevel=.005,edge=None):
    x,y,z = c
    w,d,h = size
    slab(name,rect(x,y,w,d,cut),z-h/2,z+h/2,color,edge,x=X,y=Y,bevel=bevel)


def rod(name,p,q,r,color,caps=None,n=8):
    p,q = Vector(p),Vector(q)
    d = (q-p).normalized()
    turn(name,[(r,0),(r,(q-p).length)],[color],caps or (color,color),
         n,p,d,d.orthogonal())


def rivet(name,x,z,depth,r,c=G,n=6):
    turn(name,[(r,-r*.25),(r*.9,r*.25),(r*.58,r*.47)],[I,c],(I,c),n,
         Vector((x,-depth,z)),-Y,Z)


def lozenge(x,z,w,h):
    return [(x,z+h/2),(x+w/2,z),(x,z-h/2),(x-w/2,z)]


def flame(name,x,y,z,w,h):
    """Asymmetric curling tongues; only Ember, Flame and Core are lit by the game."""
    def lick(offset, width, height, bend, dy, color):
        rings = []
        for f,r,k in [(0,.65,0),(.21,1,0),(.46,.72,.19),(.68,.46,.89),(1,.025,.55)]:
            p = Vector((x+offset*w+k*w*bend,y+dy*w,z+height*h*f))
            rings.append([p+Vector((cos(i*tau/7)*r*width*w,
                                    sin(i*tau/7)*r*width*w*.78,0)) for i in range(7)])
        loft(name,rings,[color]*4,(color,color))
    lick(0,.42,1,.35,0,F)
    lick(-.27,.19,.70,-.15,.01,E)
    lick(.29,.18,.59,.03,-.01,F)
    lick(.02,.24,.64,.18,-.25,K)

def hearth():
    nm = "01 | Flagstones"
    block(nm,(0,.002,.073),(2.178,.520,.14),R,.014)
    for j in range(4):
        block(nm,(-.8265+.551*j,0,.08),(.547,.56,.16),[C,L,C,L][j],.018,.015,R)
    nm = "02 | Firebox"
    block(nm,(0,.215,.83),(1.932,.13,1.36),S,.01)
    for j in range(5):
        knots = [-.615]+([-.32,.10,.51] if j%2 else [-.46,-.055,.35])+[.615]
        for a,b in zip(knots,knots[1:]):
            block(nm,((a+b)/2,.14,.26+j*.20),(b-a-.01,.05,.192),U if j<2 else S,.012)
    for s in (-1,1):
        nm = "03 | Dressed jamb"
        block(nm,(s*.797,.056,.526),(.39,.438,.742),R)
        for j, (z0,z1,w,c,d) in enumerate([(.162,.28,.46,L,.224),(.285,.486,.39,C,.178),
                                          (.492,.68,.40,L,.176),(.686,.797,.39,C,.19),
                                          (.802,.89,.46,L,.228)]):
            block(nm,(s*.806,(.28-d)/2,(z0+z1)/2),(w,d+.28,z1-z0),c,.017,.011,R)
        # Masonry shoulders behind the stone arch.
        arc = [(.93*cos(pi*i/20),.89+.646*sin(pi*i/20)) for i in range(10)]
        shape = [(s*.030,1.566),(s*.993,1.566),(s*.993,.89)]
        slab("04 | Spandrels",shape+[(s*x,z) for x,z in arc],-.278,.150,C,R)
    nm = "05 | Voussoirs"
    def point(angle,outer):
        return ((.955 if outer else .602)*cos(angle),.89+(.668 if outer else .369)*sin(angle))
    for j in range(9):
        a,b = pi*j/9+.005,pi*(j+1)/9-.005
        shape = [point(a,False),point(a,True),point(b,True),point(b,False)]
        if j==4:
            shape[0],shape[-1] = (.097,1.205),(-.097,1.205)
        slab(nm,shape,-.276,.237 if j==4 else .188,[C,L,C,C,L,C,L,C,L][j],
             R,bevel=.016)
    slab("06 | Date stone",lozenge(0,1.38,.116,.196),.233,.248,I)
    slab("06 | Date stone",lozenge(0,1.38,.079,.144),.245,.258,G)
    nm = "07 | Mantel"
    block(nm,(0,.032,1.558),(2.06,.496,.072),D,.014,.009)
    block(nm,(0,.012,1.647),(2.19,.535,.142),A,.022,.012,D)
    block(nm,(0,.004,1.727),(2.2,.552,.045),W,.009,.006)
    for s in (-1,1):
        block(nm,(s*.85,-.247,1.645),(.112,.041,.157),I,.009,.004)
        rivet(nm,s*.85,1.645,.267,.021)
        for h in [1.628,1.675]:
            slab(nm,[(s*.69,h),(s*.42,h+.009),(s*.19,h-.002)],.255,.257,W)
    nm = "08 | Tapered flue"
    def row(w,d,z):
        return [Vector((x,y,z)) for x,y in rect(0,(.27-d)/2,w,d+.27,.041)]
    loft(nm,[row(1.90,.166,1.744),row(.963,.062,2.251)],[L],(C,L))
    block(nm,(0,.093,2.27),(1.066,.374,.078),R,.014,.013)
    for j in range(2):
        for s in (-1,1):
            block(nm,(s*.24,.101,2.375+.133*j),(.475,.358,.130),
                  L if s==1-j*2 else C,.014,.010,R)
    block(nm,(0,.087,2.61),(1.064,.386,.08),C,.015,.011,R)
    # Shallow decorative strips with the same slope as the plaster hood.
    for s in (-1,1):
        rail = []
        for width,depth,z in [(.822,.166,1.742),(.394,.062,2.251)]:
            rail.append([Vector((x,y,z)) for x,y in rect(s*width,-depth,.096,.036)])
        loft(nm,rail,[R],(R,R))
    nm = "09 | Grate"
    for s in (-1,1):
        block(nm,(s*.319,-.04,.232),(.044,.32,.041),I,.008)
        block(nm,(s*.319,-.181,.263),(.046,.046,.212),I,.007)
        turn(nm,[(.026,0),(.033,.009),(.032,.027),(.018,.044)],[I,G,I],
             (I,I),8,Vector((s*.319,-.181,.354)))
    block(nm,(0,-.174,.221),(.831,.043,.051),I,.013)
    nm = "10 | Logs and coals"
    for i in range(9):
        x = .09*(i-4)
        turn(nm,[(.053,.16),(.061,.173),(.038,.20)],[S,E],(S,E),6,Vector((x,-.079,0)))
    rod(nm,(-.43,-.133,.265),(.42,.005,.327),.073,D,(A,A),9)
    rod(nm,(.42,-.128,.258),(-.365,-.026,.339),.06,W,(A,A),9)
    rod(nm,(-.354,-.134,.343),(.283,-.036,.386),.046,U,(D,A),8)
    for i in range(7):
        x = .078*(i-3)
        slab(nm,lozenge(x,.224+.005*cos(i),.035,.014),.195,.198,E)
    flame("11 | Hearth flame",-.21,-.078,.346,.22,.345)
    flame("11 | Hearth flame",.20,-.061,.334,.22,.38)
    flame("11 | Hearth flame",-.02,-.077,.357,.31,.572)


def chair():
    nm = "01 | Seat"
    plank(nm,(0,-.024,.414),(.44,.418,.031),D,.01)
    for j in range(4):
        plank(nm,((j-1.5)*.12,-.025,.437),(.117,.45,.046),
              [W,A,A,W][j],.012,.006,D)
    nm = "02 | Splayed uprights"
    for s in (-1,1):
        for end in (-1,1):
            rings = []
            levels = [(.201,.215,.0,.062),(.184,.182,.324,.052),(.184,.182,.421,.061)]
            if end==1:
                levels.extend([(.189,.212,.904,.055),(.186,.213,.968,.064),
                               (.186,.213,.981,.045)])
            for dx,dy,z,w in levels:
                rings.append([Vector((x,y,z)) for x,y in rect(s*dx,end*dy,w,w,.007)])
            loft(nm,rings,[W,A]+([W,A,H] if end==1 else []),(D,A))
            plank(nm,(s*.20,end*.213,.035),(.069,.069,.05),I,.008,.005)
        block(nm,(s*.184,0,.367),(.045,.374,.069),D,.005)
        block("03 | Stretchers",(s*.192,0,.17),(.033,.395,.039),W,.006)
    for end in (-1,1):
        block(nm,(0,end*.18,.37),(.376,.051,.08),W,.007,.005,D)
    block("03 | Stretchers",(0,-.196,.152),(.397,.039,.038),A,.005,.003,D)
    for s in (-1,1):
        rivet("03 | Stretchers",s*.184,.368,.211,.012)
    nm = "04 | Fretwork"
    block(nm,(0,.192,.55),(.34,.042,.067),A,.01,.005,D)
    for s in (-1,1):
        slab(nm,[(0,.574),(s*.12,.574),(s*.077,.703),(s*.123,.865),
                 (0,.865),(0,.796),(s*.061,.716),(0,.636)],-.224,-.182,W,D)
        rivet(nm,s*.187,.894,-.181,.014)
    outline = [(-.178,.831),(.178,.831),(.17,.928),(.096,.949),
               (.043,.986),(0,1),(-.043,.986),(-.096,.949),(-.17,.928)]
    slab(nm,outline,-.238,-.171,A,D,bevel=.008)
    slab(nm,lozenge(0,.904,.166,.127),-.172,-.164,D)
    slab(nm,lozenge(0,.904,.106,.083),-.166,-.156,G)


def bench():
    nm = "01 | Seat"
    plank(nm,(0,0,.406),(1.325,.316,.038),D,.02,.007)
    for s in (-1,1):
        plank(nm,(0,.101*s,.434),(1.45,.198,.052),A if s==1 else W,.023,.008,D)
        block(nm,(0,.141*s,.351),(1.209,.03,.074),A,.017,.006,D)
    nm = "02 | Trestles"
    outline = [(-.182,0),(-.085,0),(-.06,.064),(0,.092),(.06,.064),
               (.085,0),(.182,0),(.182,.043),(.133,.138),(.105,.276),
               (.144,.334),(.163,.348),(.163,.405),(-.163,.405),(-.163,.348),
               (-.144,.334),(-.105,.276),(-.133,.138),(-.182,.043)]
    for s in (-1,1):
        slab(nm,outline,.5*s-.052,.5*s+.052,W,D,x=Y,y=Z,bevel=.006)
        for end in (-1,1):
            plank(nm,(s*.5,.136*end,.024),(.112,.10,.041),I,.007)
        rivet(nm,s*.5,.351,.156,.016)
        block(nm,(s*.579,0,.203),(.031,.096,.154),A,.007,.003)
    block("03 | Through tenon",(0,0,.202),(1.24,.078,.078),D,.01,.007)

def torch():
    nm = "01 | Backplate"
    profile = [(-.083,.08),(0,0),(.083,.08),(.083,.304),
               (.059,.354),(0,.391),(-.059,.354),(-.083,.304)]
    slab(nm,profile,-.13,-.097,I,bevel=.007,glint=P)
    for z in [.077,.317]:
        rivet(nm,0,z,-.097,.015)
    slab(nm,lozenge(0,.21,.052,.094),-.098,-.089,G)
    nm = "02 | Scroll"
    sweep(nm,[(Vector((0,y,z)),w) for y,z,w in
              [(.11,.115,.022),(.034,.111,.021),(-.027,.133,.019),
               (-.058,.195,.021),(-.058,.25,.021)]],[I,I,I,I],X,6)
    rod(nm,(0,.101,.224),(0,-.061,.192),.014,I,n=6)
    nm = "03 | Brass cresset"
    turn(nm,[(.028,.173),(.035,.195),(.031,.214),(.027,.326),
              (.042,.341),(.063,.365),(.077,.416),(.077,.441),(.058,.444)],
         [I,G,W,G,I,I,G,I],(I,I),10,-Y*.052)
    for i in range(4):
        a = tau*i/4+pi/4
        rod(nm,direction(a)*.057-Y*.052+Z*.357,
            direction(a)*.080-Y*.052+Z*.425,.006,P,n=5)
    flame("04 | Torch light",0,-.052,.434,.148,.256)


def crest():
    # A single non-interactive heraldic relief, with a goblet and crossed ornamental silhouettes.
    nm = "01 | Heraldic relief"
    for s in (-1,1):
        def shape(points):
            return [(s*x,z) for x,z in points]
        slab(nm,shape([(-.485,.050),(-.445,.009),(.518,1.019),(.479,1.059)]),-.078,-.044,W,D)
        slab(nm,shape([(-.511,.036),(-.467,0),(-.409,.061),(-.47,.113)]),-.081,-.034,G,I)
        profile = [(.249,1.062),(.394,1.012),(.446,1.052),(.481,1.012),
                   (.526,1.053),(.556,1.018),(.51,.976),(.553,.931),
                   (.516,.892),(.555,.788),(.6,.762),(.559,.729),
                   (.477,.737),(.424,.767),(.38,.813),(.429,.815),
                   (.442,.878),(.371,.946),(.305,.966),(.274,.948)]
        slab(nm,shape(profile),-.082,-.016,I,P)
        slab(nm,shape([(.60,.762),(.559,.729),(.477,.737),(.424,.767),
                       (.38,.813),(.429,.815),(.492,.775),(.548,.765)]),-.018,-.009,P)
        slab(nm,shape([(.249,1.062),(.394,1.012),(.355,.996),(.28,1.018),
                       (.274,.948)]),-.018,-.009,P)
        rivet(nm,s*.475,.957,-.016,.024)
    nm = "02 | Escutcheon"
    outline = [(-.37,.846),(-.217,.861),(0,.929),(.217,.861),(.37,.846),
               (.351,.519),(.316,.358),(.204,.224),(0,.084),
               (-.204,.224),(-.316,.358),(-.351,.519)]
    for scale,lo,hi,c,edge in [(1,-.045,.022,I,P),(.948,.018,.040,G,G),
                                (.859,.035,.053,V,D)]:
        slab(nm,[(x*scale,.553+(z-.553)*scale) for x,z in outline],
             lo,hi,c,edge,bevel=.006)
    for s in (-1,1):
        for x,z in [(.327,.78),(.316,.518),(.284,.380),(.18,.255),(.132,.844)]:
            rivet(nm,s*x,z,.041,.009,I)
    nm = "03 | Golden cup"
    cup = [(-.145,.684),(.145,.684),(.117,.567),(.086,.516),(.028,.476),
           (.022,.405),(.055,.373),(.114,.362),(.114,.339),(-.114,.339),
           (-.114,.362),(-.055,.373),(-.022,.405),(-.028,.476),
           (-.086,.516),(-.117,.567)]
    slab(nm,cup,.052,.072,G,bevel=.004)
    block(nm,(0,-.074,.675),(.32,.02,.035),G,.006,.002)
    slab(nm,lozenge(0,.585,.085,.11),.071,.079,V)
    slab(nm,lozenge(0,.585,.036,.058),.078,.085,Q)
    for x in [-.076,0,.076]:
        slab(nm,lozenge(x,.754-abs(x)*.18,.034,.070),.052,.066,Q)


def hide():
    # A flat tawny piebald hide, with a dark undercut and inset cream field.
    right = [(.176,-1.025),(.183,-.943),(.252,-.785),(.457,-.801),
             (.59,-.949),(.675,-.886),(.571,-.674),(.444,-.514),
             (.415,-.263),(.389,-.074),(.433,.198),
             (.486,.389),(.591,.498),(.662,.712),(.559,.769),
             (.437,.621),(.304,.614),(.218,.741),(.177,.873),
             (.089,1.006),(0,1.025)]
    outline = [(0,-.989)] + right + [(-x,y-.019*sin(5*y)) for x,y in reversed(right[:-1])]
    def field(name,points,lo,hi,c):
        slab(name,points,lo,hi,c,x=X,y=Y)
    def inset(width):
        points = [Vector((x,y,0)) for x,y in outline]
        inside = []
        for i,v in enumerate(points):
            a = Z.cross(v-points[i-1]).normalized()
            b = Z.cross(points[(i+1)%len(points)]-v).normalized()
            j = v + (a+b)*width/max(.4,1+a.dot(b))
            inside.append((j.x,j.y))
        return inside
    field("01 | Underhide",outline,0,.0045,U)
    field("02 | Tawny edge",inset(.011),.003,.007,A)
    field("03 | Ivory field",inset(.034),.006,.0095,Q)
    field("04 | Chestnut",[
        (-.21,-.65),(-.061,-.786),(.101,-.69),(.183,-.498),(.116,-.405),
        (.14,-.26),(.061,-.123),(.098,-.053),(-.01,.42),(-.10,.513),
        (-.21,.408),(-.203,.204),(-.272,.059),(-.124,-.089),
        (-.178,-.231),(-.167,-.416)],.008,.012,W)
    for x,y,w,h,t,c in [(.236,.154,.108,.206,.034,A),(.305,.448,.092,.074,.035,W),
                        (.038,.688,.108,.178,.019,A),(-.335,.389,.056,.098,.016,A),
                        (-.337,-.531,.072,.156,.017,D),(.325,-.568,.086,.134,.021,A),
                        (-.247,-.25,.063,.098,.009,A),(.213,-.216,.054,.091,.012,D),
                        (-.035,-.391,.064,.18,.021,D),(-.069,.197,.057,.18,.027,D)]:
        shape = [(x+w*u+t*v,y+h*v) for u,v in
                 [(-.85,-.66),(-.11,-1),(.65,-.58),(1,.17),(.61,.49),
                  (.45,1),(-.49,.76),(-1,.04)]]
        field("05 | Mottling",shape,.008,.013 if c==D else .0115,c)


def mug():
    nm = "01 | Oak tankard"
    turn(nm,[(.05,0),(.061,.014),(.065,.071),(.057,.142),(.052,.15),(.043,.15),
             (.042,.122)], [D,[W,A,A,W]*3,[W,A,A,W]*3,D,A,D],(D,D),12)
    for r,z in [(.064,.02),(.062,.13)]:
        turn("02 | Iron",[(r-.006,z-.009),(r,z-.009),(r+.002,z+.007),
                           (r,z+.01),(r-.006,z+.01)],[I,I,P,I,D],n=12)
    sweep("03 | Bent handle",[(Vector((x,0,z)),.011) for x,z in
          [(.048,.119),(.091,.12),(.11,.097),(.108,.063),(.082,.038),(.047,.038)]],
          [I,A,A,A,I],Y,6)
    turn("04 | Head",[(.051,.134),(.055,.151),(.049,.161),(.027,.166)],[T,Q,Q],(T,Q),12)
    for x,y,z,r in [(-.036,-.029,.161,.015),(-.017,-.04,.164,.013),
                    (.025,.014,.163,.012),(-.029,-.042,.134,.011)]:
        turn("04 | Head",[(r*.4,-r*.84),(r,0),(r*.6,r*.82)],[Q,Q],(Q,Q),7,
             Vector((x,y,z)))


def candle():
    nm = "01 | Dish"
    turn(nm,[(.036,0),(.05,.007),(.071,.024),(.073,.033),(.067,.037),
             (.061,.026),(.041,.019)],[I,I,G,G,I,I],(I,I),12)
    turn("02 | Wax",[(.036,.016),(.038,.033),(.032,.048),(.03,.148),
                      (.022,.154),(.013,.145)], [Q,Q,Q,Q,T],(Q,T),10)
    for i in range(5):
        d = direction(i*tau/5)
        span = .022+.009*i
        turn("03 | Drips",[(.003,-span),(.008,-span+.007),(.006,0),(.005,.004)],
             [Q,Q,Q],(Q,Q),6,d*.028+Z*.145)
    rod("04 | Wick",(0,0,.137),(.003,0,.165),.003,I,n=6)
    flame("05 | Light",.002,0,.157,.031,.064)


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


def build(name, fn):
    clean()
    fn()
    if name == 'HallHearth':
        # Reuse blacksmith and timber pigments in the large one-off mesh.
        for _, _, palette in sections.values():
            palette[:] = [{U:D, I:S, W:D}.get(c,c) for c in palette]
    coords = [v for data in sections.values() for v in data[0]]
    mins = Vector([min(v[i] for v in coords) for i in range(3)])
    maxs = Vector([max(v[i] for v in coords) for i in range(3)])
    delta = (mins+maxs)*.5
    delta.z = mins.z
    for points, _, _ in sections.values():
        for j,p in enumerate(points):
            points[j] = p-delta
    print("pivot correction",name,delta)
    vs, fs, cs = [], [], []
    for part_name, data in sections.items():
        make_mesh(part_name, data)
        vertices, faces, colors = data
        fs.extend(tuple(len(vs)+i for i in face) for face in faces)
        vs.extend(vertices)
        cs.extend(colors)
    # A separate editable multi-part source, with no world, camera or texture dependencies.
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.region_3d.view_distance = max(maxs-mins) * 1.95
                space.region_3d.view_location = (0,0,(maxs.z-mins.z)/2)
                space.shading.color_type = "MATERIAL"
                space.overlay.show_floor = False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(name+".blend")),check_existing=False)
    # Consolidate into a single static mesh for the game.
    obj = make_mesh(name,(vs,fs,cs))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(ART/(name+".fbx")),check_existing=False,
        use_selection=True,object_types={"MESH"},global_scale=1.0,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    bbox = extents(obj)
    assert bbox[0][2] == 0.0 and bbox[1][2] > 0, bbox
    return bbox


def verify(name, expected):
    bpy.ops.import_scene.fbx(filepath=str(ART/(name+".fbx")),use_anim=False,
        use_image_search=False,mtl_name_collision_mode="REFERENCE_EXISTING")
    obj, = bpy.context.selected_objects
    assert obj.type == "MESH" and obj.location.length < .00001, name
    assert all(abs(a-b)<.00002 for k,row in enumerate(extents(obj)) for a,b in zip(row,expected[k])), name
    assert all(len(f.vertices)==3 for f in obj.data.polygons), name
    assert len(obj.data.polygons) <= 5000, (name,len(obj.data.polygons))
    print("FBX OK:",name,expected,len(obj.data.polygons),"tris",
          [m.name for m in obj.data.materials],flush=True)
    return obj

def preview(objs):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 8
    s.cycles.max_bounces = 3
    s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = 1664, 1024
    s.render.resolution_percentage = 100
    s.render.filepath = str(HERE/"HallProps.png")
    s.world = bpy.data.worlds.new("Sky")
    s.world.color = (.4,.45,.55)
    for m in bpy.data.materials:
        if m.name.startswith(("Hall_Ember","Hall_Flame","Hall_Core")):
            bsdf = m.node_tree.nodes.get("Principled BSDF")
            bsdf.inputs["Emission Color"].default_value = bsdf.inputs["Base Color"].default_value
            bsdf.inputs["Emission Strength"].default_value = 1.8
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.0004))
    slate = bpy.data.materials.new("Backdrop")
    slate.diffuse_color = (.10,.098,.115,1)
    bpy.context.object.data.materials.append(slate)
    target = Z*1.158 - Y*.20
    for obj,(x,y,z,a) in zip(objs,[
          (-1.33,.52,0,-.19),(.255,-.69,0,.23),(1.48,-.69,0,-.19),
          (2.10,.38,1.45,-.55),(.70,.45,1.25,.10),
          (-1.48,-.89,0,1.24),(1.08,-.61,.46,-.15),(1.84,-.80,.46,.1)]):
        obj.location = (x,y,z)
        obj.rotation_euler.z = a
    bpy.ops.object.camera_add(location=(0,-7.9,4.94))
    cam = s.camera = bpy.context.object
    cam.rotation_euler = (target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 6.09
    for p,energy,color,size in [((-4,-4,5),410,(1,.8,.59),4.0),
                               ((1.1,1.3,4.2),455,(.70,.85,1),2.6),
                               ((1,-4,1.9),92,(1,.93,.83),2.6)]:
        bpy.ops.object.light_add(type="AREA",location=p)
        light = bpy.context.object
        light.rotation_euler = (target-light.location).to_track_quat("-Z","Y").to_euler()
        light.data.energy, light.data.color, light.data.size = energy, color, size
    for p,power in [((-1.41,.10,.52),22),((1.99,.20,2.05),3)]:
        bpy.ops.object.light_add(type="POINT",location=p)
        light = bpy.context.object
        light.data.energy,light.data.color,light.data.shadow_soft_size = power,(1,.27,.055),.18
    bpy.ops.render.render(write_still=True)


props = {"HallHearth":hearth, "HallChair":chair, "HallBench":bench, "HallTorch":torch,
         "HallCrest":crest, "HallHide":hide, "HallTankard":mug, "HallCandle":candle}
dimensions = {name:build(name,fn) for name,fn in props.items()}
clean()
imported = [verify(name,dim) for name,dim in dimensions.items()]
if "--preview" in sys.argv:
    preview(imported)
