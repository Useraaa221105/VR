using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        // Upper Caves composition, authored around the north shore of the existing flooded passage.
        // All coordinates below are relative to that vista. Nothing here modifies collision or navigation.
        static void FloodedCave(Backdrop b,RedesignView view)
        {
            var shore = b.Rooms.Length > 4 ? b.Rooms[4] : b.Rooms[0];
            float ox = shore.center.x, oz = shore.max.z;
            Vector3 P(float x, float y, float z) => new Vector3(ox+x,y,oz+z);
            var basalt = new Color(.175f,.236f,.171f);
            var bed = new Color(.385f,.344f,.221f);
            var silt = new Color(.289f,.344f,.190f);
            var vault = new Color(.105f,.146f,.123f);
            const float lake = -1.32f;

            // A single closed basin, not room-sized squares in a void. Vault and cave walls share one surface.
            Vector3 Shell(float u, float v)
            {
                float a = u * Mathf.PI * 2f;
                float d = v * Mathf.PI * .498f;
                float ring = Mathf.Cos(d);
                var shape = .94f + .077f*Mathf.Sin(a*3f+.2f) + .048f*Mathf.Cos(a*7f+d*2f);
                var x = Mathf.Cos(a)*(b.OpenFirstFloor?103f:68f)*ring*shape - v*7f;
                var z = Mathf.Sin(a)*(b.OpenFirstFloor?112f:73f)*ring*shape + (b.OpenFirstFloor?-20f:22f) + v*5f;
                float fold = 2.7f*Mathf.Sin(a*4f+d*3f) + 1.2f*Mathf.Sin(a*11f-d*7f);
                return P(x,-9f + Mathf.Sin(d)*(b.OpenFirstFloor?75f:49f) + fold*ring,z);
            }
            b.CaveSkin(Shell, 100, 38, q => Color.Lerp(basalt*.68f,vault,Mathf.InverseLerp(3f,29f,q.y)),b.OpenFirstFloor?.111f:.105f);

            // Submerged shelves and a continuous aquifer cliff behind the falls.
            // The overlapping masses descend below lake level and meet the roof silhouettes farther back.
            if(!b.CompositionStudy) { b.CaveMass(P(8,3.2f,39),new Vector3(27,14,14),basalt,3.2f);
            b.CaveMass(P(16,12,46),new Vector3(23,20,16),vault*1.19f,1.6f);
            b.CaveScan(P(7.7f,10.55f,30.1f),new Vector3(11.4f,3.1f,9.8f),-26,bed*.94f);
            b.CaveMass(P(15.4f,9.5f,32.6f),new Vector3(2.9f,1.73f,4.86f),basalt,5.1f);
            b.CaveMass(P(-24,1.2f,42),new Vector3(22,12,13),bed*.73f,3.7f);
            b.CaveMass(P(33,1.7f,31),new Vector3(15,11,15),basalt*.89f,4.2f);
            b.CaveScan(P(12,-3.42f,21.6f),new Vector3(18.7f,3.58f,11.5f),54,bed*.82f);
            b.CaveScan(P(-14.6f,-4.1f,15.4f),new Vector3(20.3f,4.16f,12.5f),-12,silt);
            b.CaveMass(P(21,-3.2f,9),new Vector3(9,4f,8),basalt,5.1f);
            b.CaveMass(P(-6,-2.5f,29),new Vector3(7,3.4f,6),bed,6.2f);

            } else {
                b.CaveScan(P(11.1f,-4.9f,32.5f),new Vector3(16.9f,16.8f,10.3f),53,basalt);
                b.CaveScan(P(17.5f,-3.9f,34.1f),new Vector3(12.6f,14.8f,11.5f),-73,basalt*.83f);
                b.CaveScan(P(15.2f,8.4f,34.3f),new Vector3(15.7f,8.9f,12.2f),106,basalt*.79f);
                b.CaveScan(P(-31.6f,-4.8f,47),new Vector3(17.7f,22.3f,16.6f),-20,bed*.67f);
                b.CaveScan(P(-8.9f,-4.7f,54),new Vector3(21.0f,18.5f,12.9f),140,basalt*.90f);
                b.CaveScan(P(6.6f,-4.7f,62),new Vector3(17.0f,15.5f,18.9f),-33,basalt*.81f);
            }
            // Cut an unbroken arch silhouette into the left shore. Both piers continue below the water.
            Vector3 Arch(float u, float v)
            {
                float a = Mathf.Lerp(-.17f,Mathf.PI+.15f,u), t = v*2f*Mathf.PI;
                float thickness = 2.19f+.72f*Mathf.Sin(a*3.3f+.6f)+.31f*Mathf.Sin(a*9f+.4f);
                float rim = (11.5f + thickness*Mathf.Cos(t));
                return P(-14 + Mathf.Cos(a)*rim + .39f*Mathf.Cos(t*3+a*4), -.15f + Mathf.Sin(a)*(8.1f+thickness*Mathf.Cos(t)) + .36f*Mathf.Sin(a*11+t*3),
                    22 + Mathf.Sin(t)*(2.7f + .49f*Mathf.Sin(a*6f)) + Mathf.Sin(a*2.4f)*2.5f);
            }
            if(!b.CompositionStudy) { b.CaveSkin(Arch,48,22,q => Color.Lerp(basalt,bed,Mathf.InverseLerp(1,11,q.y)));
            b.CaveMass(P(-25,-2.7f,22),new Vector3(5,5.8f,5.6f),basalt,1.6f);
            b.CaveMass(P(-3,-3f,23),new Vector3(4.2f,6.2f,5.6f),basalt,5.2f);

            }
            // The water starts beneath the walkable stone and reaches the interior cliff, not the edge of the map.
            float widthLake=b.OpenFirstFloor?114f:64f;
            float south=b.OpenFirstFloor?-142f:-48f, north=b.OpenFirstFloor?128f:92f;
            b.CaveWater(P(-widthLake,lake,south),P(-widthLake,lake,north),P(widthLake,lake,north),P(widthLake,lake,south),new Color(.054f,.223f,.179f),.73f);
            void Falls(float x,float z,float width,float height)
            {
                Vector3 Stream(float u,float t)
                {
                    float s = u-.5f; if(b.HasReferencePilot) { float curl = Mathf.Sin(u*16.0f + t*8.0f); return P(x+s*width*(.70f+1.04f*Mathf.Pow(t,4.0f))+.24f*curl*t,Mathf.Lerp(height,lake,t),z+3.45f-4.3f*t-2.1f*t*t*t+.49f*Mathf.Sin(u*12f)*(.42f+.58f*t)); }
                    return P(x+s*width*(.76f+.42f*t)+.43f*t,Mathf.Lerp(height,lake,t),
                        z - 5.9f*t-1.9f*t*t + Mathf.Sin(u*11f+t*5f)*.24f);
                }
                for(int i=0;i<18;i++)for(int k=0;k<12;k++){
                    float u=i/18f,v=(i+1)/18f,t=k/12f,w=(k+1)/12f;
                    var c=Color.Lerp(new Color(.22f,.53f,.42f),new Color(.42f,.76f,.61f),
                        Mathf.Clamp01(.35f + .26f*Mathf.Sin(u*47f)+t*.38f));
                    b.CaveWater(Stream(u,t),Stream(u,w),Stream(v,w),Stream(v,t),c,.78f);
                }
                // A short visible feed connects the curtain to the aquifer shelf.
                for(int i=0;i<14;i++){
                    var a=Stream(i/14f,0); var q=Stream((i+1)/14f,0);
                    var upstream=new Vector3(0,.028f,1.52f);
                    b.CaveWater(a,a+upstream,q+upstream,q,new Color(.12f,.33f,.31f),.73f);
                }
                // Encode opacity per vertex on a single water-coloured landing fan.
                var at=Stream(.5f,1f);
                at+=new Vector3(0,.014f,-width*.30f);
                for(int i=0;i<20;i++){
                    Vector3 Edge(int j){
                        float a=j*Mathf.PI*2/20;
                        float r=.80f+.092f*Mathf.Sin(a*7);
                        return at+new Vector3(Mathf.Cos(a)*width*r,0,Mathf.Sin(a)*width*r*.59f);
                    }
                    var core=new Color(.23f,.51f,.42f,.745f);
                    var rim=new Color(.23f,.51f,0,.745f);
                    b.CaveTriangle(at,Edge(i+1),Edge(i),Vector3.up,Vector3.up,Vector3.up,core,rim,rim);
                }
            }
            if(b.CompositionStudy){
                Falls(7.65f,25.1f,2.65f,11.4f);
                Falls(9.82f,25.3f,1.17f,10.9f);
                Falls(12.12f,28.0f,.61f,9.95f);
            }else {
                Falls(8.3f,25.6f,5.5f,12.9f);
                Falls(15.6f,28.7f,1.01f,9.8f);
            }

            // Mineral formations are rooted in the vault at one seep zone, not scattered over empty space.
            for(int k=0;k<(b.OpenFirstFloor?0:7);k++){
                float x=-31+k*3.4f, z=24 + Mathf.Sin(k*.61f)*4.8f;
                var drip=P(x,36.5f+k%2*2.4f,z);
                float len=9.5f + Mathf.Sin(k*1.7f)*3.5f;
                b.CaveSpindle(drip,drip+new Vector3(.8f,-len,-.75f),1.12f+k%3*.31f,vault*1.2f);
            }

            // Exactly two large biological colonies, both on sediment caught by submerged stone.
            if(b.HasReferencePilot) { b.DressReferenceGrotto(view); return; }
            b.FungalShelf(P(-15,-.46f,13.6f),1.48f,true);
            b.FungalShelf(P(20.8f,.02f,9.6f),1.27f,true);
            b.FungalShelf(P(-5.9f,.29f,27.2f),.90f,false);
        }

        internal sealed partial class Backdrop
        {
            // Analytic parametric patches calculate shared smooth normals at matching edges.
            internal void CaveSkin(System.Func<float,float,Vector3> at,int cols,int rows,System.Func<Vector3,Color> tone,float role=.105f)
            {
                var p = new Vector3[cols+1,rows+1];
                var n = new Vector3[cols+1,rows+1];
                var c = new Color[cols+1,rows+1];
                for(int i=0;i<=cols;i++)for(int j=0;j<=rows;j++){
                    float u=i/(float)cols,v=j/(float)rows;
                    var q=p[i,j]=at(u,v);
                    n[i,j]=Vector3.Cross(at(u+.001f,v)-at(u-.001f,v),at(u,v+.001f)-at(u,v-.001f)).normalized;
                    c[i,j]=tone(q);c[i,j].a=role;
                }
                for(int i=0;i<cols;i++)for(int j=0;j<rows;j++){
                    CaveTriangle(p[i,j],p[i+1,j],p[i+1,j+1],n[i,j],n[i+1,j],n[i+1,j+1],c[i,j],c[i+1,j],c[i+1,j+1]);
                    CaveTriangle(p[i,j],p[i+1,j+1],p[i,j+1],n[i,j],n[i+1,j+1],n[i,j+1],c[i,j],c[i+1,j+1],c[i,j+1]);
                }
            }


            internal void CaveScan(Vector3 basePos,Vector3 size,float yaw,Color tone)
            {
                float reach=Mathf.Max(size.x,size.z)*.69f;
                float nearest=float.MaxValue;
                foreach(var room in Rooms){
                    float dx=Mathf.Max(0,Mathf.Abs(room.center.x-basePos.x)-room.extents.x);
                    float dz=Mathf.Max(0,Mathf.Abs(room.center.z-basePos.z)-room.extents.z);
                    nearest=Mathf.Min(nearest,dx*dx+dz*dz);
                }
                float limit=reach+5.0f;
                bool distance=OpenFirstFloor&&size.y>=2f&&(nearest>limit*limit||basePos.y>3.5f);
                string key=distance?"cave_limestone_distance":"cave_limestone_scan";
                if(!Models.TryGetValue(key,out var source))Models[key]=source=Resources.Load<GameObject>("DungeonRedesign/Models/"+key);
                var filter=source==null?null:source.GetComponentInChildren<MeshFilter>(true);
                var mesh=filter==null?null:filter.sharedMesh;
                if(mesh==null || !mesh.isReadable)
                {
                    CaveMass(basePos+Vector3.up*size.y*.43f,size*.49f,tone,1.2f+yaw*.083f);
                    return;
                }
                var b=mesh.bounds; var s=b.size;
                var pivot=new Vector3(b.center.x,b.min.y,b.center.z);
                Vector3 scale=new Vector3(size.x/Mathf.Max(.001f,s.x),size.y/Mathf.Max(.001f,s.y),size.z/Mathf.Max(.001f,s.z));
                var rot=Quaternion.Euler(0,yaw,0);
                var vs=mesh.vertices; var ns=mesh.normals; var ix=mesh.triangles;
                var normScale=new Vector3(1/scale.x,1/scale.y,1/scale.z);
                var grad=new Color[vs.Length];
                for(int j=0;j<vs.Length;j++){
                    float value=Mathf.InverseLerp(b.min.y,b.max.y,vs[j].y);
                    grad[j]=Color.Lerp(tone*.73f,tone*1.23f,value);grad[j].a=.105f;
                    vs[j]=basePos+rot*Vector3.Scale(vs[j]-pivot,scale);
                    if(j<ns.Length)ns[j]=rot*Vector3.Scale(ns[j],normScale).normalized;
                }
                for(int j=0;j+2<ix.Length;j+=3){
                    int a=ix[j],c=ix[j+1],d=ix[j+2];
                    CaveTriangle(vs[a],vs[c],vs[d],ns.Length==vs.Length?ns[a]:Vector3.zero,
                        ns.Length==vs.Length?ns[c]:Vector3.zero,ns.Length==vs.Length?ns[d]:Vector3.zero,
                        grad[a],grad[c],grad[d]);
                }
            }
            internal void CaveMass(Vector3 origin,Vector3 r,Color color,float phase)
            {
                Vector3 Shape(float u,float v){
                    float a=u*Mathf.PI*2f, y=(v-.5f)*Mathf.PI;
                    var ring=Mathf.Max(Mathf.Cos(y),.001f);
                    float rock=.92f+.092f*Mathf.Sin(a*3+phase)+.08f*Mathf.Cos(a*5+v*11+phase)+.04f*Mathf.Sin(a*9-v*13);
                    float plateau=1+.19f*Mathf.Sin(v*13+a*.9f+phase);
                    return origin+new Vector3(Mathf.Cos(a)*ring*rock*r.x*plateau+r.x*.19f*(v-.5f),
                        Mathf.Sin(y)*r.y,Mathf.Sin(a)*ring*rock*r.z);
                }
                CaveSkin(Shape,28,13,p=>Color.Lerp(color*.68f,color*1.15f,Mathf.InverseLerp(-2.72f,origin.y+r.y,p.y)));
            }
            internal void CaveSpindle(Vector3 basePos,Vector3 tip,float r,Color color)
            {
                Vector3 Shape(float u,float t){
                    float a=u*Mathf.PI*2f;
                    float size=r*Mathf.Max(.017f,Mathf.Pow(Mathf.Clamp01(1-t),1.52f))*(1+.16f*Mathf.Sin(a*5+t*13));
                    return Vector3.LerpUnclamped(basePos,tip,t)+new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size);
                }
                CaveSkin(Shape,13,10,q=>Color.Lerp(color,color*.75f,Mathf.InverseLerp(tip.y,basePos.y,q.y)));
            }

            internal void FungalShelf(Vector3 center,float scale,bool amber)
            {
                // Two cap heights and a few subsidiaries, with the same palette per colony.
                Vector3[] anchors={new Vector3(-.69f,0,-.33f),new Vector3(.18f,0,.57f),new Vector3(.84f,0,-.27f),
                    new Vector3(-1.03f,0,.63f),new Vector3(.77f,0,.78f)};
                float[] heights={1.32f,.97f,.69f,.37f,.23f};
                for(int i=0;i<anchors.Length;i++){
                    var at=center+anchors[i]*scale;
                    var h=heights[i]*scale;
                    var cap=new Vector3(at.x+(i%2==0?.13f:-.11f)*h,at.y+h,at.z+.09f*h);
                    Tube(at,cap,.096f*h,.058f*h,new Color(.42f,.398f,.278f),11);
                    Vector3 Cap(float u,float v){
                        float a=u*Mathf.PI*2f;
                        float w=h*.51f*(1+.082f*Mathf.Sin(a*3+i*.7f));
                        return cap+new Vector3(Mathf.Cos(a)*w*v,h*(.27f-.36f*v*v)+.052f*h*Mathf.Sin(a*2)*v,Mathf.Sin(a)*w*v);
                    }
                    Color capColor=amber?new Color(.59f,.353f,.137f):new Color(.245f,.411f,.312f);
                    CaveSkin(Cap,21,5,p=>Color.Lerp(capColor*.76f,capColor*1.21f,Mathf.InverseLerp(cap.y-.10f*h,cap.y+.24f*h,p.y)));
                    var gill=amber?new Color(.73f,.47f,.206f):new Color(.376f,.622f,.452f);
                    for(int j=0;j<21;j++)
                        CaveWater(cap+Vector3.down*h*.055f,Cap((j+1)/21f,1f)-Vector3.up*.012f,
                            Cap(j/21f,1f)-Vector3.up*.012f,cap+Vector3.down*h*.055f,gill,.88f);
                }
            }
            bool IsLakeSection(Vector3 local)
            {
                if(Rooms.Length<=4)return false;
                var r=Rooms[4];
                return Mathf.Abs(local.x-r.center.x)<r.extents.x+1.2f &&
                     local.z>r.center.z-1.9f && local.z<r.max.z+1.35f;
            }

            void CaveRim(Vector3 a,Vector3 d,Vector3 outward)
            {
                var shore=Rooms.Length>4?Rooms[4]:Rooms[0];
                // The north rim of the flooded gallery is the reveal. Other routes remain inside a rock wall.
                int columns=Mathf.Max(2,Mathf.CeilToInt(Vector3.Distance(a,d)*3.4f));
                Vector3 roomCenter=shore.center;
                float nearest=float.PositiveInfinity;
                foreach(var room in Rooms) {
                    var sq=(room.center-(a+d)*.5f).sqrMagnitude;
                    if(sq<nearest){nearest=sq;roomCenter=room.center;}
                }
                Vector3 Rim(float u,float v)
                {
                    var p=Vector3.LerpUnclamped(a,d,u);
                    var drift=new Vector3((p.x-shore.center.x)*.78f,0,p.z-shore.center.z).normalized;
                    var delta=new Vector3(p.x-roomCenter.x,0,p.z-roomCenter.z);
                    var radial=delta.sqrMagnitude>.01f?delta.normalized:outward;
                    var flow=OpenFirstFloor?(Vector3.Dot(radial,outward)>.48f?radial:outward):(drift.sqrMagnitude>.5f?drift:outward);
                    p.y=0;
                    float bedding=Mathf.PerlinNoise(57+p.x*.32f,63+p.z*.38f);
                    float breaks=Mathf.PerlinNoise(29+p.x*1.4f,42+p.z*1.2f);
                    float nearGallery=(1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(shore.extents.x+1.05f,shore.extents.x+2.85f,Mathf.Abs(p.x-shore.center.x))));
                    float towardLake=Mathf.SmoothStep(0,1,Mathf.InverseLerp(shore.center.z+1.43f,shore.max.z-1.4f,p.z))*nearGallery;
                    var facet=Mathf.PerlinNoise(51+p.x*.91f,28+p.z*.74f);
                    float wallHeight=Mathf.Lerp(2.53f+1.39f*bedding+.63f*facet,.08f+.24f*bedding+.21f*facet,towardLake);
                    if(OpenFirstFloor) wallHeight=Mathf.Lerp(.61f+.36f*bedding+.42f*facet,.20f+.14f*facet,towardLake);
                    float fold = Mathf.Sin(v*3.14f)*(.078f+.13f*breaks);
                    if(v<.36f){
                        float q=v/.36f;
                        return p+flow*Mathf.Lerp(.025f,.39f+.51f*bedding+.15f*facet,q)+Vector3.up*(wallHeight*q+fold);
                    }
                    if(v<.54f){
                        float q=(v-.36f)/.18f;
                        return p+flow*Mathf.Lerp(.46f+.34f*bedding,.87f+.41f*bedding,q)+
                            Vector3.up*(wallHeight*(1f-.16f*q)+fold);
                    }
                    float t=(v-.54f)/.46f;
                    return p+flow*Mathf.Lerp(.87f+.41f*bedding,2.25f+1.38f*breaks,t)+
                        Vector3.up*Mathf.Lerp(wallHeight*.84f,-2.91f,t);
                }
                var baseColor=new Color(.172f,.218f,.135f);
                CaveSkin(Rim,columns,11,p=>{
                    float patch=Mathf.PerlinNoise(64+p.x*.63f,20+p.z*.69f);
                    float damp=1f-Mathf.InverseLerp(-1.5f,.73f,p.y);
                    return Color.Lerp(Color.Lerp(baseColor,new Color(.331f,.317f,.132f),patch*.79f),baseColor*.59f,damp*.72f);
                });
            }

            static bool SmallCaveProp(string name)
            {
                switch(name){
                    case "AttachedNaturalRoot": case "FernFronds": case "NaturalFernFrond": case "FernSpine":
                    case "SubtleWallMoss": case "MossSmallLeaves": case "MushroomStem":
                    case "MushroomDomeCap": case "MushroomPaleGills": case "CapNaturalSpot":
                    case "StoneStalactite": return true;
                    default:return false;
                }
            }

            bool RecastCaveStone(MeshFilter f, bool water)
            {
                var mesh=f.sharedMesh;
                if(mesh==null || !mesh.isReadable)return false;
                var m=_world.worldToLocalMatrix*f.transform.localToWorldMatrix;
                var nmat=m.inverse.transpose;
                var p=mesh.vertices;var n=mesh.normals;
                var room=f.transform.parent==null?Vector3.zero:_world.InverseTransformPoint(f.transform.parent.position);
                bool weather=f.name=="OrganicRockWalls";
                bool trail=OpenFirstFloor&&!weather&&(f.name=="CaveStoneFloor"||f.name=="PassageFloor"||f.name=="PassageConnectedFloor");
                for(int i=0;i<p.Length;i++)
                {
                    var q=m.MultiplyPoint3x4(p[i])+Vector3.up*.004f;
                    float grain=Mathf.PerlinNoise(71+q.x*.89f+q.y*.81f,33+q.z*.71f-q.y*.62f);
                    if(weather)
                    {
                        var outwards=new Vector3(q.x-room.x,0,q.z-room.z).normalized;
                        float seam=Mathf.PerlinNoise(83+q.x*.63f,23+q.z*.55f);
                        float roofline=1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(2.42f,3.27f,q.y-room.y));
                        q+=outwards*(.04f+grain*.33f+seam*.24f)*roofline;
                    }
                    p[i]=q;
                }
                for(int i=0;i<n.Length;i++)n[i]=nmat.MultiplyVector(n[i]).normalized;
                Color Shade(Vector3 q){
                    if(water)return new Color(.099f,.279f,.241f,.73f);
                    var shade=Color.Lerp(new Color(.162f,.200f,.163f),new Color(.329f,.351f,.265f),
                        Mathf.PerlinNoise(q.x*.32f+44,q.z*.36f+35f));
                    shade.a=trail?.120f:.105f;return shade;
                }
                var indices=mesh.triangles;
                for(int i=0;i+2<indices.Length;i+=3){
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    var na=Vector3.Cross(p[b]-p[a],p[c]-p[a]).normalized;
                    CaveTriangle(p[a],p[b],p[c],n.Length==p.Length?n[a]:na,n.Length==p.Length?n[b]:na,
                        n.Length==p.Length?n[c]:na,Shade(p[a]),Shade(p[b]),Shade(p[c]));
                }
                return indices.Length>=3;
            }

            void CaveRoomAccents()
            {
                if(Rooms.Length<8)return;
                // A damp pocket at the far side of the mushroom gallery, outside the through-route.
                var grove=Rooms[2];
                var s=grove.center+new Vector3(grove.extents.x-1.28f,0,-grove.extents.z+1.23f);
                // A small ochre shelf sits against the wall, outside the two through-axes.
                if(!OpenFirstFloor) {
                CaveScan(s+new Vector3(1.55f,-.31f,-1.21f),new Vector3(3.52f,3.52f,2.98f),34,
                    new Color(.39f,.32f,.17f));
                CaveMass(s+new Vector3(.39f,-.54f,-.37f),new Vector3(1.73f,.65f,1.28f),
                    new Color(.283f,.296f,.136f),3.5f);
                CaveScan(s+new Vector3(-1.8f,-.42f,-1.76f),new Vector3(3.95f,2.23f,2.47f),-42,
                    new Color(.28f,.32f,.165f));
                FungalShelf(s+Vector3.up*.07f,.95f,true);
                FungalShelf(grove.center+new Vector3(-grove.extents.x+1.31f,0,grove.extents.z-1.34f),.63f,false);
                }
                // Dress the two existing physical cover barriers as narrow rock fins, not invisible walls.
                foreach(var solid in _world.GetComponentsInChildren<BoxCollider>()){
                    if(solid.name!="RootCoverCollision" || !solid.enabled)continue;
                    var q=solid.bounds;
                    var centre=_world.InverseTransformPoint(q.center);
                    var r=q.extents;
                    CaveMass(centre,new Vector3(r.x*1.05f,r.y*1.10f,Mathf.Max(.23f,r.z*1.12f)),
                        new Color(.21f,.256f,.207f),1.7f+centre.x);
                }
            }

        }
    }
}
