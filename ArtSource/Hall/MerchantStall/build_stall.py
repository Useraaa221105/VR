"""Craft the guild factor's counter and stock hutch in Blender 5.3.

Run: blender -b --factory-startup --python-exit-code 1 -P build_stall.py [-- --preview]
The FBXs are static and face +Z in Unity. Coordinates here are (x, front, height)
in metres. Display positions on HallMerchantShelf, in Unity local space:
    (-.50, 1.16, .015), (0, 1.16, .015), (.50, 1.16, .015)
Allow .46 x .47 x .30 per display object. Price cards can go at z=.196, y=1.085.
The counter has a clear worktop at 1.00. Gameplay owns all labels and stock.
"""
from math import pi, tau, cos, sin
from pathlib import Path
from random import Random
import sys

import bpy
import bmesh
from mathutils import Vector


if not bpy.app.background:
    raise RuntimeError("Model generation runs only in a fresh background session.")
SRC = Path(__file__).resolve().parent
ROOT = SRC.parents[2]
ART = ROOT / "Assets/Game/Tavern/Art/Hall/MerchantStall/Resources/PodzHallArt"
assert (ROOT / "ProjectSettings/ProjectVersion.txt").is_file()
ART.mkdir(parents=True, exist_ok=True)
PALETTE = dict(Umber="43241D", Walnut="70391F", Oak="A56033", Honey="C88546",
               Iron="322D36", Brass="D49A44", Gilt="FFD77A", Lagoon="16515A",
               Teal="258481", Claret="913444", Linen="E6C58E")
UM, WA, OA, HO, IR, BR, AU, LG, TE, CL, LI = PALETTE
stock = (-.50, 0., .50)
parts = {}
materials = {}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.context.scene.unit_settings.system = 'METRIC'
    bpy.context.scene.unit_settings.length_unit = 'METERS'
    parts.clear()
    materials.clear()


def srgb(code):
    def linear(n):
        c = int(n, 16) / 255
        return c / 12.92 if c < .04045 else ((c + .055) / 1.055) ** 2.4
    return tuple(linear(code[k:k+2]) for k in (0, 2, 4)) + (1.,)


def pigment(c):
    if c not in materials:
        mat = bpy.data.materials.new("Stall_" + c + "_" + PALETTE[c])
        mat.diffuse_color = srgb(PALETTE[c])
        mat.metallic = .58 if c in (BR, AU, IR) else 0.
        mat.roughness = .32 if c in (BR, AU) else .70
        bsdf = mat.node_tree.nodes["Principled BSDF"].inputs
        bsdf["Base Color"].default_value = mat.diffuse_color
        bsdf["Metallic"].default_value = mat.metallic
        bsdf["Roughness"].default_value = mat.roughness
        materials[c] = mat
    return materials[c]


def loft(name, c, loops, bevel=0, looped=False):
    """Independent closed solids, joined by role in the editable sources."""
    bm = bmesh.new()
    rings = [[bm.verts.new((x, -d, h)) for x, d, h in row] for row in loops]
    n = len(rings[0])
    if not looped:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    for a, b in zip(rings, rings[1:] + (rings[:1] if looped else [])):
        for i in range(n):
            bm.faces.new([a[i - 1], a[i], b[i], b[i - 1]])
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1,
                        affect='EDGES', clamp_overlap=True)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges), (name, c)
    assert all(f.calc_area() > 1e-10 for f in bm.faces), (name, c)
    assert bm.calc_volume(signed=True) > 0, (name, c)
    verts, faces, colors = parts.setdefault(name, ([], [], []))
    start = len(verts)
    bm.verts.index_update()
    verts.extend(v.co.copy() for v in bm.verts)
    faces.extend(tuple(start + v.index for v in f.verts) for f in bm.faces)
    colors.extend([c] * len(bm.faces))
    bm.free()


def plate(name, c, xy, back, front, bevel=0):
    loft(name, c, [[(x, d, h) for x, h in xy] for d in (back, front)], bevel)


def box(name, c, x, d, h, w, depth, height, bevel=0):
    a, b = w / 2, height / 2
    plate(name, c, [(x-a, h-b), (x+a, h-b), (x+a, h+b), (x-a, h+b)],
          d-depth/2, d+depth/2, bevel)


