using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
#endif

namespace Podz
{
    // Metadata only: loading this catalogue does not load all 55 meshes.
    // Each selected module is loaded independently, so the live floor keeps only
    // its admitted site variants. Its material is a persistent shared asset.
    public sealed class PreparedFortressBlueVistas : ScriptableObject
    {
        internal const int Revision = 1, SiteCount = 10, VariantCount = 55, TriangleLimit = 18000;
        internal const string Root = "Locations/PreparedFortressBlueVistas";
        [SerializeField] int revision;
        [SerializeField] string sourceFingerprint;
        [SerializeField] Material sharedMaterial;
        [SerializeField] int[] triangleCounts;
        internal Material Material => sharedMaterial;
        internal string Fingerprint => sourceFingerprint;
        internal int Count(int site, int order) => triangleCounts[site * (site + 1) / 2 + order];
        internal static string Key(int site, int order) => $"Site_{site:00}_Order_{order:00}";

        internal bool Valid =>
            revision == Revision && !string.IsNullOrEmpty(sourceFingerprint) &&
            sharedMaterial != null && sharedMaterial.shader != null &&
            sharedMaterial.shader.name == "Podz/Blue Vistas" &&
            sharedMaterial.HasProperty("_PreparedVistaOffset") &&
            triangleCounts != null && triangleCounts.Length == VariantCount &&
            Array.TrueForAll(triangleCounts, count => count > 0 && count <= TriangleLimit);

        internal bool ValidModule(GameObject prefab, int site, int order)
        {
            if (prefab == null || prefab.name != Key(site, order) ||
                !prefab.activeSelf || prefab.transform.childCount != 0 ||
                prefab.transform.localPosition != Vector3.zero ||
                prefab.transform.localRotation != Quaternion.identity ||
                prefab.transform.localScale != Vector3.one ||
                prefab.GetComponents<Component>().Length != 3 ||
                !prefab.TryGetComponent<MeshFilter>(out var f) ||
                !prefab.TryGetComponent<MeshRenderer>(out var r)) return false;
            var m = f.sharedMesh;
            return m != null && m.subMeshCount == 1 &&
                m.GetTopology(0) == MeshTopology.Triangles &&
                m.GetIndexCount(0) == (uint)(Count(site, order) * 3) &&
                m.HasVertexAttribute(VertexAttribute.TexCoord1) &&
                r.enabled && r.sharedMaterial == sharedMaterial &&
                r.shadowCastingMode == ShadowCastingMode.Off && !r.receiveShadows &&
                r.lightProbeUsage == LightProbeUsage.Off &&
                r.reflectionProbeUsage == ReflectionProbeUsage.Off &&
                r.motionVectorGenerationMode == MotionVectorGenerationMode.ForceNoMotion;
        }

#if UNITY_EDITOR
        internal void Set(string fingerprint, Material material, int[] counts)
        {
            revision = Revision; sourceFingerprint = fingerprint; sharedMaterial = material;
            triangleCounts = (int[])counts.Clone();
        }

        [MenuItem("Podz/Environment/F3/Bake prepared Blue Vistas")]
        public static void Bake() => BlueVistas.BakeFortressPrepared();

        [MenuItem("Podz/Environment/F3/Verify prepared Blue Vistas")]
        public static void Verify() => BlueVistas.VerifyFortressPrepared();

        // Single-key experiment first: the existing Mesh GUID and localID must survive.
        public static string ProbeBinary() => BlueVistas.ProbeFortressBinary();

        [MenuItem("Podz/Environment/F3/Optimize prepared Blue Vistas storage")]
        public static void OptimizeStorage() => BlueVistas.OptimizeFortressStorage(true);

        public static void WeldOnly() => BlueVistas.OptimizeFortressStorage(false);

        // This is a numerical editor comparison, not a gameplay or screenshot test.
        public static string CompareTranslated(float minX, float maxX, float minZ, float maxZ)
            => BlueVistas.CompareFortressPrepared(minX, maxX, minZ, maxZ);
#endif
    }

    internal static partial class BlueVistas
    {
        internal const string LegacyFortressVistasKey = "Podz.UseLegacyFortressBlueVistas";
        static bool UseLegacyFortressVistas
        {
            get
            {
#if UNITY_EDITOR
                return SessionState.GetBool(LegacyFortressVistasKey, false);
#else
                return false;
#endif
            }
        }

