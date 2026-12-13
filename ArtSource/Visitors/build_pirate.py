"""Marauder, retired sea captain. Run in Blender background/factory startup only.
Two static poses share the same hand-built head and costume; seated is visible
in the source, standing is the second collection. Optional -- --preview DIR.
Articulation: three seated / six standing meshes, pivots exported at the joints.
"""
from pathlib import Path
from math import cos, sin, pi, copysign
from mathutils import Vector
import sys
import shutil
import tempfile

import bpy
import bmesh

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parents[1]
FBX = ROOT / 'Assets/Game/Tavern/Art/Visitors/Resources/PodzVisitorArt'
assert (ROOT / 'ProjectSettings/ProjectVersion.txt').exists()
FBX.mkdir(exist_ok=True, parents=True)
args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
PREVIEW = Path(args[args.index('--preview')+1]) if '--preview' in args else None
if PREVIEW:
    PREVIEW.mkdir(parents=True,exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = 'Captain Rook'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.unit_settings.length_unit = 'METERS'
palette = {
    'Skin':'B96E4D', 'Sun':'D98F60', 'Shadow':'8D4539',
    'Ink':'231F26', 'Midnight':'1B2A45', 'Navy':'334E69',
    'Gilt':'E3AB50', 'Merlot':'81283C', 'Scarlet':'C54444',
    'Hide':'60382C', 'Tan':'A2653B', 'Ivory':'F9E5BF',
    'Silver':'BCD1DC', 'Pewter':'777A80', 'Jade':'33A998'
}
S,B,E,N,H,D,G,C,R,L,F,T,I,W,A=palette
mats = {}
def lin(h):
    c = int(h,16)/255
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
for key,h in palette.items():
    mat=bpy.data.materials.new('Pirate_'+key+'_'+h)
    rgba=tuple(lin(h[i:i+2]) for i in (0,2,4))+(1.0,)
    metallic=.64 if key in (G,I) else 0.
    rough=.36 if metallic else .77
    mat.diffuse_color, mat.metallic, mat.roughness=rgba,metallic,rough
    bsdf=mat.node_tree.nodes.get('Principled BSDF').inputs
    bsdf['Base Color'].default_value=rgba
    bsdf['Metallic'].default_value=metallic
    bsdf['Roughness'].default_value=rough
    mats[key]=mat

def group(name):
    global current
    current=bpy.data.collections.new(name)
    pose.children.link(current)

def solid(name,key,verts,faces):
    # Every piece is a closed, separately editable solid. Local origins stay
    # with parts for easy manual posing; the joined FBX has a floor pivot.
    bm=bmesh.new()
    points=[bm.verts.new((x,y,z+lift)) for x,y,z in verts]
    for face in faces:
        bm.faces.new([points[i] for i in face])
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges), name
    assert bm.calc_volume(signed=True)>0,name
    center=sum((v.co for v in bm.verts),Vector())/len(bm.verts)
    bmesh.ops.translate(bm,verts=list(bm.verts),vec=-center)
    data=bpy.data.meshes.new(name)
    bm.to_mesh(data)
    bm.free()
    obj=bpy.data.objects.new(name,data)
    obj.location=center
    current.objects.link(obj)
    data.materials.append(mats[key])
    parts.append((obj,key))

def rings(name,key,loops):
    n=len(loops[0])
    faces=[list(range(n)),list(range((len(loops)-1)*n,len(loops)*n))]
    for j in range(len(loops)-1):
        for i in range(n):
            a=j*n+i
            b=j*n+(i+1)%n
            faces.append((a,b,b+n,a+n))
    solid(name,key,[v for ring in loops for v in ring],faces)

def signed(x,p):
    return copysign(abs(x)**p,x)

def loft(name,key,rows,n=12,power=1):
    # Sections: height, horizontal centre, fore/aft centre, half width, half depth.
    angles=[2*pi*i/n for i in range(n)]
    rings(name,key,[[(x+rx*signed(sin(a),power),y-ry*signed(cos(a),power),z)
        for a in angles] for z,x,y,rx,ry in rows])

def pad(name,key,x,y,z,rx,ry,rz,n=8):
    loft(name,key,[(z+rz*t,x,y,rx*r,ry*r) for t,r in
        [(-.99,.14),(-.62,.80),(0,1),(.62,.80),(.99,.14)]],n)

def pipe(name,key,rows,n=8):
    # Tapered swept sections, specified from base to tip, without intersecting
    # primitives at elbows, noses, fingers or the bends of cloth.
    pts=[Vector(row[:3]) for row in rows]
    axes=[(pts[min(i+1,len(pts)-1)]-pts[max(0,i-1)]).normalized() for i in range(len(pts))]
    ref=min([Vector(v) for v in ((1,0,0),(0,1,0),(0,0,1))],
            key=lambda v:max(abs(v.dot(d)) for d in axes))
    loops=[]
    for row,center,d in zip(rows,pts,axes):
        u=d.cross(ref).normalized()
        v=d.cross(u)
        rx=row[3]
        ry=row[4] if len(row)>4 else rx
        loops.append([center+u*(cos(2*pi*i/n)*rx)+v*(sin(2*pi*i/n)*ry) for i in range(n)])
    rings(name,key,loops)

