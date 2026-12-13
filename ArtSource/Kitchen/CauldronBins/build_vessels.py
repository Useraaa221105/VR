"""Blender 5.3: kitchen vessels in metres. Run in a *background* session only:
  blender -b --factory-startup --python-exit-code 1 -P build_vessels.py
Add -- --preview to render a studio contact sheet of the reimported FBX models.
Only files in this folder and the corresponding CauldronBins art folder are written.
"""
import sys
from pathlib import Path
from math import sin, cos, pi, tau
import bpy
import bmesh
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Use blender -b; this builder resets its own background scene.")
HERE = Path(__file__).resolve().parent
ART = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/CauldronBins/Resources/PodzKitchenArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
# Artist-facing names retain a literal sRGB swatch for runtime material remapping.
PALETTE = {
    "Soot":   ("1C1E26", .14, .84),
    "Forge":  ("39404C", .36, .57),
    "Pewter": ("626E78", .39, .48),
    "Bronze": ("955936", .36, .53),
    "Brass":  ("E1AA57", .44, .40),
    "Walnut": ("79432B", .00, .78),
    "Oak":    ("A46238", .00, .76),
}
D,I,H,B,G,W,T = PALETTE
sections = {}
mats = {}


def clean():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0
    sections.clear()
    mats.clear()


def lin(s):
    def convert(n):
        c = int(n, 16) / 255
        return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4
    return tuple(convert(s[i:i+2]) for i in (0,2,4)) + (1.0,)


def material(k):
    if k not in mats:
        hexcode, metal, rough = PALETTE[k]
        m = bpy.data.materials.new("K_" + k + "_" + hexcode)
        m.diffuse_color = lin(hexcode)
        m.metallic, m.roughness = metal, rough
        if not m.use_nodes:
            m.use_nodes = True
        p = m.node_tree.nodes.get("Principled BSDF")
        p.inputs["Base Color"].default_value = lin(hexcode)
        p.inputs["Metallic"].default_value = metal
        p.inputs["Roughness"].default_value = rough
        mats[k] = m
    return mats[k]


def direction(a):
    return X*cos(a) + Y*sin(a)


def loft(name, rings, colors, caps=None):
    """Join cross sections CCW about the line of travel. No caps -> cyclic profile."""
    vertices, faces, pigments = sections.setdefault(name, ([], [], []))
    n = len(rings[0])
    start = len(vertices)
    for ring in rings:
        assert len(ring) == n
        vertices.extend(ring)
    assert len(colors) == len(rings) - (caps is not None)
    for j, c in enumerate(colors):
        l, u = start+j*n, start+(j+1)%len(rings)*n
        for i in range(n):
            k = (i+1) % n
            faces.append((l+i, l+k, u+k, u+i))
            pigments.append(c if isinstance(c, str) else c[i])
    if caps is not None:
        faces.extend([tuple(reversed(range(start, start+n))),
                      tuple(range(len(vertices)-n, len(vertices)))])
        pigments.extend(caps)


def turn(name, profile, colors, caps=None, n=24, center=O, axis=Z, up=X, ratio=1, phase=0):
    u, v = up.normalized(), axis.normalized().cross(up).normalized()
    assert abs(axis.dot(u)) < .0001
    vectors = [u*cos(tau*i/n+phase) + v*(ratio*sin(tau*i/n+phase)) for i in range(n)]
    loft(name, [[center + axis*z + w*r for w in vectors] for r,z in profile], colors, caps)


def sweep(name, path, colors, up, n=6, cap=I):
    rings = []
    for i, (p,r) in enumerate(path):
        w = (path[min(i+1,len(path)-1)][0] - path[max(0,i-1)][0]).normalized()
        side = w.cross(up).normalized()
        vert = side.cross(w)
        rings.append([p + (vert*cos(tau*j/n) + side*sin(tau*j/n))*r for j in range(n)])
    loft(name, rings, colors, (cap,cap))


def pin(name, a, r, z, s, metal=G, count=6, stretch=1):
    d = direction(a)
    turn(name, [(s,-.004),(s,.003),(.71*s,.0065)], [B if metal==G else I, metal],
         (I,metal), count, d*r+Z*z, d, Z, stretch)


def band(name, r, z, width, highlight, body, n=24, inner=.022, bevel=.006, phase=0):
    # Chamfered metal strap centered at z.
    lo, hi = z-width/2, z+width/2
    turn(name, [(r-inner,lo),(r-bevel,lo),(r,lo+bevel),(r,hi-bevel),(r-bevel,hi),
                (r-inner,hi)], [D,body,body,highlight,body,D], n=n, phase=phase)


