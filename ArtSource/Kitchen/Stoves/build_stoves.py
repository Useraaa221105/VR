"""Bake two original tavern stoves. Run from Blender 5.3 in a fresh background session:
    blender -b --factory-startup --python-exit-code 1 -P build_stoves.py [-- --preview]
The stoves share the cauldron centre, floor z=0 and cooking surface z=.5.
Front is -Y in Blender, local -Z after Unity's 180-degree Y correction.
The optional preview uses only the exported mesh data and writes outside the project.
Fuel is separate (build_firewood.py). The stove meshes never contain fake logs.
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
ART = HERE.parents[2] / "Assets/Game/Tavern/Art/Kitchen/Stoves/Resources/PodzKitchenArt"
ART.mkdir(parents=True, exist_ok=True)
Z, X, Y = Vector((0,0,1)), Vector((1,0,0)), Vector((0,1,0))
O = Vector((0,0,0))
PALETTE = {
    "Soot": ("29242B", .04, .88), "Iron": ("454451", .39, .58),
    "Steel": ("737782", .39, .52), "Gilt": ("E3AC5C", .40, .44),
    "Bark": ("643A2A", .00, .84), "Oak": ("B16C3C", .00, .75),
    "Ash": ("6B5B54", .00, .90),  "Freestone": ("A58F7A", .00, .86),
    "Sand": ("C7AB89", .00, .85), "Firebrick": ("99503B", .00, .88),
    "Kiln": ("BB714C", .00, .86)
}
S,I,H,G,D,W,A,C,L,B,F=PALETTE
sections,mats={},{}
MODELS=("KitchenStove","KitchenStoveSmall")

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
        m = bpy.data.materials.new("Stove_" + k + "_" + hexcode)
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




def stonework(small, back):
    """Segmented ashlar courses around a real, recessed fuel chamber."""
    nm = "01 Plinth and hearth table"
    main, cap = (B, C) if small else (C, L)

    def course(name, rows, cut, shades, bottom, top):
        rings=[]
        for z,x,d,rear in rows:
            rings.append([Vector((u,v,z)) for u,v in rect(0,(rear-d)/2,2*x,d+rear,cut)])
        loft(name,rings,shades,(bottom,top))

    course(nm,[(0,.466,.466,back-.006),(.013,.475,.475,back),
               (.050,.475,.475,back),(.064,.459,.459,back-.014)],
           .065,[A,main,cap],A,A)
    course(nm,[(.425,.455,.451,back-.019),(.438,.470,.472,back-.003),
               (.485,.474,.475,back),(.500,.460,.461,back-.014)],
           .069,[A,main,cap],A,C if small else A)
    nm="02 Firebox and mortar"
    # Wide dark firebrick recess, leaving room for the three runtime billets.
    block(nm,(0, (back-.24)/2-.013, .245),(.87,back+.24-.026,.376),S,.017)
    for sign in (-1,1):
        block(nm,(sign*.362,-.345,.243),(.146,.226,.37),A)
        block(nm,(sign*.282,-.334,.175),(.018,.214,.224),S)
    block(nm,(0,-.338,.353),(.56,.212,.157),S)
    nm="03 Bonded facing and returns"
    colours = [F,B,B,F,B,F,B] if small else [L,C,C,A,C,L,C]
    # Alternate long headers and shorter returns; the two front corners interlock.
    levels=[.065,.156,.241,.323,.429] if small else [.065,.179,.303,.429]
    for row,(low,high) in enumerate(zip(levels,levels[1:])):
        height=high-low-.003
        top=row==len(levels)-2
        for sign in (-1,1):
            start=-.365 if row%2==0 else -.324
            stops=[start]
            steps=4 if small else 3
            for j in range(1,steps):
                offset=(.032 if (j+row)%2==0 else -.023)*sign
                stops.append(start+(back-.012-start)*j/steps+offset)
            stops.append(back-.014)
            for j,(p,q) in enumerate(zip(stops,stops[1:])):
                c=colours[(j+sign*2+row*2)%len(colours)]
                slab(nm,rect(sign*(p+q)*.5,(high+low)/2,q-p-.004,height,.011),
                     .384,.462+.002*((row+j)%3),c,A,x=Y*sign,y=Z,bevel=.006)
            if not top:
                a=.293
                q=.457
                block(nm,(sign*(q+a)/2,(start-.460)/2,(low+high)/2),
                      (q-a,start+.460,height),colours[(row+sign)%7],.014,.008,A)
        if top:
            pts=[-.457,-.219,.025,.257,.457] if small else [-.457,-.170,.137,.457]
            for j,(p,q) in enumerate(zip(pts,pts[1:])):
                block(nm,((p+q)/2,(start-.459)/2,(high+low)/2),
                      (q-p-.004,start+.459,height),colours[j+2],.014,.007,A)
        # The smaller free-standing model also has a finished back.
        stops=[-.413,-.19,.061,.238,.413] if small else [-.413,-.088,.155,.413]
        for j,(p,q) in enumerate(zip(stops,stops[1:])):
            slab(nm,rect(-(p+q)/2,(high+low)/2,q-p-.004,height,.012),
                 back-.077,back-.009,colours[(row+j+1)%7],A,x=-X,y=Z,bevel=.008)

    nm="04 Radial voussoirs and springers"
    # Radial bricks splay from a flattened segmental arch; the centre key stands proud.
    count=9 if small else 7
    apex=.267
    for side in (-1,1):
        block(nm,(side*.305,-.434,.123),(.064,.111,.118),C if small else B,.010,.007,A)
        block(nm,(side*.317,-.455,.178),(.087,.087,.031),L if small else F,.006,.004,A)
    for i in range(count):
        key=i==count//2
        a0=pi*i/count+.008
        a1=pi*(i+1)/count-.008
        def arch(a,r,rise):
            return (r*cos(a),.180+rise*sin(a))
        pts=[arch(a0,.273,apex-.180),arch(a0,.338,.135+key*.014),
             arch(a1,.338,.135+key*.014),arch(a1,.273,apex-.180)]
        c=L if key else ((C if i%2 else L) if small else (B if i%2 else F))
        slab(nm,pts,.337,.491+key*.011,c,A,bevel=.006)
    slab(nm,lozenge(0,.297,.041,.046),.500,.507,I,S,bevel=.003)
    rivet(nm,0,.297,.507,.009,G,4)
    # Cantilevered two-step grate. The front log rides proud of the opening
    # so that its split face is not obscured by the spice rail above the stove.
    # All coordinates here are relative to the stove's centre (+.05 in a pot).
    nm="05 Stepped fire basket"
    block(nm,(0,-.429,.071),(.559,.266,.018),I,.003,.002,S)
    block(nm,(0,-.383,.092),(.532,.154,.024),S,.004,.003,I)
    for i in range(-6,7):
        x=i*.041
        block(nm,(x,-.385,.104),(.024,.148,.008),I,.002,.001,H)
    # Radiused shoulders and a low rounded lip leave the long grain unobstructed.
    for side in (-1,1):
        x=side*.255
        outline=[(-.556,.073),(-.554,.109),(-.532,.113),(-.489,.100),
                 (-.466,.110),(-.438,.145),(-.347,.145),(-.339,.075)]
        slab(nm,outline,x-.011,x+.011,I,S,x=Y,y=Z,bevel=.003)
        block(nm,(side*.258,-.552,.095),(.034,.024,.05),I,.005,.003,H)
        rivet(nm,side*.258,.095,.565,.008)
    block(nm,(0,-.557,.079),(.486,.014,.016),H,.004,.002,I)
    block(nm,(0,-.564,.077),(.452,.003,.005),G,.001)
    # Soot-darkened lining remains quiet when the flame has gone out.
    nm="06 Firebrick lining"
    for row in range(3):
        for i in range(-2,3):
            block(nm,(i*.102,-.248,.117+row*.056),(.099,.019,.053),
                  A if (i+row)%3==0 else S,.005,.003,S)

def crown(small):
    nm="07 Firebrick crown"
    # Four iron feet sit at radius .259 (+.050). The free ring begins at .323.
    # Tallest live flame roots move around radius .160, 60 mm above the table.
    turn(nm,[(.318,.496),(.373,.496),(.373,.511),(.318,.511)],[S,I,H,I],n=24)
    count=16 if small else 12
    for i in range(count):
        lo=tau*i/count+.008
        hi=tau*(i+1)/count-.008
        def arc(radius,a):
            return (radius*cos(a),radius*sin(a))
        mid=(lo+hi)/2
        pts=[arc(.324,lo),arc(.376,lo),arc(.376,mid),arc(.376,hi),arc(.324,hi),arc(.324,mid)]
        c=(L if i%3==1 else C) if small else (F if i%3 else B)
        slab(nm,pts,.506,.555+.003*(i%3),c,A,x=X,y=Y,bevel=.006)
    # Dish and individual charcoal chunks. Nothing self-illuminates when the fire dies.
    nm="08 Ash bed"
    turn(nm,[(.195,.495),(.207,.499),(.207,.514),(.197,.519),(.190,.513),(.183,.508)],
         [S,I,H,I,S],(S,S),20)
    for i in range(15):
        a=tau*i/15
        c=direction(a)*(.157+.009*(i%3))
        r=.025+.005*(i%3)
        turn(nm,[(r*.74,.506),(r,.516),(r*.76,.529+.005*(i%3))],
             [S,A if i%3==0 else I],(S,A if i%4==1 else I),5,c,phase=a)
    # Only coal and clinker up top: all visible firewood belongs to the
    # player's actual load in the lower opening, never to the static art.
    nm="09 Clinker"
    for i in range(10):
        a=tau*i/10+(.1 if small else -.14)
        c=direction(a)*(.082+.009*(i%3))
        turn(nm,[(.035,.506),(.043,.526),(.030,.535+.003*(i%3))],
             [S,A if i%3 else I],(S,B if i%4==0 else S),6,c,phase=a)
    turn(nm,[(.055,.505),(.054,.529),(.046,.541)], [S,A],(S,S),9,O)


def ironwork(small):
    nm="10 Air dampers"
    for side in (-1,1):
        u=Y*side
        axis=X*side
        core=Vector((side*.463,.025,.25))
        turn(nm,[(.118,-.014),(.116,.005),(.103,.013),(.098,.015)],
             [S,I,H],(S,I),10,core,axis,Z,phase=pi/10)
        turn(nm,[(.089,.012),(.089,.020),(.082,.024)],
             [S,G],(I,S),10,core,axis,Z,phase=pi/10)
        n=6 if small else 8
        for i in range(n):
            a=tau*i/n
            def iris(t,r):
                return (side*.025+cos(t)*r,.25+sin(t)*r)
            pts=[iris(a,.014),iris(a+.13,.072),iris(a+.52,.069),iris(a+.34,.029)]
            slab(nm,pts,.484,.489,H if i%2 else I,S,x=u,y=Z,bevel=.002)
        turn(nm,[(.025,.021),(.027,.028),(.017,.033)],[D,G],(I,G),6,core,axis,Z)

    nm="11 Shelf corbels"
    # The rail is suspended over the arched opening and bears on two iron scrolls.
    for side in (-1,1):
        x=.410*side
        slab(nm,rect(x,.404,.055,.245,.016),.431,.476,I,S,bevel=.005)
        for z in (.314,.391,.495):
            rivet(nm,x,z,.477,.010)
        arm=[(-.453,.445),(-.474,.448),(-.523,.515),(-.583,.556),
             (-.58,.584),(-.457,.584),(-.457,.552),(-.518,.548),(-.459,.481)]
        slab(nm,arm,x-.019,x+.019,I,S,x=Y,y=Z,bevel=.004)
        # Pierced scroll centres, visible in oblique light beneath the buttons.
        turn(nm,[(.026,-.022),(.026,.022),(.020,.026),(.012,.026),(.012,-.022)],
             [I,H,G,S,I],n=9,center=Vector((x,-.493,.521)),axis=side*X,up=Z)
    nm="12 Oak control ledge"
    slab(nm,rect(0,-.527,.98,.163,.029),.576,.621,W,D,x=X,y=Y,bevel=.007)
    block(nm,(0,-.593,.598),(.923,.035,.032),D,.007,.005,D)
    block(nm,(0,-.600,.597),(.896,.023,.005),W)
    for side in (-1,1):
        x=side*.397
        slab(nm,rect(x,-.530,.052,.172,.012),.574,.625,I,S,x=X,y=Y,bevel=.003)
        rivet(nm,x,.598,.616,.012)
        for h in (-.563,-.478):
            turn(nm,[(.009,.623),(.009,.627),(.006,.630)],
                 [I,G],(I,G),6,Vector((x,h,0)))
    slab(nm,lozenge(0,.600,.10,.046),.607,.618,I,S,bevel=.002)
    slab(nm,lozenge(0,.600,.065,.028),.615,.621,G,D,bevel=.002)

    # Backing, not a new UI plane: controls protrude at least 38 mm beyond this oak.
    nm="13 Raised button backrest"
    outline=[(-.388,.612),(.388,.612),(.388,.703),(.347,.771),(-.347,.771),(-.388,.703)]
    slab(nm,outline,.511,.551,D,I,bevel=.006)
    slab(nm,rect(0,.702,.690,.139,.020),.542,.552,W,D,bevel=.004)
    for side in (-1,1):
        x=.362*side
        slab(nm,rect(x,.674,.032,.119,.011),.545,.561,I,S,bevel=.004)
        rivet(nm,x,.705,.563,.009)
        rivet(nm,x,.644,.563,.009)
    # A rail supports the spice buttons; at early stages it is just carved wood.
    nm="14 Seasoning rail and drain stay"
    for side in (-1,1):
        x=.397*side
        block(nm,(x,-.510,.332),(.049,.111,.043),I,.008,.003,S)
        block(nm,(x,-.510,.469),(.026,.119,.027),I,.005,.003,S)
        block(nm,(x,-.549,.414),(.033,.025,.159),I,.007,.004,S)
        rivet(nm,x,.464,.561,.010)
    slab(nm,rect(0,.33,.944,.052,.018),.537,.576,D,I,bevel=.005)
    block(nm,(0,-.574,.332),(.873,.005,.008),W)
    for x in (-.279,0,.279):
        slab(nm,lozenge(x,.33,.073,.050),.574,.579,I,S,bevel=.002)
        slab(nm,lozenge(x,.33,.047,.033),.578,.581,G,D,bevel=.002)
    for side in (-1,1):
        x=side*.427
        slab(nm,rect(x,.33,.029,.060,.008),.535,.578,H,I,bevel=.003)
        rivet(nm,x,.330,.578,.008)
    # The drain control is fixed on the right of the panel, just above this rail.
    slab(nm,rect(.33,.470,.186,.065,.015),.543,.576,I,S,bevel=.004)
    block(nm,(.258,-.504,.469),(.028,.108,.034),I,.006,.003,S)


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
    for small,name in enumerate(MODELS):
        # Large stove backs stop at world x=-3.959; western stonework starts at -3.974.
        back=.475 if small else .380
        sections.clear()
        stonework(small,back)
        crown(small)
        ironwork(small)
        verts,faces,cols=[],[],[]
        edit=bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(edit)
        for part,data in sections.items():
            obj=make_mesh(part,data)
            obj.location.x=.58 if small else -.58
            edit.objects.link(obj)
            bpy.context.scene.collection.objects.unlink(obj)
            v,f,c=data
            offset=len(verts)
            faces.extend(tuple(i+offset for i in face) for face in f)
            verts.extend(v)
            cols.extend(c)
        combined=make_mesh(name,(verts,faces,cols))
        bpy.context.view_layer.update()
        expected[name]=extents(combined)
        bpy.ops.object.select_all(action="DESELECT")
        combined.select_set(True)
        bpy.context.view_layer.objects.active=combined
        bpy.ops.export_scene.fbx(filepath=str(ART/(name+".fbx")),check_existing=False,
            use_selection=True,object_types={"MESH"},global_scale=1.0,
            apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z",axis_up="Y",use_space_transform=True,bake_space_transform=True,
            use_triangles=True,add_leaf_bones=False,bake_anim=False)
        bpy.data.objects.remove(combined,do_unlink=True)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=="VIEW_3D":
                space=area.spaces.active
                space.region_3d.view_distance=2.75
                space.region_3d.view_location=(0,-.06,.36)
                space.region_3d.view_rotation=Vector((-.40,1,-.42)).to_track_quat("-Z","Y")
                space.shading.color_type="MATERIAL"
                space.overlay.show_floor=False
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"KitchenStoves.blend"),check_existing=False,compress=True)
    return expected


def verify(expected):
    clean()
    meshes=[]
    for small,name in enumerate(MODELS):
        bpy.ops.import_scene.fbx(filepath=str(ART/(name+".fbx")),use_image_search=False,use_anim=False,
                                 mtl_name_collision_mode='REFERENCE_EXISTING')
        obj,=bpy.context.selected_objects
        assert obj.type=="MESH" and obj.location.length<.00001,name
        assert all(abs(a-b)<.00002 for k,row in enumerate(extents(obj))
                   for a,b in zip(row,expected[name][k])),name
        assert all(len(f.vertices)==3 and f.area>1e-10 for f in obj.data.polygons)
        assert all(len(m.name.split("_")[-1])==6 for m in obj.data.materials)
        # Check true top contacts on the 4 kettle feet and clearance at live fire roots.
        inv=obj.matrix_world.inverted()
        def down(p):
            hit,point,_,_=obj.ray_cast(inv@p,inv.to_3x3()@(-Z))
            assert hit,p
            return (obj.matrix_world@point).z
        for i in range(4):
            foot=direction(tau*(i+.5)/4)*.259
            for j in range(16):
                assert abs(down(foot+Z*.670+direction(j*tau/16)*.041)-.5)<1e-5
        assert max(down(direction(j*tau/36)*r+Z*.65)
                   for r in (.0,.04,.08,.12,.16) for j in range(36))<.60
        # Actual loading lip and second billet's support, measured in the
        # exported meshes rather than inferred from the drawing.
        for x in [-.164,0,.164]:
            for depth,level in [(.528,.080),(.450,.108)]:
                hit,p,_,_=obj.ray_cast(inv@Vector((x,-depth,.15)),inv.to_3x3()@(-Z))
                assert hit and abs((obj.matrix_world@p).z-level)<1e-5
        for x in [-.245,-.125,0,.125,.245]:
            for z in [.155,.181,.210]:
                hit,p,_,_=obj.ray_cast(inv@Vector((x,-.73,z)),inv.to_3x3()@Y)
                assert hit and (obj.matrix_world@p).y>-.275,(x,z,p)
        # At the actual scale the west wall is never pierced by the new envelope.
        edge=-3.4-(.05+extents(obj)[1][1])*(.82 if small else 1.3)
        assert edge> -3.974
        print("Round trip OK",name,extents(obj),len(obj.data.polygons),
              "triangles",len(obj.data.materials),"slots, west x",round(edge,4),flush=True)
        meshes.append(obj)
    return meshes


def preview(meshes):
    scene=bpy.context.scene
    scene.render.engine="CYCLES"
    scene.cycles.device="CPU"
    scene.cycles.samples=6
    scene.cycles.max_bounces=3
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1280
    scene.render.resolution_y=720
    scene.render.resolution_percentage=100
    scene.render.filepath=str(Path(tempfile.gettempdir())/"Podz_Stoves_Preview.png")
    scene.world=bpy.data.worlds.new("Sky")
    scene.world.color=(.35,.405,.52)
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.001))
    backdrop=bpy.data.materials.new("Floor")
    backdrop.diffuse_color=(.15,.128,.115,1)
    bpy.context.object.data.materials.append(backdrop)
    meshes[0].location.x=-.58
    meshes[1].location.x=.58
    target=Vector((0,-.08,.33))
    bpy.ops.object.camera_add(location=(1.78,-4.27,2.50))
    cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat("-Z","Y").to_euler()
    cam.data.type="ORTHO"
    cam.data.ortho_scale=2.78
    for pos,energy,color,size in [((-1.3,-1.9,2.1),113,(1,.80,.57),1.6),
                                 ((1.5,.055,1.73),65,(.80,.88,1),1.32),
                                 ((.82,-2.6,.50),32,(1,.86,.64),1.20)]:
        bpy.ops.object.light_add(type="AREA",location=pos)
        lamp=bpy.context.object
        lamp.rotation_euler=(target-lamp.location).to_track_quat("-Z","Y").to_euler()
        lamp.data.energy,lamp.data.color,lamp.data.size=energy,color,size
    bpy.ops.render.render(write_still=True)


meshes=verify(build())
if "--preview" in sys.argv:
    preview(meshes)
