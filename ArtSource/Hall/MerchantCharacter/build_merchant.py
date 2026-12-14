"""HallMerchant | Semyon, keeper of the gilt balance. Original tavern art.
Rebuild with Blender 5.x: blender -b --factory-startup -P build_merchant.py -- --preview
Authoring coordinates in mm: X right, D towards viewer (Blender -Y), Z up.
Each solid remains separate in the .blend; FBX batches solids by motion pivot.
"""
from pathlib import Path
from math import sin, cos, pi, copysign, sqrt
import sys, tempfile, shutil
import bpy
import bmesh
from mathutils import Vector as V, Euler

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
assert (ROOT / "ProjectSettings/ProjectVersion.txt").is_file()
DEST = ROOT / "Assets/Game/Tavern/Art/Hall/MerchantCharacter/Resources/PodzHallArt"
NAME = "HallMerchant"
PIVOT = {
    "Body": (0,0,0), "Head": (0,47,1275),
    "LegL": (-141,0,690), "LegR": (141,0,690),
    "ArmL": (-300,18,1195), "ArmR": (300,18,1195),
    "CoinWrist": (-302,350,1228), "Coin": (-253,400,1345),
}
PIVOT.update(HeadEyesOpen=PIVOT["Head"], HeadEyesLaugh=PIVOT["Head"])
EYES = ("HeadEyesOpen","HeadEyesLaugh")
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1.
scene.name = "Semyon | The gilt balance"
X, D, Z = V((1,0,0)), V((0,1,0)), V((0,0,1))


def pal(label, code, metal=0., rough=.68):
    m = bpy.data.materials.new("Hall_"+label+"_"+code)
    def lin(c):
        f = int(c,16)/255
        return f/12.92 if f <= .04045 else ((f+.055)/1.055)**2.4
    rgba = tuple(lin(code[j:j+2]) for j in (0,2,4))+(1.,)
    m.diffuse_color, m.metallic, m.roughness = rgba, metal, rough
    bs = m.node_tree.nodes.get("Principled BSDF").inputs
    bs["Base Color"].default_value = rgba
    bs["Metallic"].default_value, bs["Roughness"].default_value = metal, rough
    return m


ink = pal("Ink","261B21")
hair = pal("Chestnut","56312B")
toast = pal("Cinnamon","995131")
skin = pal("Apricot","ECA36F")
rose = pal("Peach","D77756")
warm = pal("Walnut","9D4535")
teeth = pal("GoldTeeth","FFCC26",.28,.22)
spark = pal("Ivory","FFF4CF")
brass = pal("Gilt","E9A847",.40,.31)
jade = pal("Jade","2FBC9F",.12,.32)
wine = pal("Claret","84203D")
silk = pal("Madder","B93542")
petrol = pal("Peacock","16545D")
azure = pal("Lagoon","257D80")
night = pal("Night","233043")
flax = pal("Linen","EED4A0")

parts = {k:[] for k in PIVOT}
def coord(p):
    return V((p[0],-p[1],p[2]))*.001


def group(node, name):
    global current, collection
    current = parts[node]
    collection = bpy.data.collections.new(node+" / "+name)
    scene.collection.children.link(collection)


def solid(label, mat, points, fs, soft=False):
    # Closed solids with verified outward normals; convenient pivots for later edits.
    bm = bmesh.new()
    verts = [bm.verts.new(coord(p)) for p in points]
    for face in fs:
        f = bm.faces.new([verts[k] for k in face])
        f.smooth = soft and len(face) < 5
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges), label
    assert bm.calc_volume(signed=True)>0, label
    pivot = sum((v.co for v in verts),V())/len(verts)
    bmesh.ops.translate(bm,verts=verts,vec=-pivot)
    data = bpy.data.meshes.new(label)
    bm.to_mesh(data)
    bm.free()
    obj = bpy.data.objects.new(label,data)
    obj.location = pivot
    data.materials.append(mat)
    collection.objects.link(obj)
    current.append(obj)


def rail(label, mat, rows, soft=False, loop=False):
    n = len(rows[0])
    assert all(len(r)==n for r in rows)
    fs = [] if loop else [range(n), range(n*(len(rows)-1),n*len(rows))]
    for j in range(len(rows) if loop else len(rows)-1):
        a, b = n*j, n*((j+1)%len(rows))
        for i in range(n):
            k = (i+1)%n
            fs.append((a+i,a+k,b+k,b+i))
    solid(label,mat,[p for row in rows for p in row],fs,soft)


def power(x,p):
    return copysign(abs(x)**p,x)


def radial(t, row, exponent=1):
    z,x,d,rx,rd = row
    return V((x+rx*power(sin(t),exponent),d+rd*power(cos(t),exponent),z))


def shape(label,mat,rows,n=12,ex=1.,soft=False):
    rail(label,mat,[[radial(2*pi*i/n,r,ex) for i in range(n)] for r in rows],soft)


