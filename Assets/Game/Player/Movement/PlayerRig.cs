using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Podz
{
    /// <summary>
    /// Игрок: XR (Quest 3 через OpenXR) или ПК-режим (WASD + мышь) для проверки без шлема.
    /// Камера никогда не двигается сама — только от головы игрока, стика или телепорта под затемнением.
    /// </summary>
    public class PlayerRig : MonoBehaviour
    {
        public static PlayerRig I;

        public const string PrefabResource = "Hunter/PlayableHunter";
        public const string AvatarResource = "Hunter/HunterAvatar";
        [field: SerializeField] public Camera Cam { get; private set; }
        [field: SerializeField] public Transform Offset { get; private set; }
        [field: SerializeField] public Transform Body { get; private set; }
        [field: SerializeField] public HandController Left { get; private set; }
        [field: SerializeField] public HandController Right { get; private set; }
        public PlayerHealth Health { get; private set; }
        [field: SerializeField] public HunterAvatar Avatar { get; private set; }
        [SerializeField] BackpackView _backpack;
        internal BackpackView AuthoredBackpack => _backpack != null &&
            _backpack.transform != Body && _backpack.transform.IsChildOf(Body) ? _backpack : null;
        [SerializeField, Tooltip("Порядок: лопатка, сачок, тесак, молоток, щит. VR-крепления на одежде настраиваются в HunterAvatar.")]
        Transform[] _toolHomes;
        [SerializeField, Min(.1f), Tooltip("Высота камеры сидя только на ПК. В VR положение задаёт гарнитура.")]
        float _desktopCrouchHeight = 1f;
        Vector3 _desktopCameraRest;
        float _desktopStandingHeight;
        Vector3 _desktopStandingCenter;
        public bool IsXR { get; private set; }
        public bool Crouched { get; private set; }
        public float Speed { get; private set; }
        public readonly Dictionary<ToolType, Tool> Tools = new Dictionary<ToolType, Tool>();
        KitchenToolRack _kitchenRack;

        public Vector3 HeadPos => Cam.transform.position;
        public Vector3 HeadForward => Cam.transform.forward;
        public Vector3 Feet => _cc.transform.position;
        internal CharacterController CollisionCapsule => _cc;
        internal bool HasValidHeadPose { get; private set; }

        public float MoveSpeed = 3f;
        [SerializeField] CharacterController _cc;
        float _yaw, _pitch, _vy;
        bool _deskCrouch, _modeSet, _seatedCalibrated;
        float _seatedNeutralHeight;
        VrRig _vrRig;
        bool _snapReady = true;
        Vector3 _lastHead;

        // A separate capsule can collide during room-scale movement without moving the tracked origin.
        const float FallLimit = 3f;
        const float StepProbe = .45f;
        readonly RaycastHit[] _surfaceHits = new RaycastHit[16];
        readonly Collider[] _overlaps = new Collider[16];
        Vector3 _spawnFeet, _safeFeet;
        Transform _safeWorld;
        bool _hasSafeFeet, _recoveryAttempted;
        float _nextSafeSample, _wallFade;

        public static PlayerRig Create(Vector3 pos, float yaw)
        {
            var asset = Resources.Load<GameObject>(PrefabResource);
            var template = asset != null ? asset.GetComponent<PlayerRig>() : null;
            var rotation = Quaternion.Euler(0, yaw, 0);
            PlayerRig rig;
            if (template != null && template.HasAuthoredRig)
            {
                rig = Instantiate(template, pos, rotation);
                rig.name = "PlayerRig";
            }
            else
            {
                Debug.LogWarning("[PlayerRig] Не найден рабочий префаб Hunter/PlayableHunter. Используются прежние настройки игрока.");
                var go = new GameObject("PlayerRig");
                go.transform.SetPositionAndRotation(pos, rotation);
                rig = go.AddComponent<PlayerRig>();
                rig.BuildFallbackHierarchy();
            }
            rig._yaw = yaw;
            rig.BindRuntime();
            return rig;
        }

        // Check the core hierarchy, not the optional art and equipment nodes.
        public bool HasAuthoredRig =>
            gameObject.activeSelf && _cc != null && Own(_cc.transform) &&
            Own(Body) && Own(Offset) && Cam != null && Cam.transform != Offset &&
            Cam.transform.IsChildOf(Offset) && Cam.GetComponent<AudioListener>() != null &&
            Left != null && Right != null && Left != Right && Own(Left.transform) && Own(Right.transform);

        bool Own(Transform part) => part != null && part != transform && part.IsChildOf(transform);

        void BuildFallbackHierarchy()
        {
            var collisionBody = new GameObject("PlayerCollisionBody").transform;
            collisionBody.SetParent(transform, false);
            _cc = collisionBody.gameObject.AddComponent<CharacterController>();
            _cc.height = 1.7f; _cc.radius = 0.25f; _cc.center = new Vector3(0, 0.85f, 0);
            _cc.stepOffset = 0.3f; _cc.skinWidth = 0.02f;

            Offset = new GameObject("CameraOffset").transform;
            Offset.SetParent(transform, false);
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(Offset, false);
            camGo.transform.localPosition = new Vector3(0, 1.6f, 0);
            Cam = camGo.AddComponent<Camera>();
            Cam.nearClipPlane = 0.03f;
            Cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();

            Body = new GameObject("Body").transform;
            Body.SetParent(transform, false);
        }

        void BindRuntime()
        {
            I = this;
            _spawnFeet = Feet;
            _desktopCameraRest = Cam.transform.localPosition;
            _desktopStandingHeight = _cc.height;
            _desktopStandingCenter = _cc.center;

            if (Avatar == null || !Own(Avatar.transform))
            {
                var asset = Resources.Load<GameObject>(AvatarResource);
                var visual = asset != null ? asset.GetComponent<HunterAvatar>() : null;
                if (visual != null) Avatar = Instantiate(visual, transform);
            }
            if (Avatar != null && !Avatar.HasPoseBindings)
            {
                Debug.LogWarning("[PlayerRig] В модели охотника отсутствует обязательный сустав. Проверьте ссылки в HunterAvatar.", Avatar);
                Avatar.gameObject.SetActive(false);
                Avatar = null;
            }

            Health = gameObject.AddComponent<PlayerHealth>();
            Health.Init(this);
            if (Left == null) Left = HandController.Create(this, true); else Left.BindRig(this, true);
            if (Right == null) Right = HandController.Create(this, false); else Right.BindRig(this, false);
            if (Avatar != null) Avatar.Bind(this);
            if (Kitchen.I != null) _kitchenRack = KitchenToolRack.Equip(this, Kitchen.I.ToolRack);
            Application.onBeforeRender += OnBeforeRender;
        }

        void OnDestroy()
        {
            Application.onBeforeRender -= OnBeforeRender;
            if (I == this) I = null;
        }

        // ---------- инструменты и кобуры ----------
        public Tool GiveTool(ToolType t)
        {
            if (Tools.TryGetValue(t, out var existing)) return existing;
            int index = (int)t;
            var holster = _toolHomes != null && index >= 0 && index < _toolHomes.Length ? _toolHomes[index] : null;
            if (holster == null || holster == Body || !holster.IsChildOf(Body))
            {
                holster = new GameObject("Holster_" + t).transform;
                holster.SetParent(Body, false);
                holster.SetLocalPositionAndRotation(DefaultToolHome(t), Quaternion.Euler(90, 0, 0));
                Prim.Cube("Mount", holster, new Vector3(0,0,.06f), new Vector3(.08f,.06f,.04f), Podz.Tools.ColorOf(t)*.5f, false);
            }
            var tool = Tool.Create(t, holster);
            Tools[t] = tool;
            _kitchenRack?.RegisterPurchase(tool);
            return tool;
        }

        public static Vector3 DefaultToolHome(ToolType type) => type switch
        {
            ToolType.Spatula => new Vector3(-.22f, .95f, .05f),
            ToolType.Net => new Vector3(-.32f, 1.50f, -.30f),
            ToolType.Cleaver => new Vector3(.22f, .95f, .05f),
            ToolType.Hammer => new Vector3(0, .90f, -.20f),
            _ => new Vector3(-.28f, 1.15f, -.12f),
        };

        public bool Has(ToolType t) => Tools.ContainsKey(t);

        public bool ShieldRaisedTowards(Vector3 source)
        {
            if (!Tools.TryGetValue(ToolType.Shield, out var s) || s.Holder == null || !s.Holder.CurrentTrackingAvailable) return false;
            if (DungeonManager.I is { Level: 4 } dungeon && RuinsHandPresentation.IsExtension(dungeon) &&
                !s.Holder.RuinsContactAllowed(s.transform.position, s.transform))
                return false;
            var toSrc = (source - s.transform.position).normalized;
            if (Vector3.Dot(s.transform.forward, toSrc) <= 0.55f) return false;
            // Keep the legacy/fallback shield's orientation rule. The authored compact
            // bowl needs real line coverage; a root-center distance alone overprotects.
            if (s.transform.Find("ApprovedToolArt") == null ||
                !s.TryGetComponent<BoxCollider>(out var bowl) ||
                bowl.size.x < .40f || bowl.size.x > .51f)
                return true;
            var a = s.transform.InverseTransformPoint(source);
            var b = s.transform.InverseTransformPoint(HeadPos);
            float dz = b.z - a.z;
            if (Mathf.Abs(dz) < .0001f) return false;
            float t = (bowl.center.z - a.z) / dz;
            if (t < 0f || t > 1f) return false;
            var crossing = Vector3.LerpUnclamped(a, b, t) - bowl.center;
            float vrMargin = IsXR ? .025f : 0f;
            float x = crossing.x / (bowl.size.x * .5f + vrMargin);
            float y = crossing.y / (bowl.size.y * .5f + vrMargin);
            return x*x + y*y <= 1f;
        }

        // ---------- цикл ----------
        bool _rightMenuNeedsNeutral, _leftMenuNeedsNeutral;
        void Update()
        {
            bool xr = XRIn.Active;
            if (xr != IsXR || !_modeSet)
            {
                IsXR = xr; _modeSet = true;
                Left.SetMode(xr); Right.SetMode(xr);
                if (xr) { XRIn.SetFloorOrigin(); _vrRig = VrRig.Attach(this); Capture(false); }
                else
                {
                    VrRig.Detach(this);
                    _cc.height=_desktopStandingHeight; _cc.center=_desktopStandingCenter;
                    _vrRig = null;
                    if (_cc.transform.localPosition.sqrMagnitude > .0001f)
                        PlaceBody(Feet);
                    Capture(true);
                }
            }

            GameMenu.PollInputTransition(this);
            if (IsXR) UpdateXRHead(); else UpdateDesktopLook();
            bool seatedMode=IsXR && Podz.Tools.InDungeon && ToolRules.BeltSeated;
            if(!seatedMode)_seatedCalibrated=false;
            else if(!_seatedCalibrated&&HasValidHeadPose)
            {_seatedNeutralHeight=Cam.transform.localPosition.y;_seatedCalibrated=true;}
            Crouched=IsXR?Cam.transform.localPosition.y<(seatedMode&&_seatedCalibrated?Mathf.Max(.45f,_seatedNeutralHeight-.24f):1.2f):_deskCrouch;
            if(IsXR)
            {
                if(GameMenu.Blocking||DTime.Paused||TavernMerchantMenu.IsOpen) _rightMenuNeedsNeutral=true;
                if(DTime.Paused||GameMenu.InputTransition||TavernMerchantMenu.IsOpen) _leftMenuNeedsNeutral=true;
            }
            if (!DTime.Paused && !GameMenu.InputTransition) Move();
            UpdateWallFade();
            Body.position = Feet;
            Body.rotation = Quaternion.Euler(0, Cam.transform.eulerAngles.y, 0);

            var h = HeadPos; h.y = 0;
            float inst = Time.deltaTime > 0 ? (h - _lastHead).magnitude / Time.deltaTime : 0;
            Speed = Mathf.Lerp(Speed, Mathf.Min(inst, 10f), 0.2f);
            _lastHead = h;
        }

        void OnBeforeRender()
        {
            if (!IsXR) return;
            UpdateXRHead();
            Left.UpdatePose();
            Right.UpdatePose();
            if (RuinsHandPresentation.World == null) return;
            if (Avatar != null) Avatar.RefreshRuinsHandsForRender();
            else { Left.RefreshRuinsFallback(); Right.RefreshRuinsFallback(); }
        }

        void UpdateXRHead()
        {
            HasValidHeadPose = _vrRig != null && _vrRig.RefreshHeadPose();
        }

        void UpdateDesktopLook()
        {
            if (GameMenu.Blocking || DebugOverlay.ClaimsDesktopClick || TavernMerchantMenu.IsOpen) return;
            if (DIn.Down(Key.Escape)) Capture(false);
            else if (!MouseCaptured && (DIn.LMB || DIn.RMB))
            {
                _captureClickFrame = Time.frameCount; // This click locks the cursor; it is not an attack.
                Capture(true);
            }
            if (MouseCaptured && Health.MoveMultiplier > 0)
            {
                var d = DIn.MouseDelta * 0.12f;
                _yaw += d.x;
                _pitch = Mathf.Clamp(_pitch - d.y, -85f, 85f);
            }
            if (DIn.Down(Key.C) || DIn.Down(Key.LeftCtrl))
            {
                if (Podz.Tools.InDungeon && _deskCrouch && !CanStandDesktop())
                    Hints.Show("Над головой препятствие", HintPri.Error,1.5f);
                else { _deskCrouch=!_deskCrouch; CrouchToggles++; Hints.Show(_deskCrouch ? $"Присел. {Podz.Tools.CrouchKey}: встать." : "Встал", HintPri.Action,1.5f); }
            }
            if (Podz.Tools.InDungeon)
            {
                float height=_deskCrouch?Mathf.Max(_cc.radius*2+.04f,_desktopCrouchHeight+.10f):_desktopStandingHeight;
                if(Mathf.Abs(_cc.height-height)>.001f)
                { _cc.height=height; _cc.center=_desktopStandingCenter+Vector3.up*((height-_desktopStandingHeight)*.5f); }
            } else if(Mathf.Abs(_cc.height-_desktopStandingHeight)>.001f)
            { _cc.height=_desktopStandingHeight; _cc.center=_desktopStandingCenter; }
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            var rest = _desktopCameraRest;
            if (_deskCrouch) rest.y = _desktopCrouchHeight;
            Cam.transform.localPosition = rest;
            Cam.transform.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        internal void PlayFootstep(Vector3 sole,float speed)
        {
            if(!Podz.Tools.InDungeon || DTime.Paused || speed<.15f || !_cc.enabled || !_cc.isGrounded&&_vy<-.9f)return;
            Vector3 probe=new Vector3(sole.x,Feet.y+.2f,sole.z);
            if(!FindFloor(probe,.57f,out var floor))return;
            var surface=floor.collider.GetComponent<Renderer>();
            if(surface==null)surface=floor.collider.GetComponentInParent<Renderer>();
            var material=surface!=null?surface.sharedMaterial:null;
            string name=(floor.collider.name+" "+(material!=null?material.name:"")).ToLowerInvariant();
            int type=name.Contains("wood")||name.Contains("plank")||name.Contains("timber")?2:
                name.Contains("soil")||name.Contains("earth")||name.Contains("moss")||name.Contains("grass")||name.Contains("mud")||name.Contains("sand")?1:0;
            DungeonFoley.Step(floor.point+Vector3.up*.03f,type,speed);
        }

        bool CanStandDesktop()
        {
            float r=Mathf.Max(.06f,_cc.radius-_cc.skinWidth);
            Vector3 currentTop=Feet+_cc.center+Vector3.up*Mathf.Max(0,_cc.height*.5f-r);
            Vector3 desiredTop=Feet+_desktopStandingCenter+Vector3.up*Mathf.Max(0,_desktopStandingHeight*.5f-r);
            int count=Physics.OverlapCapsuleNonAlloc(currentTop,desiredTop,r,_overlaps,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            if(count>=_overlaps.Length)return false;
            for(int i=0;i<count;i++)if(IsWorldCollider(_overlaps[i]))return false;
            return true;
        }

        // Visual sole placement only. Do not move the gameplay capsule or tracked HMD.
        internal Vector3 ProjectFootSupport(Vector3 candidate, float soleOffset)
        {
            if(!IsXR || !Podz.Tools.InDungeon)return candidate;
            var feet=Feet;
            Vector3 probe=new Vector3(candidate.x,feet.y+.24f,candidate.z);
            if(FindFloor(probe,.58f,out var floor) && Mathf.Abs(floor.point.y-feet.y)<=.36f)
                candidate.y=floor.point.y+soleOffset;
            return candidate;
        }

        void Move()
        {
            if (Health.IsDead || !_cc.enabled || DebugOverlay.DesktopMenuOpen || (Fader.I != null && Fader.I.Busy)) return;
            Vector2 input;
            bool leftTracked = !IsXR || (HasValidHeadPose && XRIn.Pose(XRNode.LeftHand, out _, out _));
            if (IsXR)
            {
                if(!leftTracked) _leftMenuNeedsNeutral=true;
                input=leftTracked ? XRIn.Stick(XRNode.LeftHand) : Vector2.zero;
            }
            else
            {
                input.x = (DIn.Held(Key.D) ? 1 : 0) - (DIn.Held(Key.A) ? 1 : 0);
                input.y = (DIn.Held(Key.W) ? 1 : 0) - (DIn.Held(Key.S) ? 1 : 0);
            }
            if(IsXR && _leftMenuNeedsNeutral)
            {
                if(leftTracked && input.magnitude<.15f)_leftMenuNeedsNeutral=false;
                else input=Vector2.zero;
            }
            if (input.magnitude < 0.15f) input = Vector2.zero;

            var fwd = Cam.transform.forward; fwd.y = 0; fwd.Normalize();
            var right = Cam.transform.right; right.y = 0; right.Normalize();
            var v = fwd * input.y + right * input.x;
            if (v.sqrMagnitude > 1) v.Normalize();
            v *= MoveSpeed * Health.MoveMultiplier * (Crouched ? 0.6f : 1f);

            if (_cc.isGrounded && _vy < 0) _vy = -1f;
            _vy -= 9.81f * Time.deltaTime;

            if (IsXR)
            {
                float height = Mathf.Clamp(HeadPos.y - Feet.y, .9f, 1.85f);
                _cc.height = height;
                _cc.center = new Vector3(0, height * .5f + _cc.skinWidth, 0);
                if (HasValidHeadPose) MoveRoomScale();
                bool turnTracked = HasValidHeadPose && XRIn.Pose(XRNode.RightHand, out _, out _);
                Vector2 turnAxis=turnTracked?XRIn.Stick(XRNode.RightHand):Vector2.zero;
                bool menuOwnsTurn=GameMenu.Blocking||DTime.Paused||TavernMerchantMenu.IsOpen;
                if(menuOwnsTurn||!turnTracked){_rightMenuNeedsNeutral=true;_snapReady=false;}
                if(_rightMenuNeedsNeutral&&!menuOwnsTurn&&turnTracked&&turnAxis.magnitude<.30f){_rightMenuNeedsNeutral=false;_snapReady=true;}
                var rs = turnTracked && !menuOwnsTurn && !_rightMenuNeedsNeutral ? turnAxis.x : 0f;
                if (!turnTracked || menuOwnsTurn || _rightMenuNeedsNeutral) _snapReady = false;
                else if (XRIn.SmoothTurn)
                {
                    if (Mathf.Abs(rs) >= 0.15f)
                        TurnAroundHead(rs * 90f * Time.deltaTime);
                }
                else if (Mathf.Abs(rs) < 0.3f) _snapReady = true;
                else if (_snapReady && Mathf.Abs(rs) > 0.7f)
                {
                    _snapReady = false;
                    TurnAroundHead(Mathf.Sign(rs) * 30f);
                }
            }
            MoveOrigin(v * Time.deltaTime + Vector3.up * (_vy * Time.deltaTime));
            CheckRecovery();
        }

        Vector3 LimitMonsterStep(Vector3 feet, Vector3 delta)
        {
            if (delta.x * delta.x + delta.z * delta.z < 1e-10f) return delta;
            var monsters = MonsterRegistry.Alive;
            float radius = _cc.radius, height = _cc.height;
            // First preserve sliding around a single contact. If that introduced
            // another contact, only shorten XZ; this cannot break an earlier limit.
            for (int pass = 0; pass < 2; pass++)
            {
                bool clipped = false;
                for (int i = 0; i < monsters.Count; i++)
                {
                    var m = monsters[i];
                    if (m != null && m.LimitBodyStep(feet, radius, height, ref delta, pass != 0)) clipped = true;
                }
                if (!clipped) break;
            }
            return delta;
        }

        CollisionFlags MoveWithBodies(Vector3 before, Vector3 delta)
        {
            var requested = LimitMonsterStep(before, delta);
            var flags = _cc.Move(requested);
            var actual = Feet - before;
            // Unity may redirect a step when sliding along a wall. Check that
            // redirected segment too; leave head pose and normal movement alone.
            if (!DifferentHorizontal(requested, actual)) return flags;
            var safe = LimitMonsterStep(before, actual);
            if (!DifferentHorizontal(safe, actual)) return flags;
            _cc.transform.position = before;
            Physics.SyncTransforms();
            flags = _cc.Move(new Vector3(safe.x, delta.y, safe.z));
            actual = Feet - before;
            if (!DifferentHorizontal(LimitMonsterStep(before, actual), actual)) return flags;

            // Two opposing contacts left no safe horizontal movement this frame.
            _cc.transform.position = before;
            Physics.SyncTransforms();
            return _cc.Move(Vector3.up * delta.y);
        }

        static bool DifferentHorizontal(Vector3 a, Vector3 b)
        {
            float x = a.x - b.x, z = a.z - b.z;
            return x * x + z * z > .002f * .002f;
        }

        void MoveRoomScale()
        {
            var before = Feet;
            var delta = HeadPos - before;
            delta.y = 0;
            if (delta.sqrMagnitude < .000001f) return;
            bool supported = _cc.isGrounded || (_vy <= 0f && FindFloor(before, .10f, out _));
            MoveWithBodies(before, delta);
            if (supported && !FindFloor(Feet, StepProbe, out _))
            {
                _cc.transform.position = before;
                // The next Move must start from the restored capsule, not the rejected position.
                Physics.SyncTransforms();
            }
        }

        void TurnAroundHead(float angle)
        {
            var feet = Feet;
            transform.RotateAround(HeadPos, Vector3.up, angle);
            _cc.transform.position = feet;
        }

        void MoveOrigin(Vector3 delta)
        {
            var before = Feet;
            var flags = MoveWithBodies(before, delta);
            var after = Feet;
            var displacement = after - before;
            // A horizontal room-scale Move can step the child capsule up before this Move.
            // Match the resulting floor in Y, but never add tracked X/Z offsets or edit the HMD.
            if (IsXR) displacement.y = after.y - transform.position.y;
            transform.position += displacement;
            _cc.transform.position = after;
            if ((flags & CollisionFlags.Above) != 0 && _vy > 0) _vy = 0;
            if (IsXR) VrMotionDiagnostics.CheckRootMotion(this, delta, displacement);
        }

        void UpdateWallFade()
        {
            if (Fader.I == null) return;
            if (Health.IsDead)
            {
                _wallFade = 0;
                Fader.I.SetObstruction(0);
                return;
            }
            float target = 0;
            if (IsXR)
            {
                var delta = HeadPos - Feet;
                delta.y = 0;
                target = Mathf.InverseLerp(.035f, .20f, delta.magnitude);
                // An XR device can start with a zero pose on the floor plane.
                // Keep the lateral obstruction test, but do not black out on that floor contact.
                if (HeadPos.y - Feet.y > .12f)
                {
                    int count = Physics.OverlapSphereNonAlloc(HeadPos, .12f, _overlaps,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                    for (int i = 0; i < count; i++)
                        if (IsWorldCollider(_overlaps[i])) { target = 1; break; }
                    // A real headset may lean beyond the stopped body. Respect its
                    // pose and use the same gradual obstruction fade as for walls.
                    var monsters = MonsterRegistry.Alive;
                    for (int i = 0; target < 1f && i < monsters.Count; i++)
                        if (monsters[i] != null && monsters[i].ObstructsTrackedHead(HeadPos)) target = 1f;
                }
            }
            _wallFade = Mathf.MoveTowards(_wallFade, target, Time.unscaledDeltaTime * (target > _wallFade ? 12f : 5f));
            Fader.I.SetObstruction(_wallFade);
        }

        bool IsWorldCollider(Collider col) => col != null && !col.transform.IsChildOf(transform) &&
            (!IsXR || col.GetComponentInParent<DungeonLoot>() == null);

        bool FindFloor(Vector3 feet, float depth, out RaycastHit floor)
        {
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * .12f, Vector3.down, _surfaceHits,
                depth + .12f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            floor = default;
            float nearest = float.PositiveInfinity;
            var dungeon = DungeonManager.I;
            var world = dungeon != null && dungeon.InDungeon ? dungeon.WorldRoot : null;
            for (int i = 0; i < count; i++)
            {
                var hit = _surfaceHits[i];
                if (!IsWorldCollider(hit.collider) || MonsterCache.TryGetMonster(hit.collider, out _) ||
                    hit.normal.y < .65f || hit.distance >= nearest ||
                    (world != null && !hit.collider.transform.IsChildOf(world))) continue;
                nearest = hit.distance;
                floor = hit;
            }
            return floor.collider != null;
        }

        bool SafeLanding(Vector3 near, out Vector3 feet, out Collider floorCollider)
        {
            feet = near;
            floorCollider = null;
            if (!FindFloor(near, StepProbe, out var floor)) return false;
            feet.y = floor.point.y + .025f;
            float support = _cc.radius * .72f;
            if (!FindFloor(feet + Vector3.right * support, .16f, out _) ||
                !FindFloor(feet - Vector3.right * support, .16f, out _) ||
                !FindFloor(feet + Vector3.forward * support, .16f, out _) ||
                !FindFloor(feet - Vector3.forward * support, .16f, out _)) return false;
            float clearance = _cc.radius + .01f;
            int count = Physics.OverlapCapsuleNonAlloc(feet + Vector3.up * (clearance + .035f),
                feet + Vector3.up * (Mathf.Max(_cc.height, 1.75f) - clearance), clearance,
                _overlaps, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == _overlaps.Length) return false;
            for (int i = 0; i < count; i++)
                if (IsWorldCollider(_overlaps[i])) return false;
            var monsters = MonsterRegistry.Alive;
            for (int i = 0; i < monsters.Count; ++i)
                if (monsters[i] != null && monsters[i].OverlapsGroundBody(feet, clearance, Mathf.Max(_cc.height, 1.75f)))
                    return false;

            floorCollider = floor.collider;
            return true;
        }

        void CheckRecovery()
        {
            if (Health.HP <= 0f || Fader.I == null) return;
            var dungeon = DungeonManager.I;
            var world = dungeon != null && dungeon.InDungeon ? dungeon.WorldRoot : null;
            int level = world == null ? 0 : dungeon.Level;

            if (_cc.isGrounded && Time.unscaledTime >= _nextSafeSample)
            {
                _nextSafeSample = Time.unscaledTime + .12f;
                if (SafeLanding(Feet, out var safe, out _))
                {
                    _safeFeet = safe;
                    _safeWorld = world;
                    _hasSafeFeet = true;
                    _recoveryAttempted = false;
                }
            }

            if (_recoveryAttempted || Feet.y >= _spawnFeet.y - FallLimit) return;
            _recoveryAttempted = true;
            var fall = Feet;
            bool grounded = _cc.isGrounded;
            VrMotionDiagnostics.Record(this, "recovery-start", $"feet={fall:F3} grounded={grounded}");
            Fader.I.Run(() =>
            {
                Vector3 target = default;
                Collider floor = null;
                if (Health.HP <= 0f) return;
                bool latest = _hasSafeFeet && _safeWorld == world &&
                    SafeLanding(_safeFeet, out target, out floor);
                if (!latest && !TrySpawnLanding(out target, out floor))
                {
                    VrMotionDiagnostics.Record(this, "recovery-no-landing");
                    Debug.LogWarning($"[VR safety] No valid landing. Floor={level}, feet={fall:F3}, grounded={grounded}.");
                    return;
                }
                PlaceBody(target);
                VrMotionDiagnostics.Record(this, "recovery-complete", $"ground={floor.name} checkpoint={latest}");
                Debug.Log($"[VR safety] Floor={level}, feet={fall:F3}, grounded={grounded}, restored={target:F3}, collider={floor.name}, checkpoint={latest}.");
            }, () =>
            {
                // The normal death handler already applied its rules, but could not start a second fade.
                if (level > 0 && level < 4 && Health.IsDead && DragonAdventure.I?.DeathOpen != true && dungeon != null && dungeon.WorldRoot == world)
                    dungeon.Exit(true);
            });
        }

        bool TrySpawnLanding(out Vector3 target, out Collider floor)
        {
            if (SafeLanding(_spawnFeet, out target, out floor)) return true;
            // Keep the search close to the portal's authored arrival, even if the exact point is obstructed.
            for (int i = 0; i < 8; i++)
            {
                var offset = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward;
                if (SafeLanding(_spawnFeet + offset * .55f, out target, out floor)) return true;
            }
            return false;
        }

        void PlaceBody(Vector3 feet)
        {
            var oldRoot = transform.position;
            _cc.enabled = false;
            var trackingOffset = IsXR ? HeadPos - transform.position : Vector3.zero;
            trackingOffset.y = 0;
            transform.position = feet - trackingOffset;
            _cc.transform.position = feet;
            _vy = 0;
            _cc.enabled = true;
            if (Left.Held is DungeonLoot leftLoot) leftLoot.RefreshPlayerCollision();
            if (Right.Held is DungeonLoot rightLoot) rightLoot.RefreshPlayerCollision();
            foreach (var tool in Tools.Values) tool.ResetHitTracking();
            Physics.SyncTransforms();
            _lastHead = HeadPos;
            _lastHead.y = 0;
            Speed = 0;
            VrMotionDiagnostics.Record(this, "place-body", $"from={oldRoot:F3} target={feet:F3}");
        }

        /// <summary>Перенос игрока (вызывать только в темноте Fader).</summary>
        /// <summary>Повернуть взгляд (ПК): yaw — тело, pitch — камера (вниз положительный).</summary>
        public void SetLook(float yaw, float pitch)
        {
            _yaw = yaw; _pitch = Mathf.Clamp(pitch, -85f, 85f);
            transform.rotation = Quaternion.Euler(0, _yaw, 0);
            if (!IsXR) Cam.transform.localRotation = Quaternion.Euler(_pitch, 0, 0);
        }

        /// <summary>Посмотреть на точку.</summary>
        public void LookAt(Vector3 point)
        {
            var d = point - HeadPos;
            var flat = new Vector3(d.x, 0, d.z);
            float yaw = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat).eulerAngles.y : _yaw;
            float pitch = -Mathf.Atan2(d.y, flat.magnitude) * Mathf.Rad2Deg;
            SetLook(yaw, pitch);
        }

        /// <summary>Встать в точку и посмотреть на цель (руки не отпускаются, если keepHands).</summary>
        public void StandLook(Vector3 feet, Vector3 lookAt, bool keepHands = true)
        {
            PlaceBody(feet);
            LookAt(lookAt);
        }

        /// <summary>Шаг персонажем с учётом стен (для автотеста — как WASD).</summary>
        public void DebugWalk(Vector3 delta) { if (_cc.enabled) MoveOrigin(delta); }

        public void SetCrouch(bool on) { _deskCrouch = on; }

        // ---------- захват мыши (исправление 6) ----------
        bool _wantLock;
        int _captureClickFrame = -1;
        internal bool HuntMouseAvailable => MouseCaptured && _captureClickFrame != Time.frameCount && !DIn.Down(Key.Escape);
        /// <summary>Сколько раз игра захватывала мышь и сколько раз переключался присед (для автотеста).</summary>
        public static int LockRequests, CrouchToggles;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMouseStatics() { LockRequests = 0; CrouchToggles = 0; }

        /// <summary>Мышь управляет камерой (курсор захвачен). В пакетном режиме (автотест) курсора нет — берём запрошенное состояние.</summary>
        public bool MouseCaptured => !IsXR && (Application.isBatchMode ? _wantLock : Cursor.lockState == CursorLockMode.Locked);

        public void Capture(bool on)
        {
            _wantLock = on;
            Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
            if (on) LockRequests++;
        }

        // окно потеряло фокус (Alt+Tab) — ОС отпускает курсор; вернуться — щелчком (появится подсказка)
        void OnApplicationFocus(bool focus) { if (!focus) _wantLock = false; }

        public void Teleport(Vector3 feet, float yaw)
        {
            BackpackView.ClosePanel(); DungeonSettings.ClosePanel();
            Left.ForceRelease(); Right.ForceRelease();
            _kitchenRack?.SyncRoom(); // destination is known now; do not wait a frame to rebind equipment
            _yaw = yaw; _pitch = 0;
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            _spawnFeet = feet;
            _hasSafeFeet = false;
            _safeWorld = null;
            _recoveryAttempted = false;
            _nextSafeSample = 0;
            Physics.SyncTransforms();
            // Fall back to the authored portal position if no nearby capsule-sized floor can be verified.
            if (TrySpawnLanding(out var arrival, out _)) feet = arrival;
            else Debug.LogWarning($"[VR safety] Portal arrival not validated at {feet:F3}.");
            PlaceBody(feet);
        }
    }
}
