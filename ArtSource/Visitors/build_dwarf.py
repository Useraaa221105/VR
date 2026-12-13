"""Original tavern patron: Bram the brassworker. Blender 5.x background build.
blender --background --factory-startup --python build_dwarf.py [-- --preview]
Metres, +Z up, front -Y. Named vertex groups keep both poses editable in the .blend.
"""
from pathlib import Path
from math import sin, cos, pi
import tempfile
import shutil
import sys
import bpy
import bmesh
from mathutils import Vector, Euler

HOME = Path(__file__).resolve().parent
TARGET = HOME.parents[1] / 'Assets/Game/Tavern/Art/Visitors/Resources/PodzVisitorArt'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.render.resolution_percentage = 100


def pigment(label, code, metal=0., rough=.62):
    m=bpy.data.materials.new('DW_'+label+'_'+code)
    rgb=[int(code[i:i+2],16)/255 for i in (0,2,4)]
    color=tuple((v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4) for v in rgb)+(1.,)
    m.diffuse_color=color
    m.metallic=metal
    m.roughness=rough
    if not m.node_tree:
        m.use_nodes=True
    n=m.node_tree.nodes.get('Principled BSDF')
    n.inputs['Base Color'].default_value=color
    n.inputs['Metallic'].default_value=metal
    n.inputs['Roughness'].default_value=rough
    return m


ink=pigment('Charcoal','30242A')
sole=pigment('Chocolate','4D3026')
leather=pigment('Chestnut','86503A')
blue=pigment('Indigo','283852')
slate=pigment('Serge','465F7E')
ochre=pigment('Ochre','D28331')
brass=pigment('Brass','E7B865',.48,.33)
bronze=pigment('Bronze','A96A34',.32,.44)
glass=pigment('Petrol','277084',.11,.2)
sky=pigment('Aquamarine','8FD4DD',.05,.25)
skin=pigment('Apricot','E3A073')
blush=pigment('Rosewood','D77D5F')
beard=pigment('Smoke','80736C')
silver=pigment('Pewter','B8ADA0')
ivory=pigment('Flax','E9DCC3')
white=pigment('Linen','FFF1D8')

V=[]; F=[]; M=[]; smooth=[]; groups=[]
dz=0.


def part(name):
    groups.append((name,len(V)))


def polygon(ids, mat, soft=False):
    F.append(tuple(ids)); M.append(mat); smooth.append(soft)


def loft(rows, mat, soft=False, caps=True, loop=False):
    """Connected cross-sections, with crisp material changes, separate cap normals."""
    base=len(V)
    n=len(rows[0])
    for row in rows:
        assert len(row)==n
        V.extend(tuple(p) for p in row)
    count=len(rows) if loop else len(rows)-1
    tints=mat if isinstance(mat,(tuple,list)) else [mat]*count
    assert len(tints)==count
    if caps and not loop:
        polygon(reversed(range(base,base+n)),tints[0])
        last=base+(len(rows)-1)*n
        polygon(range(last,last+n),tints[-1])
    for j in range(count):
        a=base+j*n
        b=base+((j+1)%len(rows))*n
        for i in range(n):
            k=(i+1)%n
            polygon((a+i,a+k,b+k,b+i),tints[j],soft)


def oval(p, radii, mat, n=9, levels=5, rot=(0,0,0), soft=True):
    # Low-poly closed ellipsoid; small clipped poles prevent pinched UV-sphere fans.
    x,y,z=radii
    r=Euler(rot).to_matrix()
    q=Vector(p)
    rows=[]
    for i in range(levels):
        a=(i/(levels-1)-.5)*pi*.874
        rows.append([q + r @ Vector((x*cos(a)*cos(2*pi*k/n), y*cos(a)*sin(2*pi*k/n), z*sin(a)))
                     for k in range(n)])
    loft(rows,mat,soft)


def stack(data, mat, n=12, soft=False, phase=0):
    """Rings listed as (z, x centre, y centre, x radius, y radius)."""
    loft([[(x+w*cos(phase+2*pi*i/n),y+d*sin(phase+2*pi*i/n),z)
           for i in range(n)] for z,x,y,w,d in data],mat,soft)


