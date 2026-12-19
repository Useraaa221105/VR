#if UNITY_EDITOR
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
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
        const long Missing = long.MinValue;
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

        public PassiveMainFrameRecorder(int frameLimit = 24000)
        {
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
                w.Write("frame\tlabel\tfloor\tin_dungeon\tdead\tstopwatch_tick\tgap_ms\tx\ty\tz\tmove_xz_m\trig_speed\tdragon_phase\tthroat_hits\tdragon_state\tgc_gen0_delta\tgc_gen1_delta\tgc_gen2_delta\tft_sample_count\tft_frame_timestamp\tft_fresh\tft_cpu_ms\tft_main_ms\tft_render_ms\tft_gpu_ms");
                foreach (var n in names) { w.Write('\t'); w.Write(n); }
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
                    w.WriteLine();
                }
            }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            foreach (var r in rec) if (r.Valid) r.Dispose();
        }
    }
}
#endif
