using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Podz
{
    // Author-made, opaque 3D vegetation. Each template is a metre-scale,
    // individually editable prefab. No gameplay components or colliders.
    public static class F1PassageFoliage
    {
        public enum Kind { IvySmall, IvyHanging, VineLong, BushSmall, BushLarge, Fern, Grass, Moss, Mushroom }
        const string ResourceDir="DungeonRedesign/F1PassageKit/Foliage";
#if UNITY_EDITOR
        const string AssetDir="Assets/Game/Dungeon/Redesign/Resources/"+ResourceDir;
#endif
        static readonly Dictionary<string,GameObject> PrefabCache=new();
        static readonly Dictionary<string,Mesh> FallbackMeshes=new();
        static Material _fallbackMaterial;
        public static int VariantCount(Kind kind)=>3;
        public static string AssetName(Kind kind,int variant)=>"F1Plant_"+kind+"_"+(Mathf.Abs(variant)%VariantCount(kind)+1).ToString("00");

        public static GameObject Place(Transform parent,Kind kind,int variant,Vector3 localPos,Quaternion localRotation,float uniformScale=1f)
        {
            if(parent==null) return null;
            variant=Mathf.Abs(variant)%VariantCount(kind);
            string key=AssetName(kind,variant);
            if(!PrefabCache.TryGetValue(key,out var prefab)||prefab==null)
            {
                prefab=Resources.Load<GameObject>(ResourceDir+"/"+key);
                if(prefab!=null)PrefabCache[key]=prefab;
            }
            GameObject go;
            if(prefab!=null){
#if UNITY_EDITOR
if(!Application.isPlaying)go=(GameObject)PrefabUtility.InstantiatePrefab(prefab,parent);else
#endif
go=UnityEngine.Object.Instantiate(prefab,parent,false);}
            else
            {
                // Source-authored fallback used only before the one-time bake.
                // Shares a single cached mesh per variant, never per instance.
                if(!FallbackMeshes.TryGetValue(key,out var mesh)||mesh==null)
                {mesh=CreateMesh(kind,variant);FallbackMeshes[key]=mesh;}
                if(_fallbackMaterial==null)
                {
                    _fallbackMaterial=Resources.Load<Material>(ResourceDir+"/F1PassageFoliage");
                    if(_fallbackMaterial==null)
                    {
                        var shader=Shader.Find("Podz/F1 Passage Art");
                        if(shader==null){Debug.LogError("[F1 foliage] Missing art shader; foliage prefab "+key+" not placed.");return null;}
                        _fallbackMaterial=new Material(shader){name="F1 passage foliage (prebake preview)"};
                    }
                }
                go=new GameObject(key);go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                SetupRenderer(go.AddComponent<MeshRenderer>(),_fallbackMaterial);
            }
            go.name=key;
            go.transform.localPosition=localPos;
            go.transform.localRotation=localRotation;
            go.transform.localScale=Vector3.one*Mathf.Max(.01f,uniformScale);
            return go;
        }

        static void SetupRenderer(MeshRenderer r,Material mat)
        {
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=true;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
        }

        // Climbing plants attach at local origin, +Z is outward, +Y is up.
        // Hanging plants fall in -Y. Ground vegetation grows on +Y.
        public static Mesh CreateMesh(Kind kind,int variant)
        {
            variant=Mathf.Abs(variant)%VariantCount(kind);
            var b=new Builder(3121+(int)kind*11971+variant*2971);
            switch(kind)
            {
                case Kind.IvySmall:
                    b.Ivy(new[]{.28f,.36f,.46f}[variant],new[]{.26f,.37f,.46f}[variant],false,false,variant);break;
                case Kind.IvyHanging:
                    b.Ivy(new[]{.68f,1.02f,1.38f}[variant],new[]{.52f,.72f,.85f}[variant],true,false,variant);break;
                case Kind.VineLong:
                    b.Ivy(new[]{1.32f,2.0f,2.72f}[variant],new[]{.51f,.72f,1.03f}[variant],true,true,variant);break;
                case Kind.BushSmall:b.Bush(new[]{.23f,.30f,.37f}[variant],variant,6+variant);break;
                case Kind.BushLarge:b.Bush(new[]{.47f,.62f,.74f}[variant],variant,8+variant);break;
                case Kind.Fern:b.Fern(new[]{.26f,.41f,.56f}[variant],variant);break;
                case Kind.Grass:b.Grass(new[]{.09f,.16f,.23f}[variant],variant);break;
                case Kind.Moss:b.Moss(new[]{.016f,.031f,.046f}[variant],variant);break;
                case Kind.Mushroom:b.Mushrooms(new[]{.08f,.12f,.17f}[variant],variant);break;
            }
            return b.Mesh(AssetName(kind,variant));
        }

#if UNITY_EDITOR
        // Explicit and idempotent bake. Root's editor pass may supply its
        // material; otherwise this one independent material asset is created.
        // Never deletes or touches older exterior, room, game or other assets.
        public static int Bake(Material shared=null)
        {
            EnsureFolder(AssetDir);
            string matPath=AssetDir+"/F1PassageFoliage.mat";
            Material mat=shared;
            if(mat==null)mat=AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if(mat==null)
            {
                var shader=Shader.Find("Podz/F1 Passage Art");
                if(shader==null)throw new InvalidOperationException("F1 Passage Art shader missing");
                mat=new Material(shader){name="F1PassageFoliage"};
                mat.enableInstancing=true;
                AssetDatabase.CreateAsset(mat,matPath);
            }
            int count=0;
            foreach(Kind kind in Enum.GetValues(typeof(Kind)))
                for(int v=0;v<VariantCount(kind);v++)
                {
                    string name=AssetName(kind,v),meshPath=AssetDir+"/"+name+".asset",prefabPath=AssetDir+"/"+name+".prefab";
                    var generated=CreateMesh(kind,v);
                    Mesh mesh=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                    if(mesh==null){mesh=generated;AssetDatabase.CreateAsset(mesh,meshPath);}
                    else
                    {
                        EditorUtility.CopySerialized(generated,mesh);
                        UnityEngine.Object.DestroyImmediate(generated);
                        EditorUtility.SetDirty(mesh);
                    }
                    var go=new GameObject(name);
                    try
                    {
                        go.AddComponent<MeshFilter>().sharedMesh=mesh;
                        SetupRenderer(go.AddComponent<MeshRenderer>(),mat);
                        go.transform.localScale=Vector3.one;
                        PrefabUtility.SaveAsPrefabAsset(go,prefabPath);
                        count++;
                    }
                    finally{UnityEngine.Object.DestroyImmediate(go);}
                }
            AssetDatabase.SaveAssets();
            return count;
        }
        static void EnsureFolder(string path)
        {
            if(AssetDatabase.IsValidFolder(path))return;
            int slash=path.LastIndexOf('/');
            string parent=path.Substring(0,slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,path.Substring(slash+1));
        }
#endif

        sealed class Builder
        {
            readonly System.Random r;
            readonly List<Vector3> v=new();
            readonly List<Vector3> n=new();
            readonly List<Color> c=new();
            readonly List<Vector2> uv=new();
            readonly List<int> tri=new();
            // Reference palette sRGB: mature ivy #356B39, young #85AC56;
            // dark moss #354F2A, light moss #799648. Alpha is material role.
            static readonly Color LeafDeep=new Color(.16f,.29f,.12f,.41f);
            static readonly Color LeafMature=new Color(.208f,.42f,.224f,.41f);
            static readonly Color LeafYoung=new Color(.38f,.54f,.25f,.41f);
            static readonly Color Bark=new Color(.13f,.095f,.047f,.41f);
            static readonly Color MossDark=new Color(.208f,.31f,.165f,.41f);
            static readonly Color MossLight=new Color(.475f,.588f,.282f,.41f);
            internal Builder(int seed){r=new System.Random(seed);}
            float F(float a,float b)=>a+(b-a)*(float)r.NextDouble();
            static Color Mul(Color col,float f)=>new Color(col.r*f,col.g*f,col.b*f,col.a);
            Color Leaf(float age)=>Color.Lerp(Color.Lerp(LeafDeep,LeafMature,Mathf.Clamp01(age*.95f+.24f)),LeafYoung,Mathf.Clamp01((age-.65f)*1.25f));
            Vector3 Spherical(float a,float elevation)=>new Vector3(Mathf.Cos(a)*Mathf.Cos(elevation),Mathf.Sin(elevation),Mathf.Sin(a)*Mathf.Cos(elevation));
            internal Mesh Mesh(string name)
            {
                var mesh=new Mesh{name=name,indexFormat=v.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16};
                mesh.SetVertices(v);mesh.SetNormals(n);mesh.SetColors(c);mesh.SetUVs(0,uv);mesh.SetTriangles(tri,0,true);mesh.RecalculateBounds();
                return mesh;
            }

            // Explicit geometric normals, UVs and vertex pigment (not planes
            // facing the camera). Thick surfaces are made with opposite backs.
            void T(Vector3 a,Vector3 b,Vector3 d,Vector3 na,Vector3 nb,Vector3 nd,Color ca,Color cb,Color cd,Vector2 ua,Vector2 ub,Vector2 ud)
            {
                Vector3 face=Vector3.Cross(b-a,d-a);
                if(face.sqrMagnitude<1e-14f)return;
                if(Vector3.Dot(face,na+nb+nd)<0){(b,d)=(d,b);(nb,nd)=(nd,nb);(cb,cd)=(cd,cb);(ub,ud)=(ud,ub);}
                int id=v.Count;
                v.Add(a);v.Add(b);v.Add(d);n.Add(na.normalized);n.Add(nb.normalized);n.Add(nd.normalized);
                c.Add(ca);c.Add(cb);c.Add(cd);uv.Add(ua);uv.Add(ub);uv.Add(ud);
                tri.Add(id);tri.Add(id+1);tri.Add(id+2);
            }
            void Quad(Vector3 a,Vector3 b,Vector3 d,Vector3 e,Vector3 normal,Color ca,Color cb,Color cd,Color ce)
            {
                T(a,b,d,normal,normal,normal,ca,cb,cd,Vector2.zero,Vector2.right,Vector2.one);
                T(a,d,e,normal,normal,normal,ca,cd,ce,Vector2.zero,Vector2.one,Vector2.up);
            }

            // Rounded, tapering, connected woody stem with true cross sections.
            void Stem(Vector3[] p,float radius,Color colour,int sides=5,float tipRatio=.17f)
            {
                if(p.Length<2||radius<=0)return;
                var rings=new Vector3[p.Length,sides];var normals=new Vector3[p.Length,sides];
                for(int k=0;k<p.Length;k++)
                {
                    Vector3 tangent=(p[Mathf.Min(k+1,p.Length-1)]-p[Mathf.Max(k-1,0)]).normalized;
                    if(tangent.sqrMagnitude<.1f)tangent=Vector3.up;
                    Vector3 axis=Vector3.Cross(tangent,Mathf.Abs(tangent.z)<.90f?Vector3.forward:Vector3.right).normalized;
                    Vector3 second=Vector3.Cross(tangent,axis).normalized;
                    float t=k/(float)(p.Length-1),rad=radius*Mathf.Lerp(1f,tipRatio,t);
                    for(int j=0;j<sides;j++)
                    {
                        float a=2*Mathf.PI*j/sides;var outward=axis*Mathf.Cos(a)+second*Mathf.Sin(a);
                        normals[k,j]=outward;rings[k,j]=p[k]+outward*rad*(1f+.07f*Mathf.Sin(j*2.7f+k*.82f));
                    }
                }
                for(int k=0;k<p.Length-1;k++)for(int j=0;j<sides;j++)
                {
                    int s=(j+1)%sides;float t=k/(float)(p.Length-1),nt=(k+1)/(float)(p.Length-1);
                    Vector3 a=rings[k,j],b=rings[k,s],d=rings[k+1,s],e=rings[k+1,j];
                    Vector3 na=normals[k,j],nb=normals[k,s],nd=normals[k+1,s],ne=normals[k+1,j];
                    Color cc=Mul(colour,.75f+.25f*t),cd=Mul(colour,.75f+.25f*nt);
                    T(a,b,d,na,nb,nd,cc,cc,cd,new Vector2(j/(float)sides,t),new Vector2((j+1)/(float)sides,t),new Vector2((j+1)/(float)sides,nt));
                    T(a,d,e,na,nd,ne,cc,cd,cd,new Vector2(j/(float)sides,t),new Vector2((j+1)/(float)sides,nt),new Vector2(j/(float)sides,nt));
                }
            }

            // Deeply folded ivy leaf with lobed silhouette, a visible midrib,
            // different upper/lower leaf pigmentation and a small actual thickness.
            // Polygon is articulated in its own orientation, never an alpha card.
            void Sheet(Vector3 root,Vector3 direction,Vector3 normal,float len,float width,Color pigment,bool ivy)
            {
                direction=direction.normalized;
                normal=Vector3.ProjectOnPlane(normal,direction).normalized;
                if(normal.sqrMagnitude<.2f)normal=Vector3.Cross(direction,Mathf.Abs(direction.y)<.8f?Vector3.up:Vector3.forward).normalized;
                Vector3 side=Vector3.Cross(normal,direction).normalized;
                float bend=F(.025f,.17f)*len,asym=F(.82f,1.18f);
                Vector2[] outline=ivy?
                    new[]{new Vector2(0,0),new Vector2(-.37f,.12f),new Vector2(-.54f,.39f),new Vector2(-.24f,.45f),new Vector2(-.33f,.72f),new Vector2(0,1),new Vector2(.27f,.76f),new Vector2(.22f,.47f),new Vector2(.52f,.38f),new Vector2(.36f,.12f)}:
                    new[]{new Vector2(0,0),new Vector2(-.35f,.22f),new Vector2(-.50f,.47f),new Vector2(-.32f,.74f),new Vector2(0,1),new Vector2(.31f,.74f),new Vector2(.50f,.47f),new Vector2(.34f,.22f)};
                var pts=new Vector3[outline.Length];var tx=new Vector2[outline.Length];
                for(int j=0;j<outline.Length;j++)
                {
                    float x=outline[j].x,y=outline[j].y;
                    float z=bend*Mathf.Sin(y*Mathf.PI*.85f)-Mathf.Abs(x)*len*.12f+len*.025f*Mathf.Sin(j*1.3f+y);
                    pts[j]=root+direction*(y*len)+side*(x*width*(x<0?asym:1f/asym))+normal*z;
                    tx[j]=new Vector2(x+.5f,y);
                }
                Vector3 center=root+direction*(len*.43f)+normal*(bend*.75f+len*.085f);
                Color vein=Color.Lerp(pigment,LeafYoung,.18f);
                float thick=Mathf.Clamp(len*.014f,.0006f,.0016f);
                for(int j=0;j<pts.Length;j++)
                {
                    int k=(j+1)%pts.Length;
                    Vector3 edgeNormal=(normal+(pts[j]-center).normalized*.22f).normalized;
                    Vector3 edgeNext=(normal+(pts[k]-center).normalized*.22f).normalized;
                    Color e=Mul(pigment,.73f+(j%3)*.10f),f=Mul(pigment,.73f+(k%3)*.10f);
                    T(center,pts[j],pts[k],normal,edgeNormal,edgeNext,vein,e,f,new Vector2(.5f,.43f),tx[j],tx[k]);
                    T(center-normal*thick,pts[k]-normal*thick,pts[j]-normal*thick,-normal,-edgeNext,-edgeNormal,
                        Mul(vein,.67f),Mul(f,.76f),Mul(e,.76f),new Vector2(.5f,.43f),tx[k],tx[j]);
                }
            }

            internal void Ivy(float length,float spread,bool hanging,bool longVine,int variant)
            {
                int runners=longVine?3: hanging?5:4;
                // A single irregular rooted crown fans into curved runners.
                for(int j=0;j<runners;j++)
                {
                    float offset=(j-(runners-1)*.5f)*spread/(runners+1);
                    float l=length*(j==runners/2?.94f:F(.58f,.91f));
                    int nodes=longVine?11:hanging?8:6;
                    var points=new Vector3[nodes+1];
                    float phase=F(0,6.28f),drift=F(-.23f,.23f)*spread;
                    for(int k=0;k<=nodes;k++)
                    {
                        float t=k/(float)nodes;
                        float x=offset*Mathf.SmoothStep(0,1,t*3f)+Mathf.Sin(t*Mathf.PI*2.0f+phase)*spread*.17f*t+drift*t;
                        float y=(hanging?-1:1)*l*t + offset*(hanging?-.075f:.16f)*t;
                        float z=.008f+spread*.09f*Mathf.Sin(t*Mathf.PI*.94f)+.022f*Mathf.Sin(t*7f+phase)*t;
                        points[k]=new Vector3(x,y,z);
                    }

                    Stem(points,Mathf.Clamp(l*.018f,.004f,.018f),Bark,5,.22f);
                    for(int k=1;k<=nodes;k++)
                    {
                        float t=k/(float)nodes,age=Mathf.Clamp01(t*.82f+F(-.18f,.31f));
                        float leafLen=longVine?F(.075f,.125f):hanging?F(.070f,.14f):F(.043f,.077f);
                        leafLen*=1.08f-.22f*t;
                        // Alternate phyllotaxy; a second offset leaf on some
                        // nodes gives dense natural gaps instead of a line.
                        int leaves=(!longVine&&k%3!=0)?2:1;
                        for(int m=0;m<leaves;m++)
                        {
                            float sign=(k+j+m)%2==0?1f:-1f;
                            Vector3 d=new Vector3(sign*F(.63f,1f),(hanging?-1f:1f)*F(.25f,.78f),F(.07f,.31f)).normalized;
                            Vector3 stemEnd=points[k]+d*(leafLen*.18f)+Vector3.forward*(leafLen*.22f*(m+1));
                            Stem(new[]{points[k],stemEnd},.0016f,Bark,4,.65f);
                            Vector3 norm=new Vector3(sign*F(-.30f,.32f),F(-.27f,.36f),1f).normalized;
                            Sheet(stemEnd,d,norm,leafLen,leafLen*F(.78f,1.05f),Leaf(age),true);
                        }
                    }
                }
            }

            internal void Bush(float height,int variant,int branches)
            {
                float phase=F(0,6.28f);
                Vector3 crown=new Vector3(F(-.06f,.06f)*height,height*.20f,F(-.05f,.05f)*height);
                Stem(new[]{Vector3.zero,crown},height*.035f,Bark,6,.68f);
                for(int k=0;k<branches;k++)
                {
                    float a=phase+k*2.399963f;Vector3 dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    float h=height*F(.65f,.91f),rr=height*F(.24f,.43f);
                    if(k==0){h=height*.91f;rr=height*.10f;}
                    Vector3 p=crown+dir*rr*.22f+Vector3.up*(h*.11f);
                    Vector3 q=dir*rr*.63f+Vector3.up*(h*.62f);
                    Vector3 e=dir*rr+Vector3.up*h;
                    Stem(new[]{crown,p,q,e},height*.013f,Bark,5,.18f);
                    for(int j=0;j<4;j++)
                    {
                        float t=.25f+j*.225f;Vector3 node=Vector3.Lerp(q,e,t);
                        float sign=j%2==0?1f:-1f;
                        Vector3 tan=Vector3.Cross(Vector3.up,dir);
                        Vector3 d=(dir*F(.17f,.68f)+tan*sign*F(.46f,.95f)+Vector3.up*F(-.15f,.47f)).normalized;
                        float leafLen=height*F(.17f,.31f)*(1.02f-t*.27f);
                        Vector3 end=node+d*leafLen*.23f;
                        Stem(new[]{node,end},height*.0034f,Bark,4,.4f);
                        Vector3 normal=(Vector3.up*F(.78f,1f)-dir*.28f+tan*sign*.2f).normalized;
                        Sheet(end,d,normal,leafLen,leafLen*F(.52f,.72f),Leaf(Mathf.Clamp01(t+F(-.15f,.2f))),variant==2&&j%3==0);
                    }
                    Sheet(e,dir*.68f+Vector3.up*.63f,Vector3.up,height*.17f,height*.10f,Leaf(.84f),false);
                }
            }

            // Long fern fronts with a solid rachis and pairs of tapered
            // folded pinnae, individually curved in three dimensions.
            internal void Fern(float height,int variant)
            {
                int fronds=6+variant;float phase=F(0,6.28f);
                for(int j=0;j<fronds;j++)
                {
                    float a=phase+j*2.399963f,reach=height*F(.72f,1.05f),rise=height*F(.73f,1f);
                    Vector3 dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a)),side=Vector3.Cross(Vector3.up,dir);
                    Vector3 Spine(float t)=>dir*(reach*t)+Vector3.up*(rise*Mathf.Sin(t*Mathf.PI*.73f));
                    var p=new Vector3[8];for(int i=0;i<p.Length;i++)p[i]=Spine(i/(float)(p.Length-1));
                    Stem(p,height*.015f,new Color(.31f,.41f,.16f,.41f),4,.08f);
                    for(int i=0;i<6;i++)
                    {
                        float t=.14f+i*.133f;
                        Vector3 at=Spine(t);
                        float len=height*(.26f-.19f*t)*Mathf.Sin(Mathf.PI*(.17f+t*.77f))*F(.88f,1.09f);
                        for(int sign=-1;sign<=1;sign+=2)
                        {
                            Vector3 wind=(side*sign*.83f+dir*.52f-Vector3.up*.10f).normalized;
                            MiniLeaf(at,wind,Vector3.up,len,len*.39f,Leaf(.26f+t*.56f));
                        }
                    }
                    MiniLeaf(Spine(.87f),dir-Vector3.up*.16f,Vector3.up,height*.13f,height*.045f,Leaf(.82f));
                }
            }

            void MiniLeaf(Vector3 p,Vector3 d,Vector3 normal,float length,float width,Color col)
            {
                d=d.normalized;normal=Vector3.ProjectOnPlane(normal,d).normalized;
                if(normal.sqrMagnitude<.1f)normal=Vector3.up;
                Vector3 side=Vector3.Cross(normal,d).normalized;
                Vector3 mid=p+d*(length*.42f)+normal*(length*.065f);
                Vector3 a=p+d*(length*.35f)+side*width*.5f,b=p+d*(length*.35f)-side*width*.5f;
                Vector3 tip=p+d*length-normal*(length*.065f);
                Color edge=Mul(col,.76f),ridge=Mul(col,1.13f);
                T(p,a,mid,normal,normal,normal,col,edge,ridge,new Vector2(.5f,0),new Vector2(0,.35f),new Vector2(.5f,.45f));
                T(a,tip,mid,normal,normal,normal,edge,edge,ridge,new Vector2(0,.35f),new Vector2(.5f,1),new Vector2(.5f,.45f));
                T(p,mid,b,normal,normal,normal,col,ridge,edge,new Vector2(.5f,0),new Vector2(.5f,.45f),new Vector2(1,.35f));
                T(mid,tip,b,normal,normal,normal,ridge,edge,edge,new Vector2(.5f,.45f),new Vector2(.5f,1),new Vector2(1,.35f));
                Vector3 off=normal*.0005f;
                T(p-off,mid-off,a-off,-normal,-normal,-normal,col,edge,edge,new Vector2(.5f,0),new Vector2(.5f,.45f),new Vector2(0,.35f));
                T(a-off,mid-off,tip-off,-normal,-normal,-normal,edge,edge,edge,new Vector2(0,.35f),new Vector2(.5f,.45f),new Vector2(.5f,1));
                T(p-off,b-off,mid-off,-normal,-normal,-normal,col,edge,edge,new Vector2(.5f,0),new Vector2(1,.35f),new Vector2(.5f,.45f));
                T(mid-off,b-off,tip-off,-normal,-normal,-normal,edge,edge,edge,new Vector2(.5f,.45f),new Vector2(1,.35f),new Vector2(.5f,1));
            }

            internal void Grass(float height,int variant)
            {
                float phase=F(0,6.28f);
                for(int j=0;j<12+variant*3;j++)
                {
                    float a=phase+j*2.399963f;Vector3 dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));Vector3 side=Vector3.Cross(Vector3.up,dir);
                    float h=height*F(.36f,1f),w=height*F(.055f,.095f);
                    Vector3 root=dir*height*F(.02f,.24f);
                    Color baseCol=Color.Lerp(LeafDeep,LeafMature,F(.35f,.77f));
                    Vector3 A(float t,float s)=>root+dir*(height*.46f*t*t)+Vector3.up*(h*Mathf.Sin(t*Mathf.PI*.63f))+side*(s*w*(1f-t*.94f));
                    for(int i=0;i<3;i++)
                    {
                        float t=i/3f,nt=(i+1)/3f;
                        Vector3 p=A(t,-.5f),q=A(t,.5f),e=A(nt,-.5f),f=A(nt,.5f);
                        Vector3 norm=Vector3.Cross(q-p,e-p).normalized;
                        Color col=Color.Lerp(baseCol,LeafYoung,t*.56f),end=Color.Lerp(baseCol,LeafYoung,nt*.56f);
                        Quad(p,q,f,e,norm,col,col,end,end);
                        Vector3 off=norm*.00045f;Quad(p-off,e-off,f-off,q-off,-norm,Mul(col,.66f),Mul(end,.66f),Mul(end,.66f),Mul(col,.66f));
                    }
                }
            }

            // Irregular contiguous low moss hummocks with raised crown and
            // tiny folded shoots. Height 1–5 cm; never a floating green plane.
            internal void Moss(float height,int variant)
            {
                float radius=.14f+variant*.045f;
                for(int j=0;j<20+variant*4;j++)
                {
                    float a=j*2.399963f,rad=radius*Mathf.Sqrt((j+.2f)/(20f+variant*4f))*F(.75f,1.06f);
                    Vector3 p=new Vector3(Mathf.Cos(a)*rad,-.003f,Mathf.Sin(a)*rad*.70f);
                    float rr=F(.024f,.063f),h=height*F(.38f,.94f);
                    int sides=6;var ring=new Vector3[sides];
                    for(int k=0;k<sides;k++)
                    {
                        float b=k*2*Mathf.PI/sides;
                        ring[k]=p+new Vector3(Mathf.Cos(b)*rr*F(.81f,1.14f),.002f,Mathf.Sin(b)*rr*F(.78f,1.10f));
                    }
                    Vector3 top=p+Vector3.up*h+Spherical(a,0)*rr*.19f;
                    Color pigment=Color.Lerp(MossDark,MossLight,F(.15f,.81f));
                    for(int k=0;k<sides;k++)
                    {
                        Vector3 q=ring[k],e=ring[(k+1)%sides];
                        Vector3 norm=Vector3.Cross(q-top,e-top).normalized;
                        if(norm.y<0)norm=-norm;
                        T(top,q,e,norm,Vector3.up,Vector3.up,Mul(pigment,1.13f),Mul(pigment,.73f),Mul(pigment,.83f),new Vector2(.5f,.5f),Vector2.zero,Vector2.right);
                    }
                    if(j%2==0)MiniLeaf(top-Vector3.up*h*.4f,Spherical(a+.8f,.55f),Vector3.up,h*.66f,h*.34f,Leaf(.53f));
                }
            }

            // Tiny noninteractive fungi for damp cracks. Proper caps with
            // closed undersides, not copies of the gameplay mushroom.
            internal void Mushrooms(float height,int variant)
            {
                int count=2+variant;
                for(int j=0;j<count;j++)
                {
                    float a=j*2.399963f;Vector3 p=new Vector3(Mathf.Cos(a)*height*.33f,-.004f,Mathf.Sin(a)*height*.30f);
                    float h=height*(j==0?.96f:F(.58f,.85f)),rad=h*.37f;
                    Vector3 neck=p+new Vector3(h*.04f,.72f*h,h*.025f);
                    Color stem=new Color(.42f,.37f,.23f,.41f);
                    Stem(new[]{p,p+Vector3.up*h*.37f,neck},h*.09f,stem,7,.53f);
                    Color cap=variant==0?new Color(.44f,.24f,.13f,.41f):variant==1?new Color(.29f,.48f,.33f,.41f):new Color(.53f,.44f,.24f,.41f);
                    Vector3 P(float t,float theta)=>neck+new Vector3(Mathf.Cos(theta)*rad*t,(1-t*t)*h*.26f,Mathf.Sin(theta)*rad*t);
                    for(int i=0;i<9;i++)
                    {
                        float u=i*2*Mathf.PI/9,w=(i+1)*2*Mathf.PI/9;
                        Vector3 o=P(0,u),a0=P(.65f,u),a1=P(.65f,w),b0=P(1,u),b1=P(1,w);
                        T(o,a0,a1,Vector3.up,Vector3.up,Vector3.up,Mul(cap,1.14f),cap,cap,new Vector2(.5f,.5f),Vector2.zero,Vector2.right);
                        Quad(a0,b0,b1,a1,(a0+b0+b1+a1)*.25f-neck,cap,Mul(cap,.7f),Mul(cap,.7f),cap);
                        T(neck-Vector3.up*h*.009f,b0,b1,Vector3.down,Vector3.down,Vector3.down,stem,Mul(stem,.65f),Mul(stem,.65f),new Vector2(.5f,.5f),Vector2.zero,Vector2.right);
                    }
                }
            }
        }
    }
}
