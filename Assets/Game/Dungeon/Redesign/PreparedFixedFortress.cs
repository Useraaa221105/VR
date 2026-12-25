using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using System.IO;
using System.Reflection;
#endif

namespace Podz
{
    // Exact final static layers of the one authored fortress. The game retains its
    // own room shells, gameplay objects and interactive colliders. No transient
    // mesh/material is owned by a mounted layer.
    public sealed class PreparedFixedFortress : ScriptableObject
    {
        const string Key = "Locations/PreparedFixedFortress/Catalog";
        const string RHName="Redesign — walkable foreground and cavern skyline";
        [Serializable] class BlockValue {
            public string name; public int kind;
            public Vector4 vector; public float scalar; public Texture texture;
            public Vector4[] vectors;
            public void Apply(MaterialPropertyBlock block) {
                if(kind==0)block.SetFloat(name,scalar);
                else if(kind==1)block.SetVector(name,vector);
                else if(kind==2)block.SetTexture(name,texture);
                else if(kind==3)block.SetVectorArray(name,vectors);
            }
        }
        [Serializable] class SuspensionRow {public Vector3 scale;public Mesh mesh;public Material[] materials;public BlockValue[] block;public int vertexCount;}
        [SerializeField] SuspensionRow[] suspensions;
        [Serializable] class BlockRow {public string path;public BlockValue[] values;}
        [Serializable] class Layer {public string name;public GameObject prefab;public BlockRow[] blocks;}
        // Layer -1 = existing world, 0 = RH, 1 = Atmosphere, 2 = watch, 3 = Blue.
        [Serializable] class Target {
            public int layer;public string path;public int ordinal;
            public Vector3 localPosition,localScale; public Quaternion localRotation;
        }
        [SerializeField] string layoutSignature;
        [SerializeField] Layer[] layers;
        [SerializeField] Target[] hidden,piers;
        [SerializeField] Target watchParent,watchShell;
        [SerializeField] Mesh watchOriginal,watchFrame;
        [SerializeField] int watchRoom,watchExtraTriangles,watchFrameTriangles;
        [SerializeField] float watchWidth;
        [SerializeField] int atmosphereRooms,atmospherePassages,atmosphereTriangles,rhTriangles;
        [SerializeField] float edgeLength;
        [SerializeField] Vector3[] edgePoints,edgeNormals;

        static string Signature(Transform world,FloorLayout layout) {
            if(layout==null||layout.Rooms.Count!=8||layout.Cells.Count!=8||layout.Depth.Count!=8)return null;
            var b=new StringBuilder("FixedFortress-v1");
            void F(float f)=>b.Append('/').Append(BitConverter.SingleToInt32Bits(f).ToString("X8"));
            void V(Vector3 v){F(v.x);F(v.y);F(v.z);}
            b.Append('/').Append(layout.Start).Append('/').Append(layout.Stairs);
            for(int i=0;i<8;i++){
                V(world.InverseTransformPoint(layout.Rooms[i].center));V(layout.Rooms[i].size);
                b.Append('/').Append(layout.Cells[i].x).Append('/').Append(layout.Cells[i].y).Append('/').Append(layout.Depth[i]);
            }
            var mouths=new List<string>();
            foreach(var mouth in layout.Mouths){
                var local=world.InverseTransformPoint(mouth.Center);var forward=world.InverseTransformDirection(mouth.Outward);
                var p=new StringBuilder();foreach(float f in new[]{local.x,local.y,local.z,forward.x,forward.y,forward.z})
                    p.Append('/').Append(BitConverter.SingleToInt32Bits(f).ToString("X8"));
                mouths.Add(p.ToString());
            }
            mouths.Sort(StringComparer.Ordinal);foreach(var mouth in mouths)b.Append(mouth);
            V(world.InverseTransformPoint(layout.TransitionEntrance));V(world.InverseTransformDirection(layout.TransitionForward));
            return b.ToString();
        }

