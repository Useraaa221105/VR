"""Iskra, surveyor of the Sunspill coast. Original seated and travelling tavern visitor.
Blender 5.3, metres, facing -Y. From this directory, in a separate process:
blender --background --factory-startup --python-exit-code 1 --python build_scout.py
The optional -- --proof renders an inspection sheet in the system temp directory.
"""
import bpy, bmesh, sys, tempfile
from pathlib import Path
from math import sin, cos, pi, tau, sqrt, exp, atan2
from mathutils import Vector as V, Quaternion

if not bpy.app.background:
    raise RuntimeError("This script needs a new Blender --background process.")
here=Path(__file__).resolve().parent
art=here.parents[1]/"Assets/Game/Tavern/Art/Visitors/Resources/PodzVisitorArt"
art.mkdir(parents=True,exist_ok=True)
X,Y,Z=V((1,0,0)),V((0,1,0)),V((0,0,1))
# sRGB artist palette, encoded in names for the tavern's lit material pass.
palette={
 'skin':('A95F3D',0,.67),'lip':('B84B43',0,.50),'shade':('612D2B',0,.77),
 'ink':('201522',0,.74),'ivory':('FFF0C8',0,.68),'iris':('BB7327',.18,.36),
 'curl':('38212A',0,.57),'silk':('58303A',0,.64),'scarf':('BE352F',0,.70),
 'brick':('813131',0,.75),'cream':('E4C296',0,.79),'night':('303242',0,.81),
 'brass':('BC6D35',.51,.36),'gold':('F5C164',.60,.30),'glint':('91DFE7',.1,.31),
 'leather':('49282A',0,.74),'oak':('84432C',0,.63),'lens':('1E525C',.34,.26),
 'blue':('3795A1',.32,.34),'paper':('FFE19F',0,.77)
}
def rgb(h):
    def linear(v):
        c=int(v,16)/255
        return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    return tuple(linear(h[i:i+2]) for i in (0,2,4))+(1,)
def mat(k):
    if k in mats:return mats[k]
    h,metal,rough=palette[k]
    m=bpy.data.materials.new('Scout_'+k.capitalize()+'_'+h)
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

# The cheeks, jawline, temples and sockets share a continuous ring surface.
# Feature coordinates are in the same head-local space as the hair silks.
face=[
 (1.115, .021,-.119,.019),(1.126,.043,-.098,.054),
 (1.143,.068,-.074,.077),(1.163,.084,-.062,.085),
 (1.184,.098,-.051,.094),(1.204,.105,-.046,.101),
 (1.219,.106,-.042,.103),(1.234,.105,-.041,.104),
 (1.248,.104,-.039,.106),(1.261,.102,-.037,.110),
 (1.278,.103,-.033,.116),(1.304,.105,-.029,.120),
 (1.337,.101,-.025,.115),(1.367,.085,-.021,.094),
 (1.389,.054,-.019,.064),(1.399,.014,-.016,.025)]
def sculpt(p,j,a):
    x,y,z=p
    g=lambda x0,z0,wx,wz: exp(-((abs(x)-x0)/wx)**2-((z-z0)/wz)**2)
    if cos(a)>0:
        y+=.007*g(.043,1.236,.03,.017)-.006*g(.059,1.207,.026,.018)
        y-=.005*g(0,1.17,.036,.021)+.004*g(.046,1.264,.038,.014)
    return V((x,y,z))
def face_at(x,z):
    for j in range(len(face)-1):
        lo,hi=face[j:j+2]
        if lo[0]<=z<=hi[0]:
            t=(z-lo[0])/(hi[0]-lo[0]);_,w,y,d=[a+(b-a)*t for a,b in zip(lo,hi)]
            a=atan2(x/w,sqrt(max(0,1-(x/w)**2)))
            return sculpt((x,y-d*cos(a),z),j,a).y
    raise ValueError(z)
