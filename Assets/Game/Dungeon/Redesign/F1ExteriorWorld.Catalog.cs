using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.Security.Cryptography;
using System.Globalization;
#endif

namespace Podz
{
    internal sealed partial class F1ExteriorWorld
    {
        const string LayoutResource = "DungeonRedesign/F1ExteriorKit/F1ExteriorLayout";
        const string LayoutName = "F1ExteriorLayout";
        bool _collectModels;
        int _currentModel = -1;
        sealed class ModelPart {
            internal string Name; internal Vector3 Pivot; internal int Stage, Parent;
            internal readonly Sector Mesh = new();
        }
        readonly List<ModelPart> _modelParts = new();
        readonly Dictionary<Vector3Int,int> _looseParts = new();
        sealed class ModelScope : IDisposable {
            F1ExteriorWorld owner; readonly int previous;
            internal ModelScope(F1ExteriorWorld o,int p) {owner=o;previous=p;}
            public void Dispose(){if(owner!=null){owner._currentModel=previous;owner=null;}}
        }
        sealed class EmptyScope : IDisposable {
            internal static readonly EmptyScope Instance = new();
            public void Dispose(){}
        }

        // Authored geometry is captured by independent object scope. Nested scopes
        // become nested Prefab instances, preserving editable component pivots.
        IDisposable BeginObject(string name,Vector3 pivot)
        {
            if(!_collectModels)return EmptyScope.Instance;
            int previous=_currentModel;
            _currentModel=_modelParts.Count;
            _modelParts.Add(new ModelPart{Name=name,Pivot=pivot,Stage=_stage,Parent=previous});
            return new ModelScope(this,previous);
        }

        int ExteriorRole(Color c)
        {
            if(_stage==4&&c.a>=.475f&&c.a<.60f)return 4; // independent bioluminescent material
            if(_stage!=3)return 0;
            if(c.a>.625f&&c.a<.675f)return 1; // lake / upper running water
            if(c.a>=.675f&&c.a<.755f)return 2; // waterfall sheets
            if(c.a>=.755f&&c.a<.875f)return 3; // foam / spray
            return 0;
        }
        void EmitTriangle(Vector3 a,Vector3 b,Vector3 c,Vector3 na,Vector3 nb,Vector3 nc,Color ca,Color cb,Color cc)
        {
            var mid=(a+b+c)/3f;
            Sector sector;
            if(_collectModels)
            {
                int index=_currentModel;
                if(index<0)
                {
                    var k=new Vector3Int(Mathf.FloorToInt(mid.x/60f),_stage,Mathf.FloorToInt(mid.z/60f));
                    if(!_looseParts.TryGetValue(k,out index))
                    {
                        index=_modelParts.Count;_looseParts[k]=index;
                        _modelParts.Add(new ModelPart {Name=$"Terrain section {k.x}_{k.z}",Pivot=new Vector3(k.x*60,0,k.z*60),Stage=_stage,Parent=-1});
                    }
                }
                sector=_modelParts[index].Mesh;
            }
            else
            {
                int layer=(_stage==0||_stage==4)&&mid.y>33f?1:0;
                bool distant=Mathf.Max(Mathf.Abs(mid.x),Mathf.Abs(mid.z))>108f;
                int role=ExteriorRole(ca);
                float cell=role==1?120f:role>=2?(distant?150f:90f):distant?108f:60f;
                var key=new Vector3Int(Mathf.FloorToInt(mid.x/cell),layer+(distant?2:0)+role*4,Mathf.FloorToInt(mid.z/cell));
                if(!_sectors.TryGetValue(key,out sector)){sector=new Sector();_sectors.Add(key,sector);}
            }
            sector.V.Add(a);sector.V.Add(b);sector.V.Add(c);
            sector.N.Add(na);sector.N.Add(nb);sector.N.Add(nc);
            sector.C.Add(ca);sector.C.Add(cb);sector.C.Add(cc);
            _triangles++;
        }