def facet(name,key,outline,peak,depth=.012):
    # Tapered projecting panel on a front-facing local XZ outline.
    n=len(outline)
    vs=list(outline)+[(x,y+depth,z) for x,y,z in outline]+[peak]
    faces=[list(range(n,2*n))]
    for a in range(n):
        b=(a+1)%n
        faces.extend([(a,b,2*n),(a,a+n,b+n,b)])
    solid(name,key,vs,faces)

def ring(name,key,x,y,z,r,t,n=12,bands=6):
    verts=[]
    for i in range(n):
        a=2*pi*i/n
        for j in range(bands):
            b=2*pi*j/bands
            d=r+t*cos(b)
            verts.append((x+d*cos(a),y+t*sin(b),z+d*sin(a)))
    faces=[]
    for i in range(n):
        for j in range(bands):
            a=i*bands+j
            b=((i+1)%n)*bands+j
            c=i*bands+(j+1)%bands
            d=((i+1)%n)*bands+(j+1)%bands
            faces.append((a,b,d,c))
    solid(name,key,verts,faces)


def ribbon(name,key,rows,depth=.009):
    # Closed strip. Two front points form each cross-section of the braid.
    rings(name,key,[[a,b,(b[0],b[1]+depth,b[2]),(a[0],a[1]+depth,a[2])] for a,b in rows])

def disc(name,key,x,y,z,r,d,n=10):
    pipe(name,key,[(x,y+d*.5,z,r*.85),(x,y,z,r),(x,y-d*.5,z,r*.78)],n)

def mirrored(s,rows):
    return [(s*x,y,z,*etc) for x,y,z,*etc in rows]

def hat():
    group('Tricorn   •   wool felt, gold braid and a scarlet plume')
    loft('Blocked crown',H,[(1.310,0,-.033,.157,.151),(1.393,0,-.037,.157,.143),
        (1.456,0,-.043,.136,.130),(1.471,0,-.042,.116,.112)],18,.88)
    loft('Silk band',C,[(1.337,0,-.032,.163,.157),(1.383,0,-.035,.163,.151)],18,.89)
    # Three distinct corners. The brim curves from the oval crown up to a
    # raised front panel and folds back below the gilt rolled edge.
    half=[(0,-.225,1.471),(.046,-.222,1.460),(.103,-.209,1.430),
      (.161,-.183,1.407),(.207,-.150,1.410),(.267,-.115,1.438),
      (.280,-.087,1.435),(.255,-.061,1.397),(.218,-.021,1.374),
      (.192,.023,1.375),(.161,.082,1.400),(.117,.134,1.401),
      (.060,.192,1.386),(0,.219,1.418)]
    outline=half+mirrored(-1,half[1:-1][::-1])
    def rim(t,offset):
        pts=[]
        for x,y,z in outline:
            center=Vector((0,-.029,0))
            d=(Vector((x,y,0))-center).normalized()
            scale=.148*(1-t)
            pts.append((.0+d.x*scale+x*t,
                -.029*(1-t)+d.y*scale+y*t,
                1.315+(z-1.315)*t**2.1+offset))
        return pts
    layers=[rim(0,.0),rim(.50,-.003),rim(.78,-.003),rim(1,-.001),
            rim(1,.012),rim(.78,.010),rim(.50,.010),rim(0,.012)]
    n=len(outline)
    faces=[]
    for j in range(len(layers)):
        k=(j+1)%len(layers)
        for a in range(n):
            b=(a+1)%n
            faces.append((j*n+a,j*n+b,k*n+b,k*n+a))
    solid('Turned brim',H,[v for layer in layers for v in layer],faces)
    for part,height,radius,color in [(1,.011,.007,G),(.94,.0,.004,G),(.71,-.004,.006,D)]:
        points=rim(part,height)
        pipe('Braid',color,[(*p,radius) for p in points+points[:1]],6)
    # Compass rose at the front. Original icon, without lettering.
    disc('Compass setting',G,0,-.225,1.403,.043,.014,12)
    disc('Compass field',C,0,-.234,1.403,.034,.012,12)
    for j in range(8):
        angle=j*pi/4
        dx,dz=sin(angle),cos(angle)
        r=.031 if j%2==0 else .020
        facet('Cardinal point',T if j%2==0 else G,[
           (dx*r,-.242,1.403+dz*r),(dz*.007,-.241,1.403-dx*.007),
           (-dz*.007,-.241,1.403+dx*.007)],(dx*.009,-.246,1.403+dz*.009),.005)
    disc('Compass stone',A,0,-.249,1.403,.009,.005,8)
    # A carved feather with individual overlapping barbs.
    path=[(-.157,-.167,1.378),(-.186,-.161,1.452),(-.224,-.146,1.516),
          (-.281,-.120,1.559),(-.332,-.100,1.568),(-.388,-.061,1.55)]
    widths=[.009,.033,.045,.035,.025,.001]
    for j in range(len(path)-1):
        for side in [-1,1]:
            def vane(i):
                x,y,z=path[i]
                off=widths[i]*side
                return (x+off*max(.20,1-.205*i),y+.006,z+off*min(1,.35+.19*i))
            aa,bb=path[j],path[j+1]
            a,b=vane(j),vane(j+1)
            peak=tuple((sum(v[i] for v in (aa,bb,a,b))*.25)-(.004 if i==1 else 0) for i in range(3))
            facet('Feather barb',R if (j+(1 if side>0 else 0))%3 else C,
                  [aa,bb,b,a],peak,.008)
    pipe('Feather quill',G,[(x,y-.005,z,.005-.0007*i) for i,(x,y,z) in enumerate(path)],6)
    disc('Cockade',C,-.162,-.191,1.390,.031,.018,10)
    disc('Cockade stud',G,-.162,-.201,1.390,.017,.011,8)

