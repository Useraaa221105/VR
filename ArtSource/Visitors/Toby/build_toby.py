"""Toby, a little tavern runner. One original Blender character in metric units.
    blender -b --factory-startup --python-exit-code 1 -P build_toby.py -- --preview
Forward -Y maps to the tavern's +Z. Neutral is the serving pose. Rotate arms
around X to relax, hide TrayPivot, and parent only in-game soup to CarrySocket.
"""
import bpy, bmesh, sys, tempfile
from pathlib import Path
from math import sin, cos, pi, tau, sqrt, exp, atan2
from mathutils import Vector as V, Quaternion

if not bpy.app.background:
    raise RuntimeError("This script needs a new Blender --background process.")
here=Path(__file__).resolve().parent
art=here.parents[2]/"Assets/Game/Tavern/Art/Visitors/Toby/Resources/PodzVisitorArt"
art.mkdir(parents=True,exist_ok=True)
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
# sRGB artist palette, encoded in names for the tavern's lit material pass.
palette={
 'skin':('EDAA76',0,.67),'blush':('D57B53',0,.68),'freckle':('A35433',0,.74),
 'ink':('392127',0,.75),'ivory':('FFF1CF',0,.63),'iris':('3C9879',.13,.32),
 'curl':('934026',0,.68),'copper':('BC5826',0,.59),'ginger':('DF7634',0,.56),
 'wine':('9F3336',0,.74),'cloth':('EDD39E',0,.78),'night':('30343E',0,.84),
 'brass':('AC692F',.50,.40),'gold':('F9C465',.51,.30),'green':('36825A',0,.72),
 'leather':('633931',0,.74),'oak':('93502A',0,.69),'pine':('1D503E',0,.76),
 'stitch':('96BA64',0,.72),'cherry':('D95943',0,.71)
}
def rgb(h):
    def linear(v):
        c=int(v,16)/255
        return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    return tuple(linear(h[i:i+2]) for i in (0,2,4))+(1,)
def mat(k):
    if k in mats:return mats[k]
    h,metal,rough=palette[k]
    m=bpy.data.materials.new('Toby_'+k.capitalize()+'_'+h)
    m.diffuse_color=rgb(h)
    m.metallic,m.roughness=metal,rough
    if not m.node_tree:m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF')
    for a,b in [('Base Color',rgb(h)),('Metallic',metal),('Roughness',rough)]:
        p.inputs[a].default_value=b
    mats[k]=m
    return m
def reset():
    global parts,mats
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    bpy.context.scene.unit_settings.system='METRIC'
    parts,mats={},{}
def section(name,z=0):
    global key,delta
    key=name
    delta=Z*z
def put(vertices,faces,c,smooth=False):
    vv,ff,cc,ss=parts.setdefault(key,([],[],[],[]))
    b=len(vv)
    vv.extend([V(v)+delta for v in vertices])
    ff.extend([tuple(i+b for i in f) for f in faces])
    cc.extend([c]*len(faces) if isinstance(c,str) else c)
    ss.extend([smooth]*len(faces))
def rail(rings,c,smooth=True,caps=True,closed=False):
    n=len(rings[0])
    faces=[];colors=[]
    for j in range(len(rings)-1+int(closed)):
        l,u=j*n,((j+1)%len(rings))*n
        color=c if isinstance(c,str) else c[j]
        for k in range(n):
            a=(k+1)%n
            faces.append((l+k,l+a,u+a,u+k))
            colors.append(color if isinstance(color,str) else color[k])
    if caps and not closed:
        faces.extend([list(reversed(range(n))),list(range((len(rings)-1)*n,len(rings)*n))])
        colors.extend([colors[0],colors[-1]])
    put([v for ring in rings for v in ring],faces,colors,smooth)
def angles(n):
    return [tau*i/n for i in range(n)]
def shape(rows,c,n=16,smooth=True,edit=None):
    rings=[]
    for j,(z,x,y,w,d) in enumerate(rows):
        r=[]
        for a in angles(n):
            q=V((x+w*sin(a),y-d*cos(a),z))
            r.append(edit(q,j,a) if edit else q)
        rings.append(r)
    rail(rings,c,smooth)
def ball(p,r,c,n=10,h=6,basis=(X,Y,Z),smooth=True):
    if isinstance(r,(float,int)):r=(r,r,r)
    a,b,t=basis
    rings=[]
    for k in range(h+1):
        f=(k/h-.5)*(pi-.11)
        rings.append([V(p)+t*r[2]*sin(f)+(a*r[0]*cos(i)+b*r[1]*sin(i))*cos(f) for i in angles(n)])
    rail(rings,c,smooth)
def cord(pts,r,c,n=7,ref=X,ratio=1,smooth=True,loop=False):
    pts=[V(p) for p in pts];rings=[]
    r=[r]*len(pts) if isinstance(r,(float,int)) else r
    for j,p in enumerate(pts):
        d=(pts[(j+1)%len(pts)]-pts[j-1]) if loop else pts[min(j+1,len(pts)-1)]-pts[max(j-1,0)]
        d.normalize()
        u=d.cross(ref)
        if u.length<.01:u=d.cross(Y if abs(d.y)<.8 else Z)
        u.normalize()
        v=u.cross(d)
        if j and v.dot(last)<0:v,u=-v,-u
        last=v
        rings.append([p+r[j]*(v*cos(a)+u*ratio*sin(a)) for a in angles(n)])
    rail(rings,c,smooth,not loop,loop)
def bez(pts,n=7):
    q=[V(p) for p in pts];res=[]
    for i in range(n):
        t=i/(n-1);b=q
        while len(b)>1:b=[p.lerp(v,t) for p,v in zip(b,b[1:])]
        res.append(b[0])
    return res
def arc(pts,r,c,n=6,k=6,ref=X,ratio=1):
    cord(bez(pts,n),r,c,k,ref,ratio)
def jewel(p,w,h,d,c,ex=X,ez=Z):
    p=V(p);f=ex.cross(ez).normalized()
    a=[p+v for v in (ex*w,ez*h,-ex*w,-ez*h)]
    b=[p+v*.49+f*d*.77 for v in (ex*w,ez*h,-ex*w,-ez*h)]
    rail([[x-f*d*.31 for x in a],a,b,[p+(x-p)*.39+f*d*.68 for x in b]],c,False)
