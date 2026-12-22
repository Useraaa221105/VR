using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using InputDevice = UnityEngine.XR.InputDevice;
using CommonUsages = UnityEngine.XR.CommonUsages;

namespace Podz
{
    /// <summary>
    /// Рука игрока. XR: grip — взять (инструмент из кобуры / предмет / часть монстра), курок — нажать кнопку.
    /// ПК: 1–7 инструменты, ЛКМ — удар сверху, ПКМ — горизонтальный срез, F/СКМ — тычок, E — взять/нажать, Q — бросить/тянуть.
    /// </summary>
    public class HandController : MonoBehaviour
    {
        public bool IsLeft { get; private set; }
        public XRNode Node { get; private set; }
        public IGrabbable Held { get; private set; }
        public Tool HeldTool => Held as Tool;
        public Vector3 Velocity { get; private set; }
        public bool Swinging { get; private set; }

        PlayerRig _rig;
        [SerializeField] Renderer _vis;
        Vector3 _fallbackHandLocal;
        bool _fallbackOverride, _fallbackWasHidden;
        Edge _grip, _trig, _sec;
        Transform _equipmentCue;
        TextMesh _equipmentCueText;
        const float EquipReach = .25f;
        const float EquipSeparation = .045f;
        // ---- пункт 5: эликсир в руке (ПК: 6 в подземелье, ЛКМ — выпить; VR: B на правом контроллере) ----
        public bool ElixirOut { get; private set; }
        GameObject _elixirVis;
        static bool InDungeonNow => DungeonManager.I != null && DungeonManager.I.InDungeon;
        bool _xr;
        Vector3 _deskRest;
        Coroutine _desktopSwing;
        Tool _swingTool;
        DragonFinisher _desktopFinisher;
        bool _swingInDungeon;
        readonly Vector3[] _pos = new Vector3[8];
        readonly float[] _t = new float[8];
        int _i;
        static readonly Collider[] _cols = new Collider[24];

        public static HandController Create(PlayerRig rig, bool left)
        {
            var go = new GameObject(left ? "LeftHand" : "RightHand");
            var h = go.AddComponent<HandController>();
            h.BindRig(rig, left);
            return h;
        }

        internal void BindRig(PlayerRig rig, bool left)
        {
            _rig = rig;
            IsLeft = left;
            Node = left ? XRNode.LeftHand : XRNode.RightHand;
            if (_vis == null && rig.Avatar == null)
                _vis = Prim.Cube("HandVis", transform, Vector3.zero, new Vector3(0.07f, 0.04f, 0.1f),
                                new Color(0.95f, 0.78f, 0.62f), false).GetComponent<Renderer>();
            if (_vis != null)
            {
                _fallbackHandLocal = _vis.transform.localPosition;
                _vis.enabled = false;
            }
        }

        public void SetMode(bool xr)
        {
            if (_xr != xr && Held != null) KitchenBoard.ReleaseForModeChange(this);
            CancelHuntSwing();
            _xr = xr;
            if (xr)
            {
                transform.SetParent(_rig.Offset, false);
            }
            else
            {
                _validTrackedPose = false;
                _untrackedGrip = false;
                transform.SetParent(_rig.Cam.transform, false);
                _deskRest = IsLeft ? new Vector3(-0.24f, -0.26f, 0.42f) : new Vector3(0.22f, -0.25f, 0.4f);
                transform.localPosition = _deskRest;
                transform.localRotation = Quaternion.identity;
            }
            if (_vis != null) _vis.enabled = xr && _rig.Avatar == null;
            if (!xr && _equipmentCue != null) _equipmentCue.gameObject.SetActive(false);
        }

        bool _validTrackedPose, _untrackedGrip;
        internal bool TrackingAvailable => !_xr || _validTrackedPose;

        public void UpdatePose()
        {
            if (!_xr) return;
            bool valid = XRIn.Pose(Node, out var p, out var r);
            if (valid) transform.SetLocalPositionAndRotation(p, r);
            if (_validTrackedPose == valid) return;

            _validTrackedPose = valid;
            for (int i = 0; i < _pos.Length; i++)
            {
                _pos[i] = transform.position;
                _t[i] = Time.time;
            }
            Velocity = Vector3.zero;
            HeldTool?.ResetHitTracking();
            VrMotionDiagnostics.Item(_rig, valid ? "hand-tracking-valid" : "hand-tracking-invalid", this, Held);
        }

        void Update()
        {
            if (_xr) { UpdatePose(); XRUpdate(); }
            else if (!IsLeft) DesktopUpdate();
            if (TrackingAvailable) TrackVelocity();
        }

        void LateUpdate()
        {
            if (_rig != null && _rig.Avatar == null) RefreshRuinsFallback();
        }

        internal void RefreshRuinsFallback()
        {
            var world = _xr ? RuinsHandPresentation.World : null;
            var tool = HeldTool;
            if (world == null)
            {
                if (_fallbackOverride && _vis != null)
                {
                    if (_vis.transform != transform) _vis.transform.localPosition = _fallbackHandLocal;
                    _vis.forceRenderingOff = _fallbackWasHidden;
                }
                _fallbackOverride = false;
                return;
            }
            var okay = RuinsHandPresentation.Resolve(world, _rig, transform.position, transform.rotation,
                tool, null, Quaternion.identity, out var offset);
            if (_vis != null)
            {
                if (!_fallbackOverride) _fallbackWasHidden = _vis.forceRenderingOff;
                _fallbackOverride = true;
                if (_vis.transform != transform)
                    _vis.transform.localPosition = _fallbackHandLocal + transform.InverseTransformVector(offset);
                _vis.forceRenderingOff = _fallbackWasHidden || !okay ||
                    (_vis.transform == transform && offset.sqrMagnitude > .000001f);
            }
            tool?.SetRuinsPresentation(offset, okay);
        }

        void OnDisable() => CancelHuntSwing();

        void TrackVelocity()
        {
            _i = (_i + 1) % _pos.Length;
            _pos[_i] = transform.position;
            _t[_i] = Time.time;
            int oldest = (_i + 1) % _pos.Length;
            float dt = _t[_i] - _t[oldest];
            Velocity = dt > 0.0001f ? (_pos[_i] - _pos[oldest]) / dt : Vector3.zero;
        }

        // ================= XR =================
        void XRUpdate()
        {
            bool grip = XRIn.Grip(Node) > 0.6f;
            if (!TrackingAvailable)
            {
                if (grip && !_untrackedGrip)
                    VrMotionDiagnostics.Item(_rig, "grip-denied", this, Held, reason: "tracking-invalid");
                _untrackedGrip = grip;
                return;
            }
            _untrackedGrip = false;
            _grip.Update(grip);
            _trig.Update(XRIn.Trigger(Node) > 0.6f);
            if (_rig.Health.IsDead || DragonAdventure.I?.DeathOpen == true)
            {
                if (_trig.Down) DragonAdventure.I?.ChooseDeathAction(IsLeft);
                return;
            }
            if (_grip.Down)
            {
                if (DTime.Paused) VrMotionDiagnostics.Item(_rig, "grip-denied", this, Held, reason: "paused");
                else TryGrabNear();
            }
            if (_grip.Up && Held != null)
                ReleaseFromGrip(XRIn.Grip(OtherHand.Node) > .6f);
            UpdateEquipmentCue();
            if (_trig.Down && !TryPressNear()) VrRig.PressHovered(this);
            if (!IsLeft)
            {
                _sec.Update(XRIn.Secondary(Node));
                if (_sec.Down && !DTime.Paused) VrDrinkElixir();
            }
        }

