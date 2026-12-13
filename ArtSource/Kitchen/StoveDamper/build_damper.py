"""The Firebird • forged intake damper for the two tavern cooking stoves.

Run in a fresh Blender 5.3 background process:
  blender -b --factory-startup --python-exit-code 1 -P build_damper.py
Add -- --preview for a studio view in the OS temporary folder. No fonts,
external textures or dependencies. The Blender file keeps each casting and
each inlay editable. The game file has only two mesh nodes: Body and Rotor.

Dimensions in the drawing functions are mm. Shared pivot: panel centre on
the back plane; local front -Y, up +Z. Both stoves use a Panel-local mount
(-.18, .70, .019) with yaw 180 degrees. Relative to this rotated Unity mount,
turn the Rotor about +Z by (40 * heat - 60) degrees at settings 0 to 3.
"""
import math
import sys
import tempfile
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector, Matrix

if not bpy.app.background:
    raise RuntimeError("Use a fresh Blender background process, not an open scene.")
HERE = Path(__file__).resolve().parent
DEST = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/StoveDamper/Resources/PodzKitchenArt"
NAME = "StoveDamper"
SOOT, IRON, STEEL, BRONZE, GOLD, BONE, SCARLET, FIRE = range(8)
PALETTE = [
    ("Vent_Soot_201E26", .10, .76), ("Vent_Forge_454352", .34, .54),
    ("Vent_Edge_83818A", .34, .47), ("Vent_Bronze_8D4827", .40, .45),
    ("Vent_Brass_E9AC50", .42, .39), ("Vent_Ivory_FFF0C9", .04, .52),
    ("Vent_Cinnabar_DF3820", .07, .60), ("Vent_Fire_FF841D", .06, .54)
]
parts = {}
mats = []


def init():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'


def palette():
    def linear(t):
        x = int(t, 16) / 255
        return x / 12.92 if x <= .04045 else ((x+.055)/1.055)**2.4
    for name, metal, rough in PALETTE:
        m = bpy.data.materials.new(name)
        key = name[-6:]
        c = [linear(key[i:i+2]) for i in (0, 2, 4)] + [1.]
        m.diffuse_color = c
        m.metallic, m.roughness = metal, rough
        if not m.node_tree:
            m.use_nodes = True
        p = m.node_tree.nodes["Principled BSDF"].inputs
        p["Base Color"].default_value = c
        p["Metallic"].default_value = metal
        p["Roughness"].default_value = rough
        mats.append(m)


def loft(part, rings, colors, ends=None):
    """Connect ordered rings. A color array per span paints individual facets."""
    vs, fs, cs = parts.setdefault(part, ([], [], []))
    count = len(rings[0])
    start = len(vs)
    for ring in rings:
        assert len(ring) == count
        vs.extend(tuple(c * .001 for c in pt) for pt in ring)
    closed = ends is None
    assert len(colors) == len(rings) - (not closed)
    for n, color in enumerate(colors):
        i, j = start+n*count, start+(n+1) % len(rings)*count
        for k in range(count):
            h = (k+1) % count
            fs.append((i+k, i+h, j+h, j+k))
            cs.append(color if isinstance(color, int) else color[k])
    if not closed:
        fs.extend((tuple(reversed(range(start, start+count))),
                   tuple(range(len(vs)-count, len(vs)))))
        cs.extend(ends)


def rim(x, y, cut, z, ox=0, oy=0):
    return [(a+ox, b+oy, z) for a, b in
            [(-x+cut, -y), (x-cut, -y), (x, -y+cut), (x, y-cut),
             (x-cut, y), (-x+cut, y), (-x, y-cut), (-x, -y+cut)]]


def front(x, y, z, w, h, c):
    # Horizontal front-panel loop rather than a horizontal tabletop loop.
    return [(a, y, b) for a, b, _ in rim(w*.5, h*.5, c, 0, x, z)]


def panel(p, x, z, w, h, c, back, face, color, bevel=0, edge=None):
    rings = [front(x, y, z, w, h, c) for y in (back, face+bevel)]
    colors = [color]
    if bevel:
        rings.append(front(x, face, z, w-2*bevel, h-2*bevel, c*.78))
        colors.append(color if edge is None else edge)
    loft(p, rings, colors, (color, color))


def peg(p, x, y, z, r):
    def ring(pos, radius):
        return [(x+radius*math.cos(i*math.pi/3), pos, z+radius*math.sin(i*math.pi/3))
                for i in range(6)]
    loft(p, [ring(y+.25, r), ring(y-1.9, r), ring(y-3.6, r*.72)],
         [BRONZE, GOLD], (BRONZE, GOLD))



def cut(p, poly, back, face, color, side=None):
    rings = [[(x, -d, z) for x, z in poly] for d in (back, face)]
    loft(p, rings, [color if side is None else side], (color, color))


