using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // Original, short procedural cues; no source media, Unity Random, screen UI, or gameplay feedback dependency.
    internal static class MonsterSpatialCue
    {
        internal enum Event { Notice, Warning, Contact, Recover, Breath, Step }
        const int SampleRate = 24000;
        const int VoiceCount = 8;
        static readonly Dictionary<int, AudioClip> Clips = new Dictionary<int, AudioClip>();
        static readonly AudioSource[] Voices = new AudioSource[VoiceCount];
        static readonly float[] LastByCue = new float[42];
        static int _sequence;
        static AnimationCurve _rolloff;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach (var clip in Clips.Values) if (clip != null) Object.Destroy(clip);
            Clips.Clear();
            System.Array.Clear(Voices, 0, Voices.Length);
            for (int i = 0; i < LastByCue.Length; i++) LastByCue[i] = -100f;
            _sequence = 0;
            _rolloff = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(.18f, .64f), new Keyframe(.52f, .22f), new Keyframe(1f, 0f));
        }

        internal static void StateChanged(MonsterKind kind, string from, string to, Vector3 at)
        {
            // Strike warnings with authored clips are handled at the attacking limb in their own controllers.
            switch (kind)
            {
                case MonsterKind.Slime:
                    if (to == "Готовится") Play(kind, Event.Warning, at);
                    else if (to == "Прыжок" || to == "На лице") Play(kind, Event.Contact, at);
                    else if (from == "Покой" && to == "Преследует") Play(kind, Event.Notice, at);
                    break;
                case MonsterKind.Mushroom:
                    if (to == "Бегство") Play(kind, Event.Notice, at);
                    else if (to == "Устал") Play(kind, Event.Recover, at);
                    break;
                case MonsterKind.Mandrake:
                    if (from == "Спит" && to == "Настороже") Play(kind, Event.Notice, at);
                    break;
                case MonsterKind.Basilisk:
                    if (from == "Патруль" && to == "Наступает") Play(kind, Event.Notice, at);
                    else if (to == "Хвост: замах") Play(kind, Event.Breath, at);
                    else if (to == "Клевок") Play(kind, Event.Contact, at);
                    break;
                case MonsterKind.Armor:
                    if ((from == "Спит" || from == "Патруль") && to == "Наступает") Play(kind, Event.Notice, at);
                    else if (to == "Меч застрял") Play(kind, Event.Contact, at);
                    break;
                case MonsterKind.Mimic:
                    if (to == "Готовится") Play(kind, Event.Warning, at);
                    else if (from == "Готовится" && to == "Раскрыт") Play(kind, Event.Contact, at);
                    break;
                case MonsterKind.Dragon:
                    if (to == "Разбег") Play(kind, Event.Breath, at);
                    else if (to == "После посадки") Play(kind, Event.Contact, at);
                    break;
            }
        }

        internal static void Play(MonsterKind kind, Event cue, Vector3 at)
        {
            var player = PlayerRig.I;
            var router = Sfx.I;
            if (player == null || router == null || !Application.isPlaying) return;
            int k = (int)kind * 6 + (int)cue;
            if ((uint)k >= (uint)LastByCue.Length) return;
            bool small = cue == Event.Step || cue == Event.Breath;
            float limit = kind == MonsterKind.Dragon ? 20f : small ? 6.5f : 11f;
            if ((player.HeadPos - at).sqrMagnitude > limit * limit) return;
            float now = Time.unscaledTime;
            if (now - LastByCue[k] < (small ? .085f : .155f)) return;
            AudioSource source = null;
            // Keep a pair of voices reserved for the warnings that convey reaction time.
            for (int i = 0; i < (cue == Event.Warning ? VoiceCount : VoiceCount - 2); i++)
            {
                if (Voices[i] != null && Voices[i].isPlaying) continue;
                source = Voices[i];
                if (source == null)
                {
                    var node = new GameObject("Monster spatial cue");
                    node.transform.SetParent(router.transform, false);
                    source = node.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.loop = false;
                    source.spatialBlend = 1f;
                    source.dopplerLevel = 0f;
                    source.spread = 0f;
                    source.rolloffMode = AudioRolloffMode.Custom;
                    source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _rolloff);
                    Voices[i] = source;
                }
                break;
            }
            if (source == null) return;
            LastByCue[k] = now;
            int variant = ((_sequence++) & 1);
            int key = k * 2 + variant;
            if (!Clips.TryGetValue(key, out var clip) || clip == null)
            {
                clip = Generate(kind, cue, variant);
                Clips[key] = clip;
            }
            source.transform.position = at;
            source.minDistance = kind == MonsterKind.Dragon ? 1.8f : .7f;
            source.maxDistance = limit;
            source.volume = cue == Event.Warning ? .45f : small ? .20f : .32f;
            source.priority = cue == Event.Warning ? 100 : 150;
            source.clip = clip;
            source.Play();
        }

        static AudioClip Generate(MonsterKind kind, Event cue, int variant)
        {
            float duration = cue == Event.Warning ? .40f : cue == Event.Notice ? .30f :
                cue == Event.Recover ? .52f : cue == Event.Breath ? .45f : cue == Event.Step ? .14f : .26f;
            var samples = new float[Mathf.CeilToInt(SampleRate * duration)];
            uint rng = (uint)(89173 + (int)kind * 1009 + (int)cue * 2971 + variant * 2963);
            float randomLow = 0f, last = 0f, phase = 0f;
            float root = kind switch
            {
                MonsterKind.Slime => 132f, MonsterKind.Mushroom => 246f, MonsterKind.Mandrake => 186f,
                MonsterKind.Basilisk => 322f, MonsterKind.Armor => 307f, MonsterKind.Mimic => 113f, _ => 54f
            };
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / SampleRate, p = (float)i / (samples.Length - 1);
                rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5;
                float white = (rng & 0xFFFF) / 32767.5f - 1f;
                randomLow += (white - randomLow) * (kind == MonsterKind.Mandrake ? .18f : .055f);
                float hz = root * (variant == 0 ? 1f : .88f) * Mathf.Lerp(cue == Event.Warning ? .7f : 1.16f, cue == Event.Warning ? 1.38f : .62f, p);
                phase += 2f * Mathf.PI * hz / SampleRate;
                float ring = Mathf.Sin(phase), rasp = randomLow * 2.8f, air = (white - last) * .22f;
                last = white;
                float shape = kind switch
                {
                    MonsterKind.Slime => (ring * .48f + rasp * .41f) * (.44f + .56f * Mathf.Pow(Mathf.Cos(phase * .035f), 2f)),
                    MonsterKind.Mushroom => (ring * .29f + air * .45f + rasp * .31f) * (.8f + .2f * Mathf.Sin(t * 177f)),
                    MonsterKind.Mandrake => air * .32f + rasp * .59f + ring * .10f,
                    MonsterKind.Basilisk => ring * .37f + Mathf.Sin(phase * 2.79f) * .18f + rasp * .4f,
                    MonsterKind.Armor => ring * .33f + Mathf.Sin(phase * 2.17f) * .25f + Mathf.Sin(phase * 4.18f) * .16f + air * .20f,
                    MonsterKind.Mimic => ring * .34f + Mathf.Sin(phase * 1.52f) * .18f + rasp * .43f + air * .13f,
                    _ => ring * .44f + Mathf.Sin(phase * 1.98f) * .16f + rasp * .55f
                };
                if (cue == Event.Breath || cue == Event.Recover)
                    shape = .65f * shape + .35f * rasp + air * .12f;
                if (cue == Event.Contact || cue == Event.Step)
                    shape = shape * .77f + air * .23f;
                float fade = Mathf.Clamp01(t / .018f) * Mathf.Pow(Mathf.Max(0f, 1f - p), cue == Event.Contact || cue == Event.Step ? 2f : .7f);
                samples[i] = Mathf.Clamp(shape * fade * .56f, -.61f, .61f);
            }
            var clip = AudioClip.Create($"Podz_{kind}_{cue}_{variant + 1}", samples.Length, 1, SampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
