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
            // The legacy caller still owns the exact 13-renderer guard, old
            // renderer masks and AddArchPierPair. This function changes only
            // how that one visual mesh is obtained.
            bool TryMountPreparedFortressPassage(RedesignView view, Transform source, Transform floor,
                Matrix4x4 frame, float half, string label)
            {
                // Only wrapped canonical stock passages use this derivative.
                // Direct Floor remains null, matching the legacy half=0 branch.
                if (_level != 3 || _atlas == null || _material == null || source == null ||
                    floor != null || half != 0f ||
                    !source.TryGetComponent<FortressGeometryBlock>(out var block) ||
                    !PreparedFortressPassage.TryGetWrappedFloor(block, out var nestedFloor) ||
                    _host.parent != _world || _host.localPosition != Vector3.zero ||
                    _host.localRotation != Quaternion.identity || _host.localScale != Vector3.one ||
                    !RigidCardinalPassageFrame(frame)) return false;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("Podz.SkipPreparedFortressPassages", false)) return false;
#endif
                int key = Mathf.RoundToInt(block.PassageLength * 10f);
                if (!PreparedFortressPassage.IsStock(key)) return false;
                GameObject instance = null;
                try
                {
                    var prefab = Resources.Load<GameObject>(PreparedFortressPassage.ResourcePath(key));
                    if (prefab == null || !prefab.TryGetComponent<PreparedFortressPassage>(out var data) ||
                        !data.Matches(block, nestedFloor, key, _material)) return false;
#if UNITY_EDITOR
                    // Detect changed source/derivative during editor play too; cached
                    // per imported source+prepared token, never used as a disk signature.
                    if (!PreparedPassageCurrentInEditor(data, key)) return false;
#endif
                    instance = UnityEngine.Object.Instantiate(prefab, _host, false);
                    instance.name = label;
                    instance.transform.SetLocalPositionAndRotation((Vector3)frame.GetColumn(3), frame.rotation);
                    instance.transform.localScale = Vector3.one;
                    var renderer = instance.GetComponent<MeshRenderer>();
                    renderer.sharedMaterial = _material;
                    BindAtlas(renderer);
                    BindReferenceGrotto(renderer);
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                    view.Triangles += data.Triangles;
                    // Do not register the asset in view.Meshes/OwnedMaterials:
                    // RedesignView.OnDestroy destroys those transient resources.
                    Debug.Log($"[Prepared fortress passage] {label}, key={key}, triangles={data.Triangles}");
                    return true;
                }
                catch (Exception e)
                {
                    if (instance != null)
                    {
                        instance.SetActive(false);
                        UnityEngine.Object.Destroy(instance);
                    }
                    Debug.LogWarning("[Prepared fortress passage] using original geometry: " + e.Message);
                    return false;
                }
            }

            static bool RigidCardinalPassageFrame(Matrix4x4 frame)
            {
                const float e = .00002f;
                var x = (Vector3)frame.GetColumn(0);
                var y = (Vector3)frame.GetColumn(1);
                var z = (Vector3)frame.GetColumn(2);
                var p = (Vector3)frame.GetColumn(3);
                if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z) ||
                    float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z) ||
                    Mathf.Abs(frame[3,0]) > e || Mathf.Abs(frame[3,1]) > e || Mathf.Abs(frame[3,2]) > e ||
                    Mathf.Abs(frame[3,3]-1f) > e ||
                    Mathf.Abs(x.sqrMagnitude-1f) > e || Mathf.Abs(y.sqrMagnitude-1f) > e ||
                    Mathf.Abs(z.sqrMagnitude-1f) > e || Mathf.Abs(Vector3.Dot(x,y)) > e ||
                    Mathf.Abs(Vector3.Dot(x,z)) > e || Mathf.Abs(Vector3.Dot(y,z)) > e ||
                    (y-Vector3.up).sqrMagnitude > e*e ||
                    Mathf.Abs(Vector3.Dot(Vector3.Cross(x,y),z)-1f) > e)
                    return false;
                // The stock floor generator has only cardinal, upright corridor frames.
                return Mathf.Abs(z.y) <= e && Mathf.Max(Mathf.Abs(z.x), Mathf.Abs(z.z)) >= 1f-e &&
                    Mathf.Min(Mathf.Abs(z.x), Mathf.Abs(z.z)) <= e;
            }

