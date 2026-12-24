using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // Only use a pre-batched derivative when the original saved surface is actually
            // mounted. The procedural fallback and atlas-capture workflows remain untouched.
            internal bool TryMountPreparedAtlasProps(RedesignView view)
            {
                if (_mountedSurface == null || _captureProps || _authoredProps == null ||
                    (_level != 1 && _level != 2 && _level != 4)) return false;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("Podz.SkipPreparedAtlasProps", false) ||
                    UnityEditor.SessionState.GetBool(SurfaceCaptureState, false)) return false;
#endif
                bool onlyProtected = _level == 1 && HasF1Exterior;
                var prefab = Resources.Load<GameObject>(PreparedAtlasProps.ResourcePath(_level, onlyProtected));
                if (prefab == null || !prefab.TryGetComponent<PreparedAtlasProps>(out var data) ||
                    !data.Matches(_authoredProps, _propsKey, onlyProtected)) return false;

                GameObject mounted = null;
                try
                {
                    mounted = UnityEngine.Object.Instantiate(prefab, _host, false);
                    mounted.name = "Prepared atlas props " + PreparedAtlasProps.Id(_level, onlyProtected);
                    // This is intentionally the same material/MPB decision as Flush() used by
                    // the original AppendPrefabMeshes pipeline. Texture/material colors and the
                    // alpha role, UVs, tangent and triangle winding have already been baked.
                    foreach (var r in mounted.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (r.sharedMaterial == data.AtlasMaterial)
                        {
                            r.sharedMaterial = _mountedSurface.Atmosphere;
                            _mountedSurface.ApplyShaderState(r);
                        }
                        r.shadowCastingMode = ShadowCastingMode.Off;
                        r.receiveShadows = false;
                    }
                    _authoredCount = data.SourceCount;
                    view.Triangles += data.Triangles;
                    // Do not append persistent Mesh Assets or materials to view.Meshes /
                    // view.OwnedMaterials: RedesignView.OnDestroy destroys those transient lists.
                    Debug.Log($"[Prepared atlas props] Floor {_level}, protected={onlyProtected}: " +
                        $"{_authoredCount} source objects, {data.Triangles} triangles.");
                    return true;
                }
                catch (Exception e)
                {
                    if (mounted != null)
                    {
                        mounted.SetActive(false);
                        UnityEngine.Object.Destroy(mounted);
                    }
                    Debug.LogWarning("[Prepared atlas props] falling back to source meshes: " + e.Message);
                    return false;
                }
            }