def lathe(name, c, x, d, h, profile, n=10, *, face=False, phase=0):
    rings = []
    for z, r in profile:
        angles = [phase + tau*i/n for i in range(n)]
        if face:
            rings.append([(x + r*cos(a), d+z, h + r*sin(a)) for a in angles])
        else:
            rings.append([(x + r*cos(a), d + r*sin(a), h+z) for a in angles])
    loft(name, c, rings)


def ring(name, c, x, d, h, radius, thickness):
    loft(name, c, [[(x + (radius + thickness*cos(b))*cos(a), d+thickness*sin(b),
                     h + (radius + thickness*cos(b))*sin(a))
                    for b in (i*tau/5 for i in range(5))]
                   for a in (j*tau/10 for j in range(10))], looped=True)


def nail(name, x, d, h, r=.012):
    lathe(name, BR, x, d, h, [(-.002, r), (.004, r), (.009, r*.64)], 7, face=True)


def gem(name, c, x, d, h, w, height):
    outline = [(x, h+height/2), (x+w/2, h), (x, h-height/2), (x-w/2, h)]
    plate(name, c, outline, d-.002, d+.004, .0018)


def strip(name, c, p, q, d, width, thickness):
    x, z = p
    a, b = q
    normal = Vector((b-z, x-a)).normalized() * (width / 2)
    u, v = normal
    plate(name, c, [(x-u, z-v), (x+u, z+v), (a+u, b+v), (a-u, b-v)],
          d, d+thickness)


def scales():
    # Two brass pans in relief. The mark reads even when the hutch is obscured.
    n = "04 | Guild pennant"
    for half, top, bottom, fac, c in [(.257, .79, .105, .243, UM),
                                     (.245, .782, .119, .250, BR),
                                     (.230, .775, .138, .254, LG)]:
        edge = [(-half, top), (half, top), (half, bottom+.10),
                (0, bottom), (-half, bottom+.10)]
        plate(n, c, edge, fac-.012, fac, .002)
    for s in (-1, 1):
        for i in range(3):
            gem(n, BR, s*.202, .255, .297+.169*i, .018, .041)
        strip(n, TE, (s*.211,.27), (0,.177), .253, .010, .004)
    n = "05 | The honest balance"
    box(n, BR, 0,.261,.475, .019,.016,.298,.003)
    plate(n, AU, [(-.087,.292),(.087,.292),(.077,.315),(.039,.322),
                  (0,.365),(-.039,.322),(-.077,.315)], .252, .268, .003)
    plate(n, AU, [(-.174,.587),(-.146,.61),(-.095,.593),(0,.615),(.095,.593),
                  (.146,.61),(.174,.587),(.137,.585),(.091,.573),(0,.588),
                  (-.091,.573),(-.137,.585)], .253, .265)
    gem(n, AU, 0,.267,.609,.081,.112)
    gem(n, CL, 0,.272,.609,.042,.064)
    for side in (-1, 1):
        x = side*.126
        for sign in (-1, 1):
            strip(n, BR, (x,.592), (x+sign*.062,.441), .253,.009,.009)
        plate(n, AU, [(x+a,b) for a,b in [(-.071,.449),(.071,.449),
              (.066,.433),(.040,.409),(0,.4),(-.040,.409),(-.066,.433)]],
              .254, .269, .003)
        nail(n, x,.262,.588,.011)
        box(n, BR, side*.123,.262,.685, .077,.019,.088,.004)
        nail(n, side*.123,.271,.685,.015)