def oval(label,mat,o,r,n=10,l=5,ang=(0,0,0),soft=True):
    m = Euler(ang).to_matrix()
    loops = []
    for j in range(l):
        a = (j/(l-1)-.5)*2.86
        loops.append([V(o)+m@V((r[0]*cos(a)*sin(2*pi*i/n),
              r[1]*cos(a)*cos(2*pi*i/n),r[2]*sin(a))) for i in range(n)])
    rail(label,mat,loops,soft)


def stroke(label,mat,path,n=7,soft=False,normal=None):
    # Local section normal sets the last radius, e.g. D for a moustache in XZ.
    pts = [V(p[:3]) for p in path]
    dirs = [(pts[min(i+1,len(path)-1)]-pts[max(i-1,0)]).normalized()
            for i in range(len(path))]
    ref = normal if normal is not None else min((X,D,Z),key=lambda v:max(abs(v.dot(t)) for t in dirs))
    rows = []
    for p,a,t in zip(pts,path,dirs):
        u = ref.cross(t).normalized()
        w = t.cross(u)
        rows.append([p+u*(a[3]*cos(2*pi*i/n))+w*(a[-1]*sin(2*pi*i/n)) for i in range(n)])
    rail(label,mat,rows,soft)


def mirror(s, rows):
    return [(s*x,*other) for x,*other in rows]


def rim(label,mat,p,r,w,stretch=1,n=14):
    rows = []
    for i in range(n):
        a = i*2*pi/n
        side = V((cos(a),0,stretch*sin(a)))
        rows.append([V(p)+side*(r+w*cos(j*pi/3))+D*(w*sin(j*pi/3)) for j in range(6)])
    rail(label,mat,rows,False,True)


def stamp(label,mat,x,d,z,r,h,n=10):
    stroke(label,mat,[(x,d-h*.55,z,r*.88),(x,d,z,r),(x,d+h*.55,z,r*.79)],n)


def plate(label,mat,contour,peak,depth=6):
    n = len(contour)
    pts = [V(p) for p in contour]
    fs = [range(n,2*n)]
    for i in range(n):
        k = (i+1)%n
        fs.extend([(i,k,2*n),(i,k,k+n,i+n)])
    solid(label,mat,pts+[p-depth*D for p in pts]+[peak],fs)


def gleam(x,d,z,r):
    plate("Specular star",spark,[(x+r*cos(i*pi/4)*(.28 if i%2 else .78),d,
          z+r*sin(i*pi/4)*(.28 if i%2 else 1.18)) for i in range(8)],(x,d+1.6,z),1.7)


def gem(x,d,z,r):
    stamp("Gold bezel",brass,x,d,z,r,10,8)
    plate("Cut malachite",jade,[(x+r*.68*cos(i*pi/3),d+6,z+r*.78*sin(i*pi/3))
          for i in range(6)],(x-1,d+12,z+3))
    oval("Catchlight",spark,(x-r*.23,d+11,z+r*.23),(r*.13,1.8,r*.09),6,3)


def legs():
    for s in (-1,1):
        group("LegL" if s<0 else "LegR","Split boots and balloon breeches")
        def boot(label,m,rows,n=10,ex=.85):
            shape(label,m,[(z,x*s,d,rx,rd) for z,x,d,rx,rd in rows],n,ex)
        boot("Welted soles",ink,[(0,177,44,99,151),(29,177,46,103,156),(42,177,46,101,154)])
        boot("Chestnut vamp",hair,[(32,177,46,101,154),(78,178,51,103,153),
            (99,175,46,96,144),(135,169,4,92,105),(185,167,-9,86,95)])
        boot("Burnished toe",toast,[(39,185,136,101,69),(80,185,137,98,69),(104,182,131,84,56)])
        boot("Boot shaft",hair,[(124,169,-7,85,95),(188,166,-6,96,104),
             (208,165,-6,88,92),(320,158,-6,114,115),(375,157,-9,101,115)])
        boot("Folded hide",toast,[(302,158,-6,114,122),(355,158,-7,126,125),(387,155,-8,118,122)])
        boot("Spur strap",ink,[(265,160,-3,111,114),(295,158,-4,116,120)])
        stamp("Spur boss",brass,177*s,111,279,18,10,8)
        boot("Breeches",night,[(346,154,-8,103,106),(398,149,-6,122,127),
             (450,145,-2,116,129),(482,143,-6,131,149),(597,140,5,155,180),
             (719,131,4,158,190),(799,122,1,128,149)],14)


