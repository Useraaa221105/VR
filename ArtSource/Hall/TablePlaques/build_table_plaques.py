"""Four table markers with a real carved, lime-filled numeral on each face.

Blender 5.3: blender -b --factory-startup --python-exit-code 1 --python build_table_plaques.py
Optional: -- --preview <directory>. Drawing dimensions below are millimetres;
each FBX is a single static mesh in metres, pivot centred under its plinth.
"""
from pathlib import Path
from mathutils import Vector
from mathutils.geometry import delaunay_2d_cdt
from mathutils.bvhtree import BVHTree
import tempfile
import shutil
import sys

import bpy
import bmesh

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parents[2]
EXPORT = ROOT / "Assets/Game/Tavern/Art/Hall/TablePlaques/Resources/PodzHallArt"
assert (ROOT / "ProjectSettings/ProjectVersion.txt").is_file()
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREVIEW = Path(ARGS[ARGS.index("--preview")+1]) if "--preview" in ARGS else None

# Original outlines, common to the counter and the dining room. An island in
# the four is solid walnut, i.e. the counter of the glyph is not painted over.
DIGITS = {
    1: [(-36,-65),(36,-65),(36,-54),(16,-49),(14,-45),(14,65),(0,65),(-36,45),
        (-36,32),(-13,39),(-13,-45),(-15,-49),(-36,-54)],
    2: [(-45,34),(-41,47),(-30,58),(-13,65),(8,66),(25,62),(37,53),(43,39),
        (43,24),(39,12),(26,-5),(-16,-41),(25,-41),(35,-24),(45,-24),(43,-65),
        (-44,-65),(-44,-50),(-5,-11),(10,9),(15,23),(15,38),(10,46),(0,50),
        (-10,48),(-19,41),(-19,32),(-25,25),(-38,25)],
    3: [(-42,42),(-31,55),(-15,64),(5,66),(24,62),(37,52),(42,40),(42,29),
        (36,17),(23,6),(15,3),(30,-2),(41,-13),(46,-27),(43,-42),(34,-55),
        (18,-64),(-2,-67),(-19,-65),(-33,-60),(-43,-49),(-45,-39),(-40,-31),
        (-30,-29),(-22,-33),(-18,-43),(-11,-49),(0,-51),(11,-47),(17,-39),
        (18,-26),(15,-16),(8,-10),(-4,-7),(-18,-7),(-18,9),(-2,10),(9,15),
        (13,22),(15,33),(10,45),(2,50),(-9,50),(-17,44),(-20,36),(-26,31),(-38,33)],
    4: [(-48,-14),(8,65),(31,65),(31,-14),(48,-14),(48,-34),(31,-34),(31,-48),
        (47,-54),(47,-65),(-12,-65),(-12,-54),(5,-48),(5,-34),(-48,-34)]
}
COUNTER = [(-26,-14),(5,31),(5,-14)]
SKIRT = [(102,21),(102,170),(96,176),(91,185),(87,201),(63,201),(48,208),(28,219)]
PROFILE = SKIRT + [(0,225)] + [(-x,z) for x,z in reversed(SKIRT)]
CENTRE, FACE, CUT = 119, 11, 8
SHADE, NUT, OAK, BRASS, LIME = range(5)
PALETTE = ["Shade_3A1C13", "Walnut_603523", "Oak_A46336", "Brass_CD914B", "Lime_FFEDB7"]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.name = "Tavern | hand-cut walnut numbers"
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1
scene.unit_settings.length_unit = "MILLIMETERS"

def linear(code):
    c = int(code,16)/255
    return c/12.92 if c < .04045 else ((c+.055)/1.055)**2.4

def material(i, key):
    mat = bpy.data.materials.new("Table_" + key)
    c = key[-6:]
    mat.diffuse_color = tuple(linear(c[j:j+2]) for j in (0,2,4)) + (1,)
    mat.metallic = .46 if i == BRASS else 0
    mat.roughness = .40 if i == BRASS else .72
    p = mat.node_tree.nodes["Principled BSDF"].inputs
    p["Base Color"].default_value = mat.diffuse_color
    p["Metallic"].default_value = mat.metallic
    p["Roughness"].default_value = mat.roughness
    return mat

mats = [material(i, key) for i, key in enumerate(PALETTE)]

