"""The Malt and Tide: a coopered, refillable ogee tankard.

Run Blender 5.3+ in background with factory settings and --python on this file.
The FBX has two meshes: Mug, and a movable WaterSurface with one colour slot.
The local grip is at (0,98,-105) mm in Unity. Use -- --quick to skip the
studio image. The studio shows three material variations, never extra FBX nodes.
"""
from pathlib import Path
from math import cos, sin, pi, tan, copysign
from mathutils import Vector
import random
import sys
import shutil
import tempfile

import bpy
import bmesh

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parents[2]
FBX = ROOT / 'Assets/Game/Tavern/Art/Kitchen/TavernMug/Resources/PodzKitchenArt'
assert (ROOT / 'ProjectSettings/ProjectVersion.txt').exists()
FBX.mkdir(exist_ok=True, parents=True)
args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = 'Malt and Tide • oak tankard'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.unit_settings.length_unit = 'METERS'
palette = {
    'Oak':'A85B2D', 'Amber':'C67C3E', 'Sapwood':'E4A65B',
    'Umber':'663622', 'Iron':'42404A', 'Pewter':'A2A499',
    'Brass':'E3A74D', 'Glaze':'17616A', 'Water':'388BC3'
}
O,A,S,U,I,P,G,T,W=palette
mats={}
pose=scene.collection
parts=[]

def lin(h):
    c = int(h,16)/255
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
for key,h in palette.items():
    mat=bpy.data.materials.new('Stein_'+key+'_'+h)
    rgba=tuple(lin(h[i:i+2]) for i in (0,2,4))+(1.0,)
    metallic=.66 if key in (P,G) else .45 if key==I else 0.
    rough=.32 if metallic else .15 if key in (T,W) else .58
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
    points=[bm.verts.new((.001*x,.001*y,.001*z)) for x,y,z in verts]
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

# Construction dimensions below are millimetres. The plain bore lets the
# liquid slide continuously from 16 to 166 mm without exposing a gap.
group('01 • Vessel and rolled lip')
rings('Turned base and bore',U,[circle(z,r) for z,r in [
    (1.2,64.5),(4,66),(173,66),(177,65),(177,62.9),
    (14,62.9),(12,61.0)]])
band('Rolled pewter rim',P,(170,65.5),(170,70.0),(172,71.2),(179,71.2),
     (182,69.0),(182,64.0),(180,62.9),(175,62.7),(173,64.0))
band('Rim dark edge',I,(169,67),(169.5,70.6),(171,70.9),(171,68.5))
band('Spun foot',I,(0,63.0),(0,68.5),(2.4,71.5),(8,71.5),
     (10.4,70.0),(10.4,66.2),(5,65))
band('Heel bead',P,(4,70.6),(4.5,71.8),(6.4,71.8),(7,70.8))

def local(a,x,d,z):
    # Normal and tangent at the centre of an oak stave.
    return (cos(a)*x+sin(a)*d,sin(a)*x-cos(a)*d,z)

profile=[(6,67.2),(38,69.0),(92,70.5),(146,69.0),(175,67.1)]
def outer(z):
    for (z0,r0),(z1,r1) in zip(profile,profile[1:]):
        if z<=z1:
            return r0+(z-z0)*(r1-r0)/(z1-z0)
    return profile[-1][1]

def stave(a,key):
    shape=[]
    for z,r in profile:
        h=r*tan(pi/16)-.25
        w=64.95*tan(pi/16)-.25
        shape.append([local(a,x,d,z) for x,d in [
            (-w,64.95),(w,64.95),(h-.18,r-1.3),(h-1.45,r),
            (-h+1.45,r),(-h+.18,r-1.3)]])
    rings('Bevelled stave',key,shape)
    ob=parts[-1][0]
    ob.data.materials.append(mats[S if key==A else A])
    for face in ob.data.polygons:
        if {v%6 for v in face.vertices}=={4,5}:
            face.material_index=1

def grain(a,key,path):
    # Tapered graphic cuts track the swell of each plank, including at
    # profile transitions; the embedded back edge prevents floating slivers.
    sections=[]
    for j,(x,z,w) in enumerate(path):
        if j and path[j-1][1]<92<z:
            px,pz,pw=path[j-1]
            u=(92-pz)/(z-pz)
            sections.append((px+(x-px)*u,92,pw+(w-pw)*u))
        sections.append((x,z,w))
    rings('Split grain',key,[[local(a,x+dx,outer(z)+d,z) for dx,d in
         [(-w,-.22),(-w,.17),(w,.17),(w,-.22)]] for x,z,w in sections])