#if UNITY_EDITOR
            const string PreparedAssetFolder = "Assets/Game/Dungeon/Locations/Resources/" + PreparedAtlasProps.ResourceFolder;

            // Source key is the current, exact millimetre canonical key serialized by
            // AuthoredFloorProps. Refuse unknown keys rather than assume a world layout.
            static void ParsePreparedKey(AuthoredFloorProps source, int floor,
                out FloorLayout layout, out Vector3 eye, out bool pilot, out bool composition)
            {
                string[] tokens = source.LayoutKey.Split('/');
                int rooms = floor == 4 ? 1 : 8;
                int expectedLength = 2 + rooms * 6 + 3 + (floor == 2 ? 6 : floor == 1 ? 2 : 0);
                if (tokens.Length != expectedLength ||
                    !int.TryParse(tokens[0], out int revision) || revision != PropsRevision ||
                    !int.TryParse(tokens[1], out int actualFloor) || actualFloor != floor)
                    throw new InvalidOperationException("Unknown AtlasProps LayoutKey: " + source.LayoutKey);
                int p = 2;
                float Next()
                {
                    if (!int.TryParse(tokens[p++], System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out int mm))
                        throw new InvalidOperationException("Invalid AtlasProps coordinate: " + source.LayoutKey);
                    return mm / 1000f;
                }
                Vector3 Take() => new Vector3(Next(), Next(), Next());
                layout = new FloorLayout();
                for (int i = 0; i < rooms; ++i) layout.Rooms.Add(new Bounds(Take(), Take()));
                eye = Take();
                pilot = composition = false;
                if (floor == 2)
                {
                    layout.TransitionEntrance = Take();
                    layout.TransitionForward = Take();
                }
                else if (floor == 1)
                {
                    if (!bool.TryParse(tokens[p++], out pilot) || !bool.TryParse(tokens[p++], out composition))
                        throw new InvalidOperationException("Unknown F1 AtlasProps palette key.");
                }
                if (p != tokens.Length) throw new InvalidOperationException("AtlasProps key parse incomplete.");
            }

            static void EnsurePreparedFolder(string path)
            {
                if (UnityEditor.AssetDatabase.IsValidFolder(path)) return;
                string parent = path.Substring(0, path.LastIndexOf('/'));
                string name = path.Substring(path.LastIndexOf('/') + 1);
                EnsurePreparedFolder(parent);
                if (string.IsNullOrEmpty(UnityEditor.AssetDatabase.CreateFolder(parent, name)))
                    throw new InvalidOperationException("Cannot create bake folder: " + path);
            }

            public static void BakePreparedAtlasProps()
            {
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Prepared AtlasProps bake requires Edit Mode.");
                foreach (int floor in new[] {1, 2, 4})
                {
                    var sourcePath = $"Assets/Game/Dungeon/Locations/Resources/Locations/AtlasProps/Floor_{floor:00}/Floor_{floor:00}.prefab";
                    var sourcePrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                    if (sourcePrefab == null || !sourcePrefab.TryGetComponent<AuthoredFloorProps>(out var source))
                        throw new InvalidOperationException("Missing editable AtlasProps: " + sourcePath);
                    ParsePreparedKey(source, floor, out var layout, out var eye, out bool pilot, out bool composition);
                    BakePreparedBranch(source, sourcePath, floor, layout, eye, pilot, composition, false);
                    if (floor == 1)
                        BakePreparedBranch(source, sourcePath, floor, layout, eye, pilot, composition, true);
                }
                UnityEditor.AssetDatabase.SaveAssets();
            }


            sealed class AtlasMarkerMigration
            {
                internal GameObject Root;
                internal PreparedAtlasProps Marker;
                internal string Path, BeforeHash, AfterHash, Guid;
                internal long RootId, MarkerId;
            }

            static void MigrationCheck(bool ok,string label)
            {
                if(!ok)throw new InvalidOperationException("[Prepared atlas exact migration] "+label);
            }

            static string MigrationTransformPath(Transform t,Transform root)
            {
                var parts=new Stack<string>();
                while(t!=root)
                {
                    MigrationCheck(t!=null,"foreign transform");
                    parts.Push(t.GetSiblingIndex()+":"+t.name);
                    t=t.parent;
                }
                return string.Join("/",parts);
            }

            // Called only after the authoritative authoring prefab has independently been rebuilt,
            // using the exact same Append algorithm and the new deterministic storage representation.
            static void StageAtlasExactMigration(GameObject rebuilt,string prefabPath,string bankPath,
                List<PreparedMeshExactStorage.Replacement> plans,List<AtlasMarkerMigration> markers)
            {
                var existing=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                MigrationCheck(existing!=null&&existing.name==rebuilt.name,"missing prefab "+prefabPath);
                var marker=existing.GetComponent<PreparedAtlasProps>();
                var fresh=rebuilt.GetComponent<PreparedAtlasProps>();
                MigrationCheck(marker!=null&&marker.SameMetadataForExactMigration(fresh),"marker metadata "+prefabPath);
                var oldTransforms=existing.GetComponentsInChildren<Transform>(true);
                var newTransforms=rebuilt.GetComponentsInChildren<Transform>(true);
                MigrationCheck(oldTransforms.Length==newTransforms.Length&&existing.GetComponentsInChildren<Collider>(true).Length==0&&
                    existing.GetComponentsInChildren<Behaviour>(true).Length==1,"static hierarchy "+prefabPath);
                for(int i=0;i<oldTransforms.Length;i++)
                {
                    var a=oldTransforms[i];var b=newTransforms[i];
                    MigrationCheck(MigrationTransformPath(a,existing.transform)==MigrationTransformPath(b,rebuilt.transform)&&
                        a.localPosition.Equals(b.localPosition)&&a.localRotation.Equals(b.localRotation)&&a.localScale.Equals(b.localScale)&&
                        a.gameObject.activeSelf==b.gameObject.activeSelf&&a.gameObject.layer==b.gameObject.layer,
                        "hierarchy/transform "+prefabPath);
                }
                var bank=new HashSet<Mesh>();
                foreach(var item in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(bankPath))if(item is Mesh m)bank.Add(m);
                var used=new HashSet<Mesh>();
                var oldFilters=existing.GetComponentsInChildren<MeshFilter>(true);
                var newFilters=rebuilt.GetComponentsInChildren<MeshFilter>(true);
                MigrationCheck(oldFilters.Length==newFilters.Length&&oldFilters.Length==bank.Count&&
                    existing.GetComponentsInChildren<MeshRenderer>(true).Length==oldFilters.Length,"filter/mesh counts "+prefabPath);
                for(int i=0;i<oldFilters.Length;i++)
                {
                    var a=oldFilters[i];var b=newFilters[i];
                    var ra=a.GetComponent<MeshRenderer>();var rb=b.GetComponent<MeshRenderer>();
                    MigrationCheck(MigrationTransformPath(a.transform,existing.transform)==MigrationTransformPath(b.transform,rebuilt.transform)&&
                        ra!=null&&rb!=null&&ra.enabled==rb.enabled&&ra.sharedMaterials.Length==1&&rb.sharedMaterials.Length==1&&
                        ra.sharedMaterial==rb.sharedMaterial&&ra.sharedMaterial!=null&&ra.sharedMaterial.shader!=null&&
                        ra.sharedMaterial.shader.name=="Podz/Redesign Atmosphere"&&
                        ra.shadowCastingMode==rb.shadowCastingMode&&ra.receiveShadows==rb.receiveShadows&&
                        ra.lightProbeUsage==rb.lightProbeUsage&&ra.reflectionProbeUsage==rb.reflectionProbeUsage&&
                        ra.motionVectorGenerationMode==rb.motionVectorGenerationMode&&ra.renderingLayerMask==rb.renderingLayerMask&&
                        ra.rendererPriority==rb.rendererPriority&&ra.sortingLayerID==rb.sortingLayerID&&ra.sortingOrder==rb.sortingOrder&&
                        ra.allowOcclusionWhenDynamic==rb.allowOcclusionWhenDynamic&&ra.probeAnchor==rb.probeAnchor&&
                        ra.lightProbeProxyVolumeOverride==rb.lightProbeProxyVolumeOverride,
                        "renderer/material/transform "+prefabPath);
                    var ma=a.sharedMesh;var mb=b.sharedMesh;
                    MigrationCheck(ma!=null&&mb!=null&&ma.name==mb.name&&bank.Contains(ma)&&used.Add(ma)&&
                        UnityEditor.AssetDatabase.GetAssetPath(ma)==bankPath,"mesh bank ownership "+prefabPath);
                    Mesh compact=null;
                    try
                    {
                        compact=PreparedMeshExactStorage.OptimizeCopy(ma);
                        // Stronger than a count/hash: each vertex record and its original triangle order,
                        // source mesh channels and bounds, deterministic canonical buffer match.
                        PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(compact),PreparedMeshExactStorage.Read(mb));
                        plans.Add(PreparedMeshExactStorage.Prepare(ma,compact));compact=null;
                    }
                    finally{if(compact!=null)UnityEngine.Object.DestroyImmediate(compact);}
                }
                MigrationCheck(bank.SetEquals(used),"orphans "+prefabPath);
                MigrationCheck(UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(existing,out string guid,out long rootId)&&rootId!=0,"prefab local ID "+prefabPath);
                MigrationCheck(UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(marker,out string mguid,out long markerId)&&markerId!=0&&mguid==guid,
                    "marker local ID "+prefabPath);
                markers.Add(new AtlasMarkerMigration{Root=existing,Marker=marker,Path=prefabPath,
                    Guid=guid,RootId=rootId,MarkerId=markerId,BeforeHash=marker.SourceDependencyHash,AfterHash=fresh.SourceDependencyHash});
            }

            static void SaveVerifiedMarkers(List<AtlasMarkerMigration> markers)
            {
                var changed = new List<AtlasMarkerMigration>();
                try
                {
                    foreach(var p in markers)
                    {
                        var currentSourcePath=UnityEditor.AssetDatabase.GetAssetPath(p.Marker.Source.gameObject);
                        MigrationCheck(PreparedAtlasProps.SourceFingerprint(currentSourcePath)==p.AfterHash,"source changed during migration "+p.Path);
                        p.Marker.RefreshVerifiedFingerprint(p.BeforeHash,p.AfterHash);changed.Add(p);
                        UnityEditor.EditorUtility.SetDirty(p.Marker);
                        MigrationCheck(UnityEditor.PrefabUtility.SavePrefabAsset(p.Root)!=null,"save existing prefab "+p.Path);
                        p.Root=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(p.Path);
                        p.Marker=p.Root.GetComponent<PreparedAtlasProps>();
                        MigrationCheck(UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(p.Root,out string guid,out long rootId)&&
                            guid==p.Guid&&rootId==p.RootId&&
                            UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(p.Marker,out string mguid,out long markerId)&&
                            mguid==p.Guid&&markerId==p.MarkerId,"preserve prefab+marker IDs "+p.Path);
                        Debug.Log("[Prepared atlas exact migration] refreshed verified source fingerprint "+p.Path);
                    }
                    UnityEditor.AssetDatabase.SaveAssets();
                    new PreparedAtlasPropsBuildCheck().OnPreprocessBuild(null);
                }
                catch
                {
                    foreach(var p in changed)
                    {
                        var restoreRoot=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(p.Path);
                        var restoreMarker=restoreRoot.GetComponent<PreparedAtlasProps>();
                        if(restoreMarker.SourceDependencyHash==p.AfterHash)
                        {
                            restoreMarker.RefreshVerifiedFingerprint(p.AfterHash,p.BeforeHash);
                            UnityEditor.EditorUtility.SetDirty(restoreMarker);
                            UnityEditor.PrefabUtility.SavePrefabAsset(restoreRoot);
                        }
                    }
                    UnityEditor.AssetDatabase.SaveAssets();throw;
                }
            }

            internal static void CompactExistingPreparedAtlasStorage()
            {
                PreparedMeshExactStorage.EditOnly();
                var plans=new List<PreparedMeshExactStorage.Replacement>();
                var markers=new List<AtlasMarkerMigration>();
                try
                {
                    foreach(int floor in new[]{1,2,4})
                    {
                        var sourcePath=$"Assets/Game/Dungeon/Locations/Resources/Locations/AtlasProps/Floor_{floor:00}/Floor_{floor:00}.prefab";
                        var root=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
                        MigrationCheck(root!=null&&root.TryGetComponent<AuthoredFloorProps>(out _),"source missing "+sourcePath);
                        var source=root.GetComponent<AuthoredFloorProps>();
                        ParsePreparedKey(source,floor,out var layout,out var eye,out bool pilot,out bool composition);
                        BakePreparedBranch(source,sourcePath,floor,layout,eye,pilot,composition,false,plans,markers);
                        if(floor==1)BakePreparedBranch(source,sourcePath,floor,layout,eye,pilot,composition,true,plans,markers);
                    }
                    MigrationCheck(plans.Count==56&&markers.Count==4,"expected 56 meshes / 4 branches");
                    // The bank mutation transaction retains originals in memory, and rolls back if
                    // refreshing controlled marker fingerprints / prefab validation fails.
                    PreparedMeshExactStorage.ApplyPrepared(plans,()=>SaveVerifiedMarkers(markers));
                    Debug.Log("[Prepared atlas exact migration] PASS branches=4 meshes=56; authoritative regeneration, indexed exact streams, prefab GUID/localIDs and source fingerprints verified.");
                }
                finally{PreparedMeshExactStorage.DisposeReplacements(plans);}
            }

            static void BakePreparedBranch(AuthoredFloorProps source, string sourcePath, int floor,
                FloorLayout layout, Vector3 eye, bool pilot, bool composition, bool onlyProtected,
                List<PreparedMeshExactStorage.Replacement> migration=null,List<AtlasMarkerMigration> markerPlans=null)
            {
                string id = PreparedAtlasProps.Id(floor, onlyProtected);
                string folder = PreparedAssetFolder + "/" + id;
                string prefabPath = folder + "/" + id + ".prefab";
                // Never silently overwrite an existing derived prefab: stale asset requires explicit
                // reviewed regeneration after source edits.
                if (migration==null && UnityEditor.AssetDatabase.IsValidFolder(folder))
                {
                    var previous = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
                    if (previous != null && previous.TryGetComponent<PreparedAtlasProps>(out var old) &&
                        old.Matches(source, source.LayoutKey, onlyProtected))
                    {
                        Debug.Log("[Prepared atlas props] already current: " + id);
                        return;
                    }
                    throw new InvalidOperationException("Prepared AtlasProps folder is stale or incomplete: " + folder);
                }

                var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                GameObject root = null;
                try
                {
                    root = new GameObject(id);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
                    var b = new Backdrop(root.transform, root.transform, layout, floor, eye);
                    b._referencePilot = pilot;
                    b._compositionStudy = composition;
                    b._authoredProps = source;
                    b._propsKey = b.GetPropsKey();
                    if (!b.Ready || b._propsKey != source.LayoutKey)
                        throw new InvalidOperationException("Prepared floor layout/material mismatch: " + id);

                    // Use the existing exact selection and triangle append implementation, not
                    // a new mesh combiner. The F1 protected branch invokes precisely the
                    // original Keep predicate with guide-lantern anchors and footprint checks.
                    if (onlyProtected) b.AppendF1ProtectedProps();
                    else b.AppendAuthoredProps();

                    // This bake starts with empty chunks and saves ONLY the selected AtlasProps
                    // stage. All other runtime or baked surfaces/effects stay unmodified.
                    if (b._authoredCount <= 0) throw new InvalidOperationException("No source AtlasProps: " + id);
                    int triangles = 0, renders = 0;
                    var meshList = new List<Mesh>();
                    var atlasMat = b._material;
                    bool HasData(Chunk ch)
                        => ch != null && ch.V.Count > 0 && ch.V.Count % 3 == 0 &&
                           ch.N.Count == ch.V.Count && ch.C.Count == ch.V.Count &&
                           (ch.U == null || ch.U.Count == ch.V.Count);
                    void Emit(Dictionary<Vector2Int, Chunk> cells, Material material, bool atlas)
                    {
                        if (material == null) throw new InvalidOperationException("Missing prepared material.");
                        foreach (var pair in cells)
                        {
                            var ch = pair.Value;
                            if (!HasData(ch)) throw new InvalidOperationException("Invalid prepared chunk.");
                            var label = $"Sector_{pair.Key.x}_{pair.Key.y}";
                            var sector = root.transform.Find(label);
                            if (sector == null)
                            {
                                sector = new GameObject(label).transform;
                                sector.SetParent(root.transform, false);
                            }
                            var node = new GameObject(atlas ? "Atlas" : material.name);
                            node.transform.SetParent(sector, false);
                            // Match Flush(): vertices are relative to the floor's identity origin.
                            // Sectors are hierarchy grouping only; no positional shift is introduced.
                            var mesh = b.CreateVisualMesh(ch, $"{id}_{label}_{renders:000}");
                            if(material.shader!=null&&material.shader.name=="Podz/Redesign Atmosphere")
                                mesh=PreparedMeshExactStorage.CompactAndDestroyTransient(mesh);
                            mesh.hideFlags = HideFlags.None;
                            meshList.Add(mesh);
                            node.AddComponent<MeshFilter>().sharedMesh = mesh;
                            var renderer = node.AddComponent<MeshRenderer>();
                            renderer.sharedMaterial = material;
                            renderer.shadowCastingMode = ShadowCastingMode.Off;
                            renderer.receiveShadows = false;
                            triangles += ch.V.Count / 3;
                            renders++;
                        }
                    }
                    Emit(b._chunks, atlasMat, true);
                    foreach (var group in b._materialChunks) Emit(group.Value, group.Key, false);
                    if (triangles == 0 || renders == 0) throw new InvalidOperationException("No prepared meshes: " + id);
                    root.AddComponent<PreparedAtlasProps>().Configure(source, onlyProtected, atlasMat,
                        b._authoredCount, triangles, renders,
                        PreparedAtlasProps.SourceFingerprint(sourcePath));
                    if(migration!=null)
                    {
                        StageAtlasExactMigration(root,prefabPath,folder+"/Meshes.asset",migration,markerPlans);
                        return;
                    }
                    EnsurePreparedFolder(folder);
                    string bankPath = folder + "/Meshes.asset";
                    var bank = ScriptableObject.CreateInstance<FloorSurfaceMeshBank>();
                    UnityEditor.AssetDatabase.CreateAsset(bank, bankPath);
                    foreach (var mesh in meshList) UnityEditor.AssetDatabase.AddObjectToAsset(mesh, bankPath);
                    UnityEditor.AssetDatabase.SaveAssets();
                    var result = UnityEditor.PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool ok);
                    if (!ok || result == null || !result.TryGetComponent<PreparedAtlasProps>(out var saved) ||
                        !saved.Matches(source, source.LayoutKey, onlyProtected))
                        throw new InvalidOperationException("Prepared prefab did not validate: " + prefabPath);
                    Debug.Log($"[Prepared atlas props bake] {id}: {b._authoredCount} editable source objects; " +
                        $"{renders} batched MeshRenderers, {triangles} triangles -> {prefabPath}");
                }
                finally
                {
                    if (root != null)
                    {
                        foreach (var f in root.GetComponentsInChildren<MeshFilter>(true))
                            if (f.sharedMesh != null && !UnityEditor.EditorUtility.IsPersistent(f.sharedMesh))
                                UnityEngine.Object.DestroyImmediate(f.sharedMesh);
                    }
                    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                }
            }
#endif
        }
    }
}