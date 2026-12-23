using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // One static, spatially coherent 3D world, owned by the F1 visual view only.
    // No collision or global lighting settings. The editable source layout is baked to independent prefab assets.
    internal sealed partial class F1ExteriorWorld
    {
        const float LakeY=-18f; // One common exterior lake level; gameplay water unchanged.
        readonly Transform _root;
        readonly RedesignView _view;
        readonly Material _material;
        readonly Bounds[] RoomBounds, PassageBounds;
        readonly Dictionary<Vector3Int, Sector> _sectors = new();
        int _stage, _triangles, _protectedSkipped;
        sealed class Sector {
            internal readonly List<Vector3> V=new(),N=new();
            internal readonly List<Color> C=new();
        }

        internal static F1ExteriorWorld Install(Transform host, Vector3 center, Bounds[] rooms, RedesignView view, Material source)
        {
            if(rooms==null||rooms.Length!=8||host==null||view==null)return null;
            var shader=Resources.Load<Shader>("DungeonRedesign/F1ExteriorWorld");
            if(shader==null||!shader.isSupported)return null;
            var go=new GameObject("F1 Exterior - unified subterranean kingdom");
            go.transform.SetParent(host,false);go.transform.localPosition=center;
            var template=Resources.Load<Material>("DungeonRedesign/F1ExteriorKit/F1Landscape");
            var mat=template!=null?new Material(template):new Material(shader);mat.name="F1 exterior - stone, water and atmospheric perspective";
            if(source!=null&&source.HasProperty("_RockTex"))mat.SetTexture("_Stone",source.GetTexture("_RockTex"));
            var moss=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/rock_albedo");
            var weather=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/stone_weather");
            if(moss!=null)mat.SetTexture("_MossRock",moss);
            if(weather!=null)mat.SetTexture("_Weather",weather);
            var flow=Resources.Load<Texture2D>("DungeonRedesign/F1ExteriorKit/WaterFlow");if(flow!=null)mat.SetTexture("_FlowTex",flow);
            var normal=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/wall_normal");var arm=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/wall_arm");
            if(normal!=null)mat.SetTexture("_WetNormal",normal);if(arm!=null)mat.SetTexture("_WetARM",arm);
            mat.SetVector("_WorldCenter",go.transform.position);
            var art=new F1ExteriorWorld(go.transform,center,rooms,view,mat);
            int beforeMeshes=view.Meshes.Count,beforeMaterials=view.OwnedMaterials.Count,beforeTriangles=view.Triangles;
            try {
                bool fromCatalog=art.TryUseCatalog();
                if(!fromCatalog)art.BuildGeometry();
                art.BindSky();
                art.Commit();
                // Visible apertures and local reflected light are retained in the exterior shader.
                // No artificial white cones or extra transparent overdraw in the final world.
                view.OwnedMaterials.Add(mat);
                Debug.Log($"[F1 exterior] world sectors={art._sectors.Count} triangles={art._triangles} protected rejected={art._protectedSkipped}, shared origin={center}, gameplay meshes unchanged.");
                return art;
            } catch(Exception ex) {
                Debug.LogError("[F1 exterior] build failed; retaining previous scenery. "+ex);
                for(int i=view.Meshes.Count-1;i>=beforeMeshes;i--){UnityEngine.Object.Destroy(view.Meshes[i]);view.Meshes.RemoveAt(i);}
                for(int i=view.OwnedMaterials.Count-1;i>=beforeMaterials;i--){UnityEngine.Object.Destroy(view.OwnedMaterials[i]);view.OwnedMaterials.RemoveAt(i);}
                view.Triangles=beforeTriangles;UnityEngine.Object.Destroy(mat);UnityEngine.Object.Destroy(go);return null;
            }
        }
        F1ExteriorWorld(Transform root,Vector3 center,Bounds[] rooms,RedesignView view,Material mat)
        {
            _root=root;_view=view;_material=mat;RoomBounds=new Bounds[rooms.Length];
            for(int i=0;i<rooms.Length;i++){var r=rooms[i];r.center-=center;r.size=new Vector3(r.size.x,.2f,r.size.z);RoomBounds[i]=r;}
            int[,] edges={{0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{6,7}};
            PassageBounds=new Bounds[7];
            for(int i=0;i<7;i++){
                var a=RoomBounds[edges[i,0]];var b=RoomBounds[edges[i,1]];var f=(b.center-a.center).normalized;
                bool x=Mathf.Abs(f.x)>.5f;var p=a.center+f*(x?a.extents.x:a.extents.z);var q=b.center-f*(x?b.extents.x:b.extents.z);
                float len=Vector3.Distance(p,q)+.16f;PassageBounds[i]=new Bounds((p+q)*.5f,x?new Vector3(len,.2f,2.86f):new Vector3(2.86f,.2f,len));
            }
        }
        bool Protected(Vector3 p,float margin)
        {
            foreach(var b in RoomBounds)if(Mathf.Abs(p.x-b.center.x)<=b.extents.x+margin&&Mathf.Abs(p.z-b.center.z)<=b.extents.z+margin)return true;
            foreach(var b in PassageBounds)if(Mathf.Abs(p.x-b.center.x)<=b.extents.x+margin&&Mathf.Abs(p.z-b.center.z)<=b.extents.z+margin)return true;
            return false;
        }
        bool IntersectsProtected(Vector3 lo,Vector3 hi,float margin)
        {
            foreach(var b in RoomBounds)if(hi.x>=b.min.x-margin&&lo.x<=b.max.x+margin&&hi.z>=b.min.z-margin&&lo.z<=b.max.z+margin)return true;
            foreach(var b in PassageBounds)if(hi.x>=b.min.x-margin&&lo.x<=b.max.x+margin&&hi.z>=b.min.z-margin&&lo.z<=b.max.z+margin)return true;
            return false;
        }
        float SurfaceY(float x,float z)
        {
            float r=Mathf.Sqrt(x*x+z*z);
            float rim=Mathf.SmoothStep(0,1,Mathf.InverseLerp(155,270,r));
            return -60f+3.4f*Mathf.Sin(x*.063f+z*.035f)+2.4f*Mathf.Cos(z*.082f-x*.024f)+rim*65f;
        }
        Color Tint(Color c,float factor)=>new Color(c.r*factor,c.g*factor,c.b*factor,c.a);
        void Tri(Vector3 a,Vector3 b,Vector3 c,Color color,Vector3 normalHint=default)
        {
            Vector3 n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<.0000001f)return;
            Vector3 lo=Vector3.Min(a,Vector3.Min(b,c)),hi=Vector3.Max(a,Vector3.Max(b,c));
            // Absolute safety for the existing rooms/corridors: even a large exterior triangle cannot
            // intersect the playable vertical prism. Foundations below and true roofs overhead are allowed.
            if(hi.y>-.12f&&lo.y<7.5f&&IntersectsProtected(lo,hi,1.05f)){_protectedSkipped++;return;}
            n.Normalize();if(normalHint.sqrMagnitude>.0001f&&Vector3.Dot(n,normalHint)<0){(b,c)=(c,b);n=-n;}
            EmitTriangle(a,b,c,n,n,n,color,color,color);
        }

        void SmoothTri(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc,Color color) => SmoothTri(a,b,c,na,nb,nc,color,color,color);
        void SmoothTri(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc,Color ca,Color cb,Color cc)
        {
            Vector3 face=Vector3.Cross(b-a,c-a);if(face.sqrMagnitude<.0000001f)return;
            Vector3 lo=Vector3.Min(a,Vector3.Min(b,c)),hi=Vector3.Max(a,Vector3.Max(b,c));
            if(hi.y>-.12f&&lo.y<7.5f&&IntersectsProtected(lo,hi,1.05f)){_protectedSkipped++;return;}
            face.Normalize();
            if(Vector3.Dot(face,na+nb+nc)<0){(b,c)=(c,b);(nb,nc)=(nc,nb);(cb,cc)=(cc,cb);}
            EmitTriangle(a,b,c,na.normalized,nb.normalized,nc.normalized,ca,cb,cc);
        }
        void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,Vector3 normalHint=default)
        {Tri(a,b,c,color,normalHint);Tri(a,c,d,color,normalHint);}
        void Box(Vector3 center,Vector3 size,Color color)
        {
            Vector3 e=size*.5f;Vector3 P(int x,int y,int z)=>center+new Vector3(e.x*x,e.y*y,e.z*z);
            Quad(P(-1,-1,-1),P(1,-1,-1),P(1,1,-1),P(-1,1,-1),Tint(color,.8f),Vector3.back);
            Quad(P(1,-1,1),P(-1,-1,1),P(-1,1,1),P(1,1,1),color,Vector3.forward);
            Quad(P(-1,-1,1),P(-1,-1,-1),P(-1,1,-1),P(-1,1,1),Tint(color,.91f),Vector3.left);
            Quad(P(1,-1,-1),P(1,-1,1),P(1,1,1),P(1,1,-1),Tint(color,.88f),Vector3.right);
            Quad(P(-1,1,-1),P(1,1,-1),P(1,1,1),P(-1,1,1),Tint(color,1.12f),Vector3.up);
            Quad(P(-1,-1,1),P(1,-1,1),P(1,-1,-1),P(-1,-1,-1),Tint(color,.75f),Vector3.down);
        }
        void Rock(Vector3 center,Vector3 size,Color color,int seed=0)
        {
            // Angled irregular ring sections with no open underside; the requested size is the envelope.
            const int count=10;const int rings=4;var p=new Vector3[rings,count];
            var rand=new System.Random(unchecked(seed*48611+1031));float phase=(float)rand.NextDouble()*Mathf.PI*2;
            for(int j=0;j<rings;j++)for(int i=0;i<count;i++){
                float a=i*Mathf.PI*2/count+phase+(.06f*Mathf.Sin(i*2.7f+j));
                float f=(j==0?.58f:j==3?.47f:1f)*(.77f+.23f*(float)rand.NextDouble());
                float y=(j==0?-.5f:j==3?.5f:j==1?-.22f:.24f);
                p[j,i]=center+new Vector3(Mathf.Cos(a)*size.x*.5f*f,size.y*y+size.y*.035f*Mathf.Sin(i*1.7f+j),Mathf.Sin(a)*size.z*.5f*f);
            }
            for(int j=0;j<rings-1;j++)for(int i=0;i<count;i++){
                int k=(i+1)%count;var shade=Tint(color,.80f+.30f*(float)rand.NextDouble());var hint=(p[j,i]+p[j,k]+p[j+1,i]+p[j+1,k])*.25f-center;
                Quad(p[j,i],p[j,k],p[j+1,k],p[j+1,i],shade,hint);
            }
            for(int i=0;i<count;i++){
                int k=(i+1)%count;Tri(center+Vector3.down*size.y*.5f,p[0,k],p[0,i],Tint(color,.76f),Vector3.down);
                Tri(center+Vector3.up*size.y*.5f,p[3,i],p[3,k],Tint(color,1.12f),Vector3.up);
            }
        }
        void Commit()
        {
            var roof=new GameObject("F1 Exterior Roof - technical cutaway group");roof.transform.SetParent(_root,false);
            var landscape=new GameObject("F1 Exterior Terrain and kingdom");landscape.transform.SetParent(_root,false);
            Material fungiMaterial=null;
            foreach(var pair in _sectors){
                var s=pair.Value;if(s.V.Count==0)continue;
                int role=pair.Key.y/4; string category=role==1?"Lake":role==2?"Cascade":role==3?"Foam":role==4?"Bioluminescent":"StoneOrganic"; var mesh=new Mesh{name=$"F1 exterior sector {category} {pair.Key}"};
                // Weld only EXACT vertex position/normal/color matches. Hard edges,
                // unique paint and every triangle are unchanged, avoiding redundant vertex work.
                var v=new List<Vector3>(s.V.Count);var normals=new List<Vector3>(s.V.Count);
                var colors=new List<Color>(s.V.Count);var unique=new Dictionary<(Vector3,Vector3,Color),int>();
                var t=new int[s.V.Count];
                for(int i=0;i<t.Length;i++){
                    var k=(s.V[i],s.N[i],s.C[i]);
                    if(!unique.TryGetValue(k,out int n)){n=v.Count;unique.Add(k,n);v.Add(k.Item1);normals.Add(k.Item2);colors.Add(k.Item3);}
                    t[i]=n;
                }
                if(v.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.SetVertices(v);mesh.SetNormals(normals);mesh.SetColors(colors);
                mesh.SetTriangles(t,0,true);mesh.RecalculateBounds();
                var go=new GameObject(mesh.name);go.transform.SetParent((pair.Key.y&1)==1?roof.transform:landscape.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var render=go.AddComponent<MeshRenderer>();
                if(role==4&&fungiMaterial==null){
                    var template=Resources.Load<Material>("DungeonRedesign/F1ExteriorKit/F1Bioluminescent");
                    fungiMaterial=template!=null?new Material(template):new Material(_material);
                    fungiMaterial.name="F1 exterior - bioluminescent mushrooms";
                    fungiMaterial.SetVector("_WorldCenter",_material.GetVector("_WorldCenter"));
                    foreach(var name in new[]{"_SkyA","_SkyB","_SkyC"})fungiMaterial.SetVector(name,_material.GetVector(name));
                    fungiMaterial.SetFloat("_LightingStage",_material.GetFloat("_LightingStage"));
                    _view.OwnedMaterials.Add(fungiMaterial);
                }
                render.sharedMaterial=role==4?fungiMaterial:_material;
                render.shadowCastingMode=ShadowCastingMode.Off;render.receiveShadows=false;render.lightProbeUsage=LightProbeUsage.Off;render.reflectionProbeUsage=ReflectionProbeUsage.Off;
                _view.Meshes.Add(mesh);_view.Triangles+=t.Length/3;
                // New decorative mesh is not used by any collider or runtime query.
                mesh.UploadMeshData(true);
                s.V.Clear();s.N.Clear();s.C.Clear();
            }
        }
    }
}