        static Bounds[] CanonicalRooms()
        {
            int[,] cells={{0,0},{0,1},{1,1},{1,2},{0,2},{-1,2},{-1,1},{-1,0}};
            int[,] sizes={{11,9},{12,11},{13,12},{13,11},{8,13},{11,12},{12,10},{11,10}};
            var rooms=new Bounds[8];
            for(int i=0;i<8;i++)rooms[i]=new Bounds(new Vector3(cells[i,0]*16,0,cells[i,1]*16),new Vector3(sizes[i,0],0,sizes[i,1]));
            return rooms;
        }
        static Vector3 Centre(Bounds[] rooms){var b=rooms[0];for(int i=1;i<rooms.Length;i++)b.Encapsulate(rooms[i]);return b.center;}
        bool MatchesCanonical()
        {
            var b=CanonicalRooms();var c=Centre(b);
            if(RoomBounds.Length!=b.Length)return false;
            for(int i=0;i<b.Length;i++){
                var actual=RoomBounds[i];var target=b[i];
                if((actual.center-(target.center-c)).sqrMagnitude>.0001f||Mathf.Abs(actual.size.x-target.size.x)>.01f||Mathf.Abs(actual.size.z-target.size.z)>.01f)return false;
            }
            return true;
        }

        bool TryUseCatalog()
        {
            if(!MatchesCanonical())return false;
            var prefab=Resources.Load<GameObject>(LayoutResource);
            if(prefab==null||prefab.name!=LayoutName||prefab.GetComponentsInChildren<Collider>(true).Length!=0)return false;
            var test= prefab.GetComponentsInChildren<MeshFilter>(true);
            if(test.Length<10||Array.Exists(test,f=>f.sharedMesh==null||!f.sharedMesh.isReadable||f.sharedMesh.subMeshCount!=1))return false;
            GameObject source=null;
            try
            {
                source=UnityEngine.Object.Instantiate(prefab,_root,false);
                source.name="F1 editable prefab instances (rendered by sectors)";
                // Prefabs keep their own root pivots and editability in the Project.
                // The runtime view combines exactly the current instance transforms.
                source.SetActive(false);
                var a=source.transform.Find("Sky aperture A");
                var b=source.transform.Find("Sky aperture B");
                var c=source.transform.Find("Sky aperture C");
                if(a==null||b==null||c==null)throw new InvalidOperationException("missing sky anchors");
                GeoSkylightPins=new[]{a.localPosition,b.localPosition,c.localPosition};
                foreach(var f in source.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m=f.sharedMesh;
                    string modelName=m.name; int stage=modelName.Contains("Fungi_")?4:modelName.Contains("Lake_")||modelName.Contains("Cascade_")||modelName.Contains("Aqueduct_Upper_Stream")?3:modelName.Contains("City-")||modelName.Contains("City_")?1:modelName.Contains("Bridge-")||modelName.Contains("Bridge_")||modelName.Contains("Aqueduct-span")||modelName.Contains("Aqueduct_span")?2:0;
                    _stage=stage;
                    var transform=_root.worldToLocalMatrix*f.transform.localToWorldMatrix;
                    var inverseTranspose=transform.inverse.transpose;
                    var verts=m.vertices;var norms=m.normals;var colors=m.colors;var idx=m.GetTriangles(0);
                    if(norms.Length!=verts.Length||colors.Length!=verts.Length)throw new InvalidOperationException("incomplete model vertex attributes");
                    for(int i=0;i<idx.Length;i+=3){
                        int ia=idx[i],ib=idx[i+1],ic=idx[i+2];
                        SmoothTri(transform.MultiplyPoint3x4(verts[ia]),transform.MultiplyPoint3x4(verts[ib]),transform.MultiplyPoint3x4(verts[ic]),
                            inverseTranspose.MultiplyVector(norms[ia]),inverseTranspose.MultiplyVector(norms[ib]),inverseTranspose.MultiplyVector(norms[ic]),
                            colors[ia],colors[ib],colors[ic]);
                    }
                    var renderer=f.GetComponent<MeshRenderer>();if(renderer!=null)renderer.enabled=false;
                }
                // RedesignView.Switch toggles child renderers globally; the source layout must remain inactive.
                source.SetActive(false);
                Debug.Log($"[F1 exterior catalog] loaded {test.Length} saved model meshes; {_triangles} tris, {_protectedSkipped} rejected protected triangles.");
                if(_triangles<1000)throw new InvalidOperationException("catalog geometry unexpectedly small"); return true;
            }catch(Exception e){
                if(source!=null)UnityEngine.Object.Destroy(source);
                _sectors.Clear();_triangles=0;_protectedSkipped=0;
                Debug.LogWarning("[F1 exterior catalog] invalid saved layout; procedural fallback. "+e.Message);
                return false;
            }
        }

