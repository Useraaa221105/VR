"""Combined drain for the two kitchen cauldrons. Blender 5.3, metres.
    blender -b --factory-startup --python-exit-code 1 -P build_drain.py [-- --preview]
Mount the imported FBX at kitchen (-4, 0, .04), yaw +90. The Blender plane Y=0
is the structural west wall. The handle rotates about its axle through 70 degrees.
Only the source collections and two FBX meshes are saved. The optional preview
and placement checks reuse the existing stove and cauldron artwork read-only.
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
ART = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/CauldronDrain/Resources/PodzKitchenArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
PALETTE = {
    "Soot": ("28232C", .15, .75), "Iron": ("454858", .4, .54),
    "Steel": ("858896", .45, .47), "Oak": ("73412A", 0, .72),
    "Copper": ("A64D29", .39, .52), "Bronze": ("BD6C32", .4, .49),
    "Brass": ("E89E43", .45, .41), "Gilt": ("FFD37E", .43, .37),
    "Wine": ("7D2524", .03, .65), "Red": ("C83D2E", .03, .56)
}
S,I,H,W,D,B,G,Q,V,R=PALETTE
sections,mats={},{}
PIVOTS={"Body":O,"Lever":Vector((0,-.185,1.290))}
POTS=[("Large", .960,.535,1.30,1.05), ("Small",-.740,.559,.82,1.)]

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
        m = bpy.data.materials.new("Drain_" + k + "_" + hexcode)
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




def p(x,depth,h):
    return Vector((x,-depth,h))


def run(name,centres,r,c,n=12):
    # Normal sections projected vertically produce a continuous low-poly elbow.
    rings=[]
    for j,point in enumerate(centres):
        before=centres[max(0,j-1)]
        after=centres[min(j+1,len(centres)-1)]
        axis=(after-before).normalized()
        side=axis.cross(Z).normalized()
        up=side.cross(axis).normalized()
        rings.append([point+r*(up*cos(tau*i/n)+side*sin(tau*i/n)) for i in range(n)])
    loft(name,rings,[c]*(len(rings)-1),(S,S))


def collar(name,at,axis,r,w,colour=G,edge=Q,n=10):
    # Narrow brass bevels, rolled dark undersides.
    d=w*.5
    h=min(.004,w*.22)
    axis=axis.normalized()
    up=Z if abs(axis.z)<.01 else (X if abs(axis.x)<.01 else Y)
    turn(name,[(r-h,-d),(r,-d+h),(r,d-h),(r-h,d)],
         [edge,colour,edge],(S,S),n,at,axis,up,phase=pi/n)


def drain_line(label,centre,depth,scale,high):
    side=1 if centre>0 else -1
    # Existing hammered kettle: r=.281 -> .339 interpolates z=.266 -> .345
    # above the .50 m cooking plane. The socket sits on the outer lower flank,
    # halfway between the two feet, with a sloped flange normal to the metal.
    r=.304
    q=abs(centre)-r*scale
    h=(.500+.266+(r-.281)*.079/.058)*high
    slope=.058*scale/(.079*high)
    axis=(-side*X-Z*slope).normalized()
    entry=p(side*q,depth,h)
    nm="Body | "+label+" socket"
    turn(nm,[(.046,-.016),(.061,-.005),(.062,.004),(.058,.011),
             (.050,.013),(.043,.022),(.043,.039),(.039,.044)],
         [S,I,H,B,G,B,D],(S,S),12,entry,axis,Y,phase=pi/12)
    up=axis.cross(Y)
    for i in range(6):
        a=tau*(i+.5)/6
        ring=Y*cos(a)+up*sin(a)
        turn(nm,[(.0065,.007),(.007,.014),(.005,.017)],[I,Q],(S,G),6,
             entry+ring*.054,axis,Y)
    # The first half falls from the bevel to the bend. A quarter circle turns
    # the copper pipe back to an individual masonry penetration for each pot.
    nm="Body | "+label+" return"
    reach=.277
    length=q-reach
    level=.690
    def outlet(t):
        z=h+(level-h)*t*t*(3-2*t)-slope*length*t*(1-t)**2
        return p(side*(q-length*t),depth,z)
    path=[outlet(j/7) for j in range(8)]
    radius=.099
    for j in range(1,7):
        a=pi*j/12
        path.append(p(side*(reach-radius*sin(a)),depth-radius*(1-cos(a)),level))
    end=reach-radius
    path.extend([p(side*end,.345,.684),p(side*end,.194,.678),p(side*end,.041,.672)])
    run(nm,path,.037,[B,B,G,G,G,B,B,B,D,B,B,B])
    for t in (.39,.84):
        dr=(outlet(t+.014)-outlet(t-.014)).normalized()
        collar(nm,outlet(t),dr,.044,.024,I,G)
    for dist in (depth-radius-.027,.234):
        collar(nm,p(side*end,dist,.679+.035*(dist-.194)),Y,.045,.026,I,G)
    nm="Body | "+label+" wall sleeve"
    # Anchor through the 16 to 26 mm irregular stone finish, not in front of it.
    turn(nm,[(.066,.006),(.071,.026),(.071,.032),(.065,.038),
             (.055,.039),(.050,.061),(.051,.123),(.046,.136),(.040,.140)],
         [S,I,H,G,B,D,B,G],(S,I),12,p(side*end,0,.672),-Y,X,phase=pi/12)
    for i in range(4):
        a=tau*(i+.5)/4
        rivet(nm,side*end+.061*cos(a),.672+.061*sin(a),.038,.0075,Q)
    collar(nm,p(side*end,.112,.672),Y,.055,.023,G,Q)


def manifold():
    nm="Body | Cross linkage"
    turn(nm,[(.023,-.179),(.023,.179)],[I],(S,S),10,p(0,.083,.672),X,Z)
    for side in (-1,1):
        collar(nm,p(side*.105,.083,.672),X,.032,.029,B,Q)
    turn(nm,[(.039,.040),(.050,.054),(.050,.108),(.041,.123),(.029,.132)],
         [S,I,B,G],(S,S),10,p(0,0,.672),-Y,X)
    rivet(nm,0,.672,.133,.021,Q,6)
    turn(nm,[(.020,.686),(.022,.730),(.021,.990),(.022,1.061),(.025,1.115)],
         [B,H,I,G],(S,S),10,-Y*.083,phase=pi/10)
    for height in (.742,.967,1.047):
        collar(nm,p(0,.083,height),Z,.029,.024,B,Q)
    nm="Body | Guide shoe"
    slab(nm,rect(0,.862,.14,.080,.017),.003,.039,W,S,bevel=.006)
    slab(nm,rect(0,.862,.083,.045,.010),.03,.097,I,S,bevel=.004)
    for side in (-1,1):
        rivet(nm,side*.055,.862,.039,.008,G)
    collar(nm,p(0,.083,.862),Z,.031,.036,I,G)

def mount():
    nm="Body | Oak and iron escutcheon"
    outline=[(-.156,1.167),(-.116,1.079),(-.062,1.039),(.062,1.039),
             (.116,1.079),(.156,1.167),(.156,1.523),(.105,1.593),
             (0,1.629),(-.105,1.593),(-.156,1.523)]
    slab(nm,outline,.001,.039,W,S,bevel=.008)
    def border(k):
        return [(x*k,1.33+(z-1.33)*k) for (x,z) in outline]
    slab(nm,border(.94),.034,.047,B,D,bevel=.004,glint=G)
    slab(nm,border(.895),.044,.054,I,S,bevel=.005)
    slab(nm,border(.831),.051,.058,S,I,bevel=.003)
    for side in (-1,1):
        for z in (1.184,1.369,1.502):
            rivet(nm,side*.131,z,.053,.009,G)
        slab(nm,rect(side*.102,1.443,.012,.166,.005),.056,.062,B,D,bevel=.002)
    nm="Body | Engraved drop and arrow"
    drop=[(0,1.56),(.026,1.52),(.046,1.489),(.047,1.464),(.034,1.445),
          (.015,1.435),(-.015,1.435),(-.034,1.445),(-.047,1.464),(-.046,1.489),(-.026,1.52)]
    slab(nm,drop,.055,.066,Q,B,bevel=.003)
    slab(nm,[(-.018,1.465),(-.006,1.457),(.007,1.458),(.022,1.473),
             (.025,1.459),(.010,1.449),(-.009,1.449),(-.023,1.457)],
         .064,.068,G,B)
    slab(nm,[(-.062,1.424),(0,1.390),(.062,1.424),(.056,1.401),
             (0,1.370),(-.056,1.401)],.054,.066,G,B,bevel=.0025)
    nm="Body | Clevis and spindle"
    # The axle slides between two forged brackets; the interior remains free for rotation.
    pivot=PIVOTS["Lever"]
    plate=[(-.056,1.155),(-.056,1.342),(-.176,1.347),(-.215,1.333),
           (-.240,1.302),(-.240,1.276),(-.217,1.241),(-.165,1.227)]
    for side in (-1,1):
        x=side*.064
        slab(nm,plate,x-.016,x+.016,I,S,x=Y,y=Z,bevel=.005,glint=H)
        for zz in (1.207,1.345):
            slab(nm,rect(x,zz,.054,.087,.012),.052,.073,I,S,bevel=.004)
            rivet(nm,x,zz+(.024 if zz>1.29 else -.024),.073,.009,G)
        turn(nm,[(.042,.076),(.045,.081),(.045,.089),(.036,.094),(.025,.096),(.016,.101)],
             [B,G,Q,I,H],(I,G),10,pivot,side*X,Z)
    turn(nm,[(.022,-.084),(.022,.084)],[H],(I,I),12,pivot,X,Z)
    turn(nm,[(.037,.055),(.052,.066),(.052,.089),(.039,.108)],
         [D,I,G],(D,B),12,p(0,0,1.137),-Y,X)
    rivet(nm,0,1.137,.108,.021,Q,4)


def lever():
    pivot=PIVOTS["Lever"]
    grip=p(0,.335,1.550)
    length=(grip-pivot).length
    stem=(grip-pivot).normalized()
    nm="Lever | Bearing"
    turn(nm,[(.027,-.040),(.043,-.040),(.052,-.035),(.052,.035),
             (.043,.040),(.027,.040),(.025,.036),(.025,-.036)],
         [B,Q,G,Q,B,S,I,S],n=12,center=pivot,axis=X,up=Z)
    nm="Lever | Tapered arm"
    turn(nm,[(.021,.034),(.031,.057),(.032,.074),(.024,.10),
             (.019,.194),(.020,.236),(.025,.25),(.026,length)],
         [B,G,B,[I,H,I,S,I,H,I,S],I,B,G],(S,G),8,pivot,stem,X,phase=pi/8)
    for station,r in [(.080,.032),(.226,.024)]:
        collar(nm,pivot+stem*station,stem,r,.016,G,Q)
    nm="Lever | Red lacquer T grip"
    turn(nm,[(.022,-.140),(.032,-.135),(.036,-.127),(.036,-.116),
             (.031,-.110),(.034,-.085),(.034,-.046),(.031,-.030),
             (.036,-.023),(.036,.023),(.031,.030),(.034,.046),(.034,.085),
             (.031,.110),(.036,.116),(.036,.127),(.032,.135),(.022,.140)],
         [Q,B,G,V,R,R,V,R,R,R,V,R,R,V,G,B,Q],(G,G),12,grip,X,Z,phase=pi/12)
    for side in (-1,1):
        for station,r,w in [(.028,.034,.010),(.109,.035,.011)]:
            collar(nm,grip+X*side*station,X,r,w,G,Q)
        turn(nm,[(.013,.138),(.014,.142),(.009,.146)],[I,G],(S,Q),8,grip,side*X,Z)
    slab(nm,lozenge(0,1.55,.045,.043),.362,.374,G,D,bevel=.002)
    slab(nm,lozenge(0,1.55,.025,.023),.373,.376,Q,B,bevel=.001)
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
    for pot in POTS:
        drain_line(*pot)
    manifold()
    mount()
    lever()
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
                space.region_3d.view_distance=2.31
                space.region_3d.view_location=(0,-.22,1.085)
                space.region_3d.view_rotation=Vector((-.40,1,-.11)).to_track_quat("-Z","Y")
                space.shading.color_type="MATERIAL"
                space.overlay.show_floor=False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"CauldronDrain.blend"),check_existing=False)
    bpy.ops.object.select_all(action="DESELECT")
    result=[]
    for key,items in groups.items():
        obj=make_mesh(key,items)
        obj.location=PIVOTS[key]
        obj.select_set(True)
        result.append(obj)
    bpy.context.view_layer.objects.active=result[0]
    bpy.context.view_layer.update()
    bpy.ops.export_scene.fbx(filepath=str(ART/"CauldronDrain.fbx"),check_existing=False,
        use_selection=True,object_types={"MESH"},global_scale=1.0,
        apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
        use_triangles=True,add_leaf_bones=False,bake_anim=False)
    return {o.name:extents(o) for o in result}


def verify(expected):
    clean()
    bpy.ops.import_scene.fbx(filepath=str(ART/"CauldronDrain.fbx"),use_image_search=False,use_anim=False)
    meshes={o.name:o for o in bpy.context.selected_objects}
    assert meshes.keys()==PIVOTS.keys(),meshes.keys()
    for key,obj in meshes.items():
        assert obj.type=="MESH" and (obj.location-PIVOTS[key]).length<.00001,key
        assert all(abs(a-b)<.00002 for k,row in enumerate(extents(obj))
                   for a,b in zip(row,expected[key][k])),key
        assert all(len(f.vertices)==3 for f in obj.data.polygons)
        print("Round trip OK",key,extents(obj),len(obj.data.polygons),
              "triangles",len(obj.data.materials),"slots",flush=True)

    return meshes


def placement(meshes):
    from mathutils.bvhtree import BVHTree
    from mathutils import Matrix
    def unpack(obj):
        return [obj.matrix_world@v.co for v in obj.data.vertices],[f.vertices[:] for f in obj.data.polygons]
    def bvh(obj):
        return BVHTree.FromPolygons(*unpack(obj),all_triangles=True)
    def load(folder,obj_name,at,scale,yaw=0.):
        folder=ART.parents[2]/folder/"Resources/PodzKitchenArt"
        bpy.ops.import_scene.fbx(filepath=str(folder/(obj_name+".fbx")),
            use_image_search=False,use_anim=False,mtl_name_collision_mode="REFERENCE_EXISTING")
        obj,=bpy.context.selected_objects
        obj.matrix_world=Matrix.Translation(at)@Matrix.Rotation(yaw,4,"Z")@Matrix.Diagonal((*scale,1))@obj.matrix_world
        bpy.context.view_layer.update()
        return obj
    body=bvh(meshes["Body"])
    for label,centre,depth,scale,height in POTS:
        stove=load("Stoves","KitchenStove"+("" if label=="Large" else "Small"),
                   p(centre,depth,0),(scale,scale,height))
        pot=load("CauldronBins","KitchenCauldron",p(centre,depth,.50*height),
                 (scale,scale,height),pi)
        touches=body.overlap(bvh(pot))
        assert touches,label+" socket is not seated"
        assert not body.overlap(bvh(stove)),label+" line hits stove"
        pv,pf=unpack(pot)
        zone=[pv[k] for i,j in touches for k in pf[j]]
        print(label,'candidate facet heights',sorted(set(round(v.z,5) for v in zone)),flush=True)
        assert all(min(pv[k].z for k in pf[j])<.90 for i,j in touches)
        print(label,len(touches),"joint faces; line clears stove",flush=True)
    table=load("TablesSink","ServeTable",p(.11,1.4,0),(1,1,1),pi/2)
    assert not body.overlap(bvh(table))
    vertices,faces=unpack(meshes["Lever"])
    pivot=PIVOTS["Lever"]
    for i in range(71):
        mat=Matrix.Rotation(i*pi/180,3,"X")
        points=[pivot+mat@(v-pivot) for v in vertices]
        assert all(abs(v.x)<.150 and -.53<v.y<-.12 and 1.19<v.z<1.60 for v in points)
        hits=body.overlap(BVHTree.FromPolygons(points,faces,all_triangles=True))
        assert not hits,("interference",i,len(hits))
    print("71 lever poses: clear; table clear",flush=True)


def preview():
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU"
    scene.cycles.samples=6
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1290
    scene.render.resolution_y=880
    scene.render.resolution_percentage=100
    scene.render.filepath=str(Path(tempfile.gettempdir())/"Podz_Drain_Preview.png")
    scene.world=bpy.data.worlds.new("Sky")
    scene.world.color=(.37,.41,.55)
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,-.007,0),rotation=(pi/2,0,0))
    bpy.context.object.data.materials.append(material(W))
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.001))
    bpy.context.object.data.materials.append(material(I))
    target=p(.12,.38,1.005)
    bpy.ops.object.camera_add(location=p(.50,5.20,2.235))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=2.60
    for pos,energy,color,size in [((-1.18,-1.9,2.9),179,(1,.82,.62),1.7),
                                 ((1.1,-.62,2.2),68,(.72,.85,1),1.12),
                                 ((.41,-2.15,.80),61,(1,.85,.70),1.3)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


objects=verify(build())
placement(objects)
if "--preview" in sys.argv:
    preview()
