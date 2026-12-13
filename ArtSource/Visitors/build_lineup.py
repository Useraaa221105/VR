"""Build the tavern visitor review scene from the actual Unity FBX exports."""
from pathlib import Path
import math
import re
import sys
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / "ArtSource/Visitors"
ART = ROOT / "Assets/Game/Tavern/Art/Visitors/Resources/PodzVisitorArt"
HALL = ROOT / "Assets/Game/Tavern/Art/Hall/Props/Resources/PodzHallArt"

def linear(v):
    return v / 12.92 if v < .04045 else ((v + .055) / 1.055) ** 2.4

def rgb(hex):
    return tuple(linear(int(hex[i:i+2], 16)/255) for i in (0,2,4))+(1,)

def material(name, hex, metallic=0, rough=.75):
    c = rgb(hex)
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = c
    mat.use_nodes = True
    bs = mat.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = c
    bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metallic
    return mat

def collection(name, scene=None):
    col = bpy.data.collections.new(name)
    (scene or bpy.context.scene).collection.children.link(col)
    return col

def relink(obj, col):
    if col not in obj.users_collection:
        col.objects.link(obj)
    for old in tuple(obj.users_collection):
        if old != col:
            old.objects.unlink(obj)

NEW_ROSTER = "--new-roster" in sys.argv
MatCache={}
def importer(path, col, position, angle=0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path), use_custom_normals=True)
    imported = set(bpy.data.objects) - before
    if not any(o.type == "MESH" for o in imported):
        raise ValueError(f"{path} imported no meshes.")
    root = bpy.data.objects.new(path.stem, None)
    col.objects.link(root)
    for obj in imported:
        relink(obj, col)
        if obj.parent not in imported:
            pose = obj.matrix_world.copy()
            obj.parent = root
            obj.matrix_world = pose
        if obj.type != "MESH":
            continue
        for slot in obj.material_slots:
            orig = slot.material
            if orig is None:
                continue
            found = re.search(r"_([a-fA-F0-9]{6})(?:\.\d+)?$", orig.name)
            if found:
                name = orig.name.split(".")[0]
                if name not in MatCache:
                    roles = "brass bronze gold steel copper iron silver clasp buckle ring".split()
                    metal = .44 if any(role in name.lower() for role in roles) else 0.
                    MatCache[name] = material(name+"_preview", found[1], metal, .44 if metal else .68)
                slot.material = MatCache[name]
    root.location = position
    root.rotation_euler.z = math.radians(angle)
    return root

def box(col, name, pos, size, mat, bevel=.02):
    bpy.ops.mesh.primitive_cube_add(size=1, location=pos)
    obj = bpy.context.object
    obj.name = name; obj.dimensions = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(mat)
    if bevel:
        mod=obj.modifiers.new("Soft highlights","BEVEL"); mod.width=bevel; mod.segments=3
        obj.modifiers.new("Stable normals","WEIGHTED_NORMAL")
    relink(obj,col)
    return obj

def plaque(col, text, pos, size, mat):
    curve=bpy.data.curves.new(text,"FONT")
    curve.body=text
    curve.size=size; curve.align_x="CENTER"; curve.space_character=1.11
    obj=bpy.data.objects.new(text,curve); col.objects.link(obj)
    obj.location=pos
    obj.rotation_euler.x = math.radians(90)
    obj.data.materials.append(mat)
    return obj

def aim(obj, pt):
    obj.rotation_euler=(Vector(pt)-obj.location).to_track_quat("-Z","Y").to_euler()

def light(col, name, pos, target, energy, size, color):
    data=bpy.data.lights.new(name,type="AREA")
    data.energy=energy; data.shape="DISK"; data.size=size; data.color=color
    obj=bpy.data.objects.new(name,data);col.objects.link(obj);obj.location=pos;aim(obj,target)