        /// <summary>VR: кнопка B — выпить эликсир (только в подземелье).</summary>
        public bool VrDrinkElixir()
        {
            if (!InDungeonNow) { Hints.Show("Эликсиры пьют в подземелье", HintPri.Error); return false; }
            return Elixirs.Drink(_rig.Health);
        }

        void ShowElixir(bool on)
        {
            if (on && _elixirVis == null)
            {
                _elixirVis = new GameObject("ElixirInHand");
                _elixirVis.transform.SetParent(transform, false);
                _elixirVis.transform.localPosition = new Vector3(-0.02f, 0.03f, 0.05f);
                ElixirPickup.BuildBottle(_elixirVis.transform, 0.7f);
            }
            if (_elixirVis != null) _elixirVis.SetActive(on);
            ElixirOut = on;
        }

        void ToggleElixir()
        {
            if (ElixirOut) { ShowElixir(false); return; }
            if (!InDungeonNow) { Hints.Show("Эликсиры — только в подземелье", HintPri.Error); return; }
            if (Elixirs.Count <= 0) { Elixirs.LastMessage = "Эликсиров нет — ищи светящиеся бутылочки в подземелье"; Hints.Show(Elixirs.LastMessage, HintPri.Error); return; }
            if (Held != null) ForceRelease();
            ShowElixir(true);
            Hints.Show($"Эликсир в руке ({Elixirs.Count}/{Elixirs.Max}) — ЛКМ, чтобы выпить (+20 HP)", HintPri.Action, 3f);
        }

        /// <summary>ПК: 6 в подземелье — достать/убрать эликсир (для автотеста — то же, что клавиша).</summary>
        public void PcSelectElixir() => ToggleElixir();
        /// <summary>ПК: ЛКМ с эликсиром в руке — выпить.</summary>
        public bool PcDrinkElixir()
        {
            if (!ElixirOut) return false;
            bool ok = Elixirs.Drink(_rig.Health);
            if (Elixirs.Count <= 0) ShowElixir(false);
            return ok;
        }

        HandController OtherHand => IsLeft ? _rig.Right : _rig.Left;

        internal bool CanSupport(Tool cleaver)
        {
            // Same free-hand and handle criteria used by DragonFinisher. The supporting hand
            // stays free in Held until ownership actually changes.
            if (cleaver == null || cleaver.Type != ToolType.Cleaver || cleaver.Holder != OtherHand ||
                !TrackingAvailable || !OtherHand.TrackingAvailable || Held != null || ElixirOut) return false;
            var handle = cleaver.transform.TransformPoint(new Vector3(0, 0, -.035f));
            return Vector3.Distance(transform.position, handle) < .16f &&
                   RuinsContactAllowed(handle, cleaver.transform) && OtherHand.RuinsContactAllowed(handle, cleaver.transform);
        }

        internal bool RuinsContactAllowed(Vector3 point, Transform target)
        {
            var world = _xr ? RuinsHandPresentation.World : null;
            if (world == null) return true;
            bool? clearArm = null;
            return FloorOneReach.CanTouch(world, _rig, transform.position, point, target, ref clearArm);
        }

        internal bool AllowsRuinsWorldPress(Pressable target, Collider hit = null)
        {
            var world = _xr ? RuinsHandPresentation.World : null;
            if (world == null || target == null || HudPanel.ModalOpen) return true;
            hit ??= target.GetComponent<Collider>();
            var hand = transform.position;
            // The chosen handle can itself be solid. Ignore only that collider hierarchy,
            // never its door leaf or frame, when probing the controller endpoint.
            var door = target.GetComponentInParent<TransitionDoor>();
            var ignore = door != null && door.LeafCollider != null &&
                door.LeafCollider.transform.IsChildOf(target.transform) ? null : target.transform;
            return FloorOneReach.ArmClear(world, _rig, hand, ignore) &&
                   FloorOneReach.SegmentClear(world, hand,
                       hit != null ? hit.ClosestPoint(hand) : target.transform.position, ignore);
        }

        void ReleaseFromGrip(bool otherGripHeld)
        {
            var tool = HeldTool;
            var other = OtherHand;
            if (otherGripHeld && other.CanSupport(tool))
            {
                VrMotionDiagnostics.Item(_rig, "transfer-release", this, tool);
                if (tool.TryTransferGrip(other)) { Held = null; return; }
            }
            Release(Velocity);
        }

        IGrabbable NearbyEquipment(out Vector3 target, out bool ambiguous)
        {
            IGrabbable closest = null;
            Vector3 position = default;
            float best = float.PositiveInfinity, second = float.PositiveInfinity;

            void Consider(IGrabbable item, Vector3 point, float reach)
            {
                float distance = Vector3.Distance(transform.position, point);
                if (distance >= reach) return;
                if (distance < best)
                {
                    second = best;
                    best = distance;
                    position = point;
                    closest = item;
                }
                else if (distance < second) second = distance;
            }

            foreach (var tool in _rig.Tools.Values)
                if (tool.IsHome && tool.CanGrab(this))
                    Consider(tool, tool.Home.position, EquipReach);

            var bag = BackpackView.I;
            if (bag != null && bag.CanGrab(this))
            {
                var point = bag.NearestGrabPoint(transform.position);
                float distance = Vector3.Distance(transform.position, point);
                // The bag and a tool compete by distance. The tool-to-tool ambiguity threshold remains unchanged.
                if (distance < BackpackView.GrabReach && distance <= best)
                {
                    target = point;
                    ambiguous = false;
                    return bag;
                }
            }

            target = position;
            ambiguous = second - best < EquipSeparation;
            return ambiguous ? null : closest;
        }

        void UpdateEquipmentCue()
        {
            string label = null;
            Vector3 target = default;
            var heldTool = HeldTool;
            if (heldTool != null && heldTool.Home != null &&
                Vector3.Distance(heldTool.transform.position, heldTool.Home.position) < Tool.HolsterReturnRadius)
            {
                target = heldTool.Home.position;
                label = "Вернуть · " + Tools.Name(heldTool.Type);
            }
            else if (Held == null && !ElixirOut && !CanSupport(OtherHand.HeldTool))
            {
                var equipment = NearbyEquipment(out target, out _);
                if (equipment is Tool tool) label = "Взять · " + Tools.Name(tool.Type);
                else if (equipment is BackpackView)
                {
                    target = transform.position + Vector3.up * .025f;
                    label = "Grip · рюкзак";
                }
            }

            if (label == null)
            {
                if (_equipmentCue != null) _equipmentCue.gameObject.SetActive(false);
                return;
            }

            if (_equipmentCue == null)
            {
                _equipmentCue = new GameObject("Подсказка крепления").transform;
                _equipmentCue.SetParent(transform, false);
                var color = new Color(.30f, .72f, .60f);
                var dot = Prim.Sphere("Маркер", _equipmentCue, Vector3.zero, Vector3.one * .035f, color);
                Prim.SetEmission(dot.GetComponent<Renderer>(), color * .65f);
                _equipmentCueText = Prim.Text(_equipmentCue, Vector3.up * .06f, "", .027f, new Color(.85f, .96f, .92f));
            }

            _equipmentCue.position = target;
            _equipmentCue.gameObject.SetActive(true);
            if (_equipmentCueText.text != label) _equipmentCueText.text = label;
            Prim.FaceTo(_equipmentCueText.transform, _rig.HeadPos);
        }

