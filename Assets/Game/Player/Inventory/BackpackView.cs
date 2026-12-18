using UnityEngine;
using UnityEngine.InputSystem;
namespace Podz
{
    /// <summary>Представление существующего Inventory.Backpack, не второе хранилище.</summary>
    public class BackpackView : GrabItem
    {
        public static BackpackView I;
        static Transform _pcPanel;
        PlayerRig _rig;
        Transform _home, _depositGlow;
        [SerializeField] Transform _view;
        float _depositGlowUntil;
        public const float GrabReach = .18f;
        const float SideReach = .29f, ReachHeight = .14f, ReachForward = .10f;
        BoxCollider _grabCollider;
        int _bodyVisibility = -1;
        Transform _listedPanel;
        int _listedTotal = -1;
        readonly int[] _listedCounts = new int[Items.MonsterItems.Length];
        public static bool Open => _pcPanel != null;
        public Vector3 Opening => transform.TransformPoint(new Vector3(0,.13f,0));
        public static BackpackView Create(PlayerRig rig)
        {
            var bag = rig.AuthoredBackpack;
            if (bag == null)
            {
                var home = new GameObject("BackpackShoulder").transform;
                home.SetParent(rig.Body,false); home.localPosition = new Vector3(.3f,1.4f,-.28f);
                var go = new GameObject("Рюкзак"); go.transform.SetParent(home,false);
                bag = go.AddComponent<BackpackView>();
            }
            I = bag; bag._home = bag.transform.parent; bag._rig = rig;
            if(rig.Avatar==null || !rig.Avatar.AttachBackpack(bag._home,bag.transform))
            {
                Prim.Cube("BagBody",bag.transform,Vector3.zero,new Vector3(.28f,.3f,.18f),new Color(.38f,.25f,.12f),false);
                Prim.Cube("BagOpening",bag.transform,new Vector3(0,.15f,0),new Vector3(.25f,.03f,.15f),new Color(.08f,.06f,.03f),false);
            }
            if (!bag.TryGetComponent<BoxCollider>(out var c))
            {
                c=bag.gameObject.AddComponent<BoxCollider>();
                c.size=new Vector3(.3f,.33f,.2f);
                c.isTrigger=true;
            }
            bag._grabCollider = c;
            if (!bag.TryGetComponent<Rigidbody>(out bag.Rb)) bag.SetupPhysics();
            bag.Rb.isKinematic=true;
            if (bag._view == null)
            {
                bag._view=new GameObject("BagContents").transform;
                bag._view.SetParent(bag.transform,false);
                bag._view.localPosition=new Vector3(0,.35f,-.12f);
            }
            return bag;
        }
        public static void ClosePanel() { if (_pcPanel != null) Object.Destroy(_pcPanel.gameObject); _pcPanel=null; }
        public override bool CanGrab(HandController h) => Tools.InDungeon && PlayerRig.I != null && PlayerRig.I.IsXR && !IsHeld;

        public Vector3 NearestGrabPoint(Vector3 handPosition)
        {
            Vector3 left = SideGrabPoint(-1);
            Vector3 right = SideGrabPoint(1);
            return (left - handPosition).sqrMagnitude <= (right - handPosition).sqrMagnitude ? left : right;
        }

        Vector3 SideGrabPoint(int side)
        {
            var local = new Vector3(side * SideReach, ReachHeight, ReachForward);
            if (_rig.Avatar != null) return _rig.Avatar.chest.TransformPoint(local);

            float height = Mathf.Max(.65f, _rig.HeadPos.y - _rig.Feet.y - .36f);
            return _rig.Feet + Vector3.up * height + _rig.transform.TransformVector(local);
        }

        public override void Grab(HandController hand)
        {
            base.Grab(hand);
            AlignHeldBag();
        }

        void LateUpdate()
        {
            if (!IsHeld) return;
            AlignHeldBag();
            if (!_rig.IsXR || !_view.gameObject.activeSelf) return;
            // Keep only the list in the binocular HUD gap. The bag and opening still follow the hand.
            var head = _rig.Cam.transform;
            float left = HudPanel.I != null ? HudPanel.I.Area.xMax + .07f : -.22f;
            float right = Mathf.Min(.86f, HudPanel.HalfW) - .14f;
            float top = Mathf.Min(.65f, HudPanel.HalfH) - HudPanel.TopStrip - .09f;
            float bottom = -Mathf.Min(.42f, HudPanel.HalfH * .6f) + .16f;
            float fit = Mathf.Min((right - left) / 1.1f, (top - bottom) / .91f);
            var center = new Vector3((left + right) * .5f, (top + bottom) * .5f, HudPanel.Z);
            _view.SetPositionAndRotation(head.TransformPoint(center), head.rotation);
            _view.localScale = Vector3.one * Mathf.Clamp(fit, .1f, .72f);
        }

        void AlignHeldBag()
        {
            // Keep the mouth up and the near rim under the holding hand.
            var forward = _rig.Avatar != null ? _rig.Avatar.transform.forward : _rig.transform.forward;
            var center = Holder.transform.position + forward * .10f - Vector3.up * .14f;
            transform.SetPositionAndRotation(center, Quaternion.LookRotation(forward, Vector3.up));
        }

