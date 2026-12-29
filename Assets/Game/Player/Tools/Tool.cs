using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>
    /// Инструмент. Удар считается не по касанию, а по скорости кончика (буфер ~0,1 с), направлению и нормали лезвия.
    /// SphereCast от прошлой позиции кончика к текущей — быстрый инструмент не «пролетает» сквозь цель.
    /// </summary>
    public class Tool : MonoBehaviour, IGrabbable
    {
        [field: SerializeField] public ToolType Type { get; private set; }
        [field: SerializeField] public Transform Tip { get; private set; }
        // Avatar sockets always align the original equipment mount, never a stationary kitchen slot.
        Transform _originalHome, _rackHome;
        public Transform Home => _rackHome != null ? _rackHome : _originalHome;
        internal Transform AvatarHome { get; private set; }
        public bool IsOnKitchenRack => _rackHome != null;

        internal void SetKitchenHome(Transform socket)
        {
            if (_rackHome == socket) return;
            _rackHome = socket;
            ReturnHome(); // clears held/drop state, but keeps the tool, its durability and combat state
        }
        public HandController Holder { get; private set; }
        public bool IsHome => Home != null && Holder == null && transform.parent == Home;
        public const float HolsterReturnRadius = .40f;
        public bool Broken => Time.time < _brokenUntil;
        public Vector3 TipVelocity { get; private set; }
        public Vector3 BladeNormal => transform.TransformDirection(_normalLocal);
        public Vector3 KitchenEdgeCenter => transform.TransformPoint(KitchenStroke.Center(Type));
        public Vector3 KitchenEdgeDirection => Type == ToolType.Hammer ? transform.right : -transform.up;
        KitchenStroke _kitchenStroke;
        public static HitInfo LastHit;
        public static float LastHitTime = -10;

        static readonly List<Tool> _worldTools = new List<Tool>();
        static readonly List<Tool> _all = new List<Tool>();

        /// <summary>Сразу забыть цели (зоны убитого монстра) во всех инструментах.</summary>
        public static void ForgetTargets(List<int> ids)
        {
            foreach (var t in _all)
            {
                if (t == null) continue;
                foreach (var id in ids) { t._cooldown.Remove(id); t._contactPrev.Remove(id); t._contactNow.Remove(id); }
            }
        }
        public static int CooldownEntries { get { int n = 0; foreach (var t in _all) if (t != null) n += t._cooldown.Count; return n; } }
        static readonly RaycastHit[] _castBuf = new RaycastHit[16];
        static readonly Collider[] _overBuf = new Collider[16];

        [SerializeField] Vector3 _normalLocal = Vector3.up;
        [SerializeField] float _castR = 0.06f;
        const float NetCenter = .465f;
        const float NetRimRadiusX = .1485f, NetRimRadiusZ = .135f;
        const float NetRimHalfWidth = .0065f;
        static readonly Vector2 NetClearRadii = new Vector2(NetRimRadiusX - NetRimHalfWidth, NetRimRadiusZ - NetRimHalfWidth);
        float _brokenUntil, _returnAt = -1;
        const float DropReturnSeconds = 3f;
        Rigidbody _dropBody;
        Collider[] _dropColliders;
        Transform _dropWorld;
        float _dropMinY;
        [SerializeField] Renderer[] _rends;
        [SerializeField] Color[] _baseColors;
        bool _greyed, _restoreAuthoredMaterials;

        Bounds _ruinsBounds;
        bool _ruinsBoundsReady, _ruinsHasBounds;
        GameObject _ruinsProxy;
        MeshRenderer[] _ruinsProxyParts;
        bool[] _ruinsOriginalHidden;
        MaterialPropertyBlock _ruinsMaterialBlock;
        bool _ruinsOverride, _ruinsProxyComplete;
        internal Vector3 RuinsRenderOffset { get; private set; }
        internal bool RuinsRenderVisible { get; private set; } = true;

        readonly Vector3[] _bufPos = new Vector3[10];
        readonly float[] _bufT = new float[10];
        // Both caps have independent histories in the same rig-relative frame. Selecting a
        // different leading face cannot invent a 20.6 cm teleport or a false velocity spike.
        readonly Vector3[] _hammerMinusBuf = new Vector3[10];
        Vector3 _hammerLastMinus;
        bool _lastVrHammer;
        int _bi;
        int _sampleCount;
        Transform _sampleFrame;
        Vector3 _lastTip;
        bool _hasLast;
        HashSet<int> _contactPrev = new HashSet<int>(), _contactNow = new HashSet<int>();
        readonly Dictionary<int, float> _cooldown = new Dictionary<int, float>();
        float _pruneAt;
        bool _cueFast, _cueSurface;

        public static Tool FindWorldTool(ToolType t)
        {
            foreach (var w in _worldTools) if (w != null && w.Type == t && w.gameObject.activeInHierarchy) return w;
            return null;
        }

        public static Tool Create(ToolType t, Transform home, bool worldTool = false)
        {
            var prefab = SavedDungeonAssets.Active?.FindTool(t);
            if (prefab != null && prefab.Tip != null)
            {
                var saved = Instantiate(prefab, home, false);
                saved._originalHome = home;
                if (!worldTool) saved.AvatarHome = home;
                if ((int)t >= (int)ToolType.Spatula && (int)t <= (int)ToolType.Shield)
                {
                    // Include any renderer added/replaced in the authored hunting prefab, but not
                    // the tavern model that KitchenToolRack adds later. The asset owns normal colours.
                    saved._rends = saved.GetComponentsInChildren<Renderer>(true);
                    saved._restoreAuthoredMaterials = true;
                }
                saved.ReturnHome();
                if (t == ToolType.Net) NetBagVisual.Attach(saved);
                if (worldTool) _worldTools.Add(saved);
                _all.Add(saved);
                return saved;
            }
            var go = new GameObject("Tool_" + t);
            var tool = go.AddComponent<Tool>();
            tool.Type = t;
            tool._originalHome = home;
            if (!worldTool) tool.AvatarHome = home;
            tool.Build();
            tool.ReturnHome();
            if (worldTool) _worldTools.Add(tool);
            _all.Add(tool);
            return tool;
        }

        void OnDestroy()
        {
            _worldTools.Remove(this);
            _all.Remove(this);
            if (_ruinsProxy != null) Destroy(_ruinsProxy);
            if (Holder != null) Holder.ClearIfHolding(this);
        }

        // ---------- внешний вид: у каждого инструмента своя форма, свой цвет и лёгкое свечение ----------
        readonly List<Renderer> _partR = new List<Renderer>();
        readonly List<Color> _partC = new List<Color>();
        [SerializeField] List<Color> _partE = new List<Color>();

        /// <summary>Деталь инструмента (без коллайдера). glow — сила свечения цветом детали.</summary>
        GameObject Part(PrimitiveType pt, string n, Vector3 pos, Vector3 size, Color c, float glow = 0f, Vector3? euler = null)
        {
            var go = Prim.Shape(pt, n, transform, pos, size, c, false);
            if (euler.HasValue) go.transform.localRotation = Quaternion.Euler(euler.Value);
            var r = go.GetComponent<Renderer>();
            var e = glow > 0 ? c * glow * 1.7f : Color.black; // лёгкое свечение своим цветом — видно и в тёмном подземелье
            Prim.SetColor(r, c, e);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _partR.Add(r); _partC.Add(c); _partE.Add(e);
            return go;
        }
        GameObject Box(string n, Vector3 p, Vector3 s, Color c, float g = 0f, Vector3? e = null) => Part(PrimitiveType.Cube, n, p, s, c, g, e);
        // цилиндр Unity: высота 2 по оси Y → длина len вдоль оси Z инструмента
        GameObject RodZ(string n, Vector3 p, float d, float len, Color c, float g = 0f) => Part(PrimitiveType.Cylinder, n, p, new Vector3(d, len * 0.5f, d), c, g, new Vector3(90, 0, 0));

        void Build()
        {
            var steel = new Color(0.78f, 0.8f, 0.84f);
            var wood = new Color(0.5f, 0.31f, 0.16f);
            var col = Tools.ColorOf(Type);
            var tr = transform;
            Tip = new GameObject("Tip").transform;
            Tip.SetParent(tr, false);
            Vector3 boxC, boxS;
            switch (Type)
            {
                case ToolType.Spatula: // широкая плоская лопатка с прорезями, зелёная
                    RodZ("Handle", new Vector3(0, 0, .105f), .028f, .21f, wood);
                    RodZ("Grip", new Vector3(0, 0, .06f), .034f, .08f, col, .35f);
                    RodZ("Neck", new Vector3(0, 0, .23f), .018f, .05f, steel);
                    Box("Blade", new Vector3(0, 0, .28947f), new Vector3(.10f, .012f, .12f), col, .45f);
                    Tip.localPosition = new Vector3(0, 0, .28947f); _normalLocal = Vector3.up; _castR = .07f;
                    boxC = new Vector3(0, 0, .175f); boxS = new Vector3(.10f, .034f, .35f); break;
                case ToolType.Net:
                    RodZ("Handle", new Vector3(0, 0, .166f), .029f, .332f, wood);
                    RodZ("Grip", new Vector3(0, 0, .05f), .032f, .09f, col, .35f);
                    const int sides = 48;
                    for (int i = 0; i < sides; i++)
                    {
                        float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                        var p = new Vector3(Mathf.Sin(a) * NetRimRadiusX, 0, NetCenter + Mathf.Cos(a) * NetRimRadiusZ);
                        var q = new Vector3(Mathf.Sin(b) * NetRimRadiusX, 0, NetCenter + Mathf.Cos(b) * NetRimRadiusZ);
                        var d = q - p;
                        var segment = Box("Hoop", (p + q) * .5f, new Vector3(.013f, .013f, d.magnitude + .005f), col, .3f);
                        segment.transform.localRotation = Quaternion.LookRotation(d, Vector3.up);
                    }
                    // Low-cost fallback bag; normal runtime uses the authored woven net.
                    Part(PrimitiveType.Sphere, "Mesh", new Vector3(0, .16f, NetCenter), new Vector3(.284f, .32f, .257f), new Color(.75f, .72f, .58f, .5f));
                    Tip.localPosition = new Vector3(0, 0, NetCenter); _normalLocal = Vector3.up; _castR = .2f;
                    boxC = new Vector3(0, .16f, .303f); boxS = new Vector3(.31f, .34f, .607f); break;
                case ToolType.Cleaver: // широкий прямоугольный клинок с оранжевым светящимся лезвием и дыркой
                    RodZ("Handle", new Vector3(0, 0, 0.07f), 0.032f, 0.14f, new Color(0.3f, 0.18f, 0.1f));
                    Box("Guard", new Vector3(0, -0.02f, 0.145f), new Vector3(0.03f, 0.07f, 0.015f), col, 0.5f);
                    Box("Blade", new Vector3(0, -0.035f, 0.26f), new Vector3(0.012f, 0.14f, 0.22f), steel);
                    Box("Edge", new Vector3(0, -0.1f, 0.26f), new Vector3(0.014f, 0.022f, 0.222f), col, 0.9f);
                    Box("Spine", new Vector3(0, 0.032f, 0.26f), new Vector3(0.016f, 0.012f, 0.222f), col * 0.8f, 0.3f);
                    Part(PrimitiveType.Cylinder, "Hole", new Vector3(0, 0.0f, 0.34f), new Vector3(0.03f, 0.008f, 0.03f), new Color(0.1f, 0.08f, 0.06f), 0f, new Vector3(0, 0, 90));
                    Tip.localPosition = new Vector3(0, -0.06f, 0.27f); _normalLocal = Vector3.right; _castR = 0.08f;
                    boxC = new Vector3(0, -0.02f, 0.18f); boxS = new Vector3(0.05f, 0.15f, 0.36f); break;
                case ToolType.Hammer: // киянка: поперечная фиолетовая боёк-бочка
                    RodZ("Handle", new Vector3(0, 0, 0.15f), 0.032f, 0.3f, wood);
                    RodZ("Grip", new Vector3(0, 0, 0.05f), 0.038f, 0.09f, col, 0.35f);
                    Part(PrimitiveType.Cylinder, "Head", new Vector3(0, 0, 0.32f), new Vector3(0.1f, 0.075f, 0.1f), col, 0.5f, new Vector3(0, 0, 90));
                    Part(PrimitiveType.Cylinder, "CapL", new Vector3(-0.08f, 0, 0.32f), new Vector3(0.112f, 0.008f, 0.112f), steel, 0f, new Vector3(0, 0, 90));
                    Part(PrimitiveType.Cylinder, "CapR", new Vector3(0.08f, 0, 0.32f), new Vector3(0.112f, 0.008f, 0.112f), steel, 0f, new Vector3(0, 0, 90));
                    Tip.localPosition = new Vector3(0, 0, 0.32f); _normalLocal = Vector3.up; _castR = 0.07f;
                    boxC = new Vector3(0, 0, 0.18f); boxS = new Vector3(0.1f, 0.1f, 0.38f); break;
                case ToolType.Shield: // котёл-щит: круглый золотой котёл дном к врагу, обод и ручки
                    Part(PrimitiveType.Cylinder, "Shield", new Vector3(0, 0, 0.06f), new Vector3(0.69444444f, 0.043f, 0.69444444f), col * 0.9f, 0.55f, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Cylinder, "Rim", new Vector3(0, 0, 0.085f), new Vector3(0.75f, 0.015f, 0.75f), new Color(0.55f, 0.35f, 0.15f), 0f, new Vector3(90, 0, 0));
                    Part(PrimitiveType.Sphere, "Boss", new Vector3(0, 0, 0.02f), new Vector3(0.14f, 0.14f, 0.06f), col, 0.6f);
                    Box("HandleL", new Vector3(-0.395f, 0, 0.08f), new Vector3(0.05f, 0.1f, 0.03f), new Color(0.3f, 0.2f, 0.1f));
                    Box("HandleR", new Vector3(0.395f, 0, 0.08f), new Vector3(0.05f, 0.1f, 0.03f), new Color(0.3f, 0.2f, 0.1f));
                    Tip.localPosition = new Vector3(0, 0, 0.1f);
                    boxC = new Vector3(0, 0, 0.06f); boxS = new Vector3(0.75f, 0.75f, 0.1f); break;
                case ToolType.Knife: // кухонный нож (кухню не меняем — прежняя форма)
                    Box("Handle", new Vector3(0, 0, 0.05f), new Vector3(0.022f, 0.022f, 0.1f), wood);
                    Box("Blade", new Vector3(0, -0.01f, 0.18f), new Vector3(0.008f, 0.045f, 0.17f), steel);
                    Tip.localPosition = new Vector3(0, -0.02f, 0.2f); _normalLocal = Vector3.right; _castR = 0.05f;
                    boxC = new Vector3(0, 0, 0.13f); boxS = new Vector3(0.05f, 0.06f, 0.27f); break;
                default: // Ladle — кухонный половник (прежняя форма)
                    Box("Handle", new Vector3(0, 0, 0.17f), new Vector3(0.02f, 0.02f, 0.34f), wood);
                    Box("Bowl", new Vector3(0, -0.02f, 0.37f), new Vector3(0.09f, 0.05f, 0.09f), steel);
                    Tip.localPosition = new Vector3(0, -0.02f, 0.37f); _normalLocal = Vector3.up; _castR = 0.06f;
                    boxC = new Vector3(0, 0, 0.2f); boxS = new Vector3(0.09f, 0.07f, 0.42f); break;
            }
            var bc = gameObject.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.center = boxC; bc.size = boxS;
            _rends = _partR.ToArray();
            _baseColors = _partC.ToArray();
        }

        // ---------- IGrabbable ----------
        public bool CanGrab(HandController hand) => Holder == null && ToolRules.Allowed(Type);

        public void Grab(HandController hand)
        {
            bool drawn = IsHome;
            StopDrop();
            Holder = hand;
            transform.SetParent(hand.transform, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            ResetHitTracking();
            DungeonToolCue.Play(Type, drawn ? DungeonToolCue.Event.Draw : DungeonToolCue.Event.Grip, transform.position);
        }

        internal bool TryTransferGrip(HandController other)
        {
            if (!ToolRules.Allowed(Type)) return false;
            Holder = null;
            other.Grab(this);
            return true;
        }

        public void Release(HandController hand, Vector3 v)
        {
            CapturedNetVisual.DetachOnRelease(this);
            // The displayed pose may already be resolved back from a solid wall.
            // Do not spawn a live rigidbody at the raw, hidden/intersecting tracking pose.
            bool blockedPresentation = !RuinsRenderVisible || RuinsRenderOffset.sqrMagnitude > .000025f;
            Holder = null;
            RestoreRuinsPresentation();
            ResetHitTracking();
            var player = PlayerRig.I;
            if (IsOnKitchenRack || ToolRules.IsKitchenTool(Type) || (player != null && !player.IsXR))
            {
                if (Home != null) DungeonToolCue.Play(Type, DungeonToolCue.Event.Stow, Home.position);
                ReturnHome();
                return;
            }
            if (Home != null && (blockedPresentation ||
                (hand != null && !hand.RuinsContactAllowed(Tip != null ? Tip.position : transform.position, transform)) ||
                Vector3.Distance(transform.position, Home.position) < HolsterReturnRadius))
            {
                ReturnHome();
                DungeonToolCue.Play(Type, DungeonToolCue.Event.Stow, Home.position);
                InteractionFeedback.EmitTool(Home.position, hand, !DungeonToolCue.Active(Type));
                return;
            }

            var homeRoot = Home != null ? Home.root : null;
            bool playerEquipment = player != null && homeRoot == player.transform;
            transform.SetParent(playerEquipment ? null : homeRoot, true);
            _returnAt = Time.time + DropReturnSeconds;

            // Only carried hunting equipment falls.
            if (playerEquipment && Tools.InDungeon && (int)Type <= (int)ToolType.Shield)
                BeginDrop(player, v);
        }

        void BeginDrop(PlayerRig player, Vector3 velocity)
        {
            if (_dropBody == null)
            {
                // A separate solid is enabled only on the ground. The authored trigger and Tip do not change.
                _dropColliders = DungeonToolDropShape.Create(this, GetComponent<BoxCollider>(), _restoreAuthoredMaterials);
                _dropBody = gameObject.AddComponent<Rigidbody>();
                _dropBody.mass = .45f;
            }

            _dropWorld = DungeonManager.I.WorldRoot;
            _dropMinY = Mathf.Min(player.Feet.y, transform.position.y) - 3f;
            var capsule = player.GetComponentInChildren<CharacterController>();
            foreach (var solid in _dropColliders)
            {
                solid.enabled = true;
                if (capsule != null) Physics.IgnoreCollision(solid, capsule);
            }
            _dropBody.isKinematic = false;
            _dropBody.position = transform.position;
            _dropBody.rotation = transform.rotation;
            _dropBody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _dropBody.interpolation = RigidbodyInterpolation.Interpolate;
            _dropBody.angularVelocity = Vector3.zero;
            _dropBody.ResetCenterOfMass();
            _dropBody.ResetInertiaTensor();
            GrabItem.SetVelocity(_dropBody, Vector3.ClampMagnitude(velocity, 3f));
        }

        void StopDrop()
        {
            _returnAt = -1;
            _dropWorld = null;
            if (_dropBody == null) return;
            foreach (var solid in _dropColliders) solid.enabled = false;
            _dropBody.interpolation = RigidbodyInterpolation.None;
            _dropBody.collisionDetectionMode = CollisionDetectionMode.Discrete;
            _dropBody.isKinematic = true;
        }

        void OnCollisionEnter(Collision collision)
        {
            // Actual Rigidbody contact for dropped items only; ignore the held trigger
            // and very soft resting contacts.
            if (_dropBody == null || _dropBody.isKinematic || Holder != null ||
                collision.contactCount == 0 || collision.relativeVelocity.sqrMagnitude < .35f * .35f) return;
            var contact = collision.GetContact(0);
            DungeonToolCue.Play(Type, DungeonToolCue.Event.Impact, contact.point, collision.collider);
        }

        public void ReturnHome()
        {
            CapturedNetVisual.DetachOnRelease(this);
            bool returnedDropped = _returnAt >= 0f && Holder == null;
            RestoreRuinsPresentation();
            StopDrop();
            ResetHitTracking();
            if (Holder != null)
            {
                var h = Holder; Holder = null; h.ClearIfHolding(this);
                if (Home != null) DungeonToolCue.Play(Type, DungeonToolCue.Event.Stow, Home.position);
            }
            if (Home == null) return;
            transform.SetParent(Home, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            if (returnedDropped) DungeonToolCue.Play(Type, DungeonToolCue.Event.Stow, Home.position);
        }

        public void Break(float seconds)
        {
            _brokenUntil = Time.time + seconds;
            Hints.Show($"{Tools.Name(Type)} сломан на {seconds:0} с!", HintPri.Error);
        }

        void Update()
        {
            if (_returnAt >= 0f && Holder == null &&
                (Time.time >= _returnAt || (_dropBody != null && !_dropBody.isKinematic &&
                    (transform.position.y < _dropMinY || DungeonManager.I == null ||
                     !ReferenceEquals(_dropWorld, DungeonManager.I.WorldRoot)))))
                ReturnHome();
            bool grey = Broken;
            if (grey != _greyed)
            {
                _greyed = grey;
                if (_rends == null) return;
                for (int i = 0; i < _rends.Length; i++)
                {
                    var renderer = _rends[i];
                    if (renderer == null) continue;
                    if (grey) Prim.SetColor(renderer, new Color(.25f, .25f, .25f), Color.black);
                    else if (_restoreAuthoredMaterials) renderer.SetPropertyBlock(null);
                    else if (_baseColors != null && _partE != null && i < _baseColors.Length && i < _partE.Count)
                        Prim.SetColor(renderer, _baseColors[i], _partE[i]);
                }
            }
        }

        internal bool GetRuinsBounds(out Vector3 center, out Vector3 half, out Quaternion rotation)
        {
            if (!_ruinsBoundsReady)
            {
                _ruinsBoundsReady = true;
                var inverse = transform.worldToLocalMatrix;
                if (_rends != null)
                foreach (var renderer in _rends)
                {
                    if (renderer == null) continue;
                    var m = inverse * renderer.localToWorldMatrix;
                    var b = renderer.localBounds;
                    if (Type == ToolType.Net && TryGetComponent<NetBagVisual>(out var net) &&
                        net.AuthoredBounds(renderer, out var authoredBounds)) b = authoredBounds;
                    // Including the raw grip origin prevents a disconnected far-side render box.
                    _ruinsHasBounds = true;
                    for (int i = 0; i < 8; i++)
                    {
                        var e = b.extents;
                        var p = b.center + new Vector3((i & 1) == 0 ? -e.x : e.x,
                            (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z);
                        _ruinsBounds.Encapsulate(m.MultiplyPoint3x4(p));
                    }
                }
                if (!_ruinsHasBounds && TryGetComponent<BoxCollider>(out var box))
                {
                    _ruinsBounds = new Bounds(box.center, box.size);
                    _ruinsBounds.Encapsulate(Vector3.zero);
                    _ruinsHasBounds = true;
                }
            }

            center = transform.TransformPoint(_ruinsBounds.center);
            var scale = transform.lossyScale;
            half = Vector3.Max(Vector3.one * .004f, Vector3.Scale(_ruinsBounds.extents,
                new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z))));
            rotation = transform.rotation;
            return _ruinsHasBounds;
        }

        void BuildRuinsProxy()
        {
            if (_ruinsProxy != null || _rends == null || _rends.Length == 0) return;
            _ruinsProxy = new GameObject("Ruins tool render only: " + Type);
            _ruinsProxy.SetActive(false);
            // Do not parent to the raw hand. BeforeRender may receive a newer tracking pose.
            if (PlayerRig.I != null) _ruinsProxy.transform.SetParent(PlayerRig.I.transform, false);
            _ruinsProxyParts = new MeshRenderer[_rends.Length];
            _ruinsMaterialBlock = new MaterialPropertyBlock();
            _ruinsProxyComplete = true;
            for (int i = 0; i < _rends.Length; i++)
            {
                var source = _rends[i];
                if (source == null) continue;
                if (!(source is MeshRenderer meshRenderer) || !source.TryGetComponent<MeshFilter>(out var filter) ||
                    filter.sharedMesh == null)
                {
                    _ruinsProxyComplete = false;
                    continue;
                }
                var piece = new GameObject(source.name);
                piece.transform.SetParent(_ruinsProxy.transform, false);
                piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = piece.AddComponent<MeshRenderer>();
                copy.sharedMaterials = source.sharedMaterials;
                copy.shadowCastingMode = source.shadowCastingMode;
                copy.receiveShadows = source.receiveShadows;
                copy.lightProbeUsage = source.lightProbeUsage;
                copy.reflectionProbeUsage = source.reflectionProbeUsage;
                copy.probeAnchor = source.probeAnchor;
                copy.renderingLayerMask = source.renderingLayerMask;
                copy.motionVectorGenerationMode = source.motionVectorGenerationMode;
                copy.sortingLayerID = source.sortingLayerID;
                copy.sortingOrder = source.sortingOrder;
                _ruinsProxyParts[i] = copy;
            }
        }

        internal void SetRuinsPresentation(Vector3 offset, bool visible)
        {
            if (visible && offset.sqrMagnitude < .0000001f)
            {
                RestoreRuinsPresentation();
                return;
            }
            RuinsRenderOffset = offset;
            if (_rends == null || _rends.Length == 0) { RuinsRenderVisible = false; return; }
            if (visible) BuildRuinsProxy();
            if (!_ruinsOverride)
            {
                _ruinsOverride = true;
                _ruinsOriginalHidden ??= new bool[_rends.Length];
                for (int i = 0; i < _rends.Length; i++)
                    if (_rends[i] != null) _ruinsOriginalHidden[i] = _rends[i].forceRenderingOff;
            }

            var renderProxy = visible && _ruinsProxyComplete && _ruinsProxy != null;
            RuinsRenderVisible = renderProxy;
            if (_ruinsProxy != null && _ruinsProxy.activeSelf != renderProxy) _ruinsProxy.SetActive(renderProxy);
            var rootScale = _ruinsProxy != null ? _ruinsProxy.transform.lossyScale : Vector3.one;
            for (int i = 0; i < _rends.Length; i++)
            {
                var source = _rends[i];
                if (source == null) continue;
                source.forceRenderingOff = true;
                if (!renderProxy || _ruinsProxyParts[i] == null) continue;
                var copy = _ruinsProxyParts[i];
                var t = source.transform;
                var scale = t.lossyScale;
                copy.transform.SetPositionAndRotation(t.position + offset, t.rotation);
                copy.transform.localScale = new Vector3(scale.x / rootScale.x, scale.y / rootScale.y, scale.z / rootScale.z);
                copy.gameObject.layer = source.gameObject.layer;
                copy.enabled = source.enabled && source.gameObject.activeInHierarchy && !_ruinsOriginalHidden[i];
                source.GetPropertyBlock(_ruinsMaterialBlock);
                copy.SetPropertyBlock(_ruinsMaterialBlock);
                _ruinsMaterialBlock.Clear();
            }
        }

        void RestoreRuinsPresentation()
        {
            RuinsRenderOffset = Vector3.zero;
            RuinsRenderVisible = true;
            if (!_ruinsOverride) return;
            _ruinsOverride = false;
            if (_ruinsProxy != null) _ruinsProxy.SetActive(false);
            for (int i = 0; i < _rends.Length; i++)
                if (_rends[i] != null) _rends[i].forceRenderingOff = _ruinsOriginalHidden[i];
        }

        void OnDisable() => RestoreRuinsPresentation();

        internal void ResetHitTracking()
        {
            _hasLast = false;
            _kitchenStroke?.Reset();
            _sampleCount = 0;
            TipVelocity = Vector3.zero;
            _cueFast = _cueSurface = false;
            _contactPrev.Clear();
            _contactNow.Clear();
        }

        // Authored hammer cap is +/-.103 m from the head centre, along local X.
        // For Desktop edge swings, sample the actual lower steel edge rather than the spatula plane centre.
        internal Vector3 DesktopHuntContactPoint(bool spatulaEdge)
        {
            if (Tip == null) return transform.position;
            if (Type == ToolType.Hammer) return Tip.position + transform.right * .103f;
            if (Type == ToolType.Spatula && spatulaEdge) return Tip.position - transform.right * .05f;
            return Tip.position;
        }

        void LateUpdate()
        {
            if (_ruinsOverride && (Holder == null || PlayerRig.I?.IsXR != true || RuinsHandPresentation.World == null))
                RestoreRuinsPresentation();
            if (Holder == null || !Holder.TrackingAvailable || Tip == null || (Type == ToolType.Shield && !DungeonToolCue.Active(Type)) ||
                ToolRules.HuntActionsBlocked || DebugOverlay.VrMenuOpen || (Fader.I != null && Fader.I.Busy))
            {
                if (_hasLast || _sampleCount != 0) ResetHitTracking();
                return;
            }
            var player = PlayerRig.I;
            // XR locomotion moves the rig, not the player's real hand in tracking space.
            var frame = player != null && player.IsXR && Holder.transform.IsChildOf(player.transform)
                ? player.transform : null;
            if (frame != _sampleFrame)
            {
                ResetHitTracking();
                _sampleFrame = frame;
            }

            bool desktopHunt = player != null && !player.IsXR && ToolRules.InDungeon;
            if (desktopHunt && !Holder.AllowShapedDesktopContact) { ResetHitTracking(); return; }
            bool vrHammer = player != null && player.IsXR && ToolRules.InDungeon && Type == ToolType.Hammer;
            if (_lastVrHammer != vrHammer)
            {
                // The kitchen uses the centre sample. Never compare it to an endpoint.
                ResetHitTracking();
                _lastVrHammer = vrHammer;
            }
            var tip = desktopHunt ? DesktopHuntContactPoint(Holder.DesktopSpatulaEdge) :
                vrHammer ? Tip.position + transform.right * .103f : Tip.position;
            var minusTip = vrHammer ? Tip.position - transform.right * .103f : tip;
            var sample = frame == null ? tip : frame.InverseTransformPoint(tip);
            var minusSample = frame == null ? minusTip : frame.InverseTransformPoint(minusTip);
            _bi = (_bi + 1) % _bufPos.Length;
            _bufPos[_bi] = sample;
            if (vrHammer) _hammerMinusBuf[_bi] = minusSample;
            _bufT[_bi] = Time.time;
            _sampleCount = Mathf.Min(_sampleCount + 1, _bufPos.Length);
            int oldest = _bi;
            for (int k = 1; k < _sampleCount; k++)
            {
                oldest = (_bi - k + _bufPos.Length) % _bufPos.Length;
                if (Time.time - _bufT[oldest] >= 0.1f) break;
            }
            float dt = _bufT[_bi] - _bufT[oldest];
            var velocity = dt > 0.0001f ? (sample - _bufPos[oldest]) / dt : Vector3.zero;
            TipVelocity = frame == null ? velocity : frame.TransformVector(velocity);
            bool shapedDesktop = desktopHunt && Holder.ActiveShapedDesktopContact;
            if (shapedDesktop && _hasLast && _sampleCount >= 2)
            {
                // The authored Desktop stroke already has a shaped velocity curve. Use the actual
                // swept frame delta, not the idle half of the 100 ms VR noise-smoothing window.
                float stepTime = Time.time - _bufT[(_bi - 1 + _bufT.Length) % _bufT.Length];
                TipVelocity = stepTime > .0001f ? (sample - _lastTip) / stepTime : Vector3.zero;
            }
            bool hammerMinus = false;
            bool hammerFaceAligned = true;
            if (vrHammer)
            {
                Vector3 vMinus = dt > .0001f ? (minusSample - _hammerMinusBuf[oldest]) / dt : Vector3.zero;
                if (frame != null) vMinus = frame.TransformVector(vMinus);
                Vector3 axis = transform.right;
                float plusLead = Vector3.Dot(TipVelocity, axis);
                float minusLead = Vector3.Dot(vMinus, -axis);
                // Pick the leading cap, require the cap to travel along its own outward normal.
                // Gentle mimic taps remain valid; transverse motion, even fast, is not a strike.
                hammerMinus = minusLead > plusLead;
                if (hammerMinus) { tip = minusTip; TipVelocity = vMinus; }
                float leading = hammerMinus ? minusLead : plusLead;
                hammerFaceAligned = leading >= .08f && leading >= TipVelocity.magnitude * .65f;
                if (_hasLast)
                {
                    var step = hammerMinus ? minusSample - _hammerLastMinus : sample - _lastTip;
                    if (frame != null) step = frame.TransformVector(step);
                    // A previous forward stroke cannot authorize a fresh side-on/reversing frame.
                    hammerFaceAligned &= Vector3.Dot(step, hammerMinus ? -axis : axis) >= Mathf.Max(.0001f, step.magnitude * .55f);
                }
            }

            // In VR the actual kitchen edge owns food contacts, including the very first cut.
            // Do not also run the much wider hunting tip sweep on the fresh halves.
            if (player != null && player.IsXR && Kitchen.I != null && !ToolRules.InDungeon)
            {
                _hasLast = false;
                if (Broken || DTime.Paused || HudPanel.ModalOpen)
                    _kitchenStroke?.Reset();
                else if (Type == ToolType.Knife || Type == ToolType.Cleaver || Type == ToolType.Hammer)
                    (_kitchenStroke ??= new KitchenStroke()).Sample(this, frame);
                return;
            }
            _kitchenStroke?.Reset();
            if (!_hasLast) { _lastTip = sample; _hammerLastMinus = minusSample; _hasLast = true; return; }
            if (Broken) { _lastTip = sample; _hammerLastMinus = minusSample; return; }
            if (vrHammer && !hammerFaceAligned)
            {
                _contactPrev.Clear(); _contactNow.Clear();
                _lastTip = sample; _hammerLastMinus = minusSample;
                _cueFast = _cueSurface = false;
                return;
            }

            _contactNow.Clear();
            // Rebase the sweep into the current world pose so a snap turn or rig movement
            // cannot move the swept origin through a target.
            var chosenPrevious = vrHammer && hammerMinus ? _hammerLastMinus : _lastTip;
            var previousTip = frame == null ? chosenPrevious : frame.TransformPoint(chosenPrevious);
            var d = tip - previousTip;
            float dist = d.magnitude;
            bool moving = dist > 0.001f;
            // A pose held at windup must not consume the target cooldown or mark a contact.
            if (shapedDesktop && !moving)
            {
                _lastTip = sample;
                return;
            }
            if (DungeonToolCue.Active(Type))
            {
                float speedSq = TipVelocity.sqrMagnitude;
                if (!_cueFast && speedSq >= 2.6f * 2.6f)
                {
                    _cueFast = true;
                    DungeonToolCue.Play(Type, DungeonToolCue.Event.Swing, tip);
                }
                else if (speedSq < 1.45f * 1.45f) _cueFast = false;
            }
            // The metal face is a disk of radius .0599. Use a smaller sphere proxy on the
            // actual endpoint; direction gating above rules out side-on VR body contact.
            float contactRadius = Type == ToolType.Hammer && (vrHammer || desktopHunt) ? .055f : _castR;
            int sweeps = moving ? Physics.SphereCastNonAlloc(previousTip, contactRadius, d / dist,
                _castBuf, dist, ~0, QueryTriggerInteraction.Collide) : 0;
            int overlaps = Physics.OverlapSphereNonAlloc(tip, contactRadius, _overBuf, ~0, QueryTriggerInteraction.Collide);
            var reachWorld = FloorOneReach.World;
            if (DungeonToolCue.Active(Type)) CueSolidContact(reachWorld, tip, sweeps);
            if (Type == ToolType.Shield) { _lastTip = sample; return; }
            bool? clearArm = null;
            for (int i = 0; i < sweeps; i++)
            {
                var hit = _castBuf[i];
                Consider(hit.collider, hit.point == Vector3.zero ? tip : hit.point, previousTip, tip, sweeps, overlaps,
                    reachWorld, ref clearArm);
            }
            for (int i = 0; i < overlaps; i++)
                Consider(_overBuf[i], tip, previousTip, tip, sweeps, overlaps, reachWorld, ref clearArm, frame == null || moving);

            var tmp = _contactPrev; _contactPrev = _contactNow; _contactNow = tmp;
            _lastTip = sample;
            _hammerLastMinus = minusSample;

            if (Time.time > _pruneAt) PruneCooldowns();
        }

        void CueSolidContact(Transform world, Vector3 tip, int count)
        {
            float closest = float.PositiveInfinity;
            Vector3 point = tip;
            Collider surface = null;
            if (world != null && TipVelocity.sqrMagnitude >= .9f * .9f)
                for (int i = 0; i < count; i++)
                {
                    var hit = _castBuf[i];
                    if (hit.distance >= closest || hit.collider == null || hit.collider.isTrigger ||
                        !FloorOneReach.SolidWorld(hit.collider, world, transform)) continue;
                    closest = hit.distance;
                    point = hit.point == Vector3.zero ? tip : hit.point;
                    surface = hit.collider;
                }
            bool touching = !float.IsPositiveInfinity(closest);
            if (touching && !_cueSurface) DungeonToolCue.Play(Type, DungeonToolCue.Event.Impact, point, surface);
            _cueSurface = touching;
        }

        static bool BroadNeckContact(Collider collider, Basilisk basilisk, RaycastHit[] sweeps, int sweepCount,
            Collider[] overlaps, int overlapCount)
        {
            if (basilisk.IsWeakNeck(collider)) return false;
            for (int i = 0; i < sweepCount; i++) if (basilisk.IsWeakNeck(sweeps[i].collider)) return true;
            for (int i = 0; i < overlapCount; i++) if (basilisk.IsWeakNeck(overlaps[i])) return true;
            return false;
        }

        void Consider(Collider col, Vector3 point, Vector3 previousTip, Vector3 tip, int sweeps, int overlaps,
            Transform reachWorld, ref bool? clearArm, bool allowHit = true)
        {
            if (col == null) return;
            var t = col.transform;
            if (t.IsChildOf(transform)) return;
            if (PlayerRig.I != null && t.IsChildOf(PlayerRig.I.transform)) return;
            var target = col.GetComponentInParent<IHittable>();
            if (target == null) return;
            if (Type == ToolType.Net && target is HitZone zone && zone.Owner is Mushroom mushroom)
            {
                if (allowHit && _contactNow.Add(mushroom.GetHashCode()))
                    TryCatchMushroom(mushroom, previousTip, tip, reachWorld, ref clearArm);
                return;
            }
            if (Type == ToolType.Cleaver && target is HitZone neck && neck.Zone == Zone.Neck &&
                neck.Owner is Basilisk basilisk && BroadNeckContact(col, basilisk, _castBuf, sweeps, _overBuf, overlaps)) return;
            int id = ((Component)target).GetHashCode();
            if (_contactNow.Contains(id)) return;
            if (!allowHit || _contactPrev.Contains(id) ||
                (_cooldown.TryGetValue(id, out var last) && Time.time - last < 0.25f))
            {
                _contactNow.Add(id);
                return; // касание продолжается — это не новый удар
            }
            // An overlap's point is the tip, not necessarily the victim's surface.
            // Check the actual contact before registering a hit or starting the cooldown.
            if (reachWorld != null && target is HitZone contact && contact.Owner != null)
            {
                var surface = col.ClosestPoint(point);
                if (Holder == null || !FloorOneReach.CanTouch(reachWorld, PlayerRig.I, Holder.transform.position,
                        surface, contact.Owner.transform, ref clearArm))
                    return;
                // At a thin wall the prior swept tip can be on the wrong side, even when
                // the current wrist and contact are clear. Keep raw samples; reject only that hit.
                if (RuinsHandPresentation.World != null &&
                    !FloorOneReach.SegmentClear(reachWorld, previousTip, surface, contact.Owner.transform))
                    return;
            }
            else if (reachWorld != null && target is Component worldTarget &&
                     worldTarget.transform.IsChildOf(reachWorld) &&
                     RuinsHandPresentation.IsExtension(DungeonManager.I))
            {
                // Authored targets such as fortress chests and training armor are not
                // monster HitZones. Ignore just that target; still block solid masonry.
                var surface = col.ClosestPoint(point);
                if (Holder == null || !FloorOneReach.CanTouch(reachWorld, PlayerRig.I, Holder.transform.position,
                        surface, worldTarget.transform, ref clearArm) ||
                    !FloorOneReach.SegmentClear(reachWorld, previousTip, surface, worldTarget.transform))
                    return;
            }
            _contactNow.Add(id);
            _cooldown[id] = Time.time;

            var h = new HitInfo
            {
                Tool = this, Type = Type, Velocity = TipVelocity, Speed = TipVelocity.magnitude,
                Point = point, BladeNormal = BladeNormal, Collider = col
            };
            LastHit = h; LastHitTime = Time.time;
            // Every monster reports its actual hit decision, including the dragon.
            var ordinary = target is HitZone ordinaryZone && ordinaryZone.Owner != null ? ordinaryZone.Owner : null;
            if (Holder != null && Tools.InDungeon && Rays.Blocked(Holder.transform.position, point, transform))
            {
                ordinary?.ReportHuntHit(h, "environment-blocked");
                return;
            }
            if (ordinary == null && !(target is Ingredient))
                InteractionFeedback.EmitTool(point, Holder, h.Speed < .9f || !DungeonToolCue.Active(Type));
            if (h.Speed >= .9f) DungeonToolCue.Play(Type, DungeonToolCue.Event.Impact, point, col);
            target.OnToolHit(h);
        }

        void TryCatchMushroom(Mushroom mushroom, Vector3 previousTip, Vector3 tip,
            Transform reachWorld, ref bool? clearArm)
        {
            var cap = mushroom.CaptureCap;
            if (mushroom.Dead || cap == null || !cap.enabled || (tip - previousTip).sqrMagnitude <= .000001f) return;

            var center = cap.transform.TransformPoint(cap.center);
            var normal = BladeNormal.normalized;
            float previousHeight = Vector3.Dot(previousTip - center, normal);
            float height = Vector3.Dot(tip - center, normal);
            if (normal.y <= 0f || previousHeight <= 0f || height > 0f)
            {
                if (TipVelocity.sqrMagnitude >= .25f && (normal.y <= 0f || TipVelocity.normalized.y >= -.5f))
                    mushroom.ReportNetDirection(TipVelocity, cap);
                else if (TipVelocity.sqrMagnitude >= .25f)
                    mushroom.TraceNet("no-plane-crossing", TipVelocity);
                return;
            }

            var opening = Vector3.Lerp(previousTip, tip, previousHeight / (previousHeight - height));
            var holder = Holder;
            bool floorOneBlocked = reachWorld != null &&
                (holder == null ||
                 !FloorOneReach.CanTouch(reachWorld, PlayerRig.I, holder.transform.position,
                     cap.ClosestPoint(opening), mushroom.transform, ref clearArm) ||
                 !FloorOneReach.SegmentClear(reachWorld, holder.transform.position, opening, mushroom.transform));
            if (floorOneBlocked ||
                (reachWorld != null && RuinsHandPresentation.IsExtension(DungeonManager.I) &&
                 !FloorOneReach.SegmentClear(reachWorld, previousTip, opening, mushroom.transform)) ||
                (holder != null && Tools.InDungeon && Rays.Blocked(holder.transform.position, opening, transform)))
            {
                mushroom.TraceNet("environment-blocked", TipVelocity);
                return;
            }
            bool compact = Tip.parent == transform && Mathf.Abs(Tip.localPosition.z - NetCenter) < .02f;
            // Keep the established circular profile on any legacy authored prefab
            // until its matching compact mesh and tip have both been validated.
            float legacyRadius = .48f * Mathf.Cos(Mathf.PI / 14f) - .011f;
            var clearRadii = compact ? NetClearRadii : Vector2.one * legacyRadius;
            bool fits = mushroom.DomeFitsOval(opening, transform, clearRadii);
            if (compact && fits && reachWorld != null)
            {
                // A legal rim-center ray is not enough near a thin wall or doorway:
                // also sweep the four real rim edges into the crossing plane.
                if (!NetRimClear(reachWorld, previousTip, opening, mushroom.transform))
                {
                    mushroom.TraceNet("rim-environment-blocked", TipVelocity);
                    return;
                }
            }
            var facingCap = cap.transform.TransformPoint(cap.center);
            if (mushroom.TryNetCatch(TipVelocity, fits, compact
                    ? loot => CapturedNetVisual.Show(mushroom, this, opening, facingCap, loot)
                    : null, this))
                DungeonToolCue.Play(Type, DungeonToolCue.Event.Impact, opening);
        }

        bool NetRimClear(Transform world, Vector3 from, Vector3 to, Transform ignore)
        {
            var a = transform.TransformVector(Vector3.right * (NetRimRadiusX + NetRimHalfWidth));
            var b = transform.TransformVector(Vector3.forward * (NetRimRadiusZ + NetRimHalfWidth));
            return FloorOneReach.SegmentClear(world, from+a, to+a, ignore) &&
                   FloorOneReach.SegmentClear(world, from-a, to-a, ignore) &&
                   FloorOneReach.SegmentClear(world, from+b, to+b, ignore) &&
                   FloorOneReach.SegmentClear(world, from-b, to-b, ignore) &&
                   FloorOneReach.SegmentClear(world, to-a, to+a, ignore) &&
                   FloorOneReach.SegmentClear(world, to-b, to+b, ignore);
        }

        /// <summary>Чистим кеш кулдаунов — иначе в нём копились бы id уже удалённых монстров.</summary>
        void PruneCooldowns()
        {
            _pruneAt = Time.time + 2f;
            if (_cooldown.Count == 0) return;
            var dead = new List<int>();
            foreach (var kv in _cooldown) if (Time.time - kv.Value > 1f) dead.Add(kv.Key);
            foreach (var k in dead) _cooldown.Remove(k);
        }
    }
}
