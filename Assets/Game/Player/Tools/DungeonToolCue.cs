using UnityEngine;

namespace Podz
{
    // Five original procedural Foley profiles. No external samples or global random state.
    internal static class DungeonToolCue
    {
        internal enum Event { Grip, Draw, Stow, Swing, Impact }
        internal enum Surface { Generic, Stone, Wood, Metal, Soft }
        const int ClipCount = 25 + 5 * 4;
        static readonly AudioClip[] Clips = new AudioClip[ClipCount];
        static readonly AudioSource[] Voices = new AudioSource[4];
        static readonly float[] Last = new float[ClipCount];
        static readonly float[] Fundamental = { 930, 190, 710, 125, 290 };
        static readonly float[] Ring = { .53f, .04f, .64f, .18f, .82f };
        static readonly float[] Length = { .075f, .145f, .13f, .17f, .23f };
        const int Rate = 24000;

        internal static bool Active(ToolType type) => Tools.InDungeon &&
            (int)type >= (int)ToolType.Spatula && (int)type <= (int)ToolType.Shield;
        
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            foreach (var clip in Clips) if (clip != null) Object.Destroy(clip);
            System.Array.Clear(Clips, 0, Clips.Length);
            System.Array.Clear(Voices, 0, Voices.Length);
            for (int i = 0; i < Last.Length; i++) Last[i] = -100f;
        }

        internal static Surface IdentifySurface(Collider col)
        {
            if (col == null) return Surface.Generic;
            var hit = col.GetComponentInParent<HitZone>();
            if (hit != null && hit.Owner != null)
                return hit.Owner.Kind == MonsterKind.Armor ? Surface.Metal : Surface.Soft;
            Surface Name(string label)
            {
                if (string.IsNullOrEmpty(label)) return Surface.Generic;
                label = label.ToLowerInvariant();
                if (label.Contains("metal") || label.Contains("iron") || label.Contains("steel") ||
                    label.Contains("brass") || label.Contains("armor")) return Surface.Metal;
                if (label.Contains("wood") || label.Contains("doorleaf") || label.Contains("plank") ||
                    label.Contains("timber") || label.Contains("oak")) return Surface.Wood;
                if (label.Contains("cloth") || label.Contains("leather") || label.Contains("grass") ||
                    label.Contains("soil") || label.Contains("moss")) return Surface.Soft;
                if (label.Contains("stone") || label.Contains("rock") || label.Contains("brick") ||
                    label.Contains("masonry") || label.Contains("column") || label.Contains("floor") ||
                    label.Contains("wall")) return Surface.Stone;
                return Surface.Generic;
            }
            if (col.sharedMaterial != null)
            {
                var material = Name(col.sharedMaterial.name);
                if (material != Surface.Generic) return material;
            }
            var tr = col.transform;
            // Prefer a real renderer material over broad hierarchy names (e.g. "Floor").
            if (tr.TryGetComponent<Renderer>(out var renderer) && renderer.sharedMaterial != null)
            {
                var material = Name(renderer.sharedMaterial.name);
                if (material != Surface.Generic) return material;
            }
            for (int i = 0; i < 3 && tr != null; i++, tr = tr.parent)
            {
                var material = Name(tr.name);
                if (material != Surface.Generic) return material;
            }
            return Surface.Generic;
        }