def jacket():
    group("Body","Peacock brocade and leather girdle")
    # The rounded belly is widest above the belted hem. Construct the lapels
    # and braid from the same measured sections so they hug the fabric.
    rows = [(567,0,-8,291,211),(601,0,-6,323,243),(678,0,9,327,253),
            (723,0,16,344,267),(796,0,34,370,283),(873,0,44,390,293),
            (965,0,39,382,288),(1058,0,28,358,265),(1146,0,14,326,233),
            (1204,0,9,300,191),(1247,0,5,258,158),(1284,0,3,148,112)]
    shape("Round-cut doublet",petrol,rows,28,.92)
    shape("Split skirt facing",azure,[(569,0,-8,299,221),(616,0,-4,331,253)],28,.92)
    shape("Gold hem",brass,[(583,0,-7,317,239),(594,0,-7,325,245)],28,.92)
    shape("Wine sash",wine,[(639,0,4,336,258),(678,0,7,343,264),(786,0,32,376,288)],28,.92)
    shape("Sash top fold",silk,[(757,0,33,372,285),(785,0,31,378,291),
           (807,0,35,373,287)],28,.92)
    shape("Leather belt",hair,[(664,0,6,349,273),(695,0,10,359,282),(751,0,25,376,292)],28,.92)
    for s in (-1,1):
        for j in range(3):
            x,d,z = radial(s*(.31+j*.235),(711,0,16,369,286),.92)
            stamp("Brass eyelet",brass,x,d,711,9,10,8)
        # Bright teal roll-collar, mulberry red lining and fine metal edging.
        outside = [(100,329,964),(160,279,1058),(214,194,1148),
                   (225,156,1196),(168,142,1255),(122,92,1293)]
        inside = [(29,337,964),(73,303,1058),(113,247,1148),
                  (125,203,1196),(109,172,1255),(96,109,1293)]
        rail("Folded silk lapel",azure,[[(s*a,b,c),(s*x,d,z),(s*x,d-26,z-6),
            (s*a,b-33,c-6)] for (a,b,c),(x,d,z) in zip(outside,inside)])
        stroke("Lapel cord",brass,mirror(s,[(x,d+1,z,5) for x,d,z in inside]),6)
        stroke("Doublet seam",azure,[(*radial(s*.40,r,.92),7) for r in rows[4:9]],6)
    for j in range(3):
        stamp("Gilt frogs",brass,0,337-(j-1)**2*7,845+j*49,13,10,8)
    stamp("Octagonal buckle",brass,0,306,706,68,28,8)
    stamp("Leather inlay",hair,0,320,706,50,11,8)
    gem(0,327,706,34)
    # Coin purse with a fluted gathered neck, loops, laces and embossed seal.
    shape("Coin purse",toast,[(468,247,217,27,26),(482,246,217,68,64),(539,243,218,105,87),
          (614,239,222,96,76),(666,241,220,40,45),(704,248,228,74,73)],12,.82)
    shape("Purse cord",brass,[(651,241,220,59,58),(667,241,220,54,53)],12)
    stroke("Purse hook",hair,[(234,202,747,17),(239,245,728,17),(245,242,666,16)],9)
    for s in (-1,1):
        stroke("Purse drawstring",hair,[(241,276,661,6),(241+s*31,300,627,5),
              (249+s*42,307,578+s*15,5)],6)
        stamp("Lace tip",brass,249+s*42,307,578+s*15,9,13,7)
    stamp("Purse seal",wine,241,304,559,33,15)
    gem(241,312,559,20)
    group("Body","Silk cravat and money-changer's chain")
    shape("Neck",skin,[(1191,0,29,127,135),(1343,0,45,126,117)],14)
    shape("Standing collar",flax,[(1209,0,27,153,169),(1250,0,19,153,149),
           (1293,0,13,164,140)],20)
    shape("Neck wrap",wine,[(1204,0,26,160,177),(1259,0,20,163,163)],20)
    for s in (-1,1):
        # Pleated shirt sides peek out beneath the scarf.
        plate("Shirt",flax,mirror(s,[(0,321,1029),(111,236,1155),(104,189,1241),(0,208,1238)]),
              (54*s,287,1130),28)
        plate("Scarf",silk,mirror(s,[(6,326,1044),(83,255,1144),(57,219,1203),
              (0,241,1191)]),(43*s,299,1109),17)
    oval("Silk knot",wine,(0,231,1199),(64,47,45),11,5,soft=False)
    # Small scale motif on the hallmark medallion and the held coin.
    chain = [(0,340,1018),(68,324,1038),(126,295,1074),
             (181,245,1117),(205,199,1160),(214,173,1207),(192,129,1245),(164,70,1263)]
    for s in (-1,1):
        stroke("Woven chain",brass,mirror(s,[(*p,7) for p in chain]),6)
        for i,(a,b) in enumerate(zip(chain,chain[1:])):
            for f in ((.25,.75) if i<5 else (.45,)):
                x,d,z = V(a).lerp(V(b),f)
                oval("Chased bead",brass,(x*s,d+1,z),(11,10,10),6,3,soft=False)
    rim("Pendant bail",brass,(0,344,1014),18,6,1.08,10)
    stamp("Merchant seal",brass,0,349,970,59,21,12)
    stamp("Enamel field",wine,0,358,970,47,9,12)
    gem(0,364,970,32)


