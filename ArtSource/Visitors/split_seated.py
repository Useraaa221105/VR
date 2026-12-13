"""Post-export the original four seeded patrons for procedural seated motion.

Run after their individual build scripts: blender -b --python split_seated.py
Use -- --check for a read-only check. The .blend is the source of joint membership;
FBX triangle corners are never cut, approximated, or regenerated from primitives.
"""
from collections import defaultdict
from pathlib import Path
from tempfile import TemporaryDirectory
import shutil
import sys

import bpy
from mathutils import Vector
from mathutils.kdtree import KDTree

HERE = Path(__file__).resolve().parent
ART = HERE.parents[1] / "Assets/Game/Tavern/Art/Visitors/Resources/PodzVisitorArt"
# Contact plane (z=.46) and neck sockets, in Blender metres.
NECK = {"Dwarf": (0, -.007, .914), "Orc": (0, -.028, 1.115),
        "Goblin": (0, -.064, .832), "Elf": (0, -.031, 1.133)}
LOWER, TORSO, HEAD = "LowerBody", "UpperBody", "Head"
EXPECTED = {LOWER, TORSO, HEAD}
PIVOTS = {LOWER: (0, 0, 0), TORSO: (0, 0, .46)}


def membership(name):
    """Tag authored objects (and the dwarf's named vertex groups), not height slices."""
    bpy.ops.wm.open_mainfile(filepath=str(HERE / (name + ".blend")), load_ui=False)
    points = []
    if name == "Dwarf":
        dwarf = bpy.data.objects["Dwarf"]
        split = dwarf.vertex_groups["Head and ears"].index
        for vertex in dwarf.data.vertices:
            assert len(vertex.groups) == 1
            idx = vertex.groups[0].group
            label = dwarf.vertex_groups[idx].name
            part = LOWER if label.startswith(("Boot.", "Breeches.")) else HEAD if idx >= split else TORSO
            # Source display offsets +/-0.48 are not part of the exported geometry.
            points.append((vertex.co.copy(), part))
    else:
        if name == "Goblin":
            objects = bpy.data.collections["Goblin"].all_objects
        elif name == "Orc":
            objects = next(c.all_objects for c in bpy.data.collections if c.name.startswith("01 "))
        else:
            objects = bpy.context.scene.objects
        for obj in objects:
            if obj.type != "MESH":
                continue
            if name == "Orc":
                layer = obj.users_collection[0].name
                part = (HEAD if layer.startswith(("Head ", "Barber ")) else
                        LOWER if layer.startswith("Leg ") or obj.name == "Seat" else TORSO)
            elif obj.name.startswith("Leg"):
                part = LOWER
            else:
                group = int(obj.name[:2])
                part = HEAD if (group >= 7 if name == "Elf" else 10 <= group <= 19) else TORSO
            # Local matrix deliberately ignores Goblin's shifted source display parent.
            points.extend((obj.matrix_local @ v.co, part) for v in obj.data.vertices)
    kdtree = KDTree(len(points))
    for i, (point, part) in enumerate(points):
        kdtree.insert(point, i)
    kdtree.balance()

    def get(point):
        _, index, delta = kdtree.find(point)
        if delta > 1e-5:
            raise ValueError(f"{name}: vertex differs from source by {delta} m")
        return points[index][1]
    return get


def read(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False, use_image_search=False,
                             use_custom_normals=True, mtl_name_collision_mode="REFERENCE_EXISTING")
    bpy.context.view_layer.update()
    return list(bpy.context.selected_objects)


