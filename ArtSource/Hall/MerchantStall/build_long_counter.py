"""One continuous oak merchant counter, with a fixed open service flap.
Run in Blender 5.3:
   blender -b --factory-startup --python-exit-code 1 -P build_long_counter.py [-- --preview]
The Unity resource HallMerchantLongCounter has a floor-centre pivot. Front +Z.
Fixed counter: X +/-2.045, Y 0..1.00, Z +/-0.300. The gate rises over the
stair-side end (+X in Unity); no animation, scripts, lights or colliders.
Editable source separates the fixed top/case and constructed hinge/leaf.
"""
from math import cos, sin, radians, pi, tau
from pathlib import Path
from random import Random
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0,str(Path(__file__).resolve().parent))
sys.dont_write_bytecode = True
import build_stall as shared

from build_stall import (UM, WA, OA, HO, IR, BR, AU, LG, TE, CL, LI,
                         box, plate, loft, lathe, nail, gem, strip)

W = 2.045
XH, YH = 2.025, 1.007
ANGLE = radians(102.)
SIN,COS = sin(ANGLE),cos(ANGLE)
SPAN = .843
WARE_FRONT = .30
# Unity's left-handed importer mirrors X with this right-handed FBX axis setup.
# Work in the known room-facing coordinates, then apply the proper mirror in
# object space (including winding) before saving/exporting. Blender and studio
# viewer still see the same front elevation as a customer standing in the hall.
DRAWING_TO_BLENDER_X = -1


def wooden_plank(c, x0,x1,dlo,dhi,h0,h1, cut=.008):
    loop = [(x0+cut,dlo),(x1-cut,dlo),(x1,dlo+cut),(x1,dhi-cut),
            (x1-cut,dhi),(x0+cut,dhi),(x0,dhi-cut),(x0,dlo+cut)]
    loft("A | Uninterrupted oak worktop",c,
         [[(x + direction*(.008 if i==1 else 0),
            d + (.005 if d<0 else -.005)*(i==1), h)
           for x,d in loop for direction in (1 if x<0 else -1,)]
          for i,h in enumerate((h0,h1))])


def horizontal_grain(n,c,x,d,h,length,width):
    # Shallow inset carving along the front grain. No coplanar surfaces on the frame.
    grain = [(x-length*.50,h),(x-length*.19,h+width*.42),
             (x+length*.27,h+width*.50),(x+length*.49,h+width*.11),
             (x+length*.10,h-width*.06),(x-length*.18,h-width*.45)]
    plate(n,c,grain,d-.001,d+.0014)


def foot_and_case():
    n="A | One long oak carcase"
    box(n,UM,0,0,.470,4.03,.481,.862,.008)
    box(n,IR,0,0,.047,4.088,.55,.094,.006)
    box(n,WA,0,0,.100,4.09,.565,.061,.005)
    box(n,OA,0,0,.141,4.088,.574,.023,.004)
    box(n,WA,0,.19,.200,4.09,.149,.083,.007)
    box(n,HO,0,.239,.242,4.083,.053,.019,.003)
    box(n,WA,0,.233,.752,4.087,.063,.063,.006)
    box(n,HO,0,.252,.796,4.083,.054,.040,.005)
    box(n,UM,0,0,.894,4.09,.574,.073,.006)
    box(n,BR,0,0,.924,4.088,.58,.017,.004)
    n="A | Oak boarding and dovetailed framing"
    for ca,cb,y,c in [(-2.037,2.037,.323,OA),(-2.036,2.037,.433,HO),
                     (-2.036,2.037,.543,OA),(-2.037,2.037,.653,WA)]:
        box(n,c,(ca+cb)/2,.243,y,cb-ca,.030,.107,.006)
    for x in (-1.91,-1.139,-.308,.264,1.150,1.920):
        box(n,WA,x,.258,.476,.073,.028,.486,.006)
        box(n,HO,x,.275,.475,.044,.023,.477,.005)
        for y in (.267,.712):
            nail(n,x,.287,y,.009)
    rng=Random(92831)
    n="A | Grained panels and marquetry"
    for a,b in [(-1.865,-1.190),(-1.084,-.361),(-.263,.21),(.322,1.088),(1.210,1.862)]:
        x=(a+b)/2
        if not (.33<x<1.):
            # The guild crest takes the entire centre inlay; no rail cuts across it.
            for y in (.300,.687):
                box(n,WA,x,.266,y,b-a,.017,.017,.002)
                box(n,BR,x,.276,y,.91*(b-a),.009,.007,.0019)
        for j in range(6):
            horizontal_grain(n, WA if j%2 else HO, rng.uniform(a+.13,b-.13),
                             .259,.345+j*.059,rng.uniform(.15,.23),rng.uniform(.005,.012))
        if x>.33 and x<1.: continue
        for xx,t in [(x,.153),(x-.188,.053),(x+.188,.053)]:
            gem(n,WA,xx,.267,.485,t+.021,t*1.97)
            gem(n,HO,xx,.272,.485,t*.78,t*1.45)
            gem(n,BR,xx,.276,.485,t*.50,t)
    # The customer's end has a flush fitted face with dark corner plates. The east
    # end runs against masonry and has no moulding or impinging end cap.
    n="A | Stair-end timber and fasteners"
    box(n,WA,2.031,0,.501,.027,.506,.708,.004)
    box(n,OA,2.039,0,.515,.012,.396,.585,.003)
    for d in (-.183,.185):
        box(n,IR,1.946,d,.130,.161,.131,.076,.009)
        nail(n,1.968,d+.05,.124,.013)
    # Clerking side: functional clearance along the entire counter, with shallow
    # drawer details not extending beyond the worktop envelope.
    n="A | Clerk side, recessed drawers"
    for i,x in enumerate((-1.645,-.858,.004,.882,1.669)):
        trim = BR if i%2 else IR
        box(n,WA,x,-.243,.621,.644,.035,.212,.006)
        box(n,OA,x,-.259,.622,.586,.019,.166,.006)
        box(n,trim,x,-.272,.622,.160,.019,.037,.004)
        box(n,UM,x,-.284,.622,.108,.008,.020,.004)
        for xx in (x-.063,x+.063):
            lathe(n,BR,xx,-.282,.622,[(-.005,.009),(.004,.009)],6,face=True)
    box(n,HO,0,-.253,.199,4.016,.025,.042,.006)
    box(n,OA,0,-.242,.760,4.037,.044,.045,.005)