def head():
    section('Head / portrait',lift)
    shape([(z,0,y,w,d) for z,w,y,d in face],'skin',32,True,sculpt)
    # Single tapered bridge and nostril wings.
    shape([(1.178,0,-.148,.005,.006),(1.182,0,-.155,.019,.009),
           (1.189,0,-.158,.022,.015),(1.198,0,-.152,.018,.016),
           (1.212,0,-.144,.012,.013),(1.242,0,-.139,.009,.010),
           (1.26,0,-.136,.014,.009)],'skin',12)
    # Bent cupid's bow, a small lifted smile.
    arc([(-.033,-.144,1.169),(-.013,-.156,1.160),(.013,-.156,1.158),(.033,-.144,1.169)],
        [.001,.0038,.0058,.0058,.0038,.001],'lip',6,6,Z,.75)
    cord([(-.034,-.144,1.169),(-.015,-.152,1.166),(-.007,-.153,1.168),(0,-.154,1.166),
          (.007,-.153,1.168),(.015,-.152,1.166),(.034,-.144,1.169)],
         [.0005,.0026,.0034,.0021,.0034,.0026,.0005],'lip',6,Z)
    arc([(-.026,-.147,1.166),(0,-.161,1.162),(.026,-.147,1.166)],
        [.0004,.0009,.001,.001,.0009,.0004],'shade',6,5,Z)
    for s in (-1,1):
        ball((s*.018,-.153,1.187),(.009,.007,.005),'skin',8,4)
        ball((s*.0157,-.1595,1.184),(.004,.0015,.0016),'shade',7,3)
        # Rounded shell and lobe, with nested helix and a hammered hoop.
        ball((s*.106,-.029,1.220),(.022,.023,.038),'skin',11,6)
        ball((s*.110,-.050,1.222),(.011,.003,.022),'shade',9,4)
        arc([(s*.112,-.051,1.207),(s*.126,-.052,1.241),(s*.102,-.051,1.242)],
            [.001,.003,.0042,.004,.003,.001],'skin',6,5,X)
        oval((s*.119,-.050,1.172),.019,.029,.0032,'gold',n=16)
        ball((s*.116,-.054,1.196),.006,'gold',8,4)
        jewel((s*.119,-.051,1.146),.005,.009,.003,'blue')
        # The almond-shaped whites follow the head curvature, preserving both eye corners.
        section('Head / amber eyes',lift)
        mid=V((s*.043,0,1.233))
        def eyep(dx,dz,dep):
            x=s*(.043+dx);z=1.233+dz*1.1+dx*.060
            return V((x,face_at(x,z)-dep,z))
        outline=[(-.028,-.001),(-.021,.006),(-.010,.011),(.002,.012),(.015,.009),(.025,.004),
                 (.031,.002),(.021,-.004),(.009,-.009),(-.003,-.010),(-.016,-.008),(-.024,-.005)]
        rail([[eyep(x*t,z*t,h) for x,z in outline] for t,h in [(1,-.001),(1,.002),(.66,.005),(.21,.006)]],'ivory')
        ep=eyep(.0005,.0006,.0062)
        a=V((s*.918,.392,.075)).normalized();front=a.cross(Z).normalized()*s
        basis=(a,-front,Z)
        for r,h,c in [(.011,.0002,'ink'),(.0092,.0011,'iris'),(.0058,.0021,'ink')]:
            ball(ep+front*h,(r*.94,.0019,r),c,12,4,basis)
        ball(ep+a*.0024+front*.004+Z*.004,.0022,'ivory',7,3)
        cord([eyep(x,z,.0039) for x,z in outline[:7]+[(.041,.006)]],
             [.0005,.0018,.0025,.003,.0033,.0032,.0025,.0003],'ink',6,Z)
        cord([eyep(x,z,.0028) for x,z in outline[6:]+[outline[0]]],
             [.002,.0014,.001,.0007,.0006,.0004,.0001],'shade',5,Z)
        brow=[(.013,1.262),(.020,1.263),(.043,1.266),(.059,1.270),(.076,1.264),(.084,1.258)]
        cord([(x*s,face_at(x,z)-.0025,z) for x,z in brow],[.001,.005,.005,.004,.0025,.0003],'ink',6,Z,.72)
        for x,z,r in [(.053,1.210,.0015),(.061,1.209,.0015),(.065,1.214,.0014)]:
            ball((s*x,face_at(x,z)-.001,z),(r,r*.9,r),'shade',6,3)
        section('Head / portrait',lift)
    ball((.046,face_at(.046,1.171)-.001,1.171),.0021,'ink',7,3)
    # A tiny gold ring sits to one side of the nose.
    oval((-.022,-.155,1.182),.006,.007,.0015,'gold',n=10)



