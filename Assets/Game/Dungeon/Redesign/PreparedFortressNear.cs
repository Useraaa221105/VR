using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using System.IO;
using System.Security.Cryptography;
#endif

namespace Podz
{
    // Persistent atlas foreground derivative. No gameplay, physics, or Update.
    // Room floors are shared by exact physical size; passage floor+both edge runs
    // are baked for every finite stock grid placement because floor-local noise
    // and stone motifs are position-dependent.
    public sealed class PreparedFortressNear : MonoBehaviour
    {
        internal const string ResourceRoot = "Locations/PreparedFortressNear";
        const int Revision = 1;
        [SerializeField] int revision, triangles;
        [SerializeField] string key, sourceFingerprint, meshFingerprint;
        [SerializeField] Mesh mesh;
        [SerializeField] Vector2 roomSize;
        [SerializeField] float passageLength;
        [SerializeField] Vector3 position;
        [SerializeField] Quaternion rotation;
        [SerializeField] SourcePart[] parts;
        [SerializeField] EdgeSample[] edges;
        internal string Key => key;
        internal string Fingerprint => sourceFingerprint;
        internal string MeshFingerprint => meshFingerprint;
        internal Mesh Mesh => mesh;
        internal int Triangles => triangles;
        internal EdgeSample[] Edges => edges;
        internal bool IsPassage => passageLength > 0f;
        internal static readonly Vector2[] RoomSizes = { new(8,8), new(12,8), new(8,11) };
        internal static string RoomKey(Vector2 s) => $"RoomFloor_{(int)s.x}x{(int)s.y}";
        internal static string PathFor(string id) => ResourceRoot + "/" + id + "/" + id;
        internal static bool Same(Vector3 a, Vector3 b) =>
            a.x == b.x && a.y == b.y && a.z == b.z;
        internal static bool Same(Quaternion a, Quaternion b) =>
            a.x == b.x && a.y == b.y && a.z == b.z && a.w == b.w;

        [Serializable]
        internal struct EdgeSample
        {
            [SerializeField] internal Vector3 A, B, Out;
            [SerializeField] internal float Length;
            [SerializeField] internal int Seed;
            // The legacy FloorY ray can introduce a few floating-point ULPs in y.
            // X/Z/seed/outward/length are exact: accepting a shifted noise seed
            // would change decorative stone silhouettes. Both endpoint y values
            // must agree to 10 micrometres, never a nearest-height substitution.
            internal bool Matches(EdgeSample q) =>
                A.x == q.A.x && A.z == q.A.z && B.x == q.B.x && B.z == q.B.z &&
                Mathf.Abs(A.y-q.A.y) <= .00001f && Mathf.Abs(B.y-q.B.y) <= .00001f &&
                Same(Out,q.Out) && Length == q.Length && Seed == q.Seed;
        }

        [Serializable]
        struct SourcePart
        {
            [SerializeField] string name;
            [SerializeField] Mesh sharedMesh;
            [SerializeField] Material material;
            [SerializeField] Vector3 localPosition, localScale, center, size;
            [SerializeField] Quaternion localRotation;
            internal bool Valid=>!string.IsNullOrEmpty(name)&&sharedMesh!=null&&material!=null;
            internal static SourcePart From(MeshFilter f)
            {
                var r=f.GetComponent<MeshRenderer>();
                var b=f.GetComponent<BoxCollider>();
                if(r==null || b==null || f.sharedMesh==null || !r.enabled ||
                    !b.enabled || b.isTrigger || r.sharedMaterials.Length!=1)
                    throw new InvalidOperationException("Unexpected physical fortress foreground part "+f.name);
                return new SourcePart {name=f.name,sharedMesh=f.sharedMesh,material=r.sharedMaterial,
                    localPosition=f.transform.localPosition,localRotation=f.transform.localRotation,
                    localScale=f.transform.localScale,center=b.center,size=b.size};
            }
            internal bool Matches(MeshFilter f)
            {
                if(f==null || f.name!=name || f.sharedMesh==null || f.sharedMesh!=sharedMesh ||
                    !f.gameObject.activeInHierarchy || !f.TryGetComponent<MeshRenderer>(out var r) ||
                    !r.enabled || r.sharedMaterial!=material || r.sharedMaterials.Length!=1 ||
                    !f.TryGetComponent<BoxCollider>(out var b)||!b.enabled||b.isTrigger)return false;
                return Same(localPosition,f.transform.localPosition)&&Same(localRotation,f.transform.localRotation)&&
                    Same(localScale,f.transform.localScale)&&Same(center,b.center)&&Same(size,b.size);
            }
        }