        void TryGrabNear()
        {
            if (Held != null)
            {
                VrMotionDiagnostics.Item(_rig, "grip-denied", this, Held, reason: "hand-occupied");
                VrMotionDiagnostics.BackpackChoice(_rig, this, null, "hand-occupied");
                return;
            }
            var ruins = _xr ? RuinsHandPresentation.World : null;
            if (ruins != null && !FloorOneReach.ArmClear(ruins, _rig, transform.position))
            {
                VrMotionDiagnostics.Item(_rig, "grip-denied", this, null, reason: "environment-blocked");
                return;
            }
            var supported = OtherHand.HeldTool;
            if (CanSupport(supported))
            {
                VrMotionDiagnostics.BackpackChoice(_rig, this, supported, "cleaver-support");
                VrMotionDiagnostics.Item(_rig, "grip-support", this, supported,
                    supported.transform.TransformPoint(new Vector3(0, 0, -.035f)));
                return;
            }
            var hand = transform.position;
            var reachWorld = FloorOneReach.World;
            bool? clearArm = ruins != null ? true : (bool?)null;
            int n = Physics.OverlapSphereNonAlloc(hand, 0.13f, _cols, ~0, QueryTriggerInteraction.Collide);
            MonsterGrabPoint face = null;
            float faceDistance = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (!_cols[i].TryGetComponent<MonsterGrabPoint>(out var point) ||
                    !(point.Owner is Slime slime) || !slime.IsFaceGrip(point) || !point.CanGrab(this)) continue;
                float distance = (hand - point.transform.position).sqrMagnitude;
                if (distance < faceDistance &&
                    (reachWorld == null || FloorOneReach.CanTouch(reachWorld, _rig, hand,
                        _cols[i].ClosestPoint(hand), point.Owner.transform, ref clearArm)))
                { face = point; faceDistance = distance; }
            }
            if (face != null)
            {
                VrMotionDiagnostics.BackpackChoice(_rig, this, face, "face-grip");
                GrabAt(face, face.transform.position);
                return;
            }

            var equipment = NearbyEquipment(out var equipmentPoint, out var ambiguous);
            if (equipment != null && FloorOneReach.SegmentClear(ruins, hand, equipmentPoint, equipment.transform))
            {
                VrMotionDiagnostics.BackpackChoice(_rig, this, equipment, equipment is BackpackView ? "bag-zone" : "tool-mount");
                GrabAt(equipment, equipmentPoint);
                return;
            }

            // Loose tools, loot and the original interaction targets still use their colliders.
            IGrabbable best = null;
            float bd = float.MaxValue;
            var hitPoint = transform.position;
            IGrabbable unavailable = null;
            for (int i = 0; i < n; i++)
            {
                var g = _cols[i].GetComponentInParent<IGrabbable>();
                if (g == null) continue;
                if (!g.CanGrab(this)) { unavailable ??= g; continue; }
                if (g is BackpackView || (g is Tool parked && parked.IsHome && _rig.Tools.ContainsValue(parked))) continue;
                var point = _cols[i].ClosestPoint(hand);
                float d = Vector3.Distance(point, hand);
                if (d < bd && FloorOneReach.CanTouch(reachWorld, _rig, hand, point, g.transform, ref clearArm))
                { bd = d; best = g; hitPoint = point; }
            }
            string reason = best != null ? "loose-object" :
                ambiguous ? "ambiguous-mounts" : unavailable != null ? "item-unavailable" : "no-target";
            VrMotionDiagnostics.BackpackChoice(_rig, this, best, reason);
            if (best != null) GrabAt(best, hitPoint);
            else VrMotionDiagnostics.Item(_rig, "grip-denied", this, unavailable, reason: reason);
        }

        bool TryPressNear()
        {
            if (!TavernMerchantMenu.IsOpen && !DebugOverlay.VrMenuOpen && Held is Firewood wood && wood.TryFeedNearby()) return true;
            if (!TavernMerchantMenu.IsOpen && !DebugOverlay.VrMenuOpen && Held is Bowl clean && clean.IsEmpty && clean.TryScoopNearby()) return true;
            var origin = transform.position;
            int n = Physics.OverlapSphereNonAlloc(origin, 0.1f, _cols, ~0, QueryTriggerInteraction.Collide);
            bool menuRanksTouch = DebugOverlay.VrMenuOpen || TavernMerchantMenu.IsOpen ||
                                  (ToolRules.InDungeon && DungeonSettings.Open);
            bool dungeonWorldTouch = ToolRules.InDungeon && !menuRanksTouch;
            Pressable nearest = null;
            float best = float.PositiveInfinity;
            float bestCenter = float.PositiveInfinity;
            for (int i = 0; i < n; i++)
            {
                var collider = _cols[i];
                var p = collider.GetComponentInParent<Pressable>();
                if (!VrRig.AllowsTriggerPress(p) || (dungeonWorldTouch && !AllowsRuinsWorldPress(p, collider))) continue;
                if (!menuRanksTouch && !dungeonWorldTouch)
                { VrRig.DispatchTriggerPress(p); return true; }

                float distance = (collider.ClosestPoint(origin) - origin).sqrMagnitude;
                if (dungeonWorldTouch)
                {
                    if (distance > best) continue;
                    // Overlapping colliders can both report zero surface distance.
                    // Aim at the nearer button centre rather than Physics overlap order.
                    float center = (collider.bounds.center - origin).sqrMagnitude;
                    if (distance == best && (center > bestCenter ||
                        (center == bestCenter && nearest != null && (string.CompareOrdinal(p.name, nearest.name) > 0 || (string.Equals(p.name, nearest.name) && p.transform.GetSiblingIndex() >= nearest.transform.GetSiblingIndex())))))
                        continue;
                    bestCenter = center;
                }
                else if (distance >= best) continue; // Preserve existing modal touch ranking.

                nearest = p;
                best = distance;
            }
            if (nearest == null) return false;
            VrRig.DispatchTriggerPress(nearest);
            return true;
        }

        // ================= общие =================
        public void Grab(IGrabbable g) => GrabAt(g, null);

