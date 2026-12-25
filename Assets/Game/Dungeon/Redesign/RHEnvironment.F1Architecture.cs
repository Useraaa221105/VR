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
            // Decorative archaeology fitted to the ORIGINAL F1 collision shell. No collider,
            // navigation mesh, room dimension, floor, enemy, light or distant vista is changed.
            internal void DressF1Architecture(RedesignView view)
            {
                if (_level != 1 || Rooms.Length != 8 || !OpenFirstFloor || _mountedSurface == null) return;
                var walls = new List<MeshCollider>(); var tunnels = new List<MeshCollider>();
                foreach (var c in _world.GetComponentsInChildren<MeshCollider>(false))
                {
                    if (c.sharedMesh == null || !c.enabled || c.isTrigger) continue;
                    if (c.name == "OrganicRockWalls") walls.Add(c);
                    else if (c.name == "NaturalPassageWallsAndRoof") tunnels.Add(c);
                }
                if (walls.Count != 8 || tunnels.Count != 7)
                {
                    Debug.LogWarning($"[F1 architecture] Original topology unexpected ({walls.Count} rooms, {tunnels.Count} passages); retained original art.");
                    return;
                }
                TrimBakedPassageMouths(view,tunnels);
                int builtRooms=0,builtTunnels=0,columns=0,arches=0,panels=0,rimSections=0,partialVaults=0;
                // Facing codes: north=0, east=1, south=2, west=3. Every composition
                // uses DEAD wall edges, not the actual corridor entrances or descent.
                int[,] sides={{2,-1},{3,-1},{2,-1},{0,1},{1,-1},{3,-1},{3,-1},{2,1}};
                var colors=new[]{new Color(.65f,.70f,.62f),new Color(.56f,.64f,.60f),new Color(.54f,.65f,.47f),new Color(.63f,.64f,.55f),new Color(.56f,.65f,.67f),new Color(.49f,.59f,.61f),new Color(.74f,.63f,.49f),new Color(.63f,.67f,.60f)};
                bool captureArchitecture=F1PreparedRoomDecor.CaptureRequested;
                if(!captureArchitecture)
                {
                    if(TryMountF1RoomArchitecture(view))builtRooms=8;
                    else Debug.LogError("[Prepared F1 room architecture] Missing/stale; retain authored shell and bridge physics.");
                }
#if UNITY_EDITOR
                if(captureArchitecture)
                {
                var capturedArchitecture=new F1PreparedRoomArchitecture.Row[8];
                try
                {
                for(int roomIndex=0;roomIndex<Rooms.Length;roomIndex++)
                {
                    var room=Rooms[roomIndex];MeshCollider wall=null;float best=.25f;
                    foreach(var c in walls)
                    {
                        var at=_world.InverseTransformPoint(c.transform.position);at.y=0f;
                        var d=(at-room.center).sqrMagnitude;if(d<best){best=d;wall=c;}
                    }
                    if(wall==null) continue;
                    var batch=new F1StoneBatch();Color ink=colors[roomIndex];
                    rimSections+=F1MasonryRim(batch,wall,ink,roomIndex);
                    for(int j=0;j<2;j++)
                    {
                        int side=sides[roomIndex,j];if(side<0)continue;
                        Vector3 f=side==0?Vector3.forward:side==1?Vector3.right:side==2?Vector3.back:Vector3.left;
                        Vector3 u=Vector3.Cross(Vector3.up,f);
                        float halfWidth=Mathf.Abs(f.x)>.5f?room.extents.z:room.extents.x;
                        float reach=Mathf.Abs(f.x)>.5f?room.extents.x:room.extents.z;
                        // One locally broken gallery on each selected side; 2–3 large bays,
                        // not a repeated wall of tiny stones and not a sealed new room.
                        int count=roomIndex==4?3:roomIndex==3?2:roomIndex==7?1:1;
                        float bayWidth=Mathf.Min((halfWidth*2f-1.6f)/count,count==1?4.45f:6.40f);
                        for(int bay=0;bay<count;bay++)
                        {
                            float along=count==1?(roomIndex==2?-.7f:roomIndex==5?.82f:0f):-(count*bayWidth)*.5f+(bay+.5f)*bayWidth;
                            float left=along-bayWidth*.5f+.09f,right=along+bayWidth*.5f-.09f;
                            float boundary=reach;
                            // Derive the nearest physically permitted face from this room's actual
                            // mesh collider, sampling the entire bay at multiple heights. If any
                            // sample finds an opening, omit the bay instead of blocking the exit.
                            if(!F1WallFace(wall,room.center,f,u,left,right,reach,out boundary)) continue;
                            Vector3 origin=room.center+f*(boundary+.035f)+u*along;
                            bool niche=(roomIndex==0&&j==1&&bay==0)||(roomIndex==1&&bay==1)||(roomIndex==3&&j==0&&bay==1)||
                                (roomIndex==4&&bay==0)||(roomIndex==5&&j==0&&bay==1)||(roomIndex==6&&j==0&&bay==0)||(roomIndex==7&&j==0&&bay==1);
                            bool ruined=(roomIndex==2&&((j==0&&bay==1)||(j==1&&bay==0)))||(roomIndex==3&&j==1&&bay==0)||
                                (roomIndex==5&&j==1&&bay==count-1)||(roomIndex==7&&j==1&&bay==0);
                            float height=roomIndex==7?4.55f:roomIndex==0?4.35f:roomIndex==3?3.53f:roomIndex==4?3.68f:roomIndex==6?3.90f:3.80f;
                            batch.Bay(origin,u,f,bayWidth-.18f,height,ink,roomIndex*17+j*7+bay,niche,ruined,roomIndex,j==0&&bay==0);
                            columns+=2;if(!ruined)arches++;if(niche)panels++;
                        }
                    }
                    if((roomIndex==0||roomIndex==2||roomIndex==7)&&F1CornerVault(batch,wall,room,ink,roomIndex))partialVaults++;

                    if(roomIndex==4)
                    {
                        Collider chosen=null;
                        foreach(var rock in _world.GetComponentsInChildren<Collider>(false))
                        {
                            if(!rock.enabled||rock.name!="NaturalFracturedRock"||rock.bounds.size.x<1.0f||rock.bounds.size.z<1.0f)continue;
                            var q=_world.InverseTransformPoint(rock.bounds.center);
                            if(!room.Contains(new Vector3(q.x,room.center.y,q.z)))continue;
                            if(Mathf.Abs(q.x-room.center.x)<room.extents.x*.55f)continue;
                            chosen=rock;
                        }
                        if(chosen!=null)
                        {
                            var q=_world.InverseTransformPoint(chosen.bounds.center);q.y+=.23f;
                            float fit=Mathf.Min(chosen.bounds.size.x,chosen.bounds.size.z);
                            batch.FallenDrum(q,new Vector3(.38f,.17f,.91f),Mathf.Min(1.05f,fit*.82f),Mathf.Min(.25f,fit*.21f),ink,roomIndex*17+2);
                            Debug.Log("[F1 atlas detail] Fallen fluted drum mounted on pre-existing bank rock.");
                        }
                    }
                    if(batch.Count==0)continue;
                    var worldCenter=_world.TransformPoint(room.center);
                    var box=new Vector4(worldCenter.x,worldCenter.z,room.extents.x+1.25f,room.extents.z+1.25f);
                    F1ArchitectureMesh(view,batch,$"F1 necropolis architecture - room {roomIndex:00}",box,roomIndex);
                    capturedArchitecture[roomIndex]=new F1PreparedRoomArchitecture.Row{
                        mesh=PreparedMeshExactStorage.OptimizeCopy(view.Meshes[view.Meshes.Count-1]),
                        lamps=batch.LocalLamps.ToArray()
                    };
                    builtRooms++;
                }
                F1PreparedRoomArchitecture.Bake(_propsKey,F1PreparedRoomDecor.SourceFingerprint(),_mountedSurface.Atmosphere,capturedArchitecture);
                }
                finally
                {
                    foreach(var row in capturedArchitecture)
                        if(row!=null&&row.mesh!=null&&!UnityEditor.EditorUtility.IsPersistent(row.mesh))UnityEngine.Object.DestroyImmediate(row.mesh);
                }
                }
#endif
                tunnels.Sort((a,b)=>string.CompareOrdinal(a.transform.parent?.name,b.transform.parent?.name));
                // Only these seven F1 passage wall meshes are replaced. Their
                // original floor and every room collider remain as authored.
                for(int i=0;i<tunnels.Count;i++)
                {
                    var tunnel=tunnels[i];var mesh=tunnel.sharedMesh;
                    var floor=tunnel.transform.parent?.Find("PassageFloor");
                    var oldRender=tunnel.GetComponent<Renderer>();
                    if(mesh==null || !mesh.isReadable || floor==null ||
                        !floor.TryGetComponent<BoxCollider>(out var floorCollider) || !floorCollider.enabled)
                    {
                        if(oldRender!=null)view.Hidden.RemoveAll(r=>r==oldRender);
                        Debug.LogError("[F1 open passage] Missing original floor/shell: "+tunnel.transform.parent?.name);
                        continue;
                    }
                    var verts=mesh.vertices;
                    float minZ=float.PositiveInfinity,maxZ=float.NegativeInfinity,minX=float.PositiveInfinity,maxX=float.NegativeInfinity;
                    foreach(var p in verts){minZ=Mathf.Min(minZ,p.z);maxZ=Mathf.Max(maxZ,p.z);minX=Mathf.Min(minX,p.x);maxX=Mathf.Max(maxX,p.x);}
                    float length=maxZ-minZ,clear=maxX-minX;
                    if(verts.Length<8 || length<1.6f || Mathf.Abs(clear-2.8f)>.07f)
                    {
                        if(oldRender!=null)view.Hidden.RemoveAll(r=>r==oldRender);
                        Debug.LogError($"[F1 open passage] Unexpected shape {clear:0.000} x {length:0.000}m; keep original shell.");
                        continue;
                    }
                    var local=_world.worldToLocalMatrix*tunnel.transform.localToWorldMatrix;
                    const float railHeight=.72f,railDepth=.42f;
                    var centre=tunnel.transform.TransformPoint(new Vector3(0,0,(minZ+maxZ)*.5f));
                    bool x=Mathf.Abs(tunnel.transform.forward.x)>.5f;
                    float half=length*.5f+.12f;
                    var box=new Vector4(centre.x,centre.z,x?half:1.88f,x?1.88f:half);
                    var savedBridge=F1PassageModels.PlaceBridge(_host,i,local.MultiplyPoint3x4(new Vector3(0,0,(minZ+maxZ)*.5f)),local.rotation);
                    if(savedBridge==null)
                    {
                        var batch=new F1StoneBatch();
                        batch.OpenBridge(minX,maxX,minZ,maxZ,local,new Color(.39f,.48f,.40f),i,railHeight,railDepth);
                        if(batch.Count==0){if(oldRender!=null)view.Hidden.RemoveAll(r=>r==oldRender);continue;}
                        F1ArchitectureMesh(view,batch,$"F1 open bridge masonry {i:00}",box,-1);
                    }
                    else
                    {
                        savedBridge.transform.localScale=local.lossyScale;
                        view.Triangles+=PassageModelTriangles(savedBridge);
                    }

                    // Inner face follows the original 2.8m clear section and
                    // the original end overlap, without tall invisible walls.
                    var guard=new GameObject($"F1 open bridge collision {i:00}");
                    guard.layer=tunnel.gameObject.layer;
                    guard.transform.SetParent(_host,false);
                    guard.transform.SetLocalPositionAndRotation(local.MultiplyPoint3x4(Vector3.zero),local.rotation);
                    guard.transform.localScale=local.lossyScale;
                    for(int side=-1;side<=1;side+=2)
                    {
                        var collider=guard.AddComponent<BoxCollider>();
                        collider.center=new Vector3((side<0?minX:maxX)+side*railDepth*.5f,railHeight*.5f,(minZ+maxZ)*.5f);
                        collider.size=new Vector3(railDepth,railHeight,length);
                        collider.isTrigger=false;
                        collider.enabled=false;
                        collider.sharedMaterial=tunnel.sharedMaterial;
                        view.ArchPierColliders.Add(collider);
                    }
                    view.OpenPassageOriginalColliders.Add(tunnel);
                    if(oldRender!=null && !view.Hidden.Contains(oldRender))view.Hidden.Add(oldRender);
                    builtTunnels++;
                    Debug.Log($"[F1 open passage] {i+1}/7: clear={clear:0.000}m length={length:0.000}m, two visible .72m guards, original separate floor retained.");
                }
                DressSavedPassageArches(view,tunnels);
                Debug.Log($"[F1 architecture] Original topology: {builtRooms}/8 rooms, {builtTunnels}/7 open corridors, {columns} engaged piers, {arches} open arcades, {panels} crypt niches, {rimSections} retaining-wall sections, {partialVaults} high partial corner vaults. Only passage shell physics substituted.");
            }
            // Prefab model factory. Pivots are in model metres, independent of
            // dungeon origin or room transform. The bridge's original floor and
            // physics are intentionally excluded: the runtime keeps those intact.
            internal static Mesh BuildPassageBridgeMesh(int passage,float length)
            {
                if(passage<0||passage>6||length<=1.6f)throw new ArgumentOutOfRangeException(nameof(passage));
                var batch=new F1StoneBatch();
                batch.PassageBridgeBody(passage,length);
                return BuildPassageArtMesh(batch,$"Ancient bridge {passage} - weathered masonry");
            }

            internal static Mesh BuildPassageArchMesh(int variant)
            {
                if(variant<0||variant>3)throw new ArgumentOutOfRangeException(nameof(variant));
                var batch=new F1StoneBatch();
                batch.PassageArchBody(variant);
                return BuildPassageArtMesh(batch,$"Ancient arch {variant} - carved masonry");
            }

            static Mesh BuildPassageArtMesh(F1StoneBatch batch,string label)
            {
                var ch=batch.Data;
                var mesh=new Mesh{name=label,indexFormat=ch.V.Count>=65536?IndexFormat.UInt32:IndexFormat.UInt16};
                // ChippedStone is also used by the protected room renderer. Its
                // geometry remains identical; only these independent new models
                // translate the stone role to the Passage Art shader.
                for(int i=0;i<ch.C.Count;i++){
                    var c=ch.C[i];if(Mathf.Abs(c.a-.1305f)<.0008f)c.a=.10f;ch.C[i]=c;
                }
                var ids=new int[ch.V.Count];for(int i=0;i<ids.Length;i++)ids[i]=i;
                mesh.SetVertices(ch.V);mesh.SetNormals(ch.N);mesh.SetColors(ch.C);
                if(ch.U!=null)mesh.SetUVs(0,ch.U);
                mesh.SetIndices(ids,MeshTopology.Triangles,0,true);
                return mesh;
            }

            internal static void DressPassageBridgeModel(Transform parent,int passage,float length)
            {
                // Distinct left/right clusters: sparse 1, broken medium 2,
                // dense 3. Dense runs intentionally occupy only chosen outer
                // masonry, while the central crossing and lamps remain open.
                int[,] scheme={{1,2},{3,1},{2,3},{1,1},{3,2},{2,3},{1,3}};
                passage=Mathf.Clamp(passage,0,6);
                for(int side=-1;side<=1;side+=2)
                {
                    float lampZ=Mathf.Lerp(-length*.5f+.5f,length*.5f-.5f,side<0?.29f:.72f);
                    F1PassageLantern.Place(parent,new Vector3(side*1.66f,.72f,lampZ),Quaternion.identity,(passage+side+2)%2==0?0:2);
                    var outward=Quaternion.LookRotation(Vector3.right*side,Vector3.up);
                    int density=scheme[passage,side<0?0:1];
                    for(int i=0;i<density;i++)
                    {
                        float t=(i+.5f)/density;
                        float z=Mathf.Lerp(-length*.5f+.36f,length*.5f-.36f,t)
                            +Mathf.Sin((passage+1)*1.7f+i*2.9f+side)*Mathf.Min(.27f,length*.07f);
                        z=Mathf.Clamp(z,-length*.5f+.26f,length*.5f-.26f);
                        var plant=density==3&&i==1?F1PassageFoliage.Kind.VineLong:F1PassageFoliage.Kind.IvyHanging;
                        F1PassageFoliage.Place(parent,plant,density==3?2:(passage+i+side+4)%2,
                            new Vector3(side*1.831f,.68f,z),outward,density==3?1.00f:.76f);
                        // Roots grow from real joints, on the outside wall.
                        if(density>1||i==0)
                            F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.IvySmall,(passage+i+side+3)%3,
                                new Vector3(side*1.831f,.12f,z+.12f),outward,density==3?.90f:.67f);
                        if(Mathf.Abs(z-lampZ)>.32f)
                            F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.Moss,(passage+i+side+3)%3,
                                new Vector3(side*1.65f,.722f,z),Quaternion.identity,density==3?.76f:.54f);
                    }
                    // Low climbing ivy on one or two interior-facing rail joints.
                    // Root touches the masonry; no new collider or tread decoration.
                    if(density>=2)
                        F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.IvySmall,(passage+side+4)%3,
                            new Vector3(side*1.395f,.115f,side*length*.20f),
                            Quaternion.LookRotation(Vector3.right*-side,Vector3.up),.68f);
                    float fernZ=side<0?length*.31f:-length*.30f;
                    if(Mathf.Abs(fernZ-lampZ)>.34f)
                        F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.Fern,(passage+side+4)%3,
                            new Vector3(side*1.74f,.72f,fernZ),Quaternion.AngleAxis(passage*51f+side*27f,Vector3.up),.47f);
                    if(density>1)
                        F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.Grass,(passage+side+5)%3,
                            new Vector3(side*1.74f,.72f,-fernZ*.45f),Quaternion.identity,.42f);
                }
            }

            internal static void DressPassageArchModel(Transform parent,int variant)
            {
                for(int side=-1;side<=1;side+=2)
                for(int face=-1;face<=1;face+=2)
                {
                    bool lamp=variant==3&&side==face;
                    var rotation=Quaternion.LookRotation(Vector3.forward*face,Vector3.up);
                    float z=face*.315f;
                    if(lamp)F1PassageLantern.Place(parent,new Vector3(side*1.68f,1.53f,z),rotation,1);
                    bool dense=variant==1||(variant==0&&side<0)||(variant==2&&side>0&&face<0)||(variant==3&&!lamp);
                    int n=lamp?2:dense?3:2;
                    if(variant==2&&side<0&&face>0)n=1;
                    for(int i=0;i<n;i++)
                    {
                        float x=side*(1.70f+.035f*Mathf.Sin(variant*5+face+i*1.8f));
                        float y=.15f+i*.41f;
                        F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.IvySmall,(variant+i+side+face+6)%3,
                            new Vector3(x,y,z),rotation,dense?1.13f:.84f);
                    }
                    if(dense&&!lamp)
                    {
                        // Hangs from the visible outer shoulder, not from empty space.
                        F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.IvyHanging,(variant+side+face+4)%3,
                            new Vector3(side*1.72f,2.13f,z),rotation,.68f);
                    }
                    if(face==1&&side==(variant%2==0?1:-1))
                        F1PassageFoliage.Place(parent,F1PassageFoliage.Kind.Fern,variant%3,
                            new Vector3(side*1.87f,.11f,.04f),Quaternion.identity,.46f);
                }
            }


            static int PassageModelTriangles(GameObject model)
            {
                int count=0;if(model==null)return count;
                foreach(var f in model.GetComponentsInChildren<MeshFilter>(true))
                    if(f.sharedMesh!=null)
                        for(int i=0;i<f.sharedMesh.subMeshCount;i++)
                            if(f.sharedMesh.GetTopology(i)==MeshTopology.Triangles)count+=(int)f.sharedMesh.GetIndexCount(i)/3;
                return count;
            }

            void DressSavedPassageArches(RedesignView view,List<MeshCollider> tunnels)
            {
                // These six visual arches were generated by the existing
                // continuity pass. All source piers/box colliders survive.
                // Match to the actual connector endpoint and heading before
                // replacement so no ornamental arch elsewhere in a room changes.
                var candidates=new List<(MeshFilter filter,int order)>();
                foreach(var old in _host.GetComponentsInChildren<MeshFilter>(true))
                {
                    if(old.name!="Cave - continuous stone arch"||old.transform.parent!=_host||old.sharedMesh==null)continue;
                    float best=.70f*.70f;int order=-1;
                    for(int i=0;i<tunnels.Count;i++)
                    {
                        var passage=tunnels[i];var b=passage.sharedMesh.bounds;
                        if(Mathf.Abs(Vector3.Dot(passage.transform.forward,old.transform.forward))<.90f)continue;
                        for(int end=0;end<2;end++)
                        {
                            var at=passage.transform.TransformPoint(new Vector3(0,0,end==0?b.min.z:b.max.z));
                            var d=old.transform.position-at;float vertical=Mathf.Abs(d.y);d.y=0f;
                            if(vertical<.22f&&d.sqrMagnitude<best){best=d.sqrMagnitude;order=i*2+end;}
                        }
                    }
                    if(order>=0)candidates.Add((old,order));
                }
                candidates.Sort((a,b)=>a.order.CompareTo(b.order));
                int[] variants={0,1,3,2,1,0};
                int made=0;
                foreach(var c in candidates)
                {
                    var f=c.filter;int variant=variants[made%variants.Length];
                    var saved=F1PassageModels.PlaceArch(f.transform,variant,Vector3.zero,Quaternion.identity);
                    if(saved==null)continue; // original continuity mesh remains visible
                    // Mesh ownership remains with the old RedesignView; shared
                    // prefab assets are never added to its destruction list.
                    view.Triangles-=(int)f.sharedMesh.GetIndexCount(0)/3;
                    f.sharedMesh=null;
                    view.Triangles+=PassageModelTriangles(saved);
                    made++;
                }
                Debug.Log($"[F1 passage kit] Replaced {made}/{candidates.Count} matched original passage arch visuals; pier colliders and arch pivots unchanged.");
            }
            struct PassageCutVertex
            {
                internal Vector3 P,N;internal Color C;internal Vector2 U;internal Vector4 T;
                internal static PassageCutVertex Mix(PassageCutVertex a,PassageCutVertex b,float t)
                {
                    return new PassageCutVertex{P=Vector3.LerpUnclamped(a.P,b.P,t),
                        N=Vector3.LerpUnclamped(a.N,b.N,t).normalized,C=Color.LerpUnclamped(a.C,b.C,t),
                        U=Vector2.LerpUnclamped(a.U,b.U,t),T=Vector4.LerpUnclamped(a.T,b.T,t)};
                }
            }

            // Clip an individual polygon, preserving interpolated source
            // attributes. Render-only mesh, never a collider or source asset.
            static List<PassageCutVertex> ClipPassagePoly(List<PassageCutVertex> input,Func<PassageCutVertex,float> plane,bool inside)
            {
                var result=new List<PassageCutVertex>(input.Count+1);
                if(input.Count<3)return result;
                var a=input[input.Count-1];float da=plane(a);bool was=inside?da>=0f:da<=0f;
                foreach(var b in input)
                {
                    float db=plane(b);bool keep=inside?db>=0f:db<=0f;
                    if(was!=keep)
                    {
                        float den=da-db;
                        if(Mathf.Abs(den)>.0000001f)result.Add(PassageCutVertex.Mix(a,b,Mathf.Clamp01(da/den)));
                    }
                    if(keep)result.Add(b);
                    a=b;da=db;was=keep;
                }
                return result;
            }

            void TrimBakedPassageMouths(RedesignView view,List<MeshCollider> tunnels)
            {
                if(_level!=1||_mountedSurface==null||tunnels.Count!=7||HasCompactF1Surface)return;
                int changedMeshes=0,changedTris=0;
                // Baked CaveRim colour role = .105. The floor is at y=0 and
                // cannot intersect the removal boxes (strict y>=.725).
                // 14 endpoint strips only; 0.06m inside each real end to keep
                // the room footprint outside the clipped volume.
                foreach(var f in _mountedSurface.GetComponentsInChildren<MeshFilter>(false))
                {
                    if(f.sharedMesh==null||!f.sharedMesh.isReadable||f.sharedMesh.subMeshCount!=1||
                        f.sharedMesh.GetTopology(0)!=MeshTopology.Triangles||
                        f.GetComponent<Collider>()!=null||!(f.name=="Rock and masonry"||f.name.StartsWith("Rock and masonry_",StringComparison.Ordinal)))continue;
                    var source=f.sharedMesh;
                    var bounds=f.GetComponent<MeshRenderer>()?.bounds;
                    if(!bounds.HasValue)continue;
                    var near=new List<MeshCollider>();
                    foreach(var t in tunnels)
                    {
                        var b=t.bounds;b.Expand(new Vector3(6f,.2f,6f));
                        if(b.Intersects(bounds.Value))near.Add(t);
                    }
                    if(near.Count==0)continue;
                    var frames=new List<(Matrix4x4 matrix,Bounds shell)>();
                    var meshToWorld=f.transform.localToWorldMatrix;
                    foreach(var tunnel in near)frames.Add((tunnel.transform.worldToLocalMatrix*meshToWorld,tunnel.sharedMesh.bounds));
                    var v=source.vertices;var n=source.normals;var c=source.colors;
                    if(v.Length!=c.Length||v.Length!=n.Length)continue;
                    var uv=source.uv;var tan=source.tangents;
                    bool hasUV=uv.Length==v.Length,hasT=tan.Length==v.Length;
                    var ids=source.GetIndices(0);
                    var newIds=new List<int>(ids.Length);
                    List<Vector3> positions=null,normals=null;
                    List<Color> colors=null;List<Vector2> uvs=null;List<Vector4> tangents=null;
                    PassageCutVertex Old(int i)=>new PassageCutVertex{P=v[i],N=n[i],C=c[i],U=hasUV?uv[i]:Vector2.zero,T=hasT?tan[i]:Vector4.zero};
                    int cut=0;
                    for(int i=0;i+2<ids.Length;i+=3)
                    {
                        int ia=ids[i],ib=ids[i+1],ic=ids[i+2];
                        bool replaced=false;
                        if(Mathf.Abs(c[ia].a-.105f)<.0017f&&Mathf.Abs(c[ib].a-.105f)<.0017f&&Mathf.Abs(c[ic].a-.105f)<.0017f)
                        foreach(var frame in frames)
                        {
                            var matrix=frame.matrix;
                            var a=matrix.MultiplyPoint3x4(v[ia]);var b=matrix.MultiplyPoint3x4(v[ib]);var d=matrix.MultiplyPoint3x4(v[ic]);
                            var lo=Vector3.Min(a,Vector3.Min(b,d));var hi=Vector3.Max(a,Vector3.Max(b,d));
                            if(hi.y<.725f||lo.y>1.70f)continue;
                            var shell=frame.shell;
                            for(int end=0;end<2&&!replaced;end++)
                            {
                                float edge=end==0?shell.min.z:shell.max.z;
                                float z0=end==0?edge+.06f:edge-1.10f,z1=end==0?edge+1.10f:edge-.06f;
                                if(hi.z<z0||lo.z>z1)continue;
                                for(int sign=-1;sign<=1&&!replaced;sign+=2)
                                {
                                    float x0=sign<0?-3.15f:1.415f,x1=sign<0?-1.415f:3.15f;
                                    if(hi.x<x0||lo.x>x1)continue;
                                    var tri=new List<PassageCutVertex>(3){Old(ia),Old(ib),Old(ic)};
                                    float Plane(PassageCutVertex q,int p)
                                    {
                                        var w=matrix.MultiplyPoint3x4(q.P);
                                        switch(p){case 0:return w.x-x0;case 1:return x1-w.x;case 2:return w.z-z0;
                                            case 3:return z1-w.z;case 4:return w.y-.725f;default:return 1.70f-w.y;}
                                    }
                                    var probe=tri;
                                    for(int p=0;p<6&&probe.Count>=3;p++){int pp=p;probe=ClipPassagePoly(probe,q=>Plane(q,pp),true);}
                                    if(probe.Count<3)continue;
                                    // A real intersection exists. Retain every part OUTSIDE
                                    // this convex box, including triangles crossing its border.
                                    if(positions==null)
                                    {
                                        positions=new List<Vector3>(v);normals=new List<Vector3>(n);colors=new List<Color>(c);
                                        if(hasUV)uvs=new List<Vector2>(uv);if(hasT)tangents=new List<Vector4>(tan);
                                    }
                                    var remaining=tri;
                                    for(int p=0;p<6&&remaining.Count>=3;p++)
                                    {
                                        int pp=p;var outside=ClipPassagePoly(remaining,q=>Plane(q,pp),false);
                                        if(outside.Count>=3)
                                        {
                                            int start=positions.Count;
                                            foreach(var q in outside){positions.Add(q.P);normals.Add(q.N);colors.Add(q.C);if(hasUV)uvs.Add(q.U);if(hasT)tangents.Add(q.T);}
                                            for(int k=1;k+1<outside.Count;k++)
                                                if(Vector3.Cross(outside[k].P-outside[0].P,outside[k+1].P-outside[0].P).sqrMagnitude>1e-10f)
                                                {newIds.Add(start);newIds.Add(start+k);newIds.Add(start+k+1);}
                                        }
                                        remaining=ClipPassagePoly(remaining,q=>Plane(q,pp),true);
                                    }
                                    replaced=true;cut++;
                                }
                            }
                            if(replaced)break;
                        }
                        if(!replaced){newIds.Add(ia);newIds.Add(ib);newIds.Add(ic);}
                    }
                    if(cut==0||positions==null)continue;
                    var mesh=new Mesh{name=source.name+" - F1 mouth-only cut",indexFormat=positions.Count>=65536?IndexFormat.UInt32:IndexFormat.UInt16};
                    mesh.SetVertices(positions);mesh.SetNormals(normals);mesh.SetColors(colors);
                    if(hasUV)mesh.SetUVs(0,uvs);if(hasT)mesh.SetTangents(tangents);
                    mesh.SetIndices(newIds,MeshTopology.Triangles,0,true);
                    f.sharedMesh=mesh;
                    view.Meshes.Add(mesh);view.Triangles+=(newIds.Count-ids.Length)/3;ReleaseF1SupersededRuntimeMesh(view,source);
                    changedTris+=cut;changedMeshes++;
                    Debug.Log($"[F1 passage joins] clipped {cut} old CaveRim triangles from {source.name}, role=.105; bounds limited to mouth strips x=±1.415..3.15 y=.725..1.70; source asset retained.");
                }
                Debug.Log($"[F1 passage joins] {changedMeshes} visual chunks, {changedTris} original triangles intersected, no floor/physics edit.");
            }
            // Exactly the same 144 radial collider samples and gap rejection used by the
            // saved original CaveRim, now faced in masonry. The old rock remains as backing
            // within the retaining wall. The stone front never crosses the old collision line.
            int F1MasonryRim(F1StoneBatch batch,MeshCollider wall,Color ink,int roomIndex)
            {
                const int count=144;var hits=new Vector3[count];var ok=new bool[count];
                var anchor=wall.transform.TransformPoint(new Vector3(wall.sharedMesh.bounds.center.x,0f,wall.sharedMesh.bounds.center.z));
                anchor.y=_world.position.y+.32f;
                float max=Mathf.Max(wall.bounds.size.x,wall.bounds.size.z)*.84f+2.8f;
                for(int i=0;i<count;i++)
                {
                    float theta=(i+.37f)*Mathf.PI*2f/count;
                    if(wall.Raycast(new Ray(anchor,new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta))),out var h,max))
                    {hits[i]=h.point;ok[i]=true;}
                }
                var raw=new List<EdgeSpan>();
                for(int i=0;i<count;i++)
                {
                    int n=(i+1)%count;if(!ok[i]||!ok[n])continue;
                    var delta=hits[n]-hits[i];float len=delta.magnitude;if(len<.035f||len>1.28f)continue;
                    var toward=((hits[n]+hits[i])*.5f-anchor).normalized;
                    var normal=Vector3.Cross(delta,Vector3.up).normalized;
                    if(Vector3.Dot(normal,toward)<0)normal=-normal;
                    if(Mathf.Abs(Vector3.Dot(normal,toward))<.36f)continue;
                    if(!wall.Raycast(new Ray(anchor,toward),out var middle,max)||(middle.point-(hits[n]+hits[i])*.5f).sqrMagnitude>.16f)continue;
                    raw.Add(new EdgeSpan{A=hits[i],B=hits[n],Out=normal});
                }
                MergeInOrder(raw);
                var shore=Rooms[4];int sections=0;
                float Crest(Vector3 p)
                {
                    float bedding=Mathf.PerlinNoise(57+p.x*.32f,63+p.z*.38f);
                    float facet=Mathf.PerlinNoise(51+p.x*.91f,28+p.z*.74f);
                    float near=1f-Mathf.SmoothStep(0,1,Mathf.InverseLerp(shore.extents.x+1.05f,shore.extents.x+2.85f,Mathf.Abs(p.x-shore.center.x)));
                    float lake=Mathf.SmoothStep(0,1,Mathf.InverseLerp(shore.center.z+1.43f,shore.max.z-1.4f,p.z))*near;
                    float old=Mathf.Lerp(.61f+.36f*bedding+.42f*facet,.20f+.14f*facet,lake)+.19f;
                    // Fragments of the original room wall remain higher on selected dead sides.
                    // This creates eight different silhouettes, leaving the original open edges,
                    // floor and every mouth intact. Only the invisible original collision wall
                    // is faced; no new collision, floor or geometry in the corridor.
                    var room=Rooms[roomIndex];float x=(p.x-room.center.x)/room.extents.x,z=(p.z-room.center.z)/room.extents.z;
                    float S(float v)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(.67f,.92f,v));
                    float broken=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.25f,.75f,Mathf.PerlinNoise(p.x*.34f+31,p.z*.26f+17)));
                    float rise=roomIndex==1?S(-x)*(.45f+.63f*broken):
                        roomIndex==2?S(x)*(.25f+.81f*broken):
                        roomIndex==3?Mathf.Max(S(z),S(x)*.72f)*(.59f+1.20f*broken):
                        roomIndex==5?Mathf.Max(S(z),S(-x))*(1.02f+1.18f*broken):
                        roomIndex==6?S(-x)*(.39f+.85f*broken)*(.65f+.35f*Mathf.Abs(z)):0f;
                    return old+rise;
                }
                int junctionSections=0;
                // The original fixed passage edge list; all other masonry stays
                // byte-for-byte identical, including per-section seed/order.
                int[,] mouthEdges={{0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{6,7}};
                float MouthJunction(Vector3 p,Vector3 surfaceOut)
                {
                    float blend=0f;
                    var room=Rooms[roomIndex];
                    for(int e=0;e<mouthEdges.GetLength(0);e++)
                    {
                        int other=mouthEdges[e,0]==roomIndex?mouthEdges[e,1]:mouthEdges[e,1]==roomIndex?mouthEdges[e,0]:-1;
                        if(other<0)continue;
                        var f=(Rooms[other].center-room.center).normalized;
                        if(Vector3.Dot(f,surfaceOut)<.78f)continue;
                        float reach=Mathf.Abs(f.x)>.5f?room.extents.x:room.extents.z;
                        var delta=p-(room.center+f*reach);delta.y=0f;
                        float along=Mathf.Abs(Vector3.Dot(delta,f));
                        float across=Mathf.Abs(Vector3.Dot(delta,Vector3.Cross(Vector3.up,f)));
                        if(along>.57f||across<1.10f||across>2.65f)continue;
                        float a=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.22f,.57f,along));
                        float b=1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1.95f,2.65f,across));
                        blend=Mathf.Max(blend,a*b);
                    }
                    return blend;
                }
                bool seepBuilt=false; foreach(var span in raw)
                {
                    // Subdivide long spans just as the original rock edge does, preserving
                    // all door discontinuities and keeping the stone cap fitted to the rim.
                    int n=Mathf.Max(1,Mathf.CeilToInt(span.Size/1.85f));
                    for(int i=0;i<n;i++)
                    {
                        var a=_world.InverseTransformPoint(Vector3.Lerp(span.A,span.B,i/(float)n));
                        var b=_world.InverseTransformPoint(Vector3.Lerp(span.A,span.B,(i+1f)/n));
                        a.y=b.y=0f;var f=_world.InverseTransformDirection(span.Out).normalized;
                        var u=(b-a).normalized;float width=Vector3.Distance(a,b);
                        if(width<.045f)continue;
                        var mid=(a+b)*.5f;
                        float height=Mathf.Max(Crest(mid),Crest(a),Crest(b));
                                                float joint=MouthJunction(mid,f);
                        if(joint>.01f)junctionSections++;
                        batch.RetainingWall(mid,u,f,width,Mathf.Lerp(height,.72f,joint),ink,roomIndex*101+sections,roomIndex,joint);
                        // Only the locally authored grotto wall can receive the short seep.
                        if(roomIndex==5&&!seepBuilt&&height>1.90f&&width>.48f&&
                           mid.z>Rooms[roomIndex].center.z+Rooms[roomIndex].extents.z*.62f)
                        {batch.WallSeep(mid,u,f,width,height,roomIndex*101+sections);seepBuilt=true;}
                        sections++;
                    }
                }
                if(junctionSections>0)Debug.Log($"[F1 passage joins] room {roomIndex}: {junctionSections} rim segments tapered (source collider unchanged).");
                return sections;
            }
            // High surviving corner rib deliberately frames the bright ceiling opening.
            // Its two legs follow physical dead wall sections; the central walkway stays
            // beneath the original physical ceiling. No complete new roof is constructed.
            bool F1CornerVault(F1StoneBatch batch,MeshCollider wall,Bounds room,Color ink,int seed)
            {
                var source=room.center+new Vector3(-.18f*room.extents.x-2.5f,4.84f,.24f*room.extents.z+1.5f);
                float westAlong=Mathf.Clamp(source.z-room.center.z+.35f,1.9f,room.extents.z-.65f);
                float northAlong=Mathf.Clamp(source.x-room.center.x-.35f,-room.extents.x+.65f,-1.9f);
                if(!F1WallFace(wall,room.center,Vector3.left,Vector3.forward,westAlong-.32f,westAlong+.32f,room.extents.x,out float west))return false;
                if(!F1WallFace(wall,room.center,Vector3.forward,Vector3.right,northAlong-.32f,northAlong+.32f,room.extents.z,out float north))return false;
                var a=room.center+Vector3.left*(west+.30f)+Vector3.forward*westAlong;
                var b=room.center+Vector3.forward*(north+.30f)+Vector3.right*northAlong;
                if(Vector3.Distance(a,b)<1.35f)return false;
                batch.CornerVault(a,b,source,ink,seed);return true;
            }
            bool F1WallFace(MeshCollider wall,Vector3 centre,Vector3 f,Vector3 u,float left,float right,float reach,out float boundary)
            {
                boundary=reach;
                // Unity collision ray from inside, or reverse from outside for one-sided mesh
                // normals. Both are restricted to this exact collider, never a monster or prop.
                var direction=_world.TransformDirection(f).normalized;
                for(int k=0;k<5;k++)
                for(int h=0;h<3;h++)
                {
                    var sample=centre+u*Mathf.Lerp(left,right,k*.25f)+Vector3.up*(.12f+h*1.35f);
                    var start=_world.TransformPoint(sample);RaycastHit hit;
                    bool found=wall.Raycast(new Ray(start,direction),out hit,reach+1.05f);
                    if(!found)found=wall.Raycast(new Ray(start+direction*(reach+1.05f),-direction),out hit,1.70f);
                    if(!found)return false;
                    float distance=Vector3.Dot(_world.InverseTransformPoint(hit.point)-sample,f);
                    if(Mathf.Abs(distance-reach)>.90f)return false;
                    boundary=Mathf.Max(boundary,distance);
                }
                return true;
            }

            void F1ArchitectureMesh(RedesignView view,F1StoneBatch batch,string label,Vector4 box,int mood)
            {
                var mesh=CreateVisualMesh(batch.Data,label);
                var node=new GameObject(label);node.transform.SetParent(_host,false);
                node.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=node.AddComponent<MeshRenderer>();renderer.sharedMaterial=_mountedSurface.Atmosphere;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                BindF1ArchitectureShader(renderer,box,mood,batch.LocalLamps);
                view.Meshes.Add(mesh);view.Triangles+=batch.Count;
            }

            // Shared by transient authoring and persistent room architecture; preserves room surface lamp MPBs.
            void BindF1ArchitectureShader(MeshRenderer renderer,Vector4 box,int mood,IReadOnlyList<Vector4> localLamps)
            {
                _mountedSurface.ApplyShaderState(renderer,Vector4.zero,box,null,0,mood);
                if(mood>=0)
                {
                    var lamps=new Vector4[4];
                    for(int i=0;i<localLamps.Count&&i<lamps.Length;i++)
                    {
                        var v=localLamps[i];var world=_world.TransformPoint(new Vector3(v.x,v.y,v.z));
                        lamps[i]=new Vector4(world.x,world.y,world.z,v.w);
                    }
                    void Bind(MeshRenderer r,bool architecture)
                    {
                        if(r==null)return;var props=new MaterialPropertyBlock();r.GetPropertyBlock(props);
                        props.SetFloat("_F1DetailLampCount",Mathf.Min(4,localLamps.Count));props.SetVectorArray("_F1DetailLamps",lamps);
                        if(architecture&&_pilotRock!=null){props.SetTexture("_GrottoRock",_pilotRock);props.SetFloat("_GrottoActive",1f);}
                        r.SetPropertyBlock(props);
                    }
                    Bind(renderer,true);
                    var roomRoot=_mountedSurface.transform.Find($"Room_{mood:00}");
                    if(roomRoot!=null)
                        foreach(var r in roomRoot.GetComponentsInChildren<MeshRenderer>(true))
                            if(r.name=="Rock and masonry"||r.name=="Water")Bind(r,false);
                }
                else if(localLamps.Count>0)
                {
                    // Local emissive light, no extra realtime light sources.
                    var lamps=new Vector4[4];
                    for(int i=0;i<localLamps.Count&&i<lamps.Length;i++)
                    {
                        var v=localLamps[i];var w=_world.TransformPoint(new Vector3(v.x,v.y,v.z));
                        lamps[i]=new Vector4(w.x,w.y,w.z,v.w);
                    }
                    var props=new MaterialPropertyBlock();renderer.GetPropertyBlock(props);
                    props.SetFloat("_F1DetailLampCount",Mathf.Min(4,localLamps.Count));
                    props.SetVectorArray("_F1DetailLamps",lamps);
                    renderer.SetPropertyBlock(props);
                }
            }

            // All stonework is closed 3D geometry with continuous inner faces, and is
            // prebatched into one mesh per room/connector to keep Quest draw count bounded.
            sealed class F1StoneBatch
            {
                internal readonly Chunk Data=new Chunk();
                internal int Count=>Data.V.Count/3;
                static Color Tone(Color ink,float factor){var c=ink*factor;c.a=.1305f;return c;}
                void T(Vector3 a,Vector3 b,Vector3 c,Color ink,Vector3 hint)
                {
                    var n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<.00000001f)return;n.Normalize();
                    if(Vector3.Dot(n,hint)<0){(b,c)=(c,b);n=-n;}
                    Data.V.Add(a);Data.V.Add(b);Data.V.Add(c);Data.N.Add(n);Data.N.Add(n);Data.N.Add(n);
                    Data.C.Add(ink);Data.C.Add(ink);Data.C.Add(ink);
                }
                void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color ink,Vector3 normal)
                {T(a,b,c,ink,normal);T(a,c,d,ink,normal);}
                void Box(Vector3 p,Vector3 u,Vector3 f,float width,float height,float depth,Color ink)
                {
                    // Beveled face with a narrow chamfer catches natural light instead of
                    // looking like a flat cube. No material or texture asset is duplicated.
                    float x=width*.5f,y=height*.5f,z=depth*.5f,b=Mathf.Min(.022f,Mathf.Min(width,height)*.12f);
                    float bevel=Mathf.Min(.011f,Mathf.Min(width,height,depth)*.16f);
                    Vector2[] outline={new(-x+b,-y),new(x-b,-y),new(x,-y+b),new(x,y-b),new(x-b,y),new(-x+b,y),new(-x,y-b),new(-x,-y+b)};
                    Vector3 Pt(int i,float d)=>p+u*outline[i].x+Vector3.up*outline[i].y+f*d;
                    Vector3 Face(int i)=>p+u*(outline[i].x*(1f-bevel/x))+Vector3.up*(outline[i].y*(1f-bevel/y))-f*z;
                    for(int i=0;i<8;i++)
                    {
                        int j=(i+1)%8;Vector3 normal=(u*(outline[i].x+outline[j].x)+Vector3.up*(outline[i].y+outline[j].y)).normalized;
                        Q(Pt(i,-z+bevel),Pt(i,z),Pt(j,z),Pt(j,-z+bevel),Tone(ink,i%2==0?.97f:.86f),normal);
                        Q(Face(i),Pt(i,-z+bevel),Pt(j,-z+bevel),Face(j),Tone(ink,.90f),(-f+normal).normalized);
                        T(p-f*z,Face(i),Face(j),Tone(ink,1f),-f);
                        T(p+f*z,Pt(j,z),Pt(i,z),Tone(ink,.86f),f);
                    }
                }

                // Real irregular ashlar: every block has a broken silhouette, a
                // recessed mortar border, and individual, genuinely three-dimensional chips.
                void ChippedStone(Vector3 p,Vector3 u,Vector3 f,float width,float height,float depth,Color ink,int seed)
                {
                    if(width<.11f||height<.10f){Box(p,u,f,width,height,depth,ink);return;}
                    float x=width*.5f,y=height*.5f,z=depth*.5f;
                    float N(int k)=>.5f+.5f*Mathf.Sin(seed*1.713f+k*11.737f);
                    float bx=Mathf.Min(width*.14f,.09f),by=Mathf.Min(height*.23f,.065f);
                    float bevel=Mathf.Min(.027f,Mathf.Min(width,height)*.11f);
                    Vector2[] edge={
                        new(-x+bx*(.55f+N(0)),-y+by*.18f*N(1)),
                        new(x-bx*(.50f+N(2)),-y+by*.15f*N(3)),
                        new(x-by*.15f*N(4),-y+by*(.52f+N(5))),
                        new(x-by*.16f*N(6),y-by*(.50f+N(7))),
                        new(x-bx*(.48f+N(8)),y-by*.14f*N(9)),
                        new(-x+bx*(.50f+N(10)),y-by*.16f*N(11)),
                        new(-x+bx*.16f*N(12),y-by*(.42f+N(13))),
                        new(-x+bx*.12f*N(14),-y+by*(.52f+N(15)))
                    };
                    Vector3 Outline(int i,float d)=>p+u*edge[i].x+Vector3.up*edge[i].y+f*d;
                    Vector3 Face(int k)=>p+u*(edge[k].x*(1-bevel/x))+Vector3.up*(edge[k].y*(1-bevel/y))+
                        f*(-z+.004f+.008f*N(k+31));
                    var core=p+u*(x*.11f*(N(22)-.5f))+Vector3.up*(y*.10f*(N(28)-.5f))-f*(z-.004f);
                    for(int i=0;i<8;i++)
                    {
                        int j=(i+1)%8;
                        var side=(u*(edge[i].x+edge[j].x)+Vector3.up*(edge[i].y+edge[j].y)).normalized;
                        Q(Outline(i,-z+bevel),Outline(i,z),Outline(j,z),Outline(j,-z+bevel),Tone(ink,.74f+.22f*N(i+2)),side);
                        Q(Face(i),Outline(i,-z+bevel),Outline(j,-z+bevel),Face(j),Tone(ink,.72f+.19f*N(i+9)),(-f+side*.56f).normalized);
                        T(core,Face(i),Face(j),Tone(ink,.91f+.10f*N(i+18)),-f);
                        T(p+f*z,Outline(j,z),Outline(i,z),Tone(ink,.76f),f);
                    }
                }

                // Velvety 3-D colonies grow from the actual block surface. The edge
                // breaks into irregular lobes, rather than a green rectangular decal.
                // Maximum projection from the wall is under 12 mm.

                void MossVeil(Vector3 face,Vector3 u,Vector3 f,float width,float height,int seed)
                {
                    if(width<.18f||height<.10f)return;
                    const int sides=8;
                    const float mossRole=.1345f;
                    float N(int k)=>.5f+.5f*Mathf.Sin(seed*2.113f+k*7.317f);
                    void Tinted(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc)
                    {
                        var n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<.00000001f)return;n.Normalize();
                        if(Vector3.Dot(n,-f)<0){(b,c)=(c,b);(cb,cc)=(cc,cb);n=-n;}
                        Data.V.Add(a);Data.V.Add(b);Data.V.Add(c);Data.N.Add(n);Data.N.Add(n);Data.N.Add(n);
                        Data.C.Add(ca);Data.C.Add(cb);Data.C.Add(cc);
                    }
                    // Little connected, differently sized tufts gathered beside the mortar,
                    // not one conspicuous oval in the middle of every individual block.
                    for(int cluster=0;cluster<3;cluster++)
                    {
                        float a0=cluster*2.399f+seed*.61f;
                        var pos=face+u*(Mathf.Cos(a0)*width*N(cluster+40)*.31f)+
                            Vector3.up*(Mathf.Sin(a0)*height*N(cluster+85)*.26f);
                        float rw=width*(.13f+.10f*N(cluster+29)),rh=height*(.14f+.10f*N(cluster+71));
                        Vector3 Ring(int k,float r)
                        {
                            float a=(k+.14f*Mathf.Sin(k*3.1f+seed))*Mathf.PI*2/sides;
                            float wobble=1+.22f*Mathf.Sin(a*4+seed*.63f+cluster)+.13f*Mathf.Cos(a*7-seed);
                            return pos+u*(Mathf.Cos(a)*rw*r*wobble)+Vector3.up*(Mathf.Sin(a)*rh*r*wobble)
                                -f*(.002f+.009f*(1-r)*N(k+33+cluster));
                        }
                        Color pigment(int k,float r)
                        {
                            float v=.56f+.44f*N(k+7+cluster);
                            // Blue stores the radial edge weight, used only by the moss
                            // fragment branch for a textured, finely broken silhouette.
                            return new Color(.095f*v,.21f*v,r,mossRole);
                        }
                        for(int k=0;k<sides;k++)
                        {
                            var a=Ring(k,1);var b=Ring(k+1,1);var c=Ring(k+1,.52f);var d=Ring(k,.52f);
                            Tinted(a,b,c,pigment(k,1),pigment(k+1,1),pigment(k+1,.52f));
                            Tinted(a,c,d,pigment(k,1),pigment(k+1,.52f),pigment(k,.52f));
                            Tinted(d,c,pos-f*.009f,pigment(k,.52f),pigment(k+1,.52f),pigment(k,0));
                        }
                    }
                }

                // A fixture, not a floating point: the iron mounting bracket,
                // bronze cage, glass and cap form an actual solid 3-D lantern.
                internal readonly List<Vector4> LocalLamps=new List<Vector4>(4);
                void RoleBox(Vector3 p,Vector3 u,Vector3 f,float w,float h,float depth,Color color)
                {
                    Vector3 P(int a,int b,int c)=>p+u*(a*w*.5f)+Vector3.up*(b*h*.5f)+f*(c*depth*.5f);
                    Q(P(-1,-1,-1),P(1,-1,-1),P(1,1,-1),P(-1,1,-1),color,-f);
                    Q(P(-1,-1,1),P(-1,1,1),P(1,1,1),P(1,-1,1),color,f);
                    Q(P(-1,-1,-1),P(-1,1,-1),P(-1,1,1),P(-1,-1,1),color,-u);
                    Q(P(1,-1,-1),P(1,-1,1),P(1,1,1),P(1,1,-1),color,u);
                    Q(P(-1,1,-1),P(1,1,-1),P(1,1,1),P(-1,1,1),color,Vector3.up);
                    Q(P(-1,-1,-1),P(-1,-1,1),P(1,-1,1),P(1,-1,-1),color,Vector3.down);
                }
                void AtlasLantern(Vector3 p,Vector3 u,Vector3 f,float size)
                {
                    if(LocalLamps.Count>=4)return;
                    const float metal=.1365f,glass=.1385f;
                    Color bronze=new Color(.13f,.073f,.025f,metal),dark=new Color(.047f,.035f,.020f,metal);
                    Color glow=new Color(.92f,.42f,.07f,glass);
                    Vector3 P(float x,float y,float z)=>p+u*(x*size)+Vector3.up*(y*size)+f*(z*size);
                    RoleBox(P(0,.17f,.035f),u,f,.15f*size,.29f*size,.055f*size,bronze);
                    RoleBox(P(0,.23f,-.09f),u,f,.041f*size,.049f*size,.25f*size,dark);
                    Vector3 center=P(0,.015f,-.165f);
                    RoleBox(center,u,f,.20f*size,.27f*size,.19f*size,glow);
                    RoleBox(P(0,-.142f,-.165f),u,f,.26f*size,.057f*size,.245f*size,bronze);
                    RoleBox(P(0,.157f,-.165f),u,f,.27f*size,.057f*size,.25f*size,bronze);
                    for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)
                        RoleBox(P(a*.119f,.012f,-.165f+b*.111f),u,f,.027f*size,.30f*size,.027f*size,dark);
                    var peak=P(0,.265f,-.165f);
                    for(int a=-1;a<=1;a+=2)
                    {
                        T(P(a*.145f,.185f,-.29f),P(a*.145f,.185f,-.04f),peak,bronze,u*a+Vector3.up);
                        T(P(-.145f,.185f,-.165f+a*.124f),P(.145f,.185f,-.165f+a*.124f),peak,bronze,f*a+Vector3.up);
                    }
                    LocalLamps.Add(new Vector4(center.x,center.y,center.z,.88f*size));
                }

                // One narrow water seep at a true, tall room-wall edge. It is
                // attached to the masonry and ends at the original wall base.
                // No pool collider, water trigger or extra gameplay surface.

                // A fallen fluted drum is embedded into an existing solid rock
                // footprint; its radius and length are bounded by that collider.
                internal void FallenDrum(Vector3 centre,Vector3 axis,float length,float radius,Color ink,int seed)
                {
                    axis.Normalize();var u=Vector3.Cross(axis,Vector3.up).normalized;
                    var v=Vector3.Cross(axis,u).normalized;
                    const int sides=20, rings=5;
                    Vector3 P(int j,int k)
                    {
                        float a=k*Mathf.PI*2/sides;
                        float t=j/(float)rings;
                        float flutes=.90f+.10f*Mathf.Cos(a*10);
                        float rim=j==0||j==rings?1.07f:j==1||j==rings-1?1.00f:.93f;
                        float chipped=(j==0||j==rings)?.035f*Mathf.Sin(a*5+seed):0f;
                        return centre+axis*((t-.5f)*length+chipped)+(u*Mathf.Cos(a)+v*Mathf.Sin(a))*radius*rim*flutes;
                    }
                    for(int j=0;j<rings;j++)for(int k=0;k<sides;k++)
                    {
                        var a=P(j,k);var b=P(j,k+1);var c=P(j+1,k+1);var d=P(j+1,k);
                        float angle=(k+.5f)*Mathf.PI*2/sides;var n=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                        var tone=Tone(ink,.64f+.29f*(.5f+.5f*Mathf.Sin(k*3.1f+seed)));
                        Q(a,b,c,d,tone,n);
                    }
                    for(int j=0;j<=1;j++)for(int k=0;k<sides;k++)
                    {
                        var at=centre+axis*(j==0?-length*.5f:length*.5f);
                        T(at,P(j*rings,k),P(j*rings,k+1),Tone(ink,.69f+.18f*Mathf.Sin(k*1.7f+seed)),axis*(j==0?-1:1));
                    }
                }

                internal void WallSeep(Vector3 centre,Vector3 u,Vector3 f,float width,float height,int seed)
                {
                    if(width<.42f||height<1.6f)return;
                    float w=Mathf.Min(.50f,width*.63f),top=height-.43f;
                    ChippedStone(centre+Vector3.up*(top+.07f)+f*.10f,u,f,w+.15f,.12f,.18f,
                        new Color(.40f,.48f,.44f),seed+107);
                    const int rows=20,cols=8;
                    Vector3 S(int a,int b)
                    {
                        float t=a/(float)rows,x=b/(float)cols-.5f;
                        float sway=.029f*Mathf.Sin(t*8.6f+seed)+.015f*Mathf.Sin(t*13.4f);
                        float spread=.70f+.30f*t+.055f*Mathf.Sin(t*17);
                        return centre+u*(x*w*spread+sway)+Vector3.up*Mathf.Lerp(top,.036f,t)-
                            f*(.012f+.017f*Mathf.Sin(t*Mathf.PI)+.004f*Mathf.Sin(x*13+t*7));
                    }
                    Color Flow(int a,int b)=>new Color(b/(float)cols,.45f,a/(float)rows,.781f);
                    void FlowT(Vector3 a,Vector3 b,Vector3 c,Color ca,Color cb,Color cc)
                    {
                        var n=Vector3.Cross(b-a,c-a);if(n.sqrMagnitude<.00000001f)return;n.Normalize();
                        if(Vector3.Dot(n,-f)<0){(b,c)=(c,b);(cb,cc)=(cc,cb);n=-n;}
                        Data.V.Add(a);Data.V.Add(b);Data.V.Add(c);Data.N.Add(n);Data.N.Add(n);Data.N.Add(n);
                        Data.C.Add(ca);Data.C.Add(cb);Data.C.Add(cc);
                    }
                    // Continuous, irregularly draped water film.
                    // Texture-cutout edges and tiny moving highlights expose the actual stone.
                    for(int row=0;row<rows;row++)for(int col=0;col<cols;col++)
                    {
                        var a=S(row,col);var b=S(row,col+1);var c=S(row+1,col+1);var d=S(row+1,col);
                        FlowT(a,b,c,Flow(row,col),Flow(row,col+1),Flow(row+1,col+1));
                        FlowT(a,c,d,Flow(row,col),Flow(row+1,col+1),Flow(row+1,col));
                    }
                    // Small shallow wet film directly at the foot of the wall,
                    // visually continuous with the existing floor, no additional physics.
                    var wet=centre-f*.22f+Vector3.up*.015f;
                    for(int j=0;j<20;j++)
                    {
                        Vector3 E(int k)
                        {
                            float a=k*Mathf.PI*2/20;
                            float q=.83f+.17f*Mathf.Sin(a*4+seed);
                            return wet+u*(Mathf.Cos(a)*w*.67f*q)+f*(Mathf.Sin(a)*.19f*q);
                        }
                        T(wet,E(j+1),E(j),new Color(.035f,.09f,.10f,.733f),Vector3.up);
                    }
                }
                internal void RetainingWall(Vector3 centre,Vector3 u,Vector3 f,float width,float height,Color ink,int seed,int room,float junction=0f)
                {
                    Vector3 P(float x,float y,float d)=>centre+u*x+Vector3.up*y+f*d;
                    float depth=Mathf.Lerp(.96f,.20f,junction),front=.013f;
                    bool parapet=room==0||room==7||junction>.75f;
                    bool broken=(height>1.48f||room==2||room==3||room==5)&&junction<.75f;
                    float body=height-(parapet?.12f:.08f);
                    float baseHeight=parapet?Mathf.Min(.32f,body*.39f):Mathf.Min(.28f,body*.26f);
                    if(body<.23f){Box(P(0,body*.5f,front+depth*.5f),u,f,width,Mathf.Max(.08f,body),depth,Tone(ink,.76f));return;}
                    // Backing continuous behind masonry. The underlying collision is still the exact old mesh.
                    float backing=Mathf.Max(.10f,body-(broken?.20f:parapet?.095f:.055f));
                    Box(P(0,backing*.5f-.025f,front+.048f+(depth-.048f)*.5f),u,f,width,backing,depth-.048f,Tone(ink,.32f));
                    ChippedStone(P(0,baseHeight*.5f-.019f,front+depth*.5f),u,f,width-.012f,baseHeight-.008f,depth,Tone(ink,.72f),seed+11);
                    float course=parapet?.62f:room==4?.53f:room==5?.50f:room==2?.43f:.44f;
                    int rows=Mathf.Max(1,Mathf.RoundToInt((body-baseHeight)/course));
                    for(int row=0;row<rows;row++)
                    {
                        float h=(body-baseHeight)/rows,low=baseHeight+row*h;
                        float module=parapet?.54f:room==4?1.14f:room==5?1.30f:room==2?.86f:room==3?.94f:.92f;
                        int stones=Mathf.Max(1,Mathf.RoundToInt(width/module));
                        float sum=0;var widths=new float[stones];
                        for(int i=0;i<stones;i++){widths[i]=.74f+.46f*(.5f+.5f*Mathf.Sin(seed*2.7f+row*2.3f+i*4.1f));sum+=widths[i];}
                        float xo=-width*.5f;
                        for(int i=0;i<stones;i++)
                        {
                            float w=width*widths[i]/sum;
                            float variation=.5f+.5f*Mathf.Sin(seed*2.713f+row*5.31f+i*8.01f);
                            float blockHeight=broken&&row==rows-1?h*(.56f+.43f*variation):h;
                            if(parapet&&row==rows-1)blockHeight=h*(.84f+.15f*variation);
                            float gap=parapet&&row==rows-1?.026f:.014f;
                            float cx=xo+w*.5f;float cy=low+blockHeight*.5f-.022f;
                            var c=Tone(ink,.73f+.22f*variation);
                            float d=depth*(.98f+.014f*Mathf.Sin(i+row+seed));
                            ChippedStone(P(cx,cy,front+d*.5f),u,f,Mathf.Max(.035f,w-gap),Mathf.Max(.04f,blockHeight-.014f),d,c,seed*71+row*13+i);
                            // Moist rooms grow broader colonies. On the camp side, keep
                            // the lowest stones clear of heavy growth beside the fire.
                            float probability=room==2||room==4||room==5?.84f:room==1||room==3?.69f:room==6?(cy>1.3f?.59f:.17f):.57f;
                            if(variation<probability && w>.23f && blockHeight>.17f)
                            {
                                var patch=P(cx+w*.12f*Mathf.Sin(seed*i+row),cy+blockHeight*.26f*Mathf.Cos(seed+row),front+.002f);
                                MossVeil(patch,u,f,w*(.45f+.25f*variation),blockHeight*(.42f+.18f*variation),seed*97+row*19+i);
                            }
                            xo+=w;
                        }
                    }
                    // The variable top course sits below height at passage mouths;
                    // a separate thin cap here hung above it. Leave the authentic
                    // broken masonry uncovered and keep the original rim collider.
                    if(junction<=.01f&&!broken&&!parapet)
                        ChippedStone(P(0,body+.045f,front+.54f),u,f,width+.014f,.14f,1.04f,Tone(ink,.87f),seed+859);
                }
                internal void Bay(Vector3 o,Vector3 u,Vector3 f,float width,float height,Color ink,int seed,bool niche,bool ruined,int room,bool focal)
                {
                    // The foremost face (depth=0) coincides with the existing collision boundary.
                    Vector3 P(float x,float y,float d)=>o+u*x+Vector3.up*y+f*d;
                    float h=width*.5f, pier=Mathf.Clamp(width*.17f,.46f,.65f),rad=h-pier*.82f;
                    float spring=height*.53f,rise=Mathf.Min(height*.43f,rad*.98f),thick=room==4?.48f:.40f,deep=room==4?.58f:.47f;
                    // Raised footing is founded below the old rim; the gallery has real stone thickness.
                    Box(P(0,.14f,.22f),u,f,width,.40f,.44f,Tone(ink,.79f));
                    Box(P(0,.43f,.245f),u,f,width-.04f,.16f,.49f,Tone(ink,1.05f));
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float x=sign*(h-pier*.5f);bool broken=ruined&&sign==(seed%2==0?-1:1);
                        Box(P(x,.37f,.29f),u,f,pier+.10f,.32f,.58f,Tone(ink,.86f));
                        Box(P(x,.59f,.27f),u,f,pier+.13f,.13f,.54f,Tone(ink,1.13f));
                        float top=broken?spring*.60f:spring;
                        int rows=broken?3:5;
                        for(int row=0;row<rows;row++)
                        {
                            float a=Mathf.Lerp(.66f,top,row/(float)rows),b=Mathf.Lerp(.66f,top,(row+1f)/rows);
                            float tone=.84f+.17f*Mathf.Sin(seed*2.7f+row*2.1f+sign);
                                                        ChippedStone(P(x,(a+b)*.5f,.24f),u,f,pier-.025f,b-a-.015f,.48f,Tone(ink,tone),seed*89+row*13+sign);
                            if(room!=6&&row%2==0)MossVeil(P(x,(a+b)*.5f,0f),u,f,pier*.65f,(b-a)*.53f,seed*13+row*31+sign);
                        }
                        Box(P(x,top+.07f,.29f),u,f,pier+.12f,.14f,.58f,Tone(ink,1.04f));
                        if(!broken)Box(P(x,top+.19f,.32f),u,f,pier+.20f,.13f,.64f,Tone(ink,.89f));
                        if(!broken&&focal&&(room==0||room==1||room==4||room==6||room==7))
                            AtlasLantern(P(x,Mathf.Min(1.64f,spring*.82f),0f),u,f,room==0||room==7?1.22f:1.04f);
                    }
                    // The crypt wall behind the open bay is recessed outward; no object
                    // protrudes into the player's traversal or newly blocks a corridor.
                    if(niche)
                    {
                        for(int row=0;row<5;row++)
                        {
                            float low=.52f+row*.36f;int stones=row%2==0?3:4;
                            for(int col=0;col<stones;col++)
                            {
                                float bw=(width-pier*1.2f)/stones;
                                Box(P(-width*.5f+pier*.60f+bw*(col+.5f),low+.17f,.49f),u,f,bw-.016f,.34f,.18f,Tone(ink,.59f+.11f*Mathf.Sin(col*4+row*2+seed)));
                            }
                        }
                        // Raised funerary tablet, recessed inside the niche, not in the route.
                        Box(P(0,1.25f,.37f),u,f,.62f,.96f,.10f,Tone(ink,.73f));
                        Box(P(0,1.71f,.31f),u,f,.73f,.08f,.13f,Tone(ink,1.06f));
                        for(int n=0;n<3;n++)Box(P(0,1.42f-n*.15f,.31f),u,f,.35f-(n%2)*.08f,.026f,.034f,Tone(ink,.43f));
                    }
                    const int segments=13;
                    for(int n=0;n<segments;n++)
                    {
                        // Broken half arc remains supported by its full pier. No floating debris.
                        if(ruined && (seed%2==0?n>4:n<8))continue;
                        float a=n*Mathf.PI/segments,b=(n+1)*Mathf.PI/segments;
                        Vector3 At(float t,bool outer,float d)=>P(Mathf.Cos(t)*(rad+(outer?thick:0)),spring+Mathf.Sin(t)*(rise+(outer?thick:0)),d);
                        var ai=At(a,false,.045f);var bi=At(b,false,.045f);var ao=At(a,true,.045f);var bo=At(b,true,.045f);
                        var aj=At(a,false,deep);var bj=At(b,false,deep);var ap=At(a,true,deep);var bp=At(b,true,deep);
                        Color shade=Tone(ink,n==segments/2?1.13f:.84f+.19f*Mathf.Sin(n*3.1f+seed));
                        // Recessed mortar and individually bevelled wedge stones in front.
                        Q(ai,bi,bo,ao,Tone(shade,.44f),-f);
                        float aa=a+.008f,bb=b-.008f;
                        Vector3 W(float t,float v,float d)=>Vector3.Lerp(At(t,false,d),At(t,true,d),v);
                        var wa=W(aa,.055f,.014f);var wb=W(bb,.055f,.014f);
                        var wc=W(bb,.95f-.025f*Mathf.Sin(seed+n),.014f);var wd=W(aa,.95f-.025f*Mathf.Cos(seed+n),.014f);
                        Q(wa,wb,wc,wd,shade,-f);
                        Q(W(aa,.045f,.004f),W(bb,.045f,.004f),W(bb,.19f,.004f),W(aa,.19f,.004f),Tone(shade,.74f),-f);
                        Q(wa,ai,bi,wb,Tone(shade,.65f),-f);
                        Q(wd,wc,bo,ao,Tone(shade,.78f),-f);
                        Q(wa,wd,ao,ai,Tone(shade,.60f),-f);
                        Q(wb,bi,bo,wc,Tone(shade,.64f),-f);
                        Q(aj,ap,bp,bj,Tone(shade,.87f),f);
                        Q(ai,aj,bj,bi,Tone(shade,.79f),-Vector3.up);Q(ao,bo,bp,ap,Tone(shade,.98f),Vector3.up);
                        Q(ai,ao,ap,aj,Tone(shade,.83f),-u);Q(bi,bj,bp,bo,Tone(shade,.83f),u);
                        // Narrow closed mortar line across the face; the structural
                        // voussoir underneath is continuous, never a hole to the sky.
                        if(n>0 && !ruined)
                            Q(At(a-.0025f,false,.043f),At(a+.0025f,false,.043f),At(a+.0025f,true,.043f),At(a-.0025f,true,.043f),Tone(ink,.52f),-f);
                    }
                    if(!ruined && room==0 && focal)
                    {
                        float crown=spring+rise+thick;
                        ChippedStone(P(0,crown+.04f,.25f),u,f,1.25f,.19f,.50f,Tone(ink,.91f),seed+112);
                        var a=P(-.57f,crown+.12f,.03f);var b=P(.57f,crown+.12f,.03f);
                        T(a,b,P(0,crown+.51f,.03f),Tone(ink,.80f),-f);
                        T(P(-.57f,crown+.12f,.47f),P(0,crown+.51f,.47f),P(.57f,crown+.12f,.47f),Tone(ink,.69f),f);
                        Q(a,P(-.57f,crown+.12f,.47f),P(0,crown+.51f,.47f),P(0,crown+.51f,.03f),Tone(ink,.86f),Vector3.up);
                        Q(P(0,crown+.51f,.03f),P(0,crown+.51f,.47f),P(.57f,crown+.12f,.47f),b,Tone(ink,.76f),Vector3.up);
                    }
                }
                internal void CornerVault(Vector3 a,Vector3 b,Vector3 opening,Color ink,int seed)
                {
                    const float spring=3.12f;
                    void Leg(Vector3 p,Vector3 u,Vector3 f)
                    {
                        Box(p+Vector3.up*.29f,u,f,.84f,.62f,.60f,Tone(ink,.84f));
                        Box(p+Vector3.up*.66f,u,f,.80f,.17f,.60f,Tone(ink,1.03f));
                        for(int i=0;i<6;i++)Box(p+Vector3.up*(.86f+i*.39f),u,f,.62f,.40f,.54f,Tone(ink,.84f+.18f*Mathf.Sin(i*2.7f+seed)));
                        Box(p+Vector3.up*3.13f,u,f,.89f,.18f,.61f,Tone(ink,1.04f));
                    }
                    Leg(a,Vector3.forward,Vector3.left);Leg(b,Vector3.right,Vector3.forward);
                    Vector3 u=(b-a).normalized;Vector3 origin=(a+b)*.5f;
                    Vector3 f=Vector3.Cross(Vector3.up,u).normalized;
                    if(Vector3.Dot(f,opening-origin)>0)f=-f; // toward the intact corner, away from the luminous opening
                    float radius=Vector3.Distance(a,b)*.5f;
                    const float rise=1.30f, thick=.43f, rib=.36f;
                    Vector3 At(float t,bool outer,float d)=>origin+u*(Mathf.Cos(t)*(radius+(outer?thick*.48f:0)))+Vector3.up*(spring+Mathf.Sin(t)*(rise+(outer?thick:0)))+f*d;
                    for(int i=0;i<14;i++)
                    {
                        float t=i*Mathf.PI/14f,s=(i+1f)*Mathf.PI/14f;
                        var ai=At(t,false,-rib*.5f);var bi=At(s,false,-rib*.5f);var ao=At(t,true,-rib*.5f);var bo=At(s,true,-rib*.5f);
                        var aj=At(t,false,rib*.5f);var bj=At(s,false,rib*.5f);var ap=At(t,true,rib*.5f);var bp=At(s,true,rib*.5f);
                        Color c=Tone(ink,.80f+.21f*Mathf.Sin(seed+i*2.7f));
                        Q(ai,bi,bo,ao,c,-f);Q(aj,ap,bp,bj,Tone(c,.85f),f);
                        Q(ai,aj,bj,bi,Tone(c,.80f),-Vector3.up);Q(ao,bo,bp,ap,c,Vector3.up);
                        // A narrow remaining roof rib/flange behind the arch over the
                        // nonwalkable corner, with an irregular exposed broken edge.
                        if(i<5||i>8)
                        {
                            float d=rib*.5f+.45f+.12f*Mathf.Sin(i*2.5f+seed);
                            Q(aj,bj,At(s,false,d),At(t,false,d),Tone(c,.81f),-Vector3.up);
                            Q(ap,At(t,true,d),At(s,true,d),bp,Tone(c,.94f),Vector3.up);
                            Q(At(t,false,d),At(s,false,d),At(s,true,d),At(t,true,d),Tone(c,.76f),f);
                        }
                    }
                }
                // Small clusters of true raised moss on the upper surface;
                // separate modular foliage is placed on top of the saved prefab.
                void PassageMoss(Vector3 p,Vector3 u,Vector3 v,Vector3 n,float r1,float r2,int seed)
                {
                    const int sides=11;
                    Color ink=new Color(.14f+.025f*Mathf.Sin(seed),.27f+.035f*Mathf.Cos(seed),.09f,.42f);
                    Vector3 P(int k,float r)
                    {
                        float a=k*Mathf.PI*2f/sides;
                        float wobble=1f+.23f*Mathf.Sin(a*4f+seed)+.12f*Mathf.Cos(a*7f-seed);
                        return p+u*(Mathf.Cos(a)*r1*r*wobble)+v*(Mathf.Sin(a)*r2*r*wobble)+n*(.003f+.009f*(1f-r));
                    }
                    for(int k=0;k<sides;k++)
                    {
                        Q(P(k,1),P(k+1,1),P(k+1,.49f),P(k,.49f),ink,n);
                        T(P(k,.49f),P(k+1,.49f),p+n*.013f,ink,n);
                    }
                }

                // All dimensions are local metres. The clear floor width is
                // 2.8m, the visible guard 0.72m high and 0.42m deep; the existing
                // separate floor, 14 guard colliders and room mouths are untouched.
                internal void PassageBridgeBody(int passage,float length)
                {
                    const float inner=1.4f,depth=.42f,height=.72f;
                    float half=length*.5f;
                    Color stone=new Color(.285f,.326f,.278f);
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        var outward=Vector3.right*sign;float x=sign*(inner+depth*.5f);
                        Vector3 P(float xx,float y,float z)=>new Vector3(xx,y,z);
                        // Dark deep mortar, genuinely inset from the stones, not
                        // a smooth overlay concealing chipped faces.
                        RoleBox(P(x,height*.5f-.021f,0),Vector3.forward,outward,length,height-.042f,depth-.072f,Tone(stone,.46f));
                        float[] rows={0f,.19f,.43f,.615f,height};
                        for(int row=0;row<rows.Length-1;row++)
                        {
                            float module=row==3?.90f:row==1?.68f:.78f;
                            int num=Mathf.Max(2,Mathf.CeilToInt(length/module));
                            var widths=new float[num];float sum=0;
                            for(int k=0;k<num;k++){widths[k]=.65f+.62f*(.5f+.5f*Mathf.Sin(passage*4.1f+k*2.7f+row*2.3f+sign));sum+=widths[k];}
                            float at=-half;
                            for(int k=0;k<num;k++)
                            {
                                float w=length*widths[k]/sum;
                                float noise=.5f+.5f*Mathf.Sin(passage*5.7f+k*6.21f+row*4.13f+sign);
                                float ch=rows[row+1]-rows[row], cy=rows[row]+ch*.5f;
                                float gap=row==3?.018f:.027f;
                                var ink=Tone(stone,row==3?.98f+.13f*noise:.84f+.22f*noise);
                                ChippedStone(P(x,cy,at+w*.5f),Vector3.forward,outward,w-gap,ch-.009f,depth,ink,passage*191+k*11+row*31+sign*7);
                                if(row==3&&noise<.72f)
                                    PassageMoss(P(x+sign*.055f,height-.003f,at+w*.5f),Vector3.forward,outward,Vector3.up,w*.27f,.10f,passage*87+k*13);
                                if(row==1&&noise<.55f)
                                    PassageMoss(P(sign*inner,cy,at+w*.46f),Vector3.forward,Vector3.up,-outward,w*.21f,ch*.25f,passage*59+row*31+k);
                                at+=w;
                            }
                        }
                        float lampZ=Mathf.Lerp(-half+.5f,half-.5f,sign<0?.29f:.72f);
                        // Widened-looking cap pedestal, still within the guard envelope.
                        ChippedStone(P(x,.662f,lampZ),Vector3.forward,outward,.52f,.116f,depth,Tone(stone,.88f),passage*23+sign);
                        // Visible side piers carry the arch load beneath the deck.
                        // All new faces are below the original floor y=-.2m.
                        float rise=Mathf.Min(1.48f,half*.48f),spring=-.20f-rise-.39f;
                        float span=half-.31f,thick=.26f;
                        float xSide=sign*1.49f,xBack=sign*1.29f;
                        int blocks=Mathf.Max(7,Mathf.CeilToInt(length/.58f));
                        Vector3 A(float a,float radial,float xx)=>new Vector3(xx,spring+(rise+radial)*Mathf.Sin(a),(span+radial)*Mathf.Cos(a));
                        for(int k=0;k<blocks;k++)
                        {
                            float a=(k+.018f)*Mathf.PI/blocks,b=(k+1f-.018f)*Mathf.PI/blocks;
                            Color ink=Tone(stone,.74f+.22f*(.5f+.5f*Mathf.Sin(k*3.1f+passage+sign)));
                            Q(A(a,0,xSide),A(b,0,xSide),A(b,thick,xSide),A(a,thick,xSide),ink,outward);
                            Q(A(a,0,xBack),A(a,thick,xBack),A(b,thick,xBack),A(b,0,xBack),ink,-outward);
                            Q(A(a,0,xBack),A(b,0,xBack),A(b,0,xSide),A(a,0,xSide),Tone(ink,.77f),Vector3.down);
                            Q(A(a,thick,xBack),A(a,thick,xSide),A(b,thick,xSide),A(b,thick,xBack),ink,Vector3.up);
                        }
                        for(int end=-1;end<=1;end+=2)
                        {
                            float z=end*(half-.30f),baseY=spring-1.6f,topY=-.205f;
                            int courses=Mathf.Max(3,Mathf.RoundToInt((topY-baseY)/.43f));
                            for(int c=0;c<courses;c++)
                            {
                                float h=(topY-baseY)/courses,y=baseY+(c+.5f)*h;
                                ChippedStone(P(sign*1.39f,y,z),Vector3.forward,outward,.55f+.045f*Mathf.Sin(c*2.4f+passage),
                                    h-.013f,.46f,Tone(stone,.73f+.22f*c/(float)courses),passage*41+c*7+end*17+sign);
                            }
                        }

                    }
                }

                internal void PassageArchBody(int variant)
                {
                    const float spring=1.70f;
                    Color stone=variant==1?new Color(.30f,.37f,.30f):new Color(.37f,.406f,.36f);
                    // The original pier hull is 1.410..1.872 x, y0..1.7.
                    // Keep the new visual inner face at 1.40; both intact
                    // jambs continue to occupy the same collider envelope.
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float x=sign*1.66f;
                        RoleBox(new Vector3(x,.84f,0),Vector3.right,Vector3.forward,.46f,1.72f,.46f,Tone(stone,.46f));
                        ChippedStone(new Vector3(x,-.025f,0),Vector3.right,Vector3.forward,.56f,.31f,.66f,Tone(stone,.81f),variant*81+sign);
                        float low=.13f,top=1.55f;
                        for(int row=0;row<4;row++)
                        {
                            float h=(top-low)/4f,y=low+(row+.5f)*h;
                            float d=.53f+.026f*Mathf.Sin(row*2.37f+variant+sign);
                            ChippedStone(new Vector3(x,y,0),Vector3.right,Vector3.forward,.52f,h-.019f,d,
                                Tone(stone,.84f+.19f*Mathf.Sin(row*1.72f+variant+sign)),variant*127+row*13+sign);
                            if(variant==1||((row+variant+sign+1)%3==0))
                                for(int face=-1;face<=1;face+=2)
                                    PassageMoss(new Vector3(x+sign*.07f,y,d*face*.50f),Vector3.right,Vector3.up,Vector3.forward*face,
                                        variant==1?.14f:.08f,h*.27f,variant*67+row*17+face);
                        }
                        ChippedStone(new Vector3(x,1.625f,0),Vector3.right,Vector3.forward,.54f,.15f,.64f,Tone(stone,.92f),variant*31+sign);
                    }
                    // Recessed mortar core prevents bright sky seams without
                    // widening the original aperture or filling the ruined crown.
                    for(int seg=0;seg<40;seg++){
                        float a=seg*Mathf.PI/40f,b=(seg+1f)*Mathf.PI/40f;
                        if(variant==2&&Mathf.Abs((seg+.5f)/40f-.5f)<.19f)continue;
                        Vector3 M(float theta,float radius,float z)=>new Vector3(Mathf.Cos(theta)*radius,spring+Mathf.Sin(theta)*radius,z);
                        Color mortar=Tone(stone,.43f);
                        for(int face=-1;face<=1;face+=2){
                            float z=.205f*face;
                            Q(M(a,1.406f,z),M(b,1.406f,z),M(b,1.905f,z),M(a,1.905f,z),mortar,Vector3.forward*face);
                        }
                        Q(M(a,1.406f,-.205f),M(a,1.406f,.205f),M(b,1.406f,.205f),M(b,1.406f,-.205f),mortar,-new Vector3(Mathf.Cos((a+b)*.5f),Mathf.Sin((a+b)*.5f),0));
                    }
                    // Two concentric arches, offset joints, closed individually
                    // carved wedge blocks. No new roof or collision over the bridge.
                    for(int row=0;row<2;row++)
                    {
                        int n=row==0?15:11;
                        float ri=row==0?1.40f:1.605f,ro=row==0?1.602f:1.92f,depth=row==0?.294f:.251f;
                        for(int k=0;k<n;k++)
                        {
                            if(variant==2&&Mathf.Abs((k+.5f)/n-.50f)<(row==0?.17f:.19f))continue;
                            float a=(k+.012f)*Mathf.PI/n,b=(k+1f-.012f)*Mathf.PI/n;
                            float jitter=.012f*Mathf.Sin(k*3.3f+row*5.1f+variant);
                            float outer=ro+jitter;
                            bool key=variant!=2&&k==n/2;
                            float dz=key?Mathf.Min(.326f,depth+.025f):depth+.009f*Mathf.Sin(k*2f+variant);
                            Vector3 P(float ang,float radius,float z)=>new Vector3(Mathf.Cos(ang)*radius,spring+Mathf.Sin(ang)*radius,z);
                            Color ink=Tone(stone,.84f+.20f*(.5f+.5f*Mathf.Sin(k*2.7f+row*1.9f+variant)));
                            // Actual wedge bevel, irregular visible outer silhouette,
                            // and dark recessed masonry joint behind each face.
                            for(int face=-1;face<=1;face+=2)
                            {
                                float z=face*dz;
                                var f0=P(a+.006f,ri+.015f,z);
                                var f1=P(b-.006f,ri+.015f,z);
                                var f2=P(b-.006f,outer-.016f,z);
                                var f3=P(a+.006f,outer-.016f,z);
                                Vector3 normal=Vector3.forward*face;
                                Q(f0,f1,f2,f3,ink,normal);
                                float back=face*(dz-.014f);
                                Q(P(a,ri,back),P(b,ri,back),f1,f0,Tone(ink,.77f),normal);
                                Q(f3,f2,P(b,outer,back),P(a,outer,back),Tone(ink,.88f),normal);
                                Q(P(a,ri,back),f0,f3,P(a,outer,back),Tone(ink,.73f),normal);
                                Q(f1,P(b,ri,back),P(b,outer,back),f2,Tone(ink,.73f),normal);
                                if((variant==1&&k%2==0)||(variant==0&&k%7==0)||(variant==3&&k%5==0))
                                {
                                    float mid=(a+b)*.5f;
                                    var tangent=new Vector3(-Mathf.Sin(mid),Mathf.Cos(mid),0);
                                    var radial=new Vector3(Mathf.Cos(mid),Mathf.Sin(mid),0);
                                    PassageMoss(P(mid,(ri+outer)*.5f,z+.003f*face),tangent,radial,normal,
                                        variant==1?.13f:.07f,(outer-ri)*.29f,variant*119+k*17+row);
                                }
                            }
                            Q(P(a,ri,-dz),P(a,ri,dz),P(b,ri,dz),P(b,ri,-dz),Tone(ink,.74f),
                                -(P((a+b)*.5f,1,0)-Vector3.up*spring).normalized);
                            Q(P(a,outer,-dz),P(b,outer,-dz),P(b,outer,dz),P(a,outer,dz),Tone(ink,.93f),
                                (P((a+b)*.5f,1,0)-Vector3.up*spring).normalized);
                            Q(P(a,ri,-dz),P(a,outer,-dz),P(a,outer,dz),P(a,ri,dz),Tone(ink,.66f),new Vector3(Mathf.Sin(a),-Mathf.Cos(a),0));
                            Q(P(b,ri,-dz),P(b,ri,dz),P(b,outer,dz),P(b,outer,-dz),Tone(ink,.66f),new Vector3(-Mathf.Sin(b),Mathf.Cos(b),0));
                        }
                    }
                }
                internal void OpenBridge(float minX,float maxX,float start,float end,Matrix4x4 local,
                    Color ink,int seed,float height,float depth)
                {
                    float length=end-start,mid=(start+end)*.5f;
                    const float lower=.22f,cap=.105f;
                    var forward=local.MultiplyVector(Vector3.forward).normalized;
                    for(int sign=-1;sign<=1;sign+=2)
                    {
                        float inner=sign<0?minX:maxX;
                        float x=inner+sign*depth*.5f;
                        var outward=local.MultiplyVector(Vector3.right*sign).normalized;
                        Vector3 P(float xx,float y,float z)=>local.MultiplyPoint3x4(new Vector3(xx,y,z));

                        // Continuous recessed mortar substrate, exact cap height.
                        RoleBox(P(x,height*.5f-.012f,mid),forward,outward,length,height-.024f,depth-.024f,Tone(ink,.55f));
                        float[] rowBases={0f,lower,height-cap};
                        float[] rowHeights={lower,height-cap-lower,cap};
                        for(int row=0;row<3;row++)
                        {
                            float module=row==0?.74f:row==1?.66f:1.03f;
                            int num=Mathf.Max(2,Mathf.CeilToInt(length/module));
                            var widths=new float[num];float sum=0;
                            for(int k=0;k<num;k++){widths[k]=.75f+.45f*(.5f+.5f*Mathf.Sin(seed*2.7f+k*3.1f+row*2.4f+sign));sum+=widths[k];}
                            float z=start;
                            for(int k=0;k<num;k++)
                            {
                                float w=length*widths[k]/sum;
                                float variation=.5f+.5f*Mathf.Sin(seed*2.9f+k*4.37f+row*3.17f+sign*1.35f);
                                float h=rowHeights[row],cy=rowBases[row]+h*.5f;
                                float gap=row==2?.007f:.013f;
                                var tone=Tone(ink,row==2?.94f+.12f*variation:.72f+.25f*variation);
                                ChippedStone(P(x,cy,z+w*.5f),forward,outward,w-gap,h-.004f,depth,tone,seed*137+k*17+row*31+sign*23);
                                if(row==1 && variation<.76f && w>.28f)
                                {
                                    var moss=P(inner,cy+.015f,z+w*.5f+.10f*w*Mathf.Sin(k+seed));
                                    MossVeil(moss,forward,outward,w*.63f,h*.63f,seed*179+k*19+sign*41);
                                }
                                z+=w;
                            }
                        }

                        // Tiny ferns rooted on the external cap; clear central path.
                        int clumps=Mathf.Max(1,Mathf.FloorToInt(length/1.6f));
                        for(int k=0;k<clumps;k++)
                        {
                            if((k+seed+(sign>0?1:0))%3!=0)continue;
                            float z=Mathf.Lerp(start+.36f,end-.36f,(k+.5f)/clumps);
                            var baseP=P(x+sign*.085f,height-.006f,z);
                            for(int leaf=0;leaf<5;leaf++)
                            {
                                float a=leaf*2.399f+seed*.8f+k;
                                var d=forward*Mathf.Cos(a)+outward*Mathf.Sin(a);
                                float reach=.08f+.040f*Mathf.Sin(leaf+seed);
                                var stem=baseP+Vector3.up*.053f+d*.012f;
                                var rib=stem+d*reach*.54f+Vector3.up*(.08f+.025f*Mathf.Cos(leaf));
                                var tip=stem+d*reach+Vector3.up*.035f;
                                var side=Vector3.Cross(d,Vector3.up).normalized*.019f;
                                var c=new Color(.18f+.05f*Mathf.Sin(leaf+seed),.34f,.13f,.1305f);
                                Q(stem,rib+side,tip,rib-side,c,Vector3.up);
                            }
                        }

                        // Slender caged amber lanterns on the raised stone cap.
                        float lampZ=Mathf.Lerp(start+.50f,end-.50f,sign<0?.29f:.72f);
                        var lamp=P(x+sign*.04f,height-.003f,lampZ);
                        Color bronze=new Color(.16f,.085f,.035f,.1365f);
                        Color dark=new Color(.061f,.042f,.025f,.1365f);
                        Color glow=new Color(.92f,.51f,.12f,.1385f);
                        RoleBox(lamp+Vector3.up*.025f,forward,outward,.19f,.05f,.19f,bronze);
                        RoleBox(lamp+Vector3.up*.132f,forward,outward,.133f,.169f,.133f,glow);
                        RoleBox(lamp+Vector3.up*.23f,forward,outward,.18f,.047f,.18f,bronze);
                        for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)
                            RoleBox(lamp+Vector3.up*.131f+forward*(a*.077f)+outward*(b*.077f),
                                forward,outward,.021f,.177f,.021f,dark);
                        var tipP=lamp+Vector3.up*.297f;
                        for(int k=-1;k<=1;k+=2)
                        {
                            T(lamp+Vector3.up*.252f+forward*(k*.093f)-outward*.093f,
                              lamp+Vector3.up*.252f+forward*(k*.093f)+outward*.093f,tipP,bronze,forward*k+Vector3.up);
                            T(lamp+Vector3.up*.252f+outward*(k*.093f)-forward*.093f,
                              lamp+Vector3.up*.252f+outward*(k*.093f)+forward*.093f,tipP,bronze,outward*k+Vector3.up);
                        }
                        var centre=lamp+Vector3.up*.132f;
                        LocalLamps.Add(new Vector4(centre.x,centre.y,centre.z,.72f));
                    }
                }
            }
        }
    }
}