def sleeves():
    for s in (-1,1):
        group("ArmL" if s<0 else "ArmR","Puffed linen sleeve and rolled cuff")
        # Rolled fabric around the elbow; left arm is bent up to display the coin.
        def pipe(name,m,path,n=12):
            stroke(name,m,mirror(s,path),n)
        pipe("Linen",flax,[(251,7,1206,68),(300,15,1195,113),(342,18,1153,139),
              (376,33,1095,135),(388,57,1034,114),(398,101,976,99),
              (395,147,976,86)],14)
        pipe("Sleeve fold",flax,[(373,35,1096,116),(386,42,1068,136),
             (393,52,1052,128),(396,65,1028,110)])
        pipe("Armlet",azure,[(343,22,1150,141),(355,27,1123,142)])
        pipe("Armlet braid",brass,[(348,24,1140,143),(352,26,1131,143)])
        end = V((308,349,1228) if s<0 else (326,346,1123))
        a = V((392,133,961))
        towards = (end-a).normalized()
        def p(f,r):
            return (*a.lerp(end,f),r)
        pipe("Forearm",skin,[p(.15,74),p(.43,85),p(.78,62),p(1.04,53)])
        pipe("Turnback",flax,[p(-.16,100),p(-.03,114),p(.17,107),
             p(.21,117),p(.31,109),p(.34,88)])
        pipe("Piping",toast,[p(.11,109),p(.143,110)])
        pipe("Wrist guard",hair,[p(.66,78),p(.72,79),p(.97,64)])
        pipe("Brass cuff",brass,[p(.90,72),p(.955,70)])
        pipe("Stitched edge",toast,[p(.67,81),p(.71,82)])
        pos = a.lerp(end,.81)+towards.cross(X)*67
        gem(pos.x*s,pos.y,pos.z,19)


def hands():
    group("CoinWrist","Four curled fingers and the tossing thumb")
    oval("Left palm",skin,(-298,356,1248),(62,47,69),11,6,(0,.2,0))
    for i in range(3):
        x,z = -337+21*i,1254+i*8
        stroke("Curled finger",skin,[(x,348,z,16),(x-3,367,z+31,17),
             (x+2,394,z+40,16),(x+8,406,z+29,15),(x+10,399,z+9,11)],8,True)
    stroke("Index",skin,[(-277,349,1266,18),(-272,361,1317,19),(-284,375,1350,17),
           (-270,393,1367,16),(-261,403,1367,11)],9,True)
    stroke("Thumb",skin,[(-263,368,1242,26),(-240,397,1259,23),
           (-247,412,1294,20),(-257,416,1312,17),(-263,413,1320,10)],9,True)
    oval("Thumbnail",flax,(-252,431,1304),(10,3,12),7,4,(0,-.3,0))
    group("Coin","Milled gold with the money-changer’s balance")
    stamp("Coin blank",brass,-253,400,1345,45,14,18)
    rim("Milled edge",brass,(-253,409,1345),39,3,1,16)
    stamp("Coin field",toast,-253,408,1345,33,4,12)
    # The stylised balance mark: central pillar, beam and two pans.
    for path in [[(-253,1329),(-253,1366)],[(-274,1353),(-232,1353)],
                 [(-268,1329),(-238,1329)]]:
        stroke("Balance",brass,[(x,412,z,2.7) for x,z in path],6)
    for x in (-269,-237):
        plate("Scale pan",brass,[(x-10,412,1343),(x+10,412,1343),(x,413,1336)],
              (x,414,1341),3)
        stroke("Thread",brass,[(x,412,1342,1.8),(x,412,1356,1.8)],5)
    gleam(-229,416,1374,9)
    group("ArmR","Welcoming palm and merchant's signet")
    # Welcoming open hand with staggered finger lengths and a ring.
    oval("Right palm",skin,(307,366,1129),(62,58,35),10,5,(.12,.12,.3))
    for i in range(4):
        x = 267+i*24
        y = (460,464,457,441)[i]
        z = 1133-4*i
        stroke("Finger",skin,[(x,374,z,14),(x-9,400,z+2,15),
              (x-17,(399+y)/2,z+10,14),(x-30,y-5,z+25,12),(x-34,y,z+32,7)],8,True)
    stroke("Signet",brass,[(309,393,1128,17),(304,406,1131,17)],9)
    stroke("Thumb",skin,[(280,346,1134,22),(245,359,1148,20),(229,366,1170,17),
          (222,383,1186,15),(220,393,1188,9)],9,True)