def head():
    group('Weathered face   •   close-set patch, one sea-green eye')
    loft('Cranium',S,[(1.061,0,-.062,.058,.066),(1.103,0,-.063,.097,.105),
        (1.166,0,-.057,.124,.117),(1.241,0,-.054,.132,.121),
        (1.306,0,-.048,.128,.122),(1.359,0,-.046,.120,.114),
        (1.400,0,-.039,.082,.089)],16,.86)
    loft('Chin',B,[(1.064,0,-.108,.056,.070),(1.104,0,-.110,.081,.084),
        (1.144,0,-.109,.088,.076),(1.184,0,-.107,.076,.066)],11,.81)
    for s in [-1,1]:
        facet('Sunlit cheek',B,mirrored(s,[(.027,-.177,1.197),(.087,-.157,1.219),
           (.126,-.123,1.210),(.109,-.140,1.154),(.071,-.166,1.132)]),
           (s*.083,-.177,1.175),.023)
        pad('Ear',S,s*.130,-.040,1.188,.031,.035,.056,9)
        pad('Ear shell',E,s*.135,-.069,1.185,.019,.010,.034,8)
        pipe('Temple',N,mirrored(s,[(.112,-.103,1.348,.032),
              (.123,-.075,1.294,.026),(.117,-.080,1.221,.021),
              (.113,-.089,1.167,.017)]),8)
        pipe('Silver strand',W,mirrored(s,[(.119,-.110,1.293,.006),
              (.122,-.104,1.234,.008),(.124,-.104,1.184,.004)]),6)
    ring('Gold hoop',G,-.150,-.066,1.117,.030,.006,12)
    pad('Hoop anchor',G,-.145,-.064,1.146,.009,.014,.012,7)
    disc('Pearl',T,.136,-.069,1.149,.010,.016)
    # Eye rim, sclera and iris share a gently angled eye line.
    facet('Eyelid',E,[(-.108,-.158,1.246),(-.078,-.176,1.257),(-.037,-.183,1.244),
        (-.022,-.186,1.232),(-.055,-.186,1.212),(-.092,-.167,1.219)],
        (-.065,-.192,1.235),.017)
    facet('Sclera',T,[(-.099,-.170,1.239),(-.079,-.180,1.246),(-.036,-.191,1.239),
        (-.029,-.190,1.232),(-.054,-.193,1.219),(-.085,-.177,1.224)],
        (-.066,-.199,1.236),.016)
    disc('Jade eye',A,-.062,-.198,1.233,.014,.008,10)
    disc('Pupil',N,-.061,-.203,1.233,.008,.005,8)
    disc('Spark',T,-.065,-.206,1.237,.0032,.003,6)
    pipe('Raised eyebrow',N,[(-.113,-.146,1.265,.003),(-.089,-.176,1.275,.010),
        (-.056,-.190,1.266,.013),(-.019,-.191,1.254,.008)],7)
    for j in range(2):
        pipe('Crow foot',E,[(-.094,-.161,1.225+j*.009,.002),
             (-.113,-.143,1.218+j*.008,.001)],5)
    # Dark leather patch on a real wrapping band, with two gold pins.
    pipe('Patch band',L,[(-.107,-.120,1.321,.011),(-.060,-.165,1.301,.011),
        (.009,-.184,1.271,.011),(.071,-.178,1.239,.011),(.121,-.126,1.215,.011),
        (.136,-.080,1.210,.011),(.127,-.006,1.221,.011)],7)
    outline=[(.016,-.188,1.258),(.077,-.178,1.267),(.115,-.149,1.247),
             (.107,-.160,1.215),(.080,-.178,1.190),(.050,-.191,1.192),
             (.022,-.194,1.216)]
    facet('Leather patch',N,outline,(.067,-.211,1.233),.022)
    pipe('Patch welt',L,[(x,y-.002,z,.003) for x,y,z in outline[2:]],6)
    disc('Patch rivet',G,.095,-.185,1.244,.0055,.007,7)
    disc('Patch rivet',G,.034,-.199,1.247,.0055,.007,7)
    loft('Nose',B,[(1.160,0,-.202,.019,.024),(1.171,0,-.205,.037,.032),
        (1.193,0,-.201,.032,.038),(1.219,0,-.185,.021,.025),
        (1.265,0,-.161,.016,.018)],11,.91)
    for s in [-1,1]:
        pad('Nostril',E,s*.023,-.227,1.170,.008,.004,.004,7)
    group('Salt and pepper   •   tied queue and split moustache')
    loft('Seafarer beard',N,[(1.008,0,-.123,.050,.034),(1.049,0,-.120,.080,.067),
        (1.081,0,-.10,.112,.090),(1.128,0,-.085,.115,.095)],13,.78)
    for s in [-1,1]:
        pipe('Jawline',N,mirrored(s,[(.112,-.104,1.196,.018),(.103,-.125,1.143,.027),
            (.085,-.144,1.093,.032),(.041,-.142,1.034,.028)]),8)
        pipe('Grey whisker',W,mirrored(s,[(.121,-.117,1.159,.006),
            (.119,-.138,1.126,.009),(.096,-.154,1.090,.010),
            (.062,-.171,1.050,.003)]),7)
        pipe('Moustache',N,mirrored(s,[(.001,-.190,1.144,.016),(.033,-.199,1.147,.022),
            (.068,-.195,1.138,.016),(.101,-.170,1.148,.010),
            (.112,-.156,1.163,.003)]),8)
        pipe('Waxed curl',W,mirrored(s,[(.016,-.219,1.151,.003),
            (.050,-.215,1.142,.004),(.080,-.190,1.140,.002)]),5)
        pipe('Forked chin',N,mirrored(s,[(.024,-.170,1.100,.030),
            (.038,-.167,1.058,.035),(.031,-.150,1.017,.027),(.020,-.141,.981,.006)]),8)
        pipe('Silver streak',W,mirrored(s,[(.024,-.194,1.085,.005),
             (.043,-.197,1.058,.007),(.037,-.177,1.021,.005),(.020,-.149,.995,.002)]),6)
    pipe('Smile',E,[(-.054,-.185,1.124,.003),(-.031,-.196,1.119,.004),
         (.012,-.199,1.114,.004),(.049,-.187,1.119,.002)],6)
    pipe('Short queue',N,[(0,.034,1.345,.095),(0,.062,1.272,.079),
        (0,.080,1.176,.052),(0,.091,1.109,.039),(0,.092,1.058,.018)],10)
    pipe('Queue ribbon',C,[(0,.087,1.101,.043),(0,.086,1.124,.047)],9)
    hat()

