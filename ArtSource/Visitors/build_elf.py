"""Saffron, the moon-garden scribe. Original seated and travelling tavern visitor.
Blender 5.3, metres, facing -Y. From this directory, in a separate process:
blender --background --factory-startup --python-exit-code 1 --python build_elf.py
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
 'skin':('CF8558',0,.67),'lip':('A44440',0,.63),'shade':('904536',0,.81),
 'ink':('25182F',0,.73),'ivory':('FFF1CD',0,.65),'jade':('44C594',.12,.31),
 'shell':('EFDAC0',.04,.55),'dove':('B697A0',0,.65),'pearl':('FFEDCE',.09,.4),
 'wine':('602C63',0,.77),'orchid':('9C4877',0,.7),'night':('34243E',0,.84),
 'brass':('B67336',.50,.42),'gold':('F1B852',.55,.31),'amber':('EE6844',.08,.34),
 'leather':('633634',0,.73),'oak':('965535',0,.66),'pine':('1A4946',0,.75),
 'leaf':('54AA74',0,.68),'paper':('F7CE89',0,.77)
}
def rgb(h):
    def linear(v):
        c=int(v,16)/255
        return c/12.92 if c<=.04045 else ((c+.055)/1.055)**2.4
    return tuple(linear(h[i:i+2]) for i in (0,2,4))+(1,)
def mat(k):
    if k in mats:return mats[k]
    h,metal,rough=palette[k]
    m=bpy.data.materials.new('Elf_'+k.capitalize()+'_'+h)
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
 (1.118, .017,-.123,.019),(1.126,.038,-.101,.051),
 (1.143,.065,-.077,.074),(1.163,.080,-.063,.084),
 (1.184,.094,-.051,.094),(1.204,.100,-.046,.101),
 (1.219,.101,-.042,.103),(1.234,.101,-.041,.104),
 (1.248,.101,-.039,.106),(1.261,.102,-.037,.110),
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
    section('07 Portrait | cinnamon',lift)
    shape([(z,0,y,w,d) for z,w,y,d in face],'skin',32,True,sculpt)
    # Single tapered bridge and nostril wings.
    shape([(1.178,0,-.148,.005,.006),(1.182,0,-.155,.014,.009),
           (1.189,0,-.158,.018,.016),(1.198,0,-.154,.015,.017),
           (1.212,0,-.145,.012,.014),(1.242,0,-.139,.009,.010),
           (1.26,0,-.136,.014,.009)],'skin',12)
    # Bent cupid's bow, a small lifted smile.
    arc([(-.028,-.145,1.167),(-.013,-.156,1.160),(.013,-.156,1.158),(.028,-.145,1.167)],
        [.001,.003,.0041,.0041,.003,.001],'lip',6,6,Z,.75)
    cord([(-.029,-.145,1.167),(-.015,-.152,1.166),(-.007,-.153,1.168),(0,-.154,1.166),
          (.007,-.153,1.168),(.015,-.152,1.166),(.029,-.145,1.167)],
         [.0005,.002,.0024,.0017,.0024,.002,.0005],'lip',6,Z)
    arc([(-.026,-.147,1.166),(0,-.161,1.162),(.026,-.147,1.166)],
        [.0004,.0009,.001,.001,.0009,.0004],'shade',6,5,Z)
    for s in (-1,1):
        ball((s*.014,-.153,1.185),(.009,.007,.005),'skin',8,4)
        ball((s*.0127,-.1595,1.183),(.004,.0015,.0016),'shade',7,3)
        # Palm-leaf ear, inset ridge and helix. Angular sweep, pointed slightly up and back.
        outline=[(.084,-.053,1.238),(.113,-.044,1.256),(.146,-.033,1.263),(.179,-.016,1.272),
            (.229,.010,1.303),(.205,.005,1.271),(.174,-.004,1.24),(.139,-.014,1.211),
            (.112,-.028,1.192),(.098,-.040,1.194),(.088,-.051,1.208)]
        rim=[V((s*x,y,z)) for x,y,z in outline]; ctr=V((s*.126,-.031,1.230))
        rail([[p.lerp(ctr,.43)+Y*.021 for p in rim],[p+Y*.003 for p in rim],
              [p.lerp(ctr,.16)-Y*.005 for p in rim],[p.lerp(ctr,.32)-Y*.005 for p in rim],
              [p.lerp(ctr,.78)+Y*.004 for p in rim]],['skin','skin','skin','lip'],True)
        arc([(s*.106,-.047,1.213),(s*.12,-.036,1.234),(s*.17,-.014,1.248)],
            [.002,.0035,.0033,.003,.002,.0005],'skin',6,5,Z)
        # Ear jewellery.
        oval((s*.116,-.043,1.190),.012,.017,.0027,'gold')
        jewel((s*.116,-.044,1.158),.0085,.015,.005,'gold')
        jewel((s*.116,-.048,1.158),.0055,.010,.004,'jade')
        for x,y,z in [(.151,-.019,1.225),(.16,-.015,1.232)]:
            ball((s*x,y,z),.004,'gold',7,4)
        # The almond-shaped whites follow the head curvature, preserving both eye corners.
        section('08 Eyes | chrysoprase',lift)
        mid=V((s*.043,0,1.233))
        def eyep(dx,dz,dep):
            x=s*(.043+dx);z=1.233+dz+dx*.13
            return V((x,face_at(x,z)-dep,z))
        outline=[(-.028,-.001),(-.021,.006),(-.010,.011),(.002,.012),(.015,.009),(.025,.004),
                 (.031,.002),(.021,-.004),(.009,-.009),(-.003,-.010),(-.016,-.008),(-.024,-.005)]
        rail([[eyep(x*t,z*t,h) for x,z in outline] for t,h in [(1,-.001),(1,.002),(.66,.005),(.21,.006)]],'ivory')
        ep=eyep(-.002,.0004,.0062)
        a=V((s*.905,.426,.075)).normalized();front=a.cross(Z).normalized()*s
        basis=(a,-front,Z)
        for r,h,c in [(.010,.0002,'ink'),(.0084,.0011,'jade'),(.005,.0021,'ink')]:
            ball(ep+front*h,(r*.94,.0019,r),c,12,4,basis)
        ball(ep+a*.0024+front*.004+Z*.004,.0022,'ivory',7,3)
        cord([eyep(x,z,.0039) for x,z in outline[:7]+[(.041,.006)]],
             [.0005,.0018,.0025,.003,.0033,.0032,.0025,.0003],'ink',6,Z)
        cord([eyep(x,z,.0028) for x,z in outline[6:]+[outline[0]]],
             [.002,.0014,.001,.0007,.0006,.0004,.0001],'shade',5,Z)
        brow=[(.015,1.259),(.024,1.261),(.047,1.268),(.060,1.268),(.076,1.259),(.081,1.255)]
        cord([(x*s,face_at(x,z)-.0025,z) for x,z in brow],[.001,.004,.004,.003,.0019,.0003],'leather',6,Z,.72)
        for x,z,r in [(.044,1.208,.0018),(.054,1.211,.0014),(.061,1.207,.0016),(.070,1.214,.0015),(.037,1.211,.001)]:
            ball((s*x,face_at(x,z)-.001,z),(r,r*.8,r),'shade',6,3)
        section('07 Portrait | cinnamon',lift)

def hair():
    section('09 Hair | silver willow',lift)
    # Curved hairline lifting clear of brows; back falls toward shoulder cape.
    cap=[]
    for t in (0,.16,.35,.57,.78,.92,.99):
        row=[]
        for a in angles(28):
            edgez=1.192+.122*cos(a)-.010*cos(2*a)+.009*sin(a*3)
            edgephi=atan2(edgez-1.255,.146)
            phi=edgephi+(pi/2-edgephi)*t
            row.append(V((.122*sin(a)*cos(phi),-.022-.153*cos(a)*cos(phi),1.255+.160*sin(phi))))
        cap.append(row)
    rail(cap,'dove',True)
    shape([(.930,0,.081,.09,.023),(.996,0,.069,.125,.057),(1.098,0,.061,.122,.069),
        (1.203,0,.051,.112,.069),(1.278,0,.043,.109,.081),(1.347,0,.019,.09,.072)],'dove',18)
    # Feathered cowl of separate large locks combed to the back, with fine glints.
    for i in range(-5,6):
        a=i*.298
        p=bez([(.040+.022*sin(a),-.03,1.393),(.153*sin(a),.17*cos(a)-.019,1.432),
               (.118*sin(a),.171*cos(a),1.258),(.128*sin(a),.090*cos(a)+.048,1.122),
               (.114*sin(a),.073*cos(a)+.024,.937+.03*cos(5*a))],9)
        n=V((sin(a),cos(a),.02));wide=V((cos(a),-sin(a),.02))
        radii=[.015,.027,.034,.034,.034,.033,.028,.023,.001]
        cord(p,radii,'shell' if i%4!=1 else 'dove',8,wide,.62)
        if i%2==0:
            cord([v+n*r*.605 for v,r in zip(p,radii)],[.001,.002,.003,.003,.003,.002,.0018,.001,.0004],'pearl',4,wide)
    # Side part scales into compact locks. Long left fringe and curled right temple.
    for s in (-1,1):
        for j in range(4):
            o=j*.018
            p=bez([(.036,-.129+o*.72,1.355+j*.012),(.015+s*.061,-.186+o*.60,1.339+j*.019),
                   (.118*s,-.134+o,1.308+j*.014),(.111*s,-.063+o,1.252+j*.001),
                   (s*.106,.013+o,1.183+j*.011)],9)
            rr=[.010,.020,.024,.027,.025,.022,.021,.018,.002]
            cord(p,rr,'shell' if j!=2 else 'pearl',8,Y,.86)
            if j<3:
                cord([v+V((s*.24,-.786,.18))*r for v,r in zip(p,rr)],[.001,.003,.003,.002,.002,.002,.002,.001,.0005],'pearl' if j!=2 else 'shell',4,Z)
        p=bez([(s*.087,-.097,1.31),(s*.102,-.078,1.241),(s*.087,-.096,1.188),
               (s*.126,-.106,1.148),(s*.104,-.12,1.114 if s<0 else 1.084)],10)
        rr=[.019,.018,.016,.013,.011,.008,.007,.006,.004,.0004]
        cord(p,rr,'shell',8,X,.72)
        cord([v-Y*r*.68 for v,r in zip(p,rr)],[r*.16 for r in rr],'pearl',5,X)
    # The braided tail crosses the forward shoulder on the viewer's left.
    trail=bez([(-.09,.042,1.211),(-.153,.06,1.146),(-.166,-.088,1.123),
               (-.110,-.179,.977),(-.153,-.154,.874)],33)
    cord(trail[::4],[.016,.017,.017,.016,.015,.014,.012,.010,.008],'dove',8,X,.76)
    for i in range(8):
        p=trail[i*4:i*4+5]
        w=.030-i*.00175
        for s in (-1,1):
            q=[v+V((s*d*w,-w*(.23+.10*s),0)) for v,d in zip(p,(.53,.56,.35,-.03,-.32))]
            cord(q,[w*.54,w*.70,w*.72,w*.69,w*.56],'shell' if s==-1 else 'pearl',7,X,.76)
    cord([(-.153,-.154,.890),(-.153,-.154,.870),(-.149,-.153,.864)],[.022,.020,.018],['brass','gold'],10)
    cord([(-.151,-.154,.866),(-.151,-.154,.836),(-.136,-.159,.806),(-.144,-.16,.782)],
         [.015,.024,.017,.001],'shell',9,X,.68)
    # Gold ivy circlet curves around the skull, with cabochon at the brow.
    section('10 Circlet | moon seed',lift)
    for s in (-1,1):
        p=bez([(0,-.157,1.285),(s*.048,-.177,1.318),(s*.106,-.138,1.304),(s*.125,-.040,1.272)],11)
        cord(p,.0036,'gold',6,Z)
        for j in (3,5,7):
            a=p[j];b=p[j+1]+Z*.015+X*(s*.006)
            leaf(a-Y*.001,b,.0054,'gold',V((s*.38,-1,0)))
            ball(a-Y*.002,.0043,'brass',6,3)
    jewel((0,-.157,1.289),.014,.021,.006,'gold')
    jewel((0,-.162,1.289),.008,.014,.005,'jade')
    ball((0,-.162,1.265),.003,'gold',7,4)

def torso():
    section('01 Tunic | damson velvet',lift)
    # Seat contact patch and fitted garment on a slightly leaning torso.
    shape([(.46,0,0,.124,.102),(.48,0,-.007,.148,.123),(.543,0,-.01,.164,.134),
           (.592,0,-.01,.148,.123),(.661,0,-.011,.122,.10),(.70,0,-.017,.116,.096),
           (.757,0,-.019,.113,.095),(.811,0,-.022,.128,.107),(.890,0,-.029,.151,.124),
           (.95,0,-.027,.16,.119),(1.006,0,-.017,.166,.090),(1.038,0,-.019,.075,.067)],
          ['night','night','wine','wine','wine','wine','wine','wine','wine','wine','wine'],24)
    shape([(.990,0,-.024,.064,.065),(1.056,0,-.020,.056,.052),(1.10,0,-.016,.047,.052),
           (1.15,0,-.034,.058,.066),(1.195,0,-.019,.068,.074)],'skin')
    section('02 Mantle | scalloped apricot piping',lift)
    def hem(q,j,a):
        if j<3:q.z+=(.081-.010*j)*(1-cos(a))*.5+.011*cos(7*a)
        return q
    shape([(.849,0,-.020,.207,.151),(.859,0,-.020,.207,.152),(.880,0,-.020,.209,.153),
           (.958,0,-.018,.228,.147),(1.008,0,-.014,.216,.123),(1.042,0,-.011,.159,.098),
           (1.061,0,-.015,.097,.082),(1.088,0,-.015,.080,.072)],
          ['brass','orchid','night','night','wine','wine','wine'],32,True,hem)
    # Cowl folds stack towards the throat.
    for j,(z,w,d) in enumerate([(.999,.179,.157),(1.025,.152,.141),(1.052,.125,.123),(1.070,.104,.106)]):
        def drape(q,k,a):
            q.z-=.056*max(0,cos(a))**1.5+.012*sin(a)*(-1)**j
            return q
        shape([(z-.006,0,-.024,w*.95,d),(z+.005,0,-.024,w,d+.003),(z+.026,0,-.024,w*.97,d-.006)],
              ['orchid' if j%2 else 'wine','wine' if j%2 else 'orchid'],22,True,drape)
    for s in (-1,1):
        # Gilded ivy on the mantle, embroidered rays to the clasp.
        p=[]
        for j in range(16):
            a=s*j*.112
            p.append(hem(V((.211*sin(a),-.020-.155*cos(a),.873)),0,a))
        cord(p,.0028,'gold',5,Z)
        for j in range(2,14,2):
            a=s*j*.112
            u=V((s*cos(a),abs(sin(a))*.7,0))
            n=V((sin(a),-cos(a),.05))
            base=p[j]+n*.002
            leaf(base,base+Z*.029-u*.012+n*.001,.008,'brass' if j%4==0 else 'gold',n)
        arc([(s*.012,-.175,.919),(s*.070,-.178,.936),(s*.139,-.151,.968),(s*.199,-.077,1.001)],.0026,'gold',9,5,Z)
    # Articulated pendant in a four-petal setting.
    loc=V((0,-.178,.923))
    oval(loc,.030,.034,.004,'brass')
    for i in range(4):
        v=X*cos(i*pi/2)+Z*sin(i*pi/2)
        leaf(loc+v*.012,loc+v*.049,.010,'gold')
    jewel(loc-Y*.003,.021,.028,.010,'gold')
    jewel(loc-Y*.012,.014,.020,.01,'jade')
    ball((-.004,-.201,.929),.003,'ivory',7,3)
    for j in range(3):ball((0,-.186,.872-j*.009),.004,'gold',6,3)
    jewel((0,-.186,.829),.011,.021,.005,'jade')
    if walk:
        # Overdress conceals the trouser join but stops above the knee pivots.
        shape([(.377,0,-.010,.184,.137),(.386,0,-.010,.184,.137),(.403,0,-.010,.182,.138),
               (.411,0,-.010,.182,.138),(.540,0,-.010,.176,.141),(.608,0,-.011,.153,.125),
               (.688,0,-.014,.128,.109)],['brass','orchid','gold','wine','wine','wine'],22)
        for s in (-1,1):
            cord([(s*.041,-.145,.379),(s*.058,-.145,.540),(s*.044,-.126,.607),
                  (s*.041,-.117,.679)],.0032,'brass',5,X)
            leaf((0,-.151,.424),(s*.032,-.151,.478),.009,'gold')
        jewel((0,-.152,.489),.012,.031,.004,'jade')
    # High leather girdle and gold chevron fillet.
    section('03 Girdle | folio & belt',lift)
    shape([(.675,0,-.018,.129,.109),(.685,0,-.018,.13,.110),(.726,0,-.018,.124,.106),
           (.734,0,-.018,.125,.107)],['brass','leather','brass'],24)
    for s in (-1,1):
        arc([(s*.101,-.097,.851),(s*.080,-.125,.797),(s*.032,-.128,.733)],.0045,'orchid',6,6,X)
        for j in range(4):
            a=(j+1)*.30
            ball((s*.128*sin(a),-.018-.110*cos(a),.706),.0042,'gold',6,3)
    jewel((0,-.131,.704),.037,.034,.008,'gold')
    jewel((0,-.138,.704),.024,.021,.007,'pine')
    jewel((0,-.145,.704),.012,.014,.006,'jade')

def legs():
    for s in (-1,1):
        section('LegL' if s>0 else 'LegR')
        hip=V((s*.080,-.007,.529+lift))
        knee=V((s*.080,-.026,.493)) if walk else V((s*.083,-.384,.518))
        ankle=V((s*.085,0,.095)) if walk else V((s*.082,-.376,.095))
        # Breeches, tucked below the knee, and petals of an over-tunic.
        path=[hip.lerp(knee,t) for t in (0,.23,.52,.88,1.0,1.05)]
        if not walk:path[0].z=.542
        cord(path,[.080,.079,.071,.064,.062,.043],'night',14,X,.88)
        ball(knee,(.063,.063,.062),'night',12,5)
        a=Z if not walk else -Y
        q=[hip.lerp(knee,t)+a*.009 for t in (0,.25,.73,.82,.86,.90)]
        cord(q,[.083,.084,.081,.079,.079,.078],['wine','wine','orchid','gold','wine'],12,X,.85)
        cord([hip.lerp(knee,t)+a*.083 for t in (.12,.52,.83)],.004,'orchid',5,X)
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
        jewel(ankle+V((0,-.087,.274)),.016,.027,.008,'gold')
        jewel(ankle+V((0,-.094,.274)),.009,.017,.004,'pine')
        for j in range(4):
            for d in (-1,1):
                cord([ankle+V((d*.023,-.052-.004*j,.078+.035*j)),
                      ankle+V((0,-.062-.004*j,.098+.035*j)),
                      ankle+V((-d*.023,-.052-.004*j,.115+.035*j))],.0028,'oak',5,X)
        tongue=ankle+V((s*.015,-.127,-.023))
        leaf(tongue+V((0,.04,.023)),tongue+V((s*.007,-.047,-.007)),.016,'brass',Z,'gold')
        # Outseam: discreet golden stitch.
        cord([ankle+V((s*x,y,z)) for x,y,z in ((.047,-.002,.05),(.053,-.003,.119),(.061,-.009,.20),(.062,-.010,.242))],.0027,'oak',5,Y)

def arms():
    section('04 Sleeves | velvet & gold',lift)
    shoulder=V((.182,-.023,.969))
    for s in (-1,1):
        o=V((s*shoulder.x,shoulder.y,shoulder.z))
        elbow=V((s*.221,-.104,.738 if s<0 else .763))
        wrist=V((.173,-.232,.910)) if s>0 else V((-.111,-.227,.719))
        # Gathered sleeve, elbow, fitted sleeve with rolled contrasting cuff.
        d=elbow-o
        cord([o+d*t for t in (-.105,.14,.42,.55,.62,.72,.79,.97,1.04)],
             [.037,.060,.066,.064,.064,.059,.052,.047,.043],
             ['wine','wine','wine','orchid','wine','brass','night','night'],14,X,.95)
        ball(elbow,.047,'night',12,6)
        d=wrist-elbow
        q=[elbow+d*t for t in (0,.15,.37,.59,.65,.76,.82,.90,1.0)]
        cord(q,[.048,.051,.048,.040,.046,.049,.049,.047,.041],
             ['night','night','night','brass','wine','gold','wine','orchid'],12,Z if s<0 else X)
        cord([elbow+d*.78,wrist],[.032,.029],'skin',10,X)
        # Three embroidered slashes along the outside of the cuff.
        n=(d.cross(V((s,0,.2))).cross(d)).normalized()
        p=elbow+.774*d+n*.047
        jewel(p,.007,.014,.005,'gold',d.normalized(),n.cross(d).normalized())
    section('05 Hands | field notes',lift)
    # A loose grip, fingers curling over the flower stem.
    ball((.17,-.246,.928),(.032,.032,.046),'skin',10,6)
    for j in range(4):
        z=.951-j*.014
        cord([(.188,-.248,z),(.182,-.269,z+.001),(.16,-.278,z),(.148,-.269,z-.002),(.146,-.259,z-.003)],
             [.009,.009,.008,.007,.0055],'skin',7,Z)
    cord([(.151,-.238,.917),(.14,-.244,.938),(.139,-.263,.95),(.151,-.268,.951)],
         [.013,.012,.010,.007],'skin',8,Z)
    ball((.150,-.275,.951),(.005,.002,.004),'shell',6,3)
    # Bound herbal notebook, angled up and supported by the other forearm.
    cen=V((-.037,-.193,.721))
    u=V((.995,-.048,.086)).normalized()
    v=V((.043,.437,.898))
    n=u.cross(v).normalized();v=n.cross(u).normalized()
    def page(x,z,k=0):return cen+u*x+v*z+n*k
    def cover(w,h,front,back,col):
        r=.009
        poly=[(-w+r,-h),(w-r,-h),(w,-h+r),(w,h-r),(w-r,h),(-w+r,h),(-w,h-r),(-w,-h+r)]
        rail([[page(x,z,d) for x,z in poly] for d in (back,front)],col,False)
    cover(.104,.127,.019,-.019,'paper')
    for k in (-1,1):cover(.110,.131,k*.023+.005,k*.023-.005,'pine')
    cord([page(-.104,-.131),page(-.104,.131)],.025,'pine',10,n,.58)
    for z in (-.105,-.080,.080,.105):
        cord([page(-.104,z-.005),page(-.104,z+.005)],.026,'brass',9,n,.65)
    cord([page(x,z,.029) for x,z in [(-.085,-.108),(.088,-.108),(.088,.108),(-.085,.108)]],
         .0026,'brass',5,n,1,True,True)
    oval(page(0,.016,.029),.051,.062,.003,'brass',u,v,17)
    cord([page(0,-.061,.03),page(-.009,.023,.03),page(.009,.079,.03)],.0025,'gold',5,n)
    for j in range(3):
        for s in (-1,1):
            base=page(-.005,-.035+j*.031,.031)
            tip=page(s*(.038-j*.003),-.010+j*.030,.031)
            leaf(base,tip,.010,'gold' if j==2 else 'leaf',n,'gold')
    # Tight yet individually modelled fingers at the bottom edge.
    ball((-.096,-.258,.701),(.037,.034,.040),'skin',10,5)
    for j in range(4):
        z=-.012-j*.014
        cord([(-.106,-.261,.71-j*.012),page(-.046,z,.049),page(-.021,z-.004,.046),page(.000-j*.002,z-.006,.036)],
             [.009,.009,.008,.005],'skin',7,v)
    cord([(-.115,-.249,.699),page(-.083,-.001,.052),page(-.085,.026,.038)],
         [.014,.013,.006],'skin',8,u)
    # The satchel's specimen, a five-flower sprig with a hooked tip.
    section('06 Specimen | saffron stars',lift)
    twig=bez([(.138,-.248,.824),(.180,-.280,1.009),(.213,-.272,1.079),(.184,-.285,1.153)],11)
    cord(twig,[.004-i*.00027 for i in range(11)],'pine',6,X)
    for j in range(3,9):
        s=(-1)**j
        base=twig[j];tip=base+V((s*(.071-.004*j),-.006,.029+(j%3)*.005))
        leaf(base,tip,.012,'leaf' if j%3 else 'pine',-Y,'gold')
    for j,(dx,dz,r) in enumerate([(.051,.039,.014),(-.040,.042,.013),(.046,.043,.017),(-.021,.042,.014),(.012,.019,.019)]):
        o=twig[6+j];p=o+V((dx,-.009,dz))
        cord([o,p],[.0024,.0013],'pine',5,X)
        for a in angles(5):
            w=V((cos(a),0,sin(a)))
            leaf(p,p+w*r-Y*r*.30,r*.40,'amber' if j%2==0 else 'paper')
        ball(p-Y*.004,.005,'gold',7,3)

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
def export(standing):
    global lift,walk
    walk=standing;lift=.371 if standing else 0.
    name='ElfWalk' if walk else 'Elf'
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
        bpy.ops.wm.save_as_mainfile(filepath=str(here/'Elf.blend'),check_existing=False,compress=True)
    bpy.ops.object.select_all(action='DESELECT')
    if walk:
        out=[mesh('Body',[k for k in parts if not k.startswith('Leg')])]
        out.extend(mesh(k,[k]) for k in ('LegL','LegR'))
    else:out=[mesh('Elf',parts)]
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
    assert abs(actual[0][2])<.0001 and 1.37+lift<actual[1][2]<1.49+lift,actual
    assert actual[0][1]>-.63 and actual[1][1]<.17,actual
    assert set(o.name for o in imported)==({'Body','LegL','LegR'} if standing else {'Elf'})
    for o in imported:
        assert o.type=='MESH' and o.location.length<.0001 and all(len(f.vertices)==3 for f in o.data.polygons)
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
    objs=read('Elf')
    for o in objs:o.location.x=-.56
    objs2=read('ElfWalk')
    for o in objs2:o.location.x=.56;o.rotation_euler.z=-.6
    objs3=read('Elf')
    for o in objs3:o.location=(0,0,.04);o.rotation_euler.z=0
    s=bpy.context.scene
    s.render.engine='CYCLES';s.cycles.device='CPU';s.cycles.samples=5
    s.cycles.max_bounces=2;s.cycles.use_denoising=True
    s.render.resolution_x=1180;s.render.resolution_y=1000;s.render.resolution_percentage=100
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
    for o in objs3:o.hide_render=True
    s.render.filepath=str(Path(tempfile.gettempdir())/'podz-elf-inspect.png')
    bpy.ops.render.render(write_still=True)
    for o in objs3:o.hide_render=False
    s.render.resolution_x=760;s.render.resolution_y=760
    cam.location=(.23,-3,1.38);cam.data.ortho_scale=.57
    cam.rotation_euler=(V((0,-.08,1.25))-cam.location).to_track_quat('-Z','Y').to_euler()
    s.render.filepath=str(Path(tempfile.gettempdir())/'podz-elf-profile.png')
    bpy.ops.render.render(write_still=True)
export(False)
export(True)
if '--proof' in sys.argv:proof()