def top():
    n="A | Uninterrupted oak worktop"
    box(n,WA,0,0,.944,4.09,.600,.026,.006)
    for i,c in enumerate((OA,HO,OA,HO)):
        d=(i-1.5)*.1493
        wooden_plank(c,-W,W,max(-.30,d-.0742),min(.30,d+.0742),.947,1.00)
    # Long grain segments preserve the continuous silhouette across the entire
    # run. Top careens are actual inset wire-free geometry flush at y = 1 metre.
    r=Random(310233)
    for i in range(30):
        x=r.uniform(-1.88,1.79)
        d=((i%4)-1.5)*.1493+r.uniform(-.049,.049)
        half=r.uniform(.060,.140)
        h=r.uniform(.003,.008)
        outline=[(x-half,d-.13*h),(x-.29*half,d+h),(x+.75*half,d+.51*h),
                 (x+half,d+.31*h),(x+.12*half,d-.14*h)]
        loft(n,HO if i%3 else WA,[[(a,b,y) for a,b in outline] for y in (.998,1.00)])
    for x in (-1.978,-1.38,-.16,.63,1.54,1.945):
        for d in (-.212,.201):
            lathe(n,BR,x,d,.995,[(0,.010),(.005,.010)],7)


def crest():
    # Exactly one signed guild's ornament, centred on the talking merchant.
    previous=set(shared.parts)
    shared.scales()
    for name,(verts,faces,colors) in list(shared.parts.items()):
        if name in previous: continue
        tag = "A | Merchant crest " + name.split("|")[-1].strip()
        backing = [Vector((v.x + .680, -(.263 + .66*(-v.y-.243)),
                           .484 + .655*(v.z-.4475))) for v in verts]
        shared.parts[tag] = (backing,faces,colors)
        del shared.parts[name]


def to_open(a,d,t):
    return (XH + a*COS-t*SIN,d,YH+a*SIN+t*COS)


def flap_plate(n,c,outline,t1,t2):
    loft(n,c,[[to_open(a,d,t) for a,d in outline] for t in (t1,t2)])


def flap_board(n,c,a0,a1,d0,d1,t0,t1,cut=.007):
    outline=[(a0+cut,d0),(a1-cut,d0),(a1,d0+cut),(a1,d1-cut),
             (a1-cut,d1),(a0+cut,d1),(a0,d1-cut),(a0,d0+cut)]
    flap_plate(n,c,outline,t0,t1)


def sleeve(n,c,at,depth,length,profile):
    """Pinned cylinder along the width of the counter."""
    x,y=at
    rings=[[(x+r*cos(tau*i/10),depth+length*z,y+r*sin(tau*i/10))
             for i in range(10)] for z,r in profile]
    loft(n,c,rings)


