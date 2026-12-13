"""Hearth & sheaf | kitchen utensil set, Blender 5.3+.
Run in a separate process: blender -b --factory-startup --python-exit-code 1 -P build_utensils.py
Add -- --preview for a studio render from the re-imported game meshes.
Artist space: Blender -Y points along each tool (Unity +Z), Blender Z is Unity Y.
The staged .blend uses parent empties, with each piece still independently editable.
The four static exports have no scene, posing, collision or gameplay dependencies.
"""
import bpy, bmesh, sys
from math import sin,cos,atan2,sqrt,pi,tau
from pathlib import Path
from mathutils import Vector as V, Quaternion, Matrix
if not bpy.app.background:raise RuntimeError('Open a new background Blender process.')
HERE=Path(__file__).resolve().parent
ROOT=HERE.parents[2]
assert (ROOT/'ProjectSettings/ProjectVersion.txt').exists()
ART=ROOT/'Assets/Game/Tavern/Art/Kitchen/Utensils/Resources/PodzKitchenArt'
ART.mkdir(parents=True,exist_ok=True)
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
F=-Y
swatches={
 'Bark':('4A2B2C',.0,.82),'Chestnut':('8B4324',0,.70),'Sap':('C4783D',0,.65),
 'Maple':('E3A664',0,.68),'Iron':('39404D',.38,.5),'Slate':('647887',.53,.49),
 'Silver':('ABC1C9',.58,.39),'Glint':('E3E9DF',.64,.28),'Brass':('DB9C46',.56,.36),
 'Copper':('AF582E',.49,.41),'Jade':('23746D',.10,.40),'Wine':('873336',.06,.57),
 'Plum':('593951',.12,.52)}
D,W,A,M,I,S,P,H,G,C,J,R,U=swatches
def reset():
    global mats,parts
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    scene=bpy.context.scene
    scene.unit_settings.system='METRIC';scene.unit_settings.scale_length=1
    mats={};parts={}
def rgb(h):
    def f(v):
        a=int(v,16)/255
        return a/12.92 if a<=.04045 else ((a+.055)/1.055)**2.4
    return tuple(f(h[i:i+2]) for i in (0,2,4))+(1,)
def material(k):
    if k not in mats:
        h,metal,rough=swatches[k]
        m=bpy.data.materials.new('Kitchen_'+k+'_'+h);m.diffuse_color=rgb(h)
        m.metallic,m.roughness=metal,rough
        if not m.node_tree:m.use_nodes=True
        p=m.node_tree.nodes.get('Principled BSDF').inputs
        p['Base Color'].default_value=rgb(h);p['Metallic'].default_value=metal;p['Roughness'].default_value=rough
        mats[k]=m
    return mats[k]
def place(s,z=0,x=0):return F*s+Z*z+X*x
def angles(n,ph=0):return [ph+tau*i/n for i in range(n)]
def add(group,vertices,faces,inks,smooth=False):
    vs,fs,cs,ss=parts.setdefault(group,([],[],[],[]));q=len(vs)
    assert len(inks)==len(faces)
    vs.extend([V(p)*.001 for p in vertices]);fs.extend([tuple(q+i for i in f) for f in faces])
    cs.extend(inks);ss.extend([smooth]*len(faces) if isinstance(smooth,bool) else smooth)
def loft(group,loops,paints,closed=False,smooth=False):
    count=len(loops);n=len(loops[0]);faces=[];colors=[];shading=[]
    assert all(len(loop)==n for loop in loops)
    if not isinstance(paints,str):assert len(paints)==count-1+int(closed),(group,count,len(paints))
    for i in range(count-1+int(closed)):
        paint=paints if isinstance(paints,str) else paints[i]
        a=i*n;b=((i+1)%count)*n
        for j in range(n):
            k=(j+1)%n
            faces.append((a+j,a+k,b+k,b+j))
            colors.append(paint if isinstance(paint,str) else paint[j])
            shading.append(smooth if isinstance(smooth,bool) else smooth[i])
    if not closed:
        faces.extend([tuple(reversed(range(n))),tuple(range((count-1)*n,count*n))])
        colors.extend([colors[0],colors[-1]]);shading.extend([False,False])
    add(group,[v for lp in loops for v in lp],faces,colors,shading)
