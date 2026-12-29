using System;
using System.Collections.Generic;
using UnityEngine;
using Podz;

public partial class MonsterPreviewGallery : MonoBehaviour
{
    static MonsterPreviewGallery factory;
    readonly Dictionary<MonsterKind,ModelPlaytestBones> templates=new Dictionary<MonsterKind,ModelPlaytestBones>();
    readonly Dictionary<string,Material> materials=new Dictionary<string,Material>();
    readonly List<Transform> limbs=new List<Transform>();
    readonly List<Mesh> merged=new List<Mesh>();
    // Prepared models share immutable meshes. Weak keys and values do not keep an old floor loaded.
    const string PreparedRoot="PreparedVisuals/";
    static readonly Dictionary<MonsterKind,WeakReference<GameObject>> prepared=new Dictionary<MonsterKind,WeakReference<GameObject>>();
    static readonly HashSet<MonsterKind> warnedFallback=new HashSet<MonsterKind>();
    static System.Runtime.CompilerServices.ConditionalWeakTable<Mesh,WeakReference<NeckRestData>> neckRest=new System.Runtime.CompilerServices.ConditionalWeakTable<Mesh,WeakReference<NeckRestData>>();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetVisualCaches(){factory=null;prepared.Clear();warnedFallback.Clear();neckRest=new System.Runtime.CompilerServices.ConditionalWeakTable<Mesh,WeakReference<NeckRestData>>();}

    internal sealed class NeckRestData
    {
        readonly Vector3[] positions,normals;
        internal NeckRestData(Mesh source)
        {
            positions=source.vertices;
            normals=source.normals;
        }
        internal int VertexCount=>positions.Length;
        internal int NormalCount=>normals.Length;
        internal Vector3 Position(int i)=>positions[i];
        internal Vector3 Normal(int i)=>normals[i];
    }

    internal static NeckRestData GetNeckRest(Mesh source)
    {
        // Only the authored template is a cache key, never the mutable instance.
        if(neckRest.TryGetValue(source,out var weak)&&weak.TryGetTarget(out var rest))
            return rest;
        rest=new NeckRestData(source);
        neckRest.Remove(source);neckRest.Add(source,new WeakReference<NeckRestData>(rest));
        return rest;
    }
    Mesh Orb,Box,Spike;
    Transform body,head,tail,jaw,weapon,host;
    Material packed, dragonReference, basiliskReference;
    Texture2D detail;
    bool compact=true;
    int index,modelsRenderers,modelTriangles;