group('02 • Sixteen hand-planed oak staves')
rng=random.Random(273248)
for n in range(16):
    angle=n*pi/8
    key=A if n in {0,2,3,5,7,9,10,12,14} else O
    stave(angle,key)
    for i,x0 in enumerate((-8,-.35,8)):
        if n in (4,12) and i==1:
            continue
        x=x0+rng.uniform(-1,1)
        z0=rng.uniform(41,75) if i!=1 else rng.uniform(65,98)
        z1=rng.uniform(111,141) if i!=1 else rng.uniform(115,142)
        shift=rng.uniform(-2.8,2.8)
        grain(angle,(S if key==A else A) if i==0 else (O if key==A else U),
              [(x,z0,.06),(x+shift*.2,z0+.24*(z1-z0),.68),
               (x+shift,z0+.59*(z1-z0),.84),(x+shift*.55,z0+.86*(z1-z0),.48),
               (x-.4,z1,.08)])
    if n%3==0:
        x=rng.uniform(-2,2)
        grain(angle,U,[(x,43,.06),(x-1,50,.90),(x-1.3,55,1.48),
                  (x-.8,59,.8),(x+1,68,.12)])
    elif n%3==1:
        grain(angle,O if key==A else U,[(4,43,.09),(3,50,.74),(2,59,.31),(0,61,.07)])

def button(name,key,a,z,x,profile,n=8):
    rings(name,key,[[local(a,x+r*cos(i*2*pi/n),d,z+r*sin(i*2*pi/n))
           for i in range(n)] for d,r in profile])

group('03 • Twin forge-black hoops and brass fasteners')
for z in (29,155):
    # Recessed dark band, raised rolled pewter edges and shallow peened heads.
    band('Iron hoop',I,(z-9.6,68),(z-9.6,71.0),(z-7.6,72.6),
         (z+7.6,72.6),(z+9.6,71.0),(z+9.6,68))
    for t in (z-6.65,z+6.65):
        band('Bright edge',P,(t-1.35,72),(t-.9,72.95),
             (t+.85,72.95),(t+1.3,72))
    for k in range(8):
        if k!=4:
            button('Peened stud',G,k*pi/4,z,0,[(71.6,3.9),(73.9,3.8),(75.5,2.1)])