def hair():
    section('Head / spiral curls',lift)
    # Hairline flows around the temple, leaving both ears and brow clear.
    dome=[]
    for t in (0,.17,.38,.58,.81,.95,.999):
        row=[]
        for a in angles(30):
            z=1.211+.098*cos(a)-.013*cos(2*a)+.005*sin(5*a)
            phi=atan2(z-1.254,.143)*(1-t)+pi*.5*t
            row.append((.123*sin(a)*cos(phi),-.014-.152*cos(a)*cos(phi),1.254+.161*sin(phi)))
        dome.append(row)
    rail(dome,'ink')
    # Sweeping coils twist back into a high pompadour.
    for i in range(-5,6):
        a=i*.31
        path=bez([(.095*sin(a),.078*cos(a)+.015,1.160+.05*abs(sin(a))),
              (.143*sin(a),.144*cos(a),1.199),(.146*sin(a),.143*cos(a),1.337),
              (.09*sin(a),.02+.086*cos(a),1.423),(.002,.018,1.413)],9)
        side=V((cos(a),-sin(a),0));r=[.012,.023,.026,.030,.031,.033,.029,.022,.008]
        cord(path,r,'curl' if i%3==0 else 'ink',7,side,.85)
        stripe=[v+V((sin(a),cos(a),.06))*w*.84 for v,w in zip(path,r)]
        cord(stripe,[.0005,.002,.002,.0023,.002,.002,.002,.0014,.0001],'curl' if i%3 else 'silk',4,side)
    ball((.009,.009,1.421),(.103,.093,.077),'ink',14,7)
    for i in range(15):
        a=tau*i/15
        q=V((.009,.009,1.417));side=V((cos(a),-sin(a),.0));rad=V((sin(a),cos(a),0))
        path=bez([q+rad*.041-Z*.051,q+rad*.122-Z*.019-side*.035,q+rad*.113+Z*.068,
                  q+rad*.045+Z*(.091+.019*sin(a*4))+side*.030,q+Z*.057-side*.010],8)
        r=[.012,.024,.033,.032,.030,.028,.023,.007]
        cord(path,r,'ink' if i%3 else 'curl',8,side,.94)
        cord([p+(rad*cos(pi*j/13)+Z*sin(pi*j/13))*r[j]*.93 for j,p in enumerate(path)],
             [.0004,.002,.003,.0025,.002,.002,.001,.0001],'curl' if i%3 else 'silk',4,side)
    # Large loose curls frame temples and tuck behind the ears.
    for s in (-1,1):
        for i in range(4):
            o=i*.021
            p=bez([(s*.052,.003,1.437),(s*.157,-.085+o,1.377),
                   (s*.143,-.145+o,1.293),(s*.113,-.080+o,1.264),
                   (s*.084,-.084+o,1.282)],9)
            cord(p,[.014,.028,.035,.036,.034,.026,.023,.017,.004],'ink' if i%2 else 'curl',7,X,.84)
        pts=[]
        for j in range(20):
            t=j/19;a=t*3.6*pi
            pts.append((s*(.106+.010*cos(a)+.005*t),-.095+.011*sin(a)-.012*t,1.297-(.161 if s==1 else .106)*t))
        cord(pts,[.014*(1-j/22)**1.25 for j in range(20)],'curl',7,X)
    section('Head / headwrap and lenses',lift)
    def knot(q,j,a):
        q.z+=.010*sin(a-.6)+.014*cos(2*a)+.003*sin(5*a)
        return q
    shape([(1.287,0,-.016,.127,.155),(1.300,0,-.014,.136,.156),
           (1.326,0,-.010,.136,.158),(1.339,0,-.010,.130,.155),
           (1.365,0,-.004,.122,.143),(1.372,0,-.002,.118,.139)],
          ['brick','scarf','brick','scarf','brass'],30,True,knot)
    # Perched map-reader goggles, band, hinged bridge, copper rims and sky reflections.
    for s in (-1,1):
        p=V((s*.055,-.171,1.342))
        u=V((.955,s*.296,0)).normalized();axis=V((s*.296,-.955,.191)).normalized()
        v=axis.cross(u).normalized()
        cord([p+axis*z for z in (-.023,-.015,-.006,.005,.011,.013)],
             [.041,.049,.050,.049,.045,.044],['leather','oak','brass','gold','brass'],18,u)
        cord([p+axis*z for z in (.012,.016,.020)],[.038,.039,.031],['lens','lens'],18,u)
        oval(p+axis*.017,.040,.040,.0024,'gold',u,v,18)
        for a in angles(6):
            ball(p+axis*.014+(u*cos(a)+v*sin(a))*.044,.0026,'gold',6,3)
        arc([p+axis*.021-u*.025+v*.005,p+axis*.022-u*.022+v*.023,p+axis*.021+v*.026],
            [.001,.003,.0038,.003,.002,.0003],'glint',6,5,v)
        ball(p+axis*.021+u*.013-v*.019,.0045,'blue',7,3)
        cord([(s*.097,-.151,1.343),(s*.139,-.091,1.33),(s*.134,-.010,1.323),(s*.12,.044,1.307)],
            [.014,.016,.016,.011],'leather',8,Z,.38)
        ball((s*.107,-.146,1.345),(.008,.008,.013),'gold',7,4)
    arc([(-.016,-.184,1.34),(0,-.201,1.362),(.016,-.184,1.34)],.006,'brass',7,7,X)
    # Scarf ends emerge at the rear knot.
    for i in (-1,1):
        path=bez([(-.108,.057,1.357),(-.154,.075,1.284),
                 (-.161+i*.03,.098,1.19),(-.125+i*.033,.081,1.138+i*.028)],7)
        cord(path,[.011,.016,.019,.019,.013,.013,.002],'scarf' if i>0 else 'brick',6,X,.36)
    ball((-.122,.057,1.342),(.023,.030,.032),'scarf',10,5)


