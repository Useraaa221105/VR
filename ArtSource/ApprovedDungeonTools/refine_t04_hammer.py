# Standalone T04 generator. Reads existing shared atlas and base construction utilities;
# only stages a new hammer OBJ and icon. Never writes Assets or other tools.
from pathlib import Path
import math as m, json, tempfile, hashlib, re
import numpy as np
from PIL import Image, ImageDraw
R=Path(__file__).resolve().parents[2]
if not (R/'Assets/Game/Player/Tools/ApprovedToolArt').is_dir():
    raise FileNotFoundError('Game art folder not found relative to this script')
E=Path(tempfile.gettempdir())/'PodzHammerArt'; E.mkdir(exist_ok=True)
source=(R/'ArtSource/ApprovedDungeonTools/generate_approved_tools.py').read_text(encoding='utf-8-sig')
# Avoid top-level path creation and atlas regeneration. Use exactly the existing mesh exporter.
base=source[source.index('def unit('):source.index('def t01(')]
exec(base,globals())
# Override write destination only after loading source functions.
project=R; R=E
M=Mesh()
# Keep old grip cross-section and winding geometry; never scale the contact handle.
M.tube([(0,0,z) for z in (.004,.017,.024,.032,.07,.163,.174,.265,.321)],[.012,.016,.013,.013,.013,.013,.013,.018,.018],1,12)
M.tube([(0,0,.024),(0,0,.032),(0,0,.163),(0,0,.174)],[.015,.016,.016,.0145],3,10)
M.wrap(.024,.174,.0160,3,17)
loop(M,(.019,0,.025),.015,.026,3,.003,(0,2),16)
# Raised iron collar at neck: grips and shaft unchanged around hands.
M.tube([(0,0,z) for z in (.240,.243,.251,.262,.266)],[.018,.021,.0225,.0225,.018],5,20,False)
M.tube([(0,0,z) for z in (.245,.247,.249)],[.0224,.023,.0224],6,20,False)
# Barrel of oak along X. Axis is preserved from the original mesh.
# Full solid head is 206mm long, radius 59mm at collars.
M.tube([(x,0,.32) for x in (-.091,-.083,-.068,-.050,0,.050,.068,.083,.091)],
       [.049,.055,.055,.054,.056,.054,.055,.055,.049],1,32,True)
# Eight subtle, inset longitudinal stave seams. Surface depth << grip/physics tolerance.
for j in range(8):
 a=(j+.5)*m.tau/8
 # Dark edges run precisely along local head; stop at caps.
 ps=[(x,m.cos(a)*rr,.32+m.sin(a)*rr) for x,rr in [(-.066,.0549),(-.048,.0539),(0,.0559),(.048,.0539),(.066,.0549)]]
 M.tube(ps,.00065,3,5,False)
# Fully modeled metal endcaps. Cap faces at local +/- .103, no exposed wooden ends.
for sign in (-1,1):
 # Use monotonically increasing x so all normals face outward.
 x=[sign*v for v in (.084,.087,.095,.100,.103)]
 radii=[.055,.059,.059,.058,.054]
 if sign<0: x=x[::-1];radii=radii[::-1]
 M.tube([(xx,0,.32) for xx in x],radii,5,32,True)
 # Bright bevel rim and engraved dark grooves, entirely behind the working plane.
 for pos,width,material,radius in [(.089,.002,6,.0595),(.096,.0025,6,.0595)]:
  xs=sorted([sign*(pos-width),sign*pos,sign*(pos+width)])
  M.tube([(xx,0,.32) for xx in xs],[radius-.0007,radius,radius-.0007],material,32,False)
 # Flat metal strike plate: exact same working plane, use cap material on exposed end only.
 # Distinct brighter face patch avoids z-fighting by replacing cap fan material below.
 # Twin decorative bands flanking the wood core, set below the main striking cap.
 # A single non-overlapping lathed profile: alternating worn iron and bright trim.
 bands=[(.057,.0555,7),(.059,.0578,0),(.061,.058,6),(.063,.0571,7),(.068,.0571,7),(.070,.058,6),(.072,.0573,7),(.075,.0573,7),(.077,.058,0),(.080,.058,6),(.082,.0554,7)]
 for (xa,ra,mat),(xb,rb,_) in zip(bands,bands[1:]):
  pair=[(sign*xa,ra),(sign*xb,rb)];pair.sort()
  M.tube([(xx,0,.32) for xx,rr in pair],[rr for xx,rr in pair],mat,32,False)
 # Eight rivet heads per main band, rounded low-profile domes.
 for j in range(8):
  a=j*m.tau/8; px=sign*.066
  pts=[(px,m.cos(a)*rr,.32+m.sin(a)*rr) for rr in (.0563,.058,.0592,.0599)]
  M.tube(pts,[.0034,.0036,.0026,.00055],6,10,True)