def hose(path, radii, mat, n=8, axis=(0,1,0), soft=False, flat=1., closed=False):
    """Swept profile with a parallel-transported frame; flat scales the first axis."""
    pts=list(map(Vector,path))
    radii=radii if isinstance(radii,(list,tuple)) else [radii]*len(pts)
    assert len(radii)==len(pts)
    u=Vector(axis)
    rows=[]
    for i,(p,r) in enumerate(zip(pts,radii)):
        back=pts[i-1] if closed or i>0 else p
        fore=pts[(i+1)%len(pts)] if closed or i+1<len(pts) else p
        t=(fore-back).normalized()
        u=u-t*u.dot(t)
        if u.length<.001:
            u=t.orthogonal()
        u.normalize()
        v=t.cross(u).normalized()
        rows.append([p+u*(r*flat*cos(2*pi*j/n))+v*(r*sin(2*pi*j/n)) for j in range(n)])
    loft(rows,mat,soft,loop=closed)


def band(a,b,r0,r1,mat,n=10):
    hose([a,b],[r0,r1],mat,n,axis=(1,0,0))


def torus(p, radius, tube, mat, n=12, m=5, rot=(0,0,0)):
    center=Vector(p)
    transform=Euler(rot).to_matrix()
    rows=[]
    for i in range(n):
        c,s=cos(2*pi*i/n),sin(2*pi*i/n)
        rows.append([center+transform@Vector(((radius+tube*cos(2*pi*j/m))*c,
                     tube*sin(2*pi*j/m),(radius+tube*cos(2*pi*j/m))*s)) for j in range(m)])
    loft(rows,mat,loop=True)


def block(p, dims, mat, rot=(0,0,0), cut=.15):
    w,d,h=(a/2 for a in dims)
    world=Euler(rot).to_matrix()
    b=min(w,h)*cut
    profile=[(-w+b,-h),(w-b,-h),(w,-h+b),(w,h-b),(w-b,h),(-w+b,h),(-w,h-b),(-w,-h+b)]
    loft([[Vector(p)+world@Vector((x,s*d,z)) for x,z in profile] for s in (-1,1)],mat)


def rivet(p,r,mat=brass):
    x,y,z=p
    band((x,y+.002,z),(x,y-.003,z),r,r*.8,mat,7)


def boots_and_trousers(s,standing):
    side='L' if s>0 else 'R'
    x=.138*s
    y=(.004 if standing else -.219)
    # Flat soles, lifted toecaps, broad turned-down cuffs, double buckle.
    part('Boot.'+side)
    stack([(0,x,y-.047,.085,.139),(.016,x,y-.049,.089,.145),
           (.036,x,y-.050,.089,.145),(.045,x,y-.051,.091,.146),
           (.065,x,y-.052,.090,.143),(.096,x,y-.044,.085,.132),
           (.122,x,y-.016,.076,.096),(.162,x,y,.071,.077),
           (.200,x,y+.007,.075,.075),(.242,x,y+.008,.083,.083),
           (.276,x,y+.008,.084,.083)],
           [ink,ink,bronze,leather,leather,leather,leather,sole,leather,leather],12)
    stack([(.226,x,y+.008,.084,.084),(.230,x,y+.008,.091,.091),
           (.266,x,y+.008,.093,.093),(.274,x,y+.008,.090,.090),
           (.282,x,y+.008,.078,.078)],[bronze,sole,bronze,leather],10)
    stack([(.129,x,y-.010,.080,.096),(.156,x,y-.003,.078,.086)],sole,10)
    block((x,y-.102,.142),(.052,.012,.035),brass,cut=.22)
    block((x,y-.110,.142),(.031,.006,.019),sole)
    rivet((x+s*.041,y-.069,.249),.0085)
    part('Breeches.'+side)
    knee=Vector((s*.144,y-.015,.423 if standing else .470))
    ankle=Vector((x,y+.010,.24))
    mid=ankle.lerp(knee,.54)
    hose([ankle,ankle.lerp(knee,.28),mid,ankle.lerp(knee,.84),knee],
         [.068,.080,.086,.087,.091],[blue,slate,blue,blue],10,axis=(1,0,0))
    hip=Vector((s*.093,.010,.535+dz))
    hose([hip,hip.lerp(knee,.33),hip.lerp(knee,.75),knee],
         [.099,.113,.100,.090],blue,10,axis=(1,0,0),soft=True)
    oval(knee,(.093,.094,.092),blue,10,6)
    # Patch at the knee, sewn to the work trousers.
    oval(knee+Vector((0,-.069,.008)),(.076,.032,.064),slate,9,5,soft=False)


