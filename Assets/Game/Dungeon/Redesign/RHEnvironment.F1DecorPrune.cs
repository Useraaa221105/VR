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
            internal void PruneF1RepeatedBoulders(RedesignView view)
            {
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