def legs(s,walk):
    group(('Port' if s>0 else 'Starboard')+'   •   sea boots')
    x=s*(.110 if walk else .138)
    y=0 if walk else -.335+.006*s
    if walk:
        loft('Breeches',D,[(.322,x,y,.060,.062),(.445,x,-.009,.075,.066),
          (.522,x,-.018,.082,.086),(.655,s*.101,-.006,.083,.091),
          (.780,s*.10,0,.101,.105),(.911,s*.097,0,.103,.110),
          (.973,s*.097,.005,.091,.084)],12,.84)
    else:
        loft('Shin',D,[(.318,x,y,.069,.064),(.418,x,y-.005,.073,.076),
            (.509,x,y-.009,.082,.082),(.550,x,y-.009,.075,.065)],10)
        pipe('Breeches',D,[(s*.084,.077,.558,.077),(s*.095,.022,.561,.097),
              (s*.109,-.128,.565,.099),(s*.127,-.236,.562,.091),
              (x,y-.016,.529,.089),(x,y-.065,.524,.071),
              (x,y-.086,.514,.037)],11)
    loft('Boot sole',N,[(0,x,y-.048,.071,.111),(.011,x,y-.049,.078,.120),
         (.032,x,y-.049,.078,.120)],12,.72)
    loft('Tanned leather',L,[(.030,x,y-.049,.076,.119),(.069,x,y-.050,.077,.120),
         (.102,x,y-.042,.071,.111),(.139,x,y-.006,.060,.073),
         (.185,x,y,.058,.068),(.318,x,y,.072,.077),(.385,x,y-.006,.070,.074)],12,.75)
    loft('Cap toe',N,[(.032,x,y-.115,.074,.054),(.067,x,y-.119,.075,.054),
        (.096,x,y-.111,.065,.053),(.108,x,y-.104,.052,.047)],10,.76)
    for z,rx in [(.161,.068),(.305,.078)]:
        loft('Double wrap',N,[(z-.012,x,y,rx,.081),(z+.015,x,y,rx,.081)],10,.89)
        disc('Boot clasp',G,x+s*.036,y-.073,z,.013,.017,7)
    loft('Turnback',F,[(.338,x,y-.008,.085,.086),(.372,x,y-.008,.087,.087),
         (.407,x,y-.012,.083,.083)],11,.80)
    loft('Cuff seam',L,[(.339,x,y-.008,.086,.087),(.354,x,y-.008,.089,.089)],11,.80)