def oval(p,rx,rz,wire,c,ex=X,ez=Z,n=13):
    f=ex.cross(ez).normalized()
    cord([V(p)+ex*rx*cos(a)+ez*rz*sin(a) for a in angles(n)],wire,c,5,f,1,True,True)
def leaf(a,b,w,c,norm=-Y,vein=None):
    a,b=V(a),V(b);d=b-a
    side=d.cross(norm).normalized()
    up=side.cross(d).normalized()
    p=a+d*.44
    v=[a,p+side*w,b,p-side*w,p+up*w*.43,p-up*w*.17]
    f=[(i,(i+1)%4,4) for i in range(4)]+[((i+1)%4,i,5) for i in range(4)]
    put(v,f,c)
    if vein:cord([a,p+up*w*.47,b],[w*.095,w*.07,.00025],vein,4,side)
def edge(a,b,w,h,c,ax=X,ay=Y):
    d=V(b)-V(a)
    rail([[V(p)+ax*w*i+ay*h*j for i,j in ((1,1),(-1,1),(-1,-1),(1,-1))] for p in (a,b)],c,False)


# A continuous jaw, soft round cheeks and shallow eye sockets.
profile=[
 (.882,.022,-.074,.035),(.892,.052,-.057,.068),(.908,.079,-.036,.094),
 (.932,.104,-.022,.112),(.955,.123,-.012,.129),(.972,.129,-.010,.131),
 (.987,.127,-.009,.131),(1.001,.126,-.008,.131),(1.020,.125,-.007,.132),
 (1.037,.126,-.005,.133),(1.062,.130,-.003,.139),(1.083,.132,-.001,.142),
 (1.117,.129,.003,.138),(1.150,.112,.010,.117),(1.176,.082,.012,.099),
 (1.190,.034,.014,.050)]
def sculpt(p,j,a):
    x,y,z=p
    def spot(cx,cz,w,h):return exp(-((abs(x)-cx)/w)**2-((z-cz)/h)**2)
    if cos(a)>0:
        y-=.008*spot(.073,.973,.028,.022)+.004*spot(0,.931,.050,.017)
        y+=.006*spot(.052,1.012,.032,.018)
        y-=.004*spot(.058,1.049,.035,.016)
    return V((x,y,z))
def face_at(x,z,pad=.002):
    for j in range(len(profile)-1):
        lo,hi=profile[j:j+2]
        if lo[0]<=z<=hi[0]:
            t=(z-lo[0])/(hi[0]-lo[0])
            _,w,y,d=[a+(b-a)*t for a,b in zip(lo,hi)]
            a=atan2(x/w,sqrt(max(0,1-(x/w)**2)))
            return sculpt((x,y-d*cos(a)-pad,z),j,a)
    raise ValueError(z)
def head():
    section('Head / apple cheeks')
    shape([(z,0,y,w,d) for z,w,y,d in profile],'skin',32,True,sculpt)
    # A tilted button nose, rose-tinted nostrils and freckles on both sides.
    shape([(.958,0,-.137,.009,.008),(.964,0,-.147,.020,.014),
           (.974,0,-.153,.024,.022),(.984,0,-.150,.020,.020),
           (.995,0,-.139,.013,.013),(1.018,0,-.132,.012,.011),
           (1.032,0,-.129,.014,.007)],['skin','blush','blush','skin','skin','skin'],14)
    for s in (-1,1):
        ball((s*.018,-.149,.970),(.010,.010,.007),'skin',8,4)
        ball((s*.015,-.157,.965),(.004,.002,.002),'freckle',7,3)
        freckles=[(.046,.973,.0026),(.060,.977,.0022),(.055,.968,.0016),
            (.067,.966,.0026),(.079,.973,.0023),(.070,.980,.0016),(.086,.965,.0017)]
        for x,z,r in freckles:
            ball(face_at(s*x,z,.001),(r,r*.73,r),'freckle',6,3)
        # Small, rounded river-folk ears.
        rim=[(.111,-.030,1.027),(.132,-.034,1.039),(.153,-.019,1.040),
             (.169,-.007,1.048),(.164,-.005,1.021),(.158,-.007,1.002),
             (.148,-.011,.978),(.133,-.021,.962),(.119,-.028,.961),(.109,-.032,.977)]
        ctr=V((s*.138,-.025,1.005));q=[V((x*s,y,z)) for x,y,z in rim]
        rail([[p.lerp(ctr,.49)+Y*.034 for p in q],[p+Y*.006 for p in q],
              [p.lerp(ctr,.12)-Y*.006 for p in q],[p.lerp(ctr,.42)-Y*.007 for p in q],
              [p.lerp(ctr,.82)+Y*.004 for p in q]],['skin','skin','skin','blush'],True)
        arc([(s*.123,-.039,.981),(s*.142,-.036,1.012),(s*.152,-.016,1.021)],
            [.001,.003,.003,.003,.002,.0003],'skin',6,5,Z)
    section('FaceSmile / grin')
    # Lifted smile with sculpted lip and a slim glimpse of teeth.
    p=[(-.046,.948),(-.034,.941),(-.017,.938),(.0,.936),(.020,.939),(.036,.944),(.046,.952)]
    q=[(-.046,.948),(-.034,.936),(-.017,.928),(.0,.926),(.020,.930),(.036,.939),(.046,.952)]
    def lip(row,d):return [face_at(x,z,d) for x,z in row]
    rail([lip(p,.0005)+lip(q[::-1],.0003),lip(p,.0038)+lip(q[::-1],.0037)],'ink',False)
    cord(lip(p,.004),[.0002,.0007,.0013,.0017,.0012,.0008,.0002],'ivory',5,Z)
    cord(lip(q,.0032),[.0002,.0014,.0028,.003,.0024,.001,.0002],'blush',6,Z)
    for s in (-1,1):
        spot=face_at(.045*s,.950+.002*s,.001)
        ball(spot,(.0034,.002,.003),'freckle',7,3)
    section('FaceSmile / bright eyes')
    for s in (-1,1):
        def eye(dx,dz,d):
            return face_at(s*(.054+dx),1.012+dz+dx*.053,d)
        outline=[(-.036,-.003),(-.031,.009),(-.022,.017),(-.010,.021),
            (.005,.022),(.018,.019),(.030,.010),(.036,-.002),(.029,-.010),
            (.017,-.015),(.002,-.017),(-.011,-.016),(-.025,-.011)]
        rail([[eye(x*t,z*t,h) for x,z in outline] for t,h in [(1,-.003),(1,.002),(.70,.007),(.34,.009),(.06,.009)]],'ivory')
        ep=eye(-.001,.001,.009)
        a=V((s*.91,.416,.043)).normalized();front=a.cross(Z).normalized()*s
        for radius,height,c in [(.018,.0003,'ink'),(.0154,.0018,'iris'),(.0102,.003,'ink')]:
            ball(ep+front*height,(radius,.0021,radius*1.055),c,13,4,(a,-front,Z))
        ball(ep+a*(.004*s)+front*.0055+Z*.006,.004,'ivory',7,4)
        ball(ep-a*(.004*s)+front*.005-Z*.005,.0015,'ivory',6,3)
        cord([eye(x,z,.004) for x,z in outline[:8]+[(.040,-.004)]],
             [.0006,.0017,.0027,.0032,.0037,.004,.0035,.0026,.0004],'ink',6,Z)
        cord([eye(x,z,.003) for x,z in outline[7:]+[outline[0]]],
             [.0019,.0012,.001,.001,.0007,.0006,.0002],'freckle',5,Z)
        arc([eye(-.038,.036,.004),eye(-.017,.050,.006),
             eye(.013,.053,.005),eye(.038,.035,.003)],
            [.002,.005,.006,.0064,.006,.004,.002,.0005],'curl',8,7,Z,.70)