def partition(name, obj, assign):
    original = obj.data
    vertices = [obj.matrix_world @ v.co for v in original.vertices]
    classes = [assign(v) for v in vertices]
    chunks = defaultdict(list)
    for face in original.polygons:
        parts = {classes[i] for i in face.vertices}
        assert len(parts) == 1, (name, "split across an authored seam", face.index, parts)
        chunks[parts.pop()].append(face)
    assert set(chunks) == EXPECTED
    normals = obj.matrix_world.to_3x3().inverted().transposed()
    result = []
    for part, faces in chunks.items():
        pivot = Vector(NECK[name] if part == HEAD else PIVOTS[part])
        indices = sorted({i for face in faces for i in face.vertices})
        remap = {v: i for i, v in enumerate(indices)}
        mesh = bpy.data.meshes.new(part + "Mesh")
        mesh.from_pydata([vertices[i] - pivot for i in indices], [],
                         [[remap[i] for i in f.vertices] for f in faces])
        indices = sorted({face.material_index for face in faces})
        for i in indices:
            mesh.materials.append(original.materials[i])
        slot = {v: i for i, v in enumerate(indices)}
        for dst, src in zip(mesh.polygons, faces):
            dst.material_index = slot[src.material_index]
            dst.use_smooth = src.use_smooth
        if original.has_custom_normals:
            mesh.normals_split_custom_set([(normals @ original.corner_normals[i].vector).normalized()
                                           for f in faces for i in f.loop_indices])
        result_obj = bpy.data.objects.new(part, mesh)
        result_obj.location = pivot
        bpy.context.scene.collection.objects.link(result_obj)
        result.append(result_obj)
    bpy.context.view_layer.update()
    return result


def triangles(objects):
    # Compare all material-labelled triangle corners, not just an aggregate AABB.
    for mesh in objects:
        points = [mesh.matrix_world @ v.co for v in mesh.data.vertices]
        mats = [m.name for m in mesh.data.materials]
        for face in mesh.data.polygons:
            assert len(face.vertices) == 3
            yield mats[face.material_index], tuple(points[i] for i in face.vertices)


def compare(before, after):
    # Stable IDs for coincident triangle corners, validated within 10 microns.
    old = list(before)
    xyz = list(dict.fromkeys(tuple(point) for _, points in old for point in points))
    tree = KDTree(len(xyz))
    for i, point in enumerate(xyz):
        tree.insert(point, i)
    tree.balance()

    def ordered(triangles):
        result = []
        for material, triangle in triangles:
            raw = []
            for point in triangle:
                _, idx, error = tree.find(point)
                assert error < 1.e-5, (material, point, error)
                raw.append(idx)
            # Cyclic ordering preserves face orientation.
            result.append((material, min(tuple(raw[j:] + raw[:j]) for j in range(3))))
        return sorted(result)
    assert ordered(old) == ordered(after), "FBX topology, winding, or assigned colors changed"


def export(objects, path):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
                             add_leaf_bones=False, bake_anim=False, use_custom_props=False)


def report(name, objects):
    assert {obj.name for obj in objects} == EXPECTED
    for obj in objects:
        expected = NECK[name] if obj.name == HEAD else PIVOTS[obj.name]
        assert (obj.matrix_world.translation - Vector(expected)).length < 1.e-5
    points = [o.matrix_world @ v.co for o in objects for v in o.data.vertices]
    bounds = [tuple(round(f(p[i] for p in points), 5) for i in range(3)) for f in (min, max)]
    print(f"{name}: {sum(len(o.data.polygons) for o in objects)} triangles, bounds {bounds}, "
          f"pieces {[(o.name, len(o.data.polygons)) for o in objects]}", flush=True)


def update(name, temp):
    assign = membership(name)
    src = ART / (name + ".fbx")
    originals = read(src)
    if {obj.name for obj in originals} == EXPECTED:
        for obj in originals:
            assert all(assign(obj.matrix_world @ v.co) == obj.name for v in obj.data.vertices)
        report(name, originals)
        return None
    assert len(originals) == 1 and originals[0].type == "MESH", name
    before = list(triangles(originals))
    parts = partition(name, originals[0], assign)
    path = temp / src.name
    export(parts, path)
    result = read(path)
    compare(before, triangles(result))
    report(name, result)
    return path


if __name__ == "__main__":
    with TemporaryDirectory(prefix="podz-seat-") as scratch:
        paths = [update(name, Path(scratch)) for name in NECK]
        if "--check" not in sys.argv:
            for path in paths:
                if path:
                    shutil.copyfile(path, ART / path.name)
        print("Verified all four seated models.", flush=True)
