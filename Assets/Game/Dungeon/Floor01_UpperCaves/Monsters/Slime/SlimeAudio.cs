using UnityEngine;

namespace Podz
{
    // Authored short mono WAVs, independent of Unity Random and the shared player/kitchen Sfx pool.
    // The three reusable one-shot channels isolate attack warnings from nearby movement and impacts.
    internal static class SlimeAudio
    {
        internal enum Cue { Move, Warning, Jump, Attack, Hit, Win }

        const string Folder = "PodzDungeonAudio/Slime/";
        static readonly int[] VariantCounts = { 2, 2, 2, 4, 2, 2 };
        static readonly string[] CueNames = { "Move", "Warning", "Jump", "Attack", "Hit", "Win" };
        static readonly float[] Volume = { .224f, .40f, .208f, .16f, .285f, .40f };
        static readonly float[] Gap = { .80f, .30f, .18f, .72f, .20f, .25f };
        static readonly float[] Distance = { 6f, 10f, 8f, 8f, 7f, 9f };
        static readonly int[] Priority = { 180, 70, 110, 85, 125, 110 };
        static readonly int[] VoiceSlot = { 2, 0, 1, 1, 2, 2 };
        static readonly int[] Rank = { 0, 3, 2, 3, 1, 2 };
        static readonly string[] VoiceNames = { "Slime warning", "Slime jump and attack", "Slime movement and impacts" };
        static readonly AudioClip[][] Clips = new AudioClip[VariantCounts.Length][];
        static readonly AudioSource[] Voices = new AudioSource[VoiceNames.Length];
        static readonly int[] VoiceRank = new int[VoiceNames.Length];
        static readonly int[] NextVariant = new int[VariantCounts.Length];
        static readonly float[] Last = new float[VariantCounts.Length];
        static bool _loaded;
        static AnimationCurve _rolloff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            System.Array.Clear(Clips, 0, Clips.Length);
            System.Array.Clear(Voices, 0, Voices.Length);
            System.Array.Clear(VoiceRank, 0, VoiceRank.Length);
            System.Array.Clear(NextVariant, 0, NextVariant.Length);
            for (int i = 0; i < Last.Length; i++) Last[i] = -100f;
            _loaded = false;
            _rolloff = null;
        }

        // Load tiny prepared clips once when the first slime is initialized, before any encounter.
        internal static void Preload()
        {
            if (_loaded || !Application.isPlaying) return;
            _loaded = true;
            _rolloff = new AnimationCurve(
                new Keyframe(0f, 1f), new Keyframe(.22f, .64f),
                new Keyframe(.55f, .17f), new Keyframe(1f, 0f));
            for (int i = 0; i < Clips.Length; i++)
            {
                Clips[i] = new AudioClip[VariantCounts[i]];
                for (int j = 0; j < Clips[i].Length; j++)
                {
                    string path = Folder + CueNames[i] + (j + 1);
                    Clips[i][j] = Resources.Load<AudioClip>(path);
                    if (Clips[i][j] == null)
                        Debug.LogError("[SlimeAudio] Missing audio: " + path);
                }
            }
        }

        internal static void Play(Cue cue, Vector3 at)
        {
            var rig = PlayerRig.I;
            var router = Sfx.I;
            if (rig == null || router == null || !Application.isPlaying) return;
            int k = (int)cue, slot = VoiceSlot[k];
            float distSqr = (rig.HeadPos - at).sqrMagnitude;
            if (distSqr >= Distance[k] * Distance[k]) return;
            float now = Time.unscaledTime;
            var source = Voices[slot];
            bool busy = source != null && source.isPlaying;
            // A much closer event of the same importance may replace a remote transient.
            bool nearer = busy && distSqr * 4f < (rig.HeadPos - source.transform.position).sqrMagnitude;
            if (now - Last[k] < Gap[k] && !nearer) return;
            if (busy && (Rank[k] < VoiceRank[slot] || (Rank[k] == VoiceRank[slot] && !nearer))) return;
            Preload();
            if (Clips[k] == null) return;
            int variant = NextVariant[k];
            var clip = Clips[k][variant];
            if (clip == null) return;
            if (source == null)
            {
                var node = new GameObject(VoiceNames[slot]);
                node.transform.SetParent(router.transform, false);
                source = node.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 1f;
                source.dopplerLevel = 0f;
                source.spread = 0f;
                source.rolloffMode = AudioRolloffMode.Custom;
                source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _rolloff);
                Voices[slot] = source;
            }
            // Never overlay multiple sounds in this channel: one clip per source.
            if (busy) source.Stop();
            source.transform.position = at;
            source.minDistance = 1.1f;
            source.maxDistance = Distance[k];
            source.volume = Volume[k];
            source.priority = Priority[k];
            source.pitch = 1f;
            source.clip = clip;
            VoiceRank[slot] = Rank[k];
            Last[k] = now;
            NextVariant[k] = (variant + 1) % Clips[k].Length;
            source.Play();
        }
    }
}