def kettle():
    # Local floor is the top of the stove. 0.585 -> soup, 0.640 -> target rim.
    turn("01 | Hammered shell", [
        (.116,.190),(.198,.212),(.281,.266),(.339,.345),(.360,.425),
        (.358,.473),(.344,.535),(.349,.585),(.370,.595),(.377,.604),
        (.377,.624),(.365,.640),(.320,.640),(.314,.626),(.314,.560),
        (.323,.469),(.319,.411),(.301,.351),(.258,.297),(.177,.252),(.118,.241)],
        [D,D,I,I,I,I,I,D,H,I,H,H,I,D,D,D,D,D,D,D], (D,D))
    band("02 | Lip fillet", .355,.565,.018,G,B,inner=.015,bevel=.005)
    band("03 | Belly guard", .371,.434,.068,H,I,inner=.020)
    for a in [tau*i/8 for i in range(8)]:
        pin("04 | Lozenge bosses",a,.370,.434,.039,H,4,1.25)
        pin("04 | Lozenge bosses",a,.376,.434,.023,G,4,1.20)
        for side in (-1,1):
            pin("04 | Lozenge bosses",a+side*.185,.368,.434,.009,G)
    for i in range(4):
        d = direction(tau*(i+.5)/4)
        label = f"05 | Foot {i+1}"
        turn(label, [(.041,.000),(.050,.010),(.049,.024),(.036,.041)],
             [D,H,I], (D,I), 8, d*.259)
        rings = []
        for r,z,sz in [(.259,.032,.033),(.252,.078,.027),(.228,.151,.021),
                       (.234,.202,.030),(.257,.253,.040),(.285,.279,.033)]:
            rings.append([d*r+Z*z+direction(tau*j/8)*sz for j in range(8)])
        loft(label,rings,[I,I,H,I,I],(D,I))
        turn(label, [(.031,.051),(.035,.056),(.034,.071),(.029,.075)],
             [B,B,G], (I,I), 8, d*.255)
    for side in (-1,1):
        def p(x,y,z):
            return X*(side*x)+Y*y+Z*z
        label = "06 | Handle " + ("L" if side==-1 else "R")
        path = [(p(.313,-.085,.535),.021),(p(.379,-.099,.554),.022),
                (p(.421,-.091,.567),.020),(p(.447,-.065,.576),.018),
                (p(.447,.065,.576),.018),(p(.421,.091,.567),.020),
                (p(.379,.099,.554),.022),(p(.313,.085,.535),.021)]
        sweep(label,path,[I,H,H,I,H,H,I],Z,8)
        turn(label, [(.024,-.067),(.028,-.062),(.028,-.049),(.024,-.045),
                     (.024,.045),(.028,.049),(.028,.062),(.024,.067)],
             [B,G,B,W,B,G,B],(B,B),8,p(.447,0,.576),Y,Z)
        for sign in (-1,1):
            a = (0 if side==1 else pi) + sign*.25
            d = direction(a)
            turn(label, [(.039,-.018),(.043,.005),(.035,.018)],
                 [I,H],(I,I),8,d*.344+Z*.545,d,Z)
            turn(label, [(.011,0),(.011,.007),(.008,.010)],
                 [B,G],(I,G),6,d*.352+Z*.58)

