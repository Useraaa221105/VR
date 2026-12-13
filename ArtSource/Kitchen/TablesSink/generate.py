"""Build the tavern's table set. Blender 5.x: blender -b -t 4 --factory-startup -P generate.py
Hand-authored meter dimensions, flat shading. Rebuilds only these five FBX files and TablesSink.blend.
Add -- --preview to render a studio contact sheet alongside the source.
"""
import math
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

SOURCE = Path(__file__).resolve().parent
EXPORT = SOURCE.parents[2] / 'Assets/Game/Tavern/Art/Kitchen/TablesSink/Resources/PodzKitchenArt'
NAMES = {
    'PrepCounter':  (5, .60, .90),
    'ServeTable':   (.50, .50, .80),
    'DiningTable':  (1, 1, .79),
    'Sink':         (.60, .45, .239),
    'CuttingBoard': (.60, .40, .03),
}
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
pi, sin, cos = math.pi, math.sin, math.cos


def material(role, code, metal=0., rough=.64):
    m = bpy.data.materials.new('TS_' + role + '_' + code)
    rgb = [(int(code[i:i+2], 16)/255.) for i in (0, 2, 4)]
    rgba = [c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in rgb] + [1.]
    m.diffuse_color = rgba
    m.roughness = rough
    m.metallic = metal
    if not m.node_tree:
        m.use_nodes = True
    n = m.node_tree.nodes.get('Principled BSDF')
    n.inputs['Base Color'].default_value = rgba
    n.inputs['Metallic'].default_value = metal
    n.inputs['Roughness'].default_value = rough
    return m


shadow = material('Umber', '482C23')
dark = material('Heartwood', '683921')
nut = material('Walnut', '885033')
oak = material('Oak', 'A4683E')
honey = material('Honey', 'BE8450')
maple = material('Maple', 'DBA867')
iron = material('Iron', '393A3D', .47, .53)
brass = material('Brass', 'CD9546', .55, .34)
pewter = material('AgedBrass', '89602F', .45, .45)
clay = material('Stone', 'A9AB9F')
cream = material('Porcelain', 'E3DBC2', .0, .35)
water = material('Pool', '4095A1', .04, .22)
glint = material('Glint', '99DFE0', .0, .27)

models = {}
verts, faces, slots = [], [], []


def add_face(indices, mat):
    faces.append(tuple(indices))
    slots.append(mat)


def loft(rows, mat, caps=True):
    """Loft ordered loops. A material list assigns the transition after each loop."""
    n = len(rows[0])
    i0 = len(verts)
    for row in rows:
        assert len(row) == n
        verts.extend(tuple(p) for p in row)
    colors = mat if isinstance(mat, (tuple, list)) else [mat] * (len(rows)-1)
    assert len(colors) == len(rows)-1
    if caps:
        add_face(reversed(range(i0, i0+n)), colors[0])
        last = i0 + n*(len(rows)-1)
        add_face(range(last, last+n), colors[-1])
    for j, color in enumerate(colors):
        base = i0 + n*j
        for k in range(n):
            a, b = base+k, base+(k+1)%n
            add_face((a, b, b+n, a+n), color)


def rectangle(w, d, c=0):
    a, b = w/2, d/2
    if c <= 0:
        return [(-a,-b), (a,-b), (a,b), (-a,b)]
    c = min(c, a*.95, b*.95)
    return [(-a+c,-b), (a-c,-b), (a,-b+c), (a,b-c),
            (a-c,b), (-a+c,b), (-a,b-c), (-a,-b+c)]


def rectrow(x, y, z, w, d, c=0):
    return [(x+u, y+v, z) for u,v in rectangle(w,d,c)]


def block(x, y, z, w, d, h, mat, bevel=0, corner=None):
    b = min(bevel, .37*min(w,d,h))
    c = corner if corner is not None else b
    if b == 0:
        loft([rectrow(x,y,z+t*h/2,w,d,c) for t in (-1,1)], mat)
    else:
        loft([rectrow(x,y,Z,w-2*i,d-2*i,max(0, c-i*.5))
              for Z,i in ((z-h/2,b), (z-h/2+b,0), (z+h/2-b,0), (z+h/2,b))], mat)