def body():
    part('Padded doublet')
    stack([(.466,0,.012,.154,.117),(.501,0,.010,.200,.150),
           (.582,0,0,.225,.168),(.641,0,-.004,.230,.177),
           (.705,0,-.006,.245,.178),(.793,0,.002,.244,.165),
           (.850,0,.005,.232,.139),(.886,0,.008,.185,.121),
           (.910,0,.003,.114,.091)],
          [blue,slate,blue,blue,blue,slate,slate,blue],16)
    stack([(.469,0,.012,.157,.121),(.489,0,.012,.194,.151),
           (.503,0,.011,.204,.153)],[ochre,bronze],16)
    # A shoulder yoke and standing collar, visible from the gallery above.
    stack([(.806,0,.002,.245,.162),(.839,0,.004,.239,.152),
           (.874,0,.006,.218,.139),(.904,0,.012,.156,.125),
           (.928,0,.012,.121,.098)],[bronze,ochre,ochre,sole],16)
    stack([(.873,0,.006,.160,.119),(.914,0,.006,.155,.115),
           (.942,0,.006,.143,.109)],[blue,slate],14)
    part('Work apron')
    # Concentric keyed cross-sections let the leather bib follow the rounded belly.
    apron=[(.495,.168,-.152,.043),(.592,.186,-.175,.055),
           (.657,.179,-.190,.050),(.725,.171,-.188,.043),
           (.804,.151,-.172,.039),(.855,.141,-.151,.031)]
    rows=[]
    for z,w,y,curve in apron:
        front=[(w*t,y+curve*t*t,z) for t in (-1,-.67,-.33,0,.33,.67,1)]
        rows.append(front+[(x,yy+.015,zz) for x,yy,zz in reversed(front)])
    loft(rows,leather)
    for s in (-1,1):
        path=[(s*w,y+curve-.003,z) for z,w,y,curve in apron]
        hose(path,.006,sole,6)
        # Suspenders tuck behind the brass shoulder rings and cross over the back.
        hose([(s*.139,-.138,.810),(s*.169,-.104,.858),
              (s*.170,-.048,.887),(s*.153,.044,.895),
              (s*.145,.098,.871),(s*.114,.154,.801),
              (-s*.105,.157,.647)],.026,leather,7,axis=(0,1,0),flat=.34)
        torus((s*.156,-.135,.839),.021,.005,brass,10,5,rot=(0,.06,s*.27))
        rivet((s*.157,-.150,.783),.008)
        for z in (.693,.723,.753):
            block((s*.147,-.161,z),(.004,.005,.015),ochre,rot=(.09,0,0))
    part('Girdle and clasp')
    stack([(.555,0,-.008,.234,.178),(.563,0,-.008,.240,.182),
           (.625,0,-.008,.240,.188),(.632,0,-.008,.233,.187)],
          [bronze,sole,bronze],16)
    block((0,-.195,.594),(.122,.024,.079),brass,cut=.30)
    block((0,-.210,.594),(.091,.012,.054),sole,cut=.29)
    block((0,-.218,.594),(.033,.009,.033),brass,rot=(0,pi*.25,0))
    block((0,-.223,.594),(.017,.005,.017),glass,rot=(0,pi*.25,0))
    for s in (-1,1):
        block((s*.113,-.171,.595),(.028,.023,.080),leather,rot=(0,0,s*.48))
        rivet((s*.115,-.185,.607),.0065)
    # Off-centre folded pouch, latched shut with a metal button.
    block((-.206,-.079,.574),(.095,.066,.118),sole,rot=(0,-.12,-.65),cut=.27)
    block((-.225,-.104,.590),(.094,.021,.067),leather,rot=(0,-.12,-.65),cut=.42)
    rivet((-.229,-.118,.580),.012)
    block((0,.172,.708),(.075,.024,.075),leather,rot=(0,pi/4,0))
    band((0,.183,.708),(0,.190,.708),.014,.011,brass,8)