        static void ConfigurePreparedVistaRenderer(MeshRenderer r)
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        static Rect VistaArea(Site s) => new Rect(s.X - s.W*.5f, s.Z - s.D*.5f, s.W, s.D);
        static int VistaSeed(Site s, int order) => 140569 + 3*17003 + s.Id*421 + order*1027;

        // All candidate decisions and caps are evaluated before instantiating anything.
        // Failure leaves the original runtime pipeline available; no partial prepared view.
        static bool TryMountFortressPrepared(Transform host, Site[] sites, Func<Rect,bool> free)
        {
            var catalogue = Resources.Load<PreparedFortressBlueVistas>(PreparedFortressBlueVistas.Root + "/Catalogue");
            if (catalogue == null || !catalogue.Valid || sites.Length != PreparedFortressBlueVistas.SiteCount) return false;
            var chosen = new List<(GameObject prefab, Site site, int index, int order)>(sites.Length);
            int triangles = 0, order = 0;
            for (int i = 0; i < sites.Length; i++)
            {
                var site = sites[i];
                if (!free(VistaArea(site))) continue;
                int count = catalogue.Count(i, order);
                if (triangles + count > PreparedFortressBlueVistas.TriangleLimit) continue;
                var prefab = Resources.Load<GameObject>(PreparedFortressBlueVistas.Root + "/" + PreparedFortressBlueVistas.Key(i, order));
                if (!catalogue.ValidModule(prefab, i, order)) return false;
                chosen.Add((prefab, site, i, order));
                triangles += count;
                order++;
            }

            var instances = new List<GameObject>(chosen.Count);
            try
            {
                var names = new List<string>(chosen.Count);
                foreach (var row in chosen)
                {
                    var g = Object.Instantiate(row.prefab, host, false);
                    instances.Add(g);
                    g.name = "Vista B" + row.site.Id.ToString("00") + " / " + (row.order + 1);
                    g.transform.localPosition = new Vector3(row.site.X, 0f, row.site.Z);
                    var r = g.GetComponent<MeshRenderer>();
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetVector("_PreparedVistaOffset", new Vector4(row.site.X, row.site.Z, 1f, 0f));
                    r.SetPropertyBlock(mpb);
                    names.Add(row.index + ":" + row.order);
                }
                Debug.Log($"[Prepared F3 vista] MOUNT_PASS sites={chosen.Count}; triangles={triangles}; keys={string.Join(",",names)}; persistent geometry/material, no live mesh generation.");
                return true;
            }
            catch (Exception e)
            {
                foreach (var g in instances)
                    if (g != null) { g.SetActive(false); Object.Destroy(g); }
                Debug.LogWarning("[Prepared F3 vista] mount failed; legacy retained: " + e.Message);
                return false;
            }
        }

#if UNITY_EDITOR
        const string VistaDir = "Assets/Game/Dungeon/Locations/Resources/" + PreparedFortressBlueVistas.Root;
        const string VistaCatalogue = VistaDir + "/Catalogue.asset";
        const string VistaMaterial = VistaDir + "/Shared.mat";

        static void RequireEditMode()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("F3 Blue Vistas bake/verify requires idle Edit Mode.");
        }

        static string FortressVistaFingerprint()
        {
            var paths = new[] {
                "Assets/Game/Dungeon/Redesign/BlueVistas.cs",
                "Assets/Game/Dungeon/Redesign/PreparedFortressBlueVistas.cs",
                "Assets/Game/Dungeon/Redesign/Resources/BlueVistas.shader"
            };
            using var hash = SHA256.Create();
            var signature = new StringBuilder(Application.unityVersion);
            foreach (var path in paths)
                signature.Append('|').Append(path).Append(':').Append(Convert.ToBase64String(hash.ComputeHash(File.ReadAllBytes(path))));
            foreach (var obj in new Object[] {
                Resources.Load<GameObject>("DungeonRedesign/Models/tower"),
                Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/wall_albedo"),
                Resources.Load<Material>("DungeonRedesign/Atmosphere"),
                Resources.Load<Shader>("BlueVistas")
            })
            {
                var path = obj == null ? "" : AssetDatabase.GetAssetPath(obj);
                signature.Append('|').Append(path).Append(':').Append(string.IsNullOrEmpty(path) ? "<missing>" : AssetDatabase.GetAssetDependencyHash(path).ToString());
            }
            return Convert.ToBase64String(hash.ComputeHash(Encoding.UTF8.GetBytes(signature.ToString())));
        }