def turn(group,base,axis,u,profile,inks,n=16,phase=0,closed=False,smooth=False):
    v=axis.cross(u).normalized()
    loft(group,[[base+axis*d+(u*cos(a)+v*sin(a))*r for a in angles(n,phase)] for d,r in profile],inks,closed,smooth)
def path(group,points,r,paint,up,Xsection=5):
    loops=[];p=[V(v) for v in points]
    if isinstance(r,(int,float)):r=[r]*len(p)
    for i,q in enumerate(p):
        tangent=(p[min(i+1,len(p)-1)]-p[max(0,i-1)]).normalized()
        side=tangent.cross(up).normalized();normal=side.cross(tangent)
        loops.append([q+(normal*cos(a)+side*sin(a))*r[i] for a in angles(Xsection)])
    loft(group,loops,paint,False,True)
def tile(group,outline,vector,paint):
    loft(group,[outline,[p+vector for p in outline]],paint)
def leaf(group,p,q,width,depth,paint,normal):
    p,q=V(p),V(q);t=(q-p).normalized();s=t.cross(normal).normalized()
    c=p.lerp(q,.46);a=c+s*width;b=c-s*width
    add(group,[p,a,q,b,c+normal*depth,c-normal*depth],
        [(i,(i+1)%4,4) for i in range(4)]+[((i+1)%4,i,5) for i in range(4)],[paint]*8)
def wheat(name,p,u,v,normal,k=1,ink=G):
    # The little barley seal echoes the tavern runner's cap pin.
    path(name,[p,p+u*14*k],.39*k,ink,normal,4)
    for i in range(3):
        root=p+u*(3.5+i*3.4)*k
        for s in (-1,1):
            leaf(name,root,root+(u*4.1+v*s*3.5)*k,1.04*k,.37*k,ink,normal)
    leaf(name,p+u*13.7*k,p+u*19*k,1.3*k,.41*k,ink,normal)
def pin(group,p,axis,r,tone=G):
    up=F if abs(axis.dot(F))<.75 else X
    turn(group,p,axis,up,[(-1.5,r*.74),(-.2,r),(0,r),(.55,r*.78),(.70,r*.60)], [D,I,tone,tone],10)
    turn(group,p,axis,up,[(.55,r*.29),(.81,r*.25)],I,6)
def rounded(cx,cz,w,d,r):
    vs=[]
    for i,(a,b) in enumerate(((1,1),(-1,1),(-1,-1),(1,-1))):
        for j in range(3):
            q=(i+j*.5)*pi/2
            vs.append((cx+(w-r)*a+r*cos(q),cz+(d-r)*b+r*sin(q)))
    return vs
def ellipse(axis_origin,r1,r2,U,Vv,n):
    return [axis_origin+U*r1*cos(a)+Vv*r2*sin(a) for a in angles(n)]
def scales(length,w,d,tone,grain,offset):
    # Convex taper, flat centre panels and continuous contrasting side fillets.
    rows=[(0,.73),(2,.91),(5,1.00),(10,1.02),(14,.97),(length*.25,.91),
          (length*.54,.92),(length*.74,.96),(length-16,.92),(length-12,1.00),
          (length-9,1.03),(length-5,1.01),(length-3,.96),(length,.89)]
    def cy(s):return offset*(1.-s/length)**2
    def thick(s):
        for (a,r),(b,t) in zip(rows,rows[1:]):
            if a<=s<=b:return w*(r+(t-r)*(s-a)/(b-a))
        return w*.91
    loops=[[place(s,z+cy(s),x) for x,z in rounded(0,0,w*r,d*r,.48*w*r)] for s,r in rows]
    bark=[grain,grain,D,D,grain,grain,grain,grain,D,D,grain,grain]
    loft('01 | shaped hardwood',loops,[D,G,tone,G,bark,bark,bark,bark,G,tone,G,I,P])
    for side in (-1,1):
        normal=X*side
        for j in (.225,.50,.775):
            s=length*j
            pin('02 | inset brass pins',place(s,cy(s),side*thick(s)),normal,w*.264)
        for j in range(3):
            start=(.150,.36,.55)[j];end=(.44,.64,.84)[j]
            h0=(.36,-.37,.28)[j]*d
            marks=[start]+[s/length for s,k in rows if start<s/length<end]+[end]
            for p in (.25,.50,.75):marks.append(start+(end-start)*p)
            points=[]
            for frac in sorted(set(marks)):
                t=(frac-start)/(end-start);s=length*frac
                z=cy(s)+h0+.52*sin(6*t+j)
                r=.08+.40*sin(pi*t)
                points.append([place(s,z+dd*r,side*(thick(s)+dx)) for dd,dx in [(-1,-.5),(0,.15),(1,-.5)]])
            loft('03 | carved grain',points,A if grain==W else W)


