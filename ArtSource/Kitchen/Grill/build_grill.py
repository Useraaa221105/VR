"""The wheatsheaf hearth: a low, counter-set iron grill for the VR tavern.

Rebuild from the repository with Blender 5.3:
  blender -b --factory-startup --python-exit-code 1 -P build_grill.py
Append -- --preview to render the FBX in the system temp directory.
Dimensions below are in mm. The sole is on the counter, the bars finish at
40 mm, and everything including handles fits the original 500 x 450 mm box.
The decorated edge faces -Y. The editable file keeps the castings, handles,
charcoal and trivet separate. Only one static mesh goes to the game.
"""
import math
import random
import sys
import tempfile
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Use a fresh Blender background process, not an open scene.")
HERE = Path(__file__).resolve().parent
DEST = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/Grill/Resources/PodzKitchenArt"
NAME = "KitchenGrill"
# Use authored orange and gold albedo: the runtime Lit template does not
# guarantee a shader variant with emission enabled in every player build.
SOOT, IRON, EDGE, WOOD, BRASS, CINDER, EMBER, CORE = range(8)
PALETTE = [
    ("Grill_Soot_211F28", .10, .78), ("Grill_Wrought_42444E", .36, .56),
    ("Grill_Peened_777B85", .45, .44), ("Grill_Walnut_83412A", .02, .68),
    ("Grill_Brass_DBA052", .43, .40), ("Grill_Crust_922E1D", 0, .86),
    ("Grill_CinderOrange_FF661E", 0, .85), ("Grill_Amber_FFD15B", 0, .75)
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


def slab(part, x, y, w, d, c, bottom, top, color, bevel=0, bevel_color=None):
    rows = [rim(w/2, d/2, c, h, x, y) for h in (bottom, top-bevel)]
    sides = [color]
    if bevel:
        rows.append(rim(w/2-bevel, d/2-bevel, c*.8, top, x, y))
        sides.append(color if bevel_color is None else bevel_color)
    loft(part, rows, sides, (color, color))


def stud(part, x, y, z, r):
    def ring(rad, h):
        return [(x+rad*math.cos(i*math.pi/3), y+rad*math.sin(i*math.pi/3), h)
                for i in range(6)]
    loft(part, [ring(r, z), ring(r, z+1.65), ring(r*.69, z+2.95)],
         [WOOD, BRASS], (WOOD, BRASS))


def pan():
    # A single folded profile: swept foot, oven band, lipped rolled channel,
    # thin brass wire, shadow line and open firebox. The sole is not coplanar
    # with the wooden countertop except its hidden downward-facing foot.
    p = "01 | Cast iron pan"
    profile = [(208, 216, 26, 0), (211, 219, 27, 3), (211, 219, 27, 6),
               (215, 223, 27, 10), (215, 223, 27, 26), (217, 225, 28, 28),
               (217, 225, 28, 31), (214, 222, 26, 34), (212, 220, 25, 34),
               (210, 218, 24, 34), (200, 200, 22, 34), (197, 197, 21, 31),
               (197, 197, 21, 11), (193, 193, 19, 7)]
    loft(p, [rim(*s) for s in profile],
         [IRON, SOOT, IRON, SOOT, IRON, IRON, EDGE, IRON, BRASS, IRON, SOOT, SOOT, CINDER],
         (SOOT, CINDER))
    # Rolled over corner guards. These stop below the tops of the grate bars.
    for dx in (-1, 1):
        for dy in (-1, 1):
            corner = [(166, 221), (189, 221), (213, 197),
                      (213, 172), (203, 172), (199, 187), (181, 206), (166, 208)]
            def cap(h):
                return [(a*dx, b*dy, h) for a, b in corner]
            loft(p, [cap(33), cap(35.5)], [SOOT], (IRON, EDGE))
            stud(p, 191*dx, 200*dy, 35, 6.3)
    # Indented-looking draught slots with a glimmer of charcoal behind the lip.
    for x in (-151, -112, -73, 73, 112, 151):
        rings = [[(x-w, y, l), (x+w, y, l), (x+w, y, h), (x-w, y, h)]
                 for y, w, l, h in [(-222.8, 14.5, 12, 22), (-224.5, 13, 13, 21),
                                     (-224.5, 11, 14, 19.5), (-224.2, 8.5, 15, 17.5)]]
        loft(p, rings, [IRON, IRON, SOOT], (SOOT, EMBER))
    for dx in (-1, 1):
        for y in (-145, -92, 92, 145):
            stud(p, 206*dx, y, 33.5, 4.4)
        for x in (55, 145):
            stud(p, dx*x, 209, 33.5, 4.4)


def handles():
    # Paired open lug handles, walnut grips and turned ferrules.
    for sign, side in [(-1, "Left"), (1, "Right")]:
        p = "02 | " + side + " grip"
        for end in (-1, 1):
            slab(p, 230*sign, end*78, 38, 17, 5, 12, 31, IRON, 2, EDGE)
            stud(p, sign*239, end*78, 30.9, 4.9)
        def lathe(y, r):
            return [(239*sign+r*math.cos(i*math.tau/10), y,
                     22-r*math.sin(i*math.tau/10)) for i in range(10)]
        half = [(14, 10.5), (43, 9.25), (47, 9.25), (59, 9.25), (61, 11), (67, 11), (73, 9)]
        colors = [WOOD, BRASS, WOOD, BRASS, BRASS, IRON]
        bars = [lathe(-y, r) for y, r in reversed(half)] + [lathe(y, r) for y, r in half]
        loft(p, bars, colors[::-1]+[WOOD]+colors, (IRON, IRON))


def badge():
    p = "03 | Hearthmark"
    slab(p, 0, -206, 78, 32, 11, 30, 36, SOOT, 1.6, BRASS)
    # Wheat ears identifying the cook's guild, inlaid in the black front tab.
    def inlay(path, mat):
        loft(p, [[(x, -206+y, z) for x, y in path] for z in (35.5, 37.1)],
             [mat], (mat, mat))
    inlay([(-1.2, -12), (1.2, -12), (1.2, 3), (3.6, 7.5),
           (0, 13.8), (-3.6, 7.5), (-1.2, 3)], BRASS)
    for sign in (-1, 1):
        for y in (-9, -2, 5):
            inlay([(sign*x, y+a) for x, a in
                   [(2, 0), (8, .3), (13, 6.5), (6.6, 5)]], BRASS)
        stud(p, 27*sign, -206, 35.8, 3.65)


def bed():
    p = "04 | Live coals"
    rng = random.Random(93017)
    # Layered, irregular split charcoal. The glowing surface is a single closed
    # sheet below the charcoal islands, never see-through at glancing angles.
    slab(p, 0, 0, 395, 395, 22, 6, 10, EMBER)
    for row in range(7):
        for col in range(8):
            x = (col-3.5)*48 + rng.uniform(-4, 4)
            y = (row-3)*54 + rng.uniform(-5, 5)
            r = rng.uniform(22, 28)
            n = rng.choice((5, 6, 7))
            a0 = rng.random()*math.tau
            poly = [(r*rng.uniform(.81, 1.17)*math.cos(a0+i*math.tau/n),
                     r*rng.uniform(.96, 1.22)*math.sin(a0+i*math.tau/n))
                    for i in range(n)]
            z = rng.uniform(16, 23)
            scale = rng.uniform(.37, .79)
            drift = rng.uniform(-3, 3)
            low = [(x+a, y+b, 8.5) for a, b in poly]
            mid = [(x+a*.94, y+b*.94, z-4+rng.uniform(-1, 1)) for a, b in poly]
            high = [(x+a*scale+drift, y+b*scale, z) for a, b in poly]
            heat = rng.random() - .28*(x*x+y*y)/53000
            ring = CORE if heat > .2 else EMBER
            shade = CINDER if heat > .39 else SOOT
            # Warm broken edges, cooler coal crusts, a few white-hot splits.
            facets = [rng.choice((shade, shade, EMBER if heat > .08 else CINDER))
                      for _ in range(n)]
            loft(p, [low, mid, high], [ring, facets], (CINDER, shade))
    for i in range(18):
        x = rng.uniform(-163, 163)
        y = rng.uniform(-171, 171)
        poly = [(x-6, y-4), (x+4, y-6), (x+10, y+2), (x-4, y+4)]
        loft(p, [[(a, b, 9) for a, b in poly],
                 [(x+.52*(a-x), y+.4*(b-y), 23.8) for a, b in poly]],
             [EMBER], (CINDER, CORE))


def grate():
    p = "05 | Forged trivet"
    # Two annealed ties sit just under the bars. The raised flat contact is
    # exactly the physical 940 mm station height after the 900 mm counter.
    for y in (-117, 117):
        slab(p, 0, y, 399, 10, 1, 24.5, 29.5, SOOT, 1, IRON)
    for i in range(-6, 7):
        x = i*29.5
        # Forged rectangular bars; broken edges light up even on the shadow side.
        # Widened by 2 mm in the tenons at both ends.
        def section(y, w, z):
            return [(x+a, y, h) for a, h in
                    [(-w, 28), (-w, z-2), (-w+2, z), (w-2, z), (w, z-2), (w, 28)]]
        a = -193 if abs(i) <= 1 else -206
        rows = [section(a, 8.2, 36), section(a+6, 7.2, 40),
                section(197, 7.2, 40), section(205, 8.2, 36)]
        side = [SOOT, EDGE, IRON, EDGE, SOOT, SOOT]
        loft(p, rows, [IRON, side, IRON], (SOOT, SOOT))


def make_mesh(key, sections):
    vs, fs, cs = [], [], []
    for verts, faces, indices in sections:
        offset = len(vs)
        vs.extend(verts)
        fs.extend(tuple(i+offset for i in f) for f in faces)
        cs.extend(indices)
    data = bpy.data.meshes.new(key)
    data.from_pydata(vs, [], fs)
    for m in mats:
        data.materials.append(m)
    for face, slot in zip(data.polygons, cs):
        face.material_index = slot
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
    pan()
    handles()
    badge()
    bed()
    grate()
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
                view.region_3d.view_location = (0, 0, .02)
                view.region_3d.view_distance = .83
                view.region_3d.view_rotation = Vector((-.32, 1, -.89)).to_track_quat("-Z", "Y")
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(NAME+".blend")), compress=True)
    bpy.ops.object.select_all(action="DESELECT")
    obj = make_mesh(NAME, parts.values())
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
    obj, = bpy.context.scene.objects
    assert obj.type == "MESH" and obj.name == NAME and obj.location.length < .00001
    pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
    bounds = [tuple(round(fn(p[i] for p in pts), 6) for i in range(3)) for fn in (min, max)]
    assert bounds == [(-.25, -.225, 0.), (.25, .225, .04)], bounds
    indices = {p.material_index for p in obj.data.polygons}
    assert len(indices) == len(PALETTE)
    assert {m.name for m in obj.data.materials} == {item[0] for item in PALETTE}
    assert all(len(f.vertices) == 3 and f.area > 1e-10 for f in obj.data.polygons)
    assert len(obj.data.polygons) < 5500, len(obj.data.polygons)
    # All thirteen contact faces run through the middle of the cooking zone.
    for i in range(-6, 7):
        top = [p for p in pts if abs(p.x-i*.0295) < .006 and abs(p.z-.04) < 1e-5]
        assert len(top) >= 4 and min(p.y for p in top) < -.18 and max(p.y for p in top) > .19
    print("GRILL_OK", bounds, len(obj.data.polygons), "triangles", len(indices), "slots", flush=True)
    return obj


