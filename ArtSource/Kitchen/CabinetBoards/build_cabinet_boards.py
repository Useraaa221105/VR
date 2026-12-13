"""Walnut kitchen set, in metres. Run in a fresh background Blender:
blender -b --factory-startup --python-exit-code 1 --python build_cabinet_boards.py
With -- --preview <folder> write diagnostic renders there; never to Assets.
Optionally add --only PantryCabinet (or any of the three board names).
"""
from pathlib import Path
import math
import os
import sys
import tempfile
import shutil

import bpy
import bmesh
from mathutils import Vector
from math import cos, sin, pi

SOURCE = Path(__file__).resolve().parent
ROOT = SOURCE.parents[2]
OUT = ROOT / "Assets/Game/Tavern/Art/Kitchen/CabinetBoards/Resources/PodzKitchenArt"
assert (ROOT / "ProjectSettings/ProjectVersion.txt").exists()
OUT.mkdir(exist_ok=True, parents=True)
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
preview = Path(args[args.index('--preview') + 1]) if '--preview' in args else None
if preview:
    preview.mkdir(exist_ok=True, parents=True)

# The Unity export is a single mesh per prop, the Blend sources retain all joinery.
# Each part uses an explicit color for both Workbench and Principled BSDF.
palette = {
    'Umber': ('45281D', 0.0, .80),
    'Walnut': ('78432B', 0.0, .72),
    'Honey': ('AE693A', 0.0, .61),
    'ForgedIron': ('34313B', .59, .53),
    'Brass': ('DDA447', .55, .38),
    'Chalk': ('253E3A', 0.0, .94),
    'FrostSlate': ('486874', .04, .68),
    'FrostShadow': ('304652', .04, .71),
    'Cork': ('A76940', 0.0, .93),
}
U,W,H,I,B,C,F,S,K = palette
def linear(c):
    x = int(c, 16) / 255.0
    return x / 12.92 if x <= .04045 else ((x+.055)/1.055)**2.4

def begin(name):
    global scene, current, parts, mats, asset
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    scene = bpy.context.scene
    scene.name = name
    asset = name
    parts = []
    mats = {}
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    scene.unit_settings.length_unit = 'METERS'
    group('Body')

def group(label):
    global current
    current = bpy.data.collections.new(label)
    scene.collection.children.link(current)

def material(key):
    if key not in mats:
        h, metal, rough = palette[key]
        color = tuple(linear(h[i:i+2]) for i in (0,2,4)) + (1.0,)
        m = bpy.data.materials.new("Larder_" + key)
        m.diffuse_color, m.metallic, m.roughness = color, metal, rough
        inputs = m.node_tree.nodes.get('Principled BSDF').inputs
        inputs["Base Color"].default_value = color
        inputs["Metallic"].default_value = metal
        inputs["Roughness"].default_value = rough
        mats[key] = m
    return mats[key]

