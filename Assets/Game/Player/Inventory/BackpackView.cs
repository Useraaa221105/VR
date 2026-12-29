using UnityEngine;
using UnityEngine.InputSystem;
namespace Podz
{
    /// <summary>Поясной мешочек: одно хранилище Inventory.Backpack, без взятия сумки второй рукой.</summary>
    [DefaultExecutionOrder(100)]
    public class BackpackView : GrabItem
    {
        public static BackpackView I;
        static Transform _pcPanel;
        PlayerRig _rig;
        Transform _home, _depositGlow, _pouch, _lid, _elixirSlot, _elixirBottle;
        bool _listedTrophy;
        public static bool BeltElixirAvailable => I!=null && I._elixirBottle!=null && I._elixirBottle.gameObject.activeInHierarchy;
        public static Vector3 BeltElixirPoint => I!=null && I._elixirSlot!=null?I._elixirSlot.position:Vector3.zero;
        [SerializeField] Transform _view;
        float _depositGlowUntil;
        public const float GrabReach = .18f;
        public const float DepositReach = .24f, DepositExit = .30f;
        Transform _listedPanel;
        int _listedTotal = -1;
        readonly int[] _listedCounts = new int[Items.MonsterItems.Length];
        public static bool Open => _pcPanel != null;
        public Vector3 Opening => transform.TransformPoint(new Vector3(0,.105f,.025f));