def face():
    group("Head","Rosy cheeks and laugh lines")
    shape("Face",skin,[(1238,0,65,75,109),(1262,0,68,125,145),(1304,0,66,163,170),
          (1356,0,59,181,185),(1402,0,51,189,188),(1448,0,48,180,179),
          (1496,0,43,177,180),(1558,0,42,168,170),(1592,0,38,145,147),
          (1615,0,38,82,93)],24,1.,True)
    oval("Double chin",skin,(0,165,1287),(107,76,48),16,5)
    stroke("Dimple",rose,[(-33,241,1293,1),(0,244,1289,4),(34,241,1294,1)],6)
    for s in (-1,1):
        def draw(name,m,path,n=6):
            stroke(name,m,mirror(s,path),n,True,D)
        oval("Round ears",skin,(177*s,49,1417),(41,36,61),10,6,(.05,.25*s,0))
        oval("Concha",rose,(191*s,75,1421),(22,13,38),9,5,(0,.20*s,.1*s))
        oval("Ear lobes",skin,(185*s,58,1377),(24,29,30),8,5)
        stamp("Ear stud",brass,186*s,84,1371,10,12)
        if s>0:
            rim("Hoop",brass,(194,72,1341),29,6,1.14,14)
            gem(194,78,1309,10)
        oval("Blushing cheeks",skin,(113*s,174,1398),(61,43,53),12,6,(0,0,-.45*s))
        oval("Warm cheeks",rose,(127*s,206,1414),(32,7,16),10,4,(0,.15*s,-.64*s))
        draw("Smile line",warm,[(94,215,1360,1),(104,218,1376,3),(117,213,1381,1)])
        draw("Laughter",warm,[(103,196,1460,1.2),(118,188,1461,2.4),(128,175,1466,1)])
    # Soft bridge, wings and a large ruddy nose.
    shape("Nose bridge",skin,[(1412,0,243,31,28),(1432,0,235,29,32),
          (1471,0,217,20,24),(1514,0,207,19,16)],12,1.,True)
    oval("Nose tip",rose,(0,254,1424),(43,42,31),14,6)
    oval("Highlight",skin,(-7,286,1438),(16,7,8),8,4,(.44,0,.05))
    for s in (-1,1):
        oval("Nostril",rose,(s*31,248,1411),(23,26,16),10,4)
        oval("Ala",warm,(s*29,263,1404),(11,12,7),8,4)
    group("HeadEyesOpen","Open eyes (default)")
    for s in (-1,1):
        # Draw the upper lid over the iris with a curved, convex almond section.
        def eye(name,m,dx,dd,dz,height,thick):
            edge = [(-42,1),(-35,10),(-19,18),(-1,20),(20,17),(35,9),
                    (41,2),(32,-5),(16,-11),(-2,-13),(-22,-11),(-36,-6)]
            ctr = V((s*73,211+dd,1469+dz))
            slices = []
            for f,b in ((.94,-14),(1.,0),(.76,thick*.68),(.44,thick)):
                slices.append([ctr+V((s*x*f*dx,b-x*f*.405,y*f*height)) for x,y in edge])
            rail(name,m,slices,True)
        eye("Lid",ink,1.03,0,1,1.20,9)
        eye("Eye",spark,.965,1.8,-1,.95,12)
        oval("Iris",hair,(68*s,225,1470),(15,6,15),10,5,(0,0,-.32*s))
        oval("Pupil",ink,(67*s,230,1471),(9,4,11),10,4,(0,0,-.32*s))
        oval("Eye sparkle",spark,(67*s-4,235,1477),(4,2.5,4),7,4)
    group("Head","Amber eyes and arched brows")
    for s in (-1,1):
        def draw(name,m,path,n=6):
            stroke(name,m,mirror(s,path),n,True,D)
        lift = 5 if s<0 else -1
        draw("Eyebrow",hair,[(25,221,1500+lift,6,7),(39,224,1509+lift,14,10),
             (69,213,1516+lift,14,11),(91,200,1517+lift,12,10),(114,178,1508,8,7),
             (133,153,1498,1,2)],8)
        draw("Crow's foot",rose,[(32,221,1448,1),(60,218,1440,3),(88,207,1443,1)])
        draw("Brow streak",toast,[(55,225,1519+lift,1),(76,216,1523+lift,3),
             (96,202,1519+lift,1)])


    group("HeadEyesLaugh","Laughing lids; use instead of HeadEyesOpen")
    # Build curved eyelids against the actual face surface. The inner corners
    # taper into the cheeks; the crescent is skin and a thin warm crease.
    bpy.context.view_layer.update()
    surface = bpy.data.objects['Face']
    inv = surface.matrix_world.inverted()
    def lay(s,path):
        points = []
        for x,z,off,half_height,half_depth in path:
            x,z = s*x, z+(1.4 if s<0 else 0)
            origin = inv @ coord((x,400,z))
            hit,loc,_,_ = surface.ray_cast(origin,(0,1,0),distance=.44)
            assert hit,(x,z)
            d = -(surface.matrix_world@loc).y*1000
            points.append((x,d+off,z,half_height,half_depth))
        return points
    for s in (-1,1):
        stroke("Lifted lower lid",skin,lay(s,[(33,1460,1,2.0,2),
            (44,1462,4,6,4),(57,1466,6,10,6),(72,1469,8,11,7),
            (89,1468,7,10,6),(103,1463,5,7,4),(116,1457,0,2,2)]),
            10,True,D)
        stroke("Warm lid seam",warm,lay(s,[(33,1463,1,1.1,1),
            (43,1469,8,2.6,2.4),(56,1475,13,3.4,2.8),(71,1478,15,3.6,2.8),
            (87,1477,14,3.2,2.8),(102,1472,11,2.4,2.1),(114,1465,6,1.55,1.8),
            (123,1462,1,.85,1.2)]),9,True,D)
        stroke("Outer eye fold",rose,lay(s,[(92,1458,6,1.2,1),
            (105,1457,6,2.0,1.4),(116,1454,3,1.6,1.2),(125,1451,0,1,1)]),
            7,True,D)