def inset(loop, amount):
    """Constant-width, mitred moulding (both contour windings)."""
    p = list(map(Vector, loop))
    area = sum(a.cross(b) for a,b in zip(p, p[1:]+p[:1]))
    edges = [(b-a).normalized() for a,b in zip(p, p[1:]+p[:1])]
    inward = [Vector((-v.y,v.x)) * (1 if area > 0 else -1) for v in edges]
    return [tuple(point + (a+b)*(amount/(1+a.dot(b))))
            for point,a,b in zip(p,inward[-1:]+inward[:-1],inward)]

def inside(p, loop):
    x,y = p
    return sum((a[1]>y)!=(b[1]>y) and
               x < a[0] + (y-a[1])*(b[0]-a[0])/(b[1]-a[1])
               for a,b in zip(loop,loop[1:]+loop[:1])) % 2 == 1

def planar(loops):
    """Constrained triangles, preserving grain, inlay edges and counters."""
    vs, es = [], []
    for loop in loops:
        n, m = len(vs), len(loop)
        es.extend((n+i, n+(i+1)%m) for i in range(m))
        vs.extend(map(Vector,loop))
    pts, _, faces, *_ = delaunay_2d_cdt(vs, es, [], 0, .0001, False)
    assert len(pts) == len(vs), "intersecting pen strokes"
    for indices in faces:
        tri = [pts[i] for i in indices]
        mid = sum(tri,Vector((0,0)))/3
        if inside(mid, loops[0]):
            yield tri, mid

class Piece:
    def __init__(self):
        self.verts, self.faces, self.slots, self.indices = [], [], [], {}

    def point(self, p):
        key = tuple(round(c, 4) for c in p)
        if key not in self.indices:
            self.indices[key] = len(self.verts)
            self.verts.append(tuple(c*.001 for c in key))
        return self.indices[key]

    def face(self, loop, mat):
        self.faces.append([self.point(p) for p in loop])
        self.slots.append(mat)

    def band(self, a, b, mat):
        assert len(a) == len(b)
        for i in range(len(a)):
            self.face((a[i-1], a[i], b[i], b[i-1]), mat)

    def build(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.verts, [], self.faces)
        for m in mats:
            mesh.materials.append(m)
        for face, idx in zip(mesh.polygons, self.slots):
            face.material_index = idx
        mesh.update()
        bm = bmesh.new()
        bm.from_mesh(mesh)
        assert all(e.is_manifold for e in bm.edges), name
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        assert bm.calc_volume(signed=True)>0
        bm.to_mesh(mesh)
        bm.free()
        ob = bpy.data.objects.new(name, mesh)
        group.objects.link(ob)
        ob.location.x = shift
        return ob

def block():
    piece = Piece()
    prev = None
    # Tenon, shadow line, burnished bead and chamfered foot.
    for w,d,c,z,mat in [
        (109,40,9,0,NUT),(112,43,11,3,OAK),(112,43,11,9,NUT),
        (108,39,9,13,OAK),(104,35,9,13,SHADE),(104,35,9,16,BRASS),
        (107,38,10,17,OAK),(107,38,10,21,NUT),(102,33,9,26,OAK),
        (99,30,9,26,SHADE),(99,30,9,30,NUT),(96,27,9,33,OAK)]:
        ring = [(x,y,z) for x,y in [(w-c,-d),(w,-d+c),(w,d-c),(w-c,d),
                (-w+c,d),(-w,d-c),(-w,-d+c),(-w+c,-d)]]
        if prev:
            piece.band(prev,ring,mat)
        else:
            piece.face(ring,mat)
        prev = ring
    piece.face(prev,NUT)
    return piece.build("Chamfered oak foot")

def grain():
    # Slim, tapering changes of wood colour are part of the surface itself,
    # not decals or offset coplanar faces.
    patterns = [
        [(57,43),(60,69),(57,94),(58,68)],
        [(72,49),(70,67),(74,93),(71,84),(68,67)],
        [(80,77),(81,99),(78,114),(79,100)],
        [(53,85),(56,120),(53,138),(54,119)],
        [(61,110),(65,128),(62,151),(63,130)],
        [(70,137),(73,152),(67,177),(70,154)],
        [(77,128),(81,144),(79,161),(79,145)],
        [(56,158),(58,173),(54,187)],
    ]
    for s in [-1,1]:
        for j,g in enumerate(patterns):
            yield [(x*s, z+((j+1)%4)*s) for x,z in g]