def pose_track(group, yaw, walk):
    """Make an editable short motion study, independent of the Unity runtime."""
    bpy.context.view_layer.update()
    nodes = {o.name.split(".")[0]:o for o in group.children_recursive if o.type=="MESH"}
    room = group.users_collection[0]
    def pivot(key, parent):
        mesh = nodes.get(key)
        if mesh is None:
            return None
        bpy.context.view_layer.update()
        at = mesh.matrix_world.translation.copy()
        world = mesh.matrix_world.copy()
        handle = bpy.data.objects.new(key+" | motion",None)
        room.objects.link(handle); handle.parent=parent
        handle.location=parent.matrix_world.inverted() @ at
        handle.empty_display_size=.035
        bpy.context.view_layer.update()
        mesh.parent=handle;mesh.matrix_world=world
        return handle
    torso=pivot("UpperBody", group) or (pivot("Body",group) if walk else None)
    head=pivot("Head", torso or group)
    strum=pivot("Strum", torso or group) if not walk else None
    arms=[pivot(key,torso or group) for key in ("ArmL","ArmR")] if walk else []
    legs=[pivot(key,group) for key in ("LegL","LegR")] if walk else []
    length=32 if walk else 120
    hip=max((h.location.z for h in legs if h is not None),default=.88)
    leg_rest=[h.location.copy() if h else None for h in legs]
    for f in range(1,length+2,2 if walk else 5):
        t=(f-1)/length*math.tau
        if torso is not None:
            a,b,c = (1.25*math.sin(2*t), 1.6*math.sin(t), 2.*math.sin(t)) if walk else (1.5*math.sin(t), 1.1*math.sin(t), .95*math.sin(t+.15*yaw))
            torso.rotation_euler = tuple(math.radians(x) for x in (a,b,c))
            torso.keyframe_insert("rotation_euler", frame=f)
        if head is not None:
            a,b,c=(1.2*math.sin(2*t),.9*math.sin(t),1.5*math.sin(t)) if walk else (2.5*math.sin(2*t),1.9*math.sin(t),7.*math.sin(t+.13*yaw))
            head.rotation_euler = tuple(math.radians(x) for x in (a,b,c))
            head.keyframe_insert("rotation_euler", frame=f)
        if strum is not None:
            strum.rotation_euler.x=math.radians(2.6*math.sin(5*t))
            strum.keyframe_insert("rotation_euler",frame=f)
        for i, handle in enumerate(arms):
            if handle:
                handle.rotation_euler.x=math.radians((-1 if i==0 else 1)*13*math.sin(t))
                handle.keyframe_insert("rotation_euler",frame=f)
        if legs and all(legs):
            swing=math.radians(21*math.sin(t))
            group.location.z=-hip*(1-math.cos(swing))
            group.keyframe_insert("location",frame=f)
        for i, handle in enumerate(legs):
            if handle:
                sign=1 if i==0 else -1
                handle.rotation_euler.x=math.radians(sign*21*math.sin(t))
                handle.location=leg_rest[i]+Vector((0,0,.045*max(0, sign*math.cos(t))))
                handle.keyframe_insert("rotation_euler",frame=f)
                handle.keyframe_insert("location",frame=f)
    return length


