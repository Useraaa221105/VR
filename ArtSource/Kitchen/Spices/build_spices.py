"""Blender 5: blender -b -t 4 -P build_spices.py [-- --preview]. Units are metres."""
from pathlib import Path
from math import cos, sin, pi, tau
import random
import sys
import bpy
from mathutils import Vector

source = Path(__file__).resolve().parent
out = source.parents[2] / 'Assets/Game/Tavern/Art/Kitchen/Spices/Resources/PodzKitchenArt'
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 10
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 1152, 600
scene.render.resolution_percentage = 100
bpy.context.preferences.filepaths.save_version = 0
rng = random.Random(164)

def paint(name, rgb, metal=0, alpha=1):
    m = bpy.data.materials.new('Spice_' + name + '_' + rgb)
    linear = tuple((x/255)**2.2 for x in bytes.fromhex(rgb))
    m.diffuse_color = (*linear, alpha)
    if not m.node_tree: m.use_nodes = True
    p = m.node_tree.nodes.get('Principled BSDF')
    for key, value in [('Base Color',m.diffuse_color),('Metallic',metal),('Roughness',.32),('Alpha',alpha)]:
        p.inputs[key].default_value = value
    return m

gold = paint('Gold','F1B351',.62)
edge = paint('Edge','985523',.55)
inlay = paint('Enamel','136167',.2)
dark = paint('Holes','281B1A')
glass = paint('Glass','BCEBEE',.05,.065)
copper = paint('Copper','E37940',.62)
bronze = paint('Bronze','694334',.6)

def mesh(name, verts, faces, mats, indices):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    unique = list(dict.fromkeys(mats))
    for mat in unique:
        data.materials.append(mat)
    for face, idx in zip(data.polygons, indices):
        face.material_index = unique.index(mats[idx])
    data.update()
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    return obj

def lathe(name, profile, materials, sides=16, caps=True):
    pts = [(r*cos(tau*(i+.5)/sides), r*sin(tau*(i+.5)/sides), z)
           for z,r in profile for i in range(sides)]
    faces, ids = [], []
    for j in range(len(profile)-1):
        for i in range(sides):
            a, b = j*sides+i, j*sides+(i+1)%sides
            faces.append((a,b,b+sides,a+sides))
            ids.append(j)
    if caps:
        faces.extend([tuple(reversed(range(sides))), tuple(range(len(pts)-sides,len(pts)))])
        ids.extend([0,len(materials)-1])
    return mesh(name, pts, faces, materials, ids)

def merge(name, parts):
    bpy.ops.object.select_all(action='DESELECT')
    for o in parts:
        o.select_set(True)
    obj = parts[0]
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.join()
    obj.name = obj.data.name = name
    return obj

def lid(radius, height, kind, metal):
    # Real openings with recessed dark wells. The exit plane is z=height.
    cap = lathe('Cap', [(height-.020,radius),(height-.009,radius),(height,radius*.78)],
                [metal,metal], 12)
    n = [8,5,6,3][kind]
    holes = []
    for i in range(n):
        a = tau*i/n
        bpy.ops.mesh.primitive_cylinder_add(vertices=10, radius=radius*(.186 if kind==3 else .10),
            depth=.05, location=(cos(a)*radius*.46,sin(a)*radius*.46,height-.009))
        holes.append(bpy.context.object)
    cutter = merge('Cutter',holes)
    mod = cap.modifiers.new('Perforation','BOOLEAN')
    mod.operation, mod.object = 'DIFFERENCE', cutter
    bpy.context.view_layer.objects.active = cap
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter,do_unlink=True)
    cap.data.materials.clear()
    cap.data.materials.append(metal)
    for f in cap.data.polygons:
        f.material_index = 0
    return cap

