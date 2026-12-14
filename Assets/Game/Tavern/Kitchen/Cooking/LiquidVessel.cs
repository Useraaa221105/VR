using UnityEngine;

namespace Podz
{
    /// <summary>Одна порция на сосуд. Жидкость меняется только после полного налива и сохраняется при возврате на стол.</summary>
    public abstract class LiquidVessel : MonoBehaviour, IGrabbable
    {
        protected const float ReachTime = .30f, PourTime = .65f, ReturnTime = .28f;
        protected abstract Vector3 Grip { get; }
        protected abstract float Height { get; }
        protected abstract string VesselName { get; }
        protected bool Tracked { get; private set; }
        protected Vector3 RestPosition => Holder.transform.parent.TransformPoint(_restPosition);
        protected Quaternion Upright => Quaternion.Euler(0, PlayerRig.I.Cam.transform.eulerAngles.y, 0);
        protected bool AtTap => _tap != null;
        protected virtual bool InUse => false;

        public HandController Holder { get; private set; }
        public Vector3 Home => _counter.TransformPoint(_home);
        public Vector3 Opening => transform.TransformPoint(Vector3.up * Height);
        public DrinkKind Contents { get; private set; }
        public string Description => VesselName + ": " + TavernTap.DrinkName(Contents);
        public bool IsFilling => _tap != null && _filling;

        Transform _counter;
        Renderer _surface;
        Vector3 _home, _restPosition, _surfacePosition;
        Quaternion _restRotation, _surfaceRotation;
        BoxCollider _pickup;
        TavernTap _tap, _latched;
        float _time;
        bool _filling;

        protected void Build(Transform counter, Vector3 home, string modelName, Vector3 boxCenter, Vector3 boxSize)
        {
            _counter = counter;
            _home = home;
            var prefab = Resources.Load<GameObject>("PodzKitchenArt/" + modelName);
            if (prefab != null)
            {
                var model = Instantiate(prefab, transform, false);
                KitchenArt.PrepareModel(model);
                foreach (var renderer in model.GetComponentsInChildren<MeshRenderer>(true))
                    if (renderer.name == "WaterSurface") { _surface = renderer; break; }
            }
            else BuildFallback();
            if (_surface == null)
                _surface = Prim.Cyl("WaterSurface", transform, Vector3.up * (Height * .85f),
                    new Vector3(.125f, .002f, .125f), Color.white).GetComponent<Renderer>();
            _surfacePosition = transform.InverseTransformPoint(_surface.transform.position);
            _surfaceRotation = Quaternion.Inverse(transform.rotation) * _surface.transform.rotation;

            // Только зона захвата на столе: ни пустой, ни полный сосуд не толкает игрока.
            _pickup = gameObject.AddComponent<BoxCollider>();
            _pickup.isTrigger = true;
            _pickup.center = boxCenter;
            _pickup.size = boxSize;
            ReturnHome();
        }

        protected abstract void BuildFallback();

        public bool CanGrab(HandController hand) => hand != null && Holder == null && !hand.Swinging && !DTime.Paused;

        public void Grab(HandController hand)
        {
            InteractionFeedback.Emit(Home + Vector3.up * Height * .5f, hand);
            Holder = hand;
            _pickup.enabled = false;
            Tracked = ControlHints.XR;
            _restPosition = hand.transform.localPosition;
            _restRotation = hand.transform.localRotation;
            transform.SetParent(hand.transform, false);
            transform.SetLocalPositionAndRotation(-Grip, Quaternion.identity);
            Hints.Show(Description + ". " + ControlHints.ForMode("E по крану — налить, Q — вернуть",
                "Поднеси под излив. Отпусти Grip, чтобы вернуть"), HintPri.Action);
        }

        public void Release(HandController hand, Vector3 velocity) => ReturnHome();

        public void ReturnHome()
        {
            if (Holder != null)
            {
                if (!Tracked && !ControlHints.XR) Holder.transform.SetLocalPositionAndRotation(_restPosition, _restRotation);
                Holder.ClearIfHolding(this);
                Holder = null;
            }
            CancelFill();
            StopUse();
            _latched = null;
            transform.SetParent(_counter, false);
            transform.SetLocalPositionAndRotation(_home, Quaternion.identity);
            _pickup.enabled = true;
            ShowContents(Contents, 1f);
        }

        protected virtual void OnDestroy()
        {
            if (Holder != null) Holder.ClearIfHolding(this);
            if (_tap != null) _tap.Release(this);
        }

        public virtual bool TryPour(Cauldron pot)
        {
            Hints.Show("В котёл можно налить только воду из кувшина", HintPri.Error);
            return false;
        }