        static string PathOf(Transform root,Transform t) {
            var parts=new List<string>();
            while(t!=root) {
                if(t==null||t.parent==null)throw new InvalidOperationException("Object outside fixed layer");
                int index=0;
                for(int i=0;i<t.GetSiblingIndex();i++)if(t.parent.GetChild(i).name==t.name)index++;
                parts.Add(Uri.EscapeDataString(t.name)+":"+index);t=t.parent;
            }
            parts.Reverse();return string.Join("/",parts);
        }
        static Transform Resolve(Transform root,string path) {
            if(root==null||path==null)return null;
            if(path.Length==0)return root;
            foreach(string part in path.Split('/')){
                int colon=part.LastIndexOf(':');
                if(colon<0||!int.TryParse(part.Substring(colon+1),out int k)||k<0)return null;
                string name=Uri.UnescapeDataString(part.Substring(0,colon));Transform found=null;
                foreach(Transform c in root)if(c.name==name&&k--==0){found=c;break;}
                if(found==null)return null;root=found;
            }
            return root;
        }
        static Transform TargetTransform(Target t,Transform world,Transform[] roots) {
            if(t==null||t.layer < -1||t.layer>=roots.Length)return null;
            var x=Resolve(t.layer<0?world:roots[t.layer],t.path);
            if(x==null||(x.localPosition-t.localPosition).sqrMagnitude>1e-7f||
               (x.localScale-t.localScale).sqrMagnitude>1e-7f||Quaternion.Angle(x.localRotation,t.localRotation)>.02f)return null;
            return x;
        }
        static T TargetComponent<T>(Target t,Transform world,Transform[] roots) where T:Component{
            var x=TargetTransform(t,world,roots);
            if(x==null)return null;
            var c=x.GetComponents<T>();return t.ordinal>=0&&t.ordinal<c.Length?c[t.ordinal]:null;
        }

        static bool NoGameActors(GameObject prefab) =>
            prefab.GetComponentsInChildren<Monster>(true).Length==0 &&
            prefab.GetComponentsInChildren<Hazard>(true).Length==0 &&
            prefab.GetComponentsInChildren<Chest>(true).Length==0 &&
            prefab.GetComponentsInChildren<Portal>(true).Length==0;

        public static bool EditorCaptureRequested {
            get {
#if UNITY_EDITOR
                return SessionState.GetBool("Podz.CaptureFixedFortress",false);
#else
                return false;
#endif
            }
        }

