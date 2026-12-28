"""Countertop utensil keeper, authored in metres. Build with Blender 5.3 in background.
    blender -b --factory-startup --python-exit-code 1 -P build_tool_rack.py
Keeps individual joinery pieces and grip guides editable in KitchenToolRack.blend.
Exports exactly one static renderer, no colliders, cameras or gameplay markers.
Unity origin on the countertop: (0.95, 0.90, 2.74), identity rotation, scale 1.
The drawing convention below is (across x, up h, towards the player d);
Blender (-x,d,h) -> Unity X across, depth -d, Y up (left-handed import).
"""
import math, re, sys
from pathlib import Path
import bpy, bmesh
from mathutils import Vector as V
from math import sin, cos, pi

if not bpy.app.background:
    raise RuntimeError("Use a new background process, not an artist's open scene")
HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / 'Assets/Game/Tavern/Art/Kitchen/Utensils/Resources/PodzKitchenArt'
assert (ROOT / 'ProjectSettings/ProjectVersion.txt').is_file() and OUT.is_dir()
FBX = OUT / 'KitchenToolRack.fbx'
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.unit_settings.system = 'METRIC'
sc.unit_settings.scale_length = 1
bpy.context.preferences.filepaths.save_version = 0
palette = {}
# Same swatches as the four authored kitchen tools. KitchenArt uses the RGB suffix.
for name,hx,metal,rough in [('Chestnut','8B4324',0,.70), ('Sap','C4783D',0,.65),
                           ('Iron','39404D',.38,.50), ('Brass','DB9C46',.56,.36)]:
    m = bpy.data.materials.new('Kitchen_'+name+'_'+hx)
    rgb = [int(hx[i:i+2],16)/255 for i in (0,2,4)]
    rgb = tuple(v/12.92 if v <= .04045 else ((v+.055)/1.055)**2.4 for v in rgb)+(1,)
    m.diffuse_color=rgb; m.metallic=metal; m.roughness=rough
    if not m.node_tree: m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF').inputs
    p['Base Color'].default_value=rgb; p['Metallic'].default_value=metal; p['Roughness'].default_value=rough
    palette[name]=m
parts=[]
def point(xhd):
    x,h,d=xhd
    return V((-x,d,h))
def mesh(name, v, f, mat, bevel=0):
    me=bpy.data.meshes.new(name); me.from_pydata([point(q) for q in v],[],f); me.update()
    assert not me.validate(verbose=True), name
    bm=bmesh.new();bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),name
    assert bm.calc_volume(signed=True)>1.e-12,name
    bm.to_mesh(me);bm.free()
    ob=bpy.data.objects.new(name,me);sc.collection.objects.link(ob); me.materials.append(palette[mat])
    if bevel:
        m=ob.modifiers.new('Eased hand-cut edges','BEVEL');m.width=bevel;m.segments=1;m.affect='EDGES'
    parts.append(ob)
    return ob
def sections(name,loops,mat,b=0):
    n=len(loops[0]); q=len(loops)
    faces=[tuple(range(n)),tuple(range(n*(q-1),n*q))]
    for i in range(q-1):
        for j in range(n):
            k=(j+1)%n; faces.append((n*i+j,n*i+k,n*(i+1)+k,n*(i+1)+j))
    return mesh(name,[v for lp in loops for v in lp],faces,mat,b)
def cutrect(w,h,c):
    x,y=w/2,h/2
    return [(-x+c,-y),(x-c,-y),(x,-y+c),(x,y-c),(x-c,y),(-x+c,y),(-x,y-c),(-x,-y+c)]
def panel(n,poly,depths,mat,b=0):
    return sections(n,[[(x,h,d) for x,h in poly] for d in depths],mat,b)
def rect(n,x,h,w,height,depths,mat,ch=.004,b=.001):
    return panel(n,[(x+a,h+c) for a,c in cutrect(w,height,ch)],depths,mat,b)
def post(n,x,rows,mat):
    return sections(n,[[(x+a,h,b+d) for a,b in cutrect(w,t,c)] for h,w,t,c,d in rows],mat)
def disc(n,x,h,d,profile,mat,ns=10):
    return sections(n,[[(x+r*cos(2*pi*i/ns),h+r*sin(2*pi*i/ns),d+f) for i in range(ns)]
                         for f,r in profile],mat)
def leaf(n,x,h,w,l,d,mat):
    # Almond-shaped incised/inlaid detail, without coplanar surfaces.
    panel(n,[(x-w,h),(x-w*.64,h+l*.50),(x+w*.27,h+l),(x+w,h+l*.44)],(d-.002,d),mat,.00045)