def torso():
    section('Lower / coat tails',lift)
    # The fixed hip block overlaps the moving waist beneath a wide belt.
    shape([(.460,0,-.006,.123,.104),(.479,0,-.008,.154,.124),
           (.536,0,-.011,.170,.133),(.582,0,-.012,.166,.125),
           (.639,0,-.011,.151,.110),(.681,0,-.014,.141,.107),(.714,0,-.017,.130,.104)],
          ['night','night','night','brick','brick','brick'],22)
    if walk:
        shape([(.386,0,-.010,.190,.148),(.396,0,-.010,.190,.147),(.413,0,-.011,.188,.146),
               (.557,0,-.010,.178,.139),(.630,0,-.012,.154,.115),(.683,0,-.015,.142,.106)],
              ['brick','scarf','brick','brick','brick'],24)
        for s in (-1,1):
            cord([(s*.052,-.155,.389),(s*.071,-.139,.533),(s*.045,-.128,.616),(s*.030,-.123,.679)],
                 .004,'gold',5,X)
    shape([(.639,0,-.013,.154,.118),(.652,0,-.014,.154,.118),(.692,0,-.015,.143,.112),
           (.706,0,-.016,.144,.112),(.713,0,-.017,.138,.109)],
          ['oak','leather','oak','brass'],24)
    for s in (-1,1):
        for k in range(3):
            a=(k+1)*.36
            ball((s*.151*sin(a),-.016-.116*cos(a),.677),(.0045,.0045,.005),'brass',6,3)
    edge((0,-.129,.651),(0,-.129,.699),.041,.008,'gold')
    edge((0,-.137,.659),(0,-.137,.691),.032,.004,'leather')
    edge((-.035,-.144,.675),(.012,-.144,.675),.003,.003,'gold',Z,Y)
    # Canvas and leather map case. Two rolled parchment ends emerge at the open cap.
    section('Lower / chart case',lift)
    a=V((-.178,-.157,.611));b=V((.114,-.191,.639));d=b-a
    if walk:
        a=V((-.176,-.119,.546));b=V((.120,-.158,.604));d=b-a
    cord([a+d*t for t in (0,.030,.064,.144,.166,.72,.75,.88,.92,1.0)],
         [.039,.043,.041,.040,.040,.040,.040,.041,.043,.042],
         ['brass','leather','oak','gold','oak','gold','oak','brass','leather'],14,Z)
    for t in (.2,.68):
        o=a+d*t
        cord([o-.01*d,o+.05*d],[.044,.044],'leather',12,Z)
        cord([o-Y*.042,o+Z*.039-Y*.036,(o.x,-.139,.684)],.010,'oak',5,X,.53)
        ball(o-Y*.045,.004,'gold',6,3)
    for i in (-1,1):
        start=b+Z*.016*i
        end=start+d*(.142+.033*i)
        cord([start-d*.02,end],[.016,.016],'paper',11,Z)
        cord([end,end+d*.006],[.009,.009],'brass',9,Z)
    section('Upper / tailored ivory jacket',lift)
    coat=[(.677,0,-.015,.130,.103),(.727,0,-.018,.139,.110),(.778,0,-.016,.139,.114),
          (.838,0,-.020,.153,.127),(.896,0,-.026,.173,.136),(.940,0,-.022,.178,.129),
          (.982,0,-.014,.183,.110),(1.005,0,-.008,.178,.097),(1.023,0,-.010,.145,.084),
          (1.044,0,-.013,.066,.070)]
    shape(coat,'cream',26)
    def front(x,z,pad=.002):
        for low,high in zip(coat,coat[1:]):
            if low[0]<=z<=high[0]:
                t=(z-low[0])/(high[0]-low[0]);_,_,y,w,h=[a+(b-a)*t for a,b in zip(low,high)]
                return V((x,y-h*sqrt(max(.0,1-(x/w)**2))-pad,z))
        raise ValueError((x,z))
    # Distinct double-breasted lapels with braided edge, darts, brass clasps.
    for s in (-1,1):
        strips=[(.726,.009,.012),(.786,.022,.043),(.838,.034,.063),(.866,.041,.073),(.896,.052,.095),(.941,.068,.128),
                (.958,.072,.110),(.970,.072,.138),(1.007,.060,.130),(1.025,.051,.080)]
        rows=[]
        for z,l,r in strips:
            rows.append([front(s*(l+(r-l)*f),z,.009) for f in (0,.3,.7,1)]+
                        [front(s*(l+(r-l)*f),z,-.005) for f in (1,.7,.3,0)])
        rail(rows,'scarf',False)
        cord([front(s*l,z,.012) for z,l,r in strips],.0033,'brass',6,X)
        cord([front(s*r,z,.012) for z,l,r in strips],.0022,'gold',5,X)
        for j in range(4):
            z=.745+j*.055
            p=front(s*(.050+.016*j),z,.009)
            ball(p,(.010,.007,.010),'brass',8,4)
            ball(p-Y*.005,(.006,.004,.006),'gold',7,3)
        arc([front(s*.121,.727),front(s*.145,.805),front(s*.159,.91)],.0025,'oak',6,4,X)
    shape([(.980,0,-.020,.066,.067),(1.054,0,-.017,.057,.054),(1.12,0,-.014,.052,.055),
           (1.178,0,-.031,.061,.069)],'skin',16)
    # Folded silk stock and the short tails of its knot.
    def fold(q,j,a):
        q.z-=.029*cos(a)+.009*sin(2*a+1.40*j);return q
    shape([(1.015,0,-.022,.122,.097),(1.037,0,-.023,.123,.102),
           (1.050,0,-.021,.104,.091),(1.073,0,-.020,.101,.084),
           (1.088,0,-.022,.092,.081),(1.095,0,-.022,.080,.071)],
          ['brick','scarf','brick','scarf','brick'],22,True,fold)
    for s in (-1,1):
        p=bez([(0,-.123,1.012),(s*.020,-.157,.972),(s*.038,-.171,.919),(s*.015,-.171,.879+s*.015)],7)
        cord(p,[.019,.025,.025,.023,.019,.018,.002],'scarf' if s<0 else 'brick',7,X,.43)
    ball((0,-.127,1.008),(.037,.024,.025),'scarf',11,5)
    section('Upper / pocket compass',lift)
    # A suspended surveyor's compass with split-tone card, eight points and needle.
    cen=V((.005,-.171,.842))
    for s in (-1,1):
        path=bez([(s*.085,-.076,1.026),(s*.083,-.171,.959),
                  (s*.048,-.190,.929),cen+Z*.065],10)
        cord(path,.003,'oak',5,X)
    oval(cen+Z*.061,.012,.014,.003,'gold')
    cord([cen+Y*z for z in (.032,.016,.002,-.006,-.009)],[.047,.056,.057,.054,.051],
         ['leather','brass','gold','brass'],22,X)
    cord([cen-Y*.008,cen-Y*.010],[.046,.046],'paper',20,X)
    oval(cen-Y*.012,.041,.041,.0014,'brass',n=20)
    for j in range(8):
        a=tau*j/8;r=V((sin(a),0,cos(a)))
        leaf(cen-Y*.012,cen-Y*.012+r*(.040 if j%2==0 else .029),.006,'night' if j%2==0 else 'oak')
    leaf(cen-Y*.016,cen-Y*.016+Z*.032+X*.016,.006,'scarf')
    leaf(cen-Y*.016,cen-Y*.016-Z*.032-X*.016,.006,'blue')
    ball(cen-Y*.019,.006,'gold',8,4)