        public void ConfirmDeposit(HandController hand)
        {
            if (_depositGlow == null)
            {
                var color = new Color(.38f, 1f, .55f);
                _depositGlow = FX.Disc(transform, Vector3.up * .131f, .12f, color).transform;
                _depositGlow.name = "Подтверждение сбора в рюкзак";
                var renderer = _depositGlow.GetComponent<Renderer>();
                Prim.SetEmission(renderer, color * 1.4f);
                renderer.enabled = _rig.IsXR && Tools.InDungeon;
            }
            _depositGlowUntil = Time.unscaledTime + .32f;
            _depositGlow.gameObject.SetActive(true);
            InteractionFeedback.Emit(Opening, hand, true);
        }
        public override void Release(HandController h, Vector3 v)
        {
            // Не бросаем постоянный рюкзак в мир, возвращаем в крепление.
            base.Release(h,Vector3.zero); Rb.isKinematic=true;
            transform.SetParent(_home,false); transform.localPosition=Vector3.zero; transform.localRotation=Quaternion.identity;
            Rb.interpolation = RigidbodyInterpolation.None;
            Rb.position = transform.position;
            Rb.rotation = transform.rotation;
            _view.gameObject.SetActive(false);
            if (_depositGlow != null) _depositGlow.gameObject.SetActive(false);
        }
        void Update()
        {
            var p=PlayerRig.I; if (p == null) return;
            bool inDungeon = Tools.InDungeon;
            bool xr = p.IsXR;
            bool bagVisible = xr && inDungeon;
            if (_bodyVisibility != (bagVisible ? 1 : 0))
            {
                _bodyVisibility = bagVisible ? 1 : 0;
                _grabCollider.enabled = bagVisible;
                // Body/strap geometry is attached in Create. Row renderers belong to the separate list.
                foreach (var r in GetComponentsInChildren<Renderer>(true))
                    if (!r.transform.IsChildOf(_view)) r.enabled = bagVisible;
            }
            if (!inDungeon && Open) ClosePanel();
            if (!xr && inDungeon && !BestiaryCard.Open && !DungeonSettings.Open && !HuntIntro.Open && DIn.Down(Key.I))
            {
                if (Open) ClosePanel();
                else
                {
                    _pcPanel=new GameObject("InventoryPanel").transform; _pcPanel.SetParent(p.Cam.transform,false);
                    _pcPanel.localPosition=new Vector3(0,0,1.2f); BuildPanel(_pcPanel);
                }
            }
            bool showContents = bagVisible && IsHeld && !HudPanel.ModalOpen;
            if (_view.gameObject.activeSelf != showContents) _view.gameObject.SetActive(showContents);
            if (_depositGlow != null && _depositGlow.gameObject.activeSelf && Time.unscaledTime >= _depositGlowUntil)
                _depositGlow.gameObject.SetActive(false);

            Transform panel = Open ? _pcPanel : showContents ? _view : null;
            if (panel == null) { _listedPanel = null; return; }
            var store = Inventory.Backpack;
            int total = store.Total;
            bool changed = _listedPanel != panel || _listedTotal != total;
            _listedPanel = panel;
            _listedTotal = total;
            for (int i = 0; i < _listedCounts.Length; ++i)
            {
                int count = store.Count(Items.MonsterItems[i]);
                if (_listedCounts[i] != count) changed = true;
                _listedCounts[i] = count;
            }
            if (changed) Rebuild(panel);
        }
        void BuildPanel(Transform panel)
        {
            Prim.Cube("InventoryBg",panel,new Vector3(0,0,.03f),new Vector3(1.18f,.95f,.02f),new Color(.1f,.08f,.06f),false);
        }
        void Rebuild(Transform panel)
        {
            var old=panel.Find("Rows"); if(old != null) Destroy(old.gameObject);
            var rows=new GameObject("Rows").transform; rows.SetParent(panel,false);
            Prim.Text(rows,new Vector3(0,.4f,0),"РЮКЗАК  " + Inventory.Backpack.Total + "/100",.055f,Color.white);
            int i=0;
            foreach(var id in Items.MonsterItems)
            {
                int n=Inventory.Backpack.Count(id); if(n<=0)continue;
                float y=.28f-i*.09f;
                var icon=FoodModels.Build(id,rows,.065f); icon.localPosition=new Vector3(-.47f,y-.02f,-.015f);
                Prim.Text(rows,new Vector3(-.36f,y,0),Items.Name(id)+" ×"+n,.04f,Color.white,TextAnchor.MiddleLeft); i++;
            }
            if(i==0)Prim.Text(rows,Vector3.zero,"Пусто",.05f,Color.white);
            Prim.Text(rows,new Vector3(0,-.4f,0),PlayerRig.I.IsXR ? "Положи добычу в горловину рюкзака" : "I — закрыть",.032f,Color.white);
            if (panel == _view && IsHeld && _rig.IsXR)
            {
                Prim.Quad("BagContentsBg", rows, new Vector3(0,0,.048f), new Vector2(1.1f,.91f), new Color(.03f,.025f,.02f,.72f));
                Prim.OnTop(rows);
            }
        }
        void OnDestroy() { if(I==this) { I=null; ClosePanel(); } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { I=null; _pcPanel=null; }
    }
}
