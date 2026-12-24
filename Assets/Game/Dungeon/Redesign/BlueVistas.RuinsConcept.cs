using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class BlueVistas
    {
        // Fixed layout, not a reskin of the game paths. If the floor plan changes,
        // refuse to apply the survey and leave the previous vista available.
        static bool SurveyedRuins(FloorLayout layout, Transform world)
        {
            if(layout==null || layout.Rooms.Count!=8 || layout.Mouths.Count!=16) return false;
            Vector2[] expected={new(0,0),new(0,20),new(20,20),new(40,20),
                                new(0,40),new(20,40),new(40,40),new(40,60)};
            for(int i=0;i<8;i++){
                var p=world.InverseTransformPoint(layout.Rooms[i].center);
                if((new Vector2(p.x,p.z)-expected[i]).sqrMagnitude>.04f)return false;
            }
            return true;
        }

        // Coordinates come from the surveyed floor's orthographic band, in local metres.
        const int SurveyWidth=1100, SurveyHeight=770;
        const float SurveyLeft=-50.9643f,SurveyRight=90.4643f,SurveyBottom=-19f,SurveyTop=80f;
        const float Tile=2f,ChunkSize=36f;
        const int RavineColumns=70,RavineRows=49;
        const float RavineX=-50f,RavineZ=-18f;
        static bool SurveyFree(byte[] mask,Rect a)
        {
            if(a.xMin<SurveyLeft||a.xMax>SurveyRight||a.yMin<SurveyBottom||a.yMax>SurveyTop)return false;
            int x0=Mathf.Clamp(Mathf.FloorToInt((a.xMin-SurveyLeft)/(SurveyRight-SurveyLeft)*SurveyWidth)-1,0,SurveyWidth-1);
            int x1=Mathf.Clamp(Mathf.CeilToInt((a.xMax-SurveyLeft)/(SurveyRight-SurveyLeft)*SurveyWidth)+1,0,SurveyWidth-1);
            int z0=Mathf.Clamp(Mathf.FloorToInt((SurveyTop-a.yMax)/(SurveyTop-SurveyBottom)*SurveyHeight)-1,0,SurveyHeight-1);
            int z1=Mathf.Clamp(Mathf.CeilToInt((SurveyTop-a.yMin)/(SurveyTop-SurveyBottom)*SurveyHeight)+1,0,SurveyHeight-1);
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++){
                int bit=z*SurveyWidth+x;
                if((mask[bit>>3]&(1<<(bit&7)))!=0)return false;
            }
            return true;
        }

        struct RavineTriangle
        {
            internal Vector3 A,B,C;
            internal bool Height(float x,float z,out float y)
            {
                var e=B-A;var f=C-A;float det=e.x*f.z-e.z*f.x;
                if(Mathf.Abs(det)<.001f){y=0;return false;}
                float u=((x-A.x)*f.z-(z-A.z)*f.x)/det;
                float v=(e.x*(z-A.z)-e.z*(x-A.x))/det;
                y=A.y+e.y*u+f.y*v;
                return u>=-.001f&&v>=-.001f&&u+v<=1.001f;
            }
        }

        // Sample only the old decorative ravine itself, never a playable surface.
        // We leave all old meshes intact and seat the new terrain on top of it.
        static Dictionary<Vector2Int,List<RavineTriangle>> ReadOldRavine(Transform world)
        {
            const float bucket=8f;
            var map=new Dictionary<Vector2Int,List<RavineTriangle>>();
            foreach(var mf in world.GetComponentsInChildren<MeshFilter>(false)){
                if(!mf.name.StartsWith("Ruins ravine - ",StringComparison.Ordinal) ||
                   !mf.TryGetComponent<MeshRenderer>(out var r)||!r.enabled)continue;
                var mesh=mf.sharedMesh;if(mesh==null||!mesh.isReadable)continue;
                var trans=world.worldToLocalMatrix*mf.transform.localToWorldMatrix;
                var v=mesh.vertices;
                for(int i=0;i<v.Length;i++)v[i]=trans.MultiplyPoint3x4(v[i]);
                var ind=mesh.triangles;
                for(int i=0;i+2<ind.Length;i+=3){
                    var a=v[ind[i]];var b=v[ind[i+1]];var c=v[ind[i+2]];
                    var lo=Vector3.Min(a,Vector3.Min(b,c));var hi=Vector3.Max(a,Vector3.Max(b,c));
                    if(hi.y>0||hi.x<SurveyLeft||lo.x>SurveyRight||hi.z<SurveyBottom||lo.z>SurveyTop) continue;
                    var tri=new RavineTriangle{A=a,B=b,C=c};
                    for(int zz=Mathf.FloorToInt(lo.z/bucket);zz<=Mathf.FloorToInt(hi.z/bucket);zz++)
                    for(int xx=Mathf.FloorToInt(lo.x/bucket);xx<=Mathf.FloorToInt(hi.x/bucket);xx++){
                        var k=new Vector2Int(xx,zz);
                        if(!map.TryGetValue(k,out var l))map[k]=l=new List<RavineTriangle>();
                        l.Add(tri);
                    }
                }
            }
            return map;
        }

        static List<Rect> RuinsProtectedHardware(Transform world)
        {
            var hardware=new List<Rect>();
            foreach(var c in world.GetComponentsInChildren<Collider>(false)){
                if(!c.enabled)continue;
                var b=c.bounds;
                var a=world.InverseTransformPoint(b.min);var z=world.InverseTransformPoint(b.max);
                hardware.Add(Rect.MinMaxRect(a.x-.9f,a.z-.9f,z.x+.9f,z.z+.9f));
            }
            return hardware;
        }
        static bool RuinsHardwareFree(List<Rect> hardware,Rect candidate)
        {
            foreach(var a in hardware)if(a.Overlaps(candidate))return false;
            return true;
        }

        static bool MountPreparedRuins(Transform world,Transform host,FloorLayout layout,BlueVistaLifetime life,
            Material original,byte[] mask,Func<Rect,bool> free)
        {
            // Keep both original vertical protection checks before touching old tiles.
            foreach(var solid in world.GetComponentsInChildren<Collider>(false))
                if(solid.enabled&&!solid.isTrigger&&
                    (solid.bounds.min.y-world.position.y<=-3.45f+2.5f ||
                     solid.bounds.min.y-world.position.y<=-1.82f+.60f))
                    return false;
            var prefab=Resources.Load<GameObject>(PreparedRuinsVista.ResourcePath);
            var hardware=RuinsProtectedHardware(world);
            string reason="missing asset";
            if(prefab==null || !prefab.TryGetComponent<PreparedRuinsVista>(out var source) ||
                !source.Matches(world,layout,mask,free,q=>RuinsHardwareFree(hardware,q),out reason))
            {
                Debug.LogError("[Prepared F2 exterior] Refusing stale or missing prefab: "+reason);
                return false;
            }
            var palette=Resources.Load<Shader>("RuinVistaPalette");
            var expected=palette!=null&&palette.isSupported?palette:original.shader;
            if(source.Landscape.shader!=expected || !expected.isSupported ||
                (source.HasAir&&(source.Air.shader==null||!source.Air.shader.isSupported)))
                return false;
            var mounted=UnityEngine.Object.Instantiate(prefab,host,false);
            var data=mounted.GetComponent<PreparedRuinsVista>();
            var terrain=new Material(source.Landscape){name=source.Landscape.name};
            life.Material=terrain;
            UnityEngine.Object.Destroy(original);
            if(expected==palette){
                host.gameObject.AddComponent<RuinVistaTextureLease>().Bind(terrain);
                terrain.SetColor("_Haze",new Color(.075f,.146f,.169f));
                terrain.SetVector("_RuinWarmAnchor",new Vector4(world.position.x-24,world.position.z-14,0,0));
            }
            Material air=null;
            if(source.HasAir)
            {
                var node=mounted.transform.Find("Ruins background air");
                if(node==null)throw new InvalidOperationException("Prepared F2 air group missing.");
                air=new Material(source.Air){name=source.Air.name};
                node.gameObject.AddComponent<BlueVistaLifetime>().Material=air;
            }
            data.BindMaterials(terrain,air);
            // Never add baked Mesh assets to BlueVistaLifetime.Meshes; owner destroys that list.
            var lease=host.gameObject.AddComponent<RuinRavineCutLease>();
            if(!lease.Bind(world))throw new InvalidOperationException("Prepared F2 original ravine lease failed.");
            var mantle=Resources.Load<Shader>("RuinRavineMasked");
            if(mantle!=null&&mantle.isSupported)
                host.gameObject.AddComponent<RuinVaultMatteLease>().Bind(world,mantle);
            Debug.Log($"[Prepared F2 exterior] MOUNT_PASS meshes={data.MeshCount}, triangles={data.Triangles}; no runtime geometry generation.");
            return true;
        }

        static bool InstallSurveyedRuins(Transform world,Transform host,FloorLayout layout,BlueVistaLifetime life,Material material,Func<Rect,bool> free)
        {
            if(!SurveyedRuins(layout,world))return false;
            var art=Resources.Load<TextAsset>("RuinVistaProtected");
            if(art==null)return false;
            var mask=art.bytes;
            if(mask.Length!=(SurveyWidth*SurveyHeight+7)/8)return false;
            if(Quaternion.Angle(world.rotation,Quaternion.identity)>.01f ||
                (world.lossyScale-Vector3.one).sqrMagnitude>.0001f)return false;
            if(!PreparedRuinsVista.CaptureRequested)
                return MountPreparedRuins(world,host,layout,life,material,mask,free);
#if UNITY_EDITOR
            var recorded=new List<PreparedRuinsVista.Query>(6000);
            var recordedHardware=new List<PreparedRuinsVista.Query>(100);
            var originalFree=free;
            free=q=>{bool b=originalFree(q);recorded.Add(new PreparedRuinsVista.Query(q,b));return b;};
#endif
            var old=ReadOldRavine(world);
            if(old.Count==0)return false;
            var ledges=new bool[RavineColumns,RavineRows];
            for(int j=0;j<RavineRows;j++)for(int i=0;i<RavineColumns;i++)
                ledges[i,j]=free(new Rect(RavineX+i*Tile,RavineZ+j*Tile,Tile,Tile)) &&
                            SurveyFree(mask,new Rect(RavineX+i*Tile,RavineZ+j*Tile,Tile,Tile));
            bool Safe(Rect q)=>free(q)&&SurveyFree(mask,q);
            float RockHeight(float x,float z)
            {
                float y=-12.0f;
                if(old.TryGetValue(new Vector2Int(Mathf.FloorToInt(x/8f),Mathf.FloorToInt(z/8f)),out var bucket)){
                    foreach(var tri in bucket)if(tri.Height(x,z,out var h))y=Mathf.Max(y,h);
                }
                float shift=Mathf.PerlinNoise(x*.075f+9.3f,z*.079f+6.1f);
                float river=FlowDistance(x,z);
                float shelf=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((river-1.6f)/8.6f));
                float rises=Mathf.SmoothStep(0f,1f,Mathf.Max(Mathf.Abs(x-22f)/76f,Mathf.Abs(z-31)/63));
                float shoulder=(1f-Mathf.SmoothStep(0f,1f,Mathf.Abs(river-6.0f)/4.3f));
                float localBreak=Mathf.PerlinNoise(x*.194f+17,z*.176f+24);
                int i0=Mathf.FloorToInt((x-RavineX)/Tile), j0=Mathf.FloorToInt((z-RavineZ)/Tile);
                float fromEdge=6;
                for(int j=j0-3;j<=j0+3;j++)for(int i=i0-3;i<=i0+3;i++){
                    if(i>=0&&j>=0&&i<RavineColumns&&j<RavineRows&&ledges[i,j])continue;
                    float x0=RavineX+i*Tile,z0=RavineZ+j*Tile;
                    float dx=Mathf.Max(0,Mathf.Max(x0-x,x-x0-Tile));
                    float dz=Mathf.Max(0,Mathf.Max(z0-z,z-z0-Tile));
                    fromEdge=Mathf.Min(fromEdge,Mathf.Sqrt(dx*dx+dz*dz));
                }
                float core=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(fromEdge/4.7f));
                float deepen=Mathf.Lerp(5.5f,.2f,shelf);
                float bank=shelf*(.20f+shift*2.55f+localBreak*1.1f+rises*3.1f+shoulder*2.3f);
                                float contour=RuinsLandformHeight(x,z,y+.024f+core*(bank-deepen),river,fromEdge);
                // Inner loop (P3 east): the 2 m upper grid previously crossed the
                // bed 1–1.6 m above the real water, causing a straight wet-color
                // patch. Continue the small ravine down into the existing basin
                // with smooth lateral and along-stream slopes. All generated
                // surface cells still pass the original blue mask.
                float innerZ=29.2f+1.5f*Mathf.Sin(x*.18f);
                float along=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((x-8.5f)/4.2f))*
                    (1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((x-24f)/5.5f)));
                float cross=1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01((Mathf.Abs(z-innerZ)-.93f)/2.30f));
                return contour-2.55f*along*cross;

            }
            // A blue volume can run BELOW a protected footprint, not through its
            // architecture. Abort if this fixed floor ever gains a lower playable layer.
            const float bedCeiling=-3.45f;
            foreach(var solid in world.GetComponentsInChildren<Collider>(false)){
                if(solid.enabled && !solid.isTrigger && solid.bounds.min.y-world.position.y<=bedCeiling+2.5f)
                    return false;
            }
            int triangles=0;
            const int DepthLimit=15100;
            const int CityLimit=21000;
            int cityTriangles=0;
            const int TriangleLimit=40600;
            var groups=new Dictionary<Vector2Int,Batch>();
            int thickets=0, trees=0;
            // The authored grid uses exact integer two-metre coordinates. Reuse
            // only shared corners; landmark heights keep using RockHeight directly.
            const int cornerStride=RavineColumns+1;
            var cornerY=new float[cornerStride*(RavineRows+1)];
            var cornerReady=new bool[cornerY.Length];
            float CornerHeight(int column,int row,float x,float z){
                int key=row*cornerStride+column;
                if(!cornerReady[key]){
                    cornerY[key]=RockHeight(x,z);cornerReady[key]=true;
                }
                return cornerY[key];
            }
            // Same terrain inputs at shared vertices. Leave the guarded halo
            // untouched; do not extend triangles from an allowed cell into it.
            for(int j=0;j<RavineRows;j++)
            for(int i=0;i<RavineColumns;i++){
                if(!ledges[i,j])continue;
                float x=RavineX+i*Tile,z=RavineZ+j*Tile;
                var ix=Mathf.FloorToInt(x/ChunkSize);var iz=Mathf.FloorToInt(z/ChunkSize);
                var k=new Vector2Int(ix,iz);
                if(!groups.TryGetValue(k,out var g))groups[k]=g=new Batch(new System.Random(76331+ix*983+iz*197),2,
                    new Rect(ix*ChunkSize-.1f,iz*ChunkSize-.1f,ChunkSize+2.2f,ChunkSize+2.2f));
                var a=new Vector3(x,CornerHeight(i,j,x,z),z);
                var b=new Vector3(x+Tile,CornerHeight(i+1,j,x+Tile,z),z);
                var c=new Vector3(x+Tile,CornerHeight(i+1,j+1,x+Tile,z+Tile),z+Tile);
                var d=new Vector3(x,CornerHeight(i,j+1,x,z+Tile),z+Tile);
                g.RuinSlope(a,b,c,d);
                float midX=x+1,midZ=z+1;
                float place=Mathf.PerlinNoise(x*.42f+42,z*.42f-9);
                bool medium=midX>-46&&midX<81&&midZ>-16&&midZ<77;
                if(medium && FlowDistance(midX,midZ)>2.0f){
                    float yy=(a.y+b.y+c.y+d.y)*.25f;
                    if(place>.705f && trees<38){
                        g.RuinCanopy(midX,yy-.23f,midZ,.67f+place*.18f);
                        trees++;
                    } else if(place<.298f&&thickets<45) {
                        g.RuinThicket(midX,midZ,yy-.04f,.73f);
                        thickets++;
                    }
                }
            }
            if(groups.Count==0)return false;
            var palette=Resources.Load<Shader>("RuinVistaPalette");
            if(palette!=null && palette.isSupported){
                var prior=material;
                // Construct against the destination shader before binding its
                // texture IDs. Do not copy F1/common shader slot state into F2.
                var enhanced=new Material(palette){name="Site-specific ruin landscape"};
                host.gameObject.AddComponent<RuinVistaTextureLease>().Bind(enhanced);
                enhanced.SetColor("_Haze",new Color(.075f,.146f,.169f));
                enhanced.SetVector("_RuinWarmAnchor",new Vector4(world.position.x-24,world.position.z-14,0,0));
                material=enhanced;life.Material=enhanced;
                UnityEngine.Object.Destroy(prior);
            }
            void Emit(Batch g,string label,bool depth=false,bool cityPart=false,bool grovePart=false)
            {
                int tris=g.Vertices.Count/3;
                if(tris==0 || (!grovePart && (cityPart?cityTriangles+tris>CityLimit:triangles+tris>TriangleLimit+(depth?DepthLimit:0))))return;
                if(!grovePart){if(cityPart)cityTriangles+=tris;else triangles+=tris;}
                var m=g.Bake(label);life.Meshes.Add(m);
                var node=new GameObject(label);node.transform.SetParent(host,false);
                node.AddComponent<MeshFilter>().sharedMesh=m;
                var ro=node.AddComponent<MeshRenderer>();ro.sharedMaterial=material;
                ro.shadowCastingMode=ShadowCastingMode.Off;ro.receiveShadows=false;
                ro.lightProbeUsage=LightProbeUsage.Off;ro.reflectionProbeUsage=ReflectionProbeUsage.Off;
                ro.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            var atmosphere=Resources.Load<Shader>("DungeonRedesign/ReferenceGrotto/GrottoSpray");
            BlueVistaLifetime air=null;
            void EmitAir(Batch b,string label){
                if(atmosphere==null||!atmosphere.isSupported||b.Vertices.Count==0)return;
                if(air==null){
                    var owner=new GameObject("Ruins background air");owner.transform.SetParent(host,false);
                    air=owner.AddComponent<BlueVistaLifetime>();
                    air.Material=new Material(atmosphere){name="Vista / soft backlit spray"};
                }
                var mesh=b.Bake(label);air.Meshes.Add(mesh);
                var node=new GameObject(label);node.transform.SetParent(air.transform,false);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=node.AddComponent<MeshRenderer>();r.sharedMaterial=air.Material;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
            }
            foreach(var g in groups)Emit(g.Value,"Ruins / ravine ground "+g.Key.x+","+g.Key.y);
            // Major landmarks are placed from the joint concept, not scattered
            // over rooms. A narrower fallback remains in the same blue district.
            var districts=new (string title,float x,float z,float w,float depth,int type)[]{
                ("West / cascade terrace",-31,31,9,10,1),("West / grove",-29,18,8,7,2),
                ("West / column-hall outskirts",-25,49,7,6,2),("West / cascade foothills",-40,42,8,8,1),
                ("South / roofless market",16,-9,16,8,3),("South / eroded foundations",-14,-11,11,8,3),
                ("Garden vista / left cascade",-15.8f,-16.3f,4.9f,3.8f,9),
                ("Garden vista / west grove shore",-12,2,6.6f,3.8f,2),
                ("South-east / rooted slope",46,4,10,8,2),("East / circular cistern",64,28,10,8,4),
                ("East / waterfall below well",67,23,9,9,1),("East / stairs skyline",61,65,10,8,2),
                ("North / broken aqueduct",4,68,31,5,5),("North / roofs at old temple",16,59,9,6,3),
                ("North-west / fallen courtyards",-18,57,11,7,3),("Central / sunken orchard",20,29,13,2.1f,6),
                ("South-west / two-step waterfall",-32,-7,11,8,1),("Outer east / district silhouettes",78,52,10,14,3),
                ("Outer west / city behind garden",-44,7,9,12,3), ("West / vaulted terrace above cascades",-39,-14,8,7,5),
            };
            for(int i=0;i<districts.Length;i++){
                var s=districts[i];
                Rect site=new(s.x-s.w*.5f,s.z-s.depth*.5f,s.w,s.depth);
                if(!Safe(site)){
                    bool found=false;int[] deltas={0,-3,3,-6,6,-9,9};
                    foreach(float factor in (s.type==5?new[]{1f,.8f,.65f}:new[]{1f,.79f,.58f})){
                        foreach(int oz in deltas){
                            foreach(int ox in deltas){
                                var candidate=new Rect(s.x+ox-s.w*factor*.5f,s.z+oz-s.depth*factor*.5f,s.w*factor,s.depth*factor);
                                if(!Safe(candidate))continue;site=candidate;found=true;break;
                            }
                            if(found)break;
                        }
                        if(found)break;
                    }
                    if(!found)continue;
                }
                var g=new Batch(new System.Random(51929+i*701),2,site);
                g.RuinLandmark(site,s.type,RockHeight);
                Emit(g,s.title);
                if(s.type==9){
                    int cx=Mathf.FloorToInt(site.center.x),cz=Mathf.FloorToInt(site.center.y);
                    var sprayRect=new Rect(cx-1.6f,cz-1.20f,3.2f,2.4f);
                    if(Safe(sprayRect)){
                        var mist=new Batch(new System.Random(616561),2,sprayRect);
                        float ground=RockHeight(cx,cz);
                        for(int splash=0;splash<5;splash++){
                            float x=cx+Mathf.Sin(splash*2.39f)*.85f;
                            float z=cz+Mathf.Cos(splash*2.39f)*.67f;
                            var p=new Vector3(x,ground+.34f+splash*.21f,z);
                            mist.RuinAirStrip(p+Vector3.up*.83f,p-Vector3.up*.12f,.29f,.60f,splash*.87f,
                                new Color(.56f,.76f,.72f,.22f));
                        }
                        EmitAir(mist,"Ruins / light mist at cascade base");
                    }
                }
            }
            // The broad silhouettes are beyond the surveyed playable envelope,
            // not background plates or a skybox. One batched mesh per district.
            var farSites=new (string title,Rect r,int variant)[]{
                ("Far / south-west forested ravine",new Rect(-76,-61,32,38),0),
                ("Far / southern flooded ruins",new Rect(-29,-54,49,32),1),
                ("Far / western cliff district",new Rect(-88,4,34,45),2),
                ("Far / ruined northern aqueduct",new Rect(-11,84,66,21),3),
                ("Far / eastern ravine and watchtowers",new Rect(93,1,29,53),4),
                ("Far / south-eastern shoulders",new Rect(55,-44,31,22),5)
            };
            for(int j=0;j<farSites.Length;j++){
                var f=farSites[j];var r=f.r;
                if(!(r.xMax<SurveyLeft-1||r.xMin>SurveyRight+1||r.yMax<SurveyBottom-1||r.yMin>SurveyTop+1)||!free(r))continue;
                var g=new Batch(new System.Random(92511+j*19733),2,r);
                g.RuinFarDistrict(r,f.variant);Emit(g,f.title);
            }

            // Depth behind the ruins: an actual faceted cavern wall, continuous
            // behind the separate skyline districts. No sky/lighting changes.
            const int rockRing=64;
            var shellGroups=new Dictionary<int,Batch>();
            Vector3 Rim(int i,int level){
                float a=i*2*Mathf.PI/rockRing;
                float n=Mathf.PerlinNoise(Mathf.Cos(a)*4.4f+5.25f,Mathf.Sin(a)*4.4f+6.25f);
                float radius=level switch {0=>.975f,1=>1.009f,2=>1.023f,3=>1.065f,_=>.991f};
                radius+=.018f*Mathf.Sin(7*a)+.021f*Mathf.Cos(9*a)+.012f*Mathf.Sin(21*a+level*.44f);
                float x=17+(121+9*n)*Mathf.Cos(a)*radius;
                float z=29+(98+10*n)*Mathf.Sin(a)*radius;
                float folds=5.1f*Mathf.Sin(11*a+.52f*level)+3.8f*Mathf.Sin(19*a+.24f*level);
                return new Vector3(x,level switch {0=>-16.5f,1=>1.7f+9.3f*n+folds*.46f,
                    2=>17f+11.8f*n+folds*.72f,3=>42f+14f*n+folds,_=>111f+13f*n+folds},z);
            }
            int wallSections=0;
            for(int i=0;i<rockRing;i++){
                var lo=Rim(i,0); var hi=lo;
                for(int j=0;j<5;j++)for(int k=0;k<2;k++){
                    var t=Rim(i+k,j);
                    lo=Vector3.Min(lo,t);hi=Vector3.Max(hi,t);
                }
                var border=new Rect(lo.x-.08f,lo.z-.08f,hi.x-lo.x+.16f,hi.z-lo.z+.16f);
                if(!(border.xMax<SurveyLeft-1||border.xMin>SurveyRight+1||border.yMax<SurveyBottom-1||border.yMin>SurveyTop+1))continue;
                wallSections++;
                int id=i/8;
                if(!shellGroups.TryGetValue(id,out var g)){
                    g=new Batch(new System.Random(8125+id*1973),2,new Rect(-135,-122,302,291));
                    shellGroups[id]=g;
                }
                for(int k=0;k<4;k++)g.RuinDistantRock(Rim(i,k),Rim(i+1,k),Rim(i+1,k+1),Rim(i,k+1),k);
            }
            // This ring and its bed share their perimeter vertices exactly.
            // Close the vertical gap to the old scenic shelves with real opaque
            // geology (no skybox, collision, navmesh or new lights).
            int shellStart=triangles;
            foreach(var l in shellGroups)Emit(l.Value,"Far / continuous cavern wall "+l.Key,true);
            if(wallSections!=rockRing || triangles-shellStart<rockRing*8)
                throw new InvalidOperationException("Incomplete distant ravine perimeter");
            const int basinRings=10;
            var center=new Vector3(19,-7.2f,30);
            Vector3 BasinPoint(int i,int r){
                float f=r/(float)basinRings;
                float t=f*(.62f+.38f*f);
                var rim=Rim(i,0);
                if(r==basinRings)return rim;
                var p=Vector3.Lerp(center,rim,t);
                float m=Mathf.PerlinNoise(p.x*.052f+16.15f,p.z*.063f+9.33f);
                float n=Mathf.PerlinNoise(p.x*.128f+.21f,p.z*.097f+5.73f);
                float channel=Mathf.SmoothStep(0f,1f,FlowDistance(p.x,p.z)/11f);
                float deepOuter=Mathf.SmoothStep(0f,1f,(t-.72f)/.28f);
                float y=-8.9f+3.8f*m+2.1f*n+1.5f*channel;
                p.y=Mathf.Lerp(Mathf.Min(bedCeiling,y),rim.y,deepOuter);
                return p;
            }
            int bedTriangles=0;
            var basinFaces=new List<RavineTriangle>(rockRing*(2*basinRings-1));
            void BasinTriangle(Batch g,Vector3 a,Vector3 b,Vector3 c){
                g.RuinBasinFace(a,b,c);
                basinFaces.Add(new RavineTriangle{A=a,B=b,C=c});
            }
            float BasinSurface(float x,float z){
                float best=-25f;
                foreach(var f in basinFaces)if(f.Height(x,z,out var h))best=Mathf.Max(best,h);
                return best;
            }
            for(int sector=0;sector<4;sector++){
                var bed=new Batch(new System.Random(66713+sector*47),2,new Rect(-135,-122,302,291));
                var mid=BasinPoint(0,0);
                for(int i=sector*16;i<(sector+1)*16;i++){
                    BasinTriangle(bed,mid,BasinPoint(i+1,1),BasinPoint(i,1));
                    for(int r=1;r<basinRings;r++){
                        var a=BasinPoint(i,r);var b=BasinPoint(i+1,r);
                        var c=BasinPoint(i+1,r+1);var d=BasinPoint(i,r+1);
                        BasinTriangle(bed,a,b,c);BasinTriangle(bed,a,c,d);
                    }
                }
                int before=triangles;
                Emit(bed,"Depth / continuous rocky bed "+sector,true);
                bedTriangles+=triangles-before;
            }
            // Southern silhouette spans the view down from the garden without
            // touching the western walkway or its existing near arch.
            // Landmark axes are fitted to the lookouts, not aligned with the
            // level grid. Both transformed meshes must clear the green envelope.
            var hardware=RuinsProtectedHardware(world);
            bool HardwareFree(Rect candidate){
                bool ok=RuinsHardwareFree(hardware,candidate);
#if UNITY_EDITOR
                recordedHardware.Add(new PreparedRuinsVista.Query(candidate,ok));
#endif
                return ok;
            }
            // The projected survey mask includes the decorative walls themselves.
            // New supports touch only their surveyed lower toes: require an empty
            // underlay below y=-1.98 AND outside every gameplay footprint/collider.
            bool AtlasSupportClear(Rect candidate,float ceiling){
                if(ceiling>-1.98f || candidate.xMin<SurveyLeft || candidate.xMax>SurveyRight ||
                   candidate.yMin<SurveyBottom || candidate.yMax>SurveyTop)return false;
                if(!HardwareFree(candidate))return false;
                foreach(var room in layout.Rooms){
                    var lo=world.InverseTransformPoint(room.min);
                    var hi=world.InverseTransformPoint(room.max);
                    if(Rect.MinMaxRect(lo.x-.9f,lo.z-.9f,hi.x+.9f,hi.z+.9f).Overlaps(candidate))return false;
                }
                for(int m=1;m<layout.Mouths.Count;m+=2){
                    var a=world.InverseTransformPoint(layout.Mouths[m-1].Center);
                    var z=world.InverseTransformPoint(layout.Mouths[m].Center);
                    if(Rect.MinMaxRect(Mathf.Min(a.x,z.x)-2.25f,Mathf.Min(a.z,z.z)-2.25f,
                        Mathf.Max(a.x,z.x)+2.25f,Mathf.Max(a.z,z.z)+2.25f).Overlaps(candidate))return false;
                }
                return true;
            }
            EmitAtlasRuinsFootings(AtlasSupportClear,(x,z)=>Mathf.Min(RockHeight(x,z),BasinSurface(x,z)),
                (g,label)=>Emit(g,label,true,grovePart:true)); // five fixed closed supports, independent 600-triangle allowance
            bool RebuildFar(Rect b){
                // Beyond the surveyed playable envelope, legacy visual shells
                // can meet the new land. All mechanics and colliders still veto.
                if(!(b.xMax<SurveyLeft-1||b.xMin>SurveyRight+1||
                    b.yMax<SurveyBottom-1||b.yMin>SurveyTop+1))return false;
                if(!HardwareFree(b))return false;
                return true;
            }
            EmitRuinsCityArt(Safe,RebuildFar,(x,z)=>Mathf.Max(RockHeight(x,z),BasinSurface(x,z)),(g,label)=>{
                var min=g.Vertices[0];var max=min;
                foreach(var q in g.Vertices){min=Vector3.Min(min,q);max=Vector3.Max(max,q);}
                var b=Rect.MinMaxRect(min.x,min.z,max.x,max.z);
                Emit(g,(RebuildFar(b)?"Far / ":"Ruins / ")+label,true,true);
            });

            // Peripheral shoulders make the buried city continue beyond the
            // reconstructed districts, rather than ending at a flat platform.
            var shoulders=new[]{new Rect(-87,-23,34,32),new Rect(-48,84,38,19),
                new Rect(42,84,40,22),new Rect(94,2,23,23),new Rect(94,49,22,25),
                new Rect(-31,-49,48,25),new Rect(26,-49,58,25),new Rect(-3,101,49,26)};
            for(int i=0;i<shoulders.Length;i++){
                var site=shoulders[i];
                if(!RebuildFar(site))continue;
                var tranche=new Batch(new System.Random(814729+i*419),2,site);
                tranche.RuinRidgeLink(site,i,(x,z)=>Mathf.Max(RockHeight(x,z),BasinSurface(x,z)));
                if(tranche.Vertices.Count==0)continue;
                var footprint=Rect.MinMaxRect(tranche.Vertices[0].x,tranche.Vertices[0].z,tranche.Vertices[0].x,tranche.Vertices[0].z);
                foreach(var k in tranche.Vertices) footprint=Rect.MinMaxRect(Mathf.Min(footprint.xMin,k.x),Mathf.Min(footprint.yMin,k.z),Mathf.Max(footprint.xMax,k.x),Mathf.Max(footprint.yMax,k.z));
                if(RebuildFar(footprint)) Emit(tranche,"Far / continuous outskirts "+i,true,grovePart:true);
            }


            // Weathered northern terraces: the live art camera sees a legacy
            // flat patch near local (29,108). Bury just that off-map surface
            // beneath articulated geomorphology. No old cell or renderer is
            // changed, and all legacy piers still reach into the bank.
            var northernSites=new[]{new Rect(-19,81.35f,22,44),new Rect(3,81.35f,22,44),
                new Rect(25,81.35f,22,44),new Rect(47,81.35f,22,44)};
            for(int i=0;i<northernSites.Length;i++){
                var site=northernSites[i];
                if(!RebuildFar(site))continue;
                var g=new Batch(new System.Random(313613+i*441),2,site);
                g.RuinNorthernTerrace(site,(x,z)=>Mathf.Max(RockHeight(x,z),BasinSurface(x,z)),i);
                Emit(g,"Far / buried city watershed "+i,true,grovePart:true);
            }

            var ceilingBounds=new Rect(-117,-17,62,104);
                        // Close the west canopy into the same actual ring that encloses F2.
            // Sample the shell triangles at y/z, rather than approximating the
            // boundary with a backdrop plane that can detach at side angles.
            float ShellWest(float y,float z)
            {
                float best=float.NegativeInfinity;
                void Cross(Vector3 a,Vector3 b,Vector3 c){
                    var e=b-a;var f=c-a;
                    float det=e.y*f.z-e.z*f.y;
                    if(Mathf.Abs(det)<.001f)return;
                    float u=((y-a.y)*f.z-(z-a.z)*f.y)/det;
                    float v=(e.y*(z-a.z)-e.z*(y-a.y))/det;
                    if(u>=-.001f&&v>=-.001f&&u+v<=1.001f)
                        best=Mathf.Max(best,a.x+e.x*u+f.x*v);
                }
                for(int s=16;s<48;s++)for(int k=0;k<4;k++){
                    var a=Rim(s,k);var b=Rim(s+1,k);
                    var c=Rim(s+1,k+1);var d=Rim(s,k+1);
                    Cross(a,b,c);Cross(a,c,d);
                }
                return best;
            }
            var cave=new Batch(new System.Random(2719),2,new Rect(-142,-20,89,110));
                        var shouldersWest=new Batch(new System.Random(2719^913),2,new Rect(-142,-25,89,121));
            cave.RuinGardenCeiling(ceilingBounds,ShellWest,BasinSurface,shouldersWest);
            Emit(shouldersWest,"Far / descending rock shoulders at west cavern roof",true,grovePart:true);
            Emit(cave,"Far / city / west layered cave roof",true,true);
            // Set the cascade banks into the scene instead of leaving them
            // as an uninterrupted bare strip. Every canopy envelope is blue.
            var bankDistricts=new[]{new Vector2(-32,-7),new Vector2(-27,8),new Vector2(-24,22),
                                    new Vector2(-19,-8),new Vector2(-12,6),new Vector2(-36,13),
                                    new Vector2(57,18),new Vector2(62,41)};
            for(int sector=0;sector<bankDistricts.Length;sector++){
                var site=bankDistricts[sector];var rng=new System.Random(81409+sector*113);
                var cluster=new Batch(rng,2,new Rect(site.x-8,site.y-8,16,16));
                int accepted=0;
                for(int pick=0;pick<32 && accepted<9;pick++){
                    float a=pick*2.399963f,r=1.6f+pick*.30f;
                    float x=site.x+Mathf.Cos(a)*r,z=site.y+Mathf.Sin(a)*r;
                    float size=.95f+(float)rng.NextDouble()*.77f;
                    if(FlowDistance(x,z)<1.9f||!Safe(new Rect(x-size*1.60f,z-size*1.60f,size*3.2f,size*3.2f)))continue;
                    float y=RockHeight(x,z);
                    cluster.RuinBankTree(x,y-.10f,z,size,accepted%3);
                    if(accepted%3==0)
                        cluster.RuinGardenPlant("plant_bushDetailed",x-size*.52f,y-.24f,z+size*.30f,size*.51f,true);
                    accepted++;
                }
                Emit(cluster,"Ruins / clustered bank woodland "+sector,true);
            }
            // Set the distant city onto the lower rock behind the aqueduct.
            // These districts were placed by sightlines from the original cameras.
            // Shafts remain far from the protected room volume. Crossed
            // feathered surfaces keep the glow coherent from stereo views.
            var shaft=new Batch(new System.Random(64182),2,new Rect(-135,-122,302,291));
            for(int i=0;i<4;i++){
                float s=i*.82f;
                shaft.RuinAirStrip(new Vector3(-72+s,43.0f+s*.27f,-50-s),new Vector3(-51+s,7.0f,-28.3f-s*.55f),
                    .58f,2.78f,i*.76f,new Color(1.0f,.74f,.38f,.085f));
                shaft.RuinAirStrip(new Vector3(-76-s,45.2f-s*.60f,-13+s),new Vector3(-55.8f-s,9.3f,3.6f+s*2.2f),
                    .64f,2.16f,i*.81f,new Color(.94f,.71f,.40f,.068f));
            }
            EmitAir(shaft,"Far / amber backlit shafts");

            // Dark rounded river stones and rooted low plants interrupt the
            // water loops. Finely clipped batches keep them outside the paths.
            var islands=new (float x,float z)[]{(-17,-18),(-18,-16),(-20,-12),(-22,-7),(-24,0),
                (-23,6),(-31,-5),(-35,3),(-30,20),(-28,37),(62,11),(64,22),(64,37),(68,47)};
            for(int i=0;i<islands.Length;i++){
                var a=islands[i];
                var b=new Rect(a.x-1.2f,a.z-1.20f,2.4f,2.4f);
                if(!Safe(b))continue;
                var g=new Batch(new System.Random(5291+i*113),2,b);
                g.RuinRapidBank(b,Mathf.Max(RockHeight(a.x,a.z),BasinSurface(a.x,a.z))-.25f,i);
                Emit(g,"Ruins / shoal boulders and roots "+i,true,true);
            }
            // Under-room buttresses are a separate scenic stratum below the
            // walkable deck; existing rooms and their walls remain exactly as authored.
            const float supportCeiling=-1.82f;
            foreach(var solid in world.GetComponentsInChildren<Collider>(false))
                if(solid.enabled && !solid.isTrigger && solid.bounds.min.y-world.position.y<=supportCeiling+.60f)
                    throw new InvalidOperationException("Scenic foundation is too close to solid gameplay");
            for(int i=0;i<layout.Rooms.Count;i++){
                var rb=layout.Rooms[i];
                var mid=world.InverseTransformPoint(rb.center);
                var b=new Rect(mid.x-rb.extents.x*.82f,mid.z-rb.extents.z*.82f,rb.size.x*.82f,rb.size.z*.82f);
                var g=new Batch(new System.Random(78931+i*791),2,b);
                g.RuinConnectedFooting(b.center.x,b.center.y,b.width*.46f,b.height*.46f,
                    Mathf.Min(-10.6f,BasinSurface(mid.x,mid.z)-1.2f),supportCeiling,14);
                Emit(g,"Support / grounded room "+(i+1),true,true);
            }
            // Ray-sighted empty space under the old west decorative landing.
            // No gameplay ground is in this footprint and the landing is kept intact.
            var landing=new Rect(-42.9f,51f,8.0f,7.8f);
            bool outsideRooms=true;
            foreach(var rb in layout.Rooms){
                var p0=world.InverseTransformPoint(rb.min);var p1=world.InverseTransformPoint(rb.max);
                if(landing.Overlaps(Rect.MinMaxRect(p0.x-.95f,p0.z-.95f,p1.x+.95f,p1.z+.95f)))outsideRooms=false;
            }
            if(outsideRooms){
                var sceneryFoot=new Batch(new System.Random(69113),2,landing);
                sceneryFoot.RuinConnectedFooting(-39.6f,53.35f,3.55f,2.4f,-12.1f,-1.03f,11);
                sceneryFoot.RuinConnectedFooting(-37.1f,56.15f,2.06f,2.45f,-11.8f,-1.09f,10);
                Emit(sceneryFoot,"Support / west decorative landing",true,true);
            }

            // Root new vegetation on the actual rendered triangular slopes.
            // Every batch is opaque and wholly outside the protected envelope.
            var groves=new Dictionary<Vector2Int,Batch>();
            var planted=new List<Vector2>();
            float SlopeAt(float x,float z) {
                int i=Mathf.FloorToInt((x-RavineX)/Tile), j=Mathf.FloorToInt((z-RavineZ)/Tile);
                if(i<0||j<0||i>=RavineColumns||j>=RavineRows||!ledges[i,j])return float.NegativeInfinity;
                float x0=RavineX+i*Tile,z0=RavineZ+j*Tile,u=(x-x0)/Tile,v=(z-z0)/Tile;
                float a=RockHeight(x0,z0), c=RockHeight(x0+Tile,z0+Tile);
                return v>=u?a+(RockHeight(x0,z0+Tile)-a)*(v-u)+(c-a)*u:
                    a+(RockHeight(x0+Tile,z0)-a)*(u-v)+(c-a)*v;
            }
            var growth=new System.Random(7049181);
            int foliageBudget=3900;
            var habitat=new (Rect area,int count)[]{
                (new Rect(-46,-17,35,25),25),(new Rect(-44,7,33,27),20),
                (new Rect(-42,37,29,34),15),(new Rect(-3,4,43,9),16),
                (new Rect(10,26,22,7),12),(new Rect(9,47,24,25),17),
                (new Rect(48,-14,31,34),19),(new Rect(51,21,30,51),25),
                (new Rect(-17,-18,53,12),20),(new Rect(-12,63,49,14),20)
            };
            for(int h=0;h<habitat.Length;h++){
                var a=habitat[h].area;
                for(int trial=0,accepted=0;trial<habitat[h].count*9&&accepted<habitat[h].count;trial++){
                    float x=Mathf.Lerp(a.xMin,a.xMax,(float)growth.NextDouble());
                    float z=Mathf.Lerp(a.yMin,a.yMax,(float)growth.NextDouble());
                    float r=Mathf.Lerp(.54f,1.66f,(float)growth.NextDouble());
                    bool tall=trial%8==0 && r>.85f;
                    float reach=r*(tall?1.58f:1.24f);
                    if(FlowDistance(x,z)<2.05f+reach*.46f || !Safe(new Rect(x-reach,z-reach,reach*2,reach*2)))continue;
                    float y=SlopeAt(x,z);
                    float bottom=BasinSurface(x,z);
                    if(bottom< -22f)continue;
                    y=Mathf.Max(y,bottom);
                    bool crowded=false;
                    var point=new Vector2(x,z);
                    foreach(var q in planted)if((q-point).sqrMagnitude<2.6f){crowded=true;break;}
                    if(crowded)continue;
                    var cell=new Vector2Int(Mathf.FloorToInt(x/36f),Mathf.FloorToInt(z/36f));
                    if(!groves.TryGetValue(cell,out var grove)){
                        var bounds=new Rect(cell.x*36f-4,cell.y*36f-4,44,44);
                        groves[cell]=grove=new Batch(new System.Random(40827+cell.x*521+cell.y*1993),2,bounds);
                    }
                    int mark=grove.Vertices.Count;
                    bool authored = !tall && accepted%4==0 && DrawRuinsFoliageArt(grove,
                        new Vector3(x,y-.10f,z),new Vector3(Mathf.Cos(x),0,Mathf.Sin(z)),false,
                        Mathf.Clamp(r*.69f,.38f,.84f),Safe,ref foliageBudget);
                    if(!authored)grove.RuinGroundGrowth(x,y-.15f,z,r,tall,trial%3);
                    var lo=grove.Vertices[mark];var hi=lo;
                    for(int k=mark;k<grove.Vertices.Count;k++){
                        lo=Vector3.Min(lo,grove.Vertices[k]);hi=Vector3.Max(hi,grove.Vertices[k]);
                    }
                    if(!Safe(Rect.MinMaxRect(lo.x,lo.z,hi.x,hi.z))) {
                        grove.RuinRemoveTail(mark);continue;
                    }
                    planted.Add(point);accepted++;
                }
            }
            int growthTriangles=0;
            foreach(var pair in groves){
                int n=pair.Value.Vertices.Count/3;
                if(growthTriangles+n>12400)continue;
                growthTriangles+=n;
                Emit(pair.Value,"Ruins / layered rooted grove "+pair.Key.x+","+pair.Key.y,grovePart:true);
            }


            // Terraces carrying water from cliff ledges into the blue basin.
            // These have a continuous rock body, not suspended water decals.
            var ledgeWater=new (float x,float z,float yaw,float size,float height)[]{
                (-26.5f,-13.1f,-34f,1.10f,9.25f),(-39.4f,5.6f,-58f,1.20f,10.5f),
                (75.1f,39.7f,118f,.92f,9.3f),(58.1f,6.6f,139f,.85f,7.9f)
            };
            for(int i=0;i<ledgeWater.Length;i++){
                var a=ledgeWater[i]; var ext=8.20f*a.size;
                var area=new Rect(a.x-ext,a.z-ext,ext*2,ext*2);
                // Only actual vertices are tested for contiguity with the
                // blue zone, not the unused corners of the authoring square.
                var g=new Batch(new System.Random(22711+i*571),2,new Rect(-10,-10,20,20));
                float ground=Mathf.Max(RockHeight(a.x,a.z),BasinSurface(a.x,a.z));
                float? visibleToe=null;
                if(i==0){
                    // View 16: the west bed is above the old foam at this point.
                    // Expose the real third fall on its existing receiving rock;
                    // a separate east strip here would pass through the cliff.
                    var foam=new Vector3(a.x,0,a.z)+Quaternion.Euler(0,a.yaw,0)*Batch.RuinLowestFoamCenter(a.size);
                    const float contactWidth=.79f;
                    if(Safe(new Rect(foam.x-contactWidth,foam.z-contactWidth,contactWidth*2f,contactWidth*2f))){
                        float seat=Mathf.Max(RockHeight(foam.x,foam.z),BasinSurface(foam.x,foam.z))+.025f;
                        if(seat>ground-.94f&&seat<=ground+.07f&&seat<=-2.85f)
                            visibleToe=seat;
                    }
                }
                g.RuinGardensHighCascade(ground,a.size,a.height,i==0,visibleToe);
                g.RuinRotateVista(new Vector3(a.x,0f,a.z),a.yaw);
                var lo=g.Vertices[0];var hi=lo;
                foreach(var k in g.Vertices){lo=Vector3.Min(lo,k);hi=Vector3.Max(hi,k);}
                if(!Safe(Rect.MinMaxRect(lo.x,lo.z,hi.x,hi.z)))continue;
                Emit(g,"Ruins / layered cascade cliffs "+i,true,grovePart:true);
            }

            EmitRuinsHydrologyArt(Safe,RockHeight,BasinSurface,(g,label)=>Emit(g,label,true,grovePart:true));
            if(bedTriangles!=rockRing*(2*basinRings-1))throw new InvalidOperationException("Incomplete lower ravine geometry");
            // The four old tiles only visualized the lower ravine. Suppress
            // them only after the replacement has been fully emitted. Their
            // mesh data, materials, transforms and runtime owners stay intact.
            var lease=host.gameObject.AddComponent<RuinRavineCutLease>();
            if(!lease.Bind(world)) {
                UnityEngine.Object.Destroy(lease);
                throw new InvalidOperationException("The legacy decorative ravine could not be isolated");
            }
            var mantle=Resources.Load<Shader>("RuinRavineMasked");
            if(mantle!=null&&mantle.isSupported){
                var skin=host.gameObject.AddComponent<RuinVaultMatteLease>();
                skin.Bind(world,mantle);
            }
#if UNITY_EDITOR
            PreparedRuinsVista.Capture(world,host,layout,mask,recorded,recordedHardware,material);
#endif
            return true;
        }

        static float FlowDistance(float x,float z)
        {
            float west=Mathf.Abs(x-(-28.5f+4.8f*Mathf.Sin(z*.093f+.9f)));
            float east=Mathf.Abs(x-(65f+4f*Mathf.Sin(z*.086f+.9f)));
            float south=(x>6&&x<43)?Mathf.Abs(z-(-11f+3f*Mathf.Sin(x*.16f))):20f;
            float inner=x>7&&x<34?Mathf.Abs(z-(29.2f+1.5f*Mathf.Sin(x*.18f))):20f;
            float garden=z>-28f&&z<4f?Mathf.Abs(x-(-14.65f-.41f*(z+17f)+.68f*Mathf.Sin(z*.29f))):20f;
            return Mathf.Min(garden,Mathf.Min(Mathf.Min(west,east),Mathf.Min(south,inner)));
        }

        sealed partial class Batch
        {


            internal void RuinRemoveTail(int first){
                int count=Vertices.Count-first;
                Vertices.RemoveRange(first,count);_normals.RemoveRange(first,count);
                _colors.RemoveRange(first,count);_uv.RemoveRange(first,count);
            }
            internal void RuinGroundGrowth(float x,float y,float z,float r,bool taller,int variety){
                if(taller) {
                    RuinBankTree(x,y-.05f,z,r*.82f,variety);
                    return;
                }
                var leaves=(variety==0?new Color(.44f,.56f,.24f):variety==1?
                    new Color(.32f,.46f,.19f):new Color(.54f,.56f,.24f)).linear;
                leaves.a=.44f;
                const int blades=7;
                float phase=F(0,6.28f);
                var center=P(x,y+r*.49f,z);
                for(int i=0;i<blades;i++) {
                    float a=phase+i*6.283185f/blades;
                    var dir=P(Mathf.Cos(a),0,Mathf.Sin(a));
                    var side=P(-dir.z,0,dir.x);
                    var stem=P(x,y-.08f,z)+dir*r*.14f;
                    var tip=stem+dir*r*F(.63f,1.02f)+Vector3.up*r*F(.22f,.62f);
                    var mid=Vector3.Lerp(stem,tip,.58f)+Vector3.up*r*.29f;
                    var wing=side*r*F(.14f,.22f);
                    T(stem,mid-wing,mid,Shade(leaves,.61f,.93f));T(stem,mid,mid+wing,Shade(leaves,.68f,1.00f));
                    T(mid-wing,tip,mid,Shade(leaves,.82f,1.17f));T(mid,tip,mid+wing,Shade(leaves,.91f,1.24f));
                    T(center,mid,stem,Shade(leaves,.45f,.69f));
                }
            }


            internal static Vector3 RuinLowestFoamCenter(float s){
                float angle=-17f*Mathf.Deg2Rad;
                return P(1.08f*s,0f,4.99f*s)+new Vector3(-Mathf.Sin(angle),0f,Mathf.Cos(angle))*(1.07f*s*.35f);
            }

            internal void RuinGardensHighCascade(float ground,float s,float height,bool soften,float? visibleToe){
                var tone=new Color(.37f,.43f,.38f,0).linear;
                float low=ground-1.6f, crest=ground+height, shelf=ground+height*.48f;
                RuinTerraceSeat(-.86f*s,-1.65f*s,4.35f*s,2.77f*s,low,crest-.065f);
                RuinTerraceSeat(.55f*s,1.25f*s,4.02f*s,2.56f*s,low-.40f,shelf-.04f);
                RuinTerraceSeat(.94f*s,3.55f*s,3.36f*s,1.65f*s,low-.48f,ground+.34f);
                if(s>1.17f && !ScanCliff(P(-3.45f*s,low,-.72f*s),P(4.10f*s,height+1.50f,5.40f*s),-21f,tone) || s<=1.17f)
                    Stratum(-3.38f*s,-.62f*s,2.10f*s,2.72f*s,low,height+1.52f,10,tone,.19f);
                if(s>1.17f && !ScanCliff(P(2.42f*s,low,1.03f*s),P(3.43f*s,shelf-low-.12f,4.68f*s),17f,tone) || s<=1.17f)
                    Stratum(2.31f*s,1.03f*s,1.72f*s,2.20f*s,low,shelf-low-.12f,9,tone,.16f);
                Basin(-.72f*s,-.94f*s,1.34f*s,1.02f*s,crest+.015f);
                RuinCascade(-.68f*s,1.03f*s,shelf+.022f,crest+.017f,2.46f*s,8f);
                Basin(.21f*s,2.15f*s,1.99f*s,1.24f*s,shelf+.023f);
                RuinCascade(.65f*s,3.73f*s,ground+.36f,shelf+.022f,1.72f*s,-13f);
                Basin(1.05f*s,4.51f*s,1.24f*s,.68f*s,ground+.361f);
                RuinCascade(1.08f*s,4.99f*s,visibleToe??ground-.94f,ground+.362f,1.07f*s,-17f);
                RuinBankTree(-2.70f*s,crest-.10f,-1.00f*s,1.13f*s,1);
                RuinBankTree(1.56f*s,crest-.10f,-2.16f*s,1.04f*s,0);
                RuinBankTree(-1.99f*s,shelf-.12f,2.62f*s,.97f*s,2);
                for(int i=0;i<7;i++){
                    var x=(i-3)*.95f*s;
                    if(i<2||i>4)RuinGroundGrowth(x,crest-.18f,-.21f*s,.57f*s,false,i%3);
                    RuinGroundGrowth(x,shelf-.16f,1.38f*s,.49f*s,false,(i+1)%3);
                    if(i!=3 && i!=4)HangingIvy(x,crest+.012f,.75f*s,F(.64f,1.32f));
                }
                if(soften){
                    // Small rooted mats follow the dry sides of the actual ledges.
                    RuinGroundGrowth(-1.98f*s,shelf-.04f,1.28f*s,.48f,false,1);
                    RuinGroundGrowth(2.44f*s,shelf-.04f,1.58f*s,.49f,false,2);
                    RuinGroundGrowth(-.65f*s,ground+.31f,3.98f*s,.43f,false,1);
                }
            }


            internal void RuinRidgeLink(Rect site,int sector,Func<float,float,float> ground){
                const int strips=12,layers=4;
                var p=new Vector3[strips+1,layers+1];
                bool sides=sector==0||sector==3||sector==4;
                for(int i=0;i<=strips;i++){
                    var k=i/(float)strips;
                    var curve=Mathf.Sin(Mathf.PI*k);
                    for(int j=0;j<=layers;j++){
                        float v=j/(float)layers;
                        float x=sides?site.xMin+site.width*v:site.xMin+site.width*k;
                        float z=sides?site.yMin+site.height*k:site.yMin+site.height*v;
                        float rise=(.31f+.69f*Mathf.PerlinNoise(x*.08f+22,z*.071f+31))*
                            (sector==2?13f:sector==4?10f:8.8f)*curve;
                        float wall=j==0||j==layers?-2.0f:(j==1?.92f:j==2?.59f:.32f)*rise;
                        if(sector==7&&j>0&&j<layers)wall+=7.8f*curve;
                        float baseY=ground(x,z);
                        p[i,j]=P(x,baseY+wall,z);
                    }
                }
                for(int i=0;i<strips;i++)for(int j=0;j<layers;j++)
                    if(sides) RuinSlope(p[i,j],p[i,j+1],p[i+1,j+1],p[i+1,j]);
                    else RuinSlope(p[i,j],p[i+1,j],p[i+1,j+1],p[i,j+1]);
                for(int i=1;i<strips;i+=2){
                    Vector3 k=Vector3.Lerp(p[i,1],p[i+1,1],.3f);
                    if(i%4==1)RuinBankTree(k.x,k.y-.34f,k.z,F(1.23f,2.38f),(i+sector)%3);
                    k=Vector3.Lerp(p[i,2],p[i+1,2],.54f);
                    RuinGroundGrowth(k.x,k.y-.24f,k.z,F(1.05f,1.66f),false,sector%3);
                }
            }


            internal void RuinNorthernTerrace(Rect area,Func<float,float,float> bed,int part){
                const int cells=9,depth=16;
                Vector3 Sample(float x,float z){
                    float distance=Mathf.Abs(x-(36f-6.0f*Mathf.Sin(z*.12f+.4f)));
                    float channel=Mathf.SmoothStep(0f,1f,Mathf.Clamp01((distance-.48f)/4.2f));
                    float edges=Mathf.SmoothStep(0f,1f,Mathf.Clamp01(Mathf.Min(Mathf.Min((x+19f)/7f,(69f-x)/8f),
                        Mathf.Min((z-81.35f)/6.7f,(125.35f-z)/7f))));
                    float ripple=Mathf.PerlinNoise(x*.123f+17.05f,z*.099f+62)*2.8f;
                    float kh=Mathf.PerlinNoise(x*.046f+16.9f,z*.061f+12)*3.1f;
                    float levels=Mathf.SmoothStep(.15f,.88f,.5f+Mathf.Sin(z*.40f+kh)*.47f);
                    float high=-.46f+channel*(1.15f+ripple+levels*2.35f)+kh*.56f;
                    return P(x,Mathf.Lerp(bed(x,z)-.35f,high,edges),z);
                }
                for(int j=0;j<depth;j++)for(int i=0;i<cells;i++){
                    float x=Mathf.Lerp(area.xMin,area.xMax,i/(float)cells), xx=Mathf.Lerp(area.xMin,area.xMax,(i+1)/(float)cells);
                    float z=Mathf.Lerp(area.yMin,area.yMax,j/(float)depth), zz=Mathf.Lerp(area.yMin,area.yMax,(j+1)/(float)depth);
                    RuinSlope(Sample(x,z),Sample(xx,z),Sample(xx,zz),Sample(x,zz));
                }
                for(int j=0;j<4;j++){
                    float x=area.center.x+F(-5.4f,5.4f),z=area.yMin+6.6f+8.8f*j+F(-1.3f,1.3f);
                    var p=Sample(x,z);
                    if(Mathf.Abs(x-(36f-6.0f*Mathf.Sin(z*.12f+.4f)))<3.7f)continue;
                    RuinBankTree(x,p.y-.65f,z,F(1.13f,1.77f),(j+part)%3);
                    RuinGroundGrowth(x-1.42f,p.y-.43f,z+.73f,1.13f,false,(j+part+1)%3);
                }
            }

            internal void RuinSlope(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                Color Point(Vector3 p){
                    float f=Mathf.PerlinNoise(p.x*.231f+11,p.z*.223f+7);
                    float g=Mathf.PerlinNoise(p.x*.086f+3,p.z*.077f+2);
                    var soil=Color.Lerp(_stone,_lichen,.19f+f*.79f);
                    soil=Color.Lerp(soil,new Color(.42f,.48f,.19f,0).linear,Mathf.Max(0,g-.42f)*.85f);
                    soil.a=.19f;
                    float band=1-Mathf.SmoothStep(0f,1f,(FlowDistance(p.x,p.z)-.48f)/1.9f);
                    var wet=Color.Lerp(new Color(.10f,.32f,.22f,0).linear,new Color(.23f,.58f,.44f,0).linear,f);
                    wet.a=.62f;
                    return Color.Lerp(soil,wet,band);
                }
                void Face(Vector3 u,Vector3 v,Vector3 w){
                    var n=Vector3.Cross(v-u,w-u).normalized;
                    if(n.sqrMagnitude<.1f)return;
                    foreach(var p in new[]{u,v,w}){
                        Vertices.Add(p);_normals.Add(n);_colors.Add(Point(p));
                        _uv.Add(new Vector2(p.x*.34f+p.z*.12f,p.z*.42f+p.y*.19f));
                    }
                }
                Face(a,d,c);Face(a,c,b);
            }

            internal void RuinThicket(float x,float z,float y,float r)=>Greenery(x,z,y,r);

            internal void RuinCanopy(float x,float y,float z,float r)
            {
                float height=r*F(2.05f,2.95f);
                var wood=new Color(.27f,.20f,.105f,0).linear;
                Beam(P(x,y-.11f,z),P(x-r*.09f,y+height*.81f,z+r*.08f),r*.111f,r*.026f,wood,5);
                for(int j=0;j<3;j++){
                    float a=F(0,Mathf.PI*2);float s=F(.27f,.47f)*r;
                    float px=x+Mathf.Cos(a)*s,pz=z+Mathf.Sin(a)*s;
                    float cy=y+height*F(.55f,.81f);
                    var sage=Color.Lerp(_lichen,new Color(.42f,.52f,.16f,0).linear,F(.12f,.58f));
                    Beam(P(x,y+height*.42f,z),P(px,cy+r*.23f,pz),r*.054f,r*.017f,wood,4);
                    Stratum(px,pz,r*F(.40f,.63f),r*F(.39f,.55f),cy-r*.19f,r*F(.58f,.90f),6,sage,.12f);
                }
            }

            static Vector3[] limestone;
            static Vector3[] Limestone()
            {
                if(limestone!=null)return limestone;
                var shape=Resources.Load<GameObject>("DungeonRedesign/Models/cave_limestone_distance");
                var f=shape!=null?shape.GetComponentInChildren<MeshFilter>(true):null;
                var m=f!=null?f.sharedMesh:null;
                if(m==null||!m.isReadable)return limestone=Array.Empty<Vector3>();
                var v=m.vertices;var t=m.triangles;var b=m.bounds;
                var sums=new Dictionary<Vector3Int,(Vector3 p,int n)>();
                var keys=new Vector3Int[v.Length];
                for(int i=0;i<v.Length;i++){
                    var q=v[i]-new Vector3(b.center.x,b.min.y,b.center.z);
                    q=new Vector3(q.x/Mathf.Max(.01f,b.size.x),q.y/Mathf.Max(.01f,b.size.y),q.z/Mathf.Max(.01f,b.size.z));
                    var k=new Vector3Int(Mathf.RoundToInt(q.x*13),Mathf.RoundToInt(q.y*13),Mathf.RoundToInt(q.z*13));
                    keys[i]=k;sums.TryGetValue(k,out var a);sums[k]=(a.p+q,a.n+1);
                }
                var seen=new HashSet<(Vector3Int,Vector3Int,Vector3Int)>();
                var result=new List<Vector3>(1700);
                for(int i=0;i+2<t.Length;i+=3){
                    var a=keys[t[i]]; var c=keys[t[i+1]];var d=keys[t[i+2]];
                    if(a==c||a==d||c==d||!seen.Add((a,c,d)))continue;
                    var x=sums[a];var y=sums[c];var z=sums[d];
                    result.Add(x.p/x.n);result.Add(y.p/y.n);result.Add(z.p/z.n);
                }
                return limestone=result.ToArray();
            }

            bool ScanCliff(Vector3 at,Vector3 size,float yaw,Color tone)
            {
                var stone=Limestone();
                if(stone.Length<3||stone.Length>3700)return false;
                var r=Quaternion.Euler(0,yaw,0);
                Vector3 Point(Vector3 a)=>at+r*Vector3.Scale(a,size);
                for(int i=0;i+2<stone.Length;i+=3){
                    var a=stone[i];var b=stone[i+1];var c=stone[i+2];
                    float moss=Mathf.PerlinNoise(a.x*6.37f+4f,a.z*6.25f+a.y*2.7f+1)*.52f;
                    var mineral=Shade(Color.Lerp(tone,_lichen,moss),.90f,1.10f);mineral.a=.19f;T(Point(a),Point(b),Point(c),mineral);
                }
                return true;
            }

            void HangingIvy(float x,float y,float z,float extent)
            {
                float a=F(0,6.27f);
                Vector3 p=P(x,y,z);
                for(int i=1;i<=5;i++){
                    float t=i/5f;
                    Vector3 q=P(x+Mathf.Sin(t*4.8f+a)*.16f*extent,y-extent*t,z-Mathf.Sin(t*1.9f)*.11f);
                    Beam(p,q,.024f,.018f,_lichen,3);
                    float side=i%2==0?1:-1;float leaf=extent*F(.071f,.14f)*side;
                    T(q+P(-leaf*.19f,.065f,0),q+P(leaf,-.066f,-.044f),q+P(.0f,-.17f,-.039f),Shade(_lichen,.96f,1.40f));
                    p=q;
                }
            }


            // Strands of different lengths and thickness, with a foam shelf at
            // the foot rather than a single solid, angular white sheet.
            void RuinCascade(float x,float z,float bottom,float top,float width,float yaw=0f)
            {
                if(top-bottom<.24f)return;
                float a=yaw*Mathf.Deg2Rad;
                var sideAxis=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var outward=new Vector3(-sideAxis.z,0,sideAxis.x);
                var origin=P(x,top,z);
                // A dim continuous wet sheet behind the brighter irregular
                // filaments keeps the waterfall from reading as separate rods.
                Vector3 Back(float f,float s)=>origin+Vector3.up*(-(top-bottom)*f)+
                    sideAxis*(s*width*(.42f+.18f*f)+Mathf.Sin(f*5.7f)*width*.057f)+
                    outward*(width*(.07f+.21f*f*f));
                var sheet=new Color(.14f,.34f,.34f,.919f).linear;
                for(int j=0;j<9;j++){
                    float l=j/9f,m=(j+1)/9f;
                    Q(Back(l,-1),Back(l,1),Back(m,1),Back(m,-1),sheet);
                }
                for(int i=0;i<7;i++){
                    float row=i/6f;
                    float p=width*(row-.5f)*.88f;
                    float radius=width*F(.038f,.085f);
                    float phase=F(0f,6.28f), advance=width*F(.17f,.26f);
                    float endY=bottom+(i==0||i==6?F(.12f,.41f):F(-.06f,.06f));
                    Vector3 Wire(float t,float sign){
                        float s=p*(1+.19f*t)+sign*radius*(.68f+.67f*t)+Mathf.Sin(phase+t*5f)*radius*.40f;
                        float forward=.025f*i*width+advance*t*t;
                        return origin+sideAxis*s+outward*forward+Vector3.up*(Mathf.Lerp(top,endY,t)-top);
                    }
                    var tint=Color.Lerp(new Color(.10f,.37f,.37f,0).linear,new Color(.51f,.69f,.67f,0).linear,F(.42f,.92f));
                    tint.a=F(.935f,.983f);
                    for(int j=0;j<7;j++){
                        float f=j/7f,g=(j+1)/7f;
                        Q(Wire(f,-1),Wire(f,1),Wire(g,1),Wire(g,-1),tint);
                    }
                }
                for(int i=0;i<8;i++){
                    float t=(i+.5f)*6.283185f/8f;
                    var middle=P(x,bottom+.035f,z)+outward*width*.35f;
                    var v=middle+sideAxis*(Mathf.Cos(t)*width*.59f)+outward*(Mathf.Sin(t)*width*.28f);
                    var stop=middle+sideAxis*(Mathf.Cos(t+.61f)*width*.53f)+outward*(Mathf.Sin(t+.61f)*width*.25f);
                    var froth=new Color(.69f,.85f,.81f,.907f).linear;
                    T(middle,v,stop,froth);
                }
            }

            void RuinArcadeFacingEast(float x,float y,float z,float width,float height,int spans)
            {
                float bay=width/spans;
                for(int i=0;i<=spans;i++){
                    float zz=z-width*.5f+i*bay;
                    Block(x,y,zz,bay*.14f,height*.73f,bay*.13f,_stone);
                    Block(x,y+height*.69f,zz,bay*.18f,.31f,bay*.17f,_stone);
                }
                for(int i=0;i<spans;i++)for(int k=0;k<9;k++){
                    if(i==spans-1&&k>=6)continue;
                    float a=k*Mathf.PI/9+.008f,b=(k+1)*Mathf.PI/9-.008f;
                    Vector3 V(float angle,float r,float u)=>P(x+u,y+height*.70f+Mathf.Sin(angle)*height*r,z-width*.5f+(i+.5f)*bay+Mathf.Cos(angle)*bay*r);
                    var a0=V(a,.34f,bay*.14f);var a1=V(b,.34f,bay*.14f);
                    var b0=V(a,.50f,bay*.14f);var b1=V(b,.50f,bay*.14f);
                    var v=Vector3.left*bay*.28f;
                    var m=Shade(_stone,.84f,1.08f);
                    Q(a0,b0,b1,a1,m);Q(a1+v,b1+v,b0+v,a0+v,m);Q(a1,a0,a0+v,a1+v,m);Q(b0,b1,b1+v,b0+v,m);
                }
            }

            void RuinTerraceSeat(float x,float z,float width,float depth,float bottom,float top)
            {
                const int n=9;
                var baseRing=new Vector3[n];var ledge=new Vector3[n];var rock=new Vector3[n];
                float phase=F(0,.4f);
                for(int j=0;j<n;j++){
                    float a=phase+j*2*Mathf.PI/n;
                    float x0=Mathf.Cos(a)*width,z0=Mathf.Sin(a)*depth;
                    baseRing[j]=P(x+x0*F(.63f,.90f),bottom,z+z0*F(.65f,.92f));
                    rock[j]=P(x+x0*F(.72f,1.10f),Mathf.Lerp(bottom,top,F(.30f,.65f)),z+z0*F(.78f,1.06f));
                    ledge[j]=P(x+x0*F(.78f,.98f),top,z+z0*F(.80f,1.04f));
                }
                for(int i=0;i<n;i++){
                    int j=(i+1)%n;
                    var foot=Shade(_dark,.84f,1.17f); foot.a=.19f;
                    var shoulder=Shade(_stone,.70f,1.04f); shoulder.a=.19f;
                    var cap=Shade(_lichen,.91f,1.32f); cap.a=.19f;
                    Q(baseRing[i],rock[i],rock[j],baseRing[j],foot);
                    Q(rock[i],ledge[i],ledge[j],rock[j],shoulder);
                    T(P(x,top,z),ledge[j],ledge[i],cap);
                }
            }

            bool RuinAuthored(string id,Vector3 root,Vector3 ext,float angle,Color tint,int cap)
            {
                var asset=Resources.Load<GameObject>("DungeonRedesign/ReferenceGrotto/"+id);
                if(asset==null)return false;
                var filters=asset.GetComponentsInChildren<MeshFilter>(true);
                var transform=asset.transform.worldToLocalMatrix;
                var data=new List<Vector3>(cap*3); var bounds=new Bounds();bool ready=false;
                foreach(var f in filters){
                    var m=f.sharedMesh;
                    if(m==null||!m.isReadable)continue;
                    var mtx=transform*f.transform.localToWorldMatrix;
                    var vs=m.vertices;
                    for(int i=0;i<vs.Length;i++)vs[i]=mtx.MultiplyPoint3x4(vs[i]);
                    var ids=m.triangles;
                    if(ids.Length+data.Count>cap*3)return false;
                    foreach(var idx in ids){
                        var q=vs[idx]; data.Add(q);
                        if(!ready){bounds=new Bounds(q,Vector3.zero);ready=true;}else bounds.Encapsulate(q);
                    }
                }
                if(!ready||data.Count<3)return false;
                var p=new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                var ratio=new Vector3(ext.x/Mathf.Max(.01f,bounds.size.x),ext.y/Mathf.Max(.01f,bounds.size.y),ext.z/Mathf.Max(.01f,bounds.size.z));
                var r=Quaternion.Euler(0,angle,0);
                Vector3 V(Vector3 q)=>root+r*Vector3.Scale(q-p,ratio);
                for(int i=0;i+2<data.Count;i+=3)T(V(data[i]),V(data[i+1]),V(data[i+2]),Shade(tint,.88f,1.14f));
                return true;
            }

            internal void RuinBankTree(float x,float y,float z,float r,int type)
            {
                var oak=new Color(.27f,.207f,.135f,0).linear;
                var olives=new[]{new Color(.40f,.48f,.19f,0).linear,
                    new Color(.52f,.52f,.23f,0).linear,new Color(.29f,.42f,.18f,0).linear};
                float h=r*F(2.34f,3.35f);
                var tip=P(x+r*.16f,y+h*.90f,z-r*.14f);
                Beam(P(x,y-.09f,z),tip,r*.076f,r*.024f,oak,4);
                for(int j=0;j<3;j++){
                    float a=j*2.399963f+type*.78f;
                    float u=x+r*.48f*Mathf.Cos(a),v=z+r*.48f*Mathf.Sin(a);
                    float b=y+h*(.68f+j*.094f);
                    var foliage=Shade(olives[type],.83f,1.22f);
                    foliage.a=.44f;
                    var attach=P(x+r*.075f,y+h*(.43f+j*.094f),z-r*.095f);
                    Beam(attach,P(u,b,v),r*.035f,.008f,oak,4);
                    RuinLeafCrown(u,b,v,r*F(.46f,.61f),foliage);
                }
            }





            internal bool RuinGardenPlant(string id,float x,float y,float z,float size,bool shrub)
            {
                var asset=Resources.Load<GameObject>("DungeonRedesign/ReferenceGrotto/"+id);
                var filter=asset!=null?asset.GetComponentInChildren<MeshFilter>(true):null;
                var mesh=filter!=null?filter.sharedMesh:null;
                if(mesh==null||!mesh.isReadable||mesh.vertexCount>900)return false;
                var vertices=mesh.vertices;
                var b=mesh.bounds;
                var rotation=Quaternion.Euler(0,F(0,359),0);
                var cv=mesh.colors;
                float height=size*(shrub?1.06f:F(3.05f,3.98f)),extent=size*(shrub?.92f:1.75f);
                Vector3 Norm(Vector3 a)=>new((a.x-b.center.x)/Mathf.Max(.01f,b.size.x),
                    (a.y-b.min.y)/Mathf.Max(.01f,b.size.y),(a.z-b.center.z)/Mathf.Max(.01f,b.size.z));
                Vector3 Pos(Vector3 a)=>P(x,y,z)+rotation*new Vector3(a.x*extent,a.y*height,a.z*extent);
                for(int s=0;s<mesh.subMeshCount;s++){
                    var t=mesh.GetTriangles(s);
                    for(int i=0;i+2<t.Length;i+=3){
                        int ia=t[i],ib=t[i+1],ic=t[i+2];
                        var a=Norm(vertices[ia]);var c=Norm(vertices[ib]);var d=Norm(vertices[ic]);
                        float h=(a.y+c.y+d.y)/3f;
                        bool bark=!shrub && (h<.40f || (s==0&&h<.67f));
                        var tint=bark ? new Color(.30f,.22f,.13f,.01f).linear:
                            Color.Lerp(new Color(.29f,.39f,.17f,0).linear,new Color(.50f,.53f,.21f,0).linear,Mathf.Clamp01(h*.77f+F(-.2f,.25f)));
                        if(!bark)tint.a=.44f;
                        if(cv.Length==vertices.Length)
                            tint=Shade(tint,Mathf.Lerp(.70f,.97f,(cv[ia].r+cv[ib].r+cv[ic].r)/3f),1.10f);
                        T(Pos(a),Pos(c),Pos(d),tint);
                    }
                }
                return true;
            }

            void RuinLeafCrown(float x,float y,float z,float r,Color foliage)
            {
                const int n=9;
                float phase=F(0,6.28f);
                var edge=new Vector3[n];var crest=new Vector3[n];
                for(int k=0;k<n;k++){
                    float a=phase+k*6.283185f/n,c=Mathf.Cos(a),s=Mathf.Sin(a);
                    float radius=F(.89f,1.14f)*r;
                    edge[k]=P(x+c*radius,y+r*F(-.16f,.16f),z+s*radius);
                    crest[k]=P(x+c*radius*.58f,y+r*F(.49f,.81f),z+s*radius*.58f);
                }
                var sun=P(x-r*.1f,y+r*.73f,z+r*.08f);
                var shade=P(x+r*.16f,y-r*.41f,z);
                for(int k=0;k<n;k++){
                    int j=(k+1)%n;
                    Q(edge[k],crest[k],crest[j],edge[j],Shade(foliage,.73f,1.17f));
                    T(crest[k],sun,crest[j],Shade(foliage,1.05f,1.33f));
                    T(edge[k],edge[j],shade,Shade(foliage,.49f,.68f));
                    // Leaf sprays are opaque shaped geometry, not transparent
                    // squares. Vary direction/size to soften the hard silhouette.
                    var e=Vector3.Lerp(edge[k],edge[j],.46f);
                    var drift=(e-P(x,y,z)).normalized;
                    var tangent=new Vector3(-drift.z,0,drift.x).normalized;
                    for(int l=0;l<3;l++){
                        float turn=F(-.55f,.55f);
                        var look=(drift+tangent*turn+Vector3.up*F(-.37f,.50f)).normalized;
                        var baseP=e-drift*r*F(.16f,.31f)+Vector3.up*r*F(-.11f,.19f);
                        var mid=baseP+look*r*F(.25f,.37f);
                        var tipP=mid+look*r*F(.23f,.32f)+Vector3.up*r*.07f;
                        var flap=tangent*r*F(.085f,.19f);
                        var pigment=Shade(foliage,l==0?.79f:.98f,l==2?1.56f:1.28f);
                        T(baseP,mid-flap,tipP,pigment);
                        T(baseP,tipP,mid+flap,Shade(pigment,.78f,.98f));
                    }
                }
            }

            internal void RuinAirStrip(Vector3 start,Vector3 end,float topWidth,float bottomWidth,float angle,Color tint)
            {
                var a=(end-start).normalized;
                var side=Vector3.Cross(a,Vector3.forward).normalized;
                if(side.sqrMagnitude<.01f)side=Vector3.right;
                var ort=Vector3.Cross(a,side);
                var right=side*Mathf.Cos(angle)+ort*Mathf.Sin(angle);
                var s=start-right*topWidth;var t=start+right*topWidth;
                var q=end+right*bottomWidth;var p=end-right*bottomWidth;
                void V(Vector3 v,float u,float y){Vertices.Add(Clip(v));_normals.Add(a);_colors.Add(tint);_uv.Add(new Vector2(u,y));}
                V(s,0,0);V(t,1,0);V(q,1,1);
                V(s,0,0);V(q,1,1);V(p,0,1);
            }

            internal void RuinRapidBank(Rect site,float y,int index)
            {
                float x=site.center.x,z=site.center.y;
                Color stone=Color.Lerp(_stone,new Color(.37f,.42f,.32f,0).linear,.58f);stone.a=.19f;
                Stratum(x,z,.83f,.77f,y-.51f,F(.99f,1.66f),9,stone,F(-.16f,.16f));
                Stratum(x+.54f,z-.36f,.42f,.43f,y-.46f,F(.66f,.94f),7,Shade(stone));
                if(index%2==0){
                    var reed=new Color(.42f,.51f,.18f,.44f).linear;
                    RuinLeafCrown(x-.43f,y+.43f,z+.26f,.39f,reed);
                    for(int i=0;i<6;i++){
                        float a=i*2.4f, h=F(.20f,.75f);
                        var p=P(x+Mathf.Cos(a)*.64f,y+.077f,z+Mathf.Sin(a)*.63f);
                        var q=p+P(F(-.17f,.17f),h,F(-.21f,.21f));
                        var s=P(F(.038f,.094f),.10f,F(.008f,.075f));
                        T(p,q,q+s+Vector3.up*.13f,Shade(reed));
                    }
                }
            }

            internal void RuinConnectedFooting(float x,float z,float rx,float rz,float low,float top,int count)
            {
                var outline=new Vector3[4,count];
                var rock=Color.Lerp(_stone,new Color(.33f,.40f,.38f,0).linear,.49f);rock.a=.19f;
                float phase=F(0,6.27f);
                float mid=low+(top-low)*.59f;
                for(int k=0;k<count;k++){
                    float a=phase+k*Mathf.PI*2/count;
                    float cy=Mathf.Cos(a),sz=Mathf.Sin(a);
                    float grain=F(.68f,1.0f);
                    outline[0,k]=P(x+rx*cy*.86f*grain,low,z+rz*sz*.88f*grain);
                    outline[1,k]=P(x+rx*cy*grain,mid+F(-.9f,.63f),z+rz*sz*grain);
                    outline[2,k]=P(x+rx*cy*.69f*grain,top-.62f-F(.04f,1.23f),z+rz*sz*.73f*grain);
                    outline[3,k]=P(x+rx*cy*.61f*grain,top,z+rz*sz*.64f*grain);
                }
                for(int i=0;i<count;i++){
                    int j=(i+1)%count;
                    for(int k=0;k<3;k++){
                        var c=Shade(rock,.81f,1.10f);
                        Q(outline[k,i],outline[k+1,i],outline[k+1,j],outline[k,j],c);
                    }
                    T(P(x,top,z),outline[3,j],outline[3,i],rock);
                }
            }

            internal void RuinRotateVista(Vector3 offset,float angle)
            {
                var rotate=Quaternion.Euler(0,angle,0);
                for(int i=0;i<Vertices.Count;i++){
                    Vertices[i]=rotate*Vertices[i]+offset;
                    _normals[i]=rotate*_normals[i];
                }
            }

            internal void RuinGardenCeiling(Rect site,Func<float,float,float> shellWest,Func<float,float,float> bed,Batch shoulders)
            {
                const int r=13;
                var baseA=new Vector3[r+1];var baseB=new Vector3[r+1];var farA=new Vector3[r+1];
                for(int i=0;i<=r;i++){
                    float t=i/(float)r,z=Mathf.Lerp(site.yMin+1.5f,site.yMax-1.5f,t);
                    float uneven=Mathf.PerlinNoise(t*4.8f+1.6f,7.8f);
                    baseA[i]=P(site.xMax-5.0f-uneven*4.2f,32.4f+5.1f*uneven+Mathf.Sin(t*13f)*2.65f,z);
                    baseB[i]=P(site.xMax-22f-uneven*3.1f,43.2f+8.7f*uneven,z);
                    farA[i]=P(site.xMin+3f,58.4f+11f*uneven,z);
                }
                // Rebuild the sides as rooted cave shoulders. The anchor in each
                // shoulder lies in the existing roof volume, with the lower ring
                // sunk into the actual basin. Unlike a distant hidden join alone,
                // both continuous contours can be seen from P7 and the temple.
                for(int end=0;end<2;end++){
                    int e=end==0?1:r-1;
                    float side=end==0?-1f:1f;
                    Vector3 roof=Vector3.Lerp(baseA[e],baseB[e],.21f)+Vector3.up*3.1f;
                    var shoulder=new Vector3[5,11];
                    for(int h=0;h<5;h++){
                        float dy=h switch {0=>0f,1=>7.5f,2=>17.4f,3=>29.1f,_=>roof.y};
                        float centerX=roof.x+(h switch {0=>-18.0f,1=>-16.0f,2=>-12.4f,3=>-6.7f,_=>0});
                        float centerZ=roof.z+side*(h switch {0=>6.3f,1=>4.8f,2=>3.6f,3=>2.1f,_=>0});
                        float wx=h switch {0=>15.1f,1=>13.3f,2=>11.0f,3=>9.3f,_=>6.35f};
                        float wz=h switch {0=>13.8f,1=>12.5f,2=>10.7f,3=>7.8f,_=>6.05f};
                        for(int i=0;i<11;i++){
                            float a=i*2*Mathf.PI/11+.22f*end;
                            float variation=1f+.12f*Mathf.Sin(3.1f*a+end)+.085f*Mathf.Cos(5.2f*a+.31f*h);
                            float x=Mathf.Min(site.xMax-1.6f,centerX+wx*Mathf.Cos(a)*variation);
                            float z=centerZ+wz*Mathf.Sin(a)*variation;
                            float y=h==0?Mathf.Min(-6f,bed(x,z))-.62f:dy+Mathf.Sin(a*3.2f+.58f*h+end)*1.6f;
                            shoulder[h,i]=P(x,y,z);
                        }
                    }
                    for(int h=0;h<4;h++)for(int i=0;i<11;i++){
                        int j=(i+1)%11;
                        shoulders.RuinDistantRock(shoulder[h,i],shoulder[h+1,i],shoulder[h+1,j],shoulder[h,j],h);
                    }
                    for(int i=1;i<10;i++)
                        shoulders.RuinDistantRock(shoulder[4,0],shoulder[4,i],shoulder[4,i+1],shoulder[4,i+1],3);
                }
                // Two lopsided haunches root the formerly free end faces into
                // the continuous west wall. Top geometry and hanging features
                // are unchanged; leave the central aqueduct/window open.
                for(int end=0;end<2;end++){
                    int e=end==0?1:r-1;
                    float sign=end==0?-1f:1f;
                    Vector3 nose=baseA[e]+new Vector3(-1,1.05f,0);
                    var profile=new Vector3[5,4];
                    for(int h=0;h<5;h++){
                        float t=h*.25f;
                        float z=nose.z+sign*3.9f*t;
                        float y=nose.y+Mathf.Sin(t*Mathf.PI)*3.25f+4.1f*t;
                        float down=1.5f+19f*t+3.8f*Mathf.Sin(Mathf.PI*t);
                        float spread=1.65f+6.6f*t;
                        var y0=y-down;
                        float x0=ShellAt(y0,z-sign*spread*.81f);
                        float x1=ShellAt(y0+1.75f,z+sign*spread*.72f);
                        float x2=ShellAt(y,z+sign*spread*.83f);
                        float x3=ShellAt(y+.65f,z-sign*spread*.86f);
                        profile[h,0]=P(Mathf.Lerp(nose.x-1.6f,x0,t),y0,z-sign*spread*.81f);
                        profile[h,1]=P(Mathf.Lerp(nose.x-2.4f,x1,t),y0+1.75f,z+sign*spread*.72f);
                        profile[h,2]=P(Mathf.Lerp(nose.x-3.1f,x2,t),y,z+sign*spread*.83f);
                        profile[h,3]=P(Mathf.Lerp(nose.x-.4f,x3,t),y+.65f,z-sign*spread*.86f);
                    }
                    float ShellAt(float y,float z){
                        float x=shellWest(y,z);
                        return float.IsNegativeInfinity(x)?site.xMin-13f:x-2.25f;
                    }
                    for(int h=0;h<4;h++)for(int i=0;i<4;i++){
                        int j=(i+1)%4;
                        RuinDistantRock(profile[h,i],profile[h,j],profile[h+1,j],profile[h+1,i],2);
                    }
                    RuinDistantRock(profile[0,0],profile[0,3],profile[0,2],profile[0,1],1);
                    RuinDistantRock(profile[4,0],profile[4,1],profile[4,2],profile[4,3],3);
                }
                for(int i=0;i<r;i++){
                    var ridgeA=baseA[i]+new Vector3(-2.2f,20.5f,0);
                    var ridgeB=baseA[i+1]+new Vector3(-2.2f,20.5f,0);
                    var middleA=Vector3.Lerp(baseA[i],ridgeA,.47f)+Vector3.left*Mathf.Sin(i*2.7f)*2.1f;
                    var middleB=Vector3.Lerp(baseA[i+1],ridgeB,.47f)+Vector3.left*Mathf.Sin((i+1)*2.7f)*2.1f;
                    RuinDistantRock(baseA[i],baseA[i+1],middleB,middleA,2);
                    RuinDistantRock(middleA,middleB,ridgeB,ridgeA,3);
                    RuinDistantRock(ridgeA,ridgeB,farA[i+1],farA[i],3);
                    RuinDistantRock(baseA[i],baseB[i],baseB[i+1],baseA[i+1],1);
                    RuinDistantRock(baseB[i],farA[i],farA[i+1],baseB[i+1],2);
                    if(i==0)RuinDistantRock(baseA[i],ridgeA,farA[i],baseB[i],2);
                    if(i==r-1)RuinDistantRock(baseA[i+1],baseB[i+1],farA[i+1],ridgeB,2);
                    for(int j=0;j<4;j++){
                        float at=F(.08f,.94f),inset=F(.04f,.22f);
                        var edge=Vector3.Lerp(baseA[i],baseA[i+1],at);
                        var upperEdge=Vector3.Lerp(baseB[i],baseB[i+1],at);
                        // Bury each stalactite root in the actual sloping underside.
                        var root=Vector3.Lerp(edge,upperEdge,inset)+Vector3.up*.71f;
                        float h=F(1.6f,6.6f),scale=F(.21f,1.04f);
                        var end=root+new Vector3(F(-.33f,.34f),-h,F(-.34f,.47f));
                        var rock=new Color(.20f,.30f,.31f,.19f).linear;
                        for(int k=0;k<6;k++){
                            float a=k*Mathf.PI/3,b=(k+1)*Mathf.PI/3;
                            T(root+P(Mathf.Cos(a)*scale,.16f,Mathf.Sin(a)*scale),
                              root+P(Mathf.Cos(b)*scale,.16f,Mathf.Sin(b)*scale),end,
                              Shade(Color.Lerp(rock,new Color(.58f,.44f,.24f,.19f).linear,k==2?.43f:.13f),.88f,1.20f));
                        }
                    }
                }
            }


            internal void RuinBasinFace(Vector3 a,Vector3 b,Vector3 c)
            {
                var n=Vector3.Cross(b-a,c-a).normalized;
                if(n.sqrMagnitude<.1f)return;
                if(n.y<0)n=-n;
                foreach(var q in new[]{a,b,c}){
                    float wet=1-Mathf.SmoothStep(0f,1f,FlowDistance(q.x,q.z)/7.8f);
                    float mineral=Mathf.PerlinNoise(q.x*.142f+3.7f,q.z*.141f+12.6f);
                    var dry=Color.Lerp(new Color(.29f,.30f,.245f,0).linear,new Color(.51f,.54f,.34f,0).linear,mineral);
                    var silt=Color.Lerp(new Color(.19f,.32f,.28f,0).linear,new Color(.34f,.46f,.34f,0).linear,mineral);
                    var tone=Color.Lerp(dry,silt,wet);
                    // Marker range for the lower geology only: continuous
                    // variation from mossy outcrop through gravel to water.
                    tone.a=Mathf.Lerp(.70f,.89f,wet*wet);
                    Vertices.Add(q);_normals.Add(n);_colors.Add(tone);
                    _uv.Add(new Vector2(q.x*.375f+q.y*.11f,q.z*.391f+q.y*.21f));
                }
            }

            internal void RuinDistantRock(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int shelf)
            {
                void Face(Vector3 u,Vector3 v,Vector3 w){
                    var n=Vector3.Cross(v-u,w-u).normalized;
                    if(n.sqrMagnitude<.1f)return;
                    foreach(var q in new[]{u,v,w}){
                        var glow=Mathf.PerlinNoise(q.x*.033f+6.6f,q.z*.041f+q.y*.031f);
                        var tone=Color.Lerp(new Color(.12f,.24f,.27f,0).linear,new Color(.37f,.46f,.40f,0).linear,glow*.91f);
                        tone.a=.19f;
                        Vertices.Add(q);_normals.Add(n);_colors.Add(tone);
                        float horiz=Mathf.Abs(n.x)>Mathf.Abs(n.z)?q.z:q.x;
                        _uv.Add(new Vector2(horiz*.176f+q.y*.017f,q.y*.193f));
                    }
                }
                Face(a,b,c);Face(a,c,d);
            }

            internal void RuinFarDistrict(Rect site,int variant)
            {
                float x=site.center.x,z=site.center.y,w=site.width*.5f,d=site.height*.5f;
                bool west=variant==0||variant==2;
                float high=variant==0?27f:variant==3?34f:variant==4?37f:29f;
                var bed=Color.Lerp(_stone,new Color(.25f,.37f,.37f,0).linear,.62f);
                float y=-14.4f, terrace=y+high*(variant==0?.52f:.69f);
                if(!ScanCliff(P(x+w*.16f,y,z-d*.06f),P(w*1.50f,high,d*1.33f),F(-9f,15f),bed)){
                    Stratum(x+w*.14f,z,w*.81f,d*.86f,y,high,11,bed,-.02f);
                }
                Stratum(x-w*.39f,z+d*.05f,w*.54f,d*.82f,y-2,high*.71f,9,bed,.08f);
                Stratum(x,z+d*.53f,w*.94f,d*.39f,y-1,high*.47f,8,Color.Lerp(bed,_lichen,.39f),.02f);
                Stratum(x-w*.20f,z+d*.33f,w*.67f,d*.39f,y-.7f,high*.65f,8,bed,.045f);
                if(west){
                    RuinTerraceSeat(x+w*.39f,z+d*.07f,w*.39f,d*.86f,y-2,terrace-3.04f);
                    RuinArcadeFacingEast(x+w*.39f,terrace-3.1f,z+d*.07f,d*1.39f,Mathf.Clamp(d*.43f,4.5f,9f),3);
                }
                else {
                    RuinTerraceSeat(x+w*.16f,z+d*.11f,w*.71f,d*.32f,y-2,terrace-1.55f);
                    Arcade(x+w*.16f,terrace-1.6f,z+d*.11f,w*1.08f,Mathf.Clamp(w*.56f,4.6f,10f),variant==3?3:2,variant!=3);
                }
                for(int k=0;k<4;k++){
                    float xx=x+w*(-.70f+.43f*k),zz=z+d*F(.04f,.59f);
                    float shelfY=terrace-F(.5f,4.0f);
                    RuinTerraceSeat(xx,zz,w*.246f,d*.237f,y-3,shelfY+.01f);
                    if(k==1||k==3)Ruin(xx,shelfY-.06f,zz,w*.11f,d*.11f,F(3.0f,6.6f),variant==4);
                    if(k!=3)RuinCanopy(xx+w*.06f,shelfY-.09f,zz+d*.081f,F(1.4f,2.7f));
                    HangingIvy(xx+w*.09f,shelfY+.3f,zz+d*.18f,F(1.0f,3.8f));
                }
                if(west||variant==4){
                    var top=terrace+.96f;
                    RuinCascade(x+w*.38f,z+d*.77f,y+4,top,w*F(.19f,.27f));
                    RuinCascade(x+w*.40f,z+d*.90f,y-.5f,y+4.1f,w*.15f);
                }
            }

            internal void RuinLandmark(Rect s,int type,Func<float,float,float> ground)
            {
                float x=s.center.x,z=s.center.y,w=s.width*.5f,d=s.height*.5f;
                float h=ground(x,z);
                // Terrain toe is immersed in the existing rocky bed, not suspended
                // over it. Only background tops rise above the terraced footing.
                float toe=Mathf.Min(h,Mathf.Min(Mathf.Min(ground(x-w*.7f,z-d*.7f),ground(x+w*.7f,z-d*.7f)),
                                               Mathf.Min(ground(x-w*.7f,z+d*.7f),ground(x+w*.7f,z+d*.7f))))-.6f;
                var dirt=Color.Lerp(_lichen,_stone,.48f);
                if(type==9){
                    // The approved garden lookout places the main drop on the
                    // left. Seat it on the real screened terrace; the lower pool
                    // remains behind the parapet and never reaches the route.
                    float crest=Mathf.Max(1.95f,h+4.8f);
                    float bottom=Mathf.Min(h+.22f,crest-3.85f);
                    float qx=x-w*.09f,qz=z+d*.52f;
                    RuinTerraceSeat(x-w*.12f,z-d*.17f,w*.91f,d*.68f,toe-2,crest-.11f);
                    if(!ScanCliff(P(x-w*.11f,toe-1.1f,z-d*.31f),P(w*1.59f,crest-toe+1.13f,d*1.05f),-12f,dirt))
                        Stratum(x-w*.12f,z-d*.27f,w*.74f,d*.68f,toe-1,crest-toe+1,8,dirt);
                    float shelf=Mathf.Lerp(bottom,crest,.38f);
                    RuinCascade(qx-w*.18f,qz-d*.15f,shelf-.12f,crest,w*.83f,-16f);
                    Basin(qx-w*.18f,qz+d*.04f,w*.41f,d*.24f,shelf+.018f);
                    Stratum(qx-w*.15f,qz-d*.04f,w*.46f,d*.37f,toe-1.6f,shelf-toe+1.57f,8,dirt,.11f);
                    RuinCascade(qx-w*.04f,qz+d*.23f,bottom-.18f,shelf+.04f,w*.70f,-31f);
                    RuinCascade(qx+w*.18f,qz+d*.44f,bottom-.67f,bottom+.19f,w*.38f,-27f);
                    Basin(qx+w*.07f,qz+d*.21f,w*.54f,d*.26f,bottom+.06f);
                    RuinLeafCrown(x-w*.55f,bottom+.12f,z+d*.33f,.54f,new Color(.42f,.48f,.17f,.44f).linear);
                    RuinLeafCrown(x+w*.52f,shelf-.31f,z+d*.45f,.68f,new Color(.32f,.46f,.19f,.44f).linear);
                    for(int i=0;i<4;i++){
                        float px=x+w*Mathf.Lerp(-.66f,.59f,i/3f);
                        HangingIvy(px,crest+.02f,z+d*.33f,F(.85f,1.94f));
                    }
                    RuinCanopy(x+w*.40f,crest-.28f,z-d*.21f,Mathf.Clamp(w*.25f,.62f,1.23f));
                    RuinCanopy(x-w*.40f,crest-.34f,z-d*.22f,Mathf.Clamp(w*.19f,.49f,.95f));
                    for(int i=0;i<5;i++){
                        float px=x+w*Mathf.Lerp(-.77f,.76f,i/4f);
                        float pz=z+d*F(-.48f,-.21f);
                        RuinThicket(px,pz,crest-.16f,F(.34f,.61f));
                    }
                }else if(type==8){
                    Stratum(x,z,w*.84f,d*.86f,toe-1.6f,Mathf.Max(3.2f,h-toe+1.6f),9,dirt);
                    float high=Mathf.Clamp(w*1.32f,2.1f,4.2f);
                    if(!RuinAuthored("wall_archedwindow_open",P(x,h-.16f,z+d*.14f),P(w*1.57f,high,d*.34f),12f,_stone,1500))
                        Arcade(x,h-.16f,z+d*.14f,w*1.57f,high,2,true);
                    HangingIvy(x-w*.27f,h+high*.74f,z+d*.02f,1.3f);
                    RuinCanopy(x+w*.38f,h+.1f,z-d*.27f,Mathf.Min(.92f,s.width*.15f));
                }else if(type==7){
                    if(!ScanCliff(P(x-w*.20f,toe-1.3f,z+d*.01f),P(w*1.33f,14.4f,d*1.13f),F(-16,17),Color.Lerp(_stone,_lichen,.39f)))
                        Stratum(x-w*.27f,z+d*.05f,w*.69f,d*.86f,toe-1.6f,12.7f,9,Color.Lerp(_stone,_lichen,.39f),.14f);
                    Stratum(x+w*.34f,z+d*.15f,w*.53f,d*.72f,toe-.9f,8.35f,8,dirt,.06f);
                    Stratum(x+w*.13f,z-d*.49f,w*.58f,d*.45f,toe-.8f,4.0f,7,_lichen,-.035f);
                } else if(type==1){
                    float crest=h+Mathf.Clamp(w*1.47f,3.8f,7.3f);
                    if(!ScanCliff(P(x-w*.32f,toe-1,z+d*.15f),P(w*1.22f,crest-toe+1,d*1.3f),1.5f,dirt))
                        Stratum(x-w*.36f,z+d*.20f,w*.67f,d*.77f,toe-1,crest-toe+1,8,dirt,.05f);
                    Stratum(x+w*.38f,z-d*.15f,w*.54f,d*.65f,toe-.7f,Mathf.Max(1.6f,h-toe+1.9f),7,dirt);
                    RuinCascade(x-w*.20f,z-d*.19f,h+.24f,crest-.13f,w*.49f);
                    float pool=h+.26f; float lower=ground(x+w*.18f,z-d*.65f)+.10f;
                    Basin(x+w*.06f,z-d*.54f,w*.35f,d*.32f,pool);
                    if(pool-lower>.28f)RuinCascade(x+w*.10f,z-d*.71f,lower,pool,w*.26f);
                } else if(type==3){
                    Stratum(x,z,w*.9f,d*.87f,toe-1,h-toe+1.6f,8,dirt);
                    for(int i=-1;i<=1;i++) {
                        float px=x+i*w*.58f;float pz=z+d*F(-.23f,.23f);
                        if(i==0&&RuinAuthored("wall_cracked",P(px,h-.04f,pz),P(w*.53f,Mathf.Clamp(w*.52f,1.9f,4.5f),d*.35f),F(-16,17),_stone,970))continue;
                        if(i==0 && PrefabSilhouette("house",P(px,h-.01f,pz),P(w*.59f,Mathf.Clamp(w*.54f,2.2f,4.7f),d*.58f),F(-16,17),_stone,_accent))continue;
                        Ruin(px,h-.05f,pz,w*.16f,d*.18f,Mathf.Clamp(w*.48f,1.5f,4f)*F(.75f,1.15f),false);
                    }
                } else if(type==4){
                    Stratum(x,z,w*.97f,d*.92f,toe-.8f,h-toe+1.15f,10,dirt);
                    float radius=Mathf.Min(w,d)*.65f;
                    Basin(x,z,radius*.98f,radius*.98f,h+.29f);
                    for(int i=0;i<11;i++){
                        if(i==4||i==5)continue;
                        float t=i*2*Mathf.PI/11;var p=P(x+Mathf.Cos(t)*radius,h+.04f,z+Mathf.Sin(t)*radius);
                        Beam(p,p+Vector3.up*F(.9f,2.8f),.19f,.15f,_stone,6);
                    }
                } else if(type==5){
                    Stratum(x,z,w*.91f,d*.94f,toe-1.4f,h-toe+1.6f,10,dirt);
                    float height=Mathf.Clamp(w*.66f,4.3f,10.3f);
                    Arcade(x-w*.03f,h,z,w*1.79f,height,3,true);
                    for(int i=0;i<5;i++){
                        float px=x+w*Mathf.Lerp(-.70f,.63f,i/4f);
                        HangingIvy(px,h+height*.82f,z-w*.083f,Mathf.Clamp(height*F(.16f,.31f),.56f,2.8f));
                    }
                    // Exposed blocks without an uninterrupted new traversal deck.
                    for(int i=0;i<4;i++){float q=x+w*F(.29f,.82f);Stratum(q,z+d*F(-.7f,.7f),.59f,.42f,h-.35f,F(.35f,1.15f),6,_stone);}
                }
                // Local foliage uses the approved palette and volume silhouettes,
                // all parts constrained by the exact blue patch bounds.
                int count=type==2?7:type==6?6:5;
                for(int i=0;i<count;i++){
                    float a=F(0,Mathf.PI*2);float r=F(.34f,.78f);
                    float xx=x+Mathf.Cos(a)*w*r,zz=z+Mathf.Sin(a)*d*r,yy=ground(xx,zz);
                    float leaf=Mathf.Clamp(Mathf.Min(w,d)*F(.18f,.33f),.32f,1.42f);
                    if(type!=6 && i<(type==2?2:1))
                    {
                        float high=leaf*F(2.5f,3.8f);
                        if(i==0&&type==2&&RuinAuthored("tree_detailed",P(xx,yy-.22f,zz),P(leaf*2.7f,high*1.24f,leaf*2.5f),F(-22,30),Color.Lerp(_lichen,_accent,.19f),660))continue;
                        if(PrefabSilhouette("tree",P(xx,yy-.30f,zz),P(leaf*2.35f,high,leaf*2.1f),F(0,360),_lichen,Color.Lerp(_lichen,_accent,.19f)))continue;
                    }
                    Greenery(xx,zz,yy-.03f,leaf);
                }
            }
        }
    }
    // Keep the original material on every surface except the explicitly
    // authored .914 vaulted backdrop role. The shared material is never edited.
    internal sealed class RuinVaultMatteLease : MonoBehaviour
    {
        readonly Dictionary<Material,Material> materials=new();
        readonly List<(MeshRenderer renderer,Material old,Material matte)> entries=new();
        internal void Bind(Transform world,Shader shader)
        {
            foreach(var r in world.GetComponentsInChildren<MeshRenderer>(false)){
                if(!r.name.StartsWith("Rock and masonry_",StringComparison.Ordinal)||
                   r.sharedMaterials.Length!=1||r.sharedMaterial==null||
                   r.sharedMaterial.shader.name!="Podz/Redesign Atmosphere"||
                   !r.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||!f.sharedMesh.isReadable)
                    continue;
                if(r.bounds.max.y-world.position.y<=11f)continue;
                bool backdrop=false;
                foreach(var c in f.sharedMesh.colors){
                    if(c.a>.912f&&c.a<.916f){backdrop=true;break;}
                }
                if(!backdrop)continue;
                var source=r.sharedMaterial;
                if(!materials.TryGetValue(source,out var clone)){
                    clone=new Material(source){shader=shader,name="Redesign Atmosphere / Ruins vault matte only"};
                    clone.CopyPropertiesFromMaterial(source);
                    clone.SetFloat("_RuinVaultMatte",1f);
                    clone.SetVector("_RuinCutGrid",Vector4.zero);
                    materials[source]=clone;
                }
                entries.Add((r,source,clone));
            }
            OnEnable();
        }
        void OnEnable(){foreach(var e in entries)if(e.renderer!=null&&e.renderer.sharedMaterial==e.old)e.renderer.sharedMaterial=e.matte;}
        void OnDisable(){foreach(var e in entries)if(e.renderer!=null&&e.renderer.sharedMaterial==e.matte)e.renderer.sharedMaterial=e.old;}
        void OnDestroy(){foreach(var m in materials.Values)if(m!=null)Destroy(m);}
    }

    // Renderer-only lease. The shared source material and original mesh data are untouched.
    internal sealed class RuinRavineCutLease : MonoBehaviour
    {
        readonly List<(MeshRenderer renderer,bool off)> tiles=new();
        internal bool Bind(Transform world)
        {
            var found=new List<MeshRenderer>(4);
            var expected=new HashSet<string>{"Ruins ravine - 00","Ruins ravine - 01","Ruins ravine - 10","Ruins ravine - 11"};
            foreach(var r in world.GetComponentsInChildren<MeshRenderer>(false)){
                if(!r.name.StartsWith("Ruins ravine - ",StringComparison.Ordinal))continue;
                if(!expected.Remove(r.name)||r.bounds.max.y-world.position.y>=-1.30f||
                    r.GetComponentInChildren<Collider>(true)!=null||r.sharedMaterial==null||
                    r.sharedMaterial.shader.name!="Podz/Redesign Atmosphere")return false;
                found.Add(r);
            }
            if(found.Count!=4)return false;
            foreach(var r in found)tiles.Add((r,r.forceRenderingOff));
            OnEnable();
            return true;
        }
        void OnEnable(){foreach(var t in tiles)if(t.renderer!=null)t.renderer.forceRenderingOff=true;}
        void OnDisable(){foreach(var t in tiles)if(t.renderer!=null)t.renderer.forceRenderingOff=t.off;}
    }
}