# Height, outer radius, neck radius, wall silhouette, facets, two shades of contents.
specs = [
    ('Salt',.162,.051,.049,[(.024,.051),(.116,.051),(.128,.047)],16,'EEEAE3','FFFFFF',gold),
    ('Pepper',.225,.050,.033,[(.026,.050),(.065,.047),(.160,.029),(.191,.031)],12,'1D171A','40312A',bronze),
    ('Fire',.173,.063,.041,[(.021,.049),(.073,.063),(.128,.040),(.139,.039)],8,'E33C13','FF9325',copper),
    ('Herbs',.195,.076,.064,[(.026,.066),(.062,.076),(.128,.074),(.158,.061)],14,'458531','A7C946',gold)
]
for k,(kind,h,r,neck,profile,sides,color,hi,metal) in enumerate(specs):
    base = profile[0][1]
    parts = [lathe('Foot',[(0,base*.91),(.004,base),(.009,base),(.012,base*.95)],
                   [edge,gold,edge],sides),
             lathe('Collar',[(h-.038,neck*.95),(h-.034,neck),(h-.030,neck),(h-.023,neck),
                             (h-.021,neck*1.04),(h-.017,neck*1.04),(h-.016,neck)],
                   [edge,gold,inlay,gold,edge,dark]),
             lid(neck,h,k,metal)]
    for i in range(4):
        angle = pi*i/2
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=.007,
            location=(sin(angle)*neck,cos(angle)*neck,h-.026))
        gem = bpy.context.object
        gem.scale = (1,.62,1.22)
        gem.rotation_euler.z = -angle
        gem.data.materials.append(gold)
        parts.append(gem)
    shell = merge('Hardware', parts)
    wall = [(.009,base*.90)]+profile+[(h-.034,neck*.93)]
    pane = lathe('Glass',wall,[glass]*(len(wall)-1),sides,False)
    def width(z):
        for (l,a),(u,b) in zip(wall,wall[1:]):
            if l <= z <= u:
                return a+(b-a)*(z-l)/(u-l)
        raise ValueError(z)
    level = h*.60
    fill = [(z,w*.86) for z,w in wall if z<level]+[(level,width(level)*.86)]
    grain = [paint(kind,color),paint(kind+'Light',hi)]
    core = lathe('Fill',fill,[grain[0]]*(len(fill)-1),sides)
    verts, faces, ids = [], [], []
    for i in range(184 if k!=3 else 165):
        angle = rng.random()*tau
        z = rng.uniform(.018,level) if i<105 else level+rng.uniform(-.002,.005)
        rad = width(z)*(.868 if i<105 else .8*rng.random()**.5)
        x,y = rad*cos(angle),rad*sin(angle)
        a = rng.uniform(.002,.004)*[1,1.18,1,1.6][k]
        b,d = (a*1.95,a*.44) if k==3 else (a,a)
        j = len(verts)
        verts.extend([(x+a,y,z),(x,y+b,z+d*.4),(x-a,y,z),(x,y-b,z-d*.4),(x,y,z+d),(x,y,z-d)])
        for v in range(4):
            faces.extend([(j+v,j+(v+1)%4,j+4),(j+(v+1)%4,j+v,j+5)])
        ids.extend([rng.randrange(2)]*8)
    contents = merge('Contents',[core,mesh('Grains',verts,faces,grain,ids)])
    bpy.ops.object.select_all(action='DESELECT')
    for obj in (shell,pane,contents):
        obj.name = kind + obj.name.split('.')[0]
        obj.data.name = obj.name
        obj.select_set(True)
    bpy.context.view_layer.update()
    assert abs(shell.dimensions.z-h)<.0001
    bpy.ops.export_scene.fbx(filepath=str(out/('Spice'+kind+'.fbx')),use_selection=True,
        object_types={'MESH'},axis_forward='-Z',axis_up='Y',apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,bake_anim=False,
        add_leaf_bones=False,mesh_smooth_type='OFF')
    for o in (shell,pane,contents):
        o.location.x = [-.256,-.110,.048,.231][k]
    print(kind,h,'lid faces',len(shell.data.polygons))

world = bpy.data.worlds.new('Workshop')
world.color = (.24,.26,.29)
scene.world = world
bpy.ops.mesh.primitive_plane_add(size=6,location=(0,0,-.0005))
bpy.context.object.data.materials.append(paint('Wood','6D4935'))
for p,energy,size in [((-.45,-.5,.7),12,.65),((.4,.3,.65),16,.5),((.3,-.6,.2),3,.4)]:
    bpy.ops.object.light_add(type='AREA',location=p)
    lamp=bpy.context.object
    lamp.data.energy, lamp.data.size = energy,size
    lamp.rotation_euler = (Vector((0,0,.1))-lamp.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(0,-1.58,.70))
scene.camera = bpy.context.object
scene.camera.rotation_euler=(Vector((0,0,.105))-scene.camera.location).to_track_quat('-Z','Y').to_euler()
scene.camera.data.lens=82
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Spices.blend'),compress=True)
if '--preview' in sys.argv:
    scene.render.filepath=str(source/'Spices.png')
    bpy.ops.render.render(write_still=True)
