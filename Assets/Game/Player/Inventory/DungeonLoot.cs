using System.Collections.Generic;
using UnityEngine;
namespace Podz
{
    /// <summary>Один физический объект/стек. В хранилище поступает исключительно при Collect; повторный сбор блокируется.</summary>
    public class DungeonLoot : GrabItem
    {
        public static readonly List<DungeonLoot> All = new List<DungeonLoot>();
        [field: SerializeField] public ItemId Id { get; private set; }
        [field: SerializeField] public int Amount { get; private set; }
        bool _collecting, _insideMouth;
        internal bool DeferredCapturePresentation { get; set; }
        HandController _depositHand, _bagHand;
        CharacterController _playerCapsule;
        Collider[] _solidColliders;
        readonly List<Collider> _ignoredWithPlayer = new List<Collider>();
        [SerializeField, HideInInspector] bool _savedPhysics;
#if UNITY_EDITOR
        public void PrepareSavedPhysics() { _savedPhysics=true; }
#endif
        void Awake() {
            if(!_savedPhysics)return;
            Rb=GetComponent<Rigidbody>();
            if(Rb==null)throw new System.InvalidOperationException("DungeonLoot prefab lost its saved Rigidbody.");
            if(!All.Contains(this))All.Add(this);
        }
        public static DungeonLoot Create(ItemId id, int amount, Transform parent, Vector3 pos)
        {
            if (DungeonManager.I != null && DungeonManager.I.InDungeon && DungeonManager.I.Level == 1 && parent == DungeonManager.I.WorldRoot) pos = UpperCaves.SafeDrop(pos);
            if (DungeonManager.I != null && DungeonManager.I.InDungeon && DungeonManager.I.Level == 2 && parent == DungeonManager.I.WorldRoot) pos = OvergrownRuins.SafeDrop(pos);
            var prefab = SavedDungeonAssets.Active?.FindLoot(id)?.LastPrefab;
            if (prefab != null && prefab.GetComponentInChildren<DungeonLoot>() != null)
            {
                var wrapper = Instantiate(prefab, pos, Quaternion.identity, parent);
                var saved = wrapper.GetComponentInChildren<DungeonLoot>();
                saved.transform.SetParent(parent, true);
                Destroy(wrapper);
                saved.Amount = amount;
                saved.name = "Loot_" + id;
                return saved;
            }
            var go = new GameObject("Loot_" + id); go.transform.SetParent(parent, true); go.transform.position = pos;
            var loot = go.AddComponent<DungeonLoot>(); loot.Id = id; loot.Amount = amount;
            if(id==ItemId.DragonScale)
            {
                var plate=Prim.Cube("Золотая обратная чешуя",go.transform,new Vector3(0,.085f,0),new Vector3(.26f,.065f,.26f),Items.Get(id).Color,false);
                plate.transform.localRotation=Quaternion.Euler(12,45,0);
                Prim.SetEmission(plate.GetComponent<Renderer>(),new Color(.22f,.13f,.018f));
                Prim.Cube("Скол чешуи",go.transform,new Vector3(0,.13f,.016f),new Vector3(.055f,.023f,.18f),new Color(.32f,.16f,.047f),false);
            }
            else FoodModels.Build(id,go.transform,.22f);
            var col = go.AddComponent<BoxCollider>(); col.size = new Vector3(.3f,.25f,.3f); col.center = new Vector3(0,.1f,0);
            loot.SetupPhysics(); All.Add(loot); return loot;
        }
        public override bool CanGrab(HandController h) => !DeferredCapturePresentation && !_collecting && Amount > 0 && Tools.InDungeon && base.CanGrab(h);
        // A loose drop is not a step. Only ignore its pair with the XR body; keep floor,
        // wall and interaction collisions intact. Cover newly spawned drops before the first Move.
        void Start()
        {
            if (PlayerRig.I != null && PlayerRig.I.IsXR)
                IgnorePlayerCollision(PlayerRig.I.CollisionCapsule);
        }

        public override void Grab(HandController hand)
        {
            IgnorePlayerCollision(PlayerRig.I?.CollisionCapsule);
            base.Grab(hand);
        }

        public override void Release(HandController hand, Vector3 velocity)
        {
            if (hand != null && !hand.RuinsContactAllowed(transform.position, transform) && PlayerRig.I != null)
            {
                // A released loot body must not begin outside the current room because the
                // raw controller temporarily crossed a wall. Drop at the physical player's feet.
                transform.position = PlayerRig.I.Feet + Vector3.up * .32f;
                velocity = Vector3.zero;
            }
            base.Release(hand, velocity);
        }