# Broad stable feet, carved shoulders and peened strap shoes.
for s in (-1,1):
    x=s*.470
    post('Splayed oak shoe',x,[(0,.095,.174,.012,.001),(.010,.099,.177,.012,.001),
                                (.024,.097,.173,.013,.001),(.037,.080,.152,.011,.001),
                                (.050,.058,.099,.009,.001)],'Chestnut')
    post('Tapered square upright',x,[(.039,.063,.072,.007,0),(.074,.067,.075,.008,0),
         (.091,.056,.060,.007,0),(.134,.049,.054,.006,0),(.530,.045,.048,.005,0),
         (.562,.048,.053,.006,0),(.589,.064,.067,.007,0),(.647,.068,.071,.007,0)],'Chestnut')
    post('Ferrule at foot',x,[(.042,.065,.078,.008,0),(.047,.071,.083,.008,0),
                              (.066,.071,.083,.008,0),(.073,.067,.079,.008,0)],'Iron')
    post('Ferrule gold lip',x,[(.063,.0715,.0835,.008,0),(.068,.072,.084,.008,0)],'Brass')
    rect('Pin escutcheon',x,.058,.025,.020,(.039,.0435),'Iron',.005,.001)
    disc('Peened foot rivet',x,.058,.043,[(0,.0055),(.003,.0055),(.0048,.0031)],'Brass',8)
    # Curved triangular corbels support the top rail from below.
    coords=[(.466,.488),(.466,.618),(.340,.618),(.343,.593),(.358,.590),(.374,.580),
            (.389,.566),(.399,.548),(.406,.524),(.422,.519),(.435,.508),(.448,.493)]
    panel('Scroll-cut knee',[(s*a,h) for a,h in coords],(-.012,.015),'Chestnut',.002)
    rect('Collar at knee',x,.522,.051,.019,(-.029,.030),'Iron',.002,.001)
    leaf('Carved post flute',x,.177,.0056,.280,.0264,'Sap')
# Recessed rail field framed by real chamfered mouldings. Below the recipe frame.
outline=[(-.509,.607),(-.492,.592),(-.444,.592),(-.428,.603),(.428,.603),(.444,.592),
        (.492,.592),(.509,.607),(.509,.686),(.494,.704),(.450,.704),(.434,.693),
        (-.434,.693),(-.450,.704),(-.494,.704),(-.509,.686)]
panel('Shouldered oak lintel',outline,(-.039,.040),'Chestnut',.0035)
rect('Top moulding',0,.686,.978,.012,(.037,.046),'Sap',.004,.0014)
rect('Lower fillet',0,.611,.968,.008,(.038,.046),'Sap',.0025,.00045)
# Curved pewter/iron U-springs grip the upper shafts, not blades.
# Centres in Unity x -0.39/-0.13/+0.13/+0.39, H .70, Z -.105.
XSOCK=(-.390,-.130,.130,.390)
JAW=(.0129,.0120,.0180,.0183)
for i,(x,r) in enumerate(zip(XSOCK,JAW)):
    h=.620; d=.105
    rect('Forged socket backplate '+str(i+1),x,.638,.085,.079,(.039,.048),'Iron',.013,.002)
    disc('Upper brass socket stud',x,.662,.046,[(0,.0058),(.003,.0062),(.005,.0038)],'Brass',8)
    rect('Squared spring shank',x,h,.025,.020,(.046,d-r+.004),'Iron',.004,.001)
    cr=r+.0033
    rings=[]
    for deg in (43,14,-20,-52,-82,-110,-140,-168,-196,-223):
        a=math.radians(deg)
        # Ribbon cross-section; open mouth points towards the cook (+d).
        rings.append([(x+(cr+rad)*cos(a),h+hh,d+(cr+rad)*sin(a)) for rad,hh in
                      [(-.0032,-.0055),(-.0015,-.0080),(.0020,-.0080),(.0035,-.0050),
                       (.0035,.0050),(.0020,.0080),(-.0015,.0080),(-.0032,.0055)]])
    sections('Hand-forged open collar '+str(i+1),rings,'Iron')
    for a in (43,-223):
        aa=math.radians(a)
        px=x+cr*cos(aa);pd=d+cr*sin(aa)
        # A tiny visible golden edge on each rolled spring end.
        disc('Rolled lip',px,h,pd+.0004,[(0,.0040),(.0010,.0045),(.0020,.0036)],'Brass',8)
# Coopered iron terminals with domed brass pins, not repeated text or signs.
for s in (-1,1):
    x=.472*s
    rect('Mortise strap',x,.648,.045,.109,(.039,.048),'Iron',.009,.002)
    for h in (.610,.683): disc('Strap rosehead',x,h,.047,[(0,.0068),(.004,.0073),(.007,.003)],'Brass',8)
for x in (-.262,0,.262):
    panel('Wheat diamond',[(x-.011,.649),(x,.636),(x+.011,.649),(x,.663)],(.0395,.044),'Brass',.001)
    for s in (-1,1):
        panel('Carved wheat wing',[(x+s*.017,.649),(x+s*.045,.657),(x+s*.072,.668),
                                   (x+s*.046,.663)],(.0395,.0428),'Sap',.00045)