def turn(p, profile, bands, caps=None, n=24, cx=0, cz=0, phase=0):
    rings = [[(cx+r*math.cos(phase+math.tau*i/n), -d, cz+r*math.sin(phase+math.tau*i/n))
              for i in range(n)] for r, d in profile]
    loft(p, rings, bands, caps)


def radial(deg, radius):
    a = math.radians(deg)
    return math.sin(a)*radius, math.cos(a)*radius


def segment(p, start, end, r1, r2, depth, color, steps=4):
    angles = [start+(end-start)*i/steps for i in range(steps+1)]
    path = [radial(a, r1) for a in angles]+[radial(a, r2) for a in reversed(angles)]
    cut(p, path, depth-1.4, depth, color, BRONZE)


def chassis():
    p = "Body | Peened backplate"
    panel(p, 0, 0, 300, 138, 18, 0, -11, IRON, 3, STEEL)
    panel(p, 0, 0, 288, 127, 14, -10, -13, BRONZE, 1.6, GOLD)
    panel(p, 0, 0, 282, 121, 13, -12.4, -14, IRON)
    # Hand-forged tabs and their captive brass hex heads.
    for s in (-1, 1):
        for h in (-1, 1):
            x, z = s*131, h*49
            turn(p, [(8, 13.5), (8, 15), (7.3, 15.9)], [SOOT, STEEL],
                 (SOOT, SOOT), n=8, cx=x, cz=z, phase=math.pi/8)
            peg(p, x, -15.9, z, 5.6)
            x = s*82
            cut(p, [(x-11, z), (x, z+4), (x+11, z), (x, z-4)], 13.8, 15, GOLD, BRONZE)
    p = "Body | Firebird enamel"
    # A nested fire relief in a stepped heater-shaped escutcheon.
    x = -103
    crest = [(-29,26), (-13,34), (0,43), (13,34), (29,26), (29,-13),
             (23,-25), (11,-35), (0,-42), (-11,-35), (-23,-25), (-29,-13)]
    for size, back, face, color in [(1.1,13.3,16,SOOT), (1,15.7,18,GOLD), (.91,17.7,19,SOOT)]:
        cut(p, [(x+u*size, v*size) for u, v in crest], back, face, color, BRONZE)
    fire = [(-1,-27), (-13,-23), (-21,-12), (-21,-2), (-16,11), (-11,4),
            (-6,12), (-8,28), (3,21), (11,8), (12,1), (18,8), (22,-4),
            (18,-17), (10,-24)]
    heart = [(-1,-23), (-10,-17), (-12,-9), (-8,-1), (-6,-7),
             (1,2), (1,14), (9,4), (14,-8), (10,-17), (5,-21)]
    spark = [(-5,-19), (-5,-14), (2,-4), (7,-14), (6,-18), (1,-21)]
    for outline, face, color in [(fire,21,SCARLET), (heart,22.4,FIRE), (spark,23.6,BONE)]:
        cut(p, [(x+u, v) for u,v in outline], face-2.2, face, color, BRONZE)
    p = "Body | Recessed intake"
    # Four true, angled folded slats in front of a blackened cavity.
    panel(p, 103, 0, 64, 84, 11, -13.3, -17.5, BRONZE, 1.7, STEEL)
    panel(p, 103, 0, 56, 77, 9, -16.8, -18.5, SOOT)
    for j in range(4):
        h = 28-j*17
        depth = 21.2
        w = 22 if j in (0, 3) else 26
        path = [(-18, 5), (-depth, 4.4), (-25, -1.5), (-25, -4.7),
                (-23.6,-6), (-19.3,-2), (-18,-2)]
        rings = [[(103+a, d, h+offset) for d, offset in path] for a in (-w, w)]
        loft(p, rings, [[STEEL, IRON, STEEL, BRONZE, SOOT, IRON, SOOT]], (IRON, IRON))


def numeral(p, number, x, z):
    # Outlined by hand, not a baked font. Open counters and chunky stems
    # deliberately retain their shape on the smaller cauldron's oblique panel.
    paths = [
        None,
        [(-6,4), (0,10), (3,10), (3,-6), (7,-6), (7,-10), (-6,-10),
         (-6,-6), (-1,-6), (-1,4), (-4,1)],
        [(-7,5), (-3,10), (4,10), (7,7), (7,1), (-2,-6),
         (7,-6), (7,-10), (-7,-10), (-7,-5), (3,3), (3,5), (2,6),
         (-1,6), (-4,3)],
        [(-7,10), (4,10), (7,7), (7,2), (5,.2), (7,-2), (7,-7), (4,-10),
         (-7,-10), (-7,-6), (2,-6), (3,-5), (3,-3), (2,-2), (-4,-2),
         (-4,2), (2,2), (3,3), (3,5), (2,6), (-7,6)]
    ]
    if number == 0:
        rings = [front(x, -d, z, w, h, c) for d,w,h,c in
                 [(19.5,14,20,4), (22.6,14,20,4), (22.6,6.2,12,2), (19.5,6.2,12,2)]]
        loft(p, rings, [BRONZE,BONE,BRONZE,IRON])
    else:
        cut(p, [(x+u,z+v) for u,v in paths[number]], 19.5, 22.6, BONE, BRONZE)


