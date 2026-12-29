#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Podz.EditorLab
{
    // Reproducible editor-only authoring of room prefabs and glade markers. No display or quality changes.
    [InitializeOnLoad]
    public static class F1RoomDecorAuthoring
    {
        const string K="Podz.F1RoomDecorAuthoring.";
        const string CaptureKey="Podz.CaptureF1PreparedRooms";
        const string RebuildKey="Podz.RebuildF1PreparedRooms";
        const string RoomPrefix="Assets/Game/Dungeon/Locations/Resources/Locations/PreparedRoomDecor/Floor_01/";
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        static VirtualVrInput input;
        static Coroutine routine;
        static string output,lockedView;
        static bool started,done,capturePass,ownsGod;
        static string captureErrors;
        static double deadline;
        static PlayerRig P=>PlayerRig.I;
        static DungeonManager D=>DungeonManager.I;
        static bool Ready=>P!=null&&P.IsXR&&P.Cam!=null&&P.Health!=null&&!P.Health.IsDead&&D!=null&&Fader.I!=null&&!Fader.I.Busy;
        static string V(Vector3 p)=>FormattableString.Invariant($"{p.x:R},{p.y:R},{p.z:R}");
        static string T(string s)=>(s??"").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
        static void Note(string s){if(!string.IsNullOrEmpty(output))File.AppendAllText(Path.Combine(output,"authoring.log"),DateTime.UtcNow.ToString("o",Inv)+" "+s+"\n");}

        static F1RoomDecorAuthoring()
        {
            EditorApplication.playModeStateChanged+=Mode;
            EditorApplication.update+=Tick;
            AssemblyReloadEvents.beforeAssemblyReload+=()=>{if(started&&!done)Stop("FAIL","Assembly reload during authoring");};
        }
        static object Get(object obj,string name)
        {
            if(obj==null)return null;
            for(var t=obj.GetType();t!=null;t=t.BaseType)
            {
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly;
                var field=t.GetField(name,flags);if(field!=null)return field.GetValue(obj);
                var prop=t.GetProperty(name,flags);if(prop!=null&&prop.GetGetMethod(true)!=null&&prop.GetIndexParameters().Length==0)
                    try{return prop.GetValue(obj);}catch{}
            }
            return null;
        }
        public static string ReadView()
        {
            var views=Resources.FindObjectsOfTypeAll<EditorWindow>().Where(w=>w.GetType().FullName=="UnityEditor.GameView").ToArray();
            if(views.Length!=1)return "GameViewCount="+views.Length+" (exactly one required)";
            var v=views[0];var z=Get(v,"m_ZoomArea")??Get(v,"zoomArea");
            var rp=GraphicsSettings.currentRenderPipeline;
            var scale=Get(rp,"renderScale");
            return $"GameViewCount=1;selectedSizeIndex={Get(v,"selectedSizeIndex")??Get(v,"m_SelectedSizeIndex")??"unavailable"};selectedSizeText={Get(v,"selectedSizeText")??Get(v,"m_SelectedSizeText")??"unavailable"};sizeObj={Get(v,"currentGameViewSize")??"unavailable"};zoom={Get(z,"scale")??Get(z,"m_Scale")??"unavailable"};targetSize={Get(v,"targetSize")??Get(v,"m_TargetSize")??"unavailable"};editorWindow={v.position};quality={QualitySettings.GetQualityLevel()};renderScale={scale??"unavailable"};vsync={QualitySettings.vSyncCount};targetFps={Application.targetFrameRate};Screen={Screen.width}x{Screen.height}";
        }
        // Reuse already-open editor. Fresh isolated test profile before changing Play.
        [MenuItem("Podz/F1/Capture authored room decor and glades")]
        static void CaptureFromMenu()
        {
            var folder=Path.Combine(Application.temporaryCachePath,"F1RoomAuthoring-"+Guid.NewGuid().ToString("N"));
            Start(folder,true);
        }
        public static void Start(string externalResult, bool rebuildRooms=false)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||VrLabSession.Active||
                SessionState.GetBool(K+"Pending",false)||SessionState.GetBool(CaptureKey,false)||SessionState.GetBool(RebuildKey,false))
                throw new InvalidOperationException("Needs idle Main Edit Mode and no pending room authoring");
            if(SceneManager.GetActiveScene().path!="Assets/Game/Scenes/Main.unity" || Enumerable.Range(0,SceneManager.sceneCount).Any(i=>SceneManager.GetSceneAt(i).isDirty))
                throw new InvalidOperationException("Main must be loaded and clean");
            string view=ReadView();
            if(!view.StartsWith("GameViewCount=1;selectedSizeIndex=0;"))throw new InvalidOperationException("Free Aspect guard: "+view);
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar);
            string dest=Path.GetFullPath(externalResult);
            if(dest.StartsWith(project+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||string.Equals(dest,project,StringComparison.OrdinalIgnoreCase)||Directory.Exists(dest)||File.Exists(dest))
                throw new IOException("Fresh external result folder required");
            string id=Guid.NewGuid().ToString("N");SaveSystem.ArmEditorVrLabProfile(id,true);
            string save=SaveSystem.VrLabIsolatedSavePath;
            string safeRoot=Path.GetFullPath(Path.Combine(Application.temporaryCachePath,"podz-vr-lab"))+Path.DirectorySeparatorChar;
            if(string.IsNullOrEmpty(save)||File.Exists(save)||!Path.GetFullPath(save).StartsWith(safeRoot,StringComparison.OrdinalIgnoreCase)||!SaveSystem.VrLabProfileActive||!SaveSystem.VrLabProfileCheats)
            {
                SaveSystem.ClearEditorVrLabProfileInEditMode();throw new InvalidOperationException("Fresh isolated cheat profile not proven");
            }
            try{
                Directory.CreateDirectory(dest);
                File.WriteAllText(Path.Combine(dest,"request.txt"),"scene=Main\nseed=20261218\nmode=virtual XRI isolated authoring cheat; direct F1 build; no gameplay claim\nprofile="+id+"\nisolatedSave="+save+"\nrebuildRooms="+rebuildRooms+"\nview_before_play="+view+"\n");
                SessionState.SetString(K+"Out",dest);SessionState.SetString(K+"Own",id);
                SessionState.SetBool(K+"Rebuild",rebuildRooms);SessionState.SetBool(K+"Pending",true);
                EditorApplication.isPlaying=true;
            }catch{Clear();throw;}
        }
        static void Mode(PlayModeStateChange s)
        {
            if(!SessionState.GetBool(K+"Pending",false))return;
            if(s==PlayModeStateChange.EnteredPlayMode)
            {
                output=SessionState.GetString(K+"Out","");started=true;done=false;capturePass=false;ownsGod=false;captureErrors=null;routine=null;lockedView=null;
                deadline=Time.realtimeSinceStartupAsDouble+240;
                try{
                    VerifyProfile();
                    string view=ReadView();
                    Note("EnteredPlayMode "+view);
                    input=new VirtualVrInput();
                    Application.logMessageReceived+=Log;
                }catch(Exception e){Stop("FAIL",e.ToString());}
            }
            else if(s==PlayModeStateChange.ExitingPlayMode){if(!done)Stop("FAIL","Play exited early");Dispose();}
            else if(s==PlayModeStateChange.EnteredEditMode){Clear();}
        }
        static void VerifyProfile()
        {
            if(!SaveSystem.VrLabProfileActive||!SaveSystem.VrLabProfileCheats||!DebugOverlay.TestMode||string.IsNullOrEmpty(SaveSystem.VrLabIsolatedSavePath))
                throw new InvalidOperationException("Authoring requires armed isolated cheat profile");
        }
        static void Clear()
        {
            if(!SessionState.GetBool(K+"Pending",false))return;
            SessionState.EraseBool(CaptureKey);SessionState.EraseBool(RebuildKey);
            SaveSystem.ClearEditorVrLabProfileInEditMode();
            SessionState.EraseBool(K+"Pending");SessionState.EraseString(K+"Out");SessionState.EraseString(K+"Own");SessionState.EraseBool(K+"Rebuild");
        }
        static void Dispose()
        {
            SessionState.EraseBool(CaptureKey);SessionState.EraseBool(RebuildKey);
            Application.logMessageReceived-=Log;
            input?.Dispose();input=null;
            if(ownsGod){try{typeof(Guide).GetProperty("God",BindingFlags.Public|BindingFlags.Static).SetValue(null,false);}catch{}ownsGod=false;}
            started=false;
        }
        static void Stop(string result,string detail)
        {
            if(done)return;done=true;
            try{if(!string.IsNullOrEmpty(output))File.WriteAllText(Path.Combine(output,"result.txt"),result+"\n"+detail+"\nview_at_end="+ReadView()+"\n");}finally{
                Dispose();
                EditorApplication.delayCall+=()=>{if(EditorApplication.isPlaying)EditorApplication.isPlaying=false;};
            }
        }
        static void Log(string msg,string stack,LogType kind)
        {
            if(msg.Trim()=="[Prepared F1 room decor] CAPTURE_PASS 8/8"){capturePass=true;Note(msg);}
            if(kind==LogType.Error||kind==LogType.Exception||kind==LogType.Assert)
            {
                captureErrors=(captureErrors??"")+msg+"\n"+stack+"\n";Note("ERROR "+msg);
            }
        }
        static void Tick()
        {
            if(!started||done||!EditorApplication.isPlaying)return;
            if(Time.realtimeSinceStartupAsDouble>deadline){Stop("FAIL","Authoring watchdog");return;}
            if(routine==null&&P!=null)routine=P.StartCoroutine(Drive());
        }
        static IEnumerator Drive()
        {
            yield return null;
            var flow=Run();
            while(true)
            {
                Exception fail=null;bool move=false;
                try{if(!started||done||Time.realtimeSinceStartupAsDouble>deadline)throw new TimeoutException("Run interrupted");move=flow.MoveNext();}
                catch(Exception e){fail=e;}
                if(fail!=null){(flow as IDisposable)?.Dispose();Stop("FAIL",fail.ToString());yield break;}
                if(!move){Stop("PASS","Eight room prefabs CAPTURE_PASS and validated glade JSON saved. Play ended; no gameplay claim.");yield break;}
                yield return flow.Current;
            }
        }
        static void RequireView()
        {
            var v=ReadView();
            if(!v.StartsWith("GameViewCount=1;selectedSizeIndex=0;") || Screen.width<1 || Screen.height<1 || !P.Cam || P.Cam.pixelWidth!=Screen.width || P.Cam.pixelHeight!=Screen.height || !v.Contains("renderScale=1;"))
                throw new InvalidOperationException("Unchanged F1 Game View guard failed: "+v);
            if(!v.Contains("zoom=(1.29, 1.29)")&&!v.Contains("zoom=(1.30, 1.30)")&&!v.Contains("zoom=(1.25, 1.25)")&&!v.Contains("zoom=1.30")&&!v.Contains("zoom=1.25"))
                throw new InvalidOperationException("GameView 1.3x not independently verified: "+v);
            // Preserve the actual window size selected by the user, not an old benchmark's resolution.
            if(lockedView==null)lockedView=v;
            else if(!string.Equals(lockedView,v,StringComparison.Ordinal))throw new InvalidOperationException("Game View changed during capture: "+v);
        }
        static string VerifyRoomPrefabs()
        {
            if(!capturePass)throw new InvalidOperationException("No actual CAPTURE_PASS log");
            var prop=typeof(F1PreparedRoomDecor).GetProperty("Fingerprint",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            var validator=typeof(F1PreparedRoomDecor).GetMethod("ValidateAll",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic);
            if(prop==null||validator==null)throw new MissingMemberException("Room fingerprint/validator unavailable");
            validator.Invoke(null,null);
            string common=null;
            var rows=new List<string>{"room\tprefab\tguid\tfingerprint"};
            for(int i=0;i<8;i++){
                string path=RoomPrefix+$"Room_{i:00}.prefab";
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(prefab==null||!prefab.TryGetComponent<F1PreparedRoomDecor>(out var data))throw new IOException("Baked room prefab missing: "+path);
                string fp=(string)prop.GetValue(data);if(string.IsNullOrEmpty(fp))throw new IOException("Empty prepared fingerprint: "+path);
                if(common==null)common=fp;else if(common!=fp)throw new IOException("Prepared room fingerprints differ");
                string guid=AssetDatabase.AssetPathToGUID(path);if(string.IsNullOrEmpty(guid))throw new IOException("Room GUID missing: "+path);
                rows.Add($"{i}\t{path}\t{guid}\t{fp}");
            }
            File.WriteAllLines(Path.Combine(output,"prepared-room-fingerprints.tsv"),rows);
            File.WriteAllText(Path.Combine(output,"prepared-room-fingerprint.txt"),common+"\n");
            return common;
        }
        static string Hierarchy(Transform root,Transform x)
        {
            string path=x.name;for(var p=x.parent;p!=null&&p!=root;p=p.parent)path=p.name+"/"+path;return path;
        }
        static Bounds[] ProtectedWorld(Transform world)
        {
            var bounds=new List<Bounds>();var rows=new List<string>{"type\tpath\tcenter_xyz\tsize_xyz\tbasis"};
            void Add(string kind,Transform obj,Bounds b,string basis)
            {
                if(!obj||!obj.gameObject.activeInHierarchy||b.size.sqrMagnitude<=0||float.IsNaN(b.size.sqrMagnitude)||float.IsInfinity(b.size.sqrMagnitude))
                    throw new InvalidOperationException("Invalid exclusion "+kind);
                bounds.Add(b);rows.Add(string.Join("\t",kind,T(Hierarchy(world,obj)),V(b.center),V(b.size),basis));
            }
            Bounds RadiusBound(Transform t,float r)
            {
                if(!(r>0&&r<50))throw new InvalidOperationException("Invalid activation radius "+r);
                return new Bounds(t.position+Vector3.up*.75f,new Vector3(2*r,1.5f,2*r));
            }
            // MonsterSpawnPoint itself has no collider. Explicit 2m x 2m conservative spawn footprint, not a batch AABB.
            foreach(var s in world.GetComponentsInChildren<MonsterSpawnPoint>(false))
                if(s.isActiveAndEnabled)Add("MonsterSpawnPoint",s.transform,RadiusBound(s.transform,1f),"authored point, 1m horizontal reserve");
            var portalRadius=typeof(Portal).GetProperty("ActivationRadius",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
            if(portalRadius==null)throw new MissingMemberException("Portal activation radius unavailable");
            foreach(var p in world.GetComponentsInChildren<Portal>(false))
                if(p.isActiveAndEnabled)Add("Portal",p.transform,RadiusBound(p.transform,(float)portalRadius.GetValue(p)),"actual portal activation radius");
            foreach(var h in world.GetComponentsInChildren<Hazard>(false))
                if(h.isActiveAndEnabled)Add("Hazard",h.transform,RadiusBound(h.transform,h.Radius),"actual hazard radius");
            foreach(var h in world.GetComponentsInChildren<HealPickup>(false))
                if(h.isActiveAndEnabled)
                {
                    Add("HealPickup",h.transform,RadiusBound(h.transform,1.1f),"actual HealPickup.Update activation radius");
                    foreach(var c in h.GetComponentsInChildren<Collider>(false))if(c.enabled)Add("HealPickupCollider",c.transform,c.bounds,"actual collider");
                }
            // Individual original rocks only. Never include full room/exterior batches, inactive pruned rocks, or masked visuals without an active collider.
            foreach(var t in world.GetComponentsInChildren<Transform>(false))
                if(t.name=="NaturalFracturedRock")
                {
                    foreach(var c in t.GetComponents<Collider>())if(c.enabled)Add("RockCollider",t,c.bounds,"individual active rock collider");
                    foreach(var r in t.GetComponents<Renderer>())if(r.enabled)Add("RockRenderer",t,r.bounds,"individual active rock renderer");
                }
            if(bounds.Count==0)throw new InvalidOperationException("Protected bounds unexpectedly empty");
            File.WriteAllLines(Path.Combine(output,"protected-world-bounds.tsv"),rows);
            Note("Protected bounds count="+bounds.Count);
            return bounds.ToArray();
        }
        static IEnumerator Run()
        {
            while(!Ready){input.Queue(VrInputFrame.Neutral());yield return null;}
            VerifyProfile();RequireView();
            if(D.InDungeon||Guide.God)throw new InvalidOperationException("Expected fresh authored fixture start in tavern");
            var god=typeof(Guide).GetProperty("God",BindingFlags.Public|BindingFlags.Static);
            if(god==null||god.GetSetMethod(true)==null)throw new MissingMemberException("God test fixture not available");
            god.SetValue(null,true);ownsGod=true;
            UnityEngine.Random.InitState(20261218);
            // Exact ownership: set authoring flags immediately before F1 entry. Clear on every failure/exit.
            if(SessionState.GetBool(K+"Rebuild",false))SessionState.SetBool(RebuildKey,true);
            SessionState.SetBool(CaptureKey,true);
            D.Enter(1);
            while(!Ready||!D.InDungeon||D.Level!=1||D.WorldRoot==null)
            {
                if(captureErrors!=null)throw new InvalidOperationException("F1 load/capture error:\n"+captureErrors);
                input.Queue(VrInputFrame.Neutral());yield return null;
            }
            VerifyProfile();RequireView();
            if(captureErrors!=null||!capturePass||SessionState.GetBool(CaptureKey,false))
                throw new InvalidOperationException("Room bake success gate not met:\n"+captureErrors);
            if(D.Layout==null||D.Layout.Rooms.Count!=8||!(Get(D.Layout,"Mouths") is System.Collections.ICollection mouths)||mouths.Count!=14)throw new InvalidOperationException("Unexpected F1 layout");
            string fingerprint=VerifyRoomPrefabs();
            Physics.SyncTransforms();
            var excluded=ProtectedWorld(D.WorldRoot);
            string jsonPath=Path.Combine(output,"PreparedGladeLayout.capture.json");
            if(File.Exists(jsonPath)||File.Exists(jsonPath+".validation.tsv"))throw new IOException("Fresh glade capture output required");
            // Direct authoring API: captures JSON + validation TSV only, never BakeCaptured or runtime gameplay.
            string report=F1PreparedGlades.Capture(D.WorldRoot,D.Layout,20261218,fingerprint,excluded,jsonPath);
            if(!File.Exists(jsonPath)||!File.Exists(jsonPath+".validation.tsv"))throw new IOException("Glade capture evidence missing");
            var data=JsonUtility.FromJson<F1GladeLayout>(File.ReadAllText(jsonPath));
            if(data==null||data.dependencies!=fingerprint||data.rows==null||data.rows.Length<12)throw new IOException("Glade JSON invalid");
            if(captureErrors!=null)throw new InvalidOperationException("Authoring errors after capture:\n"+captureErrors);
            File.WriteAllText(Path.Combine(output,"glades-summary.txt"),"GLADE_CAPTURE_PASS\nfingerprint="+fingerprint+"\nrows="+data.rows.Length+"\nprotected_bounds="+excluded.Length+"\n"+report);
            Note("CAPTURE_PASS rooms=8 glades="+data.rows.Length);
            yield return null;
        }
    }
}
#endif