        internal readonly struct PassageSpec
        {
            internal readonly string Key, Name;
            internal readonly int Stock;
            internal readonly float Length;
            internal readonly Vector3 WorldPosition;
            internal readonly Quaternion Rotation;
            internal PassageSpec(Vector2Int a,Vector2Int b,float ah,float bh)
            {
                Name=$"Corridor_{a.x}{a.y}_{b.x}{b.y}";
                Key=$"Passage_{a.x}{a.y}_{b.x}{b.y}_{Mathf.RoundToInt(ah*10f)}_{Mathf.RoundToInt(bh*10f)}";
                // Same order and world origin as FloorGenerator.BuildCorridor.
                var pa=FloorGenerator.CellCenter(DungeonManager.Origin,a);
                var pb=FloorGenerator.CellCenter(DungeonManager.Origin,b);
                var axis=(pb-pa).normalized;
                WorldPosition=(pa+axis*ah+pb-axis*bh)*.5f;
                Rotation=Quaternion.LookRotation(axis,Vector3.up);
                Length=FloorGenerator.Cell-ah-bh;
                Stock=Mathf.RoundToInt(Length*10f);
            }
        }
        static PassageSpec[] NewPassages()
        {
            var all=new List<PassageSpec>();
            for(int x=0;x<FloorGenerator.Grid;x++)
            for(int z=0;z<FloorGenerator.Grid;z++)
            foreach(var step in new[]{Vector2Int.right,Vector2Int.up})
            {
                var a=new Vector2Int(x,z);var b=a+step;
                if(b.x>=FloorGenerator.Grid||b.y>=FloorGenerator.Grid)continue;
                // X uses widths 8/12; Z uses depths 8/11.
                float large=step.x!=0?6f:5.5f;
                foreach(float ah in new[]{4f+FloorGenerator.Thick,large+FloorGenerator.Thick})
                foreach(float bh in new[]{4f+FloorGenerator.Thick,large+FloorGenerator.Thick})
                    all.Add(new PassageSpec(a,b,ah,bh));
            }
            return all.ToArray();
        }
        internal static readonly PassageSpec[] Passages = NewPassages();
        internal static bool TryPassage(FortressGeometryBlock block,out PassageSpec spec)
        {
            foreach(var p in Passages)
            {
                if(block.name!=p.Name || Mathf.Abs(block.PassageLength-p.Length)>.0001f ||
                    (block.transform.position-p.WorldPosition).sqrMagnitude>1e-8f ||
                    Mathf.Abs(Quaternion.Dot(block.transform.rotation,p.Rotation))<.999999f)continue;
                spec=p;
                return true;
            }
            spec=default;
            return false;
        }
        internal static bool TryParts(FortressGeometryBlock block,bool passage,out MeshFilter[] filters)
        {
            filters=null;
            if(block==null)return false;
            Transform floor;
            if(passage)
            {
                if(!PreparedFortressPassage.TryGetWrappedFloor(block,out floor))return false;
                var w1=floor.parent.Find("WallL");
                var w2=floor.parent.Find("WallR");
                if(w1==null||w2==null)return false;
                filters=new[]{floor.GetComponent<MeshFilter>(),w1.GetComponent<MeshFilter>(),w2.GetComponent<MeshFilter>()};
            }
            else
            {
                if(Array.IndexOf(RoomSizes,block.RoomSize)<0||block.Openings<1||block.Openings>15||
                    block.PassageLength!=0f)return false;
                floor=block.transform.Find("Floor");
                if(floor==null||floor.parent!=block.transform)return false;
                filters=new[]{floor.GetComponent<MeshFilter>()};
            }
            if(filters[0]==null||filters[0].sharedMesh==null||!filters[0].sharedMesh.isReadable)return false;
            foreach(var f in filters)
                if(f==null||f.sharedMesh==null||!f.gameObject.activeInHierarchy||
                    !f.TryGetComponent<MeshRenderer>(out var r)||!r.enabled||r.sharedMaterials.Length!=1||
                    !f.TryGetComponent<BoxCollider>(out var b)||!b.enabled||b.isTrigger)return false;
            return true;
        }