def knife():
    scales(100,10.7,11.4,J,W,1.6)
    # A compact, curved cook's silhouette with a recessed row of dimples.
    rows=[(96,10,-11,.82),(103,11.5,-13,1),(106,12,-25,1),
          (110,12,-31.5,1),(117,12.5,-32.5,1),(150,12.5,-32.5,1),
          (187,12.5,-32.3,1),(205,12,-31,1),(220,11,-28.5,.98),
          (235,9,-24,.87),(247,6,-18,.74),(258,2,-10,.49),
          (263,.1,-6,.34),(265,-1.4,-4.7,.18)]
    strips=[]
    for s,hi,lo,k in rows:
        def split(t):return lo+(hi-lo)*t
        contour=[(0,hi),(3.2*k,split(.976)),(3.7*k,split(.916)),(3.7*k,split(.245)),
                 (2.6*k,split(.127)),(1.4*k,split(.049)),(.48*k,lo)]
        strips.append([place(s,z,x) for x,z in contour]+[place(s,z,-x) for x,z in reversed(contour[1:])])
    cols=[S,H,P,S,P,H,H,H,P,S,P,H,S]
    loft('04 | curved chef profile',strips,[cols]*(len(strips)-1))
    for side in (-1,1):
        n=X*side
        for j in range(7):
            p=place(129+12.2*j,-14+max(0,j-4)*.90,side*3.72)
            loft('05 | scallop stamps',[[p+F*(3.55*r*cos(a)+1.75*r*sin(a))+Z*(5.8*r*sin(a))+n*q
                for a in angles(10)] for r,q in ((1,-.56),(1,.12),(.79,.18),(.65,.26))],[S,S,P])
        wheat('06 | makers seal',place(114,4.3,side*3.8),F,-Z,n,.91,G)
        for j in range(3):
            s=157+j*2.1
            leaf('07 | patina',place(s,5,side*3.73),place(s+5-j,2-j*.9,side*3.73),.25,.105,H if j!=1 else S,n)
        leaf('07 | patina',place(188,2,side*3.71),place(216,1.3,side*3.71),.4,.16,H,n)
    return (0,265,-32.5,12.5)
def radial(points,angle):
    # Match equal-angle samples on the hanging aperture and rounded outline.
    dx,dy=cos(angle),sin(angle);steps=[]
    for (a,b),(c,d) in zip(points,points[1:]+points[:1]):
        u,v=c-a,d-b
        det=dx*v-dy*u
        if abs(det)<1e-7:continue
        t=(a*v-b*u)/det;k=(a*dy-b*dx)/det
        if t>0 and -.00001<=k<=1.00001:steps.append(t)
    return min(steps)