    public static ModelPlaytestBones Make(MonsterKind kind,Transform parent)
    {
        bool authoring=false;
#if UNITY_EDITOR
        authoring=UnityEditor.SessionState.GetBool("Podz.CapturePreparedMonsterVisuals",false);
#endif
        if(!authoring)
        {
            GameObject prefab=null;
            if(!prepared.TryGetValue(kind,out var weak)||!weak.TryGetTarget(out prefab)||prefab==null)
            {
                prefab=Resources.Load<GameObject>(PreparedRoot+kind);
                if(prefab!=null){prepared[kind]=new WeakReference<GameObject>(prefab);Debug.Log("[Prepared monster visual] Asset loaded: "+kind);}
            }
            if(prefab!=null&&prefab.TryGetComponent<ModelPlaytestBones>(out var saved))
            {
                var instance=Instantiate(saved,parent,false);
                instance.name="Stand Visual "+kind+"(Clone)";
                return instance;
            }
            if(warnedFallback.Add(kind))Debug.LogWarning("[Prepared monster visual] Missing template: "+kind+"; protected legacy generation used.");
        }
        if(factory==null)
        {
            var n=new GameObject("Local Model Playtest Geometry Library");
            DontDestroyOnLoad(n);
            factory=n.AddComponent<MonsterPreviewGallery>();
            factory.Setup();
        }
        var rig=factory.Template(kind);
        if(rig==null)return null;
        return Instantiate(rig,parent,false);
    }
    void Setup()
    {
        var shader=Resources.Load<Shader>("PodzStandVisualURP");
        if(shader==null)shader=Shader.Find("Podz/Stand Visual URP");
        if(shader==null||!shader.isSupported)return;
        packed=new Material(shader){name="Local model playtest atlas"};
        detail=WearTex();packed.SetTexture("_Detail",detail);
        dragonReference=new Material(packed){name="Dragon • approved scarlet, URP"};
        dragonReference.SetFloat("_ReferenceStyle",1);
        basiliskReference=new Material(packed){name="Basilisk • approved featherwork, URP"};
        basiliskReference.SetFloat("_ReferenceStyle",2);
        Orb=Primitive(PrimitiveType.Sphere);Box=Primitive(PrimitiveType.Cube);Spike=MakeSpike();
        host=Joint(transform,"Inactive geometry templates",Vector3.zero);host.gameObject.SetActive(false);
    }
    ModelPlaytestBones Template(MonsterKind kind)
    {
        if(host==null)return null;
        if(templates.TryGetValue(kind,out var found))return found;
        limbs.Clear();mKnees.Clear();mGrips.Clear();
        head=tail=jaw=weapon=null;DThroat=null;MUnderside=null;
        index=kind==MonsterKind.Armor?0:kind==MonsterKind.Dragon?1:kind==MonsterKind.Mimic?2:3;
        body=Joint(host,"Generate "+kind,Vector3.zero);
        if(kind==MonsterKind.Armor){BuildArmor();AddKnightDetail();}
        else if(kind==MonsterKind.Dragon)BuildDragon();
        else if(kind==MonsterKind.Mimic)BuildMimic();
        else BuildBasilisk();
        var anchors=new HashSet<Transform>(limbs) {body,head,tail,jaw,weapon,DThroat,MUnderside};
        foreach(var t in mKnees)anchors.Add(t);
        foreach(var t in mGrips)anchors.Add(t);
        foreach(var t in body.GetComponentsInChildren<Transform>(true))
            if(t.name.Contains("K_LeftKnee")||t.name.Contains("K_RightKnee")||t.name.Contains("Elbow")||
                t.name.Contains("K_LeftGauntlet")||t.name.Contains("K_RightGauntlet")||
                t.name=="B_LeftKnee"||t.name=="B_RightKnee"||t.name=="B_LeftFoot"||t.name=="B_RightFoot"||
                t.name.Contains("skull")||t.name.Contains("Skull")) anchors.Add(t);
        if(kind==MonsterKind.Dragon) foreach(var r in body.GetComponentsInChildren<MeshRenderer>(true)) if(r.name=="Single reversed pale weak scute")r.enabled=false;
        var baseMaterial=packed;
        try
        {
            if(kind==MonsterKind.Dragon)packed=dragonReference;
            else if(kind==MonsterKind.Basilisk)packed=basiliskReference;
            Pack(anchors);
        }
        finally {packed=baseMaterial;}
        var required=new HashSet<Transform>();
        foreach(var t in anchors)for(var p=t;p!=null&&p!=host;p=p.parent)required.Add(p);
        foreach(var r in body.GetComponentsInChildren<MeshRenderer>(true))if(r.enabled)
            for(var p=r.transform;p!=null&&p!=host;p=p.parent)required.Add(p);
        var map=new Dictionary<Transform,Transform>();
        var clean=Clean(body,host,required,map);
        clean.name="Stand Visual "+kind;
        var rig=clean.gameObject.AddComponent<ModelPlaytestBones>();
        Transform Get(Transform x)=>x!=null&&map.TryGetValue(x,out var t)?t:null;
        rig.Head=Get(head);rig.Tail=Get(tail);rig.Jaw=Get(jaw);rig.Weapon=Get(weapon);
        rig.Throat=Get(DThroat);rig.Under=Get(MUnderside);
        rig.Skull=jaw!=null?Get(jaw.parent):null;
        rig.Limbs=limbs.ConvertAll(Get).ToArray();rig.Knees=mKnees.ConvertAll(Get).ToArray();rig.Grips=mGrips.ConvertAll(Get).ToArray();
        foreach(var mesh in body.GetComponentsInChildren<MeshFilter>(true))
        {
            if(mesh.sharedMesh!=null && mesh.sharedMesh!=Orb && mesh.sharedMesh!=Box && mesh.sharedMesh!=Spike &&
               !merged.Contains(mesh.sharedMesh) && mesh.TryGetComponent<MeshRenderer>(out var draw)&&!draw.enabled)
                Destroy(mesh.sharedMesh);
        }
        Destroy(body.gameObject);
        templates[kind]=rig;
        return rig;
    }
    Transform Clean(Transform src,Transform parent,HashSet<Transform> retained,Dictionary<Transform,Transform> map)
    {
        var n=Joint(parent,src.name,src.localPosition);
        n.localScale=src.localScale;n.localRotation=src.localRotation;map.Add(src,n);
        var mr=src.GetComponent<MeshRenderer>();
        var mf=src.GetComponent<MeshFilter>();
        if(mr!=null && mr.enabled && mf!=null)
        {
            n.gameObject.AddComponent<MeshFilter>().sharedMesh=mf.sharedMesh;
            n.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mr.sharedMaterials;
        }
        foreach(Transform child in src)if(retained.Contains(child))Clean(child,n,retained,map);
        return n;
    }