def leisure_faces():
    # The original cheeks and freckles are shared. Eyes, brow direction and mouth
    # are posed together, with no black overlays left behind on the skin.
    for read in (True,False):
        section(('FaceRead' if read else 'FaceWarm')+' / eyes, brows and lips')
        for s in (-1,1):
            def eye(x,z,pad=.003):
                return face_at(s*(.054+x),1.012+z+x*.035,pad)
            if read:
                # Half-lowered lid and a gaze directed at the lower inside edge.
                outline=[(-.034,-.005),(-.025,.006),(-.012,.009),(.005,.010),
                    (.018,.009),(.031,.005),(.036,-.005),(.024,-.011),
                    (.006,-.016),(-.010,-.016),(-.026,-.013)]
                rail([[eye(x*f,z*f,d) for x,z in outline] for f,d in
                    ((.97,-.003),(1,.003),(.78,.006),(.44,.009))],'ivory')
                dot=eye(-.006,-.006,.011)
                ex=V((s*.91,.416,.043)).normalized()
                face=ex.cross(Z).normalized()*s
                ball(dot,(.010,.003,.009),'iris',12,4,(ex,-face,Z))
                ball(dot+face*.003,(.006,.0025,.006),'ink',10,4,(ex,-face,Z))
                ball(dot+face*.005+Z*.002+X*.003,.0022,'ivory',7,3)
                cord([eye(x,z,.005) for x,z in outline[:7]],
                    [.0004,.0013,.0020,.0024,.0031,.0020,.0005],'ink',6,Z)
                arc([eye(-.035,.026,.005),eye(-.015,.032,.007),
                       eye(.005,.047,.006),eye(.039,.046,.002)],
                    [.002,.0048,.0055,.0058,.0053,.0031,.0015,.0005],'curl',8,7,Z,.64)
                cord([eye(x,z,.003) for x,z in ((-.026,-.014),(-.010,-.018),(.013,-.018),(.032,-.012))],
                    [.0005,.0009,.0008,.00025],'blush',5,Z)
            else:
                # An amber, comfortable squint; relaxed upper brows at the fire.
                arc([eye(-.035,-.003,.002),eye(-.016,.009,.004),
                     eye(.010,.013,.007),eye(.035,-.006,.002)],
                    [.0006,.0014,.0024,.0024,.0024,.0015,.00045],'freckle',7,6,Z)
                arc([eye(-.032,.026,.004),eye(-.010,.043,.004),
                     eye(.016,.043,.005),eye(.034,.026,.002)],
                    [.001,.0026,.004,.0045,.0037,.002,.0007],'copper',7,6,Z,.67)
        if read:
            lip=[face_at(x,z,d) for x,z,d in ((-.032,.938,.002),(-.018,.936,.004),
                (-.006,.937,.0045),(.007,.937,.0045),(.021,.936,.004),(.035,.936,.001))]
            cord(lip,[.0004,.00105,.0018,.0017,.0014,.0004],'ink',6,Z)
            cord([p-Z*.003+Y*.001 for p in lip[1:-1]],
                [.0003,.00145,.0016,.0004],'blush',5,Z)
        else:
            oval(face_at(0,.935,.004),.012,.006,.0029,'blush',X,Z,12)
            ball(face_at(0,.935,.0045),(.010,.003,.0052),'ink',11,5)


