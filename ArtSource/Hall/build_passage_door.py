"""Handcrafted swing door. Run in a fresh Blender background process.
Local drawing axes: u along leaf from hinge, y is depth and z is height.
Authoring transform maps these to Blender (y,-u,z) and FBX (y,z,u).
Optional QA: -- --preview DIR
"""
from pathlib import Path
from math import cos, sin, pi, copysign
from mathutils import Vector
from random import Random
import sys
import shutil
import tempfile

import bpy
import bmesh

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parents[1]
FBX = ROOT / 'Assets/Game/Tavern/Art/Hall/Props/Resources/PodzHallArt'
assert (ROOT / 'ProjectSettings/ProjectVersion.txt').exists()
FBX.mkdir(exist_ok=True, parents=True)
args = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
PREVIEW = Path(args[args.index('--preview')+1]) if '--preview' in args else None
if PREVIEW:
    PREVIEW.mkdir(parents=True,exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = 'Tavern passage • double-sided oak door'
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0
scene.unit_settings.length_unit = 'METERS'
palette = {
    'Rebate':'48291C', 'Umber':'713A22', 'Heartwood':'8D4D2A',
    'Oak':'A56235', 'Amber':'B47440', 'Straw':'CB8D52',
    'Iron':'32303A', 'Edge':'575464', 'Brass':'D59944'
}
D,U,H,O,A,S,I,E,G=palette
mats={}
pose=scene.collection
parts=[]
rng=Random(2147)
WIDTH,HEIGHT=1.304,2.378

def lin(h):
    c = int(h,16)/255
    return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
for key,h in palette.items():
    mat=bpy.data.materials.new('Passage_'+key+'_'+h)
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

def solid(name,key,verts,faces,bevel=0):
    # Every piece is a closed, separately editable solid. Local origins stay
    # with parts for easy manual posing; the joined FBX has a floor pivot.
    bm=bmesh.new()
    points=[bm.verts.new((y,-x,z)) for x,y,z in verts]
    for face in faces:
        bm.faces.new([points[i] for i in face])
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    if bevel:
        bmesh.ops.bevel(bm,geom=list(bm.edges),offset=bevel,segments=1,affect='EDGES',clamp_overlap=True)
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


def plate(name,key,outline,y1,y2,b=0):
    n=len(outline)
    verts=[(x,y,z) for y in (y1,y2) for x,z in outline]
    faces=[tuple(range(n)),tuple(range(n,2*n))]
    faces.extend((a,(a+1)%n,(a+1)%n+n,a+n) for a in range(n))
    solid(name,key,verts,faces,b)

def board(name,key,x,z,w,h,y1,y2,b):
    plate(name,key,[(x-w/2,z-h/2),(x+w/2,z-h/2),
                   (x+w/2,z+h/2),(x-w/2,z+h/2)],y1,y2,b)

def pin(s,x,z,y=.068,r=.014):
    pipe('Peened rivet',G,[(x,s*(y-.003),z,r),(x,s*(y+.004),z,r),
        (x,s*(y+.010),z,.64*r)],7)

def grain(s,x,z,w,h,y,horizontal=False,tone=U):
    # Carved low-poly cathedral grain, tapered at both ends; no texture maps.
    def coord(a,b):
        return (x+b,z+a) if horizontal else (x+a,z+b)
    tilt=rng.uniform(-w,w)
    bend=rng.uniform(-w*1.4,w*1.4)
    pts=[coord(-tilt,-h*.5),coord(-w*.56+bend,-h*.22),
        coord(-w,0),coord(-w*.4-bend,h*.21),coord(tilt,h*.5),
        coord(w*.48-bend,h*.21),coord(w*.36,0),coord(w*.18+bend,-h*.22)]
    plate('Riven line',tone,pts,s*(y-.0005),s*(y+.00085))

def knot(s,x,z):
    for r,key,d in [(.021,U,.0321),(.014,O,.0330),(.007,D,.0338)]:
        outline=[(x+r*cos(t*pi/5),z+r*2.3*sin(t*pi/5)) for t in range(10)]
        plate('Knot',key,outline,s*(d-.001),s*d)
    for a in [-1,1]:
        pts=[(x+a*k,z+j) for k,j in [(.009,-.145),(.017,-.063),
             (.029,-.013),(.027,.032),(.005,.145),(.022,.027),
             (.023,-.012),(.012,-.065)]]
        plate('Whorl',H,pts,s*.0305,s*.0320)

def planks():
    group('01 • Quarter-sawn oak')
    board('Recessed core',D,WIDTH/2,HEIGHT/2,WIDTH-.008,HEIGHT-.008,-.025,.025,.003)
    w=WIDTH/8
    for i,key in enumerate([H,O,A,O,H,O,A,H]):
        x=(i+.5)*w
        board('Oak stile %02d'%(i+1),key,x,HEIGHT/2,w-.0015,HEIGHT,-.031,.031,.004)
        for s in (-1,1):
            for j in range(6):
                offset=(j%3-1)*.047+rng.uniform(-.012,.012)
                z=rng.uniform(.42,.73) if j<3 else rng.uniform(1.45,1.90)
                size=min(rng.uniform(.24,.89),1.9*min(z,HEIGHT-z))
                grain(s,x+offset,z,rng.uniform(.0024,.0056),size,.031,False,
                    (U if key!=A else H) if j%2==0 else (O if key==H else S))
            if i in (1,3,6):
                knot(s,x+rng.uniform(-.016,.016),{1:1.45,3:.555,6:1.823}[i])
    for s in [-1,1]:
        group('02 • Oak rails '+str(s))
        for z,h in [(.184,.156),(1.102,.119),(2.178,.156)]:
            board('Tenoned rail',H,WIDTH/2,z,WIDTH-.014,h,s*.028,s*.051,.006)
            for sign in (-1,1):
                board('Edge bead',O,WIDTH/2,z+sign*(h/2-.015),WIDTH-.033,.012,s*.05,s*.055,.002)
            for j in range(5):
                grain(s,.21+j*.209,z+rng.uniform(-.035,.035),.003,
                    rng.uniform(.121,.35),.051,True,O if j%2 else U)
            for x in [.046,WIDTH-.046]:
                pin(s,x,z,.051,.012)

def hinges(s):
    group('03 • Forged strap hinges '+str(s))
    for z,w in [(.184,.664),(1.102,.454),(2.178,.664)]:
        one=[(.007,.059),(.098,.059),(.146,.030),(.226,.026),
            (w-.148,.018),(w-.112,.032),(w-.092,.022),
            (w-.071,.046),(w-.032,.022)]
        outline=one+[(w,0)]+[(x,-v) for x,v in one[::-1]]
        plate('Fleuron strap',I,[(x,z+v) for x,v in outline],s*.049,s*.066,.002)
        plate('Hammered ridge',E,[(.116,z),(.159,z+.006),(w-.143,z),(.159,z-.006)],
            s*.065,s*.068)
        for x,r in [(.066,.015),(.168,.011),(w-.070,.014)]:
            pin(s,x,z,.066,r)
        pipe('Iron knuckle',I,[(.023,s*.061,z-.090,.020),(.023,s*.061,z+.090,.020)],10)
        for h in [-.078,0,.078]:
            pipe('Hinge collar',G if h else E,
                [(.023,s*.061,z+h-.008,.022),(.023,s*.061,z+h+.008,.022)],10)

def hardware(s):
    group('04 • Thumb latch and pull '+str(s))
    x=WIDTH-.166
    outline=[(0,-.253),(-.048,-.193),(-.034,-.166),(-.055,-.151),
        (-.055,.137),(-.035,.163),(-.052,.192),(0,.252),
        (.052,.192),(.035,.163),(.055,.137),(.055,-.151),(.034,-.166),(.048,-.193)]
    plate('Scalloped escutcheon',I,[(x+u,1.096+v) for u,v in outline],s*.030,s*.061,.003)
    for z in [.912,1.284]:
        pin(s,x,z,.061,.013)
    for z in [.967,1.219]:
        pipe('Socket',G,[(x,s*.059,z,.033),(x,s*.071,z,.031),
                  (x,s*.082,z,.020)],10)
    pipe('Pull',I,[(x,s*v,z,r) for v,z,r in [(.073,.967,.019),(.105,.976,.018),
        (.123,1.004,.017),(.123,1.181,.017),(.105,1.208,.018),(.073,1.219,.019)]],10)
    for z in [1.016,1.165]:
        pipe('Polished ferrule',G,[(x,s*.123,z-.009,.020),
                              (x,s*.123,z+.009,.020)],10)
    plate('Latch lever',I,[(x-.044,1.076),(WIDTH-.016,1.076),
        (WIDTH-.016,1.124),(x-.044,1.124)],s*.053,s*.071,.003)
    board('Keeper',E,WIDTH-.055,1.10,.041,.084,s*.066,s*.080,.003)
    pin(s,WIDTH-.055,1.099,.080,.010)

def badge(s):
    group('05 • Wheat sheaf '+str(s))
    x=WIDTH*.5
    z=1.686
    pipe('Signet',I,[(x,s*.028,z,.143),(x,s*.042,z,.143),(x,s*.048,z,.133)],16)
    ring('Burnished edge',G,x,s*.049,z,.120,.005,16,6)
    pipe('Stem',G,[(x,s*.051,z-.084,.006),(x,s*.051,z+.074,.004)],6)
    for j in range(3):
        for d in [-1,1]:
            zz=z-.047+.034*j
            outline=[(x+d*.005,zz),(x+d*.030,zz+.003),
                (x+d*.056,zz+.036),(x+d*.026,zz+.031)]
            plate('Ear of barley',G,outline,s*.047,s*.057,.001)
    plate('Top grain',G,[(x,z+.042),(x+.014,z+.068),(x,z+.101),(x-.014,z+.068)],
        s*.048,s*.057,.001)
    for a in [-1,1]:
        pin(s,x+.087*a,z,.048,.008)

planks()
for side in (-1,1):
    hinges(side)
    hardware(side)
    badge(side)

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

def studio(render=False,standing=False):
    global scene
    scene=bpy.context.scene
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.095,.105,.12)
    look=Vector((0,-WIDTH*.5,HEIGHT*.5))
    eye=Vector((-5.24,-1.26,.55))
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
                space.region_3d.view_distance=3.42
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
    cam.ortho_scale=2.624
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
        ((-2.6,-3.4,3.6),430,2.5,(1,.86,.69)),
        ((-2.4,1.2,2.65),155,2.4,(.79,.89,1)),
        ((.8,1.2,2.8),250,1.5,(1,.74,.48))]:
        source=bpy.data.lights.new('Studio','AREA')
        lamp=bpy.data.objects.new('Studio',source)
        scene.collection.objects.link(lamp)
        lamp.location=position
        lamp.rotation_euler=(look-lamp.location).to_track_quat('-Z','Y').to_euler()
        source.energy=power
        source.size=size
        source.color=color
    scene.render.filepath=str(PREVIEW/'Leaf.png')
    bpy.ops.render.render(write_still=True)


