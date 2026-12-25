using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // A render-only detail layer on the already-generated floor. No random draws,
    // colliders, triggers, navmesh, lighting, input, or changes to existing meshes.
    public sealed class DungeonAtmosphereOverlay : MonoBehaviour
    {
        public const int TriangleLimit = 4100;
        readonly List<Mesh> _meshes = new List<Mesh>(3);
        readonly List<Material> _mats = new List<Material>(3);
        Transform _visual;
        public int TriangleCount { get; private set; }
        public int RendererCount => _visual == null ? 0 : _visual.childCount;
        public int RoomAccents { get; private set; }
        public int PassageAccents { get; private set; }

        internal static DungeonAtmosphereOverlay AttachPrepared(Transform host, Transform visual,int roomAccents,int passageAccents,int triangles)
        {
            if (host == null || visual == null) throw new InvalidOperationException("Incomplete fixed fortress atmosphere");
            var overlay = host.gameObject.AddComponent<DungeonAtmosphereOverlay>();
            overlay._visual=visual; overlay.RoomAccents=roomAccents; overlay.PassageAccents=passageAccents;
            overlay.TriangleCount=triangles;
            return overlay;
        }
        public static DungeonAtmosphereOverlay Install(Transform world, FloorLayout layout, int floor, DragonArenaLayout arena)
        {
            if (!Application.isPlaying || world == null || world.name != "Dungeon_L" + floor ||
                floor < 1 || floor > 4 || world.Find("Atmosphere_RenderOnly") != null ||
                (floor < 4 && (layout == null || layout.Rooms.Count < 6 || layout.Rooms.Count > 9)) ||
                (floor == 4 && (arena == null || arena.InteriorSize < 32 || arena.WallHeight < 11))) return null;

            var stock = GameAssets.I == null ? null : GameAssets.I.lit;
            if (stock == null || !stock.HasProperty("_BaseColor")) return null;
            var host = new GameObject("Atmosphere_RenderOnly");
            host.transform.SetParent(world, false);
            var layer = host.AddComponent<DungeonAtmosphereOverlay>();
            try
            {
                bool capture=PreparedAtmosphereOverlay.CaptureRequested(floor);
                string key=PreparedAtmosphereOverlay.Signature(world,layout,floor,arena);
                if(!capture&&PreparedAtmosphereOverlay.TryMount(floor,key,stock,layer.transform,
                    out layer._visual,out int roomAccents,out int passageAccents,out int triangles))
                {
                    layer.RoomAccents=roomAccents; layer.PassageAccents=passageAccents; layer.TriangleCount=triangles;
                    return layer;
                }
                if(!capture&&PreparedAtmosphereOverlay.FixedFloor(floor))
                    Debug.LogWarning("[Prepared atmosphere] Missing/stale catalog; retaining legacy visible fallback, floor "+floor);
                bool ok = layer.Build(world, layout, floor, arena, stock, capture || (floor == 3 && PreparedFixedFortress.EditorCaptureRequested));
                if (ok)
                {
#if UNITY_EDITOR
                    if(capture)
                    {
                        try{PreparedAtmosphereOverlay.Bake(floor,key,stock,layer._visual,layer.RoomAccents,layer.PassageAccents,layer.TriangleCount);}
                        catch(Exception ex){Debug.LogError("[Prepared atmosphere] CAPTURE_FAIL floor="+floor+": "+ex);}
                    }
#endif
                    return layer;
                }
                host.SetActive(false);
                Destroy(host);
            }
            catch (Exception error)
            {
                host.SetActive(false);
                Destroy(host);
                Debug.LogWarning("[Atmosphere extras] " + error.GetType().Name);
            }
            return null;
        }

        // Flip only this layer for matched camera/seed A/B; the previous B stays intact.
        public void SetDetailsVisible(bool visible) { if (_visual != null) _visual.gameObject.SetActive(visible); }

        bool Build(Transform world, FloorLayout layout, int floor, DragonArenaLayout arena, Material stock,bool keepReadable)
        {
            var main = new Draft(); var middle = new Draft(); var highlight = new Draft();
            if (floor < 4)
            {
                for (int i = 0; i < layout.Rooms.Count; ++i)
                {
                    var b = layout.Rooms[i];
                    if (b.size.x < 6f || b.size.z < 6f || b.size.y < 3.45f) continue;
                    var centre = world.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                    int side = i % 2 == 0 ? 1 : -1;
                    float halfWidth = b.extents.x, halfDepth = b.extents.z;
                    float roof = b.size.y;
                    if (floor == 1) Cave(main, middle, highlight, centre, side, halfWidth, halfDepth, roof, i);
                    else if (floor == 2) Ruin(main, middle, highlight, centre, side, halfWidth, halfDepth, roof, i);
                    else Fort(main, middle, highlight, centre, side, halfWidth, halfDepth, roof, i);
                    ++RoomAccents;
                }
                foreach (Transform t in world)
                {
                    if (PassageAccents >= 8) break;
                    var name = t.name;
                    if (!(name.StartsWith("CavePassage_", StringComparison.Ordinal) ||
                          name.StartsWith("RuinsPassage_", StringComparison.Ordinal) ||
                          name.StartsWith("Corridor_", StringComparison.Ordinal))) continue;
                    if (Vector3.Dot(t.up,Vector3.up) < .99f) continue;
                    // Flush side accents, never hanging across the travel lane. Alternate side in long runs.
                    float s = PassageAccents % 2 == 0 ? 1 : -1;
                    var q = Quaternion.Inverse(world.rotation) * t.rotation;
                    var at = world.InverseTransformPoint(t.TransformPoint(new Vector3(s * 1.14f, 2.19f, 0)));
                    middle.Box(at, new Vector3(.07f,.46f,.35f), q);
                    highlight.Box(at + q * new Vector3(-s*.05f,.14f,0), new Vector3(.04f,.045f,.30f), q);
                    highlight.Box(at + q * new Vector3(-s*.05f,-.16f,0), new Vector3(.04f,.045f,.21f), q);
                    ++PassageAccents;
                }
            }
            else
            {
                var centre = world.InverseTransformPoint(arena.transform.position);
                float spread = Mathf.Min(arena.InteriorSize * .5f, 18f);
                Crown(main, middle, highlight, centre, spread, arena.WallHeight);
            }

            TriangleCount = main.Triangles + middle.Triangles + highlight.Triangles;
            if (TriangleCount < 1 || TriangleCount > TriangleLimit || main.Triangles == 0 ||
                middle.Triangles == 0 || highlight.Triangles == 0) return false;
            _visual = new GameObject("Three opaque same-scene detail layers").transform;
            _visual.SetParent(transform, false);
            _visual.gameObject.SetActive(false);
            var palette = Palette(floor);
            Draw(main, "Structure", stock, palette[0],keepReadable); Draw(middle, "Local accents", stock, palette[1],keepReadable);
            Draw(highlight, "Edges and inlays", stock, palette[2],keepReadable);
            if (RendererCount != 3) return false;
            SetDetailsVisible(true);
            return true;
        }

        static Color[] Palette(int floor)
        {
            switch (floor)
            {
                case 1: return new[] { new Color(.18f,.28f,.30f), new Color(.26f,.43f,.45f), new Color(.34f,.64f,.63f) };
                case 2: return new[] { new Color(.53f,.46f,.29f), new Color(.215f,.37f,.155f), new Color(.43f,.54f,.225f) };
                case 3: return new[] { new Color(.37f,.32f,.29f), new Color(.33f,.091f,.058f), new Color(.63f,.46f,.26f) };
                default: return new[] { new Color(.225f,.175f,.16f), new Color(.42f,.29f,.20f), new Color(.60f,.32f,.145f) };
            }
        }

        void Draw(Draft draft, string name, Material stock, Color tint,bool keepReadable)
        {
            var mesh = new Mesh { name = "Atmosphere/" + name };
            _meshes.Add(mesh);
            mesh.SetVertices(draft.Vertices);
            mesh.SetTriangles(draft.Indices, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); if(!keepReadable)mesh.UploadMeshData(true);
            var mat = new Material(stock) { name = "Atmosphere tint/" + name };
            _mats.Add(mat);
            mat.SetColor("_BaseColor", tint);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .16f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            mat.DisableKeyword("_EMISSION");
            var child = new GameObject(name);
            child.transform.SetParent(_visual, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = child.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        void OnDestroy()
        {
            foreach (var m in _meshes) if (m != null) Destroy(m);
            foreach (var m in _mats) if (m != null) Destroy(m);
        }

        static void Cave(Draft rock, Draft shelves, Draft wet, Vector3 c, float side, float x, float z, float h, int index)
        {
            // Multiple offset rock layers at the ceiling/wall seam, never over the player's head.
            for (int j = 0; j < 3; ++j)
            {
                float along = z * (.38f + .15f*j);
                float inlayX = side*(x-.49f-.12f*j);
                var upper = c + new Vector3(inlayX, h-.15f, along);
                var tip = c + new Vector3(inlayX-side*(.18f+.09f*j), Mathf.Max(2.62f,h-.98f-.11f*(j%2)), along-.22f+.15f*j);
                rock.Taper(upper, tip, .20f+.09f*j, .035f, 5);
                var lip = upper + new Vector3(side*.085f,-.36f,.12f);
                shelves.Taper(lip, lip+new Vector3(-side*.34f,-.15f,.24f), .235f,.09f,5);
            }
            if (index % 3 != 1)
            {
                // Cool faceted mineral seam on the inward face of the rock, not a harvestable resource.
                var p = c + new Vector3(side*(x-.78f), h-.77f,z*.59f);
                wet.Taper(p,p+new Vector3(-side*.16f,.32f,.14f),.11f,.015f,5);
                wet.Taper(p+new Vector3(side*.045f,.02f,.23f),p+new Vector3(-side*.03f,.24f,.32f),.079f,.02f,5);
            }
        }

        static void Ruin(Draft stone, Draft vine, Draft leaves, Vector3 c, float side, float x, float z, float h, int index)
        {
            var p = c + new Vector3(side*(x-.29f), h-.55f, -z*.61f);
            var q = Quaternion.Euler(0,side*90,0);
            stone.Box(p, new Vector3(1.54f,.25f,.36f),q);
            stone.Box(p+new Vector3(-side*.04f,-.21f,.41f), new Vector3(.51f,.23f,.31f),q);
            stone.Box(p+new Vector3(-side*.09f,.23f,-.32f), new Vector3(.69f,.19f,.30f),q);
            for (int k=0; k<3; ++k)
            {
                float d=(k-1)*.36f;
                var a=p+new Vector3(-side*(.19f+.04f*k),.23f,d);
                var b=p+new Vector3(-side*(.38f-.035f*k),-.04f,d+.06f);
                var e=p+new Vector3(-side*.40f,k%2==0?-.41f:-.25f,d-.09f);
                vine.Taper(a,b,.036f,.028f,4); vine.Taper(b,e,.03f,.012f,4);
                var left = (index+k)%2 == 0 ? 1f : -1f;
                leaves.Taper(b,b+new Vector3(-side*.11f,.055f,left*.18f),.073f,.008f,4);
                leaves.Taper(e+new Vector3(0,.09f,0),e+new Vector3(-side*.09f,.13f,-left*.13f),.055f,.008f,4);
            }
        }

        static void Fort(Draft arch, Draft fabric, Draft bronze, Vector3 c, float side, float x, float z, float h, int index)
        {
            var q = Quaternion.Euler(0,side*90,0);
            var p = c + new Vector3(side*(x-.31f), h-.79f, z*(index%3==0?-.62f:.61f));
            arch.Box(p+new Vector3(0,.29f,0),new Vector3(1.73f,.20f,.41f),q);
            arch.Box(p+new Vector3(0,-.16f,.73f),new Vector3(.24f,.91f,.38f),q);
            arch.Box(p+new Vector3(0,-.16f,-.73f),new Vector3(.24f,.91f,.38f),q);
            arch.Box(p+new Vector3(-side*.105f,.34f,0),new Vector3(1.99f,.12f,.37f),q);
            var face = p+new Vector3(-side*.23f,-.39f,0);
            fabric.Box(face,new Vector3(.92f,.77f,.042f),q);
            fabric.Box(face+new Vector3(0,-.37f,-.18f),new Vector3(.38f,.23f,.042f),q);
            bronze.Box(face+new Vector3(-side*.048f,.25f,0),new Vector3(.82f,.058f,.043f),q);
            bronze.Box(face+new Vector3(-side*.048f,.015f,0),new Vector3(.24f,.24f,.060f),q*Quaternion.Euler(0,0,45));
        }

        static void Crown(Draft dark, Draft masonry, Draft heated, Vector3 c, float radius, float height)
        {
            // High, behind the perches' sightlines: staggered side galleries, not usable platforms.
            // Side-only bounds preserve the centre silhouette and existing final palace.
            for (int sign=-1; sign<=1; sign+=2)
                for (int j=0; j<3; ++j)
                {
                    float x=sign*(radius-.45f-.05f*j), z=-5.4f+j*6.1f, y=height-2.55f+.37f*j;
                    var p=c+new Vector3(x,y,z);
                    var q=Quaternion.Euler(0,sign*90,0);
                    dark.Box(p+new Vector3(-sign*.22f,-.32f,0),new Vector3(3.55f,.47f,1.15f),q);
                    masonry.Box(p+new Vector3(-sign*.27f,.13f,-1.36f),new Vector3(.38f,.98f,.62f),q);
                    masonry.Box(p+new Vector3(-sign*.25f,.04f,1.41f),new Vector3(.41f,.80f,.55f),q);
                    masonry.Box(p+new Vector3(-sign*.27f,.53f,-.69f),new Vector3(1.35f,.18f,.62f),q);
                    heated.Box(p+new Vector3(-sign*.83f,-.27f,0),new Vector3(2.27f,.047f,.05f),q);
                    heated.Box(p+new Vector3(-sign*.45f,.40f,-1.36f),new Vector3(.31f,.07f,.06f),q);
                }
        }

        sealed class Draft
        {
            public readonly List<Vector3> Vertices = new List<Vector3>(1500);
            public readonly List<int> Indices = new List<int>(1500);
            public int Triangles => Indices.Count/3;
            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i=Vertices.Count; Vertices.Add(a); Vertices.Add(b); Vertices.Add(c);
                Indices.Add(i); Indices.Add(i+1); Indices.Add(i+2);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i=Vertices.Count; Vertices.Add(a); Vertices.Add(b); Vertices.Add(c); Vertices.Add(d);
                Indices.Add(i); Indices.Add(i+1); Indices.Add(i+2);
                Indices.Add(i); Indices.Add(i+2); Indices.Add(i+3);
            }
            public void Box(Vector3 at, Vector3 size, Quaternion rot)
            {
                Vector3 h = size*.5f;
                var p = new Vector3[8];
                for(int i=0;i<8;++i) p[i]=at+rot*new Vector3((i&1)==0?-h.x:h.x,(i&2)==0?-h.y:h.y,(i&4)==0?-h.z:h.z);
                Quad(p[0],p[2],p[3],p[1]); Quad(p[4],p[5],p[7],p[6]);
                Quad(p[0],p[4],p[6],p[2]); Quad(p[1],p[3],p[7],p[5]);
                Quad(p[0],p[1],p[5],p[4]); Quad(p[2],p[6],p[7],p[3]);
            }
            public void Taper(Vector3 a,Vector3 b,float ra,float rb,int n)
            {
                var axis=(b-a).normalized;
                var u=Vector3.Cross(axis,Mathf.Abs(axis.y)<.8f?Vector3.up:Vector3.right).normalized;
                var v=Vector3.Cross(axis,u);
                for(int k=0;k<n;++k)
                {
                    float x=k*6.2831853f/n, y=(k+1)*6.2831853f/n;
                    var p=u*Mathf.Cos(x)+v*Mathf.Sin(x); var q=u*Mathf.Cos(y)+v*Mathf.Sin(y);
                    Quad(a+p*ra,a+q*ra,b+q*rb,b+p*rb);
                    Tri(a,a+q*ra,a+p*ra); Tri(b,b+p*rb,b+q*rb);
                }
            }
        }
    }
}