def fixed_hinges():
    # Lower hinge wings screwed onto the counter top behind the hinge line.
    n="B | Visible captive hinge barrels"
    for d in (-.166,.166):
        plate(n,BR,[(1.918,1.001),(1.918,1.009),(2.016,1.013),
              (2.030,1.004),(2.026,.997),(1.924,.995)],d-.037,d+.037,.002)
        for a in (1.939,1.972):
            for e in (-.017,.017):
                lathe(n,IR,a,d+e,1.005,[(0,.008),(.007,.008)],6)
        sleeve(n,IR,(XH,YH),d,.122,[(-.514,.014),(-.485,.017),
               (.485,.017),(.514,.014)])
        for i in (-.039,.039):
            sleeve(n,BR,(XH,YH),d+i,.037,[(-.50,.022),(-.40,.025),
                       (.38,.025),(.50,.022)])
        sleeve(n,BR,(XH,YH),d,.028,[(-.5,.024),(.5,.024)])
    # An oak-and-iron open stop: a mechanical support visibly resting under the
    # flap, no collision or input mounted independently of the model.
    d=-.222
    box(n,WA,1.864,d,1.014,.142,.071,.039,.005)
    nail(n,1.817,d+.038,1.019,.013)
    a1,d1,y1 = to_open(.284,d,.029)
    plate(n,IR,[(1.798,1.03),(1.830,1.03),(a1+.017,y1+.019),
                (a1-.004,y1+.032)],d-.016,d+.016,.003)
    lathe(n,BR,a1-.001,d+.020,y1+.007,[(-.001,.015),(.005,.016)],8,face=True)


def raised_flap():
    n="B | Raised working surface"
    # One real flip leaf, the seam reads where paired straps connect it to the
    # fixed top, not as an upright wall panel placed in the aisle.
    flap_board(n,WA,.015,SPAN-.009,-.279,.279,-.027,.024)
    for i,c in enumerate((OA,HO,OA,HO)):
        d=(i-1.5)*.139
        flap_board(n,c,.025,SPAN-.014,d-.0685,d+.0685,.018,.031)
    flap_board(n,HO,SPAN-.032,SPAN,-.292,.292,-.028,.036)
    flap_board(n,WA,.032,SPAN-.018,-.295,-.266,-.028,.029)
    flap_board(n,WA,.032,SPAN-.018,.266,.295,-.028,.029)
    for j in range(3):
        z=(j-1)*.173
        flap_board(n,OA,.103,.727,z-.047,z+.047,-.038,-.024)
    n="B | Bronze straps and lifted flap latch"
    for d in (-.166,.166):
        # Boot starts inside the cylindrical pivot; faceted strap terminates in a diamond.
        outline=[(-.004,d-.025),(.201,d-.025),(.257,d),(.201,d+.025),(-.004,d+.025)]
        flap_plate(n,BR,outline,-.039,-.027)
        for a in (.052,.132,.201):
            cap = [(a+.010*cos(k*tau/7),d+.010*sin(k*tau/7)) for k in range(7)]
            flap_plate(n,IR,cap,-.045,-.038)
    flap_board(n,IR,SPAN-.165,SPAN-.032,-.107,.107,-.046,-.026,.009)
    flap_board(n,BR,SPAN-.149,SPAN-.043,-.077,.077,-.053,-.045)
    flap_board(n,UM,SPAN-.107,SPAN-.084,-.052,.052,-.061,-.052)
    for d in (-.084,.084):
        for a in (SPAN-.143,SPAN-.067):
            cap = [(a+.008*cos(k*tau/6),d+.008*sin(k*tau/6)) for k in range(6)]
            flap_plate(n,BR,cap,-.054,-.044)


def consolidate(name, groups):
    points, faces, swatches = [],[],[]
    for part,(verts,polys,colors) in shared.parts.items():
        if not part.startswith(groups): continue
        faces.extend(tuple(len(points)+i for i in f) for f in polys)
        points.extend(verts)
        swatches.extend(colors)
    return shared.mesh(name,(points,faces,swatches))


def bbox(obj):
    p=[obj.matrix_world @ v.co for v in obj.data.vertices]
    return [Vector([f(v[i] for v in p) for i in range(3)]) for f in (min,max)]


def setup_view():
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                s=area.spaces.active
                s.shading.color_type='MATERIAL'
                s.overlay.show_floor=False
                s.region_3d.view_distance=5.7
                s.region_3d.view_location=(0,0,.77)
                s.region_3d.view_rotation = Vector((1,5,-1.6)).to_track_quat('-Z','Y')


