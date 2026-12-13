"""Original brewhouse taps. Build from a fresh Blender 5.3 background process:
    blender -b --factory-startup --python-exit-code 1 -P build_wall_taps.py [-- --preview]
Units: metres; local floor axis +Z, wall at Y=0. Each -Y facing nozzle has its
opening at (0,-.245,-.070). Static body, live handle and an enamel relief below.
The optional preview path is in the OS temporary directory.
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
ART = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/WallTaps/Resources/PodzKitchenArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
PALETTE = {
    "Iron":   ("2C2731", .36, .58),
    "Steel":  ("666576", .40, .50),
    "Silver": ("B5BDCA", .39, .43),
    "Bronze": ("8C4528", .39, .54),
    "Brass":  ("D98B32", .42, .41),
    "Gilt":   ("FFCB6D", .46, .39),
    "Ivory":  ("FFF1CE", .03, .60),
    "Blue":   ("146EB3", .13, .40),
    "Aqua":   ("44D7F8", .15, .39),
    "Lager":  ("FFBB1E", .07, .42),
    "Honey":  ("C96713", .10, .44),
    "Teal":   ("195555", .10, .46),
    "Coffee": ("341C1D", .05, .62),
    "Stout":  ("231721", .04, .60),
    "Cherry": ("79312D", .14, .57),
}
S,I,H,B,G,Q,L,U,A,K,W,T,D,F,R=PALETTE
sections,mats={},{}
MODELS=("TapWater","TapAle","TapStout")
PIVOTS={"Body":O, "Handle":Vector((0,-.119,.034))}
BADGE=-.196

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
        m = bpy.data.materials.new("Tap_" + k + "_" + hexcode)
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


def rivet(name,x,z,depth,r,c=G,n=6):
    turn(name,[(r,-r*.25),(r*.9,r*.25),(r*.58,r*.47)],[I,c],(I,c),n,
         Vector((x,-depth,z)),-Y,Z)


def lozenge(x,z,w,h):
    return [(x,z+h/2),(x+w/2,z),(x,z-h/2),(x-w/2,z)]




def face_disk(name,x,z,r,a,b,c,edge=S,n=10,ratio=1):
    turn(name,[(r,a),(r,b)],[edge],(edge,c),n,Vector((x,0,z)),-Y,X,ratio)


def fixture(kind):
    """Fitted escutcheon, elbow casting, switch axle and recessed, open outlet."""
    nm="Body | 01 Forged backplate"
    enamel=(U,T,R)[kind]
    dark=(I,B,S)[kind]
    metal=(H,G,I)[kind]
    light=(L,Q,H)[kind]
    # The lower mounting strap runs into the medallion; no floating pieces.
    slab(nm,rect(0,-.098,.048,.154,.012),-.004,.014,dark,S,bevel=.003)
    slab(nm,rect(0,-.092,.025,.088,.010),.011,.017,G,B,bevel=.002)
    if kind==0:
        shield=[(0,.093),(.051,.063),(.079,.018),(.076,-.025),
                (.035,-.077),(0,-.090),(-.035,-.077),(-.076,-.025),
                (-.079,.018),(-.051,.063)]
    elif kind==1:
        shield=[(.094*cos(tau*i/12),.088*sin(tau*i/12)) for i in range(12)]
    else:
        shield=rect(0,0,.169,.164,.032)
    slab(nm,shield,-.004,.014,dark,S,bevel=.004)
    slab(nm,[(x*.921,z*.921) for x,z in shield],.011,.017,G,B,bevel=.002)
    slab(nm,[(x*.838,z*.838) for x,z in shield],.015,.021,enamel,dark,bevel=.002)
    for i in range(4):
        a=tau*(i+.5)/4
        r=(.057,.066,.069)[kind]
        x,z=cos(a)*r,sin(a)*r
        slab(nm,lozenge(x,z,.019,.022),.017,.023,dark,S,bevel=.0015)
        rivet(nm,x,z,.023,.0055,Q)
    nm="Body | 02 Flange"
    turn(nm,[(.048,.018),(.052,.021),(.052,.027),(.048,.030),
             (.042,.031),(.036,.037),(.034,.047),(.030,.051)],
         [S,dark,metal,G,Q,metal,dark],(S,metal),12,axis=-Y,up=X,phase=pi/12)
    turn(nm,[(.023,.042),(.023,.091),(.026,.095),(.026,.148),(.020,.163),
             (.019,.182),(.016,.189),(.016,.207)],
         [metal,Q,dark,metal,metal,light,metal],(S,metal),12,axis=-Y,up=X)
    for depth,r in [(.057,.027),(.083,.027),(.165,.023),(.180,.022)]:
        turn(nm,[(r-.004,depth-.005),(r,depth-.003),(r,depth+.003),(r-.003,depth+.005)],
             [B,G,Q],(dark,dark),12,axis=-Y,up=X,phase=pi/12)
    nm="Body | 03 Tapered elbow"
    # Quarter turn of the liquid path, with the annular dispensing lip separate.
    path=[]
    for j in range(6):
        a=pi*j/10
        path.append((Vector((0,-.205-.040*sin(a),-.040*(1-cos(a)))),.016))
    sweep(nm,path,[metal]*5,X,10,metal)
    turn(nm,[(.015,.037),(.019,.041),(.022,.043),(.022,.049),
             (.020,.051),(.019,.060),(.021,.062),(.021,.067),
             (.018,.070),(.011,.070),(.009,.066),(.009,.047)],
         [metal,Q,G,B,metal,Q,G,light,metal,dark,S],(S,S),12,-Y*.245,-Z,X)
    # The profile above is oriented along the negative Z axis; radii must be
    # traced outward from the elbow, toward the ground.
    nm="Body | 04 Valve and axle"
    centre=Vector((0,-.119,0))
    turn(nm,[(.018,-.034),(.028,-.030),(.033,-.019),(.034,.016),
             (.030,.024),(.025,.026),(.025,.035),(.022,.039)],
         [dark,metal,dark,metal,Q,G,light],(S,dark),12,centre)
    turn(nm,[(.013,-.043),(.017,-.035),(.017,.035),(.013,.043)],
         [Q,G,Q],(G,G),8,centre+Z*.011,X,Z)
    for side in (-1,1):
        turn(nm,[(.010,.041),(.011,.044),(.008,.046)],[dark,G],(dark,Q),6,
             centre+Z*.011,side*X,Z)


def lever(kind):
    nm="Handle | 01 Pin and stem"
    at=Vector((0,-.119,0))
    turn(nm,[(.013,.033),(.015,.041),(.013,.047),(.009,.051),(.009,.073),
             (.015,.080),(.015,.086),(.011,.089)],
         [S,Q,G,(H,G,I)[kind],B,Q,G],(S,G),10,at)
    if kind==0:
        nm="Handle | 02 River glass"
        # A cut blue teardrop in silver and gold.
        turn(nm,[(.012,.084),(.022,.090),(.030,.103),(.031,.117),(.024,.130),
                 (.014,.142),(.004,.158)],
             [H,U,U,[U,U,U,A,U,U,U,A],U,A],(S,L),8,at,phase=pi/8)
        slab(nm,lozenge(-.007,.117,.011,.021),.143,.150,L,A,bevel=.0014)
        turn(nm,[(.022,.088),(.024,.093),(.025,.098)], [G,Q],(G,H),8,at,phase=pi/8)
    elif kind==1:
        nm="Handle | 02 Malt paddle"
        pl=[(-.014,.083),(-.030,.112),(-.030,.141),(-.017,.155),
            (.017,.155),(.030,.141),(.030,.112),(.014,.083)]
        slab(nm,pl,.100,.138,G,B,bevel=.004)
        slab(nm,[(x*.80,.122+(z-.122)*.82) for x,z in pl],.134,.140,T,B,bevel=.002)
        slab(nm,lozenge(0,.138,.010,.017),.139,.143,Q,W,bevel=.001)
        for y in (.111,.123,.135):
            for s in (-1,1):
                leaf=[(s*.002,y-.008),(s*.014,y-.001),(s*.015,y+.007),(s*.003,y)]
                slab(nm,leaf,.139,.143,K,W,bevel=.001)
    else:
        nm="Handle | 02 Blackwood finial"
        turn(nm,[(.016,.082),(.025,.091),(.021,.106),(.024,.124),(.034,.134),
                 (.035,.145),(.030,.151),(.020,.157)],
             [B,D,R,D,F,G,Q],(D,D),10,at)
        for z,r in [(.095,.025),(.133,.035)]:
            turn(nm,[(r-.004,z-.005),(r,z-.003),(r,z+.003),(r-.003,z+.005)],
                 [B,G,Q],(D,D),10,at)
        slab(nm,lozenge(0,.115,.025,.032),.137,.146,G,B,bevel=.002)
        slab(nm,lozenge(0,.115,.013,.018),.144,.148,Q,B,bevel=.001)

def badge(kind):
    nm="Body | 05 Enamel and bezel"
    if kind==0:
        frame=[(.094*cos(tau*i/20),.089*sin(tau*i/20)) for i in range(20)]
    elif kind==1:
        frame=rect(0,0,.192,.176,.043)
    else:
        frame=[(-.094,.054),(-.070,.082),(-.035,.082),(0,.089),(.035,.082),
               (.070,.082),(.094,.054),(.094,-.042),(.071,-.069),
               (0,-.090),(-.071,-.069),(-.094,-.042)]
    def border(factor,lo,hi,c,e,bevel):
        slab(nm,[(x*factor,BADGE+z*factor) for x,z in frame],lo,hi,c,e,bevel=bevel)
    border(1,-.004,.018,(I,B,S)[kind],S,.004)
    border(.95,.015,.023,(H,G,G)[kind],B,.002)
    border(.88,.021,.026,(L,T,L)[kind],(U,B,R)[kind],.002)
    for s in (-1,1):
        x=s*(.073 if kind==1 else .071)
        slab(nm,lozenge(x,BADGE,.014,.022),.025,.028,(I,G,B)[kind],S,bevel=.001)
        rivet(nm,x,BADGE,.028,.0037,Q,4)

    def art(points,d,e,c,side,bevel=.0013):
        slab(nm,[(x,BADGE+z) for x,z in points],d,e,c,side,bevel=bevel)
    def dot(x,z,r,c,edge,d=.031,ratio=1):
        face_disk(nm,x,BADGE+z,r,d-.003,d,c,edge,10,ratio)

    if kind==0:
        nm="Body | 06 Spring water"
        drop=[(0,.066),(.016,.035),(.040,.005),(.048,-.015),(.045,-.034),
              (.031,-.052),(.014,-.060),(-.010,-.060),(-.030,-.052),
              (-.044,-.034),(-.048,-.013),(-.040,.005),(-.014,.037)]
        art(drop,.024,.033,U,I,.002)
        art([(-.040,-.008),(-.024,-.001),(.010,-.009),(.043,-.007),(.040,-.030),
             (.025,-.049),(.005,-.055),(-.015,-.053),(-.033,-.041),(-.043,-.021)],
             .031,.035,A,U,.001)
        art([(-.033,-.010),(-.020,.008),(-.018,-.012),(-.025,-.026),
             (-.033,-.022)],.032,.037,L,U)
        dot(-.016,-.035,.006,L,H,.0365)
        art(lozenge(.041,.029,.014,.027),.025,.03,U,I,.001)
        art(lozenge(-.045,.027,.011,.017),.025,.03,U,I,.001)
    elif kind==1:
        nm="Body | 06 Golden ale"
        # The handle is truly hollow. Its negative space remains clear at a distance.
        path=[(.023,.022),(.047,.022),(.057,.011),(.057,-.015),
              (.040,-.033),(.021,-.033),(.021,-.020),(.036,-.020),
              (.044,-.010),(.044,.008),(.023,.008)]
        art(path,.024,.031,Q,W,.001)
        art(rect(-.010,-.011,.084,.098,.008),.024,.032,L,B,.0018)
        art(rect(-.010,-.010,.074,.085,.004),.031,.035,K,W,.001)
        art(rect(-.010,-.044,.073,.010,.003),.034,.037,W,B,.001)
        for x in (-.033,-.010,.013):
            art(rect(x,-.009,.007,.051,.002),.034,.037,Q,W,.001)
        art([(-.053,.022),(-.053,.035),(-.045,.043),(.026,.041),
             (.033,.031),(.033,.023),(.011,.016),(-.012,.022),(-.021,.017),
             (-.024,.002),(-.035,.003),(-.036,.018)],.031,.038,L,Q,.001)
        for j,(x,z,r) in enumerate([(-.038,.035,.018),(-.017,.044,.020),(.007,.043,.015),(.019,.032,.016)]):
            dot(x,z,r,L,Q,.039+j*.0006)
        dot(.040,.052,.006,L,Q,.030)
    else:
        nm="Body | 06 Dark stout"
        # A squat ivory head over a flared, nearly opaque pint of roasted malt.
        outline=[(-.050,.046),(-.044,.009),(-.037,-.014),(-.029,-.058),
                 (-.025,-.063),(.025,-.063),(.029,-.058),(.037,-.014),(.044,.009),(.050,.046)]
        art(outline,.024,.032,F,B,.0018)
        art([(-.048,.031),(-.040,.017),(.043,.017),(.048,.035)],
             .031,.034,R,D,.001)
        art([(-.050,.046),(-.048,.025),(.048,.025),(.050,.046)],
             .031,.035,Q,B,.001)
        art([(-.045,.028),(-.048,.047),(-.042,.052),(.042,.052),(.048,.047),(.045,.028)],
             .034,.038,L,Q,.001)
        art([(-.032,.010),(-.023,.010),(-.016,-.042),(-.021,-.042)],
             .031,.035,R,D,.001)
        art(rect(0,-.055,.053,.008,.003),.031,.035,G,B,.001)
        for x in (-.025,0,.025):
            art(lozenge(x,.061,.011,.015),.024,.029,B,D,.001)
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
    expected={}
    for kind,name in enumerate(MODELS):
        sections.clear()
        fixture(kind)
        lever(kind)
        badge(kind)
        layout=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(layout)
        groups={k:([],[],[]) for k in PIVOTS}
        for part,data in sections.items():
            src=make_mesh(part,data)
            src.location.x=.39*(kind-1)
            layout.objects.link(src)
            bpy.context.scene.collection.objects.unlink(src)
            key=part.split(" | ")[0]
            verts,faces,cols=groups[key]
            v,f,c=data
            off=len(verts)
            faces.extend(tuple(i+off for i in face) for face in f)
            verts.extend(p-PIVOTS[key] for p in v)
            cols.extend(c)
        bpy.ops.object.select_all(action="DESELECT")
        combined=[]
        for key,data in groups.items():
            part=make_mesh(key,data)
            part.location=PIVOTS[key]
            part.select_set(True)
            combined.append(part)
        bpy.context.view_layer.objects.active=combined[0]
        bpy.context.view_layer.update()
        expected[name]={obj.name:extents(obj) for obj in combined}
        bpy.ops.export_scene.fbx(filepath=str(ART/(name+".fbx")),check_existing=False,
            use_selection=True,object_types={"MESH"},global_scale=1.0,
            apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
            use_triangles=True,add_leaf_bones=False,bake_anim=False)
        for obj in combined:
            bpy.data.objects.remove(obj,do_unlink=True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=="VIEW_3D":
                space=area.spaces.active
                space.region_3d.view_distance=1.30
                space.region_3d.view_location=(0,-.09,-.07)
                space.region_3d.view_rotation=Vector((-.25,1,-.12)).to_track_quat("-Z","Y")
                space.shading.color_type="MATERIAL"
                space.overlay.show_floor=False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"WallTaps.blend"),check_existing=False)
    return expected


def verify(expected):
    clean()
    meshes=[]
    for index,name in enumerate(MODELS):
        bpy.ops.import_scene.fbx(filepath=str(ART/(name+".fbx")),use_image_search=False,
                                 use_anim=False,mtl_name_collision_mode="REFERENCE_EXISTING")
        pair={obj.name:obj for obj in bpy.context.selected_objects}
        assert pair.keys()==PIVOTS.keys()
        for key,obj in pair.items():
            assert obj.type=="MESH" and (obj.location-PIVOTS[key]).length<.00001,key
            assert all(abs(a-b)<.00002 for k,row in enumerate(extents(obj))
                       for a,b in zip(row,expected[name][key][k])),key
            assert all(len(f.vertices)==3 and f.area>1e-11 for f in obj.data.polygons)
            assert all(len(m.name.split("_")[-1])==6 for m in obj.data.materials)
            print("Round trip OK",name,key,extents(obj),len(obj.data.polygons),
                  "triangles",len(obj.data.materials),"slots",flush=True)
        body=pair["Body"]
        inv=body.matrix_world.inverted()
        outlet=Vector((0,-.245,-.070))
        for i in range(12):
            source=outlet+direction(i*tau/12)*.014-Z*.006
            hit,p,_,_=body.ray_cast(inv@source,inv.to_3x3()@Z)
            assert hit and abs((body.matrix_world@p).z+.070)<1e-5
        hit,p,_,_=body.ray_cast(inv@(outlet-Z*.006),inv.to_3x3()@Z)
        assert hit and (body.matrix_world@p).z>-.055, "outlet blocked"
        assert extents(body)[0][2]>=-.290 and extents(pair["Handle"])[1][2]<=.16
        for key,obj in pair.items():
            obj.name=name+" "+key
            obj.location.x+=.39*(index-1)
            meshes.append(obj)
    return meshes


def preview():
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU"
    scene.cycles.samples=6
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1320
    scene.render.resolution_y=650
    scene.render.resolution_percentage=100
    scene.render.filepath=str(Path(tempfile.gettempdir())/"Podz_Taps_Preview.png")
    scene.world=bpy.data.worlds.new("Sky")
    scene.world.color=(.50,.55,.61)
    bpy.ops.mesh.primitive_plane_add(size=8,location=(0,.002,0),rotation=(pi/2,0,0))
    backdrop=bpy.data.materials.new("Oak wall")
    backdrop.diffuse_color=(.135,.067,.041,1)
    bpy.context.object.data.materials.append(backdrop)
    target=Vector((0,-.075,-.060))
    bpy.ops.object.camera_add(location=(.47,-2.35,.27))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=1.19
    for pos,energy,color,size in [((-.51,-.90,.85),30,(1,.86,.67),.75),
                                 ((.60,-.24,.52),17,(.82,.89,1),.42),
                                 ((.52,-1,-.35),12,(1,.85,.70),.68)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


verify(build())
if "--preview" in sys.argv:
    preview()