def hips():
    group('Waist   •   silk sash and compass buckle')
    loft('Seat',D,[(.46015,0,.001,.131,.097),(.485,0,.007,.162,.114),
        (.563,0,.002,.182,.131),(.625,0,-.008,.173,.131)],14,.78)
    for s in [-1,1]:
        loft('Coat skirt',H,[(.471,s*.167,.006,.024,.088),(.519,s*.175,.000,.037,.115),
            (.603,s*.167,-.008,.041,.124),(.684,s*.144,-.008,.037,.094)],9,.74)
    loft('Silk sash',C,[(.600,0,-.005,.189,.141),(.626,0,-.017,.193,.142),
        (.705,0,-.017,.179,.135)],16,.80)
    for z in [.621,.645]:
        loft('Satin stripe',R,[(z,0,-.017,.193,.144),(z+.008,0,-.017,.193,.145)],16,.80)
    loft('Belt',L,[(.651,0,-.016,.191,.149),(.710,0,-.018,.185,.147)],16,.80)
    for s in [-1,1]:
        disc('Belt stud',G,s*.076,-.155,.681,.008,.015,7)
        disc('Belt stud',G,s*.115,-.140,.681,.008,.014,7)
    for z in [.654,.709]:
        pipe('Buckle rail',G,[(-.047,-.175,z,.007),(.047,-.175,z,.007)],6)
    for s in [-1,1]:
        pipe('Buckle post',G,[(s*.044,-.174,.650,.007),(s*.044,-.174,.713,.007)],6)
    disc('Buckle enamel',C,0,-.175,.681,.026,.016,8)
    disc('Buckle boss',G,0,-.184,.681,.014,.010,7)
    # Trailing side ends never drop through the chair seat.
    for i in range(2):
        x=-.174+.034*i
        facet('Tied sash',R if i else C,[(x-.016,-.135,.657),(x+.028,-.138,.649),
          (x+.002,-.204,.542+.018*i),(x-.039,-.190,.506+.020*i)],
          (x-.011,-.208,.604),.016)

def body():
    group('Frock coat   •   gold embroidery and pleated stock')
    loft('Coat',H,[(.671,0,-.020,.167,.126),(.752,0,-.018,.180,.132),
         (.883,0,-.014,.210,.143),(.948,0,-.013,.232,.139),
         (.988,0,-.018,.201,.116),(1.016,0,-.013,.125,.095)],16,.83)
    # Front waistcoat follows a shallow barrel profile. The neck belongs to
    # the torso so the rotating jaw has an overlap even during a nod.
    loft('Neck',S,[(.973,0,-.021,.079,.078),(1.035,0,-.025,.074,.073),
        (1.114,0,-.035,.075,.073)],12)
    ribbon('Merlot waistcoat',C,[((-.077,-.153,.705),(.077,-.153,.705)),
           ((-.087,-.164,.808),(.087,-.164,.808)),
           ((-.092,-.164,.911),(.092,-.164,.911)),
           ((-.099,-.134,.995),(.099,-.134,.995))],.031)
    for s in [-1,1]:
        # A contrasting turned-back lapel, piped with gold braid.
        rows=[((s*.055,-.168,.708),(s*.085,-.160,.709)),
              ((s*.069,-.178,.804),(s*.124,-.155,.812)),
              ((s*.095,-.177,.897),(s*.169,-.145,.918)),
              ((s*.116,-.143,.959),(s*.193,-.122,.969)),
              ((s*.101,-.130,1.012),(s*.159,-.112,1.004))]
        ribbon('Lapel',D,rows,.025)
        pipe('Gilt piping',G,[(x,y-.002,z,.006) for (x,y,z),_ in rows],6)
        for j in range(4):
            x=.025+j*.012
            y=-.174-.002*j
            z=.746+j*.046
            pipe('Braid loop',F,[(s*x,y,z,.005),(s*(.063+.010*j),y-.001,z+.012,.005)],5)
            disc('Frog button',G,s*x,y-.007,z,.009,.010,7)
        facet('Raised collar',C,mirrored(s,[(.083,-.107,.965),(.162,-.097,.979),
             (.158,-.067,1.042),(.086,-.062,1.055)]),
             (s*.123,-.122,1.008),.040)
        pipe('Collar braid',G,mirrored(s,[(.089,-.067,1.054,.005),(.152,-.071,1.045,.005),
            (.160,-.100,.989,.005)]),6)
    for i in range(3):
        z=.923+.039*i
        y=-.182+.005*i
        w=.049+.009*i
        facet('Ivory jabot',T,[(-w,y+.019,z+.037),(w,y+.019,z+.037),
             (w*.80,y,z-.021),(0,y-.008,z-.040),(-w*.80,y,z-.021)],
             (0,y-.026,z+.002),.018)
    disc('Brooch bezel',G,0,-.193,.973,.024,.025,10)
    disc('Ocean glass',A,0,-.209,.973,.016,.011,8)
    # Pocketwatch chain on the opposite side of the hook.
    pipe('Fob chain',G,[(-.064,-.174,.722,.004),(-.089,-.176,.702,.004),
        (-.130,-.165,.696,.004),(-.158,-.137,.721,.004),(-.173,-.095,.769,.004)],6)

    disc('Watch anchor',G,-.173,-.095,.769,.011,.018,7)

