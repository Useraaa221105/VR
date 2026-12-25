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
            // Decorative stone only. Source walls, floor support, door masks, collision,
            // lights and scene layout are deliberately kept in the original modules.
            internal void RepairFortressContinuity(RedesignView view)
            {
                if (_level != 3 || _atlas == null || Rooms.Length < 4) return;
                ResolveFortressRooms();
                int passages = 0, replaced = 0;
                foreach (Transform source in _world)
                {
                    if (!source.name.StartsWith("Corridor_", StringComparison.Ordinal) &&
                        !source.name.StartsWith("FortressPassage_", StringComparison.Ordinal)) continue;
                    var arch = new List<MeshRenderer>(13);
                    foreach (var renderer in source.GetComponentsInChildren<MeshRenderer>(false))
                    {
                        if (renderer.enabled && renderer.GetComponent<Collider>() == null &&
                            (renderer.name == "ArchSupport" || renderer.name == "ArchStone"))
                            arch.Add(renderer);
                    }
                    // Do not suppress a custom or interactive variant.
                    if (arch.Count != 13) continue;
                    var frame = _world.worldToLocalMatrix * source.localToWorldMatrix;
                    var floor = source.Find("Floor");
                    float half = floor == null ? 0f : Mathf.Abs(floor.localScale.z) * .5f;
                    string label = "Fortress masonry passage - " + source.name;
                    if (!TryMountPreparedFortressPassage(view, source, floor, frame, half, label) &&
                        !FortressVisualModule(view, label, () =>
                        {
                            EmitFortressArc(frame);
                            if (half >= .6f && half < 5f) EmitFortressBridgeBed(frame, half);
                        })) continue;
                    AddArchPierPair(view, "Fortress " + source.name,
                        _host.worldToLocalMatrix*source.localToWorldMatrix,1.226f,1.581f,0f,2.18f,.198f);
                    foreach (var r in arch) if (!view.Hidden.Contains(r)) view.Hidden.Add(r);
                    passages++;
                    replaced += arch.Count;
                }
                for (int i = 0; i < Rooms.Length; i++)
                {
                    var room = Rooms[i];
                    int openingMask = _fortOpenings[i];
                    string label = $"Fortress masonry bearings - room {i:00}";
                    if (!TryMountPreparedFortressBed(view, room, openingMask, label))
                        FortressVisualModule(view, label, () => EmitFortressRoomBed(room, openingMask));
                }
                AddFortressScenicGrounding(view);
                Debug.Log($"[Fortress continuity] rooms={Rooms.Length}; passages={passages}; replacedRenderers={replaced}; original physics retained.");
            }

            bool FortressVisualModule(RedesignView view, string label, Action geometry)
            {
                return MountFortressVisualChunk(view, label, CollectFortressVisualChunk(geometry));
            }

            Chunk CollectFortressVisualChunk(Action geometry)
            {
                var old = _activeChunks;
                var cells = new Dictionary<Vector2Int, Chunk>();
                _activeChunks = cells;
                try { geometry(); }
                finally { _activeChunks = old; }
                var merged = new Chunk();
                foreach (var cell in cells.Values)
                {
                    merged.V.AddRange(cell.V);
                    merged.N.AddRange(cell.N);
                    merged.C.AddRange(cell.C);
                }
                return merged;
            }

            bool MountFortressVisualChunk(RedesignView view, string label, Chunk merged)
            {
                if (merged.V.Count == 0) return false;
                var mesh = CreateVisualMesh(merged, label);
                var node = new GameObject(label);
                node.transform.SetParent(_host, false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = node.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _material;
                BindAtlas(renderer);
                BindReferenceGrotto(renderer);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                view.Meshes.Add(mesh);
                view.Triangles += merged.V.Count / 3;
                return true;
            }

            void EmitFortressArc(Matrix4x4 frame)
            {
                // Mortared ring shares jamb endpoints. No fill spans the 2.4 m
                // stock opening, and no new extrusions sit in the walkable area.
                const float spring = 2.19f, inner = 1.22f, outer = 1.59f;
                const float innerRise = .73f, outerRise = 1.09f;
                const float depth = .205f;
                var stone = new Color(.55f, .49f, .42f);
                Vector3 Rim(float a, bool outside, float z) => frame.MultiplyPoint3x4(new Vector3(
                    -Mathf.Cos(a) * (outside ? outer : inner),
                    spring + Mathf.Sin(a) * (outside ? outerRise : innerRise), z));
                Vector3 P(float x, float y, float z) => frame.MultiplyPoint3x4(new Vector3(x,y,z));
                void Q(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color ink) => CaveWater(a,b,c,d,ink,AtlasStone);
                const int segments = 12;
                for (int j = 0; j < segments; j++)
                {
                    float a = j * Mathf.PI / segments, b = (j + 1) * Mathf.PI / segments;
                    // Independent stone tints retain legible voussoirs without
                    // literal unlit cracks between loose cube meshes.
                    var tint = stone * (1f + .085f * Mathf.Sin(j * 3.512f));
                    Q(Rim(a,false,-depth), Rim(b,false,-depth), Rim(b,false,depth), Rim(a,false,depth), tint*.76f);
                    Q(Rim(a,true,-depth), Rim(a,true,depth), Rim(b,true,depth), Rim(b,true,-depth), tint*.91f);
                    Q(Rim(a,false,-depth), Rim(a,true,-depth), Rim(b,true,-depth), Rim(b,false,-depth), tint);
                    Q(Rim(a,false,depth), Rim(b,false,depth), Rim(b,true,depth), Rim(a,true,depth), tint);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    float x0 = side * inner, x1 = side * outer;
                    for (int row = 0; row < 5; row++)
                    {
                        float lo = Mathf.Lerp(-.026f, spring, row / 5f);
                        float hi = Mathf.Lerp(-.026f, spring, (row + 1) / 5f);
                        var tint = stone * (.98f + .075f * Mathf.Sin(row * 2.12f + side));
                        Q(P(x0,lo,-depth), P(x1,lo,-depth), P(x1,hi,-depth), P(x0,hi,-depth), tint);
                        Q(P(x0,lo,depth), P(x0,hi,depth), P(x1,hi,depth), P(x1,lo,depth), tint);
                        Q(P(x0,lo,-depth), P(x0,hi,-depth), P(x0,hi,depth), P(x0,lo,depth), tint*.79f);
                        Q(P(x1,lo,-depth), P(x1,lo,depth), P(x1,hi,depth), P(x1,hi,-depth), tint*.92f);
                    }
                }
            }

            void EmitFortressBridgeBed(Matrix4x4 frame, float half)
            {
                // The treads and collision floor are above this stone bearer.
                Vector3 P(float x,float y,float z) => frame.MultiplyPoint3x4(new Vector3(x,y,z));
                var stone = new Color(.32f,.31f,.29f);
                foreach (int side in new[] {-1,1})
                {
                    var a = P(side*1.485f,-.19f,-half);
                    var b = P(side*1.485f,-.19f,half);
                    var c = P(side*1.29f,-1.23f,half);
                    var d = P(side*1.29f,-1.23f,-half);
                    CaveWater(a,b,c,d,stone,AtlasStone);
                }
                CaveWater(P(-1.29f,-1.23f,-half),P(1.29f,-1.23f,-half),P(1.29f,-1.23f,half),
                    P(-1.29f,-1.23f,half),stone*.74f,AtlasStone);
            }

            // Tiers 0..6 are exact cell/size/mask geometry; the last (7->8)
            // remains dependent on FortressRavineElevation and the entire random layout.
            void EmitFortressRoomBed(Bounds room, int doors, int firstTier = 0, int lastTierExclusive = 8)
            {
                // In section this is masonry until the battered outer face
                // hits native bedrock. A single closed 8-sided ring ensures
                // no side-to-side cracks at the room corners.
                var stone = new Color(.385f,.367f,.335f);
                const float cut = .64f;
                float w=room.extents.x, d=room.extents.z;
                var profile = new[]
                {
                    new Vector2(-w+cut,d), new Vector2(w-cut,d),
                    new Vector2(w,d-cut), new Vector2(w,-d+cut),
                    new Vector2(w-cut,-d), new Vector2(-w+cut,-d),
                    new Vector2(-w,-d+cut), new Vector2(-w,d-cut)
                };
                float[] bands = {-.038f,-.21f,-.74f,-.84f,-1.46f,-1.55f,-2.16f};
                float[] runs = { .10f,.12f,.14f,.34f,.41f,.59f,.69f };
                for(int face=0; face<profile.Length; ++face)
                {
                    var p=profile[face];var q=profile[(face+1)%profile.Length];
                    int pieces=Mathf.Max(1,Mathf.CeilToInt((q-p).magnitude/1.82f));
                    for(int i=0;i<pieces;++i)
                    {
                        var a=Vector2.Lerp(p,q,i/(float)pieces);
                        var b=Vector2.Lerp(p,q,(i+1)/(float)pieces);
                        var tint=stone*(.91f+.10f*Mathf.PerlinNoise(a.x*.57f+room.center.x*.23f+17f,a.y*.69f+room.center.z*.41f+9f));
                        float DoorDrop(Vector2 v)
                        {
                            float dist=100f;
                            if((doors&1)!=0 && v.y>d-.03f)dist=Mathf.Min(dist,Mathf.Abs(v.x));
                            if((doors&2)!=0 && v.x>w-.03f)dist=Mathf.Min(dist,Mathf.Abs(v.y));
                            if((doors&4)!=0 && v.y<-d+.03f)dist=Mathf.Min(dist,Mathf.Abs(v.x));
                            if((doors&8)!=0 && v.x<-w+.03f)dist=Mathf.Min(dist,Mathf.Abs(v.y));
                            return .22f*(1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(1.47f,2.18f,dist)));
                        }
                        Vector3 Point(Vector2 v,int tier)
                        {
                            var ray=new Vector2(v.x/w,v.y/d).normalized;
                            float noise=Mathf.PerlinNoise((v.x+room.center.x)*.51f+28f,(v.y+room.center.z)*.59f+17f);
                            float push=tier<bands.Length?runs[tier] : tier==bands.Length?1.19f+.32f*noise:2.52f+.53f*noise;
                            var world=room.center+new Vector3(v.x+ray.x*push,0,v.y+ray.y*push);
                            float y=tier<bands.Length?bands[tier]-DoorDrop(v)*(tier<2?1f:.38f)
                                : tier==bands.Length?-3.24f-noise*.81f
                                : FortressRavineElevation(world.x,world.z)-2.15f;
                            return new Vector3(world.x,y,world.z);
                        }
                        for(int tier=firstTier;tier<lastTierExclusive;++tier)
                        {
                            var color=tint*(tier==1?1f:tier==3?.93f:tier==5?.85f:tier>=6?.68f:.78f);
                            CaveWater(Point(b,tier),Point(a,tier),Point(a,tier+1),Point(b,tier+1),color,AtlasStone);
                        }
                    }
                }
            }

            float FortressRavineElevation(float x,float z)
            {
                float support=0;
                foreach(var room in Rooms)
                {
                    float dx=Mathf.Max(0,Mathf.Abs(x-room.center.x)-room.extents.x*.72f);
                    float dz=Mathf.Max(0,Mathf.Abs(z-room.center.z)-room.extents.z*.72f);
                    support=Mathf.Max(support,1f-Mathf.SmoothStep(0f,1f,Mathf.Clamp01(Mathf.Sqrt(dx*dx+dz*dz)/8.6f)));
                }
                float outside=Mathf.Max(Mathf.Max(Min.x-x,x-Max.x),Mathf.Max(Min.z-z,z-Max.z));
                // Old talus is rough on several scales; leave the bottom deep
                // enough to remain unambiguously non-walkable.
                float ridge=Mathf.PerlinNoise(x*.112f+27.1f,z*.119f+8.9f);
                float ripple=Mathf.PerlinNoise(x*.32f+15.2f,z*.33f+12.6f);
                float rubble=Mathf.PerlinNoise(x*.79f+9.7f,z*.83f+13.3f);
                float y=-8.05f+support*2.88f+(ridge-.5f)*3.05f+(ripple-.5f)*1.48f+(rubble-.5f)*.51f
                        -Mathf.Clamp(outside*.085f,0f,2.31f);
                return Mathf.Min(y,-3.22f);
            }

            void AddFortressScenicGrounding(RedesignView view)
            {
                // Rocky ravine rather than a flat dark plane. Cells sample identical
                // border positions; longer coverage prevents a visible mesh edge
                // behind the gallery, with 4 separately culled overdraw zones.
                var lo=new Vector2(Min.x-32f,Min.z-37f);
                var hi=new Vector2(Max.x+33f,Max.z+49f);
                const int cells=13,full=cells*2;
                Vector3 Ground(int i,int j)
                {
                    float x=Mathf.Lerp(lo.x,hi.x,i/(float)full);
                    float z=Mathf.Lerp(lo.y,hi.y,j/(float)full);
                    return new Vector3(x,FortressRavineElevation(x,z),z);
                }
                var blue=new Color(.258f,.299f,.346f);
                var shale=new Color(.351f,.354f,.354f);
                for(int gx=0;gx<2;++gx)
                for(int gz=0;gz<2;++gz)
                {
                    int i0=gx*cells,j0=gz*cells;
                    FortressVisualModule(view,$"Fortress ravine bedrock - {gx}{gz}",() =>
                    {
                        for(int i=i0;i<i0+cells;++i)
                        for(int j=j0;j<j0+cells;++j)
                        {
                            var a=Ground(i,j);var b=Ground(i,j+1);var c=Ground(i+1,j+1);var d=Ground(i+1,j);
                            var tint=Color.Lerp(blue,shale,Mathf.PerlinNoise(i*.31f+16f,j*.32f+5f));
                            if((i+j)%2==0) CaveWater(a,b,c,d,tint,AtlasStone);
                            else CaveWater(b,c,d,a,tint,AtlasStone);
                        }
                    });
                }

                float reach=(Max.z-Min.z)*.5f+8f;
                float pierCount=Mathf.Clamp(Mathf.RoundToInt(reach*.25f),4,8);
                FortressVisualModule(view,"Fortress scenic bearing - eastern pier feet",() =>
                {
                    for(int i=0;i<=pierCount;++i)
                    {
                        float z=C.z+Mathf.Lerp(-reach,reach,i/pierCount);
                        FortressPierPlinth(new Vector3(Max.x+13f,0,z),1.85f,.91f,-1.20f,shale);
                    }
                });
                FortressVisualModule(view,"Fortress scenic bearing - western hall feet",() =>
                {
                    for(int i=-1;i<=1;++i)
                        FortressPierPlinth(new Vector3(Min.x-16f,0,C.z-1f+i*4.2f),
                            1.2f,1.08f,-2.48f,shale);
                });
                FortressVisualModule(view,"Fortress scenic bearing - broken south bridge",() =>
                {
                    const float southReach=26f;
                    int count=Mathf.Clamp(Mathf.RoundToInt(southReach*.25f),4,8);
                    for(int i=0;i<=count;++i)
                    {
                        // This is the original broken bay. Keep the missing
                        // span legible and support the standing shafts only.
                        if(i==count/2) continue;
                        float x=Eye.x+Mathf.Lerp(-southReach,southReach,i/(float)count);
                        FortressPierPlinth(new Vector3(x,0,Min.z-19f),.92f,1.85f,-2.39f,shale);
                    }
                });
            }

            void FortressPierPlinth(Vector3 center,float halfX,float halfZ,float top,Color stone)
            {
                // A masonry collar sized to overlap the real rectangular shaft,
                // not dark triangular rock tips protruding from its sides.
                var section=new[]
                {
                    new Vector2(-.84f,1),new Vector2(.84f,1),new Vector2(1,.84f),new Vector2(1,-.84f),
                    new Vector2(.84f,-1),new Vector2(-.84f,-1),new Vector2(-1,-.84f),new Vector2(-1,.84f)
                };
                float[] ledges={0f,.10f,.65f,.73f,1.45f,1.56f,2.45f};
                float[] offsets={0f,.16f,.19f,.32f,.42f,.51f,.63f};
                Vector3 Point(int i,int level)
                {
                    var p=section[i];
                    float o=level<offsets.Length?offsets[level]:1.21f;
                    float x=center.x+p.x*(halfX+o), z=center.z+p.y*(halfZ+o);
                    float y=level<ledges.Length?top-ledges[level]:FortressRavineElevation(x,z)-1.96f;
                    return new Vector3(x,y,z);
                }
                for(int i=0;i<section.Length;++i)
                {
                    int j=(i+1)%section.Length;
                    var a=Point(i,0);var b=Point(j,0);var c=new Vector3(center.x,top,center.z);
                    var rim=new Color(stone.r*.88f,stone.g*.88f,stone.b*.88f,AtlasStone);
                    CaveTriangle(c,a,b,Vector3.zero,Vector3.zero,Vector3.zero,rim,rim,rim);
                    for(int tier=0;tier<ledges.Length;++tier)
                        CaveWater(Point(j,tier),Point(i,tier),Point(i,tier+1),Point(j,tier+1),
                            stone*(tier>=5?.72f:tier%2==0?.79f:.94f),AtlasStone);
                }
            }
        }
    }
}

