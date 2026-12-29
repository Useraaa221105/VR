#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEditor;
using UnityEngine;

namespace Podz.EditorLab
{
    internal readonly struct ExtendedPerfOptions
    {
        internal readonly string Profile;
        internal readonly bool Fixed;
        internal readonly int Samples, Warmup, Cycles;
        internal bool Active => !string.IsNullOrEmpty(Profile);
        internal ExtendedPerfOptions(string profile, bool fixedViews, int samples, int warmup, int cycles)
        { Profile = profile; Fixed = fixedViews; Samples = samples; Warmup = warmup; Cycles = cycles; }
    }

    public static partial class VrLabSession
    {
        const string ExtendedPerfProfileKey = "Podz.VrLab.ExtendedPerfProfile";
        const string ExtendedPerfFixedKey = "Podz.VrLab.ExtendedPerfFixed";
        const string ExtendedPerfSamplesKey = "Podz.VrLab.ExtendedPerfSamples";
        const string ExtendedPerfWarmupKey = "Podz.VrLab.ExtendedPerfWarmup";
        const string ExtendedPerfCyclesKey = "Podz.VrLab.ExtendedPerfCycles";

        // Invoked explicitly by QA. Fixed uses the isolated floor selector, ordinary uses
        // actual player inputs and native progression. Neither branch records photo/video.
        public static void StartExtendedPerformance(string label, bool fixedViews, int samples = 3000,
            int warmup = 480, int randomSeed = 20261218)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("Supply an A/B run label.", nameof(label));
            if (samples < 1 || samples > 10000) throw new ArgumentOutOfRangeException(nameof(samples));
            if (warmup < 1 || warmup > 1500) throw new ArgumentOutOfRangeException(nameof(warmup));
            StartExtended(label, fixedViews, samples, warmup, 0, randomSeed);
        }

        // Separate same-Play memory cycles. The return is an isolated menu transition only;
        // it does not touch the kitchen, normal save, or game settings.
        public static void StartExtendedMemoryCycles(string label, int cycles = 3, int settle = 480,
            int randomSeed = 20261218)
        {
            if (string.IsNullOrWhiteSpace(label)) throw new ArgumentException("Supply an A/B run label.", nameof(label));
            if (cycles < 2 || cycles > 5) throw new ArgumentOutOfRangeException(nameof(cycles));
            if (settle < 120 || settle > 1200) throw new ArgumentOutOfRangeException(nameof(settle));
            StartExtended(label, true, 0, settle, cycles, randomSeed);
        }

        static void StartExtended(string label, bool fixedViews, int samples, int warmup, int cycles, int randomSeed)
        {
            Prepare(fixedViews ? "Stage2 Fixed Views" : "Test Ordinary Six Hunts", fixedViews, randomSeed, null);
            SessionState.SetString(ExtendedPerfProfileKey, SessionState.GetString(SaveSystem.VrLabSessionKey, ""));
            SessionState.SetBool(ExtendedPerfFixedKey, fixedViews);
            SessionState.SetInt(ExtendedPerfSamplesKey, samples);
            SessionState.SetInt(ExtendedPerfWarmupKey, warmup);
            SessionState.SetInt(ExtendedPerfCyclesKey, cycles);
            SessionState.SetString(PerfKey, label);
        }

        internal static ExtendedPerfOptions ExtendedPerformanceOptions()
        {
            string profile = SessionState.GetString(ExtendedPerfProfileKey, "");
            if (string.IsNullOrEmpty(profile) || profile != SessionState.GetString(SaveSystem.VrLabSessionKey, "")
                || string.IsNullOrEmpty(SessionState.GetString(PerfKey, ""))) return default;
            return new ExtendedPerfOptions(profile, SessionState.GetBool(ExtendedPerfFixedKey, false),
                SessionState.GetInt(ExtendedPerfSamplesKey, 3000), SessionState.GetInt(ExtendedPerfWarmupKey, 480),
                SessionState.GetInt(ExtendedPerfCyclesKey, 0));
        }