def arm(s,walk):
    group(('Port • hook' if s>0 else 'Starboard • glove')+' and epaulette')
    pipe('Sleeve',H,mirrored(s,[(.174,-.004,.949,.055),(.222,-.005,.929,.078),
        (.253,-.004,.852,.070),(.269,-.030,.773,.064),(.270,-.033,.751,.044)]),11)
    for z,k in [(.939,C),(.958,G),(.974,H)]:
        loft('Layered epaulette',k,[(z,s*.224,-.008,.088,.098),
            (z+.020,s*.221,-.007,.091,.097),(z+.033,s*.212,-.006,.075,.083)],10,.80)
    for j in range(7):
        a=-.92+j*.37
        x=s*(.227+.080*sin(a));y=-.006-.091*cos(a)
        pipe('Bullion fringe',G,[(x,y,.958,.010),(x+s*.006,y-.004,.928,.009),
          (x+s*.008,y-.004,.905+.007*(j%2),.005)],6)
    if s>0:
        # A broad rounded silver prosthesis in an embossed brass socket. The
        # silhouette stays clear of the face, table and cuff in both poses.
        pipe('Elbow',H,[(.266,-.024,.773,.060),(.281,-.086,.783,.069),
            (.297,-.186,.826,.057),(.294,-.230,.853,.049)],11)
        pipe('Cuff',C,[(.294,-.159,.813,.074),(.295,-.236,.852,.068)],10)
        for y,z in [(-.166,.818),(-.224,.847)]:
            pipe('Cuff braid',G,[(.295,y,z,.075),(.295,y-.010,z+.005,.075)],10)
        pipe('Socket',L,[(.294,-.224,.851,.051),(.295,-.263,.877,.055),
            (.296,-.285,.906,.040)],10)
        pipe('Socket rim',G,[(.296,-.276,.897,.050),(.296,-.294,.920,.044)],10)
        pipe('Ferrule',W,[(.296,-.291,.912,.029),(.296,-.305,.951,.024)],10)
        pipe('Silver hook',I,[(.296,-.301,.932,.022),(.296,-.306,.966,.021),
            (.318,-.307,.992,.020),(.344,-.307,1.015,.019),
            (.354,-.307,1.045,.018),(.348,-.307,1.074,.017),
            (.325,-.307,1.094,.016),(.297,-.307,1.098,.015),
            (.270,-.307,1.087,.013),(.254,-.307,1.063,.011),
            (.255,-.307,1.042,.008),(.262,-.307,1.028,.004)],10)
        disc('Swivel pin',G,.296,-.328,.942,.011,.008,8)
    else:
        if walk:
            pipe('Forearm',H,[(-.269,-.030,.778,.066),(-.275,-.048,.705,.068),
                 (-.268,-.078,.622,.053),(-.260,-.106,.555,.046)],10)
            pipe('Cuff',C,[(-.271,-.072,.642,.071),(-.258,-.107,.553,.061)],10)
            for y,z,r in [(-.076,.638,.073),(-.101,.569,.067)]:
                pipe('Cuff braid',G,[(-.265,y,z,r),(-.264,y-.004,z-.012,r)],10)
            pad('Gloved palm',L,-.253,-.113,.508,.049,.047,.065,9)
            for j in range(4):
                x=-.284+.019*j
                pipe('Fingers',L,[(x,-.145,.510,.014),(x,-.156,.472,.014),
                    (x,-.146,.450,.013),(x,-.124,.456,.009)],7)
            pipe('Thumb',F,[(-.223,-.104,.533,.018),(-.206,-.138,.506,.015),
                 (-.210,-.146,.483,.010)],7)
        else:
            pipe('Forearm',H,[(-.269,-.019,.781,.069),(-.276,-.077,.746,.068),
                (-.246,-.156,.705,.061),(-.218,-.196,.688,.042)],10)
            pipe('Cuff',C,[(-.260,-.122,.722,.074),(-.213,-.210,.681,.063)],10)
            for x,y,z,r in [(-.258,-.128,.722,.077),(-.226,-.189,.692,.069)]:
                pipe('Cuff braid',G,[(x,y,z,r),(x+.005,y-.011,z-.006,r)],10)
            pad('Palm on knee',L,-.169,-.247,.670,.061,.059,.036,10)
            for j in range(4):
                x=-.203+.024*j
                pipe('Fingers',L,[(x,-.269,.678,.015),(x+.016,-.305,.655,.015),
                       (x+.018,-.315,.630,.011)],7)
            pipe('Thumb',F,[(-.143,-.226,.677,.019),(-.111,-.241,.664,.017),
                (-.094,-.269,.645,.012)],7)
            disc('Signet',G,-.161,-.310,.657,.010,.008,8)
def joined(name,items,pivot):
    vs=[];fs=[];ids=[]
    keys=list(dict.fromkeys(k for obj,k in items))
    for ob,k in items:
        offset=len(vs)
        vs.extend(tuple(v.co+ob.location-pivot) for v in ob.data.vertices)
        fs.extend(tuple(offset+i for i in f.vertices) for f in ob.data.polygons)
        ids.extend([keys.index(k)]*len(ob.data.polygons))
    data=bpy.data.meshes.new(name+'Mesh')
    data.from_pydata(vs,[],fs)
    for key in keys:
        data.materials.append(mats[key])
    for polygon,idx in zip(data.polygons,ids):
        polygon.material_index=idx
    data.update()
    bm=bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    assert all(e.is_manifold for e in bm.edges),name
    assert min(face.calc_area() for face in bm.faces)>1e-11,name
    bm.to_mesh(data)
    bm.free()
    ob=bpy.data.objects.new(name,data)
    ob.location=pivot
    scene.collection.objects.link(ob)
    return ob