def cleaver():
    scales(144,14.55,16.05,R,D,2.6)
    profile=[(148,-41),(152,-53),(152,-95),(155,-103),(162,-106),(222,-109),
        (279,-111),(339,-109.5),(362,-107),(369,-104),(371,-98),(371,11),
        (368.5,20),(364,27),(356,32),(347,35),(275,38),(196,37),(164,34),
        (156,30),(152,22),(151,15),(148,11)]
    origin=340;rel=[(u-origin,v) for u,v in profile]
    ang=sorted(set([round(atan2(v,u),6) for u,v in rel]+[round(a-pi,6) for a in angles(20)]))
    dirs=[(cos(a),sin(a),radial(rel,a)) for a in ang]
    def outer(x,inset):
        return [place(origin+u*(r-inset),v*(r-inset),x) for u,v,r in dirs]
    def inner(x,r):
        return [place(origin+u*r,v*r,x) for u,v,_ in dirs]
    loft('04 | pierced cookshop profile',
        [outer(-3,0),outer(3,0),outer(5.6,2.5),outer(5.9,4.5),inner(5.9,18.5),inner(5.98,16.6),
         inner(6.10,15),inner(4.8,13.8),inner(-4.8,13.8),inner(-6.1,15),inner(-5.98,16.6),
         inner(-5.9,18.5),outer(-5.9,4.5),outer(-5.6,2.5)],
         [S,H,S,P,S,G,H,I,H,G,S,P,S,H],True)
    # Rounded heel and a warm brass cuff bind the handle to the heel silhouette.
    loops=[ [place(s,z+center,x) for x,z in rounded(0,0,w,h,5)]
            for s,w,h,center in [(139,14,17,-1),(143,15,26,-10),(148,15,32,-16),(151,12,31,-16),(155,8,24,-12)] ]
    loft('05 | brass cuff',loops,[I,G,C,S])
    for side in (-1,1):
        n=X*side
        # Long, two-value graphic silver highlight and a darker rolled border.
        for band,base,inks in [('06 | rolled margin',[(157,-94),(171,-99),(226,-102),(279,-103),(332,-102),(362,-99),(367,-96)],[S,H,P]),
                ('07 | top glint',[(164,25),(200,28),(276,29),(302,28),(327,27),(348,26)],[S,S,H])]:
            loops=[]
            for j,(s,z) in enumerate(base):
                k=.25 if j in (0,len(base)-1) else 1.
                if band.startswith('06'):contour=[(-3.8,-.4),(-3.2,.18),(1.8,.45),(10,.09),(10.3,-.4)]
                else:contour=[(-2.4,-.4),(-2.0,.12),(1.3,.32),(2.5,.12),(2.8,-.4)]
                loops.append([place(s,z+r*k,side*(5.9+dep)) for r,dep in contour])
            loft(band,loops,[[inks[0],inks[1],inks[2],inks[0],P]]*(len(loops)-1))
        # Round maker's mark and two rows of hammered crescents, flush on each side.
        p=place(185,4,side*5.91)
        turn('08 | makers stamp',p,n,F,[(-.3,16.2),(.18,16.3),(.30,15.3),(.34,13.2),(.39,12.6)],
             [S,I,G,S],20)
        wheat('08 | makers stamp',p-F*10+n*.42,F,Z,n,1.07,G)
        for j in range(11):
            x=175+15.7*j;h=-72+2*cos(j*.56)
            for k in range(2):
                q=place(x+6*k,h+k*12,side*5.91)
                leaf('09 | hammered scallops',q-F*4-Z*2,q+F*5+Z*2,2.8,.22,S if k==0 else H,n)
        for j in range(5):
            a=241+j*4.1
            leaf('10 | patina',place(a,-18+j*2,side*5.91),place(a+12,-6+j*1.6,side*5.91),
                 .33,.15,S if j in (1,4) else H,n)
        for j in range(3):
            leaf('10 | patina',place(301+j*4,6-j,side*5.91),place(314+j*4,3-j,side*5.91),.30,.17,H,n)
    return (0,371,-111,38)


