"""Original portable split log, scorched log and tavern log stand.
    blender -b --factory-startup --python-exit-code 1 -P build_firewood.py [-- --preview]
The stand is authored in metres with its foot at zero; front faces -Y.
The two billets share a centre pivot and a 400 x 80 mm envelope along X.
Only the standalone FBXs are exported. The optional preview imports and
fills the two stoves and rack solely in memory, after verification.
"""
import sys
import tempfile
from pathlib import Path
from math import sin, cos, pi, tau
from mathutils import Matrix
import bpy
import bmesh
from mathutils import Vector

if not bpy.app.background:
    raise RuntimeError("Run in a new background Blender session with -b")
HERE = Path(__file__).resolve().parent
ART = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/Stoves/Resources/PodzKitchenArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
PALETTE = {
    "Soot": ("29242B", .04, .88), "Iron": ("454451", .39, .58),
    "Steel": ("737782", .39, .52), "Gilt": ("E3AC5C", .40, .44),
    "Bark": ("643A2A", .00, .84), "Oak": ("B16C3C", .00, .75),
    "Ash": ("6B5B54", .00, .90),  "Freestone": ("A58F7A", .00, .86),
    "Heart": ("D99345", .00, .78), "Sap": ("FFD387", .00, .75),
    "Coal": ("502B25", .00, .88), "Cinder": ("C0401C", .00, .85),
    "Warm": ("F19745", .00, .79), "Split": ("FFD881", .00, .75)
}
S,I,H,G,D,W,A,C,L,B,K,R,E,F=PALETTE
sections,mats={},{}
MODELS=("Firewood", "FirewoodBurning", "FirewoodRack")
PILE = [(-.005,.589,.040),(.005,.589,-.040),(.008,.520,.080),
        (0,.520,0),(-.008,.520,-.080)]
LOAD = [(-.026,.120,-.478),(.035,.148,-.400),(0,.19627,-.46183)]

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
        m = bpy.data.materials.new("Billet_" + k + "_" + hexcode)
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




def billet(hot):
    bark, grain, heart, sap = (K,R,E,F) if hot else (D,W,L,B)
    nm="01 Bark and split heartwood"
    # Broad hewn facets over the top, darker rounded bark left beneath.
    # One continuous outer profile, contrasting sawn rings on the ends.
    skins=[grain,heart,sap,heart,sap,grain,bark,bark,grain,bark,bark,grain]
    turn(nm,[(.0355,-.197),(.040,-.188),(.040,.188),(.0355,.197)],
         [bark,skins,bark],(sap,sap),12,O,X,Y)
    for side in (-1,1):
        nm="02 Sawn rings"
        turn(nm,[(.029,.196),(.028,.1979),(.024,.1982),(.012,.1982),(.010,.1986)],
             [grain,grain,heart,grain],(grain,sap),9,Vector((0,.002*side,.001)),X*side,Y)
        # Two tapered radial checks. They also mark the 200 mm end stations.
        for a in (.9*side,-.15+pi*side):
            d=Vector((cos(a),sin(a)))
            t=Vector((-d.y,d.x))
            points=[d*.034+t*.0017, d*.029-t*.0021, d*.010+t*.0012, d*.019+t*.002]
            slab(nm,points,.1966,.200,bark,x=Y*side,y=Z)
    nm="03 Long fibres and ember fissures"
    def ribbon(angle,coords,mat):
        # Keep detail inside the 40 mm sweep radius, on the side facets.
        v=Y*cos(angle)+Z*sin(angle)
        u=v.cross(X)
        slab(nm,[(x*.001,y*.001) for x,y in coords],.0382,.0392,mat,x=X,y=u)
    for side in (-1,1):
        a=0 if side==1 else pi
        def draw(band,points,tint):
            ribbon(a+side*band*pi/12,[(x*side,y) for x,y in points],tint)
        draw(1,[(-186,-5),(-106,-2),(-87,3),(-19,4),(-82,6),(-110,2),(-185,2)],sap)
        draw(1,[(186,-6),(99,-3),(85,3),(27,6),(97,7),(111,3),(185,0)],heart if not hot else sap)
        draw(3,[(-185,-5),(-102,4),(-32,1),(17,6),(-39,-2),(-116,-1)],grain)
        draw(5,[(29,1),(80,-4),(183,-4),(183,3),(86,-1)],grain)
        draw(-1,[(-179,-4),(-123,-3),(-80,5),(-131,2),(-156,3)],heart if hot else grain)
        draw(-1,[(91,-6),(130,4),(183,-2),(171,4),(133,7)],heart if hot else grain)
        # A knot in each side, where the bark curls back onto itself.
        angle=a-side*pi/12
        v=Y*cos(angle)+Z*sin(angle)
        turn(nm,[(.0059,.038),(.0059,.039),(.0031,.03905)],
             [heart if hot else grain,grain],(bark,bark),7,X*(side*.014),v,v.cross(X),ratio=4.7)
        draw(-3,[(-177,-6),(-85,-1),(-8,-4),(48,1),(162,-3),(83,4),(-16,1),(-93,6)],
             grain if hot else bark)


