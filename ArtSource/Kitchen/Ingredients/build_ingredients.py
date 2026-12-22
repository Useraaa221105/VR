"""Blender 5.3: blender -b --factory-startup --python-exit-code 1 -P build_ingredients.py -- --preview

Edit the silhouettes in millimetres below. The .blend and game data are generated
from the same triangulated Blender meshes. No importer, mesh welding or runtime
collider generation is required. The horizontal UV projection keeps every edge
shared, including at the underside of each fruit.
"""
import json
from math import pi, cos, sin, tau
from pathlib import Path
import sys

import bmesh
import bpy
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[2]
OUT = ROOT / "Assets/Game/Tavern/Art/Kitchen/Ingredients/Resources/TavernFood"
assert bpy.app.background and (ROOT / "ProjectSettings/ProjectVersion.txt").exists()
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version = 0
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.view_settings.view_transform = "Standard"

# Longitudinal sections (X, horizontal radius, vertical radius, height).
# Short flats under the pieces make the silhouette sit flush with the board.
def lengthwise(profile, n=12, power=1.0):
    def signed(x):
        return np.sign(x) * abs(x)**power
    return [(x, w*signed(cos(a)), max(0, z+h*signed(sin(a))))
            for x,w,h,z in profile for a in (tau*i/n for i in range(n))]


def radial(profile, n=12, power=1.0):
    def signed(x):
        return np.sign(x) * abs(x)**power
    return [(cx+w*signed(cos(a)), h*signed(sin(a)), z)
            for z,w,h,cx in profile for a in (tau*i/n for i in range(n))]


def hull(name, points):
    bm = bmesh.new()
    for p in points:
        bm.verts.new([v * .001 for v in p])
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-6)
    bmesh.ops.convex_hull(bm, input=list(bm.verts), use_existing_faces=False)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bmesh.ops.triangulate(bm, faces=list(bm.faces))
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    bm.normal_update()
    # Blender rounds the hull internally. Correct the diagonals of nearly
    # planar quads on the original coordinates, before checking convexity.
    for _ in range(len(bm.edges)):
        for e in bm.edges:
            f,g = e.link_faces
            p = next(v for v in g.verts if v not in e.verts)
            if f.normal.dot(p.co-e.verts[0].co) > 1e-7:
                bmesh.ops.rotate_edges(bm, edges=[e], use_ccw=False)
                bm.normal_update()
                break
        else:
            break
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges), name
    assert len(bm.verts) - len(bm.edges) + len(bm.faces) == 2, name
    assert bm.calc_volume(signed=True) > 0 and len(bm.faces) < 250, name
    for f in bm.faces:
        assert len(f.verts) == 3 and f.calc_area() > 1e-9, name
        error = max(f.normal.dot(v.co - f.verts[0].co) for v in bm.verts)
        assert error < 1.e-6, (name, error, f.normal[:], [v.co[:] for v in f.verts])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.update()
    for f in me.polygons:
        f.use_smooth = True
    return me


# Each albedo tile is painted in [-1,1] object coordinates. The eight-pixel
# bleed around the UV island keeps adjacent ingredients apart when mipmapped.
T = 256
atlas = np.full((T*4, T*4, 4), 255, dtype=np.float32)
v,u = np.mgrid[0:T, 0:T]
u,v = [(p+.5-T/2)/(T/2-8) for p in (u,v)]
rng = np.random.default_rng(803)
grain = rng.normal(.0,.011,u.shape)
data = []
objects = []


def rgb(code):
    return np.array([int(code[i:i+2], 16) for i in (0,2,4)])


def paint(mask, ink, alpha=1.0):
    s = np.clip(mask*alpha,0,1)[...,None]
    tile[:] = tile*(1-s)+rgb(ink)*s


def oval(x,y,w,h,ink,a=1.0):
    paint(((u-x)/w)**2+((v-y)/h)**2 < 1, ink, a)


def line(p, q, width, ink, alpha=1.0):
    x,y = p
    dx,dy = q[0]-x,q[1]-y
    t = np.clip(((u-x)*dx+(v-y)*dy)/(dx*dx+dy*dy),0,1)
    paint((u-x-t*dx)**2+(v-y-t*dy)**2 <= width*width,ink,alpha)