        public static BackpackView Create(PlayerRig rig)
        {
            var bag = rig.AuthoredBackpack;
            if (bag == null)
            {
                var home = new GameObject("MagicPouchMount").transform;
                home.SetParent(rig.Body,false);
                var go = new GameObject("Магический мешочек");
                go.transform.SetParent(home,false);
                bag = go.AddComponent<BackpackView>();
            }
            I = bag; bag._home = bag.transform.parent; bag._rig = rig;
            var waist = rig.Avatar != null ? rig.Avatar.waist : null;
            bag._home.SetParent(rig.Body, false);
            bag._home.localPosition = new Vector3(.2f,1f,.22f);
            if(waist!=null) bag._home.SetPositionAndRotation(waist.TransformPoint(new Vector3((ToolRules.BeltMirrored?-1:1)*(ToolRules.BeltWidth-.13f),ToolRules.BeltHeight-.115f,ToolRules.BeltForward+.12f)),waist.rotation);
            bag._home.localRotation = Quaternion.identity;
            bag.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            if (rig.Avatar != null && rig.Avatar.packVisual != null) rig.Avatar.packVisual.gameObject.SetActive(false);
            if (bag._view != null) bag._view.gameObject.SetActive(false);
            foreach (var renderer in bag.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            foreach (var col in bag.GetComponentsInChildren<Collider>(true)) col.enabled = false;
            if (bag.TryGetComponent<Rigidbody>(out bag.Rb))
            {
                bag.Rb.isKinematic=true; bag.Rb.detectCollisions=false;
                bag.Rb.interpolation=RigidbodyInterpolation.None;
                bag.Rb.position=bag._home.position; bag.Rb.rotation=bag._home.rotation;
                // The new pouch is permanently mounted, not a held physics body.
                Destroy(bag.Rb); bag.Rb=null;
            }
            bag.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
            var prefab = Resources.Load<GameObject>("Hunter/MagicPouch");
            if (prefab != null)
            {
                bag._pouch = Instantiate(prefab, bag.transform, false).transform;
                bag._lid = bag._pouch.Find("Lid");
            }
            else Debug.LogError("[MagicPouch] Missing authored Hunter/MagicPouch prefab.");
            bag._elixirSlot=new GameObject("Крепление лечебного зелья").transform;
            bag._elixirSlot.SetParent(rig.Body,false);
            var holder=Resources.Load<GameObject>("Hunter/ElixirHolster");
            if(holder!=null)Instantiate(holder,bag._elixirSlot,false);
            bag._elixirBottle=new GameObject("Флакон").transform;
            bag._elixirBottle.SetParent(bag._elixirSlot,false);
            ElixirPickup.BuildCarriedBottle(bag._elixirBottle,.70f);
            bag._elixirSlot.gameObject.SetActive(false);
            return bag;
        }

        public override bool CanGrab(HandController hand) => false;
        public Vector3 NearestGrabPoint(Vector3 handPosition) => Opening;
        public static void ClosePanel()
        {
            if (_pcPanel != null) { _pcPanel.gameObject.SetActive(false); Object.Destroy(_pcPanel.gameObject); }
            _pcPanel = null;
        }
        public static void TogglePanel()
        {
            if (Open) { ClosePanel(); return; }
            var p = PlayerRig.I;
            if (p == null || !Tools.InDungeon || HudPanel.ModalOpen || DTime.Paused || p.Health.IsDead || Fader.I?.Busy == true) return;
            _pcPanel = new GameObject("Мешочек · содержимое").transform;
            _pcPanel.SetParent(p.Cam.transform, false);
            _pcPanel.localPosition = new Vector3(0,0,HudPanel.Z);
            MenuStyle.Frame(_pcPanel,1.20f,.97f,.04f);
            Prim.OnTop(_pcPanel);
        }
        public void ConfirmDeposit(HandController hand)
        {
            if (_depositGlow == null)
            {
                var color = new Color(.8f, .66f, .25f);
                _depositGlow = FX.Disc(transform, new Vector3(0,.11f,.025f), .095f, color).transform;
                _depositGlow.name = "Магическое подтверждение";
                Prim.SetEmission(_depositGlow.GetComponent<Renderer>(), color * 1.4f);
            }
            Prim.SetColor(_depositGlow.GetComponent<Renderer>(),new Color(.8f,.66f,.25f),new Color(.8f,.66f,.25f)*1.4f);
            _depositGlowUntil = Time.unscaledTime + .42f;
            _depositGlow.gameObject.SetActive(true);
            if(hand!=null)InteractionFeedback.Emit(Opening, hand, true);
        }
        public void RejectDeposit(HandController hand)
        {
            if(hand==null)return;
            ConfirmDeposit(null);
            var col=new Color(.9f,.16f,.12f);
            Prim.SetColor(_depositGlow.GetComponent<Renderer>(),col,col*1.1f);
            _depositGlowUntil=Time.unscaledTime+.28f;
            Sfx.Play(SfxId.Warn,Opening,.4f);
        }
        void LateUpdate()
        {
            // Keep the controller active independently of avatar render visibility in Desktop.
            var waist=_rig?.Avatar?.waist;
            if(waist!=null && _rig.IsXR)
            {
                _home.SetPositionAndRotation(waist.TransformPoint(new Vector3((ToolRules.BeltMirrored?-1:1)*(ToolRules.BeltWidth-.13f),ToolRules.BeltHeight-.115f,ToolRules.BeltForward+.12f)),waist.rotation);
                if(_elixirSlot!=null)_elixirSlot.SetPositionAndRotation(waist.position-waist.right*((ToolRules.BeltMirrored?-1:1)*.13f)+waist.up*ToolRules.BeltHeight+waist.forward*(ToolRules.BeltForward+.17f),waist.rotation);
            }
            else if(_elixirSlot!=null)_elixirSlot.localPosition=new Vector3(-.13f,1f,.27f);
        }
        void Update()
        {
            var p = PlayerRig.I; if (p == null) return;
            bool inDungeon = Tools.InDungeon;
            bool bagVisible = p.IsXR && inDungeon;
            bool bottleVisible=bagVisible&&Elixirs.Count>0&&!p.Left.ElixirOut&&!p.Right.ElixirOut;
            if(_elixirSlot!=null&&_elixirSlot.gameObject.activeSelf!=bagVisible)_elixirSlot.gameObject.SetActive(bagVisible);
            if(_elixirBottle!=null&&_elixirBottle.gameObject.activeSelf!=bottleVisible)_elixirBottle.gameObject.SetActive(bottleVisible);
            if (_pouch != null && _pouch.gameObject.activeSelf != bagVisible) _pouch.gameObject.SetActive(bagVisible);
            if (!inDungeon && Open) ClosePanel();
            if (!p.IsXR && inDungeon && DIn.Down(Key.I)) TogglePanel();
            bool opening = bagVisible && Time.unscaledTime < _depositGlowUntil;
            if (_depositGlow != null && _depositGlow.gameObject.activeSelf != opening) _depositGlow.gameObject.SetActive(opening);
            if (_lid != null)
                _lid.localRotation = Quaternion.RotateTowards(_lid.localRotation, Quaternion.Euler(opening ? -65f : 0f,0,0), 420f * Time.unscaledDeltaTime);
            var panel = _pcPanel;
            if (panel == null) { _listedPanel = null; return; }
            var ext = HudBottom.Extent;
            panel.localScale = Vector3.one * Mathf.Min(.99f, Mathf.Min((ext.x * 2 - .08f)/1.20f,(ext.y * 2 - .08f)/.97f));
            var store = Inventory.Backpack;
            int total = store.Total;
            bool trophy=GameFlow.I?.Save.dragonScaleCollected==true;
            bool changed = _listedPanel != panel || _listedTotal != total || _listedTrophy!=trophy;
            _listedTrophy=trophy;
            _listedPanel = panel; _listedTotal = total;
            for (int i = 0; i < _listedCounts.Length; ++i)
            {
                int count = store.Count(Items.MonsterItems[i]);
                if (_listedCounts[i] != count) changed = true;
                _listedCounts[i] = count;
            }
            if (changed) Rebuild(panel);
        }
        void Rebuild(Transform panel)
        {
            var old = panel.Find("Rows"); if (old != null) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
            var rows = new GameObject("Rows").transform; rows.SetParent(panel,false);
            if(!MenuStyle.Title(rows,"Pouch",.385f,1.07f,.10f))
            {
                var title=Prim.Text(rows,new Vector3(0,.39f,0),"МЕШОЧЕК СТРАННИКА",.056f,new Color(1f,.83f,.44f));title.fontStyle=FontStyle.Bold;
            }
            Prim.Text(rows,new Vector3(0,.315f,0),$"Добыча: {Inventory.Backpack.Total}/{Inventory.Backpack.Capacity}",.041f,Color.white);
            int i=0;
            foreach(var id in Items.MonsterItems)
            {
                int n=Inventory.Backpack.Count(id); if(n<=0)continue;
                float y=.235f-i*.082f;
                var icon=FoodModels.Build(id,rows,.058f); icon.localPosition=new Vector3(-.47f,y-.015f,-.015f);
                Prim.Text(rows,new Vector3(-.36f,y,0),Items.Name(id)+": "+n+" шт.",.043f,Color.white,TextAnchor.MiddleLeft); i++;
            }
            if(i==0)Prim.Text(rows,Vector3.zero,"Пока пусто",.05f,Color.white);
            if(_listedTrophy)
            {
                var text=Prim.Text(rows,new Vector3(0,-.315f,0),"Трофей: обратная чешуя (не занимает место)",.035f,new Color(1f,.83f,.44f));
                Prim.FitWidth(text,1.10f);
            }
            Prim.Text(rows,new Vector3(0,-.405f,0),PlayerRig.I.IsXR ? "A: закрыть  ·  Добычу поднеси к поясу" : "I: закрыть",.039f,Color.white);
            Prim.OnTop(rows);
        }
        void OnDestroy() { if (I==this) { I=null; ClosePanel(); } }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics() { I=null; _pcPanel=null; }
    }
}