# The two stamped shields curve around the barrel. Relief is built radially
# so neither the rim nor the brass hops extend past the stud clearance.
def plate(name,key,a,outline,levels,center=(0,95)):
    rings(name,key,[[local(a+(center[0]+(u-center[0])*sx)/73,0,d,
                  center[1]+(z-center[1])*sy) for u,z in outline]
                  for d,sx,sy in levels])
    # Replace planar end-caps with curved fans, ensuring the large shield
    # cannot occlude its inlay near the middle.
    obj=parts[-1][0]
    data=obj.data
    n=len(outline)
    bm=bmesh.new()
    bm.from_mesh(data)
    bm.verts.ensure_lookup_table()
    for face in list(bm.faces):
        if len(face.verts)==n and (n!=4 or len({v.index//n for v in face.verts})==1):
            idx=face.verts[0].index//n
            d=levels[idx][0]
            border=list(face.verts)
            c=Vector(local(a+center[0]/73,0,d,center[1]))*.001-obj.location
            mid=bm.verts.new(c)
            bm.faces.remove(face)
            for v,w in zip(border,border[1:]+border[:1]):
                bm.faces.new([v,w,mid])
    assert all(e.is_manifold for e in bm.edges)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(data)
    bm.free()

group('04 • Tavern badges: malt on blue enamel')
shield=[(0,131),(13,124),(25,122),(26,101),(23,86),
        (18,77),(10,69),(0,62),(-10,69),(-18,77),(-23,86),(-26,101),(-25,122),(-13,124)]
for angle in (pi*.5,pi*1.5):
    plate('Iron escutcheon',I,angle,shield,[(68.6,1.09,1.07),(72.35,1.09,1.07),(72.7,1,1)])
    plate('Gilded outline',G,angle,shield,[(72.1,1.02,1.01),(73.5,.985,.99)])
    plate('Tide enamel',T,angle,shield,[(72.91,.87,.90),(74,.865,.903)])
    # An original sheaf of barley, crossing the lip of the blue-enamel shield.
    plate('Barley stem',G,angle,[(-1.1,77),(1.1,77),(1.1,110),(-1.1,110)],
        [(73.4,1,1),(74.5,.96,.99)],(0,93))
    plate('Crown seed',G,angle,[(0,122),(-3.25,115),(-3.4,111),(0,107),(3.4,111),(3.25,115)],
          [(73.85,1,1),(75,.88,.92)],(0,114))
    for k in range(3):
        z=84+9*k
        for s in (-1,1):
            grain_outline=[(s*u,z+h) for u,h in [(1.4,0),(6,.8),(11,4.3),(13.2,10.4),
                             (8,9),(3.1,5.9)]]
            plate('Grain of malt',G,angle,grain_outline,
                  [(73.35,1,1),(75.2,.90,.91)],(s*7,z+5))
    for s in (-1,1):
        plate('Lower barley leaf',G,angle,[(s*u,z) for u,z in
              [(1,76),(6,77),(12,82),(15,88),(10,85),(5,82)]],
              [(73.5,1,1),(75,.91,.92)],(s*8,81.9))


group('05 • Swept pewter handle, leather sleeve and flared thumb stop')
def sweep(name,key,profiles):
    # Tangent-aligned, rounded rectangular section, kept broad across the hand.
    centers=[Vector((0,y,z)) for y,z,w,t in profiles]
    loops=[]
    for j,(pt,(_,_,w,t)) in enumerate(zip(centers,profiles)):
        f=(centers[min(j+1,len(centers)-1)]-centers[max(j-1,0)]).normalized()
        side=Vector((0,-f.z,f.y))
        loops.append([pt+Vector((x*w,0,0))+side*(k*t) for x,k in [
            (-.72,-1),(.72,-1),(1,-.61),(1,.61),
            (.72,1),(-.72,1),(-1,.61),(-1,-.61)]])
    rings(name,key,loops)

for z in (29,155):
    button('Forged mount',I,pi,z,0,[(67,11),(75,13),(79,9)],12)
    for s in (-1,1):
        button('Latch rivet',G,pi,z,s*10.2,[(72,2.7),(76.7,2.4)],8)
sweep('Pewter bow',P,[(69,29,8.4,7),(87,28,8.8,6.1),(99,34,8.8,6),
    (107,46,9.6,6.8),(109,58,9,6.6),(109,128,9,6.6),(109,138,9,6.6),
    (104,149,9.3,6.8),(96,155,9.3,6.8),(85,157,9.2,6.5),(68,155,8,7)])
sweep('Thumb rest',P,[(92,152,8.2,5.8),(106,155,10.5,6.3),
    (120,159,11,6.4),(130,159,9.8,5.9),(132,159,7,4.1)])
sweep('Thumb inlay',G,[(110,161.1,7,1.75),(121,164,7.5,1.9),(128,164,6.8,1.9)])
sweep('Grip',U,[(109,54,10,8.1),(109,61,10.8,8.6),(109,131,10.8,8.6),(109,137,10,8.2)])
for j in range(5):
    z=64+j*13
    rings('Wrapped saddle leather',O,[[(
        x*11.0,109+y*8.9,z+x*2.5+h)
        for x,y in [(-.72,-1),(.72,-1),(1,-.61),(1,.61),(.72,1),(-.72,1),(-1,.61),(-1,-.61)]]
        for h in (-.6,9.8)])
for z in (58,133):
    sweep('Grip ferrule',G,[(109,z-4.0,10.2,8.0),(109,z-2.9,11.8,9.4),
        (109,z+2.9,11.8,9.4),(109,z+4.0,10.2,8.0)])

group('06 • Liquid • independently animated and tinted')
water_start=len(parts)
rings('Drink level',W,[circle(165.55,63),circle(166.45,63)])
WATER_PIVOT=Vector((0,0,.166))

def joined(name,items,pivot):
    vs=[];fs=[];ids=[]
    keys=list(palette)[:8] if name=="Mug" else [W]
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
    target=Vector((0,.021,.090))
    eye=Vector((1.26,-.38,.88))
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
                space.region_3d.view_distance=.35
                space.region_3d.view_rotation=(-eye).to_track_quat('-Z','Y')
                space.region_3d.view_perspective='ORTHO'
    if not render:
        return
    # Staging only: the same imported objects, with the three gameplay tints.
    right=Vector((-eye.y,eye.x,0)).normalized()
    toward=Vector((eye.x,eye.y,0)).normalized()
    for name in ('Mug','WaterSurface'):
        ob=scene.objects[name]
        for j,(label,angle,h) in enumerate([
                ('Water',.27,'388BC3'),('Light',-.21,'E8A237'),('Dark',-.56,'672E19')]):
            inst=ob.copy()
            scene.collection.objects.link(inst)
            inst.location=ob.location+right*(.232*(j-1)) + toward*(.026 if j==1 else -.010)
            inst.rotation_euler.z=angle
            if name=='WaterSurface':
                new=inst.data.materials[0].copy()
                new.name=label
                rgb=tuple(lin(h[k:k+2]) for k in (0,2,4))+(1.,)
                new.diffuse_color=rgb
                new.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=rgb
                inst.material_slots[0].link='OBJECT'
                inst.material_slots[0].material=new
        ob.hide_render=True
    # All studio props are added only after reimporting the game asset.
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.0004))
    ground=bpy.context.object
    slate=bpy.data.materials.new('Slate')
    bsdf=slate.node_tree.nodes.get('Principled BSDF').inputs
    bsdf['Base Color'].default_value=(.073,.079,.090,1)
    bsdf['Roughness'].default_value=.89
    ground.data.materials.append(slate)
    cam=bpy.data.cameras.new('Three draughts')
    camera=bpy.data.objects.new('Studio',cam)
    scene.collection.objects.link(camera)
    scene.camera=camera
    camera.location=target+eye
    camera.rotation_euler=(-eye).to_track_quat('-Z','Y').to_euler()
    cam.type='ORTHO'
    cam.ortho_scale=.754
    scene.render.resolution_x=1584
    scene.render.resolution_y=660
    scene.render.resolution_percentage=100
    scene.render.engine='CYCLES'
    scene.render.threads_mode='FIXED'
    scene.render.threads=4
    scene.cycles.samples=13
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
    scene.render.filepath=str(SOURCE/'TavernMug.png')
    bpy.ops.render.render(write_still=True)

def verify(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(path),use_anim=False)
    bpy.context.view_layer.update()
    objects={ob.name:ob for ob in bpy.context.scene.objects}
    assert set(objects)=={'Mug','WaterSurface'}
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
        if name=='Mug':
            assert abs(lo[2])<1e-6 and abs(hi[2]-.182)<1e-5
            assert abs(lo[1]+.0755)<1e-5 and abs(hi[1]-.132)<1e-5
            assert abs(lo[0]+.0755)<1e-5 and abs(hi[0]-.0755)<1e-5
        else:
            assert abs(hi[0]-.063)<1e-5 and abs(lo[1]+.063)<1e-5
            assert len(obj.data.materials)==1
    # The cup is hollow. Cast down through the liquid with/without the
    # level mesh, and sideways at increasing heights to verify watertight fit.
    def cast(name,o,d):
        obj=objects[name]
        inv=obj.matrix_world.inverted()
        hit,co,normal,index=obj.ray_cast(inv@Vector(o),inv.to_3x3()@Vector(d))
        assert hit,(name,o,d)
        return obj.matrix_world@co
    for rad in (.0,.03,.060):
        for i in range(NSEG):
            a=i*DTH
            pos=(rad*cos(a),rad*sin(a),.30)
            floor=cast('Mug',pos,(0,0,-1))
            level=cast('WaterSurface',pos,(0,0,-1))
            assert abs(floor.z-.012)<1e-5 and abs(level.z-.16645)<1e-5
    for i in range(96):
        a=(i+.25)*DTH/2
        direction=(cos(a),sin(a),0)
        r=cast('WaterSurface',(0,0,.166),direction).xy.length
        for z in (.016,.027,.055,.071,.098,.127,.155,.166):
            inner=cast('Mug',(0,0,z),direction).xy.length
            assert .00009<r-inner<.00011,(i,z,inner,r)
    for z in (.068,.098,.119):
        inside=cast('Mug',(0,.084,z),(0,1,0)).y
        outside=cast('Mug',(0,.17,z),(0,-1,0)).y
        wall=cast('Mug',(0,.084,z),(0,-1,0)).y
        assert .099<inside<.105<outside<.12 and inside-wall>.028,(z,inside,outside,wall)
    print('PASS: 144 open-mouth samples, 768 level fits, grip, two meshes',flush=True)

with tempfile.TemporaryDirectory(prefix='tavern-mug-') as d:
    tmp=Path(d)
    studio()
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/'TavernMug.blend'),compress=True,copy=True)
    shell=joined('Mug',parts[:water_start],Vector())
    water=joined('WaterSurface',parts[water_start:],WATER_PIVOT)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=shell
    shell.select_set(True)
    water.select_set(True)
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(tmp/'TavernMug.fbx'),use_selection=True,
        object_types={'MESH'},axis_forward='-Z',axis_up='Y',global_scale=1.,
        apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
        bake_anim=False,add_leaf_bones=False,mesh_smooth_type='OFF',use_custom_props=False)
    verify(tmp/'TavernMug.fbx')
    shutil.copyfile(tmp/'TavernMug.blend',SOURCE/'TavernMug.blend')
    shutil.copyfile(tmp/'TavernMug.fbx',FBX/'TavernMug.fbx')
    if '--quick' not in args:
        studio(True)