#if UNITY_EDITOR
            const string PreparedPassageFolder = "Assets/Game/Dungeon/Locations/Resources/" + PreparedFortressPassage.ResourceFolder;
            const string SharedArcMeshPath = PreparedPassageFolder + "/SharedWrappedArc.asset";
            static readonly Dictionary<int, (Hash128 sourceToken, Hash128 derivativeToken, bool valid)> PreparedPassageChecks = new();

            static string PreparedPassagePath(int key)
                => "Assets/Game/Dungeon/Locations/Resources/" + PreparedFortressPassage.ResourcePath(key) + ".prefab";

            static bool PreparedPassageCurrentInEditor(PreparedFortressPassage data, int key)
            {
                string sourcePath = PreparedFortressPassage.SourcePath(key);
                string derivativePath = PreparedPassagePath(key);
                var st = UnityEditor.AssetDatabase.GetAssetDependencyHash(sourcePath);
                var dt = UnityEditor.AssetDatabase.GetAssetDependencyHash(derivativePath);
                if (PreparedPassageChecks.TryGetValue(key, out var previous) &&
                    previous.sourceToken == st && previous.derivativeToken == dt)
                    return previous.valid;
                bool valid = data.SourceFingerprintValue == PreparedFortressPassage.ComputeSourceFingerprint(key) &&
                    data.MeshFingerprintValue == PreparedFortressPassage.ComputeMeshFingerprint(data.GetComponent<MeshFilter>().sharedMesh);
                PreparedPassageChecks[key] = (st,dt,valid);
                return valid;
            }

            static void EnsurePreparedPassageFolder(string path)
            {
                if (UnityEditor.AssetDatabase.IsValidFolder(path)) return;
                string parent = path.Substring(0,path.LastIndexOf('/'));
                string name = path.Substring(path.LastIndexOf('/')+1);
                EnsurePreparedPassageFolder(parent);
                if (string.IsNullOrEmpty(UnityEditor.AssetDatabase.CreateFolder(parent,name)))
                    throw new InvalidOperationException("Cannot create passage bake folder: " + path);
            }

            static FortressGeometryBlock LoadPreparedPassageSource(int key, out Transform floor)
            {
                string path = PreparedFortressPassage.SourcePath(key);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null || !prefab.TryGetComponent<FortressGeometryBlock>(out var block) ||
                    block.RoomSize != Vector2.zero || Mathf.RoundToInt(block.PassageLength * 10f) != key)
                    throw new InvalidOperationException("Invalid stock passage source: " + path);
                if (!PreparedFortressPassage.TryGetWrappedFloor(block, out floor) ||
                    Mathf.Abs(floor.localScale.z - (block.PassageLength + .1f)) > .001f)
                    throw new InvalidOperationException("Unexpected stock passage floor: " + path);
                int arch = 0;
                foreach (var renderer in prefab.GetComponentsInChildren<MeshRenderer>(false))
                    if (renderer.enabled && renderer.GetComponent<Collider>() == null &&
                        (renderer.name == "ArchSupport" || renderer.name == "ArchStone")) ++arch;
                if (arch != 13)
                    throw new InvalidOperationException("Legacy 13-renderer passage guard differs: " + path);
                return block;
            }

            static float LegacyPreparedPassageHalf(FortressGeometryBlock source)
            {
                // Intentionally identical to RepairFortressContinuity, not the
                // actual nested floor dimensions. The latter are only signature data.
                var directFloor = source.transform.Find("Floor");
                float half = directFloor == null ? 0f : Mathf.Abs(directFloor.localScale.z)*.5f;
                if (half != 0f)
                    throw new InvalidOperationException("Prepared wrapped stock passage must use the legacy arc-only branch.");
                return half;
            }
            Chunk BuildPreparedPassageChunk(Matrix4x4 frame, float half)
            {
                // This is exactly the chunk collection from FortressVisualModule.
                // Original EmitFortressArc/BridgeBed are called without modification.
                var old = _activeChunks;
                var cells = new Dictionary<Vector2Int, Chunk>();
                _activeChunks = cells;
                try
                {
                    EmitFortressArc(frame);
                    if (half >= .6f && half < 5f) EmitFortressBridgeBed(frame, half);
                }
                finally { _activeChunks = old; }
                var merged = new Chunk();
                foreach (var cell in cells.Values)
                {
                    merged.V.AddRange(cell.V);
                    merged.N.AddRange(cell.N);
                    merged.C.AddRange(cell.C);
                }
                if (merged.V.Count != PreparedFortressPassage.ExpectedTriangles*3 ||
                    merged.N.Count != merged.V.Count || merged.C.Count != merged.V.Count)
                    throw new InvalidOperationException("Prepared stock passage triangle payload differs.");
                return merged;
            }

            // Chunk order can change at translated 25m cell boundaries. Compare
            // complete triangles including ordered winding, transformed positions,
            // normals and exact pigment, not only a triangle count.
            void VerifyPreparedPassageFrames(Mesh mesh, float half)
            {
                var v = mesh.vertices;
                var n = mesh.normals;
                var c = mesh.colors;
                var indices = mesh.GetTriangles(0);
                foreach (var origin in new[] { Vector3.zero, new Vector3(7f,0,14f),
                    new Vector3(28f,0,35f), new Vector3(40f,0,42f) })
                    for (int yaw = 0; yaw < 4; ++yaw)
                    {
                        var frame = Matrix4x4.TRS(origin, Quaternion.Euler(0, yaw*90f, 0), Vector3.one);
                        if (!RigidCardinalPassageFrame(frame))
                            throw new InvalidOperationException("Cardinal verification frame invalid.");
                        var expected = BuildPreparedPassageChunk(frame, half);
                        var tv = new Vector3[v.Length];
                        var tn = new Vector3[n.Length];
                        for (int i = 0; i < v.Length; ++i)
                        {
                            tv[i] = frame.MultiplyPoint3x4(v[i]);
                            tn[i] = frame.MultiplyVector(n[i]).normalized;
                        }
                        var used = new bool[indices.Length/3];
                        const float positionEpsilon = .00005f;
                        const float normalEpsilon = .99999f;
                        bool VertexMatches(int expectedIndex, int index)
                            => (expected.V[expectedIndex]-tv[index]).sqrMagnitude <= positionEpsilon*positionEpsilon &&
                               Vector3.Dot(expected.N[expectedIndex], tn[index]) >= normalEpsilon &&
                               expected.C[expectedIndex].Equals(c[index]);
                        for (int i = 0; i < expected.V.Count; i += 3)
                        {
                            int found = -1;
                            for (int j = 0; j < indices.Length; j += 3)
                            {
                                if (used[j/3] || !VertexMatches(i,indices[j]) ||
                                    !VertexMatches(i+1,indices[j+1]) || !VertexMatches(i+2,indices[j+2])) continue;
                                found = j/3;
                                break;
                            }
                            if (found < 0) throw new InvalidOperationException($"Prepared passage transform differs: origin={origin}, yaw={yaw*90}.");
                            used[found] = true;
                        }
                    }
            }

            static void ValidatePreparedPassage(int key, bool require, bool verifyFrames, bool allowStaleSource = false)
            {
                var path = PreparedPassagePath(key);
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    if (require) throw new InvalidOperationException("Missing prepared passage: " + path);
                    return; // no derivative means ordinary fallback
                }
                var source = LoadPreparedPassageSource(key, out var floor);
                var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                GameObject root = null;
                Mesh expectedMesh = null;
                try
                {
                    root = new GameObject("Prepared passage verification");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                    var b = new Backdrop(root.transform,root.transform,null,3,Vector3.zero);
                    if (!b.Ready || !prefab.TryGetComponent<PreparedFortressPassage>(out var marker) ||
                        !marker.Matches(source,floor,key,b._material) ||
                        (!allowStaleSource && marker.SourceFingerprintValue != PreparedFortressPassage.ComputeSourceFingerprint(key)))
                        throw new InvalidOperationException("Prepared fortress passage source/signature differs: " + path);
                    float half = LegacyPreparedPassageHalf(source);
                    var mesh = prefab.GetComponent<MeshFilter>().sharedMesh;
                    if (UnityEditor.AssetDatabase.GetAssetPath(mesh) != SharedArcMeshPath)
                        throw new InvalidOperationException("Prepared stock variants must share the one wrapped arc mesh: " + path);
                    expectedMesh = b.CreateVisualMesh(b.BuildPreparedPassageChunk(Matrix4x4.identity,half),"Expected passage");
                    string actual = PreparedFortressPassage.ComputeMeshFingerprint(mesh);
                    string expected = PreparedFortressPassage.ComputeMeshFingerprint(expectedMesh);
                    if (actual != marker.MeshFingerprintValue || actual != expected)
                        throw new InvalidOperationException("Prepared fortress passage mesh does not match current source geometry: " + path);
                    if (verifyFrames) b.VerifyPreparedPassageFrames(mesh,half);
                    Debug.Log($"[Prepared fortress passage validation] key={key}; triangles={marker.Triangles}; " +
                        $"source hash and regenerated exact mesh hash match; {(verifyFrames ? "16 cardinal frames checked" : "local geometry exact")}.");
                }
                finally
                {
                    if (expectedMesh != null) UnityEngine.Object.DestroyImmediate(expectedMesh);
                    UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                }
            }

            internal static void ValidatePreparedFortressPassages(bool requireAll)
            {
                foreach (int key in PreparedFortressPassage.StockKeys)
                    ValidatePreparedPassage(key,requireAll,requireAll);
            }

            // Re-authoritative validation for all existing stock derivatives before
            // updating only their source digest. No prefab/mesh is recreated, and
            // a geometry mismatch prevents all writes. New/broken banks use Bake.
            sealed class PassageRefresh
            {
                internal int Key;
                internal string Path, Before, After, RootGuid, MarkerGuid, MeshGuid, SourceGuid, FloorGuid;
                internal long RootId, MarkerId, MeshId, SourceId, FloorId;
            }
            static (string guid, long id) PassageIdentity(UnityEngine.Object asset)
            {
                if (asset == null || !UnityEditor.EditorUtility.IsPersistent(asset) ||
                    !UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset,out string guid,out long id) ||
                    string.IsNullOrEmpty(guid) || id==0)
                    throw new InvalidOperationException("Prepared passage persistent identity unavailable.");
                return (guid,id);
            }
            static PreparedFortressPassage CheckPassageRefreshIdentity(PassageRefresh plan)
            {
                var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(plan.Path);
                if(prefab==null||!prefab.TryGetComponent<PreparedFortressPassage>(out var marker))
                    throw new InvalidOperationException("Prepared passage disappeared: "+plan.Path);
                var mesh=marker.GetComponent<MeshFilter>().sharedMesh;
                var source=LoadPreparedPassageSource(plan.Key,out var floor);
                if(PassageIdentity(prefab)!=(plan.RootGuid,plan.RootId)||
                   PassageIdentity(marker)!=(plan.MarkerGuid,plan.MarkerId)||
                   PassageIdentity(mesh)!=(plan.MeshGuid,plan.MeshId)||
                   PassageIdentity(source)!=(plan.SourceGuid,plan.SourceId)||
                   PassageIdentity(floor)!=(plan.FloorGuid,plan.FloorId)||
                   UnityEditor.AssetDatabase.GetAssetPath(mesh)!=SharedArcMeshPath)
                    throw new InvalidOperationException("Prepared passage identity changed: "+plan.Path);
                return marker;
            }
            static void WritePassageRefresh(PassageRefresh p,string from,string to)
            {
                var marker=CheckPassageRefreshIdentity(p);
                if(marker.SourceFingerprintValue!=from)
                    throw new InvalidOperationException("Prepared passage source digest changed unexpectedly: "+p.Path);
                var edit=new UnityEditor.SerializedObject(marker);
                var property=edit.FindProperty("sourceFingerprint");
                if(property==null||property.stringValue!=from)throw new InvalidOperationException("Prepared passage digest property missing.");
                property.stringValue=to;
                edit.ApplyModifiedPropertiesWithoutUndo();
                UnityEditor.EditorUtility.SetDirty(marker);
                if(UnityEditor.PrefabUtility.SavePrefabAsset(marker.gameObject)==null ||
                   CheckPassageRefreshIdentity(p).SourceFingerprintValue!=to)
                    throw new InvalidOperationException("Prepared passage save/identity verification failed: "+p.Path);
            }
            [UnityEditor.MenuItem("Podz/Environment/Refresh existing prepared fortress passages exactly")]
            internal static void RefreshPreparedFortressPassages()
            {
                if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode||UnityEditor.EditorApplication.isCompiling)
                    throw new InvalidOperationException("Prepared fortress passage refresh requires idle Edit Mode.");
                var plans=new List<PassageRefresh>();
                var seen=new HashSet<string>(StringComparer.Ordinal);
                foreach(int key in PreparedFortressPassage.StockKeys)
                {
                    // Regenerate the authoritative exact mesh and verify all 16
                    // cardinal frames. Only the old source digest is ignored.
                    ValidatePreparedPassage(key,true,true,true);
                    string path=PreparedPassagePath(key);
                    var prefab=UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    var data=prefab.GetComponent<PreparedFortressPassage>();
                    var mesh=data.GetComponent<MeshFilter>().sharedMesh;
                    var source=LoadPreparedPassageSource(key,out var floor);
                    var rootIdentity=PassageIdentity(prefab);var markerIdentity=PassageIdentity(data);
                    var meshIdentity=PassageIdentity(mesh);var sourceIdentity=PassageIdentity(source);
                    var floorIdentity=PassageIdentity(floor);
                    if(!seen.Add(rootIdentity.guid)||markerIdentity.guid!=rootIdentity.guid||
                       floorIdentity.guid!=sourceIdentity.guid||rootIdentity.guid==sourceIdentity.guid)
                        throw new InvalidOperationException("Prepared passage identity/ownership conflict: "+path);
                    plans.Add(new PassageRefresh{Key=key,Path=path,Before=data.SourceFingerprintValue,
                        After=PreparedFortressPassage.ComputeSourceFingerprint(key),
                        RootGuid=rootIdentity.guid,RootId=rootIdentity.id,MarkerGuid=markerIdentity.guid,MarkerId=markerIdentity.id,
                        MeshGuid=meshIdentity.guid,MeshId=meshIdentity.id,SourceGuid=sourceIdentity.guid,SourceId=sourceIdentity.id,
                        FloorGuid=floorIdentity.guid,FloorId=floorIdentity.id});
                }
                if(plans.Count!=PreparedFortressPassage.StockKeys.Length||plans.Count!=5)
                    throw new InvalidOperationException("Prepared passage stock catalogue incomplete.");
                var changed=new List<PassageRefresh>();
                try
                {
                    foreach(var p in plans)
                    {
                        if(PreparedFortressPassage.ComputeSourceFingerprint(p.Key)!=p.After)
                            throw new InvalidOperationException("Prepared passage source changed during verification: "+p.Path);
                        if(p.Before==p.After)continue;
                        // Register before mutation so a save exception also rolls back.
                        changed.Add(p);
                        WritePassageRefresh(p,p.Before,p.After);
                    }
                    UnityEditor.AssetDatabase.SaveAssets();
                    foreach(var p in plans)CheckPassageRefreshIdentity(p);
                    ValidatePreparedFortressPassages(true);
                    Debug.Log($"[Prepared fortress passage refresh] PASS keys={plans.Count}; updated={changed.Count}; exact shared mesh, frames, GUID/localIDs unchanged.");
                }
                catch(Exception failure)
                {
                    var errors=new List<Exception>{failure};
                    for(int i=changed.Count-1;i>=0;i--)
                    {
                        var p=changed[i];
                        try
                        {
                            var marker=CheckPassageRefreshIdentity(p);
                            if(marker.SourceFingerprintValue==p.After)WritePassageRefresh(p,p.After,p.Before);
                            else if(marker.SourceFingerprintValue!=p.Before)
                                throw new InvalidOperationException("Unexpected digest during passage rollback: "+p.Path);
                        }
                        catch(Exception rollback){errors.Add(rollback);}
                    }
                    try{UnityEditor.AssetDatabase.SaveAssets();}catch(Exception rollback){errors.Add(rollback);}
                    throw new AggregateException("Prepared passage refresh failed; rollback attempted.",errors);
                }
                finally{PreparedPassageChecks.Clear();}
            }
            internal static void BakePreparedFortressPassages()
            {
                if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                    throw new InvalidOperationException("Prepared fortress passage bake requires Edit Mode.");
                foreach (int key in PreparedFortressPassage.StockKeys)
                {
                    string id = PreparedFortressPassage.Id(key);
                    string folder = PreparedPassageFolder + "/" + id;
                    string path = PreparedPassagePath(key);
                    if (UnityEditor.AssetDatabase.IsValidFolder(folder))
                    {
                        // Never overwrite a derivative or source silently.
                        ValidatePreparedPassage(key,true,true);
                        continue;
                    }
                    var source = LoadPreparedPassageSource(key,out var floor);
                    var scene = UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                    GameObject root = null;
                    Mesh mesh = null;
                    try
                    {
                        root = new GameObject(id);
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,scene);
                        var b = new Backdrop(root.transform,root.transform,null,3,Vector3.zero);
                        if (!b.Ready) throw new InvalidOperationException("Missing atmosphere material for passage bake.");
                        float half = LegacyPreparedPassageHalf(source);
                        mesh = b.CreateVisualMesh(b.BuildPreparedPassageChunk(Matrix4x4.identity,half),"Fortress passage - shared wrapped arc");
                        mesh.hideFlags = HideFlags.None;
                        b.VerifyPreparedPassageFrames(mesh,half);
                        // Every wrapped stock length has identical arc-only geometry.
                        // Verify the exact digest before reusing a single shared asset,
                        // rather than writing five byte-identical Mesh Assets.
                        EnsurePreparedPassageFolder(PreparedPassageFolder);
                        var shared = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(SharedArcMeshPath);
                        string digest = PreparedFortressPassage.ComputeMeshFingerprint(mesh);
                        if (shared == null)
                        {
                            if (UnityEditor.AssetDatabase.LoadMainAssetAtPath(SharedArcMeshPath) != null)
                                throw new InvalidOperationException("Unexpected shared wrapped arc asset.");
                            UnityEditor.AssetDatabase.CreateAsset(mesh,SharedArcMeshPath);
                            shared = mesh;
                        }
                        else if (PreparedFortressPassage.ComputeMeshFingerprint(shared) != digest)
                            throw new InvalidOperationException("Shared wrapped arc does not match the current source mesh.");
                        var filter = root.AddComponent<MeshFilter>();
                        filter.sharedMesh = shared;
                        var renderer = root.AddComponent<MeshRenderer>();
                        renderer.sharedMaterial = b._material;
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                        renderer.receiveShadows = false;
                        root.AddComponent<PreparedFortressPassage>().Configure(source,floor,key,shared,
                            PreparedFortressPassage.ComputeSourceFingerprint(key),digest);
                        EnsurePreparedPassageFolder(folder);
                        UnityEditor.AssetDatabase.SaveAssets();
                        var result = UnityEditor.PrefabUtility.SaveAsPrefabAsset(root,path,out bool ok);
                        if (!ok || result == null)
                            throw new InvalidOperationException("Cannot save prepared passage: " + path);
                        ValidatePreparedPassage(key,true,true);
                    }
                    finally
                    {
                        if (mesh != null && !UnityEditor.EditorUtility.IsPersistent(mesh))
                            UnityEngine.Object.DestroyImmediate(mesh);
                        UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                    }
                }
                UnityEditor.AssetDatabase.SaveAssets();
                PreparedPassageChecks.Clear();
            }
#endif
        }
    }
}