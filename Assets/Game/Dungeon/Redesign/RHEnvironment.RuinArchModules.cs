using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Podz
{
    internal static partial class RHEnvironment
    {
        internal sealed partial class Backdrop
        {
            sealed class RuinArchTriangle
            {
                internal Vector3 A, B, C;
                internal int Arch;
                internal bool Seen;
            }

            // Match generated geometry rather than a bounding box: plants, bridge shoulders and
            // any other masonry within the same spatial bounds must survive the extraction.
            const float RuinArchMatchDistance = .0019f;
            static Vector3Int RuinArchCell(Vector3 center) => new Vector3Int(
                Mathf.FloorToInt(center.x * 64f), Mathf.FloorToInt(center.y * 64f), Mathf.FloorToInt(center.z * 64f));
            static bool SameRuinTriangle(RuinArchTriangle t, Vector3 a, Vector3 b, Vector3 c)
            {
                const float sq = RuinArchMatchDistance * RuinArchMatchDistance;
                bool Near(Vector3 x, Vector3 y) => (x - y).sqrMagnitude <= sq;
                return (Near(a,t.A) && (Near(b,t.B) && Near(c,t.C) || Near(b,t.C) && Near(c,t.B))) ||
                       (Near(a,t.B) && (Near(b,t.A) && Near(c,t.C) || Near(b,t.C) && Near(c,t.A))) ||
                       (Near(a,t.C) && (Near(b,t.A) && Near(c,t.B) || Near(b,t.B) && Near(c,t.A)));
            }

            // Authored Floor_02 carries the old crowns in room surface meshes, but the
            // old facing blocks are mounted from AtlasProps. Legacy mode can contain
            // both in generated chunks. Replace only after both sources are accounted for.
            HashSet<MeshFilter> ReplaceRuinArches(RedesignView view, List<MeshFilter>[] groups)
            {
                var ready = new HashSet<MeshFilter>();
                var arches = new List<MeshFilter>(16);
                var room = new List<int>(16);
                for (int i=0;i<groups.Length;i++)
                {
                    if (groups[i] == null) continue;
                    foreach (var filter in groups[i]) { arches.Add(filter); room.Add(i); }
                }
                if (arches.Count == 0) return ready;
                if(TryMountRuinsArchTrims(view,arches,room,ready))return ready;
#if UNITY_EDITOR
                bool capturePrepared=PreparedRuinsArchTrims.CaptureRequested;
                var preparedInputs=capturePrepared?GetRuinsArchInputs(arches,room):null;
                if(capturePrepared&&preparedInputs==null)
                    Debug.LogWarning("[Prepared F2 arch trims] capture refused: nonempty live chunks or missing authored surface/props; original algorithm retained.");
#endif
                var cells = new Dictionary<Vector3Int, List<RuinArchTriangle>>();
                var spans = new Bounds[arches.Count];
                var expected = new List<RuinArchTriangle>[arches.Count];
                var prior = _activeChunks;
                var props = _authoredProps;
                var capture = _captureProps;
                try
                {
                    _authoredProps = null; // reproduce prior art without appending it to the live layer
                    _captureProps = false;
                    for (int n=0;n<arches.Count;n++)
                    {
                        _activeChunks = new Dictionary<Vector2Int, Chunk>();
                        expected[n] = new List<RuinArchTriangle>();
                        if (!RebuildRuinArch(arches[n])) continue;
                        foreach (var chunk in _activeChunks.Values)
                        for (int i=0;i+2<chunk.V.Count;i+=3)
                        {
                            var t = new RuinArchTriangle {
                                A=chunk.V[i], B=chunk.V[i+1], C=chunk.V[i+2], Arch=n
                            };
                            if (expected[n].Count == 0) spans[n] = new Bounds(t.A, Vector3.zero);
                            spans[n].Encapsulate(t.A); spans[n].Encapsulate(t.B); spans[n].Encapsulate(t.C);
                            expected[n].Add(t);
                            var cell = RuinArchCell((t.A+t.B+t.C)/3f);
                            if (!cells.TryGetValue(cell,out var list)) cells.Add(cell,list=new List<RuinArchTriangle>());
                            list.Add(t);
                        }
                        spans[n].Expand(RuinArchMatchDistance*4f);
                    }
                }
                finally
                {
                    _activeChunks = prior;
                    _authoredProps = props;
                    _captureProps = capture;
                }

                var coarse = new HashSet<Vector3Int>();
                foreach (var b in spans)
                {
                    if(b.size==Vector3.zero) continue;
                    var lo = Vector3Int.FloorToInt(b.min);
                    var hi = Vector3Int.FloorToInt(b.max);
                    for(int x=lo.x;x<=hi.x;x++)
                    for(int y=lo.y;y<=hi.y;y++)
                    for(int z=lo.z;z<=hi.z;z++) coarse.Add(new Vector3Int(x,y,z));
                }
                int Find(Vector3 a, Vector3 b, Vector3 c)
                {
                    var center=(a+b+c)/3f;
                    if (!coarse.Contains(Vector3Int.FloorToInt(center))) return -1;
                    var lo = RuinArchCell(center-Vector3.one*RuinArchMatchDistance);
                    var hi = RuinArchCell(center+Vector3.one*RuinArchMatchDistance);
                    int owner=-1;
                    for (int x=lo.x;x<=hi.x;x++)
                    for (int y=lo.y;y<=hi.y;y++)
                    for (int z=lo.z;z<=hi.z;z++)
                    {
                        if (!cells.TryGetValue(new Vector3Int(x,y,z),out var list)) continue;
                        foreach(var t in list)
                        {
                            if (!SameRuinTriangle(t,a,b,c)) continue;
                            t.Seen=true;
                            owner=t.Arch;
                        }
                    }
                    return owner;
                }

                var chunkHits = new Dictionary<Vector2Int, List<(int triangle,int arch)>>();
                foreach (var kv in _chunks)
                {
                    var ch=kv.Value;
                    for (int i=0;i+2<ch.V.Count;i+=3)
                    {
                        int n=Find(ch.V[i],ch.V[i+1],ch.V[i+2]);
                        if (n<0) continue;
                        if (!chunkHits.TryGetValue(kv.Key,out var hits)) chunkHits.Add(kv.Key,hits=new List<(int,int)>());
                        hits.Add((i,n));
                    }
                }
                var surfaceHits = new List<(MeshFilter filter, int[] indices, List<(int triangle,int arch)> hits, bool prepared)>();
                if (_mountedSurface!=null)
                {
                    var local=_world.worldToLocalMatrix;
                    // Both the saved surface crowns and the prepared AtlasProps facings
                    // use the same atlas material and floor-local triangle match. Scan
                    // the actual mounted instance only: never edit the source prefab.
                    void Scan(MeshFilter[] filters, bool prepared)
                    {
                        foreach (var filter in filters)
                        {
                            var mesh=filter.sharedMesh;
                            if (mesh==null || !mesh.isReadable || mesh.subMeshCount!=1 || mesh.GetTopology(0)!=MeshTopology.Triangles ||
                                !filter.TryGetComponent<MeshRenderer>(out var r) || !r.enabled ||
                                r.sharedMaterial!=_mountedSurface.Atmosphere) continue;
                            var xf=local*filter.transform.localToWorldMatrix;
                            var bound=mesh.bounds;
                            var world=new Bounds(xf.MultiplyPoint3x4(bound.center),Vector3.zero);
                            for (int i=0;i<8;i++)
                                world.Encapsulate(xf.MultiplyPoint3x4(bound.center+Vector3.Scale(bound.extents,
                                    new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))));
                            bool relevant=false;
                            foreach (var span in spans)
                                if (span.Intersects(world)) { relevant=true; break; }
                            if (!relevant) continue;
                            var v=mesh.vertices;
                            for (int i=0;i<v.Length;i++) v[i]=xf.MultiplyPoint3x4(v[i]);
                            var ids=mesh.GetIndices(0);
                            List<(int triangle,int arch)> hits=null;
                            for (int i=0;i+2<ids.Length;i+=3)
                            {
                                int n=Find(v[ids[i]],v[ids[i+1]],v[ids[i+2]]);
                                if (n<0) continue;
                                (hits??=new List<(int,int)>()).Add((i,n));
                            }
                            if (hits!=null) surfaceHits.Add((filter,ids,hits,prepared));
                        }
                    }
                    Scan(_mountedSurface.GetComponentsInChildren<MeshFilter>(false), false);
                    if (_level==2)
                    {
                        string preparedName="Prepared atlas props "+PreparedAtlasProps.Id(2,false);
                        foreach (Transform child in _host)
                            if (child.name==preparedName && child.gameObject.activeSelf &&
                                child.TryGetComponent<PreparedAtlasProps>(out _))
                                Scan(child.GetComponentsInChildren<MeshFilter>(false),true);
                    }
                }

                var use = new bool[arches.Count];
                var missing = new List<string>();
                for (int n=0;n<arches.Count;n++)
                {
                    int hit=0;
                    foreach(var tri in expected[n]) if(tri.Seen) hit++;
                    use[n]=hit>0 && hit==expected[n].Count;
                    if (!use[n]) missing.Add($"{room[n]:00}:{n:00} {hit}/{expected[n].Count}");
                }

                foreach(var kv in chunkHits)
                {
                    var ch=_chunks[kv.Key];
                    var remove=new HashSet<int>();
                    foreach(var old in kv.Value) if(use[old.arch]) remove.Add(old.triangle);
                    if (remove.Count==0) continue;
                    int j=0;
                    for(int i=0;i<ch.V.Count;i++)
                    {
                        if(remove.Contains(i-i%3)) continue;
                        if(j!=i) {
                            ch.V[j]=ch.V[i]; ch.N[j]=ch.N[i]; ch.C[j]=ch.C[i];
                            if(ch.U!=null) ch.U[j]=ch.U[i];
                        }
                        j++;
                    }
                    ch.V.RemoveRange(j,ch.V.Count-j); ch.N.RemoveRange(j,ch.N.Count-j);
                    ch.C.RemoveRange(j,ch.C.Count-j);
                    if(ch.U!=null) ch.U.RemoveRange(j,ch.U.Count-j);
                }
                int preparedRemoved=0, preparedCompactedVertices=0, preparedRetainedUnusedVertices=0;
                foreach(var item in surfaceHits)
                {
                    var remove=new HashSet<int>();
                    foreach(var old in item.hits) if(use[old.arch]) remove.Add(old.triangle);
                    if (remove.Count==0) continue;
                    var ids=new int[item.indices.Length-remove.Count*3];
                    int j=0;
                    for(int i=0;i<item.indices.Length;i+=3)
                    {
                        if(remove.Contains(i)) continue;
                        ids[j++]=item.indices[i]; ids[j++]=item.indices[i+1]; ids[j++]=item.indices[i+2];
                    }
                    var original=item.filter.sharedMesh;
                    var label=original.name+" (arch geometry separated)";
                    Mesh mesh=null;
                    if(item.prepared)
                    {
                        preparedRemoved+=remove.Count;
                        // The prepared atlas stage uses the existing CreateVisualMesh:
                        // POSITION/NORMAL/COLOR float32 records; the prepared store may now be exactly indexed.
                        // Emit the surviving indexed stream through the same expanded Chunk, exactly like
                        // original _chunks, preserving the same trimmed bounds. Additional channels use the
                        // identical safe clone+trim operation already used below.
                        bool sequential=ids.Length>0 && original.vertexCount==item.indices.Length;
                        for(int i=0;sequential && i<item.indices.Length;i++)
                            sequential=item.indices[i]==i;
                        var attrs=original.GetVertexAttributes();
                        bool plain=attrs.Length==3;
                        foreach(var attr in attrs)
                            if(attr.format!=VertexAttributeFormat.Float32 ||
                               !(attr.attribute==VertexAttribute.Position && attr.dimension==3 ||
                                 attr.attribute==VertexAttribute.Normal && attr.dimension==3 ||
                                 attr.attribute==VertexAttribute.Color && attr.dimension==4))
                                plain=false;
                        if(plain)
                        {
                            var vertices=original.vertices;
                            var normals=original.normals;
                            var colors=original.colors;
                            if(vertices.Length==original.vertexCount &&
                               normals.Length==vertices.Length && colors.Length==vertices.Length)
                            {
                                var compact=new Chunk();
                                foreach(int i in ids)
                                {
                                    compact.V.Add(vertices[i]); compact.N.Add(normals[i]); compact.C.Add(colors[i]);
                                }
                                mesh=CreateVisualMesh(compact,label);
                                // Prepared storage can now be indexed. Re-expand the exact surviving
                                // indexed stream, preserving the original runtime trim bounds and geometry.
                                if(sequential)preparedCompactedVertices+=original.vertexCount-mesh.vertexCount;
                            }
                        }
                        if(mesh==null && sequential) preparedRetainedUnusedVertices+=original.vertexCount-ids.Length;
                    }
                    if(mesh==null)
                    {
                        mesh=Object.Instantiate(original);
                        mesh.name=label;
                        mesh.SetIndices(ids,MeshTopology.Triangles,0,false);
                    }
                    item.filter.sharedMesh=mesh;
                    view.Meshes.Add(mesh); // only this newly allocated runtime mesh is owned
                    view.Triangles-=remove.Count;
                }
                if(preparedRemoved>0)
                    Debug.Log($"[Prepared atlas ruin arches] removed {preparedRemoved} facing triangles; compacted {preparedCompactedVertices} vertices; retained unused sequential vertices {preparedRetainedUnusedVertices}.");

                for(int n=0;n<arches.Count;n++)
                {
                    if (!use[n]) continue;
                    EmitConnectedRuinArch(view,arches[n],room[n],n);
                    ready.Add(arches[n]);
                }
                Debug.Log($"[Ruins arch modules] {ready.Count}/{arches.Count} connected arch meshes; retained: {string.Join(", ",missing)}.");
#if UNITY_EDITOR
                if(capturePrepared&&preparedInputs!=null)
                    CaptureRuinsArchTrimResult(preparedInputs,arches,ready);
#endif
                return ready;
            }

            Mesh _ruinArchModule;

            static Mesh BuildConnectedRuinArch()
            {
                // One closed indexed stone shell. Four vertices at every cross-section
                // connect the pier, spring, crown and opposite pier; no intersecting boxes.
                var points=new List<Vector3>(184);
                var colors=new List<Color>(184);
                var ids=new List<int>(1120);
                const float clear=1.48f,spring=2.04f,rise=.875f;
                const float width=.365f,outerRise=.312f,foot=-.036f;
                var tint=new Color(.65f,.60f,.43f,AtlasStone);
                void Section(Vector2 inner,Vector2 outer,float depth,float shade)
                {
                    points.Add(new Vector3(inner.x,inner.y,-depth*.97f));
                    points.Add(new Vector3(outer.x,outer.y,-depth));
                    points.Add(new Vector3(outer.x,outer.y,depth));
                    points.Add(new Vector3(inner.x,inner.y,depth*.97f));
                    Color Tone(float factor) => new Color(tint.r*factor,tint.g*factor,tint.b*factor,AtlasStone);
                    colors.Add(Tone(shade*.91f)); colors.Add(Tone(shade));
                    colors.Add(Tone(shade)); colors.Add(Tone(shade*.91f));
                }
                void Pier(int sign, float y, float shoulder, float d, float shade) =>
                    Section(new Vector2(sign*clear,y),new Vector2(sign*(clear+shoulder),y),d,shade);
                for(int s=0;s<11;s++)
                {
                    float y= s==0 ? foot : spring*s/11f;
                    float a=s%2==0?.02f:0f;
                    Pier(-1,y,width+(s<3?.05f:0f)-a,(s<2?.297f:.237f)+a,s%2==0?.96f:.87f);
                }
                const int wedgeSamples=34;
                for(int s=0;s<=wedgeSamples;s++)
                {
                    float a=s*Mathf.PI/wedgeSamples;
                    float x=-Mathf.Cos(a), y=Mathf.Sin(a);
                    float raised=s%2==0?0f:.025f;
                    Section(new Vector2(x*clear,spring+y*rise),
                            new Vector2(x*(clear+width+raised),spring+y*(rise+outerRise+raised)),
                            .242f+raised,(s%2==0?.87f:1.04f)*(.95f+.06f*Mathf.Sin(s*.91f)));
                }
                for(int s=10;s>=0;s--)
                {
                    float y=s==0?foot:spring*s/11f;
                    float a=s%2==0?.02f:0f;
                    Pier(1,y,width+(s<3?.05f:0f)-a,(s<2?.297f:.237f)+a,s%2==0?.96f:.87f);
                }

                void Quad(int a,int b,int c,int d){ids.Add(a);ids.Add(b);ids.Add(c);ids.Add(a);ids.Add(c);ids.Add(d);}
                for(int row=0;row<points.Count/4-1;row++)
                for(int w=0;w<4;w++)
                {
                    int j=(w+1)%4;
                    Quad(row*4+w,row*4+j,(row+1)*4+j,(row+1)*4+w);
                }
                Quad(3,2,1,0);
                int tail=points.Count-4;
                Quad(tail,tail+1,tail+2,tail+3);
                var mesh=new Mesh { name="Ruins arch - continuous stone" };
                mesh.SetVertices(points); mesh.SetColors(colors);
                mesh.SetTriangles(ids,0,true); mesh.RecalculateNormals();
                return mesh;
            }

            void EmitConnectedRuinArch(RedesignView view, MeshFilter original, int room, int port)
            {
                if (_ruinArchModule==null)
                {
                    _ruinArchModule=BuildConnectedRuinArch();
                    view.Meshes.Add(_ruinArchModule);
                }
                var node=new GameObject($"Ruins arch module room {room:00} port {port:00}");
                node.transform.SetParent(_host,false);
                var xf=_host.worldToLocalMatrix*original.transform.localToWorldMatrix;
                node.transform.SetLocalPositionAndRotation(xf.MultiplyPoint3x4(Vector3.zero),xf.rotation);
                node.transform.localScale=xf.lossyScale;
                node.AddComponent<MeshFilter>().sharedMesh=_ruinArchModule;
                AddArchPierPair(view, $"Ruins room {room:00} port {port:00}",
                    _host.worldToLocalMatrix*node.transform.localToWorldMatrix,1.486f,1.832f,0f,2.035f,.227f);
                var r=node.AddComponent<MeshRenderer>();
                r.sharedMaterial=_mountedSurface!=null?_mountedSurface.Atmosphere:_material;
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                if (_mountedSurface!=null) _mountedSurface.ApplyShaderState(r);
                else { BindAtlas(r); BindReferenceGrotto(r); }
                view.Triangles+=(int)_ruinArchModule.GetIndexCount(0)/3;
            }
        }
    }
}