def study(chunks,walk):
    # Editable source-only motion study. FBXs use the exact same pivot centres,
    # but leave animation timing entirely to the guest controller.
    group('Performance   •   preview controls')
    handles={}
    for label,items,pivot in chunks:
        control=bpy.data.objects.new(('Stride ' if walk else 'Rest ')+label,None)
        control.empty_display_type='PLAIN_AXES'
        control.empty_display_size=.06
        current.objects.link(control)
        handles[label]=control
        control.location=pivot
        for ob,_key in items:
            ob.parent=control
            ob.location-=pivot
    torso='Body' if walk else 'UpperBody'
    for label in (['ArmL','ArmR','Head'] if walk else ['Head']):
        handles[label].parent=handles[torso]
        handles[label].location-=handles[torso].location
    rest={k:ob.location.copy() for k,ob in handles.items()}
    for f in range(1,98,3):
        a=(f-1)*2*pi/(24 if walk else 96)
        def key(label,x=0,y=0,z=0,h=0):
            ob=handles[label]
            ob.rotation_euler=(x,y,z)
            ob.location=rest[label]+Vector((0,0,h))
            ob.keyframe_insert('rotation_euler',frame=f)
            ob.keyframe_insert('location',frame=f)
        if walk:
            key('Body',z=.032*sin(a),h=.010*sin(a)**2)
            key('Head',x=.028*sin(2*a),z=-.024*sin(a))
            for side,sign in [('L',1),('R',-1)]:
                key('Leg'+side,x=.335*sign*sin(a),h=.036*max(0,sign*cos(a)))
                key('Arm'+side,x=-sign*(.140 if side=='L' else .227)*sin(a))
        else:
            key('UpperBody',x=.034*sin(a)**2,y=.026*sin(a),z=.057*sin(a))
            key('Head',x=-.045*sin(2*a),z=.177*sin(a))

def make(name,walking,tmp):
    global lift, pose, parts
    pose=bpy.data.collections.new('02 • Standing' if walking else '01 • Seated')
    scene.collection.children.link(pose)
    parts=[]
    lift=.373 if walking else 0.
    def capture(fn,*params):
        start=len(parts)
        fn(*params)
        return parts[start:]
    lower=capture(hips)
    torso=capture(body)
    skull=capture(head)
    arms=[capture(arm,s,walking) for s in (1,-1)]
    lift=0.
    trousers=[capture(legs,s,walking) for s in (1,-1)]
    if walking:
        chunks=[('Body',torso+lower,Vector()),('Head',skull,Vector((0,-.025,1.398)))]
        for i,s in enumerate((1,-1)):
            side='L' if s>0 else 'R'
            chunks.append(('Leg'+side,trousers[i],Vector((s*.100,0,.902))))
            chunks.append(('Arm'+side,arms[i],Vector((s*.211,-.006,1.333))))
    else:
        chunks=[('LowerBody',lower+trousers[0]+trousers[1],Vector()),
            ('UpperBody',torso+arms[0]+arms[1],Vector((0,-.015,.695))),
            ('Head',skull,Vector((0,-.025,1.025)))]
    exports=[joined(*chunk) for chunk in chunks]
    bpy.ops.object.select_all(action='DESELECT')
    for ob in exports:
        ob.select_set(True)
    bpy.context.view_layer.objects.active=exports[0]
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(tmp/(name+'.fbx')),
         use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
         global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
         bake_space_transform=True,bake_anim=False,add_leaf_bones=False,
         mesh_smooth_type='OFF',use_custom_props=False)
    print('SOURCE',name,len(parts),'editable parts',flush=True)
    for ob in exports:
        data=ob.data
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.meshes.remove(data)
    study(chunks,walking)
    if walking:
        pose.hide_render=True
        bpy.context.view_layer.layer_collection.children[pose.name].exclude=True

