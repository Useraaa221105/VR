"""The tide pitcher. Run Blender in background/factory startup. No external inputs.
Exports two objects. Blender -Y is the spout direction (Unity +Z). Use -- --quick
to skip the studio render. The editable source keeps pottery and water separate.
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
ROOT = SOURCE.parents[2]
FBX = ROOT / 'Assets/Game/Tavern/Art/Kitchen/WaterPitcher/Resources/PodzKitchenArt'
assert (ROOT / 'ProjectSettings/ProjectVersion.txt').exists()
FBX.mkdir(exist_ok=True, parents=True)
args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = 'The Tide • water pitcher'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.unit_settings.length_unit = 'METERS'
palette = {
    'Jade':'267379', 'NightSea':'164A55', 'Lining':'70ACA4',
    'Slip':'F3D9A2', 'Copper':'A95E32', 'Gold':'D9A24F',
    'DarkLeather':'64371F', 'Clay':'BB7447',
    'Spring':'388BC3', 'Ripple':'5ACDE1', 'Glint':'D4F8FF'
}
J,N,P,S,C,G,D,T,B,R,W=palette
mats={}
pose=scene.collection
parts=[]
lift=0.

def lin(h):
    c = int(h,16)/255
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
for key,h in palette.items():
    mat=bpy.data.materials.new('Tide_'+key+'_'+h)
    rgba=tuple(lin(h[i:i+2]) for i in (0,2,4))+(1.0,)
    metallic=.64 if key in (C,G) else 0.
    rough=.29 if metallic else .17 if key in (B,R,W) else .64 if key in (T,D) else .33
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


NSEG=48
DTH=2*pi/NSEG
def circle(z,r,n=NSEG):
    return [(r*sin(i*2*pi/n),-r*cos(i*2*pi/n),z) for i in range(n)]

def annulus(name,key,loops):
    n=len(loops[0])
    faces=[]
    for i in range(len(loops)):
        a=i*n
        b=((i+1)%len(loops))*n
        for j in range(n):
            k=(j+1)%n
            faces.append((a+j,a+k,b+k,b+j))
    solid(name,key,[v for loop in loops for v in loop],faces)

def band(name,key,*profile):
    annulus(name,key,[circle(z,r) for z,r in profile])

# Continuous wheel-thrown wall, folded rim and hollow interior. The spout
# flows out of the upper courses, rather than intersecting a solid neck.
outer=[(.000,.063),(.004,.068),(.013,.069),(.019,.066),(.025,.068),
       (.034,.078),(.051,.092),(.071,.103),(.091,.110),(.109,.113),
       (.143,.114),(.168,.113),(.196,.110),(.210,.106),(.229,.099),
       (.247,.088),(.264,.082),(.277,.080),(.288,.080),(.298,.082)]
def surface(z):
    for (z0,r0),(z1,r1) in zip(outer,outer[1:]):
        if z<=z1:
            return r0+(r1-r0)*(z-z0)/(z1-z0)
    return outer[-1][1]

def flare(z,r,extension,amount):
    points=[]
    for i in range(NSEG):
        a=i*DTH
        fan=max(0,cos(a))**18
        shoulder=[0,.004,.009,.011,.006,-.001,-.006][min(6,i,NSEG-i)]
        points.append((r*sin(a)*(1-.12*fan), -r*cos(a)-extension*fan, z+amount*shoulder))
    return points

group('01 • Wheel-thrown body')
lo=[circle(z,r) for z,r in outer]
lo.extend([flare(.307,.084,.012,.10),flare(.318,.086,.029,.34),
           flare(.328,.090,.050,.68),flare(.335,.094,.064,.94),
           flare(.339,.094,.066,1),flare(.339,.087,.064,1),
           flare(.333,.084,.059,.90),flare(.324,.080,.042,.56),
           flare(.314,.076,.024,.28),flare(.304,.074,.008,.10)])
lo.extend(circle(z,r) for z,r in [(.291,.072),(.285,.07195),(.272,.072),
    (.255,.076),(.233,.085),(.201,.097),(.161,.103),(.125,.103),
    (.093,.099),(.061,.085),(.037,.066),(.030,.057)])
rings('Thrown earthenware',J,lo)
shell=parts[-1][0]
for key in [P,N,T,G,C]:
    shell.data.materials.append(mats[key])
def section_color(i):
    if i<=3: return 3
    if i<=7: return 2
    if i==18: return 5
    if i==22: return 5
    if i in [23,24]: return 4
    if i>=25: return 1
    return 0
for p in shell.data.polygons:
    p.material_index=section_color(min(p.vertices)//NSEG)

group('02 • Brass foot and shoulder bands')
band('Copper foot',C,(.006,.067),(.006,.071),(.015,.071),(.017,.068))
band('Foot rim',G,(.008,.0705),(.009,.0716),(.012,.0716),(.013,.0705))
band('Unglazed foot',T,(.022,.064),(.022,.069),(.027,.073),(.030,.074),(.030,.073))
band('Heel line',G,(.047,.088),(.048,.091),(.052,.094),(.053,.092))
band('Lower braid',C,(.084,.106),(.084,.110),(.089,.112),(.094,.113),(.095,.109))
band('Lower gilt',G,(.088,.110),(.088,.1125),(.091,.1131),(.091,.111))
band('Shoulder frame',C,(.202,.106),(.202,.110),(.212,.1075),(.214,.103))
band('Shoulder edge',G,(.204,.108),(.205,.110),(.208,.109),(.208,.106))
band('Neck ring',N,(.261,.081),(.260,.0855),(.265,.0855),(.273,.083),(.276,.080))
band('Neck cord',G,(.265,.083),(.265,.086),(.269,.085),(.270,.081))
band('Rim bead',G,(.288,.079),(.288,.082),(.292,.083),(.292,.080))

def polar(a,z,depth):
    # Follow the faces of the polygonal clay wall even between lathe vertices.
    r=surface(z)*cos(DTH*.5)/cos((a%DTH)-DTH*.5)+depth
    return (r*sin(a),-r*cos(a),z)

def drawing(name,key,a,points,center,base=.0004,top=.00145):
    n=len(points)
    verts=[polar(a+u/.112,z,d) for d in (top,base) for u,z in points]
    verts.extend([polar(a+center[0]/.112,center[1],d) for d in (top+.00018,base)])
    faces=[]
    for i in range(n):
        j=(i+1)%n
        faces.extend([(i,j,2*n),(n+i,n+j,2*n+1),(i,i+n,j+n,j)])
    solid(name,key,verts,faces)

def sea_line(name,key,base,amplitude,freq,width,offset):
    loops=[]
    for extra_z,d in [(-width/2,-.00045),(-width/2,.00085),
                      (width/2,.00085),(width/2,-.00045)]:
        loops.append([polar(a,base+amplitude*sin(freq*a+offset)+extra_z,d)
                    for a in (i*DTH for i in range(NSEG))])
    annulus(name,key,loops)

group('03 • Slip decoration and falling drops')
sea_line('Low tide',S,.104,.0035,8,.004,0)
sea_line('High tide',S,.192,.0035,8,.004,pi)
sea_line('Fine line',P,.227,.0018,8,.0033,pi)
for j in range(4):
    a=j*pi*.5
    # A recurring teardrop and laurel leaves on all sides of the carafe.
    outline=[(0,.181),(.005,.173),(.013,.163),(.018,.153),(.018,.144),
             (.013,.135),(.007,.131),(0,.129),(-.007,.131),(-.013,.135),
             (-.018,.144),(-.018,.153),(-.013,.163),(-.005,.173)]
    drawing('Pearl slip',S,a,outline,(0,.149),-.0006,.0013)
    drawing('Enamel well',N,a,[(x*.72,.149+(z-.149)*.74) for x,z in outline],
             (0,.149),.00065,.0020)
    drawing('Crescent',P,a,[(-.004,.137),(-.010,.141),(-.011,.148),(-.009,.154),
        (-.007,.145),(-.004,.141)],(-.008,.146),.00155,.0027)
    for side in (-1,1):
        for k in range(3):
            start=.009+k*.021
            base=.119+k*.0115
            points=[(side*(start+u*.57),base+z*.91) for u,z in [(0,0),(.008,.011),(.022,.015),
                    (.032,.015),(.020,.003),(.010,-.001)]]
            drawing('Laurel leaf',G if k==1 else S,a,points,(side*(start+.008),base+.005),-.0004,.00145)
        drawing('Curled tip',P,a,[(side*x,z) for x,z in [(.030,.164),(.039,.172),
             (.058,.177),(.048,.168)]],(side*.043,.170),-.0003,.0011)
    a0=a+pi/4
    drawing('Star',S,a0,[(0,.169),(.004,.155),(.013,.151),(.004,.147),
        (0,.132),(-.004,.147),(-.013,.151),(-.004,.155)],(0,.151),-.0005,.0014)
    drawing('Star heart',G,a0,[(0,.159),(.005,.151),(0,.143),(-.005,.151)],
            (0,.151),.0007,.0021)

group('04 • Loop handle and wrapped grip')
pipe('Swept handle',N,[(0,.083,.279,.010,.019),(0,.096,.288,.014,.023),
    (0,.117,.297,.014,.020),(0,.139,.289,.014,.019),
    (0,.158,.264,.013,.019),(0,.166,.235,.013,.018),
    (0,.166,.191,.013,.018),(0,.166,.157,.013,.018),
    (0,.158,.128,.013,.018),(0,.142,.110,.013,.019),
    (0,.118,.101,.015,.020),(0,.108,.106,.013,.019)],12)
for z,y,r in [(.280,.084,.023),(.107,.111,.022)]:
    pipe('Copper root',C,[(0,y-.007,z,r),(0,y+.007,z,r),(0,y+.016,z,r*.77)],12)
    for s in [-1,1]:
        pipe('Rivet',G,[(s*.021,y+.003,z,.007),(s*.028,y+.003,z,.005)],8)
pipe('Leather grip',D,[(0,.166,.153,.0136,.019),(0,.166,.234,.0136,.019)],12)
for j in range(5):
    z=.154+j*.016
    rings('Wrapped oxhide',T if j in (0,4) else C,[[(.0195*cos(a),.166+.014*sin(a),
         z+.0035*cos(a)+h) for a in (2*pi*i/12 for i in range(12))] for h in (0,.011)])
for z in (.150,.236):
    pipe('Handle ferrule',G,[(0,.165,z-.004,.015,.020),(0,.165,z+.004,.015,.020)],12)

group('05 • Water • articulated at 285 mm')
water_start=len(parts)
rings('Blue water',B,[circle(.282,.070),circle(.283,.07185),
                     circle(.2852,.072),circle(.285,.065)])
band('Meniscus',R,(.2846,.066),(.2849,.0719),(.2863,.072),(.2858,.069),(.2852,.065))
for i,(a1,a2,r,t,key) in enumerate([(.13,.74,.048,.0009,W),
        (2.11,3.05,.057,.0011,R),(3.3,3.65,.054,.0007,W),
        (4.2,4.97,.064,.0007,W),(.83,1.18,.044,.0007,R)]):
    rows=[]
    for k in range(7):
        a=a1+(a2-a1)*k/6
        rows.append((r*sin(a),-r*cos(a),.28520,t*(.26+.74*sin(pi*k/6))))
    pipe('Reflected glint',key,rows,5)
WATER_PIVOT=Vector((0,0,.285))

def joined(name,items,pivot):
    vs=[];fs=[];ids=[]
    keys=list(palette)[:8] if name=="Pitcher" else [B,R,W]
    for ob,k in items:
        offset=len(vs)
        vs.extend(tuple(v.co+ob.location-pivot) for v in ob.data.vertices)
        fs.extend(tuple(offset+i for i in f.vertices) for f in ob.data.polygons)
        ids.extend(keys.index(ob.data.materials[p.material_index].name.split("_")[1]) for p in ob.data.polygons)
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
    assert min(face.calc_area() for face in bm.faces)>1e-13,name
    bm.to_mesh(data)
    bm.free()
    ob=bpy.data.objects.new(name,data)
    ob.location=pivot
    scene.collection.objects.link(ob)
    return ob


def studio(render=False):
    global scene
    scene=bpy.context.scene
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.148,.172,.215)
    target=Vector((0,.006,.179))
    eye=Vector((1.6,-.79,1.20))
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
                space.region_3d.view_location=target
                space.region_3d.view_distance=.60
                space.region_3d.view_rotation=(-eye).to_track_quat('-Z','Y')
                space.region_3d.view_perspective='ORTHO'
    if not render:
        return
    # All studio props are added only after reimporting the game asset.
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.0004))
    ground=bpy.context.object
    slate=bpy.data.materials.new('Slate')
    bsdf=slate.node_tree.nodes.get('Principled BSDF').inputs
    bsdf['Base Color'].default_value=(.073,.079,.090,1)
    bsdf['Roughness'].default_value=.89
    ground.data.materials.append(slate)
    cam=bpy.data.cameras.new('Teapot study')
    camera=bpy.data.objects.new('Studio',cam)
    scene.collection.objects.link(camera)
    scene.camera=camera
    camera.location=target+eye
    camera.rotation_euler=(-eye).to_track_quat('-Z','Y').to_euler()
    cam.type='ORTHO'
    cam.ortho_scale=.503
    scene.render.resolution_x=1024
    scene.render.resolution_y=1120
    scene.render.resolution_percentage=100
    scene.render.engine='CYCLES'
    scene.render.threads_mode='FIXED'
    scene.render.threads=4
    scene.cycles.samples=9
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    for position,power,size,color in [
        ((.58,-.82,1.20),28,.68,(1,.85,.68)),
        ((.9,.45,.65),11,.63,(.65,.80,1)),
        ((-.68,-.22,.84),20,.52,(1,.82,.59))]:
        source=bpy.data.lights.new('Studio','AREA')
        lamp=bpy.data.objects.new('Studio',source)
        scene.collection.objects.link(lamp)
        lamp.location=position
        lamp.rotation_euler=(target-lamp.location).to_track_quat('-Z','Y').to_euler()
        source.energy=power
        source.size=size
        source.color=color
    scene.render.filepath=str(SOURCE/'WaterPitcher.png')
    bpy.ops.render.render(write_still=True)

def verify(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(path),use_anim=False)
    bpy.context.view_layer.update()
    objects={ob.name:ob for ob in bpy.context.scene.objects}
    assert set(objects)=={'Pitcher','WaterSurface'}
    for name,obj in objects.items():
        assert obj.type=='MESH'
        pivot=WATER_PIVOT if name=='WaterSurface' else Vector()
        assert (obj.matrix_world.translation-pivot).length<1e-5
        points=[obj.matrix_world@v.co for v in obj.data.vertices]
        lo=tuple(round(min(v[k] for v in points),6) for k in range(3))
        hi=tuple(round(max(v[k] for v in points),6) for k in range(3))
        print('MESH',name,'bounds',lo,hi,'pivot',tuple(round(v,5) for v in pivot),
              'triangles',len(obj.data.polygons),'slots',len(obj.data.materials),flush=True)
        assert all(len(p.vertices)==3 for p in obj.data.polygons)
        assert all(m.name[-6:] in palette.values() for m in obj.data.materials)
        if name=='Pitcher':
            assert abs(lo[2])<1e-6 and abs(hi[2]-.350)<1e-5
            assert abs(lo[1]+.160)<1e-5 and abs(hi[1]-.180)<1e-5
            assert min((v-Vector((0,-.160,.339))).length for v in points)<1e-5
            assert abs(hi[0]-.116)<.001 and abs(lo[0]+.116)<.001
        else:
            assert abs(hi[0]-.072)<1e-5 and abs(lo[1]+.072)<1e-5
    # The top must remain hollow: a vertical ray sees the water before any
    # solid surface at the centre, as well as at four cardinal points.
    for x,y in [(0,0),(.04,0),(-.04,0),(0,.04),(0,-.04)]:
        for name,obj in objects.items():
            inv=obj.matrix_world.inverted()
            hit,co,normal,index=obj.ray_cast(inv@Vector((x,y,.42)),inv.to_3x3()@Vector((0,0,-1)))
            assert hit
            z=(obj.matrix_world@co).z
            assert (.284<z<.288) if name=='WaterSurface' else (z<.05),(name,z)
    shell=objects['Pitcher']
    inv=shell.matrix_world.inverted()
    for i in range(97):
        h=.081+i*.0025
        hit,co,normal,index=shell.ray_cast(inv@Vector((0,0,h)),inv.to_3x3()@Vector((0,1,0)))
        assert hit and shell.data.materials[shell.data.polygons[index].material_index].name.startswith('Tide_Lining'),h
    print('OPENING, HANDLE AND WATER VERIFIED',flush=True)

with tempfile.TemporaryDirectory(prefix='pitcher-') as d:
    tmp=Path(d)
    studio()
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/'WaterPitcher.blend'),compress=True,copy=True)
    shell=joined('Pitcher',parts[:water_start],Vector())
    water=joined('WaterSurface',parts[water_start:],WATER_PIVOT)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=shell
    shell.select_set(True)
    water.select_set(True)
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(tmp/'WaterPitcher.fbx'),use_selection=True,
        object_types={'MESH'},axis_forward='-Z',axis_up='Y',global_scale=1.,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
        bake_anim=False,add_leaf_bones=False,mesh_smooth_type='OFF',use_custom_props=False)
    verify(tmp/'WaterPitcher.fbx')
    shutil.copyfile(tmp/'WaterPitcher.blend',SOURCE/'WaterPitcher.blend')
    shutil.copyfile(tmp/'WaterPitcher.fbx',FBX/'WaterPitcher.fbx')
    if '--quick' not in args:
        studio(True)