def arm(s,standing):
    side='L' if s>0 else 'R'
    part('Padded sleeve.'+side)
    shoulder=Vector((s*.219,.002,.826))
    elbow=Vector((s*(.303 if standing else .321),-.009 if standing else -.039,.663))
    wrist=Vector((s*.312,-.060,.505) if standing else (s*.241,-.166,.622))
    hose([shoulder+Vector((-s*.022,0,.017)),shoulder,shoulder.lerp(elbow,.38),
          shoulder.lerp(elbow,.73),elbow],[.094,.112,.108,.095,.077],
         [slate,blue,blue,slate],11,axis=(0,1,0))
    oval(shoulder+Vector((0,.006,.010)),(.107,.116,.087),blue,10,5,soft=False)
    # Ochre piped turned cuff and traditional chevron on each shoulder.
    hose([shoulder.lerp(elbow,t) for t in (.42,.47,.58,.65,.77,.80,.88,.93)],
         [.109,.111,.109,.109,.100,.098,.096,.094],[bronze,ochre,leather,ochre,bronze,blue,bronze],11)
    block((s*.319,-.029,.831),(.025,.072,.072),bronze,rot=(pi/4,s*.24,.0))
    block((s*.333,-.030,.835),(.012,.045,.045),brass,rot=(pi/4,s*.24,.0))
    block((s*.341,-.030,.837),(.009,.025,.025),blue,rot=(pi/4,s*.24,.0))
    part('Leather bracer.'+side)
    oval(elbow,(.078,.078,.076),skin,10,5)
    hose([elbow,elbow.lerp(wrist,.32),elbow.lerp(wrist,.67),wrist],
         [.076,.079,.066,.054],skin,10,soft=True)
    hose([elbow.lerp(wrist,t) for t in (.39,.42,.52,.58,.83,.91,.93)],
         [.080,.082,.079,.075,.066,.065,.061],
         [leather,brass,sole,leather,brass,sole],10)
    part('Hands.'+side)
    if standing:
        center=wrist+Vector((-.013*s,-.021,-.045))
        oval(center,(.051,.052,.063),skin,10,6,rot=(0,.12*s,0))
        for i in range(4):
            x=s*(.262+i*.026)
            y=center.y-.017
            z=center.z-.030+abs(i-1.35)*.006
            hose([(x,y+.002,z+.009),(x,y-.006,z-.015),
                  (x,y-.002,z-.039),(x-s*.004,y+.023,z-.042),
                  (x-s*.006,y+.036,z-.029)],[.015,.016,.014,.013,.009],skin,7,axis=(1,0,0),soft=True)
        oval((s*.284,center.y-.049,center.z+.003),(.023,.024,.049),skin,8,5,rot=(-.3,-s*.32,0))
    else:
        # Hands rest just below the 0.71 m underside of the service table.
        center=Vector((s*.192,-.213,.607))
        oval(center,(.074,.060,.041),skin,10,6,rot=(.09,-s*.11,s*.36))
        for i in range(4):
            x=s*(.141+i*.028)
            y=-.249-.013*cos((i-1.2)*1.15)
            z=.608-.002*abs(i-1.4)
            hose([(x+s*.015,y+.043,z+.011),(x,y+.010,z+.005),
                  (x-s*.008,y-.013,z-.013),(x-s*.010,y-.016,z-.032),
                  (x-s*.014,y-.010,z-.044)],
                 [.016,.018,.016,.014,.009],skin,7,soft=True,axis=(1,0,0))
        oval((s*.137,-.213,.625),(.026,.043,.022),skin,9,5,rot=(0,0,-s*.82))
        if s>0:
            band((.199,-.257,.609),(.197,-.268,.600),.018,.018,brass,8)