def legs():
    for s in (-1,1):
        section('LegL' if s>0 else 'LegR')
        hip=V((s*.084,-.007,.529+lift))
        knee=V((s*.084,-.026,.493)) if walk else V((s*.090,-.372,.518))
        ankle=V((s*.085,0,.095)) if walk else V((s*.093,-.366,.095))
        # Storm-blue riding breeches and pad-stitched knees.
        path=[hip.lerp(knee,t) for t in (0,.23,.55,.72,.83,.94,1.0,1.05)]
        if not walk:path[0].z=.542
        r=[.083,.084,.080,.072,.071,.065,.063,.043]
        cord(path,r,['night','night','night','night','night','night','night'],14,X,.86)
        ball(knee,(.064,.065,.063),'night',12,5)
        cord([v+X*s*w for v,w in zip(path,r)],.003,'scarf',5,X)
        q=V((0,-.059,.013))
        ball(knee+q,(.046,.012,.049),'leather',10,5)
        for i in (-1,1):
            ball(knee+q+V((i*.035,-.009,.010)),.004,'gold',7,3)
        # Low stacked heel, continuous sole and a curved, burnished toe.
        def bootrow(z,y,w,d):return (z,ankle.x+s*(-y)*.13,ankle.y+y,w,d)
        shape([bootrow(0,-.057,.060,.143),bootrow(.015,-.058,.062,.145),
               bootrow(.023,-.058,.063,.146),bootrow(.029,-.058,.062,.145),
               bootrow(.050,-.059,.061,.141),bootrow(.069,-.052,.058,.127),
               bootrow(.086,-.031,.052,.099),bootrow(.105,0,.051,.071),
               bootrow(.127,.004,.050,.059)],['ink','ink','brass','leather','oak','oak','leather','leather'],16)
        shape([bootrow(.088,0,.052,.069),bootrow(.111,.002,.053,.061),
               bootrow(.13,.001,.048,.056),bootrow(.155,-.004,.048,.053),bootrow(.218,-.003,.054,.059),
               bootrow(.288,-.008,.062,.064),bootrow(.342,-.011,.061,.065),bootrow(.370,-.012,.065,.068),
               bootrow(.408,-.015,.060,.066),bootrow(.456,-.018,.057,.058),bootrow(knee.z,knee.y-ankle.y,.059,.057)],
              ['leather','oak','leather','leather','leather','leather','oak','leather','night','night'],14)
        shape([bootrow(.334,-.011,.067,.073),bootrow(.342,-.011,.070,.074),bootrow(.38,-.013,.068,.071),
               bootrow(.388,-.013,.068,.073),bootrow(.398,-.013,.065,.071)],
              ['brass','oak','brass','oak'],14)
        # Three buckled bands and a curved toe cap, no detached embellishments.
        for j,z in enumerate((.144,.247,.323)):
            w=(.054,.062,.066)[j];d=(.059,.066,.070)[j];y=-.004-j*.003
            shape([bootrow(z-.011,y,w,d),bootrow(z+.011,y,w,d)],'oak',14)
            p=V((ankle.x+s*.022,ankle.y+y-d+.001,z))
            for k in (-1,1):
                edge(p+Z*.012*k-X*.015,p+Z*.012*k+X*.015,.002,.003,'gold',Z,Y)
                edge(p+X*.015*k-Z*.012,p+X*.015*k+Z*.012,.002,.003,'gold',X,Y)
            ball(p,.0036,'brass',6,3)
        # Stitched welt across the vamp.
        foot=V((ankle.x+s*.018,ankle.y-.154,.064))
        arc([foot-X*.047-Z*.025,foot-X*.026+Z*.018,foot+X*.03+Z*.019,foot+X*.05-Z*.023],
             .0028,'brass',8,5,Y)
        cord([ankle+V((s*x,y,z)) for x,y,z in ((.047,-.002,.05),(.053,-.003,.119),(.061,-.009,.20),(.062,-.010,.242))],.0027,'oak',5,Y)

