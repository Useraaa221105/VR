"""Handcrafted apothecary service bell, Blender 5.3. All coordinates in metres.
  blender -b --factory-startup --python-exit-code 1 -P build_service_bell.py
Pass -- --preview for a temporary contact sheet of the exported FBX.
The fixed axle at the origin supports a flexible hemp suspension. The lower tongue
pivots 0.22 m below it. The back of the bracket is +Y; its front faces -Y.
"""
import sys
import tempfile
from pathlib import Path
from math import sin, cos, pi, tau
import bpy
import bmesh
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Run in a new background Blender session with -b")
HERE = Path(__file__).resolve().parent
ART = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/ServiceBell/Resources/PodzKitchenArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
PALETTE = {
    "Soot": ("292732", .15, .79), "Forge": ("494B56", .38, .61),
    "Walnut": ("603825", 0, .82), "Oak": ("A56337", 0, .74),
    "Hemp": ("BF8751", 0, .87), "Flax": ("E5B676", 0, .79),
    "Bronze": ("945026", .32, .49), "Brass": ("DC963C", .46, .41),
    "Gilt": ("FFCF70", .47, .38), "Enamel": ("215957", .08, .5),
    "Braid": ("9C3C2E", 0, .81)
}
S,I,D,W,H,L,B,G,Q,T,R=PALETTE
sections,mats={},{}
PIVOTS={"Mount":O,"BellBody":O,"BellTongue":Z*-.220}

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
        m = bpy.data.materials.new("Bell_" + k + "_" + hexcode)
        m.diffuse_color = lin(hexcode)
        m.metallic, m.roughness = metal, rough
        if not m.node_tree:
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



def slab(name, outline, lo, hi, color, edge=None, *, x=X, y=Z, bevel=0, glint=None):
    """Extrude a polygon in a local 2D plane. Default XZ, positive distance faces -Y."""
    normal = x.cross(y).normalized()
    if sum(a*d-b*c for (a,b),(c,d) in zip(outline,outline[1:]+outline[:1])) < 0:
        outline = list(reversed(outline))
    border = [x*u+y*v for u,v in outline]
    rings = [[p + normal*z for p in border] for z in (lo,hi-bevel)]
    colors = [edge or color]
    if bevel:
        ring = []
        for i,p in enumerate(border):
            n1 = normal.cross(p-border[i-1]).normalized()
            n2 = normal.cross(border[(i+1)%len(border)]-p).normalized()
            ring.append(p+normal*hi+(n1+n2)*bevel/(1+n1.dot(n2)))
        rings.append(ring)
        colors.append(glint or color)
    loft(name,rings,colors,(edge or color,color))


def rect(cx,cy,w,h,c=0):
    a,b = cx-w/2,cy-h/2
    u,v = cx+w/2,cy+h/2
    if not c:
        return [(a,b),(u,b),(u,v),(a,v)]
    return [(a+c,b),(u-c,b),(u,b+c),(u,v-c),(u-c,v),(a+c,v),(a,v-c),(a,b+c)]


def block(name,c,size,color,cut=0,bevel=0,edge=None):
    x,y,z = c
    w,d,h = size
    slab(name,rect(x,z,w,h,cut),-y-d/2,-y+d/2,color,edge,bevel=bevel)


def rod(name,p,q,r,color,caps=None,n=8):
    p,q = Vector(p),Vector(q)
    d = (q-p).normalized()
    turn(name,[(r,0),(r,(q-p).length)],[color],caps or (color,color),
         n,p,d,d.orthogonal())


def rivet(name,x,z,depth,r,c=G,n=6):
    turn(name,[(r,-r*.25),(r*.9,r*.25),(r*.58,r*.47)],[I,c],(I,c),n,
         Vector((x,-depth,z)),-Y,Z)


def lozenge(x,z,w,h):
    return [(x,z+h/2),(x+w/2,z),(x,z-h/2),(x-w/2,z)]



def hoop(nm,center,w,h,thick,c,n=14):
    rings=[]
    for i in range(n):
        a=tau*i/n
        p=center+X*(w*cos(a))+Z*(h*sin(a))
        radial=X*cos(a)+Z*sin(a)
        rings.append([p+thick*(radial*cos(j*tau/6)+Y*sin(j*tau/6)) for j in range(6)])
    loft(nm,rings,[c]*n)


def rope(nm,low,high,r,twists):
    # Three actual helices, each with a pentagonal cross section.
    count=round(twists*9)
    for strand,c in enumerate((W,H,L)):
        rings=[]
        for j in range(count+1):
            a=tau*(strand/3+twists*j/count)
            p=direction(a)*r*.45+Z*(low+(high-low)*j/count)
            rings.append([p+direction(a+k*tau/5)*r*.60 for k in range(5)])
        loft(nm,rings,[c]*count,(c,c))
    for z in (low,high):
        turn(nm,[(r,z-.010),(1.18*r,z-.007),(1.21*r,z+.006),(r,z+.010)],
             [B,R,H],(B,B),9)