def stand():
    nm="01 Forged feet and oak legs"
    for a in (-1,1):
        for b in (-1,1):
            x,y=a*.224,b*.132
            block(nm,(x,y,.228),(.052,.054,.418),D,.006,.004,A)
            block(nm,(x,y,.023),(.066,.066,.046),I,.006,.003,S)
            for z in (.060,.388):
                block(nm,(x,y,z),(.058,.062,.022),I,.003,.002,H)
                if b<0:
                    rivet(nm,x,z,.164,.007)
        block(nm,(a*.224,0,.101),(.050,.310,.043),W,.005,.003,D)
    nm="02 Lower stretchers and trestle"
    for sgn in (-1,1):
        block(nm,(0,sgn*.132,.101),(.430,.040,.043),D,.005,.003,W)
        # Low crossed iron braces on the back and twin front knees.
        p=(sgn*.199,.145,.116)
        q=(-sgn*.199,.145,.374)
        rod(nm,p,q,.012,I,n=6)
        outline=[(sgn*u,z) for u,z in [(.200,.228),(.199,.298),(.115,.405),(.061,.404)]]
        slab(nm,outline,.107,.148,W,D,bevel=.004)
    rivet(nm,0,.245,-.131,.014)
    nm="03 Raised heartwood carrier"
    block(nm,(0,0,.431),(.519,.342,.075),D,.011,.006,A)
    block(nm,(0,0,.407),(.539,.36,.020),I,.005,.003,H)
    block(nm,(0,0,.470),(.54,.370,.020),W,.006,.003,D)
    for side in (-1,1):
        block(nm,(0,side*.147,.485),(.482,.018,.025),I,.004,.002,H)
        for x in [-.209,.209]:
            block(nm,(x,side*.174,.435),(.033,.010,.070),I,.004,.002,H)
            if side<0:
                for z in (.418,.450):
                    rivet(nm,x,z,.180,.0064)
    nm="04 Uprights and carry irons"
    for side in (-1,1):
        x=.239*side
        pts=[(-.145,.47),(-.115,.546),(-.065,.604),(.065,.604),(.115,.546),(.145,.47)]
        for p,q in zip(pts,pts[1:]):
            rod(nm,(x,*p),(x,*q),.011,I,n=8)
        for sign in (-1,1):
            turn(nm,[(.019,.460),(.019,.488),(.014,.498)],
                 [I,G],(S,I),8,Vector((x,sign*.141,0)))
        turn(nm,[(.013,-.065),(.016,-.053),(.016,-.044),(.014,-.041),(.014,.041),
                 (.016,.044),(.016,.053),(.013,.065)],
             [I,G,D,W,D,G,I],(S,S),10,Vector((x,0,.604)),Y,Z)
    nm="05 Cooper's mark"
    slab(nm,rect(0,.438,.163,.039,.012),.169,.175,I,S,bevel=.0025)
    for x in (-.044,.044):
        slab(nm,lozenge(x,.438,.017,.01),.174,.177,G)
    for x,z in [(-.009,.431),(.009,.431),(0,.445)]:
        turn(nm,[(.008,.174),(.008,.178),(.004,.179)],[G,W],(D,L),8,
             Vector((x,0,z)),-Y,Z)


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