def arms():
    for s in (-1,1):
        section('ArmL' if s>0 else 'ArmR',lift)
        o=V((s*.181,-.012,.972))
        if walk:
            elbow=V((s*.227,-.002,.736));wrist=V((s*.234,-.065,.523))
        else:
            elbow=V((s*.231,-.087,.728))
            wrist=V((.151,-.219,.772)) if s>0 else V((-.148,-.267,.63))
        # Red shoulder caps, under-jacket sleeves and raised brass fancywork.
        d=elbow-o
        cord([o+t*d for t in (-.131,-.026,.18,.29,.33,.40,.58,.78,.92,1.02)],
             [.031,.063,.071,.070,.066,.064,.059,.053,.049,.046],
             ['brick','scarf','scarf','gold','brick','cream','cream','cream','night'],14,X)
        ball(elbow,(.048,.050,.049),'night',11,6)
        shoulder=o+V((s*.012,0,.026))
        shape([(shoulder.z-.003,shoulder.x,shoulder.y,.069,.082),
               (shoulder.z+.008,shoulder.x,shoulder.y,.072,.083),
               (shoulder.z+.021,shoulder.x,shoulder.y,.062,.073),
               (shoulder.z+.026,shoulder.x,shoulder.y,.049,.065)],['gold','oak','brick'],14)
        for j in range(6):
            a=.03+j*.565
            p=shoulder+V((s*.070*sin(a),-.079*cos(a),.002))
            cord([p,p+V((s*.004,-.002,-.016)),p+V((s*.005,-.003,-.028+.002*sin(a)))],
                 [.0035,.005,.0055],'brass' if j%2 else 'gold',5,X)
        d=wrist-elbow;axis=d.normalized()
        ref=X
        cord([elbow+d*t for t in (0,.12,.29,.42,.49,.56,.64,.86,.91,.98,1.04)],
             [.045,.052,.056,.053,.050,.048,.045,.039,.040,.040,.036],
             ['night','cream','cream','scarf','brass','oak','leather','brass','scarf','leather'],13,ref)
        # Fingerless gauntlet. The four fingers follow independent curved paths.
        forward=axis if walk else (V((-.91,-.35,.23)).normalized() if s>0 else V((.45,-.89,-.04)).normalized())
        side=(V((0,-1,0)) if walk else (Z if s>0 else -X))
        side=(side-forward*side.dot(forward)).normalized()
        normal=side.cross(forward).normalized()
        if walk and normal.x*s<0:normal=-normal
        if not walk and normal.z<-.3:normal=-normal
        centre=wrist+forward*.046
        cord([wrist-axis*.012,wrist,centre,centre+forward*.027],
             [.030,.033,.040,.035],'leather',10,side,.68)
        for j in range(4):
            a=centre+side*((j-1.5)*.016)+forward*.019
            length=(.038,.049,.051,.045)[j]
            b=a+forward*length
            cord([a,a+forward*.014,b-normal*.004,b+forward*.011-normal*.016,b+forward*.008-normal*.029],
                 [.010,.010,.008,.0075,.0055],['oak','skin','skin','skin'],7,side)
            ball(a+normal*.020,.0035,'gold',6,3)
        p=centre-forward*.017+side*.025
        cord([p,p+side*.016,p+side*.027+forward*.023-normal*.003,p+side*.025+forward*.04-normal*.016],
             [.015,.013,.012,.007],['oak','skin','skin'],8,side)
        jewel(centre+normal*.026,.011,.017,.004,'brass',side,forward)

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
def export(standing):
    global lift,walk
    walk=standing;lift=.351 if standing else 0.
    name='ScoutWalk' if walk else 'Scout'
    reset()
    torso();legs();arms();head();hair()
    # Save the seated source as editable named groups. Neither camera nor seat is shipped.
    if not walk:
        for k in parts:mesh(k,[k])
        for screen in bpy.data.screens:
            for area in screen.areas:
                if area.type=='VIEW_3D':
                    sp=area.spaces.active
                    sp.shading.type='SOLID';sp.shading.color_type='MATERIAL'
                    sp.shading.show_cavity=True;sp.shading.cavity_type='WORLD'
                    sp.overlay.show_overlays=False
                    sp.region_3d.view_distance=2.40
                    sp.region_3d.view_location=(0,-.10,.773)
                    sp.region_3d.view_rotation=V((-.15,1,-.14)).to_track_quat('-Z','Y')
        bpy.ops.wm.save_as_mainfile(filepath=str(here/'Scout.blend'),check_existing=False,compress=True)
    bpy.ops.object.select_all(action='DESELECT')
    groups={
        'Head':([k for k in parts if k.startswith('Head')],(0,-.025,1.117+lift))}
    if walk:
        groups['Body']=([k for k in parts if k.startswith(('Upper','Lower'))],(0,0,0))
        for side,sgn in (('L',1),('R',-1)):
            groups['Leg'+side]=(['Leg'+side],(.084*sgn,-.007,.529+lift))
            groups['Arm'+side]=(['Arm'+side],(.181*sgn,-.012,.972+lift))
    else:
        groups['UpperBody']=([k for k in parts if k.startswith(('Upper','Arm'))],(0,-.014,.682))
        groups['LowerBody']=([k for k in parts if k.startswith(('Lower','Leg'))],(0,0,0))
    assert sorted(k for group,_ in groups.values() for k in group)==sorted(parts)
    out=[pivot(mesh(n,g),p) for n,(g,p) in groups.items()]
    bpy.context.view_layer.update()
    for ob in out:ob.select_set(True)
    bpy.context.view_layer.objects.active=out[0]
    bpy.ops.export_scene.fbx(filepath=str(art/(name+'.fbx')),check_existing=False,
        use_selection=True,object_types={'MESH'},global_scale=1.0,apply_unit_scale=True,
        apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',use_space_transform=True,
        bake_space_transform=True,use_triangles=True,add_leaf_bones=False,bake_anim=False)
    expected=bounds(out)
    reset()
    imported=read(name)
    actual=bounds(imported)
    assert all(abs(x-y)<.00005 for row,col in zip(expected,actual) for x,y in zip(row,col)),(expected,actual)
    assert abs(actual[0][2])<.0001 and 1.46+lift<actual[1][2]<1.56+lift,actual
    assert actual[0][1]>-.63 and actual[1][1]<.18,actual
    assert set(o.name for o in imported)==set(groups)
    for o in imported:
        assert o.type=='MESH' and (o.location-V(groups[o.name][1])).length<.0001 and all(len(f.vertices)==3 for f in o.data.polygons)
    print('VERIFIED',name,actual,[(o.name,len(o.data.polygons),len(o.data.materials)) for o in imported],flush=True)