        // SurfaceAll used to clone the authored rod solely for fixed metre UVs.
        // Only its immutable visual is shared here; the live trap remains untouched.
        public static bool TryApplySuspension(MeshRenderer r)
        {
            if(EditorCaptureRequested||r==null||r.name!="Wall-mounted iron suspension")return false;
            var catalog=Resources.Load<PreparedFixedFortress>(Key);
            if(catalog==null||catalog.suspensions==null)return false;
            var f=r.GetComponent<MeshFilter>();
            if(f==null||f.sharedMesh==null)return false;
            foreach(var row in catalog.suspensions)
            {
                if(row==null||row.mesh==null||row.materials==null||row.materials.Any(m=>m==null)||
                    row.block==null||row.vertexCount!=f.sharedMesh.vertexCount||
                    (r.transform.lossyScale-row.scale).sqrMagnitude>1e-7f)continue;
                f.sharedMesh=row.mesh;r.sharedMaterials=row.materials;
                var block=new MaterialPropertyBlock();foreach(var value in row.block)value.Apply(block);
                r.SetPropertyBlock(block);
                return true;
            }
            return false;
        }
        // The caller invokes this instead of all four legacy F3 art installers.
        // Validate references against the world and assets before adding anything.
        public static bool TryMount(Transform world,FloorLayout layout) {
            if(EditorCaptureRequested)return false;
            var data=Resources.Load<PreparedFixedFortress>(Key);
            if(data==null)throw new InvalidOperationException("[Fixed fortress] Prepared catalogue missing.");
            return data.Mount(world,layout);
        }
        bool Mount(Transform world,FloorLayout layout) {
            if(world==null||world.name!="Dungeon_L3"||layoutSignature!=Signature(world,layout)||layers==null||layers.Length!=4||
               layers[0]?.prefab==null||layers[1]?.prefab==null||hidden==null||piers==null||
               edgePoints==null||edgeNormals==null||edgePoints.Length!=edgeNormals.Length)
                throw new InvalidOperationException("[Fixed fortress] Wrong layout or incomplete catalogue.");
            var roots=layers.Select(l=>l?.prefab==null?null:l.prefab.transform).ToArray();
            foreach(var layer in layers) {
                if(layer==null||layer.prefab==null)continue;
                if(!NoGameActors(layer.prefab)||layer.blocks==null)throw new InvalidOperationException("Invalid fixed fortress visual layer.");
                foreach(var f in layer.prefab.GetComponentsInChildren<MeshFilter>(true))
                    if(f.sharedMesh==null)throw new InvalidOperationException("Missing fixed fortress mesh "+f.name);
                foreach(var r in layer.prefab.GetComponentsInChildren<MeshRenderer>(true))
                    if(r.sharedMaterials.Any(m=>m==null))throw new InvalidOperationException("Missing fixed fortress material "+r.name);
                foreach(var row in layer.blocks)
                    if(Resolve(layer.prefab.transform,row.path)?.GetComponent<MeshRenderer>()==null||row.values==null)
                        throw new InvalidOperationException("Missing fixed fortress shader binding.");
            }
            foreach(var t in hidden)if(TargetComponent<Renderer>(t,world,roots)==null)
                throw new InvalidOperationException("Fixed fortress hidden mask mismatch "+t.path);
            foreach(var t in piers)if(TargetComponent<BoxCollider>(t,world,roots)==null)
                throw new InvalidOperationException("Fixed fortress arch collider mismatch "+t.path);
            var shell=roots[2]!=null?TargetComponent<MeshFilter>(watchShell,world,roots):null;
            var parent=roots[2]!=null?TargetTransform(watchParent,world,roots):null;
            if(roots[2]!=null&&(shell==null||parent==null||watchOriginal==null||watchFrame==null||
                shell.GetComponent<BoxCollider>()==null||shell.sharedMesh!=watchOriginal||
                roots[2].Find("View only - lost watch and broken span")==null))
                throw new InvalidOperationException("Fixed fortress watch shell mismatch.");
            if(roots[1].Find("Three opaque same-scene detail layers")==null)
                throw new InvalidOperationException("Fixed fortress atmosphere layer mismatch.");
            if(world.Find(RHName)!=null||world.Find("Atmosphere_RenderOnly")!=null||world.Find(BlueVistas.RootName)!=null)
                throw new InvalidOperationException("Duplicate fortress visual layer.");

            var live=new Transform[4];
            RedesignView view=null;
            try {
                for(int i=0;i<4;i++){
                    var layer=layers[i];if(layer==null||layer.prefab==null)continue;
                    var node=Object.Instantiate(layer.prefab,i==2?parent:world,false);
                    node.name=layer.name;live[i]=node.transform;
                    foreach(var row in layer.blocks){
                        var r=Resolve(node.transform,row.path).GetComponent<MeshRenderer>();
                        var block=new MaterialPropertyBlock();
                        foreach(var v in row.values)v.Apply(block);
                        r.SetPropertyBlock(block);
                    }
                }
                if(shell!=null)
                    FortressVista.AttachPrepared(live[2],shell,watchOriginal,watchFrame,
                        live[2].Find("View only - lost watch and broken span"),watchRoom,watchWidth,
                        watchExtraTriangles,watchFrameTriangles,shell.GetComponent<BoxCollider>());
                DungeonAtmosphereOverlay.AttachPrepared(live[1],live[1].Find("Three opaque same-scene detail layers"),
                    atmosphereRooms,atmospherePassages,atmosphereTriangles);
                view=live[0].gameObject.AddComponent<RedesignView>();
                foreach(var target in hidden)view.Hidden.Add(TargetComponent<Renderer>(target,world,live));
                foreach(var target in piers)view.ArchPierColliders.Add(TargetComponent<BoxCollider>(target,world,live));
                view.EdgeLength=edgeLength;view.Triangles=rhTriangles;view.Level=3;view.ClearCaveAir=true;
                foreach(var p in edgePoints)view.EdgeProbePoints.Add(world.TransformPoint(p));
                foreach(var n in edgeNormals)view.EdgeProbeNormals.Add(world.TransformDirection(n));
                view.Switch(true);
                Debug.Log("[Fixed fortress] MOUNT_PASS, mask="+hidden.Length+", arch colliders="+piers.Length+", no generated mesh/material");
                return true;
            }
            catch {
                if(view!=null)view.Switch(false);
                if(shell!=null)shell.sharedMesh=watchOriginal;
                foreach(var t in live)if(t!=null){t.gameObject.SetActive(false);Object.Destroy(t.gameObject);}
                throw;
            }
        }

#if UNITY_EDITOR
        const string Dir="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedFixedFortress";
        static Transform _rememberedHost;
        static HashSet<Transform> _rememberedChildren;
        // Before RedesignView.Switch: BindDungeon would add per-room lights,
        // which belong to the lighting driver and must not be baked twice.
        internal static void EditorRememberBeforeSwitch(RedesignView view) {
            if(!EditorCaptureRequested||view==null||view.Level!=3)return;
            _rememberedHost=view.transform;
            _rememberedChildren=new HashSet<Transform>();
            foreach(Transform child in view.transform)_rememberedChildren.Add(child);
        }
        static bool RetiredBank(Object o) {
            string p=AssetDatabase.GetAssetPath(o);
            foreach(string name in new[]{"PreparedFortressBeds","PreparedFortressNear","PreparedFortressBlueVistas","PreparedFortressVista","PreparedFortressPanorama","PreparedFortressRooms","PreparedFortressPassages"})
                if(p.Contains("/"+name+"/"))return true;
            return false;
        }
        static Target Describe(Component c,Transform world,Transform[] roots) {
            var t=c.transform;int layer=-1;
            for(int i=0;i<roots.Length;i++)if(roots[i]!=null&&(t==roots[i]||t.IsChildOf(roots[i]))){layer=i;break;}
            var list=t.GetComponents(c is Renderer?typeof(Renderer):c is BoxCollider?typeof(BoxCollider):c.GetType());
            return new Target{layer=layer,path=PathOf(layer<0?world:roots[layer],t),ordinal=Array.IndexOf(list,c),
                localPosition=t.localPosition,localScale=t.localScale,localRotation=t.localRotation};
        }
        static BlockValue[] CaptureBlock(MeshRenderer r) {
            var b=new MaterialPropertyBlock();r.GetPropertyBlock(b);
            if(b.isEmpty)return Array.Empty<BlockValue>();
            var values=new List<BlockValue>();var seen=new HashSet<string>();
            void Read(string n){
                if(!seen.Add(n))return;
                if(b.HasTexture(n)){var t=b.GetTexture(n);if(t!=null&&!EditorUtility.IsPersistent(t))throw new InvalidOperationException("Transient texture "+n);if(t!=null)values.Add(new BlockValue{name=n,kind=2,texture=t});}
                else if(b.HasVector(n))values.Add(new BlockValue{name=n,kind=1,vector=b.GetVector(n)});
                else if(b.HasFloat(n))values.Add(new BlockValue{name=n,kind=0,scalar=b.GetFloat(n)});
            }
            foreach(var m in r.sharedMaterials)if(m!=null&&m.shader!=null)
                for(int i=0;i<m.shader.GetPropertyCount();i++)Read(m.shader.GetPropertyName(i));
            foreach(string n in new[]{"_AtlasFloor","_StoneWeather","_StoneWeatherStrength","_AtlasOrigin","_AtlasHall","_AtlasA","_AtlasB","_AtlasC","_PreparedVistaOffset","_GrottoWall","_GrottoFloor","_GrottoWallNormal","_GrottoFloorNormal","_GrottoWallArm","_GrottoFloorArm","_GrottoRock","_GrottoShore","_GrottoActive","_OpenFirstFloor","_OpenCaveCamp","_CompositionStudy","_Color","_BaseColor"})Read(n);
            foreach(string n in new[]{"_WholeCaveLanterns","_F1RemasterCorridors","_F1PavingRooms","_F1PavingPassages","_F1DetailLamps"}){
                var a=b.GetVectorArray(n);if(a!=null&&a.Length>0)values.Add(new BlockValue{name=n,kind=3,vectors=a});
            }
            if(values.Count==0)throw new InvalidOperationException("Unsupported nonempty shader block "+r.name);
            return values.ToArray();
        }
        static void Folder(string p) {
            if(AssetDatabase.IsValidFolder(p))return;
            Folder(Path.GetDirectoryName(p).Replace('\\','/'));
            if(string.IsNullOrEmpty(AssetDatabase.CreateFolder(Path.GetDirectoryName(p).Replace('\\','/'),Path.GetFileName(p))))
                throw new IOException(p);
        }