        internal static void ClearExtendedPerformance(string ownProfile)
        {
            if (string.IsNullOrEmpty(ownProfile) || ownProfile != SessionState.GetString(ExtendedPerfProfileKey, "")) return;
            SessionState.EraseString(ExtendedPerfProfileKey);
            SessionState.EraseBool(ExtendedPerfFixedKey);
            SessionState.EraseInt(ExtendedPerfSamplesKey);
            SessionState.EraseInt(ExtendedPerfWarmupKey);
            SessionState.EraseInt(ExtendedPerfCyclesKey);
        }
    }

    public static partial class LabGameScenario
    {
        sealed partial class Runner
        {
            // Fixed virtual-camera benchmark only. Not a gameplay progression test.
            IEnumerator Stage2FixedViews()
            {
                var options = VrLabSession.ExtendedPerformanceOptions();
                if (options.Active && options.Fixed)
                {
                    // MenuButton also requests pictures; pass no capture delegate for every step.
                    var quiet = new Runner(send, null, check);
                    yield return quiet.QuietFixedViews(options);
                }
                else yield return LegacyFixedViews();
            }

            IEnumerator QuietFixedViews(ExtendedPerfOptions options)
            {
                if (!SaveSystem.VrLabProfileActive || !SaveSystem.VrLabProfileCheats || !DebugOverlay.TestMode || Guide.God)
                { check("perf-isolation", false, "Requires fresh isolated fixed-view profile, God off"); yield break; }
                yield return AssistedSetup(FixtureAction.GrantKit,0, "perf-kit", ()=>P != null && P.Has(ToolType.Cleaver),
                    ()=>"Isolated loadout only; no effects during a measured window");
                if (!reached || P == null || !P.Has(ToolType.Shield))
                { check("perf-kit-ready", false, "The complete fixed benchmark loadout was not obtained."); yield break; }
                if (options.Cycles > 0) { yield return QuietMemoryCycles(options); yield break; }
                for (int level = 1; level <= 4; level++)
                {
                    int floor = level;
                    yield return AssistedSetup(FixtureAction.EnterFloor,floor, "perf-enter-"+floor,
                        ()=>D != null && D.InDungeon && D.Level == floor && Steady && !DebugOverlay.VrMenuOpen,
                        ()=>"floor="+D?.Level);
                    if (!reached || D == null || D.Level != floor || !Steady || P.Cam == null)
                    { check("perf-ready-"+floor, false, "Floor not reached with ready virtual camera."); yield break; }
                    Neutral();
                    string warmLabel = "warmup-fixed-f" + floor;
                    string sampleLabel = "activity=stationary fixed-f" + floor;
                    frame.label = warmLabel;
                    for (int i = 0; i < options.Warmup; i++) { send(frame); yield return null; }
                    if (!Steady || D.Level != floor)
                    { check("perf-warm-"+floor, false, "Floor changed or player not alive after warmup."); yield break; }
                    Vector3 feet = P.Feet;
                    var camera = P.Cam.transform;
                    Vector3 eye = camera.position;
                    Quaternion orientation = camera.rotation;
                    float hp = P.Health.HP;
                    frame.label = sampleLabel;
                    for (int i = 0; i < options.Samples; i++) { send(frame); yield return null; }
                    if (!Steady || D.Level != floor || P.Cam == null || P.Cam.transform != camera)
                    { check("perf-fixed-"+floor, false, "Floor/camera/rig did not survive the sample window."); yield break; }
                    float feetDrift = Vector3.Distance(feet, P.Feet);
                    float eyeDrift = Vector3.Distance(eye, camera.position);
                    float yawDrift = Quaternion.Angle(orientation, camera.rotation);
                    check("perf-fixed-"+floor, feetDrift <= .06f && eyeDrift <= .06f && yawDrift <= .25f && P.Health.HP == hp,
                        $"warmup={options.Warmup}; sample-inputs={options.Samples}; start feet={feet:F4}; eye={eye:F4}; camera={orientation:F5}; "
                        + $"end drift feet={feetDrift:F4}m eye={eyeDrift:F4}m angle={yawDrift:F4}deg; HP={hp}->{P.Health.HP}; check full per-frame telemetry and actual draws");
                }
            }

            IEnumerator QuietMemoryCycles(ExtendedPerfOptions options)
            {
                yield return SettleForMemory(0, 0, options.Warmup);
                if (!reached) yield break;
                for (int cycle = 1; cycle <= options.Cycles; ++cycle)
                {
                    for (int level = 1; level <= 4; ++level)
                    {
                        int floor = level;
                        yield return AssistedSetup(FixtureAction.EnterFloor,floor, $"perf-cycle-{cycle}-enter-{floor}",
                            ()=>D != null && D.InDungeon && D.Level == floor && Steady && !DebugOverlay.VrMenuOpen,
                            ()=>"floor="+D?.Level);
                        if (!reached) yield break;
                        yield return SettleForMemory(cycle, floor, options.Warmup);
                        if (!reached) yield break;
                    }
                    yield return AssistedSetup(FixtureAction.ReturnHome,0, $"perf-cycle-{cycle}-return",
                        ()=>D != null && !D.InDungeon && Steady && !DebugOverlay.VrMenuOpen,
                        ()=>"menu return to isolated start; no kitchen interaction");
                    if (!reached) yield break;
                    yield return SettleForMemory(cycle, 0, options.Warmup);
                    if (!reached) yield break;
                }
            }

            IEnumerator SettleForMemory(int cycle, int floor, int frames)
            {
                Neutral();
                string warm = $"activity=memory-warm c{cycle} f{floor}";
                string settled = $"activity=memory-settled c{cycle} f{floor}";
                for (int i = 0; i < frames; ++i)
                {
                    frame.label = i < frames - 60 ? warm : settled;
                    send(frame); yield return null;
                }
                reached = Steady && !Guide.God && D != null && (floor == 0 ? !D.InDungeon : D.InDungeon && D.Level == floor);
                check($"perf-memory-cycle{cycle}-floor{floor}", reached,
                    $"settle inputs={frames}; sampled tail=60; verify eventual cleanup event before claiming retained growth");
            }

            IEnumerator LegacyFixedViews()
            {
                if (!SaveSystem.VrLabProfileActive || !SaveSystem.VrLabProfileCheats)
                { check("perf-isolation",false,"Requires new isolated editor-only profile"); yield break; }
                yield return AssistedSetup(FixtureAction.GrantKit,0, "perf-kit", ()=>P.Has(ToolType.Cleaver), ()=>"Test kit only");
                for (int floor=1; floor<=4; floor++)
                {
                    int level = floor;
                    yield return AssistedSetup(FixtureAction.EnterFloor,level, "perf-enter-"+level, ()=>D!=null && D.InDungeon && D.Level==level && Steady && !DebugOverlay.VrMenuOpen, ()=>"floor="+D?.Level);
                    if (D==null || D.Level!=level || !Steady) yield break;
                    Neutral();
                    // Use the entry pose on 1–3, and keep the entrance view on floor 4
                    // so the stationary test does not accidentally start combat.
                    Vector3 feet=P.Feet;
                    for(int i=0;i<195;i++){frame.label="warmup-fixed-f"+level;send(frame);yield return null;}
                    Shot("FIXED-floor-"+level);
                    for(int i=0;i<45;i++){frame.label="warmup-after-shot-f"+level;send(frame);yield return null;}
                    for(int i=0;i<180;i++){frame.label="activity=stationary fixed-f"+level;send(frame);yield return null;}
                    check("fixed-view-"+level, (P.Feet-feet).sqrMagnitude<.015f,
                        "feet="+P.Feet.ToString("F4")+"; camera="+P.Cam.transform.position.ToString("F4")+"; rotation="+P.Cam.transform.rotation.ToString("F5")+"; same live scene camera");
                }
            }
        }
    }
}
#endif