        void GrabAt(IGrabbable g, Vector3? point)
        {
            if (g == null || !g.CanGrab(this)) return;
            if (IsLeft && !_xr && InDungeonNow)
                OtherHand?.HeldTool?.GetComponent<DragonFinisher>()?.EndDesktop();
            if (Held != null) Release(Vector3.zero);
            if (ElixirOut) ShowElixir(false);
            Held = g;
            g.Grab(this);
            if (Held == g) VrMotionDiagnostics.Item(_rig, "grab", this, g, point);
        }

        public void Release(Vector3 v)
        {
            CancelHuntSwing();
            var g = Held;
            Held = null;
            if (g == null || (g as Object) == null) return;
            VrMotionDiagnostics.Item(_rig, "release", this, g);
            g.Release(this, v);
        }

        /// <summary>Отпустить без броска (телепорт, смерть монстра и т.п.). Инструменты возвращаются в кобуру.</summary>
        public void ForceRelease()
        {
            CancelHuntSwing();
            var g = Held;
            Held = null;
            if (g == null || (g as Object) == null) return;
            VrMotionDiagnostics.Item(_rig, "force-release", this, g);
            if (g is Tool tool) tool.ReturnHome();
            else if (g is Firewood log) log.ReturnHome(); // смена инструмента — не закладка в топку
            else g.Release(this, Vector3.zero);
        }

        /// <summary>Вызывается объектом, если он уничтожен/забран, чтобы рука не держала «мёртвую» ссылку.</summary>
        public void ClearIfHolding(IGrabbable g)
        {
            if (Held != g) return;
            CancelHuntSwing();
            Held = null;
        }

        internal void ClearForDeath()
        {
            if (Swinging)
            {
                StopAllCoroutines();
                EndSwing();
            }
            ForceRelease();
            if (ElixirOut) ShowElixir(false);
            if (_equipmentCue != null) _equipmentCue.gameObject.SetActive(false);
        }

        // ================= ПК-режим =================
        void DesktopUpdate()
        {
            if (TavernMerchantMenu.IsOpen) return;
            var left = _rig.Left;
            // выбор инструментов
            // пункт 7: номера по месту, всегда с 1 (подземелье: 1–5 инструменты, 6 эликсир; кухня: 1 нож, 2 половник, 3 тесак, 4 молоток)
            if (_rig.Health.IsDead || DragonAdventure.I?.DeathOpen == true)
            {
                if (DIn.Down(Key.Digit1)) DragonAdventure.I?.ChooseDeathAction(true);
                if (DIn.Down(Key.Digit2)) DragonAdventure.I?.ChooseDeathAction(false);
                return;
            }
            bool blocked = ToolRules.HuntActionsBlocked;
            if (_swingInDungeon && (blocked || !InDungeonNow || _swingTool == null || HeldTool != _swingTool || _swingTool.Broken))
                CancelHuntSwing();
            if (blocked) return;
            // Menu/launcher and the click that claims mouse focus do not also attack or drink.
            bool mouse = !InDungeonNow || (_rig.HuntMouseAvailable && !DebugOverlay.ClaimsDesktopClick);
            if (ElixirOut && !InDungeonNow) ShowElixir(false);
            for (int n = 1; n <= 7; n++)
                if (DIn.Down(Key.Digit1 + (n - 1))) PcKey(n);
            if (DIn.Down(Key.Digit0) || DIn.Down(Key.Backquote)) { if (HeldTool != null || Held is LiquidVessel || Held is Firewood || Held is Bowl { IsEmpty: true }) ForceRelease(); if (ElixirOut) ShowElixir(false); }
            if (ElixirOut && mouse && DIn.LMB) { PcDrinkElixir(); return; }

            if (DIn.Down(Key.E)) DesktopInteract(left);
            if (DIn.Down(Key.Q)) DesktopThrow(left);

            if (mouse && DIn.LMB) PcSwing(0);
            else if (mouse && DIn.RMB) PcSwing(1);
            else if ((mouse && DIn.MMB) || DIn.Down(Key.F)) PcSwing(2);
        }

        // ---- публичные действия ПК (те же, что клавиши) — для автотеста и обучения ----
        public void PcSelect(ToolType t) { if (t == ToolType.Knife || t == ToolType.Ladle) SelectWorldTool(t); else if (t == ToolType.Shield) ToggleShield(_rig.Left); else SelectTool(t); }
        /// <summary>0 — ЛКМ (сверху вниз), 1 — ПКМ (горизонтально), 2 — F (медленный тычок).</summary>
        public bool PcSwing(int kind)
        {
            var tool = HeldTool;
            if (Swinging || tool == null || tool.Type == ToolType.Shield || ToolRules.HuntActionsBlocked ||
                (InDungeonNow && (tool.Broken || tool.Tip == null))) return false;
            _swingTool = tool;
            _swingInDungeon = InDungeonNow;
            _desktopSwing = StartCoroutine(kind == 0 ? Chop() : kind == 1 ? Slash() : Poke());
            return true;
        }
        public void PcInteract() => DesktopInteract(_rig.Left);
        /// <summary>Пункт 7: нажатие цифры n в текущем месте (то же, что клавиша; для автотеста).</summary>
        public static int LastKeyPressed; public static string LastKeyResult = "";
        public void PcKey(int n)
        {
            LastKeyPressed = n;
            bool dungeon = InDungeonNow;
            if (dungeon && n == 6) { ToggleElixir(); LastKeyResult = "эликсир"; return; }
            var t = Tools.AtKey(n, dungeon);
            if (t == null)
            {
                LastKeyResult = "";
                Hints.Show(dungeon ? "В подземелье: 1–5 — инструменты, 6 — эликсир" : "На кухне: 1 — нож, 2 — половник, 3 — тесак, 4 — молоток", HintPri.Error, 2.5f);
                return;
            }
            LastKeyResult = Tools.Name(t.Value);
            PcSelect(t.Value);
        }
        public void PcThrow() => DesktopThrow(_rig.Left);

        void SelectTool(ToolType t)
        {
            if (!ToolRules.Check(t)) return;
            if (!_rig.Tools.TryGetValue(t, out var tool)) { Hints.Show($"{Tools.Name(t)} ещё не куплен", HintPri.Error); return; }
            if (HeldTool == tool) { ForceRelease(); return; }
            if (Held != null) ForceRelease();
            Grab(tool);
        }

        void SelectWorldTool(ToolType t)
        {
            if (!ToolRules.Check(t)) return;
            var tool = Tool.FindWorldTool(t);
            if (tool == null) { Hints.Show($"{Tools.Name(t)} есть только на кухне", HintPri.Error); return; }
            if (HeldTool == tool) { ForceRelease(); return; }
            if (Held != null) ForceRelease();
            if (tool.Holder != null) tool.Holder.ForceRelease();
            Grab(tool);
        }

        void ToggleShield(HandController left)
        {
            if (!_rig.Tools.TryGetValue(ToolType.Shield, out var s)) { Hints.Show("Котёл-щит ещё не куплен (400 монет)", HintPri.Error); return; }
            if (left.Held == (IGrabbable)s) { left.ForceRelease(); return; }
            if (!ToolRules.Check(ToolType.Shield)) return;
            if (left.Held != null) left.ForceRelease();
            left.Grab(s);
        }