        static Material MakeFortressVistaMaterial()
        {
            var shader = Resources.Load<Shader>("BlueVistas");
            if (shader == null || !shader.isSupported) throw new InvalidOperationException("BlueVistas shader missing/unsupported.");
            var mat = new Material(shader) { name = "Blue Vistas / shared opaque rock" };
            var tex = Resources.Load<Texture2D>("DungeonRedesign/ReferenceGrotto/wall_albedo");
            var original = Resources.Load<Material>("DungeonRedesign/Atmosphere");
            if (tex != null) mat.SetTexture("_Stone", tex);
            else if (original != null && original.HasProperty("_RockTex"))
            {
                var existing = original.GetTexture("_RockTex");
                if (existing != null) mat.SetTexture("_Stone", existing);
            }
            mat.SetColor("_Haze", new Color(.085f,.13f,.19f));
            mat.SetVector("_PreparedVistaOffset", Vector4.zero);
            return mat;
        }

        static Site Centred(Site s) => new Site(s.Id, 0f, 0f, s.W, s.D, s.Kind);
        static Mesh GenerateFortressVistaMesh(Site s, int order, string name)
        {
            var batch = new Batch(new System.Random(VistaSeed(s, order)), 3, VistaArea(s), true);
            batch.Make(s);
            if (batch.Vertices.Count == 0 || batch.Vertices.Count % 3 != 0)
                throw new InvalidOperationException("Invalid prepared F3 geometry: " + name);
            return batch.Bake(name);
        }

        static void VerifyCanonicalMesh(Mesh expected, Mesh actual, string key)
        {
            if (actual == null || !actual.isReadable || actual.subMeshCount != 1 ||
                !actual.HasVertexAttribute(VertexAttribute.TexCoord1))
                throw new InvalidOperationException("Invalid prepared F3 mesh: " + key);
            // Compare every indexed vertex byte in original triangle order. In particular,
            // position/normal/colour/UV/UV2 and winding survive lossless record welding.
            PreparedMeshExactStorage.CompareIndexed(
                PreparedMeshExactStorage.Read(expected), PreparedMeshExactStorage.Read(actual));
        }

        static string MeshPath(string key) => VistaDir + "/" + key + "_Mesh.asset";

        static Mesh ExistingMesh(string path)
        {
            var all = AssetDatabase.LoadAllAssetsAtPath(path);
            var meshes = all.OfType<Mesh>().ToArray();
            if (meshes.Length != 1) throw new InvalidOperationException("Expected one mesh: " + path);
            return meshes[0];
        }

        static Mesh CompactGenerated(Site site,int order,string key)
            => PreparedMeshExactStorage.CompactAndDestroyTransient(GenerateFortressVistaMesh(site,order,key));

        static (string guid,long id) Identity(Object target)
        {
            if (target == null || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(target,out string guid,out long id) || id==0)
                throw new InvalidOperationException("Missing asset identity.");
            return (guid,id);
        }

