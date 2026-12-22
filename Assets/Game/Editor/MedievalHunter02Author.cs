
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Podz.EditorTools
{
    internal static class MedievalHunter02Author
    {
        const string Dir="Assets/Game/Resources/Hunter/MedievalHunter02";
        const string Target="Assets/Game/Resources/Hunter/HunterAvatar.prefab";

        [MenuItem("Podz/Редактирование игры/Применить визуальную модель охотника №2")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Stop Play before authoring the visual prefab.");
            var folder=Dir+"/Geometry";
            if(!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Dir,"Geometry");
            foreach(var file in Directory.GetFiles(Dir,"*.obj"))
            {
                var ip=AssetImporter.GetAtPath(file.Replace('\\','/')) as ModelImporter;
                if(ip==null) throw new InvalidOperationException(file);
                ip.materialImportMode=ModelImporterMaterialImportMode.None;
                ip.importNormals=ModelImporterNormals.Calculate;
                ip.normalSmoothingAngle=115;
                ip.importTangents=ModelImporterTangents.CalculateMikk;
                ip.globalScale=1;
                ip.isReadable=true;
                ip.SaveAndReimport();
            }
            var ci=(TextureImporter)AssetImporter.GetAtPath(Dir+"/HunterAtlas.png");
            ci.maxTextureSize=2048;ci.sRGBTexture=true;ci.mipmapEnabled=true;ci.wrapMode=TextureWrapMode.Clamp;ci.SaveAndReimport();
            var ni=(TextureImporter)AssetImporter.GetAtPath(Dir+"/HunterAtlasNormal.png");
            ni.textureType=TextureImporterType.NormalMap;ni.maxTextureSize=2048;ni.sRGBTexture=false;ni.mipmapEnabled=true;ni.wrapMode=TextureWrapMode.Clamp;ni.SaveAndReimport();
            Material mat=MaterialAt("Одежда, лицо и снаряжение охотника №2");
            mat.SetTexture("_BaseMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"/HunterAtlas.png"));
            mat.SetTexture("_BumpMap",AssetDatabase.LoadAssetAtPath<Texture2D>(Dir+"/HunterAtlasNormal.png"));
            mat.SetFloat("_BumpScale",.63f);mat.EnableKeyword("_NORMALMAP");
            mat.SetFloat("_Smoothness",.27f);mat.SetFloat("_Metallic",0);mat.SetFloat("_Cull",0);
            EditorUtility.SetDirty(mat);
            var root=PrefabUtility.LoadPrefabContents(Target);
            try
            {
                var a=root.GetComponent<HunterAvatar>();
                if(a==null || !a.HasPoseBindings) throw new InvalidOperationException("Hunter pose bindings missing.");
                var checkSockets=a.sockets.Select(x=>x.mount).ToArray();
                var pack=a.packVisual;
                var packMount=a.packMount;
                ClearGenerated(root.transform);
                Hide(a.head, _=>true);
                Add(a.head,"Лицо, глаза и волосы",mat, Part("Face"),Part("Eyes"),Part("Hair"));
                Hide(a.chest,x=>x=="Наплечник" || x=="Кожаная нагрудная накладка" || x=="Тканевая планка куртки" || x=="Стёганый охотничий жилет" || x=="Сложенный ворот экспедиционного плаща");
                var cloth=Add(a.chest,"Тёмная дорожная туника",mat,Part("Tunic"));
                var cape=Add(a.chest,"Оливковая накидка",mat,Part("Cape"));
                var both=UnityEngine.Rendering.ShadowCastingMode.TwoSided;
                cape.shadowCastingMode=both;
                Hide(a.waist,x=>x.StartsWith("Кожаная куртка") || x.StartsWith("Накладной карман"));
                Add(a.waist,"Кожаная куртка — тканевый подол №2",mat,Part("Hem"));
                // Keep the existing pose-filling connection and neck collar at all calibrated heights.
                // Re-tint only their visual cloth to match the new base layer.
                Retint(a.midriff,mat,1); Hide(a.neck,_=>true); Add(a.neck,"Шея",mat,Part("Neck"));
                BuildArm(a.left,mat,"L"); BuildArm(a.right,mat,"R");
                BuildLeg(a.leftLeg,mat,"L"); BuildLeg(a.rightLeg,mat,"R");
                if(!a.HasPoseBindings || pack!=a.packVisual || packMount!=a.packMount || !checkSockets.SequenceEqual(a.sockets.Select(x=>x.mount)))
                    throw new InvalidOperationException("Equipment or pose bindings changed.");
                if(PrefabUtility.SaveAsPrefabAsset(root,Target)==null) throw new IOException(Target);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Debug.Log("Hunter №2 materials, garment models, head and separate finger transforms authored.");
        }
        static Material MaterialAt(string name)
        {
            string path=Dir+"/Hunter02.mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m!=null)return m;
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new InvalidOperationException("Missing URP Lit.");
            m=new Material(shader){name=name};AssetDatabase.CreateAsset(m,path);
            return m;
        }
        static void Hide(Transform t,Func<string,bool> match)
        {
            foreach(Transform x in t)
                if(match(x.name) && x.TryGetComponent<Renderer>(out var r))r.enabled=false;
        }
        static void ClearGenerated(Transform root)
        {
            foreach(var p in root.GetComponentsInChildren<Transform>(true).Where(t=>t.name.EndsWith(" [02]")).ToArray())
                if (p!=null) Object.DestroyImmediate(p.gameObject);
        }
        static void BuildArm(HunterAvatar.Hand a,Material mat,string side)
        {
            Hide(a.upper,_=>true); Hide(a.lower,_=>true); Hide(a.elbow,_=>true);
            Transform root=a.upper.parent;
            var chest=root.GetComponent<HunterAvatar>().chest;
            float handSide=side=="L"?-1:1;
            var shoulder=chest.TransformPoint(new Vector3(handSide*.205f,.16f,0));
            BuildArticulatedLimb(a.upper,a.elbow,a.lower,a.wrist,shoulder,a.elbow.position,a.wrist.position,mat,"Arm_"+side,true);
            AnatomicalHands(a,side,mat);
        }

        static void AnatomicalHands(HunterAvatar.Hand hand, string side, Material mat)
        {
            var palm=hand.palm;
            if (palm==null || hand.fingerBones==null || hand.fingerBones.Length!=15)
                throw new InvalidOperationException("Hunter hand pose incomplete "+side);
            var active=hand.fingerBones.Where(x=>x!=null).Distinct().ToArray();
            if(active.Length<14)throw new InvalidOperationException("Hunter hand has lost a finger binding "+side);
            var bones=new[]{palm}.Concat(active).ToArray();
            var bind=bones.Select(b=>b.worldToLocalMatrix*hand.wrist.localToWorldMatrix).ToArray();
            var rest=bones.Select(b=>hand.wrist.worldToLocalMatrix*b.localToWorldMatrix).ToArray();
            var boneIndex=bones.Select((b,i)=>(b,i)).ToDictionary(x=>x.b,x=>x.i);
            var v=new List<Vector3>();var uv=new List<Vector2>();var indices=new List<int>();var boneWeights=new List<BoneWeight>();
            const int around=18;
            void Loft(float[] z,float[] rx,float[] ry,float[] yc,Func<int,Vector3,Vector3> convert,Func<int,float,int,BoneWeight> weight,Func<int,int> slot,
                      float phase=0)
            {
                int start=v.Count;int num=z.Length;
                for(int r=0;r<num;r++)
                for(int j=0;j<=around;j++)
                {
                    float circ=(float)j/around;float a=6.283185307f*circ;
                    float wf=1+.025f*Mathf.Cos(3*a+phase)+.014f*Mathf.Sin(7*a+r*.31f);
                    var pos=new Vector3(rx[r]*Mathf.Cos(a)*wf,yc[r]+ry[r]*Mathf.Sin(a)*wf,z[r]);
                    v.Add(convert(r,pos));uv.Add(Atlas(new Vector2(circ,(float)r/(num-1)),slot(r)));
                    boneWeights.Add(weight(r,(float)r/(num-1),j));
                }
                for(int r=0;r<num-1;r++)
                for(int j=0;j<around;j++)
                {
                    int a=start+r*(around+1)+j,b=a+1,c=b+around+1,d=a+around+1;
                    if(slot(r)!=slot(r+1))
                    {
                        int c2=v.Count;v.Add(v[c]);uv.Add(Atlas(new Vector2((float)(j+1)/around,(float)(r+1)/(num-1)),slot(r)));boneWeights.Add(boneWeights[c]);
                        int d2=v.Count;v.Add(v[d]);uv.Add(Atlas(new Vector2((float)j/around,(float)(r+1)/(num-1)),slot(r)));boneWeights.Add(boneWeights[d]);
                        c=c2;d=d2;
                    }
                    indices.AddRange(new[]{a,b,c,a,c,d});
                }
            }
            // Palm and thenar volume: tapered wrist, flattened finger-facing end, leather with padded back.
            Loft(new[]{-.039f,-.031f,-.018f,.002f,.021f,.037f,.047f,.055f,.057f},
                 new[]{.001f,.028f,.033f,.037f,.040f,.042f,.041f,.030f,.001f},
                 new[]{.001f,.020f,.020f,.019f,.019f,.017f,.015f,.009f,.001f},
                 new[]{0f,0f,.001f,.001f,.002f,.002f,.001f,0f,0f},
                 (_,p)=>rest[0].MultiplyPoint3x4(p),(_,__,___)=>new BoneWeight{boneIndex0=0,weight0=1},_=>3);
            // Each finger is one continuous surface, with smooth two-weight blending at knuckles.
            // Thumb has two authored joints, four fingers have three; no tracking transforms changed.
            foreach(var first in active.Where(b=>b.name.EndsWith("сустав 1")))
            {
                var chain=new List<Transform>{first};
                for(int depth=0;depth<2;depth++)
                {
                    var next=active.FirstOrDefault(b=>b.parent==chain.Last());
                    if(next==null)break;
                    chain.Add(next);
                }
                bool thumb=first.name.StartsWith("Палец 1 ");
                int digit=first.name.Length>6 && int.TryParse(first.name.Substring(6,1),out int id)?id:2;
                float scale=digit==5?.84f:digit==3?1.06f:digit==4?.96f:thumb?1.19f:1f;
                var zs=new List<float>();var xs=new List<float>();var ys=new List<float>();var centers=new List<float>();
                var maps=new List<(int b,float z,int from,float influence,int slot)>();
                for(int k=0;k<chain.Count;k++)
                {
                    int ix=boneIndex[chain[k]];
                    float length=k+1<chain.Count?chain[k+1].localPosition.z:(thumb?.028f:digit==5?.024f:.027f);
                    float radius=(thumb?.0103f:.0095f)*scale*(1-k*.13f);
                    float[] t=k==0?new[]{-.16f,0f,.15f,.34f,.62f,.83f,.96f}:new[]{0f,.13f,.32f,.59f,.79f,.91f,1f};
                    int from=k>0?boneIndex[chain[k-1]]:0;
                    for(int j=0;j<t.Length;j++)
                    {
                        float q=t[j];
                        bool tip=k==chain.Count-1;
                        float raw=tip&&q>.76f ? Mathf.Sqrt(Mathf.Max(.006f,1-Mathf.Pow((q-.76f)/.24f,2))) : 1f;
                        float shape=raw*(1-.12f*q+.11f*Mathf.Exp(-q*q*85));
                        xs.Add(radius*shape); ys.Add(radius*shape*(thumb?.84f:.76f));
                        centers.Add(.0009f*Mathf.Sin(q*Mathf.PI)-.001f*q);
                        zs.Add(q*length);
                        float weight=j==0?.46f:j==1?.22f:0f;
                        if(q>.70f && k+1<chain.Count){from=boneIndex[chain[k+1]];weight=Mathf.Lerp(0,.39f,Mathf.InverseLerp(.70f,1,q));}
                        maps.Add((ix,q*length,from,weight,k==0 && q<.76f?3:4));
                    }
                }
                Loft(zs.ToArray(),xs.ToArray(),ys.ToArray(),centers.ToArray(),
                     (r,p)=>rest[maps[r].b].MultiplyPoint3x4(p),
                     (r,t,j)=>new BoneWeight{boneIndex0=maps[r].b,boneIndex1=maps[r].from,weight0=1-maps[r].influence,weight1=maps[r].influence},
                     r=>maps[r].slot,digit*.61f);
            }
            var mesh=new Mesh{name="Анатомическая перчатка "+side,indexFormat=IndexFormat.UInt32};
            mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetIndices(indices,MeshTopology.Triangles,0);mesh.boneWeights=boneWeights.ToArray();mesh.bindposes=bind;
            mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            var existing=Persist(mesh,"Hand_"+side);
            foreach(var r in hand.wrist.GetComponentsInChildren<MeshRenderer>(true))r.enabled=false;
            var skinned=new GameObject("Кожаная перчатка и пальцы [02]").AddComponent<SkinnedMeshRenderer>();
            skinned.transform.SetParent(hand.wrist,false);skinned.rootBone=hand.wrist;skinned.bones=bones;
            skinned.sharedMaterial=mat;skinned.sharedMesh=existing;skinned.localBounds=new Bounds(Vector3.forward*.07f,Vector3.one*.38f);
        }

        static Vector2 Atlas(Vector2 v,int s)
        {
            return new Vector2((512*(s%4)+8+Mathf.Clamp01(v.x)*495)/2048f,(512*(1-s/4)+8+Mathf.Clamp01(v.y)*495)/1024f);
        }
        static void BuildLeg(HunterAvatar.Leg l,Material m,string side)
        {
            Hide(l.upper,_=>true); Hide(l.lower,_=>true); Hide(l.knee,_=>true); Hide(l.foot,_=>true);
            var waist=l.upper.parent.GetComponent<HunterAvatar>().waist;
            float legSide=side=="L"?-1:1;
            var hip=waist.TransformPoint(new Vector3(legSide*.115f,-.09f,0));
            BuildArticulatedLimb(l.upper,l.knee,l.lower,l.foot,hip,l.knee.position,l.foot.position,m,"Leg_"+side,false);
            Add(l.foot,"Кожаный сапог",m,Part("Boot"));
        }

        static void BuildArticulatedLimb(Transform upper,Transform hinge,Transform lower,Transform end,
            Vector3 start,Vector3 joint,Vector3 endpoint,Material mat,string key,bool arm)
        {
            // Match HunterAvatar.Point: positive Y goes toward the distal joint.
            // These are visual skeleton anchors only; the player's interaction transforms stay intact.
            const float arUp=.30f,arDown=.285f,legLength=.42f;
            void BindAxis(Transform node,Vector3 a,Vector3 b,float length)
            {
                var axis=b-a;
                node.SetPositionAndRotation((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,axis.normalized));
                node.localScale=new Vector3(1,axis.magnitude/length,1);
            }
            BindAxis(upper,start,joint,arm?arUp:legLength);
            BindAxis(lower,joint,endpoint,arm?arDown:legLength);
            var shape=new GameObject((arm?"Рука, цельная модель":"Брюки и голенище, цельная модель")+" [02]");
            shape.transform.SetParent(upper,false);
            var rigFrame=shape.transform;
            // Bind mesh in a world-metric frame, not under inherited rest squash.
            rigFrame.localScale=new Vector3(1,1f/Mathf.Max(.01f,upper.localScale.y),1);
            Transform[] bones={upper,hinge,lower,end};
            Matrix4x4[] bind=bones.Select(b=>b.worldToLocalMatrix*rigFrame.localToWorldMatrix).ToArray();
            var skinned=shape.AddComponent<SkinnedMeshRenderer>();
            const int around=32,rings=44;
            var v=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();var weights=new List<BoneWeight>();
            // Curves model upper and lower volumes with a narrow joint; no separate sphere at knee/elbow.
            float[] ticks=arm?new[]{0f,.075f,.18f,.31f,.43f,.50f,.60f,.70f,.81f,.94f,1f}
                              :new[]{0f,.09f,.18f,.30f,.42f,.50f,.59f,.69f,.79f,.91f,1f};
            float[] rx=arm?new[]{.064f,.078f,.070f,.060f,.054f,.051f,.048f,.047f,.041f,.034f,.031f}
                           :new[]{.096f,.104f,.104f,.092f,.079f,.071f,.073f,.069f,.065f,.060f,.057f};
            float[] ry=arm?new[]{.060f,.067f,.064f,.057f,.052f,.047f,.044f,.043f,.039f,.033f,.031f}
                           :new[]{.101f,.104f,.101f,.091f,.081f,.073f,.072f,.071f,.068f,.067f,.064f};
            int Slot(int r)=>arm?(r<=23?1:r<=34?4:3):(r<=32?2:3);
            float Radius(float[] values,float t)
            {
                for(int j=1;j<ticks.Length;j++)
                    if(t<=ticks[j])return Mathf.Lerp(values[j-1],values[j],Mathf.SmoothStep(0,1,Mathf.InverseLerp(ticks[j-1],ticks[j],t)));
                return values[values.Length-1];
            }
            var upperAxis=(joint-start).normalized;
            var lowerAxis=(endpoint-joint).normalized;
            for(int r=0;r<=rings;r++)
            {
                float t=(float)r/rings;
                var center=t<=.5f?Vector3.Lerp(start,joint,2*t):Vector3.Lerp(joint,endpoint,2*t-1);
                var axis=Vector3.Slerp(upperAxis,lowerAxis,Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.64f,t)));
                var forward=Vector3.ProjectOnPlane(upper.root.forward,axis).normalized;
                if(forward.sqrMagnitude<.25f)forward=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
                var across=Vector3.Cross(axis,forward).normalized;
                float rxv=Radius(rx,t),ryv=Radius(ry,t);
                int b0=t<=.5f?0:1,b1=t<=.5f?1:2;
                float blend=t<=.5f?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.36f,.50f,t))
                                   :Mathf.SmoothStep(0,1,Mathf.InverseLerp(.50f,.64f,t));
                if(!arm&&t>.91f){b0=2;b1=3;blend=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.91f,1,t))*.74f;}
                for(int c=0;c<=around;c++)
                {
                    float f=(float)c/around, ang=f*Mathf.PI*2;
                    float weave=Slot(r)==4?.013f:.042f;
                    float wrinkle=1+weave*(.72f*Mathf.Sin(6*ang+t*28)+.27f*Mathf.Cos(13*ang-t*40));
                    float cuff=arm?Mathf.Exp(-Mathf.Pow((t-.495f)*63,2))*.0038f:Mathf.Exp(-Mathf.Pow((t-.746f)*55,2))*.0042f;
                    Vector3 q=center+across*Mathf.Cos(ang)*(rxv+cuff)*wrinkle+forward*Mathf.Sin(ang)*(ryv+cuff)*wrinkle;
                    v.Add(rigFrame.InverseTransformPoint(q));uv.Add(Atlas(new Vector2(f,t),Slot(r)));
                    weights.Add(new BoneWeight{boneIndex0=b0,boneIndex1=b1,weight0=1-blend,weight1=blend});
                }
            }
            for(int r=0;r<rings;r++)
            for(int j=0;j<around;j++)
            {
                int a=r*(around+1)+j,b=a+1,c=b+around+1,d=a+around+1;
                if(Slot(r)!=Slot(r+1))
                {
                    int n=v.Count;
                    v.Add(v[c]);v.Add(v[d]);weights.Add(weights[c]);weights.Add(weights[d]);
                    uv.Add(Atlas(new Vector2((j+1f)/around,(r+1f)/rings),Slot(r)));
                    uv.Add(Atlas(new Vector2((float)j/around,(r+1f)/rings),Slot(r)));
                    c=n;d=n+1;
                }
                ix.AddRange(new[]{a,c,b,a,d,c});
            }
            var mesh=new Mesh{name=key};mesh.SetVertices(v);mesh.SetUVs(0,uv);mesh.SetIndices(ix,MeshTopology.Triangles,0);
            mesh.bindposes=bind;mesh.boneWeights=weights.ToArray();mesh.RecalculateNormals();mesh.RecalculateTangents();mesh.RecalculateBounds();
            skinned.rootBone=upper;skinned.bones=bones;
            skinned.sharedMesh=Persist(mesh,key);skinned.sharedMaterial=mat;
            skinned.localBounds=new Bounds(Vector3.up*.15f,new Vector3(.35f,.86f,.52f));
            skinned.updateWhenOffscreen=true;
        }

        static void Retint(Transform parent,Material mat,int slot)
        {
            foreach(var r in parent.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf=r.GetComponent<MeshFilter>(); if(mf==null||mf.sharedMesh==null)continue;
                if(AssetDatabase.GetAssetPath(mf.sharedMesh).StartsWith(Dir+"/Geometry/",StringComparison.Ordinal))continue;
                string key=mf.sharedMesh.name;
                if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mf.sharedMesh,out string guid,out long id))key=guid+"_"+id;
                key=string.Concat(key.Select(c=>char.IsLetterOrDigit(c)||c=='_'?c:'_' ));
                string file="Recolored_"+slot+"_"+key;
                Mesh inst=Object.Instantiate(mf.sharedMesh);
                inst.uv=inst.uv.Select(v=>Atlas(v,slot)).ToArray();
                mf.sharedMesh=Persist(inst,file);
                r.sharedMaterial=mat;
            }
        }
        static Mesh Part(string n)
        {
            var mesh=AssetDatabase.LoadAllAssetsAtPath(Dir+"/"+n+".obj").OfType<Mesh>().FirstOrDefault();
            if(mesh==null || mesh.vertexCount<6)throw new InvalidOperationException("Missing OBJ mesh: "+n);
            return mesh;
        }
        static MeshRenderer Add(Transform parent,string label,Material mat,params Mesh[] source)
        {
            var go=new GameObject(label+" [02]");go.transform.SetParent(parent,false);
            var mf=go.AddComponent<MeshFilter>(); var mr=go.AddComponent<MeshRenderer>();
            var combinations=source.Select(m=>new CombineInstance{mesh=m,transform=Matrix4x4.identity}).ToArray();
            var result=new Mesh{name=label,indexFormat=IndexFormat.UInt32};
            result.CombineMeshes(combinations,true,true);
            result.RecalculateBounds();
            result.RecalculateTangents();
            string stem=string.Join("_",source.Select(x=>System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(x))));
            mf.sharedMesh=Persist(result,stem);
            mr.sharedMaterial=mat;return mr;
        }
        static Mesh Persist(Mesh mesh,string stem)
        {
            string path=Dir+"/Geometry/"+stem+".asset";
            var prior=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(prior!=null){EditorUtility.CopySerialized(mesh,prior);Object.DestroyImmediate(mesh);EditorUtility.SetDirty(prior);return prior;}
            AssetDatabase.CreateAsset(mesh,path);return mesh;
        }
    }
}