def dial():
    p = "Body | Scalloped dial seat"
    turn(p, [(63,9), (67.6,12), (67.6,17), (66.3,19), (63.8,21), (62.4,21), (61.6,20)],
         [SOOT, IRON, STEEL, BRONZE, GOLD, BRONZE], (IRON, SOOT), n=36)
    # The dark hot-cold arc circles the spindle but remains stationary.
    p = "Body | Four settings"
    for index, tint in enumerate((STEEL, GOLD, FIRE, SCARLET)):
        a = index*40-60
        segment(p, a-18, a+18, 34, 39.5, 21.1, tint, 5)
        x,z = radial(a,51.4)
        numeral(p,index,x,z)
    for a in (-97, -119, -141, -163, 163, 141, 119, 97):
        segment(p, a-7, a+7, 42, 56, 21, IRON, 2)
        segment(p, a-5, a+5, 44.5, 55, 21.5, SOOT, 2)
    # Flush bronze stop below the wheel. Orientation is indexed to the numbers.
    peg(p, 0, -20, -50, 5.0)
    p = "Body | Spindle bearing"
    turn(p, [(33,19), (33,21), (30,23.2), (25.5,23.2), (24,21),
             (24,19)], [IRON, BRONZE, GOLD, BRONZE, IRON, IRON], n=24)
    turn(p, [(11,18), (11,29)], [IRON], (IRON, IRON), n=12)


def rotor():
    p = "Rotor | Handwheel"
    # Deep grip and shallow dial edge. Only the ivory point reaches the arc.
    turn(p, [(25,24), (28.4,26), (28.4,30), (27,32.4), (23,33.5), (21,32)],
         [IRON, BRONZE, GOLD, BRONZE, IRON], (IRON, SOOT), n=24)
    p = "Rotor | Pointer"
    outline = [(-10,16),(-7,28),(0,39),(7,28),(10,16)]
    cut(p,outline,25.4,33.2,GOLD,BRONZE)
    cut(p,[(-5.8,23.4),(0,38.8),(5.8,23.4)],32.7,34.5,BONE)
    # A cast thumb bar with flared stops and red glazed ceramic in the grip.
    p = "Rotor | Brass grip"
    dims = [(30,26,39,6), (36,28,40,6), (40,24,38,6), (45,21,40,5),
            (48,23,43,5), (52,23,43,5), (56,21,40,5), (65,19,37,5), (67.4,14,33,4)]
    rings = [front(0, -d, -.8, w, h, c) for d,w,h,c in dims]
    loft(p, rings, [BRONZE,GOLD,BRONZE,GOLD,GOLD,BRONZE,SCARLET,GOLD], (IRON,BRONZE))
    # Centreline remains visible at 0..60 degree inclinations.
    panel(p,0,1.2,5.8,26,2,-67.05,-68,BONE)


def make_mesh(key, sections):
    vs, fs, cs = [], [], []
    for verts, faces, indices in sections:
        offset = len(vs)
        vs.extend(verts)
        fs.extend(tuple(i+offset for i in f) for f in faces)
        cs.extend(indices)
    data = bpy.data.meshes.new(key)
    data.from_pydata(vs, [], fs)
    used = sorted(set(cs))
    for index in used:
        data.materials.append(mats[index])
    for face, slot in zip(data.polygons, cs):
        face.material_index = used.index(slot)
    assert not data.validate(verbose=True), key
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges), key
    assert all(f.calc_area() > 1e-10 for f in bm.faces), key
    bm.to_mesh(data)
    bm.free()
    data.update()
    obj = bpy.data.objects.new(key, data)
    bpy.context.collection.objects.link(obj)
    return obj



