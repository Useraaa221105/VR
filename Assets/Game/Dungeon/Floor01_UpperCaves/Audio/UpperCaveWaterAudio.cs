using UnityEngine;

namespace Podz
{
    // One decor-only source, owned by a single Upper Caves visit. No Update, colliders or gameplay hooks.
    internal static class UpperCaveWaterAudio
    {
        internal const string EmitterName = "Audio_UpperCaveWater";
        const string ResourcePath = "PodzDungeonAudio/UpperCaveWaterMono";
        const string PoolName = "IrregularShallowPool";
        const string AuthoredRoomKey = "F1_Room_4_5_8x13_Ports12";

        internal static bool Install(Transform floorRoot)
        {
            if (floorRoot == null) return false;
            if (floorRoot.Find(EmitterName) != null) return true;

            // This live room owns its sound. Missing/disabled is an intentional edit,
            // not a request to restore a procedural source.
            foreach (Transform room in floorRoot)
            {
                if (!room.TryGetComponent<DungeonBlock>(out var block) || block.SourceKey != AuthoredRoomKey)
                    continue;
                var authored = room.Find(EmitterName)?.GetComponent<AudioSource>();
                if (authored == null || !authored.isActiveAndEnabled || authored.clip == null) return false;
                if (!authored.isPlaying) Play(authored);
                return true;
            }

            Renderer water = null;
            float bestArea = 0f;
            foreach (var renderer in floorRoot.GetComponentsInChildren<Renderer>(false))
            {
                if (!renderer.enabled || renderer.gameObject.name != PoolName) continue;
                var size = renderer.bounds.size;
                float area = size.x * size.z;
                if (area <= bestArea) continue;
                water = renderer;
                bestArea = area;
            }
            if (water == null) return false;

            var clip = Resources.Load<AudioClip>(ResourcePath);
            if (clip == null) return false;

            var node = new GameObject(EmitterName);
            node.transform.SetParent(floorRoot, false);
            // The authored pool has an offset mesh; its transform origin alone is not the water.
            node.transform.position = water.bounds.center + Vector3.up * .18f;
            var source = node.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = clip;
            source.loop = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.3f;
            source.maxDistance = 8.5f;
            source.priority = 220;
            source.volume = .46f;
            source.bypassReverbZones = true; // the field recording already carries audible space
            Play(source);
            return true;
        }

        static void Play(AudioSource source)
        {
            source.Play();
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var clip = source.clip;
            Debug.Log($"[UpperCaveWater] installed at {source.transform.position:F2} ({clip.channels}ch, {clip.frequency}Hz).", source.gameObject);
#endif
        }
    }
}