        void IgnorePlayerCollision(CharacterController capsule)
        {
            if (capsule != _playerCapsule) RestorePlayerCollision();
            if (capsule != null && capsule.enabled)
            {
                _playerCapsule = capsule;
                _solidColliders ??= GetComponentsInChildren<Collider>();
                foreach (var item in _solidColliders)
                {
                    if (item == null || item.isTrigger || !item.enabled || !item.gameObject.activeInHierarchy ||
                        Physics.GetIgnoreCollision(item, capsule)) continue;
                    Physics.IgnoreCollision(item, capsule);
                    if (!_ignoredWithPlayer.Contains(item)) _ignoredWithPlayer.Add(item);
                }
            }
        }

        internal void RefreshPlayerCollision()
        {
            if (_playerCapsule == null || !_playerCapsule.enabled) return;
            foreach (var item in _ignoredWithPlayer)
                if (item != null && item.enabled && item.gameObject.activeInHierarchy &&
                    !Physics.GetIgnoreCollision(item, _playerCapsule))
                    Physics.IgnoreCollision(item, _playerCapsule);
        }

        void FixedUpdate()
        {
            var rig = PlayerRig.I;
            if (rig != null && rig.IsXR)
            {
                if (_playerCapsule != rig.CollisionCapsule || _ignoredWithPlayer.Count == 0)
                    IgnorePlayerCollision(rig.CollisionCapsule);
                else RefreshPlayerCollision();
                return;
            }
            if (_ignoredWithPlayer.Count == 0) return;
            if (_playerCapsule == null) { RestorePlayerCollision(); return; }
            if (!_playerCapsule.enabled) return;
            if (!IsHeld)
            {
                // Leave a small clearance so a released item is not depenetrated into the rig.
                var clearance = _playerCapsule.bounds;
                clearance.Expand(.04f);
                bool touching = false;
                foreach (var item in _ignoredWithPlayer)
                    if (item != null && item.enabled && item.bounds.Intersects(clearance)) { touching = true; break; }
                if (!touching) { RestorePlayerCollision(); return; }
            }
            RefreshPlayerCollision();
        }

        void RestorePlayerCollision()
        {
            if (_playerCapsule != null && _playerCapsule.enabled)
                foreach (var item in _ignoredWithPlayer)
                    if (item != null && item.enabled && item.gameObject.activeInHierarchy &&
                        Physics.GetIgnoreCollision(item, _playerCapsule))
                        Physics.IgnoreCollision(item, _playerCapsule, false);
            _ignoredWithPlayer.Clear();
            _playerCapsule = null;
        }

        public bool Collect(HandController hand = null)
        {
            if (DeferredCapturePresentation || _collecting || Amount <= 0 || !Tools.InDungeon) return false;
            _collecting = true;
            int added;
            if(Id==ItemId.DragonScale)
            {
                var flow=GameFlow.I;
                if(flow==null || flow.TavernPreview || !SaveSystem.TryClaimDragonScale(flow.Save,Inventory.Fridge))
                {
                    _collecting=false;
                    return false;
                }
                added=1;
            }
            else added=Inventory.Backpack.Add(Id,Amount);
            if (added <= 0) { _collecting = false; Banner.Show(false,"Рюкзак полон",Items.Name(Id),""); return false; }
            Amount -= added; GameEvents.RaiseLoot(Id,added);
            Banner.Show(true,"Подобрано",Items.Name(Id) + " ×" + added,"");
            if (hand != null && hand == _depositHand && _insideMouth && BackpackView.I != null)
                BackpackView.I.ConfirmDeposit(hand);
            else InteractionFeedback.Emit(transform.position, hand, true);
            if (Amount == 0)
            {
                if (Holder != null) Holder.ClearIfHolding(this);
                foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                All.Remove(this); Destroy(gameObject);
            }
            else _collecting = false;
            return true;
        }
        void Update()
        {
            var bag = BackpackView.I;
            if (Holder != _depositHand || (bag != null ? bag.Holder : null) != _bagHand)
            {
                _insideMouth = false;
                _depositHand = Holder;
                _bagHand = bag != null ? bag.Holder : null;
            }

            if (_depositHand == null || _bagHand == null || _depositHand == _bagHand) return;
            float distance = Vector3.Distance(transform.position, bag.Opening);
            if (distance >= .30f) _insideMouth = false;
            if (_insideMouth || distance >= .24f) return;
            if (!_depositHand.RuinsContactAllowed(bag.Opening, bag.transform) ||
                !_bagHand.RuinsContactAllowed(transform.position, transform)) return;
            // Do not retry every frame if the bag is full, or if only part of the stack fit.
            _insideMouth = true;
            var hand = Holder;
            int before = Amount;
            bool collected = Collect(hand);
            VrMotionDiagnostics.BackpackDeposit(PlayerRig.I, hand, Id, before - Amount, Amount,
                collected ? "stored" : Id == ItemId.DragonScale ? "scale-unavailable" : "full");
        }
        void OnDestroy() { All.Remove(this); if (Holder != null) Holder.ClearIfHolding(this); }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { All.Clear(); }
    }
}