def smile():
    group("Head","The gilt grin")
    # Loft the mouth and each individual crown over the same parabolic arc.
    def curve(x):
        return 244-.00345*x*x
    def upper(x):
        return 1367+.00148*x*x
    def lower(x):
        return 1322+.0048*x*x
    def grin(m,label,off,margin):
        rows = []
        for j in range(-8,9):
            x = 11.5*j
            near = curve(x)+off
            high, low = upper(x)+margin,lower(x)-margin
            rows.append([(x,near-16,high),(x,near,high),(x,near,low),(x,near-16,low)])
        rail(label,m,rows)
    grin(warm,"Lip",3,5)
    grin(ink,"Smile",6,0)
    # Six bright upper teeth with chamfered rims and a gilt central pair.
    for s in (-1,1):
        for j,(u,v) in enumerate([(1,23),(24,47),(48,68),(69,85)]):
            mat = teeth if j<3 else spark
            rings = []
            for t,margin,off in [(0,2,6),(.10,0,10),(.60,0,11),(.95,0,10),(1,2,7)]:
                row = []
                for f,g in ((0,-6),(.02,0),(.19,1.3),(.79,1.3),(.98,0),(1,-6),(1,-14),(0,-14)):
                    x = (u+margin+(v-u-2*margin)*f)*s
                    a = upper(x)-1
                    b = lower(x)+9-(abs(x)/85)*6
                    row.append((x,curve(x)+off+g,b+(a-b)*t))
                rings.append(row)
            rail("Gilt crown" if j<3 else "Molar",mat,rings)
    gleam(-36,253,1356,7)
    for s in (-1,1):
        stroke("Lower lip",rose,mirror(s,[(0,250,1319,6),(21,248,1321,6),
              (46,242,1328,4),(69,232,1341,1)]),8,True)
    group("Head","Waxed whiskers and temple curls")
    shape("Hair",hair,[(1290,0,-29,123,69),(1355,0,-17,166,119),
          (1454,0,-6,186,147),(1523,0,3,181,157),(1571,0,20,169,152)],18)
    for s in (-1,1):
        def draw(name,m,path,n=8):
            stroke(name,m,mirror(s,path),n,True,D)
        draw("Handlebar",hair,[(1,253,1387,6,8),(22,253,1384,15,14),(51,248,1387,17,16),
              (86,235,1391,14,16),(115,225,1397,10,12),(139,209,1407,8,10),
              (147,201,1421,7,8),(140,207,1429,4,5),(131,214,1426,1,2)],10)
        draw("Chestnut sheen",toast,[(20,268,1381,1),(43,265,1381,3),(77,254,1386,3),
              (110,238,1395,1)])
        draw("Temple lock",hair,[(105,121,1540,22,40),(150,113,1538,38,43),
              (161,116,1494,31,40),(164,111,1453,20,28),(165,108,1417,10,23),
              (173,113,1407,3,4)],10)
        draw("Sideburn curl",toast,[(150,154,1531,1),(157,154,1511,6),
            (164,149,1487,5),(163,135,1469,1)])
        for j in range(3):
            oval("Hair wave",hair,(s*(150-j*27),-44-j*29,1368-j*10),
                 (44,42,53),9,5,(0,s*.29,0),False)