def beam(a, b, w, d, mat, c=.005, up=(0,1,0)):
    a, b = Vector(a), Vector(b)
    n = (b-a).normalized()
    side = Vector(up).cross(n).normalized()
    along = n.cross(side)
    assert side.length > .99
    loft([[p + side*u + along*v for u,v in rectangle(w,d,c)]
          for p in (a,b)], mat)


def pipe(points, radii, mat, sides=10, normal=(1,0,0), phase=0):
    """Faceted lathe or swept tube in a plane; normal is perpendicular to that plane."""
    points, n = [Vector(p) for p in points], Vector(normal).normalized()
    rs = radii if isinstance(radii,(tuple,list)) else [radii]*len(points)
    rows = []
    for i,(p,r) in enumerate(zip(points,rs)):
        t = (points[min(i+1,len(points)-1)]-points[max(0,i-1)]).normalized()
        v = t.cross(n).normalized()
        u = v.cross(t).normalized()
        assert v.length > .99
        rows.append([p + r*(u*cos(2*pi*k/sides+phase)+v*sin(2*pi*k/sides+phase))
                     for k in range(sides)])
    loft(rows, mat)


def turn(x, y, zr, mat, sides=10, phase=0):
    pipe([(x,y,z) for z,r in zr], [r for z,r in zr], mat, sides, phase=phase)


def pin(x, y, z, r, mat=brass, direction=-1):
    pipe([(x,y+direction*r*a,z) for a in (-.2,.24,.4)], [r,r,r*.67], mat, 8)


def stud(x,y,z,r,mat=brass):
    turn(x,y,[(z-r*.3,r),(z,r*.83)], mat, 8)


def mark(x, y, z, length, width, mat, slope=0):
    """Small tapered inlay with a hand-cut, asymmetric tip."""
    path = [(-.50,0), (-.14,-.44), (.20,-.31), (.5,.12), (.12,.27), (-.23,.36)]
    loft([[(x+u*length, y+v*width+u*slope, h) for u,v in path]
          for h in (z-.0015,z)],mat)


def planks(w,d,z,h,count,ends,grain=True):
    # A continuous substrate closes the seams; the decorative cuts are flush to 0.4 mm.
    block(0,0,z-h*.65,w-.032,d-.023,h*.59,dark,corner=.011)
    top = z-.00075
    w0 = w-2*ends-.004
    b = min(.006,h*.094)
    for s in (-1,1):
        x = s*(w-ends)*.5
        block(x,0,top-h/2,ends,d,h,nut,b,.013 if w>.7 else .009)
        for y in (-1,1):
            stud(x, y*(d*.5-.042), z,.012,iron)
    dy = d/count
    for i in range(count):
        y = -d*.5 + (i+.5)*dy
        shade = (oak,honey,oak,nut,oak)[i%5]
        block(0,y,top-h*.5,w0,dy-.002,h,shade,b)
        if not grain:
            continue
        for j in range(max(1,int(w0/1.1))):
            m = max(1,int(w0/1.1))
            x = w0*((j+.5)/m-.5)
            xx = w0/m
            mark(x-xx*(.12 if i%2 else -.16), y+dy*.19,z,
                 xx*(.40 if i%2 else .29), .0045, nut if shade != nut else dark, slope=.005)
            mark(x+xx*(.17 if i%2 else -.14), y-dy*.16,z,
                 xx*.21,.0042, honey if shade != honey else oak, slope=-.003)
            if w > .65 and (i*3+j)%7 == 1:
                # Recessed, tapering eye of a knot and the two grain lines curling around it.
                u, v = x+xx*.055, y+dy*.013
                knot = dark if shade == nut else nut
                mark(u,v,z,.058,.013,knot,.002)
                for sign in (-1,1):
                    outline = [(-.121,.011),(-.052,.009),(-.013,.014),(.024,.013),
                               (.055,.007),(.105,.006),(.047,.004),(.021,.010),
                               (-.015,.011),(-.055,.006)]
                    loft([[(u+dx,v+sign*dy0,h0) for dx,dy0 in outline]
                          for h0 in (z-.0017,z)],knot)