def tablet(digit):
    piece = Piece()
    piece.band([(x,-10,z) for x,z in PROFILE],[(x,10,z) for x,z in PROFILE], NUT)
    glyph = [(x,CENTRE+z) for x,z in DIGITS[digit]]
    loops = [glyph]
    if digit == 4:
        loops.append([(x,CENTRE+z) for x,z in COUNTER])
    cut = [inset(path, -2.25 if i == 0 else 2.25) for i,path in enumerate(loops)]
    streaks = list(grain())
    for s in [-1,1]:
        def project(path, d):
            return [(s*x,-s*d,z) for x,z in path]
        old = project(PROFILE,10)
        for dx,depth,key in [(4,14,OAK),(9,14,NUT),(10.5,12,SHADE),
                             (13,12,BRASS),(15,FACE,SHADE)]:
            field = inset(PROFILE,dx)
            new = project(field,depth)
            piece.band(old,new,key)
            old = new
        for tri,mid in planar([field,cut[0]] + streaks):
            if inside(mid,cut[0]):
                continue
            shade = next((SHADE if j%3 else OAK
                          for j,stroke in enumerate(streaks) if inside(mid,stroke)),NUT)
            piece.face(project(tri, FACE),shade)
        for a,b in zip(cut,loops):
            piece.band(project(a,FACE),project(b,CUT),SHADE)
        for tri,mid in planar(loops):
            if len(loops) == 1 or not inside(mid,loops[1]):
                piece.face(project(tri,CUT), LIME)
        if len(loops)>1:
            piece.face(project(cut[1],FACE),NUT)
    return piece.build("Hand-cut walnut " + str(digit))

def tack(x,s):
    piece = Piece()
    old = None
    for radius,depth,key in [(9,10,SHADE),(9,12,SHADE),(7.5,12,BRASS),(4,15,BRASS)]:
        ring = [(x+r*radius,-s*depth,CENTRE+h*radius)
                for r,h in [(0,-1.45),(1,0),(0,1.45),(-1,0)]]
        if old:
            piece.band(old,ring,key)
        else:
            piece.face(ring,key)
        old = ring
    piece.face(old,BRASS)
    return piece.build("Brass diamond")

def studio():
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != 'VIEW_3D':
                continue
            space = area.spaces.active
            space.overlay.show_overlays = False
            space.shading.color_type = 'MATERIAL'
            space.shading.show_cavity = True
            space.shading.cavity_type = 'BOTH'
            v = space.region_3d
            v.view_location = (0,0,.113)
            v.view_distance = 1.08
            v.view_rotation = Vector((-.15,1,-.2)).to_track_quat('-Z','Y')
            v.view_perspective = 'ORTHO'

def joined(name, parts):
    data = bpy.data.meshes.new(name)
    bm = bmesh.new()
    for ob in parts:
        bm.from_mesh(ob.data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    assert all(e.is_manifold for e in bm.edges)
    assert min(f.calc_area() for f in bm.faces)>1e-11
    for m in mats:
        data.materials.append(m)
    bm.to_mesh(data)
    bm.free()
    ob = bpy.data.objects.new(name,data)
    scene.collection.objects.link(ob)
    return ob

def verify(path,digit):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(path),use_anim=False)
    bpy.context.view_layer.update()
    ob, = bpy.context.scene.objects
    assert ob.type == "MESH" and ob.matrix_world.translation.length < 1e-6
    coords = [ob.matrix_world @ p.co for p in ob.data.vertices]
    low = [round(min(v[j] for v in coords),6) for j in range(3)]
    high = [round(max(v[j] for v in coords),6) for j in range(3)]
    assert low == [-.112,-.043,0] and high == [.112,.043,.225], (low,high)
    faces = ob.data.polygons
    assert all(len(p.vertices)==3 for p in faces)
    tree = BVHTree.FromPolygons(coords,[p.vertices[:] for p in faces],all_triangles=True)
    samples = 0
    # Cast through the reimported FBX from BOTH directions. Check glyph interior
    # against the drawing, its real recess, the intact field and the counter.
    for s in [-1,1]:
        for x in range(-50,52,3):
            for z in range(-69,70,3):
                pt = (x+.247,z+.319)
                p,n,idx,d = tree.ray_cast((s*pt[0]*.001,-s*.10,(CENTRE+pt[1])*.001),(0,s,0))
                key = ob.data.materials[faces[idx].material_index].name
                want = inside(pt,DIGITS[digit]) and not (digit == 4 and inside(pt,COUNTER))
                assert want == key.endswith(PALETTE[LIME]), (digit,s,pt,key)
                assert n.y*s<0
                if want:
                    assert abs(d-.092)<1e-6
                elif key.endswith(PALETTE[NUT]):
                    assert abs(d-.089)<1e-6
                samples += 1
    print("TABLE", digit, low, high, len(faces), "triangles;",samples, "rays PASS", flush=True)

