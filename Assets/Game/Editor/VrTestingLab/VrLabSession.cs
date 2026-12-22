#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Podz.EditorLab
{
    [InitializeOnLoad]
    public static partial class VrLabSession
    {
        const string Menu = "Podz/VR Testing Lab/";
        const string ScenePath = "Assets/Game/Scenes/Main.unity";
        const string SeedKey = "Podz.VrLab.Seed";
        const string PendingKey = "Podz.VrLab.Pending";
        const string ReplayKey = "Podz.VrLab.Replay";
        const string StartedKey = "Podz.VrLab.Started";
        const string VideoKey = "Podz.VrLab.CameraVideo";
        const int Fps = 72;
        static readonly List<VrInputFrame> trace = new List<VrInputFrame>();
        static readonly List<LabObservation> observations = new List<LabObservation>();
        static readonly Queue<string> captures = new Queue<string>();
        static VirtualVrInput input;
        static IEnumerator routine;
        static MonoBehaviour runtimeHost;
        static Coroutine runtimeLoop;
        static string title, output, lastReport;
        static bool autoStop, filteredLogAttached;
        static int seed, lastQueuedFrame = -1;
        static float? previousCaptureDelta;
        static uint renderSequence;
        static VrLabCameraRecording cameraRecording;
        static PassiveMainFrameRecorder perf;
        const string PerfKey = "Podz.VrLab.Stage2Perf";

        static VrLabSession()
        {
            EditorApplication.playModeStateChanged += OnMode;
            EditorApplication.update += Tick;
            AssemblyReloadEvents.beforeAssemblyReload += BeforeReload;
            if (EditorApplication.isPlaying && SaveSystem.VrLabProfileActive && SessionState.GetBool(StartedKey, false))
            {
                Debug.LogWarning("[VR lab] Domain reloaded. Ending the isolated run; partial inputs cannot be replayed as complete.");
                EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
            }
        }

        public static bool Active => input != null;
        public static void StartPerformance(string label, string scenario = "Test Ordinary Six Hunts", bool cheats = false)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException(nameof(label));
            Prepare(scenario, cheats, 20261218, null);
            SessionState.SetString(PerfKey, label);
        }
        public static string OutputDirectory => output;
        public static string LastReportPath => lastReport;

        [MenuItem(Menu + "Start Virtual VR Player")]
        public static void StartVirtualPlayer() => Start("manual", false, 20261218);
        [MenuItem(Menu + "Start Isolated Cheats Profile")]
        public static void StartCheatPlayer() => Start("manual", true, 20261218);
        [MenuItem(Menu + "Test Controllers")]
        public static void TestControllers() => Start("controllers", false, 20261218);
        [MenuItem(Menu + "Test Movement")]
        public static void TestMovement() => Start("movement", false, 20261218);
        [MenuItem(Menu + "Test Inventory")] public static void TestInventory() => Start("Test Inventory", false, 20261218);
        [MenuItem(Menu + "Test Cheats")] public static void TestCheats() => Start("Test Cheats", true, 20261218);
        [MenuItem(Menu + "Test Floor")] public static void TestFloor() => Start("Test Floor", false, 20261218);
        [MenuItem(Menu + "Test Slime")] public static void TestSlime() => Start("Test Slime", false, 20261218);
        [MenuItem(Menu + "Test Dragon Defense")] public static void TestDragonDefense() => Start("Test Dragon Defense", true, 20261218);
        [MenuItem(Menu + "Test Mushroom")] public static void TestMushroom() => Start("Test Mushroom", false, 20261218);
        [MenuItem(Menu + "Test Ordinary Progression")] public static void TestOrdinaryProgression() => Start("Test Ordinary Progression", false, 20261218);
        [MenuItem(Menu + "Test Mandrake")] public static void TestMandrake() => Start("Test Mandrake", true, 20261218);
        [MenuItem(Menu + "Test Dragon Phase One")] public static void TestDragonPhaseOne() => Start("Test Dragon Phase One", true, 20261218);
        [MenuItem(Menu + "Test Basilisk")] public static void TestBasilisk() => Start("Test Basilisk", true, 20261218);
        [MenuItem(Menu + "Test Dragon Full")] public static void TestDragonFull() => Start("Test Dragon Full", true, 20261218);
        [MenuItem(Menu + "Test Mimic")] public static void TestMimic() => Start("Test Mimic", true, 20261218);
        [MenuItem(Menu + "Test Living Armor")] public static void TestLivingArmor() => Start("Test Living Armor", true, 20261218);
        [MenuItem(Menu + "Capture Game Camera")]
        static void CaptureMenu() => RequestCapture("manual");
        [MenuItem(Menu + "Export Test Report")]
        static void ExportMenu()
        {
            var path = Active ? Export("manual export") : lastReport;
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) { Debug.LogWarning("[VR lab] No report yet."); return; }
            EditorUtility.RevealInFinder(path);
        }
        [MenuItem(Menu + "Replay Failed Test")]
        static void ReplayMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Exit Play Mode before replaying a fresh input trace.");
            var folder = Directory.Exists(LabRoot) ? LabRoot : Directory.GetCurrentDirectory();
            var file = EditorUtility.OpenFilePanel("Choose input trace (JSON)", folder, "json");
            if (!string.IsNullOrEmpty(file)) Replay(file);
        }

        public static void Start(string scenario, bool cheats, int randomSeed)
            => Prepare(scenario, cheats, randomSeed, null);

        [MenuItem(Menu + "Test Ordinary Full")]
        public static void TestOrdinaryFull() => Start(FullOrdinaryScenario, false, 20261218);

        [MenuItem(Menu + "Test Ordinary Full With Camera Video")]
        public static void TestOrdinaryFullWithVideo() => StartRecorded(FullOrdinaryScenario, false, 20261218);

        public static void StartRecorded(string scenario, bool cheats, int randomSeed)
            => Prepare(scenario, cheats, randomSeed, null, true);

        [MenuItem(Menu + "Test Movement With Camera Video")]
        static void TestMovementWithVideo() => StartRecorded("movement", false, 20261218);

        public static void Replay(string source)
        {
            var recording = ReadRecording(source);
            Prepare("replay", recording.isCheatProfile, recording.seed, Path.GetFullPath(source));
        }

        public static void Apply(VrInputFrame next)
        {
            if (!Active || !SaveSystem.VrLabProfileActive)
                throw new InvalidOperationException("No isolated virtual player is active.");
            if (!VirtualVrInput.IsValidFrame(next)) throw new ArgumentException("Invalid input frame.", nameof(next));
            if (trace.Count >= 216000) throw new InvalidOperationException("Input recording limit reached.");
            var sample = next.Copy();
            // Trace records only events actually queued. Duration-based holds are expanded by the caller.
            if (trace.Count > 0) trace[trace.Count-1].frames = Mathf.Clamp(Time.frameCount - lastQueuedFrame, 1, 36000);
            lastQueuedFrame = Time.frameCount;
            sample.frames = 1;
            sample.label = string.IsNullOrWhiteSpace(sample.label) ? "input" : sample.label;
            input.Queue(sample);
            trace.Add(sample);
        }

        public static void Check(string name, bool pass, string detail)
        {
            if (!Active) return;
            observations.Add(new LabObservation { name=name, status=pass ? "PASS" : "FAIL",
                detail=detail, gameFrame=Time.frameCount, sample=trace.Count });
        }

        public static void RequestCapture(string label)
        {
            if (!Active) { Debug.LogWarning("[VR lab] Start an isolated player first."); return; }
            if (perf != null && !string.Equals(title,"Stage2 Fixed Views",StringComparison.Ordinal)) return;
            if (captures.Count >= 12) throw new InvalidOperationException("Too many pending camera requests.");
            captures.Enqueue(string.IsNullOrWhiteSpace(label) ? "game" : label);
        }

        static string LabRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Library", "PodzVrLab"));

        static void Prepare(string scenario, bool cheats, int randomSeed, string replayPath, bool recordVideo = false, string resumeGuid = null)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
                throw new InvalidOperationException("Stop Play Mode and wait for compilation first.");
            for (int i=0;i<SceneManager.sceneCount;i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Save or close modified scenes first.");
            // Reopen the clean startup scene to get fresh components even when Editor fast-play skips scene reload.
            if (resumeGuid != null || SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var id = resumeGuid ?? Guid.NewGuid().ToString("N");
            SaveSystem.ArmEditorVrLabProfile(id, cheats);
            SessionState.SetInt(SeedKey, randomSeed);
            SessionState.SetString(PendingKey, scenario);
            SessionState.SetString(ReplayKey, replayPath ?? "");
            SessionState.SetBool(VideoKey, recordVideo);
            SessionState.EraseBool(StartedKey);
            try
            {
                var expected = SaveSystem.VrLabIsolatedSavePath;
                if (resumeGuid == null)
                {
                    if (string.IsNullOrEmpty(expected) || File.Exists(expected))
                        throw new InvalidOperationException("Run expects a fresh isolated save path.");
                    if (scenario == FullOrdinaryScenario || scenario == FullOrdinarySixScenario)
                    {
                        SessionState.EraseString(RestartGuidKey);
                        SessionState.EraseString(RestartHashKey);
                        SessionState.EraseInt(RestartSeedKey);
                        SessionState.EraseBool(RestartReadyKey);
                        SessionState.EraseString(RestartPreActiveKey);
                    }
                }
                else
                {
                    if (cheats || scenario != RestartScenario || string.IsNullOrEmpty(expected)
                        || !string.Equals(Path.GetFullPath(expected), CheckedOrdinaryPath(resumeGuid), StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("Refusing to restart with an untrusted save path.");
                    RememberExactRestartInput(resumeGuid, SessionState.GetString(RestartHashKey, ""));
                }
                EditorApplication.isPlaying = true;
            }
            catch { Clear(); throw; }
        }

        static void OnMode(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                SaveSystem.AllowEditorVrLabPlay();
                return;
            }
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                if (!SaveSystem.AllowEditorVrLabPlay()) return;
                string pending = SessionState.GetString(PendingKey, "");
                if (string.IsNullOrEmpty(pending)) return;
                try
                {
                    if (!SaveSystem.VrLabProfileActive || SaveSystem.VrLabIsolatedSavePath == null
                        || SaveSystem.VrLabProfileCheats != DebugOverlay.TestMode)
                        throw new InvalidOperationException("Refusing to play: isolated profile or launch mode not verified.");
                    SessionState.SetBool(StartedKey, true);
                    title = pending; seed = SessionState.GetInt(SeedKey, 20261218);
                    lastQueuedFrame = -1; renderSequence = 0; trace.Clear(); observations.Clear(); captures.Clear();
                    // Seed is a recorded initial condition, not proof that arbitrary room generation is deterministic.
                    UnityEngine.Random.InitState(seed);
                    output = Path.Combine(LabRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)
                        + "-" + SessionState.GetString(SaveSystem.VrLabSessionKey, "").Substring(0,8));
                    Directory.CreateDirectory(output);
                    Application.logMessageReceived += OnLog;
                    filteredLogAttached = true;
                    input = new VirtualVrInput();
                    if (SessionState.GetBool(VideoKey, false))
                    {
                        try { cameraRecording = new VrLabCameraRecording(output, Fps); }
                        catch (Exception ex) { Check("camera-video-init", false, ex.Message); }
                    }
                    previousCaptureDelta = Time.captureDeltaTime;
                    Time.captureDeltaTime = 1f / Fps;
                    var perfName = SessionState.GetString(PerfKey, "");
                    if (!string.IsNullOrEmpty(perfName))
                    {
                        perf = new PassiveMainFrameRecorder(50000, perfName == "kitchen-load");
                        File.WriteAllText(Path.Combine(output,"performance.conditions.txt"),
                            $"tag={perfName}; unity={Application.unityVersion}; seed={seed}; scene={ScenePath}; quality={QualitySettings.GetQualityLevel()}; vsync={QualitySettings.vSyncCount}; targetFps={Application.targetFrameRate}; simulationDelta={Time.captureDeltaTime}; mode=Editor virtual XR, no screenshot or video during timing; gpu={SystemInfo.graphicsDeviceType}/{SystemInfo.graphicsDeviceName}; systemMemoryMiB={SystemInfo.systemMemorySize}; processor={SystemInfo.processorType}; resolution={Screen.width}x{Screen.height}");
                    }
                    autoStop = pending != "manual";
                    routine = pending == "replay" ? ReplayFrames(ReadRecording(SessionState.GetString(ReplayKey,""))) : Run(pending);
                    Debug.Log("[VR lab] Isolated virtual devices active. Output: " + output);
                }
                catch (Exception ex) { Fail(ex); }
            }
            else if (state == PlayModeStateChange.ExitingPlayMode) Stop("play mode exited");
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                FinalizeOrdinaryRestartAfterExit();
                Clear();
            }
        }

        static void Tick()
        {
            if (!Active || !EditorApplication.isPlaying || EditorApplication.isPaused || runtimeLoop != null) return;
            runtimeHost = PlayerRig.I;
            if (runtimeHost != null) runtimeLoop = runtimeHost.StartCoroutine(RunInPlayerLoop());
        }

        static IEnumerator RunInPlayerLoop()
        {
            // First yield moves out of the Editor callback that started this coroutine.
            yield return null;
            while (Active && Application.isPlaying)
            {
                try
                {
                    if (captures.Count > 0) Capture(captures.Dequeue());
                    if (perf != null) perf.Sample(trace.Count > 0 ? trace[trace.Count-1].label : null);
                    if (cameraRecording != null)
                    {
                        try { cameraRecording.Sample(PlayerRig.I?.Cam, Time.frameCount, trace.Count); }
                        catch (Exception ex)
                        {
                            Check("camera-video", false, ex.Message);
                            EndCameraRecording(false);
                        }
                    }
                    if (routine != null && !routine.MoveNext())
                    {
                        DisposeRoutine();
                        RememberCompletedOrdinaryRun();
                        Export("scenario input ended");
                        if (autoStop)
                        {
                            EditorApplication.delayCall += StopAfterScenario;
                            yield break;
                        }
                    }
                }
                catch (Exception ex) { Fail(ex); yield break; }
                yield return null;
            }
        }

        static void StopAfterScenario()
        {
            if (Active && autoStop && routine == null && EditorApplication.isPlaying)
                EditorApplication.isPlaying = false;
        }

        static void Fail(Exception ex)
        {
            Debug.LogError("[VR lab] " + ex);
            if (Active)
            {
                Check("lab-runtime", false, ex.Message);
                try { Export("failed"); } catch (Exception e) { Debug.LogError("[VR lab] export: " + e.Message); }
            }
            EditorApplication.isPlaying = false;
        }

        static void BeforeReload() => Stop("assembly reload interrupted run");
        static void DisposeRoutine()
        {
            var disposable = routine as IDisposable;
            routine = null;
            disposable?.Dispose();
        }
        static void Stop(string reason)

        {
            try
            {
                EditorApplication.delayCall -= StopAfterScenario;
                if (runtimeHost != null && runtimeLoop != null) runtimeHost.StopCoroutine(runtimeLoop);
                runtimeLoop = null;
                runtimeHost = null;
                DisposeRoutine();
                EndCameraRecording(true);
                if (Active) Export(reason);
                if (perf != null) perf.Finish(Path.Combine(output,"performance.frames.tsv"));
            }
            catch (Exception ex) { Debug.LogError("[VR lab] unable to finalize: " + ex.Message); }
            finally
            {
                if (filteredLogAttached) { Application.logMessageReceived -= OnLog; filteredLogAttached = false; }
                EndCameraRecording(false);
                input?.Dispose(); input = null;
                perf?.Dispose(); perf = null;
                if (previousCaptureDelta.HasValue) Time.captureDeltaTime = previousCaptureDelta.Value;
                previousCaptureDelta = null;
            }
        }

        static void EndCameraRecording(bool reportSuccess)
        {
            var recording = cameraRecording;
            cameraRecording = null;
            if (recording == null) return;
            try
            {
                recording.Dispose();
                if (reportSuccess)
                    Check("camera-video", recording.FramesWritten > 0,
                        $"Mono game camera: {recording.FramesWritten} frames at {VrLabCameraRecording.FramesPerSecond} fps; camera-video/frame-times.csv; no desktop or headset capture");
            }
            catch (Exception ex) { Check("camera-video-finalize", false, ex.Message); }
        }

        static void Clear()
        {
            SaveSystem.ClearEditorVrLabProfileInEditMode();
            SessionState.EraseString(PendingKey);
            SessionState.EraseBool(VideoKey);
            SessionState.EraseString(PerfKey);
            SessionState.EraseString(RestartInputBytesKey);
            SessionState.EraseString(ReplayKey);
            SessionState.EraseInt(SeedKey);
            SessionState.EraseBool(StartedKey);
        }

        static IEnumerator Run(string name)
        {
            for (var i=0; i<180 && (PlayerRig.I == null || !PlayerRig.I.IsXR); i++) yield return null;
            var rig = PlayerRig.I;
            Check("xr-input-route", rig != null && rig.IsXR && input.OwnsActiveDevices,
                "Uses XRI Input System; native XR display and headset FPS are not tested.");
            if (rig == null || !rig.IsXR) yield break;
            if (name == "manual") { RequestCapture("virtual-start"); yield return null; yield break; }
            if (name == RestartScenario)
            {
                var restart = RunOrdinaryRestart();
                while (restart.MoveNext()) yield return restart.Current;
                yield break;
            }
            if (LabGameScenario.Supports(name))
            {
                if (LabGameScenario.IsKitchenTest(name))
                {
                    // Isolated fixture: carrots first appear in stage 2. Do not grant food,
                    // fill pots, place objects, trigger cuts or award hits from the test.
                    for (int i = 0; i < 720 && (GameFlow.I == null || GameFlow.I.StageSwitchBlocker.Length != 0); ++i)
                        yield return null;
                    bool ready = SaveSystem.VrLabProfileActive && GameFlow.I != null && GameFlow.I.SelectTavernStage(2);
                    Check("kitchen-fixture", ready, "Isolated tavern preview, stage 2");
                    if (!ready) yield break;
                }
                using var flattened = new RoutineStack(LabGameScenario.Run(name, Apply, RequestCapture, Check));
                while (flattened.MoveNext()) yield return null;
                yield break;
            }

            var neutral = VrInputFrame.Neutral();
            var sample = neutral.Copy();
            sample.label = "tracked-head-and-hands";
            sample.head = new VrPose(new Vector3(.10f,1.52f,.08f),Quaternion.Euler(12,21,3));
            sample.left = new VrHand { pose = new VrPose(new Vector3(-.25f,1.34f,.45f),Quaternion.Euler(4,-18,8)) };
            sample.right = new VrHand { pose = new VrPose(new Vector3(.28f,1.30f,.48f),Quaternion.Euler(-6,13,-8)) };
            for (var i=0;i<8;i++) { Apply(sample); yield return null; }
            bool trackedH = XRIn.HeadPose(out var hp, out var hq);
            bool trackedL = XRIn.Pose(UnityEngine.XR.XRNode.LeftHand, out var lp, out var lq);
            bool trackedR = XRIn.Pose(UnityEngine.XR.XRNode.RightHand, out var rp, out var rq);
            bool acquired = trackedH && trackedL && trackedR && PoseMatches(hp,hq,sample.head)
                && PoseMatches(lp,lq,sample.left.pose) && PoseMatches(rp,rq,sample.right.pose);
            Check("independent-tracked-poses", acquired && PoseMatches(rig.Cam.transform, sample.head)
                && PoseMatches(rig.Left.transform, sample.left.pose) && PoseMatches(rig.Right.transform, sample.right.pose), TrackingDetails());
            if (name == "controllers")
            {
                RequestCapture("independent-tracked-poses");
                var lost = sample.Copy();
                lost.label = "tracking-lost-displaced-state";
                lost.head = new VrPose(sample.head.position + Vector3.up*.21f, Quaternion.Euler(23,51,8), false);
                lost.left.pose = new VrPose(sample.left.pose.position + Vector3.forward*.24f, Quaternion.Euler(30,40,11), false);
                lost.right.pose = new VrPose(sample.right.pose.position + Vector3.right*.19f, Quaternion.Euler(22,-30,3), false);
                for (var i=0;i<8;i++) { Apply(lost); yield return null; }
                bool noH = !XRIn.HeadPose(out _,out _);
                bool noL = !XRIn.Pose(UnityEngine.XR.XRNode.LeftHand,out _,out _);
                bool noR = !XRIn.Pose(UnityEngine.XR.XRNode.RightHand,out _,out _);
                Check("tracking-loss-rejected-and-retains-last-pose", acquired && noH && noL && noR
                    && PoseMatches(rig.Cam.transform,sample.head) && PoseMatches(rig.Left.transform,sample.left.pose)
                    && PoseMatches(rig.Right.transform,sample.right.pose), TrackingDetails());
                var recovered = neutral.Copy();
                recovered.label = "tracking-reacquired";
                for (var i=0;i<8;i++) { Apply(recovered); yield return null; }
                trackedH = XRIn.HeadPose(out hp,out hq);
                trackedL = XRIn.Pose(UnityEngine.XR.XRNode.LeftHand,out lp,out lq);
                trackedR = XRIn.Pose(UnityEngine.XR.XRNode.RightHand,out rp,out rq);
                Check("tracking-recovery-reads-and-updates-rig", trackedH && trackedL && trackedR
                    && PoseMatches(hp,hq,recovered.head) && PoseMatches(lp,lq,recovered.left.pose)
                    && PoseMatches(rp,rq,recovered.right.pose) && PoseMatches(rig.Cam.transform,recovered.head)
                    && PoseMatches(rig.Left.transform,recovered.left.pose) && PoseMatches(rig.Right.transform,recovered.right.pose),
                    TrackingDetails());
                RequestCapture("tracking-reacquired"); yield return null;
                yield break;
            }
            if (name != "movement") throw new InvalidOperationException("No scenario registered: " + name);

            var before = rig.Feet;
            sample = neutral.Copy(); sample.label = "left-stick-strafe"; sample.left.stick = Vector2.right * .7f;
            for (var i=0;i<36;i++) { Apply(sample); yield return null; }
            Apply(neutral); yield return null; yield return null;
            Check("left-stick-movement", Vector3.Distance(before, rig.Feet) > .10f,
                "Start=" + before + "; end=" + rig.Feet + ". If onboarding is modal, dismiss via the game then rerun.");
            RequestCapture("after-left-stick-movement"); yield return null;
        }

        static string TrackingDetails()
        {
            string State(UnityEngine.InputSystem.InputDevice d) =>
                "rawButton=" + d?.TryGetChildControl<UnityEngine.InputSystem.Controls.ButtonControl>("isTracked")?.ReadValue()
                + " mask=" + d?.TryGetChildControl<UnityEngine.InputSystem.Controls.IntegerControl>("trackingState")?.ReadValue();
            return XRIn.DiagnosticStatus() + " focused=" + Application.isFocused + " inputPhase=" + UnityEngine.InputSystem.LowLevel.InputState.currentUpdateType
                + " H[" + State(UnityEngine.InputSystem.InputSystem.GetDevice<UnityEngine.InputSystem.XR.XRHMD>()) + "]"
                + " L[" + State(UnityEngine.InputSystem.XR.XRController.leftHand) + "]"
                + " R[" + State(UnityEngine.InputSystem.XR.XRController.rightHand) + "]";
        }

        static bool PoseMatches(Vector3 p,Quaternion q,VrPose expected) =>
            Vector3.Distance(p,expected.position) < .02f && Quaternion.Angle(q,expected.rotation) < 1.5f;

        static bool PoseMatches(Transform actual, VrPose expected) => actual != null
            && Vector3.Distance(actual.localPosition, expected.position) < .02f
            && Quaternion.Angle(actual.localRotation,expected.rotation) < 1.5f;

        static IEnumerator ReplayFrames(VrInputRecording source)
        {
            for(int i=0;i<180 && (PlayerRig.I == null || !PlayerRig.I.IsXR);i++) yield return null;
            if (PlayerRig.I == null || !PlayerRig.I.IsXR) throw new InvalidOperationException("Replay blocked: XR rig never activated.");
            foreach(var sample in source.frames)
                for(int i=0;i<sample.frames;i++) { Apply(sample); yield return null; }
            Apply(VrInputFrame.Neutral());
            yield return null;
            RequestCapture("replay-final");
            yield return null;
            Check("replayed-input-not-outcome",true,"The trace was applied; original gameplay assertions were not rerun.");
        }

        static VrInputRecording ReadRecording(string path)
        {
            var file = new FileInfo(path);
            if (!file.Exists || file.Length <= 0 || file.Length > 24L*1024*1024)
                throw new ArgumentException("Replay must be a local VR Lab JSON file no larger than 24 MiB.");
            var record = JsonUtility.FromJson<VrInputRecording>(File.ReadAllText(file.FullName));
            if(record == null || record.schemaVersion != 1 || record.fps != Fps || record.frames == null
                || record.frames.Length == 0 || record.frames.Length > 216000)
                throw new ArgumentException("Unsupported VR Lab input schema or frame count.");
            long ticks=0;
            foreach(var sample in record.frames)
            {
                if (!VirtualVrInput.IsValidFrame(sample) || (ticks += sample.frames) > 216000)
                    throw new ArgumentException("Replay has invalid poses or more than 216000 ticks.");
            }
            return record;
        }

        static void Capture(string label)
        {
            var camera = PlayerRig.I?.Cam;
            if(camera == null) { Check("capture", false, "No actual game camera."); return; }
            var prev = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(1280,720,24,RenderTextureFormat.ARGB32);
            Texture2D image = null;
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
                if(!RenderPipeline.SupportsRenderRequest(camera,request))
                { Check("capture",false,"Active render pipeline does not support a camera request."); return; }
                RenderPipeline.SubmitRenderRequest(camera,request);
                RenderTexture.active=rt;
                image = new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                image.Apply(false);
                var invalid = Path.GetInvalidFileNameChars();
                foreach(char c in invalid) label=label.Replace(c,'_');
                if(label.Length>60) label=label.Substring(0,60);
                var file = (++renderSequence).ToString("D4",CultureInfo.InvariantCulture)+"-"+label+".png";
                File.WriteAllBytes(Path.Combine(output,file),image.EncodeToPNG());
                Check("capture",true,file + " (real PlayerRig camera; mono; not desktop capture)");
            }
            finally
            {
                RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(rt);
                if(image!=null) UnityEngine.Object.Destroy(image);
            }
        }

        static string Export(string status)
        {
            if (string.IsNullOrEmpty(output)) return null;
            var record = new VrInputRecording { title=title, seed=seed, fps=Fps,
                isCheatProfile=SaveSystem.VrLabProfileCheats, frames=trace.ToArray() };
            File.WriteAllText(Path.Combine(output,"input-trace.json"),JsonUtility.ToJson(record));
            var summary = new LabReport { title=title, state=status, unity=Application.unityVersion,
                captureKind="Unity Input System + mono game camera. No physical Quest / no native stereo.",
                seed=seed, samples=trace.Count, isCheatProfile=SaveSystem.VrLabProfileCheats,
                observations=observations.ToArray() };
            lastReport=Path.Combine(output,"report.json");
            File.WriteAllText(lastReport,JsonUtility.ToJson(summary,true));
            return lastReport;
        }

        static void OnLog(string line,string stack,LogType kind)
        {
            if (kind!=LogType.Warning && kind!=LogType.Error && kind!=LogType.Exception && kind!=LogType.Assert) return;
            try { File.AppendAllText(Path.Combine(output,"unity-lab-warnings.txt"),kind+": "+line+"\n"+stack+"\n"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        // EditorApplication.update has no Unity coroutine engine; resolve nested game scenario iterators explicitly.
        sealed class RoutineStack : IDisposable
        {
            readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            public RoutineStack(IEnumerator outer) { if (outer != null) stack.Push(outer); }
            public bool MoveNext()
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { (stack.Pop() as IDisposable)?.Dispose(); continue; }
                    if (top.Current is IEnumerator child) { stack.Push(child); continue; }
                    if (top.Current != null) throw new InvalidOperationException("Scenario yields only null or a nested IEnumerator.");
                    return true;
                }
                return false;
            }
            public void Dispose() { while (stack.Count > 0) (stack.Pop() as IDisposable)?.Dispose(); }
        }
        [Serializable] sealed class LabObservation { public string name,status,detail; public int gameFrame,sample; }
        [Serializable] sealed class LabReport
        {
            public string title,state,unity,captureKind;
            public int seed,samples;
            public bool isCheatProfile;
            public LabObservation[] observations;
        }
    }
}
#endif