        public const float FloorPickRadius = 2.2f;
        public static int FloorPicks;
        /// <summary>Баг-лист, пункт 1: E поднимает ближайший продукт/миску с пола в радиусе 2.2 м (без прямой видимости — под столом тоже).</summary>
        public bool PickFromFloor()
        {
            if (Held != null || Kitchen.I == null) return false;
            var feet = _rig.Feet;
            GrabItem best = null; float bd = FloorPickRadius * FloorPickRadius;
            void Try(GrabItem g)
            {
                if (g == null || g.IsHeld || g.transform.position.y > Kitchen.I.FloorY + 0.35f) return;
                var d = g.transform.position - feet; d.y = 0;
                if (d.sqrMagnitude < bd) { bd = d.sqrMagnitude; best = g; }
            }
            foreach (var i in Ingredient.All) Try(i);
            foreach (var b in Bowl.All) Try(b);
            if (best == null) return false;
            Grab(best);
            FloorPicks++;
            if (best is Ingredient ing && ing.Dropped) Hints.Show($"{Items.Name(ing.Id)} поднят. {TrashBin.Tip}", HintPri.Tutorial, 4f);
            return true;
        }

        void DesktopInteract(HandController left)
        {
            var cam = _rig.Cam.transform;
            // Пустая посуда не является едой или мусором: E зачерпывает, Q возвращает.
            if (Held is Bowl { IsEmpty: true } empty)
            {
                if (Rays.First(cam.position, cam.forward, 2.6f, _rig.transform, out var soup))
                {
                    var control = soup.collider.GetComponentInParent<Pressable>();
                    if (control != null) { control.Press(); return; }
                    if (soup.collider.GetComponentInParent<Cauldron>() is Cauldron target &&
                        target.transform.InverseTransformPoint(soup.point).y > .78f)
                    { empty.BeginScoop(target); return; }
                }
                Hints.Show("Наведи на готовый суп и нажми E · Q вернуть миску", HintPri.Action);
                return;
            }
            // урна рядом и смотрим в её сторону — выбрасываем, даже если луч задел край стола
            if (TrashBin.I != null && Held is GrabItem tr0 && (tr0 is Ingredient || tr0 is Bowl))
            {
                var to = TrashBin.I.transform.position + Vector3.up * 0.5f - cam.position;
                var flat = new Vector3(to.x, 0, to.z);
                if (flat.magnitude < 1.8f && Vector3.Angle(cam.forward, to) < 30f) { TrashBin.I.Throw(tr0); return; }
            }
            const float reach = 2.6f;
            bool found = Rays.First(cam.position, cam.forward, reach, _rig.transform, out var hit);
            // Только с поленом любая часть своей печи, включая панель, означает «подбросить».
            if (Held is Firewood wood && Firebox.AimedStove(new Ray(cam.position, cam.forward), reach, hit) is Cauldron stove)
            {
                wood.TryFeed(stove);
                return; // даже полная топка не должна случайно переключать тягу или специи
            }
            if (found)
            {
                var loot = hit.collider.GetComponentInParent<DungeonLoot>();
                if (loot != null && InDungeonNow)
                {
                    if (FloorOneReach.SegmentClear(FloorOneReach.World, cam.position, hit.point, loot.transform))
                        loot.Collect(this);
                    return;
                }
                var press = hit.collider.GetComponentInParent<Pressable>();
                if (press != null) { press.Press(); return; }
                if (Held is Bowl && hit.collider.GetComponentInParent<Cauldron>() != null)
                {
                    Hints.Show("Миска уже полна. Поставь её на окно раздачи", HintPri.Action);
                    return;
                }
                if (Held is LiquidVessel vessel && hit.collider.GetComponentInParent<Cauldron>() is Cauldron pot)
                {
                    vessel.TryPour(pot);
                    return;
                }

                // урна: держим продукт/миску → выбросить
                var bin = hit.collider.GetComponentInParent<TrashBin>();
                if (bin != null)
                {
                    if (Held is GrabItem trash && (trash is Ingredient || trash is Bowl)) { bin.Throw(trash); return; }
                    if (PickFromFloor()) return;
                    Hints.Show("Урна: подними упавший продукт (E) и выброси сюда", HintPri.Action);
                    return;
                }

                if (HeldTool != null && HeldTool.Type == ToolType.Ladle)
                {
                    var c = hit.collider.GetComponentInParent<Cauldron>();
                    if (c != null) { c.StirOnce(); return; }
                }

                var g = hit.collider.GetComponentInParent<IGrabbable>();
                if (g != null && g.CanGrab(this))
                {
                    if (!FloorOneReach.SegmentClear(FloorOneReach.World, cam.position, hit.point, g.transform)) return;
                    if (g is MonsterGrabPoint) { left.Grab(g); return; }
                    if ((g is LiquidVessel || g is Firewood || g is Bowl { IsEmpty: true }) && (Held is Ingredient || Held is Bowl))
                    {
                        Hints.Show("Сначала положи предмет на стол (E)", HintPri.Action);
                        return;
                    }
                    if (Held != null) ForceRelease();
                    Grab(g);
                    return;
                }

                // держим продукт/миску — положить туда, куда смотрим (доска, гриль, окно раздачи, котёл)
                if (Held is GrabItem gi)
                {
                    var mouth = hit.collider.GetComponent<CauldronMouth>();
                    var pos = mouth != null ? mouth.transform.position + Vector3.up * 0.25f : hit.point + hit.normal * 0.1f;
                    // Только миска и реальная полка окна в таверне. Луч может попасть
                    // в бок полки: hit.point + normal*0.1 тогда оказывался вне зоны Bell.
                    if (gi is Bowl && !InDungeonNow && Kitchen.I != null && hit.collider.name == "WindowShelf")
                    {
                        pos = Kitchen.I.WindowSlot(Kitchen.I.WindowTable(hit.point));
                        foreach (var bowl in Bowl.All)
                            if (bowl != null && bowl != gi && !bowl.IsHeld &&
                                (bowl.transform.position - pos).sqrMagnitude < .28f * .28f)
                            { Hints.Show("Это место подачи занято другой миской — выбери свободное место нужного стола", HintPri.Action); return; }
                    }
                    gi.PlaceAt(pos);
                    return;
                }
            }
            // руки пусты — поднять упавший продукт с пола рядом (в любом месте кухни, даже под столом)
            if (Held == null && PickFromFloor()) return;
            // ничего не нашли — положить то, что в руке
            if (Held is GrabItem) Release(cam.forward * 0.5f);
            else if (left.Held is MonsterGrabPoint) left.Release(Vector3.zero);
        }

        void DesktopThrow(HandController left)
        {
            if (left.Held is MonsterGrabPoint) { left.Release(Vector3.up * 2.5f); return; } // «потянуть вверх»
            if (Held is LiquidVessel || Held is Firewood || Held is Bowl { IsEmpty: true }) { ForceRelease(); return; }
            if (Held is GrabItem) { Release(_rig.Cam.transform.forward * 3.5f + Vector3.up * 1f); return; }
            if (HeldTool != null) ForceRelease();
        }