def preview(directory):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    s = bpy.context.scene
    s.world = bpy.data.worlds.new("Studio")
    s.world.color = (.078,.074,.067)
    for i in DIGITS:
        bpy.ops.wm.fbx_import(filepath=str(directory/("TablePlaque%d.fbx"%i)),use_anim=False)
        ob = bpy.context.selected_objects[0]
        ob.location.x = (i-2.5)*.258
    bpy.ops.mesh.primitive_plane_add(size=20.0,location=(0,0,-.0001))
    floor = bpy.context.object
    m = bpy.data.materials.new("Surface")
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.097,.063,.042,1)
    floor.data.materials.append(m)
    s.camera = bpy.data.objects.new("Camera",bpy.data.cameras.new("Camera"))
    s.collection.objects.link(s.camera)
    target = Vector((0,0,.112))
    s.camera.location = target + Vector((.34,-2,.40))
    s.camera.rotation_euler = (target-s.camera.location).to_track_quat('-Z','Y').to_euler()
    s.camera.data.type = "ORTHO"
    s.camera.data.ortho_scale = 1.125
    for pos,w,size,hue in [
        ((-.48,-.76,.75),16,.68,(1,.88,.74)),
        ((.72,-.35,.42),7,.48,(.79,.88,1)),
        ((.15,.44,.52),14,.42,(1,.70,.43))]:
        source = bpy.data.lights.new('Softbox','AREA')
        lamp = bpy.data.objects.new('Softbox',source)
        s.collection.objects.link(lamp)
        lamp.location = pos
        lamp.rotation_euler = (target-lamp.location).to_track_quat('-Z','Y').to_euler()
        source.energy,source.size,source.color = w,size,hue
    s.render.resolution_x = 1432
    s.render.resolution_y = 436
    s.render.resolution_percentage = 100
    s.render.engine = 'CYCLES'
    s.render.threads_mode = 'FIXED'
    s.render.threads = 4
    s.cycles.samples = 6
    s.cycles.max_bounces = 2
    s.cycles.use_denoising = True
    PREVIEW.mkdir(exist_ok=True,parents=True)
    s.render.filepath = str(PREVIEW/"TablePlaques.png")
    bpy.ops.render.render(write_still=True)

groups = []
for digit in DIGITS:
    group = bpy.data.collections.new("TablePlaque%d"%digit)
    scene.collection.children.link(group)
    shift = (digit-2.5)*.258
    parts = [block(), tablet(digit)] + [tack(x,s) for s in (-1,1) for x in (-72,72)]
    groups.append((group.name,parts))

with tempfile.TemporaryDirectory(prefix='tavern-numbers-') as work:
    tmp = Path(work)
    studio()
    bpy.ops.wm.save_as_mainfile(filepath=str(tmp/"TablePlaques.blend"),compress=True,copy=True)
    for name,parts in groups:
        ob = joined(name,parts)
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        bpy.context.view_layer.update()
        bpy.ops.export_scene.fbx(filepath=str(tmp/(name+".fbx")),use_selection=True,
            object_types={'MESH'},axis_forward='-Z',axis_up='Y',
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',
            bake_space_transform=True,bake_anim=False,add_leaf_bones=False,
            mesh_smooth_type='OFF',use_custom_props=False)
    for digit in DIGITS:
        verify(tmp/("TablePlaque%d.fbx"%digit),digit)
    EXPORT.mkdir(parents=True,exist_ok=True)
    shutil.copyfile(tmp/"TablePlaques.blend",SOURCE/"TablePlaques.blend")
    for path in tmp.glob("*.fbx"):
        shutil.copyfile(path,EXPORT/path.name)
    if PREVIEW:
        preview(tmp)