def counter():
    n = "01 | Oak carcase"
    box(n, UM, 0,0,.475, 1.50,.392,.810)
    rng = Random(551)
    for i, color in enumerate((WA,OA,HO,OA,WA,HO,WA,OA,HO,OA,WA)):
        x = .128*(i-5)
        box(n, color, x,.203,.487, .127,.042,.726,.004)
        for _ in range(2):
            xx = x + rng.uniform(-.047,.047)
            z = rng.uniform(.35,.64)
            plate(n, WA if color != WA else OA,
                  [(xx,z-.107),(xx-.009,z+.01),(xx+.004,z+.09),(xx,z+.01)], .223, .225)
    for s in (-1, 1):
        box(n, OA, .740*s,0,.494, .074,.430,.705,.009)
        for j in range(2):
            box(n, WA, s*.778,(j-.5)*.164,.481,.017,.159,.548,.006)
        box(n, IR, .73*s,0,.051, .193,.500,.102, .011)
        for f in (-1,1):
            lathe("02 | Barley twist", WA, s*.75,f*.192,0,
                  [(.08,.078),(.157,.078),(.184,.063),(.222,.052),(.273,.069),
                   (.303,.069),(.375,.043),(.598,.049),(.65,.067),(.713,.067),
                   (.749,.056),(.79,.077),(.90,.077)], 8, phase=pi/8)
            for h,r in [(.174,.076),(.659,.071),(.767,.075)]:
                lathe("02 | Barley twist", BR, s*.75,f*.192,h,
                      [(0, r-.003),(.005,r),(.02,r),(.025,r-.003)],8,phase=pi/8)
    n = "03 | Rails and ironwork"
    for h, w, d, ht, color in [(.095,1.65,.464,.084,WA), (.131,1.657,.477,.025,HO),
                                (.18,1.425,.452,.079,WA), (.748,1.453,.467,.054,WA),
                                (.793,1.647,.483,.048,HO), (.853,1.665,.50,.084,WA),
                                (.904,1.70,.539,.038,UM), (.927,1.729,.562,.022,BR)]:
        box(n,color,0,0,h,w,d,ht,.005)
    for s in (-1,1):
        for h in (.198,.728):
            box(n, BR, s*.477,.231,h,.383,.012,.013)
        for h in (.096,.852):
            box(n, IR, s*.734,.254,h,.138,.038,.09,.008)
            for k in (-1, 1):
                nail(n,s*.734+k*.034,.273,h,.012)
        for x,z in ((.587,.463),(.36,.463)):
            gem(n,WA,s*x,.225,z,.132,.373)
            gem(n,HO,s*x,.23,z,.108,.287)
            gem(n,BR,s*x,.235,z,.066,.137)
    scales()
    n = "06 | Treated worktop"
    # Continuous dark substrate just below three hand-planed boards.
    box(n, WA,0,0,.949,1.738,.555,.037,.006)
    for i,c in enumerate((OA,HO,OA)):
        d = (i-1)*.194
        box(n, c,0,d,.9695, 1.76,.192,.060,.009)
        for x in (-.78,.78):
            lathe(n,BR,x,d,.985,[(0,.016),(.015,.016)],8)
        for j in range(5):
            x=(j-2)*.275 + rng.uniform(-.029,.029)
            a=d+rng.uniform(-.047,.047)
            loft(n,WA if c==OA else OA,
                 [[(x-.132,a,h),(x-.022,a-.009,h),(x+.115,a+.013,h),
                   (x+.007,a+.004,h)] for h in (.996,1.)])


def alembic(x,d,z,h,r,body):
    n = "05 | Sealed decanters"
    lathe(n, body, x,d,z,
          [(h*t,r*k) for t,k in [(0,.68),(.10,1),(.46,.99),(.66,.52),
                                 (.73,.40),(.83,.40),(.89,.51),(.945,.51)]])
    lathe(n, HO,x,d,z+h*.934,[(0,r*.37),(h*.066,r*.40)],8)
    lathe(n, BR,x,d,z+h*.79,[(0,r*.43),(.015,r*.43)])
    lathe(n, LI,x,d,z+h*.21,[(0,r*1.02),(h*.18,r*1.02)])
    gem(n, CL,x,d+r*1.02,z+h*.30,.037,.043)


def ledger(x, d, h, width, tall, color):
    n = "06 | Daybooks"
    box(n, color,x,d,h+tall/2,width,.175,tall,.004)
    box(n, LI,x,d-.008,h+tall-.003,width*.73,.133,.009)
    for r in (.14,.74,.85):
        box(n, BR,x,d+.087,h+r*tall,width+.002,.012,.012,.002)
    gem(n, BR,x,d+.093,h+.465*tall,width*.6,width*1.08)