        // ---- процедурные взмахи (движение инструмента, не анимация персонажа) ----
        // Взмах нацелен в точку под прицелом (до 2.4 м), чтобы инструмент доставал до монстров на полу.
        Vector3 AimPoint()
        {
            var cam = _rig.Cam.transform;
            if (HeldTool != null && HeldTool.Type == ToolType.Cleaver &&
                Rays.First(cam.position, cam.forward, 2.4f, _rig.transform, out var contact) &&
                contact.collider.GetComponentInParent<Basilisk>() is Basilisk basilisk &&
                basilisk.TryAimAtWeakNeck(cam.position, cam.forward, _rig.transform, out var neck))
                return neck;
            // A resting fortress monster can expose trigger hit zones to the hammer.
            if (HeldTool?.Type == ToolType.Hammer &&
                Rays.First(cam.position, cam.forward, 2.4f, _rig.transform, out var hammerContact) &&
                hammerContact.collider.GetComponent<HitZone>() is HitZone zone &&
                (zone.Owner is LivingArmor || (zone.Owner is Mimic && zone.Zone == Zone.Lid)))
                return hammerContact.point;
            if (Rays.First(cam.position, cam.forward, 2.4f, _rig.transform, out var hit, false)) return hit.point;
            return cam.position + cam.forward * 1.2f;
        }

        Vector3 FlatForward()
        {
            var f = _rig.Cam.transform.forward; f.y = 0;
            if (f.sqrMagnitude < 1e-4f) f = _rig.transform.forward;
            return f.normalized;
        }

        // Read the authorable Tip in the hand's rotation frame. It need not be an immediate
        // child of the tool and may be under a rotated or scaled node in the saved prefab.
        Vector3 HuntTipOffset(Tool tool)
        {
            return Quaternion.Inverse(transform.rotation) * (tool.Tip.position - transform.position);
        }

        void CancelHuntSwing()
        {
            if (!_swingInDungeon) return;
            if (_desktopSwing != null) StopCoroutine(_desktopSwing);
            EndSwing();
        }

        void EndSwing()
        {
            if (_desktopFinisher != null) _desktopFinisher.EndDesktop();
            _desktopFinisher = null;
            // Restoring the hand is a teleport, not another strike on the way back.
            if (_swingInDungeon && _swingTool != null) _swingTool.ResetHitTracking();
            _desktopSwing = null;
            _swingTool = null;
            _swingInDungeon = false;
            transform.localPosition = _deskRest;
            transform.localRotation = Quaternion.identity;
            Swinging = false;
        }

        // PC only. Capture the first visible ingredient, not every object near the animated utensil.
        Ingredient AimedMushroom(Tool knife)
        {
            if (_xr || knife == null || knife.Type != ToolType.Knife || knife != HeldTool ||
                knife.Holder != this || knife.Tip == null || knife.Broken || !knife.isActiveAndEnabled ||
                InDungeonNow || Kitchen.I == null || DTime.Paused || DebugOverlay.VrMenuOpen ||
                (Fader.I != null && Fader.I.Busy)) return null;
            var cam = _rig.Cam.transform;
            if (!Rays.First(cam.position, cam.forward, 2.4f, _rig.transform, out var hit, false)) return null;
            var stem = hit.collider.GetComponentInParent<Ingredient>();
            return stem != null && stem.MushroomOnBoard ? stem : null;
        }

        IEnumerator MushroomStroke(Tool knife, Ingredient stem, bool clean)
        {
            var forward = FlatForward();
            var side = Vector3.Cross(Vector3.up, forward);
            var rotation = Quaternion.LookRotation(forward, Vector3.up) *
                (clean ? Quaternion.Euler(0, 0, 90) : Quaternion.Euler(18, 0, 0));
            var offset = rotation * knife.Tip.localPosition;
            var start = clean ? Vector3.up * .055f + side * .10f : Vector3.up * .18f;
            var end = clean ? Vector3.up * .055f - side * .10f : Vector3.down * .032f;
            float duration = clean ? .22f : .17f;

            // Complete one full gesture even at low FPS. Releasing the tool, picking up the
            // stems or losing the line of sight cancels it. No second hit from the tip sensor.
            bool reachedEnd = false;
            for (float elapsed = 0; stem != null && AimedMushroom(knife) == stem; elapsed += Time.deltaTime)
            {
                knife.ResetHitTracking();
                if (reachedEnd)
                {
                    stem.FinishMushroomStroke(this, clean);
                    break;
                }
                float t = Mathf.Clamp01(elapsed / duration);
                transform.SetPositionAndRotation(stem.transform.position + Vector3.Lerp(start, end, t) - offset, rotation);
                reachedEnd = t >= 1f;
                yield return null;
            }
            if (knife != null && knife.Holder == this) knife.ResetHitTracking();
        }

        /// <summary>ЛКМ: удар сверху вниз (тесак — ребром, лопатка/молоток — плашмя).</summary>
        IEnumerator Chop()
        {
            Swinging = true;
            var tool = HeldTool;
            var stem = AimedMushroom(tool);
            if (stem != null)
            {
                yield return MushroomStroke(tool, stem, false);
                EndSwing();
                yield break;
            }
            if (tool != null && tool.Type == ToolType.Net)
            {
                var cam = _rig.Cam.transform;
                var aim = AimPoint();
                if (Rays.First(cam.position, cam.forward, 2.4f, _rig.transform, out var contact))
                {
                    var fungus = contact.collider.GetComponentInParent<Mushroom>();
                    if (fungus != null && fungus.CaptureCap != null)
                        aim = fungus.CaptureCap.transform.TransformPoint(fungus.CaptureCap.center);
                }
                var rotation = Quaternion.LookRotation(FlatForward(), Vector3.up);
                var center = aim - rotation * (InDungeonNow ? HuntTipOffset(tool) : tool.Tip.localPosition);
                transform.SetPositionAndRotation(center + Vector3.up * .35f, rotation);
                yield return new WaitForSeconds(.12f);
                for (float t = 0; t < .20f; t += Time.deltaTime)
                    {
                        transform.position = center + Vector3.up * Mathf.Lerp(.35f, -.20f, t / .20f);
                        yield return null;
                    }
                yield return new WaitForSeconds(.08f);
                EndSwing();
                yield break;
            }
            var target = AimPoint() + Vector3.up * 0.05f;
            var f = FlatForward();
            var r = Vector3.Cross(Vector3.up, f);
            var baseRot = Quaternion.LookRotation(f, Vector3.up);
            var tipLocal = tool != null ? (InDungeonNow ? HuntTipOffset(tool) : tool.Tip.localPosition) : new Vector3(0, 0, 0.3f);
            // рука стоит так, чтобы при наклоне +40° кончик оказался в точке цели
            var handPos = target - (Quaternion.AngleAxis(40f, r) * baseRot) * tipLocal;
            yield return Sweep(handPos, a => Quaternion.AngleAxis(a, r) * baseRot, -60f, -60f, 0.08f);
            yield return Sweep(handPos, a => Quaternion.AngleAxis(a, r) * baseRot, -60f, 65f, 0.14f);
            yield return new WaitForSeconds(0.08f);
            EndSwing();
        }

