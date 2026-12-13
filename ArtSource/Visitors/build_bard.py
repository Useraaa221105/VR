"""Mira of the Road, tavern musician. Original geometry in metres, front -Y.
blender --background --factory-startup --python build_bard.py [-- --preview]
The standing and seated meshes have explicit articulation pivots for runtime animation.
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
    m=bpy.data.materials.new('BA_'+label+'_'+code)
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


ink=pigment('Ink','352329')
walnut=pigment('Walnut','643528')
saddle=pigment('Saddle','935338')
copper=pigment('Copper','AC4727')
glow=pigment('Auburn','D46935')
deep=pigment('Spruce','103F47')
teal=pigment('Teal','176C72')
jade=pigment('Jade','48A99A')
pants=pigment('Inkblue','34334A')
mustard=pigment('Saffron','D58A25')
brass=pigment('Brass','E9B452',.36,.35)
maple=pigment('Maple','F1BD75')
linen=pigment('Linen','F5E8CE')
skin=pigment('Apricot','D88F69')
rose=pigment('Blush','BA604B')
berry=pigment('Carmine','913E46')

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



# Seat contact 0.46. Static feet, separate hip joints and the same torso in both poses.
SHIFT=.340
HIP=.545
WAIST=.650
NECK=1.069
SHOULDER=.977


def v(x,y,z):
    return Vector((x,y,z))


def lozenge(p, width, height, depth, mat, rot=(0,0,0)):
    r=Euler(rot).to_matrix()
    lo=[(-width/2,0),(0,-height/2),(width/2,0),(0,height/2)]
    loft([[Vector(p)+r@v(x,y,z) for x,z in lo] for y in (-depth/2,depth/2)],mat)


def prism(points, mat, thickness=.004):
    loft([[v(x,y+d,z) for x,y,z in points] for d in (0,thickness)],mat)


def stroke(pts,r,mat,axis=(0,1,0),flat=1):
    hose(pts,r,mat,n=5,axis=axis,flat=flat)


def limb(a,b,r0,r1,mat):
    hose([a,b],[r0,r1],mat,9,axis=(1,0,0),soft=True)


def leg(s,stand):
    side='L' if s>0 else 'R'
    x=s*(.087 if stand else .091)
    y=.005 if stand else -.313
    part('Boot.'+side)
    # Narrow cavalry heel and turned-up toe, layered leather sole and welt.
    stack([(0,x,y-.041,.050,.105),(.014,x,y-.043,.054,.112),
           (.024,x,y-.044,.056,.114),(.030,x,y-.045,.055,.114),
           (.054,x,y-.046,.054,.112),(.071,x,y-.030,.051,.095),
           (.087,x,y-.015,.048,.074),(.109,x,y,.043,.054),
           (.164,x,y,.040,.046),(.249,x,y+.006,.050,.056),
           (.311,x,y+.003,.057,.061)],[ink,ink,saddle,walnut,walnut,
           saddle,saddle,walnut,saddle,walnut],12)
    stack([(.301,x,y+.003,.059,.063),(.306,x,y+.003,.061,.066),
           (.337,x,y+.003,.058,.064),(.345,x,y+.003,.055,.059)],
          [brass,saddle,mustard],12)
    stack([(.111,x,y,.046,.056),(.140,x,y,.045,.053)],ink,10)
    lozenge((x,y-.055,.127),.037,.037,.010,brass)
    lozenge((x,y-.061,.127),.018,.018,.006,teal)
    for k in range(3):
        z=.174+k*.040
        for t in (-1,1):
            stroke([(x+t*.022,y-.042-k*.003,z),(x,y-.050-k*.003,z+.012),
                    (x-t*.022,y-.044-k*.003,z+.024)],.0019,brass)
    part('Riding breeches.'+side)
    a=v(x,y,.290)
    knee=v(s*.090,y-.006,.459 if stand else .492)
    hip=v(s*.081,.010,HIP+(SHIFT if stand else 0))
    hose([a,a.lerp(knee,.39),a.lerp(knee,.76),knee],
         [.046,.055,.053,.060],pants,11,soft=True,axis=(1,0,0))
    oval(knee,(.061,.065,.064),pants,10,6)
    hose([hip,hip.lerp(knee,.33),hip.lerp(knee,.70),knee],
         [.081,.080,.067,.060],pants,11,soft=True,axis=(1,0,0))
    # The short split coat follows the thigh instead of crossing through moving legs.
    part('Split coat.'+side)
    hose([hip.lerp(knee,t) for t in (0,.31,.63,.68,.74,.76)],
         [.084,.086,.080,.079,.078,.077],[deep,teal,deep,mustard,deep],
         12,axis=(1,0,0))


def lower():
    part('Seat')
    stack([(.460,0,.011,.119,.091),(.478,0,.010,.144,.115),
           (.528,0,.007,.158,.124),(.581,0,.003,.152,.120),
           (.647,0,0,.127,.101),(.679,0,0,.119,.096)],
          [deep,deep,teal,teal,deep],16)
    part('Travel belt')
    stack([(.596,0,.001,.147,.117),(.605,0,.001,.147,.118),
           (.649,0,0,.137,.110),(.657,0,0,.132,.107)],
          [mustard,walnut,brass],16)
    block((0,-.117,.624),(.077,.014,.051),brass,cut=.35)
    block((0,-.127,.624),(.055,.010,.033),saddle,cut=.40)
    lozenge((0,-.133,.624),.026,.032,.008,jade)
    for s in (-1,1):
        rivet((s*.070,-.103,.624),.007)
    part('Coin purse')
    block((-.137,-.065,.593),(.073,.052,.090),walnut,rot=(0,-.12,-.68),cut=.38)
    block((-.153,-.087,.605),(.071,.010,.048),saddle,rot=(0,-.12,-.68),cut=.49)
    rivet((-.158,-.095,.597),.0075)


def torso(stand):
    part('Fitted travelling coat')
    stack([(.626,0,.005,.117,.087),(.672,0,-.001,.124,.098),
           (.725,0,-.004,.117,.095),(.794,0,-.004,.130,.109),
           (.862,0,-.005,.153,.124),(.917,0,-.003,.161,.119),
           (.967,0,.003,.179,.101),(1.000,0,.004,.157,.088),
           (1.025,0,.006,.094,.075)],
          [deep,teal,teal,teal,teal,teal,deep,deep],18,True)
    # An inset linen panel, lacing and brass piping under the shoulder cape.
    prism([(-.091,-.103,.978),(-.066,-.128,.913),(-.032,-.133,.874),
           (0,-.132,.846),(.032,-.133,.874),(.066,-.128,.913),(.091,-.103,.978)],linen,.007)
    for s in (-1,1):
        hose([(s*.079,-.105,.977),(s*.051,-.130,.926),(s*.020,-.138,.881),
              (s*.031,-.123,.831),(s*.050,-.110,.781),
              (s*.072,-.088,.716),(s*.073,-.084,.659)],.004,brass,6)
        for i in range(4):
            z=.677+i*.039
            px=.101-i*.008
            py=-.056-i*.014
            lozenge((s*px,py,z),.012,.029,.006,mustard,rot=(0,-s*.41,s*.43))
    for i in range(4):
        z=.695+i*.035
        y=-.105-i*.006
        for s in (-1,1):
            stroke([(s*.034,y,z),(-s*.034,y-.008,z+.024)],.0029,walnut)
    part('Shoulder mantle')
    stack([(.927,0,.005,.185,.121),(.935,0,.005,.189,.126),
           (.949,0,.006,.192,.128),(.980,0,.008,.185,.124),
           (1.011,0,.007,.155,.111),(1.037,0,.002,.089,.088)],
          [brass,deep,teal,teal,deep],18)
    # Small embroidered diamonds wrap around the mantle and continue at the back.
    for i in range(14):
        t=2*pi*i/14
        lozenge((.189*sin(t),.006-.129*cos(t),.968),.019,.026,.005,
                mustard if i%2==0 else jade,rot=(0,0,t))
    part('Silk cravat')
    stack([(.991,0,.002,.107,.093),(1.011,0,.002,.112,.097),
           (1.025,0,.004,.100,.091),(1.049,0,.001,.079,.077),
           (1.059,0,.001,.074,.071)],[mustard,maple,mustard,mustard],16)
    stack([(1.016,0,.001,.054,.054),(1.079,0,-.004,.048,.046),
           (1.113,0,-.011,.059,.054)],skin,14,True)
    hose([(-.025,-.091,1.013),(-.065,-.110,.997),(-.111,-.100,.958),
          (-.123,-.091,.920)],[.018,.024,.018,.004],mustard,8,flat=.34)
    # Sunrise brooch.
    band((-.031,-.094,.999),(-.031,-.112,.999),.026,.022,brass,12)
    torus((-.031,-.111,.999),.020,.003,maple,12,5)
    lozenge((-.031,-.115,.999),.022,.030,.008,jade,rot=(0,-.27,0))
    if stand:
        part('Lute sling')
        path=[(.126,.080,.971),(.130,.013,1.001),(.123,-.070,.989),
              (.084,-.115,.924),(.027,-.137,.850),(-.043,-.103,.749),
              (-.115,-.067,.670),(-.143,.003,.659),(-.095,.103,.716)]
        hose(path,.020,saddle,8,axis=(0,1,0),flat=.26)
        block((.041,-.138,.870),(.040,.012,.041),brass,rot=(0,.61,0))
        block((.041,-.146,.870),(.024,.006,.025),walnut,rot=(0,.61,0))


def lute(stand):
    part('Pear lute and soundboard')
    start=len(V)
    # Longitudinal alternating ribs, arched bowl behind a high-contrast spruce top.
    hull=[(-.154,.017,.010),(-.145,.050,.026),(-.120,.087,.050),
          (-.080,.113,.066),(-.027,.124,.077),(.030,.116,.072),
          (.086,.091,.056),(.132,.060,.038),(.169,.032,.020),(.188,.021,.014)]
    rings=[[(u,d*sin(i*pi/10),w*cos(i*pi/10)) for i in range(11)] for u,w,d in hull]
    index=len(M)
    loft(rings,walnut)
    for k in range(index+2,len(M)):
        i=(k-index-2)%11
        M[k]=maple if i==10 else (saddle if i%2 else walnut)
    for s in (-1,1):
        stroke([(u,-.001,w*s) for u,w,d in hull],.0046,walnut)
        stroke([(u,-.002,(w-.009)*s) for u,w,d in hull],.0017,mustard)
    part('Rose, bridge and strings')
    band((.003,-.001,0),(.003,-.004,0),.041,.041,ink,18)
    torus((.003,-.004,0),.042,.0036,saddle,18,5)
    torus((.003,-.005,0),.034,.002,brass,16,5)
    for k in range(8):
        a=2*pi*k/8
        lozenge((.003+.020*sin(a),-.005,.020*cos(a)),.010,.027,.004,brass,rot=(0,a,0))
    block((-.092,-.006,0),(.022,.014,.109),walnut,cut=.35)
    block((-.089,-.014,0),(.005,.005,.043),linen)
    block((.234,.007,0),(.232,.021,.043),walnut)
    block((.235,-.006,0),(.217,.009,.039),ink)
    for i in range(8):
        block((.156+i*.024,-.011,0),(.0024,.002,.038),brass)
    block((.354,-.008,0),(.008,.016,.044),linen)
    for k in range(4):
        z=(k-1.5)*.0074
        stroke([(-.092,-.016,z*1.46),(.354,-.016,z)],.00096,linen)
    part('Bent pegbox')
    block((.392,.016,0),(.084,.028,.046),saddle,rot=(0,0,.35),cut=.40)
    block((.393,.000,0),(.064,.006,.028),walnut,rot=(0,0,.35),cut=.45)
    for i in range(4):
        x=.367+i*.017
        y=.006+.006*i
        s=1 if i%2==0 else -1
        band((x,y,0),(x,y,s*.035),.004,.004,brass,6)
        oval((x,y,s*.038),(.009,.008,.008),ink,7,4)
    lozenge((.428,.015,0),.021,.023,.011,brass,rot=(0,0,.35))
    if stand:
        R=Euler((0,-1.14,pi)).to_matrix()
        offset=v(.040,.194,.798)
    else:
        R=Euler((0,-.438,0)).to_matrix()
        offset=v(-.053,-.213,.794)
    for i in range(start,len(V)): V[i]=R@Vector(V[i])+offset


def arm(s,stand):
    side='L' if s>0 else 'R'
    part('Slashed sleeve.'+side)
    a=v(s*.172,0,SHOULDER)
    if stand:
        b=v(s*.216,-.008,.744)
        c=v(s*.216,-.051,.557)
    elif s>0:
        b=v(.238,-.046,.736)
        c=v(.216,-.194,.859)
    else:
        b=v(-.254,-.085,.877)
        c=v(-.164,-.245,.816)
    oval(a,(.071,.087,.060),teal,11,6,soft=False)
    hose([a.lerp(b,t) for t in (0,.23,.41,.49,.53,.62,.78,.93,1)],
         [.065,.079,.076,.068,.063,.062,.059,.046,.046],
         [deep,teal,teal,mustard,deep,linen,linen,maple],12,axis=(0,1,0))
    for t in (-1,0,1):
        p=a.lerp(b,.33)
        p.x+=s*(.037+t*.018)
        p.y-=.065-.018*t
        lozenge(p,.014,.029,.007,brass,rot=(0,-s*.22,s*.40))
    part('Linen and cuff.'+side)
    oval(b,(.048,.048,.047),linen,9,5)
    hose([b.lerp(c,t) for t in (0,.22,.40,.52,.58,.62,.87,.92,1)],
         [.046,.054,.049,.042,.035,.036,.034,.035,.029],
         [linen,linen,linen,maple,brass,walnut,teal,brass],10,axis=(1,0,0))
    if stand:
        oval(c+v(-s*.006,-.007,-.031),(.030,.036,.051),skin,9,6)
        for k in range(4):
            x=s*(.190+k*.013)
            z=c.z-.061+.004*abs(k-1.5)
            hose([(x,c.y-.014,z+.018),(x,c.y-.018,z-.008),
                  (x-.005*s,c.y-.016,z-.029),(x-.005*s,c.y-.008,z-.034)],
                 [.009,.009,.007,.004],skin,6,soft=True)
        oval(c+v(-s*.020,-.032,-.031),(.012,.015,.028),skin,8,5,rot=(-.32,.2,0))
    elif s>0:
        part('Fretting fingers')
        oval((.220,-.193,.882),(.043,.026,.043),skin,10,5,rot=(0,.34,0))
        # Curl over the far side of the neck, fingertips in front of the strings.
        for k in range(4):
            x=.194+k*.016
            z=.794+(x+.053)*.468
            hose([(x+.009,-.193,z-.038),(x+.003,-.198,z-.011),
                  (x-.006,-.215,z+.022),(x-.010,-.231,z+.015),
                  (x-.006,-.235,z+.000)],[.009,.010,.009,.008,.005],
                 skin,7,axis=(1,0,0),soft=True)
        oval((.208,-.218,.887),(.030,.011,.011),skin,8,5,rot=(0,-.48,0))


def strum():
    part('Plucking hand')
    oval((-.132,-.244,.795),(.047,.022,.032),skin,11,6,rot=(0,.42,0))
    for k in range(4):
        z=.770+.012*k
        x=-.105-.006*abs(k-2)
        hose([(x-.027,-.247,z+.012),(x-.006,-.250,z+.005),
              (x+.018,-.242,z-.008),(x+.026,-.231,z-.019)],
             [.008,.008,.007,.004],skin,7,axis=(0,1,0),soft=True)
    oval((-.110,-.251,.806),(.030,.013,.011),skin,9,5,rot=(0,.34,0))
    lozenge((-.080,-.242,.789),.017,.024,.004,brass,rot=(0,.51,0))


def eyes(s):
    # Almond profile built in a curved face plane rather than protruding spheres.
    start=len(V)
    def eye_path(z,w=.023,h=.009,forward=0):
        pts=[(-1,0),(-.55,-.66),(.05,-.85),(.64,-.58),(1,.15),(.56,.76),(0,.99),(-.58,.73)]
        return [(w*x,-.006*(1-x*x)-forward,z+h*y) for x,y in pts]
    prism(eye_path(0,.024,.011),ink,.009)
    prism(eye_path(-.0007,.0224,.0094,.0012),linen,.007)
    oval((-.001,-.0079,0),(.0086,.0029,.009),teal,11,6)
    oval((-.001,-.0103,0),(.0058,.0019,.0068),ink,10,5)
    oval((-.001-s*.003,-.012,.0036),(.0024,.0012,.0024),linen,7,4)
    stroke([(-.020,-.002,.002),(-.009,-.007,.009),
            (.004,-.008,.010),(.017,-.004,.007),(.029,.001,.008)],
           [.0007,.0019,.002,.0018,.0006],ink)
    offset=.002 if s>0 else 0
    hose([(-.023,-.002,.022+offset),(-.011,-.004,.026+offset),
          (.006,-.003,.027+offset),(.016,-.001,.024),(.026,.002,.021)],
         [.0014,.0036,.004,.0023,.0007],walnut,6,flat=.67)
    for i in range(start,len(V)):
        x,y,z=V[i]
        V[i]=(s*(.041+x*.941-y*.338),-.103+x*.338+y*.941,1.184+z+x*.054)


def face():
    part('Face and ears')
    stack([(1.063,0,-.044,.022,.033),(1.075,0,-.035,.045,.054),
           (1.100,0,-.020,.070,.077),(1.136,0,-.010,.089,.093),
           (1.164,0,-.009,.099,.100),(1.194,0,-.008,.101,.101),
           (1.228,0,-.003,.103,.100),(1.262,0,.004,.095,.085),
           (1.293,0,.011,.076,.072),(1.309,0,.016,.032,.033)],skin,22,True)
    for s in (-1,1):
        oval((s*.098,-.003,1.145),(.016,.017,.032),skin,9,5,rot=(0,s*.14,0))
        oval((s*.102,-.016,1.145),(.008,.006,.018),rose,8,5)
        torus((s*.107,-.023,1.109),.014,.0034,brass,12,5,rot=(0,0,s*.47))
        lozenge((s*.108,-.025,1.085),.015,.028,.008,jade,rot=(0,0,s*.43))
    part('Eyes and brows')
    for s in (-1,1):
        eyes(s)
        for u,z,r in ((.033,1.156,.0016),(.043,1.151,.0014),(.052,1.158,.0018),
                      (.062,1.155,.0015),(.067,1.161,.0011)):
            y=-.009-.10*(1-(u/.098)**2)**.5
            oval((s*u,y+.0003,z+(.001 if s<0 else 0)),(r,.002,r),saddle,6,4,rot=(0,0,s*.47))
    part('Nose and smile')
    stack([(1.134,0,-.106,.006,.006),(1.141,0,-.111,.013,.012),
           (1.148,0,-.113,.012,.014),(1.157,0,-.108,.008,.011),
           (1.185,0,-.104,.006,.008),(1.198,0,-.103,.005,.005)],skin,10,True)
    for s in (-1,1):
        oval((s*.010,-.113,1.142),(.006,.006,.004),skin,8,5)
        oval((s*.009,-.117,1.139),(.003,.002,.0017),rose,6,4)
    hose([(-.026,-.095,1.120),(-.012,-.101,1.115),(0,-.103,1.113),
          (.014,-.101,1.115),(.028,-.095,1.123)],
         [.001,.004,.005,.004,.0008],berry,8,soft=True,flat=.70)
    hose([(-.021,-.098,1.116),(-.010,-.103,1.111),(0,-.105,1.109),
          (.010,-.103,1.111),(.020,-.098,1.117)],
         [.0008,.003,.0034,.003,.0006],rose,7,soft=True)


def hair():
    part('Copper waves')
    # Layered pageboy bob with a tucked side and a loose cascade, clear of the collar.
    stack([(1.035,0,.079,.063,.046),(1.065,.003,.069,.112,.077),
           (1.141,.003,.046,.122,.101),(1.215,0,.033,.119,.099),
           (1.268,0,.013,.109,.114),(1.295,0,.017,.088,.087)],
          walnut,16)
    for k in range(-3,4):
        a=k*.40
        x=.106*sin(a); y=.108*cos(a)+.030
        hose([(x*.82,y*.80,1.271),(x*.96,y*.99,1.210),(x,y+.015,1.147),
              (x+.014,y+.015,1.097),(x+.005,y+.011,1.055),(x-.012,y,1.038)],
             [.023,.033,.036,.035,.020,.003],
             copper if k%3 else walnut,9,axis=(sin(a),cos(a),0),flat=.65)
    for s in (-1,1):
        path=[(s*.062,-.046,1.263),(s*.095,-.049,1.229),
              (s*.106,-.034,1.192),(s*.110,.005,1.153),
              (s*.124,.019,1.099),(s*.123,.026,1.064),
              (s*.104,.023,1.049),(s*.095,.007,1.066)]
        hose(path,[.028,.030,.025,.018,.034,.029,.017,.002],copper,9,flat=1.15)
        hose([(x+s*.014,y-.014,z+.002) for x,y,z in path[:6]],
             [.008,.010,.008,.007,.012,.003],glow,7,flat=.6)
    part('Sideswept fringe')
    for i in range(3):
        path=[(.052-i*.018,-.078,1.267+i*.008),(.021-i*.021,-.095,1.259+i*.005),
              (-.021-i*.020,-.100+i*.008,1.248+i*.003),(-.064-i*.013,-.084+i*.013,1.229),
              (-.092-i*.007,-.065+i*.009,1.200),(-.098-i*.011,-.052+i*.003,1.168),
              (-.088-i*.014,-.051+i*.004,1.145-i*.013)]
        hose(path,[.012,.019,.018,.016,.012,.008,.001],
             copper if i!=1 else glow,9,flat=.73)
    hose([(.031,-.092,1.263),(.066,-.092,1.244),(.087,-.078,1.218),
          (.094,-.070,1.179),(.088,-.063,1.154)],
         [.011,.017,.016,.009,.001],copper,9,flat=.66)
    hose([(.064,-.096,1.246),(.085,-.080,1.223),(.098,-.068,1.188),(.094,-.065,1.164)],
         [.004,.006,.005,.0008],glow,7)


def beret():
    part('Travelling beret')
    # Broad, soft and tilted. The under-brim is bound with two rows of contrasting braid.
    start=len(V)
    stack([(1.232,0,.010,.119,.121),(1.242,0,.010,.128,.127),
           (1.260,0,.010,.132,.128),(1.266,0,.010,.134,.131),
           (1.275,.016,.013,.158,.142),(1.296,.024,.019,.162,.147),
           (1.322,.026,.022,.142,.135),(1.340,.024,.027,.113,.113),
           (1.354,.022,.025,.066,.073),(1.359,.019,.025,.020,.016)],
          [deep,mustard,brass,deep,teal,teal,teal,teal,deep],18)
    oval((.019,.025,1.359),(.015,.015,.008),brass,8,4,soft=False)
    for i in range(12):
        a=pi*i/6
        lozenge((.132*sin(a),.010-.128*cos(a),1.251),.019,.012,.004,deep,rot=(0,0,a))
    for i in range(start,len(V)):
        x,y,z=V[i]
        V[i]=(x,y,z-.115*x)
    part('Kingfisher plume')
    spine=[(-.094,-.088,1.263),(-.116,-.079,1.309),(-.147,-.057,1.363),
           (-.185,-.038,1.402),(-.219,-.026,1.417)]
    # Separate vanes produce a notched silhouette even when seen from across the room.
    for i in range(4):
        a,b=map(Vector,spine[i:i+2])
        axis=(b-a).normalized()
        lateral=axis.cross(v(0,1,0)).normalized()
        for s in (-1,1):
            w=(.014,.025,.024,.015)[i]*(1 if s>0 else .75)
            tip=a.lerp(b,.88)+lateral*(w*s)+axis*.012
            prism([a,a.lerp(b,.34)+lateral*(w*.90*s),tip,b],
                  (mustard,maple,mustard,brass)[i] if s>0 else (teal,jade,teal,jade)[i],.004)
    hose([(x,y-.005,z) for x,y,z in spine],[.0035,.003,.0025,.0016,.0006],brass,6)
    band((-.095,-.078,1.268),(-.095,-.103,1.268),.022,.018,brass,10)
    lozenge((-.095,-.105,1.268),.019,.028,.006,jade)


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



def pose(stand):
    dz=SHIFT if stand else 0
    label='BardWalk' if stand else 'Bard'
    col=bpy.data.collections.new('Mira | '+('On the road' if stand else 'Tavern song'))
    scene.collection.children.link(col)
    items=[]
    lower()
    if not stand:
        for s in (-1,1): leg(s,False)
    if stand:
        for i,p in enumerate(V): V[i]=v(*p)+v(0,0,dz)
    items.append(flush('LowerBody',col))
    if stand:
        for s in (-1,1):
            leg(s,True)
            items.append(flush('LegL' if s>0 else 'LegR',col,(s*.081,.010,HIP+dz)))
    def joint(name,origin):
        if stand:
            for i,p in enumerate(V): V[i]=v(*p)+v(0,0,dz)
        items.append(flush(name,col,Vector(origin)+v(0,0,dz)))
    torso(stand)
    lute(stand)
    if not stand:
        for s in (-1,1): arm(s,False)
    joint('UpperBody',(0,.004,WAIST))
    if stand:
        for s in (-1,1):
            arm(s,True)
            joint('ArmL' if s>0 else 'ArmR',(s*.172,0,SHOULDER))
    else:
        strum()
        joint('Strum',(-.164,-.245,.816))
    face()
    hair()
    beret()
    joint('Head',(0,-.004,NECK))
    bpy.context.view_layer.update()
    return label,items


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
        assert all(m and m.name.startswith('BA_') for m in ob.data.materials)
    print(stage,label,'bounds',lower,upper,'tris',triangles)
    assert abs(lower[2])<.0001
    assert 1.38 < upper[2]-(SHIFT if label=='BardWalk' else 0) < 1.48
    if label=='Bard':
        table_points=[p for p in pts if .70<=p.z<=.80]
        print(stage,'table-edge clearance',round(min(p.y for p in table_points)+.39,4))
        assert min(p.y for p in table_points)>-.37
        seat=next(o for o in items if o.name.split('.')[0]=='LowerBody')
        assert any(abs(q.co.z-.460)<.0002 for q in seat.data.vertices)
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
            ob.location.x+=-.48 if name=='Bard' else .48
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=objects['Bard'][0]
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
    scene.cycles.samples=5
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=946
    scene.render.resolution_y=842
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
    bpy.ops.object.camera_add(location=(1.23,-5.8,2.02))
    cam=scene.camera=bpy.context.object
    cam.data.type='ORTHO'
    cam.data.ortho_scale=2.12
    point(cam,(0,-.035,.89))
    scene.render.filepath=str(Path(tempfile.gettempdir())/'Podz_Bard_94FB2.png')
    bpy.ops.render.render(write_still=True)



if __name__=='__main__':
    characters={}
    with tempfile.TemporaryDirectory(prefix='PodzBard_') as temp:
        destination=Path(temp)
        for stance in (False,True):
            name,items=pose(stance)
            export_check(name,items,destination)
            for ob in items:
                ob.name=name+'.'+ob.name
                ob.data.name=ob.name
            characters[name]=items
        arrange(characters)
        bpy.ops.wm.save_as_mainfile(filepath=str(HOME/'Bard.blend'),compress=True)
        TARGET.mkdir(exist_ok=True,parents=True)
        for name in characters:
            shutil.copyfile(destination/(name+'.fbx'),TARGET/(name+'.fbx'))
    if '--preview' in sys.argv: preview()