def drawer(x,y,z,width):
    # Raised field with a dark reveal; bail handle clears the existing front rail.
    block(x,y+.023,z,width,.055,.180,nut,.006)
    block(x,y-.007,z,width-.048,.012,.135,dark,corner=.004)
    block(x,y-.014,z,width-.069,.017,.117,oak,.004)
    for s in (-1,1):
        pin(x+s*(width/2-.067),y-.023,z,.011,brass)
        pin(x+s*.078,y-.023,z+.010,.026,iron)
        pin(x+s*.078,y-.032,z+.010,.013,brass)
    pipe([(x-.078,y-.034,z+.010), (x-.078,y-.045,z-.009),
          (x-.056,y-.049,z-.032), (x+.056,y-.049,z-.032),
          (x+.078,y-.045,z-.009), (x+.078,y-.034,z+.010)],
         .008,brass,8,normal=(0,1,0))
    for s in (-1,1):
        # Warm lozenge pegs on the drawer's end strips
        a = x+s*(width/2-.020)
        pipe([(a,y-.004,z),(a,y-.009,z)], .014, brass, 4)


def bowl(x,y,z,r):
    turn(x,y,[(z,.45*r),(z+.018,.49*r),(z+.034,.73*r),
              (z+.070,.95*r),(z+.088,r),(z+.096,.993*r),
              (z+.098,.88*r),(z+.076,.84*r),(z+.033,.42*r)],
         [clay,cream,cream,clay,cream,cream,cream,clay],14)


def counter():
    planks(5,.6,.9,.082,4,.097)
    # Full-width timber carcass and a recessed slatted lower shelf.
    block(0,0,.725,4.866,.39,.19,dark,corner=.012)
    block(0,.239,.423,4.88,.035,.496,shadow)
    for y in (-.143,.008,.159):
        block(0,y,.165,4.883,.148,.047,nut if y != .008 else oak,.004)
    block(0,-.233,.147,4.879,.074,.085,nut,.006)
    block(0,-.213,.618,4.884,.105,.048,dark,.004)
    block(0,-.213,.810,4.892,.127,.042,dark,.004)
    for i in range(6):
        x = (i-2.5)*.958
        for y in (-.219,.217):
            block(x,y,.426,.095,.095,.798,nut,.007)
            block(x,y,.034,.101,.102,.068,iron,.004)
        # Broad shouldered shoes and a single banded front capital.
        block(x,-.219,.101,.104,.110,.081,dark,corner=.007)
        block(x,-.219,.576,.102,.109,.045,iron,corner=.005)
        pin(x,-.274,.577,.012)
        pin(x,-.275,.147,.013)
        for s in (-1,1):
            if 0<=i+(s-1)/2<=4:
                beam((x+s*.022,-.214,.436),(x+s*.197,-.214,.620),
                     .052,.062,oak,.005)
        if i in (0,5):
            for z in (.15,.578):
                block(x,0,z,.070,.38,.074,nut,.005)
            beam((x,-.168,.186),(x,.176,.582),.065,.063,oak,.005,up=(1,0,0))
        if i<5:
            drawer(x+.479,-.241,.717,.851)
    for x,n in ((-2.11,3),(-1.756,2),(1.725,2),(2.08,3)):
        for k in range(n):
            bowl(x,-.033,.1884+k*.030,.134)


def serve():
    # Turned octagonal stem; a cruciform foot keeps the square exchange surface readable.
    planks(.5,.5,.80,.063,4,.052)
    for sign in (-1,1):
        for side in (-1,1):
            x,y=sign*.155,side*.155
            block(x,y,.026,.089,.089,.052,iron,.005)
            beam((x,y,.064),(0,0,.134),.076,.068,nut,.008,up=(0,0,1))
            beam((x,y,.730),(0,0,.612),.055,.055,oak,.005,up=(0,0,1))
    turn(0,0,[(.056,.100),(.076,.124),(.115,.124),(.125,.113),(.161,.109),
              (.188,.081),(.232,.074),(.280,.087),(.431,.064),(.473,.061),
              (.531,.09),(.568,.09),(.592,.079),(.639,.090),(.67,.111),
              (.685,.111),(.714,.141),(.743,.141)],
         [dark,nut,brass,iron,oak,nut,oak,nut,oak,nut,iron,brass,oak,nut,iron,nut,dark],
         8,pi/8)
    for s in (-1,1):
        block(0,s*.182,.708,.417,.048,.071,nut,.004)
        block(s*.182,0,.708,.048,.312,.071,nut,.004)
        for t in (-1,1):
            pin(.160*t,s*.206,.708,.012,brass,s)