        /// <summary>ПКМ: горизонтальный срез справа налево.</summary>
        IEnumerator Slash()
        {
            Swinging = true;
            var tool = HeldTool;
            var stem = AimedMushroom(tool);
            if (stem != null)
            {
                yield return MushroomStroke(tool, stem, true);
                EndSwing();
                yield break;
            }
            var f = FlatForward();
            if (tool != null && tool.Type == ToolType.Cleaver &&
                _rig.Left.Held is MonsterGrabPoint leaves && leaves.Owner is Mandrake mandrake &&
                mandrake.CutZone != null && mandrake.CutZone.enabled)
            {
                var cam = _rig.Cam.transform;
                var cutCenter = mandrake.CutZone.transform.TransformPoint(mandrake.CutZone.center);
                var aim = new Ray(cam.position, cam.forward);
                var toCenter = cutCenter - aim.origin;
                float depth = Vector3.Dot(toCenter, aim.direction);
                // A held plant still requires aiming at its base; accept a small
                // desktop aim margin without enlarging the actual VR cut volume.
                bool nearBase = depth > 0f && toCenter.sqrMagnitude <= 2.4f * 2.4f &&
                    (toCenter - aim.direction * depth).sqrMagnitude <= .15f * .15f;
                if ((mandrake.CutZone.Raycast(aim, out _, 2.4f) || nearBase) &&
                    !Rays.Blocked(cam.position, cutCenter, _rig.transform))
                {
                    var rotation = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(0, 0, 90);
                    var center = mandrake.CutZone.transform.TransformPoint(mandrake.CutZone.center)
                        - rotation * HuntTipOffset(tool);
                    var side = Vector3.Cross(Vector3.up, f);
                    transform.SetPositionAndRotation(center + side * .45f, rotation);
                    yield return new WaitForSeconds(.12f);
                    for (float t = 0; t < .24f; t += Time.deltaTime)
                    {
                        transform.position = center + side * Mathf.Lerp(.45f, -.45f, t / .24f);
                        yield return null;
                    }
                    yield return new WaitForSeconds(.08f);
                    EndSwing();
                    yield break;
                }
            }
            // целимся чуть «внутрь» предмета: дуга кончика должна пройти СКВОЗЬ цель, а не скользнуть по её поверхности
            var target = AimPoint() + f * 0.1f;
            var baseRot = Quaternion.LookRotation(f, Vector3.up) * Quaternion.Euler(0, 0, 90);
            var tipLocal = tool != null ? (InDungeonNow ? HuntTipOffset(tool) : tool.Tip.localPosition) : new Vector3(0, 0, 0.3f);
            var handPos = target - baseRot * tipLocal;
            // замах начинается дальше сбоку (130°), чтобы тесак успел разогнаться ДО касания цели:
            // скорость считается за последние 0,1 с, и с короткого замаха маленькая мандрагора задевалась «медленно»
            yield return Sweep(handPos, a => Quaternion.AngleAxis(a, Vector3.up) * baseRot, 130f, 130f, 0.08f);
            yield return Sweep(handPos, a => Quaternion.AngleAxis(a, Vector3.up) * baseRot, 130f, -80f, 0.22f);
            yield return new WaitForSeconds(0.08f);
            EndSwing();
        }

        /// <summary>F / СКМ: медленный тычок вперёд (~0.4 м/с) — «постучать», «пощупать».</summary>
        IEnumerator Poke()
        {
            Swinging = true;
            var tool = HeldTool;
            var finisher = _desktopFinisher = DragonFinisher.BeginDesktop(tool);
            var target = AimPoint();
            var start = _rig.Cam.transform.position + Vector3.down * 0.2f;
            var d = target - start;
            if (d.sqrMagnitude < 1e-4f) d = FlatForward();
            d.Normalize();
            var rot = Quaternion.LookRotation(d, Vector3.up);
            var offset = tool != null && InDungeonNow ? rot * HuntTipOffset(tool) :
                d * (tool != null ? tool.Tip.localPosition.magnitude : .3f);
            var from = target - offset - d * (finisher != null ? .50f : .25f);
            var to = target - offset + d * (finisher != null ? .10f : .05f);
            transform.rotation = rot;
            // Boss-only Shift+F: settle before a real fast forward stroke. Other pokes stay unchanged.
            if (finisher != null)
                for (float t = 0; t < .12f; t += Time.deltaTime) { transform.position = from; transform.rotation = rot; yield return null; }
            float duration = finisher != null ? .14f : .7f;
            for (float t = 0; t < duration; t += Time.deltaTime) { transform.position = Vector3.Lerp(from, to, t / duration); transform.rotation = rot; yield return null; }
            for (float t = 0; t < 0.2f; t += Time.deltaTime) { transform.position = Vector3.Lerp(to, from, t / 0.2f); transform.rotation = rot; yield return null; }
            EndSwing();
        }

