
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz.EditorTools
{
    internal static class HunterWardrobe02Author
    {
        const string Dir="Assets/Game/Resources/Hunter/MedievalHunter02";
        const string Ward=Dir+"/Wardrobe";
        

        struct Map
        {
            public Vector3 src,dst,unit;
            public Quaternion rotation;
            public float scale;
            public Vector3 Position(Vector3 p)
            {
                var off=p-src;
                off+=unit*Vector3.Dot(off,unit)*(scale-1);
                return dst+rotation*off;
            }
        }
        [MenuItem("Podz/Редактирование игры/Применить детализированный костюм охотника №2")]
        public static void Apply()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Switch off Play before authoring a visual-only outfit.");
            string skill=Dir.Substring(0,Dir.LastIndexOf('/'))+"/HunterAvatar.prefab";
            string save=Ward+"/Geometry";
            if(!AssetDatabase.IsValidFolder(save)) AssetDatabase.CreateFolder(Ward,"Geometry");
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)throw new InvalidOperationException("URP Lit wasn't found.");
            var mat=AssetDatabase.LoadAssetAtPath<Material>(Ward+"/HunterWardrobe.material.mat");
            if(mat==null){mat=new Material(shader){name="Охотник №2 — шерсть, кожа, металл"};AssetDatabase.CreateAsset(mat,Ward+"/HunterWardrobe.material.mat");}
            Texture2D Texture(string name,TextureImporterType type,bool srgb)
            {
                string p=Ward+"/"+name+".png";
                var ti=(TextureImporter)AssetImporter.GetAtPath(p);
                if(ti==null)throw new IOException(p);
                bool changed=ti.textureType!=type||ti.sRGBTexture!=srgb||ti.maxTextureSize!=2048||!ti.mipmapEnabled||ti.wrapMode!=TextureWrapMode.Clamp;
                ti.textureType=type;ti.sRGBTexture=srgb;ti.maxTextureSize=2048;ti.mipmapEnabled=true;ti.wrapMode=TextureWrapMode.Clamp;
                if(changed)ti.SaveAndReimport();
                return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            }
            mat.SetTexture("_BaseMap",Texture("HunterWardrobe_Base",TextureImporterType.Default,true));
            mat.SetTexture("_BumpMap",Texture("HunterWardrobe_Normal",TextureImporterType.NormalMap,false));
            mat.SetTexture("_MetallicGlossMap",Texture("HunterWardrobe_Surface",TextureImporterType.Default,false));
            mat.EnableKeyword("_NORMALMAP");mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness",.72f);mat.SetFloat("_Metallic",1f);
            mat.SetFloat("_BumpScale",.48f);mat.SetFloat("_Cull",0);
            EditorUtility.SetDirty(mat);
            var pb=PrefabUtility.LoadPrefabContents(skill);
            try
            {
                var a=pb.GetComponent<HunterAvatar>();
                if(a==null || !a.HasPoseBindings)throw new InvalidOperationException("Existing VR pose bindings required.");
                var homes=a.sockets.Select(s=>s.mount).ToArray();
                var packMount=a.packMount;
                var packVisual=a.packVisual;
                var colliders=a.GetComponentsInChildren<Collider>(true);
                foreach(var t in a.GetComponentsInChildren<Transform>(true).Where(t=>t.name.EndsWith(" [02PBR]")).ToArray())
                    if(t!=null) UnityEngine.Object.DestroyImmediate(t.gameObject);
                void HideDirect(Transform t,Func<string,bool> rule)
                {
                    foreach(Transform c in t)
                        if(rule(c.name) && c.TryGetComponent<Renderer>(out var r))r.enabled=false;
                }
                HideDirect(a.chest,n=>n.EndsWith(" [02]") || n=="Наплечник"  || n=="Застёжка");
                HideDirect(a.midriff,n=>true);
                string headAsset=Ward+"/HunterNaturalHead.obj";
                if(AssetImporter.GetAtPath(headAsset) is ModelImporter hi)
                {
                    bool changed=hi.materialImportMode!=ModelImporterMaterialImportMode.None||hi.importNormals!=ModelImporterNormals.Import||
                        hi.importTangents!=ModelImporterTangents.CalculateMikk||!hi.isReadable;
                    hi.materialImportMode=ModelImporterMaterialImportMode.None;
                    hi.importNormals=ModelImporterNormals.Import;hi.importTangents=ModelImporterTangents.CalculateMikk;hi.isReadable=true;
                    if(changed)hi.SaveAndReimport();
                    var headMesh=AssetDatabase.LoadAllAssetsAtPath(headAsset).OfType<Mesh>().FirstOrDefault();
                    if(headMesh==null)throw new IOException(headAsset);
                    var headMat=AssetDatabase.LoadAssetAtPath<Material>(Ward+"/HunterNaturalHead.mat");
                    if(headMat==null)
                    {
                        headMat=new Material(shader){name="Охотник №2 — глаза, лицо и волосы"};
                        AssetDatabase.CreateAsset(headMat,Ward+"/HunterNaturalHead.mat");
                    }
                    headMat.SetTexture("_BaseMap",Texture("HunterNaturalHead_Base",TextureImporterType.Default,true));
                    headMat.SetTexture("_BumpMap",Texture("HunterNaturalHead_Normal",TextureImporterType.NormalMap,false));
                    headMat.SetFloat("_BumpScale",.43f);headMat.SetFloat("_Smoothness",.27f);headMat.SetFloat("_Cull",0);
                    headMat.EnableKeyword("_NORMALMAP");EditorUtility.SetDirty(headMat);
                    HideDirect(a.head,n=>true);
                    var h=new GameObject("Лицо, глаза и волосы [02PBR]");
                    h.transform.SetParent(a.head,false);
                    h.transform.localPosition=new Vector3(0,-.038f,.012f);
                    h.AddComponent<MeshFilter>().sharedMesh=headMesh;
                    h.AddComponent<MeshRenderer>().sharedMaterial=headMat;
                }
                HideDirect(a.waist,n=>n.EndsWith(" [02]") || n=="Пояс" || n=="Пряжка" || n.StartsWith("Кожаная куртка") || n.StartsWith("Накладной карман"));
                foreach(var l in new[]{a.leftLeg,a.rightLeg})
                {
                    HideDirect(l.upper,n=>true);HideDirect(l.lower,n=>true);HideDirect(l.knee,n=>true);HideDirect(l.foot,n=>true);
                }
                foreach(var h in new[]{a.left,a.right})
                {
                    HideDirect(h.upper,n=>true);HideDirect(h.lower,n=>true);HideDirect(h.elbow,n=>true);
                }
                using(var sr=new BinaryReader(File.OpenRead(Ward+"/HunterWardrobe.bytes")))
                {
                    if(sr.ReadInt32()!=0x32444f50 || sr.ReadInt32()!=24)throw new InvalidDataException("Incorrect Hunter source format.");
                    Vector3 V()=>new Vector3(sr.ReadSingle(),sr.ReadSingle(),sr.ReadSingle());
                    Transform[] bones= {
                        a.waist, a.rightLeg.upper,a.rightLeg.lower,a.rightLeg.foot,a.rightLeg.foot,
                        a.leftLeg.upper,a.leftLeg.lower,a.leftLeg.foot,a.leftLeg.foot,
                        a.midriff,a.chest,a.chest,a.chest,a.right.upper,a.right.lower,a.right.wrist,
                        a.neck,a.head,a.head,a.head,a.chest,a.left.upper,a.left.lower,a.left.wrist};
                    Vector3[] source=new Vector3[24];
                    for(int i=0;i<source.Length;i++)source[i]=V();
                    var root=a.transform;
                    Vector3 L(Transform t)=>root.InverseTransformPoint(t.position);
                    Vector3 At(Transform t,Vector3 p)=>root.InverseTransformPoint(t.TransformPoint(p));
                    var dst=new Vector3[] {
                        L(a.waist), At(a.waist,new Vector3(.115f,-.09f,0)),L(a.rightLeg.knee),L(a.rightLeg.foot),
                        At(a.rightLeg.foot,new Vector3(.012f,-.03f,.105f)),At(a.waist,new Vector3(-.115f,-.09f,0)),L(a.leftLeg.knee),L(a.leftLeg.foot),
                        At(a.leftLeg.foot,new Vector3(-.012f,-.03f,.105f)),
                        Vector3.Lerp(L(a.waist),L(a.chest),.34f),Vector3.Lerp(L(a.waist),L(a.chest),.65f),L(a.chest),
                        At(a.chest,new Vector3(.04f,.13f,0)),At(a.chest,new Vector3(.205f,.16f,0)),L(a.right.elbow),L(a.right.wrist),
                        L(a.neck),L(a.head),At(a.head,new Vector3(0,.15f,0)),At(a.head,new Vector3(0,0,.135f)),
                        At(a.chest,new Vector3(-.04f,.13f,0)),At(a.chest,new Vector3(-.205f,.16f,0)),L(a.left.elbow),L(a.left.wrist)
                    };
                    int[] next={9,2,3,4,4,6,7,8,8,10,11,16,13,14,15,15,17,18,18,19,21,22,23,23};
                    var maps=new Map[24];
                    for(int i=0;i<24;i++)
                    {
                        var s=source[next[i]]-source[i];var d=dst[next[i]]-dst[i];
                        bool axial=i!=0&&i!=3&&i!=4&&i!=7&&i!=8&&i!=9&&i!=10&&i!=11&&i!=12&&i!=16&&i!=17&&i!=18&&i!=19&&i!=20&&s.sqrMagnitude>.00001f&&d.sqrMagnitude>.00001f;
                        maps[i]=new Map{src=source[i],dst=dst[i],unit=axial?s.normalized:Vector3.up,
                            rotation=axial?Quaternion.FromToRotation(s,d):Quaternion.identity,
                            scale=axial?Mathf.Clamp(d.magnitude/s.magnitude,.77f,1.30f):1};
                    }
                    // Feet visual boot toes follow the original foot anchors. Carry only the target ankle translation.
                    maps[4]=maps[3];maps[8]=maps[7];
                    for(int part=0;part<4;part++)
                    {
                        int g=sr.ReadInt32(), len=sr.ReadInt32(), count=sr.ReadInt32();
                        if(len<5||len>65000||count<3||count>120000)throw new InvalidDataException("Unexpected wardrobe section size.");
                        Transform parent=g==0?a.chest:g==1?a.waist:g==3?a.right.upper:a.left.upper;
                        string name=g==0?"Туника и оливковый капюшон":g==1?"Ноги и походные сапоги":g==3?"Рукав правый":"Рукав левый";
                        var visual=new GameObject(name+" [02PBR]");visual.transform.SetParent(parent,false);
                        Vector3[] points=new Vector3[len],normals=new Vector3[len];
                        Vector2[] uv=new Vector2[len];
                        BoneWeight[] bw=new BoneWeight[len];
                        for(int i=0;i<len;i++)
                        {
                            var p=V();var n=V();
                            uv[i]=new Vector2(sr.ReadSingle(),1-sr.ReadSingle());
                            int i0=sr.ReadInt32(),i1=sr.ReadInt32(),i2=sr.ReadInt32(),i3=sr.ReadInt32();
                            float w0=sr.ReadSingle(),w1=sr.ReadSingle(),w2=sr.ReadSingle(),w3=sr.ReadSingle();
                            float sum=w0+w1+w2+w3;
                            if(!float.IsFinite(sum)||sum<.00001f)throw new InvalidDataException("Missing costume bone weights.");
                            w0/=sum;w1/=sum;w2/=sum;w3/=sum;
                            var q=maps[i0].Position(p)*w0+maps[i1].Position(p)*w1+maps[i2].Position(p)*w2+maps[i3].Position(p)*w3;
                            var k=maps[i0].rotation*n*w0+maps[i1].rotation*n*w1+maps[i2].rotation*n*w2+maps[i3].rotation*n*w3;
                            points[i]=visual.transform.InverseTransformPoint(root.TransformPoint(q));
                            normals[i]=visual.transform.InverseTransformDirection(root.TransformDirection(k)).normalized;
                            bw[i]=new BoneWeight{boneIndex0=i0,boneIndex1=i1,boneIndex2=i2,boneIndex3=i3,weight0=w0,weight1=w1,weight2=w2,weight3=w3};
                        }
                        int[] tri=new int[count];for(int i=0;i<count;i++)tri[i]=sr.ReadInt32();
                        var temp=new Mesh{name=name,vertices=points,normals=normals,uv=uv,triangles=tri,boneWeights=bw};
                        temp.bindposes=bones.Select(b=>b.worldToLocalMatrix*visual.transform.localToWorldMatrix).ToArray();
                        temp.RecalculateBounds();temp.RecalculateTangents();
                        string file=save+"/HunterWardrobe_"+g+".asset";
                        var old=AssetDatabase.LoadAssetAtPath<Mesh>(file);
                        if(old==null){AssetDatabase.CreateAsset(temp,file);old=temp;}
                        else{EditorUtility.CopySerialized(temp,old);UnityEngine.Object.DestroyImmediate(temp);EditorUtility.SetDirty(old);}
                        var smr=visual.AddComponent<SkinnedMeshRenderer>();smr.sharedMesh=old;smr.sharedMaterial=mat;
                        smr.bones=bones;smr.rootBone=parent;smr.quality=SkinQuality.Bone4;smr.updateWhenOffscreen=true;
                        smr.localBounds=new Bounds(old.bounds.center,old.bounds.size*1.35f+Vector3.one*.08f);
                    }
                    if(sr.BaseStream.Position!=sr.BaseStream.Length)throw new InvalidDataException("Trailing data in wardrobe asset.");
                }
                if(!homes.SequenceEqual(a.sockets.Select(s=>s.mount))||!a.HasPoseBindings||packMount!=a.packMount||packVisual!=a.packVisual||!colliders.SequenceEqual(a.GetComponentsInChildren<Collider>(true)))
                    throw new InvalidOperationException("Wardrobe would disturb protected interaction bindings.");
                if(PrefabUtility.SaveAsPrefabAsset(pb,skill)==null)throw new IOException(skill);
            }
            finally{PrefabUtility.UnloadPrefabContents(pb);}
            AssetDatabase.SaveAssets();
            Debug.Log("Hunter wardobe rebuilt from optimized authored PBR donor with retargeted original skin weights.");
        }
    }
}

