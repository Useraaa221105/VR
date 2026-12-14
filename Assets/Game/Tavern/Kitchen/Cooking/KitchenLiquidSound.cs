using UnityEngine;

namespace Podz
{
    // One fixed spatial source per tap and one shared between the two pots for
    // the sole pitcher. A failed setup does not affect the liquid mechanics.
    internal sealed class KitchenLiquidSound : MonoBehaviour
    {
        AudioSource _source;
        bool _paused;

        internal static KitchenLiquidSound Create(Transform parent, string key, float volume)
        {
            var clip = Resources.Load<AudioClip>("PodzKitchenAudio/" + key);
            if (clip == null) return null;

            var go = new GameObject(key + "Sound");
            go.transform.SetParent(parent, false);
            var cue = go.AddComponent<KitchenLiquidSound>();
            var source = cue._source = go.AddComponent<AudioSource>();
            source.clip = clip;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.2f;
            source.maxDistance = 7f;
            source.dopplerLevel = 0;
            source.volume = volume;
            return cue;
        }

        internal void PlayAt(Vector3 impact)
        {
            if (!isActiveAndEnabled || DTime.Paused) return;
            transform.position = impact;
            _paused = false;
            _source.Play();
        }

        internal void Stop()
        {
            if (_source != null) _source.Stop();
        }

        void Update()
        {
            if (_paused == DTime.Paused) return;
            _paused = DTime.Paused;
            if (_paused) _source.Pause();
            else _source.UnPause();
        }

        void OnDisable() => Stop();
    }
}