# Set exact endcap fan faces to bright hammered steel, leaving side walls iron.
for i,(pts,mat,uv) in enumerate(M.f):
 if len(pts)==3 and mat==5 and all(abs(abs(float(p[0]))-.103)<1e-8 for p in pts): M.f[i]=(pts,6,uv)
# Optional ridge above the handle head socket, selected geometry already under wood.
stat=M.write('T04_Hammer')
stat.update({'faceCenters': [[-.103,0,.32],[.103,0,.32]],'outerRadius':.0599,'unchangedGrip':True})
# Deterministic atlas-colored icon: same projected mesh, no new shared material or textures.
albedo=np.asarray(Image.open(project/'Assets/Game/Player/Tools/ApprovedToolArt/ApprovedTools_Albedo.png').convert('RGB'))
h,w=albedo.shape[:2]; palette=[]
for j in range(8):
 y=(1-j//4)*h//2; x=j%4*w//4
 palette.append(np.median(albedo[y+30:y+h//2-30,x+20:x+w//4-20],axis=(0,1)))
fw=unit(np.array([.50,.75,.50])); up=unit(np.array([-.34,-.25,1.])); u=unit(np.cross(up,fw));v=np.cross(fw,u); basis=np.stack([u,v,fw]).T
pts=np.array([p for face,j,uv in M.f for p in face]); pr=pts@basis;lo,hi=pr.min(axis=0),pr.max(axis=0); ctr=(lo+hi)/2
size=768;scale=.9*size/max(hi[0]-lo[0],hi[1]-lo[1]);pixels=np.zeros((size,size,4),dtype=np.uint8);depth=np.full((size,size),-np.inf)
light=unit(np.array([-.4,.8,.5]))
for points,j,coords in M.f:
 q=np.array(points)@basis; n=unit(np.cross(points[1]-points[0],points[2]-points[0]));lit=.48+.51*max(0,float(n@light));
 xy=np.column_stack([size*.5+(q[:,0]-ctr[0])*scale,size*.5-(q[:,1]-ctr[1])*scale]); uv=np.array(coords)
 for k in range(1,len(q)-1):
  ii=[0,k,k+1]; a,b,c=xy[ii]; xmin=max(0,int(np.floor(min(a[0],b[0],c[0])))); xmax=min(size-1,int(np.ceil(max(a[0],b[0],c[0]))));ymin=max(0,int(np.floor(min(a[1],b[1],c[1]))));ymax=min(size-1,int(np.ceil(max(a[1],b[1],c[1]))));
  if xmax<xmin or ymax<ymin:continue
  yy,xx=np.mgrid[ymin:ymax+1,xmin:xmax+1]; x=xx+.5; y=yy+.5; den=(b[1]-c[1])*(a[0]-c[0])+(c[0]-b[0])*(a[1]-c[1]);
  if abs(den)<1e-8:continue
  wa=((b[1]-c[1])*(x-c[0])+(c[0]-b[0])*(y-c[1]))/den;wb=((c[1]-a[1])*(x-c[0])+(a[0]-c[0])*(y-c[1]))/den;wc=1-wa-wb; zz=wa*q[0,2]+wb*q[k,2]+wc*q[k+1,2];mask=(wa>=-1e-7)&(wb>=-1e-7)&(wc>=-1e-7)&(zz>depth[ymin:ymax+1,xmin:xmax+1]);
  if not np.any(mask):continue
  uu=wa*uv[0,0]+wb*uv[k,0]+wc*uv[k+1,0];vv=wa*uv[0,1]+wb*uv[k,1]+wc*uv[k+1,1];tx=np.clip(((j%4+.04+.92*uu)/4*w).astype(int),0,w-1);ty=np.clip(((1-(j//4+.04+.92*vv)/2)*h).astype(int),0,h-1);rgb=np.clip(albedo[ty,tx]*lit+7,0,255).astype(np.uint8)
  block=pixels[ymin:ymax+1,xmin:xmax+1];block[mask,:3]=rgb[mask];block[mask,3]=255;depth[ymin:ymax+1,xmin:xmax+1][mask]=zz[mask]
img=Image.fromarray(pixels,'RGBA');img.save(E/'Hammer-preview.png');img.resize((256,256),Image.Resampling.LANCZOS).save(E/'T04_Hammer_Icon.png')
stat['sha256']={name:hashlib.sha256((E/name).read_bytes()).hexdigest() for name in ('T04_Hammer.obj','T04_Hammer_Icon.png')}
(E/'Hammer-stats.json').write_text(json.dumps(stat,indent=2)); print(json.dumps(stat,indent=2))



