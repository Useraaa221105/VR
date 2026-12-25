using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // One static view per floor. Never modifies a collider, navmesh, room, light or post-processing setting.
    // Install only after gameplay generation. Scene owns all temporary meshes and material copies.
    public sealed partial class DungeonScenicVista : MonoBehaviour
    {
        public const int RoomIndex = 4;
        const string AuthoredRuinsRoom = "F2_Room_4_6_13x13_Ports6";
        const string WindEmitterName = "Audio_RuinsHighArcadeWind";
        public const int ExtraRendererLimit = 3;
        public const int ExtraTriangleLimit = 1800;
        readonly List<Mesh> _meshes = new List<Mesh>(5);
        readonly List<Material> _materials = new List<Material>(3);
        readonly List<(MeshFilter filter, Mesh original, Mesh cut)> _edits = new List<(MeshFilter, Mesh, Mesh)>(2);
        Transform _scenery;

        public int ExtraTriangles { get; private set; }
        public int RenderShellTrianglesBefore { get; private set; }
        public int RenderShellTrianglesAfter { get; private set; }
        public int ExtraRenderers => _scenery != null ? _scenery.childCount : 0;
        public int OpenedSurfaces => _edits.Count;

        // +Z is the closed end in both authored layouts (no corridor, portal or floor extension).
        public static DungeonScenicVista Install(Transform world, FloorLayout layout, int level)
        {
            if (!Application.isPlaying || world == null || layout == null || layout.Rooms.Count != 8 ||
                (level != 1 && level != 2)) return null;
            bool cave = level == 1;
            var bounds = layout.Rooms[RoomIndex];
            var expected = layout.Origin + new Vector3(0, 2, cave ? 32 : 40);
            if ((bounds.center - expected).sqrMagnitude > .0001f ||
                (bounds.size - new Vector3(cave ? 8 : 13, 4, 13)).sqrMagnitude > .0001f) return null;
            var floor = bounds.center - Vector3.up * 2;
            Transform room = null;
            string saved = cave ? "F1_Room_4_5_8x13_Ports12" : AuthoredRuinsRoom;
            string fallback = cave ? "UpperCave_4_" : "RuinsRoom_4_";
            foreach (Transform child in world)
            {
                if ((child.position - floor).sqrMagnitude > .0001f ||
                    Quaternion.Angle(child.rotation, Quaternion.identity) > .01f ||
                    (child.lossyScale - Vector3.one).sqrMagnitude > .0001f ||
                    !(child.name.StartsWith(saved, StringComparison.Ordinal) ||
                      child.name.StartsWith(fallback, StringComparison.Ordinal))) continue;
                if (room != null) return null;
                room = child;
            }
            if (room == null || room.Find("AstaScenicVista") != null) return null;
            var wall = room.Find(cave ? "OrganicRockWalls" : "SolidMasonryWalls");
            var courses = cave ? null : room.Find("MergedAgedStoneCourses");
            if (!ValidWall(wall, true) || (!cave && !ValidWall(courses, false))) return null;

            var host = new GameObject("AstaScenicVista");
            host.transform.SetParent(room, false);
            var view = host.AddComponent<DungeonScenicVista>();
            try
            {
                if(view.MountPreparedScenic(level,wall,courses))
                {
                    if(!cave)view.InstallRuinsWind(room);
                    view.SetSceneryVisible(true);
                    return view;
                }
                // The fixed visual geometry is authored once in the Editor. A stale
                // catalog never creates a parallel runtime copy.
                if(!PreparedScenicVista.CaptureRequested)
                {
                    Debug.LogWarning("[Prepared scenic vista] Missing/stale catalog; original wall retained, floor "+level);
                    Destroy(host);
                    return null;
                }
                // A high, blind stone sill remains, starting at ground and continuing above hand reach.
                // There must never be a visible doorway behind an invisible collision plane.
                // Plane convention: positive distance points INSIDE the cut-out prism.
                var planes = cave
                    ? Opening(2.25f, 2.66f, 3.56f, .42f, .16f, .072f)
                    : Opening(2.23f, 2.66f, 4.26f, .40f, .37f);
                if (!view.PrepareWall(wall, planes, true) || (!cave && !view.PrepareWall(courses, planes, false)))
                {
                    Destroy(host);
                    return null;
                }

                view._scenery = new GameObject(cave ? "Beyond the flooded cleft" : "Beyond the high arcade").transform;
                view._scenery.SetParent(view.transform, false);
                view._scenery.gameObject.SetActive(false);
                var stone = wall.GetComponent<MeshRenderer>().sharedMaterial;
                if (cave) view.Caves(stone); else view.Ruins(stone);
                if (view.ExtraTriangles > ExtraTriangleLimit || view.ExtraRenderers != ExtraRendererLimit)
                {
                    Destroy(host);
                    return null;
                }
#if UNITY_EDITOR
                view.CapturePreparedScenic(level);
#endif
                if (!cave) view.InstallRuinsWind(room);
                view.SetSceneryVisible(true);
                return view;
            }
            catch (Exception error)
            {
                // Fall back to the original closed visual as well as the original collision.
                view.SetSceneryVisible(false);
                Destroy(host);
                Debug.LogWarning("[Scenic vista] skipped: " + error.GetType().Name);
                return null;
            }
        }

        // Test driver can A/B the same camera and seed without changing physics or entering a different floor.
        public void SetSceneryVisible(bool visible)
        {
            foreach (var e in _edits)
                if (e.filter != null) e.filter.sharedMesh = visible ? e.cut : e.original;
            if (_scenery != null) _scenery.gameObject.SetActive(visible);
        }

        // A single quiet positional loop invites the player to notice the high ruined arcade.
        // Owns no physics and dies with this exact floor visit, like the view itself.
        void InstallRuinsWind(Transform room)
        {
            // Only start after the original scenic window has been built successfully.
            if (room.TryGetComponent<DungeonBlock>(out var block) && block.SourceKey == AuthoredRuinsRoom)
            {
                var authored = room.Find(WindEmitterName)?.GetComponent<AudioSource>();
                if (authored != null && authored.isActiveAndEnabled && authored.clip != null && !authored.isPlaying)
                    authored.Play();
                return;
            }
            var clip = Resources.Load<AudioClip>("PodzDungeonAudio/RuinsArchWind");
            if (clip == null || clip.channels != 1) return;
            var node = new GameObject(WindEmitterName);
            node.transform.SetParent(transform, false);
            node.transform.localPosition = new Vector3(0f, 3.08f, 6.05f);
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.4f;
            source.maxDistance = 9f;
            source.priority = 226;
            source.volume = .20f;
            source.bypassReverbZones = true;
            source.Play();
        }

        static bool ValidWall(Transform t, bool collision)
        {
            if (t == null || t.localPosition.sqrMagnitude > .0001f ||
                Quaternion.Angle(t.localRotation, Quaternion.identity) > .01f ||
                (t.localScale - Vector3.one).sqrMagnitude > .0001f) return false;
            var filter = t.GetComponent<MeshFilter>();
            var renderer = t.GetComponent<MeshRenderer>();
            var model = filter != null ? filter.sharedMesh : null;
            var shell = t.GetComponent<MeshCollider>();
            return renderer != null && renderer.enabled && renderer.sharedMaterials.Length == 1 &&
                renderer.sharedMaterial != null && renderer.sharedMaterial.HasProperty("_BaseColor") &&
                model != null && model.isReadable && model.subMeshCount == 1 &&
                model.vertexCount < 16000 && model.bounds.max.z > 6.32f &&
                (!collision || (shell != null && shell.enabled && !shell.isTrigger && shell.sharedMesh != null));
        }

        struct Cutter
        {
            readonly Vector3 _normal;
            readonly float _bias;
            public Cutter(float x, float y, float z, float bias) { _normal = new Vector3(x,y,z); _bias = bias; }
            public float Dist(Vector3 p) => Vector3.Dot(_normal,p) + _bias;
        }

        static Cutter[] Opening(float x, float bottom, float top, float bevelWidth, float bevelHeight, float rise = 0f)
        {
            float slope = bevelWidth / bevelHeight;
            return new[] {
                new Cutter(0,0,1,-6.10f), new Cutter(0,1,0,-bottom), new Cutter(rise,-1,0,top),
                new Cutter(1,0,0,x), new Cutter(-1,0,0,x),
                new Cutter(1,slope,0,x-bevelWidth-slope*bottom), new Cutter(-1,slope,0,x-bevelWidth-slope*bottom),
                new Cutter(1,-slope,0,x-bevelWidth+slope*top), new Cutter(-1,-slope,0,x-bevelWidth+slope*top),
            };
        }

        struct V
        {
            public Vector3 Pos, Normal;
            public Vector4 Tangent;
            public Vector2 UV;
            public static V At(V a, V b, float t)
            {
                return new V {
                    Pos = Vector3.LerpUnclamped(a.Pos,b.Pos,t), Normal = Vector3.LerpUnclamped(a.Normal,b.Normal,t).normalized,
                    Tangent = Vector4.LerpUnclamped(a.Tangent,b.Tangent,t), UV = Vector2.LerpUnclamped(a.UV,b.UV,t)
                };
            }
        }

        // Only triangles intersecting all half-spaces are split. Original vertices and UV0 stay unchanged.
        // No physics mesh cloning/editing, no dependency on shader clipping or per-eye spatial tricks.
        bool PrepareWall(Transform t, Cutter[] planes, bool front)
        {
            var f = t.GetComponent<MeshFilter>();
            var original = f.sharedMesh;
            var v = new List<Vector3>(original.vertices);
            var n = new List<Vector3>(original.normals);
            var uv = new List<Vector2>(original.uv);
            var tg = new List<Vector4>(original.tangents);
            var input = original.GetTriangles(0);
            if (n.Count != v.Count || uv.Count != v.Count || tg.Count != v.Count) return false;
            var output = new List<int>(input.Length + 384);
            var polygon = new List<V>(12);
            var left = new List<V>(12);
            var right = new List<V>(12);
            const float edge = .00001f;
            float removedArea = 0f;
            V Read(int i) => new V { Pos=v[i], Normal=n[i], UV=uv[i], Tangent=tg[i] };
            for (int i=0; i<input.Length; i+=3)
            {
                var a = Read(input[i]); var b = Read(input[i+1]); var c = Read(input[i+2]);
                bool intact = false;
                foreach (var p in planes)
                    if (p.Dist(a.Pos) < edge && p.Dist(b.Pos) < edge && p.Dist(c.Pos) < edge) { intact = true; break; }
                if (intact)
                {
                    output.Add(input[i]); output.Add(input[i+1]); output.Add(input[i+2]);
                    continue;
                }
                polygon.Clear();
                polygon.Add(a); polygon.Add(b); polygon.Add(c);
                foreach (var p in planes)
                {
                    if (polygon.Count < 3) break;
                    left.Clear(); right.Clear();
                    var prev = polygon[polygon.Count-1];
                    float dp = p.Dist(prev.Pos);
                    foreach (var next in polygon)
                    {
                        float dn = p.Dist(next.Pos);
                        if ((dp < 0f) != (dn < 0f))
                        {
                            var hit = V.At(prev,next,dp/(dp-dn));
                            left.Add(hit); right.Add(hit);
                        }
                        if (dn < 0f) left.Add(next); else right.Add(next);
                        prev = next; dp = dn;
                    }
                    if (left.Count >= 3)
                    {
                        int k = v.Count;
                        foreach (var point in left)
                        {
                            v.Add(point.Pos); n.Add(point.Normal); uv.Add(point.UV); tg.Add(point.Tangent);
                        }
                        for (int j=1; j<left.Count-1; ++j)
                        {
                            output.Add(k); output.Add(k+j); output.Add(k+j+1);
                        }
                    }
                    var temp = polygon; polygon = right; right = temp;
                }
                for (int j=1; j<polygon.Count-1; ++j)
                    removedArea += .5f * Vector3.Cross(polygon[j].Pos-polygon[0].Pos,polygon[j+1].Pos-polygon[0].Pos).magnitude;
            }
            if (removedArea < (front ? 2f : 1f) || removedArea > 60f || v.Count >= 65535 ||
                output.Count > input.Length + 288) return false;
            var m = new Mesh { name = t.name + " (scenic render only)" };
            _meshes.Add(m);
            m.SetVertices(v); m.SetNormals(n); m.SetTangents(tg); m.SetUVs(0, uv);
            m.SetTriangles(output,0);
            m.UploadMeshData(!PreparedScenicVista.CaptureRequested);
            _edits.Add((f,original,m));
            RenderShellTrianglesBefore += input.Length/3;
            RenderShellTrianglesAfter += output.Count/3;
            return true;
        }

        void Caves(Material stock)
        {
            var near = new Sketch();
            // The false opening starts above the physical wall's visible shelf (2.66 m).
            // Shapes are behind the original boundary, tapered from the project's CavePrototype radial rock style.
            near.Box(new Vector3(0,2.50f,7.48f), new Vector3(4.6f,.37f,1.46f));
            near.Pillar(new Vector3(-2.87f,-2.8f,9.25f),9.9f,1.38f,2.0f,2);
            near.Pillar(new Vector3(3.44f,-2.8f,9.70f),11f,1.16f,2.3f,7);
            near.Pillar(new Vector3(-6.0f,-4f,15.2f),13f,2.72f,3.8f,4);
            near.Pillar(new Vector3(6.6f,-4f,16.9f),14f,3.1f,4.0f,3);
            near.Pillar(new Vector3(-2.70f,4.4f,14f),-5.8f,1.42f,2.3f,9);
            near.Pillar(new Vector3(3.6f,11.3f,16.4f),-7.9f,1.72f,2.8f,12);
            var far = new Sketch();
            far.Box(new Vector3(0,8.94f,33.2f),new Vector3(48,31,2.2f));
            far.Box(new Vector3(0,-4.29f,18.3f),new Vector3(40,.5f,24));
            far.Pillar(new Vector3(-13.0f,-4f,22.0f),20f,6.1f,4.1f,12);
            far.Pillar(new Vector3(13.45f,-4f,22.8f),19.6f,5.9f,4.7f,25);
            far.Pillar(new Vector3(0,-4f,20.2f),11.85f,4.40f,2.4f,16);
            far.Box(new Vector3(-.22f,7.28f,19.87f),new Vector3(6.6f,.41f,2.21f));
            far.Pillar(new Vector3(-4.3f,16.7f,22.35f),-8.6f,2.0f,3.1f,5);
            far.Pillar(new Vector3(3.65f,18.1f,23.1f),-6.3f,2.0f,3.4f,8);
            var water = new Sketch();
            water.Box(new Vector3(.35f,3.57f,18.32f),new Vector3(6.47f,.116f,4.26f));
            water.Fall(-.58f,18.86f,7.55f,3.61f,1.39f);
            water.Fall(.70f,18.70f,7.52f,3.61f,.93f);
            water.Fall(1.49f,18.78f,7.43f,3.61f,.32f);
            water.Box(new Vector3(.04f,7.545f,19.22f), new Vector3(2.12f,.09f,.78f));
            water.Box(new Vector3(.29f,3.672f,17.69f), new Vector3(2.6f,.03f,.42f));
            Show("Cleft rim and near buttresses",near,stock,new Color(.26f,.39f,.39f),new Color(.024f,.049f,.052f));
            Show("Wet rock, ravine and top shelf",far,stock,new Color(.25f,.40f,.43f),new Color(.053f,.103f,.116f));
            Show("Folded pale water, opaque static sculpture",water,UpperCaves.Water,
                new Color(.42f,.75f,.74f),new Color(.25f,.53f,.52f));
        }

        void Ruins(Material stock)
        {
            var near = new Sketch();
            // A visible masonry sill and recessed stone window, not a walkable door.
            near.Box(new Vector3(0,2.46f,7.16f),new Vector3(5.13f,.40f,1.40f));
            near.Box(new Vector3(-2.54f,3.28f,7.24f),new Vector3(.84f,1.71f,1.56f));
            near.Box(new Vector3(2.55f,3.36f,7.25f),new Vector3(.79f,1.82f,1.54f));
            near.Box(new Vector3(-2.47f,4.42f,7.28f),new Vector3(.97f,.38f,1.65f));
            near.Box(new Vector3(2.50f,4.44f,7.23f),new Vector3(1.06f,.39f,1.61f));
            for (int s=-1; s<=1; s+=2)
            {
                near.Tower(s*6.65f,13.3f,-3f,s>0 ? 14.7f : 11.6f,2.20f,2.15f);
                near.Box(new Vector3(s*9.2f,1.45f,18.6f),new Vector3(5.2f,8.7f,3.3f));
            }

            var bridge = new Sketch();
            // A discontinuous upper walk carried by free-standing old archwork, not accessible from the room.
            bridge.Arch(-4.05f,17.1f,5.15f,1.73f,.56f,1.64f,8);
            bridge.Arch(0,17.1f,5.15f,1.73f,.56f,1.64f,8);
            bridge.Arch(4.05f,17.1f,5.15f,1.73f,.56f,1.64f,5);
            foreach (float x in new[] {-6.08f,-2.02f,2.03f,6.09f})
            {
                bridge.Box(new Vector3(x,1.2f,17.05f),new Vector3(1.22f,7.9f,1.65f));
                bridge.Box(new Vector3(x,5.10f,17.05f),new Vector3(1.52f,.52f,1.87f));
            }
            bridge.Box(new Vector3(-3.53f,7.55f,17.1f),new Vector3(5.8f,.48f,1.91f));
            bridge.Box(new Vector3(3.88f,7.56f,17.1f),new Vector3(3.66f,.50f,1.88f));
            bridge.Box(new Vector3(-5.75f,8.01f,17.1f),new Vector3(.54f,.52f,1.89f));
            var far = new Sketch();
            far.Box(new Vector3(0,11.4f,43.2f),new Vector3(55,34,2.25f));
            far.Box(new Vector3(0,-3.65f,21f),new Vector3(40,.7f,22f));
            far.Tower(-5.41f,23.3f,-3.1f,15.8f,2.15f,3.05f);
            far.Tower(4.32f,25.9f,-3.1f,17.05f,2.14f,3.05f);
            far.Tower(.78f,26.2f,-1.7f,12.85f,1.53f,2.08f);
            far.Box(new Vector3(-3.75f,5.45f,25.9f),new Vector3(6.05f,7.1f,2.23f));
            far.Box(new Vector3(4.46f,4.92f,28.2f),new Vector3(4.47f,6.04f,2.11f));
            far.Box(new Vector3(-10.9f,2.35f,23.4f),new Vector3(6.7f,5.50f,3.25f));
            Show("Recessed limestone jambs and near silhouettes",near,stock,new Color(.45f,.40f,.25f),new Color(.055f,.054f,.034f));
            Show("Bridge archwork and stepped masonry",bridge,stock,new Color(.67f,.55f,.34f),new Color(.13f,.103f,.056f));
            Show("Old towers in olive haze",far,stock,new Color(.40f,.43f,.26f),new Color(.082f,.094f,.052f));
        }

        void Show(string name, Sketch source, Material material, Color tint, Color emission)
        {
            var m = new Mesh { name = name };
            _meshes.Add(m);
            m.SetVertices(source.Vertices); m.SetUVs(0,source.Uvs); m.SetTriangles(source.Faces,0);
            m.RecalculateNormals();
            m.UploadMeshData(!PreparedScenicVista.CaptureRequested);
            var mat = new Material(material) { name = name + " (opaque)" };
            _materials.Add(mat);
            mat.SetColor("_BaseColor",tint);
            mat.SetFloat("_Metallic",0);
            mat.SetFloat("_Smoothness",.03f);
            if (mat.HasProperty("_BaseMap") && name.Contains("water")) mat.SetTexture("_BaseMap",null);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",emission);
            var g = new GameObject(name);
            g.transform.SetParent(_scenery,false);
            g.AddComponent<MeshFilter>().sharedMesh = m;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            ExtraTriangles += source.Faces.Count/3;
        }

        void OnDestroy()
        {
            SetSceneryVisible(false);
            foreach (var mesh in _meshes) if (mesh != null) Destroy(mesh);
            foreach (var material in _materials) if (material != null) Destroy(material);
        }

        // Small batches of built-in box faces and radially shaped rock. Textures and shaders stay project-native.
        sealed class Sketch
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(1024);
            public readonly List<Vector2> Uvs = new List<Vector2>(1024);
            public readonly List<int> Faces = new List<int>(1536);
            void Point(Vector3 p)
            {
                Vertices.Add(p);
                Uvs.Add(new Vector2(p.x*.27f+p.z*.19f,p.y*.31f+p.z*.14f));
            }
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int k = Vertices.Count;
                Point(a); Point(b); Point(c);
                Faces.Add(k); Faces.Add(k+1); Faces.Add(k+2);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int k = Vertices.Count;
                Point(a); Point(b); Point(c); Point(d);
                Faces.Add(k); Faces.Add(k+1); Faces.Add(k+2);
                Faces.Add(k); Faces.Add(k+2); Faces.Add(k+3);
            }
            public void Box(Vector3 center, Vector3 size)
            {
                var h=size*.5f;
                Vector3 A(int x,int y,int z) => center + new Vector3(x*h.x,y*h.y,z*h.z);
                Quad(A(-1,-1,-1),A(-1,1,-1),A(1,1,-1),A(1,-1,-1));
                Quad(A(1,-1,1),A(1,1,1),A(-1,1,1),A(-1,-1,1));
                Quad(A(1,-1,-1),A(1,1,-1),A(1,1,1),A(1,-1,1));
                Quad(A(-1,-1,1),A(-1,1,1),A(-1,1,-1),A(-1,-1,-1));
                Quad(A(-1,1,-1),A(-1,1,1),A(1,1,1),A(1,1,-1));
                Quad(A(-1,-1,1),A(-1,-1,-1),A(1,-1,-1),A(1,-1,1));
            }
            public void Pillar(Vector3 foot,float height,float sx,float sz,int seed)
            {
                const int sides=8;
                if (height<0) foot+=Vector3.up*height;
                float r0=height<0?.29f:1f, r3=height<0?1f:.42f;
                height=Mathf.Abs(height);
                Vector3 P(int j,int r)
                {
                    float f = r / 3f, a = (j%sides)*Mathf.PI*2f/sides + .11f*(seed%4);
                    float radius = Mathf.Lerp(r0,r3,f) + .13f*Mathf.Sin(r*1.9f+j*3.1f+seed);
                    return foot+new Vector3(Mathf.Cos(a)*sx*radius + .50f*Mathf.Sin(f*1.7f+seed)*f,
                        f*height + .15f*Mathf.Sin(a*3+seed),Mathf.Sin(a)*sz*radius + f*.3f);
                }
                for (int j=0;j<sides;j++)
                {
                    for (int r=0;r<3;r++) Quad(P(j,r),P(j,r+1),P((j+1)%sides,r+1),P((j+1)%sides,r));
                    Tri(foot+Vector3.down*.14f,P(j,0),P((j+1)%sides,0));
                    Tri(foot+Vector3.up*(height+.14f),P((j+1)%sides,3),P(j,3));
                }
            }
            public void Fall(float x,float z,float top,float bottom,float width)
            {
                Vector3 A(int row,int s)
                {
                    float f=row*.25f;
                    return new Vector3(x+Mathf.Sin(row*.97f+x)*.21f+width*s*(.42f+f*.23f),
                        Mathf.Lerp(top,bottom,f),z-Mathf.Pow(f,1.9f)*1.98f+(s==0?-.12f:0));
                }
                for(int r=0;r<4;++r)
                    for(int s=-1;s<1;++s)
                        Quad(A(r+1,s),A(r,s),A(r,s+1),A(r+1,s+1));
            }
            public void Tower(float x,float z,float bottom,float height,float width,float depth)
            {
                var p = new Vector3(x,bottom,z);
                Box(p+new Vector3(0,height*.45f,0),new Vector3(width,height*.9f,depth));
                Box(p+new Vector3(0,height*.68f,0),new Vector3(width+.22f,.33f,depth+.22f));
                Box(p+new Vector3(0,height*.88f,0),new Vector3(width+.75f,.39f,depth+.46f));
                Box(p+new Vector3(-width*.33f,height*.94f,-depth*.22f), new Vector3(width*.37f,height*.12f,depth*.53f));
                Box(p+new Vector3(width*.35f,height*.91f,depth*.29f), new Vector3(width*.30f,height*.07f,depth*.47f));
            }
            public void Arch(float x,float z,float baseY,float radius,float thickness,float depth,int count)
            {
                const int blocks=8;
                for(int j=0;j<count;j++)
                {
                    float a = Mathf.PI*j/blocks+.015f, b = Mathf.PI*(j+1)/blocks-.015f;
                    Vector3 P(float t,float radiusOffset,int face) => new Vector3(x+Mathf.Cos(t)*(radius+radiusOffset),
                        baseY+Mathf.Sin(t)*(radius+radiusOffset),z+face*.5f*depth);
                    var a0 = P(a,0,-1);              var b0 = P(b,0,-1);
                    var a1 = P(a,thickness,-1);      var b1 = P(b,thickness,-1);
                    var a2 = P(a,0,1);              var b2 = P(b,0,1);
                    var a3 = P(a,thickness,1);      var b3 = P(b,thickness,1);
                    Quad(a0,b0,b1,a1); Quad(a3,b3,b2,a2);
                    Quad(a0,a2,b2,b0); Quad(a1,b1,b3,a3);
                    Quad(a0,a1,a3,a2); Quad(b0,b2,b3,b1);
                }
            }
        }
    }
}


