using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Podz
{
    /// <summary>
    /// Original medieval passage lantern kit. Each variant is a single low-poly
    /// mesh in metres; the base or hook pivot is at local origin. No collider,
    /// realtime light or per-frame component. The shared passage shader interprets
    /// vertex alpha .20 metal, .72 glass and .80 warm emissive core.
    /// </summary>
    internal static class F1PassageLantern
    {
        internal const string ResourceFolder = "DungeonRedesign/F1PassageKit";
        const string ShaderPath = "Podz/F1 Passage Art";
        static readonly Color Iron = new Color(.115f,.135f,.14f,.20f);
        static readonly Color Edge = new Color(.25f,.235f,.17f,.20f);
        static readonly Color Bronze = new Color(.29f,.22f,.13f,.20f);
        static readonly Color Glass = new Color(.43f,.265f,.075f,.72f);
        static readonly Color Flame = new Color(1f,.55f,.13f,.80f);
        static readonly Color HotFlame = new Color(1f,.79f,.38f,.80f);
        static readonly GameObject[] Prefabs = new GameObject[3];

        // variant 0: squat hexagonal cage, 1: wall mounted forged bracket,
        // variant 2: taller octagonal lantern. All roots scale exactly 1.
        internal static string Name(int variant) => "Lantern_"+Mathf.Clamp(variant,0,2);
        internal static GameObject Place(Transform parent,Vector3 localPosition,Quaternion localRotation,int variant)
        {
            variant=Mathf.Clamp(variant,0,2);
            if(Prefabs[variant]==null)
                Prefabs[variant]=Resources.Load<GameObject>(ResourceFolder+"/"+Name(variant));
            if(Prefabs[variant]==null)
            {
                Debug.LogWarning("[F1 Passage] Lantern prefab not baked: "+Name(variant));
                return null;
            }
            GameObject go;
#if UNITY_EDITOR
if(!Application.isPlaying)go=(GameObject)PrefabUtility.InstantiatePrefab(Prefabs[variant],parent);else
#endif
go=UnityEngine.Object.Instantiate(Prefabs[variant],parent,false);
            go.name=Name(variant);
            go.transform.SetLocalPositionAndRotation(localPosition,localRotation);
            go.transform.localScale=Vector3.one;
            return go;
        }

        // Coordinates agree with the root's shader light anchors.
        internal static Vector3 LightAnchor(int variant) => variant==1
            ? new Vector3(0,-.30f,.31f) : new Vector3(0,variant==2 ? .29f:.245f,0);

        static Color Tone(Color c,float v)=>new Color(c.r*v,c.g*v,c.b*v,c.a);
        static float Frac(float x)=>x-Mathf.Floor(x);

        // Independent, watertight beveled metal strips; generated UVs and hard
        // normals are suitable for both near close-ups and distant instancing.
        sealed class Builder
        {
            readonly List<Vector3> v=new(), n=new();
            readonly List<Color> c=new();
            readonly List<Vector2> uv=new();
            readonly List<int> opaqueIndices=new(),glassIndices=new();
            void Tri(Vector3 a,Vector3 b,Vector3 d,Color col,Vector3 hint)
            {
                Vector3 normal=Vector3.Cross(b-a,d-a);
                if(normal.sqrMagnitude<1e-12f)return;
                if(Vector3.Dot(normal,hint)<0){var q=b;b=d;d=q;normal=-normal;}
                normal.Normalize();
                Vector3 tangent=Vector3.Cross(normal,Mathf.Abs(normal.y)>.8f?Vector3.right:Vector3.up).normalized;
                Vector3 bt=Vector3.Cross(normal,tangent);
                int first=v.Count;
                var indices=col.a>=.70f&&col.a<.75f ? glassIndices : opaqueIndices;
                indices.Add(first);indices.Add(first+1);indices.Add(first+2);
                foreach(var p in new[]{a,b,d})
                {
                    v.Add(p);n.Add(normal);c.Add(col);
                    uv.Add(new Vector2(Vector3.Dot(p,tangent)*3,Vector3.Dot(p,bt)*3));
                }
            }
            internal void Quad(Vector3 a,Vector3 b,Vector3 d,Vector3 e,Color col,Vector3 hint)
            {Tri(a,b,d,col,hint);Tri(a,d,e,col,hint);}
            internal void Box(Vector3 center,Vector3 size,Quaternion rotation,Color col)
            {
                Vector3 h=size*.5f;
                Vector3 P(int x,int y,int z)=>center+rotation*new Vector3(h.x*x,h.y*y,h.z*z);
                Quad(P(-1,-1,-1),P(1,-1,-1),P(1,1,-1),P(-1,1,-1),col,rotation*Vector3.back);
                Quad(P(1,-1,1),P(-1,-1,1),P(-1,1,1),P(1,1,1),col,rotation*Vector3.forward);
                Quad(P(1,-1,-1),P(1,-1,1),P(1,1,1),P(1,1,-1),Tone(col,.83f),rotation*Vector3.right);
                Quad(P(-1,-1,1),P(-1,-1,-1),P(-1,1,-1),P(-1,1,1),Tone(col,.83f),rotation*Vector3.left);
                Quad(P(-1,1,-1),P(1,1,-1),P(1,1,1),P(-1,1,1),Tone(col,1.08f),rotation*Vector3.up);
                Quad(P(-1,-1,1),P(1,-1,1),P(1,-1,-1),P(-1,-1,-1),Tone(col,.72f),rotation*Vector3.down);
            }
            internal void Frustum(Vector3 at,float r0,float r1,float h,int sides,Quaternion q,Color color,bool cap=true,float phase=0)
            {
                Vector3 Axis=q*Vector3.up;
                for(int i=0;i<sides;i++)
                {
                    float a=phase+Mathf.PI*2*i/sides,b=phase+Mathf.PI*2*(i+1)/sides;
                    Vector3 u=q*new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),w=q*new Vector3(Mathf.Cos(b),0,Mathf.Sin(b));
                    Vector3 a0=at+u*r0,b0=at+w*r0,a1=at+Axis*h+u*r1,b1=at+Axis*h+w*r1;
                    Quad(a0,b0,b1,a1,Tone(color,.90f+.13f*Frac(i*.618f)),u+w);
                    if(cap)
                    {
                        Tri(at,b0,a0,Tone(color,.78f),-Axis);
                        Tri(at+Axis*h,a1,b1,Tone(color,1.04f),Axis);
                    }
                }
            }
            internal void Rod(Vector3 a,Vector3 b,float radius,Color col,int sides=5)
            {
                Vector3 axis=b-a;float h=axis.magnitude;if(h<.001f)return;
                Frustum(a,radius,radius,h,sides,Quaternion.FromToRotation(Vector3.up,axis/h),col,true);
            }
            // Real closed circular metal eye in XY plane, not a billboard.
            internal void Eye(Vector3 at,float radius,float tube,Color col,Quaternion q,int steps=12)
            {
                Vector3 P(int i,int j)
                {
                    float a=Mathf.PI*2*i/steps,b=Mathf.PI*2*j/5;
                    return at+q*new Vector3((radius+tube*Mathf.Cos(b))*Mathf.Cos(a),
                        (radius+tube*Mathf.Cos(b))*Mathf.Sin(a),tube*Mathf.Sin(b));
                }
                for(int i=0;i<steps;i++)for(int j=0;j<5;j++)
                {
                    Vector3 a=P(i,j),b=P(i+1,j),d=P(i+1,j+1),e=P(i,j+1);
                    float angle=Mathf.PI*2*(i+.5f)/steps;
                    Vector3 mid=at+q*new Vector3(radius*Mathf.Cos(angle),radius*Mathf.Sin(angle),0);
                    Quad(a,b,d,e,Tone(col,.89f+.13f*Frac(j*.71f+i*.53f)),(a+b+d+e)*.25f-mid);
                }
            }
            internal Mesh Finish(string name)
            {
                var m=new Mesh{name=name};
                m.SetVertices(v);m.SetNormals(n);m.SetColors(c);m.SetUVs(0,uv);
                m.subMeshCount=2;
                m.SetIndices(opaqueIndices,MeshTopology.Triangles,0);
                m.SetIndices(glassIndices,MeshTopology.Triangles,1);m.RecalculateBounds();
                return m;
            }
        }

        internal static Mesh CreateMesh(int variant)
        {
            variant=Mathf.Clamp(variant,0,2);
            var b=new Builder();
            bool bracket=variant==1;
            int sides=variant==0?6:variant==1?4:8;
            float radius=variant==0 ? .224f:variant==1 ? .207f:.232f;
            float phase=variant==1?Mathf.PI*.25f:Mathf.PI*.5f;
            float frameHeight=variant==2 ? .36f:.31f;
            Vector3 body=bracket?new Vector3(0,-.505f,.31f):Vector3.zero;
            Vector3 y=Vector3.up;
            // Cut/beveled lower shoe, layered foot ring and raised cage rim.
            b.Frustum(body,radius*.78f,radius,.045f,sides,Quaternion.identity,Iron,true,phase);
            b.Frustum(body+y*.045f,radius,radius*.97f,.025f,sides,Quaternion.identity,Edge,true,phase);
            float glassBottom=.076f,glassTop=glassBottom+frameHeight;
            float topRadius=radius*(variant==1 ? .88f:.96f);
            Vector3 Rim(int i,float r,float height)=>body+new Vector3(Mathf.Cos(phase+i*Mathf.PI*2/sides)*r,height,
                Mathf.Sin(phase+i*Mathf.PI*2/sides)*r);
            for(int i=0;i<sides;i++)
            {
                Vector3 low=Rim(i,radius*.90f,glassBottom),high=Rim(i,topRadius*.90f,glassTop);
                Vector3 low2=Rim(i+1,radius*.90f,glassBottom),high2=Rim(i+1,topRadius*.90f,glassTop);
                Vector3 outward=(low+low2+high+high2)*.25f-body;outward.y=0;outward.Normalize();
                b.Rod(low,high,.014f,Iron,6);
                // Dark amber pane is set behind the iron and broad leaded bars.
                Vector3 inset=-outward*.007f;
                b.Quad(low+inset,low2+inset,high2+inset,high+inset,Tone(Glass,.84f+.18f*Frac(i*.618f)),outward);
                b.Rod(Vector3.Lerp(low,high,.40f)+outward*.003f,Vector3.Lerp(low2,high2,.40f)+outward*.003f,.0065f,Edge,4);
                b.Rod(Vector3.Lerp(low,high,.42f),Vector3.Lerp(low,high,.29f),.017f,Bronze,5);
                // Deliberate flatter rivet heads, actual fixture geometry.
                b.Frustum(low+outward*.008f,.021f,.017f,.008f,5,Quaternion.FromToRotation(y,outward),Bronze);
                b.Frustum(high+outward*.008f,.019f,.015f,.008f,5,Quaternion.FromToRotation(y,outward),Bronze);
                if(variant==2&&i%2==0)
                {
                    // Historic diagonal braces below the upper corners.
                    b.Rod(high,Vector3.Lerp(low2,high2,.76f),.006f,Iron,4);
                    b.Rod(high2,Vector3.Lerp(low,high,.76f),.006f,Iron,4);
                }
            }
            // Crown and bell-shaped cap. Each stepped plane catches light;
            // varied radial profiles replace the primitive rectangular top.
            b.Frustum(body+y*glassTop,topRadius*.97f,topRadius*1.08f,.032f,sides,Quaternion.identity,Iron,true,phase);
            b.Frustum(body+y*(glassTop+.032f),topRadius*1.08f,topRadius*.80f,.032f,sides,Quaternion.identity,Edge,true,phase);
            float roof=glassTop+.064f;
            b.Frustum(body+y*roof,topRadius*.80f,topRadius*.46f,.047f,sides,Quaternion.identity,Iron,true,phase);
            b.Frustum(body+y*(roof+.047f),topRadius*.46f,.058f,.034f,sides,Quaternion.identity,Iron,true,phase);
            b.Frustum(body+y*(roof+.081f),.065f,.045f,.021f,8,Quaternion.identity,Bronze);
            Vector3 eye=body+y*(roof+.144f);
            b.Eye(eye,.050f,.0095f,Iron,Quaternion.identity);
            // Real candle cup and layered flame core, independent of glass.
            b.Frustum(body+y*.090f,.065f,.060f,.026f,8,Quaternion.identity,Bronze);
            b.Frustum(body+y*.116f,.027f,.025f,.077f,7,Quaternion.identity,new Color(.53f,.44f,.24f,.20f));
            b.Frustum(body+y*.193f,.022f,.041f,.026f,7,Quaternion.identity,HotFlame);
            b.Frustum(body+y*.219f,.041f,.028f,.073f,7,Quaternion.identity,Flame);
            b.Frustum(body+y*.292f,.028f,.002f,.041f,7,Quaternion.identity,Flame);
            if(bracket)
            {
                // Wall plate (+Z outward), four fastenings and forged curved
                // hook in the YZ plane. Wall pivot lies at plate center.
                b.Box(Vector3.zero,new Vector3(.135f,.214f,.035f),Quaternion.identity,Iron);
                for(int sx=-1;sx<=1;sx+=2)for(int sy=-1;sy<=1;sy+=2)
                    b.Frustum(new Vector3(sx*.044f,sy*.074f,.021f),.019f,.012f,.014f,6,Quaternion.FromToRotation(y,Vector3.forward),Bronze);
                Vector3[] hook={new Vector3(0,.067f,.016f),new Vector3(0,.092f,.12f),new Vector3(0,.112f,.22f),new Vector3(0,.061f,.31f),eye+y*.022f};
                for(int i=0;i<hook.Length-1;i++)b.Rod(hook[i],hook[i+1],.0185f,Iron,7);
                b.Rod(new Vector3(0,-.075f,.022f),new Vector3(0,.072f,.164f),.014f,Edge,6);
            }
            return b.Finish("F1 Passage "+Name(variant));
        }

#if UNITY_EDITOR
        const string AssetFolder = "Assets/Game/Dungeon/Redesign/Resources/"+ResourceFolder;

        static void EnsureFolder(string path)
        {
            var pieces=path.Split('/');string folder=pieces[0];
            for(int i=1;i<pieces.Length;i++)
            {
                string next=folder+"/"+pieces[i];
                if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(folder,pieces[i]);
                folder=next;
            }
        }

        [MenuItem("Tools/Podz/F1 Passage Art/Bake Lanterns")]
        internal static void BakeAll()
        {
            EnsureFolder(AssetFolder);
            Shader shader=Shader.Find(ShaderPath);
            if(shader==null)throw new InvalidOperationException("Missing shared shader "+ShaderPath);
            string matPath=AssetFolder+"/PassageArt.mat";
            Material mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(mat==null)
            {
                mat=new Material(shader){name="F1 shared Passage Art"};
                AssetDatabase.CreateAsset(mat,matPath);
            }
            Shader glassShader=Shader.Find("Podz/F1 Passage Glass");
            if(glassShader==null)throw new InvalidOperationException("Missing shared shader Podz/F1 Passage Glass");
            string glassPath=AssetFolder+"/PassageGlass.mat";
            Material glassMat=AssetDatabase.LoadAssetAtPath<Material>(glassPath);
            if(glassMat==null)
            {
                glassMat=new Material(glassShader){name="F1 shared Passage Glass"};
                AssetDatabase.CreateAsset(glassMat,glassPath);
            }
            for(int i=0;i<3;i++)
            {
                string basePath=AssetFolder+"/"+Name(i);
                Mesh generated=CreateMesh(i),mesh=AssetDatabase.LoadAssetAtPath<Mesh>(basePath+".asset");
                if(mesh==null){mesh=generated;AssetDatabase.CreateAsset(mesh,basePath+".asset");}
                else{EditorUtility.CopySerialized(generated,mesh);UnityEngine.Object.DestroyImmediate(generated);EditorUtility.SetDirty(mesh);}
                var root=new GameObject(Name(i));root.transform.localScale=Vector3.one;
                try
                {
                    root.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var mr=root.AddComponent<MeshRenderer>();mr.sharedMaterials=new[]{mat,glassMat};
                    mr.shadowCastingMode=ShadowCastingMode.Off;mr.receiveShadows=true;
                    PrefabUtility.SaveAsPrefabAsset(root,basePath+".prefab");
                    Debug.Log($"[F1 passage lantern] {Name(i)} {mesh.triangles.Length/3} triangles (glass={mesh.GetIndexCount(1)/3}), bounds={mesh.bounds}, pivot={root.transform.localPosition}");
                }
                finally{UnityEngine.Object.DestroyImmediate(root);}
            }
            AssetDatabase.SaveAssets();AssetDatabase.Refresh();
        }
#endif
    }
}