def coffer(x, d, h):
    n = "07 | Merchant's coffer"
    box(n, WA,x,d,h+.125,.485,.237,.25,.009)
    for i in range(5):
        box(n, OA if i%2 else HO,x+.093*(i-2),d+.119,h+.12,.09,.013,.224,.003)
    # Hollow-free barrel vault extruded along x.
    arc = [(cos(i*pi/8),sin(i*pi/8)) for i in range(9)]
    loft(n,OA,[[(x+k,d+.120*u,h+.252+.096*v) for u,v in arc]
               for k in (-.242,.242)])
    for s in (-1,1):
        a=x+s*.15
        box(n, IR,a,d,h+.123,.044,.262,.246,.003)
        loft(n,IR,[[(a+j,d+.131*u,h+.244+.115*v) for u,v in arc]
                   for j in (-.022,.022)])
        for k in (.059,.181,.264):
            nail(n,a,d+.131,h+k,.009)
    box(n, UM,x,d+.125,h+.241,.49,.014,.014)
    plate(n,BR,[(x+u,h+v) for u,v in ((-.055,.285),(.055,.285),(.055,.207),
          (0,.165),(-.055,.207))],d+.13,d+.151,.004)
    lathe(n,IR,x,d+.149,h+.234,[(0,.012),(.004,.012)],8,face=True)
    box(n,IR,x,d+.151,h+.217,.012,.005,.027)


def scroll(x, d, h, r):
    n = "08 | Invoices"
    # A dark hole at the visible end and a red ribbon band.
    lathe(n,LI,x,d,h,[(0,r),(.211,r),(.217,.86*r),(.217,.54*r),(.193,.54*r)],
          9,face=True)
    lathe(n,UM,x,d+.192,h,[(0,r*.52),(.005,r*.52)],9,face=True)
    lathe(n,CL,x,d+.158,h,[(0,r+.002),(.039,r+.002)],9,face=True)