        internal bool Valid(string id,Material material)
        {
            if(revision!=Revision||key!=id||string.IsNullOrEmpty(sourceFingerprint)||string.IsNullOrEmpty(meshFingerprint)||
                triangles<=0||mesh==null||mesh.subMeshCount!=1||mesh.GetTopology(0)!=MeshTopology.Triangles||
                mesh.GetIndexCount(0)!=(uint)(triangles*3)||material==null||!gameObject.activeSelf||
                transform.childCount!=0||!Same(transform.localPosition,Vector3.zero)||
                !Same(transform.localRotation,Quaternion.identity)||!Same(transform.localScale,Vector3.one)||
                GetComponents<Component>().Length!=4||!TryGetComponent<MeshFilter>(out var f)||f.sharedMesh!=mesh||
                !TryGetComponent<MeshRenderer>(out var r)||!r.enabled||r.sharedMaterial!=material||
                r.sharedMaterials.Length!=1||r.shadowCastingMode!=ShadowCastingMode.Off||r.receiveShadows||
                parts==null||edges==null)return false;
            foreach(var part in parts)if(!part.Valid)return false;
            return IsPassage ? parts.Length==3&&edges.Length>0&&roomSize==Vector2.zero :
                parts.Length==15&&edges.Length==0&&Array.IndexOf(RoomSizes,roomSize)>=0;
        }
        internal bool Matches(FortressGeometryBlock source,MeshFilter[] filters,Material material,string id)
        {
            if(!Valid(id,material)||filters==null||!Same(source.transform.localScale,Vector3.one))return false;
            if(IsPassage)
            {
                if(filters.Length!=3||source.RoomSize!=Vector2.zero||source.PassageLength!=passageLength||
                    !Same(source.transform.position,position)||!Same(source.transform.rotation,rotation))return false;
                for(int i=0;i<parts.Length;i++)if(!parts[i].Matches(filters[i]))return false;
                return true;
            }
            return filters.Length==1&&source.RoomSize==roomSize&&source.PassageLength==0f&&
                source.Openings>=1&&source.Openings<=15&&Same(source.transform.localRotation,Quaternion.identity)&&
                parts[source.Openings-1].Matches(filters[0]);
        }
        internal bool MatchesEdges(List<EdgeSample> actual)
        {
            if(actual==null||actual.Count!=edges.Length)return false;
            for(int i=0;i<edges.Length;i++)if(!edges[i].Matches(actual[i]))return false;
            return true;
        }

#if UNITY_EDITOR
        internal const string AssetRoot="Assets/Game/Dungeon/Locations/Resources/"+ResourceRoot;
        internal void Configure(string id,FortressGeometryBlock source,MeshFilter[] filters,Mesh prepared,
            List<EdgeSample> samples,string fingerprint)
        {
            revision=Revision;key=id;sourceFingerprint=fingerprint;roomSize=source.RoomSize;
            passageLength=source.PassageLength;position=source.transform.position;rotation=source.transform.rotation;
            parts=new SourcePart[IsPassage?3:15];
            if(IsPassage)for(int i=0;i<filters.Length;i++)parts[i]=SourcePart.From(filters[i]);
            else SetRoomMaskSource(source,filters[0]);
            mesh=prepared;triangles=(int)mesh.GetIndexCount(0)/3;
            edges=samples==null?Array.Empty<EdgeSample>():samples.ToArray();
            meshFingerprint=PreparedFortressPassage.ComputeMeshFingerprint(mesh);
        }