        static void VerifyIdentity(string key, Mesh expected, (string guid,long id) meshId,
            (string guid,long id) prefabId)
        {
            var path = MeshPath(key);
            var mesh = ExistingMesh(path);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VistaDir + "/" + key + ".prefab");
            if (Identity(mesh)!=meshId || Identity(prefab)!=prefabId ||
                prefab.GetComponent<MeshFilter>()?.sharedMesh!=mesh)
                throw new InvalidOperationException("F3 mesh/prefab identity or pointer changed: " + key);
            VerifyCanonicalMesh(expected,mesh,key);
            PreparedMeshExactStorage.AssertCanonical(mesh);
        }

        static bool IsBinary(string path)
        {
            using var input=File.OpenRead(path);
            var prefix=new byte[5]; return input.Read(prefix,0,prefix.Length)==prefix.Length &&
                !(prefix[0]==37 && prefix[1]==89 && prefix[2]==65 && prefix[3]==77 && prefix[4]==76);
        }

        // The only changed objects are a Mesh from this private catalogue and,
        // if Unity preserves the original localID, its tiny binary main marker.
        // Keep the exact pre-attempt asset/meta bytes in memory for rollback; no
        // new project file, backup archive, or replacement GUID is produced.
        static bool TryBinaryInPlace(string key,Mesh exact,(string guid,long id) meshId,
            (string guid,long id) prefabId,out string detail)
        {
            var path=MeshPath(key);
            var prior=AssetDatabase.LoadAllAssetsAtPath(path);
            if (prior.OfType<Mesh>().Count()!=1 ||
                prior.Any(o=>!(o is Mesh)&&!(o is FloorSurfaceMeshBank)) ||
                prior.OfType<FloorSurfaceMeshBank>().Count()>1)
                throw new InvalidOperationException("Unexpected mesh bank objects: "+key);
            if (IsBinary(path) && AssetDatabase.LoadMainAssetAtPath(path) is FloorSurfaceMeshBank)
            {
                VerifyIdentity(key,exact,meshId,prefabId);
                detail="already binary"; return true;
            }
            byte[] assetBytes=File.ReadAllBytes(path), metaBytes=File.ReadAllBytes(path+".meta");
            try
            {
                var marker=prior.OfType<FloorSurfaceMeshBank>().SingleOrDefault();
                if(marker==null)
                {
                    marker=ScriptableObject.CreateInstance<FloorSurfaceMeshBank>();
                    marker.name=key+" binary mesh bank";
                    AssetDatabase.AddObjectToAsset(marker,path);
                }
                AssetDatabase.SetMainObject(marker,path);
                EditorUtility.SetDirty(marker);
                AssetDatabase.SaveAssets();
                AssetDatabase.ForceReserializeAssets(new[]{path},ForceReserializeAssetsOptions.ReserializeAssets);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                if(!IsBinary(path) || !(AssetDatabase.LoadMainAssetAtPath(path) is FloorSurfaceMeshBank))
                    throw new InvalidOperationException("Unity retained YAML or did not accept binary main marker.");
                VerifyIdentity(key,exact,meshId,prefabId);
                detail="binary bytes "+assetBytes.Length+" -> "+new FileInfo(path).Length;
                return true;
            }
            catch(Exception e)
            {
                // Restore only this exact file and meta from RAM, then prove the
                // original GUID/localID and indexed bytes. Do not continue if a
                // rollback failed (the caller must inspect before touching others).
                File.WriteAllBytes(path,assetBytes);
                if(!File.ReadAllBytes(path+".meta").SequenceEqual(metaBytes))
                    File.WriteAllBytes(path+".meta",metaBytes);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                VerifyIdentity(key,exact,meshId,prefabId);
                detail="binary refused; exact welded representation restored: "+e.Message;
                return false;
            }
        }

        static (int savedVertices,long before,long after,bool binary,string detail)
            OptimizeVistaKey(int site,int order,bool tryBinary)
        {
            string key=PreparedFortressBlueVistas.Key(site,order), path=MeshPath(key);
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(VistaDir+"/"+key+".prefab");
            var mesh=ExistingMesh(path);
            if(prefab==null || prefab.GetComponent<MeshFilter>()?.sharedMesh!=mesh)
                throw new InvalidOperationException("Wrong initial mesh pointer: "+key);
            var meshId=Identity(mesh);var prefabId=Identity(prefab);
            int beforeVertices=mesh.vertexCount;
            long before=new FileInfo(path).Length;
            var source=GenerateFortressVistaMesh(Centred(Fortress(0,0,0,0)[site]),order,key);
            Mesh compact=null;
            try
            {
                VerifyCanonicalMesh(source,mesh,key);
                compact=PreparedMeshExactStorage.OptimizeCopy(mesh);
                VerifyCanonicalMesh(source,compact,key);
                if(compact.vertexCount!=mesh.vertexCount)
                {
                    EditorUtility.CopySerialized(compact,mesh);
                    EditorUtility.SetDirty(mesh);
                    AssetDatabase.SaveAssets();
                }
                VerifyIdentity(key,source,meshId,prefabId);
                bool binary=false;string detail="exact weld only";
                if(tryBinary)binary=TryBinaryInPlace(key,source,meshId,prefabId,out detail);
                VerifyIdentity(key,source,meshId,prefabId);
                return (beforeVertices-ExistingMesh(path).vertexCount,before,new FileInfo(path).Length,binary,detail);
            }
            finally
            {
                if(compact!=null)Object.DestroyImmediate(compact);
                Object.DestroyImmediate(source);
            }
        }

        internal static string ProbeFortressBinary()
        {
            RequireEditMode();Batch.ResetPreparedModelCache();
            var result=OptimizeVistaKey(0,0,true);
            string report=$"[Prepared F3 vista] PROBE binary={result.binary}; savedVertices={result.savedVertices}; bytes={result.before}->{result.after}; {result.detail}; mesh/prefab GUID/localID unchanged.";
            Debug.Log(report);return report;
        }

        internal static void OptimizeFortressStorage(bool tryBinary)
        {
            RequireEditMode();Batch.ResetPreparedModelCache();
            // The previous stage fingerprint differs after this storage-only code
            // change. Validate all original indexed streams before touching any.
            VerifyFortressPrepared(false,false);
            long before=0,after=0;int welded=0,binaryCount=0;
            bool permit=tryBinary;
            for(int site=0;site<PreparedFortressBlueVistas.SiteCount;site++)
                for(int order=0;order<=site;order++)
                {
                    var result=OptimizeVistaKey(site,order,permit);
                    before+=result.before;after+=result.after;welded+=result.savedVertices;
                    if(result.binary)binaryCount++;
                    if(permit&&!result.binary)
                    {
                        permit=false;
                        Debug.LogWarning("[Prepared F3 vista] no further binary attempts: "+result.detail);
                    }
                }
            // Genuine geometry provenance still matches every original triangle.
            // Update only the fingerprint; the catalogue and prefab references remain.
            var catalogue=AssetDatabase.LoadAssetAtPath<PreparedFortressBlueVistas>(VistaCatalogue);
            int[] counts=new int[PreparedFortressBlueVistas.VariantCount];
            for(int site=0;site<PreparedFortressBlueVistas.SiteCount;site++)
                for(int order=0;order<=site;order++)
                    counts[site*(site+1)/2+order]=catalogue.Count(site,order);
            catalogue.Set(FortressVistaFingerprint(),catalogue.Material,counts);
            EditorUtility.SetDirty(catalogue);AssetDatabase.SaveAssets();
            VerifyFortressPrepared(true,true);
            Debug.Log($"[Prepared F3 vista] STORAGE_PASS: {welded} duplicate vertex records removed; {binaryCount} converted/confirmed binary; mesh bytes={before}->{after}; all indexed triangles and UV2 intact.");
        }

        static bool SameMaterial(Material a, Material b) =>
            a != null && b != null && a.shader == b.shader &&
            a.GetTexture("_Stone") == b.GetTexture("_Stone") &&
            a.GetColor("_Haze").Equals(b.GetColor("_Haze")) &&
            a.GetVector("_PreparedVistaOffset").Equals(Vector4.zero);

        internal static void BakeFortressPrepared()
        {
            RequireEditMode();
            Batch.ResetPreparedModelCache();
            var sites = Fortress(0, 0, 0, 0);
            if (sites.Length != PreparedFortressBlueVistas.SiteCount) throw new InvalidOperationException("F3 site count changed.");
            string fingerprint = FortressVistaFingerprint();
            var meshes = new List<Mesh>(PreparedFortressBlueVistas.VariantCount);
            var keys = new List<string>(PreparedFortressBlueVistas.VariantCount);
            var counts = new int[PreparedFortressBlueVistas.VariantCount];
            var preview = MakeFortressVistaMaterial();
            try
            {
                // Generate all variants first; no partial writes on construction errors.
                for (int i = 0; i < sites.Length; i++)
                    for (int order = 0; order <= i; order++)
                    {
                        string key = PreparedFortressBlueVistas.Key(i, order);
                        var mesh = CompactGenerated(Centred(sites[i]), order, key);
                        keys.Add(key); meshes.Add(mesh);
                        counts[i*(i+1)/2 + order] = checked((int)mesh.GetIndexCount(0)/3);
                    }
                if (!AssetDatabase.IsValidFolder(VistaDir) &&
                    string.IsNullOrEmpty(AssetDatabase.CreateFolder(Path.GetDirectoryName(VistaDir).Replace('\\','/'), Path.GetFileName(VistaDir))))
                    throw new InvalidOperationException("Could not create " + VistaDir);

                var material = AssetDatabase.LoadAssetAtPath<Material>(VistaMaterial);
                if (material == null)
                {
                    material = preview;
                    AssetDatabase.CreateAsset(material, VistaMaterial);
                }
                else if (!SameMaterial(material, preview)) EditorUtility.CopySerialized(preview, material);

                for (int i = 0; i < meshes.Count; i++)
                {
                    string key = keys[i], meshPath = VistaDir + "/" + key + "_Mesh.asset";
                    Mesh mesh;
                    if (AssetDatabase.LoadMainAssetAtPath(meshPath)==null)
                    {
                        mesh=meshes[i];
                        var bank=ScriptableObject.CreateInstance<FloorSurfaceMeshBank>();
                        bank.name=key+" binary mesh bank";
                        AssetDatabase.CreateAsset(bank,meshPath);
                        AssetDatabase.AddObjectToAsset(mesh,meshPath);
                    }
                    else mesh=ExistingMesh(meshPath);
                    if (mesh!=meshes[i])
                    {
                        // Keep the existing asset GUID/localID on an explicit rebake.
                        EditorUtility.CopySerialized(meshes[i], mesh);
                        EditorUtility.SetDirty(mesh);
                        VerifyCanonicalMesh(meshes[i], mesh, key);
                        PreparedMeshExactStorage.AssertCanonical(mesh);
                    }

                    string prefabPath = VistaDir + "/" + key + ".prefab";
                    var oldPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    // A mesh update preserves its reference; an already valid prefab remains untouched.
                    if (oldPrefab != null && oldPrefab.GetComponent<MeshFilter>()?.sharedMesh == mesh &&
                        oldPrefab.GetComponent<MeshRenderer>()?.sharedMaterial == material) continue;
                    var root = new GameObject(key);
                    try
                    {
                        root.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var r = root.AddComponent<MeshRenderer>(); r.sharedMaterial = material;
                        ConfigurePreparedVistaRenderer(r);
                        if (PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved) == null || !saved)
                            throw new IOException("Could not save " + prefabPath);
                    }
                    finally { Object.DestroyImmediate(root); }
                }
                var catalogue = AssetDatabase.LoadAssetAtPath<PreparedFortressBlueVistas>(VistaCatalogue);
                if (catalogue == null)
                {
                    catalogue = ScriptableObject.CreateInstance<PreparedFortressBlueVistas>();
                    catalogue.Set(fingerprint, material, counts);
                    AssetDatabase.CreateAsset(catalogue, VistaCatalogue);
                }
                else { catalogue.Set(fingerprint, material, counts); EditorUtility.SetDirty(catalogue); }
                AssetDatabase.SaveAssets();
            }
            finally
            {
                foreach (var mesh in meshes) if (mesh != null && !EditorUtility.IsPersistent(mesh)) Object.DestroyImmediate(mesh);
                if (preview != null && !EditorUtility.IsPersistent(preview)) Object.DestroyImmediate(preview);
            }
            VerifyFortressPrepared();
        }

        internal static void VerifyFortressPrepared(bool checkFingerprint=true,bool checkWelded=true)
        {
            RequireEditMode();
            Batch.ResetPreparedModelCache();
            var catalogue = AssetDatabase.LoadAssetAtPath<PreparedFortressBlueVistas>(VistaCatalogue);
            if (catalogue == null || !catalogue.Valid || (checkFingerprint && catalogue.Fingerprint != FortressVistaFingerprint()))
                throw new InvalidOperationException("Prepared F3 Blue Vistas source fingerprint/catalogue missing or stale.");
            var preview = MakeFortressVistaMaterial();
            try
            {
                if (!SameMaterial(catalogue.Material, preview) || !EditorUtility.IsPersistent(catalogue.Material))
                    throw new InvalidOperationException("Prepared F3 shared material differs.");
            }
            finally { Object.DestroyImmediate(preview); }
            var sites = Fortress(0, 0, 0, 0);
            int variants = 0, total = 0;
            for (int i = 0; i < sites.Length; i++)
                for (int order = 0; order <= i; order++)
                {
                    string key = PreparedFortressBlueVistas.Key(i, order);
                    var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(VistaDir + "/" + key + ".prefab");
                    if (!catalogue.ValidModule(prefab, i, order)) throw new InvalidOperationException("Invalid prepared prefab: " + key);
                    var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
                    if (AssetDatabase.GetAssetPath(mesh) != VistaDir + "/" + key + "_Mesh.asset")
                        throw new InvalidOperationException("Wrong mesh ownership: " + key);
                    var expected = GenerateFortressVistaMesh(Centred(sites[i]), order, key);
                    try
                    {
                        VerifyCanonicalMesh(expected, mesh, key);
                        if(checkWelded)PreparedMeshExactStorage.AssertCanonical(mesh);
                    }
                    finally { Object.DestroyImmediate(expected); }
                    variants++; total += catalogue.Count(i, order);
                }
            if (variants != PreparedFortressBlueVistas.VariantCount)
                throw new InvalidOperationException("Incomplete F3 variant coverage.");
            Debug.Log($"[Prepared F3 vista] VERIFY_PASS: {variants} canonical meshes/prefabs, {total} stored triangles, exact source fingerprints; one shared material.");
        }

        // Evaluate the original translated generator against selected prepared data at
        // actual layout bounds. Report canonical float/axis effects rather than taking
        // different seed-dependent topology for granted. The Unity run must additionally
        // compare the same accepted site orders, view and frame.
        internal static string CompareFortressPrepared(float minX,float maxX,float minZ,float maxZ)
        {
            RequireEditMode();
            var sites = Fortress(minX,maxX,minZ,maxZ);
            int variants = 0, topologyMismatch = 0, axisMismatch = 0, attributeMismatch = 0;
            float dp = 0f, dn = 0f, du = 0f, dc = 0f;
            for (int i = 0; i < sites.Length; i++)
                for (int order = 0; order <= i; order++)
                {
                    var s = sites[i]; variants++;
                    string key = PreparedFortressBlueVistas.Key(i,order);
                    var prepared = ExistingMesh(MeshPath(key));
                    if (prepared == null) throw new InvalidOperationException("Missing " + key);
                    var legacy = GenerateFortressVistaMesh(s,order,key+" legacy");
                    try
                    {
                        var indices=prepared.GetIndices(0);var legacyIndices=legacy.GetIndices(0);
                        if(indices.Length!=legacyIndices.Length)
                        { topologyMismatch++; continue; }
                        var p = prepared.vertices; var q = legacy.vertices;
                        var pn = prepared.normals; var qn = legacy.normals;
                        var pc = prepared.colors; var qc = legacy.colors;
                        var pu = prepared.uv; var qu = legacy.uv;
                        var pa = prepared.uv2; var qa = legacy.uv2;
                        var at = new Vector3(s.X,0,s.Z);
                        bool different = false;
                        for(int j=0;j<indices.Length;j++)
                        {
                            int a=indices[j],b=legacyIndices[j];
                            float ep = (p[a]+at-q[b]).magnitude, en=(pn[a]-qn[b]).magnitude;
                            if (pa[a].x != qa[b].x) axisMismatch++;
                            var offset=pa[a].x<.5f?new Vector2(s.X,s.Z)*.58f:pa[a].x<1.5f?new Vector2(s.Z*.58f,0):new Vector2(s.X*.58f,0);
                            float eu=(pu[a]+offset-qu[b]).magnitude;
                            var cd=(Vector4)pc[a]-(Vector4)qc[b]; float ec=cd.magnitude;
                            dp=Mathf.Max(dp,ep);dn=Mathf.Max(dn,en);du=Mathf.Max(du,eu);dc=Mathf.Max(dc,ec);
                            different |= ep>.001f || en>.005f || eu>.001f || ec>.0001f;
                        }
                        if(different) attributeMismatch++;
                    }
                    finally { Object.DestroyImmediate(legacy); }
                }
            string report=$"[Prepared F3 vista] translation compare {variants} variants; topologyMismatch={topologyMismatch}; attributeMismatch={attributeMismatch}; axisMismatchVertices={axisMismatch}; maxPosition={dp:R}; maxNormal={dn:R}; maxUV={du:R}; maxColor={dc:R}";
            Debug.Log(report); return report;
        }
#endif
    }
}