        void BuildGeometry()
        {
            _stage=0;BuildGeology();
            _stage=1;BuildCity();
            _stage=2;BuildBridges();
            _stage=3;BuildWater();
            _stage=4;BuildFungi();
        }

        void BindSky()
        {
            if(GeoSkylightPins!=null&&GeoSkylightPins.Length>=3){
                _material.SetVector("_SkyA",GeoSkylightPins[0]);_material.SetVector("_SkyB",GeoSkylightPins[1]);_material.SetVector("_SkyC",GeoSkylightPins[2]);
            }
        }

#if UNITY_EDITOR
        const string BakeFolder="Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/F1ExteriorKit";
        static string SafeName(string name) {
            var chars=name.Select(ch=>char.IsLetterOrDigit(ch)||ch=='-'||ch=='_'?ch:'_').ToArray();
            return new string(chars).Trim('_');
        }
        static void EnsureFolder(string path){
            string current="Assets";
            foreach(var segment in path.Split('/').Skip(1)){
                string next=current+"/"+segment;
                if(!AssetDatabase.IsValidFolder(next))AssetDatabase.CreateFolder(current,segment);
                current=next;
            }
        }
        static string LocalFingerprint(ModelPart p)
        {
            using var memory=new MemoryStream();
            using(var w=new BinaryWriter(memory,System.Text.Encoding.UTF8,true)){
                w.Write(p.Stage);w.Write(p.Name);w.Write(p.Mesh.V.Count);
                void Quant(float v)=>w.Write(Mathf.RoundToInt(v*2000));
                for(int i=0;i<p.Mesh.V.Count;i++){
                    var v=p.Mesh.V[i]-p.Pivot;var n=p.Mesh.N[i];var col=p.Mesh.C[i];
                    Quant(v.x);Quant(v.y);Quant(v.z);Quant(n.x);Quant(n.y);Quant(n.z);Quant(col.r);Quant(col.g);Quant(col.b);Quant(col.a);
                }
            }
            using var sha=SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(memory.ToArray())).Replace("-","");
        }
        static Mesh ModelMesh(ModelPart p)
        {
            var sector=p.Mesh;
            var mesh=new Mesh{name="S"+p.Stage+"_"+SafeName(p.Name)};
            var verts=new List<Vector3>(sector.V.Count);var normals=new List<Vector3>(sector.V.Count);
            var cols=new List<Color>(sector.V.Count);var uv=new List<Vector2>(sector.V.Count);
            var map=new Dictionary<(Vector3,Vector3,Color),int>();
            var indexes=new int[sector.V.Count];
            for(int i=0;i<sector.V.Count;i++){
                var pos=sector.V[i]-p.Pivot;var n=sector.N[i];var color=sector.C[i];var key=(pos,n,color);
                if(!map.TryGetValue(key,out int ix)){
                    ix=verts.Count;map.Add(key,ix);verts.Add(pos);normals.Add(n);cols.Add(color);
                    var axis=new Vector3(Mathf.Abs(n.x),Mathf.Abs(n.y),Mathf.Abs(n.z));
                    uv.Add(axis.y>=axis.x&&axis.y>=axis.z?new Vector2(pos.x,pos.z):axis.x>=axis.z?new Vector2(pos.z,pos.y):new Vector2(pos.x,pos.y));
                }
                indexes[i]=ix;
            }
            if(verts.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.SetVertices(verts);mesh.SetNormals(normals);mesh.SetColors(cols);mesh.SetUVs(0,uv);mesh.SetTriangles(indexes,0,true);mesh.RecalculateBounds();
            return mesh;
        }
        internal static string BakeEditableCatalog(string reportPath)
        {
            if(Application.isPlaying)throw new InvalidOperationException("Bake in Edit Mode only");
            var shader=Resources.Load<Shader>("DungeonRedesign/F1ExteriorWorld");
            if(shader==null||!shader.isSupported)throw new InvalidOperationException("F1 shader unavailable");
            EnsureFolder(BakeFolder+"/Meshes");EnsureFolder(BakeFolder+"/Models");
            var scene=EditorSceneManager.NewPreviewScene();
            GameObject layout=null;
            try{
                layout=new GameObject(LayoutName);
                SceneManager.MoveGameObjectToScene(layout,scene);
                var mat=new Material(shader){name="F1 shared landscape material"};
                var source=Resources.Load<Material>("DungeonRedesign/Atmosphere");
                if(source!=null&&source.HasProperty("_RockTex"))mat.SetTexture("_Stone",source.GetTexture("_RockTex"));
                var moss=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/rock_albedo");
                var weather=Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/stone_weather");
                if(moss!=null)mat.SetTexture("_MossRock",moss);
                if(weather!=null)mat.SetTexture("_Weather",weather);
                var flow=Resources.Load<Texture2D>("DungeonRedesign/F1ExteriorKit/WaterFlow");if(flow!=null)mat.SetTexture("_FlowTex",flow);
                mat.SetVector("_WorldCenter",Vector4.zero);
                var rooms=CanonicalRooms();var art=new F1ExteriorWorld(layout.transform,Centre(rooms),rooms,null,mat);
                art._collectModels=true;art.BuildGeometry();art.BindSky();
                var materialPath=BakeFolder+"/F1Landscape.mat";
                var oldMaterial=AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if(oldMaterial==null){AssetDatabase.CreateAsset(mat,materialPath);oldMaterial=mat;}
                else {EditorUtility.CopySerialized(mat,oldMaterial);UnityEngine.Object.DestroyImmediate(mat);EditorUtility.SetDirty(oldMaterial);}
                var parts=art._modelParts;
                var childIndices=new List<int>[parts.Count];for(int i=0;i<parts.Count;i++)childIndices[i]=new List<int>();
                for(int i=0;i<parts.Count;i++)if(parts[i].Parent>=0)childIndices[parts[i].Parent].Add(i);
                var assets=new GameObject[parts.Count];var assetPaths=new string[parts.Count];
                var duplicates=new Dictionary<string,int>();
                var rows=new List<string>{"instance,model,stage,parent,pivot_x,pivot_y,pivot_z,size_x,size_y,size_z,own_triangles,prefab_path"};
                int distinct=0,instances=0;
                for(int i=parts.Count-1;i>=0;i--){
                    var part=parts[i];bool hasChildren=childIndices[i].Any(j=>assets[j]!=null);
                    if(part.Mesh.V.Count==0&&!hasChildren)continue;
                    instances++;
                    string fingerprint=hasChildren?null:LocalFingerprint(part);
                    int match=-1;if(fingerprint!=null)duplicates.TryGetValue(fingerprint,out match);
                    if(fingerprint!=null&&duplicates.ContainsKey(fingerprint)){
                        assets[i]=assets[match];assetPaths[i]=assetPaths[match];
                    }else{
                        string unique=$"{i:D3}_{SafeName(part.Name)}";string path=BakeFolder+"/Models/"+unique+".prefab";
                        var go=new GameObject(part.Name);SceneManager.MoveGameObjectToScene(go,scene);
                        if(part.Mesh.V.Count!=0){
                            var mesh=ModelMesh(part);var meshPath=BakeFolder+"/Meshes/"+unique+".asset";
                            var old=AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                            if(old==null){AssetDatabase.CreateAsset(mesh,meshPath);old=mesh;}
                            else{EditorUtility.CopySerialized(mesh,old);UnityEngine.Object.DestroyImmediate(mesh);EditorUtility.SetDirty(old);}
                            go.AddComponent<MeshFilter>().sharedMesh=old;
                            var renderer=go.AddComponent<MeshRenderer>();renderer.sharedMaterial=oldMaterial;
                            renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                        }
                        foreach(int j in childIndices[i])if(assets[j]!=null){
                            var child=(GameObject)PrefabUtility.InstantiatePrefab(assets[j],scene);
                            child.transform.SetParent(go.transform,false);child.transform.localPosition=parts[j].Pivot-part.Pivot;
                        }
                        assets[i]=PrefabUtility.SaveAsPrefabAsset(go,path);
                        if(assets[i]==null)throw new InvalidOperationException("Prefab save failed: "+path);
                        UnityEngine.Object.DestroyImmediate(go);
                        assetPaths[i]=path;distinct++;
                        if(fingerprint!=null)duplicates[fingerprint]=i;
                    }
                    var bounds=new Bounds();bool first=true;
                    foreach(var f in assets[i].GetComponentsInChildren<MeshFilter>(true)){
                        var b=f.sharedMesh.bounds;var m=assets[i].transform.worldToLocalMatrix*f.transform.localToWorldMatrix;
                        for(int k=0;k<8;k++){var pos=m.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((k&1)==0?-1:1,(k&2)==0?-1:1,(k&4)==0?-1:1)));if(first){bounds=new Bounds(pos,Vector3.zero);first=false;}else bounds.Encapsulate(pos);}
                    }
                    rows.Add(FormattableString.Invariant($"{i},{part.Name.Replace(',','_')},{part.Stage},{part.Parent},{part.Pivot.x:F3},{part.Pivot.y:F3},{part.Pivot.z:F3},{bounds.size.x:F3},{bounds.size.y:F3},{bounds.size.z:F3},{part.Mesh.V.Count/3},{assetPaths[i]}"));
                }
                for(int i=0;i<parts.Count;i++)if(parts[i].Parent<0&&assets[i]!=null){
                    var child=(GameObject)PrefabUtility.InstantiatePrefab(assets[i],scene);
                    child.transform.SetParent(layout.transform,false);child.transform.localPosition=parts[i].Pivot;
                }
                for(int i=0;i<3;i++){var n=new GameObject("Sky aperture "+(char)('A'+i));SceneManager.MoveGameObjectToScene(n,scene);n.transform.SetParent(layout.transform,false);n.transform.localPosition=art.GeoSkylightPins[i];}
                string layoutPath=BakeFolder+"/F1ExteriorLayout.prefab";
                var saved=PrefabUtility.SaveAsPrefabAsset(layout,layoutPath);
                if(saved==null)throw new InvalidOperationException("Layout save failed");
                AssetDatabase.SaveAssets();
                File.WriteAllLines(reportPath,rows);
                string info=$"saved {distinct} independent prefabs ({instances} instance parts), {art._triangles} triangles; {art._protectedSkipped} excluded protected triangles; fallback sections={art._looseParts.Count}; layout={layoutPath}";
                Debug.Log("[F1 exterior bake] "+info);return info;
            }finally{
                if(layout!=null)UnityEngine.Object.DestroyImmediate(layout);
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
#endif
    }
}