def staves():
    # Cooped oak bucket; beveled stave edges leave dark seams over the inner liner.
    n = 16
    turn("01 | Pitch liner", [(.162,.010),(.171,.026),(.215,.593),(.207,.604),
                              (.202,.592),(.160,.052),(.143,.038)],
         [D,D,D,D,D,D],(D,D),n=n,phase=pi/n)
    for i in range(n):
        a = tau*i/n
        shade = T if i%5 in (0,2,4) else W
        d, side = direction(a), direction(a+pi/2)
        label = "02 | Oak staves"
        rings = []
        for z,r in [(.022,.183),(.596,.225)]:
            w = r*.191
            rings.append([d*x + side*y + Z*z for x,y in
                         [(r-.018,-w*.93),(r-.006,-w),(r,-w+.005),
                          (r,w-.005),(r-.006,w),(r-.018,w*.93)]])
        loft(label,rings,[[W,W,shade,W,W,D]],(W,T))
        # Tapered natural grain cuts on the broad face, irregular lengths per stave.
        def grain(z,y):
            return d*(.183 + .042*(z-.022)/.574) + side*y + Z*z
        for j in range(1+i%2):
            y = (-.014 if j==0 else .014) + .004*cos(2*i+.5)
            z = .24 + .035*sin(i) + .036*j
            length = .038 + .024*(.5+.5*cos(4*i+j))
            points = [grain(z-length,y-.003),grain(z,y+.003),
                      grain(z+length,y+.006),grain(z+.01,y-.001)]
            loft("03 | Split grain", [[p+d*o for p in points] for o in (-.001,.0009)],
                 [W],(W,W if shade==T else T))
    band("04 | Foot",.199,.028,.056,H,I,n,inner=.032,phase=pi/n)
    for z,r in [(.127,.208),(.444,.232)]:
        band("05 | Forged hoops",r,z,.048,H,I,n,inner=.026,phase=pi/n)
        for i in range(n):
            pin("06 | Clinches",tau*i/n,r*cos(pi/n)-.001,z,.010,G,6)
    turn("07 | Open rim", [(.204,.567),(.231,.567),(.240,.577),(.240,.608),
                           (.232,.620),(.210,.620),(.203,.612),(.203,.582)],
         [D,I,I,H,H,I,D,D], n=n,phase=pi/n)
    for side in (-1,1):
        # Folded wrought drop handle, the socket is the upper hoop.
        label = "08 | Drop handle " + ("L" if side==-1 else "R")
        d = X*side
        turn(label, [(.024,.214),(.028,.232),(.023,.245),(.016,.250)],
             [I,H,G],(I,B),8,Z*.444,d,Z)
        points = [(.236,-.016,.445),(.239,-.046,.411),(.242,-.046,.372),
                  (.243,-.028,.352),(.243,.028,.352),(.242,.046,.372),
                  (.239,.046,.411),(.236,.016,.445)]
        sweep(label,[(d*x + y*Y + z*Z,.009) for x,y,z in points],
              [H,H,H,B,H,H,H],X,6)


def scuttle():
    # Distinct rolled steel bin with a tapered foot, flutes and brass collars.
    n = 12
    turn("01 | Fluted scuttle", [
        (.155,.014),(.171,.066),(.194,.116),(.215,.409),(.225,.499),(.225,.596),
        (.209,.604),(.201,.55),(.193,.407),(.173,.125),(.145,.062)],
         [D,I,[I,H,I]*4,I,I,H,D,D,D,D],(D,D),n=n,phase=pi/n)
    turn("02 | Plinth", [(.143,0),(.178,0),(.189,.010),(.189,.036),(.176,.052),
                          (.174,.071),(.160,.071)], [D,I,I,H,I,D,D], n=n,phase=pi/n)
    band("03 | Toe guard",.201,.124,.032,G,B,n,inner=.017,phase=pi/n)
    band("04 | Shoulder",.233,.487,.060,H,I,n,inner=.021,phase=pi/n)
    turn("05 | Rolled rim", [(.205,.565),(.228,.565),(.240,.581),(.240,.607),
                             (.231,.620),(.210,.620),(.202,.610),(.202,.580)],
         [D,I,B,G,H,I,D,D],n=24)
    for i in range(n):
        a = tau*i/n
        pin("06 | Shoulder studs",a,.233*cos(pi/n)-.001,.487,.015,G,4)
        d, side = direction(a+pi/n), direction(a+pi/n+pi/2)
        rings = []
        for r,z,w in [(.193,.13,.018),(.201,.162,.018),(.221,.416,.013),(.225,.467,.021)]:
            rings.append([d*(r+x) + side*y + Z*z for x,y in
                          [(-.011,-w),(-.001,-w),(.004,0),(-.001,w),(-.011,w)]])
        loft("07 | Raised folds", rings,[I,[I,H,I,I,I],I],(I,I))
    for side in (-1,1):
        label = "08 | Lug " + ("L" if side==-1 else "R")
        d = X*side
        points = [(.208,-.057,.479),(.235,-.057,.476),(.252,-.044,.462),
                  (.252,.044,.462),(.235,.057,.476),(.208,.057,.479)]
        sweep(label,[(d*x+y*Y+z*Z,.012) for x,y,z in points],[I,H,H,H,I],Z)
        turn(label,[(.015,-.043),(.018,-.037),(.018,.037),(.015,.043)],
             [B,G,B],(B,B),8,d*.252+Z*.462,Y,Z)


