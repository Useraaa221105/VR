
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Podz.EditorTools
{
    internal static class HunterHands02Detail
    {
        const string Dir="Assets/Game/Resources/Hunter/MedievalHunter02/Wardrobe";
        const string Prefab="Assets/Game/Resources/Hunter/HunterAvatar.prefab";
        public const string Menu="Podz/Редактирование игры/Применить анатомические кисти охотника №2";
        [MenuItem(Menu)]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Keep Unity idle and Play off for authoring.");
            var main=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if(main.isDirty)throw new InvalidOperationException("Leave the user's scene edits untouched.");
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new InvalidOperationException("No URP Lit.");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Dir+"/HunterHandV2.mat");
            if(mat==null){mat=new Material(shader){name="Перчатки охотника — кожа, шов, пальцы"};AssetDatabase.CreateAsset(mat,Dir+"/HunterHandV2.mat");}
            Texture2D Texture(string name,TextureImporterType type,bool srgb)
            {
                string p=Dir+"/"+name+".png";
                var ti=(TextureImporter)AssetImporter.GetAtPath(p);
                if(ti==null)throw new IOException(p);
                bool update=ti.textureType!=type||ti.sRGBTexture!=srgb||ti.maxTextureSize!=1024||!ti.mipmapEnabled||ti.wrapMode!=TextureWrapMode.Clamp;
                ti.textureType=type;ti.sRGBTexture=srgb;ti.maxTextureSize=1024;ti.mipmapEnabled=true;ti.wrapMode=TextureWrapMode.Clamp;
                if(update)ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            mat.SetTexture("_BaseMap",Texture("HunterHandV2_Base",TextureImporterType.Default,true));
            mat.SetTexture("_BumpMap",Texture("HunterHandV2_Normal",TextureImporterType.NormalMap,false));
            mat.EnableKeyword("_NORMALMAP");mat.SetFloat("_BumpScale",.43f);mat.SetFloat("_Smoothness",.27f);mat.SetFloat("_Cull",0);
            EditorUtility.SetDirty(mat);
            var pb=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var a=pb.GetComponent<HunterAvatar>();
                if(a==null || !a.HasPoseBindings)throw new InvalidOperationException("No established avatar bindings.");
                var homes=a.sockets.Select(s=>s.mount).ToArray();
                var packMount=a.packMount;
                var packVisual=a.packVisual;
                var api=(a.left.wrist,a.right.wrist,a.left.palm,a.right.palm);
                void ApplyHand(HunterAvatar.Hand h, bool mirror, string path)
                {
                    var r=h.wrist.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(m=>m.gameObject.name=="Кожаная перчатка и пальцы [02]");
                    var bones=new[]{h.palm}.Concat(h.fingerBones).Append(h.lower).Append(h.wrist).ToArray();
                    // The project's thumb uses two authored joints. Its distal two donor influences
                    // are merged into that second joint, never invent a control or move a tracker.
                    int[] ordered=new int[16];ordered[0]=0;
                    for(int i=1;i<=15;i++)
                    {
                        int digit=(i-1)/3+1,part=(i-1)%3+1;
                        string name="Палец "+digit+" сустав "+part;
                        var b=Array.FindIndex(bones,x=>x!=null&&x.name==name);
                        if(b<0 && digit==1&&part==3)b=Array.FindIndex(bones,x=>x!=null&&x.name=="Палец 1 сустав 2");
                        if(b<0)throw new InvalidOperationException("Missing authored measure: "+name);
                        ordered[i]=b;
                    }
                    for(int i=0;i<bones.Length;i++)if(bones[i]==null)bones[i]=h.palm;
                    using var sr=new BinaryReader(File.OpenRead(Dir+"/HunterHandV2.bytes"));
                    if(sr.ReadInt32()!=0x32444e48)throw new InvalidDataException("Unexpected hand format.");
                    int len=sr.ReadInt32(),nidx=sr.ReadInt32();
                    if(len<100||len>10000||nidx<=0||nidx>60000||nidx%3!=0)throw new InvalidDataException("Invalid hand geometry size.");
                    var p=new Vector3[len];var n=new Vector3[len];var u=new Vector2[len];var bw=new BoneWeight[len];
                    float side=mirror?-1:1;
                    for(int i=0;i<len;i++)
                    {
                        p[i]=new Vector3(side*sr.ReadSingle(),sr.ReadSingle(),sr.ReadSingle());
                        n[i]=new Vector3(side*sr.ReadSingle(),sr.ReadSingle(),sr.ReadSingle());
                        u[i]=new Vector2(sr.ReadSingle(),1-sr.ReadSingle());
                        int b0=ordered[sr.ReadInt32()],b1=ordered[sr.ReadInt32()],b2=ordered[sr.ReadInt32()],b3=ordered[sr.ReadInt32()];
                        float w0=sr.ReadSingle(),w1=sr.ReadSingle(),w2=sr.ReadSingle(),w3=sr.ReadSingle();
                        if(b1==b0){w0+=w1;w1=0;} if(b2==b0){w0+=w2;w2=0;} else if(b2==b1){w1+=w2;w2=0;}
                        if(b3==b0){w0+=w3;w3=0;} else if(b3==b1){w1+=w3;w3=0;} else if(b3==b2){w2+=w3;w3=0;}
                        if(w1<w2){(w1,w2)=(w2,w1);(b1,b2)=(b2,b1);} if(w2<w3){(w2,w3)=(w3,w2);(b2,b3)=(b3,b2);}
                        if(w1<w2){(w1,w2)=(w2,w1);(b1,b2)=(b2,b1);} if(w0<w1){(w0,w1)=(w1,w0);(b0,b1)=(b1,b0);}
                        bw[i]=new BoneWeight{boneIndex0=b0,boneIndex1=b1,boneIndex2=b2,boneIndex3=b3,weight0=w0,weight1=w1,weight2=w2,weight3=w3};
                    }
                    int[] ix=new int[nidx];for(int i=0;i<nidx;i+=3)
                    {
                        int q=sr.ReadInt32(),s=sr.ReadInt32(),t=sr.ReadInt32();
                        ix[i]=q;ix[i+1]=mirror?t:s;ix[i+2]=mirror?s:t;
                    }
                    if(sr.BaseStream.Position!=sr.BaseStream.Length)throw new InvalidDataException("Unexpected hand asset trailer.");
                    var pv=p.ToList();var pn=n.ToList();var uv=u.ToList();var pw=bw.ToList();var triangles=ix.ToList();
                    BuildCuff(h,bones.Length-2,bones.Length-1,pv,pn,uv,pw,triangles);
                    var m=new Mesh{name="Анатомическая кожа, манжета и кисть "+path};
                    m.SetVertices(pv);m.SetNormals(pn);m.SetUVs(0,uv);m.SetIndices(triangles,MeshTopology.Triangles,0);m.boneWeights=pw.ToArray();
                    m.bindposes=bones.Select(b=>b.worldToLocalMatrix*h.wrist.localToWorldMatrix).ToArray();
                    m.RecalculateBounds();m.RecalculateTangents();
                    var old=Persist(m,Dir+"/Geometry/HunterAnatomicalHand_"+path+".asset");
                    r.bones=bones;r.rootBone=h.wrist;r.sharedMesh=old;r.sharedMaterial=mat;r.quality=SkinQuality.Bone4;
                    r.localBounds=new Bounds(Vector3.forward*.048f,new Vector3(.26f,.18f,.31f));r.updateWhenOffscreen=false;
                }
                ApplyHand(a.left,false,"L");ApplyHand(a.right,true,"R");
                SculptNeck(a);
                if(api!=(a.left.wrist,a.right.wrist,a.left.palm,a.right.palm)||!homes.SequenceEqual(a.sockets.Select(s=>s.mount))||packMount!=a.packMount||packVisual!=a.packVisual)
                    throw new InvalidOperationException("Protected pose or equipment changed.");
                if(PrefabUtility.SaveAsPrefabAsset(pb,Prefab)==null)throw new IOException(Prefab);
            }
            finally{PrefabUtility.UnloadPrefabContents(pb);}
            AssetDatabase.SaveAssets();
            Debug.Log("Anatomical Hunter 02 hands and continuous lower-neck sculpts applied without changing tracked bones.");
        }

        /// <summary>Two-bone fitted glove gauntlet; overlaps both original visual edges.</summary>
        static void BuildCuff(HunterAvatar.Hand h,int forearmIndex,int handIndex,
            List<Vector3> pos,List<Vector3> normal,List<Vector2> tex,List<BoneWeight> weights,List<int> indices)
        {
            const int ringCount=18,around=32;
            var back=h.lower.TransformPoint(Vector3.up*.1425f);
            var distal=h.wrist.TransformPoint(Vector3.forward*.009f);
            var axis=h.lower.up.normalized;
            var start=back-axis*.074f;
            var controlA=start+axis*.045f;
            var controlB=distal-h.wrist.forward*.034f;
            var baseIndex=pos.Count;
            Vector3 local(Vector3 p)=>h.wrist.InverseTransformPoint(p);
            Vector3 orient(Vector3 v)=>h.wrist.InverseTransformDirection(v).normalized;
            var rz=new[]{.042f,.044f,.039f,.034f,.037f,.034f,.030f};
            var ry=new[]{.038f,.039f,.035f,.030f,.031f,.029f,.024f};
            float Radius(float[] fitting,float t)
            {
                float ix=t*(fitting.Length-1);
                int i=Mathf.Min(fitting.Length-2,Mathf.FloorToInt(ix));
                return Mathf.Lerp(fitting[i],fitting[i+1],Mathf.SmoothStep(0,1,ix-i));
            }
            for(int q=0;q<=ringCount;q++)
            {
                float t=q/(float)ringCount,s=1-t;
                var c=s*s*s*start+3*s*s*t*controlA+3*s*t*t*controlB+t*t*t*distal;
                var d=(s*s*(controlA-start)+2*s*t*(controlB-controlA)+t*t*(distal-controlB)).normalized;
                if(d.sqrMagnitude<.5f)d=axis;
                var right=Vector3.ProjectOnPlane(h.wrist.right,d).normalized;
                if(right.sqrMagnitude<.3f)right=Vector3.ProjectOnPlane(h.lower.right,d).normalized;
                if(right.sqrMagnitude<.3f)right=Vector3.ProjectOnPlane(Vector3.up,d).normalized;
                var up=Vector3.Cross(d,right).normalized;
                float rr=Radius(rz,t),ru=Radius(ry,t);
                // Subtle raised, rounded welt bands, not an exposed collar or hard cap.
                float welt=.0022f*Mathf.Exp(-280*Mathf.Pow(t-.67f,2))+.0015f*Mathf.Exp(-380*Mathf.Pow(t-.92f,2));
                float a=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.21f,.90f,t));
                var w=a>.5f?new BoneWeight{boneIndex0=handIndex,boneIndex1=forearmIndex,weight0=a,weight1=1-a}:
                    new BoneWeight{boneIndex0=forearmIndex,boneIndex1=handIndex,weight0=1-a,weight1=a};
                for(int j=0;j<=around;j++)
                {
                    float f=j/(float)around,u=f*Mathf.PI*2;
                    float x=Mathf.Cos(u),y=Mathf.Sin(u);
                    pos.Add(local(c+x*right*(rr+welt)+y*up*(ru+welt)));
                    normal.Add(orient(right*x/(rr+welt)+up*y/(ru+welt)));
                    tex.Add(new Vector2(f,1-Mathf.Lerp(.069f,.205f,t)));
                    weights.Add(w);
                }
            }
            for(int q=0;q<ringCount;q++)
                for(int j=0;j<around;j++)
                {
                    int a=baseIndex+q*(around+1)+j,b=a+1,c=b+around+1,d=a+around+1;
                    indices.AddRange(new[]{a,b,c,a,c,d});
                }
            // Opaque leather ends sink inside the adjacent meshes and hide open back-faces.
            int backCenter=pos.Count;pos.Add(local(start));normal.Add(orient(-axis));tex.Add(new Vector2(.5f,.87f));
            weights.Add(new BoneWeight{boneIndex0=forearmIndex,weight0=1});
            int frontCenter=pos.Count;pos.Add(local(distal));normal.Add(orient(h.wrist.forward));tex.Add(new Vector2(.5f,.79f));
            weights.Add(new BoneWeight{boneIndex0=handIndex,weight0=1});
            for(int j=0;j<around;j++)
            {
                int a=baseIndex+j,b=baseIndex+ringCount*(around+1)+j;
                indices.AddRange(new[]{backCenter,a+1,a,frontCenter,b,b+1});
            }
        }

        static void SculptNeck(HunterAvatar a)
        {
            var h=a.head.GetComponentsInChildren<MeshRenderer>(true).Single(r=>r.gameObject.name=="Лицо, глаза и волосы [02PBR]");
            var f=h.GetComponent<MeshFilter>();
            if(f==null||f.sharedMesh==null)throw new InvalidOperationException("Coherent head mesh missing.");
            var source=f.sharedMesh;
            var inst=Object.Instantiate(source);
            var v=inst.vertices;
            for(int i=0;i<v.Length;i++)
            {
                var x=v[i];
                float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.038f,-.085f,x.y));
                x.y-=.036f*t;
                x.x*=1-.12f*t;
                x.z=Mathf.Lerp(x.z,-.004f,.18f*t);
                v[i]=x;
            }
            inst.vertices=v;
            inst.RecalculateBounds();
            // The head remains a first-person excluded visual. Lower vertices blend toward chest to avoid a rigid
            // opening at the throat when the actual headset tilts or the player crouches.
            var bw=new BoneWeight[v.Length];
            for(int i=0;i<v.Length;i++)
            {
                float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(-.058f,-.114f,v[i].y))*.87f;
                bw[i]=new BoneWeight{boneIndex0=0,boneIndex1=1,weight0=1-t,weight1=t};
            }
            inst.bindposes=new[]{a.head.worldToLocalMatrix*h.transform.localToWorldMatrix,a.chest.worldToLocalMatrix*h.transform.localToWorldMatrix};
            inst.boneWeights=bw;
            var old=Persist(inst,Dir+"/Geometry/HunterHeadContinuousNeck.asset");
            var child=h.transform.Find("Непрерывная шея");
            if(child==null)
            {
                child=new GameObject("Непрерывная шея").transform;
                child.SetParent(h.transform,false);
            }
            var skinned=child.GetComponent<SkinnedMeshRenderer>();
            if(skinned==null)skinned=child.gameObject.AddComponent<SkinnedMeshRenderer>();
            skinned.bones=new[]{a.head,a.chest};skinned.rootBone=a.head;
            skinned.sharedMesh=old;skinned.sharedMaterial=h.sharedMaterial;skinned.quality=SkinQuality.Bone2;
            skinned.localBounds=new Bounds(old.bounds.center,old.bounds.size*1.25f+Vector3.one*.030f);
            skinned.updateWhenOffscreen=true;
            h.enabled=false;
            foreach(Transform c in a.neck)
                if(c.name.EndsWith(" [02]")&&c.TryGetComponent<Renderer>(out var r))r.enabled=false;
        }
        static Mesh Persist(Mesh m,string path)
        {
            var found=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if(found==null){AssetDatabase.CreateAsset(m,path);return m;}
            EditorUtility.CopySerialized(m,found);Object.DestroyImmediate(m);EditorUtility.SetDirty(found);return found;
        }
    }
}