def face():
    part('Head and ears')
    stack([(.872,0,-.003,.080,.065),(.910,0,-.011,.121,.096),
           (.962,0,-.015,.151,.120),(1.010,0,-.019,.159,.129),
           (1.058,0,-.020,.160,.129),(1.108,0,-.013,.155,.126),
           (1.155,0,-.005,.141,.116),(1.189,0,.000,.110,.094),
           (1.208,0,.007,.060,.051)],skin,18,True)
    for s in (-1,1):
        oval((s*.154,-.016,1.011),(.035,.033,.052),skin,9,6,rot=(0,s*.31,0))
        oval((s*.163,-.043,1.013),(.016,.009,.028),blush,8,5,rot=(0,s*.27,0))
        oval((s*.089,-.117,1.007),(.048,.029,.031),skin,10,6,rot=(0,0,s*.35))
        oval((s*.096,-.143,1.007),(.021,.007,.010),blush,10,5,rot=(0,0,s*.45))
    torus((.174,-.032,.967),.018,.0045,brass,11,5,rot=(0,0,.39))
    part('Kind eyes')
    for s in (-1,1):
        r=(0,-s*.046,s*.225)
        oval((s*.057,-.141,1.044),(.032,.013,.021),ink,12,6,rot=r)
        oval((s*.057,-.143,1.042),(.030,.013,.018),white,12,6,rot=r)
        oval((s*.054,-.154,1.043),(.014,.005,.016),glass,11,5,rot=r)
        oval((s*.054,-.158,1.044),(.009,.003,.012),ink,10,5,rot=r)
        oval((s*.054-.003,-.161,1.051),(.0039,.002,.0039),white,7,4)
        # Slightly asymmetrical arch; tapered brows and laugh lines.
        lift=.004 if s<0 else 0
        line=[(s*.017,-.146,1.080+lift),(s*.039,-.151,1.083+lift),
              (s*.066,-.145,1.080+lift),(s*.093,-.127,1.071+lift),
              (s*.117,-.102,1.057+lift)]
        hose(line,[.007,.012,.014,.009,.002],silver,8,flat=.82)
        hose([(x,y-.007,z+.004) for x,y,z in line],[.004,.008,.008,.006,.001],ivory,7,flat=.65)
        hose([(s*.091,-.132,1.032),(s*.106,-.121,1.037),
              (s*.119,-.105,1.040)],[.001,.0025,.0008],blush,5)
    part('Nose and smile')
    oval((0,-.142,1.031),(.029,.025,.051),skin,10,6)
    oval((0,-.174,1.004),(.045,.037,.032),blush,14,8)
    for s in (-1,1):
        oval((s*.033,-.169,.998),(.018,.020,.016),blush,10,6)
        oval((s*.029,-.190,.990),(.009,.0045,.0055),sole,7,4)
    # The small smiling mouth sits in the negative space between the moustache and chin tuft.
    oval((0,-.171,.950),(.044,.013,.017),blush,12,6)
    hose([(-.042,-.184,.962),(-.023,-.189,.952),(0,-.188,.946),
          (.023,-.189,.952),(.042,-.184,.962)],
         [.002,.0055,.0055,.0055,.002],ink,7,flat=.76)