for x in XSOCK:
    t=bpy.data.objects.new('Grip guide',None);sc.collection.objects.link(t);t.location=point((x,.70,.105))
    t.empty_display_type='PLAIN_AXES'; t.empty_display_size=.022;t.hide_render=True
for ar in (a for a in bpy.context.screen.areas if a.type=='VIEW_3D'):
    from mathutils import Quaternion
    ar.spaces.active.region_3d.view_distance=1.60; ar.spaces.active.region_3d.view_location=point((0,.36,0))
    view=V((.65,2.8,.75)).normalized();ar.spaces.active.region_3d.view_rotation=(-view).to_track_quat('-Z','Y')
    ar.spaces.active.shading.color_type='MATERIAL'
bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'KitchenToolRack.blend'),compress=True)
# Bake bevels, weld no unrelated pieces, use a single renderer with four submeshes.
bpy.ops.object.select_all(action='DESELECT')
for ob in parts: ob.select_set(True)
bpy.context.view_layer.objects.active=parts[0]
bpy.ops.object.convert(target='MESH')
bpy.ops.object.join()
ob=bpy.context.object;ob.name='KitchenToolRack';me=ob.data;me.name=ob.name
me.calc_loop_triangles()
print('RACK source: %d editable pieces; %d vertices; %d tris; %d swatches' %
      (len(parts),len(me.vertices),len(me.loop_triangles),len(me.materials)))
assert 1<len(me.loop_triangles)<6500 and len(me.materials)==4
def bounds(co):
    return [[round(f(p[i] for p in co),6) for i in range(3)] for f in (min,max)]
pre=bounds([v.co.copy() for v in me.vertices])
bpy.ops.export_scene.fbx(filepath=str(FBX),check_existing=False,use_selection=True,object_types={'MESH'},
            global_scale=1,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
            use_space_transform=True,bake_space_transform=True,use_triangles=True,add_leaf_bones=False,bake_anim=False)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(FBX),use_anim=False)
obs=[o for o in bpy.context.scene.objects if o.type=='MESH']; assert len(obs)==1
ob=obs[0]; me=ob.data; me.calc_loop_triangles(); cs=[ob.matrix_world@v.co for v in me.vertices]
postbounds=bounds(cs)
assert all(abs(a-b)<.00005 for aa,bb in zip(pre,postbounds) for a,b in zip(aa,bb)),(pre,postbounds)
assert len(me.materials)==4 and all(re.search(r'_[0-9A-F]{6}',m.name) for m in me.materials)
assert all(t.area>1e-12 for t in me.loop_triangles)
assert .99<pre[1][0]-pre[0][0]<1.04 and .69<pre[1][2]<.72 and abs(pre[0][2])<.0001
print('RACK FBX: verified %d triangles; BV %s, export %d bytes. No cameras, collisions or animation.' %
      (len(me.loop_triangles),postbounds,FBX.stat().st_size))


# Reimport all four tools and check the installed orientation, real spans, and
# grippable section at 80 mm from each pommel. None of these meshes are exported.
from math import radians
sockets = zip(('Knife','Ladle','Cleaver','Hammer'),XSOCK,(90.,180.,-90.,165.),JAW)
spans=[]
for name,anchor,roll,jaw_radius in sockets:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(OUT/('Kitchen'+name+'.fbx')),use_anim=False)
    toolobs=[o for o in bpy.context.scene.objects if o.type=='MESH']
    assert toolobs
    q=radians(roll); co=cos(q); si=sin(q); deployed=[];section=[]
    for o in toolobs:
        verts=[o.matrix_world@v.co for v in o.data.vertices]
        for v in verts:
            # Native FBX (-X,Z,-Y), then local roll and downward pitch.
            u=-v.x; y=v.z
            deployed.append((.95+anchor+u*co-y*si,1.60+v.y,2.635+u*si+y*co))
        for e in o.data.edges:
            a,b=[verts[idx] for idx in e.vertices]; s=-.080
            if min(a.y,b.y)<=s<=max(a.y,b.y) and abs(a.y-b.y)>1.e-9:
                v=a.lerp(b,(s-a.y)/(b.y-a.y)); section.append(math.hypot(v.x,v.z))
    assert section and deployed,name
    lo,hi=bounds(deployed); spans.append((lo,hi)); grip=max(section)
    assert lo[1] > 1.130 and hi[1] < 1.69 and lo[0]>.36 and lo[2]>2.50
    assert abs(grip-jaw_radius)<.0006,(name,grip,jaw_radius)
    print('%s: world bounds %s .. %s, grip outer radius %.1fmm' % (name,lo,hi,grip*1000))
for (a,b),(c,d) in zip(spans,spans[1:]): assert c[0]-b[0]>.10, (b,c)
print('RACK: four installed utensil AABBs separated by >10 cm; all above spice tops and clear of the grill.')

