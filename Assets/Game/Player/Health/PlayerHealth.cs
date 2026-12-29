using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    public enum Status { Slowed, SlimeFace, Spores, Petrified, Stunned }

    /// <summary>HP 100, статусы, эффекты экрана без тряски камеры.</summary>
    public class PlayerHealth : MonoBehaviour
    {
        public float HP { get; private set; } = 100;
        public const float Max = 100;
        public float TotalDamage { get; private set; }
        public string LastSource { get; private set; }
        readonly Dictionary<Status, float> _until = new Dictionary<Status, float>();
        Renderer _overlay;
        Material _desktopOverlay;
        bool _xrOverlay;
        static readonly int Tint = Shader.PropertyToID("_Tint");
        const float FlashDuration = .20f, FlashInterval = .48f;
        Renderer _damageEdge;
        Material _damageMaterial;
        MaterialPropertyBlock _damageProps;
        float _flash, _nextFlash;
        public bool IsDead => HP <= 0;
        float _lastDamageHint;

        public void Init(PlayerRig rig)
        {
            var holder = new GameObject("StatusOverlay").transform;
            holder.SetParent(rig.Cam.transform, false);
            holder.localPosition = new Vector3(0, 0, 0.1f);
            _overlay = Prim.Quad("Overlay", holder, Vector3.zero, new Vector2(1f, 1f), Color.clear);
            _desktopOverlay = _overlay.sharedMaterial;
            var shader = Resources.Load<Shader>("DamageEdges");
            if (shader == null || !shader.isSupported) return;
            _damageEdge = Prim.Quad("DamageEdges", holder, Vector3.zero, Vector2.one, Color.clear);
            _damageMaterial = new Material(shader);
            _damageProps = new MaterialPropertyBlock();
            _damageEdge.sharedMaterial = _damageMaterial;
            _damageEdge.enabled = false;
        }

        public bool Has(Status s) => _until.TryGetValue(s, out var t) && DTime.Now < t;
        public const float PetrifyProtection = 6f, StunProtection = 4f;
        float _stunProtectedUntil;
        public bool CanStun => !Has(Status.Stunned) && DTime.Now >= _stunProtectedUntil;
        float _petrifyProtectedUntil;
        public float PetrifyProtectedUntil => _petrifyProtectedUntil;
        public bool CanPetrify => !Has(Status.Petrified) && DTime.Now >= _petrifyProtectedUntil;
        public void Apply(Status s, float seconds)
        {
            if(s == Status.Stunned) {
                if(!CanStun) return;
                _until[s] = DTime.Now + Mathf.Min(2f, seconds);
                _stunProtectedUntil = _until[s] + StunProtection;
                return;
            }
            if (s == Status.Petrified)
            {
                if (!CanPetrify) return;
                _until[s] = DTime.Now + seconds;
                _petrifyProtectedUntil = _until[s] + PetrifyProtection;
                return;
            }
            _until[s] = Mathf.Max(Has(s) ? _until[s] : 0, DTime.Now + seconds);
        }
        public void Clear(Status s) { if (s == Status.Petrified && Has(s)) _petrifyProtectedUntil = DTime.Now + PetrifyProtection; _until.Remove(s); }

        public float MoveMultiplier
        {
            get
            {
                if (IsDead || Has(Status.Petrified) || Has(Status.Stunned)) return 0f;
                if (Has(Status.Slowed) || Has(Status.Spores)) return 0.5f;
                return 1f;
            }
        }

        float _entryUntil;
        public bool EntryProtected => DTime.Now < _entryUntil;
        internal void PrepareTrainingHeal()
        {if(GameMenu.TrainingMode)HP=80f;}
        public void ProtectEntry(float seconds) { _entryUntil = DTime.Now + seconds; AttackGate.Clear(); }
        float _pendingDamage;

        public void Damage(float amount, string source) => Damage(amount, source, false);
        // The Slime's continuous choke still applies real damage on every eligible frame;
        // only the audible cue is rate-limited, using its wet dedicated voice.
        internal void Damage(float amount, string source, bool slimeContactSound)
        {
            if (amount <= 0 || HP <= 0 || GameMenu.TrainingMode || EntryProtected || GameMenu.AllToolsImmortality || (DebugOverlay.TestMode && Guide.God)) return;
            HP -= amount;
            if (slimeContactSound)
            {
                var rig = PlayerRig.I;
                if (rig != null) SlimeAudio.Play(SlimeAudio.Cue.Attack, rig.HeadPos - .2f * Vector3.up);
            }
            else Sfx.Play(SfxId.Hurt);
            TotalDamage += amount; LastSource = source;
            if (Time.unscaledTime >= _nextFlash)
            {
                _flash = FlashDuration;
                _nextFlash = Time.unscaledTime + FlashInterval;
            }
            _pendingDamage += amount; // непрерывный урон (дыхание, яд) копится, чтобы не писать «−0 HP»
            if (Time.time - _lastDamageHint > 0.8f)
            {
                _lastDamageHint = Time.time;
                string tip = HP > 0 && HP < 50 && Elixirs.Count > 0 ? $". Выпей эликсир: {(PlayerRig.I != null && PlayerRig.I.IsXR ? "B" : "6 и ЛКМ")} (осталось {Elixirs.Count})" : "";
                Hints.Show($"Урон: {Mathf.CeilToInt(_pendingDamage)}. {source}{tip}", HintPri.Danger, tip.Length > 0 ? 2.5f : 1.5f);
                _pendingDamage = 0;
            }
            if (HP <= 0)
            {
                HP = 0;
                ClearVisuals();
                _until.Clear();
                var player = GetComponent<PlayerRig>();
                if (player != null)
                {
                    player.Left.ClearForDeath();
                    player.Right.ClearForDeath();
                }
                Debug.Log("[Player] смерть");
                GameEvents.RaisePlayerDied();
            }
        }

        /// <summary>Пункт 11: откуда может прийти лечение — только колодец и эликсир.</summary>
        public enum HealSource { Well, Elixir }
        public static int HealsWell, HealsElixir;
        public static float HealedTotal;
        public void Heal(float amount, HealSource src)
        {
            float before = HP;
            HP = Mathf.Min(Max, HP + amount);
            HealedTotal += HP - before;
            if (src == HealSource.Well) HealsWell++; else HealsElixir++;
        }
        /// <summary>Обморок: Тоби вытащил в таверну — снова полные HP (новая попытка, не лечение).</summary>
        public static int Revives;
        public void Revive()
        {
            Revives++;
            ResetAll();
            _petrifyProtectedUntil = DTime.Now + PetrifyProtection;
        }

        public void ClearVisuals()
        {
            _flash = _heal = _nextFlash = _pendingDamage = 0;
            if (_overlay != null) _overlay.enabled = false;
            if (_damageEdge != null) _damageEdge.enabled = false;
        }

        void OnDestroy()
        {
            if (_damageMaterial != null) Destroy(_damageMaterial);
        }

        float _heal;
        /// <summary>Пункт 5: зелёная вспышка экрана, когда выпит эликсир.</summary>
        public void HealFlash() { _heal = 0.6f; }
        public bool HealFlashing => _heal > 0;

        public void ResetAll()
        {
            ClearVisuals();
            _petrifyProtectedUntil = 0; _stunProtectedUntil = 0; _entryUntil = 0;
            HP = Max;
            _until.Clear();
        }

        void Update()
        {
            if (IsDead || _overlay == null) return;
            _flash = Mathf.Max(0, _flash - Time.unscaledDeltaTime);
            if (_damageEdge != null)
            {
                float low = HP < 30 ? .13f * Mathf.InverseLerp(30, 0, HP) : 0f;
                float alpha = Mathf.Max(low, .24f * _flash / FlashDuration);
                _damageEdge.enabled = alpha > .001f;
                if (_damageEdge.enabled)
                {
                    _damageProps.SetColor(Tint, new Color(.83f, .07f, .04f, alpha));
                    _damageEdge.SetPropertyBlock(_damageProps);
                }
            }
            Color c = new Color(0, 0, 0, 0);
            if (Has(Status.Slowed)) c = new Color(0.2f, 0.4f, 0.9f, 0.18f);
            if (Has(Status.Spores)) c = new Color(0.9f, 0.85f, 0.2f, 0.3f);
            if (Has(Status.Petrified)) c = new Color(0.5f, 0.5f, 0.5f, 0.55f);
            if (Has(Status.Stunned)) c = new Color(1f, 1f, 1f, 0.3f);
            _heal = Mathf.Max(0, _heal - Time.deltaTime);
            if (_heal > 0) c = Color.Lerp(c, new Color(0.2f, 1f, 0.35f, 0.4f), _heal / 0.6f);
            // In XR keep the centre of both eyes clear, even under prolonged spores or stun.
            // Reuse the stereo-aware damage-edge shader; property blocks are copied per renderer.
            bool xr = ControlHints.XR;
            if (xr != _xrOverlay)
            {
                _overlay.sharedMaterial = xr ? (_damageMaterial != null ? _damageMaterial : Prim.HudMaterial) : _desktopOverlay;
                _xrOverlay = xr;
            }
            if (xr && _damageMaterial != null)
            {
                c.a = Mathf.Min(c.a, .18f);
                _damageProps.Clear();
                _damageProps.SetColor(Tint, c);
                _overlay.SetPropertyBlock(_damageProps);
            }
            else
            {
                // Preserve the Desktop effect; cap the full-screen fallback only in XR.
                if (xr) c.a = Mathf.Min(c.a, .10f);
                Prim.SetOverlayColor(_overlay, c);
            }
            _overlay.enabled = c.a > 0.01f;
        }
    }
}