        internal void SetRoomMaskSource(FortressGeometryBlock source, MeshFilter floor)
        {
            if(IsPassage||source.RoomSize!=roomSize||source.Openings<1||source.Openings>15||
                parts==null||parts.Length!=15)throw new InvalidOperationException("Invalid room floor source mask.");
            parts[source.Openings-1]=SourcePart.From(floor);
        }
        internal void UseSavedMesh(Mesh saved)
        {
            if(saved==null||PreparedFortressPassage.ComputeMeshFingerprint(saved)!=meshFingerprint)
                throw new InvalidOperationException("Prepared foreground persisted mesh mismatch.");
            mesh=saved;GetComponent<MeshFilter>().sharedMesh=saved;
        }
        internal static SavedDungeonAssets SourceCatalogue()=>AssetDatabase.LoadAssetAtPath<SavedDungeonAssets>("Assets/_Project/Configs/Original/RuntimeAssets.asset");
        internal static string CurrentFingerprint()
        {
            const string R="Assets/Game/Dungeon/Redesign/";
            var paths=new SortedSet<string>(StringComparer.Ordinal);
            void Add(string p)
            {
                if(!p.StartsWith("Assets/",StringComparison.Ordinal)||AssetDatabase.IsValidFolder(p)||!File.Exists(p)||
                    p.StartsWith(AssetRoot+"/",StringComparison.Ordinal))return;
                paths.Add(p);if(File.Exists(p+".meta"))paths.Add(p+".meta");
            }
            void Depends(string p)
            {
                if(!File.Exists(p))throw new InvalidOperationException("Missing fortress near source "+p);
                Add(p);foreach(var dep in AssetDatabase.GetDependencies(p,true))Add(dep);
            }
            var cat=SourceCatalogue();FloorGenerator.ValidateFortressCatalogue(cat);
            foreach(var size in RoomSizes)for(int mask=1;mask<16;mask++)Depends(AssetDatabase.GetAssetPath(cat.FindFortressRoom(size,mask)));
            foreach(int key in PreparedFortressPassage.StockKeys)Depends(AssetDatabase.GetAssetPath(cat.FindFortressPassage(key/10f)));
            foreach(var file in new[]{"RHEnvironment.cs","RHEnvironment.Edges.cs","RHEnvironment.EdgesUrban.cs","RHEnvironment.DungeonAtlas.cs",
                "RHEnvironment.AuthoredProps.cs","RHEnvironment.PreparedFortressNear.cs","PreparedFortressNear.cs",
                "FortressEdgeProfile.cs","PreparedMeshExactStorage.cs","PreparedFortressPassage.cs"})Depends(R+file);
            foreach(var file in new[]{"FloorGenerator.cs","DungeonManager.cs","FortressGeometryBlock.cs"})
                Depends("Assets/Game/Dungeon/Common/Generation/"+file);
            Depends("Assets/Game/Dungeon/Locations/Resources/Locations/FortressEdgeProfile.asset");
            Depends(R+"Resources/DungeonRedesign/Atmosphere.mat");
            Depends(R+"Resources/DungeonRedesign/Models/wall.fbx");
            Depends(R+"Resources/DungeonRedesign/Models/ruin.fbx");
            using var buffer=new MemoryStream();
            using var writer=new BinaryWriter(buffer);
            using var sha=SHA256.Create();
            writer.Write("PreparedFortressNear-v1");
            foreach(var p in paths){writer.Write(p);using var f=File.OpenRead(p);writer.Write(sha.ComputeHash(f));}
            writer.Write(File.ReadAllText("ProjectSettings/ProjectVersion.txt"));
            writer.Flush();buffer.Position=0;return Convert.ToBase64String(sha.ComputeHash(buffer));
        }
        static string _playFingerprint;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetFingerprint()=>_playFingerprint=null;
        internal static string PlayFingerprint()=>_playFingerprint??=CurrentFingerprint();

        [MenuItem("Tools/Podz/Fortress/Bake prepared foreground")]
        public static void BakeAll()=>RHEnvironment.Backdrop.BakePreparedFortressNear();
        [MenuItem("Tools/Podz/Fortress/Validate prepared foreground")]
        public static void ValidateAll()=>RHEnvironment.Backdrop.ValidatePreparedFortressNear(true);
#endif
    }

#if UNITY_EDITOR
    public sealed class PreparedFortressNearBuildCheck : UnityEditor.Build.IPreprocessBuildWithReport
    {
        public int callbackOrder=>-48;
        public void OnPreprocessBuild(UnityEditor.Build.Reporting.BuildReport report)
        {
            try{RHEnvironment.Backdrop.ValidatePreparedFortressNear(false);}
            catch(Exception e){throw new UnityEditor.Build.BuildFailedException("Prepared fortress foreground: "+e.Message);}
        }
    }
#endif
}