using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // Floor -3 only. An unreachable view above the original solid wall, not a path or a portal.
    // The existing one-piece BoxCollider and all room/corridor semantics stay untouched.
    public sealed class FortressVista : MonoBehaviour
    {
        public const float SillHeight = 2.66f;
        public const int ExtraRendererLimit = 3, ExtraTriangleLimit = 1500;
        const float Height = 4.8f, Thickness = .3f;
        const float ExtentZ = 38.6f, ExtentX = 25.2f;
        static readonly Vector3[] Directions = { Vector3.forward, Vector3.right, Vector3.left, Vector3.back };

        readonly List<Mesh> _meshes = new List<Mesh>(4);
        readonly List<Material> _materials = new List<Material>(3);
        MeshFilter _shell;
        Mesh _original, _frame;
        Transform _scenery;

        public int RoomIndex { get; private set; }
        public Vector3 Axis => transform.forward;
        public float Width { get; private set; }
        public int ExtraTriangles { get; private set; }
        public int ExtraRenderers => _scenery != null ? _scenery.childCount : 0;
        public int NetTriangles => ExtraTriangles + _frameTriangles - 12;
        public Collider Barrier { get; private set; }
        int _frameTriangles;
        bool _authoring;

        struct Spot
        {
            public Transform Room;
            public MeshRenderer Wall;
            public int RoomIndex;
            public Vector3 Direction;
            public float Across, Along, Score;
        }

        // Attach only the baked frame and scenery. Persistent resources are not owned
        // by this component and must survive floor teardown.
        internal static FortressVista AttachPrepared(Transform host, MeshFilter shell, Mesh original, Mesh frame,
            Transform scenery, int roomIndex, float width, int extraTriangles, int frameTriangles, Collider barrier)
        {
            if (host == null || shell == null || original == null || frame == null || scenery == null || barrier == null)
                throw new InvalidOperationException("Incomplete fixed fortress watch vista");
            var view = host.gameObject.AddComponent<FortressVista>();
            view.RoomIndex=roomIndex; view.Width=width; view.ExtraTriangles=extraTriangles;
            view._frameTriangles=frameTriangles; view.Barrier=barrier; view._shell=shell;
            view._original=original; view._frame=frame; view._scenery=scenery;
            view.SetSceneryVisible(true);
            return view;
        }
        public static FortressVista Install(Transform world, FloorLayout layout)
        {
            if (!Application.isPlaying || world == null || world.name != "Dungeon_L3" ||
                layout == null || layout.Rooms.Count < 6 || layout.Rooms.Count > 9 ||
                layout.Cells.Count != layout.Rooms.Count || layout.Depth.Count != layout.Rooms.Count ||
                !Pick(world, layout, out var spot)) return null;
            var host = new GameObject("FortressVista_Dozor");
            host.transform.SetParent(spot.Room, false);
            host.transform.localPosition = spot.Direction * spot.Along;
            host.transform.localRotation = Quaternion.LookRotation(spot.Direction);
            var view = host.AddComponent<FortressVista>();
            try
            {
                view.RoomIndex = spot.RoomIndex;
                view.Width = spot.Across + Thickness * 2f;
                view._shell = spot.Wall.GetComponent<MeshFilter>();
                view._original = view._shell.sharedMesh;
                view.Barrier = spot.Wall.GetComponent<BoxCollider>();
                view._scenery = new GameObject("View only - lost watch and broken span").transform;
                view._scenery.SetParent(view.transform, false);
                view._scenery.gameObject.SetActive(false);
                if(PreparedFortressVista.TryGet(view.Width,view.transform,view._shell.transform,spot.Wall.sharedMaterial,out var savedFrame,out var savedScenery))
                {
                    view._frame=savedFrame;view._frameTriangles=(int)savedFrame.GetIndexCount(0)/3;
                    view.MountPreparedScenery(savedScenery);
                    Debug.Log($"[Prepared F3 watch vista] MOUNT_PASS width={view.Width:R}; room={view.RoomIndex}; tris={view.NetTriangles}");
                }
                else
                {
                    view.Frame();
                    view.Compose(spot.Wall.sharedMaterial);
                }
                if (view.ExtraRenderers != ExtraRendererLimit || view.NetTriangles > ExtraTriangleLimit)
                {
                    Destroy(host);
                    return null;
                }
                view.SetSceneryVisible(true);
                return view;
            }
            catch (Exception error)
            {
                view.SetSceneryVisible(false);
                Destroy(host);
                Debug.LogWarning("[Fortress vista] Left original wall: " + error.GetType().Name);
                return null;
            }
        }

        static bool Pick(Transform world, FloorLayout layout, out Spot result)
        {
            result = default;
            float best = float.NegativeInfinity;
            for (int i = 0; i < layout.Rooms.Count; ++i)
            {
                if (i == layout.Start || i == layout.Stairs) continue;
                var cell = layout.Cells[i];
                var room = world.Find($"Room_{cell.x}_{cell.y}");
                if (room == null || room.Find("FortressVista_Dozor") != null ||
                    Quaternion.Angle(room.rotation, Quaternion.identity) > .01f ||
                    (room.lossyScale-Vector3.one).sqrMagnitude > .0001f) continue;
                var b = layout.Rooms[i];
                if (Mathf.Abs(b.size.y-Height) > .01f || (room.position - b.center + Vector3.up*Height*.5f).sqrMagnitude > .0001f)
                    continue;
                for (int k = 0; k < Directions.Length; ++k)
                {
                    var n = Directions[k];
                    var right = Vector3.Cross(Vector3.up,n);
                    float across = Mathf.Abs(n.z) > .5f ? b.size.x : b.size.z;
                    float along = (Mathf.Abs(n.z) > .5f ? b.size.z : b.size.x) * .5f;
                    if (Vector3.Dot(n,layout.TransitionEntrance-room.position) > along-.7f &&
                        Mathf.Abs(Vector3.Dot(right,layout.TransitionEntrance-room.position)) < across*.5f+.5f) continue;
                    if (!Exterior(layout,i,room.position+n*along,n,right)) continue;
                    var wall = FindSolidWall(room,n,right,across,along);
                    if (wall == null) continue;
                    // Deeper, wider rooms read best. North/east on ties; west may have existing equipment.
                    float score = layout.Depth[i]*2.1f + across*.23f + along*.21f + (k==0 ? 1f : k==1 ? .35f : 0f);
                    if (score <= best) continue;
                    best = score;
                    result = new Spot {Room=room,Wall=wall,RoomIndex=i,Direction=n,Across=across,Along=along,Score=score};
                }
            }
            return result.Wall != null;
        }

        static bool Exterior(FloorLayout layout,int i,Vector3 jamb,Vector3 n,Vector3 right)
        {
            // Major geometry starts 2.45 metres beyond the face. The near reveal stays within the wall width.
            // Do not put even non-solid scenery over another usable room/corridor.
            for (int j=0; j<layout.Rooms.Count; ++j)
            {
                if (j==i) continue;
                var rb = layout.Rooms[j];
                var d = rb.center-jamb;
                float z = Vector3.Dot(d,n);
                float hz = Mathf.Abs(n.z)>.5f ? rb.extents.z : rb.extents.x;
                if (z+hz+.45f < 2.4f || z-hz-.45f > ExtentZ) continue;
                float x = Mathf.Abs(Vector3.Dot(d,right));
                float hx = Mathf.Abs(n.z)>.5f ? rb.extents.x : rb.extents.z;
                if (x-hx-.50f < ExtentX) return false;
            }
            return true;
        }

        static MeshRenderer FindSolidWall(Transform room,Vector3 n,Vector3 right,float across,float along)
        {
            MeshRenderer match = null;
            foreach (Transform t in room)
            {
                if (t.name!="Wall" || !t.gameObject.activeSelf || (t.localPosition-(n*(along+Thickness*.5f)+Vector3.up*Height*.5f)).sqrMagnitude>.0001f ||
                    Quaternion.Angle(t.localRotation,Quaternion.identity)>.01f ||
                    Mathf.Abs(Vector3.Dot(t.localScale,n))<.295f ||
                    Mathf.Abs(Mathf.Abs(Vector3.Dot(t.localScale,n))-Thickness)>.006f ||
                    Mathf.Abs(Mathf.Abs(Vector3.Dot(t.localScale,right))-(across+2f*Thickness))>.01f ||
                    Mathf.Abs(t.localScale.y-Height)>.006f) continue;
                var r=t.GetComponent<MeshRenderer>();
                var m=t.GetComponent<MeshFilter>()?.sharedMesh;
                var c=t.GetComponent<BoxCollider>();
                if(r==null || !r.enabled || r.sharedMaterials.Length!=1 || r.sharedMaterial==null ||
                    !r.sharedMaterial.HasProperty("_BaseColor") || !r.sharedMaterial.HasProperty("_Surface") ||
                    r.sharedMaterial.GetFloat("_Surface") > .01f || c==null || !c.enabled || c.isTrigger ||
                    (c.size-Vector3.one).sqrMagnitude>.0001f || c.center.sqrMagnitude>.0001f ||
                    m==null || m.subMeshCount!=1 || m.GetIndexCount(0)!=36 ||
                    m.bounds.center.sqrMagnitude>.0001f || (m.bounds.size-Vector3.one).sqrMagnitude>.0001f) continue;
                if (match!=null) return null;
                match=r;
            }
            return match;
        }

        public void SetSceneryVisible(bool on)
        {
            if (_shell!=null && _original!=null) _shell.sharedMesh = on && _frame!=null ? _frame : _original;
            if (_scenery!=null) _scenery.gameObject.SetActive(on);
        }

        void Frame()
        {
            // One obvious continuous masonry sill at 2.66 m, wholly below the visual aperture.
            // Re-space the render vertices in metres, but preserve the exact BoxCollider thickness/bounds.
            var f=new Batch();
            float half=Width*.5f, aperture=Mathf.Min(half-1.10f,3.52f);
            f.Box(new Vector3(0,SillHeight*.5f,Thickness*.5f),new Vector3(Width,SillHeight,Thickness));
            float support=half-aperture;
            f.Box(new Vector3(-half+support*.5f,(SillHeight+Height)*.5f,Thickness*.5f),
                  new Vector3(support,Height-SillHeight,Thickness));
            f.Box(new Vector3(half-support*.5f,(SillHeight+Height)*.5f,Thickness*.5f),
                  new Vector3(support,Height-SillHeight,Thickness));
            float[] x={-aperture,-aperture+.68f,-aperture+1.23f,aperture-1.22f,aperture-.64f,aperture};
            float[] y={3.86f,4.27f,4.51f,4.51f,4.29f,3.94f};
            for (int i=0;i<x.Length-1;++i)
                f.Extrude(new Vector2(x[i],y[i]),new Vector2(x[i],Height),new Vector2(x[i+1],Height),
                    new Vector2(x[i+1],y[i+1]),0,Thickness);
            _frame=Make("Watch window (original visible shell, collider untouched)",f);
            _frameTriangles=f.F.Count/3;
            var pts=new List<Vector3>(f.P.Count);
            for (int i=0;i<f.P.Count;++i) pts.Add(_shell.transform.InverseTransformPoint(transform.TransformPoint(f.P[i])));
            _frame.SetVertices(pts);
            _frame.RecalculateNormals();
            _frame.RecalculateBounds();
            if(!_authoring && !PreparedFixedFortress.EditorCaptureRequested)_frame.UploadMeshData(true);
        }

        void Compose(Material stock)
        {
            var near=new Batch();
            // The threshold sits behind the original wall, never protruding through the reachable side.
            float edge=Mathf.Min(Width*.5f-1.10f,3.52f);
            near.Box(new Vector3(0,2.52f,.99f),new Vector3(edge*2.08f,.28f,1.30f));
            near.Box(new Vector3(-edge+.10f,3.50f,1.17f),new Vector3(.40f,1.68f,1.63f));
            near.Box(new Vector3(edge-.06f,3.39f,1.14f),new Vector3(.48f,1.48f,1.62f));
            near.Box(new Vector3(-edge+.31f,4.31f,.96f),new Vector3(.62f,.35f,1.23f));
            near.Box(new Vector3(edge-.30f,4.29f,.95f),new Vector3(.65f,.30f,1.22f));
            near.Box(new Vector3(-5.26f,3.77f,4.55f),new Vector3(1.41f,9.0f,2.15f));
            near.Box(new Vector3(5.45f,4.31f,5.40f),new Vector3(1.43f,10.8f,2.70f));
            near.Box(new Vector3(-2.76f,3.93f,6.06f),new Vector3(1.81f,.46f,5.91f));
            near.Box(new Vector3(-3.61f,4.30f,6.03f),new Vector3(.32f,.42f,5.82f));
            near.Box(new Vector3(-1.91f,4.22f,5.40f),new Vector3(.27f,.25f,3.93f));
            near.Box(new Vector3(-2.88f,3.04f,8.35f),new Vector3(1.09f,1.82f,.70f));
            near.Box(new Vector3(-3.43f,1.31f,8.35f),new Vector3(.96f,5.24f,1.05f));
            // The visible gap is deliberate. No deck from the player platform to the opposite gate.
            near.Box(new Vector3(-2.25f,3.73f,8.57f),new Vector3(.87f,.34f,1.07f));

            var keep=new Batch();
            keep.Box(new Vector3(0,5.18f,13.4f),new Vector3(5.2f,.81f,3.23f));
            keep.Box(new Vector3(-2.73f,3.71f,14.8f),new Vector3(2.23f,11.1f,3.22f));
            keep.Box(new Vector3(2.62f,3.72f,14.8f),new Vector3(2.34f,11.2f,3.28f));
            keep.Box(new Vector3(-2.61f,9.32f,14.79f),new Vector3(2.66f,.44f,3.68f));
            keep.Box(new Vector3(2.74f,9.38f,14.81f),new Vector3(2.52f,.52f,3.53f));
            keep.Box(new Vector3(-3.42f,9.88f,14.82f),new Vector3(.56f,1.07f,3.22f));
            keep.Box(new Vector3(3.28f,9.88f,14.79f),new Vector3(.58f,1.04f,3.24f));
            keep.Box(new Vector3(-1.91f,9.77f,14.3f),new Vector3(.40f,.87f,1.25f));
            keep.Box(new Vector3(2.0f,9.76f,14.25f),new Vector3(.45f,.79f,1.28f));
            keep.Arch(0,13.55f,6.8f,1.52f,.56f,1.58f,9);
            keep.Box(new Vector3(-1.74f,5.97f,13.55f),new Vector3(.41f,1.67f,1.64f));
            keep.Box(new Vector3(1.74f,5.97f,13.55f),new Vector3(.41f,1.67f,1.64f));
            // Bridge hangers anchored visibly into a tower face. These are solid 3D shapes with no physics.
            keep.Beam(new Vector3(-3.28f,8.92f,13.12f),new Vector3(-2.06f,5.8f,10.42f),.16f);
            keep.Beam(new Vector3(3.21f,8.95f,13.20f),new Vector3(2.31f,5.77f,10.43f),.16f);
            keep.Box(new Vector3(0,5.47f,11.99f),new Vector3(4.10f,.45f,3.11f));
            keep.Box(new Vector3(-1.91f,5.91f,11.88f),new Vector3(.27f,.54f,2.86f));
            keep.Box(new Vector3(1.91f,5.89f,12.12f),new Vector3(.28f,.47f,2.17f));
            keep.Box(new Vector3(.1f,9.23f,14.24f),new Vector3(4.32f,.36f,.61f));

            var far=new Batch();
            far.Box(new Vector3(0,6.9f,36.98f),new Vector3(49.8f,31.0f,2.72f));
            far.Box(new Vector3(0,-5.62f,21f),new Vector3(34.0f,.85f,27.0f));
            far.Tower(-6.48f,20.05f,-5.55f,18.55f,2.79f,4.02f);
            far.Tower(7.21f,21.5f,-5.55f,17.4f,2.77f,4.44f);
            far.Tower(.54f,24.2f,-1.30f,15.29f,3.22f,3.9f);
            far.Tower(-12.4f,22.72f,-5.56f,18.5f,3.7f,4.43f);
            far.Tower(13.71f,24.4f,-5.56f,19.7f,3.76f,4.94f);
            far.Box(new Vector3(-9.7f,5.74f,21.3f),new Vector3(5.15f,6.5f,1.58f));
            far.Box(new Vector3(10.24f,6.3f,22.95f),new Vector3(5.23f,8.1f,1.53f));
            far.Box(new Vector3(-4.27f,6.8f,25.22f),new Vector3(7.80f,7.23f,1.92f));
            far.Box(new Vector3(4.69f,7.1f,26.24f),new Vector3(4.78f,7.73f,1.86f));
            far.Box(new Vector3(-9.68f,9.15f,21.28f),new Vector3(5.48f,.33f,2.15f));
            far.Box(new Vector3(10.36f,10.48f,22.88f),new Vector3(5.51f,.35f,2.14f));

            Show("Dark reveal and ruined near bridgehead",near,stock,new Color(.24f,.27f,.31f),new Color(.018f,.024f,.03f));
            Show("Gated guard towers and suspended span",keep,stock,new Color(.53f,.47f,.40f),new Color(.143f,.111f,.080f));
            Show("Far garrison roofs in the cavern",far,stock,new Color(.49f,.55f,.57f),new Color(.206f,.229f,.237f));
        }

        Mesh Make(string name,Batch b)
        {
            var mesh=ReferenceMesh.Make(name,b.P,b.F);
            _meshes.Add(mesh);
            return mesh;
        }

        void Show(string name,Batch b,Material stock,Color baseColor,Color emission)
        {
            var mesh=Make(name,b);
            if(!_authoring && !PreparedFixedFortress.EditorCaptureRequested)mesh.UploadMeshData(true);
            var mat=CreateSceneryMaterial(name+" [opaque]",stock,baseColor,emission);
            _materials.Add(mat);
            var go=new GameObject(name);
            go.transform.SetParent(_scenery,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();
            r.sharedMaterial=mat;
            r.shadowCastingMode=ShadowCastingMode.Off;
            r.receiveShadows=false;
            r.lightProbeUsage=LightProbeUsage.Off;
            r.reflectionProbeUsage=ReflectionProbeUsage.Off;
            ExtraTriangles+=b.F.Count/3;
        }

        internal static Material CreateSceneryMaterial(string name,Material stock,Color baseColor,Color emission)
        {
            var mat=new Material(stock){name=name};
            mat.SetColor("_BaseColor",baseColor);
            mat.SetFloat("_Metallic",0);
            mat.SetFloat("_Smoothness",.07f);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor",emission);
            return mat;
        }

        internal static Material CreateSceneryMaterialForIndex(string name,Material stock,int index)
        {
            switch(index)
            {
                case 0:return CreateSceneryMaterial(name,stock,new Color(.24f,.27f,.31f),new Color(.018f,.024f,.03f));
                case 1:return CreateSceneryMaterial(name,stock,new Color(.53f,.47f,.40f),new Color(.143f,.111f,.080f));
                case 2:return CreateSceneryMaterial(name,stock,new Color(.49f,.55f,.57f),new Color(.206f,.229f,.237f));
                default:throw new InvalidOperationException("Unknown vista palette");
            }
        }
        void MountPreparedScenery(PreparedFortressVista.SceneryRow saved)
        {
            string[] names={"Dark reveal and ruined near bridgehead","Gated guard towers and suspended span","Far garrison roofs in the cavern"};
            for(int i=0;i<3;i++)
            {
                var go=new GameObject(names[i]);go.transform.SetParent(_scenery,false);
                var mesh=saved.meshes[i];go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var r=go.AddComponent<MeshRenderer>();
                if(!PreparedFortressVista.PreparedMaterial(saved,i,out bool clone,out bool legacyColor))throw new InvalidOperationException("Vista material drift");
                Material mat=saved.materials[i];
                if(clone)
                {
                    mat=CreateSceneryMaterialForIndex(mat.name,saved.stock,i);
                    _materials.Add(mat);
                }
                r.sharedMaterial=mat;
                if(!clone&&legacyColor)
                {
                    var props=new MaterialPropertyBlock();props.SetVector("_Color",(Vector4)saved.stock.GetColor("_Color"));r.SetPropertyBlock(props);
                }
                r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
                r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
                ExtraTriangles+=(int)mesh.GetIndexCount(0)/3;
            }
        }

#if UNITY_EDITOR
        // Every possible wall comes from the 45 validated saved room shells. Reproduce
        // original host/wall transforms at every 4x4 grid cell, including world-offset rounding.
        internal static void CollectPreparedVariants(SavedDungeonAssets assets,List<PreparedFortressVista.FrameRow> frames,List<PreparedFortressVista.SceneryRow> scenery)
        {
            if(assets==null||assets.FortressRooms==null||assets.FortressRooms.Length!=45)
                throw new InvalidOperationException("FortressVista needs all saved room variants");
            var keys=new HashSet<string>();
            var preview=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var root=new GameObject("Fortress vista authoring preview"){hideFlags=HideFlags.HideAndDontSave};
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root,preview);
            root.transform.position=DungeonManager.Origin;
            try
            {
                foreach(var block in assets.FortressRooms)
                {
                    if(block==null)throw new InvalidOperationException("Missing fortress shell");
                    var size=block.RoomSize;
                    foreach(var direction in Directions)
                    {
                        var right=Vector3.Cross(Vector3.up,direction);
                        float across=Mathf.Abs(direction.z)>.5f?size.x:size.y;
                        float along=(Mathf.Abs(direction.z)>.5f?size.y:size.x)*.5f;
                        var source=FindSolidWall(block.transform,direction,right,across,along);
                        if(source==null)continue; // actual opening or unsupported wall, as Pick
                        var stock=source.sharedMaterial;
                        if(!UnityEditor.EditorUtility.IsPersistent(stock))throw new InvalidOperationException("Nonpersistent fortress wall stock");
                        var room=new GameObject("Room");room.transform.SetParent(root.transform,false);
                        var wall=new GameObject("Wall");wall.transform.SetParent(room.transform,false);
                        wall.transform.SetLocalPositionAndRotation(source.transform.localPosition,source.transform.localRotation);
                        wall.transform.localScale=source.transform.localScale;
                        var shell=wall.AddComponent<MeshFilter>();shell.sharedMesh=source.GetComponent<MeshFilter>().sharedMesh;
                        var host=new GameObject("FortressVista_Dozor");host.transform.SetParent(room.transform,false);
                        host.transform.localPosition=direction*along;host.transform.localRotation=Quaternion.LookRotation(direction);
                        var view=host.AddComponent<FortressVista>();view._authoring=true;view._shell=shell;view.Width=across+Thickness*2f;
                        try
                        {
                            for(int x=0;x<FloorGenerator.Grid;x++)for(int z=0;z<FloorGenerator.Grid;z++)
                            {
                                room.transform.position=FloorGenerator.CellCenter(DungeonManager.Origin,new Vector2Int(x,z));
                                string key=PreparedFortressVista.FrameKey(view.Width,view.transform,wall.transform);
                                if(!keys.Add(key))continue;
                                view.Frame();
                                if(view._frameTriangles!=96)throw new InvalidOperationException("Unexpected watch window triangles");
                                frames.Add(new PreparedFortressVista.FrameRow{key=key,mesh=view._frame});
                                view._meshes.Clear();view._frame=null;
                            }
                            if(!scenery.Exists(s=>s.width==view.Width&&s.stock==stock))
                            {
                                string sig=PreparedFortressVista.MaterialSignature(stock,out var tex);
                                if(sig==null)throw new InvalidOperationException("Unsupported fortress vista material property");
                                view._scenery=new GameObject("View only - lost watch and broken span").transform;
                                view._scenery.SetParent(view.transform,false);view._scenery.gameObject.SetActive(false);
                                view.Compose(stock);
                                if(view.ExtraRenderers!=3||view.ExtraTriangles+96-12>ExtraTriangleLimit)
                                    throw new InvalidOperationException("Unexpected fortress vista scenic geometry");
                                scenery.Add(new PreparedFortressVista.SceneryRow{width=view.Width,stock=stock,signature=sig,stockTextures=tex,meshes=view._meshes.ToArray(),materials=view._materials.ToArray()});
                                view._meshes.Clear();view._materials.Clear();
                            }
                        }
                        finally{DestroyImmediate(room);}
                    }
                }
            }
            finally{DestroyImmediate(root);UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(preview);}
            frames.Sort((a,b)=>string.CompareOrdinal(a.key,b.key));
            scenery.Sort((a,b)=>{int i=a.width.CompareTo(b.width);if(i!=0)return i;
                return string.CompareOrdinal(UnityEditor.AssetDatabase.GetAssetPath(a.stock),UnityEditor.AssetDatabase.GetAssetPath(b.stock));});
        }
#endif

        void OnDestroy()
        {
            SetSceneryVisible(false);
            foreach(var m in _meshes) if(m!=null) Destroy(m);
            foreach(var m in _materials) if(m!=null) Destroy(m);
        }

        // Adds only opaque triangles to combined renderer batches. No per-piece GameObjects or colliders.
        sealed class Batch
        {
            public readonly List<Vector3> P=new List<Vector3>(512);
            public readonly List<int> F=new List<int>(768);
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int i=P.Count; P.Add(a);P.Add(b);P.Add(c);P.Add(d);
                F.Add(i);F.Add(i+1);F.Add(i+2);F.Add(i);F.Add(i+2);F.Add(i+3);
            }
            public void Extrude(Vector2 a,Vector2 b,Vector2 c,Vector2 d,float near,float far)
            {
                Vector3 At(Vector2 v,float z)=>new Vector3(v.x,v.y,z);
                var a0=At(a,near); var b0=At(b,near); var c0=At(c,near); var d0=At(d,near);
                var a1=At(a,far);  var b1=At(b,far);  var c1=At(c,far);  var d1=At(d,far);
                Quad(a0,b0,c0,d0); Quad(d1,c1,b1,a1);
                Quad(a0,a1,b1,b0); Quad(b0,b1,c1,c0); Quad(c0,c1,d1,d0); Quad(d0,d1,a1,a0);
            }
            public void Box(Vector3 center,Vector3 size)
            {
                var h=size*.5f;
                Extrude(new Vector2(center.x-h.x,center.y-h.y),new Vector2(center.x-h.x,center.y+h.y),
                    new Vector2(center.x+h.x,center.y+h.y),new Vector2(center.x+h.x,center.y-h.y),
                    center.z-h.z,center.z+h.z);
            }
            public void Beam(Vector3 a,Vector3 b,float w)
            {
                var d=b-a;
                var rotation=Quaternion.FromToRotation(Vector3.up,d.normalized);
                int begin=P.Count;
                Box(Vector3.zero,new Vector3(w,d.magnitude,w));
                var center=(a+b)*.5f;
                for(int i=begin;i<P.Count;++i)P[i]=center+rotation*P[i];
            }
            public void Tower(float x,float z,float y,float h,float w,float d)
            {
                var foot=new Vector3(x,y,z);
                Box(foot+Vector3.up*(h*.44f),new Vector3(w,h*.88f,d));
                Box(foot+Vector3.up*(h*.58f),new Vector3(w+.24f,.32f,d+.22f));
                Box(foot+Vector3.up*(h*.86f),new Vector3(w+.49f,.43f,d+.47f));
                Box(foot+new Vector3(-w*.32f,h*.928f,0),new Vector3(w*.39f,h*.135f,d*.86f));
                Box(foot+new Vector3(w*.33f,h*.91f,d*.14f),new Vector3(w*.32f,h*.083f,d*.69f));
            }
            public void Arch(float x,float z,float y,float r,float extra,float depth,int n)
            {
                for(int i=0;i<n;++i)
                {
                    float a=Mathf.PI*i/n+.006f,b=Mathf.PI*(i+1)/n-.006f;
                    Vector2 At(float t,float tR) => new Vector2(x+Mathf.Cos(t)*tR,y+Mathf.Sin(t)*tR);
                    Extrude(At(a,r),At(b,r),At(b,r+extra),At(a,r+extra),z-depth*.5f,z+depth*.5f);
                }
            }
        }
    }
}