def hammer():
    # The barrel keeps its centre and width from the kitchen animation rig.
    origin=place(320)
    def rod(group,levels,inks,n=14):
        loft(group,[ellipse(place(s),r,r*1.01,X,Z,n) for s,r in levels],inks)
    rod('01 | turned maple',[(0,14),(4,18),(8,19),(12,18),(18,16.5),(84,16.5),(91,18),
         (98,18),(103,16),(139,14.1),(200,13.2),(240,15),(250,17),(258,18),(278,17)],
        [I,G,U,G,D,U,G,W,A,A,A,W,C,W])
    for j in range(6):
        z0=16+j*11.5
        loops=[]
        for z,r in [(0,16.6),(1.8,18),(10.0,18),(11.0,16.75)]:
            loops.append([place(z0+z+3.4*sin(a),r*sin(a),r*cos(a)) for a in angles(12)])
        loft('02 | woven handle wrap',loops,[D,U if j%2==0 else W,D])
    for j in range(6):
        a=tau*j/6
        n=X*cos(a)+Z*sin(a)
        q=[place(z)+n*r for z,r in [(104,16),(139,14.1),(200,13.2),(240,15),(249,16.8)]]
        path('03 | maple streaks',q,[.1,.45,.68,.46,.12],W if j%2 else M,n,4)
    rod('04 | flared socket',[(248,16.4),(251,19),(255,19),(261,20),(273,27),(281,27)],
        [I,G,I,S,S])
    turn('05 | coopered ogive',origin,X,Z,[(-75,41),(-72,44),(-55,47),(-44,47),(-28,45),
        (0,47),(28,45),(44,47),(55,47),(72,44),(75,41)],
        [S,W,A,W,W,W,W,A,W,S],16)
    for side in (-1,1):
        n=side*X
        turn('06 | binding hoops',origin,n,Z,[(42,46.7),(45,48.7),(50,49),(56,48.9),(59,48),
            (63,48),(68,50),(70,53),(73,56),(82,56),(86,53),(88 if side<0 else 85,51)],
            [D,G,U,G,D,S,I,G,P,H,P],20)
        # A crosshatched stamped face on one side, a flat opposite face.
        if side>0:
            for j in range(-2,3):
                for k in range(-2,3):
                    if j*j+k*k>5:continue
                    q=origin+n*84.6+F*(16*k)+Z*(16*j)
                    loft('07 | waffle stamp',[[q+n*x+F*a+Z*b for a,b in rounded(0,0,h,h,1.9)]
                        for x,h in [(0,7.6),(2,6.8),(3.4,5.7)]],[S,H])
        else:
            turn('07 | smooth stamp',origin,n,Z,[(87.1,45),(87.75,45),(87.99,40)],[P,H],24)
        for a in angles(8):
            d=Z*sin(a)+F*cos(a)
            turn('08 | studded hoops',origin+n*53+d*48,d,X,[(-2,2.7),(.8,2.7),(1.6,1.8)],G,7)
    for i,a in enumerate(angles(12,pi/12)):
        d=Z*cos(a)+F*sin(a)
        if d.dot(F)<-.72:continue
        path('09 | hoop staves',[origin+X*x+d*h for x,h in [(-43,46),(-28,44.4),(0,46.6),(28,44.4),(43,46)]],
             [.45,.65,.7,.60,.40],D if i%2 else A,d,4)
    for side in (-1,1):
        n=Z*side
        p=origin+n*46.0
        turn('10 | guild medallion',p,n,X,[(-5,17.5),(1.3,18.5),(3,17.5),(3.6,15.6),(3.8,14.6)],[I,G,G,U],16)
        wheat('10 | guild medallion',p+n*4-F*12,F,X,n,1.28,G)
    return (0,376,-56,56)
def ladle():
    # Copper stockpot ladle with a spun, hollow tinned interior. Oval hanging eye.
    turn('01 | oval eye',place(12),Z,X,[(-3,11),(-2,12),(2,12),(3,11),
        (3.1,7),(1.9,6),(-1.9,6),(-3.1,7)],[G,C,G,G,I,I,I,G],20,0,True)
    rows=[(18,6.5),(21,9),(25,10.5),(31,10.5),(34,10),(39,10.4),(48,10.5),
          (89,9.5),(145,9.8),(165,10.6),(172,10.5),(177,10.4),(182,10.5),(188,9)]
    loft('02 | dark walnut',[[place(s,z,x) for x,z in rounded(0,0,r,r,4.7)] for s,r in rows],
        [I,G,J,G,W,A,W,W,A,G,J,G,I])
    for side in (-1,1):
        for s in (53,147):pin('03 | pins',place(s,side*9.9),Z*side,3.1,G)
        for s,r,k in ((51,10.5,1),(88,9.6,0),(145,9.8,1)):
            if s>100:continue
            for d in (-1,1):
                p=[place(s,r*side,d*3.4),place(s+16,(r-.38)*side,d*4),
                   place(s+34,(r-.55)*side,d*3)]
                path('04 | carved grain',p,[.1,.45,.13],D,Z*side,4)
    levels=[(182,0,7.4,7.5),(188,0,8,7.5),(194,0,7,5),(203,0,5,3.4),
            (245,2.0,4.9,3.0),(289,3,6.0,3),(310,3.5,8,3.2),(325,1,12,3.8),
            (334,-11,13,4),(342,-24,9,3)]
    loft('05 | curved neck',[[place(s,h+z,x) for x,z in rounded(0,0,w,d,min(2,d*.6))] for s,h,w,d in levels],
        [G,C,G,P,P,P,C,C,C])
    for side in (-1,1):
        path('06 | traced spine',[place(s,h+(d-.2)*side) for s,h,w,d in levels[3:7]],
             [.15,.73,.67,.1],S,Z*side,5)
    # This is a continuous return profile: no opaque face across the opening.
    p=[(-45,5),(-44,14),(-42,20),(-38,27),(-33,33),(-26,38),(-18,41.5),(-8,43.2),
       (-4.5,44.7),(-2,45),(1.2,45),(3,44.3),(4,43),(4.2,41.6),(3,40.9),(-.7,41),
       (-8,40),(-17,38.2),(-25,34.4),(-31,29.6),(-37,21),(-40.0,12),(-40.8,5)]
    turn('07 | spun copper bowl',place(370),Z,X,p,[C,C,C,C,C,C,C,C,G,G,H,H,P,P,P,P,P,P,S,S,P,P],28)
    for a in angles(12):
        n=X*cos(a)+F*sin(a)
        if n.dot(F)<-.76:continue
        q=place(370)+n*42.1-Z*14
        turn('08 | rim rivets',q,n,Z,[(-2.4,1.65),(.52,1.75),(1.10,1.21)],G,7)
    for side in (-1,1):
        pin('09 | flashing',place(320,5,side*5),Z,1.90)
    return (0,415,-45,11)