def layer(idx, base, draw, **opts):
    global tile
    tile = atlas[T*(idx//4):T*(idx//4+1), T*(idx%4):T*(idx%4+1),:3]
    tile[:] = rgb(base)
    draw(**opts)
    tile[:] = np.clip(tile*(1+grain-.05*v+.028*np.sin(u*6+v*2))[...,None],0,255)


def ingredient(name, points, base, draw, cut, smooth=.26):
    i = len(data)
    layer(i, base, draw)
    me = hull(name, points)
    pos = np.array([p.co[:] for p in me.vertices])
    size = np.ptp(pos,axis=0)
    pos[:,0:2] -= (pos.min(axis=0)[:2]+pos.max(axis=0)[:2])*.5
    pos[:,2] -= pos[:,2].min()
    uv = .5 + pos[:,:2]/size[:2] * ((T-16)/T)
    for p,co in zip(me.vertices, pos):
        p.co = co
    uv_map = me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        uv_map.data[loop.index].uv = (uv[loop.vertex_index]+(i%4,i//4))*.25
    # Reflect Y/Z for Unity, then restore outward winding.
    coords = np.hstack((pos[:,[0,2,1]],uv)).round(7)
    indices = [j for f in me.polygons for j in reversed(f.vertices[:])]
    data.append(dict(name=name, xyzuv=coords.flatten().tolist(),
                     indices=indices, inside=cut, smoothness=smooth))
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    ob.location = (.16*(i%4-1.5), .15*(1-i//4), .0)
    objects.append(ob)
    print(f"{name}: {len(indices)//3} triangles, bounds {np.round(1000*size,1)} mm")


def carrot():
    paint(.65+.4*u,"FFA32C",.84)
    for j in range(12):
        x = -.72+j*.14
        y = (-1)**j*(.39+.15*sin(j*2.9))
        d = .019+.015*cos(j*.82)
        t = x + .04*(v-y)**2
        band = abs(v-y)<(.35+.14*sin(4*j))
        paint(band & (abs(u-t-d)<.009),"FFC554",.92)
        paint(band & (abs(u-t)<.013),"A73210",.83)
    paint(u<-.69+.041*np.cos(v*9),"C34C11")
    paint(u<-.73+.035*np.cos(v*9),"DEAA29")
    paint(u<-.78+.039*np.cos(v*9),"507933")
    for y in (-.55,-.2,.17,.49):
        line((-.99,y),(-.82,.21*y),.033,"9BBE43")


ingredient("Carrot",lengthwise([(-70,13,12,17),(-62,20,19,21),(-51,26,24,24),
                                (-34,27,25,24),(35,14,13,13),(62,7,6,7),(70,2,2,4)]),
           "EE5511",carrot,"FFB43D")


def potato():
    paint(.4+.31*np.cos(v*6+u*4)*np.sin(u*5-v*3),"ECA851")
    for _ in range(120):
        x,y = rng.uniform(-1,1,2)
        oval(x,y,.013,.016,"834429",.43)
    for x,y,k in [(-.52,.36,1),(-.75,-.18,.68),(.28,.38,.82),
                  (.58,-.36,1.25),(-.21,-.29,1.14),(.02,.84,.66)]:
        oval(x,y-.027,.086*k,.069*k,"FFE08C",.85)
        oval(x,y,.085*k,.066*k,"B96532")
        oval(x+.01,y,.05*k,.037*k,"773A24")
        oval(x-.064,y+.055,.021,.018,"A55124")


ingredient("Potato",lengthwise([(-61,11,10,31),(-55,26,24,32),(-35,38,33,33),
                                (-7,42,40,38),(21,41,38,37),(49,31,28,36),(60,15,13,36)]),
           "D18A44",potato,"FFE6A7",.18)


def cabbage():
    r = np.hypot(u,v)
    paint(np.clip(1-r**2,0,1),"BBDD62")
    for i in range(3):
        for k in range(5):
            a = tau*k/5+i*.54
            x,y = u*cos(a)+v*sin(a), v*cos(a)-u*sin(a)
            edge = .65-.225*i+.50*y*y+.031*np.cos(y*19+k)
            inside = (x>edge) & (abs(y)<.73)
            paint(inside,["357544","589833","8AB636"][2-i])
            paint(inside & (x<edge+.075),"AECC56")
            paint(inside & (x<edge+.028),"E7ED96")
            paint(inside & (abs(y)<.019+.035*(x-edge)),"D6E691")
            veins = np.abs(np.mod(x+.68*abs(y)+.049*np.sin(y*6),.24)-.12)
            paint(inside & (veins<.015) & (x>edge+.04),"C1DC6A",.83)


ingredient("Cabbage",radial([(0,27,23,0),(8,43,39,0),(28,58,54,0),(57,60,56,0),
                             (78,50,47,1),(94,29,24,3),(99,13,9,4)],14),
           "469644",cabbage,"E6F1A5",.19)


def onion():
    a = np.arctan2(v,u)
    r = np.hypot(u,v)
    paint(.52+.46*np.cos(13*a+2*r),"F7C273")
    paint(np.cos(13*a+2*r)>.965,"FFE5A5")
    paint(np.cos(13*a+2*r)<-.94,"A94723",.76)
    paint(r<.28+.038*np.sin(a*8),"C97D39")
    paint(r<.2+.017*np.sin(a*5),"EBBC64")
    paint(r<.155,"B7BC4E")
    paint(r<.092,"67742D")
    paint(r<.038,"FCEAB2")


ingredient("Onion",radial([(0,19,18,0),(11,38,36,0),(35,48,46,0),(52,47,45,0),
                           (69,36,35,0),(97,9,9,0),(101,4,4,0)],14),
           "D46325",onion,"FFF0BE",.32)


def slime():
    r = (abs(u)**3+abs(v)**3)**(1/3)
    paint(1-r**3,"6BE768")
    paint(np.exp(-r**2/.22),"19B962")
    for x,y,k in [(-.46,.32,.19),(-.25,.51,.076),(.46,.44,.084),
                  (.26,.26,.041),(-.68,-.14,.05),(.61,-.23,.075)]:
        oval(x,y,k,k,"3EBD68")
        oval(x,y-.023,k*.96,k*.92,"96F999")
        oval(x-k*.17,y+k*.16,k*.55,k*.47,"EDFFB0")
    for x in (-.235,.235):
        oval(x,-.26,.067,.095,"164736")
        oval(x-.02,-.23,.022,.028,"FAFDE2")
    paint((abs(u)<.129) & (abs(v+.41-3*u*u)<.018),"195D40")


ingredient("SlimeJelly",radial([(0,38,37,0),(5,46,45,0),(16,49,48,0),(54,44,43,0),
                                (67,38,37,0),(73,24,23,0)],12,.58),
           "11A967",slime,"BAFF77",.66)


def dirt():
    for i in range(78):
        x,y = rng.uniform(-.95,.95,2)
        if abs(x)<.39 and abs(y)<.52:
            continue
        w = rng.uniform(.016,.082)
        oval(x,y,w,w*.78,"805029",.81)
        oval(x+.034,y+.029,w*.42,w*.47,"503320",.84)


def mushroom(clean=False):
    # A joined pair of stems, one volume. A flat cut yields just two pieces.
    y = abs(v+.023*np.sin(u*6))
    paint(.34+.32*np.cos(48*y+np.cos(u*3)),"FFEEC3")
    paint(y<.064,"B47743")
    paint(y<.023,"75402B")
    edge = -.44+.19*np.cos(tau*y)
    paint(u<edge+.08,"955535")
    paint(u<edge+.011,"E15629")
    paint(u<edge-.071,"B13722")
    paint(u<-.88,"E05A25")
    for s in (-1,1):
        oval(-.69,.45*s,.092,.14,"FFE6AB")
        oval(-.79,.72*s,.046,.069,"FFE6AB")
        oval(-.53,.21*s,.049,.095,"FFE6AB")
        oval(.57,.53*s,.034,.12,"B9793B",.55)
    if not clean:
        dirt()


ingredient("MushroomLegs",lengthwise([(-63,21,16,27),(-53,39,26,28),(-38,44,30,29),
                                      (-26,44,30,29),(43,37,25,24),(59,33,22,22),(63,24,15,22)],12,.78),
           "E1AA65",mushroom,"FFEFC2",.21)


def mandrake(clean=False):
    paint(.4+.23*np.cos(v*24+4*u)+.15*np.cos(6*v-13*u),"FCBF65")
    for i in range(12):
        x = (-1)**i*(.41+.11*np.sin(i))
        y = -.83+.145*i
        line((x,y),(x*1.8,y+.089),.021,"8B4B21")
    for x in (-.278,.278):
        oval(x,.01,.112,.138,"804225")
        oval(x,.03,.088,.112,"38252A")
        oval(x-.02,.075,.029,.031,"FDEAA9")
        oval(1.11*x,-.13,.125,.04,"DB6438")
        line((x*1.37,.26),(x*.68,.20),.027,"653B1D")
    oval(0,-.26,.11,.125,"68311E")
    oval(0,-.25,.072,.085,"3F2021")
    oval(0,-.29,.045,.026,"DE7454")
    paint(v>.46+.031*np.cos(u*14),"8A8B30")
    for k in range(7):
        a = (k-3)*.42
        x = u*cos(a)-(v-.48)*sin(a)
        y = u*sin(a)+(v-.48)*cos(a)
        leaf = (abs(x)<.14*np.sin(y*5.1)) & (y>0)
        paint(leaf,"30733A" if k%2 else "62A638")
        paint(leaf & (abs(x)<.015),"C7DF56")
    if not clean:
        dirt()


ingredient("MandrakeRoot",[(y,x,z) for x,y,z in lengthwise(
    [(-68,4,6,6),(-47,22,16,16),(-9,41,30,30),(19,42,32,31),(43,36,29,29),
     (60,23,21,26),(68,12,9,25)])],"C7803C",mandrake,"FFDC92")


def basilisk():
    x = u-.24
    r = np.hypot(1.46*x,v)
    paint(r<.89+.04*np.sin(v*6),"FAAB6C")
    paint(r<.79+.03*np.sin(x*11),"CA4930")
    paint(r<.7+.036*np.sin(v*7),"E96943")
    for x0,y0 in [(.11,.34),(.54,.23),(.32,-.45),(-.01,-.25)]:
        oval(x0,y0,.17,.13,"D75230",.72)
    a = -.56+.036*np.cos(v*9)
    paint(u<a,"AB552C")
    paint(u<a-.065,"FFDC9A")
    paint(u<a-.12,"FFF3C8")
    paint((u<-.8)&(abs(v)<.041),"D6A358")
    for y0 in (.13,-.15):
        line((-.29,y0),(.10,y0+.21),.018,"FFDE9A")


ingredient("BasiliskMeat",lengthwise([(-70,24,22,20),(-58,27,25,24),(8,47,42,41),
                                      (33,48,43,42),(56,37,32,39),(70,19,16,37)]),
           "A83321",basilisk,"FF9675",.33)


def shell(clean=False):
    a = np.arctan2(u,v+1.05)
    r = np.hypot(u,v+1.05)
    wave = np.cos(32*a)
    paint(.5+.48*wave,"A7DEE3")
    paint(wave>.83,"E2F5DC")
    paint(r<.56,"496183")
    paint(r<.36,"2D3D6A")
    d = (u/.66)**2+((v-.07)/.69)**2
    paint(d<1.08,"2C425E")
    paint(d<.98,"FFF8D7")
    paint(d<.83,"FEB88B")
    paint(d<.64,"E57958")
    paint(d<.47,"FFF1BD")
    oval(-.13,.15,.22,.15,"FFFCE7")
    if not clean:
        dirt()


ingredient("ShellfishMeat",radial([(0,24,24,0),(10,49,41,0),(21,60,53,0),
                                   (33,52,46,0),(45,31,32,0),(51,18,16,0)],14),
           "4E80A3",shell,"FFF0BA",.37)


def mimic(stage=0):
    if stage == 2:
        paint(.55+.43*np.cos(17*u+v*3),"FFA887")
        for i in (-.71,-.18,.4):
            paint(abs(u-i-v*v*.08)<.04,"F68465")
        return
    paint(v<-.42,"FF9838")
    for x in [-.69,-.32,.06,.52]:
        t = x+.13*v*v
        paint(abs(u-t)<.078,"FF8633")
        paint(abs(u-t)<.032,"882F25")
    for x in [-.85,-.49,-.08,.30,.77]:
        oval(x,.28,.052,.094,"752B23")
        oval(x,.32,.054,.078,"FFB855")
    paint((u>.55)&(abs(v)<(u-.55)*.40),"4F2230")
    if stage:
        corners = [(-.4,-1),(-.06,-.54),(-.19,-.21),(.17,.05),(.10,.46),(.46,.56),(.32,1)]
        for a,b in list(zip(corners,corners[1:]))+[(corners[3],(.55,-.29)),(corners[2],(-.58,.23))]:
            line(a,b,.045,"FFCE69")
            line(a,b,.024,"481B23")


ingredient("MimicMeat",lengthwise([(-68,15,13,16),(-52,26,22,22),(-8,36,32,32),
                                   (27,34,30,31),(51,22,21,24),(68,6,6,21)],12,.88),
           "D84420",mimic,"FFDDAC",.36)


def dragon():
    r = (abs(u)**2.8+abs(v)**2.8)**(1/2.8)
    paint(r>.81+.04*np.cos(u*8+2*v),"F2874D")
    paint(r>.90+.032*np.sin(9*v-3*u),"FFDF93")
    for x in (-.57,-.14,.28,.65):
        vein = abs(u-x+.24*v+.067*np.sin(7*v+x*5))
        paint((vein<.046)&(r<.89),"FFC05E")
        paint((vein<.017)&(r<.89),"FFE8A1")
    for i in range(5):
        x = -.73+.35*i
        line((x,-.35),(x+.22,-.61),.022,"FF9652")
        line((x,.25),(x-.13,.43),.02,"FFAC57")


ingredient("DragonMeat",radial([(0,49,36,-3),(6,65,46,0),(25,67,47,0),
                                (36,62,44,0),(41,49,32,-3)],14,.74),
           "BF2926",dragon,"EF6154",.39)


layer(11,"E1AA65",mushroom,clean=True)
layer(12,"C7803C",mandrake,clean=True)
layer(13,"4E80A3",shell,clean=True)
layer(14,"D84420",mimic,stage=1)
layer(15,"FFF1C4",mimic,stage=2)


def save():
    # Native Blender packed image + one Unity texture. Pixels are authored in sRGB.
    bitmap = bpy.data.images.new("TavernFood", width=T*4, height=T*4, alpha=False)
    bitmap.pixels.foreach_set((atlas/255.).reshape(-1))
    if "--preview-only" not in sys.argv:
        bitmap.filepath_raw = str(OUT / "TavernFood.png")
        bitmap.file_format = 'PNG'
        bitmap.save()
        bitmap.pack()
    for ob,entry in zip(objects,data):
        mat = bpy.data.materials.new(entry["name"]+" skin")
        if not mat.node_tree:
            mat.use_nodes = True
        bsdf = mat.node_tree.nodes["Principled BSDF"]
        bsdf.inputs["Roughness"].default_value = 1-entry["smoothness"]
        tex = mat.node_tree.nodes.new("ShaderNodeTexImage")
        tex.image = bitmap
        tex.location = (-350,320)
        mat.node_tree.links.new(tex.outputs["Color"],bsdf.inputs["Base Color"])
        ob.data.materials.append(mat)
    if "--preview-only" not in sys.argv:
        (OUT / "Shapes.json").write_text(json.dumps(dict(shapes=data),separators=(",",":")),encoding="utf8")
        bpy.ops.wm.save_as_mainfile(filepath=str(HERE/"TavernIngredients.blend"),check_existing=False,compress=True)


def studio():
    # Keep the product photo out of the game and away from the .blend source.
    from mathutils import Vector
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 12
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    scene.render.resolution_x, scene.render.resolution_y = 1540, 1030
    scene.render.image_settings.file_format = "PNG"
    scene.render.filepath = str(HERE/"TavernIngredients.png")
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "AgX - Medium High Contrast"
    scene.world = bpy.data.worlds.new("Ambient")
    scene.world.color = (.14,.175,.22)
    for i,ob in enumerate(objects):
        if i >= 8:
            ob.location.x = (i-9)*.19
        ob.rotation_euler.z = [.34,-.27,.13,.14, -.14,.22,0,-.18, -.17,.12,-.11][i]
    bpy.ops.mesh.primitive_plane_add(size=3, location=(0,0,-.00008))
    backdrop = bpy.data.materials.new("Studio backdrop")
    if not backdrop.node_tree:
        backdrop.use_nodes = True
    shader = backdrop.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (.020,.037,.052,1)
    shader.inputs["Roughness"].default_value = .9
    shader.inputs["Specular IOR Level"].default_value = .09
    bpy.context.object.data.materials.append(backdrop)
    for position,power,size,color in [((-.48,-.29,.55),7.5,.32,(1,.84,.66)),
                                       ((.45,-.17,.46),3.1,.44,(.66,.81,1)),
                                       ((.15,.51,.45),6,.27,(1,.89,.72))]:
        bpy.ops.object.light_add(type="AREA", location=position)
        light = bpy.context.object
        light.data.energy = power
        light.data.size = size
        light.data.color = color
        light.rotation_euler = (-light.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.object.camera_add(location=(0,-.62,1.19))
    cam = scene.camera = bpy.context.object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = .71
    cam.rotation_euler = (Vector((0,.002,.035))-cam.location).to_track_quat('-Z','Y').to_euler()
    bpy.ops.render.render(write_still=True)


save()
if "--preview" in sys.argv or "--preview-only" in sys.argv:
    studio()
