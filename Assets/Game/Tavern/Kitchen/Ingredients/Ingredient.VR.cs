using UnityEngine;

namespace Podz
{
    public partial class Ingredient
    {
        internal static bool VrKitchen => PlayerRig.I != null && PlayerRig.I.IsXR && !Tools.InDungeon && Kitchen.I != null;
        public bool Attached { get; set; }
        public KitchenPortion Portion { get; private set; }
        public bool Fragmented => Portion != null;
        public bool Available => !_despawning && !Spoiled && Portion?.Finished != true;
        public Vector3 FoodPosition => Fragmented ? Portion.Target : transform.position;
        internal MeshFilter CutSurface { get; private set; }
        RimPass _pass;
        bool _vrShape;
        BoxCollider _foodBox;
        Vector3 _desktopModelPosition, _desktopBoxCenter, _desktopBoxSize;
        float _desktopContactOffset;

        void InstallModel()
        {
            CutSurface = TavernFoodArt.Install(Id, _model);
            _r = _model.GetComponentInChildren<Renderer>();
            _pass.Crossed(transform.position);
            if (CutSurface == null || !TryGetComponent<BoxCollider>(out _foodBox)) return;
            _desktopModelPosition = _model.localPosition;
            _desktopBoxCenter = _foodBox.center;
            _desktopBoxSize = _foodBox.size;
            _desktopContactOffset = _foodBox.contactOffset;
            SyncInputShape(false);
        }

        // Desktop cut proxies and XR cuts are mutually exclusive even if the
        // input mode changes after this ingredient was taken out of the fridge.
        void SyncInputShape(bool refresh)
        {
            bool xr = VrKitchen;
            if (xr == _vrShape || _foodBox == null) return;
            _vrShape = xr;
            _model.localPosition = _desktopModelPosition;
            var bounds = CutSurface.sharedMesh.bounds;
            if (xr) _model.localPosition -= transform.InverseTransformPoint(CutSurface.transform.TransformPoint(bounds.center));
            _foodBox.center = xr ? Vector3.zero : _desktopBoxCenter;
            _foodBox.size = xr ? bounds.size : _desktopBoxSize;
            _foodBox.contactOffset = xr ? .001f : _desktopContactOffset;
            _pass = default;
            _pass.Crossed(transform.position);
            if (refresh) Refresh();
        }

        public override bool CanGrab(HandController hand) => !Fragmented && !_despawning && base.CanGrab(hand);

        internal void BeginPortion(KitchenPortion portion)
        {
            KitchenBoard.Forget(this);
            Portion = portion;
            _slices?.Dispose(); // the independent XR portion now owns all visible pieces
            _slices = null;
            _model.gameObject.SetActive(false);
            _label.gameObject.SetActive(false);
            GetComponent<Collider>().enabled = false;
            Rb.isKinematic = true;
            Rb.detectCollisions = false;
        }

        internal void RegisterVrHit(HitInfo h)
        {
            ++_hits;
            bool hammer = h.Type == ToolType.Hammer;
            if (hammer) TavernFoodArt.UpdatePrep(_model, Id, Mathf.Clamp01((float)_hits / _info.Hits), h.Point);
            Sfx.Play(hammer ? SfxId.Strike : SfxId.Chop, h.Point);
            InteractionFeedback.Pulse(h.Point, h.Tool?.Holder);
            if (!Prepared && _hits >= _info.Hits)
            {
                Prepared = true;
                Hints.Good($"{_info.Name} — можно добавлять в котёл");
            }
            if (!Fragmented) _label.text = $"{_info.Name}\n({Status})";
        }

        void FixedUpdate()
        {
            if (Fragmented || _despawning || DTime.Paused) return;
            if (!VrKitchen) { _pass = default; return; }
            if (IsHeld || Attached) { _pass.TrackCarried(transform.TransformPoint(Rb.centerOfMass)); return; }
            if (Rb == null || Rb.IsSleeping()) return;
            var pot = _pass.Crossed(Rb.worldCenterOfMass);
            if (pot != null) pot.OnIngredient(this);
        }
    }
}