tools={'KitchenKnife':knife,'KitchenCleaver':cleaver,'KitchenHammer':hammer,'KitchenLadle':ladle}
# Separate display poses, never baked into the gameplay exports.
def layout(name):
    idx=list(tools).index(name)
    # Flat profiles face the viewer. The stirring bowl faces up.
    top=Matrix(((0,0,1),(0,-1,0),(1,0,0))).to_quaternion()
    bowl=Quaternion(Z,pi)
    q=[top,top,bowl,bowl][idx]
    q=Quaternion(Z,[.105,-.115,-.105,.085][idx])@q
    if idx==2:q=q@Quaternion(F,-.33)
    return V([(-.266,-.140,0),(-.135,-.193,0),(.035,-.188,0),(.270,-.203,0)][idx]),q
def mesh(label,keys,col):
    verts=[];faces=[];pigments=[];smooth=[]
    for g in keys:
        vs,fs,cs,ss=parts[g];base=len(verts)
        verts.extend(vs);faces.extend([tuple(i+base for i in f) for f in fs])
        pigments.extend(cs);smooth.extend(ss)
    data=bpy.data.meshes.new(label)
    data.from_pydata(verts,[],faces)
    palette=list(dict.fromkeys(pigments))
    for c in palette:data.materials.append(material(c))
    for f,c,s in zip(data.polygons,pigments,smooth):
        f.material_index=palette.index(c);f.use_smooth=s
    bm=bmesh.new();bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),label
    assert all(f.calc_area()>1.e-15 for f in bm.faces),label
    bm.to_mesh(data);bm.free();data.update()
    obj=bpy.data.objects.new(label,data);col.objects.link(obj)
    return obj
def bounds(o):
    verts=[o.matrix_world@v.co for v in o.data.vertices]
    return [tuple(round(op(p[k] for p in verts),6) for k in range(3)) for op in (min,max)]
def studio_pose(label,group,vertices):
    at,rot=layout(label)
    rot=rot@group.rotation_euler.to_quaternion()
    group.rotation_euler=rot.to_euler()
    at.z=-min((rot@v).z for v in vertices)
    group.location=at
