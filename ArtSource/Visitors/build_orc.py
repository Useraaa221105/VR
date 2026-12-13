"""Brindle, tavern cooper. Run in Blender background/factory startup only.
Two static poses share the same hand-built head and costume; seated is visible
in the source, standing is the second collection. Optional -- --preview DIR.
Unity receives one combined mesh per pose and material display colors in sRGB.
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
scene.name = 'Brindle the cooper'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.unit_settings.length_unit = 'METERS'
palette = {
    'Moss':'749B59', 'Olive':'4B704D', 'Apple':'98B566',
    'Ear':'B57C5A', 'Ink':'1D1B22', 'Hair':'303135',
    'Tusks':'F6E3B8', 'Brass':'E4A54B', 'Cider':'EA762D',
    'Oxblood':'963D31', 'Cloth':'572F34', 'Breeches':'384754',
    'Leather':'603B2C', 'Chestnut':'965937', 'Fleece':'C5965E',
    'Froth':'EFD2A0', 'Iron':'50525C'
}
M,O,A,E,N,H,T,G,Y,R,D,P,L,C,F,W,I = palette
mats = {}
def lin(h):
    c = int(h,16)/255
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
for key,h in palette.items():
    mat=bpy.data.materials.new('Orc_'+key+'_'+h)
    rgba=tuple(lin(h[i:i+2]) for i in (0,2,4))+(1.0,)
    metallic=.58 if key in (G,I) else 0.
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

def face():
    group('Head   •   jade, amber and ivory')
    # Wide lower jaw and tapering temples. The frontal muzzle sits proud of
    # the cheeks, giving the tusks roots rather than floating teeth.
    loft('Skull',M,[(1.093,0,-.064,.093,.104),(1.135,0,-.073,.143,.133),
        (1.23,0,-.068,.161,.137),(1.287,0,-.067,.173,.142),
        (1.363,0,-.061,.168,.149),(1.429,0,-.044,.147,.124),
        (1.477,0,-.041,.114,.102),(1.494,0,-.042,.061,.080)],16,.84)
    loft('Square jaw',M,[(1.072,0,-.118,.079,.087),(1.094,0,-.133,.125,.105),
        (1.141,0,-.145,.144,.118),(1.189,0,-.148,.147,.110),
        (1.219,0,-.123,.136,.092)],14,.65)
    loft('Muzzle',A,[(1.164,0,-.19,.102,.052),(1.195,0,-.194,.123,.059),
        (1.227,0,-.185,.102,.061),(1.252,0,-.173,.077,.043)],14,.78)
    for s in [-1,1]:
        def mirror(rows):
            return [(s*x,y,z,*other) for x,y,z,*other in rows]
        ear=mirror([(.126,-.090,1.336),(.201,-.064,1.353),(.286,-.031,1.399),
             (.261,-.044,1.318),(.216,-.059,1.246),(.169,-.082,1.226),(.143,-.119,1.261)])
        facet('Long pointed ear',M,ear,(s*.193,-.123,1.300),.046)
        facet('Shell of ear',E,mirror([(.172,-.116,1.317),(.261,-.069,1.367),
            (.232,-.085,1.303),(.196,-.111,1.265),(.171,-.120,1.270)]),
            (s*.199,-.127,1.302),.011)
        pipe('Ear ridge',A,mirror([(.16,-.106,1.329,.011),(.213,-.091,1.343,.009),
                                   (.272,-.064,1.378,.002)]),6)
        # A convex eye against a separate shadow socket and heavy sculpted brow.
        facet('High cheekbone',M,mirror([(.043,-.205,1.249),(.128,-.175,1.292),
              (.166,-.145,1.281),(.147,-.148,1.217),(.115,-.184,1.188),
              (.061,-.223,1.218)]),(s*.116,-.215,1.244),.035)
        def eyeplate(key,name,outline,front,depth):
            facet(name,key,mirror(outline),(s*.081,front,1.291),depth)
        eyeplate(O,'Orbital recess',[(.024,-.220,1.292),(.063,-.221,1.327),
            (.127,-.194,1.327),(.145,-.184,1.298),(.119,-.203,1.266),
            (.059,-.221,1.259)],-.231,.026)
        eyeplate(N,'Lash line',[(.032,-.230,1.292),(.064,-.231,1.310),
            (.118,-.214,1.316),(.134,-.206,1.306),(.113,-.219,1.279),
            (.068,-.232,1.272)],-.240,.017)
        eyeplate(T,'Almond eye',[(.039,-.234,1.292),(.063,-.235,1.306),
            (.116,-.217,1.311),(.125,-.213,1.304),(.107,-.225,1.282),
            (.069,-.235,1.277)],-.243,.012)
        pad('Amber iris',Y,s*.078,-.241,1.292,.017,.006,.018,10)
        pad('Dark pupil',N,s*.078,-.246,1.292,.009,.005,.013,8)
        pad('Catchlight',T,s*.078-.003,-.251,1.297,.0034,.002,.0035,6)
        pipe('Brow ridge',M,mirror([(.018,-.21,1.317,.020),(.060,-.216,1.327,.028),
                (.11,-.193,1.343,.026),(.151,-.157,1.341,.013)]),8)
        pipe('Black brow',H,mirror([(.018,-.238,1.312,.009),(.049,-.244,1.319,.014),
            (.105,-.226,1.339,.015),(.132,-.206,1.341,.010),(.154,-.179,1.331,.002)]),6)
        pipe('Lid',A,mirror([(.045,-.226,1.274,.004),(.081,-.229,1.266,.006),
            (.112,-.217,1.273,.005),(.132,-.193,1.287,.002)]),6)
        # Deliberately unequal tusks, one sporting a bronze band.
        tall=1.255 if s<0 else 1.244
        pipe('Curved tusk',T,mirror([(.101,-.237,1.155,.020),
            (.105,-.264,1.176,.020),(.109,-.271,1.205,.013),
            (.104,-.273,tall-.014,.006),(.098,-.271,tall,.0016)]),9)
        if s<0:
            pipe('Tusk binding',G,mirror([(.107,-.268,1.189,.019),
                                      (.109,-.271,1.201,.016)]),9)
        # Long hair tapers into sculptural sideburns just in front of the ears.
        pipe('Sideburn',H,mirror([(.140,-.084,1.407,.036),(.154,-.10,1.349,.025),
                     (.154,-.120,1.285,.022),(.153,-.122,1.236,.006)]),7)
        ring('Gilded hoop',G,s*.211,-.080,1.224,.030 if s<0 else .022,.006)
        pad('Ear stud',G,s*.207,-.077,1.251,.012,.025,.012,7)
    loft('Flat nose',M,[(1.222,0,-.239,.037,.027),(1.233,0,-.247,.065,.037),
        (1.256,0,-.246,.061,.044),(1.278,0,-.232,.037,.037),
        (1.328,0,-.204,.028,.026),(1.355,0,-.189,.023,.020)],12,.70)
    for s in [-1,1]:
        pad('Nostril',O,s*.039,-.278,1.238,.014,.006,.007,7)
    pipe('Underbite',O,[(-.116,-.234,1.183,.005),(-.073,-.254,1.183,.008),
          (0,-.260,1.177,.010),(.062,-.256,1.179,.009),(.112,-.237,1.191,.004)],7)
    pipe('Wry smile',N,[(-.114,-.239,1.190,.003),(-.062,-.258,1.188,.004),
          (0,-.263,1.184,.0045),(.064,-.260,1.188,.004),(.118,-.238,1.200,.002)],6)
    pipe('Jaw patch',H,[(0,-.249,1.137,.016),(.001,-.244,1.106,.026),(.001,-.216,1.063,.007)],7)
    pipe('Old nick',E,[(.104,-.186,1.367,.002),(.098,-.224,1.35,.005),
        (.092,-.243,1.33,.004),(.087,-.239,1.317,.001)],5)

    group('Barber   •   swept ridge and knotted braid')
    loft('Undercut',H,[(1.272,0,.032,.124,.070),(1.361,0,.001,.164,.129),
        (1.409,0,-.026,.165,.155),(1.472,0,-.032,.145,.133),
        (1.507,0,-.019,.101,.088),(1.512,0,-.009,.065,.059)],16,.85)
    for j in range(-3,4):
        x=j*.035
        d=abs(j)
        pipe('Swept quiff',N if j%2 else H,[
            (x*1.14,-.157+d*.007,1.395+.004*d,.022),
            (x*1.13,-.142+d*.009,1.449-d*.005,.037),
            (x,-.080,1.498-d*.011,.047),(x*.82,-.010,1.509-d*.008,.043),
            (x*.61,.067,1.477-d*.009,.036),(x*.22,.116,1.439,.015)],8)
    pipe('Topknot',H,[(0,.055,1.452,.047),(0,.115,1.486,.057),
        (0,.16,1.477,.068),(0,.207,1.427,.043),(0,.21,1.384,.022)],9)
    pipe('Copper binding',G,[(0,.115,1.428,.044),(0,.142,1.452,.052)],10)
    for i in range(4):
        pad('Fold of braid',N if i%2 else H,(-1)**i*.014,.181-i*.006,1.39-.056*i,
            .044-.004*i,.042-.004*i,.053,7)
    pipe('Braid ring',G,[(0,.158,1.199,.028),(0,.153,1.221,.028)],8)
    pipe('Braid tip',H,[(0,.158,1.202,.023),(-.012,.154,1.167,.029),
                       (-.025,.150,1.131,.004)],7)

def legs(s,walking):
    group('Leg ' + ('L' if s>0 else 'R') + '   •   nailed boots and turned cuffs')
    x=s*(.143 if walking else .182)
    y=0. if walking else -.305+s*.022
    if walking:
        loft('Work breeches',P,[(.33,x,y,.064,.075),(.451,x,-.018,.088,.087),
            (.520,x,-.031,.098,.106),(.597,x,-.029,.091,.097),
            (.755,x*.96,-.012,.116,.126),(.880,s*.123,0,.119,.133),
            (.955,s*.120,.009,.115,.128),(1.018,s*.112,.017,.102,.103)],12,.9)
        knee=-.032
    else:
        knee=y-.041
        loft('Shin',P,[(.304,x,y,.074,.072),(.432,x,y-.020,.093,.096),
            (.519,x,knee,.096,.109),(.553,x,knee,.095,.097)],11)
        pipe('Seated thigh',P,[(s*.105,.104,.550,.096),(s*.117,.014,.563,.112),
            (s*.135,-.125,.573,.115),(s*.162,-.245,.563,.104),
            (x,knee+.004,.540,.101),(x,knee-.067,.535,.082),
            (x,knee-.098,.522,.051)],12)
    loft('Knee patch',I,[(.441,x,knee-.060,.047,.028),(.485,x,knee-.079,.082,.044),
        (.544,x,knee-.083,.083,.045),(.590,x,knee-.072,.061,.039)],9,.8)
    loft('Boot sole',N,[(0,x,y-.059,.094,.150),(.012,x,y-.060,.100,.158),
        (.041,x,y-.059,.100,.157),(.046,x,y-.058,.095,.154)],12,.67)
    loft('Oiled leather',L,[(.040,x,y-.058,.094,.151),(.090,x,y-.060,.096,.153),
        (.122,x,y-.048,.091,.133),(.160,x,y-.007,.077,.089),
        (.213,x,y,.074,.080),(.309,x,y,.091,.089),(.36,x,y,.091,.091)],12,.78)
    loft('Burnished toe',C,[(.044,x,y-.146,.096,.073),(.085,x,y-.149,.097,.074),
         (.111,x,y-.150,.086,.068),(.129,x,y-.136,.064,.047)],10,.73)
    for h,rx in [(.176,.082),(.305,.094)]:
        loft('Boot strap',N,[(h-.016,x,y,rx,.096),(h+.016,x,y,rx+.004,.097)],10,.82)
        pad('Boot stud',G,x+s*.047,y-.088,h,.015,.009,.014,6)
    loft('Turned back cuff',C,[(.338,x,y,.099,.100),(.356,x,y,.112,.113),
         (.397,x,y-.009,.117,.113),(.420,x,y-.011,.108,.108)],11,.82)
    loft('Welt',F,[(.393,x,y-.009,.119,.115),(.408,x,y-.011,.116,.115)],11,.82)
    for side in [-1,1]:
        pipe('Stitched seam',C,[(x+side*.081,y-.016,.189,.005),
            (x+side*.087,y-.026,.275,.005),(x+side*.092,y-.022,.316,.005)],5)

def body():
    group('Doublet   •   oxblood, wool and chestnut')
    loft('Seat',P,[(.454,0,.029,.172,.110),(.473,0,.026,.208,.143),
        (.545,0,.018,.230,.167),(.646,0,.025,.221,.153)],14,.76)
    loft('Gambeson',D,[(.575,0,.031,.213,.149),(.656,0,.017,.233,.175),
        (.786,0,-.012,.229,.178),(.894,0,-.015,.249,.189),
        (.986,0,.003,.282,.163),(1.057,0,.014,.240,.144),
        (1.104,0,.010,.131,.126)],14,.83)
    loft('Scarlet doublet',R,[(.641,0,.012,.240,.168),(.711,0,-.005,.246,.186),
        (.814,0,-.019,.247,.186),(.936,0,-.005,.292,.191),
        (1.018,0,.007,.293,.172),(1.071,0,.007,.204,.144)],16,.82)
    loft('Neck',O,[(.989,0,-.004,.118,.120),(1.066,0,-.017,.128,.125),
            (1.179,0,-.028,.125,.114)],12)
    facet('Open collar',M,[(-.119,-.125,1.076),(-.092,-.180,1.010),
        (0,-.208,.930),(.092,-.180,1.010),(.119,-.125,1.076)],
        (0,-.194,1.045),.029)
    for s in [-1,1]:
        pipe('Rolled lapel',D,[(s*.142,-.091,1.078,.027),
            (s*.104,-.172,1.017,.026),(s*.053,-.2,.965,.021),
            (0,-.210,.922,.018)],8)
        pipe('Piped collar',G,[(s*.141,-.119,1.079,.007),
            (s*.108,-.201,1.016,.006),(s*.051,-.222,.962,.006),
            (0,-.23,.922,.006)],6)
    for z in [.814,.855,.896]:
        pipe('Braided clasp',D,[(-.050,-.209,z,.009),(.050,-.209,z,.009)],6)
        pad('Toggle',G,-.04,-.219,z,.011,.011,.011,6)
    loft('Belt',L,[(.668,0,-.005,.248,.194),(.688,0,-.008,.250,.199),
         (.763,0,-.015,.252,.198),(.779,0,-.016,.245,.197)],16,.79)
    for z in (.684,.761):
        loft('Belt welt',C,[(z-.005,0,-.012,.252,.199),(z+.005,0,-.012,.255,.203)],16,.79)
    for j in range(5):
        pad('Belt tack',G,.067*(j-2),-.220+.012*abs(j-2),.722,.009,.007,.009,6)
    ring('Belt buckle',G,0,-.228,.722,.047,.011,8)
    facet('Buckle face',D,[(-.040,-.226,.722),(0,-.226,.761),(.040,-.226,.722),
        (0,-.226,.683)],(0,-.237,.722),.016)
    pad('Buckle boss',G,0,-.239,.722,.014,.006,.014,7)
    # Cross-body baldric, slightly off centre, continues over the shoulder.
    strap=[(-.189,-.162,.758),(-.088,-.209,.806),(.029,-.225,.868),
           (.146,-.193,.944),(.224,-.143,1.018),(.228,-.053,1.066)]
    pipe('Cross strap',L,[(*p,.034) for p in strap],8)
    pipe('Saddle stitch',C,[(x-.015,y-.031,z+.014,.0045) for x,y,z in strap],5)
    ring('Guild medallion',G,.144,-.233,.949,.047,.009,10)
    pad('Guild enamel',D,.144,-.231,.949,.045,.013,.045,10)
    facet('Cooper seal',G,[(.121,-.245,.949),(.144,-.245,.980),
        (.167,-.245,.949),(.144,-.245,.918)],(.144,-.253,.949),.007)
    # Single asymmetric fleece mantle, each pointed lock nested into the cap.
    group('Mantle   •   sheepskin')
    loft('Mantle',F,[(.981,.274,.0,.134,.144),(1.029,.259,.001,.157,.151),
        (1.091,.228,.006,.151,.145),(1.118,.173,.020,.096,.108)],11,.82)
    for i in range(12):
        a=i*2*pi/12
        dx,dy=sin(a),-cos(a)
        z=.908+.022*(i%3)+max(0,dy)*.020
        pipe('Fleece lock',F if i%3 else W,[
          (.227+dx*.093,.009+dy*.091,1.082,.041),
          (.252+dx*.134,.012+dy*.129,1.033,.055),
          (.257+dx*.151,.014+dy*.148,.984,.039),
          (.262+dx*.155,.015+dy*.156,z,.004)],6)

def arms(walking):
    group('Sleeves and hands')
    for s in [-1,1]:
        arm_y=-.013 if s<0 else .022
        pipe('Upper arm',M,[(s*.239,.024,.998,.097),
            (s*.303,.007,.960,.108),(s*.333,.003,.861,.091),
            (s*.353,arm_y,.792,.081),(s*.356,arm_y-.011,.765,.054)],10)
        pipe('Padded sleeve',D,[(s*.232,.012,1.030,.084),(s*.277,.012,.996,.121),
             (s*.311,.009,.936,.124),(s*.326,.008,.891,.106)],10)
        pipe('Cuff',C,[(s*.320,.006,.921,.116),(s*.326,.008,.884,.112)],10)
        pipe('Braided trim',G,[(s*.327,.008,.895,.114),(s*.328,.008,.885,.113)],10)
        if s<0:
            pipe('Tankard arm',M,[(-.351,-.007,.794,.081),(-.375,-.069,.816,.090),
                (-.379,-.173,.880,.080),(-.363,-.262,.929,.059),(-.354,-.296,.950,.050)],11)
            pipe('Leather wrap',L,[(-.379,-.162,.874,.087),(-.370,-.224,.906,.078),
                (-.364,-.262,.928,.071)],10)
            for y,z,r in [(-.171,.878,.089),(-.241,.918,.078)]:
                pipe('Wristband',C,[(-.374,y,z,r),(-.371,y-.013,z+.009,r)],10)
            pad('Gripping palm',M,-.355,-.303,.947,.058,.052,.065,9)
            for j in range(4):
                z=.902+j*.027
                pipe('Fingers around handle',M,[(-.378,-.311,z,.015),
                   (-.368,-.349,z,.017),(-.340,-.365,z,.016),
                   (-.319,-.350,z,.010)],7)
            pipe('Thumb',A,[(-.378,-.314,.982,.022),(-.359,-.337,1.006,.021),
                 (-.321,-.339,1.004,.017),(-.303,-.331,.994,.011)],7)
        else:
            if walking:
                elbow=(.352,.019,.793)
                wrist=(.341,-.061,.568)
                hand=(.335,-.083,.506)
                pipe('Relaxed forearm',M,[(*elbow,.082),(.368,-.013,.725,.089),
                  (.360,-.044,.636,.068),(*wrist,.051)],10)
                pipe('Wrist wrap',L,[(.358,-.044,.644,.077),(*wrist,.067)],10)
                pipe('Braid',G,[(.346,-.057,.588,.069),(*wrist,.068)],10)
                pad('Palm',M,*hand,.064,.053,.075,9)
                for i in range(4):
                    x=.299+.025*i
                    pipe('Curled fingers',M,[(x,-.121,.513,.016),(x,-.127,.468,.017),
                         (x,-.114,.457,.014),(x,-.096,.462,.010)],7)
                pipe('Thumb',A,[(.295,-.088,.549,.022),(.272,-.116,.512,.020),(.284,-.131,.488,.013)],7)
            else:
                pipe('Resting forearm',M,[(.352,.006,.799,.079),(.343,-.042,.763,.088),
                     (.289,-.100,.728,.076),(.231,-.156,.711,.058),
                     (.205,-.173,.707,.049)],10)
                pipe('Wrist wrap',L,[(.291,-.098,.732,.082),(.233,-.154,.708,.067)],10)
                pipe('Braid',G,[(.253,-.136,.716,.073),(.239,-.152,.710,.070)],10)
                pad('Palm on knee',M,.182,-.189,.704,.075,.056,.045,9)
                for j in range(4):
                    x=.126+j*.030
                    z=.704-abs(j-1)*.007
                    pipe('Fingers on knee',M,[(x+.018,-.210,z,.018),
                        (x,-.231,z-.009,.018),(x-.008,-.248,z-.032,.016),
                        (x-.004,-.253,z-.049,.010)],7)
                pipe('Thumb',A,[(.169,-.172,.716,.025),(.134,-.168,.702,.019),
                     (.108,-.184,.683,.013)],7)

def tankard():
    group('Cider   •   twelve oak staves')
    x,y=-.211,-.334
    loft('Mug',L,[(.822,x,y,.078,.078),(.846,x,y,.084,.084),
        (.985,x,y,.087,.087),(1.019,x,y,.091,.091)],12)
    for j in range(12):
        a=(j+.5)*pi/6
        pipe('Stave',C if j%3 else F,[(x+r*cos(a),y+r*sin(a),z,.020)
            for z,r in [(.846,.070),(.921,.071),(.999,.073)]],6)
    for z,r,h in [(.825,.090,.026),(.975,.093,.018),(1.004,.096,.021)]:
        loft('Iron hoop',I,[(z,x,y,r,r),(z+h,x,y,r,r)],12)
        if z!=.975:
            loft('Copper lip',G,[(z+h-.006,x,y,r+.001,r+.001),(z+h,x,y,r+.001,r+.001)],12)
    for j in range(6):
        a=j*pi/6
        pad('Rivet',G,x+.088*cos(a),y-.088*sin(a),.985,.006,.006,.006,6)
    pipe('Handle',I,[(-.281,y,.861,.016),(-.343,y,.858,.018),(-.362,y,.887,.017),
      (-.362,y,.983,.016),(-.335,y,1.003,.016),(-.284,y,.990,.017)],8)
    loft('Cider',Y,[(1.019,x,y,.085,.085),(1.028,x,y,.084,.084)],12)
    for i in range(9):
        a=2*pi*i/9
        pad('Foam',W,x+.055*cos(a),y+.053*sin(a),1.030,.035,.032,
            .019+.007*(i%3),7)
    pad('Foamy head',T,x,y,1.037,.061,.060,.030,9)
    pipe('Spill',W,[(x+.026,y-.076,1.036,.019),(x+.027,y-.091,1.012,.014),
         (x+.023,y-.092,.989,.012),(x+.022,y-.092,.978,.005)],7)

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

def make(name,walking,tmp):
    global lift, pose, parts
    pose=bpy.data.collections.new('02 • Standing' if walking else '01 • Seated')
    scene.collection.children.link(pose)
    parts=[]
    lift=.390 if walking else 0.
    body()
    face()
    arms(walking)
    tankard()
    lift=0.
    chunks=[('OrcBody',list(parts),Vector())]
    for s in [1,-1]:
        n=len(parts)
        legs(s,walking)
        chunks.append(('LegL' if s>0 else 'LegR',parts[n:],Vector((s*.123,0,.935))))
    if not walking:
        chunks=[('Orc',parts,Vector())]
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
    if walking:
        pose.hide_render=True
        bpy.context.view_layer.layer_collection.children[pose.name].exclude=True

def studio(render=False,standing=False):
    global scene
    scene=bpy.context.scene
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.095,.105,.12)
    look=Vector((0,-.078,1.00 if standing else .79))
    eye=Vector((1.32,-5.24,.69))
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
    cam.ortho_scale=2.17 if standing else 1.79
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
    scene.render.filepath=str(PREVIEW/('OrcWalk.png' if standing else 'Orc.png'))
    bpy.ops.render.render(write_still=True)

def verify(name,tmp):
    standing=name=='OrcWalk'
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(tmp/(name+'.fbx')),use_anim=False)
    bpy.context.view_layer.update()
    objects=list(bpy.context.scene.objects)
    assert all(ob.type=='MESH' for ob in objects)
    assert {ob.name for ob in objects}==({'OrcBody','LegL','LegR'} if standing else {'Orc'})
    xyz=[]
    tris=0
    for ob in objects:
        pos=ob.matrix_world.translation
        if ob.name.startswith('Leg'):
            assert abs(pos.z-.935)<.0001 and abs(abs(pos.x)-.123)<.0001,pos
        else:
            assert pos.length<.0001,pos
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
    assert abs(low[2])<.0001 and abs(high[2]-(1.94 if standing else 1.55))<.055
    if PREVIEW:
        studio(True,standing)

with tempfile.TemporaryDirectory(prefix='brindle-') as temp:
    tmp=Path(temp)
    make('Orc',False,tmp)
    make('OrcWalk',True,tmp)
    studio()
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/'Orc.blend'),compress=True,copy=True)
    for model in ('Orc','OrcWalk'):
        verify(model,tmp)
    shutil.copyfile(tmp/'Orc.blend',SOURCE/'Orc.blend')
    for model in ('Orc','OrcWalk'):
        shutil.copyfile(tmp/(model+'.fbx'),FBX/(model+'.fbx'))
