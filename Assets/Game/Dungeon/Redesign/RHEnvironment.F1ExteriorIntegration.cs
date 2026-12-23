using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            F1ExteriorWorld _f1Exterior;
            internal bool HasF1Exterior=>_f1Exterior!=null;

            internal void InstallF1Exterior(RedesignView view)
            {
                if(_level!=1||Rooms.Length!=8||!OpenFirstFloor||_mountedSurface==null||_captureProps)return;
                // Validate all authored source buffers before touching any runtime visual.
                foreach(var f in _mountedSurface.GetComponentsInChildren<MeshFilter>(false))
                    if(f.sharedMesh!=null && (!f.sharedMesh.isReadable||f.sharedMesh.subMeshCount!=1)){
                        Debug.LogWarning("[F1 exterior] authored surface buffer unavailable; keeping prior complete scenery.");return;
                    }
                _f1Exterior=F1ExteriorWorld.Install(_host,C,Rooms,view,_mountedSurface.Atmosphere);
                if(_f1Exterior==null)return;
                TrimF1OldExterior(view);
            }

            // The authored F1 surfaces are mixed triangle batches, not separate gameplay/nonplay folders.
            // Retire only old decorative triangles on a new RUNTIME mesh; persistent assets and room/corridor
            // collision meshes keep their original data. Preserve old local triangle attributes exactly.
            Bounds[] _f1ProtectedZones;
            bool F1NearProtected(Vector3 lo,Vector3 hi,float margin)
            {
                if(_f1ProtectedZones==null)
                {
                    _f1ProtectedZones=new Bounds[15];
                    Array.Copy(Rooms,_f1ProtectedZones,8);
                    int[,] E={{0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{6,7}};
                    for(int i=0;i<7;i++){
                        var a=Rooms[E[i,0]];var b=Rooms[E[i,1]];var f=(b.center-a.center).normalized;bool x=Mathf.Abs(f.x)>.5f;
                        var p=a.center+f*(x?a.extents.x:a.extents.z);var q=b.center-f*(x?b.extents.x:b.extents.z);
                        float length=Vector3.Distance(p,q)*.5f+.18f;
                        _f1ProtectedZones[i+8]=new Bounds((p+q)*.5f,new Vector3(x?length*2f:3.10f,0,x?3.10f:length*2f));
                    }
                }
                foreach(var b in _f1ProtectedZones)
                    if(hi.x>=b.min.x-margin&&lo.x<=b.max.x+margin&&hi.z>=b.min.z-margin&&lo.z<=b.max.z+margin)return true;
                return false;
            }
            void TrimF1OldExterior(RedesignView view)
            {
                int old=0,kept=0,replaced=0,empty=0;var preservedRoles=new Dictionary<int,int>();
                foreach(var filter in _mountedSurface.GetComponentsInChildren<MeshFilter>(false)){
                    var src=filter.sharedMesh;if(src==null||!filter.TryGetComponent<MeshRenderer>(out var r)||!r.enabled)continue;
                    var vertices=src.vertices;var normal=src.normals;var color=src.colors;var uv=src.uv;var tangent=src.tangents;
                    var idx=src.GetTriangles(0);int count=idx.Length/3;old+=count;
                    var matrix=_world.worldToLocalMatrix*filter.transform.localToWorldMatrix;
                    var outIndices=new List<int>(idx.Length);
                    for(int i=0;i+2<idx.Length;i+=3){
                        int a=idx[i],b=idx[i+1],c=idx[i+2];
                        var x=matrix.MultiplyPoint3x4(vertices[a]);var y=matrix.MultiplyPoint3x4(vertices[b]);var z=matrix.MultiplyPoint3x4(vertices[c]);
                        var lo=Vector3.Min(x,Vector3.Min(y,z));var hi=Vector3.Max(x,Vector3.Max(y,z));
                        float role=color.Length==vertices.Length?color[a].a:0;
                        // All actual walkable floor/pool/cover triangles are close to y=0. The old
                        // lake at -1.32, panorama shells and distant masses are deliberately retired.
                        bool local=hi.y>=-.36f&&lo.y<=7.2f&&F1NearProtected(lo,hi,.72f);
                        bool sky=role>.905f&&role<.925f;
                        bool globalLake=role>.71f&&role<.75f&&hi.y<-.50f;
                        if(!local||sky||globalLake)continue;
                        // A broad old sky/wall triangle cannot be kept by its enclosing AABB.
                        // Preserve real room geometry and bounded authored props, never a massive panorama.
                        if((hi.x-lo.x>38f||hi.z-lo.z>38f||hi.y-lo.y>18f)&&filter.transform.parent.name=="Background")continue;
                        outIndices.Add(a);outIndices.Add(b);outIndices.Add(c);
                        int k=Mathf.RoundToInt(role*1000);preservedRoles.TryGetValue(k,out int n);preservedRoles[k]=n+1;
                    }
                    int keep=outIndices.Count/3;kept+=keep;
                    if(keep==count)continue;
                    view.Triangles-=count-keep;
                    if(keep==0){filter.sharedMesh=null;empty++;continue;}
                    var v=new List<Vector3>(outIndices.Count);var normals=new List<Vector3>(outIndices.Count);var colors=new List<Color>(outIndices.Count);
                    var tex=new List<Vector2>(outIndices.Count);var tangents=new List<Vector4>(outIndices.Count);
                    foreach(var j in outIndices){v.Add(vertices[j]);if(normal.Length==vertices.Length)normals.Add(normal[j]);if(color.Length==vertices.Length)colors.Add(color[j]);if(uv.Length==vertices.Length)tex.Add(uv[j]);if(tangent.Length==vertices.Length)tangents.Add(tangent[j]);}
                    var mesh=new Mesh{name=src.name+" - F1 protected interior runtime"};
                    if(v.Count>65535)mesh.indexFormat=IndexFormat.UInt32;
                    mesh.SetVertices(v);if(normals.Count==v.Count)mesh.SetNormals(normals);if(colors.Count==v.Count)mesh.SetColors(colors);
                    if(tex.Count==v.Count)mesh.SetUVs(0,tex);if(tangents.Count==v.Count)mesh.SetTangents(tangents);
                    var t=new int[v.Count];for(int i=0;i<t.Length;i++)t[i]=i;
                    mesh.SetTriangles(t,0,true);if(normals.Count!=v.Count)mesh.RecalculateNormals();
                    filter.sharedMesh=mesh;view.Meshes.Add(mesh);replaced++;
                }
                Debug.Log($"[F1 exterior] authored surface filter: {old} previous tris, {kept} preserved local tris, {old-kept} old exterior retired, {replaced} compact runtime cells, {empty} old exterior-only cells empty. Roles: "+string.Join(",",preservedRoles));
            }

            // The old under-room decorative skirt was made for a shallow lake at y=-1.32.
            // A/B on the actual side view confirmed its obsolete dark material obscures the new
            // deeper geological foundations. Retire only these 15 render-only apron groups.
            internal void RetireF1OldAprons(RedesignView view)
            {
                if(!HasF1Exterior)return;
                int groups=0,triangles=0;
                foreach(var r in _host.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if(!r.name.StartsWith("Cave continuity - room ",StringComparison.Ordinal)&&
                       !r.name.StartsWith("Cave continuity - passage ",StringComparison.Ordinal))continue;
                    if(r.GetComponentsInChildren<Collider>(true).Length!=0||!r.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null)continue;
                    var mesh=f.sharedMesh;
                    // Only temporary meshes created and owned by this exact view.
                    if(!view.Meshes.Remove(mesh))continue;
                    int count=(int)mesh.GetIndexCount(0)/3;view.Triangles-=count;triangles+=count;groups++;
                    f.sharedMesh=null;Object.Destroy(mesh);Object.Destroy(r.gameObject);
                }
                Debug.Log($"[F1 exterior] retired {groups} old visual-only shallow aprons, {triangles} triangles; original continuous arches and collision remain.");
            }
            internal void AppendF1ProtectedProps()
            {
                if(_authoredProps==null)return;
                var root=_authoredProps.transform;var inverse=root.worldToLocalMatrix;
                // Preserve genuine old props that are attached to a play zone. Keep the eight original
                // guide-light pillar/cap clusters at their exact anchors so prior room light palette stays.
                Vector2[] lamps={new(6.26f,-2.5f),new(-6.76f,13.5f),new(23.26f,13.5f),new(18.5f,38.26f),new(-4.7f,40.3f),new(-22.26f,34.5f),new(-22.76f,13.5f),new(-22.26f,2.5f)};
                bool Keep(Transform t)
                {
                    if(!t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null)return false;
                    var m=inverse*t.localToWorldMatrix;var b=f.sharedMesh.bounds;var first=m.MultiplyPoint3x4(b.center-b.extents);var lo=first;var hi=first;
                    for(int i=0;i<8;i++){var p=m.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));lo=Vector3.Min(lo,p);hi=Vector3.Max(hi,p);}
                    if(hi.y>=-.38f&&lo.y<=6.5f&&F1NearProtected(lo,hi,.40f))return true;
                    var anchor=m.MultiplyPoint3x4(Vector3.zero);
                    // Lantern component meshes are identified by their actual coordinates and near-floor range;
                    // large terrain/fungal props never match this small group radius.
                    if(lo.y>-2.6f&&hi.y<2.8f&&(hi-lo).magnitude<4.2f)
                        foreach(var lamp in lamps)if((new Vector2(anchor.x,anchor.z)-lamp).sqrMagnitude<.90f*.90f)return true;
                    return false;
                }
                _authoredCount=AppendPrefabMeshes(root,_authoredProps.PreviewMaterial,Vector3.zero,Keep);
                Debug.Log($"[F1 exterior] original authored near-interior and guide lantern props retained: {_authoredCount}; old exterior props excluded, source prefab untouched.");
            }
        }
    }
}