def hair():
    section('Head / auburn ringlets')
    # Behind the ears the cropped curls tuck into a close coif.
    rings=[]
    for t in (0,.18,.40,.60,.80,.94,.998):
        row=[]
        for a in angles(28):
            z=1.012+.096*cos(a)+.009*sin(5*a)
            phi=atan2(z-1.043,.134)*(1-t)+pi*.5*t
            row.append((.142*sin(a)*cos(phi),.005-.157*cos(a)*cos(phi),1.043+.157*sin(phi)))
        rings.append(row)
    rail(rings,'curl')
    for i in range(-5,6):
        a=i*.271
        p=V((sin(a),cos(a),0));q=V((cos(a),-sin(a),0))
        dz=.053*(abs(i)/6)**3
        path=bez([p*.098+Z*1.119,p*.173+Z*1.062+q*.012,p*.150+Z*(.923+dz),
                  p*.124+Z*(.875+dz)+q*.041,p*.106+Z*(.936+dz)+q*.034],9)
        r=[.013,.024,.030,.030,.027,.024,.020,.016,.003]
        cord(path,r,'copper' if i%3 else 'curl',7,q,.87)
        cord([p*w*.86+v for v,w in zip(path,r)],
             [.0007,.001,.002,.003,.003,.002,.002,.001,.0003],'ginger',4,q)
    # Overlapping, swept front locks, leaving the smile and brows easy to read.
    for i in (-3,-2,-1,0,1,2,3):
        a=i*.357;u=V((sin(a),-cos(a),0));v=V((cos(a),sin(a),0))
        down=.016*abs(i)/3
        path=bez([u*.106-v*.043+Z*1.160,u*.137-v*.051+Z*1.138,
                   u*.149-v*.021+Z*(1.084-down),u*.139+v*.035+Z*(1.068-down),
                   u*.131+v*.028+Z*(1.101-down)],9)
        r=[.022,.028,.032,.031,.027,.022,.016,.010,.001]
        cord(path,r,'copper' if i%3 else 'ginger',8,v,.70)
        cord([u*w*.68+t for t,w in zip(path,r)],
             [.001,.001,.002,.003,.003,.002,.002,.001,.0002],'ginger' if i%3 else 'copper',4,v)
    for s in (-1,1):
        path=bez([(s*.095,-.052,1.142),(s*.156,-.082,1.128),(s*.145,-.083,1.039),
                   (s*.115,-.065,.983),(s*.118,-.095,1.010)],9)
        cord(path,[.025,.029,.031,.031,.026,.020,.013,.007,.001],'copper',8,X,.94)
        cord([p+V((s*.004,-.022*(1-j/10),0)) for j,p in enumerate(path)],.0023,'ginger',4,Z)
    section('Head / soft cap')
    # A slouch cap with a rolling brim, tailored seams and stitched barley insignia.
    levels=[(1.098,0,.004,.145,.156),(1.106,0,.002,.151,.161),
            (1.129,0,.0,.158,.171),(1.139,-.001,.0,.158,.172),
            (1.146,-.005,.002,.162,.174),(1.158,-.013,.010,.176,.173),
            (1.188,-.022,.022,.178,.163),(1.222,-.034,.028,.150,.132),
            (1.241,-.040,.028,.108,.092),(1.249,-.039,.023,.042,.036),
            (1.2495,-.038,.024,.018,.018)]
    def hat(q,j,a):
        q.z+=(.012*sin(a-.74)-.007*cos(a*2))*(1-j/11.0)
        q.z+=.012*cos(a)*max(0,1-j/4)
        if j in (5,6,7):
            q.x+=.0045*sin(a)*sin(8*a);q.y-=.0045*cos(a)*sin(8*a)
        return q
    shape(levels,['pine','pine','gold','pine','green','green','green','green','green','pine'],32,True,hat)
    for i in range(8):
        a=i*pi/4
        path=[hat(V((x+(w+.002)*sin(a),y-(h+.002)*cos(a),z)),j,a) for j,(z,x,y,w,h) in enumerate(levels) if j>=4]
        cord(path,.0021,'pine',5,V((cos(a),sin(a),0)))
    ball((-.039,.024,1.250),(.021,.020,.009),'gold',10,4)
    # Two sprays form a little wheat badge, visibly repeated on the apron.
    p=V((.064,-.164,1.139));unit=V((.91,.42,.0));up=V((-.13,.32,.935))
    for s in (-1,1):
        twig=[p+up*t+unit*s*(t*.53+.002) for t in (0,.016,.033,.051,.065)]
        cord(twig,[.0026,.0023,.002,.0018,.0008],'gold',5,unit)
        for j in (1,2,3):
            q=twig[j]
            leaf(q,q+up*.013+unit*s*.015,.005,'gold',V((.40,-.93,.08)))
            leaf(q,q+up*.014-unit*s*.005,.004,'gold',V((.40,-.93,.08)))
    jewel(p-Y*.002,.011,.013,.006,'brass',unit,up)
    jewel(p-Y*.006,.006,.009,.005,'wine',unit,up)


