// Stage2 candidate: no runtime cost; restricted editor-only regroup of tiny existing F2/F4 background cells.
// Apply only after 6309ddf baseline and a successful dry-run. Roll back the two tracked prefabs/banks if A/B fails.
#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    internal static class Stage2TinySurfaceCells
    {
        const string Base = "Assets/Game/Dungeon/Locations/Resources/Locations/FloorSurfaces";
        const string Prefix = "Rock and masonry_";
        const int TriCap = 16;
        static readonly Regex CellName = new Regex(@"^Rock and masonry_(-?\d+)_(-?\d+)$", RegexOptions.CultureInvariant);
        static readonly Regex ObjectRef = new Regex(@"\{fileID:\s*(-?\d+),\s*guid:\s*([0-9a-f]{32}),\s*type:\s*\d+\}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        sealed class Entry
        {
            public Transform Node;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public Mesh Mesh;
            public long MeshId;
            public Vector3[] V, N;
            public Color[] C;
            public int X, Z, Triangles;
            public bool Matte;
        }
        sealed class Group
        {
            public Entry[] Entries;
            public Mesh Combined;
        }
        sealed class Plan : IDisposable
        {
            public int Level;
            public string Dir, Bank, Prefab, BankGuid, PrefabGuid;
            public GameObject Root;
            public readonly List<Group> Groups = new List<Group>();
            public long BankBefore, PrefabBefore;
            public int FiltersBefore, SourceCount, TriangleCount;
            public void Dispose()
            {
                foreach (var group in Groups) if (group.Combined != null) Object.DestroyImmediate(group.Combined);
                if (Root != null) PrefabUtility.UnloadPrefabContents(Root);
            }
        }

        [MenuItem("Podz/Окружение/Stage2 tiny background cells - dry run")]
        public static void DryRun() => Run(false);
        [MenuItem("Podz/Окружение/Stage2 tiny background cells - apply")]
        public static void Apply() => Run(true);

        static void Require(bool good, string why)
        {
            if (!good) throw new InvalidOperationException("STAGE2 TINY CELLS: " + why);
        }

        static void Run(bool apply)
        {
            Require(!EditorApplication.isPlayingOrWillChangePlaymode, "Edit Mode only");
            var plans = new List<Plan>();
            try
            {
                foreach (int level in new[] {2,4})
                {
                    var p = MakePlan(level);
                    plans.Add(p);
                    Debug.Log($"STAGE2_TINY_DRY F{level}: background={p.FiltersBefore}, grouped={p.SourceCount}->{p.Groups.Count}, delta={p.SourceCount-p.Groups.Count}, groupedTriangles={p.TriangleCount}, bankBytes={p.BankBefore}, prefabBytes={p.PrefabBefore}");
                }
                // Independent runtime evidence, at 6309ddf, cap16 and 2x2 sectors with matching matte role.
                // Unknown future layout must be reviewed as a new candidate before touching native banks.
                Require(plans[0].SourceCount == 73 && plans[0].Groups.Count == 24 &&
                        plans[0].TriangleCount == 457, "F2 dry-run differs from independent runtime evidence");
                Require(plans[1].SourceCount == 52 && plans[1].Groups.Count == 18 &&
                        plans[1].TriangleCount == 141, "F4 dry-run differs from independent runtime evidence");
                foreach (var p in plans) VerifyReferences(p); // slow editor-only dependency gate, never run in game
                if (!apply) { Debug.Log("STAGE2_TINY_DRY PASS; no files written."); return; }

                foreach (var p in plans) ApplyPlan(p);
                Debug.Log("STAGE2_TINY_APPLY PASS; run identical frozen camera/route validation and 1080p repeated timing before accepting.");
            }
            finally
            {
                foreach (var p in plans) p.Dispose();
            }
        }

        // Existing generated mesh streams: independent vertices, explicit normals, float colors.
        // No UVs/tangents/skin/blend shape data are accepted by this candidate.
        static bool ExactLayout(Mesh m)
        {
            var a = m.GetVertexAttributes();
            return a.Length == 3 &&
                a.Any(v=>v.attribute==VertexAttribute.Position&&v.format==VertexAttributeFormat.Float32&&v.dimension==3) &&
                a.Any(v=>v.attribute==VertexAttribute.Normal&&v.format==VertexAttributeFormat.Float32&&v.dimension==3) &&
                a.Any(v=>v.attribute==VertexAttribute.Color&&v.format==VertexAttributeFormat.Float32&&v.dimension==4);
        }

        static Plan MakePlan(int level)
        {
            string d = Base + $"/Floor_{level:00}";
            var p = new Plan { Level=level,Dir=d,Bank=d+"/SurfaceMeshes.asset",Prefab=d+"/Rooms/Background.prefab" };
            p.BankGuid=AssetDatabase.AssetPathToGUID(p.Bank);
            p.PrefabGuid=AssetDatabase.AssetPathToGUID(p.Prefab);
            try
            {
                Require(p.BankGuid.Length==32 && p.PrefabGuid.Length==32 && AssetDatabase.LoadMainAssetAtPath(p.Bank) is FloorSurfaceMeshBank, $"F{level} known bank not found");
                p.BankBefore = new FileInfo(p.Bank).Length; p.PrefabBefore = new FileInfo(p.Prefab).Length;
                p.Root=PrefabUtility.LoadPrefabContents(p.Prefab);
                Require(p.Root.name=="Background" && p.Root.transform.localPosition==Vector3.zero &&
                        p.Root.transform.localRotation==Quaternion.identity && p.Root.transform.localScale==Vector3.one, $"F{level} Background root transform unexpected");
                var f = p.Root.GetComponentsInChildren<MeshFilter>(true);
                p.FiltersBefore=f.Length;
                Require(f.Length==(level==2?144:95), $"F{level} expected authored background count differs: {f.Length}");
                var entries=new List<Entry>();
                var seen=new HashSet<Mesh>();
                for(int i=0;i<p.Root.transform.childCount;i++)
                {
                    var t=p.Root.transform.GetChild(i);
                    var name=CellName.Match(t.name);
                    if(!name.Success)continue; // water, effect, rooms and all other objects untouched
                    var mf=t.GetComponent<MeshFilter>(); var r=t.GetComponent<MeshRenderer>();
                    Require(mf!=null&&r!=null&&mf.sharedMesh!=null,$"{t.name} missing renderer/mesh");
                    var mesh=mf.sharedMesh;
                    Require(mesh.subMeshCount==1&&mesh.GetTopology(0)==MeshTopology.Triangles,$"{t.name} unexpected topology");
                    int num=(int)mesh.GetIndexCount(0)/3;
                    if(num<1||num>TriCap)continue;
                    Require(t.childCount==0&&t.GetComponents<Component>().Length==3&&
                            !PrefabUtility.IsPartOfPrefabInstance(t)&&t.gameObject.activeSelf&&r.enabled&&!r.forceRenderingOff&&
                            t.localRotation==Quaternion.identity&&t.localScale==Vector3.one,
                            $"{t.name} not a plain enabled static leaf");
                    Require(r.sharedMaterials.Length==1&&r.sharedMaterial!=null&&r.sharedMaterial.shader.name=="Podz/Redesign Atmosphere" &&
                            r.shadowCastingMode==ShadowCastingMode.Off&&!r.receiveShadows&&!r.HasPropertyBlock()&&
                            r.lightmapIndex==-1&&r.realtimeLightmapIndex==-1&&r.probeAnchor==null, $"{t.name} renderer state differs");
                    Require(mesh.isReadable&&mesh.vertexCount==num*3&&mesh.blendShapeCount==0&&ExactLayout(mesh)&&
                            mesh.GetIndices(0).Select((v,j)=>v==j).All(x=>x),$"{t.name} unexpected vertex layout");
                    Require(AssetDatabase.GetAssetPath(mesh)==p.Bank && AssetDatabase.IsSubAsset(mesh) &&
                            seen.Add(mesh), $"{t.name} mesh not unique in expected bank");
                    Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(mesh,out string guid,out long id)&&guid==p.BankGuid,$"{t.name} mesh GUID unavailable");
                    var v=mesh.vertices;var n=mesh.normals;var c=mesh.colors;
                    Require(v.Length==n.Length&&v.Length==c.Length, $"{t.name} vertex attributes differ");
                    int x=int.Parse(name.Groups[1].Value,CultureInfo.InvariantCulture),z=int.Parse(name.Groups[2].Value,CultureInfo.InvariantCulture);
                    Require(t.localPosition==new Vector3(x*25f,0f,z*25f), $"{t.name} unexpected anchor");
                    // EXACT current F2 runtime RuinVaultMatteLease predicate (BlueVistas.RuinsConcept.cs).
                    // Preserving separate groups prevents a normal rock cell from acquiring matte shader role.
                    bool matte=level==2 && mesh.bounds.max.y+t.localPosition.y>11f && c.Any(a=>a.a>.912f&&a.a<.916f);
                    entries.Add(new Entry{Node=t,Filter=mf,Renderer=r,Mesh=mesh,MeshId=id,V=v,N=n,C=c,X=x,Z=z,Triangles=num,Matte=matte});
                }
                foreach(var grouping in entries.GroupBy(a=>(Mathf.FloorToInt(a.X/2f),Mathf.FloorToInt(a.Z/2f),a.Matte,a.Renderer.sharedMaterial)))
                {
                    var list=grouping.OrderBy(a=>a.X).ThenBy(a=>a.Z).ToArray();
                    if(list.Length<2)continue;
                    // Current background leaves all have one common serialized renderer state.
                    // Multiple material/MPB/lighting roles are not allowed in a merged mesh.
                    var k=list[0]; string signature=RendererSignature(k.Renderer);
                    foreach(var a in list) Require(RendererSignature(a.Renderer)==signature,$"{a.Node.name} renderer signature mismatch");
                    var group = new Group{Entries=list,Combined=Combine(list)};
                    p.Groups.Add(group);p.SourceCount+=list.Length;p.TriangleCount+=list.Sum(a=>a.Triangles);
                }
                return p;
            }
            catch {p.Dispose();throw;}
        }

        // Compare renderer serialization excluding ONLY the non-semantic object identity fields.
        // Everything else (layer, probe settings, material slots, sorting, shadows, bounds flags) must match.
        static string RendererSignature(MeshRenderer r)
        {
            var json=EditorJsonUtility.ToJson(r,false);
            return Regex.Replace(json, @"""(?:m_GameObject|m_CorrespondingSourceObject|m_PrefabInstance|m_PrefabAsset)"":\{[^{}]*\},?", "");
        }

        static Mesh Combine(Entry[] entries)
        {
            var keep=entries[0]; var pos=keep.Node.localPosition;
            int vertices=entries.Sum(a=>a.V.Length);
            var v=new List<Vector3>(vertices);var n=new List<Vector3>(vertices);var c=new List<Color>(vertices);
            foreach(var a in entries)
            {
                var delta=a.Node.localPosition-pos;
                for(int i=0;i<a.V.Length;i++)
                {
                    Vector3 dst=a.V[i]+delta, sourceAbsolute=a.V[i]+a.Node.localPosition;
                    // Single reassociation of integer 25m anchor; refuse if float error exceeds 0.00005m.
                    Require(((dst+pos)-sourceAbsolute).sqrMagnitude <= 2.5e-9f,$"{a.Node.name} world position mismatch");
                    v.Add(dst);n.Add(a.N[i]);c.Add(a.C[i]);
                }
            }
            var m=new Mesh{name=keep.Mesh.name,indexFormat=IndexFormat.UInt16};
            m.SetVertices(v);m.SetNormals(n);m.SetColors(c);
            m.SetIndices(Enumerable.Range(0,vertices).ToArray(),MeshTopology.Triangles,0,true);
            Require(ExactLayout(m)&&m.GetIndexCount(0)==vertices&&m.vertexCount==vertices,"combined vertex layout or triangles changed");
            var vc=m.vertices;var nc=m.normals;var cc=m.colors;
            // Do not call RecalculateNormals/Optimize/Weld: exact triangle streams and shader alpha roles are preserved.
            for(int j=0;j<vertices;j++) Require(vc[j].Equals(v[j])&&nc[j].Equals(n[j])&&cc[j].Equals(c[j]),"combined mesh roundtrip changed attribute");
            bool matte=(m.bounds.max.y+pos.y>11f)&&cc.Any(a=>a.a>.912f&&a.a<.916f);
            Require(!keep.Matte || matte,"matte role lost");
            if(keep.Matte==false && keep.Node.parent.name=="Background" &&
                AssetDatabase.GetAssetPath(keep.Mesh).Contains("Floor_02"))
                Require(!matte,"non-matte cell would acquire matte role");
            return m;
        }

        // Scan reverse asset dependencies before in-place replacement/removal of local mesh fileIDs.
        // Direct consumers must be known, text serialized, and fileIDs must not be used by any other object.
        static void VerifyReferences(Plan p)
        {
            var candidates=p.Groups.SelectMany(g=>g.Entries).ToArray();
            var meshIds=new HashSet<long>(candidates.Select(e=>e.MeshId));
            Require(meshIds.Count==candidates.Length,"duplicate mesh fileID in plan");
            var source=AssetDatabase.LoadAssetAtPath<GameObject>(p.Prefab);
            var removedIds=new HashSet<long>();
            foreach(var g in p.Groups)
            foreach(var e in g.Entries.Skip(1))
            {
                var old=source.transform.Find(e.Node.name);
                Require(old!=null,$"{e.Node.name} source transform absent");
                foreach(var obj in new Object[]{old.gameObject,old,old.GetComponent<MeshFilter>(),old.GetComponent<MeshRenderer>()})
                {
                    Require(obj!=null,$"{e.Node.name} object missing");
                    Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(obj,out string gd,out long id)&&gd==p.PrefabGuid,$"{e.Node.name} object ID unavailable");
                    removedIds.Add(id);
                }
            }
            var hits=new Dictionary<long,int>();
            var paths=AssetDatabase.GetAllAssetPaths().Where(a=>a.StartsWith("Assets/",StringComparison.Ordinal)
                    &&!AssetDatabase.IsValidFolder(a)&&a!=p.Bank).ToArray();
            int dependencies=0;
            foreach(string path in paths)
            {
                var dep=AssetDatabase.GetDependencies(path,false);
                bool bank=dep.Contains(p.Bank), background=dep.Contains(p.Prefab);
                if(!bank&&!background)continue;
                dependencies++;
                Require(path==p.Prefab || path==p.Dir+$"/Floor_{p.Level:00}.prefab" ||
                        path.StartsWith(p.Dir+"/Rooms/",StringComparison.Ordinal)&&path.EndsWith(".prefab",StringComparison.Ordinal),
                        $"unexpected consumer {path}");
                var text=File.ReadAllText(path);
                Require(text.StartsWith("%YAML",StringComparison.Ordinal), $"non-YAML consumer {path}");
                foreach(Match m in ObjectRef.Matches(text))
                {
                    long id=long.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture);string guid=m.Groups[2].Value;
                    if(guid==p.BankGuid&&meshIds.Contains(id))
                    {
                        Require(path==p.Prefab,$"shared selected Mesh localID {id} in {path}");
                        hits.TryGetValue(id,out int count);hits[id]=count+1;
                    }
                    if(guid==p.PrefabGuid&&removedIds.Contains(id)&&path!=p.Prefab)
                        throw new InvalidOperationException($"STAGE2 TINY CELLS: removed node override/reference in {path}, {id}");
                }
            }
            Require(candidates.All(a=>hits.TryGetValue(a.MeshId,out int count)&&count==1),"selected mesh fileIDs not uniquely referenced in Background");
            // Native MeshBank is only a ScriptableObject marker with no serialized references. Also
            // ensure no direct hidden localID references within its own native Mesh objects.
            var bankObjects=AssetDatabase.LoadAllAssetsAtPath(p.Bank);
            Require(bankObjects.All(o=>o is Mesh||o is FloorSurfaceMeshBank),"unexpected other object in MeshBank");
            Debug.Log($"STAGE2_TINY_REFS PASS F{p.Level}, selected={candidates.Length}, deps={dependencies}, no foreign localID references.");
        }

        static void ApplyPlan(Plan p)
        {
            var remove=new List<Entry>();
            foreach(var g in p.Groups)
            {
                var keep=g.Entries[0];
                // Reuse bank native subasset ID instead of adding a duplicate mesh bank/resource.
                EditorUtility.CopySerialized(g.Combined,keep.Mesh);EditorUtility.SetDirty(keep.Mesh);
                Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(keep.Mesh,out string guid,out long id)&&guid==p.BankGuid&&id==keep.MeshId,
                    $"keeper ID changed: {keep.Node.name}");
                foreach(var e in g.Entries.Skip(1)){remove.Add(e);Object.DestroyImmediate(e.Node.gameObject);}
            }
            Require(p.Root.GetComponentsInChildren<MeshFilter>(true).Length==p.FiltersBefore-remove.Count,
                    "unexpected prefab filter count after merge");
            var saved=PrefabUtility.SaveAsPrefabAsset(p.Root,p.Prefab,out bool ok);
            Require(ok&&saved!=null,"prefab save failed");
            AssetDatabase.SaveAssetIfDirty(new GUID(p.BankGuid));
            // The prefab was saved first. LocalID links to removed native subassets must be gone.
            var text=File.ReadAllText(p.Prefab);var ids=new HashSet<long>(remove.Select(e=>e.MeshId));
            Require(!ObjectRef.Matches(text).Cast<Match>().Any(m=>m.Groups[2].Value==p.BankGuid&&
                        ids.Contains(long.Parse(m.Groups[1].Value,CultureInfo.InvariantCulture))),"saved prefab still refers to retired Mesh localID");
            foreach(var e in remove) Object.DestroyImmediate(e.Mesh,true);
            AssetDatabase.SaveAssetIfDirty(new GUID(p.BankGuid));AssetDatabase.ImportAsset(p.Bank,ImportAssetOptions.ForceUpdate);
            AssetDatabase.ImportAsset(p.Prefab,ImportAssetOptions.ForceUpdate);
            var remain=AssetDatabase.LoadAllAssetsAtPath(p.Bank).OfType<Mesh>().ToArray();
            foreach(var m in remain) if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m,out string gd,out long id)&&gd==p.BankGuid)
                Require(!ids.Contains(id),$"retired localID still in bank: {id}");
            var result=AssetDatabase.LoadAssetAtPath<GameObject>(p.Prefab);
            Require(result!=null&&result.GetComponentsInChildren<MeshFilter>(true).Length==p.FiltersBefore-remove.Count&&
                    result.GetComponentsInChildren<MeshFilter>(true).All(f=>f.sharedMesh!=null),"reimport failed or missing mesh");
            Debug.Log($"STAGE2_TINY_FINAL F{p.Level}: {p.FiltersBefore}->{p.FiltersBefore-remove.Count} Background meshfilters; removedMeshSubassets={remove.Count}; triangles unchanged ({p.TriangleCount} in compact groups); bytes bank {p.BankBefore}->{new FileInfo(p.Bank).Length} and prefab {p.PrefabBefore}->{new FileInfo(p.Prefab).Length}");
        }
    }
}
#endif
