using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
#endif

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            static bool CanonicalNearRoom(FortressGeometryBlock block)
            {
                int x=Mathf.RoundToInt(block.transform.localPosition.x/FloorGenerator.Cell);
                int z=Mathf.RoundToInt(block.transform.localPosition.z/FloorGenerator.Cell);
                return x>=0&&z>=0&&x<FloorGenerator.Grid&&z<FloorGenerator.Grid&&
                    block.name==$"Room_{x}_{z}"&&block.Openings>=1&&block.Openings<16&&
                    PreparedFortressNear.Same(block.transform.localPosition,new Vector3(x*FloorGenerator.Cell,0,z*FloorGenerator.Cell))&&
                    PreparedFortressNear.Same(block.transform.localRotation,Quaternion.identity);
            }

            // Called only inside the existing BuildNear pass, before its source
            // traversal. A module is accepted atomically: original renderer list
            // and edge observations are unchanged if any source/FloorY check fails.
            HashSet<MeshFilter> MountPreparedFortressNear(RedesignView view, out int walls)
            {
                walls=0;
                if(_level!=3||_atlas==null||_material==null||_world==null||_host==null||_host.parent!=_world||
                    !PreparedFortressNear.Same(_world.position,DungeonManager.Origin)||
                    !PreparedFortressNear.Same(_world.rotation,Quaternion.identity)||
                    !PreparedFortressNear.Same(_world.lossyScale,Vector3.one)||
                    !PreparedFortressNear.Same(_host.localPosition,Vector3.zero)||
                    !PreparedFortressNear.Same(_host.localRotation,Quaternion.identity)||
                    !PreparedFortressNear.Same(_host.localScale,Vector3.one))return null;
#if UNITY_EDITOR
                if(SessionState.GetBool("Podz.SkipPreparedFortressNear",false))return null;
#endif
                if(Array.IndexOf(Environment.GetCommandLineArgs(),"-podz-fortress-near-unbaked")>=0)return null;
                var done=new HashSet<MeshFilter>();
                int roomCount=0,passageCount=0,roomFallback=0,passageFallback=0;
                long triangleCount=0;
                foreach(var source in _world.GetComponentsInChildren<FortressGeometryBlock>(false))
                {
                    if(source==null||source.transform.parent!=_world)continue;
                    bool passage=source.PassageLength>0f&&source.RoomSize==Vector2.zero;
                    string id;
                    if(passage)
                    {
                        if(!PreparedFortressNear.TryPassage(source,out var spec))
                        {passageFallback++;continue;}
                        id=spec.Key;
                    }
                    else
                    {
                        if(!CanonicalNearRoom(source)||Array.IndexOf(PreparedFortressNear.RoomSizes,source.RoomSize)<0)
                        {roomFallback++;continue;}
                        id=PreparedFortressNear.RoomKey(source.RoomSize);
                    }
                    void Fallback(string reason)
                    {
                        if(passage)passageFallback++;else roomFallback++;
#if UNITY_EDITOR
                        Debug.Log($"[Prepared fortress foreground fallback] {source.name}/{id}: {reason}");
#endif
                    }
                    if(!PreparedFortressNear.TryParts(source,passage,out var parts))
                    {Fallback("physical source topology");continue;}
                    GameObject instance=null;
                    try
                    {
                        var prefab=Resources.Load<GameObject>(PreparedFortressNear.PathFor(id));
                        if(prefab==null||!prefab.TryGetComponent<PreparedFortressNear>(out var data)||
                            data.IsPassage!=passage||!data.Matches(source,parts,_material,id))
                        {Fallback("missing or incompatible persistent module");continue;}
#if UNITY_EDITOR
                        if(data.Fingerprint!=PreparedFortressNear.PlayFingerprint())
                        {Fallback("stale source fingerprint");continue;}
#endif
                        List<PreparedFortressNear.EdgeSample> actual=null;
                        if(passage)
                        {
                            actual=new List<PreparedFortressNear.EdgeSample>();
                            // Reuse the legacy collider sampling and both floor rays
                            // exactly, but do not create the old geometry.
                            if(!Naturalize(parts[1],3,null,actual,true)||!Naturalize(parts[2],3,null,actual,true)||
                                !data.MatchesEdges(actual))
                            {Fallback("edge endpoints, floor heights, or absolute seed differ");continue;}
                        }
                        instance=UnityEngine.Object.Instantiate(prefab,_host,false);
                        instance.name="Prepared fortress foreground - "+source.name;
                        instance.transform.localPosition=passage?Vector3.zero:source.transform.localPosition;
                        instance.transform.localRotation=Quaternion.identity;
                        instance.transform.localScale=Vector3.one;
                        var renderer=instance.GetComponent<MeshRenderer>();
                        BindAtlas(renderer);BindReferenceGrotto(renderer);
                        // Commit only after prefab and shader state are ready.
                        foreach(var part in parts)
                        {
                            done.Add(part);
                            var original=part.GetComponent<MeshRenderer>();
                            if(!view.Hidden.Contains(original))view.Hidden.Add(original);
                        }
                        if(passage)
                        {
                            walls+=2;passageCount++;
                            foreach(var q in actual)
                            {
                                view.EdgeProbePoints.Add(_world.TransformPoint((q.A+q.B)*.5f));
                                view.EdgeProbeNormals.Add(_world.TransformDirection(q.Out));
                                view.EdgeLength+=q.Length;
                            }
                        }
                        else roomCount++;
                        view.Triangles+=data.Triangles;triangleCount+=data.Triangles;
                        // Persistent assets are intentionally not in view.Meshes;
                        // RedesignView.OnDestroy only owns temporary generated mesh.
                    }
                    catch(Exception e)
                    {
                        if(instance!=null)
                        {
                            instance.SetActive(false);
                            UnityEngine.Object.Destroy(instance);
                        }
                        Fallback(e.Message);
                    }
                }
                Debug.Log($"[Prepared fortress foreground] rooms={roomCount}, passages={passageCount}, " +
                    $"sourceParts={done.Count}, triangles={triangleCount}, roomFallback={roomFallback}, passageFallback={passageFallback}; " +
                    "room wall skirts remain procedural; one prepared renderer per mounted room/passage; physics unchanged.");
                return done;
            }

