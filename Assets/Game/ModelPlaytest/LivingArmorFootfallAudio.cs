using UnityEngine;

namespace Podz
{
    // One small deterministic voice for the fortress, not a call into the combat
    // Sfx pool. Nothing here consumes UnityEngine.Random or changes warning cues.
    internal sealed class LivingArmorFootfallAudio : MonoBehaviour
    {
        const float Near = 8.5f;
        const int SampleRate = 22050;
        static LivingArmorFootfallAudio current;
        Transform floor;
        AudioSource voice;
        AudioClip clip;
        internal static int PlayedCount { get; private set; }
        internal static int LastPlayedFrame { get; private set; } = -1;
        internal static Vector3 LastPlayedAt { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBank()
        {
            current = null;
            PlayedCount = 0;
            LastPlayedFrame = -1;
            LastPlayedAt = Vector3.zero;
        }

        // Called once from a live knight's bind, or once after WorldRoot is ready.
        internal static bool Prepare(Transform floorRoot)
        {
            if (floorRoot == null) return false;
            if (current != null && current.floor == floorRoot) return true;
            var go = new GameObject("Armour footfall audio");
            go.transform.SetParent(floorRoot, false);
            var bank = go.AddComponent<LivingArmorFootfallAudio>();
            bank.floor = floorRoot;
            bank.clip = ContactClip();
            bank.voice = go.AddComponent<AudioSource>();
            bank.voice.playOnAwake = false;
            bank.voice.loop = false;
            bank.voice.clip = bank.clip;
            bank.voice.spatialBlend = .95f;
            bank.voice.dopplerLevel = 0f;
            bank.voice.rolloffMode = AudioRolloffMode.Logarithmic;
            bank.voice.minDistance = .9f;
            bank.voice.maxDistance = Near;
            bank.voice.priority = 200;
            bank.voice.pitch = 1f;
            current = bank;
            return true;
        }

        internal static bool TryTouchdown(Vector3 actualHeel, LivingArmor knight)
        {
            var bank = current;
            var player = PlayerRig.I;
            if (bank == null || bank.voice == null || bank.voice.isPlaying || player == null ||
                knight == null || knight.Asleep || knight.Dead || AudioListener.pause || DTime.Delta <= 0f ||
                !knight.transform.IsChildOf(bank.floor))
                return false;
            Vector3 ear = player.HeadPos;
            float sq = (ear - actualHeel).sqrMagnitude;
            if (sq > Near * Near) return false;
            float distance = Mathf.Sqrt(sq);
            float gain = .24f * (1f - .8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, Near, distance)));
            if (Rays.Blocked(ear, actualHeel + Vector3.up * .07f, player.transform)) gain *= .38f;
            bank.voice.transform.position = actualHeel;
            bank.voice.volume = gain;
            bank.voice.Play();
            LastPlayedAt = actualHeel;
            LastPlayedFrame = Time.frameCount;
            PlayedCount++;
            return true;
        }

        static AudioClip ContactClip()
        {
            const float length = .145f;
            int samples = Mathf.CeilToInt(length * SampleRate);
            var mono = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                float onset = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / .003f));
                float thud = .49f * Mathf.Sin(2f * Mathf.PI * (112f * t - 116f * t * t)) * Mathf.Exp(-49f * t);
                float metal = .23f * (Mathf.Sin(2f * Mathf.PI * 617f * t)
                    + .43f * Mathf.Sin(2f * Mathf.PI * 973f * t)
                    + .21f * Mathf.Sin(2f * Mathf.PI * 1531f * t)) * Mathf.Exp(-37f * t);
                mono[i] = onset * (thud + metal);
            }
            var result = AudioClip.Create("armour_heel_contact_metal", mono.Length, 1, SampleRate, false);
            result.SetData(mono, 0);
            return result;
        }

        void OnDestroy()
        {
            if (clip != null) Destroy(clip);
            if (current == this) current = null;
        }
    }
}