    Mesh Primitive(PrimitiveType p)
    {
        GameObject temp=GameObject.CreatePrimitive(p);
        Mesh mesh=temp.GetComponent<MeshFilter>().sharedMesh;
        temp.SetActive(false); Destroy(temp); return mesh;
    }
    Mesh MakeSpike()
    {
        const int n=8; var vertices=new List<Vector3>(); var indices=new List<int>();
        for(int i=0;i<n;i++)
        {
            float a=2*Mathf.PI*i/n,b=2*Mathf.PI*(i+1)/n;
            var p=new Vector3(.5f*Mathf.Cos(a),-.5f,.5f*Mathf.Sin(a));
            var q=new Vector3(.5f*Mathf.Cos(b),-.5f,.5f*Mathf.Sin(b));
            int k=vertices.Count;
            vertices.Add(p); vertices.Add(Vector3.up*.5f); vertices.Add(q);
            vertices.Add(p); vertices.Add(q); vertices.Add(Vector3.down*.5f);
            for(int j=0;j<6;j++) indices.Add(k+j);
        }
        var result=new Mesh{name="Chiseled point",vertices=vertices.ToArray(),triangles=indices.ToArray()};
        result.RecalculateNormals(); return result;
    }
    Material Mat(string hex,float metal=0,float glow=0)
    {
        string key=hex+":"+metal+":"+glow;
        if(materials.TryGetValue(key,out var existing)) return existing;
        ColorUtility.TryParseHtmlString("#"+hex.TrimStart('#'),out var col);
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.color=col; m.SetFloat("_Metallic",metal); m.SetFloat("_Smoothness",metal>.25f?.36f:.17f);
        if(glow>0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor",col*glow); }
        materials.Add(key,m); return m;
    }
    Transform Joint(Transform parent,string name,Vector3 point)
    {
        var n=new GameObject(name).transform; n.SetParent(parent,false); n.localPosition=point; return n;
    }
    Transform Part(Transform parent,string name,Mesh mesh,Vector3 position,Vector3 scale,Material material,Vector3 rotation=default)
    {
        var n=Joint(parent,name,position); n.localScale=scale; n.localRotation=Quaternion.Euler(rotation);
        n.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
        n.gameObject.AddComponent<MeshRenderer>().sharedMaterial=material; return n;
    }
    Transform Limb(Transform parent,string name,Vector3 a,Vector3 b,float width,Material mat,Mesh shape=null)
    {
        var n=Joint(parent,name,a); var d=b-a; n.localRotation=Quaternion.FromToRotation(Vector3.up,d.normalized);
        Part(n,name+" — mesh",shape!=null?shape:Orb,Vector3.up*d.magnitude*.5f,new Vector3(width,d.magnitude,width),mat);
        return n;
    }

}