def studio(render=False,standing=False):
    global scene
    scene=bpy.context.scene
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.095,.105,.12)
    look=Vector((0,-.078,1.00 if standing else .81))
    eye=Vector((-.95,-5.24,.75))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.overlay.show_overlays=False
                shade=space.shading
                shade.color_type='MATERIAL'
                shade.show_cavity=True
                shade.cavity_type='BOTH'
                shade.show_specular_highlight=True
                space.region_3d.view_location=look
                space.region_3d.view_distance=2.65
                space.region_3d.view_rotation=(-eye).to_track_quat('-Z','Y')
                space.region_3d.view_perspective='ORTHO'
    if not render:
        return
    cam=bpy.data.cameras.new('Studio')
    camera=bpy.data.objects.new('Studio',cam)
    scene.collection.objects.link(camera)
    scene.camera=camera
    camera.location=look+eye
    camera.rotation_euler=(-eye).to_track_quat('-Z','Y').to_euler()
    cam.type='ORTHO'
    cam.ortho_scale=2.19 if standing else 1.82
    scene.render.resolution_x=720
    scene.render.resolution_y=960
    scene.render.resolution_percentage=100
    scene.render.engine='CYCLES'
    scene.render.threads_mode='FIXED'
    scene.render.threads=4
    scene.cycles.samples=5
    scene.cycles.max_bounces=2
    scene.cycles.use_denoising=True
    for position,power,size,color in [
        ((-2.2,-3.1,3.6),310,2.5,(1,.86,.69)),
        ((2.2,-2,2.35),170,2.4,(.79,.89,1)),
        ((.8,1.2,2.8),250,1.5,(1,.74,.48))]:
        source=bpy.data.lights.new('Studio','AREA')
        lamp=bpy.data.objects.new('Studio',source)
        scene.collection.objects.link(lamp)
        lamp.location=position
        lamp.rotation_euler=(look-lamp.location).to_track_quat('-Z','Y').to_euler()
        source.energy=power
        source.size=size
        source.color=color
    scene.render.filepath=str(PREVIEW/('PirateWalk.png' if standing else 'Pirate.png'))
    bpy.ops.render.render(write_still=True)


def room_test(guest):
    # Collision check on actual triangles, not just bounding boxes. The table
    # is rotated to capture its trestle orientation relative to the seated guest.
    from mathutils.bvhtree import BVHTree
    from mathutils import Matrix
    def tree(obj,base):
        data=obj.data
        matrix=base@obj.matrix_world
        return BVHTree.FromPolygons([matrix@v.co for v in data.vertices],
                  [p.vertices[:] for p in data.polygons])
    patron=[(ob.name,tree(ob,Matrix.Identity(4))) for ob in guest]
    art=ROOT/'Assets/Game/Tavern/Art'
    seat=art/'Hall/Props/Resources/PodzHallArt/HallChair.fbx'
    table=art/'Kitchen/TablesSink/Resources/PodzKitchenArt/DiningTable.fbx'
    for file,tr in [(seat,Matrix.Diagonal((1.22,1,1,1))),
          (table,Matrix.Translation((0,-.89,0))@Matrix.Rotation(pi/2,4,'Z'))]:
        if not file.is_file():
            continue
        old=set(bpy.context.scene.objects)
        bpy.ops.wm.fbx_import(filepath=str(file),use_anim=False)
        bpy.context.view_layer.update()
        props=set(bpy.context.scene.objects)-old
        hits=[]
        for prop in props:
            if prop.type!='MESH':
                continue
            geo=tree(prop,tr)
            for label,surface in patron:
                clash=surface.overlap(geo)
                if clash:
                    hits.append((label,len(clash)))
        print('CLEARANCE',file.name,hits or 'clear',flush=True)
        for ob in props:
            bpy.data.objects.remove(ob,do_unlink=True)
        assert not hits,(file,hits)

def verify(name,tmp):
    standing=name=='PirateWalk'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(tmp/(name+'.fbx')),use_anim=False)
    bpy.context.view_layer.update()
    objects=list(bpy.context.scene.objects)
    assert all(ob.type=='MESH' for ob in objects)
    heights=({'Body':0,'Head':1.398,'LegL':.902,'LegR':.902,'ArmL':1.333,'ArmR':1.333}
        if standing else {'LowerBody':0,'UpperBody':.695,'Head':1.025})
    assert {ob.name for ob in objects}==set(heights)
    xyz=[]
    tris=0
    for ob in objects:
        pos=ob.matrix_world.translation
        assert abs(pos.z-heights[ob.name])<.0001,(ob.name,pos)
        xyz.extend(ob.matrix_world @ v.co for v in ob.data.vertices)
        assert all(len(f.vertices)==3 for f in ob.data.polygons)
        tris+=len(ob.data.polygons)
        assert all(m.name[-6:] in palette.values() for m in ob.data.materials)
        print('MESH',ob.name,'pivot',tuple(round(t,5) for t in pos),len(ob.data.polygons),
              'triangles',len(ob.data.materials),'materials',flush=True)
    low=[min(p[i] for p in xyz) for i in range(3)]
    high=[max(p[i] for p in xyz) for i in range(3)]
    print('VERIFIED',name,tris,'triangles',tuple(round(t,5) for t in low),
          tuple(round(t,5) for t in high),flush=True)
    assert abs(low[2])<.0001 and abs(high[2]-(1.96 if standing else 1.59))<.05
    if not standing:
        room_test(objects)
    if PREVIEW:
        studio(True,standing)

with tempfile.TemporaryDirectory(prefix='captain-') as temp:
    tmp=Path(temp)
    make('Pirate',False,tmp)
    make('PirateWalk',True,tmp)
    scene.frame_start=1
    scene.frame_end=96
    scene.render.fps=24
    scene.frame_set(1)
    studio()
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/'Pirate.blend'),compress=True,copy=True)
    for model in ('Pirate','PirateWalk'):
        verify(model,tmp)
    shutil.copyfile(tmp/'Pirate.blend',SOURCE/'Pirate.blend')
    for model in ('Pirate','PirateWalk'):
        shutil.copyfile(tmp/(model+'.fbx'),FBX/(model+'.fbx'))