def hutch():
    n = "01 | Mortised hutch"
    box(n,UM,0,-.175,1.014,1.704,.04,1.868,.003)
    for s in (-1,1):
        box(n, WA,s*.811,0,.989,.092,.352,1.876,.007)
        box(n, UM,s*.806,0,.076,.143,.378,.152,.009)
        box(n, HO,s*.811,.153,1.053,.082,.046,1.776,.006)
        for h in (.151, .512, 1.082, 1.685, 1.903):
            box(n, IR,s*.809,.159,h,.103,.051,.059,.003)
            nail(n,s*.809,.186,h,.013)
        for h in (.330, .787,1.405):
            gem(n,WA,s*.811,.176,h,.068,.281)
            gem(n,BR,s*.811,.181,h,.039,.174)
            gem(n,AU,s*.811,.186,h,.016,.049)
    for y,w,depth,thick,c in [(.103,1.699,.376,.074,OA),(.516,1.561,.357,.048,OA),
                              (1.076,1.530,.371,.115,WA),(1.143,1.545,.38,.034,HO),
                              (1.660,1.57,.38,.051,OA),(1.921,1.736,.377,.051,WA),
                              (1.962,1.78,.39,.043,HO)]:
        # Recess the cornice behind its central gilt guild coin.
        setback = .018 if y > 1.90 else 0
        box(n, c,0,-setback,y,w,depth-2*setback,thick,.004)
    box(n, BR,0,.181,1.157,1.517,.018,.006)
    box(n, BR,0,.178,1.645,1.518,.024,.012)
    n = "02 | Velvet showcases"
    for x in stock:
        box(n,LG,x,-.148,1.402,.495,.022,.466,.003)
        for s in (-1,1):
            box(n,TE,x+.239*s,-.142,1.402,.014,.042,.470)
            for y in (1.22, 1.59):
                gem(n,BR,x+.239*s,-.120,y,.011,.060)
    n = "03 | Account drawers"
    box(n, UM,0,0,.314,1.528,.31,.371)
    for x in stock:
        for row,h in enumerate((.225,.402)):
            box(n,WA,x,.139,h,.492,.068,.163,.006)
            box(n,OA if row else HO,x,.164,h,.449,.027,.118,.007)
            plate(n, IR,[(x-.055,h), (x-.034,h+.022), (x+.034,h+.022),
                  (x+.055,h), (x+.034,h-.018), (x-.034,h-.018)], .177,.182)
            ring(n,BR,x,.186,h-.018,.028,.005)
            nail(n,x,.183,h+.011,.012)
    n = "04 | Inset cabinet"
    for s in (-1,1):
        box(n, WA,s*.274,-.008,.778,.032,.331,.486,.004)
        box(n, HO,s*.274,.160,.778,.043,.014,.461,.004)
    coffer(0,-.002,.540)
    for x,d,h,r,c in [(-.675,.005,.385,.073,TE),(-.525,-.028,.324,.065,CL),
                      (-.395,.009,.427,.065,LG),(-.562,.099,.185,.049,HO)]:
        alembic(x,d,.54,h,r,c)
    for x,d,w,t,c in ((.347,.041,.07,.350,CL),(.430,.029,.092,.305,LG),
                      (.513,.013,.066,.385,WA),(.59,.016,.076,.385,TE)):
        ledger(x,d,.54,w,t,c)
    for i in range(4):
        scroll(.689,-.088,.593+.105*i,.052)
    top = 1.6855
    for x,d,h,r,c in [(-.658,.03,.181,.062,CL),(-.528,-.054,.203,.048,LG),
                      (-.457,.058,.151,.052,TE),(.66,.026,.179,.065,TE)]:
        alembic(x,d,top,h,r,c)
    for x,d,w,t,c in ((.275,.021,.068,.194,CL),(.362,.003,.09,.186,WA),
                      (.455,.023,.073,.170,LG),(.541,.035,.077,.191,CL)):
        ledger(x,d,top,w,t,c)
    for i in range(3):
        scroll(-.36+.096*i,-.094,top+.048,.047)
    for i in range(2):
        scroll(-.312+.096*i,-.094,top+.13,.047)
    n = "09 | The gilded valance"
    plate(n,CL,[(-.168,1.926),(.168,1.926),(.156,1.783),(0,1.69),(-.156,1.783)],
          .122,.154,.003)
    for s in (-1,1):
        strip(n,BR,(s*.143,1.796),(0,1.710),.153,.013,.009)
        # Crown overlaps the top rail, arching upward into the central coin.
        points=[(.089,1.963),(.622,1.968),(.593,1.995),(.365,2.012),
                (.219,2.043),(.089,2.048)]
        plate(n,WA,[(s*x,z) for x,z in points],-.125,.121,.004)
        plate(n,BR,[(s*x,z) for x,z in ((.11,1.992),(.482,1.994),(.234,2.024),
              (.11,2.027))],.120,.132)
        gem(n,BR,s*.724,.152,1.917,.086,.043)
    lathe(n,WA,0,.055,1.956,[(-.193,.12),(.079,.124),(.106,.107)],12,face=True)
    lathe(n,BR,0,.150,1.956,[(0,.098),(.017,.096),(.024,.089)],12,face=True)
    lathe(n,LG,0,.170,1.956,[(0,.080),(.007,.080)],12,face=True)
    star = []
    for i in range(16):
        a = tau*i/16
        r = (.069 if i%4==0 else .051) if i%2==0 else .028
        star.append((r*cos(a),1.956+r*sin(a)))
    plate(n,AU,star,.173,.181)
    gem(n,CL,0,.183,1.956,.032,.047)
    gem(n,AU,0,.155,1.781,.062,.071)


def mesh(name, piece):
    vertices, faces, swatches = piece
    data = bpy.data.meshes.new(name)
    data.from_pydata(vertices, [], faces)
    assert not data.validate(), name
    palette = list(dict.fromkeys(swatches))
    for c in palette:
        data.materials.append(pigment(c))
    for f, c in zip(data.polygons, swatches):
        f.material_index = palette.index(c)
    data.update()
    obj = bpy.data.objects.new(name, data)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def build(name, fn):
    reset()
    fn()
    verts, faces, colors = [], [], []
    for role, piece in parts.items():
        mesh(role, piece)
        faces.extend(tuple(len(verts)+i for i in face) for face in piece[1])
        verts.extend(piece[0])
        colors.extend(piece[2])
    top = max(v.z for v in verts)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type == 'VIEW_3D':
                space = area.spaces.active
                space.region_3d.view_location = (0,0,top/2)
                space.region_3d.view_distance = 3.9
                space.region_3d.view_rotation = Vector((.35,1,-.30)).to_track_quat('-Z','Y')
                space.shading.color_type = 'MATERIAL'
                space.overlay.show_floor = False
    bpy.ops.wm.save_as_mainfile(filepath=str(SRC/(name+'.blend')), check_existing=False,
                                compress=True)
    obj = mesh(name, (verts,faces,colors))
    bpy.ops.object.select_all(action='DESELECT')
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.export_scene.fbx(filepath=str(ART/(name+'.fbx')), check_existing=False,
                             use_selection=True, object_types={'MESH'}, global_scale=1.,
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
                             axis_forward='-Z', axis_up='Y', use_space_transform=True,
                             bake_space_transform=True, use_triangles=True,
                             add_leaf_bones=False, bake_anim=False)


