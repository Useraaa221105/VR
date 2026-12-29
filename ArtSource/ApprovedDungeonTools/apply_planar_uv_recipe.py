
import math as m, pathlib as P, random, json
from PIL import Image,ImageDraw,ImageFont
import numpy as np
from collections import defaultdict
BASE=P.Path(__file__).resolve().parents[2]/'Assets/Game/Player/Tools/ApprovedToolArt'
R=P.Path(__import__('tempfile').gettempdir())/'PodzApprovedTools'/'PlanarUV_reproduced'
E=R
R.mkdir(parents=True, exist_ok=True); E.mkdir(parents=True, exist_ok=True)
pal=[(157,157,150),(158,101,47),(74,79,40),(92,57,38),(185,145,98),(105,106,108),(219,220,217),(116,109,102)]
def atlas():
 w=1024; a=np.zeros((w,w,3)); n=a.copy(); met=a.copy()
 rr=np.random.default_rng(42); ys,xs=np.mgrid[0:512,0:256]
 for j,b in enumerate(pal):
  noise=rr.normal(0,1,(512,256)); grain=rr.uniform(0,2*m.pi,256)
  if j==1:
   h=.35*np.sin(xs*.33+.85*np.sin(ys*.022)+.25*np.sin(xs*.13+ys*.044))+.12*np.sin(xs*2+ys*.04)+.09*noise
  elif j in (2,4): h=.23*np.sin(xs*.67+ys*1.14)+.13*np.cos(xs*.69-ys*.42)+.08*noise
  else:
   dx=np.zeros_like(noise)
   for _ in range(85):
    cx,cy=rr.uniform(0,256),rr.uniform(0,512); rad=rr.uniform(2,27)
    dx-=.24*np.exp(-((xs-cx)**2+(ys-cy)**2)/rad**2)
   h=dx+ .13*np.sin(ys*1.8+xs*.1) + .065*noise
  y,x=(1-j//4)*512,j%4*256
  if j in (0,5,6,7):
   d1=np.full_like(noise,1e9);d2=d1.copy();chosen=np.zeros_like(noise)
   for _ in range(390 if j==7 else 560):
    cx,cy=rr.uniform(0,256),rr.uniform(0,512); amp=rr.uniform(-1,1)
    ds=(xs-cx+6*np.sin(ys/19.0))**2+(ys-cy+8*np.sin(xs/17.0))**2
    first=ds<d1
    d2=np.where(first,d1,np.minimum(d2,ds));d1=np.minimum(d1,ds)
    chosen=np.where(first,amp,chosen)
   hammered=1-np.exp(-(d2**.5-d1**.5)/6)
   scratches=np.zeros_like(noise)
   for _ in range(120):
    x0,y0=rr.uniform(0,256),rr.uniform(0,512); lean=rr.uniform(-1.3,1.3); length=rr.uniform(3,27)
    scratches+=rr.uniform(-.45,.65)*np.exp(-((xs-x0+(ys-y0)*lean)**2/(.18 if j==6 else .7)+(ys-y0)**2/length**2))
   h=.48*h+.16*hammered+.105*chosen+.52*scratches
  brightness=1+h*(.62 if j in (0,5,6,7) else .26)
  for k in range(3):
   rust=0
   if j in (0,5,7):
    oxide=np.maximum(0,np.sin(xs*.047+np.sin(ys*.035))*np.sin(ys*.051+np.sin(xs*.027))-.38)
    rust=oxide*(38 if k==0 else (7 if k==1 else -18))
   a[y:y+512,x:x+256,k]=np.clip(b[k]*brightness+rust,0,255)
  ny,nx=np.gradient(h)
  norm=np.stack((-2*nx,-2*ny,np.ones_like(h)),axis=-1);norm/=np.linalg.norm(norm,axis=-1)[...,None]
  n[y:y+512,x:x+256]=(norm*.5+.5)*255
  met[y:y+512,x:x+256,0]=[220,2,2,2,2,238,249,230][j]
  met[y:y+512,x:x+256,1]=np.clip([155,100,86,111,87,137,202,112][j]+h*(80 if j in (0,5,6,7) else 43),0,255)
 for data,name in [(a,'ApprovedTools_Albedo.png'),(n,'ApprovedTools_Normal.png')]:
  Image.fromarray(data.astype('uint8'),'RGB').save(R/name)
 rgba=np.ones((w,w,4),dtype='uint8')*255
 rgba[:,:,0]=met[:,:,0];rgba[:,:,1]=0;rgba[:,:,2]=0;rgba[:,:,3]=met[:,:,1]
 Image.fromarray(rgba,'RGBA').save(R/'ApprovedTools_MetallicSmoothness.png')
def unit(a): return a/max(np.linalg.norm(a),1e-10)
class Mesh:
 def __init__(self):self.f=[]
 def poly(self,pts,mat,uv=None):
  pts=[np.asarray(p,float) for p in pts]
  self.f.append((pts,mat,uv or [(0,0),(1,0),(1,1),(0,1)][:len(pts)]))
 def tube(self,ps,r,mat,sides=8,caps=True):
  ps=np.asarray(ps,float);loops=[]
  if not hasattr(r,'__len__'):r=[r]*len(ps)
  for i,p in enumerate(ps):
   z=unit(ps[min(i+1,len(ps)-1)]-ps[max(i-1,0)])
   axis=np.array([0,1,0]) if abs(z[1])<.9 else np.array([0,0,1])
   x=unit(np.cross(axis,z));y=np.cross(z,x)
   loops.append([p+r[i]*(x*m.cos(j*m.tau/sides)+y*m.sin(j*m.tau/sides)) for j in range(sides)])
  self.loft(loops,mat,caps)
 def loft(self,loops,mat,caps=False,inside=False):
  for i in range(len(loops)-1):
   for j in range(len(loops[i])):
    k=(j+1)%len(loops[i]); pts=[loops[i][j],loops[i][k],loops[i+1][k],loops[i+1][j]]
    uv=[(j/len(loops[i]),i/(len(loops)-1)),((j+1)/len(loops[i]),i/(len(loops)-1)),((j+1)/len(loops[i]),(i+1)/(len(loops)-1)),(j/len(loops[i]),(i+1)/(len(loops)-1))]
    self.poly(pts[::-1] if inside else pts,mat,uv[::-1] if inside else uv)
  if caps:
   for idx,rev in ((0,True),(-1,False)):
    ring=loops[idx]; cen=np.mean(ring,axis=0)
    for j in range(len(ring)):
     k=(j+1)%len(ring); pts=[cen,ring[k],ring[j]] if rev else [cen,ring[j],ring[k]]
     self.poly(pts,mat,[(.5,.5),(.5+.47*m.cos(k*m.tau/len(ring)),.5+.47*m.sin(k*m.tau/len(ring))),(.5+.47*m.cos(j*m.tau/len(ring)),.5+.47*m.sin(j*m.tau/len(ring)))])
 def slab(self,outline,t,mat,axes=(0,2,1),base=0):
  a,b,c=axes 
  def p(q,d):
   v=[0,0,0];v[a],v[b],v[c]=q[0],q[1],d+base;return v
  mid=np.mean(outline,axis=0); ext=np.ptp(outline,axis=0)+1e-7
  def uv(q):return tuple((q-mid)/ext+.5)
  # XY normals consistent after mapping; reverse when swapping axes
  sgn=1 if axes in ((0,1,2),(1,2,0),(2,0,1)) else -1
  for j in range(len(outline)):
   k=(j+1)%len(outline);u,v=outline[j],outline[k]
   hi=[p(mid,t),p(u,t),p(v,t)];lo=[p(mid,-t),p(v,-t),p(u,-t)]
   uvh=[uv(mid),uv(u),uv(v)]
   self.poly(hi[::sgn],mat,uvh[::sgn]);self.poly(lo[::sgn],mat,[uv(mid),uv(v),uv(u)][::sgn])
   self.poly([p(u,-t),p(v,-t),p(v,t),p(u,t)][::sgn],mat)
 def wrap(self,z0,z1,r,m0,turns=7):
  pts=[(r*m.cos(t*m.tau*turns),r*m.sin(t*m.tau*turns),z0+(z1-z0)*t) for t in np.linspace(0,1,turns*9+1)]
  self.tube(pts,.0024,m0,5)
 def write(self,name):
  vertices={}; uvs={};faces=[]
  for pts,mat,coord in self.f:
   face=[]
   for p,(u,v) in zip(pts,coord):
    p=tuple(round(float(x),7) for x in p)
    uv=(round((mat%4+.04+.92*u)/4,7),round((mat//4+.04+.92*v)/2,7))
    if p not in vertices:vertices[p]=len(vertices)+1
    if uv not in uvs:uvs[uv]=len(uvs)+1
    face.append((vertices[p],uvs[uv]))
   if len(set(i for i,j in face))==len(face):faces.append(face)
  rows=['# Approved five-tool exhibit; meters, tool-root coordinates, one material atlas','o '+name]
  rows+=['v %.7f %.7f %.7f'%v for v in vertices];rows+=['vt %.7f %.7f'%v for v in uvs]
  rows+=['s off']+['f '+' '.join(str(i)+'/'+str(j) for i,j in a) for a in faces]
  (R/(name+'.obj')).write_text('\n'.join(rows)+'\n',encoding='ascii')
  pts=np.array(list(vertices))
  return {'triangles':sum(len(f)-2 for f in faces),'positions':len(vertices),'boundsMin':pts.min(axis=0).tolist(),'boundsMax':pts.max(axis=0).tolist()}
def loop(M,c,r1,r2,mat,thick,plane=(0,1),sides=24):
 pts=[]
 for j in range(sides+1):
  p=list(c);p[plane[0]]+=r1*m.cos(j*m.tau/sides);p[plane[1]]+=r2*m.sin(j*m.tau/sides);pts.append(p)
 M.tube(pts,thick,mat,6,False)
def t01():
 M=Mesh();M.tube([(0,0,z) for z in (.004,.014,.025,.10,.175,.245,.267)],[.009,.014,.014,.012,.014,.009,.008],1,12)
 M.tube([(0,0,.032),(0,0,.042),(0,0,.145),(0,0,.159)],[.013,.0145,.0145,.013],2,10);
 M.wrap(.033,.158,.0147,2,17)
 loop(M,(.012,-.012,.025),.010,.022,2,.0030,(0,2),20)
 M.tube([(0,0,.225),(0,0,.278)],.009,0)
 # Grid strips form three open through-slots, not painted marks.
 zs=[.267,.285,.302,.308,.316,.365,.373,.385,.399,.414,.421]
 widths=[.013,.028,.056,.061,.064,.067,.067,.066,.064,.058,.048]
 centers=[-.034,0,.034]; h=0.004
 def fl(x,z,y):return (x,y,z)
 for k in range(len(zs)-1):
  za,zb=zs[k:k+2];wa,wb=widths[k:k+2]
  slit=3<=k<=6
  aa=[-wa];bb=[-wb]
  if slit:
   ax=.0038 if k==3 else .0057;bx=.0038 if k==6 else .0057
   for c in centers:aa.extend((c-ax,c+ax));bb.extend((c-bx,c+bx))
  aa.append(wa);bb.append(wb)
  for j in range(len(aa)-1):
   if slit and j%2:continue
   p=[(aa[j],za),(aa[j+1],za),(bb[j+1],zb),(bb[j],zb)]
   uv=[((x+.07)/.14,(z-.267)/.155) for x,z in p]
   M.poly([fl(x,z,h) for x,z in p[::-1]],0,uv[::-1]);M.poly([fl(x,z,-h) for x,z in p],0,uv)
  def wall(a,b,swap=False):
   p=[fl(*a,h),fl(*b,h),fl(*b,-h),fl(*a,-h)]
   M.poly(p[::-1] if swap else p,0)
  wall((-wa,za),(-wb,zb),True);wall((wa,za),(wb,zb))
  if slit:
   for j in (1,3,5):
    wall((aa[j],za),(bb[j],zb));wall((aa[j+1],za),(bb[j+1],zb),True)
   if k==3:
    for j in (1,3,5):wall((aa[j],za),(aa[j+1],za),True)
   if k==6:
    for j in (1,3,5):wall((bb[j],zb),(bb[j+1],zb))
  if k==0:wall((-wa,za),(wa,za))
  if k==len(zs)-2:wall((-wb,zb),(wb,zb),True)
 for z in (.251,.269):M.tube([(0,-.013,z),(0,.014,z)],.0046,6,8)
 return M
def t02():
 M=Mesh()
 M.tube([(0,0,z) for z in (.004,.016,.06,.25,.37,.407)],[.011,.013,.012,.012,.015,.013],1,12)
 M.tube([(0,0,.026),(0,0,.139)],.013,3,8);M.wrap(.026,.139,.0138,3,12);M.wrap(.322,.404,.015,3,9)
 loop(M,(.021,-.006,.032),.016,.031,3,.003,(0,2),20)
 cr=.88; rad=.48
 for rr,dy in ((rad,0),(rad-.012,.001)):
  loop(M,(0,dy,cr),rr,rr,1,.0095,(0,2),42)
 N=14;steps=11
 def pt(i,j):
  t=j/steps; angle=(i+(.5 if j%2 else 0))*m.tau/N
  rr=rad*(.985-.925*t**2.65); y=-.38*(t**.94)
  return np.array([rr*m.cos(angle),y,cr+rr*m.sin(angle)])
 for j in range(steps):
  for i in range(N):
   a=pt(i,j)
   for b in (pt(i,j+1),pt(i+(-1 if j%2==0 else 1),j+1)):
    md=(a+b)*.5;md[1]-=.003
    M.tube([a,b],.00255 if j<9 else .00185,4,3,False)
 for i in range(N):M.tube([pt(i,steps),(0,-.392,cr)],.0014,4,4,False)
 for j in range(9):
  a=j*m.tau/9; c=(rad*m.cos(a),.001,cr+rad*m.sin(a))
  # closed leather lashings at several hoop points
  Q=[]
  for t in np.linspace(0,m.tau,13):Q.append((c[0]+.019*m.cos(t)*m.cos(a),c[1]+.014*m.sin(t),c[2]+.019*m.cos(t)*m.sin(a)))
  M.tube(Q,.0033,3,5,False)
 return M
def t03():
 M=Mesh()
 # transverse x thickness; front profile drawn in z/y, handedness accounted by slab axes
 handle=[(.002,-.009),(.012,-.015),(.121,-.015),(.147,-.008),(.15,.012),(.136,.017),(.016,.017),(.004,.012)]
 M.slab(handle,.012,3,(2,1,0))
 shape=[(.143,-.065),(.337,-.069),(.368,-.060),(.375,-.050),(.375,.032),(.151,.032)]
 M.slab(shape,.0048,5,(2,1,0))
 edge=[(.143,-.102),(.328,-.102),(.351,-.095),(.368,-.078),(.375,-.050),(.368,-.060),(.337,-.069),(.143,-.065)]
 # bevel strip separate front/back, welded silhouette
 for i in range(4):
  a,b=edge[i:i+2];c,d=([(.143,-.065),(.328,-.069),(.351,-.065),(.368,-.060),(.375,-.050)][i:i+2])
  for s in (-1,1):
   q=[(s*.0007,a[1],a[0]),(s*.0007,b[1],b[0]),(s*.0054,d[1],d[0]),(s*.0054,c[1],c[0])]
   M.poly(q[::-1] if s>0 else q,6)
 for z in (.029,.070,.116):M.tube([(-.013,0,z),(.013,0,z)],.0047,6,10)
 return M
def t04():
 M=Mesh();M.tube([(0,0,z) for z in (.004,.017,.07,.17,.265,.321)],[.012,.016,.014,.016,.018,.018],1,12)
 M.tube([(0,0,.024),(0,0,.032),(0,0,.163),(0,0,.174)],[.015,.016,.016,.0145],3,10);
 M.wrap(.024,.174,.0160,3,17)
 loop(M,(.019,0,.025),.015,.026,3,.003,(0,2),16)
 M.tube([(x,0,.32) for x in (-.086,-.080,-.065,-.048,0,.048,.065,.080,.086)],[.034,.046,.048,.049,.050,.049,.048,.046,.034],1,24)
 for x in (-.059,.059):
  M.tube([(x-.012,0,.32),(x-.010,0,.32),(x+.010,0,.32),(x+.012,0,.32)],[.047,.052,.052,.047],7,24,False)
  for j in range(8):
   a=j*m.tau/8;r0=.051;r1=.055
   M.tube([(x,m.cos(a)*r0,.32+m.sin(a)*r0),(x,m.cos(a)*r1,.32+m.sin(a)*r1)],.0049,6,8)
 return M
def t05():
 M=Mesh(); rad=.373
 def ring(t,z):return [(rad*t*m.cos(j*m.tau/56),rad*t*m.sin(j*m.tau/56),z) for j in range(56)]
 # convex front points +Z (existing strike-facing normal); back retains the hand room.
 stops=[.018,.15,.3,.49,.66,.80,.91,.98,1.0]
 outer=[ring(t,.111-.075*(t**2.10)) for t in stops]
 inner=[ring(t,.103-.075*(t**2.10)) for t in stops]
 M.loft(outer,7,False,True); M.loft(inner,7)
 for j in range(56):
  k=(j+1)%56
  M.poly([(0,0,.111),outer[0][j],outer[0][k]],7)
  M.poly([(0,0,.103),inner[0][k],inner[0][j]],7)
  M.poly([outer[-1][j],inner[-1][j],inner[-1][k],outer[-1][k]],7)
 # Equal physical metres per texel on the 256x512 iron tile.
 # Use a centered square in that cell; map both surfaces by the same xy.
 M.f=[(points,mat,[(.5+p[0]/(.746)*.91,.5+p[1]/(.746)*.455) for p in points]) if mat==7 else (points,mat,uv)
      for points,mat,uv in M.f]
 loop(M,(0,0,.034),rad,rad,5,.004,(0,1),56)
 for s in (-1,1):
  pts=[(s*(.372+dx),y,.038) for dx,y in [(0,-.043),(.022,-.051),(.046,-.036),(.049,-.017),(.049,.018),(.046,.036),(.022,.051),(0,.043)]]
  M.tube(pts,.0075,7,8)
  for y in (-.042,.042):M.tube([(s*.36,y,.035),(s*.36,y,.052)],.010,6,10)
 # Leather band crosses the concave side and stays legible when seen from behind.
 band=[(-.235,.035,.057),(-.19,.031,.000),(-.10,.024,-.033),(.045,.023,-.037),(.18,.028,.004),(.235,.035,.057)]
 for i in range(len(band)-1):
  x,u,z=band[i];X,U,Z=band[i+1]
  def face(sign):return [(x,-u,z+sign*.003),(X,-U,Z+sign*.003),(X,U,Z+sign*.003),(x,u,z+sign*.003)]
  M.poly(face(1),3);M.poly(face(-1)[::-1],3)
  for s in (-1,1):
   q=[(x,s*u,z-.003),(X,s*U,Z-.003),(X,s*U,Z+.003),(x,s*u,z+.003)]
   M.poly(q[::-1] if s<0 else q,3)
 for a,b in [((-.085,-.027 ,-.042),(-.04,-.027 ,-.042)),((-.04,-.027 ,-.042),(-.04,.027 ,-.042)),((-.04,.027 ,-.042),(-.085,.027 ,-.042)),((-.085,.027 ,-.042),(-.085,-.027 ,-.042)),((-.065,-.010 ,-.045),(-.065,.024 ,-.042))]:M.tube([a,b],.0035,6,6)
 for s in (-1,1):
  for y in (-.016,.016):M.tube([(s*.225,y,.049),(s*.225,y,.067)],.005,6,7)
 return M
def render(items):
 im=Image.new('RGB',(1400,850),(226,211,183));dr=ImageDraw.Draw(im)
 try: f=ImageFont.truetype('segoeui.ttf',24)
 except OSError: f=ImageFont.load_default()
 dr.text((28,20),'DUNGEON EQUIPMENT / mesh previews',fill=(62,45,33),font=f)
 cells=[(30,75,440,355),(478,75,440,355),(926,75,440,355),(80,440,460,370),(630,440,720,370)]
 for i,((name,M),(x,y,w,h)) in enumerate(zip(items,cells)):
  dr.rounded_rectangle((x,y,x+w,y+h),radius=15,fill=(245,231,207),outline=(189,159,118),width=2)
  views=[(x+10,y+8,w-20,h-48)] if i<4 else [(x+10,y+8,w//2-20,h-48),(x+w//2+10,y+8,w//2-20,h-48)]
  for vi,(vx,vy,vw,vh) in enumerate(views):
   fw=unit(np.array([(1 if vi==0 else -1)*.52,.75,.50 if i!=4 or vi==0 else -.8]))
   if i==1: fw=unit(np.array([.78,-.60,.14]))
   if i==4 and vi==0: fw=unit(np.array([.89,.34,.29]))
   if i==4 and vi==1:fw=unit(np.array([.30,.36,-1]))
   up=unit(np.array([-.34,-.25,1.]) if i<4 else np.array([0,1,0]))
   u=unit(np.cross(up,fw));v=np.cross(fw,u)
   pts=np.array([p for face,j,uv in M.f for p in face]); pr=pts@np.stack([u,v,fw]).T
   lo,hi=pr.min(axis=0),pr.max(axis=0);sc=min((vw-37)/max(1e-4,hi[0]-lo[0]),(vh-25)/max(1e-4,hi[1]-lo[1]))
   ctr=(lo+hi)/2
   data=[]
   for ps,j,uv in M.f:
    q=np.array(ps)@np.stack([u,v,fw]).T;n=unit(np.cross(ps[1]-ps[0],ps[2]-ps[0]))
    lit=.58+.42*abs(float(n@unit(np.array([-.2,.7,.5]))))
    c=tuple(int(min(255,b*lit+9)) for b in pal[j])
    p=[(vx+vw/2+(z[0]-ctr[0])*sc,vy+vh/2-(z[1]-ctr[1])*sc) for z in q]
    data.append((float(q[:,2].mean()),p,c))
   for z,p,c in sorted(data,key=lambda d:d[0]):dr.polygon(p,fill=c)
   if vi==0:
    icon=Image.new('RGBA',(256,256),(0,0,0,0)); di=ImageDraw.Draw(icon)
    fac=min(230/(max(hi[0]-lo[0],1e-4)*sc),230/(max(hi[1]-lo[1],1e-4)*sc))
    for z,pp,c in sorted(data,key=lambda d:d[0]):
     di.polygon([(128+(a-vx-vw/2)*fac,128+(b-vy-vh/2)*fac) for a,b in pp],fill=(*c,255))
    icon.save(R/(name+'_Icon.png'))
  dr.text((x+15,y+h-36),name.replace('_','  '),fill=(59,39,26),font=f)
 im.save(E/'ApprovedTools_MeshPreview.png')

def merge():
 for name in ['ApprovedTools_Albedo.png','ApprovedTools_Normal.png','ApprovedTools_MetallicSmoothness.png']:
  old=np.asarray(Image.open(BASE/name))
  new=np.asarray(Image.open(R/name)).copy()
  for k in (1,2,3,4):
   y,x=(1-k//4)*512,k%4*256
   new[y:y+512,x:x+256]=old[y:y+512,x:x+256]
   assert np.array_equal(new[y:y+512,x:x+256],old[y:y+512,x:x+256])
  Image.fromarray(new).save(R/name)
def topology(path):
 lines=path.read_text().splitlines()
 return ([x for x in lines if x.startswith('v ')],[tuple(p.split('/')[0] for p in x[2:].split()) for x in lines if x.startswith('f ')])
atlas(); merge()
M=t05(); stats=M.write('T05_Shield')
assert topology(BASE/'T05_Shield.obj')==topology(R/'T05_Shield.obj')
preview=Image.new('RGB',(1024,520),(234,222,198))
a=Image.open(R/'ApprovedTools_Albedo.png')
pieces=[(5,'Forged cleaver'),(7,'Cauldron iron'),(0,'Spatula steel'),(6,'Polished edge')]
dr=ImageDraw.Draw(preview)
for i,(k,t) in enumerate(pieces):
 y,x=(1-k//4)*512,k%4*256
 tile=a.crop((x,y+128,x+256,y+384))
 preview.paste(tile,(i*256,94))
 dr.text((i*256+16,64),t,fill=(48,39,34))
dr.text((18,24),'Map swatches from staged albedo atlas (not Unity lighting)',fill=(46,36,32))
preview.save(R/'IronAtlas_Swatches.png')
import hashlib
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
files=['T05_Shield.obj','ApprovedTools_Albedo.png','ApprovedTools_Normal.png','ApprovedTools_MetallicSmoothness.png']
manifest={name:{'before':sha(BASE/name),'staged':sha(R/name)} for name in files}
(R/'PlanarUV_manifest.json').write_text(json.dumps({'files':manifest,'unchanged':'ordered v and ordered face vertex topology exact match; nonmetal tile pixel values preserved','shield':stats},indent=2))
print(json.dumps(manifest))


