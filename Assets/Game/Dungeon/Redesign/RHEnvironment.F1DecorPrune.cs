using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            // The original room generator placed five identical decorative rocks
            // per room. Remove only their exact recast triangles and their own
            // colliders, never a region of the floor or supporting architecture.
            // Keep the two root-span footings in the root hall and the bank stone
            // supporting the fallen column in the flooded gallery.
            List<SphereCollider> _validatedCompactF1Rocks;
            readonly List<(SphereCollider rock, Renderer renderer, bool rendered)> _compactF1Disabled = new();
            internal void RestoreCompactF1Rocks()
            {
                foreach (var item in _compactF1Disabled)
                {
                    if (item.rock == null) continue;
                    item.rock.gameObject.SetActive(true); item.rock.enabled = true;
                    if (item.renderer != null) item.renderer.enabled = item.rendered;
                }
                _compactF1Disabled.Clear();
                Physics.SyncTransforms();
            }
            // Validate every exact original boulder mesh (local-space quantized
            // vertices and ordered triangles) before mounting the compact bake.
            // A changed layout never silently leaves invisible collision.
            internal bool ValidateCompactF1Rocks()
            {
                if (!HasCompactF1Surface) return true;
                if (!_mountedSurface.ValidateCompactF1MeshReferences()) return false;
                var wanted = new HashSet<string>(_mountedSurface.F1RemovedRockSignatures, System.StringComparer.Ordinal);
                var matched = new List<SphereCollider>();
                foreach (var rock in _world.GetComponentsInChildren<SphereCollider>(false))
                {
                    if (rock.name != "NaturalFracturedRock" || !rock.enabled || rock.isTrigger ||
                        !rock.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                        continue;
                    var m = filter.sharedMesh;
                    var transform = _world.worldToLocalMatrix * rock.transform.localToWorldMatrix;
                    ulong hash = 14695981039346656037UL;
                    void Add(int x) { unchecked { hash ^= (uint)x; hash *= 1099511628211UL; } }
                    foreach (var v in m.vertices)
                    {
                        var q = transform.MultiplyPoint3x4(v);
                        Add(Mathf.RoundToInt(q.x * 500)); Add(Mathf.RoundToInt(q.y * 500)); Add(Mathf.RoundToInt(q.z * 500));
                    }
                    foreach (var i in m.triangles) Add(i);
                    if (wanted.Remove(hash.ToString("X16"))) matched.Add(rock);
                }
                if (wanted.Count != 0 || matched.Count != 37) return false;
                _validatedCompactF1Rocks = matched;
                return true;
            }

            internal void PruneF1RepeatedBoulders(RedesignView view)
            {
                if (HasCompactF1Surface)
                {
                    if (_validatedCompactF1Rocks == null || _validatedCompactF1Rocks.Count != 37)
                        throw new System.InvalidOperationException("Compact F1 boulder proof missing.");
                    foreach (var rock in _validatedCompactF1Rocks)
                    {
                        rock.TryGetComponent<Renderer>(out var renderer);
                        _compactF1Disabled.Add((rock, renderer, renderer != null && renderer.enabled));
                        if (renderer != null) renderer.enabled = false;
                        rock.enabled = false; rock.gameObject.SetActive(false);
                    }
                    Physics.SyncTransforms();
                    Debug.Log("[F1 compact] 37 verified decorative obstacles disabled; triangle removal already baked.");
                    return;
                }
                if (_level != 1 || Rooms.Length != 8 || !OpenFirstFloor) return;
                Vector3Int Key(Vector3 v) => new Vector3Int(Mathf.RoundToInt(v.x*500),Mathf.RoundToInt(v.y*500),Mathf.RoundToInt(v.z*500));
                int total=0,triangles=0;
                for(int roomIndex=0;roomIndex<Rooms.Length;roomIndex++)
                {
                    var room=Rooms[roomIndex];
                    var rocks=new List<SphereCollider>();
                    foreach(var rock in _world.GetComponentsInChildren<SphereCollider>(false))
                    {
                        if(rock==null || !rock.enabled || rock.name!="NaturalFracturedRock" ||
                           rock.isTrigger || Mathf.Abs(rock.bounds.size.x-1.25f)>.035f ||
                           Mathf.Abs(rock.bounds.size.z-1.25f)>.035f) continue;
                        var p=_world.InverseTransformPoint(rock.bounds.center);
                        if(room.Contains(new Vector3(p.x,room.center.y,p.z)))rocks.Add(rock);
                    }
                    // Fail closed on a different room template: never classify an unknown rock.
                    if(rocks.Count!=5){Debug.LogWarning($"[F1 decor prune] room {roomIndex:00}: expected 5 repeated boulders, found {rocks.Count}; kept.");continue;}
                    rocks.Sort((a,b)=>a.transform.position.z.CompareTo(b.transform.position.z));
                    var unwanted=new List<SphereCollider>();
                    for(int i=0;i<rocks.Count;i++)
                    {
                        if(roomIndex==3&&(i==0||i==2)||roomIndex==4&&i==4)continue;
                        unwanted.Add(rocks[i]);
                    }
                    if(_mountedSurface==null)
                    {
                        // Unknown fallback layout: keep original visuals and physical obstacles.
                        continue;
                    }
                    var group=_mountedSurface.transform.Find($"Room_{roomIndex:00}/Rock and masonry");
                    if(group==null||!group.TryGetComponent<MeshFilter>(out var target)||target.sharedMesh==null||
                       !target.sharedMesh.isReadable||target.sharedMesh.subMeshCount!=1)continue;
                    var source=target.sharedMesh;
                    var v=source.vertices;var c=source.colors;var ids=source.triangles;
                    if(c.Length!=v.Length)continue;
                    var mapped=new Vector3Int[v.Length];
                    for(int j=0;j<v.Length;j++)mapped[j]=Key(target.transform.TransformPoint(v[j]));
                    var remove=new bool[ids.Length/3];int count=0;var accepted=new List<SphereCollider>();
                    foreach(var rock in unwanted)
                    {
                        if(!rock.TryGetComponent<MeshFilter>(out var original)||original.sharedMesh==null||!original.sharedMesh.isReadable)continue;
                        var keys=new HashSet<Vector3Int>();
                        foreach(var p in original.sharedMesh.vertices)keys.Add(Key(original.transform.TransformPoint(p)+_world.up*.004f));
                        var matches=new List<int>();
                        for(int j=0;j<ids.Length;j+=3)
                        {
                            if(remove[j/3]||Mathf.Abs(c[ids[j]].a-.105f)>.002f)continue;
                            if(keys.Contains(mapped[ids[j]])&&keys.Contains(mapped[ids[j+1]])&&keys.Contains(mapped[ids[j+2]]))matches.Add(j/3);
                        }
                        int expected=original.sharedMesh.triangles.Length/3;
                        // Never hide the physical rock until every source triangle is accounted for.
                        if(expected<=0||matches.Count!=expected)
                        {
                            Debug.LogWarning($"[F1 decor prune] kept {rock.transform.position}: {matches.Count}/{expected} triangle matches");continue;
                        }
                        foreach(int j in matches)remove[j]=true;
                        count+=matches.Count;accepted.Add(rock);
                    }
                    if(count==0)continue;
                    var remaining=new List<int>(ids.Length-count*3);
                    for(int j=0;j<ids.Length;j+=3)if(!remove[j/3]){remaining.Add(ids[j]);remaining.Add(ids[j+1]);remaining.Add(ids[j+2]);}
                    var mesh=UnityEngine.Object.Instantiate(source);
                    mesh.name=source.name+" - F1 repeated boulders removed";
                    mesh.SetTriangles(remaining,0,false);
                    target.sharedMesh=mesh;view.Meshes.Add(mesh);view.Triangles-=count;triangles+=count;
                    foreach(var rock in accepted){if(rock.TryGetComponent<Renderer>(out var renderer))renderer.enabled=false;rock.enabled=false;rock.gameObject.SetActive(false);total++;}
                    Debug.Log($"[F1 decor prune] room={roomIndex:00} exact decorative triangles removed={count}");
                }
                Physics.SyncTransforms();
                Debug.Log($"[F1 decor prune] removed repeated decorative rocks={total}; baked triangles={triangles}; structural stones unaffected.");
            }
        }
    }
}