def make_mesh(name, data):
    vertices, faces, colors = data
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    assert not mesh.validate(), "invalid topology: " + name
    palette = list(dict.fromkeys(colors))
    for k in palette:
        mesh.materials.append(material(k))
    for face, color in zip(mesh.polygons, colors):
        face.material_index = palette.index(color)
    mesh.update()
    check = bmesh.new()
    check.from_mesh(mesh)
    assert all(edge.is_manifold and edge.is_contiguous for edge in check.edges), name
    assert all(face.calc_area() > 1e-10 for face in check.faces), name
    assert check.calc_volume(signed=True) > 0.0, name
    check.free()
    obj = bpy.data.objects.new(name,mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def extents(obj):
    p = [obj.matrix_world @ v.co for v in obj.data.vertices]
    return [tuple(round(f(v[i] for v in p),5) for i in range(3)) for f in (min,max)]


def build(name, fn):
    clean()
    fn()
    vs, fs, cs = [], [], []
    for part_name, data in sections.items():
        make_mesh(part_name, data)
        vertices, faces, colors = data
        fs.extend(tuple(len(vs)+i for i in face) for face in faces)
        vs.extend(vertices)
        cs.extend(colors)
    # A separate editable multi-part source, with no world, camera or texture dependencies.
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == "VIEW_3D":
                space = area.spaces.active
                space.region_3d.view_distance = 1.55
                space.region_3d.view_location = (0,0,.31)
                space.shading.color_type = "MATERIAL"
                space.overlay.show_floor = False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/(name+".blend")),check_existing=False)
    # Consolidate into a single static mesh for the game.
    obj = make_mesh(name,(vs,fs,cs))
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(ART/(name+".fbx")),check_existing=False,
        use_selection=True,object_types={"MESH"},global_scale=1.0,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    bbox = extents(obj)
    assert bbox[0][2] == 0.0 and bbox[1][2] == (.64 if fn==kettle else .62), bbox
    return bbox


def verify(name, expected):
    bpy.ops.import_scene.fbx(filepath=str(ART/(name+".fbx")),use_anim=False,
        use_image_search=False,mtl_name_collision_mode="REFERENCE_EXISTING")
    obj, = bpy.context.selected_objects
    assert obj.type == "MESH" and obj.location.length < .00001, name
    assert extents(obj) == expected, (name,expected,extents(obj))
    assert all(len(f.vertices)==3 for f in obj.data.polygons), name
    assert len(obj.data.polygons) <= 4200, name
    print("FBX OK:",name,expected,len(obj.data.polygons),"tris",
          [m.name for m in obj.data.materials],flush=True)
    return obj

def preview(objs):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.device = "CPU"
    s.cycles.samples = 8
    s.cycles.max_bounces = 3
    s.cycles.use_denoising = True
    s.render.resolution_x, s.render.resolution_y = 1200, 580
    s.render.resolution_percentage = 100
    s.render.filepath = str(HERE/"Vessels.png")
    s.world = bpy.data.worlds.new("Pale skylight")
    s.world.color = (.4,.45,.55)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.0004))
    slate = bpy.data.materials.new("Backdrop")
    slate.diffuse_color = (.10,.098,.115,1)
    bpy.context.object.data.materials.append(slate)
    target = Z*.317
    for obj,x,angle in zip(objs,[-.705,.175,.855],[-.27,.23,-.27]):
        obj.location.x = x
        obj.rotation_euler.z = angle
    bpy.ops.object.camera_add(location=(0,-4,2.65))
    cam = s.camera = bpy.context.object
    cam.rotation_euler = (target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 2.63
    for p,energy,color,size in [((-2,-2,3),200,(1,.8,.59),2.4),
                               ((1.1,1.3,2.2),155,(.70,.85,1),1.6),
                               ((1,-2,.9),42,(1,.93,.83),1.6)]:
        bpy.ops.object.light_add(type="AREA",location=p)
        light = bpy.context.object
        light.rotation_euler = (target-light.location).to_track_quat("-Z","Y").to_euler()
        light.data.energy, light.data.color, light.data.size = energy, color, size
    bpy.ops.render.render(write_still=True)


props = {"KitchenCauldron":kettle, "KitchenWasteBin":staves, "KitchenAshBin":scuttle}
dimensions = {name:build(name,fn) for name,fn in props.items()}
clean()
imported = [verify(name,dim) for name,dim in dimensions.items()]
if "--preview" in sys.argv:
    preview(imported)