        internal bool BeginFill(TavernTap tap, bool pressed)
        {
            if (Holder == null || DTime.Paused || AtTap || InUse || !Holder.TrackingAvailable ||
                tap == null || !tap.isActiveAndEnabled) return false;
            if (Tracked && !tap.Above(this))
            {
                if (pressed) Hints.Show("Поднеси горлышко под излив и держи сосуд ровно", HintPri.Action);
                return false;
            }
            if (Contents == tap.Kind)
            {
                if (!pressed) return false;
                // Явное нажатие своего крана опустошает сосуд. В VR не наполняем снова до выхода из зоны.
                _latched = tap;
                Empty();
                Hints.Show(Description + ". Выбери кран для новой порции", HintPri.Action);
                return true;
            }
            if (!tap.Claim(this)) return false;
            _tap = tap;
            _time = 0;
            _filling = true;
            return true;
        }

        protected void Empty()
        {
            Contents = DrinkKind.Empty;
            ShowContents(Contents, 1f);
        }

        protected void LateUpdate() => Step(DTime.Delta);

        internal void Step(float dt)
        {
            if (Holder == null || dt <= 0 || DTime.Paused) return;
            if (_counter == null) { Destroy(gameObject); return; }
            if (Tracked != ControlHints.XR || !_counter.gameObject.activeInHierarchy) { ReturnHome(); return; }

            if (Tracked && !AtTap && !InUse)
            {
                var above = TavernTap.Over(this);
                if (above != _latched) _latched = null;
                if (above != null && above != _latched) BeginFill(above, false);
            }
            if (AtTap) AdvanceFill(dt);
            else AdvanceUse(dt);
            if (_surface.enabled) LevelLiquid();
        }

        protected virtual void AdvanceUse(float dt)
        {
            if (!Tracked) Holder.transform.SetPositionAndRotation(RestPosition, Upright);
        }

        protected virtual void StopUse() { }

        void CancelFill()
        {
            if (_tap != null) _tap.Release(this);
            _tap = null;
            _filling = false;
            ShowContents(Contents, 1f);
        }

        void AdvanceFill(float dt)
        {
            if (!_tap.isActiveAndEnabled || !Holder.TrackingAvailable ||
                (Tracked ? !_tap.Above(this) : (_tap.Outlet - PlayerRig.I.HeadPos).sqrMagnitude > 3.2f * 3.2f))
            {
                CancelFill();
                if (!Tracked) Holder.transform.SetPositionAndRotation(RestPosition, Upright);
                return;
            }
            _time += dt;
            float t = _time - (Tracked ? 0 : ReachTime);
            if (!Tracked)
            {
                // Рука перемещает сосуд под излив, не отрываясь от ручки.
                float a = Mathf.SmoothStep(0, 1, t < 0 ? _time / ReachTime : 1f - (t - PourTime) / ReturnTime);
                var yaw = Quaternion.LookRotation(-_tap.transform.forward);
                var grip = _tap.Outlet - Vector3.up * .39f + yaw * Grip;
                Holder.transform.SetPositionAndRotation(Vector3.Lerp(RestPosition, grip, a),
                    Quaternion.Slerp(Upright, yaw, a));
            }
            if (t < 0) return;
            if (t < PourTime)
            {
                float fill = t / PourTime;
                ShowContents(_tap.Kind, fill);
                _tap.FillTo(_surface.transform.position);
                return;
            }
            if (_filling)
            {
                _filling = false;
                Contents = _tap.Kind;
                _latched = _tap;
                _tap.Release(this, completed: true);
                ShowContents(Contents, 1f);
                InteractionFeedback.Emit(Opening, Holder, true);
                Hints.Show(Description + ". " + ControlHints.ForMode("E по тому же крану — слить, по другому — заменить",
                    "Курок на том же кране — слить, другой кран — заменить"), HintPri.Action);
            }
            if (Tracked || t >= PourTime + ReturnTime) _tap = null;

        }

        void ShowContents(DrinkKind kind, float fill)
        {
            _surface.enabled = kind != DrinkKind.Empty;
            if (!_surface.enabled) return;
            var c = TavernTap.ColorOf(kind);
            Prim.SetColor(_surface, c, c * .2f);
            _level = Mathf.Lerp(.025f, _surfacePosition.y, fill);
            LevelLiquid();
        }

        float _level;
        void LevelLiquid()
        {
            // Поверхность остаётся горизонтальной даже при повороте кисти в VR.
            var local = _surfacePosition;
            local.y = _level - .14f * Height * Mathf.Clamp01(1f - transform.up.y);
            var rotation = Quaternion.FromToRotation(transform.up, Vector3.up) * transform.rotation * _surfaceRotation;
            _surface.transform.SetPositionAndRotation(transform.TransformPoint(local), rotation);
        }
    }
}
