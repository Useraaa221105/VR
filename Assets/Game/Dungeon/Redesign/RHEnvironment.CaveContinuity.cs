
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
            // Foreground only: the passage arches get matching stone jambs.
            // No changes to the old cave shell, lighting, sky, spawns or openings.
            internal void RepairCaveContinuity(RedesignView view)
            {
                if (_level != 1 || Rooms.Length != 8 || !OpenFirstFloor) return;
                int[,] edges = {{0,1},{1,2},{2,3},{1,4},{4,5},{5,6},{6,7}};
                ReplaceCavePassageArches(view);
                // New exterior already supplies undercrofts: do not create old aprons just to retire them.
                if(HasF1Exterior)return;

                // Each room gets a single locally culled, irregular skirt below its existing walkable rim.
                for (int i = 0; i < Rooms.Length; ++i)
                {
                    int roomIndex = i;
                    var room = Rooms[i];
                    CaveContinuityGroup(view, $"Cave continuity - room {i:00}", () =>
                    {
                        for (int side = 0; side < 4; ++side)
                        {
                            var f = side == 0 ? Vector3.forward : side == 1 ? Vector3.right : side == 2 ? Vector3.back : Vector3.left;
                            var h = Vector3.Cross(Vector3.up, f);
                            float depth = Mathf.Abs(f.x) > .5f ? room.extents.x : room.extents.z;
                            float width = Mathf.Abs(f.x) > .5f ? room.extents.z : room.extents.x;
                            bool port = false;
                            for (int j = 0; j < edges.GetLength(0); ++j)
                            {
                                int other = edges[j,0] == roomIndex ? edges[j,1] : edges[j,1] == roomIndex ? edges[j,0] : -1;
                                if (other >= 0 && Vector3.Dot((Rooms[other].center - room.center).normalized, f) > .99f)
                                    port = true;
                            }
                            var at = room.center + f * depth;
                            if (port)
                            {
                                CaveRockApron(at, f, h, -width-.08f, -1.53f, roomIndex, side * 2);
                                CaveRockApron(at, f, h, 1.53f, width+.08f, roomIndex, side * 2 + 1);
                            }
                            else
                            {
                                CaveRockApron(at, f, h, -width-.08f, width+.08f, roomIndex, side * 2);
                                int detailSide = roomIndex == 2 ? 1 : roomIndex == 3 || roomIndex == 4 ? 0 : roomIndex == 5 ? 3 : -1;
                                if (side == detailSide) CaveBankDetails(at, f, h, roomIndex);
                            }
                        }
                    });
                }

                // Separate undercroft per corridor; original floor and doorway remain exactly where they were.
                for (int i = 0; i < edges.GetLength(0); i++)
                {
                    int j = i;
                    var a = Rooms[edges[i, 0]];
                    var b = Rooms[edges[i, 1]];
                    var f = (b.center - a.center).normalized;
                    var h = Vector3.Cross(Vector3.up, f);
                    float ea = Mathf.Abs(f.x) > .5f ? a.extents.x : a.extents.z;
                    float eb = Mathf.Abs(f.x) > .5f ? b.extents.x : b.extents.z;
                    var x = a.center + f * ea;
                    var y = b.center - f * eb;
                    var mid = (x+y)*.5f;
                    float half = Vector3.Distance(x,y)*.5f+.18f;
                    CaveContinuityGroup(view, $"Cave continuity - passage {edges[j,0]}-{edges[j,1]}", () =>
                    {
                        CaveRockApron(mid+h*1.41f,h,f,-half,half,8+j,0);
                        CaveRockApron(mid-h*1.41f,-h,-f,-half,half,8+j,1);
                    });
                }
            }

            void CaveContinuityGroup(RedesignView view, string label, Action emit)
            {
                var old = _activeChunks;
                var patches = new Dictionary<Vector2Int, Chunk>();
                _activeChunks = patches;
                try { emit(); }
                finally { _activeChunks = old; }
                var merged = new Chunk();
                foreach (var patch in patches.Values) {
                    merged.V.AddRange(patch.V);
                    merged.C.AddRange(patch.C);
                    merged.N.AddRange(patch.N);
                }
                if (merged.V.Count == 0) return;
                var mesh = CreateVisualMesh(merged,label);
                var node = new GameObject(label);
                node.transform.SetParent(_host,false);
                node.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = node.AddComponent<MeshRenderer>();
                r.sharedMaterial = _mountedSurface != null ? _mountedSurface.Atmosphere : _material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (_mountedSurface != null) _mountedSurface.ApplyShaderState(r);
                else { BindAtlas(r); BindReferenceGrotto(r); }
                view.Meshes.Add(mesh);
                view.Triangles += merged.V.Count/3;
            }

            void CaveRockApron(Vector3 at, Vector3 outward, Vector3 along, float lo, float hi, int owner, int side)
            {
                int cells = Mathf.Max(2,Mathf.CeilToInt((hi-lo)/1.35f));
                var wet = new Color(.22f,.33f,.29f);
                var moss = new Color(.35f,.48f,.30f);
                var bedrock = new Color(.17f,.27f,.26f);
                Vector3 Point(int i,int band)
                {
                    float t = Mathf.Lerp(lo,hi,i/(float)cells);
                    float wave = .5f+.5f*Mathf.Sin(3.21f+t*1.72f+owner*.53f+side*.61f);
                    float cross = .5f+.5f*Mathf.Cos(2.4f+t*2.7f+owner*.71f);
                    if (band==0) return at+along*t-outward*.16f+Vector3.down*.11f;
                    if (band==1) return at+along*(t+.09f*Mathf.Sin(t*3.4f))+outward*(.42f+.63f*wave)+Vector3.down*(.44f+.32f*cross);
                    if (band==2) return at+along*(t+.15f*Mathf.Sin(t*2.8f))+outward*(.73f+.58f*cross)+Vector3.down*(1.1f+.67f*wave);
                    return at+along*t+outward*(1.30f+wave*.54f)+Vector3.down*(3.25f+cross*.36f);
                }
                for(int i=0;i<cells;i++)
                for(int band=0;band<3;band++)
                {
                    var a = Point(i,band);
                    var b = Point(i+1,band);
                    var c = Point(i+1,band+1);
                    var d = Point(i,band+1);
                    var v = (i*.41f+owner*.33f+side*.19f);
                    var tint = band==0 ? Color.Lerp(wet,moss,.32f+.22f*Mathf.Sin(v*3f)) :
                        band==1 ? Color.Lerp(wet,bedrock,.31f+.22f*Mathf.Sin(v*4f)) : bedrock*.80f;
                    // Upper rim faces slope up and out toward the player instead of showing an underside.
                    if(Vector3.Dot(Vector3.Cross(b-a,c-a),outward+Vector3.up)<0)
                        CaveWater(a,d,c,b,tint,.111f);
                    else
                        CaveWater(a,b,c,d,tint,.111f);
                }
            }

            // Low polygon cap clusters and visible trailing roots are welded into the same
            // local bank mesh. Never place them at an open edge or replace the original water.
            void CaveBankDetails(Vector3 at, Vector3 outward, Vector3 along, int room)
            {
                var bark = new Color(.22f,.16f,.12f);
                var patina = new Color(.29f,.30f,.19f);
                Vector3 Point(float across, float outwards, float y)
                    => at + along*across+outward*outwards+Vector3.up*y;

                for (int root = 0; root < 3; root++)
                {
                    float x = .47f+root*.15f;
                    var a = Point(x,.02f,-.08f);
                    var b = Point(x+.13f,.61f,-.37f-root*.034f);
                    var c = Point(x-.12f,1.10f,-.77f-root*.11f);
                    var d = Point(x+.17f,1.40f,-1.15f-root*.12f);
                    RootSegment(a,b,.074f,.059f);
                    RootSegment(b,c,.059f,.035f);
                    RootSegment(c,d,.035f,.008f);
                    if (root!=1) RootSegment(b,Point(x+.39f,1.08f,-.68f),.037f,.009f);
                }

                float bx = room%2 == 0 ? -1.24f : -1.68f;
                Cap(Point(bx,.62f,-.32f),.29f,.18f);
                Cap(Point(bx-.29f,.82f,-.45f),.21f,.15f);
                if (room==2 || room==4) Cap(Point(bx+.27f,.80f,-.44f),.16f,.11f);

                void RootSegment(Vector3 start,Vector3 end,float r0,float r1)
                {
                    var n=(end-start).normalized;
                    var u=Vector3.Cross(n,along).normalized;
                    var v=Vector3.Cross(n,u);
                    const int sides=5;
                    for(int i=0;i<sides;i++)
                    {
                        Vector3 Ring(int j) {
                            float a=j*Mathf.PI*2f/sides; return u*Mathf.Cos(a)+v*Mathf.Sin(a);
                        }
                        var r=Ring(i);
                        var q=Ring(i+1);
                        CaveWater(start+r*r0,start+q*r0,end+q*r1,end+r*r1,i%3==0?patina:bark,.111f);
                    }
                }
                void Cap(Vector3 ground,float h,float w)
                {
                    Vector3 P(float theta,float radius,float height) {
                        float a=theta*Mathf.PI*2;
                        return ground+new Vector3(Mathf.Cos(a)*radius,height,Mathf.Sin(a)*radius*.84f);
                    }
                    Color Tint(float level) => new Color(.31f,.70f,level);
                    Vector3 Stalk(float u,float v) => P(u,.22f*w*(1f-.22f*v),h*.83f*v);
                    Vector3 Gills(float u,float v) => P(u,w*(.16f+.84f*v),h*(.78f-.10f*v));
                    Vector3 Dome(float u,float v) => P(1-u,w*Mathf.Cos(.5f*Mathf.PI*v),h*(.68f+.32f*Mathf.Sin(.5f*Mathf.PI*v)));
                    CaveSkin(Stalk,9,1,p=>Tint(Mathf.Clamp01((p.y-ground.y)/h)),PilotFungus);
                    CaveSkin(Gills,9,1,p=>Tint(.81f),PilotFungus);
                    CaveSkin(Dome,9,2,p=>Tint(.96f),PilotFungus);
                }
            }

            void ReplaceCavePassageArches(RedesignView view)
            {
                var old = new List<MeshRenderer>(6);
                foreach(var rr in _world.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if(rr.name!="AncientStoneArch_Module" ||
                        rr.transform.parent?.name!="MossyAncientArchFragment" ||
                        rr.transform.IsChildOf(_host) || !rr.enabled ||
                        rr.sharedMaterials.Length!=1 || !rr.sharedMaterial ||
                        rr.GetComponent<Collider>() || rr.HasPropertyBlock() ||
                        !rr.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh)
                        continue;
                    old.Add(rr);
                }
                if(old.Count!=6)
                {
                    // Older generated fallback: reuse only identified intact decorative
                    // pairs of jambs, without attaching collision to random stone props.
                    foreach(var reference in _world.GetComponentsInChildren<Transform>(false))
                    {
                        if(reference.name!="MossyAncientArchFragment" || reference.IsChildOf(_host)) continue;
                        var authored=reference.Find("AncientStoneArch_Module");
                        if(authored!=null && authored.TryGetComponent<MeshRenderer>(out var existing) &&
                           existing.enabled && !view.Hidden.Contains(existing) && !authored.GetComponent<Collider>())
                        {
                            AddArchPierPair(view, "Cave original " + reference.parent.name,
                                _host.worldToLocalMatrix*authored.localToWorldMatrix,1.410f,1.872f,0f,1.70f,.245f);
                            continue;
                        }
                        int stoneCount=0;
                        foreach(Transform stone in reference)
                            if(stone.name=="AncientStone" && stone.TryGetComponent<MeshRenderer>(out var render) &&
                               render.enabled && !view.Hidden.Contains(render) && !stone.GetComponent<Collider>()) stoneCount++;
                        if(stoneCount!=19) continue;
                        AddArchPierPair(view, "Cave source " + reference.parent.name,
                            _host.worldToLocalMatrix*reference.localToWorldMatrix,1.409f,1.889f,0f,1.70f,.266f);
                    }
                    return;
                }
                // Mesh is shared by all six instances; each has the material of its own saved module.
                // Its U-shaped outer and inner contours are closed at both feet, not just projected from the front.
                var mesh=BuildContinuousCaveArch();
                view.Meshes.Add(mesh);
                foreach(var source in old)
                {
                    var node = new GameObject("Cave - continuous stone arch");
                    node.transform.SetParent(_host,false);
                    node.transform.SetPositionAndRotation(source.transform.position,source.transform.rotation);
                    node.transform.localScale=source.transform.lossyScale;
                    node.layer=source.gameObject.layer;
                    node.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var rr = node.AddComponent<MeshRenderer>();
                    // Render the preserved continuous arch in the same local limestone as
                    // the new tunnel shell, without changing its mesh envelope or pier colliders.
                    if(_mountedSurface!=null)
                    {
                        rr.sharedMaterial=_mountedSurface.Atmosphere;
                        var bounds=rr.bounds;
                        var box=new Vector4(bounds.center.x,bounds.center.z,
                            Mathf.Max(.65f,bounds.extents.x+.20f),Mathf.Max(.65f,bounds.extents.z+.20f));
                        _mountedSurface.ApplyShaderState(rr,Vector4.zero,box,null,0,-1);
                    }
                    else
                    {
                        rr.sharedMaterial=source.sharedMaterial;
                        if(rr.sharedMaterial!=null&&rr.sharedMaterial.HasProperty("_BaseColor"))
                        {
                            var tint=new MaterialPropertyBlock();
                            tint.SetColor("_BaseColor",new Color(.83f,.74f,.60f,1f));
                            rr.SetPropertyBlock(tint);
                        }
                    }
                    rr.shadowCastingMode = source.shadowCastingMode;
                    rr.receiveShadows = source.receiveShadows;
                    rr.lightProbeUsage = source.lightProbeUsage;
                    rr.reflectionProbeUsage = source.reflectionProbeUsage;
                    rr.renderingLayerMask = source.renderingLayerMask;
                    rr.allowOcclusionWhenDynamic = source.allowOcclusionWhenDynamic;
                    AddArchPierPair(view, "Cave " + source.transform.parent.parent.name,
                        _host.worldToLocalMatrix*node.transform.localToWorldMatrix,1.410f,1.872f,0f,1.70f,.245f);
                    if(!view.Hidden.Contains(source)) view.Hidden.Add(source);
                    view.Triangles += (int)mesh.GetIndexCount(0)/3;
                }
            }

            static Mesh BuildContinuousCaveArch()
            {
                const int bands = 20;
                const float spring = 1.70f;
                var inner = new List<Vector2>(42);
                var outer = new List<Vector2>(42);
                var depth = new List<float>(42);
                void Add(float xi,float yi,float xo,float yo,float dz)
                {
                    inner.Add(new Vector2(xi,yi)); outer.Add(new Vector2(xo,yo)); depth.Add(dz);
                }
                Add(-1.40f,-.21f,-1.96f,-.21f,.347f);
                Add(-1.40f,.13f,-1.96f,.13f,.347f);
                for(int i=0;i<4;i++) {
                    float y=.17f+i*.41f;
                    Add(-1.40f,y,-1.902f-.022f*Mathf.Sin(i*2.3f),y,.264f+.019f*Mathf.Cos(i*2.2f));
                }
                for(int i=0;i<=bands;i++)
                {
                    float a = Mathf.PI * (1f-i/(float)bands);
                    float c = Mathf.Cos(a), s = Mathf.Sin(a);
                    float outside = 1.912f+.037f*Mathf.Sin(a*11.3f)+.022f*Mathf.Sin(a*31.7f);
                    float z = .277f+.018f*Mathf.Cos(a*23.8f);
                    Add(1.40f*c,spring+1.40f*s,outside*c,spring+outside*s,z);
                }
                for(int i=3;i>=0;i--) {
                    float y=.17f+i*.41f;
                    Add(1.40f,y,1.902f+.024f*Mathf.Sin(i*2.3f+2.7f),y,.264f+.016f*Mathf.Cos(i*2.2f+1.8f));
                }
                Add(1.40f,.13f,1.96f,.13f,.347f);
                Add(1.40f,-.21f,1.96f,-.21f,.347f);
                var v=new List<Vector3>(640);
                var uv=new List<Vector2>(640);
                var colors=new List<Color>(640);
                var t=new List<int>(960);
                Vector3 Pt(Vector2 p,int i,int side) => new Vector3(p.x,p.y,depth[i]*side);
                void QuadFace(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 desired)
                {
                    bool flip=Vector3.Dot(Vector3.Cross(b-a,c-a),desired)<0;
                    int n=v.Count;
                    v.Add(a);v.Add(b);v.Add(c);v.Add(d);
                    float shade=.86f+.075f*Mathf.Sin((a.y+b.y+c.y+d.y)*2.1f+(a.x+b.x+c.x+d.x)*1.3f);
                    var ink=new Color(shade,shade*.94f,shade*.80f,.1305f);
                    for(int i=0;i<4;i++) colors.Add(ink);
                    bool alongDepth=Mathf.Abs(desired.z)<.5f;
                    Vector2 Tex(Vector3 p) => alongDepth ? new Vector2((p.x+p.y)*.52f,p.z*.54f)
                        : new Vector2(p.x*.51f,p.y*.53f);
                    uv.Add(Tex(a));uv.Add(Tex(b));uv.Add(Tex(c));uv.Add(Tex(d));
                    if(flip) {t.Add(n);t.Add(n+2);t.Add(n+1);t.Add(n);t.Add(n+3);t.Add(n+2);}
                    else {t.Add(n);t.Add(n+1);t.Add(n+2);t.Add(n);t.Add(n+2);t.Add(n+3);}
                }
                for(int i=1;i<inner.Count;i++)
                {
                    int j=i-1;
                    var aim=(outer[j]+outer[i]-inner[j]-inner[i]).normalized;
                    var od = new Vector3(aim.x,aim.y,0);
                    foreach(int s in new[]{-1,1})
                        QuadFace(Pt(inner[j],j,s),Pt(outer[j],j,s),Pt(outer[i],i,s),Pt(inner[i],i,s),Vector3.forward*s);
                    QuadFace(Pt(outer[j],j,-1),Pt(outer[j],j,1),Pt(outer[i],i,1),Pt(outer[i],i,-1),od);
                    QuadFace(Pt(inner[j],j,1),Pt(inner[j],j,-1),Pt(inner[i],i,-1),Pt(inner[i],i,1),-od);
                }
                foreach(int i in new[]{0,inner.Count-1})
                    QuadFace(Pt(inner[i],i,-1),Pt(outer[i],i,-1),Pt(outer[i],i,1),Pt(inner[i],i,1),Vector3.down);
                var m=new Mesh {name="Cave continuous stone arch - one visual mesh"};
                m.SetVertices(v);m.SetUVs(0,uv);m.SetColors(colors);m.SetTriangles(t,0);
                m.RecalculateNormals();m.RecalculateTangents();m.RecalculateBounds();
                return m;
            }
        }
    }
}