def preview(obj):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 10
    scene.cycles.max_bounces = 3
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 960, 760
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(Path(tempfile.gettempdir())/"Podz_KitchenGrill_Preview.png")
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.color = (.39, .41, .49)
    bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, -.0003))
    counter = bpy.data.materials.new("Counter")
    counter.diffuse_color = (.21, .082, .034, 1)
    if not counter.node_tree:
        counter.use_nodes = True
    counter.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = counter.diffuse_color
    bpy.context.object.data.materials.append(counter)
    target = Vector((0, 0, .022))
    bpy.ops.object.camera_add(location=(.48, -1.1, 1.1))
    camera = scene.camera = bpy.context.object
    camera.rotation_euler = (target-camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = .79
    for loc, watts, color, size in [((-.42, -.56, .85), 17, (1, .81, .58), .75),
                                     ((.68, .22, .67), 12, (.68, .80, 1), .84),
                                     ((-.32, .75, .4), 5, (1., .64, .51), .72)]:
        bpy.ops.object.light_add(type="AREA", location=loc)
        o = bpy.context.object
        o.rotation_euler = (target-o.location).to_track_quat("-Z", "Y").to_euler()
        o.data.energy, o.data.color, o.data.size = watts, color, size
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    import shutil
    with tempfile.TemporaryDirectory(prefix="PodzGrill_") as tmp:
        file = Path(tmp)/(NAME+".fbx")
        build(file)
        grill = verify(file)
        DEST.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(file, DEST/file.name)
        if "--preview" in sys.argv:
            preview(grill)