def hair():
    part('Hair at nape')
    stack([(.883,0,.071,.10,.061),(.931,0,.072,.143,.096),
           (1.015,0,.062,.161,.098),(1.098,0,.038,.171,.114),
           (1.16,0,.007,.148,.132)],beard,14)
    for i in range(-3,4):
        a=i*.42
        x,y=.141*sin(a),.133*cos(a)+.024
        hose([(x*.90,y*.87,1.128),(x,y,1.066),(x*1.03,y+.014,.995),
              (x*1.04+.014,y+.012,.925+.011*(i%3)),
              (x*.89+.021,y,.882+.013*(i%3))],
             [.024,.041,.042,.032,.004],silver if i%2 else beard,8,axis=(sin(a),cos(a),0),flat=.64)
    part('Beard mantle')
    stack([(.713,0,-.169,.032,.026),(.747,0,-.160,.067,.043),
           (.813,0,-.143,.110,.061),(.883,0,-.117,.137,.071),
           (.944,0,-.089,.146,.080),(.986,0,-.065,.146,.071),
           (1.013,0,-.052,.144,.050)],beard,14)
    for s in (-1,1):
        hose([(s*.134,-.053,1.117),(s*.148,-.073,1.062),
              (s*.144,-.080,1.018),(s*.134,-.090,.970),(s*.128,-.100,.940)],
             [.031,.033,.028,.026,.008],silver,8)
        for i in range(3):
            x=.148-i*.029
            y=-.102-i*.027
            hose([(s*x,.025+y,.985-i*.011),(s*x,y,.939),
                  (s*(x-.005),y-.016,.883),
                  (s*(x-.026),y-.038,.815+i*.008),
                  (s*(x-.060),y-.050,.765+i*.016)],
                 [.010,.032,.032,.025,.003],(silver,beard,silver)[i],8,flat=.77)
        part('Braid.'+('L' if s>0 else 'R'))
        # Interlocked, offset chevrons wind down to a double brass ferrule on each side.
        for i in range(6):
            a=1 if i%2 else -1
            x=.097-i*.004
            y=-.174-i*.006
            z=.936-i*.024
            hose([(s*(x-a*.018),y+.009,z+.016),
                  (s*(x-a*.011),y-.007,z+.002),
                  (s*(x+a*.012),y-.008,z-.018),
                  (s*(x+a*.012),y+.010,z-.035)],
                 [.007,.017,.017,.007],ivory if i%2 else silver,8,flat=.79)
        x=s*.074; y=-.203
        stack([(.756,x,y,.022,.019),(.762,x,y,.027,.023),
               (.769,x,y,.026,.022),(.783,x,y,.024,.020),
               (.790,x,y,.027,.024),(.797,x,y,.024,.021)],
              [bronze,brass,leather,brass,bronze],9)
        hose([(x,y,.769),(x-s*.006,y-.002,.740),
              (x-s*.016,y-.005,.715),(x-s*.004,y-.006,.697)],
             [.017,.026,.017,.002],silver,8,flat=.78)
    part('Chin locks')
    for i in (-1,1,0):
        hose([(i*.024,-.164,.938),(i*.033,-.185,.900),
              (i*.036,-.204,.848),(i*.030,-.218,.792),
              (i*.017,-.218,.744),(i*.012-.006,-.201,.678+abs(i)*.036)],
             [.014,.033,.032,.028,.024,.002],silver if i else ivory,9,flat=.58)
    part('Handlebar moustache')
    for s in (-1,1):
        path=[(s*.002,-.170,.979),(s*.025,-.184,.977),(s*.055,-.182,.963),
              (s*.086,-.168,.954),(s*.114,-.153,.965),
              (s*.127,-.142,.982),(s*.120,-.141,.996)]
        hose(path,[.010,.018,.020,.020,.014,.008,.002],ivory,9,soft=True,flat=.88)
        hose([(x,y-.014,z-.003) for x,y,z in path[:-2]],
             [.001,.0035,.004,.004,.001],silver,6)


