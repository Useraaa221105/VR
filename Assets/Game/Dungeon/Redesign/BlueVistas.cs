using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // Additive art only. Nothing here participates in navigation, physics,
    // rendering setup, lighting, the world RNG, or player/game state.
    internal static partial class BlueVistas
    {
        internal const string RootName = "Blue Vistas — background only";
        struct Site
        {
            internal readonly int Id;
            internal readonly float X,Z,W,D;
            internal readonly int Kind;
            internal Site(int id,float x,float z,float w,float d,int kind)
                {Id=id; X=x; Z=z; W=w; D=d; Kind=kind;}
        }
        // Cave: shoreline, dripping crag, stratified rock, outer silhouettes.
        static readonly Site[] Cave = {
            new(1,-31,42,9,6,0), new(2,59,26,9,13,1), new(3,-7,-14,11,7,2),
            new(4,-2,56,6.6f,3.8f,0), new(5,-6.8f,27.7f,1.15f,1.25f,2), new(6,-29,35,6.5f,3.6f,1), new(7,-33,28,2.95f,2.10f,2),
            new(8,-27,94,8.5f,6.5f,1), new(8,-14,99,9,7,1)
        };
        // Ruins: use the surveyed free footprint, not schematic label centers.
        static readonly Site[] Ruins = {
            new(1,-20,13,6.7f,3.6f,3), new(1,-16,13,2.8f,2.0f,3),
            new(2,-19,43,6.6f,3.6f,4), new(3,-21,-11,8.7f,6.6f,3), new(4,11,8.5f,2.9f,2,3),
            new(5,39,7,11,7,3), new(6,57.5f,29,13,4.7f,4),
            new(7,13,55,2.95f,2,3), new(8,57,81.5f,7.9f,2.4f,3),
            new(9,19,28.5f,13.3f,2.3f,3), new(10,8,56,2.95f,2,3), new(11,-28,-2.5f,8.5f,5.4f,3),
            new(12,-44,27,10,55,4),
        };
        static readonly Site[] Lair = {
            new(1,0,-41,8.5f,6.6f,6), new(2,-23,1,4.5f,28,5), new(3,23,-9,4.5f,11,5),
            new(4,-2,21,6.8f,3.7f,5), new(5,-22.5f,-22,4.7f,4.5f,5),
            new(6,-22,-17,3.4f,2.5f,5), new(7,-48,65,19,15,6), new(7,51,58,18,16,6),
            new(7,-23,72,17,14,6), new(7,22,82,19,17,6),
            new(7,-43,12,8.6f,6.6f,6), new(7,-32,50,8.7f,6.6f,6), new(7,44,-6,8.6f,6.6f,6)
        };

        internal static void Install(Transform world,FloorLayout layout,int floor)
        {
            if (world == null || floor < 1 || floor > 4 || world.Find(RootName) != null ||
                Array.IndexOf(Environment.GetCommandLineArgs(), "-podz-vistas-control") >= 0) return;
            var shader=Resources.Load<Shader>("BlueVistas");
            if(shader==null || !shader.isSupported) return;
            var original=Resources.Load<Material>("DungeonRedesign/Atmosphere");
            GameObject host=null;
            try
            {
                var forbidden=new List<Rect>(180);
                var o=world.position;
                Rect Area(float x,float z,float w,float d) => new(x-w*.5f,z-d*.5f,w,d);
                void Lock(Bounds b,float inset) => forbidden.Add(Area(b.center.x-o.x,b.center.z-o.z,b.size.x+inset*2,b.size.z+inset*2));
                float minX=0,maxX=0,minZ=0,maxZ=0;
                if(layout != null && layout.Rooms.Count > 0) {
                    var all=layout.Rooms[0];
                    foreach(var b in layout.Rooms){Lock(b,.9f);all.Encapsulate(b);}
                    minX=all.min.x-o.x; maxX=all.max.x-o.x; minZ=all.min.z-o.z; maxZ=all.max.z-o.z;
                    var mouths=layout.Mouths;
                    for(int i=1;i<mouths.Count;i+=2){
                        var a=mouths[i-1].Center-o; var b=mouths[i].Center-o;
                        forbidden.Add(Area((a.x+b.x)*.5f,(a.z+b.z)*.5f,Mathf.Abs(a.x-b.x)+4.5f,Mathf.Abs(a.z-b.z)+4.5f));
                    }
                    if(layout.TransitionForward.sqrMagnitude>.5f){
                        var a=layout.TransitionEntrance-o; var b=a+layout.TransitionForward.normalized*10f;
                        forbidden.Add(Area((a.x+b.x)*.5f,(a.z+b.z)*.5f,Mathf.Abs(a.x-b.x)+6f,Mathf.Abs(a.z-b.z)+6f));
                    }
                }
                else if(floor==4) {
                    forbidden.Add(Area(0,0,39.6f,39.6f));
                    forbidden.Add(Area(0,-22.3f,18.3f,8.4f));
                }
                else return;
                // Entire footprints, not pivots, are tested. Large scenic planes and
                // mixed combined art are checked in the surveyed/site selection stage;
                // no pre-existing renderers, including those, are modified or suppressed.
                foreach(var c in world.GetComponentsInChildren<Collider>()){
                    if(!c.enabled || c.GetComponentInParent<Monster>()!=null)continue;
                    var b=c.bounds;
                    if(b.size.x<.025f || b.size.z<.025f || b.max.y<o.y-2.0f) continue;
                    Lock(b,.35f);
                }
                foreach(var r in world.GetComponentsInChildren<Renderer>()){
                    var b=r.bounds;
                    if(r.GetComponentInParent<Monster>()!=null || b.max.y<o.y-1.6f ||
                       b.size.x>37 || b.size.z>37 || b.size.x*b.size.z>410 ||
                       b.size.x<.025f || b.size.z<.025f)continue;
                    Lock(b,.20f);
                }

                bool Free(Rect r) {foreach(var b in forbidden)if(r.Overlaps(b))return false; return true;}
                Site[] sites=floor==1?Cave:floor==2?Ruins:floor==4?Lair:Fortress(minX,maxX,minZ,maxZ);
                host=new GameObject(RootName);
                host.transform.SetParent(world,false);
                // F3 retains exactly the original site protection decisions and triangle budget.
                // Ready modules are mounted before any legacy materials or mesh objects are created.
                if(floor==3 && !UseLegacyFortressVistas && TryMountFortressPrepared(host.transform,sites,Free))return;
                if(floor==3 && !UseLegacyFortressVistas)
                    Debug.LogWarning("[Prepared F3 vista] catalogue missing/stale; retaining original generated background.");
                var life=host.AddComponent<BlueVistaLifetime>();
                var material=new Material(shader){name="Blue Vistas / shared opaque rock"};
                life.Material=material;
                var tex=Resources.Load<Texture2D>(floor==1?"DungeonRedesign/ReferenceGrotto/rock_albedo":
                    "DungeonRedesign/ReferenceGrotto/wall_albedo");
                if(tex!=null)material.SetTexture("_Stone",tex);
                else if(original!=null && original.HasProperty("_RockTex")){
                    var existing=original.GetTexture("_RockTex");
                    if(existing!=null)material.SetTexture("_Stone",existing);
                }
                material.SetColor("_Haze",floor switch {1=>new Color(.06f,.15f,.17f),2=>new Color(.16f,.19f,.125f),
                    3=>new Color(.085f,.13f,.19f),_=>new Color(.18f,.095f,.07f)});
                if(floor==2)
                {
                    if(!InstallSurveyedRuins(world,host.transform,layout,life,material,Free))
                    {
                        // Fail closed to the untouched original ruin scenery. No seed-based
                        // substitute exterior is generated during an ordinary player visit.
                        host.SetActive(false);
                        UnityEngine.Object.Destroy(host);
                        Debug.LogError("[Prepared F2 exterior] Mount/capture refused; original ravine retained without cut.");
                    }
                    return;
                }
                // F4 is one fixed arena: replay the same 13 site queries and mount only the exact saved result.
                bool[] lairFree=floor==4?Array.ConvertAll(sites,s=>Free(Area(s.X,s.Z,s.W,s.D))):null;
                if(floor==4&&!PreparedLairVista.CaptureRequested)
                {
                    if(!PreparedLairVista.TryMount(host.transform,material,lairFree))
                    {
                        host.SetActive(false);UnityEngine.Object.Destroy(host);
                        Debug.LogError("[Prepared F4 vista] Mount refused; original arena scenery retained without generated substitute.");
                    }
                    return;
                }
                int order=0, triangles=0;
                foreach(var s in sites) {
                    var limit=Area(s.X,s.Z,s.W,s.D);
                    if(!Free(limit)) continue;
                    var random=new System.Random(140569+floor*17003+s.Id*421+order*1027);
                    var batch=new Batch(random,floor,limit);
                    batch.Make(s);
                    if (batch.Vertices.Count==0 || triangles+batch.Vertices.Count/3>18000) continue;
                    triangles+=batch.Vertices.Count/3;
                    var mesh=batch.Bake("Vista B"+s.Id.ToString("00")+" / "+(++order));
                    life.Meshes.Add(mesh);
                    var cell=new GameObject(mesh.name);
                    cell.transform.SetParent(host.transform,false);
                    cell.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var r=cell.AddComponent<MeshRenderer>();
                    r.sharedMaterial=material;
                    r.shadowCastingMode=ShadowCastingMode.Off;
                    r.receiveShadows=false;
                    r.lightProbeUsage=LightProbeUsage.Off;
                    r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                    r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                }
#if UNITY_EDITOR
                if(floor==4) PreparedLairVista.Capture(host.transform,material,lairFree,triangles);
#endif
            }
            catch(Exception e)
            {
                if(host!=null) { host.SetActive(false); UnityEngine.Object.Destroy(host); }
                Debug.LogWarning("[Blue Vistas] Backdrop skipped, existing floor preserved: "+e.Message);
            }
        }

        static Site[] Fortress(float l,float r,float s,float n)
        {
            float x=(l+r)*.5f,z=(s+n)*.5f;
            return new Site[] {
                new(1,x-5,s-19,25,9,7),new(2,l-19,z-2,10,22,7),new(3,x+4,n+21,28,10,7),new(4,r+20,z+4,11,29,7),
                new(6,l-17,s-16,9,8,7),new(6,r+16,n+18,10,8,7),new(7,x+10,s-11,13,4,7),
                new(8,x-22,n+46,27,15,7),new(8,x+22,n+55,28,17,7),new(8,r+47,z,16,31,7)
            };
        }

        sealed partial class Batch
        {
            internal readonly List<Vector3> Vertices=new();
            readonly List<Vector3> _normals=new();
            readonly List<Color> _colors=new();
            readonly List<Vector2> _uv=new();
            readonly List<Vector2> _preparedUvAxes;
            readonly System.Random _rng;
            readonly int _floor;
            readonly Rect _max;
            readonly Color _dark,_stone,_lichen,_accent;
            internal Batch(System.Random rng,int floor,Rect max,bool preparedUv=false) {
                if(preparedUv)_preparedUvAxes=new List<Vector2>();
                _rng=rng;_floor=floor;_max=max;
                (_dark,_stone,_lichen,_accent)=floor switch {
                   1=>(C(.10f,.14f,.15f),C(.24f,.32f,.33f),C(.27f,.43f,.28f),C(.19f,.72f,.60f)),
                   2=>(C(.20f,.21f,.14f),C(.48f,.44f,.31f),C(.32f,.40f,.19f),C(.61f,.52f,.35f)),
                   3=>(C(.11f,.15f,.22f),C(.31f,.37f,.46f),C(.24f,.27f,.31f),C(.48f,.43f,.34f)),
                   _=>(C(.13f,.10f,.09f),C(.34f,.23f,.18f),C(.21f,.17f,.12f),C(.69f,.27f,.10f)),
                };
            }
            static Color C(float r,float g,float b) => new Color(r,g,b,0).linear;
            float F(float a,float b)=>Mathf.Lerp(a,b,(float)_rng.NextDouble());
            static Vector3 P(float x,float y,float z)=>new(x,y,z);
            Vector3 Clip(Vector3 p) => new(Mathf.Clamp(p.x,_max.xMin+.015f,_max.xMax-.015f),p.y,Mathf.Clamp(p.z,_max.yMin+.015f,_max.yMax-.015f));
            void T(Vector3 a,Vector3 b,Vector3 c,Color tint){
                a=Clip(a); b=Clip(b); c=Clip(c);
                var n=Vector3.Cross(b-a,c-a); if(n.sqrMagnitude<.0000002f)return; n.Normalize();
                void Vert(Vector3 v){Vertices.Add(v); _normals.Add(n); _colors.Add(tint);
                    if(_preparedUvAxes!=null)
                        _preparedUvAxes.Add(new Vector2(Mathf.Abs(n.y)>.67f?0f:Mathf.Abs(n.x)>Mathf.Abs(n.z)?1f:2f,0f));
                    _uv.Add(Mathf.Abs(n.y)>.67f?new Vector2(v.x,v.z)*.58f:
                        new Vector2((Mathf.Abs(n.x)>Mathf.Abs(n.z)?v.z:v.x)*.58f,v.y*.54f));}
                Vert(a);Vert(b);Vert(c);
            }
            void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color col){T(a,b,c,col);T(a,c,d,col);}
            Color Shade(Color col,float lo=.82f,float hi=1.13f){
                float alpha=col.a, v=F(lo,hi);col*=v;col.a=alpha;return col;
            }

            // Closed, irregular stratified profiles. Middle rings are varied to
            // distinguish strata and silhouette instead of stacking primitives.
            void Stratum(float x,float z,float sx,float sz,float y,float h,int side,Color col,float drag=.21f){
                var verts=new Vector3[side*3]; float phase=F(0,3.14f);
                for(int i=0;i<side;i++){
                    float a=phase+i*2*Mathf.PI/side, u=Mathf.Cos(a),v=Mathf.Sin(a), f=F(.72f,1);
                    verts[i]=P(x+u*sx*f,y,z+v*sz*f);
                    verts[side+i]=P(x+u*sx*f*.95f+sx*drag*.4f,y+h*F(.26f,.49f),z+v*sz*f*.88f);
                    verts[2*side+i]=P(x+u*sx*f*.62f+sx*drag,y+h*F(.78f,1),z+v*sz*f*.61f);
                }
                for(int i=0;i<side;i++){
                    int j=(i+1)%side;
                    Q(verts[i],verts[side+i],verts[side+j],verts[j],Shade(Color.Lerp(_dark,col,.7f)));
                    Q(verts[side+i],verts[2*side+i],verts[2*side+j],verts[side+j],Shade(col));
                    T(P(x+sx*drag,y+h*.94f,z),verts[2*side+j],verts[2*side+i],Shade(col));
                }
            }
            void Beam(Vector3 a,Vector3 b,float ra,float rb,Color c,int n=5){
                var axis=(b-a).normalized;
                if(axis.sqrMagnitude<.1f)return;
                var u=Vector3.Cross(axis,Mathf.Abs(axis.y)>.94f?Vector3.right:Vector3.up).normalized;
                var v=Vector3.Cross(axis,u);
                for(int j=0;j<n;j++){
                    float t=j*2*Mathf.PI/n, e=(j+1)*2*Mathf.PI/n;
                    var p=u*Mathf.Cos(t)+v*Mathf.Sin(t); var q=u*Mathf.Cos(e)+v*Mathf.Sin(e);
                    Q(a+p*ra,b+p*rb,b+q*rb,a+q*ra,Shade(c,.9f,1.09f));
                }
            }
            
            static readonly Dictionary<string,Vector3[]> ReadOnlyModels=new();
#if UNITY_EDITOR
            internal static void ResetPreparedModelCache()=>ReadOnlyModels.Clear();
#endif
            static Vector3[] ReadModel(string id){
                if(ReadOnlyModels.TryGetValue(id,out var cached))return cached;
                var go=Resources.Load<GameObject>("DungeonRedesign/Models/"+id);
                var cluster=new List<Vector3>(1500);
                if(go!=null)foreach(var f in go.GetComponentsInChildren<MeshFilter>(true)){
                    var m=f.sharedMesh;
                    if(m==null||!m.isReadable||m.vertexCount>3000)continue;
                    var map=go.transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var v=m.vertices;
                    for(int i=0;i<v.Length;i++)v[i]=map.MultiplyPoint3x4(v[i]);
                    foreach(int i in m.triangles){cluster.Add(v[i]);if(cluster.Count>3100)break;}
                    if(cluster.Count>3100)break;
                }
                if(cluster.Count<3||cluster.Count>3100)return ReadOnlyModels[id]=Array.Empty<Vector3>();
                var box=new Bounds(cluster[0],Vector3.zero);foreach(var v in cluster)box.Encapsulate(v);
                var q=new Vector3(box.center.x,box.min.y,box.center.z);
                var f0=new Vector3(1/Mathf.Max(.01f,box.size.x),1/Mathf.Max(.01f,box.size.y),1/Mathf.Max(.01f,box.size.z));
                for(int i=0;i<cluster.Count;i++)cluster[i]=Vector3.Scale(cluster[i]-q,f0);
                return ReadOnlyModels[id]=cluster.ToArray();
            }
            bool PrefabSilhouette(string id,Vector3 anchor,Vector3 spans,float angle,Color low,Color high){
                var data=ReadModel(id);
                if(data.Length<3)return false;
                var rot=Quaternion.Euler(0,angle,0);
                Vector3 V(Vector3 v)=>anchor+rot*Vector3.Scale(v,spans);
                for(int i=0;i+2<data.Length;i+=3){
                    float f=Mathf.Clamp01((data[i].y+data[i+1].y+data[i+2].y)/3f);
                    var tint=Shade(Color.Lerp(low,high,Mathf.SmoothStep(0,1,f)),.88f,1.10f);
                    T(V(data[i]),V(data[i+1]),V(data[i+2]),tint);
                }
                return true;
            }
            void Cap(float x,float y,float z,float r,float height){
                var bright=_accent;bright.a=.30f;
                if(PrefabSilhouette("mushroom",P(x,y,z),P(r*2,height+r*.4f,r*2),F(0,360),_lichen,bright))return;

                var stem=Color.Lerp(_lichen,_accent,.36f);
                var tip=P(x+r*.16f,y+height,z);
                Beam(P(x,y-.22f,z),P(x-r*.08f,y+height*.56f,z),r*.12f,r*.10f,stem);
                Beam(P(x-r*.08f,y+height*.56f,z),tip,r*.10f,r*.19f,stem);
                for(int j=0;j<10;j++){
                    float a=j*Mathf.PI*.2f,k=(j+1)*Mathf.PI*.2f;
                    Vector3 V(float h,float scale,float angle)=>tip+P(Mathf.Cos(angle)*r*scale,h*r,Mathf.Sin(angle)*r*scale);
                    var c=Shade(Color.Lerp(_lichen,_accent,.38f),.78f,1.12f);
                    Q(V(.42f,.48f,a),V(.42f,.48f,k),V(.03f,1,k),V(.03f,1,a),c);
                    T(tip+P(0,.52f*r,0),V(.42f,.48f,k),V(.42f,.48f,a),c);
                    var gill=_accent;gill.a=.56f;
                    T(tip+P(0,-.045f*r,0),V(.03f,1,a),V(.03f,1,k),Shade(gill,.55f,.81f));
                }
            }
            void Basin(float x,float z,float w,float d,float height){
                Color c=_accent; c.a=.32f; c*=.43f; c.a=.32f;
                for(int i=0;i<16;i++){
                    float a=i*2*Mathf.PI/16,b=(i+1)*2*Mathf.PI/16;
                    var e=P(x+Mathf.Cos(a)*w*F(.82f,1),height,z+Mathf.Sin(a)*d);
                    var f=P(x+Mathf.Cos(b)*w,height,z+Mathf.Sin(b)*d);
                    T(P(x,height,z),f,e,Shade(c,.82f,1.13f));
                    T(P(x,height+.008f,z+Mathf.Sin(a)*d*.68f),e,f,Shade(c,.87f,.98f));
                }
            }
            void Fall(float x,float z,float y,float h,float w){
                var cool=Color.Lerp(_accent,C(.56f,.71f,.73f),.67f);cool.a=.64f;
                for(int i=0;i<7;i++){
                    float a=x+(i/6f-.5f)*w, b=a+w*.11f, q=F(-.23f,.18f);
                    Q(P(a,y+h+F(-.08f,.1f),z),P(b,y+h,z),P(b+q,y,z+.9f),P(a+q,y,z+.88f),Shade(cool,.66f,1.13f));
                }
            }
            void Block(float x,float y,float z,float sx,float sy,float sz,Color c){
                var a=P(x-sx,y,z-sz);var b=P(x+sx,y,z-sz);var d=P(x-sx,y,z+sz);var e=P(x+sx,y,z+sz);
                var h=Vector3.up*sy;
                Q(a,a+h,b+h,b,Shade(c));Q(b,b+h,e+h,e,Shade(c));Q(e,e+h,d+h,d,Shade(c));Q(d,d+h,a+h,a,Shade(c));
                Q(a+h,d+h,e+h,b+h,Shade(c));
            }
            // One procedural modular arc. Missing end arches are deliberate on ruined walls.
            void Arcade(float x,float y,float z,float width,float height,int spans,bool broken){
                float gap=width/spans;
                for(int i=0;i<=spans;i++){
                    float xx=x-width*.5f+i*gap;
                    float tall=(broken&&(i==0||i==spans))?height*F(.26f,.73f):height*.68f;
                    Block(xx,y,z,gap*.14f,tall,gap*.14f,_stone);
                    Block(xx,y,z,gap*.20f,height*.12f,gap*.21f,Color.Lerp(_dark,_stone,.65f));
                    if(tall>height*.60f)Block(xx,y+tall-.14f,z,gap*.20f,.20f,gap*.19f,Color.Lerp(_stone,_accent,.12f));
                }
                for(int i=0;i<spans;i++){
                    float xx=x-width*.5f+(i+.5f)*gap;
                    for(int j=0;j<8;j++){
                        if(broken&&((i==0&&j>=5)||(i==spans-1&&j<=1)))continue;
                        float t=j*Mathf.PI/8, e=(j+1)*Mathf.PI/8, center=y+height*.68f;
                        Vector3 A(float a,float f,float k)=>P(xx+Mathf.Cos(a)*gap*f,center+Mathf.Sin(a)*height*f,z+k);
                        var color=Shade(_stone);float t0=t+.012f,t1=e-.012f;
                        var a0=A(t0,.35f,-gap*.13f);var a1=A(t1,.35f,-gap*.13f);
                        var b0=A(t0,.50f,-gap*.13f);var b1=A(t1,.50f,-gap*.13f);
                        var forward=Vector3.forward*gap*.26f;
                        Q(a0,b0,b1,a1,color);Q(a1+forward,b1+forward,b0+forward,a0+forward,color);
                        Q(a0,a1,a1+forward,a0+forward,Shade(color,.75f,.91f));
                        Q(b1,b0,b0+forward,b1+forward,color);
                    }
                }
            }
            void Ruin(float x,float y,float z,float sx,float sz,float h,bool crenel){
                // Tapered hull and stepped plinth, top course broken into varying teeth.
                Stratum(x,z,sx*1.35f,sz*1.32f,y-2.2f,2.6f,7,_dark);
                Block(x,y,z,sx,.58f,sz,_stone);
                int rows=Mathf.Max(2,Mathf.Min(8,Mathf.CeilToInt(h/.73f)));
                for(int j=0;j<rows;j++){
                    float f=j/(float)rows;
                    float a=sx*(1-f*.075f),b=sz*(1-f*.075f), yy=y+.56f+f*h;
                    if(j==rows-1){
                        for(int k=-1;k<=1;k++){
                            if(!crenel&&k==0)continue;
                            float top=h/rows*F(crenel?.7f:.32f,crenel?1.12f:1.75f);
                            Block(x+k*a*.65f,yy,z,b*.27f,top,b*.92f,Shade(_stone));
                        }
                    } else if(j==2 || j==4){
                        for(int k=-1;k<=1;k+=2)Block(x+k*a*.65f,yy,z,a*.35f,h/rows*.94f,b,Shade(_stone));
                        Block(x,yy,z+b*.78f,a*.34f,h/rows*.94f,b*.20f,_dark);
                    } else Block(x,yy,z,a,h/rows*.97f,b,Shade(_stone));
                }
            }
            void Greenery(float x,float z,float y,float r){
                Beam(P(x-.10f,y-.28f,z),P(x+r*.29f,y+r*.48f,z+.14f),r*.17f,r*.08f,_dark,4);
                for(int i=0;i<6;i++){
                    float a=i*1.91f+F(-.2f,.2f);var v=P(Mathf.Sin(a),0,Mathf.Cos(a));
                    var p=P(x,y+r*.25f,z)+v*r*.19f;
                    var tip=p+v*r*F(.48f,.95f)+P(0,F(-.10f,.52f)*r,0);
                    var back=Vector3.Cross(v,Vector3.up)*r*.23f;
                    var mid=(p+tip)*.5f+P(0,r*.16f,0); var tint=Shade(_lichen,.71f,1.26f);
                    T(p,mid,mid+back,tint);T(p,mid-back,mid,tint);
                    T(mid,tip,mid+back,tint);T(mid,mid-back,tip,tint);
                }
            }
            internal void Make(Site s){
                float w=s.W*.5f,d=s.D*.5f,x=s.X,z=s.Z;
                bool far=(_floor==2&&s.Id==12)||(_floor==3&&s.Id==8)||(_floor==4&&s.Id==7)||(_floor==1&&s.Id==8);
                float y=far?-12:_floor==4?-8:_floor==1?-4.0f:-6.2f;
                if (_floor==2 && (s.Id==9||s.Id==11))y=-8;
                if (_floor==4 && s.Id==4)y=-10;
                float relief=far?F(8,14):s.Kind==1?F(5.5f,8.5f):F(2.8f,4.6f);
                if(_floor==4 && s.Id!=7)relief=Mathf.Min(relief,3.9f);
                if(s.W<4||s.D<4)relief=Mathf.Min(relief,3.3f);
                if(_floor==1) {
                    if(s.Kind==0)relief=s.Id==1?7.2f:5.7f;
                    if(s.Kind==1)relief=far?F(19,24):s.Id==2?F(12,17):F(9,12);
                    if(s.Id==5)relief=2.1f;
                }
                if(_floor==4 && s.Kind==6)relief=far?F(19,24):F(15,19);
                if(_floor==2 && (s.Id==1||s.Id==2))relief=Mathf.Max(relief,5.9f);
                Stratum(x,z,w*.97f,d*.95f,y-4,relief+3.1f,far?8:11,Color.Lerp(_dark,_stone,.63f));
                for(int i=0;i<(far?5:7);i++){
                    float xx=x+F(-.78f,.78f)*w,zz=z+F(-.76f,.76f)*d;
                    Stratum(xx,zz,w*F(.16f,.34f),d*F(.15f,.33f),y+F(-1.6f,-.5f),relief*F(.40f,.84f),far?6:8,Shade(_stone,.73f,1.04f));
                }
                if(s.Kind==0){
                    Basin(x-w*.06f,z-d*.12f,w*.96f,d*.84f,y+.08f);
                    if(s.D>3){Fall(x+w*.42f,z+d*.11f,y+.08f,relief*.92f,w*.23f);Cap(x+w*.10f,y+relief-1,z+d*.02f,w*.22f,relief*.48f);}
                } else if(s.Kind==1||s.Kind==2){
                    for(int i=0;i<(s.Kind==1?5:2);i++){
                        float xx=x+w*F(-.63f,.63f), zz=z+d*F(-.63f,.63f);
                        if(s.W>2 && s.D>2)Cap(xx,y+relief*.56f,zz,Mathf.Min(w,d)*F(.07f,.18f),Mathf.Min(relief*.75f,3.6f)*F(.42f,1));
                    }
                    if(s.Kind==1 && far)Fall(x-w*.20f,z,y,relief*.9f,w*.08f);
                } else {
                    if(s.Kind==4 || s.Kind==6 || s.Kind==7){
                        float top=y+relief*.85f;
                        Arcade(x-w*.05f,top-1,z+d*.25f,w*1.5f,Mathf.Clamp(w*.54f,1.5f,7.0f),w>6?4:2,true);
                        for(int i=0;i<(far?4:2);i++){
                            float xx=x+w*F(-.64f,.64f),zz=z+d*F(-.46f,.48f);
                            float wide=w*F(.09f,.18f), deep=d*F(.13f,.24f), tall=Mathf.Clamp(relief*(s.Kind==7?1.24f:.89f)*F(.65f,1.4f),2.1f,15f);
                            if(i==0 && PrefabSilhouette(s.Kind==7?"tower":"ruin",P(xx,top-2,zz),P(wide*2.7f,tall,deep*2.6f),F(-25,22),_dark,_stone))continue;
                            Ruin(xx,top-1,zz,wide,deep,tall,s.Kind==7);
                        }
                    }
                    if(s.Kind==5 && Mathf.Min(w,d)>1.1f){
                        float cap=y+relief*.59f;
                        Arcade(x,cap,z,w*1.60f,Mathf.Clamp(w*.45f,.85f,2.1f),2,true);
                        Ruin(x+w*.5f,cap,z-d*.25f,w*.17f,d*.15f,F(1.05f,2.2f),false);
                    }
                    if(_floor==2){
                        for(int i=0;i<(far?4:9);i++){
                            float px=x+w*F(-.81f,.81f), pz=z+d*F(-.83f,.83f);
                            var plantSize=Mathf.Clamp(F(.38f,1.05f),.25f,Mathf.Min(w,d)*.54f);
                            float baseY=y+relief*F(.26f,.49f);
                            Stratum(px,pz,plantSize*.68f,plantSize*.62f,y-2,baseY-y+2.21f,5,_lichen);
                            Greenery(px,pz,baseY,plantSize);
                        }
                    }
                    if(_floor==4 && far){
                        for(int i=0;i<5;i++){
                            float px=x+w*F(-.62f,.62f),pz=z+d*F(-.62f,.62f);
                            Beam(P(px-1.1f,y+2,pz),P(px+.1f,y+relief*.72f,pz+.31f),.095f,.03f,_dark);
                        }
                    }
                }
            }
            internal Mesh Bake(string name){
                var mesh=new Mesh{name=name};
                mesh.SetVertices(Vertices);mesh.SetNormals(_normals);mesh.SetColors(_colors);mesh.SetUVs(0,_uv);
                if(_preparedUvAxes!=null)mesh.SetUVs(1,_preparedUvAxes);
                var tris=new int[Vertices.Count];for(int i=0;i<tris.Length;i++)tris[i]=i;
                mesh.SetTriangles(tris,0,true);mesh.UploadMeshData(false);
                return mesh;
            }
        }
    }

    internal sealed class BlueVistaLifetime : MonoBehaviour
    {
        internal Material Material;
        internal readonly List<Mesh> Meshes=new();
        void OnDestroy() {
            foreach(var m in Meshes)if(m!=null)Destroy(m);
            if(Material!=null)Destroy(Material);
        }
    }
}

