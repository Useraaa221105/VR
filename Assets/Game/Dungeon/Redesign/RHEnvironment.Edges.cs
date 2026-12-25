using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            bool _searchedFortressEdge;
            FortressEdgeProfile _fortressEdge;
            FortressEdgeProfile GetFortressEdge()
            {
                if (!_searchedFortressEdge)
                {
                    _searchedFortressEdge = true;
                    _fortressEdge = Resources.Load<FortressEdgeProfile>(FortressEdgeProfile.ResourceKey);
                }
                return _fortressEdge;
            }

            struct EdgeSpan
            {
                internal Vector3 A, B, Out;
                internal float Size => (B - A).magnitude;
            }

            // All points are sampled from the original blocking collider (not from visual
            // room rectangles). The collider stays at its exact original height and shape.
            bool Naturalize(MeshFilter filter, int floor, RedesignView view,
                List<PreparedFortressNear.EdgeSample> nearSamples = null, bool probeOnly = false, bool authorFlatFloor = false)
            {
                var col = filter.GetComponent<Collider>();
                if (col == null || !col.enabled || col.isTrigger) return false;
                var owner = filter.transform.parent;
                if (owner == null) return false;

                var anchor = owner.position;
                var bounds = col.bounds;
                if (floor <= 2) anchor = filter.transform.TransformPoint(new Vector3(filter.sharedMesh.bounds.center.x, 0, filter.sharedMesh.bounds.center.z));
                anchor.y = _world.position.y + .32f;
                if (floor >= 3 && owner == _world) anchor = _world.position + Vector3.up * .32f;
                // F4 entrance walls belong to their own street rig. Keep the doorway and
                // only work on the visible, solid sections outside the approach.
                if (floor == 4 && filter.name == "Завал входного спуска")
                    anchor = _world.TransformPoint(new Vector3(0, .32f, -22.3f));

                var raw = new List<EdgeSpan>();
                if (floor <= 2 || col is MeshCollider)
                {
                    const int count = 144;
                    var hits = new Vector3[count];
                    var hit = new bool[count];
                    float max = Mathf.Max(bounds.size.x, bounds.size.z) * .84f + 2.8f;
                    for (int i = 0; i < count; i++)
                    {
                        float theta = (i + .37f) * Mathf.PI * 2f / count;
                        var dir = new Vector3(Mathf.Cos(theta), 0, Mathf.Sin(theta));
                        if (!col.Raycast(new Ray(anchor, dir), out var h, max)) continue;
                        hits[i] = h.point;
                        hit[i] = true;
                    }
                    for (int i = 0; i < count; i++)
                    {
                        int n = (i + 1) % count;
                        if (!hit[i] || !hit[n]) continue;
                        var seg = hits[n] - hits[i];
                        float len = seg.magnitude;
                        if (len < .035f || len > 1.28f) continue; // doorway, end-cap or corner discontinuity
                        var toward = ((hits[n] + hits[i]) * .5f - anchor).normalized;
                        var normal = Vector3.Cross(seg, Vector3.up).normalized;
                        if (Vector3.Dot(normal, toward) < 0) normal = -normal;
                        if (Mathf.Abs(Vector3.Dot(normal, toward)) < .36f) continue;
                        // Do not connect across a recess or a very narrow door that fell between rays.
                        if (!col.Raycast(new Ray(anchor, toward), out var centre, max) ||
                            (centre.point - (hits[n] + hits[i]) * .5f).sqrMagnitude > .16f) continue;
                        raw.Add(new EdgeSpan { A = hits[i], B = hits[n], Out = normal });
                    }
                    MergeInOrder(raw);
                }
                else if (col is BoxCollider box)
                {
                    var reference = filter.transform.InverseTransformPoint(anchor) - box.center;
                    var scale = filter.transform.lossyScale;
                    var localSize = box.size;
                    bool faceX = Mathf.Abs(localSize.x * scale.x) < Mathf.Abs(localSize.z * scale.z);
                    var axis = faceX ? Vector3.right : Vector3.forward;
                    var tangent = faceX ? Vector3.forward : Vector3.right;
                    float halfWidth = (faceX ? localSize.x : localSize.z) * .5f;
                    float halfLength = (faceX ? localSize.z : localSize.x) * .5f;
                    var face = box.center + axis * halfWidth * (Vector3.Dot(reference, axis) >= 0 ? 1 : -1);
                    var a = filter.transform.TransformPoint(face - tangent * halfLength);
                    var b = filter.transform.TransformPoint(face + tangent * halfLength);
                    a.y = b.y = anchor.y;
                    var n = Vector3.ProjectOnPlane(filter.transform.TransformPoint(box.center) - (a+b)*.5f, Vector3.up).normalized;
                    if (n.sqrMagnitude > .5f) raw.Add(new EdgeSpan { A = a, B = b, Out = n });
                }
                if (raw.Count == 0) return false;
                float used = 0;
                foreach (var span in raw) used += span.Size;
                if (used < .48f) return false;
                var edge = floor == 3 ? GetFortressEdge() : null;

                foreach (var span in raw)
                {
                    float len = span.Size;
                    if (len < .05f) continue;
                    int sections = Mathf.Max(1, Mathf.CeilToInt(len / (edge != null ? edge.SegmentLength : 1.85f)));
                    for (int j = 0; j < sections; j++)
                    {
                        var a = Vector3.Lerp(span.A, span.B, j/(float)sections);
                        var b = Vector3.Lerp(span.A, span.B, (j+1)/(float)sections);
                        var pa = a; var pb = b;
                        a.y = authorFlatFloor && floor==3 ? _world.position.y : FloorY(a, span.Out);
                        b.y = authorFlatFloor && floor==3 ? _world.position.y : FloorY(b, span.Out);
                        a = _world.InverseTransformPoint(a);
                        b = _world.InverseTransformPoint(b);
                        var outward = _world.InverseTransformDirection(span.Out).normalized;
                        var local = (a+b) * .5f;
                        int seed = Mathf.RoundToInt(local.x * 113) * 31 + Mathf.RoundToInt(local.z * 131) * 151 + floor * 6553;
                        if (nearSamples != null)
                            nearSamples.Add(new PreparedFortressNear.EdgeSample {
                                A=a, B=b, Out=outward, Length=Vector3.Distance(pa,pb), Seed=seed
                            });
                        // Probe exactly the old solid-span and FloorY decisions, but
                        // do not emit any geometry or change the live view until
                        // a complete prepared passage has passed every guard.
                        if (probeOnly) continue;
                        view.EdgeProbePoints.Add(_world.TransformPoint(local));
                        view.EdgeProbeNormals.Add(span.Out);
                        view.EdgeLength += Vector3.Distance(pa, pb);

                        if(floor==1) { if(OpenFirstFloor) { CaveRim(a,b,outward);continue; } if(filter.name=="OrganicRockWalls" && IsLakeSection(_world.InverseTransformPoint(owner.position)+Vector3.forward*2f)) CaveRim(a,b,outward); continue; }
                        var tone = floor == 1 ? new Color(.125f, .196f, .154f) : floor == 2 ? new Color(.27f, .235f, .146f) :
                            floor == 3 ? (edge != null ? edge.Stone : new Color(.216f, .192f, .168f)) : new Color(.195f, .136f, .108f);
                        var y = (a+b)*.5f;
                        var kindWas = _surfaceStyle;
                        _surfaceStyle = floor <= 2 ? 2 : floor == 3 ? 4 : 1;
                        MakeSkirt(a, b, outward, tone, floor,edge);
                        if (len / sections >= .45f)
                        {
                            if (floor <= 2) NatureEdge(this, floor, a, b, outward, tone, seed);
                            else if (edge == null || edge.Trim) UrbanEdge(this, floor, a, b, outward, tone, seed);
                        }
                        else {
                            var lip = outward*.075f; var heel = outward*.27f; var up = Vector3.up*.54f;
                            Quad(a+lip-Vector3.up*.12f,b+lip-Vector3.up*.12f,b+lip+up,a+lip+up,tone);
                            Quad(a+lip+up,b+lip+up,b+heel+Vector3.up*.27f,a+heel+Vector3.up*.27f,tone*.91f);
                        }
                        _surfaceStyle = kindWas;
                    }
                }
                return true;
            }

            static void MergeInOrder(List<EdgeSpan> spans)
            {
                for (int i = 1; i < spans.Count; )
                {
                    var a = spans[i - 1]; var b = spans[i];
                    var wa = (a.B - a.A).normalized; var wb = (b.B - b.A).normalized;
                    if ((a.B - b.A).sqrMagnitude < .008f && Vector3.Dot(wa, wb) > .965f &&
                        Vector3.Dot(a.Out, b.Out) > .94f && (b.B-a.A).sqrMagnitude < 3.7f)
                    {
                        var len = a.Size;
                        a.B = b.B;
                        a.Out = (a.Out*len + b.Out*b.Size).normalized;
                        spans[i - 1] = a; spans.RemoveAt(i);
                    }
                    else i++;
                }
            }

            float FloorY(Vector3 p, Vector3 outward)
            {
                var from = p - outward*.22f;
                from.y = _world.position.y + 1.16f;
                if (Physics.Raycast(from, Vector3.down, out var h, 2.15f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                    Mathf.Abs(h.point.y - _world.position.y) < .85f && h.normal.y > .5f &&
                    h.collider.attachedRigidbody == null && h.collider.GetComponentInParent<Monster>() == null)
                    return h.point.y;
                return _world.position.y;
            }

            void MakeSkirt(Vector3 a, Vector3 b, Vector3 forw, Color tone, int floor, FortressEdgeProfile edge)
            {
                float Width(Vector3 p) => (edge != null ? edge.Width : .28f) + (edge != null ? edge.Variation : .23f) * Mathf.PerlinNoise(19+p.x*.91f, 13+p.z*.79f);
                Vector3 Inner(Vector3 p) => p - forw*Width(p)*.44f + Vector3.up*.012f;
                Vector3 Lip(Vector3 p) => p + forw*.115f + Vector3.up*(.035f + .07f*Mathf.PerlinNoise(25+p.x, 12+p.z));
                Vector3 Bank(Vector3 p) => p + forw*(floor == 4 ? .39f : .64f + Width(p)*.51f) - Vector3.up*.18f;
                Vector3 Toe(Vector3 p) => p + forw*(floor == 4 ? .56f : 1.05f + Width(p)*.88f) - Vector3.up*(floor == 3 ? (edge != null ? edge.Drop : 1.17f) : .48f+Width(p)*.51f);
                var c = (a+b)*.5f;
                var light = tone * (.83f + .33f*Mathf.PerlinNoise(c.x*.54f+11,c.z*.5f+4));
                Quad(Inner(a), Inner(b), Lip(b), Lip(a), light*.82f);
                Quad(Lip(a), Lip(b), Bank(b), Bank(a), light);
                Quad(Bank(a), Bank(b), Toe(b), Toe(a), light*.65f);
            }

            void FortressFoundation(Bounds room, int index)
            {
                Rock(room.center + Vector3.down * 3.25f, new Vector3(room.size.x + 6.1f, 5.9f, room.size.z + 6.1f),
                    new Color(.183f,.163f,.146f), 9804 + index * 71 + 9);
            }

            internal void IntegrateTerrain(int floor)
            {
                // The lake overlaps below the original playable shell; its own shelves replace
                // the large disconnected foundations on the first floor only.
                if(floor==1)return;
                int saved = _surfaceStyle; _surfaceStyle = floor <= 2 ? 2 : 1;
                var soil = floor == 1 ? new Color(.108f,.159f,.132f) : floor == 2 ? new Color(.181f,.217f,.119f) :
                    floor == 3 ? new Color(.183f,.163f,.146f) : new Color(.147f,.107f,.101f);
                for(int i=0; i<Rooms.Length; i++)
                {
                    var r = Rooms[i];
                    // Buried foundations connect each playable platform to its surroundings.
                    // Never raise new geometry above the existing floor.
                    if (floor == 3)
                    {
                        // RepairFortressContinuity supplies the same closed apron and bedrock for both saved and fallback rooms.
                        continue;
                    }
                    var lower = r.center + Vector3.down*1.91f;
                    Rock(lower, new Vector3(r.size.x+6.1f, 3.5f, r.size.z+6.1f), soil, 9804+i*71+floor*3);
                }
                _surfaceStyle = saved;
            }
        }
    }
}