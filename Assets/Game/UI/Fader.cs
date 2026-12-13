using System;
using System.Collections;
using UnityEngine;

namespace Podz
{
    /// <summary>Затемнение экрана для телепортов (0,35 с туда, 0,35 с обратно). Камера не двигается — только чёрный экран.</summary>
    public class Fader : MonoBehaviour
    {
        public static Fader I;
        Renderer _quad;
        Material _desktopOverlay;
        bool _xrOverlay;
        float _transition, _obstruction;
        public bool Busy { get; private set; }

        public void AttachTo(Transform cam)
        {
            transform.SetParent(cam, false);
            transform.localPosition = new Vector3(0, 0, 0.08f);
            _quad = Prim.Quad("Fade", transform, Vector3.zero, new Vector2(1f, 1f), new Color(0, 0, 0, 0));
            _desktopOverlay = _quad.sharedMaterial;
            _quad.gameObject.SetActive(false);
        }

        public void Run(Action inDark, Action afterFade = null)
        {
            if (Busy) return;
            StartCoroutine(Co(inDark, afterFade));
        }

        IEnumerator Co(Action inDark, Action afterFade)
        {
            Busy = true;
            Sfx.Play(SfxId.Whoosh);
            for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime) { Set(t / 0.35f); yield return null; }
            Set(1);
            yield return null;
            try { inDark?.Invoke(); }
            catch (Exception e) { Debug.LogException(e); }
            yield return null;
            for (float t = 0; t < 0.35f; t += Time.unscaledDeltaTime) { Set(1 - t / 0.35f); yield return null; }
            Set(0);
            Busy = false;
            afterFade?.Invoke();
        }

        public void SetObstruction(float alpha)
        {
            if (Mathf.Approximately(alpha, _obstruction)) return;
            _obstruction = alpha;
            Refresh();
        }

        void Set(float alpha)
        {
            _transition = alpha;
            Refresh();
        }

        void Refresh()
        {
            // The desktop sprite pass can leave the right slice unchanged in Single Pass Instanced.
            bool xr = ControlHints.XR;
            if (xr != _xrOverlay)
            {
                _quad.sharedMaterial = xr ? Prim.HudMaterial : _desktopOverlay;
                _xrOverlay = xr;
            }
            float alpha = Mathf.Max(_transition, _obstruction);
            _quad.gameObject.SetActive(alpha > .001f);
            if (_quad.gameObject.activeSelf)
                Prim.SetOverlayColor(_quad, new Color(0, 0, 0, alpha));
        }
    }
}
