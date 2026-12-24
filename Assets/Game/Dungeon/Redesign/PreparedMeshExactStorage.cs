#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Podz
{
    // Editor-only lossless storage compaction. No runtime geometry or shader changes.
    // Supported: readable static, single-stream, single full-range triangle-submesh mesh.
    // No tolerance, quantization, recalculated normals, collapsed triangles, or reordered indexed records.
    internal static class PreparedMeshExactStorage
    {
        internal const string PassageBank = "Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/F1PassageKit/PreparedRuntime/PassageMeshes.asset";
        internal const string ExteriorBank = "Assets/Game/Dungeon/Redesign/Resources/DungeonRedesign/F1ExteriorKit/BakedSectors/SectorMeshes.asset";
        internal const string FortressBank = "Assets/Game/Dungeon/Locations/Resources/Locations/PreparedFortressPassages/SharedWrappedArc.asset";
        internal static readonly string[] AtlasBanks = {
            "Assets/Game/Dungeon/Locations/Resources/Locations/PreparedAtlasProps/Floor_01_Full/Meshes.asset",
            "Assets/Game/Dungeon/Locations/Resources/Locations/PreparedAtlasProps/Floor_01_Protected/Meshes.asset",
            "Assets/Game/Dungeon/Locations/Resources/Locations/PreparedAtlasProps/Floor_02_Full/Meshes.asset",
            "Assets/Game/Dungeon/Locations/Resources/Locations/PreparedAtlasProps/Floor_04_Full/Meshes.asset"
        };
        // Exterior already fully welded; F3 explicitly excluded. Never edit arbitrary persistent Meshes.
        static bool WritableBank(string path)
        {
            if (path == PassageBank) return true;
            foreach (var allowed in AtlasBanks) if (path == allowed) return true;
            return false;
        }
        internal static void EditOnly()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Exact prepared storage migration requires idle Edit Mode.");
        }
        internal sealed class Snapshot
        {
            internal Mesh Mesh;
            internal byte[] Bytes;
            internal int[] Indices;
            internal VertexAttributeDescriptor[] Attr;
            internal int[] Offsets;
            internal int Stride, Count, LodCount;
            internal IndexFormat Format;
            internal Bounds Bounds;
            internal SubMeshDescriptor Sub;
            internal long RawBytes => Bytes.LongLength + (long)Indices.Length * (Format == IndexFormat.UInt16 ? 2L : 4L);
        }
        static bool SameBits(float a,float b) => BitConverter.SingleToInt32Bits(a)==BitConverter.SingleToInt32Bits(b);
        static bool SameBits(Vector3 a,Vector3 b) => SameBits(a.x,b.x)&&SameBits(a.y,b.y)&&SameBits(a.z,b.z);
        static bool SameBounds(Bounds a,Bounds b)=>SameBits(a.center,b.center)&&SameBits(a.extents,b.extents);
        static void Check(bool ok, string what) { if(!ok)throw new InvalidOperationException("[Prepared exact storage] "+what); }
        internal static Snapshot Read(Mesh m)
        {
            Check(m!=null&&m.isReadable&&m.vertexBufferCount==1&&m.subMeshCount==1&&
                m.blendShapeCount==0&&m.bindposes.Length==0&&m.boneWeights.Length==0&&m.lodCount<=1,
                "unsupported static mesh "+(m==null?"null":m.name));
            var d=m.GetSubMesh(0);
            Check(d.topology==MeshTopology.Triangles&&d.indexStart==0&&d.baseVertex==0&&
                d.indexCount>0&&d.indexCount%3==0,"submesh "+m.name);
            var s=new Snapshot {Mesh=m,Attr=m.GetVertexAttributes(),Count=m.vertexCount,
                Stride=m.GetVertexBufferStride(0),Format=m.indexFormat,Bounds=m.bounds,Sub=d,LodCount=m.lodCount};
            Check(s.Stride>0&&s.Count>0,"empty "+m.name);
            s.Offsets=new int[s.Attr.Length];
            for(int i=0;i<s.Attr.Length;i++)
            {
                var a=s.Attr[i];
                Check(a.stream==0&&a.attribute!=VertexAttribute.BlendWeight&&a.attribute!=VertexAttribute.BlendIndices,"stream/skinning "+m.name);
                s.Offsets[i]=m.GetVertexAttributeOffset(a.attribute);
            }
            using(var a=Mesh.AcquireReadOnlyMeshData(m))
            {
                var md=a[0];
                s.Bytes=md.GetVertexData<byte>(0).ToArray();
                var indices=new int[d.indexCount];
                if(s.Format==IndexFormat.UInt16)
                {
                    var x=md.GetIndexData<ushort>(); Check(x.Length==indices.Length,"unused index buffer "+m.name);
                    for(int i=0;i<x.Length;i++) indices[i]=x[i];
                }
                else
                {
                    var x=md.GetIndexData<uint>(); Check(x.Length==indices.Length,"unused index buffer "+m.name);
                    for(int i=0;i<x.Length;i++) indices[i]=checked((int)x[i]);
                }
                s.Indices=indices;
            }
            Check(s.Bytes.Length==checked(s.Stride*s.Count),"unexpected vertex padding/stride "+m.name);
            foreach(int i in s.Indices)if(i<0||i>=s.Count)throw new InvalidOperationException("Index out of range "+m.name);
            return s;
        }
        readonly struct Key : IEquatable<Key>
        {
            readonly byte[] b; readonly int at,n; readonly int hash;
            internal Key(byte[] data,int offset,int length)
            {
                b=data;at=offset;n=length;
                unchecked { uint h=2166136261;for(int i=0;i<n;i++)h=(h^b[at+i])*16777619;hash=(int)h; }
            }
            public override int GetHashCode()=>hash;
            public override bool Equals(object obj)=>obj is Key k&&Equals(k);
            public bool Equals(Key k)
            {
                if(n!=k.n||hash!=k.hash)return false;
                for(int i=0;i<n;i++)if(b[at+i]!=k.b[k.at+i])return false;
                return true;
            }
        }
        sealed class Plan
        {
            internal readonly List<int> Kept=new();
            internal int[] Indices;
            internal IndexFormat Format;
        }
        static Plan PlanFor(Snapshot s)
        {
            var p=new Plan{Indices=new int[s.Indices.Length]};
            var oldToNew=new int[s.Count];for(int i=0;i<oldToNew.Length;i++)oldToNew[i]=-1;
            var dict=new Dictionary<Key,int>();
            for(int j=0;j<s.Indices.Length;j++)
            {
                int old=s.Indices[j], ord=oldToNew[old];
                if(ord<0)
                {
                    var k=new Key(s.Bytes,checked(old*s.Stride),s.Stride);
                    if(!dict.TryGetValue(k,out ord)){ord=p.Kept.Count;dict.Add(k,ord);p.Kept.Add(old);}
                    oldToNew[old]=ord;
                }
                p.Indices[j]=ord;
            }
            // UInt16 index 0xffff is conservatively reserved; all 65535 vertices fit 0..65534.
            p.Format=p.Kept.Count<=65535?IndexFormat.UInt16:IndexFormat.UInt32;
            return p;
        }
        static void CompareLayout(Snapshot a,Snapshot b)
        {
            Check(a.Stride==b.Stride&&a.Attr.Length==b.Attr.Length&&a.Indices.Length==b.Indices.Length&&
                a.Sub.topology==b.Sub.topology&&a.Sub.indexStart==b.Sub.indexStart&&a.Sub.baseVertex==b.Sub.baseVertex&&
                a.Sub.indexCount==b.Sub.indexCount&&a.LodCount==b.LodCount&&SameBounds(a.Bounds,b.Bounds)&&SameBounds(a.Sub.bounds,b.Sub.bounds),
                "layout/bounds/index range "+a.Mesh.name);
            for(int i=0;i<a.Attr.Length;i++)Check(a.Attr[i].Equals(b.Attr[i])&&a.Offsets[i]==b.Offsets[i],"descriptor/offset "+a.Mesh.name);
        }
        internal static void CompareIndexed(Snapshot a,Snapshot b)
        {
            CompareLayout(a,b);
            for(int i=0;i<a.Indices.Length;i++)
            {
                int aa=a.Indices[i]*a.Stride, bb=b.Indices[i]*b.Stride;
                for(int j=0;j<a.Stride;j++)if(a.Bytes[aa+j]!=b.Bytes[bb+j])throw new InvalidOperationException("Indexed vertex byte differs "+i+"/"+j+" "+a.Mesh.name);
            }
        }
        internal static void CompareStorage(Snapshot a,Snapshot b)
        {
            CompareIndexed(a,b);
            Check(a.Count==b.Count&&a.Format==b.Format&&a.Bytes.Length==b.Bytes.Length,"canonical compact count/format "+a.Mesh.name);
            for(int j=0;j<a.Bytes.Length;j++)if(a.Bytes[j]!=b.Bytes[j])throw new InvalidOperationException("Canonical bytes differ "+a.Mesh.name);
            for(int j=0;j<a.Indices.Length;j++)if(a.Indices[j]!=b.Indices[j])throw new InvalidOperationException("Canonical index buffer differs "+a.Mesh.name);
        }
        internal static string IndexedSha(Snapshot s)
        {
            using var sha=SHA256.Create();
            var stream=new byte[checked(s.Indices.Length*s.Stride)];
            for(int i=0;i<s.Indices.Length;i++)Buffer.BlockCopy(s.Bytes,s.Indices[i]*s.Stride,stream,i*s.Stride,s.Stride);
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        }
        internal static void AssertCanonical(Mesh m)
        {
            var s=Read(m);var p=PlanFor(s);
            Check(p.Kept.Count==s.Count&&s.Format==p.Format,"noncompact storage "+m.name);
            for(int i=0;i<p.Kept.Count;i++)if(p.Kept[i]!=i)throw new InvalidOperationException("Not first-use canonical "+m.name);
            for(int i=0;i<p.Indices.Length;i++)if(p.Indices[i]!=s.Indices[i])throw new InvalidOperationException("Noncanonical indices "+m.name);
        }
        internal static Mesh OptimizeCopy(Mesh old)
        {
            var source=Read(old);var plan=PlanFor(source);var clone=Object.Instantiate(old);clone.name=old.name;
            var data=Mesh.AllocateWritableMeshData(1);bool applied=false;
            try
            {
                var md=data[0];
                md.SetVertexBufferParams(plan.Kept.Count,source.Attr);
                var raw=md.GetVertexData<byte>(0);
                Check(raw.Length==plan.Kept.Count*source.Stride,"target raw stride "+old.name);
                for(int i=0;i<plan.Kept.Count;i++)
                    for(int j=0;j<source.Stride;j++)raw[i*source.Stride+j]=source.Bytes[plan.Kept[i]*source.Stride+j];
                md.SetIndexBufferParams(plan.Indices.Length,plan.Format);
                if(plan.Format==IndexFormat.UInt16)
                {
                    var ix=md.GetIndexData<ushort>();
                    for(int i=0;i<ix.Length;i++)ix[i]=checked((ushort)plan.Indices[i]);
                }
                else
                {
                    var ix=md.GetIndexData<uint>();
                    for(int i=0;i<ix.Length;i++)ix[i]=checked((uint)plan.Indices[i]);
                }
                md.subMeshCount=1;var sub=source.Sub;
                sub.indexStart=0;sub.indexCount=plan.Indices.Length;sub.baseVertex=0;sub.firstVertex=0;sub.vertexCount=plan.Kept.Count;
                md.SetSubMesh(0,sub,MeshUpdateFlags.DontRecalculateBounds);
                Mesh.ApplyAndDisposeWritableMeshData(data,clone,MeshUpdateFlags.DontRecalculateBounds);applied=true;
                clone.bounds=source.Bounds;
                CompareIndexed(source,Read(clone));AssertCanonical(clone);
                return clone;
            }
            catch{Object.DestroyImmediate(clone);throw;}
            finally{if(!applied)try{data.Dispose();}catch{}}
        }
        internal static Mesh CompactAndDestroyTransient(Mesh transient)
        {
            Check(!EditorUtility.IsPersistent(transient),"refuse to destroy persistent source");
            var replacement=OptimizeCopy(transient);Object.DestroyImmediate(transient);return replacement;
        }
        internal sealed class Replacement
        {
            internal Mesh Old,New;
            internal string Guid,Path;
            internal long LocalId;
            internal Snapshot Before,After;
        }
        internal static Replacement Prepare(Mesh old,Mesh replacement)
        {
            var path=AssetDatabase.GetAssetPath(old);
            Check(WritableBank(path)&&EditorUtility.IsPersistent(old)&&!EditorUtility.IsPersistent(replacement),"bank whitelist "+path);
            Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(old,out string guid,out long id)&&id!=0,"GUID/local ID "+old.name);
            replacement.name=old.name;
            var src=Read(old);var dst=Read(replacement);
            CompareIndexed(src,dst);AssertCanonical(replacement);
            Check(dst.RawBytes<=src.RawBytes,"storage grew "+old.name);
            return new Replacement{Old=old,New=replacement,Guid=guid,LocalId=id,Path=path,Before=src,After=dst};
        }
        internal static void ApplyPrepared(List<Replacement> plans,Action postSave=null)
        {
            EditOnly();Check(plans.Count>0,"empty migration");var seen=new HashSet<Mesh>();
            // All candidates verified before the first serialization. Keep old clones in memory only;
            // do not create backups of the project. Restore on exception before saving.
            var backups=new Dictionary<Mesh,Mesh>();
            try
            {
                foreach(var p in plans)
                {
                    Check(seen.Add(p.Old)&&WritableBank(p.Path),"duplicate/unapproved mesh "+p.Path);
                    Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(p.Old,out string guid,out long id)&&guid==p.Guid&&id==p.LocalId,"ID shifted before apply");
                    CompareStorage(p.Before,Read(p.Old));CompareStorage(p.After,Read(p.New));
                    var clone=Object.Instantiate(p.Old);clone.name=p.Old.name;backups.Add(p.Old,clone);
                }
                long rawSaved=0;
                foreach(var p in plans)
                {
                    EditorUtility.CopySerialized(p.New,p.Old);EditorUtility.SetDirty(p.Old);
                    var actual=Read(p.Old);CompareIndexed(p.Before,actual);CompareStorage(p.After,actual);AssertCanonical(p.Old);
                    Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(p.Old,out string guid,out long id)&&guid==p.Guid&&id==p.LocalId,"ID shifted after apply");
                    rawSaved+=p.Before.RawBytes-actual.RawBytes;
                    Debug.Log($"[Prepared exact storage] {p.Old.name}; GUID={guid}; localID={id}; verts={p.Before.Count}->{actual.Count}; index={p.Before.Format}->{actual.Format}; triangles={actual.Indices.Length/3}; raw bytes={p.Before.RawBytes}->{actual.RawBytes}; indexed SHA256={IndexedSha(actual)}");
                }
                AssetDatabase.SaveAssets();
                foreach(var p in plans)
                {
                    Check(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(p.Old,out string guid,out long id)&&guid==p.Guid&&id==p.LocalId,"saved ID mismatch");
                    CompareStorage(p.After,Read(p.Old));
                }
                postSave?.Invoke();
                Debug.Log($"[Prepared exact storage] PASS meshes={plans.Count}; raw bytes saved={rawSaved}; all indexed records/order/bounds/channels/GUID/local IDs exact.");
            }
            catch
            {
                foreach(var kv in backups){EditorUtility.CopySerialized(kv.Value,kv.Key);EditorUtility.SetDirty(kv.Key);}
                AssetDatabase.SaveAssets();throw;
            }
            finally{foreach(var v in backups.Values)Object.DestroyImmediate(v);}
        }
        internal static void DisposeReplacements(List<Replacement> plans)
        {foreach(var p in plans)if(p.New!=null&&!EditorUtility.IsPersistent(p.New))Object.DestroyImmediate(p.New);}
    }
}
#endif
