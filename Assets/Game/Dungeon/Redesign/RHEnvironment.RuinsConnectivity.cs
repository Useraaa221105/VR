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
            // The playable shell (floor, door openings and every world collider) is untouched.
            // These are lower extensions of the existing ruins, grouped for local culling by
            // room; the ravine bed sits below them and never creates a walkable-looking bridge.
            internal void RepairRuinsContinuity(RedesignView view)
            {
                if (Rooms.Length != 8) return;
                var arches = new List<MeshFilter>[Rooms.Length];
                foreach (var filter in _world.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (filter.name != "ArchVoussoirs" || filter.transform.parent?.name != "OldMasonryArch"
                        || filter.transform.IsChildOf(_host) || filter.sharedMesh == null) continue;
                    var p = _world.InverseTransformPoint(filter.transform.position);
                    int owner = 0;
                    for (int i = 1; i < Rooms.Length; i++)
                        if (Rooms[i].SqrDistance(p) < Rooms[owner].SqrDistance(p)) owner = i;
                    (arches[owner] ??= new List<MeshFilter>()).Add(filter);
                }
                var replacedArches = ReplaceRuinArches(view, arches);
                int[,] links = { {0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{3,6},{6,7} };
                bool hasPilot = KeepRuinGardenPilotCorner(view);
                bool captureContinuity=PreparedRuinsVista.CaptureRequested;
                string continuityKey=RuinsContinuityKey(arches,replacedArches,hasPilot);
                var preparedContinuity=captureContinuity?null:FindPreparedRuinsContinuity(continuityKey);
                if(!captureContinuity&&preparedContinuity==null)
                    Debug.LogError("[Prepared F2 room continuity] Missing/stale; retain original gameplay shell and arch physics.");
#if UNITY_EDITOR
                if(captureContinuity&&_mountedSurface==null)throw new InvalidOperationException("F2 room continuity capture needs authored surface");
                var continuityCapture=captureContinuity?new Mesh[8]:null;
                try
                {
#endif
                for (int index = 0; index < Rooms.Length; index++)
                {
                    // Same retained-arch collider side effect in ordinary and capture modes.
                    if(arches[index]!=null)
                        foreach(var arch in arches[index])
                            if(!replacedArches.Contains(arch)&&arch.GetComponent<Collider>()==null)
                                AddArchPierPair(view, $"Ruins retained room {index:00}",
                                    _host.worldToLocalMatrix*arch.transform.localToWorldMatrix,
                                    1.468f,1.831f,0f,1.924f,.185f);
                    if(!captureContinuity)
                    {
                        if(preparedContinuity!=null)MountPreparedRuinsContinuityRoom(view,preparedContinuity,index);
                        continue;
                    }
#if UNITY_EDITOR
                    int beforeRoom=_host.childCount;
                    var r = Rooms[index];
                    RuinRepairGroup(view, $"Ruins continuity - room {index:00}", () =>
                    {
                        RuinBackRoomEdges(index, links);
                        for (int sx = -1; sx <= 1; sx += 2)
                        for (int sz = -1; sz <= 1; sz += 2)
                        {
                            if (hasPilot && index == 1 && sx < 0 && sz < 0) continue;
                            var nx = Vector3.right * sx;
                            var nz = Vector3.forward * sz;
                            var c = r.center + nx * r.extents.x + nz * r.extents.z;
                            // Join the two cardinal parapet strips around an outside corner.
                            RuinJoin(c, nx, nz, -.49f, .43f);
                        }
                        for (int k = 0; k < links.GetLength(0); k++)
                        {
                            int other = links[k, 0] == index ? links[k, 1]
                                      : links[k, 1] == index ? links[k, 0] : -1;
                            if (other < 0) continue;
                            var f = (Rooms[other].center - r.center).normalized;
                            var s = Vector3.Cross(Vector3.up, f);
                            var mouth = r.center + f * (Mathf.Abs(f.x) > .5f ? r.extents.x : r.extents.z);
                            // Two shoulders per end. Keep every added vertex
                            // beyond the stock +/-1.45 m opening, not across the path.
                            foreach (int side in new[] { -1, 1 })
                                RuinJoin(mouth + s * (side * 1.48f), f, s * side, .39f, .40f);
                            if (index < other)
                            {
                                var opposite=Rooms[other];
                                var h=Mathf.Abs(f.x)>.5f ? opposite.extents.x : opposite.extents.z;
                                RuinBackPassage(mouth, opposite.center-f*h, f);
                            }
                        }
                        if (arches[index] != null)
                            foreach (var arch in arches[index])
                                if (!replacedArches.Contains(arch))
                                    RuinArchBacking(arch);
                        RuinTerraceFootings(index, hasPilot && index == 1);
                        if (index == 2) RuinMarketScree();
                        if (index == 6) RuinSealWellVault();
                    });
                    if(_host.childCount!=beforeRoom+1)throw new InvalidOperationException("F2 continuity render root count "+index);
                    var t=_host.GetChild(beforeRoom);
                    if(t.name!=PreparedRuinsContinuity.Name(index)||t.localPosition!=Vector3.zero||t.localRotation!=Quaternion.identity||
                        t.localScale!=Vector3.one||t.GetComponents<Component>().Length!=3||
                        !t.TryGetComponent<MeshFilter>(out var capturedFilter)||capturedFilter.sharedMesh==null||
                        !t.TryGetComponent<MeshRenderer>(out var capturedRenderer)||capturedRenderer.sharedMaterial!=_mountedSurface.Atmosphere)
                        throw new InvalidOperationException("F2 continuity room not render-only "+index);
                    var clone=UnityEngine.Object.Instantiate(capturedFilter.sharedMesh);
                    PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(capturedFilter.sharedMesh),PreparedMeshExactStorage.Read(clone));
                    continuityCapture[index]=clone;
#endif
                }
#if UNITY_EDITOR
                if(captureContinuity)PreparedRuinsContinuity.Bake(continuityKey,_mountedSurface.Atmosphere,continuityCapture);
                }
                finally
                {
                    if(continuityCapture!=null)foreach(var mesh in continuityCapture)
                        if(mesh!=null&&!UnityEditor.EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);
                }
#endif
                if(!captureContinuity&&preparedContinuity!=null)Debug.Log("[Prepared F2 room continuity] MOUNT_PASS 8/8");
                // Fixed four quadrants are mounted exactly as captured. The exterior hash depends on raw vertex order.
                if(!PreparedRuinsVista.CaptureRequested)
                {
                    if(!TryMountRuinsRavine(view))Debug.LogError("[Prepared F2 ravine] Missing/stale; retain original gameplay shell.");
                    return;
                }
#if UNITY_EDITOR
                if(_mountedSurface==null)throw new InvalidOperationException("F2 ravine capture needs mounted authored surface");
                var ravineCapture=new Mesh[4];
                try
                {
                // Independent quadrants, with exactly shared vertices at their boundaries.
                var lo = new Vector2(Min.x - 26f, Min.z - 29f);
                var hi = new Vector2(Max.x + 30f, Max.z + 34f);
                const int cells = 7;
                for (int gx = 0; gx < 2; gx++)
                for (int gz = 0; gz < 2; gz++)
                {
                    int x0 = gx * cells, z0 = gz * cells;
                    int before=_host.childCount;
                    RuinRepairGroup(view, $"Ruins ravine - {gx}{gz}", () =>
                    {
                        Vector3 Point(int x, int z)
                        {
                            float u = Mathf.Lerp(lo.x, hi.x, x / (2f * cells));
                            float v = Mathf.Lerp(lo.y, hi.y, z / (2f * cells));
                            return new Vector3(u, RuinRavineHeight(u, v), v);
                        }
                        for (int x = x0; x < x0 + cells; x++)
                        for (int z = z0; z < z0 + cells; z++)
                        {
                            var a = Point(x, z);
                            var b = Point(x, z + 1);
                            var c = Point(x + 1, z + 1);
                            var d = Point(x + 1, z);
                            var pigment = Color.Lerp(new Color(.20f,.23f,.16f), new Color(.32f,.34f,.23f),
                                Mathf.PerlinNoise(x*.48f + 31f, z*.56f + 8f));
                            CaveWater(a, b, c, d, pigment, .105f);
                        }
                        RuinRavineReturn(lo,hi,cells,x0,z0);
                    });
                    if(_host.childCount!=before+1)throw new InvalidOperationException("F2 ravine quadrant count");
                    var t=_host.GetChild(before);
                    if(t.name!=PreparedRuinsRavine.Name(gx*2+gz)||t.localPosition!=Vector3.zero||t.localRotation!=Quaternion.identity||
                        t.localScale!=Vector3.one||t.GetComponents<Component>().Length!=3||
                        !t.TryGetComponent<MeshFilter>(out var f)||f.sharedMesh==null||
                        !t.TryGetComponent<MeshRenderer>(out var mr)||mr.sharedMaterial!=_mountedSurface.Atmosphere)
                        throw new InvalidOperationException("F2 ravine quadrant not render-only");
                    var clone=UnityEngine.Object.Instantiate(f.sharedMesh);
                    PreparedMeshExactStorage.CompareStorage(PreparedMeshExactStorage.Read(f.sharedMesh),PreparedMeshExactStorage.Read(clone));
                    ravineCapture[gx*2+gz]=clone;
                }
                PreparedRuinsRavine.Bake(_propsKey,_mountedSurface.Atmosphere,ravineCapture);
                }
                finally
                {
                    foreach(var mesh in ravineCapture)
                        if(mesh!=null&&!UnityEditor.EditorUtility.IsPersistent(mesh))UnityEngine.Object.DestroyImmediate(mesh);
                }
#endif
            }

            // The authored parapets are individual decorative open strips. Their
            // outside rock bedding continues through every closed corner, but
            // stops clear of every real port and the separate descent doorway.
            void RuinBackRoomEdges(int index, int[,] links)
            {
                var room = Rooms[index];
                foreach (var face in new[] { Vector3.right,Vector3.forward,Vector3.left,Vector3.back })
                {
                    bool eastWest = Mathf.Abs(face.x)>.5f;
                    var tangent = Vector3.Cross(Vector3.up,face);
                    float h= eastWest ? room.extents.x : room.extents.z;
                    float half= eastWest ? room.extents.z : room.extents.x;
                    var anchor=room.center+face*h;
                    bool open=false;
                    for(int i=0;i<links.GetLength(0);i++){
                        int other=links[i,0]==index?links[i,1]:links[i,1]==index?links[i,0]:-1;
                        if(other>=0 && Vector3.Dot((Rooms[other].center-room.center).normalized,face)>.95f){
                            open=true;break;
                        }
                    }
                    if(index==7 && _descentDoor.HasValue &&
                        Vector3.Dot(Vector3.ProjectOnPlane(_descentDoor.Value-room.center,Vector3.up).normalized,face)>.95f)
                        open=true;
                    void Run(float a,float b)
                    {
                        if(b-a<.08f) return;
                        var p=anchor+tangent*a;
                        var q=anchor+tangent*b;
                        var start = Mathf.Abs(a+half)<.02f ? face-tangent : face;
                        var end = Mathf.Abs(b-half)<.02f ? face+tangent : face;
                        RuinBackingRibbon(p,q,face,start,end);
                    }
                    if(open){Run(-half,-1.60f);Run(1.60f,half);}
                    else Run(-half,half);
                }
            }

            void RuinBackPassage(Vector3 from,Vector3 to,Vector3 facing)
            {
                var axis=Vector3.Cross(Vector3.up,facing);
                foreach(int sign in new[] {-1,1}){
                    var n=axis*sign;
                    var start=from+n*1.50f-facing*.11f;
                    var end=to+n*1.50f+facing*.11f;
                    RuinBackingRibbon(start,end,n,n,n);
                }
            }

            void RuinBackingRibbon(Vector3 start,Vector3 end,Vector3 normal,
                Vector3 firstOut,Vector3 lastOut)
            {
                var length=Vector3.Distance(start,end);
                int divisions=Mathf.Max(2,Mathf.CeilToInt(length/1.82f));
                var stone = new Color(.37f,.355f,.265f);
                var moss = new Color(.25f,.31f,.163f);
                const float role=.105f;
                Vector3 Node(Vector3 p,Vector3 n,int layer)
                {
                    float d=Mathf.PerlinNoise(83.7f+p.x*.69f,23.9f+p.z*.77f);
                    float f=Mathf.PerlinNoise(51.3f+p.x*1.39f,64.2f+p.z*1.65f);
                    float cap=.36f+d*.51f+f*.13f;
                    float faceOffset=.37f+.07f*f;
                    if(layer==0) return p+n*faceOffset+Vector3.up*(cap-.039f);
                    if(layer==1) return p+n*(faceOffset+.05f+.055f*d)-Vector3.up*.29f;
                    return p+n*(.94f+.18f*d)-Vector3.up*(1.56f+.63f*f);
                }
                for(int i=0;i<divisions;i++)
                {
                    var p=Vector3.Lerp(start,end,i/(float)divisions);
                    var q=Vector3.Lerp(start,end,(i+1)/(float)divisions);
                    var a=i==0?firstOut:normal;
                    var b=i==divisions-1?lastOut:normal;
                    var ink=Color.Lerp(stone,moss,Mathf.PerlinNoise(p.x*.62f+34f,p.z*.67f+11f)*.55f);
                    CaveWater(Node(p,a,0),Node(q,b,0),Node(q,b,1),Node(p,a,1),ink,role);
                    CaveWater(Node(p,a,1),Node(q,b,1),Node(q,b,2),Node(p,a,2),ink*.89f,role);
                }
            }

            // Join the near bed to a distant, sculpted cave-foot return. This is
            // actual top and rock-slope geometry rather than a fog/background mask.
            // Every outer edge point is a pure function of (grid x,z,band), so
            // its two neighboring quadrant meshes meet exactly at side/corner seams.
            void RuinRavineReturn(Vector2 lo,Vector2 hi,int cells,int x0,int z0)
            {
                int max=cells*2;
                Vector3 Point(int x,int z,int band)
                {
                    float u=Mathf.Lerp(lo.x,hi.x,x/(float)max);
                    float v=Mathf.Lerp(lo.y,hi.y,z/(float)max);
                    var at=new Vector3(u,RuinRavineHeight(u,v),v);
                    if(band==0) return at;
                    var direction = at-C; direction.y=0f; direction.Normalize();
                    var pattern=Mathf.PerlinNoise(u*.107f+13.8f,v*.127f+33.5f);
                    var strata=Mathf.Sin(u*.59f+v*.49f);
                    if(band==1){
                        at+=direction*(8.4f+3.1f*pattern);
                        at.y+=.74f+pattern*1.82f+strata*.23f;
                    } else if(band==2){
                        at+=direction*(18f+5.2f*pattern);
                        at.y=-2.95f+1.66f*pattern+.24f*strata;
                    } else {
                        at+=direction*(29f+7.3f*pattern);
                        at.y=-8.9f-2.8f*pattern;
                    }
                    return at;
                }
                void Side(int ax,int az,int bx,int bz)
                {
                    for(int layer=0;layer<3;layer++)
                    {
                        var a=Point(ax,az,layer);
                        var b=Point(bx,bz,layer);
                        var c=Point(bx,bz,layer+1);
                        var d=Point(ax,az,layer+1);
                        var ink=Color.Lerp(new Color(.25f,.269f,.196f),new Color(.38f,.381f,.294f),
                            Mathf.PerlinNoise((ax+bx)*.28f+layer*.25f+49.4f,(az+bz)*.27f+24.3f));
                        var face = Vector3.Cross(b-a,c-a);
                        if(face.y<0f)(b,d)=(d,b);
                        CaveWater(a,b,c,d,ink,.105f);
                    }
                }
                for(int j=0;j<cells;j++)
                {
                    if(x0==0) Side(0,z0+j,0,z0+j+1);
                    if(x0==cells) Side(max,z0+j,max,z0+j+1);
                    if(z0==0) Side(x0+j,0,x0+j+1,0);
                    if(z0==cells) Side(x0+j,max,x0+j+1,max);
                }
            }

            // The market shelf begins 2.38 m beyond the southern Room 02
            // boundary. This broken scarp reaches the near lip, dips below the
            // parapet and meets both foundations without turning the void into
            // a false walkway. Seen from the normal interior camera.
            void RuinMarketScree()
            {
                var room = Rooms[2];
                var edge=room.center-Vector3.forward*room.extents.z;
                const int segments=9;
                var band=new[] { .27f,.96f,1.76f,2.52f,3.54f };
                var height=new[] { -1.02f,-1.27f,-1.65f,-.79f,-1.49f };
                Vector3 Point(int i,int r)
                {
                    float t=(i/(float)segments-.5f)*2f;
                    var at=edge+new Vector3(t*(5.2f+.21f*Mathf.Sin(r*1.14f))-.40f,
                        height[r],-(band[r]+.14f*Mathf.Cos(i*2.7f+r)));
                    at.y+=.15f*Mathf.Sin(i*2.24f+r*.91f)+Mathf.Abs(t)*-.46f;
                    return at;
                }
                var chalk=new Color(.39f,.373f,.281f);
                var moss=new Color(.275f,.331f,.179f);
                for(int r=0;r<band.Length-1;r++)
                for(int i=0;i<segments;i++)
                {
                    var color=Color.Lerp(chalk,moss,
                        Mathf.PerlinNoise(i*.59f+17.6f,r*.66f+34.1f)*.71f);
                    CaveWater(Point(i,r),Point(i+1,r),Point(i+1,r+1),Point(i,r+1),color,.105f);
                }
            }

            void RuinRepairGroup(RedesignView view, string label, Action emit)
            {
                var old = _activeChunks;
                var patches = new Dictionary<Vector2Int, Chunk>();
                _activeChunks = patches;
                try { emit(); }
                finally { _activeChunks = old; }
                var merged = new Chunk();
                foreach (var patch in patches.Values)
                {
                    merged.V.AddRange(patch.V);
                    merged.C.AddRange(patch.C);
                    merged.N.AddRange(patch.N);
                }
                if (merged.V.Count == 0) return;
                var mesh = CreateVisualMesh(merged, label);
                var node = new GameObject(label);
                node.transform.SetParent(_host, false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = node.AddComponent<MeshRenderer>();
                r.sharedMaterial = _mountedSurface != null ? _mountedSurface.Atmosphere : _material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (_mountedSurface != null) _mountedSurface.ApplyShaderState(r);
                else { BindAtlas(r); BindReferenceGrotto(r); }
                view.Meshes.Add(mesh);
                view.Triangles += merged.V.Count / 3;
            }

            float RuinRavineHeight(float x, float z)
            {
                float distance = Mathf.Max(Mathf.Max(Min.x-x, x-Max.x), Mathf.Max(Min.z-z, z-Max.z));
                // Drop under the distant cloister terraces rather than covering them.
                float cut = Mathf.Abs(x-(C.x+8f*Mathf.Sin(z*.073f)));
                float basin = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(4f,17f,cut));
                return -6.75f + basin*1.25f
                     + Mathf.PerlinNoise(35f+x*.092f,19.3f+z*.082f)*.89f
                     + Mathf.PerlinNoise(6.7f+x*.21f,63.1f+z*.21f)*.52f
                     - Mathf.Clamp((distance-7f)*.13f,0f,2.4f);
            }

            // Restore the margins of the omitted 4x3 curved panels of AtlasInteriors(2).
            // Leave an irregular, stone-lined breach where the three authored light
            // shafts cross the vault. Their meshes, light and collision are untouched.
            void RuinSealWellVault()
            {
                var center = Rooms[6].center;
                const int sectors=22;
                const float wide=3.72f,longSide=3.55f,spring=3.12f,rise=2.08f;
                var stone = new Color(.65f,.59f,.39f);
                float[] bands = { -longSide*.5f, -1.46f, -1.16f, -longSide*.25f,
                    -.57f, -.26f, 0f, .29f, .57f, .77f, longSide*.25f };
                float[] left = { -1.33f,-1.33f,-1.46f,-1.53f,-1.61f,-1.69f,-1.58f,-1.14f,-.89f,-.66f,-.61f };
                float[] right= { -1.33f,-1.33f,-.96f,-.88f,-.94f,-.91f,-.83f,-.44f,-.31f,-.66f,-.61f };
                for (int i=7;i<=10;i++)
                {
                    float a=i*Mathf.PI/sectors, b=(i+1)*Mathf.PI/sectors;
                    float x0=-Mathf.Cos(a)*wide, x1=-Mathf.Cos(b)*wide;
                    float y0=spring+Mathf.Sin(a)*rise, y1=spring+Mathf.Sin(b)*rise;
                    Vector3 On(float x,float z) => center +
                        new Vector3(x,Mathf.Lerp(y0,y1,Mathf.InverseLerp(x0,x1,x)),z);
                    for (int k=0;k<bands.Length-1;k++)
                    {
                        float z0=bands[k],z1=bands[k+1];
                        int j=Mathf.Clamp(Mathf.FloorToInt(((z0+z1)*.5f+longSide)/longSide*4f),2,4);
                        var tint=stone*(.85f+.13f*Mathf.Sin((i*17+j*8)*.25f));
                        float a0=Mathf.Clamp(left[k],x0,x1), a1=Mathf.Clamp(left[k+1],x0,x1);
                        float b0=Mathf.Clamp(right[k],x0,x1),b1=Mathf.Clamp(right[k+1],x0,x1);
                        CaveWater(On(x0,z0),On(x0,z1),On(a1,z1),On(a0,z0),tint,AtlasStone);
                        CaveWater(On(b0,z0),On(b1,z1),On(x1,z1),On(x1,z0),tint,AtlasStone);
                    }
                }
                // Visible broken limestone section, not a sharp plane cut. Sample
                // the same polygonal arc so the edge meets every original facet.
                Vector3 Breach(float x, float z)
                {
                    float f=Mathf.Acos(Mathf.Clamp(-x/wide,-1f,1f))*sectors/Mathf.PI;
                    float a=Mathf.Floor(f)*Mathf.PI/sectors,b=a+Mathf.PI/sectors;
                    float u=Mathf.InverseLerp(-Mathf.Cos(a)*wide,-Mathf.Cos(b)*wide,x);
                    return center+new Vector3(x,spring+Mathf.Lerp(Mathf.Sin(a),Mathf.Sin(b),u)*rise,z);
                }
                for (int k=1;k<bands.Length-2;k++)
                foreach (var rim in new[] { left, right })
                {
                    var p=Breach(rim[k],bands[k]);
                    var q=Breach(rim[k+1],bands[k+1]);
                    if ((p-q).sqrMagnitude<.0004f) continue;
                    var lip0=Vector3.up*(.12f+.047f*Mathf.Sin(k*4.3f));
                    var lip1=Vector3.up*(.12f+.047f*Mathf.Sin((k+1)*4.3f));
                    CaveWater(p,q,q+lip1,p+lip0,stone*.72f,AtlasStone);
                }
            }

            // Sample the original NatureEdge profile, then make the miter use a
            // shared diagonal profile. The strips do not need a new obstacle.
            void RuinJoin(Vector3 corner, Vector3 a, Vector3 b, float end, float depth)
            {
                Vector3[] Rib(Vector3 p, Vector3 outward)
                {
                    float n = Mathf.Clamp01(Mathf.PerlinNoise(83.7f+p.x*.69f,23.9f+p.z*.77f));
                    float f = Mathf.Clamp01(Mathf.PerlinNoise(51.3f+p.x*1.39f,64.2f+p.z*1.65f));
                    float h = .39f+n*.51f+f*.13f;
                    float face = .17f+.123f*f;
                    float crown = face+.069f;
                    if (end > 0) // doorway shoulders are short; do not extend their height or fill the lintel.
                        h = Mathf.Min(.66f, h);
                    return new[] {
                        p+outward*.070f-Vector3.up*.123f,
                        p+outward*face+Vector3.up*(.14f+.13f*n),
                        p+outward*(face+.026f)+Vector3.up*(h-.07f-.09f*f),
                        p+outward*crown+Vector3.up*h,
                        p+outward*(crown+depth)+Vector3.up*(h-.06f*f),
                        p+outward*(crown+depth+.34f)-Vector3.up*1.55f
                    };
                }
                var x = Rib(corner + b*end, a);
                var y = Rib(corner, a+b);
                var z = Rib(corner + a*end, b);
                var limestone = new Color(.41f,.39f,.294f);
                var moss = new Color(.34f,.39f,.228f);
                void Strip(Vector3[] from, Vector3[] to)
                {
                    for (int i = 0; i < from.Length - 1; i++)
                        CaveWater(from[i], to[i], to[i+1], from[i+1], i==3 ? moss : limestone*(1f-i*.044f),
                            i<2 ? AtlasStone : .42f);
                }
                Strip(x, y); Strip(y, z);
            }

            void RuinArchBacking(MeshFilter source)
            {
                // RebuildRuinArch already emits a complete 17-piece continuous crown.
                // Its facing stones are not a structural pier; close the bed behind them.
                var m = _world.worldToLocalMatrix * source.transform.localToWorldMatrix;
                var tone = new Color(.48f,.443f,.329f);
                foreach (int sign in new[] { -1, 1 })
                {
                    // Same 1.48 m clear half-width/spring as RebuildRuinArch, with .025 m
                    // overlap in the crown ring. Never project into the actual portal.
                    var a = sign * 1.493f;
                    var b = sign * 1.813f;
                    if (a > b) (a,b) = (b,a);
                    Vector3 P(float x,float y,float z) => m.MultiplyPoint3x4(new Vector3(x,y,z));
                    const float down = -.042f, up = 2.065f, d = .19f;
                    var al=P(a,down,-d); var ar=P(b,down,-d); var bl=P(a,down,d); var br=P(b,down,d);
                    var au=P(a,up,-d); var av=P(b,up,-d); var bu=P(a,up,d); var bv=P(b,up,d);
                    CaveWater(al,au,av,ar,tone,AtlasStone); CaveWater(br,bv,bu,bl,tone,AtlasStone);
                    CaveWater(bl,bu,au,al,tone*.94f,AtlasStone); CaveWater(ar,av,bv,br,tone*.94f,AtlasStone);
                    CaveWater(au,bu,bv,av,tone,AtlasStone);
                }
            }

            // Match the exact Terrace calls in DressWholeAtlasRuins and the three
            // Bank platforms in DressReferenceRuins, including their different axis.
            static readonly (float x,float y,float z,float w,float d)[][] RuinTerraceShapes = {
                new[] { (0f,-.7f,5.7f,9.7f,5.7f), (1f,.65f,10.8f,9.5f,5.5f) },
                new[] { (0f,-.18f,5.7f,10.6f,6.6f), (.94f,.65f,11.56f,9.5f,4.7f) },
                new[] { (.5f,-.46f,5.3f,11.6f,5.85f), (0f,.84f,11.8f,11.2f,5.6f) },
                new[] { (.8f,.045f,6.17f,9.3f,7.31f), (1.65f,.10f,11.35f,8.52f,5.6f) },
                new[] { (-.5f,-.86f,5.81f,9.8f,7.23f), (.8f,.55f,11.62f,9.1f,5.65f) },
                new[] { (.55f,-1.04f,6.01f,10.64f,7.77f), (.25f,1f,11.91f,10.08f,6.5f) },
                new[] { (-2.18f,-1.28f,9.8f,9.3f,4.9f), (-2.93f,.39f,14.55f,10.6f,4.83f),
                        (-3.53f,2.02f,20.2f,10.7f,5.24f) },
                new[] { (-.27f,-1.23f,5.37f,9.76f,7.34f), (.66f,-3.02f,11.9f,10.35f,7.2f) }
            };

            // The approved pilot mesh combines its corner and two crude buried boxes.
            // Keep the 24 authored corner triangles, replacing only the two known boxes.
            bool KeepRuinGardenPilotCorner(RedesignView view)
            {
                var pilot = _mountedSurface == null ? null :
                    _mountedSurface.transform.Find("Room_01/Pilot - rooted garden and joined corner");
                if (pilot == null) return false;
                var filter = pilot.GetComponent<MeshFilter>();
                var source = filter != null ? filter.sharedMesh : null;
                if (source == null || !source.isReadable || source.name != "RuinGardenCorner_Pilot" ||
                    source.subMeshCount != 1 || source.vertexCount != 144 || source.GetIndexCount(0) != 144)
                    return true; // An edited pilot remains intact; do not assume its triangle layout.
                var old = source.GetIndices(0);
                if (old[71] != 71 || old[72] != 72 || old[143] != 143) return true;
                var prepared=PreparedRuinsPilotCorner.TryGet(source);
                if(prepared!=null)
                {
                    filter.sharedMesh=prepared;
                    view.Triangles-=24;
                    Debug.Log("[Prepared F2 pilot corner] MOUNT_PASS 24 triangles; source untouched");
                    return true;
                }
                var copy = UnityEngine.Object.Instantiate(source);
                copy.name = source.name + " (corner retained)";
                var indices = new int[72];
                Array.Copy(old, indices, indices.Length);
                copy.SetIndices(indices, MeshTopology.Triangles, 0, false);
                var vertices = source.vertices;
                var cornerBounds = new Bounds(vertices[indices[0]], Vector3.zero);
                foreach(var index in indices) cornerBounds.Encapsulate(vertices[index]);
                copy.bounds = cornerBounds;
                filter.sharedMesh = copy;
                view.Meshes.Add(copy);
                view.Triangles -= 24;
                return true;
            }

            void RuinTerraceFootings(int index, bool hasPilot)
            {
                Vector3[] axis = { Vector3.back, Vector3.left, Vector3.back, Vector3.right,
                    Vector3.forward, Vector3.forward, Vector3.right, Vector3.right };
                var f = axis[index];
                var s = Vector3.Cross(Vector3.up, f);
                var r = Rooms[index];
                var edge = r.center + f*(Mathf.Abs(f.x)>.5f ? r.extents.x : r.extents.z);
                var bedrock = new Color(.36f,.352f,.272f);
                // Small weathered skirts below the eight playable decks: these
                // meet the solid floor's underside while keeping the open ledge.
                RuinNaturalFace(r.center,Vector3.right,Vector3.forward,
                    r.size.x+.42f,r.size.z+.45f,-.255f,
                    RuinRavineHeight(r.center.x,r.center.z)-.48f,bedrock*.87f,index*31+109,false);
                Vector3 previous = default;
                float previousLip = 0f, previousWidth = 0f;
                for (int k = 0; k < RuinTerraceShapes[index].Length; k++)
                {
                    var t = RuinTerraceShapes[index][k];
                    var p = edge + s*t.x + f*t.z;
                    var lip = index == 6 ? t.y - .30f : t.y - .29f;
                    // Scalloped bedrock crosses the actual slab underside, while the
                    // widening foot blends down into the continuous ravine mesh.
                    RuinNaturalFace(p, s, f, t.w*.94f, t.d*.92f, lip,
                        RuinRavineHeight(p.x,p.z) - .72f, bedrock, index*37+k*11, true);
                    if (k > 0)
                    {
                        // Bury the seam BETWEEN terraces in the same kind of bedding.
                        // Both profiles overlap this shoulder below their platforms.
                        var middle = (previous+p)*.5f;
                        var forward = (p-previous).normalized;
                        var side = Vector3.Cross(Vector3.up, forward);
                        var width = Mathf.Min(previousWidth, t.w)*.68f;
                        RuinNaturalFace(middle,side,forward,width,
                            Vector3.Distance(previous,p)*.96f,
                            Mathf.Min(lip,previousLip)-.78f,
                            RuinRavineHeight(middle.x,middle.z)-.57f,bedrock*.86f,index*37+k*11+57,false);
                    }
                    previous=p; previousLip=lip; previousWidth=t.w;
                }

                // The old far foundations under the west garden projected like two
                // freestanding boxes from the starting side of the district.
                if (hasPilot && index==1)
                {
                    var p=Rooms[1].center+new Vector3(-10.2f,0f,-5.7f);
                    RuinNaturalFace(p,Vector3.forward,Vector3.left,6.1f,6.5f,-1.62f,
                        RuinRavineHeight(p.x,p.z)-.54f,bedrock*.89f,187,false);
                }
            }

            // Continuous, renderer-only geological cross sections: upper contact is
            // broad, while alternating scarp/bedding offsets produce broken strata,
            // not flat vertical walls. The edge vertices below deck vary together
            // across each adjoining face, so no steep viewing direction sees cracks.
            void RuinNaturalFace(Vector3 p, Vector3 across, Vector3 away, float width,
                float depth, float top, float bottom, Color rock, int seed, bool clingingIvy)
            {
                if (top-bottom < .45f) return;
                int around = clingingIvy ? 15 : 11, rings = clingingIvy ? 5 : 4;
                const float role=.105f;
                var level = clingingIvy ? new[] {0f,.17f,.36f,.67f,1f} : new[] {0f,.26f,.62f,1f};
                var silhouette = clingingIvy ? new[] {1f,1.024f,.88f,1.05f,1.18f} : new[] {1f,.88f,1.03f,1.16f};
                var points = new Vector3[rings,around];
                var hues = new Color[rings,around];
                var moss = new Color(.26f,.325f,.166f);
                for (int i=0;i<rings;i++)
                for (int j=0;j<around;j++)
                {
                    float angle=(j+.21f)*Mathf.PI*2f/around;
                    float c=Mathf.Cos(angle), s=Mathf.Sin(angle);
                    // A soft square underneath the broad slab, then uneven bedrock below.
                    float sq=.64f+i*.056f;
                    float x=Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),sq);
                    float z=Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),sq);
                    float phase=seed*.237f+angle;
                    float split=.63f*Mathf.Sin(3.0f*phase+i*.69f)+
                                .37f*Mathf.Sin(7.0f*phase-i*.91f);
                    float radius=silhouette[i]*(1f+split*(i==0?.04f:.15f));
                    float height=Mathf.Lerp(top,bottom,level[i])+
                        (i==0?.049f : i==rings-1?-.056f : .19f*Mathf.Sin(phase*2f+i*.71f));
                    var at=p+across*(x*width*.5f*radius)+away*(z*depth*.5f*radius);
                    at+= (across*Mathf.Sin(seed*.71f+i*.77f)*.16f+
                          away*Mathf.Sin(seed*.29f+i*.91f)*.17f)*i;
                    at.y=Mathf.Min(top+.052f,height);
                    points[i,j]=at;
                    float moisture=Mathf.PerlinNoise(at.x*.64f+9.3f,at.z*.59f+17.1f);
                    float green=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.36f,.72f,moisture));
                    var hue=Color.Lerp(rock,moss,green*(i==0?.61f:.45f));
                    hue*=Mathf.Lerp(.95f,.71f,level[i])*(.94f+.11f*split);
                    hue.a=role;
                    hues[i,j]=hue;
                }

                void Facet(int row,int a,int b)
                {
                    var u=points[row,a];var v=points[row,b];
                    var w=points[row+1,b];var x=points[row+1,a];
                    var uColor=hues[row,a];var vColor=hues[row,b];
                    var wColor=hues[row+1,b];var xColor=hues[row+1,a];
                    if ((row+a)%2==0){
                        CaveTriangle(u,v,w,Vector3.zero,Vector3.zero,Vector3.zero,uColor,vColor,wColor);
                        CaveTriangle(u,w,x,Vector3.zero,Vector3.zero,Vector3.zero,uColor,wColor,xColor);
                    } else {
                        CaveTriangle(u,v,x,Vector3.zero,Vector3.zero,Vector3.zero,uColor,vColor,xColor);
                        CaveTriangle(v,w,x,Vector3.zero,Vector3.zero,Vector3.zero,vColor,wColor,xColor);
                    }
                }
                for(int j=0;j<around;j++)
                {
                    int next=(j+1)%around;
                    var middle=p+Vector3.up*(top+.047f);
                    var center=hues[0,j];
                    CaveTriangle(middle,points[0,next],points[0,j],Vector3.up,Vector3.up,Vector3.up,
                        center,hues[0,next],hues[0,j]);
                    for(int i=0;i<rings-1;i++) Facet(i,j,next);
                    if (!clingingIvy || (j+seed)%7!=2) continue;
                    // Low-triangle ivy sits on the first two rock faces and reads
                    // in profile; no detached plants or level-wide grass layer.
                    var outwards=(points[0,j]+points[0,next])*.5f-p; outwards.y=0f;
                    outwards.Normalize();
                    var run=(points[0,next]-points[0,j]).normalized;
                    var ink=new Color(.30f,.39f,.128f,RuinGarden);
                    for(int leaf=0;leaf<5;leaf++){
                        int row=leaf/3;
                        float along=.29f+.064f*(leaf%2==0?1:-1);
                        var a=Vector3.Lerp(points[row,j],points[row,next],along);
                        var b=Vector3.Lerp(points[row+1,j],points[row+1,next],along);
                        var at=Vector3.Lerp(a,b,.19f+.27f*(leaf%3))+outwards*.047f;
                        CaveTriangle(at-run*.084f,at+run*.097f,at-Vector3.up*.167f,
                            outwards,outwards,outwards,ink,ink,ink);
                    }
                }
            }
        }
    }
}
