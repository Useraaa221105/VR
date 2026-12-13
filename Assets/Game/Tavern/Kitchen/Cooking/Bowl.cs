using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Миска супа. Ставится на окно раздачи.</summary>
    public class Bowl : KitchenGrabItem
    {
        // Только наполненные миски: сохраняем контракт заказов, Тоби и очистки в конце дня.
        public static readonly List<Bowl> All = new List<Bowl>();
        public Recipe Recipe { get; private set; }
        public int Stars { get; private set; }
        public bool HalfPrice { get; private set; }
        public float OnWindowSince = -1;
        [SerializeField] TextMesh _label;
        public Toby Courier { get; private set; }
        public Guest ServedTo { get; private set; }
        public bool Returned { get; private set; }
        readonly HashSet<int> _wrongFor = new HashSet<int>();
        const int Limit = 12;
        const float DipTime = .35f, LiftTime = .31f;
        static readonly Vector3 Top = new Vector3(0, .114f, 0);
        static readonly Vector3 HandOffset = new Vector3(0, 0, .06f);
        public static Bowl Clean { get; private set; }
        public static Vector3 CleanPosition => Clean != null ? Clean._shelf.TransformPoint(Top + Vector3.up * .036f) : Vector3.zero;
        public bool IsEmpty => Recipe == null;
        public bool IsScooping => _target != null;
        Transform _shelf;
        Cauldron _target, _near;
        float _time, _contact;

        // Только верхняя миска интерактивна. Пустая посуда не попадает в All,
        // очереди Тоби и проверку незаконченных заказов при смене этапа.
        internal static void InstallCleanStack(Transform table)
        {
            var shelf = new GameObject("CleanBowlShelf").transform;
            shelf.SetParent(table, false);
            shelf.localPosition = new Vector3(-.29f, .986f, -.075f);
            var oak = new Color32(112, 65, 37, 255);
            var brass = new Color32(205, 147, 75, 255);
            Prim.Cube("Tray", shelf, Vector3.down * .018f, new Vector3(.36f, .036f, .36f), oak, false);
            foreach (float side in new[] { -.109f, .109f })
            {
                Prim.Cube("Bracket", shelf, new Vector3(.085f, -.111f, side), new Vector3(.07f, .15f, .042f), oak, false);
                Prim.Cube("Band", shelf, new Vector3(.085f, -.168f, side), new Vector3(.075f, .016f, .046f), brass, false);
            }
            Prim.Cube("Plaque", shelf, new Vector3(.153f, -.052f, 0), new Vector3(.022f, .076f, .25f), new Color32(67, 40, 26, 255), false);
            var sign = Prim.Text(shelf, new Vector3(.166f, -.052f, 0), "МИСКИ", .048f, new Color32(255, 222, 159, 255));
            sign.transform.localRotation = Quaternion.Euler(0, -90f, 0);
            for (int i = 0; i < 2; i++)
            {
                var spare = new GameObject("StackedBowl").transform;
                spare.SetParent(shelf, false);
                spare.localPosition = Vector3.up * (.018f + .048f * i);
                SoupVisual.StarterBowl(spare);
            }
            Refill(shelf);
        }

        static void Refill(Transform shelf)
        {
            var go = new GameObject("CleanBowl");
            go.transform.SetParent(shelf, false);
            go.transform.localPosition = Top;
            SoupVisual.StarterBowl(go.transform);
            var hit = go.AddComponent<BoxCollider>();
            hit.size = new Vector3(.29f, .095f, .29f);
            hit.center = Vector3.up * .0295f;
            hit.isTrigger = true;
            var bowl = go.AddComponent<Bowl>();
            bowl._shelf = shelf;
            bowl.SetupPhysics(.4f);
            bowl.Rb.isKinematic = true;
            bowl.Rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            Clean = bowl;
        }

        public override bool CanGrab(HandController hand) =>
            Courier == null && ServedTo == null && base.CanGrab(hand) &&
            (!IsEmpty || (this == Clean && hand != null && !hand.Swinging && !DTime.Paused));

        public override void Grab(HandController hand)
        {
            Returned = false;
            base.Grab(hand);
            if (IsEmpty) Hints.Show(ControlHints.ForMode("E по готовому супу — зачерпнуть · Q вернуть миску",
                "Опусти миску в готовый суп, удерживая Grip"), HintPri.Action);
        }

        public override void Release(HandController hand, Vector3 v)
        {
            if (IsScooping) EndScoop();
            _near = null;
            _contact = 0;
            base.Release(hand, IsEmpty ? Vector3.zero : v);
            if (IsEmpty)
            {
                Rb.isKinematic = true;
                transform.SetParent(_shelf, false);
                transform.SetLocalPositionAndRotation(Top, Quaternion.identity);
                Rb.position = transform.position;
                Rb.rotation = transform.rotation;
                return;
            }
            // После первого наполнения это та же миска, но больше не часть полки.
            if (_shelf != null) transform.SetParent(null, true);
            var upright = Quaternion.Euler(0, transform.eulerAngles.y, 0);
            Rb.rotation = upright; transform.rotation = upright; Rb.angularVelocity = Vector3.zero;
        }

        internal bool Fill(Recipe recipe, int stars, bool halfPrice)
        {
            if (recipe == null || this != Clean || !IsEmpty || !IsHeld || !ReferenceEquals(Holder.Held, this) ||
                !Holder.TrackingAvailable || DTime.Paused) return false;
            if (All.Count >= Limit) { Hints.Show("Слишком много мисок — отнеси на окно", HintPri.Error); return false; }
            SoupVisual.Disc(transform, Vector3.up * .064f, .115f, recipe.SoupColor);
            SoupVisual.Chunks(transform, recipe.Items, Vector3.up * .067f, .09f);
            _label = Prim.Text(transform, Vector3.up * .2f, $"{recipe.Name} {new string('★', stars)}", .035f, Color.white);
            Recipe = recipe;
            Stars = stars;
            HalfPrice = halfPrice;
            name = "Bowl_" + recipe.Name;
            GetComponent<BoxCollider>().isTrigger = false;
            All.Add(this);
            Refill(_shelf);
            return true;
        }

        // ПК: миска идёт по дуге над ободом. Списываем порцию только в нижней точке,
        // после повторной проверки готовности, а не при первом нажатии E.
        internal void BeginScoop(Cauldron pot)
        {
            if (IsScooping || DTime.Paused || !IsHeld || !IsEmpty || pot == null || !pot.CanScoop()) return;
            if (ControlHints.XR) { if (NearSoup() == pot) pot.TryScoop(this); return; }
            _target = pot;
            _time = 0;
        }

        void EndScoop()
        {
            _target = null;
            _time = 0;
            if (IsHeld) transform.SetLocalPositionAndRotation(HandOffset, Quaternion.identity);
        }

        // В VR учитываем и размер настоящей миски, и разный масштаб котлов.
        // Проход над ободом, перевёрнутая посуда и потеря трекинга не считаются.
        Cauldron NearSoup()
        {
            if (!IsEmpty || !IsHeld || !Holder.TrackingAvailable || DTime.Paused || IsScooping ||
                Vector3.Dot(transform.up, Vector3.up) < .45f) return null;
            foreach (var pot in Cauldron.All)
            {
                if (pot == null || !pot.isActiveAndEnabled) continue;
                var p = pot.transform.InverseTransformPoint(transform.position);
                if (p.y < .96f || p.y > 1.10f) continue;
                p.z -= .05f;
                float radius = .305f - .11f / pot.transform.lossyScale.x;
                if (p.x * p.x + p.z * p.z <= radius * radius) return pot;
            }
            return null;
        }

        internal bool TryScoopNearby()
        {
            var pot = NearSoup();
            if (pot == null) return false;
            pot.TryScoop(this);
            return true;
        }

        internal void Step(float dt)
        {
            if (!IsHeld || dt <= 0 || DTime.Paused) return;
            if (ControlHints.XR)
            {
                var near = NearSoup();
                if (_near != near) { _near = near; _contact = 0; }
                if (near == null || !near.ReadyToScoop) { _contact = 0; return; }
                if (_contact < .12f && (_contact += dt) >= .12f) near.TryScoop(this);
                return;
            }
            if (!IsScooping) return;
            var head = PlayerRig.I.Cam.transform;
            if (!_target.isActiveAndEnabled || (IsEmpty && !_target.ReadyToScoop) ||
                Vector3.Distance(_target.MouthPosition, head.position) > 3f) { EndScoop(); return; }
            float prev = _time;
            _time += dt;
            float blend = _time < DipTime ? _time / DipTime : 1f - (_time - DipTime) / LiftTime;
            blend = Mathf.SmoothStep(0, 1, blend);
            var home = Holder.transform.TransformPoint(HandOffset);
            var dip = _target.transform.TransformPoint(new Vector3(0, 1.035f, .05f));
            var arc = Vector3.up * (.285f * Mathf.Sin(Mathf.PI * blend));
            var tilt = Quaternion.Euler(18f, head.eulerAngles.y, 0);
            transform.SetPositionAndRotation(Vector3.Lerp(home, dip, blend) + arc,
                Quaternion.Slerp(Holder.transform.rotation, tilt, blend));
            if (prev < DipTime && _time >= DipTime && !_target.TryScoop(this)) { EndScoop(); return; }
            if (_time >= DipTime + LiftTime) EndScoop();
        }

        public bool MarkWrongOrder(Guest g) { Returned = true; return g != null && _wrongFor.Add(g.GetHashCode()); }
        public bool Reserve(Toby courier)
        {
            if (courier == null || IsHeld || Courier != null || ServedTo != null || Recipe == null) return false;
            Courier = courier; SetVelocity(Rb, Vector3.zero); Rb.isKinematic = true; return true;
        }
        public bool BeginCarry(Transform carry)
        {
            if (Courier == null || IsHeld || carry == null) return false;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = false;
            Rb.interpolation = RigidbodyInterpolation.None;
            transform.SetParent(carry, false); transform.localPosition = Vector3.zero; transform.localRotation = Quaternion.identity;
            return true;
        }
        public void ReleaseDelivery(Vector3 point, bool returned)
        {
            transform.SetParent(null, true); Courier = null; ServedTo = null; Returned = returned;
            foreach (var col in GetComponentsInChildren<Collider>()) col.enabled = true;
            Rb.interpolation = RigidbodyInterpolation.Interpolate; PlaceAt(point);
        }
        public void ServeTo(Guest g, Vector3 point)
        {
            if (_shelf != null || SoupVisual.IsStarter(Recipe)) point.y -= .032f;
            ReleaseDelivery(point, false); ServedTo = g;
            Rb.isKinematic = true; // миска остаётся видимой на столе до окончания еды
        }

        public static Bowl Spawn(Recipe r, int stars, bool halfPrice, Vector3 pos)
        {
            if (r == null) { Hints.Show("Нет готового супа для миски", HintPri.Error); return null; }
            if (All.Count >= Limit) { Hints.Show("Слишком много мисок — отнеси на окно", HintPri.Error); return null; }
            var prefab = SavedDungeonAssets.Active?.FindBowl(r.Index);
            if (prefab != null && prefab._label != null)
            {
                var saved = Instantiate(prefab, pos, Quaternion.identity);
                saved.Recipe = r;
                saved.Stars = stars;
                saved.HalfPrice = halfPrice;
                saved.Rb = saved.GetComponent<Rigidbody>();
                saved._label.text = $"{r.Name} {new string('★', stars)}";
                SavedDungeonAssets.RestoreText(saved.gameObject);
                All.Add(saved);
                return saved;
            }
            var go = new GameObject("Bowl_"+r.Name); go.transform.position=pos;
            if (SoupVisual.IsStarter(r)) SoupVisual.StarterBowl(go.transform);
            else
            {
            Prim.Shape(PrimitiveType.Cylinder,"BowlBody",go.transform,Vector3.zero,new Vector3(.28f,.018f,.28f),new Color(.85f,.8f,.7f),false);
            for(int rim=0;rim<24;rim++){float angle=rim*Mathf.PI*2/24;Prim.Shape(PrimitiveType.Sphere,"BowlRim",go.transform,new Vector3(Mathf.Sin(angle)*.132f,.06f,Mathf.Cos(angle)*.132f),new Vector3(.035f,.04f,.035f),new Color(.85f,.8f,.7f),false);}
            }
            var bc=go.AddComponent<BoxCollider>();bc.size=SoupVisual.IsStarter(r) ? new Vector3(.29f,.095f,.29f) : new Vector3(.28f,.11f,.28f);bc.center=SoupVisual.IsStarter(r) ? new Vector3(0,.0295f,0) : new Vector3(0,.015f,0);
            var liquid=SoupVisual.Disc(go.transform,new Vector3(0,.064f,0),.115f,r.SoupColor);
            SoupVisual.Chunks(go.transform,r.Items,new Vector3(0,.067f,0),.09f);
            var b = go.AddComponent<Bowl>();
            b.Recipe = r; b.Stars = stars; b.HalfPrice = halfPrice;
            b.SetupPhysics(0.4f);
            // Только миски: остаются динамическими/захватываемыми, но не опрокидываются
            // при небольшом контакте на узкой стойке. Продукты и инструменты не затронуты.
            b.Rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            b._label = Prim.Text(go.transform, new Vector3(0, .2f, 0), $"{r.Name} {new string('★', stars)}", .035f, Color.white);
            All.Add(b);
            return b;
        }

        void Update()
        {
            if (IsHeld && (IsEmpty || IsScooping)) Step(DTime.Delta);
            if (_label != null && PlayerRig.I != null) Prim.FaceTo(_label.transform, PlayerRig.I.HeadPos);
            if (transform.position.y < -10f) Destroy(gameObject);
        }

        void OnDestroy()
        {
            if (Holder != null) Holder.ClearIfHolding(this);
            if (Clean == this) Clean = null;
            All.Remove(this);
        }
    }
}