def verify(name, half_width, half_depth, top):
    bpy.ops.import_scene.fbx(filepath=str(ART/(name+'.fbx')), use_anim=False,
                             use_image_search=False, mtl_name_collision_mode='REFERENCE_EXISTING')
    obj, = bpy.context.selected_objects
    assert obj.type == 'MESH' and obj.location.length < .00001, name
    xyz = [obj.matrix_world @ v.co for v in obj.data.vertices]
    lo, hi = [Vector([f(v[k] for v in xyz) for k in range(3)]) for f in (min,max)]
    assert (hi - Vector((half_width,half_depth,top))).length < .00001, hi
    assert (lo - Vector((-half_width,-half_depth,0))).length < .00001, lo
    assert all(m.name in {f'Stall_{key}_{value}' for key,value in PALETTE.items()}
               for m in obj.data.materials)
    for f in obj.data.polygons:
        assert len(f.vertices) == 3 and f.area > 1e-11, (name,f.index)
        if name == 'HallMerchantShelf':
            # Conservative empty-AABB test on all three display bays.
            tri = [xyz[i] for i in f.vertices]
            bounds = [(min(a),max(a)) for a in zip(*tri)]
            for x in stock:
                bay = ((x-.23,x+.23),(-.165,.135),(1.16001,1.63))
                assert any(b<=c or a>=d for (a,b),(c,d) in zip(bounds,bay)), (name,tri)
    print('FBX verified:',name,lo,hi,len(obj.data.polygons),'triangles,',
          len(obj.data.materials),'materials.',flush=True)
    return obj


def preview(counter_mesh, shelf_mesh):
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 9
    sc.cycles.max_bounces = 3
    sc.cycles.use_denoising = True
    sc.render.resolution_x = 1536
    sc.render.resolution_y = 960
    sc.render.resolution_percentage = 100
    sc.render.filepath = str(SRC/'MerchantStall.png')
    sc.world = bpy.data.worlds.new('Daybreak')
    sc.world.color = (.34,.41,.51)
    bpy.ops.mesh.primitive_plane_add(size=100, location=(0,0,-.0005))
    slate = bpy.data.materials.new('Backdrop')
    slate.diffuse_color = (.063,.071,.105,1)
    bpy.context.object.data.materials.append(slate)
    counter_mesh.location = (-.9,-.30,0)
    counter_mesh.rotation_euler.z = -.285
    shelf_mesh.location = (.89,.243,0)
    shelf_mesh.rotation_euler.z = .183
    aim = Vector((0,0,.955))
    bpy.ops.object.camera_add(location=(0,-8,3.27))
    cam = sc.camera = bpy.context.object
    cam.rotation_euler = (aim-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 4.34
    for pos,power,color,size in [((-3,-3,4),330,(1,.79,.55),3.5),
                                ((2.5,1.8,3.2),440,(.64,.84,1),2.5),
                                ((1.8,-2.8,2.6),145,(1,.90,.72),2.0)]:
        bpy.ops.object.light_add(type='AREA', location=pos)
        key = bpy.context.object
        key.rotation_euler = (aim-key.location).to_track_quat('-Z','Y').to_euler()
        key.data.energy, key.data.color, key.data.size = power, color, size
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    build('HallMerchantCounter', counter)
    build('HallMerchantShelf', hutch)
    reset()
    left = verify('HallMerchantCounter', .88, .29, 1.)
    right = verify('HallMerchantShelf', .89, .195, 2.08)
    if '--preview' in sys.argv:
        preview(left, right)