        public static string CaptureCurrent() {
            var dm=DungeonManager.I;
            string safe=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"podz-vr-lab"))+Path.DirectorySeparatorChar;
            if(!EditorCaptureRequested||!Application.isPlaying||!SaveSystem.VrLabProfileExpected||!SaveSystem.VrLabProfileActive||
                !SaveSystem.VrLabProfileCheats||!DebugOverlay.TestMode||!Path.GetFullPath(SaveSystem.VrLabIsolatedSavePath??"").StartsWith(safe,StringComparison.OrdinalIgnoreCase)||
                dm==null||dm.Level!=3||!dm.InDungeon)
                throw new InvalidOperationException("Capture needs armed isolated F3 play.");
            var world=dm.WorldRoot;var layout=dm.Layout;
            var rh=world.Find(RHName)?.GetComponent<RedesignView>();
            var atmosphere=world.Find("Atmosphere_RenderOnly")?.GetComponent<DungeonAtmosphereOverlay>();
            var watch=world.GetComponentInChildren<FortressVista>(true);
            var blue=world.Find(BlueVistas.RootName);
            if(rh==null||atmosphere==null||_rememberedHost!=rh.transform||_rememberedChildren==null||blue==null)
                throw new InvalidOperationException("Build F3 under capture flag first; missing exact pre-switch catalogue source.");
            if(AssetDatabase.IsValidFolder(Dir))throw new InvalidOperationException("Refusing to overwrite authored fixed fortress. Review current bank first.");
            var roots=new[]{rh.transform,atmosphere.transform,watch==null?null:watch.transform,blue};
            var data=CreateInstance<PreparedFixedFortress>();data.layoutSignature=Signature(world,layout);
            if(data.layoutSignature==null)throw new InvalidOperationException("Not exactly eight fixed rooms.");
            data.layers=new Layer[4];data.rhTriangles=rh.Triangles;data.edgeLength=rh.EdgeLength;
            data.edgePoints=rh.EdgeProbePoints.Select(world.InverseTransformPoint).ToArray();
            data.edgeNormals=rh.EdgeProbeNormals.Select(world.InverseTransformDirection).ToArray();
            data.hidden=rh.Hidden.Where(r=>r!=null).Distinct().Select(r=>Describe(r,world,roots)).ToArray();
            data.piers=rh.ArchPierColliders.Where(c=>c!=null).Distinct().Select(c=>Describe(c,world,roots)).ToArray();
            data.atmosphereRooms=atmosphere.RoomAccents;data.atmospherePassages=atmosphere.PassageAccents;data.atmosphereTriangles=atmosphere.TriangleCount;
            Folder(Dir);
            var preview=EditorSceneManager.NewPreviewScene();
            var meshes=new Dictionary<Mesh,Mesh>();var materials=new Dictionary<Material,Material>();
            string bank=Dir+"/Meshes.asset", matBank=Dir+"/Materials.asset";
            AssetDatabase.CreateAsset(CreateInstance<FloorSurfaceMeshBank>(),bank);
            AssetDatabase.CreateAsset(CreateInstance<FloorSurfaceMeshBank>(),matBank);
            Mesh SaveMesh(Mesh m) {
                if(m==null)throw new InvalidOperationException("Null source mesh");
                if(EditorUtility.IsPersistent(m)&&!RetiredBank(m))return m;
                if(meshes.TryGetValue(m,out var old))return old;
                if(!m.isReadable)throw new InvalidOperationException("Capture mesh must be readable: "+m.name);
                var copy=Object.Instantiate(m);copy.name=m.name;copy.hideFlags=HideFlags.None;
                AssetDatabase.AddObjectToAsset(copy,bank);meshes.Add(m,copy);return copy;
            }
            Material SaveMaterial(Material m) {
                if(m==null)throw new InvalidOperationException("Null source material");
                if(EditorUtility.IsPersistent(m)&&!RetiredBank(m))return m;
                if(materials.TryGetValue(m,out var old))return old;
                var copy=Object.Instantiate(m);copy.name=m.name;copy.hideFlags=HideFlags.None;
                AssetDatabase.AddObjectToAsset(copy,matBank);materials.Add(m,copy);return copy;
            }
            try {
                if(watch!=null){
                    const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                    var shell=(MeshFilter)typeof(FortressVista).GetField("_shell",flags).GetValue(watch);
                    var original=(Mesh)typeof(FortressVista).GetField("_original",flags).GetValue(watch);
                    if(shell==null||original==null)throw new InvalidOperationException("Invalid watch capture");
                    data.watchParent=Describe(watch.transform.parent,world,roots);
                    data.watchShell=Describe(shell,world,roots);
                    data.watchOriginal=SaveMesh(original);data.watchFrame=SaveMesh(shell.sharedMesh);
                    data.watchRoom=watch.RoomIndex;data.watchWidth=watch.Width;data.watchExtraTriangles=watch.ExtraTriangles;
                    data.watchFrameTriangles=watch.NetTriangles-watch.ExtraTriangles+12;
                }
                var rods=world.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Wall-mounted iron suspension").ToArray();
                data.suspensions=rods.Select(r=>new SuspensionRow{
                    scale=r.transform.lossyScale,mesh=SaveMesh(r.GetComponent<MeshFilter>().sharedMesh),
                    materials=r.sharedMaterials.Select(SaveMaterial).ToArray(),
                    block=CaptureBlock(r),vertexCount=r.GetComponent<MeshFilter>().sharedMesh.vertexCount
                }).ToArray();
                if(data.suspensions.Length==0)throw new InvalidOperationException("No fixed pendulum rod in capture.");
                for(int i=0;i<roots.Length;i++){
                    var src=roots[i];if(src==null)continue;
                    if(!NoGameActors(src.gameObject))throw new InvalidOperationException("Gameplay object in captured art "+src.name);
                    var stage=new GameObject(src.name);stage.SetActive(false);
                    SceneManager.MoveGameObjectToScene(stage,preview);
                    var blocks=new List<BlockRow>(); var flickers=new List<(Flicker source,Flicker copy)>();
                    // Manual component copy: no runtime actor or lifetime is cloned.
                    void Copy(Transform s,Transform t) {
                        t.localPosition=s.localPosition;t.localRotation=s.localRotation;t.localScale=s.localScale;
                        t.gameObject.layer=s.gameObject.layer;t.gameObject.tag=s.gameObject.tag;
                        foreach(var c in s.GetComponents<Component>()){
                            if(c is Transform)continue;
                            if(c is MeshFilter mf){t.gameObject.AddComponent<MeshFilter>().sharedMesh=SaveMesh(mf.sharedMesh);continue;}
                            if(c is MeshRenderer mr){
                                var dst=t.gameObject.AddComponent<MeshRenderer>();EditorUtility.CopySerialized(mr,dst);
                                dst.sharedMaterials=mr.sharedMaterials.Select(SaveMaterial).ToArray();
                                if(mr.probeAnchor!=null)throw new InvalidOperationException("Nonlocal probe anchor "+s.name);
                                dst.SetPropertyBlock(null);
                                var values=CaptureBlock(mr);if(values.Length>0)blocks.Add(new BlockRow{path=PathOf(stage.transform,t),values=values});
                                continue;
                            }
                            if(c is BoxCollider box){var dst=t.gameObject.AddComponent<BoxCollider>();EditorUtility.CopySerialized(box,dst);continue;}
                            if(c is Flicker flicker){var dst=t.gameObject.AddComponent<Flicker>();EditorUtility.CopySerialized(flicker,dst);flickers.Add((flicker,dst));continue;}
                            if(c is Light||c!=null&&c.GetType().FullName=="UnityEngine.Rendering.Universal.UniversalAdditionalLightData"){
                                var dst=t.GetComponent(c.GetType());if(dst==null)dst=t.gameObject.AddComponent(c.GetType());if(dst==null)throw new InvalidOperationException("Cannot add "+c.GetType().FullName+" to "+t.name);EditorUtility.CopySerialized(c,dst);continue;
                            }
                            if(c is RedesignView||c is DungeonLightingRuntime||c is DungeonAtmosphereOverlay||c is FortressVista||c is BlueVistaLifetime||
                               c is AuthoredFloorProps||c is PreparedFortressNear||c is PreparedFortressBeds||c is PreparedFortressPassage||
                               c is PreparedFortressRoomVisual||c is PreparedFortressPanorama||c is PreparedAtlasProps)
                                continue;
                            throw new InvalidOperationException("Unexpected component in static art: "+(c==null?"Missing Script":c.GetType().FullName)+" "+s.name);
                        }
                        foreach(Transform child in s){
                            if(s==rh.transform&&!_rememberedChildren.Contains(child))continue;
                            var go=new GameObject(child.name);go.SetActive(false);go.transform.SetParent(t,false);
                            Copy(child,go.transform);go.SetActive(child.gameObject.activeSelf);
                        }
                    }
                                        Copy(src,stage.transform);
                    foreach(var pair in flickers){
                        var sourceLight=new SerializedObject(pair.source).FindProperty("_l").objectReferenceValue as Light;
                        if(sourceLight==null)continue;
                        if(!sourceLight.transform.IsChildOf(src)&&sourceLight.transform!=src)
                            throw new InvalidOperationException("Nonlocal flicker light "+pair.source.name);
                        var copiedLight=Resolve(stage.transform,PathOf(src,sourceLight.transform))?.GetComponent<Light>();
                        if(copiedLight==null)throw new InvalidOperationException("Missing cloned flicker light "+pair.source.name);
                        var target=new SerializedObject(pair.copy);
                        target.FindProperty("_l").objectReferenceValue=copiedLight;target.ApplyModifiedPropertiesWithoutUndo();
                    }
                    stage.SetActive(src.gameObject.activeSelf);
                    var prefab=PrefabUtility.SaveAsPrefabAsset(stage,Dir+"/"+new[]{"Foreground","Atmosphere","Watch","Blue"}[i]+".prefab",out bool ok);
                    if(!ok||prefab==null)throw new IOException("Failed fixed art prefab "+src.name);
                    // Runtime names are metadata, not generated file names.

                    data.layers[i]=new Layer{name=src.name,prefab=prefab,blocks=blocks.ToArray()};
                }
                // Runtime prefab root names are set from the captured source explicitly.
                AssetDatabase.CreateAsset(data,Dir+"/Catalog.asset");AssetDatabase.SaveAssets();
                return "Captured F3 static layers: meshes="+meshes.Count+", materials="+materials.Count+", masks="+data.hidden.Length+", piers="+data.piers.Length;
            }
            finally{EditorSceneManager.ClosePreviewScene(preview);}
        }
#endif
    }
}