        internal static void Play(ToolType type, Event cue, Vector3 position, Collider contact = null)
        {
            if (!Active(type) || !Application.isPlaying || Sfx.I == null || PlayerRig.I == null ||
                (PlayerRig.I.HeadPos - position).sqrMagnitude > 36f) return;
            int tool = (int)type - (int)ToolType.Spatula;
            var surface = cue == Event.Impact ? IdentifySurface(contact) : Surface.Generic;
            int key = surface == Surface.Generic ? 5 * tool + (int)cue :
                25 + 4 * tool + ((int)surface - 1);
            float now = Time.unscaledTime;
            if (now - Last[key] < (cue == Event.Impact || cue == Event.Swing ? .26f : .10f)) return;
            for (int i = 0; i < Voices.Length; i++)
            {
                var voice = Voices[i];
                if (voice != null && voice.isPlaying) continue;
                if (voice == null)
                {
                    var node = new GameObject("Dungeon tool Foley " + i);
                    node.transform.SetParent(Sfx.I.transform, false);
                    Voices[i] = voice = node.AddComponent<AudioSource>();
                    voice.playOnAwake = false;
                    voice.spatialBlend = .88f;
                    voice.dopplerLevel = 0;
                    voice.minDistance = .6f;
                    voice.maxDistance = 6f;
                }
                if (Clips[key] == null) Clips[key] = Make(tool, cue, surface);
                voice.transform.position = position;
                voice.volume = cue == Event.Impact ? .48f : cue == Event.Swing ? .24f : .33f;
                voice.clip = Clips[key];
                voice.Play();
                Last[key] = now;
                return;
            }
        }

        static AudioClip Make(int tool, Event cue, Surface surface)
        {
            bool strike = cue == Event.Impact, swing = cue == Event.Swing;
            float impactLength = surface == Surface.Metal ? Mathf.Max(.20f, Length[tool]) :
                surface == Surface.Soft ? .09f : surface == Surface.Wood ? .12f : Length[tool];
            int length = (int)(Rate * (strike ? impactLength : swing || cue == Event.Draw ? .16f : .10f));
            var samples = new float[length];
            var random = new System.Random(54021 + tool * 41 + (int)cue + (int)surface * 57);
            float low = 0;
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / Rate, p = (float)i / (length - 1);
                float white = (float)random.NextDouble() * 2f - 1f;
                low += (white - low) * (tool == 1 || tool == 3 ? .15f : .36f);
                float textile = low * .9f + (white - low) * (tool == 1 ? .28f : .12f);
                float phase = Fundamental[tool] * t * (cue == Event.Stow ? .66f : cue == Event.Grip ? .47f : 1f);
                float metal = Mathf.Sin(phase * 2f * Mathf.PI) * .63f +
                    Mathf.Sin(phase * 2.67f * 2f * Mathf.PI) * .21f;
                float air = .45f + Mathf.Sin(t * (tool + 2) * 58f) * .24f;
                float attack = Mathf.Clamp01(t / (swing ? .025f : .003f));
                float release = Mathf.Pow(1f - p, swing ? 1.65f : strike ? 2.5f : 3.2f);
                float handling = cue == Event.Draw ? 1f + .56f * Mathf.Sin(p * 18f) :
                    cue == Event.Stow ? 1f + .34f * Mathf.Sin(p * 31f) : 1f;
                float tone = swing ? textile * air :
                    textile * (strike ? .70f : .48f) + metal * Ring[tool] * (strike ? .63f : .22f);
                if (strike)
                {
                    // Material pair: reverberant struck metal, hard short mineral crack,
                    // damped timber knock, muted soft target. Retain the tool's own signature.
                    switch (surface)
                    {
                        case Surface.Stone:
                            tone = tone * .66f + (white - low) * Mathf.Exp(-t * 94f) * .37f;
                            break;
                        case Surface.Wood:
                            tone = tone * .39f + Mathf.Sin(t * 2f*Mathf.PI*145f) * Mathf.Exp(-t*48f)*.42f + low*.23f;
                            break;
                        case Surface.Metal:
                            tone = tone * .63f + (Mathf.Sin(t*2f*Mathf.PI*1180f) + .36f*Mathf.Sin(t*2f*Mathf.PI*2710f))*.23f;
                            break;
                        case Surface.Soft:
                            tone = tone * .16f + low*.56f;
                            break;
                    }
                }
                samples[i] = Mathf.Clamp(attack * release * handling * tone, -.95f, .95f);
            }
            var clip = AudioClip.Create("Dungeon tool " + tool + " " + cue + " " + surface, length, 1, Rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