def body():
    section('Body / waistcoat')
    shape([(.366,0,.002,.102,.085),(.401,0,.002,.133,.113),(.443,0,.002,.143,.121),
         (.50,0,.004,.144,.121),(.56,0,.0,.137,.115)],'night',20)
    levels=[(.472,0,0,.152,.133),(.486,0,0,.154,.136),(.535,0,0,.152,.134),
            (.610,0,-.006,.148,.132),(.678,0,-.007,.157,.136),(.739,0,-.006,.165,.132),
            (.792,0,0,.169,.117),(.826,0,.002,.151,.105),(.844,0,.003,.115,.085),
            (.862,0,.0,.077,.062)]
    shape(levels,['pine','green','green','green','green','green','green','pine','pine'],26)
    def surface(x,z,p=.003):
        for a,b in zip(levels,levels[1:]):
            if a[0]<=z<=b[0]:
                t=(z-a[0])/(b[0]-a[0]);_,_,y,w,h=[m+t*(n-m) for m,n in zip(a,b)]
                return V((x,y-h*sqrt(max(.0,1-(x/w)**2))-p,z))
        raise ValueError((x,z))
    # Rows for a curved top panel. The vest is open over an ivory cotton shirt.
    def panel(strip,c):
        rings=[]
        for z,l,r in strip:
            rings.append([surface(l+(r-l)*t,z,.008) for t in (0,.25,.5,.75,1)]+
                         [surface(l+(r-l)*t,z,-.005) for t in (1,.75,.5,.25,0)])
        rail(rings,c,False)
    panel([(.654,-.006,.006),(.678,-.020,.020),(.74,-.040,.040),
           (.792,-.060,.060),(.826,-.071,.071),(.848,-.069,.069)],'ivory')
    for s in (-1,1):
        strip=[(.649,.0005,.027),(.678,.015,.049),(.739,.039,.087),
               (.762,.048,.092),(.772,.050,.076),(.781,.055,.107),
               (.792,.057,.107),(.826,.068,.098),(.844,.062,.083)]
        panel([(z,s*l,s*r) for z,l,r in strip],'pine')
        cord([surface(s*r,z,.010) for z,l,r in strip],.0033,'gold',5,X)
        for j in range(3):
            p=surface(s*.051,.584+j*.049,.011)
            ball(p,(.010,.006,.010),'brass',8,4)
            ball(p-Y*.004,(.006,.004,.006),'gold',7,3)
    shape([(.813,0,-.005,.068,.066),(.848,0,-.005,.065,.061),(.901,0,-.003,.064,.063),
           (.953,0,-.005,.084,.071)],'skin',14)
    shape([(.820,0,-.005,.109,.108),(.833,0,-.005,.109,.108),(.854,0,-.006,.081,.079),
           (.866,0,-.008,.081,.080),(.872,0,-.010,.077,.076)],
          ['cloth','ivory','ivory','cloth'],18)
    # Wine-red tie, brass knot.
    for s in (-1,1):
        p=V((0,-.125,.812))
        cord([p,p+X*s*.031,p+X*s*.059+Z*.006,p+X*s*.070+Z*.007],
             [.015,.020,.032,.028],['wine','wine','cherry'],8,Z,.63)
        arc([p+X*s*.019-Y*.011,p+X*s*.041-Y*.017-Z*.006,p+X*s*.063-Y*.017-Z*.009],
            [.001,.002,.002,.002,.001,.0004],'cherry',6,4,Z)
    ball((0,-.138,.812),(.021,.018,.021),'wine',9,5)
    ball((0,-.154,.812),(.011,.005,.011),'gold',8,4)
    for j in range(2):
        ball(surface(0,.719+j*.039,.011),.005,'brass',7,3)
    section('Body / apron')
    shape([(.486,0,-.002,.156,.139),(.497,0,-.003,.157,.140),(.533,0,-.003,.158,.139),
           (.542,0,-.003,.156,.139)],['oak','leather','oak'],24)
    # Pleats, contrasting woven borders, central ticket pocket.
    def apron_point(t,z,shift=0):
        w=.144+(.54-z)*.142
        x=t*w
        y=-.147-(.54-z)*.168+.056*t*t+.004*sin(t*4*pi)*(.546-z)*5
        return V((x,y-shift,z+.003*cos(t*3*pi)))
    def cloth(t0,t1,z0,z1,c,shift=0,n=18):
        rows=[]
        for j in range(4):
            z=z0+(z1-z0)*j/3
            path=[apron_point(t0+(t1-t0)*i/n,z,shift) for i in range(n+1)]
            rows.append(path+[q+Y*.006 for q in reversed(path)])
        rail(rows,c,False)
    cloth(-1,1,.341,.533,'cloth')
    cloth(-1,1,.508,.536,'ivory',.003)
    for s in (-1,1):
        for t0,t1 in ((.75,.77),(.835,.895)):
            cloth(s*t0,s*t1,.342,.511,'wine',.002,2)
    for z in (.350,.362):
        cord([apron_point(-1+i/9,z,.002) for i in range(19)],.0019,'wine',5,Z)
    # Tickets and miniature spoon tucked inside, not loose geometry.
    for j in range(2):
        center=V((.027+j*.015,-.158-j*.003,.480+j*.012))
        edge(center,center+V((.009+j*.003,-.003,.067)),.018,.0014,'ivory')
        edge(center+V((-.007,-.003,.054)),center+V((.020,-.003,.054)),.0012,.001,'wine',Z,Y)
    cord([(-.017,-.161,.464),(-.064,-.154,.545)],.005,'brass',7,X)
    ball((-.073,-.152,.558),(.015,.006,.022),'gold',9,5)
    cloth(-.43,.43,.391,.492,'ivory',.012)
    cloth(-.43,.43,.480,.490,'green',.015)
    for s in (-1,1):
        ball(apron_point(s*.383,.482,.018),.004,'brass',6,3)
        a=apron_point(0,.405,.018);b=apron_point(s*.151,.458,.018)
        cord([a,b],.0022,'brass',5,X)
        for j in range(3):
            p=a.lerp(b,.24+.24*j)
            leaf(p,p+V((s*.014,-.001,.012)),.004,'brass')
            leaf(p,p+V((-s*.004,-.001,.014)),.0037,'brass')
    # Apron ties at the back.
    for s in (-1,1):
        path=bez([(0,.141,.516),(s*.102,.157,.566),(s*.092,.155,.486),(0,.141,.51)],9)
        cord(path,.011,'cloth',6,Z,.56)
        cord([(0,.141,.517),(s*.025,.134,.472),(s*.042,.120,.391+s*.02)],[.014,.016,.019],'cloth',6,X,.45)
    ball((0,.147,.512),(.025,.020,.021),'ivory',8,4)

def legs():
    for s in (-1,1):
        section(('LegL' if s>0 else 'LegR')+' / breeches and shoes')
        x=s*.074
        shape([(.235,x,-.003,.047,.057),(.252,x,-.006,.060,.069),
               (.275,x,-.005,.065,.071),(.317,x,.001,.072,.080),(.386,x,.003,.075,.085),
               (.433,x,.001,.069,.076),(.455,x,.002,.055,.061)],'night',14)
        section(('ShinL' if s>0 else 'ShinR')+' / cuff and boot')
        shape([(.153,x,.0,.051,.060),(.212,x,.0,.056,.068),(.245,x,-.006,.059,.067),
               (.266,x,-.006,.060,.068),(.286,x,-.006,.050,.055)],'night',14)
        # Rolled cuff and a shaped leather shoe with a broad, curved welt.
        shape([(.192,x,.001,.063,.074),(.202,x,.001,.065,.076),(.228,x,.0,.064,.076),
               (.235,x,.0,.064,.075),(.244,x,.0,.061,.072)],['pine','green','stitch','pine'],14)
        def row(z,cy,w,d):return (z,x-s*cy*.11,cy,w,d)
        shape([row(0,-.039,.067,.109),row(.008,-.039,.071,.113),
               row(.020,-.039,.072,.115),row(.028,-.040,.071,.114),row(.041,-.041,.069,.112),
               row(.061,-.041,.070,.109),row(.077,-.035,.067,.102),row(.090,-.022,.061,.088),
               row(.113,-.002,.054,.064),row(.148,.002,.055,.063),row(.187,.001,.058,.069),
               row(.202,.001,.061,.069)],['ink','ink','brass','oak','oak','oak','oak','leather','leather','leather','oak'],16)
        shape([row(.108,-.003,.059,.070),row(.117,-.002,.061,.071),
               row(.145,-.002,.061,.071),row(.154,-.001,.058,.067)],
              ['oak','oak','brass'],14)
        c=V((x+s*.006,-.075,.129))
        for k in (-1,1):
            edge(c+Z*.015*k-X*.021,c+Z*.015*k+X*.021,.003,.003,'gold',Z,Y)
            edge(c+X*.021*k-Z*.015,c+X*.021*k+Z*.015,.003,.003,'gold',X,Y)
        edge(c-X*.021-Y*.004,c+X*.005-Y*.004,.0025,.003,'gold',Z,Y)
        for j in range(5):
            a=(j-2)*.31
            ball((x+s*.006+.069*sin(a),-.040-.112*cos(a),.036),(.0036,.0022,.0017),'cloth',6,3)