def dining():
    planks(1,1,.79,.08,6,.071)
    block(0,0,.267,.803,.094,.101,dark,.006)
    for s in (-1,1):
        x = s*.298
        block(x,0,.093,.125,.790,.103,nut,.01,.024)
        block(x,0,.679,.144,.851,.078,nut,.008,.018)
        for t in (-1,1):
            y = t*.307
            block(x,y,.034,.131,.128,.068,iron,.005)
            beam((x,y*.70,.102),(x,y*.24,.682),.085,.097,oak,.007,up=(1,0,0))
            beam((x,y*.32,.389),(x,y*.98,.68),.064,.082,nut,.005,up=(1,0,0))
            pin(x,t*.425,.68,.019,brass,t)
        block(x,0,.267,.128,.411,.138,nut,.005)
        block(s*.376,0,.268,.053,.135,.151,iron,.005)
        pipe([(s*.398,0,.268),(s*.415,0,.268)],.032,brass,8,normal=(0,1,0))
        beam((x*.97,0,.303),(s*.031,0,.698),.053,.067,oak,.004)
        block(0,s*.348,.682,.493,.052,.070,dark,.005)
    block(0,0,.695,.58,.096,.063,nut,.01)


def basin():
    # Continuous folded stone rim turning inwards to a solid basin, with a generous tap deck.
    rings = [(0,0,.000,.574,.424,.060),
             (0,0,.013,.596,.446,.068),
             (0,0,.038,.600,.450,.070),
             (0,0,.047,.593,.444,.068),
             (0,0,.050,.580,.431,.064),
             (0,-.024,.050,.534,.343,.069),
             (0,-.024,.044,.521,.330,.066),
             (0,-.024,.018,.478,.290,.065),
             (0,-.024,.009,.430,.250,.056)]
    loft([rectrow(*row) for row in rings],
         [clay,clay,cream,cream,cream,cream,clay,cream])
    loft([rectrow(0,-.024,h,w,d,c) for h,w,d,c in
          [(.016,.462,.268,.066),(.030,.501,.310,.064)]],water)
    # Interrupted arcs catch the light without textures, transparency or a water shader.
    for cx,cy,r,start,sweep in [(-.165,.032,.034,.12,1.42),
                                (-.165,.032,.052,1.16,.90),
                                (-.165,.032,.072,.07,.63),
                                (.083,-.088,.040,1.1,.8)]:
        pts = [(cx+r*cos(pi*(start+i*sweep/10)),
                cy+.65*r*sin(pi*(start+i*sweep/10)),.0302) for i in range(11)]
        pipe(pts,[.0005]+[.00145]*9+[.0005],glint,5,normal=(0,0,1))
    mark(.113,.056,.03045,.125,.0048,glint,.004)
    mark(.151,.041,.03045,.093,.0031,glint,.004)
    x, y = -.210, .168
    turn(x,y,[(.045,.036),(.053,.036),(.058,.030),(.061,.026),(.067,.026),
              (.075,.021),(.136,.020),(.142,.024),(.173,.024),(.179,.020),
              (.195,.017),(.201,.020),(.207,.020),(.212,.012),(.225,.012),
              (.233,.015),(.239,.009)],
         [iron,pewter,brass,brass,pewter,brass,pewter,brass,pewter,
          brass,pewter,brass,pewter,brass,brass,brass],12)
    # Rounded end caps on a thumb lever.
    pipe([(x+i,y,.222) for i in (-.050,-.046,-.036,-.031,.031,.036,.046,.050)],
         [.006,.011,.011,.007,.007,.011,.011,.006],
         [brass,brass,pewter,brass,pewter,brass,brass],8,normal=(0,1,0))
    # Short projected neck curves down towards the bowl, entirely behind the label plane.
    def neck(u,h):
        return (x+.331*u,y-.944*u,h)
    pipe([neck(*p) for p in [(0,.157),(.042,.157),(.071,.173),(.100,.173),
                              (.123,.166),(.141,.147),(.143,.128)]],
         [.015,.014,.013,.013,.013,.013,.013],brass,10,normal=(.944,.331,0))
    nx,ny,_ = neck(.143,0)
    turn(nx,ny,[(.116,.012),(.118,.018),(.127,.018),(.134,.014)],
         [iron,pewter,brass],10)
    for s in (-1,1):
        stud(x+s*.045,y,.0529,.005,brass)
    # A shallow fluted soap rest is cut from the same stone as the rim.
    block(.162,.168,.053,.117,.055,.009,clay,.002,.012)
    for k in range(-2,3):
        block(.162+k*.019,.168,.058,.007,.042,.007,cream,.002)