def cap():
    group("Head","Wine damask cap with tassel")
    # Fluted crown, crumpled and gathered to one side.
    ringrows = [(1563,0,40,175,177,1),(1589,2,40,196,193,4),
                (1617,20,33,220,200,10),(1664,34,22,208,188,10),
                (1701,61,6,157,143,8),(1716,78,0,96,88,5),(1720,87,0,26,25,1)]
    loops = []
    for j,(z,x,d,rx,rd,a) in enumerate(ringrows):
        row = []
        for i in range(36):
            t = 2*pi*i/36
            fold = a*sin(t*12+.51*j)
            row.append((x+(rx+fold)*sin(t),d+(rd+fold)*cos(t),z-9*sin(t+1)-4*sin(3*t)))
        loops.append(row)
    rail("Soft cap",silk,loops)
    def band(label,mat,rows):
        rail(label,mat,[[(rx*sin(t),41+rd*cos(t),z+15*cos(t)-12*sin(t))
            for t in [2*pi*j/24 for j in range(24)]] for z,rx,rd in rows])
    band("Velvet",wine,[(1529,181,182),(1543,195,194),(1579,201,203),(1593,197,193)])
    band("Lower braid",brass,[(1530,185,186),(1538,194,192)])
    band("Upper braid",brass,[(1573,203,203),(1583,205,205)])
    for j in range(-5,6):
        if j in (-2,-1): continue
        t = .255*j
        x,d,z = (200*sin(t),41+199*cos(t),1556+15*cos(t)-12*sin(t))
        oval("Band stud",brass,(x,d,z),(6,7,8),6,3,soft=False)
    stamp("Hat pin",brass,-77,230,1580,41,25,8)
    stamp("Pin centre",petrol,-77,246,1580,32,11,8)
    gem(-77,253,1580,24)
    stroke("Braided cord",brass,[(76,0,1723,8),(157,31,1715,8),(220,73,1681,8),
           (264,79,1636,8),(268,77,1586,8)],8)
    oval("Button",wine,(75,0,1723),(29,29,12),10,4,soft=False)
    oval("Gilt tassel cap",brass,(268,77,1583),(19,17,20),10,5,soft=False)
    shape("Tassel",wine,[(1452,260,102,41,35),(1468,260,104,39,32),
          (1518,266,92,29,24),(1566,268,80,13,14)],12)
    for i in range(6):
        a = i*pi/3
        stroke("Silk twist",silk,[(268+10*sin(a),80+12*cos(a),1577,4),
           (266+26*sin(a),92+23*cos(a),1518,5),(260+40*sin(a),102+35*cos(a),1454,6)],6)
    shape("Tassel tie",brass,[(1546,267,83,23,22),(1567,268,80,18,18)],10)