def cap():
    part('Ochre cap')
    stack([(1.097,0,.000,.169,.147),(1.112,0,.001,.179,.152),
           (1.160,-.005,.006,.183,.151),(1.195,-.018,.013,.174,.143),
           (1.225,-.034,.023,.155,.129),(1.254,-.042,.029,.125,.107),
           (1.270,-.044,.030,.063,.062),(1.274,-.046,.030,.020,.022)],
          [leather,ochre,ochre,ochre,ochre,ochre,bronze],16)
    for i in range(8):
        a=i*pi/4+.18
        hose([(x+w*cos(a),y+d*sin(a),z) for z,x,y,w,d in (
            (1.167,-.005,.006,.181,.150),(1.196,-.018,.013,.175,.145),
            (1.226,-.034,.023,.156,.130),(1.256,-.042,.029,.125,.107),
            (1.272,-.044,.030,.027,.027))],
             [.003,.004,.0045,.004,.002],bronze,6,axis=(cos(a),sin(a),0),flat=.53)
    stack([(1.268,-.046,.030,.022,.022),(1.278,-.046,.030,.021,.021),
           (1.280,-.046,.030,.014,.014)],[sole,brass],10)
    # A dark turn-up separates his white brows from the brass-and-copper head lamp glasses.
    stack([(1.096,0,.0,.169,.147),(1.101,0,.0,.176,.151),
           (1.109,0,.0,.181,.156),(1.123,0,.0,.184,.158),
           (1.153,0,.0,.187,.159),(1.164,0,.0,.186,.157),
           (1.169,0,.0,.181,.152)],[bronze,ochre,blue,sole,bronze,leather],18)
    part('Brass goggles')
    for s in (-1,1):
        x=s*.061
        band((x,-.119,1.163),(x,-.161,1.163),.056,.053,sole,14)
        band((x,-.160,1.163),(x,-.175,1.163),.055,.051,bronze,14)
        torus((x,-.175,1.163),.045,.008,brass,14,6)
        band((x,-.171,1.163),(x,-.178,1.163),.040,.038,glass,14)
        # Bent reflection on the coloured glass. No texture or transparency required.
        hose([(x-.026,-.179,1.164),(x-.021,-.179,1.179),
              (x-.009,-.179,1.187),(x+.005,-.179,1.188)],
             [.0015,.0035,.0035,.001],sky,6)
        hose([(x+.013,-.179,1.143),(x+.019,-.179,1.148),
              (x+.021,-.179,1.154)],[.001,.002,.001],sky,5)
        block((s*.131,-.113,1.143),(.057,.025,.026),leather,rot=(0,0,s*.78))
        block((s*.161,-.080,1.142),(.046,.025,.039),brass,rot=(0,0,s*1.01))
        block((s*.165,-.084,1.142),(.030,.028,.021),sole,rot=(0,0,s*1.01))
        rivet((s*.116,-.143,1.144),.007)
    block((0,-.161,1.157),(.062,.030,.023),brass,cut=.4)


def flush(name,collection,origin=(0,0,0)):
    pivot=Vector(origin)
    data=bpy.data.meshes.new(name)
    data.from_pydata([Vector(p)-pivot for p in V],[],F)
    for color in dict.fromkeys(M):
        data.materials.append(color)
    for f,color,soft in zip(data.polygons,M,smooth):
        f.material_index=data.materials.find(color.name)
        f.use_smooth=soft
    assert not data.validate(),name
    bm=bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),name
    assert all(f.calc_area()>1e-12 for f in bm.faces),name
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4],ngon_method='BEAUTY')
    bm.to_mesh(data)
    bm.free()
    data.update()
    ob=bpy.data.objects.new(name,data)
    collection.objects.link(ob)
    ob.location=pivot
    for j,(label,base) in enumerate(groups):
        end=groups[j+1][1] if j+1<len(groups) else len(V)
        if end>base:
            ob.vertex_groups.new(name=label).add(list(range(base,end)),1.,'REPLACE')
    V.clear();F.clear();M.clear();smooth.clear();groups.clear()
    return ob


def pose(standing):
    global dz
    dz=.188 if standing else 0.
    label='DwarfWalk' if standing else 'Dwarf'
    col=bpy.data.collections.new('Bram | '+('Standing' if standing else 'At table'))
    scene.collection.children.link(col)
    objects=[]
    for s in (-1,1):
        boots_and_trousers(s,standing)
        if standing:
            objects.append(flush('LegL' if s>0 else 'LegR',col,(s*.093,.010,.535+dz)))
    body_start=len(V)
    body()
    for s in (-1,1):
        arm(s,standing)
    face()
    hair()
    cap()
    if standing:
        for i in range(body_start,len(V)):
            x,y,z=V[i]
            V[i]=(x,y,z+dz)
    objects.append(flush('DwarfBody' if standing else 'Dwarf',col))
    bpy.context.view_layer.update()
    return label,objects


def report(label,items,stage):
    pts=[ob.matrix_world@v.co for ob in items for v in ob.data.vertices]
    lower=tuple(round(min(p[i] for p in pts),5) for i in range(3))
    upper=tuple(round(max(p[i] for p in pts),5) for i in range(3))
    triangles=0
    for ob in items:
        ob.data.calc_loop_triangles()
        triangles+=len(ob.data.loop_triangles)
        print(stage,ob.name,'origin',tuple(round(x,5) for x in ob.matrix_world.translation),
              'triangles',len(ob.data.loop_triangles),'slots',len(ob.data.materials))
        assert all(m and m.name.startswith('DW_') for m in ob.data.materials)
    print(stage,label,'bounds',lower,upper,'tris',triangles)
    assert abs(lower[2])<.0001
    assert abs(upper[2]-(1.28 if label=='Dwarf' else 1.468))<.0001
    assert abs(lower[0]+upper[0])<.002
    return lower,upper,triangles