def board():
    block(0,0,.012,.6,.4,.024,oak,.004,.027)
    # Narrow endgrain stripes, integral frame and spaced brass joinery pegs.
    block(0,0,.021,.594,.394,.011,dark,.002,.022)
    dy=.393/5
    for i in range(5):
        y=(i-2)*dy
        mat=(honey,maple,honey,maple,honey)[i]
        block(0,y,.026,.517,dy-.00085,.0069,mat,.0008)
        x = -.134 if i in (0,1,3) else .132
        mark(x,y+.010,.02985,.133+i*.009,.0036,oak if i%2==0 else honey,.003)
        mark(-x,y-.017,.02985,.115,.0032,oak if i%2==0 else honey,-.002)
    for side in (-1,1):
        x=side*.279
        block(x,0,.0235,.040,.396,.012,honey,.002,.017)
        for s in (-1,1):
            stud(x,s*.148,.03,.0075,brass)
    # A cluster of fine cuts, kept just below the work surface.
    for i in range(4):
        mark(.072+.014*i,.009-i*.002,.02983,.032,.0026,oak,-.061+.006*i)


def finish(name):
    data = bpy.data.meshes.new(name)
    data.from_pydata(verts, [], faces)
    for mat in dict.fromkeys(slots):
        data.materials.append(mat)
    for face, mat in zip(data.polygons,slots):
        face.material_index = data.materials.find(mat.name)
        face.use_smooth = False
    data.update()
    assert not data.validate(), name
    bm = bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges), name
    assert not any(f.calc_area() < 1e-11 for f in bm.faces), name
    # Deterministic triangles for n-gons; retain editable quad rings for the Blender source.
    bmesh.ops.triangulate(bm,faces=[f for f in bm.faces if len(f.verts)>4],
                          ngon_method='BEAUTY')
    bm.to_mesh(data)
    bm.free()
    data.update()
    ob = bpy.data.objects.new(name,data)
    scene.collection.objects.link(ob)
    models[name] = ob
    bpy.context.view_layer.update()
    check(ob, name, 'SOURCE')
    verts.clear()
    faces.clear()
    slots.clear()


def check(ob,name,tag):
    data = ob.data
    data.calc_loop_triangles()
    locs = [ob.matrix_world @ v.co for v in data.vertices]
    minima = [min(v[k] for v in locs) for k in range(3)]
    maxima = [max(v[k] for v in locs) for k in range(3)]
    dims = NAMES[name]
    print(tag,name,'bounds',tuple(round(x,6) for x in minima),tuple(round(x,6) for x in maxima),
          'v',len(data.vertices),'tris',len(data.loop_triangles),'slots',len(data.materials))
    assert ob.matrix_world.translation.length < .00001,name
    for k in range(3):
        assert abs(maxima[k]-minima[k]-dims[k]) < .00001,name
    assert abs(minima[2]) < .00001 and all(abs(minima[i]+maxima[i])<.00001 for i in (0,1)),name
    assert all(m and m.name.startswith('TS_') for m in data.materials),name