def part(label, key, vertices, faces, bevel=0):
    # Independent closed solids; bevel only the prominent pieces. Local origins
    # stay at the centre of each part, so the source is pleasant to adjust.
    bm = bmesh.new()
    verts = [bm.verts.new(v) for v in vertices]
    for f in faces:
        bm.faces.new([verts[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1,
                         profile=.5, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges), label
    assert bm.calc_volume(signed=True) > 0, label
    centre = Vector((0,0,0))
    for v in bm.verts:
        centre += v.co
    centre /= len(bm.verts)
    bmesh.ops.translate(bm, vec=-centre, verts=list(bm.verts))
    mesh = bpy.data.meshes.new(label)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(label, mesh)
    obj.location = centre
    mesh.materials.append(material(key))
    current.objects.link(obj)
    parts.append((obj,key))
    return obj

def slab(label, key, outline, a, b, axis='Y', bevel=0):
    # Extrude an outline, preserving the cross-section on either end.
    n = len(outline)
    def point(u,v,w):
        if axis == 'Y':
            return (u,w,v)
        if axis == 'X':
            return (w,u,v)
        return (u,v,w)
    vertices = [point(u,v,w) for w in (a,b) for u,v in outline]
    faces = [tuple(range(n)), tuple(range(n,2*n))]
    faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return part(label, key, vertices, faces, bevel)

def box(label, key, x,y,z, w,d,h, bevel=0):
    return slab(label,key,[(x-w/2,z-h/2),(x+w/2,z-h/2),
                            (x+w/2,z+h/2),(x-w/2,z+h/2)],
                y-d/2, y+d/2, bevel=bevel)
def octo(label, key, z0,z1, w,d, chamfer, bevel=0):
    x,y,c=w/2,d/2,chamfer
    p=[(-x+c,-y),(x-c,-y),(x,-y+c),(x,y-c),(x-c,y),(-x+c,y),(-x,y-c),(-x,-y+c)]
    return slab(label,key,p,z0,z1,'Z',bevel)

def coin(label, key, u,v, start,end, radius,axis='Y',n=8,tip=1):
    verts=[]
    for w,r in ((start,radius),(end,radius*tip)):
        for i in range(n):
            t=(2*i+1)*pi/n
            a,b=u+r*cos(t),v+r*sin(t)
            verts.append((a,w,b) if axis=='Y' else (w,a,b))
    faces = [list(range(n)),list(range(n,2*n))]
    faces += [(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    return part(label,key,verts,faces)

def diamond(label,key,u,v,w,h,a,b,axis='Y'):
    slab(label,key,[(u-w/2,v),(u,v+h/2),(u+w/2,v),(u,v-h/2)],a,b,axis)

def sprig(x,z,sign,end=-.036):
    """Stylized wheat branch inlay. The stalk and each grain are separate solids."""
    for row in [-1,1]:
        for i in range(4):
            u=x+sign*(.008+i*.027)
            points=[(u,z+row*.002),(u+sign*.015,z+row*.003),
                    (u+sign*.032,z+row*(.0135-i*.001)),
                    (u+sign*.014,z+row*(.011-i*.001))]
            slab('Barley inlay',B,points,end+.002,end)
    diamond('Barley tip',B,x+sign*.128,z,.038,.009,end+.002,end)

def badge(x,z,kind):
    # Relief icons rather than baked lettering; all gameplay text remains live.
    y=-.0349
    if kind=='Recipe':
        for s in [-1,1]:
            slab('Book cover',B,[(x,z-.012),(x+s*.019,z-.008),
                 (x+s*.019,z+.011),(x+s*.010,z+.012),(x,z+.008)],y,y-.001)
            slab('Book page',I,[(x+s*.001,z-.010),(x+s*.001,z+.008),
                 (x+s*.002,z+.009),(x+s*.002,z-.009)],y-.001,y-.002)
    elif kind=='Day':
        coin('Sun disc',B,x,z,y,y-.002,.010,n=12)
        for i in range(8):
            v=2*pi*i/8
            pts=[(x+r*cos(v+t),z+r*sin(v+t)) for t,r in
                 [(-.185,.012),(0,.021),(.185,.012)]]
            slab('Sun ray',B,pts,y,y-.002)
    else:
        coin('Bell pull',B,x,z+.010,y,y-.001,.004)
        slab('Cloche',B,[(x+u,z+v) for u,v in [(-.018,-.006),(-.013,.004),
            (-.007,.008),(.007,.008),(.013,.004),(.018,-.006)]],y,y-.002)
        box('Tray',B,x,y-.001,z-.010,.040,.002,.003)

def board(kind,w,h,face):
    begin(kind+'NoticeBoard')
    # Nominal old face (Y=0), plus a 56 mm frame beyond each edge. Back side
    # +40 mm, deepest studs -40 mm. Unity labels can sit 10 mm in front.
    r=.056
    x=w/2
    t=h+2*r
    box('Writing surface',face,0,.019,t/2,w+.008,.038,h+.008,.002)
    for side in [-1,1]:
        box('Stile',W,side*(x+.028),.007,t/2,r,.066,t,.004)
        box('Outer arris',U,side*(x+.0515),-.021,t/2,.009,.018,t-.004,.002)
        box('Inner bead',H,side*(x+.006),-.022,t/2,.011,.012,t-.112,.002)
        for i in range(3):
            z=(.24,.49,.82)[i]*t
            a=side*(x+(.022,.032,.024)[i])
            b=.044+i*.013
            slab('Raised grain',H if i==1 else U,
                [(a-.002,z-b),(a+.001,z-.015),(a+.003,z+b),
                 (a+.001,z+.014),(a-.002,z-.005)],-.0255,-.0268)
    for side in [-1,1]:
        z=.028 if side==-1 else t-.028
        box('Rail',W,0,.007,z,w,.066,r,.004)
        box('Cove',U,0,-.021,z+side*.0235,w,.018,.009,.002)
        box('Bead',H,0,-.022,z-side*.022,w,.012,.011,.002)
        for sign in [-1,1]:
            for i in range(3 if w<4 else 5):
                a=sign*(.35+(x-.51)*(i+.16)/(3 if w<4 else 5))
                s=.078+i*.012
                v=z+.007*(-1)**i
                slab('Raised grain',H if i%3==0 else U,[(a-s,v),(a-s*.5,v+.0018),
                     (a+s*.7,v-.001),(a+s,v-.002),(a,v-.002)],-.0254,-.0268)
    group('Hand forged corner straps')
    for sx in [-1,1]:
        for sz in [-1,1]:
            def p(u,v):
                return (sx*(x+r-u), t-v if sz>0 else v)
            outline=[p(u,v) for u,v in [(.003,.003),(.106,.003),(.150,.028),
              (.107,.049),(.050,.049),(.049,.107),(.028,.150),(.003,.106)]]
            slab('Foliate angle strap',I,outline,-.024,-.033,bevel=.0018)
            for u,v in [(.028,.028),(.099,.026),(.026,.099)]:
                a,b = p(u,v)
                coin('Peened stud',B,a,b,-.032,-.040,.008,tip=.66)
            for u,v in [(.122,.028),(.028,.122)]:
                a,b=p(u,v)
                diamond('Spear point',B,a,b,.021 if u>v else .009,
                        .009 if u>v else .021,-.032,-.035)
    group('Guild stamp')
    for sz in [-1,1]:
        z=t-.028 if sz>0 else .028
        a=.202 if sz>0 else .105
        shape=[(-a,z),(-a+.028,z-.017),(-.036,z-.017),(-.026,z-.026),
               (.026,z-.026),(.036,z-.017),(a-.028,z-.017),(a,z),
               (a-.028,z+.017),(.036,z+.017),(.026,z+.026),(-.026,z+.026),
               (-.036,z+.017),(-a+.028,z+.017)]
        slab('Cartouche',I,shape,-.024,-.035,bevel=.0015)
        for sign in [-1,1]:
            coin('Cartouche rivet',B,sign*(a-.026),z,-.034,-.039,.005,tip=.68)
            if sz>0:
                sprig(sign*.024,z,sign,-.037)
            else:
                diamond('Boss wing',B,sign*.044,z,.036,.011,-.034,-.038)
        if sz>0:
            badge(0,z,kind)
        else:
            diamond('Centre boss',B,0,z,.036,.032,-.034,-.039)
    finish((w+.112,.08,t),face)

def cabinet():
    begin('PantryCabinet')
    # The original 1.5 m × 2.05 m cabinet has a clear opening. Leave the
    # hinge line Y=-.285, three shelves, doors, label and UI to the game.
    box('Carcass back',S,0,.276,1.064,1.5,.046,1.898,.005)
    for j in range(8):
        x=(j-3.5)*.18
        box('Cold enamel lining',F,x,.250,1.063,.18,.012,1.896,.003)
    for j in [-1,1]:
        box('Corner lining',S,j*.705,.235,1.06,.028,.022,1.884,.005)
    for side in [-1,1]:
        group(('Left' if side<0 else 'Right')+' — stile and floating panels')
        x=side*.750
        box('Side panel',U,x,0,1.061,.060,.510,1.906,.007)
        for y in [-.223,.223]:
            box('Door post',W,x,y,1.064,.075,.080,1.904,.006)
            box('Moulding',H,side*.787,y,1.064,.010,.018,1.882,.003)
        # Inset figured panels. The inlay on the visible side repeats the
        # pointed star on the pediment. No part projects into the door arc.
        for y in [-.168,.168]:
            box('Inset moulding',H,side*.782,y,1.064,.016,.016,1.886,.004)
        for z in [.162,1.057,1.957]:
            box('Rail',W,side*.777,0,z,.039,.376,.087,.007)
        for z in [.61,1.508]:
            for j in [-1,0,1]:
                box('Recessed slat',W,side*.777,j*.102,z,.014,.102,.79,.004)
            a,b=side*.783,side*.790
            diamond('Panel relief',U,0,z,.265,.54,a,b,'X')
            diamond('Panel bevel',H,0,z,.222,.47,b,side*.793,'X')
            diamond('Panel field',W,0,z,.196,.434,side*.793,side*.797,'X')
            diamond('Star point',I,0,z,.067,.277,side*.797,side*.799,'X')
            diamond('Star cross',I,0,z,.156,.105,side*.798,side*.801,'X')
            coin('Rosette',B,0,z,side*.799,side*.807,.036,'X',8,.78)
            for sign in [-1,1]:
                coin('Brass nail',B,0,z+.174*sign,side*.795,side*.802,.010,'X',8,.60)
        for z in [.24,1.056,1.878]:
            for s in [-1,1]:
                poly=[(s*y,z+dz) for y,dz in [(.251,-.032),(.195,-.032),(.119,-.009),
                  (.096,0),(.119,.009),(.195,.032),(.251,.032)]]
                slab('Side hinge band',I,poly,side*.785,side*.801,'X',.003)
                for y in [.213,.153]:
                    coin('Brass bolt',B,s*y,z,side*.801,side*.809,.012,'X',8,.72)
        box('Front fillet',H,side*.737,-.262,1.057,.016,.008,1.868,.002)
        box('Shadow rebate',U,side*.774,-.262,1.057,.018,.008,1.868,.002)
        for z in [.243,1.057,1.868]:
            box('Post shoe',I,side*.755,-.262,z,.061,.010,.068,.004)
            coin('Hinge pin',B,side*.756,z,-.266,-.269,.012,tip=.76)
        for z in [.29,.87,1.39]:
            # Existing shelf width is 1.40 m; bridge the remaining 20 mm.
            box('Shelf support',U,side*.710,-.004,z-.017,.032,.434,.040,.005)
            box('Shelf peg',H,side*.692,.013,z-.035,.018,.315,.02,.004)
    group('Plinth')
    octo('Foot',U,0,.050,1.642,.638,.034,.008)
    octo('Plinth band',H,.046,.060,1.611,.610,.028,.003)
    octo('Plinth',W,.06,.112,1.592,.597,.025,.006)
    octo('Bottom rebate',U,.107,.115,1.562,.559,.018,.002)
    for s in [-1,1]:
        box('Boot strap',I,s*.718,-.296,.079,.087,.014,.050,.004)
        coin('Boot stud',B,s*.718,.079,-.302,-.310,.014,tip=.68)
    group('Crown mouldings')
    octo('Double rebate',U,2.003,2.028,1.596,.566,.024,.004)
    octo('Frieze',W,2.026,2.077,1.611,.589,.026,.006)
    octo('Inlaid cornice',H,2.076,2.088,1.624,.614,.031,.003)
    octo('Cap',U,2.087,2.116,1.642,.638,.034,.006)
    for x in [-.735,-.50,-.25,0,.25,.50,.735]:
        diamond('Crown inlay',B,x,2.052,.055,.027,-.293,-.297)
    group('Frost crest — the label is supplied in Unity')
    def arch(label,key,w,z0,z1,y0,y1):
        edge=[(-w,z0),(-w,z0+.053),(-w*.94,z0+.071),(-w*.82,z0+.079),
              (-w*.75,z1-.052),(-w*.68,z1-.040),(-w*.22,z1-.036),(0,z1)]
        slab(label,key,edge+[(-a,b) for a,b in edge[-2::-1]],y0,y1,bevel=.004)
    arch('Crown blank',W,.609,2.106,2.35604,-.064,-.154)
    arch('Stepped cornice',H,.590,2.110,2.345,-.149,-.170)
    arch('Ceramic sign blank',S,.563,2.113,2.331,-.166,-.181)
    for s in [-1,1]:
        x=.468*s
        diamond('Sign lozenge',I,x,2.200,.088,.134,-.178,-.190)
        diamond('Gilded snow star',B,x,2.200,.024,.103,-.189,-.193)
        diamond('Gilded snow cross',B,x,2.200,.072,.033,-.191,-.195)
        coin('Frost enamel',F,x,2.200,-.195,-.201,.014,tip=.79)
        box('Sign foot',W,s*.572,-.112,2.135,.070,.132,.055,.006)
    finish((1.642,.638,2.355), F)

def combine():
    # Merge just the export geometry. Mesh pivots are always at (0,0,0).
    data=bpy.data.meshes.new(asset+'Mesh')
    vertices,faces,face_ids=[],[],[]
    tags=list(mats)
    for obj,key in parts:
        offset=len(vertices)
        vertices.extend(tuple(v.co+obj.location) for v in obj.data.vertices)
        faces.extend(tuple(offset+i for i in p.vertices) for p in obj.data.polygons)
        face_ids.extend([tags.index(key)]*len(obj.data.polygons))
    data.from_pydata(vertices,[],faces)
    for tag in tags:
        data.materials.append(mats[tag])
    for face,idx in zip(data.polygons,face_ids):
        face.material_index=idx
    data.update()
    bm=bmesh.new()
    bm.from_mesh(data)
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    assert all(e.is_manifold for e in bm.edges), asset
    assert min(p.calc_area() for p in bm.faces)>1e-10, asset
    bm.to_mesh(data)
    bm.free()
    obj=bpy.data.objects.new(asset,data)
    scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active=obj
    obj.select_set(True)
    bpy.context.view_layer.update()
    return obj

def settings(dims):
    scene.world = bpy.data.worlds.new('Studio')
    scene.world.color=(.145,.155,.18)
    look=Vector((0,0,dims[2]/2))
    d=Vector((2.25,-5.1,1.0) if asset=='PantryCabinet' else (.65,-6,.58))
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                space=area.spaces.active
                space.overlay.show_floor=False
                space.overlay.show_axis_x=False
                space.overlay.show_axis_y=False
                space.shading.color_type='MATERIAL'
                space.shading.show_cavity=True
                space.shading.cavity_type='BOTH'
                space.shading.show_specular_highlight=True
                space.region_3d.view_location=look
                space.region_3d.view_distance=max(dims)*1.32
                space.region_3d.view_rotation=(-d).to_track_quat('-Z','Y')
                space.region_3d.view_perspective='ORTHO'

def diagnostic(dims):
    cam=bpy.data.cameras.new('QA')
    ob=bpy.data.objects.new('QA',cam)
    scene.collection.objects.link(ob)
    scene.camera=ob
    look=Vector((0,0,dims[2]/2))
    d=Vector((-3.4,-6.4,1.65) if asset=='PantryCabinet' else (1.05,-7,1.15))
    ob.location=look+d
    ob.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
    cam.type='ORTHO'
    landscape=dims[0]>dims[2]
    cam.ortho_scale=max(dims)*(1.19 if landscape else 1.21)
    scene.render.resolution_x=1200 if landscape else 810
    scene.render.resolution_y=int(1200*dims[2]/dims[0]*1.15) if landscape else 960
    scene.render.resolution_percentage=100
    scene.render.engine='CYCLES'
    scene.cycles.samples=4
    scene.cycles.max_bounces=2
    scene.cycles.use_denoising=True
    scene.render.threads_mode='FIXED'
    scene.render.threads=4
    for position,power,size in [((-3,-4,4.8),470,3),((3,-2,3.2),220,2.8),((1,2,4),300,3)]:
        light=bpy.data.lights.new('QA','AREA')
        lamp=bpy.data.objects.new('QA',light)
        scene.collection.objects.link(lamp)
        lamp.location=position
        lamp.rotation_euler=(look-lamp.location).to_track_quat('-Z','Y').to_euler()
        light.energy=power
        light.size=size
    scene.render.filepath=str(preview/(asset+'.png'))
    bpy.ops.render.render(write_still=True)

def verify(filepath,dims,face):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.wm.fbx_import(filepath=str(filepath),use_anim=False)
    bpy.context.view_layer.update()
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert len(meshes)==1
    obj=meshes[0]
    xyz=[obj.matrix_world @ v.co for v in obj.data.vertices]
    lo=[min(v[i] for v in xyz) for i in range(3)]
    hi=[max(v[i] for v in xyz) for i in range(3)]
    assert max(abs(hi[i]-lo[i]-dims[i]) for i in range(3))<.0001,(asset,lo,hi,dims)
    assert abs(lo[2])<.0001 and abs(lo[0]+hi[0])<.0001 and abs(lo[1]+hi[1])<.0001
    assert obj.matrix_world.translation.length<.0001
    assert all(len(p.vertices)==3 for p in obj.data.polygons)
    slots=[m.name for m in obj.data.materials]
    assert len(slots)==len(mats),slots
    refs=[v.y for p in obj.data.polygons if slots[p.material_index]=='Larder_'+face
          for v in (xyz[i] for i in p.vertices)]
    if asset=='PantryCabinet':
        assert max(refs)>.248
    else:
        assert abs(min(refs))<1e-5
    print('VERIFIED',asset,len(parts),'parts',len(obj.data.polygons),'triangles',
          [round(c,5) for c in lo],[round(c,5) for c in hi],slots,flush=True)
    if preview:
        # read_factory_settings changes the active scene, not the saved source
        globals()['scene']=bpy.context.scene
        settings(dims)
        diagnostic(dims)

def finish(dims,face):
    settings(dims)
    bpy.context.view_layer.update()
    with tempfile.TemporaryDirectory(prefix='larder-') as tmp:
        blend=Path(tmp)/(asset+'.blend')
        fbx=Path(tmp)/(asset+'.fbx')
        bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True,copy=True)
        obj=combine()
        bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},
            axis_forward='-Z',axis_up='Y',global_scale=1.0,apply_unit_scale=True,
            apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,
            bake_anim=False,add_leaf_bones=False,mesh_smooth_type='OFF',use_custom_props=False)
        verify(fbx,dims,face)
        shutil.copyfile(blend,SOURCE/blend.name)
        shutil.copyfile(fbx,OUT/fbx.name)

if __name__ == '__main__':
    jobs = {
        'PantryCabinet': cabinet,
        'RecipeNoticeBoard': lambda: board('Recipe',4.6,1.30,C),
        'TicketNoticeBoard': lambda: board('Ticket',2.75,1.12,K),
        'DayNoticeBoard': lambda: board('Day',2.10,1.30,C),
    }
    if '--only' in args:
        jobs[args[args.index('--only') + 1]]()
    else:
        for make in jobs.values():
            make()