def generate():
    clean()
    for i,name in enumerate(MODELS):
        sections.clear()
        if i==2:
            stand()
        else:
            billet(i==1)
        edit=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(edit)
        verts,faces,cols=[],[],[]
        for part,data in sections.items():
            obj=make_mesh(part,data)
            obj.location=Vector((.33,.15,0)) if i==2 else Vector((-.30,.13-i*.25,.04))
            edit.objects.link(obj)
            bpy.context.scene.collection.objects.unlink(obj)
            v,f,c=data
            base=len(verts)
            verts.extend(v)
            faces.extend(tuple(j+base for j in face) for face in f)
            cols.extend(c)
        mesh=make_mesh(name,(verts,faces,cols))
        bpy.ops.object.select_all(action="DESELECT")
        mesh.select_set(True)
        bpy.context.view_layer.objects.active=mesh
        bpy.ops.export_scene.fbx(filepath=str(ART/(name+".fbx")),check_existing=False,
            use_selection=True,object_types={"MESH"},global_scale=1.0,
            apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
            use_triangles=True,add_leaf_bones=False,bake_anim=False)
        bpy.data.objects.remove(mesh,do_unlink=True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=="VIEW_3D":
                space=area.spaces.active
                space.region_3d.view_distance=1.6
                space.region_3d.view_location=(0,0,.26)
                space.region_3d.view_rotation=Vector((-.27,1,-.51)).to_track_quat("-Z","Y")
                space.shading.color_type="MATERIAL"
                space.overlay.show_floor=False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"Firewood.blend"),check_existing=False,compress=True)


def load(name):
    bpy.ops.import_scene.fbx(filepath=str(ART/(name+".fbx")),use_image_search=False,use_anim=False,
                             mtl_name_collision_mode='REFERENCE_EXISTING')
    obj,=bpy.context.selected_objects
    return obj


def verify():
    clean()
    meshes=[]
    for i,name in enumerate(MODELS):
        obj=load(name)
        assert obj.type=="MESH" and obj.location.length<1e-5,name
        b=extents(obj)
        if i==2:
            assert b==[(-.27,-.185,0),(.27,.185,.620)],b
        else:
            assert b==[(-.20,-.04,-.04),(.20,.04,.04)],b
            points=[obj.matrix_world@v.co for v in obj.data.vertices]
            assert max((p.y**2+p.z**2)**.5 for p in points) < .04001
        assert all(len(f.vertices)==3 and f.area>1e-10 for f in obj.data.polygons)
        assert all(len(m.name.split("_")[-1])==6 for m in obj.data.materials)
        print("FIREWOOD_OK",name,b,len(obj.data.polygons),"triangles",len(obj.data.materials),"slots",flush=True)
        meshes.append(obj)
    return meshes


def place(mesh,position,yaw=0):
    copy=mesh.copy()
    bpy.context.scene.collection.objects.link(copy)
    copy.matrix_world=Matrix.Translation(position)@Matrix.Rotation(yaw,4,"Z")@mesh.matrix_world
    return copy


def preview(meshes):
    raw,hot,rack=meshes
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU"
    scene.cycles.samples=7
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1340
    scene.render.resolution_y=720
    scene.render.resolution_percentage=100
    scene.render.filepath=str(Path(tempfile.gettempdir())/"Podz_Firewood_Preview.png")
    scene.world=bpy.data.worlds.new("Sky")
    scene.world.color=(.52,.47,.45)
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.001))
    floor=bpy.data.materials.new("Studio")
    if not floor.node_tree:
        floor.use_nodes=True
    floor.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value=(.095,.067,.045,1)
    bpy.context.object.data.materials.append(floor)
    for i,(x,h,z) in enumerate(PILE):
        place(raw,(x,-.13-z,h),pi*(i%2))
    rack.location.y=-.13
    for i,key in enumerate(("KitchenStove","KitchenStoveSmall")):
        stove=load(key)
        centre=-.83 if i==0 else .83
        stove.location.x=centre
        for j,(x,h,z) in enumerate(LOAD):
            place(hot,(centre+x,z-.05,h),pi*(j%2))
        bpy.ops.object.light_add(type="POINT",location=(centre,-.397,.205))
        lamp=bpy.context.object
        lamp.data.energy=.36
        lamp.data.color=(1,.29,.04)
        lamp.data.shadow_soft_size=.065
    raw.location=(0,-.73,.04)
    hot.location=(0,-.84,.04)
    target=Vector((0,-.14,.32))
    bpy.ops.object.camera_add(location=(.65,-4.40,2.63))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=2.91
    for pos,energy,color,size in [((-1.3,-1.9,2.1),103,(1,.80,.57),1.6),
                                 ((1.5,.055,1.73),65,(.80,.88,1),1.32),
                                 ((.82,-2.6,.50),30,(1,.86,.64),1.20)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


if __name__=="__main__":
    generate()
    objects=verify()
    if "--preview" in sys.argv:
        preview(objects)