def export_all(folder):
    folder.mkdir(exist_ok=True, parents=True)
    for name, ob in models.items():
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        result = bpy.ops.export_scene.fbx(
            filepath=str(folder/(name+'.fbx')), use_selection=True, object_types={'MESH'},
            global_scale=1., apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
            axis_forward='-Z',axis_up='Y',bake_space_transform=True, use_mesh_modifiers=True,
            mesh_smooth_type='FACE',use_triangles=True,add_leaf_bones=False,bake_anim=False,
            path_mode='STRIP',use_custom_props=False)
        assert result == {'FINISHED'}, (name,result)


def verify_all(folder):
    for name, source in models.items():
        bpy.ops.object.select_all(action='DESELECT')
        result = bpy.ops.import_scene.fbx(filepath=str(folder/(name+'.fbx')),bake_space_transform=True)
        assert result == {'FINISHED'},name
        bpy.context.view_layer.update()
        imported = bpy.context.selected_objects
        assert len(imported)==1 and imported[0].type=='MESH',name
        obj = imported[0]
        check(obj,name,'REIMPORT')
        assert len(obj.data.loop_triangles)==len(source.data.loop_triangles),name
        assert len(obj.data.materials)==len(source.data.materials),name
        bpy.data.objects.remove(obj,do_unlink=True)
    bpy.data.orphans_purge(do_recursive=True)


def look_at(ob,target):
    ob.rotation_euler=(Vector(target)-ob.location).to_track_quat('-Z','Y').to_euler()


def arrange():
    placements = {'PrepCounter':(0,.80,0), 'Sink':(-1.7,.80,.9),
                  'CuttingBoard':(-.30,.80,.9), 'ServeTable':(-1.20,-.82,0),
                  'DiningTable':(.77,-.73,0)}
    for name,ob in models.items():
        ob.location=placements[name]
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=models['PrepCounter']
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type != 'VIEW_3D':
                continue
            space=area.spaces.active
            space.shading.type='SOLID'
            space.shading.color_type='MATERIAL'
            space.shading.show_cavity=True
            space.shading.cavity_type='WORLD'
            space.overlay.show_overlays=False
            rv = space.region_3d
            rv.view_location=(0,.18,.49)
            rv.view_distance=4.25
            rv.view_rotation=(Vector((0,.18,.49))-Vector((2.1,-7,4.5))).to_track_quat('-Z','Y')
    bpy.context.view_layer.update()


def preview():
    scene.render.engine='CYCLES'
    scene.cycles.device='CPU'
    scene.cycles.samples=12
    scene.cycles.max_bounces=4
    scene.cycles.use_denoising=True
    scene.render.resolution_x=1320
    scene.render.resolution_y=830
    scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Studio')
    scene.world.color=(.44,.47,.56)
    bpy.ops.mesh.primitive_plane_add(size=150, location=(0,0,-.0005))
    bpy.context.object.data.materials.append(material('BG','ADB6BE'))
    for loc, power, size, color in [((-3,-4,6),560,5,(1,.91,.81)),((3.2,1.5,5),440,4,(.94,.96,1)),((0,5,6),600,3.5,(1,.91,.8))]:
        bpy.ops.object.light_add(type='AREA',location=loc)
        lamp=bpy.context.object
        lamp.data.energy=power
        lamp.data.color=color
        lamp.data.shape='DISK'
        lamp.data.size=size
        look_at(lamp,(0,0,.5))
    bpy.ops.object.camera_add(location=(1.2,-8,5.8))
    cam=scene.camera=bpy.context.object
    cam.data.type='ORTHO'
    cam.data.ortho_scale=5.54
    look_at(cam,(0,.27,.49))
    scene.render.filepath=str(SOURCE/'TablesSink-preview.png')
    bpy.ops.render.render(write_still=True)


if __name__ == '__main__':
    import tempfile
    import shutil
    for key, build in zip(NAMES,(counter,serve,dining,basin,board)):
        build()
        finish(key)
    with tempfile.TemporaryDirectory(prefix='PodzTS_') as tmp:
        folder = Path(tmp)
        export_all(folder)
        verify_all(folder)
        arrange()
        bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'TablesSink.blend'),compress=True)
        EXPORT.mkdir(exist_ok=True,parents=True)
        for name in NAMES:
            shutil.copyfile(folder/(name+'.fbx'),EXPORT/(name+'.fbx'))
    if '--preview' in sys.argv:
        preview()