def export_check(label,items,directory):
    result=report(label,items,'SOURCE')
    bpy.ops.object.select_all(action='DESELECT')
    for ob in items: ob.select_set(True)
    bpy.context.view_layer.objects.active=items[-1]
    path=str(directory/(label+'.fbx'))
    assert bpy.ops.export_scene.fbx(filepath=path,use_selection=True,object_types={'MESH'},
        global_scale=1.,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_mesh_modifiers=True,
        mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False,
        path_mode='STRIP',use_custom_props=False) == {'FINISHED'}
    bpy.ops.object.select_all(action='DESELECT')
    assert bpy.ops.import_scene.fbx(filepath=path,bake_space_transform=True)=={'FINISHED'}
    bpy.context.view_layer.update()
    opened=list(bpy.context.selected_objects)
    assert len(opened)==len(items) and all(ob.type=='MESH' for ob in opened)
    verified=report(label,opened,'REIMPORT')
    assert result==verified,(result,verified)
    for source in items:
        match=next(o for o in opened if o.name.split('.')[0]==source.name)
        assert (source.matrix_world.translation-match.matrix_world.translation).length < .0001
    for ob in opened:
        bpy.data.objects.remove(ob,do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True)


def arrange(objects):
    for name,items in objects.items():
        for ob in items:
            ob.location.x+=-.48 if name=='Dwarf' else .48
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=objects['Dwarf'][0]
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type!='VIEW_3D': continue
            space=area.spaces.active
            space.shading.type='SOLID'
            space.shading.color_type='MATERIAL'
            space.shading.show_cavity=True
            space.shading.cavity_type='WORLD'
            space.overlay.show_overlays=False
            rv=space.region_3d
            rv.view_location=(0,0,.77)
            rv.view_distance=1.93
            rv.view_rotation=Vector((-.7,4,-.68)).to_track_quat('-Z','Y')
    bpy.context.view_layer.update()


def point(ob,target):
    ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()


def preview():
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=6
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1024
    scene.render.resolution_y=904
    scene.world=bpy.data.worlds.new('Workshop daylight')
    scene.world.color=(.45,.48,.56)
    bpy.ops.mesh.primitive_plane_add(size=150,location=(0,0,-.0007))
    bpy.context.object.data.materials.append(pigment('Studio','A3AFBD'))
    for loc,power,sz,col in [((-2.5,-3,4),400,4,(1,.91,.81)),((3,-2.5,2),180,3,(.76,.84,1)),
                               ((2,2,4),530,3.5,(1,.88,.69))]:
        bpy.ops.object.light_add(type='AREA',location=loc)
        lamp=bpy.context.object
        lamp.data.energy=power
        lamp.data.color=col
        lamp.data.shape='DISK'
        lamp.data.size=sz
        point(lamp,(0,0,.7))
    bpy.ops.object.camera_add(location=(1.55,-5.8,2.37))
    cam=scene.camera=bpy.context.object
    cam.data.type='ORTHO'
    cam.data.ortho_scale=1.99
    point(cam,(0,-.035,.76))
    scene.render.filepath=str(Path(tempfile.gettempdir())/'Podz_Dwarf_527A8.png')
    bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    characters=dict(pose(stand) for stand in (False,True))
    with tempfile.TemporaryDirectory(prefix='PodzDwarf_') as temp:
        destination=Path(temp)
        for name,items in characters.items(): export_check(name,items,destination)
        arrange(characters)
        bpy.ops.wm.save_as_mainfile(filepath=str(HOME/'Dwarf.blend'),compress=True)
        TARGET.mkdir(exist_ok=True,parents=True)
        for name in characters:
            shutil.copyfile(destination/(name+'.fbx'),TARGET/(name+'.fbx'))
    if '--preview' in sys.argv: preview()