def bounds(objs):
    verts=[obj.matrix_world @ v.co for obj in objs for v in obj.data.vertices]
    return [tuple(round(fn(p[k] for p in verts),6) for k in range(3)) for fn in (min,max)]
def read(name):
    bpy.ops.import_scene.fbx(filepath=str(art/(name+'.fbx')),use_anim=False,use_image_search=False,
        mtl_name_collision_mode='REFERENCE_EXISTING')
    return list(bpy.context.selected_objects)
def proof():
    reset()
    objs=read('Scout')
    def place(group,offset,angle):
        q=Quaternion(Z,angle)
        for o in group:
            o.location=V(offset)+q@o.location
            o.rotation_euler=(q@o.rotation_euler.to_quaternion()).to_euler()
    place(objs,(-.47,0,0),.08)
    objs2=read('ScoutWalk')
    place(objs2,(.47,0,0),-.45)
    s=bpy.context.scene
    s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=3
    s.cycles.max_bounces=2;s.cycles.use_denoising=True
    s.render.resolution_x=940;s.render.resolution_y=960;s.render.resolution_percentage=100
    s.world=bpy.data.worlds.new("World");s.world.color=(.25,.29,.4)
    bpy.ops.mesh.primitive_plane_add(size=200,location=(0,0,-.001))
    bpy.context.object.data.materials.append(mat('night'))
    bpy.ops.object.camera_add(location=(0,-6,1.90))
    cam=s.camera=bpy.context.object
    target=V((0,-.13,.91))
    cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
    cam.data.type='ORTHO';cam.data.ortho_scale=2.34
    for p,energy,color,d in [((-2,-3,3.5),160,(1,.83,.7),2.4),((1,1.5,3.4),260,(.8,.88,1),2),
                                ((2,-3,1.6),80,(.85,.93,1),2.2)]:
        bpy.ops.object.light_add(type='AREA',location=p);l=bpy.context.object
        l.rotation_euler=(target-l.location).to_track_quat('-Z','Y').to_euler()
        l.data.energy=energy;l.data.color=color;l.data.size=d

    s.render.filepath=str(Path(tempfile.gettempdir())/'podz-scout-inspect.png')
    bpy.ops.render.render(write_still=True)
export(False)
export(True)
if '--proof' in sys.argv:proof()