def arms():
    for s in (-1,1):
        section(('ArmL' if s>0 else 'ArmR')+' / rolled sleeve and hand')
        o=V((s*.158,-.008,.807));e=V((s*.185,-.146,.685))
        w=V((s*.175,-.293,.859))
        d=e-o
        # Gathered sleeves. Shoulder profile remains rounded as the arms drop.
        ball(o,(.062,.060,.063),'ivory',12,6)
        cord([o+d*t for t in (-.03,.20,.38,.66,.81,.92,1.07)],
             [.060,.068,.067,.058,.055,.052,.045],['ivory','ivory','cloth','ivory','ivory','cloth'],13,X)
        ball(e,(.050,.051,.050),'cloth',11,5)
        section(('ForearmL' if s>0 else 'ForearmR')+' / folded forearm')
        d=w-e
        cord([e+d*t for t in (0,.10,.22,.27,.33,.41,.48,.53,.65,.86,1.00,1.06)],
             [.048,.051,.049,.055,.055,.054,.054,.044,.040,.033,.031,.030],
             ['cloth','ivory','cloth','green','ivory','cloth','green','skin','skin','skin','skin'],13,X)
        # A stitched wristband with a single bronze stud.
        cord([e+d*t for t in (.796,.82,.895,.908)],[.037,.038,.036,.035],['brass','leather','brass'],11,X)
        ball(e+d*.85+X*s*.035,.005,'gold',7,3)
        section(('HandL' if s>0 else 'HandR')+' / palm and fingers')
        # Open palms reach the underside of the platter, fingers curl softly around it.
        q=V((s*.172,-.333,.883))
        cord([w-d*.07,w,q,q-Y*.023],[.030,.032,.041,.039],'skin',10,X,.66)
        for k in range(4):
            x=s*(.146+.017*k);b=.009*(k-1.5)**2
            p=[(x,-.340,.875),(x,-.365,.881),(x,-.397+b,.886),
               (x,-.408+b,.895),(x,-.412+b,.901)]
            cord(p,[.0097,.0098,.0092,.008,.0057],'skin',7,X)
            ball((x,-.408+b,.893),(.0057,.002,.0045),'cloth',6,3)
        cord([(s*.192,-.317,.875),(s*.205,-.323,.889),
              (s*.212,-.343,.900),(s*.214,-.355,.917),(s*.210,-.368,.920)],
             [.016,.015,.013,.011,.008],'skin',9,X)
        ball((s*.219,-.359,.918),(.003,.006,.005),'cloth',7,3)
def tray():
    section('TrayPivot / turned oak')
    # Inner radius exceeds the largest soup rim. A socket 18 mm above the
    # platter plane matches both the starter bowl profile and legacy cylinder.
    cy=-.350
    profile=[(.188,.146,.907),(.208,.163,.909),(.216,.169,.915),
             (.217,.170,.923),(.218,.171,.928),(.218,.171,.938),
             (.215,.169,.943),(.210,.166,.945),(.204,.161,.942),
             (.201,.158,.932),(.157,.157,.932),(.152,.152,.932),(.149,.149,.932)]
    rail([[(w*sin(a),cy-d*cos(a),z) for a in angles(40)] for w,d,z in profile],
         ['leather','oak','brass','gold','oak','brass','gold','oak','oak','oak','brass','oak'],False)
    # The final n-gon is the oak centre; no overlapping, coplanar insert.
    for s in (-1,1):
        for j in range(5):
            a=s*(.39+.22*j)
            p=V((.218*sin(a),cy-.171*cos(a),.933))
            ball(p,(.0035,.0035,.0035),'gold',6,3)