def mount():
    nm="Mount | 01 Oak escutcheon"
    outline=[(-.104,.116),(-.060,.155),(.060,.155),(.104,.116),(.104,-.102),
             (.068,-.151),(0,-.19),(-.068,-.151),(-.104,-.102)]
    slab(nm,outline,-.317,-.275,W,D,bevel=.009)
    slab(nm,[(x*.87,z*.90) for x,z in outline],-.28,-.268,D)
    slab(nm,[(x*.79,z*.83) for x,z in outline],-.272,-.261,W,D,bevel=.004)
    nm="Mount | 02 Forged bolts"
    for s in (-1,1):
        for z in (.080,-.083):
            rivet(nm,.063*s,z,-.26,.010,G)
    nm="Mount | 03 Truss"
    # Braced wall arm with two iron straps, a pegged joint and brass pin heads.
    block(nm,(0,.116,.089),(.100,.354,.086),W,.012,.006,D)
    for y in (.002,.215):
        block(nm,(0,y,.089),(.110,.032,.096),I,.013,.003,S)
        for s in (-1,1):
            turn(nm,[(.009,0),(.008,.006)],[B],(I,G),6,Vector((.054*s,y,.089)),s*X,Z)
    slab(nm,[(.064,.060),(.262,-.125),(.277,-.085),(.121,.065)],
         -.024,.024,I,S,x=Y,y=Z,bevel=.004)
    for s in (-1,1):
        turn(nm,[(.016,0),(.012,.007)],[B],(I,G),6,Vector((s*.023,.215,-.062)),s*X,Z)
    slab(nm,lozenge(0,.089,.062,.063),.060,.066,S)
    slab(nm,lozenge(0,.089,.044,.044),.065,.070,Q)
    slab(nm,lozenge(0,.089,.019,.019),.069,.073,T)
    nm="Mount | 04 Hanger"
    for y in (-.022,.022):
        slab(nm,[(-.018,.052),(.018,.052),(.014,-.005),(0,-.015),(-.014,-.005)],
             y-.005,y+.005,I,S,bevel=.002)
    rod(nm,(0,.035,0),(0,-.035,0),.008,G,n=10)
    rivet(nm,0,0,.034,.011,Q,8)


def casting():
    nm="BellBody | 01 Rope"
    hoop(nm,O,.014,.020,.005,G)
    rope(nm,-.125,-.026,.013,2.5)
    hoop(nm,-.153*Z,.019,.026,.006,I)
    turn(nm,[(.014,-.145),(.018,-.14),(.016,-.13),(.013,-.12)],[B,G,Q],(I,B),10)
    turn(nm,[(.026,-.204),(.029,-.195),(.020,-.183),(.013,-.166)],[G,Q,B],(G,G),12)
    nm="BellBody | 02 Hollow casting"
    # Trace from the inner crown down to the mouth, around the rolled lip, then
    # back up the outside. There is no bottom disc hiding the moving striker.
    profile=[(.017,-.231),(.047,-.245),(.064,-.276),(.071,-.310),(.087,-.349),
             (.111,-.382),(.116,-.391),(.124,-.391),(.129,-.386),(.129,-.373),
             (.125,-.367),(.117,-.363),(.100,-.341),(.089,-.315),(.082,-.28),
             (.078,-.250),(.071,-.23),(.058,-.213),(.038,-.202),(.022,-.196)]
    colors=[S,B,B,B,B,B,Q,G,Q,G,B,G,G,G,G,G,Q,G,Q]
    turn(nm,profile,colors,(S,B),24)
    nm="BellBody | 03 Chased borders"
    for r,z in [(.081,-.245),(.086,-.282),(.096,-.321)]:
        turn(nm,[(r-.009,z-.005),(r,z-.004),(r+.001,z+.002),(r-.002,z+.005),
                 (r-.009,z+.005)],[B,B,Q,Q,B],n=24)
    turn(nm,[(.095,-.347),(.108,-.347),(.103,-.34),(.094,-.34)],[B,T,Q,B],n=24)
    for j in range(12):
        a=tau*j/12
        turn(nm,[(.007,-.002),(.008,.002),(.005,.005)],[B,Q],(B,Q),4,
             direction(a)*.0865-Z*.300,direction(a),Z,.94)
    nm="BellBody | 04 Tavern seal"
    # Hand-riveted enamel badge: the same generic goblet motif as the hall's crest.
    border=[(-.042,-.244),(-.020,-.242),(0,-.235),(.020,-.242),(.042,-.244),
            (.039,-.293),(.030,-.31),(0,-.329),(-.030,-.31),(-.039,-.293)]
    slab(nm,border,.063,.094,B,bevel=.003,glint=Q)
    slab(nm,[(x*.90,-.278+(z+.278)*.90) for x,z in border],.093,.097,T)
    cup=[(-.022,-.26),(.022,-.26),(.016,-.276),(.005,-.283),(.004,-.293),
         (.016,-.298),(.016,-.301),(-.016,-.301),(-.016,-.298),(-.004,-.293),
         (-.005,-.283),(-.016,-.276)]
    slab(nm,cup,.096,.100,Q)
    for s in (-1,1):
        rivet(nm,s*.03,-.253,.096,.003,Q)
    slab(nm,lozenge(0,-.250,.009,.013),.096,.101,Q)