        IEnumerator Sweep(Vector3 handPos, System.Func<float, Quaternion> rotAt, float a0, float a1, float dur)
        {
            for (float t = 0; t < dur; t += Time.deltaTime)
            {
                transform.position = handPos;
                transform.rotation = rotAt(Mathf.Lerp(a0, a1, t / dur));
                yield return null;
            }
            transform.position = handPos;
            transform.rotation = rotAt(a1);
        }
    }

    // Upper Caves and Overgrown Ruins interaction guard. Restricts actions, not raw tracked poses.
    // Keep the historical helper name for existing QA diagnostics.
    // Reversing short casts sees one-sided wall meshes without changing the project's global queries.
    internal static class FloorOneReach
    {
        static readonly RaycastHit[] Hits = new RaycastHit[24];
        static readonly Collider[] PointHits = new Collider[16];

        internal static Transform World
        {
            get
            {
                var dungeon = DungeonManager.I;
                return dungeon != null && dungeon.InDungeon &&
                       (dungeon.Level == 1 || dungeon.Level == 2 || RuinsHandPresentation.IsExtension(dungeon))
                    ? dungeon.WorldRoot : null;
            }
        }

        internal static bool SolidWorld(Collider collider, Transform world, Transform target)
        {
            if (collider == null) return false;
            var t = collider.transform;
            return t.IsChildOf(world) && (target == null || !t.IsChildOf(target)) &&
                   !MonsterCache.TryGetMonster(collider, out _) &&
                   collider.GetComponentInParent<Monster>() == null &&
                   collider.GetComponentInParent<IGrabbable>() == null;
        }

        static bool DirectionClear(Transform world, Vector3 start, Vector3 dir, float distance, Transform target)
        {
            int count = Physics.RaycastNonAlloc(start, dir, Hits, distance, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (SolidWorld(Hits[i].collider, world, target)) return false;
            // A full NonAlloc buffer can omit a nearer wall.
            return count < Hits.Length;
        }

        internal static bool SegmentClear(Transform world, Vector3 from, Vector3 to, Transform target)
        {
            if (world == null) return true;
            var delta = to - from;
            float distance = delta.magnitude;
            if (distance < .001f) return true;
            var dir = delta / distance;
            return DirectionClear(world, from, dir, distance, target) &&
                   DirectionClear(world, to, -dir, distance, target);
        }

        internal static bool TryArmAnchor(PlayerRig rig, Vector3 hand, out Vector3 anchor)
        {
            anchor = default;
            var capsule = rig == null ? null : rig.CollisionCapsule;
            if (capsule == null) return false;
            // Use the physical player capsule, never the tracked HMD that may have leaned past it.
            var capsuleTransform = capsule.transform;
            anchor = capsuleTransform.TransformPoint(capsule.center);
            float extent = Mathf.Max(0f, capsule.height * .5f * Mathf.Abs(capsuleTransform.lossyScale.y) - .08f);
            anchor.y += Mathf.Clamp(hand.y - anchor.y, -extent, extent);
            return true;
        }

        internal static bool ArmClear(Transform world, PlayerRig rig, Vector3 hand, Transform ignore = null)
        {
            if (!TryArmAnchor(rig, hand, out var anchor) || !SegmentClear(world, anchor, hand, ignore)) return false;

            // Both rays can miss when their origins are in the same solid. A tiny endpoint
            // probe rejects a hand inside a volumetric collider without padding the cave walls.
            int count = Physics.OverlapSphereNonAlloc(hand, .004f, PointHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (SolidWorld(PointHits[i], world, ignore)) return false;
            return count < PointHits.Length;
        }

        internal static bool CanTouch(Transform world, PlayerRig rig, Vector3 hand, Vector3 contact,
            Transform target, ref bool? clearArm)
        {
            if (world == null) return true;
            clearArm ??= ArmClear(world, rig, hand);
            return clearArm.Value && SegmentClear(world, hand, contact, target);
        }
    }

    // Dungeon XR presentation, originally authored for the Ruins. Never moves a
    // tracked Transform, Tool, Tip or collider.
    internal static class RuinsHandPresentation
    {
        static readonly Collider[] Overlaps = new Collider[32];
        const float Padding = .008f;
        static readonly Vector3 GloveCenter = new Vector3(0f, 0f, .046f);
        static readonly Vector3 GloveHalf = new Vector3(.064f, .048f, .103f);

        // Floor 2 keeps its original shared reach path, including Desktop sweeps.
        // Floors 1/3/4 get the additional safeguards only with the XR rig active.
        internal static bool IsExtension(DungeonManager dungeon) =>
            dungeon != null && dungeon.InDungeon && (dungeon.Level is 1 or 3 or 4) &&
            PlayerRig.I != null && PlayerRig.I.IsXR;

        internal static Transform World
        {
            get
            {
                var dungeon = DungeonManager.I;
                return dungeon != null && dungeon.InDungeon && (dungeon.Level == 2 || IsExtension(dungeon))
                    ? dungeon.WorldRoot : null;
            }
        }

        internal static bool BoxClear(Transform world, Vector3 center, Vector3 half, Quaternion rotation)
        {
            if (world == null) return true;
            int count = Physics.OverlapBoxNonAlloc(center, half + Vector3.one * Padding, Overlaps, rotation,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (FloorOneReach.SolidWorld(Overlaps[i], world, null)) return false;
            return count < Overlaps.Length;
        }

        internal static bool Resolve(Transform world, PlayerRig rig, Vector3 wrist, Quaternion wristRotation,
            Tool tool, Vector3? supportWrist, Quaternion supportRotation, out Vector3 shift)
        {
            shift = Vector3.zero;
            if (world == null) return true;
            if (!FloorOneReach.TryArmAnchor(rig, wrist, out var anchor)) return false;
            var supportAnchor = anchor;
            if (supportWrist.HasValue && !FloorOneReach.TryArmAnchor(rig, supportWrist.Value, out supportAnchor))
                return false;

            Vector3 toolCenter = default, toolHalf = default;
            Quaternion toolRotation = Quaternion.identity;
            bool toolBounds = tool != null && tool.GetRuinsBounds(out toolCenter, out toolHalf, out toolRotation);
            if (tool != null && tool.Type == ToolType.Net && tool.TryGetComponent<NetBagVisual>(out var net) &&
                net.TryGetPresentationBounds(out var actualCenter, out var actualHalf, out var actualRotation))
            {
                toolCenter = actualCenter; toolHalf = actualHalf; toolRotation = actualRotation; toolBounds = true;
            }
            bool Clear(Vector3 offset)
            {
                var palm = wrist + offset;
                if (!FloorOneReach.SegmentClear(world, anchor, palm, null) ||
                    !BoxClear(world, palm + wristRotation * GloveCenter, GloveHalf, wristRotation)) return false;
                if (supportWrist.HasValue)
                {
                    var second = supportWrist.Value + offset;
                    if (!FloorOneReach.SegmentClear(world, supportAnchor, second, null) ||
                        !BoxClear(world, second + supportRotation * GloveCenter, GloveHalf, supportRotation)) return false;
                }
                return !toolBounds || BoxClear(world, toolCenter + offset, toolHalf, toolRotation);
            }

            // In clear air, keep the exact original render pose.
            if (Clear(Vector3.zero)) return true;

            var body = anchor - wrist;
            var back = body.sqrMagnitude > .0001f ? body.normalized : -(wristRotation * Vector3.forward);
            // Do not snap a long tool to the shoulder. Search only within a
            // 20 cm local envelope for a genuinely clear presentation pose.
            // Prefer withdrawal toward the body and modest tangential slide.
            // An impossible raw pose uses the existing explicit visibility
            // mask, with zero displacement and exact tracking on return.
            const float maxOffset = .20f;
            Vector3 side = Vector3.Cross(Vector3.up, back).normalized;
            if (side.sqrMagnitude < .01f) side = wristRotation * Vector3.right;
            Vector3 up = Vector3.Cross(back, side).normalized;
            Vector3 safe = Vector3.zero;
            bool found = false;
            for (int ring = 1; ring <= 4 && !found; ring++)
            {
                float distance = maxOffset * ring / 4f;
                for (int direction = 0; direction < 5; direction++)
                {
                    Vector3 ray = direction switch
                    {
                        1 => (back + side * .75f).normalized,
                        2 => (back - side * .75f).normalized,
                        3 => (back + up * .75f).normalized,
                        4 => (back - up * .75f).normalized,
                        _ => back
                    };
                    var candidate = ray * distance;
                    if (!Clear(candidate)) continue;
                    safe = candidate;
                    found = true;
                    break;
                }
            }
            if (!found) return false;

            // Contract the legal local bracket toward raw tracking. Every
            // returned candidate has passed all contact and reach predicates.
            Vector3 blocked = Vector3.zero;
            for (int i = 0; i < 5; i++)
            {
                var middle = (safe + blocked) * .5f;
                if (Clear(middle)) safe = middle;
                else blocked = middle;
            }
            shift = safe;
            return true;
        }
    }
}