def studio():
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 8
    scene.cycles.max_bounces = 3
    scene.cycles.use_denoising = True
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'
    scene.render.resolution_x, scene.render.resolution_y = 960,1200
    scene.render.resolution_percentage = 100
    scene.world = bpy.data.worlds.new('Sky')
    scene.world.color = (.32,.38,.49)
    bpy.ops.mesh.primitive_plane_add(size=300, location=(0,0,-.0005))
    ground = bpy.context.object
    ground.name = "Studio floor"
    ground.data.materials.append(night)
    target = V((0,-.058,.881))
    bpy.ops.object.camera_add(location=(-.96,-5.4,1.9))
    cam = scene.camera = bpy.context.object
    cam.rotation_euler = (target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 2.07
    for p,energy,color,d in [((-2,-3.1,3.9),220,(1,.83,.63),2.9),
            ((1.8,1.5,3.3),310,(.74,.9,1),1.65),
            ((2.3,-3,1.9),145,(1,.9,.79),2.2),((-1.4,.93,1.7),120,(1,.59,.23),1.1)]:
        bpy.ops.object.light_add(type="AREA",location=p)
        o = bpy.context.object
        o.rotation_euler = (target-o.location).to_track_quat('-Z','Y').to_euler()
        o.data.energy, o.data.color, o.data.size = energy,color,d
    bpy.ops.object.select_all(action="DESELECT")
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                v = area.spaces.active
                v.region_3d.view_distance = 2.75
                v.region_3d.view_location = target
                v.region_3d.view_rotation = V((.16,1,-.13)).to_track_quat('-Z','Y')
                v.shading.color_type = 'MATERIAL'
                v.shading.show_cavity = True
                v.overlay.show_overlays = False


def batch(node):
    pts,fs,materials,tags = [], [], [], []
    pivot = coord(PIVOT[node])
    for o in parts[node]:
        start = len(pts)
        material = o.data.materials[0]
        if material not in materials:
            materials.append(material)
        pts.extend(o.matrix_world @ v.co - pivot for v in o.data.vertices)
        for f in o.data.polygons:
            fs.append(tuple(start+i for i in f.vertices))
            tags.append((materials.index(material),f.use_smooth))
    data = bpy.data.meshes.new(node)
    data.from_pydata(pts,[],fs)
    for m in materials:
        data.materials.append(m)
    for f,(slot,smooth) in zip(data.polygons,tags):
        f.material_index = slot
        f.use_smooth = smooth
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()
    o = bpy.data.objects.new(node,data)
    o.location = pivot
    scene.collection.objects.link(o)
    return o


def bounds(objs):
    pts = [o.matrix_world@v.co for o in objs for v in o.data.vertices]
    return tuple(tuple(round(op(p[k] for p in pts),6) for k in range(3)) for op in (min,max))


def expression_preview(objs):
    # A side by side crop from the reimported FBX, not assembly geometry.
    for o in objs:
        clone = o.copy()
        scene.collection.objects.link(clone)
        # Parent links are resolved after all clones are created.
        clone.name = "Laugh_"+o.name
    for o in objs:
        clone = bpy.data.objects["Laugh_"+o.name]
        if o.parent is None:
            clone.location.x += .55
            o.location.x -= .55
        else:
            clone.parent = bpy.data.objects["Laugh_"+o.parent.name]
    bpy.data.objects["Laugh_HeadEyesOpen"].hide_render = True
    bpy.data.objects["Laugh_HeadEyesLaugh"].hide_render = False
    scene.render.resolution_x, scene.render.resolution_y = 1200,488
    cam = scene.camera
    cam.location = (0,-5.35,1.505)
    cam.rotation_euler = (V((0,-.065,1.478))-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale = 1.73
    scene.render.filepath = str(HERE/"HallMerchantExpressions.png")
    bpy.ops.render.render(write_still=True)


def export(tmp):
    legs(); jacket(); sleeves(); hands(); face(); smile(); cap()
    studio()
    bpy.context.view_layer.update()
    for o in parts["HeadEyesLaugh"]:
        o.hide_set(True)
        o.hide_render = True
    print("EDITABLE",[(k,len(v)) for k,v in parts.items()],flush=True)
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/(NAME+".blend")),compress=True,copy=True)
    out = [batch(node) for node in PIVOT]
    for o in out:
        if o.name in EYES:
            o.parent = bpy.data.objects["Head"]
            o.location = (0,0,0)
    for o in out: o.select_set(True)
    bpy.context.view_layer.objects.active = out[0]
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(tmp/(NAME+".fbx")),check_existing=False,
        use_selection=True,object_types={'MESH'},global_scale=1.0,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
        use_space_transform=True,bake_space_transform=True,add_leaf_bones=False,
        mesh_smooth_type='OFF',use_triangles=True,bake_anim=False)
    expected = bounds(out)
    for o in out:
        bpy.data.objects.remove(o,do_unlink=True)
    for part in parts.values():
        for o in part: bpy.data.objects.remove(o,do_unlink=True)
    bpy.ops.import_scene.fbx(filepath=str(tmp/(NAME+".fbx")),use_anim=False,
            use_image_search=False,mtl_name_collision_mode="REFERENCE_EXISTING")
    objs = list(bpy.context.selected_objects)
    bpy.context.view_layer.update()
    actual = bounds(objs)
    print("ROUND TRIP",actual,flush=True)
    assert all(abs(x-y)<.00005 for a,b in zip(expected,actual) for x,y in zip(a,b))
    assert abs(actual[0][2])<.00002 and 1.65<actual[1][2]<1.75
    assert set(o.name for o in objs)==set(PIVOT)
    assert any(m.name.startswith("Hall_GoldTeeth_") for m in bpy.data.objects['Head'].data.materials)
    for o in objs:
        assert o.type=='MESH' and (o.matrix_world.translation-coord(PIVOT[o.name])).length<.0001
        if o.name in EYES:
            assert o.parent and o.parent.name=="Head",o.name
            assert o.location.length<.0001
        assert all(len(f.vertices)==3 for f in o.data.polygons)
        pts = [o.matrix_world@v.co for v in o.data.vertices]
        print(o.name,bounds([o]),"triangles",len(o.data.polygons),"slots",len(o.data.materials),
              "front at z <= 1.06:",max([-p.y for p in pts if p.z<1.06],default=0),flush=True)
    neutral = [o for o in objs if o.name != "HeadEyesLaugh"]
    laugh = [o for o in objs if o.name != "HeadEyesOpen"]
    assert bounds(neutral)==bounds(laugh)==actual
    assert bounds([o for o in neutral if o.name in {"Head",*EYES}])==bounds([o for o in laugh if o.name in {"Head",*EYES}])
    # Confirm the smile is seen from the normal customer approach, not clipped
    # through the cheek or hidden by the moustache in the actual imported mesh.
    head = bpy.data.objects['Head']
    for dx in (-.46,0,.46):
        visible = 0
        inv = head.matrix_world.inverted()
        a = inv@V((dx,-1.28,1.60))
        for x in (-56,-35,-11,11,35,56):
            b = inv@coord((x,255-.00345*x*x,1348+.002*x*x))
            hit,_,_,index = head.ray_cast(a,(b-a).normalized())
            if hit and head.data.materials[head.data.polygons[index].material_index]==teeth:
                visible += 1
        print("Gold teeth visible at approach x",dx,visible,"/6",flush=True)
        assert visible>=4
    DEST.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(tmp/(NAME+".blend"),HERE/(NAME+".blend"))
    shutil.copyfile(tmp/(NAME+".fbx"),DEST/(NAME+".fbx"))
    if '--preview' in sys.argv:
        bpy.data.objects["HeadEyesLaugh"].hide_render = True
        scene.render.filepath = str(HERE/(NAME+".png"))
        bpy.ops.render.render(write_still=True)
        expression_preview(objs)
    print("READY",NAME,flush=True)


with tempfile.TemporaryDirectory(prefix="HallMerchant-") as tmpdir:
    export(Path(tmpdir))