def setup(scene, walk):
    root = collection("Studio | lights, backdrop, and camera",scene)
    ground=material("Backdrop | blackberry", "302B39", rough=.89)
    board=material("Walnut | display plinths", "4C2B28", rough=.63)
    edge=material("Bronze | fine rim", "A87743", .38, .54)
    ink=material("Parchment | names", "E7CCA1", rough=.54)
    muted=material("Parchment | subtitles", "C49B70", rough=.63)
    box(root,"Backdrop", (0,0,-.221), (200,200,.02),ground,0)
    names=[("Orc","ORC","THE CARAVANEER"),("Goblin","GOBLIN","THE PEDDLER"),
           ("Dwarf","DWARF","THE TINKERER"),("Elf","ELF","THE HERBALIST")]
    if NEW_ROSTER:
        names=[("Witch","WITCH","THE APOTHECARY"),("Pirate","PIRATE","THE SEA CAPTAIN"),
               ("Bard","BARD","THE LUTE PLAYER"),("Scout","SCOUT","THE CARTOGRAPHER")]
    scene.render.fps=24; scene.frame_end=32 if walk else 120
    for i,(name,title,sub) in enumerate(names):
        x=(i-1.5)*1.42
        rot = (-11, 9, -8, 11)[i]
        col=collection(title+" | "+sub.title(),scene)
        figure=importer(ART/(name+("Walk" if walk else "")+".fbx"), col,(x,0,0),rot)
        if NEW_ROSTER:
            pose_track(figure,rot,walk)
        if not walk:
            chair=importer(HALL/"HallChair.fbx",col,(x,0,0),rot)
            chair.scale.x=1.22
        box(root, title+" base", (x,0,-.112), (1.31,1.56,.197), board,.027)
        box(root, title+" rim", (x,0,-.036), (1.314,1.57,.019), edge,.006)
        box(root, title+" top", (x,0,-.011), (1.305,1.55,.022), board,.006)
        plaque(root,title,(x,-.789,-.10),.091,ink)
        plaque(root,sub,(x,-.791,-.167),.040,muted)
    cam_data=bpy.data.cameras.new("Framed lineup")
    cam_data.type="ORTHO";cam_data.ortho_scale=6.55
    cam=bpy.data.objects.new("Framed lineup",cam_data);root.objects.link(cam)
    cam.location=(.14,-9.5,2.84 if not walk else 3.20)
    aim(cam,(0,0,.68 if not walk else .88))
    scene.camera=cam
    light(root,"Warm key",(-3.5,-4.6,5.3),(0,0,.86),1030,4.7,(1.,.81,.65))
    light(root,"Cool fill",(4.6,-4.0,3.0),(0,0,.8),560,4.5,(.69,.80,1.))
    light(root,"Gold rim",(1.2,4.0,5.5),(0,0,.85),1460,5.4,(1.,.73,.49))
    light(root,"Face bounce",(0,-5.0,1.8),(0,0,1.0),160,5.0,(1.,.92,.83))
    scene.world=bpy.data.worlds.new(scene.name+" ambient")
    scene.world.use_nodes=True
    scene.world.node_tree.nodes.get("Background").inputs[0].default_value=(.18,.19,.24,1)
    scene.world.node_tree.nodes.get("Background").inputs[1].default_value=.29
    scene.render.engine="CYCLES";scene.cycles.samples=14;scene.cycles.use_denoising=True
    scene.render.resolution_x=2400;scene.render.resolution_y=1140 if not walk else 1290
    scene.view_settings.view_transform="AgX"
    scene.render.image_settings.file_format="PNG"
    scene.frame_set(1)
    bpy.ops.object.select_all(action="DESELECT")

bpy.ops.wm.read_factory_settings(use_empty=True)
seated=bpy.context.scene;seated.name="01 - At the tavern table"
setup(seated,False)
standing=bpy.data.scenes.new("02 - On their feet")
bpy.context.window.scene=standing
setup(standing,True)
bpy.context.window.scene=seated
for area in bpy.context.screen.areas:
    if area.type=="VIEW_3D":
        space=area.spaces.active
        space.shading.color_type="MATERIAL"
        space.shading.show_shadows=True
        space.shading.show_cavity=True
        space.shading.cavity_type="BOTH"
        space.overlay.show_overlays=False
        space.region_3d.view_perspective="CAMERA"
        space.region_3d.view_camera_zoom=12.0
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/("Tavern Visitors II.blend" if NEW_ROSTER else "Tavern Visitors.blend")))
if "--preview" in sys.argv:
    seated.render.filepath=str(SOURCE/("Tavern Visitor Lineup II.png" if NEW_ROSTER else "Tavern Visitor Lineup.png"))
    bpy.ops.render.render(write_still=True)