#if UNITY_EDITOR
            // All 96 corridor placements and 45 physical room sources, not
            // selected random floor seeds. The old physical shell is never edited.
            const long NearRawBudget=32L*1024*1024;
            sealed class NearBakeItem
            {
                internal string Key;
                internal GameObject Stage;
                internal Mesh Mesh;
                internal PreparedMeshExactStorage.Snapshot Expected;
                internal string Guid;
                internal long LocalId;
            }
            // Each key has its own small binary container. The prefab references
            // only the Mesh subasset; the empty main object is not loaded by our
            // runtime and does not collect references to unused grid modules.
            static Mesh ReadNearStoredMesh(string path)
            {
                var main=AssetDatabase.LoadMainAssetAtPath(path);
                if(main==null)return null;
                if(main is not FloorSurfaceMeshBank)
                    throw new InvalidOperationException("Expected a binary foreground bank "+path);
                var assets=AssetDatabase.LoadAllAssetsAtPath(path);
                Mesh mesh=null;
                foreach(var asset in assets)
                {
                    if(asset==main)continue;
                    if(asset is not Mesh candidate||mesh!=null)
                        throw new InvalidOperationException("Unexpected foreground subasset "+path);
                    mesh=candidate;
                }
                if(mesh==null)throw new InvalidOperationException("Missing foreground Mesh subasset "+path);
                return mesh;
            }
            static void CheckNearBinary(string path)
            {
                using var f=System.IO.File.OpenRead(path);
                var header=new byte[5];
                if(f.Read(header,0,header.Length)!=header.Length||
                    (header[0]==37&&header[1]==89&&header[2]==65&&header[3]==77&&header[4]==76))
                    throw new InvalidOperationException("Foreground bank is empty or YAML instead of binary "+path);
            }
            static void EnsureNearFolder(string path)
            {
                if(AssetDatabase.IsValidFolder(path))return;
                var parent=path.Substring(0,path.LastIndexOf('/'));
                EnsureNearFolder(parent);
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent,path.Substring(path.LastIndexOf('/')+1))))
                    throw new InvalidOperationException("Cannot create foreground folder "+path);
            }
            static Mesh CaptureNearMesh(Backdrop b,RedesignView view,MeshFilter[] parts,
                List<PreparedFortressNear.EdgeSample> samples,string name)
            {
                var previous=b._activeChunks;
                var local=new Dictionary<Vector2Int,Chunk>();
                b._activeChunks=local;
                int hiddenBefore=view.Hidden.Count;
                int observationsBefore=view.EdgeProbePoints.Count;
                try
                {
                    if(!b.AtlasOriginal(parts[0],parts[0].GetComponent<MeshRenderer>(),3,view))
                        throw new InvalidOperationException("Legacy atlas floor refused "+name);
                    if(parts.Length==3)
                    {
                        if(!b.Naturalize(parts[1],3,view,samples,false,true)||!b.Naturalize(parts[2],3,view,samples,false,true)||
                            samples==null||samples.Count==0)
                            throw new InvalidOperationException("Legacy passage edge refused "+name);
                    }
                    if(view.Hidden.Count!=hiddenBefore+1)
                        throw new InvalidOperationException("Unexpected source renderer changes during bake "+name);
                    var merged=new Chunk();
                    foreach(var c in local.Values)
                    {merged.V.AddRange(c.V);merged.N.AddRange(c.N);merged.C.AddRange(c.C);}
                    if(merged.V.Count==0||merged.V.Count%3!=0||merged.N.Count!=merged.V.Count||
                        merged.C.Count!=merged.V.Count||b._materialChunks.Count!=0)
                        throw new InvalidOperationException("Invalid near visual triangle payload "+name);
                    return b.CreateVisualMesh(merged,name);
                }
                finally
                {
                    b._activeChunks=previous;
                    if(view.Hidden.Count>hiddenBefore)view.Hidden.RemoveRange(hiddenBefore,view.Hidden.Count-hiddenBefore);
                    if(view.EdgeProbePoints.Count>observationsBefore)
                        view.EdgeProbePoints.RemoveRange(observationsBefore,view.EdgeProbePoints.Count-observationsBefore);
                    if(view.EdgeProbeNormals.Count>observationsBefore)
                        view.EdgeProbeNormals.RemoveRange(observationsBefore,view.EdgeProbeNormals.Count-observationsBefore);
                    view.EdgeLength=0f;
                }
            }
            static GameObject NewNearStage(Scene scene,string id,Mesh mesh,Material atmosphere)
            {
                var go=new GameObject(id);
                SceneManager.MoveGameObjectToScene(go,scene);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();
                r.sharedMaterial=atmosphere;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                return go;
            }
            static FortressGeometryBlock InstantiateNearSource(FortressGeometryBlock prefab,Transform world,Vector3 position,
                Quaternion rotation,string name)
            {
                if(prefab==null)throw new InvalidOperationException("Missing physical source "+name);
                var clone=UnityEngine.Object.Instantiate(prefab,position,rotation,world);
                clone.name=name;
                return clone;
            }
            internal static void BakePreparedFortressNear()
            {
                PreparedMeshExactStorage.EditOnly();
                var catalogue=PreparedFortressNear.SourceCatalogue();
                FloorGenerator.ValidateFortressCatalogue(catalogue);
                if(PreparedFortressNear.Passages.Length!=96)
                    throw new InvalidOperationException("Changed fortress grid or passage catalogue; review foreground keys.");
                string fingerprint=PreparedFortressNear.CurrentFingerprint();
                var scene=EditorSceneManager.NewPreviewScene();
                var world=new GameObject("Fortress near authoring only");
                SceneManager.MoveGameObjectToScene(world,scene);
                world.transform.position=DungeonManager.Origin;
                var host=new GameObject("Foreground authoring");host.transform.SetParent(world.transform,false);
                var view=host.AddComponent<RedesignView>();
                var items=new List<NearBakeItem>();
                long raw=0,roomTriangles=0,passageTriangles=0;
                var seen=new HashSet<string>();
                try
                {
                    var b=new Backdrop(world.transform,host.transform,null,3,DungeonManager.Origin);
                    b.SetAtlas(3);
                    if(b._atlas==null||!b.Ready||b.GetFortressEdge()==null)
                        throw new InvalidOperationException("Missing actual fortress foreground inputs.");
                    foreach(var size in PreparedFortressNear.RoomSizes)
                    {
                        string id=PreparedFortressNear.RoomKey(size);
                        if(!seen.Add(id))throw new InvalidOperationException("Duplicate room floor key");
                        NearBakeItem item=null;
                        PreparedFortressNear marker=null;
                        string expected=null;
                        // Every physical mask owns a separate mesh/material GUID.
                        // Prove exact raw visual conversion and store its actual source refs.
                        for(int mask=1;mask<16;mask++)
                        {
                            var clone=InstantiateNearSource(catalogue.FindFortressRoom(size,mask),world.transform,
                                DungeonManager.Origin,Quaternion.identity,"Room_0_0");
                            Mesh generated=null;
                            try
                            {
                                if(!CanonicalNearRoom(clone)||!PreparedFortressNear.TryParts(clone,false,out var parts))
                                    throw new InvalidOperationException("Unexpected authored room floor "+id+"/"+mask);
                                generated=CaptureNearMesh(b,view,parts,null,id);
                                string digest=PreparedFortressPassage.ComputeMeshFingerprint(generated);
                                if(item==null)
                                {
                                    expected=digest;
                                    var compact=PreparedMeshExactStorage.CompactAndDestroyTransient(generated);generated=null;
                                    item=new NearBakeItem {Key=id,Mesh=compact,Stage=NewNearStage(scene,id,compact,b._material)};
                                    items.Add(item);
                                    marker=item.Stage.AddComponent<PreparedFortressNear>();
                                    marker.Configure(id,clone,parts,compact,null,fingerprint);
                                    roomTriangles+=marker.Triangles;
                                }
                                else
                                {
                                    if(digest!=expected)
                                        throw new InvalidOperationException("Room mask floor geometry differs "+id+"/"+mask);
                                    marker.SetRoomMaskSource(clone,parts[0]);
                                }
                            }
                            finally
                            {
                                if(generated!=null)UnityEngine.Object.DestroyImmediate(generated);
                                UnityEngine.Object.DestroyImmediate(clone.gameObject);
                            }
                        }
                        if(marker==null||!marker.Valid(id,b._material))throw new InvalidOperationException("Incomplete room mask bank "+id);
                    }
                    foreach(var spec in PreparedFortressNear.Passages)
                    {
                        if(!seen.Add(spec.Key)||!PreparedFortressPassage.IsStock(spec.Stock))
                            throw new InvalidOperationException("Invalid finite passage key "+spec.Key);
                        var clone=InstantiateNearSource(catalogue.FindFortressPassage(spec.Stock/10f),world.transform,
                            spec.WorldPosition,spec.Rotation,spec.Name);
                        Mesh generated=null;
                        try
                        {
                            if(!PreparedFortressNear.TryPassage(clone,out var found)||found.Key!=spec.Key||
                                !PreparedFortressNear.TryParts(clone,true,out var parts))
                                throw new InvalidOperationException("Unexpected physical passage "+spec.Key);
                            var samples=new List<PreparedFortressNear.EdgeSample>();
                            generated=CaptureNearMesh(b,view,parts,samples,spec.Key);
                            var compact=PreparedMeshExactStorage.CompactAndDestroyTransient(generated);generated=null;
                            var item=new NearBakeItem {Key=spec.Key,Mesh=compact,Stage=NewNearStage(scene,spec.Key,compact,b._material)};
                            items.Add(item);
                            var marker=item.Stage.AddComponent<PreparedFortressNear>();
                            marker.Configure(spec.Key,clone,parts,compact,samples,fingerprint);
                            var repeated=new List<PreparedFortressNear.EdgeSample>();
                            if(!b.Naturalize(parts[1],3,null,repeated,true,true)||!b.Naturalize(parts[2],3,null,repeated,true,true)||
                                !marker.MatchesEdges(repeated)||!marker.Matches(clone,parts,b._material,spec.Key))
                                throw new InvalidOperationException("Probe or transform parity failed "+spec.Key);
                            passageTriangles+=marker.Triangles;
                        }
                        finally
                        {
                            if(generated!=null)UnityEngine.Object.DestroyImmediate(generated);
                            UnityEngine.Object.DestroyImmediate(clone.gameObject);
                        }
                    }
                    foreach(var item in items)
                    {
                        raw+=(long)item.Mesh.vertexCount*item.Mesh.GetVertexBufferStride(0)+
                            (long)item.Mesh.GetIndexCount(0)*(item.Mesh.indexFormat==IndexFormat.UInt16?2L:4L);
                    }
                    // All source/capture checks and budget before any persistent
                    // write. Do not create a disproportionate asset bank.
                    if(items.Count!=99||raw>NearRawBudget)
                        throw new InvalidOperationException($"Foreground bank would be excessive/partial: modules={items.Count}, rawBytes={raw}");
                    foreach(var item in items)
                    {
                        var folder=PreparedFortressNear.AssetRoot+"/"+item.Key;
                        EnsureNearFolder(folder);
                        string meshPath=folder+"/Mesh.asset";
                        var old=ReadNearStoredMesh(meshPath);
                        var marker=item.Stage.GetComponent<PreparedFortressNear>();
                        item.Expected=PreparedMeshExactStorage.Read(item.Mesh);
                        if(old==null)
                        {
                            var bank=ScriptableObject.CreateInstance<FloorSurfaceMeshBank>();
                            AssetDatabase.CreateAsset(bank,meshPath);
                            AssetDatabase.AddObjectToAsset(item.Mesh,meshPath);
                            AssetDatabase.SaveAssetIfDirty(bank);
                        }
                        else
                        {
                            if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old,out item.Guid,out item.LocalId)||item.LocalId==0)
                                throw new InvalidOperationException("Missing old foreground mesh identity "+meshPath);
                            // Key/path and the sole Mesh subasset identify the object.
                            // Unity may rename the bank main object to the file stem;
                            // do not compare that name to the Mesh name or recreate it.
                            EditorUtility.CopySerialized(item.Mesh,old);EditorUtility.SetDirty(old);
                            marker.UseSavedMesh(old);
                            UnityEngine.Object.DestroyImmediate(item.Mesh);item.Mesh=old;
                            item.Expected.Mesh=old;
                        }
                        PreparedMeshExactStorage.CompareStorage(item.Expected,PreparedMeshExactStorage.Read(item.Mesh));
                        PreparedMeshExactStorage.AssertCanonical(item.Mesh);
                        if(!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(item.Mesh,out string guid,out long localId)||localId==0||
                            (item.Guid!=null&&(guid!=item.Guid||localId!=item.LocalId)))
                            throw new InvalidOperationException("Foreground mesh identity changed "+meshPath);
                        item.Guid=guid;item.LocalId=localId;
                        string prefabPath=folder+"/"+item.Key+".prefab";
                        var saved=PrefabUtility.SaveAsPrefabAsset(item.Stage,prefabPath,out bool ok);
                        if(!ok||saved==null)throw new InvalidOperationException("Cannot save foreground module "+item.Key);
                    }
                    AssetDatabase.SaveAssets();AssetDatabase.Refresh();
                    long disk=0;
                    foreach(var item in items)
                    {
                        string path=PreparedFortressNear.AssetRoot+"/"+item.Key+"/Mesh.asset";
                        CheckNearBinary(path);
                        AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                        var saved=ReadNearStoredMesh(path);
                        if(saved==null||!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(saved,out string guid,out long localId)||
                            guid!=item.Guid||localId!=item.LocalId)
                            throw new InvalidOperationException("Foreground mesh identity changed after import "+path);
                        item.Expected.Mesh=saved;
                        PreparedMeshExactStorage.CompareStorage(item.Expected,PreparedMeshExactStorage.Read(saved));
                        PreparedMeshExactStorage.AssertCanonical(saved);
                        disk+=new System.IO.FileInfo(path).Length;
                    }
                    ValidatePreparedFortressNear(true);
                    Debug.Log($"[Prepared fortress foreground BAKE] rooms=3/45 masks, passages=96/96 finite placements, " +
                        $"roomTriangles={roomTriangles}, passageTriangles={passageTriangles}, rawMeshBytes={raw}, binaryMeshAssetBytes={disk}, " +
                        "all physics remains source, runtime FloorY must still match.");
                }
                finally
                {
                    foreach(var item in items)
                    {
                        if(item.Stage!=null)UnityEngine.Object.DestroyImmediate(item.Stage);
                        if(item.Mesh!=null&&!EditorUtility.IsPersistent(item.Mesh))UnityEngine.Object.DestroyImmediate(item.Mesh);
                    }
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }

            internal static void ValidatePreparedFortressNear(bool required)
            {
                if(!AssetDatabase.IsValidFolder(PreparedFortressNear.AssetRoot))
                {
                    if(required)throw new InvalidOperationException("Prepared foreground bank absent");
                    return; // preserved legacy fallback, no partial stale assets
                }
                string fingerprint=PreparedFortressNear.CurrentFingerprint();
                var material=Resources.Load<Material>("DungeonRedesign/Atmosphere");
                var expected=new HashSet<string>();
                foreach(var s in PreparedFortressNear.RoomSizes)expected.Add(PreparedFortressNear.RoomKey(s));
                foreach(var p in PreparedFortressNear.Passages)expected.Add(p.Key);
                if(expected.Count!=99)throw new InvalidOperationException("Unexpected finite foreground catalogue");
                long total=0;
                foreach(var id in expected)
                {
                    string prefix=PreparedFortressNear.AssetRoot+"/"+id+"/";
                    var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(prefix+id+".prefab");
                    CheckNearBinary(prefix+"Mesh.asset");
                    var mesh=ReadNearStoredMesh(prefix+"Mesh.asset");
                    if(prefab==null||mesh==null||!prefab.TryGetComponent<PreparedFortressNear>(out var data)||
                        !data.Valid(id,material)||data.Mesh!=mesh||data.Fingerprint!=fingerprint||
                        data.MeshFingerprint!=PreparedFortressPassage.ComputeMeshFingerprint(mesh))
                        throw new InvalidOperationException("Missing or stale foreground module "+id);
                    PreparedMeshExactStorage.AssertCanonical(mesh);
                    total+=data.Triangles;
                }
                string[] folders=AssetDatabase.GetSubFolders(PreparedFortressNear.AssetRoot);
                if(folders.Length!=expected.Count)
                    throw new InvalidOperationException("Unexpected old/extra foreground modules; review before deletion.");
                Debug.Log($"[Prepared fortress foreground VALID] 99/99, {total} bank triangles, stable source fingerprints.");
            }
#endif
        }
    }
}