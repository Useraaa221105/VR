#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEditor;
using UnityEngine.Profiling;
using UnityEngine.Rendering;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Podz.EditorLab
{
    // Attach to existing scenario: construct in Main, call Sample(label) once per Unity frame,
    // call Finish(path) AFTER the measured interval, then Dispose. No scene/game writes.
    public sealed class PassiveMainFrameRecorder : IDisposable
    {
        readonly string[] names = {
            "GC Allocated In Frame", "Total Used Memory", "GC Used Memory", "Draw Calls Count",
            "Triangles Count", "Batches Count", "SetPass Calls Count", "GC.Collect", "PlayerLoop",
            "Physics.Simulate", "Physics.SyncTransforms", "ParticleSystem.Update", "ParticleSystem.Simulate",
            "Animator.Update", "Animation.Update", "MainLightShadow", "AdditionalLightsShadow",
            "Shadows.Draw", "RenderLoop.Draw", "Light.Update", "BehaviourUpdate"
        };
        readonly ProfilerCategory[] categories = {
            ProfilerCategory.Memory, ProfilerCategory.Memory, ProfilerCategory.Memory, ProfilerCategory.Render,
            ProfilerCategory.Render, ProfilerCategory.Render, ProfilerCategory.Render, ProfilerCategory.Memory,
            ProfilerCategory.Internal, ProfilerCategory.Physics, ProfilerCategory.Physics, ProfilerCategory.Internal,
            ProfilerCategory.Internal, ProfilerCategory.Internal, ProfilerCategory.Internal, ProfilerCategory.Internal,
            ProfilerCategory.Internal, ProfilerCategory.Internal, ProfilerCategory.Internal, ProfilerCategory.Internal, ProfilerCategory.Scripts
        };
        struct Row
        {
            public int frame, floor, phase, throat, gc0, gc1, gc2, timingSamples;
            public long stopwatch, gap;
            public ulong timingTimestamp;
            public double cpu, main, render, gpu;
            public float move, speed, x, y, z;
            public bool dungeon, dead, timingFresh;
            public string label, dragonState;
        }
        struct ExtendedRow
        {
            public int world, room, transition, gameRenderFrame, gameRenderDelta;
            public int editorDraw, editorSetPass, editorTriangles, editorVertices, editorSrpBatcherDraw, editorShadowCasters;
            public long trackedAlloc, deltaAlloc, textureBytes, renderTextureBytes, vboBytes;
            public float hp;
            public bool fading, newWorld, cameraValid, scopedRender;
            public Vector3 eye;
            public Quaternion view;
            public double mainPresentWait;
        }
        struct LoadEvent
        {
            public string kind, detail;
            public int frame, floor, world, transition, gc0, gc1, gc2;
            public long time, allocated, totalUsed, managedUsed;
        }
        static readonly string[] LoadPrefixes =
        {
            "[Authored surfaces]", "[Natural edges]", "[Atlas authored props]", "[Ruins arch modules]",
            "[Fortress authored panorama]", "[Fortress authored vault]", "[Fortress authored rooms]",
            "[Fortress continuity]", "[Redesign]", "[Dungeon] вход", "[Cleanup]"
        };
        static readonly string[] AdditionalNames =
        {
            "GC Reserved Memory", "Total Reserved Memory", "System Used Memory", "Texture Memory",
            "FixedBehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "Gfx.WaitForPresentOnGfxThread",
            "Semaphore.WaitForSignal", "UnloadUnusedAssets", "Destroy", "Instantiate"
        };
        static readonly ProfilerCategory[] AdditionalCategories =
        {
            ProfilerCategory.Memory, ProfilerCategory.Memory, ProfilerCategory.Memory, ProfilerCategory.Memory,
            ProfilerCategory.Scripts, ProfilerCategory.Scripts, ProfilerCategory.Render, ProfilerCategory.Internal,
            ProfilerCategory.Loading, ProfilerCategory.Internal, ProfilerCategory.Internal
        };

        const long Missing = long.MinValue;
        readonly ExtendedPerfOptions extended;
        readonly ExtendedRow[] extendedRows;
        readonly LoadEvent[] loadEvents;
        readonly ProfilerRecorder[] additionalRecorders;
        readonly long[] additionalValues;
        bool allocationCounterValid, wasFading;
        int previousWorld, previousFloor, transition, loadUsed, loadDropped;
        Transform observedRoot;
        int observedWorld, worldOrdinal;
        int previousRenderSequence, renderSequence, renderFrame = -1;
        long previousThreadAlloc = -1;
        readonly Row[] rows;
        readonly long[] values;
        readonly ProfilerRecorder[] rec;
        readonly FrameTiming[] timing = new FrameTiming[1];
        readonly string scenePath;
        readonly string graphics;
        readonly string renderer;
        readonly CultureInfo inv = CultureInfo.InvariantCulture;
        int used, dropped, lastFrame = -1;
        int prevGc0, prevGc1, prevGc2;
        long prevTime;
        ulong prevTiming;
        Vector3 prevPosition;
        bool positionValid, disposed, timingsFailed;

        public PassiveMainFrameRecorder(int frameLimit = 24000, bool kitchenSplits = false)
        {
            if (kitchenSplits)
            {
                // Register the marker before the first cut; do not add columns to other profiles.
                _ = new ProfilerMarker(ProfilerCategory.Scripts, "Kitchen.Split");
                names = new System.Collections.Generic.List<string>(names) { "Kitchen.Split" }.ToArray();
                categories = new System.Collections.Generic.List<ProfilerCategory>(categories) { ProfilerCategory.Scripts }.ToArray();
            }
            if (!Application.isPlaying || SceneManager.GetActiveScene().name != "Main")
                throw new InvalidOperationException("Needs a ready Play Mode interval in scene Main.");
            if (frameLimit < 2 || frameLimit > 150000) throw new ArgumentOutOfRangeException(nameof(frameLimit));
            scenePath = SceneManager.GetActiveScene().path;
            graphics = SystemInfo.graphicsDeviceType.ToString();
            renderer = SystemInfo.graphicsDeviceName;
            rows = new Row[frameLimit];
            values = new long[frameLimit * names.Length];
            rec = new ProfilerRecorder[names.Length];
            var available = new System.Collections.Generic.List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(available);
            foreach (var handle in available)
            {
                var description = ProfilerRecorderHandle.GetDescription(handle);
                for (int i = 0; i < names.Length; i++)
                    if (string.Equals(description.Name, names[i], StringComparison.Ordinal)) categories[i] = description.Category;
            }
            for (int i = 0; i < names.Length; i++)
            {
                try { rec[i] = ProfilerRecorder.StartNew(categories[i], names[i], 1); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
            }
            extended = VrLabSession.ExtendedPerformanceOptions();
            if (extended.Active)
            {
                extendedRows = new ExtendedRow[frameLimit];
                loadEvents = new LoadEvent[256];
                additionalRecorders = new ProfilerRecorder[AdditionalNames.Length];
                additionalValues = new long[frameLimit * AdditionalNames.Length];
                var extraCats = (ProfilerCategory[])AdditionalCategories.Clone();
                foreach (var handle in available)
                {
                    var description = ProfilerRecorderHandle.GetDescription(handle);
                    for (int i = 0; i < AdditionalNames.Length; ++i)
                        if (string.Equals(description.Name, AdditionalNames[i], StringComparison.Ordinal))
                            extraCats[i] = description.Category;
                }
                for (int i = 0; i < AdditionalNames.Length; ++i)
                {
                    try { additionalRecorders[i] = ProfilerRecorder.StartNew(extraCats[i], AdditionalNames[i], 1); }
                    catch (ArgumentException) { }
                    catch (InvalidOperationException) { }
                }
                // Validate rather than treating an unsupported Mono API's constant zero as data.
                try
                {
                    long before = GC.GetAllocatedBytesForCurrentThread();
                    var positive = new byte[4096];
                    long after = GC.GetAllocatedBytesForCurrentThread();
                    GC.KeepAlive(positive);
                    allocationCounterValid = before >= 0 && after - before >= positive.Length;
                }
                catch (NotSupportedException) { }
                catch (NotImplementedException) { }
                catch (MissingMethodException) { }
                RenderPipelineManager.endCameraRendering += GameCameraRendered;
                Application.logMessageReceived += ObserveLoadLog;
            }
            prevGc0 = GC.CollectionCount(0);
            prevGc1 = GC.MaxGeneration >= 1 ? GC.CollectionCount(1) : 0;
            prevGc2 = GC.MaxGeneration >= 2 ? GC.CollectionCount(2) : 0;
        }

        public int CapturedFrames => used;
        public void Sample(string label = null)
        {
            if (disposed || !Application.isPlaying || SceneManager.GetActiveScene().path != scenePath) return;
            int frame = Time.frameCount;
            if (frame == lastFrame) return;
            lastFrame = frame;
            if (used == rows.Length) { dropped++; return; }

            var now = Stopwatch.GetTimestamp();
            var d = DungeonManager.I;
            var p = PlayerRig.I;
            var place = p != null ? p.Feet : Vector3.zero;
            int g0 = GC.CollectionCount(0);
            int g1 = GC.MaxGeneration >= 1 ? GC.CollectionCount(1) : 0;
            int g2 = GC.MaxGeneration >= 2 ? GC.CollectionCount(2) : 0;
            ref var row = ref rows[used];
            row.frame = frame;
            row.floor = d != null && d.InDungeon ? d.Level : 0;
            row.dungeon = row.floor > 0;
            row.dead = p != null && p.Health != null && p.Health.IsDead;
            row.label = label;
            row.stopwatch = now;
            row.gap = prevTime == 0 ? -1 : now - prevTime;
            row.x = place.x; row.y = place.y; row.z = place.z;
            if (positionValid && p != null)
            {
                var delta = place - prevPosition; delta.y = 0;
                row.move = delta.magnitude;
            }
            else row.move = -1f;
            row.speed = p != null ? p.Speed : -1;
            row.gc0 = g0 - prevGc0; row.gc1 = g1 - prevGc1; row.gc2 = g2 - prevGc2;
            prevGc0 = g0; prevGc1 = g1; prevGc2 = g2;
            prevTime = now; prevPosition = place; positionValid = p != null;

            if (extended.Active) SampleExtended(used, now, frame, row.floor, d, p, place);

            if (row.floor == 4)
            {
                var living = MonsterRegistry.Alive;
                for (int i = 0; i < living.Count; i++)
                    if (living[i] is Dragon dragon && dragon != null)
                    { row.phase = dragon.Phase; row.throat = dragon.TotalThroatHits; row.dragonState = dragon.State; break; }
            }

            // Latest *completed* render frame; source timestamp is separate from row sampling time.
            if (!timingsFailed)
            {
                try
                {
                    FrameTimingManager.CaptureFrameTimings();
                    row.timingSamples = (int)FrameTimingManager.GetLatestTimings(1, timing);
                    if (row.timingSamples > 0)
                    {
                        var t = timing[0];
                        row.timingTimestamp = t.frameStartTimestamp;
                        row.timingFresh = t.frameStartTimestamp != 0 && t.frameStartTimestamp != prevTiming;
                        if (row.timingFresh)
                        {
                            prevTiming = t.frameStartTimestamp;
                            row.cpu = t.cpuFrameTime; row.main = t.cpuMainThreadFrameTime;
                            row.render = t.cpuRenderThreadFrameTime; row.gpu = t.gpuFrameTime;
                            if (extended.Active) extendedRows[used].mainPresentWait = t.cpuMainThreadPresentWaitTime;
                        }
                    }
                }
                catch (InvalidOperationException) { timingsFailed = true; }
                catch (NotSupportedException) { timingsFailed = true; }
            }
            for (int j = 0; j < rec.Length; j++)
                values[used * rec.Length + j] = rec[j].Valid && rec[j].Count > 0 ? rec[j].LastValue : Missing;
            used++;
        }

        void GameCameraRendered(ScriptableRenderContext context, Camera camera)
        {
            var player = PlayerRig.I;
            if (camera == null || player == null || camera != player.Cam || camera.cameraType != CameraType.Game) return;
            renderFrame = Time.frameCount;
            ++renderSequence;
        }

        int ReadWorld(DungeonManager d)
        {
            var root = d != null ? d.WorldRoot : null;
            if (root == null) root = null; // Normalize Unity destroyed references to CLR null.
            if (!ReferenceEquals(root, observedRoot))
            {
                observedRoot = root;
                observedWorld = root != null ? ++worldOrdinal : 0;
            }
            return observedWorld;
        }

        static string LayoutCheckpoint(DungeonManager d, int floor)
        {
            if (d == null || floor == 0) return null;
            var model = d.Layout;
            if (model == null) return floor == 4 && d.Arena != null ? "authored dragon arena" : "no room plan exposed";
            unchecked
            {
                ulong hash = 14695981039346656037ul;
                void Add(int x) { hash ^= (uint)x; hash *= 1099511628211ul; }
                void Vector(Vector3 v) { Add(BitConverter.SingleToInt32Bits(v.x)); Add(BitConverter.SingleToInt32Bits(v.y)); Add(BitConverter.SingleToInt32Bits(v.z)); }
                Add(model.Rooms.Count); Add(model.Cells.Count); Add(model.Start); Add(model.Stairs);
                Vector(model.Origin); Vector(model.TransitionEntrance); Vector(model.TransitionForward);
                for (int i = 0; i < model.Rooms.Count; ++i)
                { Vector(model.Rooms[i].center); Vector(model.Rooms[i].size); }
                for (int i = 0; i < model.Cells.Count; ++i)
                { Add(model.Cells[i].x); Add(model.Cells[i].y); }
                for (int i = 0; i < model.Depth.Count; ++i) Add(model.Depth[i]);
                return FormattableString.Invariant($"rooms={model.Rooms.Count}; cells={model.Cells.Count}; start={model.Start}; stairs={model.Stairs}; room_plan_fingerprint={hash:X16}");
            }
        }

        long ThreadAllocated() => allocationCounterValid ? GC.GetAllocatedBytesForCurrentThread() : -1;

        void SampleExtended(int index, long now, int frame, int floor, DungeonManager d, PlayerRig p, Vector3 feet)
        {
            ref var row = ref extendedRows[index];
            row.world = ReadWorld(d);
            row.room = floor > 0 && d != null ? d.RoomIndexAt(feet) : -1;
            row.fading = Fader.I != null && Fader.I.Busy;
            row.newWorld = index > 0 && (row.world != previousWorld || floor != previousFloor);
            row.trackedAlloc = ThreadAllocated();
            row.deltaAlloc = row.trackedAlloc >= 0 && previousThreadAlloc >= 0 && row.trackedAlloc >= previousThreadAlloc
                ? row.trackedAlloc - previousThreadAlloc : -1;
            if (row.fading && !wasFading)
            {
                transition++;
                SaveLoadEvent("fade-begin-sampled", null, now, frame, floor, row.world, row.trackedAlloc);
            }
            if (row.newWorld)
                SaveLoadEvent("world-change-sampled", LayoutCheckpoint(d, floor), now, frame, floor, row.world, row.trackedAlloc);
            if (!row.fading && wasFading)
                SaveLoadEvent("fade-end-sampled", null, now, frame, floor, row.world, row.trackedAlloc);
            row.transition = transition;
            wasFading = row.fading; previousWorld = row.world; previousFloor = floor;
            previousThreadAlloc = row.trackedAlloc;

            var camera = p != null ? p.Cam : null;
            row.hp = p != null && p.Health != null ? p.Health.HP : -1;
            if (camera != null)
            {
                var eye = camera.transform;
                eye.GetPositionAndRotation(out row.eye, out row.view);
                row.cameraValid = true;
            }
            row.gameRenderFrame = renderFrame;
            row.gameRenderDelta = renderSequence - previousRenderSequence;
            previousRenderSequence = renderSequence;
            row.scopedRender = row.gameRenderDelta > 0 && renderFrame >= frame - 1 && renderFrame <= frame;
            if (row.scopedRender)
            {
                // Editor stats are editor-render aggregates, not native or physical Quest draws.
                // Discard stale values unless our exact game camera actually rendered.
                row.editorDraw = UnityStats.drawCalls;
                row.editorSetPass = UnityStats.setPassCalls;
                row.editorTriangles = UnityStats.triangles;
                row.editorVertices = UnityStats.vertices;
                row.editorSrpBatcherDraw = UnityStats.srpBatcherDrawCalls;
                row.editorShadowCasters = UnityStats.shadowCasters;
                row.textureBytes = UnityStats.usedTextureMemorySize;
                row.renderTextureBytes = UnityStats.renderTextureBytes;
                row.vboBytes = UnityStats.vboTotalBytes;
            }
            for (int j = 0; j < additionalRecorders.Length; j++)
            {
                ref var recorder = ref additionalRecorders[j];
                additionalValues[index * additionalRecorders.Length + j] =
                    recorder.Valid && recorder.Count > 0 ? recorder.LastValue : Missing;
            }
        }

        void ObserveLoadLog(string condition, string stackTrace, LogType type)
        {
            if (disposed || string.IsNullOrEmpty(condition)) return;
            for (int i = 0; i < LoadPrefixes.Length; i++)
            {
                if (!condition.StartsWith(LoadPrefixes[i], StringComparison.Ordinal)) continue;
                // This is a logged checkpoint, not a measured method scope. Do not subtract
                // two unrelated checkpoints to report how long an individual routine took.
                var d = DungeonManager.I;
                int floor = d != null && d.InDungeon ? d.Level : 0;
                SaveLoadEvent(LoadPrefixes[i], condition, Stopwatch.GetTimestamp(), Time.frameCount,
                    floor, ReadWorld(d), ThreadAllocated());
                return;
            }
        }

        void SaveLoadEvent(string kind, string detail, long now, int frame, int floor, int world, long allocated)
        {
            if (loadUsed == loadEvents.Length) { ++loadDropped; return; }
            ref var ev = ref loadEvents[loadUsed++];
            ev.kind = kind; ev.detail = detail; ev.time = now; ev.frame = frame;
            ev.floor = floor; ev.world = world; ev.transition = transition; ev.allocated = allocated;
            ev.gc0 = GC.CollectionCount(0);
            ev.gc1 = GC.MaxGeneration >= 1 ? GC.CollectionCount(1) : 0;
            ev.gc2 = GC.MaxGeneration >= 2 ? GC.CollectionCount(2) : 0;
            ev.totalUsed = Profiler.GetTotalAllocatedMemoryLong();
            ev.managedUsed = Profiler.GetMonoUsedSizeLong();
        }

        static string Text(string s) => (s ?? "").Replace('\t',' ').Replace('\r',' ').Replace('\n',' ');
        string Number(double n) => n > 0 && !double.IsInfinity(n) ? n.ToString("0.######", inv) : "";
        public void Finish(string path)
        {
            // Call after measurement. Output is intentionally not streamed every frame.
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var w = new StreamWriter(stream, new UTF8Encoding(false), 65536))
            {
                w.WriteLine("# scene=" + Text(scenePath) + "\tdevice=" + Text(graphics) + "\tadapter=" + Text(renderer)
                    + "\tstopwatch_hz=" + Stopwatch.Frequency + "\trows=" + used + "\tdropped=" + dropped);
                w.WriteLine("# FrameTiming is the most recently completed frame and can lag the gameplay row; only unique nonzero frameStartTimestamp and positive ms are emitted.");
                w.WriteLine("# ProfilerRecorder raw LastValue is the most recent recorder sample (engine-buffered); blank means unavailable. Optional marker values are raw summed time, not additive. Zero draw/tri values alone do not prove active rendering.");
                w.WriteLine("# gap is Stopwatch interval between caller samples; movement is actual horizontal feet delta, includes real scene transitions; GC generation deltas are not exclusive.");
                if (extended.Active)
                {
                    w.WriteLine("# Extended v1: fixed=" + extended.Fixed + "\tplanned_fixed_warmup=" + extended.Warmup
                        + "\tplanned_fixed_samples=" + extended.Samples + "\tmemory_cycles=" + extended.Cycles + "\tmain_thread_alloc_positive_control=" + allocationCounterValid
                        + "\tbuffer_frames=" + rows.Length + "\tno_video_or_stills=true");
                    w.WriteLine("# Editor-only UnityStats: accept only positive draw+triangles on fresh actual Game-camera callbacks with a single Game View. Separate from engine-buffered native counters. Zero values are not proof, nor are subset batches a total.");
                    w.WriteLine("# room_index is zero-based (-1 corridor/lair/tavern). Same-world move only: exclude changing world or fading; coordinates, camera and health are raw. Main-thread allocation is a cumulative counter, includes probe/harness, not process-wide.");
                }
                w.Write("frame\tlabel\tfloor\tin_dungeon\tdead\tstopwatch_tick\tgap_ms\tx\ty\tz\tmove_xz_m\trig_speed\tdragon_phase\tthroat_hits\tdragon_state\tgc_gen0_delta\tgc_gen1_delta\tgc_gen2_delta\tft_sample_count\tft_frame_timestamp\tft_fresh\tft_cpu_ms\tft_main_ms\tft_render_ms\tft_gpu_ms");
                foreach (var n in names) { w.Write('\t'); w.Write(n); }
                if (extended.Active)
                {
                    w.Write("\troom_index\tworld_ordinal\tworld_changed\ttransition_id\tfade_busy\thp"
                        + "\teye_x\teye_y\teye_z\teye_qx\teye_qy\teye_qz\teye_qw\tgame_render_frame\tgame_render_delta\tgame_render_fresh"
                        + "\teditor_draw_calls\teditor_setpass_calls\teditor_triangles\teditor_vertices\teditor_srp_batcher_draws\teditor_shadow_casters"
                        + "\teditor_texture_bytes\teditor_rendertexture_bytes\teditor_vbo_bytes"
                        + "\tmain_thread_alloc_total_bytes\tmain_thread_alloc_delta_bytes\tft_main_present_wait_ms");
                    foreach (var n in AdditionalNames) { w.Write('\t'); w.Write(n); }
                }
                w.WriteLine();
                for (int i = 0; i < used; i++)
                {
                    var r = rows[i];
                    w.Write(FormattableString.Invariant($"{r.frame}\t{Text(r.label)}\t{r.floor}\t{r.dungeon}\t{r.dead}\t{r.stopwatch}\t{Number(r.gap * 1000.0 / Stopwatch.Frequency)}\t{r.x:0.####}\t{r.y:0.####}\t{r.z:0.####}\t{r.move:0.####}\t{r.speed:0.####}\t{r.phase}\t{r.throat}\t{Text(r.dragonState)}\t{r.gc0}\t{r.gc1}\t{r.gc2}\t{r.timingSamples}\t{r.timingTimestamp}\t{r.timingFresh}\t{Number(r.cpu)}\t{Number(r.main)}\t{Number(r.render)}\t{Number(r.gpu)}"));
                    for (int j = 0; j < rec.Length; j++)
                    {
                        var v = values[i * rec.Length + j];
                        w.Write('\t');
                        if (v != Missing) w.Write(v);
                    }
                    if (extended.Active) WriteExtended(w, i, r.timingFresh);
                    w.WriteLine();
                }
            }
            if (extended.Active)
            {
                var directory = Path.GetDirectoryName(Path.GetFullPath(path));
                WriteLoadEvents(Path.Combine(directory, "performance.load-events.tsv"));
            }
        }

        void WriteExtended(StreamWriter w, int index, bool timingFresh)
        {
            ref var row = ref extendedRows[index];
            w.Write(FormattableString.Invariant($"\t{row.room}\t{row.world}\t{row.newWorld}\t{row.transition}\t{row.fading}\t{row.hp:0.###}"));
            if (row.cameraValid)
                w.Write(FormattableString.Invariant($"\t{row.eye.x:0.#####}\t{row.eye.y:0.#####}\t{row.eye.z:0.#####}\t{row.view.x:0.######}\t{row.view.y:0.######}\t{row.view.z:0.######}\t{row.view.w:0.######}"));
            else w.Write("\t\t\t\t\t\t\t");
            w.Write(FormattableString.Invariant($"\t{row.gameRenderFrame}\t{row.gameRenderDelta}\t{row.scopedRender}"));
            if (row.scopedRender)
                w.Write(FormattableString.Invariant($"\t{row.editorDraw}\t{row.editorSetPass}\t{row.editorTriangles}\t{row.editorVertices}\t{row.editorSrpBatcherDraw}\t{row.editorShadowCasters}\t{row.textureBytes}\t{row.renderTextureBytes}\t{row.vboBytes}"));
            else w.Write("\t\t\t\t\t\t\t\t\t");
            w.Write('\t'); if (row.trackedAlloc >= 0) w.Write(row.trackedAlloc);
            w.Write('\t'); if (row.deltaAlloc >= 0) w.Write(row.deltaAlloc);
            w.Write('\t');
            if (timingFresh && row.mainPresentWait >= 0 && !double.IsInfinity(row.mainPresentWait))
                w.Write(row.mainPresentWait.ToString("0.######", inv));
            for (int j = 0; j < additionalRecorders.Length; j++)
            {
                var v = additionalValues[index * additionalRecorders.Length + j];
                w.Write('\t'); if (v != Missing) w.Write(v);
            }
        }

        void WriteLoadEvents(string path)
        {
            using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read))
            using (var w = new StreamWriter(stream, new UTF8Encoding(false), 16384))
            {
                w.WriteLine("# Transition sampled edges and actual selected game-log callbacks; not profiler method durations. Memory is total tracked / managed used, not process RSS or a leak proof.");
                w.WriteLine("# stopwatch_hz=" + Stopwatch.Frequency + "\trows=" + loadUsed + "\tdropped=" + loadDropped
                    + "\tmain_thread_alloc_positive_control=" + allocationCounterValid);
                w.WriteLine("event\tframe\tfloor\tworld_ordinal\ttransition_id\tstopwatch_tick\tallocated_main_total_bytes\ttotal_tracked_used_bytes\tmanaged_used_bytes\tgc_gen0_count\tgc_gen1_count\tgc_gen2_count\tdetail");
                for (int i = 0; i < loadUsed; i++)
                {
                    ref var ev = ref loadEvents[i];
                    w.Write(FormattableString.Invariant($"{ev.kind}\t{ev.frame}\t{ev.floor}\t{ev.world}\t{ev.transition}\t{ev.time}\t"));
                    if (ev.allocated >= 0) w.Write(ev.allocated);
                    w.WriteLine(FormattableString.Invariant($"\t{ev.totalUsed}\t{ev.managedUsed}\t{ev.gc0}\t{ev.gc1}\t{ev.gc2}\t{Text(ev.detail)}"));
                }
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var r in rec) if (r.Valid) r.Dispose();
            if (extended.Active)
            {
                RenderPipelineManager.endCameraRendering -= GameCameraRendered;
                Application.logMessageReceived -= ObserveLoadLog;
                foreach (var r in additionalRecorders) if (r.Valid) r.Dispose();
                VrLabSession.ClearExtendedPerformance(extended.Profile);
            }
        }
    }
}
#endif