def mesh(name,groups):
    vertices=[];faces=[];colors=[];smooth=[]
    for k in groups:
        v,f,c,s=parts[k];base=len(vertices)
        vertices.extend(v)
        faces.extend([tuple(i+base for i in face) for face in f])
        colors.extend(c);smooth.extend(s)
    assert len(colors)==len(faces)==len(smooth),name
    data=bpy.data.meshes.new(name)
    data.from_pydata(vertices,[],faces)
    slots=list(dict.fromkeys(colors))
    for c in slots:data.materials.append(mat(c))
    for p,c,b in zip(data.polygons,colors,smooth):
        p.material_index=slots.index(c);p.use_smooth=b
    bm=bmesh.new();bm.from_mesh(data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bm.to_mesh(data);bm.free()
    data.update()
    ob=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(ob)
    return ob
def pivot(ob,p):
    ob.location=p
    for v in ob.data.vertices:v.co-=V(p)
    ob.data.update()
    return ob

name='TobyCourier'
socket=V((0,-.350,.950))
pivots={'Body':(0,0,0),'Head':(0,-.005,.900),'TrayPivot':(0,-.350,.932),
    'ArmL':(.158,-.008,.807),'ArmR':(-.158,-.008,.807),
    'LegL':(.074,.001,.433),'LegR':(-.074,.001,.433),
    'ShinL':(.074,-.006,.260),'ShinR':(-.074,-.006,.260),
    'ForearmL':(.185,-.146,.685),'ForearmR':(-.185,-.146,.685),
    'HandL':(.175,-.293,.859),'HandR':(-.175,-.293,.859),
    'FaceSmile':(0,-.005,.900),'FaceRead':(0,-.005,.900),'FaceWarm':(0,-.005,.900)}
parents={'ShinL':'LegL','ShinR':'LegR',
    'ForearmL':'ArmL','ForearmR':'ArmR','HandL':'ForearmL','HandR':'ForearmR',
    'FaceSmile':'Head','FaceRead':'Head','FaceWarm':'Head'}
alternates={'FaceRead','FaceWarm'}
def parent_parts(nodes):
    for label,base in parents.items():
        ob=nodes[label]
        ob.parent=nodes[base]
        ob.location=V(pivots[label])-V(pivots[base])
def marker(label,position):
    o=bpy.data.objects.new(label,None)
    bpy.context.collection.objects.link(o)
    o.empty_display_type='PLAIN_AXES';o.empty_display_size=.035
    o.location=position
    return o
def source():
    # In the source, retain separate clothing, facial features and accessory parts.
    nodes={key:marker(key,pos) for key,pos in pivots.items()}
    parent_parts(nodes)
    for k in parts:
        key=k.split(' / ')[0]
        ob=pivot(mesh(k+' mesh',[k]),pivots[key])
        ob.parent=nodes[key];ob.location=(0,0,0)
        if key in alternates:ob.hide_set(True);ob.hide_render=True
    grip=marker('CarrySocket',socket)
    bpy.context.scene['courier_notes']='Serving pose. Hide the tray and lower ArmL/R for idle. FaceRead and FaceWarm replace FaceSmile. Arms and legs have forearm, wrist and shin joints for leisure poses.'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active
                sp.shading.type='SOLID';sp.shading.color_type='MATERIAL'
                sp.shading.show_cavity=True;sp.shading.cavity_type='WORLD'
                sp.overlay.show_overlays=False
                sp.region_3d.view_distance=1.92
                sp.region_3d.view_location=(0,-.107,.657)
                sp.region_3d.view_rotation=V((-.47,1,-.20)).to_track_quat('-Z','Y')
    bpy.ops.wm.save_as_mainfile(filepath=str(here/(name+'.blend')),check_existing=False,compress=True)
    # Reuse the authored geometry in memory; leave all source names available for export.
    for ob in nodes.values():ob.name='Source '+ob.name
    grip.name='Source CarrySocket'
def bounds(objs):
    vertices=[o.matrix_world@v.co for o in objs if o.type=='MESH' for v in o.data.vertices]
    return [tuple(round(op(v[k] for v in vertices),6) for k in range(3)) for op in (min,max)]
def read():
    bpy.ops.import_scene.fbx(filepath=str(art/(name+'.fbx')),use_anim=False,use_image_search=False,
        mtl_name_collision_mode='REFERENCE_EXISTING')
    return list(bpy.context.selected_objects)
def export():
    reset()
    body();legs();arms();head();hair();tray();leisure_faces()
    source()
    bpy.ops.object.select_all(action='DESELECT')
    groups={label:[g for g in parts if g.startswith(label+' / ')] for label in pivots}
    assert sorted(k for g in groups.values() for k in g)==sorted(parts)
    out=[pivot(mesh(n,g),pivots[n]) for n,g in groups.items()]
    out.append(marker('CarrySocket',socket))
    bpy.context.view_layer.update()
    for ob in out:ob.select_set(True)
    bpy.context.view_layer.objects.active=out[0]
    bpy.ops.export_scene.fbx(filepath=str(art/(name+'.fbx')),check_existing=False,
        use_selection=True,object_types={'MESH','EMPTY'},global_scale=1.0,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,
        bake_space_transform=True,use_triangles=True,add_leaf_bones=False,bake_anim=False)
    expected=bounds(out)
    reset()
    imported=read();actual=bounds(imported)
    assert all(abs(x-y)<.00005 for row,col in zip(expected,actual) for x,y in zip(row,col)),(expected,actual)
    assert abs(actual[0][2])<.0001 and 1.19<actual[1][2]<1.28,actual
    assert actual[1][0]-actual[0][0]<.482,actual
    assert set(o.name for o in imported)==set(pivots)|{'CarrySocket'},[o.name for o in imported]
    for o in imported:
        if o.name=='CarrySocket':
            assert o.type=='EMPTY' and (o.location-socket).length<.0001,o.location
            print('SOCKET',o.location,o.rotation_euler)
        else:
            assert o.type=='MESH' and (o.matrix_world.translation-V(pivots[o.name])).length<.0001,(o.name,o.matrix_world.translation)
            assert all(len(f.vertices)==3 for f in o.data.polygons)
    print('VERIFIED',name,actual,[(o.name,len(o.data.polygons),len(o.data.materials)) for o in imported if o.type=='MESH'],flush=True)
    print('TOTAL',sum(len(o.data.polygons) for o in imported if o.type=='MESH'),'triangles',flush=True)
    for obj in imported:
        if not obj.name.startswith('Arm'):continue
        b=bounds([obj])
        print('Hands',obj.name,b,flush=True)
def preview():
    reset()
    # Both figures are FBX reimports. A removable, presentation-only bowl matches
    # the starter bowl in the tavern; never ship its geometry with the courier.
    idle=read();serving=read()
    def place(group,offset,angle):
        q=Quaternion(Z,angle)
        for o in group:
            if o.parent is not None:continue
            o.location=V(offset)+q@o.location
            o.rotation_euler=(q@o.rotation_euler.to_quaternion()).to_euler()
    for o in idle+serving:
        if o.name.startswith(('FaceRead','FaceWarm')):o.hide_render=True
    for o in idle:
        if o.name.startswith('TrayPivot'):o.hide_render=True
        if o.name.startswith('Arm'):o.rotation_euler.x+=52*pi/180
        if o.name.startswith('Head'):o.rotation_euler.z-=.14
    section('Serving prop')
    bowl=[(.002,-.018),(.06,-.018),(.10,0),(.133,.072),(.145,.077),(.137,.066),(.109,.021),(.08,.005),(.002,.005)]
    rail([[socket+V((sin(a)*r,cos(a)*r,z)) for a in angles(40)] for r,z in bowl],
        ['leather','oak','oak','brass','oak','leather','leather','oak'],True)
    shape([(.998,0,-.350,.102,.102),(1.014,0,-.350,.115,.115)],'ginger',38,False)
    for j in range(10):
        a=2.40*j;r=.034+.027*(j%3)
        ball((r*sin(a),-.350+r*cos(a),1.014),(.018,.013,.009),['cloth','green','cherry'][j%3],8,4)
    serving.append(mesh('Serving suggestion',['Serving prop']))
    place(idle,(-.434,.068,0),.25)
    for o in serving:
        if o.name.startswith("Head"):o.rotation_euler.z+=.22
    place(serving,(.481,.008,0),-1.13)
    s=bpy.context.scene
    s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=7
    s.cycles.max_bounces=3;s.cycles.use_denoising=True
    s.render.resolution_x=1480;s.render.resolution_y=1170;s.render.resolution_percentage=100
    s.world=bpy.data.worlds.new('Sky');s.world.color=(.31,.35,.42)
    bpy.ops.mesh.primitive_plane_add(size=120,location=(0,0,-.002))
    bpy.context.object.data.materials.append(mat('night'))
    bpy.ops.object.camera_add(location=(0,-5,1.78))
    cam=s.camera=bpy.context.object
    target=V((-.01,-.075,.640))
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO';cam.data.ortho_scale=1.880
    for p,energy,color,d in [((-1.6,-2.8,3.5),158,(1,.85,.67),2.2),((1,1.2,3.2),220,(.84,.90,1),1.45),
                            ((1.9,-2.9,1.4),90,(.91,.97,1),1.95),((-.9,.86,1.8),85,(1,.60,.25),1.1)]:
        bpy.ops.object.light_add(type='AREA',location=p);l=bpy.context.object
        l.rotation_euler=(target-l.location).to_track_quat('-Z','Y').to_euler()
        l.data.energy=energy;l.data.color=color;l.data.size=d
    s.render.filepath=str(here/(name+'.png'))
    bpy.ops.render.render(write_still=True)
def storybook():
    # Handbound book: every drawing is geometry, so no font or image is bundled.
    reset()
    section('Cover / indigo stamped leather')
    def slab(x0,x1,y0,y1,z0,z1,c):
        r=.004
        loop=[(x0+r,y0),(x1-r,y0),(x1,y0+r),(x1,y1-r),
              (x1-r,y1),(x0+r,y1),(x0,y1-r),(x0,y0+r)]
        rail([[(x,y,z) for x,y in loop] for z in (z0,z1)],c,False)
    slab(-.158,.158,-.113,.108,-.023,-.009,'wine')
    cord([(0,-.106,-.009),(0,-.095,-.009),(0,.086,-.009),(0,.105,-.009)],
          [.012,.016,.016,.011],'leather',12,X)
    for s in (-1,1):
        for t in (-1,1):
            x,z=.151*s,.094*t
            cord([(x,-z,-.013),((.123)*s,-z,-.023),(x,-.069*t,-.021)],
                 [.0032,.0032,.0037],'gold',6,Z)
    def page(x,y,t=0):
        h=.009+.013*sin(pi*min(1,abs(x)/.145))+.004*y/.101
        return V((x,y,h+t))
    section('Pages / marked parchment blocks')
    for s in (-1,1):
        leafs=[.002,.028,.053,.081,.113,.146]
        outer=[(s*x,y) for x,y in [(u,-.103) for u in leafs]+[(u,.097) for u in leafs[::-1]]]
        rail([[page(x,y,d) for x,y in outer] for d in (-.019,-.013,-.009,-.007,-.003,0)],
              ['oak','ivory','cloth','ivory','ivory'],True)
        # Soft ink rules, chapter terminals, a house crest and seven lines of script.
        for j in range(7):
            dy=-.071+j*.024
            if s>0 and j in (0,1,2,3):continue
            left=s*(.018+.006*(j%3));right=s*(.126-.012*((j+1)%4))
            cord([page(left+(right-left)*k/7,dy + .002*sin(k+1.7*j),.0013)
                  for k in range(8)],.00122,'leather',5,Z)
        if s>0:
            ox,oy=.080,-.042
            cord([page(ox+.030*cos(a),oy+.036*sin(a),.0021) for a in angles(18)],
                .0021,'brass',6,Z,loop=True)
            p=[(.059,-.038),(.078,-.062),(.102,-.037),(.101,-.014),
               (.059,-.014),(.059,-.038)]
            cord([page(x,y,.0021) for x,y in p],.0019,'wine',6,Z)
            for t in (-1,0,1):
                cord([page(.080+.008*t,-.051,.0021),page(.080+.012*t,-.020,.0021)],
                     .00165,'brass',6,Z)
    cord([(0,.086,.012),(.000,.112,.013),(.003,.128,-.001),(.013,.144,-.014)],
        [.0034,.0034,.0034,.0027],'green',6,X,1.9)
    section('Leaf / thin paper for turning')
    outline=[(.003,-.102),(.042,-.103),(.086,-.101),(.141,-.094),
       (.144,.090),(.086,.096),(.040,.098),(.003,.096)]
    rail([[page(x,y,.0015+d) for x,y in outline] for d in (0,.0022)],'cloth',False)
    for j in range(5):
        y=-.071+j*.027
        cord([page(x,y,.0044) for x in (.026,.048,.071,.098,.12)],
             .00105,'leather',5,Z)
        cord([page(x,y,.0008) for x in (.028,.058,.080,.112)],
             .00105,'leather',5,Z)
    # Book faces the reader's sky. The small separate leaf turns about this spine.
    cover=mesh('BookBody',[g for g in parts if not g.startswith('Leaf')])
    leafObj=pivot(mesh('BookLeaf',[g for g in parts if g.startswith('Leaf')]),(0,0,.012))
    bpy.context.view_layer.update()
    target=art/'TobyStorybook.fbx'
    bpy.ops.object.select_all(action='DESELECT')
    for ob in (cover,leafObj):ob.select_set(True)
    bpy.context.view_layer.objects.active=cover
    bpy.ops.export_scene.fbx(filepath=str(target),check_existing=False,
        use_selection=True,object_types={'MESH'},global_scale=1.0,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,
        bake_space_transform=True,use_triangles=True,add_leaf_bones=False,bake_anim=False)
    leafObj.hide_set(True);leafObj.hide_render=True
    bpy.context.scene['notes']='Keep BookLeaf separate. Turn it about the spine for a single page flip.'
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                sp=area.spaces.active;sp.shading.color_type='MATERIAL'
                sp.region_3d.view_location=(0,0,0)
                sp.region_3d.view_rotation=V((-.4,.5,-1.)).to_track_quat('-Z','Y')
                sp.region_3d.view_distance=.59
    bpy.ops.wm.save_as_mainfile(filepath=str(here/'TobyStorybook.blend'),compress=True)
    reset()
    bpy.ops.import_scene.fbx(filepath=str(target),use_anim=False,use_image_search=False)
    ob=list(bpy.context.selected_objects)
    assert {o.name for o in ob}=={'BookBody','BookLeaf'}
    assert (bpy.data.objects['BookLeaf'].location-V((0,0,.012))).length<.0001
    print("BOOK",bounds(ob),[(o.name,len(o.data.polygons)) for o in ob],flush=True)


export()
if '--preview' in sys.argv:preview()
storybook()
