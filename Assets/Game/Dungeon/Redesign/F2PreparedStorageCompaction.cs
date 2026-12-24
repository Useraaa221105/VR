#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Podz
{
    // One explicit, narrow F2 Edit Mode migration. Does NOT modify the shared
    // PreparedMeshExactStorage source or its F1 dependency fingerprints.
    public static class F2PreparedStorageCompaction
    {
        const string Vista="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedRuinsVista/Meshes.asset";
        const string Arches="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedRuinsArches/TrimCatalog.asset";
        const string Prefab="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedRuinsVista/Exterior.prefab";
        sealed class Plan
        {
            internal Mesh Old,New;
            internal string Path,Guid;
            internal long LocalId;
            internal PreparedMeshExactStorage.Snapshot Before,After;
        }
        static bool Allowed(string path)=>path==Vista||path==Arches;
        static long Size(string p)=>new FileInfo(p).Length;
        static void Check(bool ok,string detail){if(!ok)throw new InvalidOperationException("[Prepared F2 storage] "+detail);}
        static void Identity(Plan p)
        {
            Check(Allowed(p.Path)&&AssetDatabase.GetAssetPath(p.Old)==p.Path&&
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(p.Old,out string guid,out long id)&&
                guid==p.Guid&&id==p.LocalId,"GUID/local ID or asset path changed: "+p.Old.name);
        }
        static Plan Prepare(Mesh old,Mesh replacement,string path)
        {
            Check(Allowed(path)&&AssetDatabase.GetAssetPath(old)==path&&EditorUtility.IsPersistent(old)&&
                !EditorUtility.IsPersistent(replacement),"F2 bank whitelist");
            Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old,out string guid,out long id)&&id!=0,"GUID/local ID unavailable");
            replacement.name=old.name;
            var a=PreparedMeshExactStorage.Read(old);var b=PreparedMeshExactStorage.Read(replacement);
            PreparedMeshExactStorage.CompareIndexed(a,b);PreparedMeshExactStorage.AssertCanonical(replacement);
            Check(b.RawBytes<=a.RawBytes,"storage grew "+old.name);
            return new Plan{Old=old,New=replacement,Path=path,Guid=guid,LocalId=id,Before=a,After=b};
        }
        static void Apply(List<Plan> plans,Action postSave)
        {
            PreparedMeshExactStorage.EditOnly();Check(plans.Count>0,"empty plan");
            var backups=new Dictionary<Mesh,Mesh>();
            try{
                // Validate complete input/output before any persistent writes; backups
                // only in memory. No extra files or changes to shared source.
                foreach(var p in plans){
                    Identity(p);
                    Check(!backups.ContainsKey(p.Old),"duplicate plan "+p.Old.name);
                    PreparedMeshExactStorage.CompareStorage(p.Before,PreparedMeshExactStorage.Read(p.Old));
                    PreparedMeshExactStorage.CompareStorage(p.After,PreparedMeshExactStorage.Read(p.New));
                    var clone=Object.Instantiate(p.Old);clone.name=p.Old.name;backups.Add(p.Old,clone);
                }
                long rawSaved=0;
                foreach(var p in plans){
                    EditorUtility.CopySerialized(p.New,p.Old);EditorUtility.SetDirty(p.Old);
                    var actual=PreparedMeshExactStorage.Read(p.Old);
                    PreparedMeshExactStorage.CompareIndexed(p.Before,actual);
                    PreparedMeshExactStorage.CompareStorage(p.After,actual);
                    PreparedMeshExactStorage.AssertCanonical(p.Old);Identity(p);
                    rawSaved+=p.Before.RawBytes-actual.RawBytes;
                    Debug.Log($"[Prepared F2 storage] {p.Old.name}; GUID={p.Guid}; localID={p.LocalId}; verts={p.Before.Count}->{actual.Count}; indices={p.Before.Format}->{actual.Format}; triangles={actual.Indices.Length/3}; raw bytes={p.Before.RawBytes}->{actual.RawBytes}; indexed SHA256={PreparedMeshExactStorage.IndexedSha(actual)}");
                }
                AssetDatabase.SaveAssets();
                foreach(var p in plans){
                    Identity(p);
                    PreparedMeshExactStorage.CompareStorage(p.After,PreparedMeshExactStorage.Read(p.Old));
                }
                postSave?.Invoke();
                Debug.Log($"[Prepared F2 storage] EXACT_PASS meshes={plans.Count}; raw bytes saved={rawSaved}");
            }catch{
                foreach(var kv in backups){EditorUtility.CopySerialized(kv.Value,kv.Key);EditorUtility.SetDirty(kv.Key);}
                AssetDatabase.SaveAssets();
                // Independently verify rollback restored the full original storage/IDs.
                foreach(var p in plans)if(backups.ContainsKey(p.Old)){
                    Identity(p);PreparedMeshExactStorage.CompareStorage(p.Before,PreparedMeshExactStorage.Read(p.Old));
                }
                throw;
            }finally{foreach(var m in backups.Values)Object.DestroyImmediate(m);}
        }
        [MenuItem("Podz/F2/Compact prepared exterior and arch storage (exact)")]
        public static void Run()
        {
            PreparedMeshExactStorage.EditOnly();
            var data=PreparedRuinsVista.RequireStorageCatalog();
            var vista=data.StorageMeshes();
            var arches=PreparedRuinsArchTrims.StorageTrimMeshes();
            var oldMetadata=data.StorageMetadataSnapshot();
            long v0=Size(Vista),a0=Size(Arches),p0=Size(Prefab);
            Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data,out string prefabGuid,out long prefabId),"prefab marker ID unavailable");
            var plans=new List<Plan>();
            var used=new HashSet<Mesh>();
            bool metadataTouched=false;
            try{
                void Stage(Mesh m,string path){
                    Check(m!=null&&used.Add(m)&&AssetDatabase.GetAssetPath(m)==path,"foreign or duplicate mesh "+path);
                    Mesh copy=null;
                    try{
                        copy=PreparedMeshExactStorage.OptimizeCopy(m);
                        plans.Add(Prepare(m,copy,path));copy=null;
                    }finally{if(copy!=null&&!EditorUtility.IsPersistent(copy))Object.DestroyImmediate(copy);}
                }
                foreach(var m in vista)Stage(m,Vista);
                foreach(var m in arches)Stage(m,Arches);
                Check(plans.Count==vista.Length+arches.Length,"incomplete candidate plan");
                Apply(plans,()=>{
                    metadataTouched=true;
                    data.RefreshCompactedStorageMetadata();
                    Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(data,out string guid,out long id)&&guid==prefabGuid&&id==prefabId,
                        "prefab marker ID changed");
                    var verified=PreparedRuinsArchTrims.StorageTrimMeshes();
                    Check(verified.Length==arches.Length,"trim count changed");
                    for(int i=0;i<arches.Length;i++)Check(verified[i]==arches[i],"trim identity changed");
                });
                long v1=Size(Vista),a1=Size(Arches),p1=Size(Prefab);
                Debug.Log($"[Prepared F2 storage] PASS Vista meshes={vista.Length} file={v0}->{v1}; arch trims={arches.Length} file={a0}->{a1}; Vista prefab metadata={p0}->{p1}; bytes saved={(v0+a0+p0)-(v1+a1+p1)}. Original ravine inputs and connected arch untouched.");
            }catch{
                if(metadataTouched)data.RestoreStorageMetadata(oldMetadata);
                throw;
            }finally{foreach(var p in plans)if(p.New!=null&&!EditorUtility.IsPersistent(p.New))Object.DestroyImmediate(p.New);}
        }
    }
}
#endif