def build():
    reset()
    scene=bpy.context.scene
    scene.name='Hearth and sheaf | tavern kitchen'
    answer={}
    for label,fn in tools.items():
        parts.clear()
        contract=fn()
        col=bpy.data.collections.new(label);scene.collection.children.link(col)
        holder=bpy.data.objects.new(label+' | display',None);col.objects.link(holder)
        holder.empty_display_size=.018
        for g in parts:
            part=mesh(g,[g],col);part.parent=holder
        ob=mesh(label,parts,col)
        bpy.context.view_layer.update()
        expected=bounds(ob);answer[label]=expected
        lo,hi=expected
        assert abs(hi[1])<.0005 and abs(lo[1]+contract[1]*.001)<.0006,(label,expected,contract)
        assert max(abs(lo[2]-.001*contract[2]),abs(hi[2]-.001*contract[3]))<.002,(label,expected,contract)
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True);bpy.context.view_layer.objects.active=ob
        if '--layout-only' not in sys.argv:
            bpy.ops.export_scene.fbx(filepath=str(ART/(label+'.fbx')),check_existing=False,
            use_selection=True,object_types={'MESH'},global_scale=1.0,
            apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',
            use_space_transform=True,bake_space_transform=True,use_triangles=True,add_leaf_bones=False,bake_anim=False)
        studio_pose(label,holder,[v.co for v in ob.data.vertices])
        baked=ob.data
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.meshes.remove(baked)
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active
                sp.shading.type='SOLID';sp.shading.color_type='MATERIAL'
                sp.shading.show_cavity=True;sp.shading.cavity_type='WORLD'
                sp.overlay.show_overlays=False
                sp.region_3d.view_distance=.84
                sp.region_3d.view_location=(0,0,.020)
                sp.region_3d.view_rotation=Quaternion(X,.18)
                sp.region_3d.view_perspective='ORTHO'
    bpy.ops.wm.save_as_mainfile(filepath=str(HERE/'KitchenUtensils.blend'),check_existing=False,compress=True)
    return answer
def verify(expected):
    reset()
    artifacts={}
    for label,desired in expected.items():
        bpy.ops.import_scene.fbx(filepath=str(ART/(label+'.fbx')),use_anim=False,use_image_search=False,
                               mtl_name_collision_mode='REFERENCE_EXISTING')
        ob,=bpy.context.selected_objects
        assert ob.name==label and ob.type=='MESH' and ob.location.length<.00001
        actual=bounds(ob)
        assert all(abs(a-b)<.00001 for r,s in zip(actual,desired) for a,b in zip(r,s)),(actual,desired)
        assert all(len(face.vertices)==3 for face in ob.data.polygons)
        assert all(len(m.name.split('.')[0].split('_')[-1])==6 for m in ob.data.materials)
        print('VERIFIED',label,actual,len(ob.data.polygons),'triangles',len(ob.data.materials),'slots',flush=True)
        artifacts[label]=ob
    return artifacts
def studio(artifacts):
    for label,ob in artifacts.items():
        for slot in ob.material_slots:
            key=slot.material.name.split('_')[1];slot.material=material(key)
        studio_pose(label,ob,[v.co for v in ob.data.vertices])
    scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.device='CPU'
    scene.cycles.samples=8;scene.cycles.max_bounces=3;scene.cycles.use_denoising=True
    scene.render.resolution_x=1592;scene.render.resolution_y=1140;scene.render.resolution_percentage=100
    scene.world=bpy.data.worlds.new('Cloudy afternoon');scene.world.color=(.30,.36,.45)
    bpy.ops.mesh.primitive_plane_add(size=20,location=(0,0,-.00007))
    m=bpy.data.materials.new('Smoked basalt');m.diffuse_color=rgb('273039')
    m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=m.diffuse_color
    bpy.context.object.data.materials.append(m)
    target=V((-.007,-.004,.019))
    bpy.ops.object.camera_add(location=(.020,-.43,1.64));cam=scene.camera=bpy.context.object
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO';cam.data.ortho_scale=.708
    for pos,energy,col,size in [((-.48,.35,.79),13,(1,.85,.66),.50),((.53,.42,.58),9,(.75,.89,1),.38),
                                ((-.08,-.47,.68),5,(1,.91,.84),.56)]:
        bpy.ops.object.light_add(type='AREA',location=pos);l=bpy.context.object
        l.rotation_euler=(target-l.location).to_track_quat('-Z','Y').to_euler()
        l.data.energy=energy;l.data.color=col;l.data.size=size
    scene.render.filepath=str(HERE/'KitchenUtensils.png')
    bpy.ops.render.render(write_still=True)
if '--layout-only' in sys.argv:
    studio(verify(build()))
elif '--render-only' in sys.argv:
    reset();objects={}
    for label in tools:
        bpy.ops.import_scene.fbx(filepath=str(ART/(label+'.fbx')),use_anim=False,use_image_search=False,
                                  mtl_name_collision_mode='REFERENCE_EXISTING')
        ob,=bpy.context.selected_objects
        print('Studio pose',label,ob.rotation_euler,ob.scale,flush=True)
        objects[label]=ob
    studio(objects)
else:
    objects=verify(build())
    if '--preview' in sys.argv:studio(objects)