def build():
    shared.reset()
    foot_and_case()
    top()
    crest()
    fixed_hinges()
    raised_flap()
    if DRAWING_TO_BLENDER_X != 1:
        for pts,faces,_ in shared.parts.values():
            for p in pts: p.x *= DRAWING_TO_BLENDER_X
            faces[:]=[f[::-1] for f in faces]
    for name,part in shared.parts.items():
        shared.mesh(name,part)
    setup_view()
    bpy.ops.wm.save_as_mainfile(filepath=str(shared.SRC/'HallMerchantLongCounter.blend'),
                               check_existing=False,compress=True)
    solid=consolidate('MerchantCounterCarcase','A')
    raised=consolidate('ServiceFlapRaised','B')
    pivot=Vector((DRAWING_TO_BLENDER_X*XH,0,YH))
    raised.data.transform(Matrix.Translation(-pivot))
    raised.location=pivot
    bpy.ops.object.select_all(action='DESELECT')
    for ob in (solid,raised): ob.select_set(True)
    bpy.context.view_layer.objects.active=solid
    bpy.ops.export_scene.fbx(filepath=str(shared.ART/'HallMerchantLongCounter.fbx'),
                             check_existing=False,use_selection=True,object_types={'MESH'},
                             global_scale=1.,apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
                             use_space_transform=True,bake_space_transform=True,
                             use_triangles=True,add_leaf_bones=False,bake_anim=False)


def check():
    shared.reset()
    bpy.ops.import_scene.fbx(filepath=str(shared.ART/'HallMerchantLongCounter.fbx'),
                             use_anim=False,use_image_search=False)
    bpy.context.view_layer.update()
    art=dict((o.name,o) for o in bpy.context.selected_objects)
    assert set(art)=={'MerchantCounterCarcase','ServiceFlapRaised'},list(art)
    body, flap = art['MerchantCounterCarcase'], art['ServiceFlapRaised']
    lo,hi = bbox(body)
    assert (lo-Vector((-W,-.3,0))).length < .00002, lo
    assert (hi-Vector((+W,+.3,1))).length < .00002, hi
    lo,hi = bbox(flap)
    assert lo.z > .955 and hi.z < 1.86, (lo,hi)
    assert max(abs(lo.y),abs(hi.y)) <= .302, (lo,hi)
    x0,x1=sorted((DRAWING_TO_BLENDER_X*lo.x,DRAWING_TO_BLENDER_X*hi.x))
    assert x0>1.775 and x1<W+.035,(x0,x1,lo,hi)
    assert abs(flap.matrix_world.translation.x-DRAWING_TO_BLENDER_X*XH)<.00002
    for o in art.values():
        assert o.type=='MESH',o
        assert all(len(p.vertices)==3 and p.area>1e-11 for p in o.data.polygons)
        print(o.name, len(o.data.polygons),'tris, Blender bounds: ',bbox(o),flush=True)
    print('Raised flap including barrels (authored Unity coordinates): X %.5f..%.5f, Y %.5f..%.5f, Z %.5f..%.5f'
          %(x0,x1,lo.z,hi.z,-hi.y,-lo.y),flush=True)
    return body,flap


def preview():
    s=bpy.context.scene
    s.render.engine='CYCLES'
    s.cycles.device='CPU'
    s.cycles.samples=9
    s.cycles.max_bounces=3
    s.cycles.use_denoising=True
    s.render.resolution_x=1536
    s.render.resolution_y=850
    s.render.resolution_percentage=100
    s.render.filepath=str(shared.SRC/'MerchantLongCounter.png')
    s.world=bpy.data.worlds.new('Studio sky')
    s.world.color=(.28,.36,.46)
    bpy.ops.mesh.primitive_plane_add(size=80, location=(0,0,-.0004))
    studio=bpy.data.materials.new('Backdrop')
    studio.diffuse_color=(.058,.061,.072,1)
    bpy.context.object.data.materials.append(studio)
    look=Vector((-.03,0,.846))
    bpy.ops.object.camera_add(location=(-3.14,-7.74,3.82))
    cam=s.camera=bpy.context.object
    cam.data.type='ORTHO'
    cam.data.ortho_scale=5.06
    cam.rotation_euler=(look-cam.location).to_track_quat('-Z','Y').to_euler()
    for pos,power,size,color in [((-3,-3,4),395,3.3,(1,.82,.66)),
                                 ((3.4,-1.3,3.7),240,2.8,(.75,.88,1)),
                                 ((.4,2.7,4),240,3.7,(1.,.81,.62))]:
        bpy.ops.object.light_add(type='AREA',location=pos)
        key=bpy.context.object
        key.data.energy, key.data.color, key.data.size=power,color,size
        key.rotation_euler=(look-key.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.render.render(write_still=True)


if __name__=='__main__':
    build()
    check()
    if '--preview' in sys.argv: preview()