name='TavernPassageLeaf'
with tempfile.TemporaryDirectory(prefix='passage-') as work:
    tmp=Path(work)
    studio()
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/(name+'.blend')),compress=True,copy=True)
    ob=joined(name,parts,Vector())
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=ob
    ob.select_set(True)
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(tmp/(name+'.fbx')),
         use_selection=True,object_types={'MESH'},axis_forward='-Z',axis_up='Y',
         global_scale=1.0,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
         bake_space_transform=True,bake_anim=False,add_leaf_bones=False,
         mesh_smooth_type='OFF',use_custom_props=False)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(tmp/(name+'.fbx')),use_anim=False)
    bpy.context.view_layer.update()
    objects=list(bpy.context.scene.objects)
    assert len(objects)==1 and objects[0].type=='MESH'
    ob=objects[0]
    xyz=[ob.matrix_world @ v.co for v in ob.data.vertices]
    lo=[min(v[j] for v in xyz) for j in range(3)]
    hi=[max(v[j] for v in xyz) for j in range(3)]
    print('LEAF',len(ob.data.polygons),'triangles',len(ob.data.materials),'slots',
        [round(a,5) for a in lo],[round(a,5) for a in hi],flush=True)
    assert abs(lo[1]+WIDTH-.00075)<1e-5 and abs(hi[1]+.00075)<1e-5 and abs(lo[2])<1e-5
    assert abs(hi[2]-HEIGHT)<1e-5 and lo[0]>-.15 and hi[0]<.15
    assert ob.matrix_world.translation.length<1e-5
    assert all(m.name[-6:] in palette.values() for m in ob.data.materials)
    assert all(len(f.vertices)==3 for f in ob.data.polygons)
    # Validate swept vertices against trim at both jambs every degree. Check
    # Both faces carry the same projecting hardware, covering either X sign.
    for j in range(173):
        a=j*pi/180
        c,s=cos(a),sin(a)
        for v in xyz:
            u=-v.y-.004
            x=v.x-.069
            px=4.176+x*c+u*s
            pz=-2.802+u*c-x*s
            assert 0<v.z+.022<2.42
            assert px>4.16 or -2.8201<pz<-1.4799,(j,px,pz)
    print('PASSAGE JAMB CLEARANCE VERIFIED',flush=True)
    shutil.copyfile(tmp/(name+'.blend'),SOURCE/(name+'.blend'))
    shutil.copyfile(tmp/(name+'.fbx'),FBX/(name+'.fbx'))
    if PREVIEW:
        studio(True)