def striker():
    nm="BellTongue | 01 Striker"
    turn(nm,[(.010,-.405),(.013,-.385),(.009,-.37),(.008,-.26),
             (.014,-.250),(.015,-.217)],[I,B,I,I,I],(I,I),10)
    turn(nm,[(.011,-.441),(.024,-.432),(.032,-.41),(.031,-.398),
             (.022,-.382),(.012,-.375)],[B,G,Q,G,B],(I,I),12)
    nm="BellTongue | 02 Pull cord"
    rope(nm,-.522,-.449,.0095,1.8)
    hoop(nm,-.566*Z,.033,.043,.007,G,16)
    turn(nm,[(.012,-.54),(.016,-.531),(.013,-.52)],[B,Q],(G,B),10)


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



def build():
    clean()
    mount()
    casting()
    striker()
    groups={k:([],[],[]) for k in PIVOTS}
    for part,items in sections.items():
        make_mesh(part,items)
        key=part.split(" | ")[0]
        vs,fs,cs=groups[key]
        verts,faces,colors=items
        size=len(vs)
        fs.extend(tuple(size+i for i in f) for f in faces)
        vs.extend(p-PIVOTS[key] for p in verts)
        cs.extend(colors)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=="VIEW_3D":
                space=area.spaces.active
                space.region_3d.view_distance=1.26
                space.region_3d.view_location=(0,.08,-.21)
                space.region_3d.view_rotation=Vector((-.40,1,-.11)).to_track_quat("-Z","Y")
                space.shading.color_type="MATERIAL"
                space.overlay.show_floor=False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"ServiceBell.blend"),check_existing=False)
    bpy.ops.object.select_all(action="DESELECT")
    result=[]
    for key,items in groups.items():
        obj=make_mesh(key,items)
        obj.location=PIVOTS[key]
        obj.select_set(True)
        result.append(obj)
    bpy.context.view_layer.objects.active=result[0]
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(ART/"ServiceBell.fbx"),check_existing=False,
        use_selection=True,object_types={"MESH"},global_scale=1.0,
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    return {o.name:extents(o) for o in result}


def verify(expected):
    clean()
    bpy.ops.import_scene.fbx(filepath=str(ART/"ServiceBell.fbx"),use_image_search=False,use_anim=False)
    meshes={o.name:o for o in bpy.context.selected_objects}
    assert meshes.keys()==PIVOTS.keys(),meshes.keys()
    for key,obj in meshes.items():
        assert obj.type=="MESH" and (obj.location-PIVOTS[key]).length<.00001,key
        assert all(abs(a-b)<.00002 for k,row in enumerate(extents(obj))
                   for a,b in zip(row,expected[key][k])),key
        assert all(len(f.vertices)==3 for f in obj.data.polygons)
        print("Round trip OK",key,extents(obj),len(obj.data.polygons),
              "triangles",len(obj.data.materials),"slots",flush=True)
    # Conservative upper bounds valid for either direction, even on rapid re-strikes.
    for key,angle in [("BellBody",15),("BellTongue",11)]:
        mesh=meshes[key]
        pts=[mesh.matrix_world@v.co for v in mesh.data.vertices]
        offset=.22 if key=="BellTongue" else 0
        def swept(p):
            return abs(p.x)+abs(p.z+offset)*sin(angle*pi/180)+offset*sin(15*pi/180)
        lateral=max(swept(p) for p in pts)
        depth=max(abs(p.y) for p in pts)
        assert lateral<.23 and depth<.135, (key,lateral,depth)
        print(key,"swept radius <=",round(lateral,5),"depth <=",round(depth,5),flush=True)
    return meshes


def preview(meshes):
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU"
    scene.cycles.samples=8
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=850
    scene.render.resolution_y=1050
    scene.render.resolution_percentage=100
    scene.render.filepath=str(Path(tempfile.gettempdir())/"Podz_ServiceBell_Preview.png")
    scene.world=bpy.data.worlds.new("Sky")
    scene.world.color=(.4,.45,.55)
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,.313,0),rotation=(pi/2,0,0))
    backdrop=bpy.data.materials.new("Wall")
    backdrop.diffuse_color=(.18,.145,.125,1)
    bpy.context.object.data.materials.append(backdrop)
    target=Vector((0,.085,-.231))
    bpy.ops.object.camera_add(location=(1.35,-2.13,.34))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=.89
    for pos,energy,color,size in [((-1.1,-1.0,1.3),46,(1,.80,.57),1.2),
                                 ((.82,.055,.83),30,(.80,.88,1),.62),
                                 ((.52,-1,-.26),12,(1,.86,.64),.85)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


objects=verify(build())
if "--preview" in sys.argv:
    preview(objects)