def build(out):
    init()
    palette()
    chassis()
    dial()
    rotor()
    for name, elements in parts.items():
        make_mesh(name, [elements])
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                view = area.spaces.active
                view.shading.color_type = "MATERIAL"
                view.shading.show_cavity = True
                view.shading.cavity_type = 'WORLD'
                view.overlay.show_overlays = False
                view.region_3d.view_location = (0, -.014, 0)
                view.region_3d.view_distance = .4
                view.region_3d.view_rotation = Vector((-.19, 1, -.14)).to_track_quat("-Z", "Y")
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(NAME+".blend")), compress=True)
    bpy.ops.object.select_all(action="DESELECT")
    for key in ("Body","Rotor"):
        obj = make_mesh(key,[data for name,data in parts.items() if name.startswith(key)])
        obj.select_set(True)
        bpy.context.view_layer.objects.active = obj
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(out), use_selection=True, object_types={"MESH"},
        global_scale=1., apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_mesh_modifiers=True,
        mesh_smooth_type="FACE", use_triangles=True, add_leaf_bones=False, bake_anim=False,
        path_mode='STRIP', use_custom_props=False)


def verify(out):
    init()
    bpy.ops.import_scene.fbx(filepath=str(out), use_image_search=False, use_anim=False)
    nodes = {obj.name:obj for obj in bpy.context.scene.objects}
    assert set(nodes)=={"Body","Rotor"}, nodes
    union = []
    tris = 0
    for name, obj in nodes.items():
        assert obj.type=="MESH" and obj.location.length<.00001 and obj.parent is None
        points = [obj.matrix_world@v.co for v in obj.data.vertices]
        union.extend(points)
        assert all(len(f.vertices)==3 and f.area>1e-10 for f in obj.data.polygons)
        slots = len(obj.data.materials)
        assert len({p.material_index for p in obj.data.polygons}) == slots
        tris += len(obj.data.polygons)
        print("DAMPER_MESH", name, len(obj.data.polygons), "triangles", slots, "slots", flush=True)
        if name=="Rotor":
            assert max(math.hypot(p.x,p.z) for p in points) < .03901
            assert min(-p.y for p in points) > .0239
            # Only the fixed axle may intersect the wheel. All raised letters
            # sit outside radius 39 mm, and the bearing stops short at 23.2 mm.
            original=obj.matrix_world.copy()
            print("DAMPER_ORIENTATION", tuple(obj.rotation_euler), tuple(obj.scale), flush=True)
            peak=max(points,key=lambda p:p.z)
            vertex=original.inverted()@peak
            for a in range(-60,61):
                obj.matrix_world=Matrix.Rotation(math.radians(a),4,'Y')@original
                bpy.context.view_layer.update()
                tip=obj.matrix_world@vertex
                x,z=radial(a,.039)
                assert abs(tip.x-x)+abs(tip.z-z)<1e-5, (a, tip,x,z)
            obj.matrix_world=original
            bpy.context.view_layer.update()
    bounds = [tuple(round(fn(p[i] for p in union),6) for i in range(3)) for fn in (min,max)]
    assert bounds==[(-.15,-.068,-.069),(.15,0.,.069)],bounds
    assert tris < 6000,tris
    assert {m.name for obj in nodes.values() for m in obj.data.materials} == {spec[0] for spec in PALETTE}
    print("DAMPER_OK", bounds, tris, "triangles, 121 sweep positions", flush=True)
    return nodes


def preview(nodes):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 7
    scene.cycles.max_bounces = 3
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 1050, 610
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(Path(tempfile.gettempdir())/"Podz_Damper_Preview.png")
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.color = (.42, .43, .52)
    nodes["Rotor"].matrix_world = Matrix.Rotation(math.radians(20),4,'Y') @ nodes["Rotor"].matrix_world
    bpy.ops.mesh.primitive_cube_add(location=(0,.017,0))
    backing=bpy.context.object
    backing.scale=(.40,.016,.24)
    wood=bpy.data.materials.new("Studio walnut")
    if not wood.node_tree:
        wood.use_nodes=True
    wood.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value=(.136,.047,.019,1)
    backing.data.materials.append(wood)
    target=Vector((0,-.02,0))
    bpy.ops.object.camera_add(location=(.12,-.84,.22))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=.377
    for loc, watts, color, size in [((-.31,-.53,.47),8.5,(1,.84,.61),.48),
                                     ((.42,-.25,.3),5.5,(.7,.81,1),.34),
                                     ((.01,-.56,-.13),2.6,(1,.78,.56),.52)]:
        bpy.ops.object.light_add(type="AREA", location=loc)
        o=bpy.context.object
        o.rotation_euler=(target-o.location).to_track_quat("-Z","Y").to_euler()
        o.data.energy,o.data.color,o.data.size=watts,color,size
    bpy.ops.render.render(write_still=True)


if __name__=="__main__":
    import shutil
    with tempfile.TemporaryDirectory(prefix="PodzDamper_") as tmp:
        file=Path(tmp)/(NAME+".fbx")
        build(file)
        nodes=verify(file)
        DEST.mkdir(parents=True,exist_ok=True)
        shutil.copyfile(file,DEST/file.name)
        if "--preview" in sys.argv:
            preview(nodes)
