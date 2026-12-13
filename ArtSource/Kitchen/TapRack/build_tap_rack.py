"""Three-tap brewhouse cabinet and inset drip plates for the VR tavern.

  blender -b --factory-startup --python-exit-code 1 -P build_tap_rack.py
Add -- --preview for a test image in the OS temp directory. If the companion
tap FBXs are present, they are attached ONLY after export, in the preview.
The separate editable objects become a single FBX with seven palette slots.
No labels, taps, colliders, cameras or lights in the mesh. Runtime owns those.

Coordinates in the generator are millimetres. Pivot at counter level below
the middle valve on the front plane of the guard. Front: -Y, up: +Z.
Mounts at x = -390, 0, 390, y = 0, z = 500. Sign faces at y = -22,
z = 697.5. Insets under the spouts at y = -247, just 2 mm above the counter.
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
DEST = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/TapRack/Resources/PodzKitchenArt"
NAME = "KitchenTapRack"
X = (-390, 0, 390)
UMBER, WALNUT, OAK, IRON, EDGE, BRONZE, GOLD = range(7)
PALETTE = [
    ("TapRack_Umber_422519", .02, .75), ("TapRack_Walnut_743B25", .02, .66),
    ("TapRack_Oak_995833", .01, .66), ("TapRack_Iron_262431", .35, .61),
    ("TapRack_Pewter_76737B", .43, .46), ("TapRack_Bronze_914327", .38, .50),
    ("TapRack_Brass_E1A54D", .43, .43)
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


def cabinet():
    p = "01 | Walnut shell"
    slab(p, 0, 175, 1168, 338, 4, 200, 725, UMBER, 3)
    # The tap flanges bed into these stave faces by two millimetres. Narrow
    # reveals, cut ends and small grain scars; no brick-like repeated tile.
    for k, center in enumerate(X):
        p = "02 | Staves " + str(k+1)
        for j in range(5):
            x = center + (j-2)*73
            color = OAK if (j+k*2) % 3 != 1 else WALNUT
            panel(p, x, 435, 72.4, 460, 4, 10, 0, color, 1.4, WALNUT if color == OAK else UMBER)
            if j not in (0, 4):
                continue
            # Tapered inlaid grain outside both the badge and its mounting plate.
            rng = random.Random(4551+k*10+j)
            for _ in range(3):
                z = rng.uniform(285, 588)
                length = rng.uniform(38, 110)
                a = x+rng.uniform(-26, 26)
                outline = [(a, z-length*.5), (a+1, z-1.5), (a+2.5, z+length*.5), (a-1.4, z+6)]
                rows = [[(xx, y, zz) for xx, zz in outline] for y in (.6, -.75)]
                stroke = WALNUT if color == OAK else UMBER
                loft(p, rows, [stroke], (stroke, stroke))
    # Iron uprights share the chamfered corners with the main case.
    p = "03 | Iron hoops and brass keepers"
    for x in (-572, -195, 195, 572):
        panel(p, x, 435, 31, 459, 6, 13, -10, IRON, 2.4, EDGE)
        panel(p, x, 430, 11, 294, 5, -9, -11, BRONZE, 1.4, GOLD)
        for z in (241, 617):
            panel(p, x, z, 22, 45, 8, -9, -13, BRONZE, 2, GOLD)
            peg(p, x, -13, z, 6.8)
        panel(p, x, 431, 23, 36, 10, -9, -13, IRON, 1.6, GOLD)
        peg(p, x, -13, 431, 5.2)
    # Staggered widths prevent coincident side faces. Keep all mouldings out
    # of the valve area (z=210..660, |x - mount| <= 103).
    slab(p, 0, 166, 1176, 350, 8, 200, 209, WALNUT, 2, OAK)
    slab(p, 0, 163, 1176, 354, 8, 664, 730, UMBER, 4, OAK)
    for side in (-1, 1):
        for y in (55, 279):
            slab(p, side*582, y, 10, 32, 3, 211, 664, IRON, 1.5, EDGE)
    # The three text baselines are placed by Kitchen.BuildTaps at the same
    # height. A plain 328 x 47 mm face keeps the ivory type easy to see.
    p = "04 | Sign frames"
    for x in X:
        panel(p, x, 697.5, 371, 61, 11, -9, -20, GOLD, 2.1, BRONZE)
        panel(p, x, 697.5, 364, 54, 10, -19, -22, IRON, 1.2)
        for side in (-1, 1):
            peg(p, x+side*171, -22, 697.5, 4.2)


def grates():
    for idx, x in enumerate(X):
        p = "05 | Flush grate " + str(idx+1)
        y = -247
        slab(p, x, y, 208, 164, 19, -1, 1.1, BRONZE, .55, GOLD)
        slab(p, x, y, 198, 154, 16, .5, 1.42, IRON)
        for j in range(-6, 7):
            h = 125 if abs(j) == 6 else 139
            slab(p, x+j*14.6, y, 8.5, h, 3, .75, 2, EDGE)
        for side in (-1, 1):
            slab(p, x+side*95, y, 5, 74, 2, .6, 1.9, GOLD)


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
    cabinet()
    grates()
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
                view.region_3d.view_location = (0, .03, .39)
                view.region_3d.view_distance = 1.82
                view.region_3d.view_rotation = Vector((-.29, 1, -.26)).to_track_quat("-Z", "Y")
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
    assert bounds == [(-.588, -.329, -.001), (.588, .344, .730)], bounds
    indices = {p.material_index for p in obj.data.polygons}
    assert len(indices) == len(PALETTE)
    assert {m.name for m in obj.data.materials} == {item[0] for item in PALETTE}
    assert all(len(f.vertices) == 3 and f.area > 1e-10 for f in obj.data.polygons)
    assert len(obj.data.polygons) < 5500, len(obj.data.polygons)
    for x in X:
        # Front face unobstructed at valve disks and relief badges. Check every
        # vertex under every outlet, not just the centre of the drain.
        region = [p for p in pts if abs(p.x-x*.001) <= .1031]
        mount = [p for p in region if .2091 < p.z < .6639]
        assert mount and min(p.y for p in mount) > -.0001
        assert abs(max(p.z for p in region if p.y < -.13) - .002) < .0001
        assert min(p.y for p in region if p.z > .66) > -.0225
    print("RACK_OK", bounds, len(obj.data.polygons), "triangles", len(indices), "slots", flush=True)
    return obj


def preview(obj):
    tap_dir = DEST.parents[2] / "WallTaps/Resources/PodzKitchenArt"
    for x, key in zip(X, ("TapWater", "TapAle", "TapStout")):
        f = tap_dir/(key+".fbx")
        if f.exists():
            bpy.ops.object.select_all(action="DESELECT")
            bpy.ops.import_scene.fbx(filepath=str(f), use_image_search=False, use_anim=False)
            for part in bpy.context.selected_objects:
                if not part.parent:
                    part.location += Vector((x*.001, -.002, .50))
    # Narrow backing and wooden counter approximate the cabinet's mounting
    # surfaces. These temporary preview objects do not belong to the FBX.
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 7
    scene.cycles.max_bounces = 3
    scene.cycles.use_denoising = True
    scene.render.resolution_x, scene.render.resolution_y = 1080, 740
    scene.render.resolution_percentage = 100
    scene.render.filepath = str(Path(tempfile.gettempdir())/"Podz_TapRack_Preview.png")
    scene.world = bpy.data.worlds.new("Studio")
    scene.world.color = (.41, .43, .51)
    for pos, scale, name in [((0, 0, -.1), (2, 2, .1), "TapRack_Oak_995833"),
                              ((0, .174, .0998), (2, .174, .0998), "TapRack_Umber_422519")]:
        bpy.ops.mesh.primitive_cube_add(location=pos)
        c = bpy.context.object
        c.scale = scale
        c.data.materials.append(bpy.data.materials.get(name))
    target = Vector((0, .035, .37))
    bpy.ops.object.camera_add(location=(.47, -2.7, 1.46))
    camera = scene.camera = bpy.context.object
    camera.rotation_euler = (target-camera.location).to_track_quat("-Z", "Y").to_euler()
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 1.61
    for loc, watts, color, size in [((-.6, -1.05, 1.65), 57, (1, .81, .58), .91),
                                     ((1.4, -.4, 1.1), 32, (.65, .8, 1), .97),
                                     ((-.38, .75, 1.8), 23, (1., .64, .51), .82)]:
        bpy.ops.object.light_add(type="AREA", location=loc)
        o = bpy.context.object
        o.rotation_euler = (target-o.location).to_track_quat("-Z", "Y").to_euler()
        o.data.energy, o.data.color, o.data.size = watts, color, size
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    import shutil
    with tempfile.TemporaryDirectory(prefix="PodzTaps_") as tmp:
        file = Path(tmp)/(NAME+".fbx")
        build(file)
        rack = verify(file)
        DEST.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(file, DEST/file.name)
        if "--preview" in sys.argv:
            preview(rack)
