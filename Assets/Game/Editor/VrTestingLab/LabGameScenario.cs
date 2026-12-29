#if UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

namespace Podz.EditorLab
{
    // All changes to the game below originate with the simulated input device.
    // Unity objects are used for observations and to aim, never to invoke gameplay.
    public static partial class LabGameScenario
    {
        public static bool Supports(string scenario) =>
            IsKitchenTest(scenario) ||
            scenario == "Test Controllers" || scenario == "Test Movement" || scenario == "Test Belt" || scenario == "Test Elixir Belt" || scenario == "Test Hybrid Main" || scenario == "Test Hybrid Dungeon" || scenario == "Test Hybrid Merchant" || scenario == "Test Foley" ||
            scenario == "Test Inventory" || scenario == "Test Slime Face" || scenario == "Test Slime Face Right" || scenario == "Test Status HUD" || scenario == "Test Cheats" ||
            scenario == "Test Floor" || scenario == "Test Ordinary Full" || scenario == "Test Slime" || scenario == "Test Dragon Defense" || scenario == "Test Mushroom" || scenario == "Test Ordinary Progression" || scenario == "Test Mandrake" || scenario == "Test Dragon Phase One" || scenario == "Test Basilisk" || scenario == "Test Dragon Full" || scenario == "Test Mimic" || scenario == "Test Living Armor" || scenario == "Test Ruins Corridor" || scenario == "Test Armor Blade Audit" || scenario == "Test Ordinary Six Hunts" || scenario == "Stage2 Fixed Views";

        public static IEnumerator Run(string scenario, Action<VrInputFrame> send, Action<string> capture,
            Action<string, bool, string> check)
        {
            if (!Supports(scenario)) throw new ArgumentOutOfRangeException(nameof(scenario));
            if (send == null || check == null) throw new ArgumentNullException(send == null ? nameof(send) : nameof(check));
            var runner = new Runner(send, capture, check);
            return runner.Run(scenario);
        }

        sealed partial class Runner
        {
            readonly Action<VrInputFrame> send;
            readonly Action<string> capture;
            readonly Action<string, bool, string> check;
            VrInputFrame frame = VrInputFrame.Neutral();
            bool reached;
            public Runner(Action<VrInputFrame> send, Action<string> capture, Action<string, bool, string> check)
            { this.send = send; this.capture = capture; this.check = check; }

            static PlayerRig P => PlayerRig.I;
            static DungeonManager D => DungeonManager.I;
            static bool Steady => P != null && P.IsXR && P.Health != null && !P.Health.IsDead && Fader.I != null && !Fader.I.Busy;
            static Vector3 Flat(Vector3 value) { value.y = 0f; return value; }

            void Shot(string step) => capture?.Invoke(step);

            IEnumerator Hold(string label, float seconds)
            {
                var until = Time.realtimeSinceStartup + seconds;
                frame.label = label; frame.frames = 1;
                do { send(frame); yield return null; } while (Time.realtimeSinceStartup < until);
            }

            IEnumerator WaitFor(string label, Func<bool> predicate, float seconds)
            {
                var until = Time.realtimeSinceStartup + seconds;
                frame.label = label; frame.frames = 1;
                while (!predicate() && Time.realtimeSinceStartup < until)
                { send(frame); yield return null; }
                reached = predicate();
            }

            void Neutral() { frame = VrInputFrame.Neutral(); }
            void StickL(Vector2 value, bool click = false)
            { var left = frame.left; left.stick = value; left.stickClick = click; frame.left = left; }
            void StickR(Vector2 value)
            { var right = frame.right; right.stick = value; frame.right = right; }

            void RightHand(Vector3 worldTarget, bool contact, float trigger = 0f, float grip = 0f)
            {
                var right = frame.right;
                var pose = right.pose;
                var anchor = P.Offset.TransformPoint(new Vector3(.34f, 1.26f, .34f));
                var direction = worldTarget - anchor;
                if (contact) pose.position = P.Offset.InverseTransformPoint(worldTarget);
                if (direction.sqrMagnitude > .00001f)
                    pose.rotation = Quaternion.LookRotation(P.Offset.InverseTransformDirection(direction.normalized));
                right.pose = pose;
                right.trigger = trigger;
                right.grip = grip;
                frame.right = right;
            }

            IEnumerator Walk(Vector3 to, string label, float radius, float seconds)
            {
                var end = Time.realtimeSinceStartup + seconds;
                reached = false;
                while (Steady && Time.realtimeSinceStartup < end)
                {
                    var delta = Flat(to - P.Feet);
                    if (delta.magnitude <= radius) { reached = true; break; }
                    var headForward = Flat(P.HeadForward).normalized;
                    var headRight = Vector3.Cross(Vector3.up, headForward);
                    var axis = new Vector2(Vector3.Dot(headRight, delta), Vector3.Dot(headForward, delta));
                    StickL(Vector2.ClampMagnitude(axis * 2.4f, .9f));
                    frame.label = label; frame.frames = 1; send(frame);
                    yield return null;
                }
                StickL(Vector2.zero);
                yield return Hold(label + "-neutral", .12f);
                reached = reached || (Steady && Flat(P.Feet - to).magnitude <= radius);
            }

            IEnumerator Trigger(Pressable target, string label)
            {
                if (target == null || !target.Interactable || !Steady)
                {
                    check(label, false, "Target missing, disabled, or non-XR");
                    yield break;
                }
                var pos = target.transform.position;
                var anchor = P.Offset.TransformPoint(new Vector3(.34f, 1.26f, .34f));
                bool close = Vector3.Distance(anchor, pos) <= .63f;
                RightHand(pos, close);
                yield return Hold(label + "-aim", .18f);
                RightHand(pos, close, 1f);
                yield return Hold(label + "-trigger", .09f);
                RightHand(pos, close);
                yield return Hold(label + "-release", .12f);
            }

            static Pressable Button(string label)
            {
                var panel = GameObject.Find("Меню разработчика VR");
                if (panel == null) return null;
                // Older test scenarios identify the same four buttons by their former captions.
                if (label.StartsWith("Этаж ", StringComparison.Ordinal) && int.TryParse(label.Substring(5), out int floor) && floor >= 1 && floor <= 4)
                    label = DungeonManager.FloorDisplayName(floor);
                if (label == "Восстановить HP") label = "Восстановить здоровье";
                foreach (var b in panel.GetComponentsInChildren<Pressable>())
                    if (b.Label != null && string.Equals(b.Label.text, label, StringComparison.Ordinal)) return b;
                return null;
            }

            IEnumerator OpenCheats(string step)
            {
                Neutral();
                yield return Hold(step + "-neutral-before", .15f);
                if (!DebugOverlay.VrMenuOpen)
                {
                    StickL(Vector2.zero, true);
                    yield return Hold(step + "-hold-left-stick-click", .80f);
                    StickL(Vector2.zero);
                    yield return Hold(step + "-left-stick-release", .14f);
                }
                reached = DebugOverlay.VrMenuOpen;
                check(step, reached, "long left-stick click, expected VR test profile menu");
            }

            public IEnumerator Run(string scenario)
            {
                yield return WaitFor("observe-real-xr-first", () => Steady, 25f);
                check("XR-rig-ready", reached, "PlayerRig.IsXR; player alive; initial fade finished");
                if (!reached) yield break;
                switch (scenario)
                {
                    case "Test Kitchen Load":
                    case "Test Kitchen":
                    case "Test Kitchen Sweep":
                    case "Test Kitchen Ladle":
                        yield return KitchenTest(scenario);
                        break;
                    case "Test Controllers": yield return Controllers(); break;
                    case "Test Movement": yield return Movement(); break;
                    case "Test Belt": yield return Belt(); break;
                    case "Test Elixir Belt": yield return ElixirBelt(); break;
                    case "Test Hybrid Main": yield return HybridMain(); break;
                    case "Test Hybrid Dungeon": yield return HybridDungeon(); break;
                    case "Test Hybrid Merchant": yield return HybridMerchant(); break;
                    case "Test Foley": yield return Foley(); break;
                    case "Test Inventory": yield return Inventory(); break;
                    case "Test Status HUD": yield return StatusHud(); break;
                    case "Test Cheats": yield return Cheats(); break;
                    case "Test Floor": yield return Floor(); break;
                    case "Test Slime": yield return OrdinarySlime(); break;
                    case "Test Slime Face": yield return SlimeFaceProbe(); break;
                    case "Test Slime Face Right": yield return SlimeFaceProbe(true); break;
                    case "Test Mushroom": yield return OrdinaryMushroom(true); break;
                    case "Test Ordinary Progression": yield return OrdinaryProgression(); break;
                    case "Test Ordinary Full": yield return OrdinaryFull(); break;
                    case "Test Mandrake": yield return MandrakeTestEntry(); break;
                    case "Test Dragon Phase One": yield return DragonPhaseOneEntry(); break;
                    case "Test Basilisk": yield return BasiliskTestEntry(); break;
                    case "Test Dragon Full": yield return DragonFullEntry(); break;
                    case "Test Mimic": yield return MimicViaFortress(); break;
                    case "Test Living Armor": yield return ArmorViaFortress(); break;
                    case "Test Dragon Defense": yield return DragonTestEntry(); break;
                    case "Test Ruins Corridor": yield return TestRuinsCorridor(); break;
                    case "Test Armor Blade Audit": yield return ArmorBladeAuditEntry(); break;
                    case "Stage2 Fixed Views": yield return Stage2FixedViews(); break;
                    case "Test Ordinary Six Hunts": yield return OrdinarySixHunts(); break;
                }
                Neutral();
                yield return Hold("return-inputs-to-neutral", .16f);
            }

            IEnumerator Controllers()
            {
                var baseHead = P.HeadPos;
                var baseLeft = P.Left.transform.position;
                var baseRight = P.Right.transform.position;
                var head = frame.head; head.position.y = 1.08f;
                head.rotation = Quaternion.Euler(12, 24, 0); frame.head = head;
                var left = frame.left; var lp = left.pose; lp.position += new Vector3(-.12f, .18f, .22f);
                lp.rotation = Quaternion.Euler(10, -20, 7); left.pose = lp; frame.left = left;
                var right = frame.right; var rp = right.pose; rp.position += new Vector3(.13f, -.10f, .28f);
                rp.rotation = Quaternion.Euler(-14, 18, -12); right.pose = rp; frame.right = right;
                yield return Hold("crouch-look-and-two-hands", .42f);
                check("head-crouch", baseHead.y - P.HeadPos.y > .38f, $"{baseHead.y:0.000}->{P.HeadPos.y:0.000} m");
                check("independent-left-and-right-hands",
                    (P.Left.transform.position - baseLeft).magnitude > .15f && (P.Right.transform.position - baseRight).magnitude > .15f
                    && (P.Right.transform.position - P.Left.transform.position).magnitude > .45f,
                    $"left={P.Left.transform.position}, right={P.Right.transform.position}");
                Shot("controller-crouch-both-hands");
            }

            IEnumerator Movement()
            {
                var start = P.Feet;
                StickL(new Vector2(0f, .60f)); yield return Hold("walk-real-left-stick", .72f);
                var travelled = Flat(P.Feet - start).magnitude;
                check("left-xri-stick-component", P.Left.StickInput != null && P.Left.StickInput.Axis.inputAction.controls.Count > 0 && P.Left.StickInput.Value.y > .35f && P.Right.StickInput.Value.sqrMagnitude < .01f, $"left={P.Left.StickInput?.Value}, right={P.Right.StickInput?.Value}");
                StickL(Vector2.zero); yield return Hold("walk-neutral-settle", .22f);
                var stationaryStart = P.Feet;
                yield return Hold("walk-neutral-still", .25f);
                var drift = Flat(P.Feet - stationaryStart).magnitude;
                check("left-stick-walk", travelled > .30f, $"distance={travelled:0.000} m; requires clear starting space");
                check("release-stops", drift < .06f, $"drift={drift:0.000} m");
                var f0 = Flat(P.HeadForward);
                StickR(new Vector2(.95f, 0f)); yield return Hold("right-stick-turn", .38f);
                check("right-xri-stick-component", P.Right.StickInput != null && P.Right.StickInput.Axis.inputAction.controls.Count > 0 && P.Right.StickInput.Value.x > .7f && P.Left.StickInput.Value.sqrMagnitude < .01f, $"left={P.Left.StickInput?.Value}, right={P.Right.StickInput?.Value}");
                StickR(Vector2.zero); yield return Hold("right-stick-neutral", .15f);
                var turn = Vector3.Angle(f0, Flat(P.HeadForward));
                check("right-stick-turn", turn > 15f && turn < 60f, $"turn={turn:0.0} deg");
                var l = frame.left; l.stickClick = true; frame.left = l;
                yield return Hold("left-click-only", .12f);
                check("left-stick-click", P.Left.StickInput.Pressed && !P.Right.StickInput.Pressed, "XRI left press only");
                l.stickClick = false; frame.left = l; var r = frame.right; r.stickClick = true; frame.right = r;
                yield return Hold("right-click-only", .12f);
                check("right-stick-click", !P.Left.StickInput.Pressed && P.Right.StickInput.Pressed, "XRI right press only");
                r.stickClick = false; frame.right = r; yield return Hold("both-sticks-released", .12f);
                check("both-clicks-release", !P.Left.StickInput.Pressed && !P.Right.StickInput.Pressed, "both released");
                Shot("movement-after-real-input");
                // No movement may resume merely because a previously held stick is tracked again.
                var lost=frame.left; lost.pose.tracked=false; lost.stick=new Vector2(0f,-.7f); frame.left=lost;
                yield return Hold("left-tracking-lost-held-stick",.25f);
                var lossStart=P.Feet;
                yield return Hold("left-tracking-loss-stationary",.20f);
                check("lost-stick-stops",Flat(P.Feet-lossStart).magnitude < .06f,"lost-left drift="+Flat(P.Feet-lossStart).magnitude.ToString("F3"));
                lost.pose.tracked=true; frame.left=lost;
                var beforeRecovery=P.Feet;
                yield return Hold("restore-with-held-stick",.32f);
                float rearmDrift=Flat(P.Feet-beforeRecovery).magnitude;
                check("recovery-needs-neutral",rearmDrift<.06f,"held-stick displacement="+rearmDrift.ToString("F3")+" m");
                StickL(Vector2.zero); yield return Hold("restore-neutral",.22f);
                var afterNeutral=P.Feet;
                StickL(new Vector2(0,-.7f)); yield return Hold("fresh-left-stick",.28f);
                check("fresh-stick-resumes",Flat(P.Feet-afterNeutral).magnitude>.10f,"fresh displacement="+Flat(P.Feet-afterNeutral).magnitude.ToString("F3")+" m");
                Neutral(); yield return Hold("neutral-after-recovery",.15f);
                Shot("movement-tracking-recovery");
            }

            static Pressable FindBasementEntrance()
            {
                foreach (var b in UnityEngine.Object.FindObjectsByType<Pressable>(FindObjectsSortMode.None))
                {
                    if (b.Label == null || !b.Interactable ||
                        !string.Equals(b.Label.text.Trim(), "Войти в подземелье", StringComparison.Ordinal)) continue;
                    for (var t = b.transform.parent; t != null; t = t.parent)
                        if (t.name == "Basement") return b;
                }
                return null;
            }

            IEnumerator EnterOrdinaryDungeon()
            {
                reached = false;
                if (!Steady || D == null || DebugOverlay.TestMode || Guide.God)
                {
                    check("ordinary-dungeon-profile", false, "Ordinary living XR lab player required; no debug profile or God mode");
                    yield break;
                }

                if (!D.InDungeon)
                {
                    var entrance = FindBasementEntrance();
                    if (entrance == null)
                    {
                        check("ordinary-basement-button", false, "Basement/Войти в подземелье Pressable missing");
                        yield break;
                    }
                    var target = entrance.transform.position;
                    var front = -Flat(entrance.transform.forward).normalized;
                    if (front.sqrMagnitude < .5f) front = Flat(P.Feet - target).normalized;
                    var approach = target + front * .80f;
                    var close = target + front * .43f;
                    yield return Walk(approach, "ordinary-walk-to-basement-front", .22f, 9f);
                    if (!reached && Steady && !HudPanel.ModalOpen) yield return WalkHallToMerchant(approach);
                    if (Steady) yield return Walk(close, "ordinary-walk-into-trigger-reach", .12f, 4f);
                    // Use a real tracked crouch when our virtual head remains too high for the button.
                    if (Steady && P != null && Vector3.Distance(P.HeadPos, target) > .86f &&
                        Flat(P.Feet - target).magnitude < 1.10f)
                    {
                        var head = frame.head;
                        float height = target.y - (P.HeadPos.y - head.position.y);
                        head.position.y = Mathf.Clamp(height, 1.24f, Mathf.Max(1.24f, head.position.y));
                        frame.head = head;
                        yield return Hold("ordinary-basement-tracked-crouch-to-reach", .24f);
                    }
                    var headDistance = P == null ? float.PositiveInfinity : Vector3.Distance(P.HeadPos, target);
                    check("ordinary-basement-in-reach", Steady && headDistance <= .86f,
                        $"head to entrance={headDistance:0.00} m; real stick approach");
                    if (!Steady || headDistance > .86f || entrance == null)
                    {
                        reached = false;
                        Shot("ordinary-basement-approach-blocked");
                        yield break;
                    }
                    var desired = Flat(target - P.HeadPos);
                    if (desired.sqrMagnitude > .025f)
                    {
                        var head = frame.head;
                        head.rotation = Quaternion.LookRotation(P.Offset.InverseTransformDirection(desired.normalized));
                        frame.head = head;
                    }
                    yield return Hold("ordinary-look-at-basement-button", .20f);
                    Shot("ordinary-basement-before-trigger");

                    // Touch just in front of this one button. HandController resolves the
                    // production overlap and Trigger dispatch, not a direct Press() call.
                    var touch = target + front * .035f;
                    RightHand(touch, true);
                    yield return Hold("ordinary-basement-aim-close", .18f);
                    RightHand(touch, true, trigger: 1f);
                    yield return Hold("ordinary-basement-trigger-down", .07f);
                    Neutral();
                    yield return Hold("ordinary-basement-trigger-up", .13f);
                }

                // Cold imports may spend more than 25 s inside one loading frame; wait for the real fade to complete.
                yield return WaitFor("ordinary-wait-floor-one", () => D != null && D.InDungeon && D.Level == 1 && Steady, 120f);
                check("ordinary-floor-one-arrival", reached,
                    $"floor={D?.Level}; dungeon={D?.InDungeon}; steady={Steady}; normal profile");
                if (!reached) { Shot("ordinary-basement-transition-failed"); yield break; }

                if (HuntIntro.Open)
                {
                    yield return Hold("ordinary-hunt-intro-apparent", .34f);
                    var hand = frame.right; hand.primary = true; frame.right = hand;
                    yield return Hold("ordinary-intro-confirm-A", .10f);
                    hand.primary = false; frame.right = hand;
                    yield return Hold("ordinary-intro-release-A", .14f);
                    yield return WaitFor("ordinary-intro-dismissed", () => !HuntIntro.Open && Steady, 3f);
                    check("ordinary-onboarding-confirmed", reached, "actual right-controller A press");
                    if (!reached) yield break;
                }
                reached = D != null && D.InDungeon && D.Level == 1 && Steady && !HuntIntro.Open;
                Shot("ordinary-floor-one-first-frame");
                yield return Hold("ordinary-floor-one-observation", .17f);
            }

            // Isolated rendering probe, not an ordinary fight: explicitly apply each status
            // at the same camera pose after the real entrance. Native Game View capture, no resize.
            IEnumerator StatusHud()
            {
                yield return EnterOrdinaryDungeon();
                if (!reached || P == null || !Steady) yield break;
                var overlay = P.Cam.transform.Find("StatusOverlay/Overlay")?.GetComponent<Renderer>();
                if (overlay == null) { check("status-overlay-present", false, "Missing status renderer"); yield break; }
                var cases = new[] { Status.Spores, Status.Slowed, Status.Petrified, Status.Stunned };
                foreach (var status in cases)
                {
                    float hp = P.Health.HP;
                    P.Health.Apply(status, 3f);
                    for (int i = 0; i < 8; i++) { SlimeInput("status-visual-probe-" + status); yield return null; }
                    var block = new MaterialPropertyBlock();
                    overlay.GetPropertyBlock(block);
                    string shader = overlay.sharedMaterial.shader.name;
                    bool edge = shader == "Podz/DamageEdges";
                    float alpha = block.GetColor(edge ? "_Tint" : "_Color").a;
                    check("status-" + status + "-edge-and-cap", overlay.enabled && edge && alpha > 0 && alpha <= .181f,
                        $"shader={shader}; alpha={alpha:F3}; active={P.Health.Has(status)}; pose={P.Cam.transform.position}/{P.Cam.transform.rotation}; FOV={P.Cam.fieldOfView}; screen={Screen.width}x{Screen.height}");
                    check("status-" + status + "-gameplay", P.Health.Has(status) && Mathf.Approximately(P.Health.HP, hp),
                        $"HP={hp}->{P.Health.HP}; multiplier={P.Health.MoveMultiplier:F2}");
                    if (status == Status.Spores)
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(VrLabSession.OutputDirectory, "status-spores-native.png"), 1);
                    for (int i = 0; i < 8; i++) { SlimeInput("status-visual-screenshot-" + status); yield return null; }
                    P.Health.Clear(status);
                    for (int i = 0; i < 3; i++) { SlimeInput("status-visual-clear-" + status); yield return null; }
                }
            }

            IEnumerator Inventory()
            {
                yield return EnterOrdinaryDungeon();
                if (!reached) yield break;
                if (D == null || !D.InDungeon)
                { check("inventory-setup", false, "Start in dungeon through its normal entrance, then run this scenario"); yield break; }
                if (!P.Tools.TryGetValue(ToolType.Spatula, out var item) || item == null || item.Home == null || !item.IsHome)
                { check("inventory-setup", false, "Spatula must be in its normal holster"); yield break; }
                var at = item.Home.position;
                RightHand(at, true, grip: 0f); yield return Hold("spatula-hand-at-holster", .20f);
                var lost = frame.right;
                var lostPose = lost.pose;
                lostPose.tracked = false; lost.pose = lostPose; lost.grip = 1f; frame.right = lost;
                yield return Hold("grip-pressed-while-tracking-lost", .25f);
                check("invalid-tracking-does-not-grab", P.Right.HeldTool == null && item.IsHome, $"holder={item.Holder?.name ?? "-"}");
                lostPose.tracked = true; lost.pose = lostPose; frame.right = lost;
                yield return Hold("recover-with-grip-still-pressed", .25f);
                check("recovery-does-not-fire-phantom-grip", P.Right.HeldTool == null && item.IsHome, $"holder={item.Holder?.name ?? "-"}");
                RightHand(at, true, grip: 0f); yield return Hold("release-then-retry-real-grip", .25f);
                RightHand(at, true, grip: 1f); yield return Hold("spatula-grip", .15f);
                check("grip-takes-spatula", P.Right.HeldTool == item, $"holder={item.Holder?.name ?? "-"}");
                if (P.Right.HeldTool != item) yield break;
                RightHand(P.Offset.TransformPoint(new Vector3(.28f, 1.28f, .42f)), true, grip: 1f);
                yield return Hold("spatula-lift", .24f); Shot("spatula-held");
                RightHand(item.Home.position, true, grip: 1f); yield return Hold("spatula-return-to-holster", .23f);
                RightHand(item.Home.position, true, grip: 0f); yield return Hold("spatula-grip-release", .26f);
                check("release-returns-to-holster", P.Right.HeldTool == null && item.IsHome, $"released={P.Right.HeldTool == null}; holstered={item.IsHome}");
                Shot("spatula-holstered");
            }


            // Ordinary hunt: all actions are routed through the virtual input frame.
            bool SlimeLive => Steady && D != null && D.InDungeon && D.Level == 1 && !DTime.Paused &&
                !DebugOverlay.TestMode && !Guide.God;

            void SlimeInput(string label)
            {
                frame.label = label; frame.frames = 1; send(frame);
            }

            IEnumerator SlimeFrames(string label, int frames)
            {
                for (int i = 0; i < frames && SlimeLive; i++)
                { SlimeInput(label); yield return null; }
            }

            void SlimeSteer(Vector3 delta, float speed = .94f)
            {
                var forward = Flat(P.HeadForward).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                var axis = new Vector2(Vector3.Dot(right, delta), Vector3.Dot(forward, delta));
                StickL(axis.sqrMagnitude > .0001f ? axis.normalized * speed : Vector2.zero);
            }

            void SlimeLook(Vector3 point)
            {
                var look = point - P.HeadPos;
                if (look.sqrMagnitude < .01f || Flat(look).sqrMagnitude < .01f) return;
                var head = frame.head;
                var goal = Quaternion.Inverse(P.Offset.rotation) * Quaternion.LookRotation(look, Vector3.up);
                head.rotation = Quaternion.RotateTowards(head.rotation, goal, 12f);
                frame.head = head;
            }

            void SlimeRestHand()
            {
                var hand = frame.right;
                hand.pose = new VrPose(new Vector3(.26f, .90f, .31f), Quaternion.identity);
                hand.grip = 1f; hand.trigger = 0f; frame.right = hand;
            }

            static BoxCollider SlimeBody(Slime slime)
            {
                if (slime == null) return null;
                foreach (var hit in slime.GetComponentsInChildren<HitZone>())
                    if (hit.Owner == slime && hit.Zone == Zone.Body && hit.TryGetComponent<BoxCollider>(out var body))
                        return body;
                return null;
            }

            int SlimeRoom()
            {
                int room = D.RoomIndexAt(P.Feet);
                if (room >= 0) return room;
                // The walk may start in a corridor. Recover the closest live room, not a hardcoded world coordinate.
                float nearest = float.PositiveInfinity;
                for (int i = 0; i < D.Layout.Rooms.Count; i++)
                {
                    float d = Flat(D.RoomCenter(i) - P.Feet).sqrMagnitude;
                    if (d < nearest) { nearest = d; room = i; }
                }
                return room;
            }

            int[] SlimeRoomParents(DungeonSourcePlan plan, int start)
            {
                var parent = new int[plan.Rooms.Count];
                for (int i = 0; i < parent.Length; i++) parent[i] = -1;
                parent[start] = start;
                var open = new System.Collections.Generic.Queue<int>();
                open.Enqueue(start);
                while (open.Count != 0)
                {
                    int current = open.Dequeue();
                    foreach (var edge in plan.Edges)
                    {
                        int next = edge.x == current ? edge.y : edge.y == current ? edge.x : -1;
                        if (next < 0 || next >= parent.Length || parent[next] >= 0) continue;
                        parent[next] = current; open.Enqueue(next);
                    }
                }
                return parent;
            }

            static int SlimeHops(int current, int start, int[] parent)
            {
                if (current < 0 || current >= parent.Length || parent[current] < 0) return -1;
                int hops = 0;
                for (int i = current; i != start; i = parent[i]) hops++;
                return hops;
            }

            Vector3? SlimeDetour(Vector3 to, int room)
            {
                if (room < 0 || ClearRouteSegment(P.Feet, to)) return null;
                var bounds = D.RoomFlatBounds(room);
                var center = bounds.center;
                center.y = P.Feet.y;
                Vector3? best = null;
                float cost = float.PositiveInfinity;
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                {
                    var p = center + new Vector3(x * (bounds.extents.x - .8f) / 2f, 0,
                        z * (bounds.extents.z - .8f) / 2f);
                    float d = Flat(p - P.Feet).magnitude + Flat(to - p).magnitude;
                    if (d >= cost || !ClearRouteSegment(P.Feet, p) || !ClearRouteSegment(p, to)) continue;
                    best = p; cost = d;
                }
                return best;
            }

            IEnumerator SlimeWalk(Vector3 to, string label, float until, float radius = .22f)
            {
                reached = false;
                for (int i = 0; i < 850 && SlimeLive && Time.realtimeSinceStartup < until; i++)
                {
                    var delta = Flat(to - P.Feet);
                    if (delta.magnitude <= radius) { reached = true; break; }
                    SlimeLook(P.HeadPos + delta);
                    SlimeSteer(delta, delta.magnitude < .40f ? .50f : .91f);
                    SlimeInput(label); yield return null;
                }
                StickL(Vector2.zero);
                yield return SlimeFrames(label + "-neutral", 2);
                reached = reached || (SlimeLive && Flat(to - P.Feet).magnitude <= radius);
            }

            IEnumerator SlimeWalkRooms(int start, int goal, int[] parent, float until)
            {
                reached = start == goal;
                if (reached) yield break;
                var route = new System.Collections.Generic.List<int>();
                for (int i = goal; i != start; i = parent[i]) route.Add(i);
                route.Add(start); route.Reverse();
                for (int i = 1; i < route.Count && SlimeLive && Time.realtimeSinceStartup < until; i++)
                {
                    int a = route[i - 1], b = route[i];
                    var src = D.RoomFlatBounds(a); var dst = D.RoomFlatBounds(b);
                    var dir = Flat(dst.center - src.center).normalized;
                    float srcHalf = Mathf.Abs(dir.x) > .5f ? src.extents.x : src.extents.z;
                    float dstHalf = Mathf.Abs(dir.x) > .5f ? dst.extents.x : dst.extents.z;
                    var mouthA = src.center + dir * (srcHalf - .48f);
                    var mouthB = dst.center - dir * (dstHalf - .52f);
                    var side = SlimeDetour(mouthA, a);
                    if (side.HasValue)
                    {
                        yield return SlimeWalk(side.Value, "slime-cave-detour-" + a, until);
                        if (!reached) yield break;
                    }
                    yield return SlimeWalk(mouthA, "slime-cave-exit-" + a, until);
                    if (!reached) yield break;
                    yield return SlimeWalk(mouthB, "slime-cave-enter-" + b, until, .17f);
                    if (!reached) yield break;
                }
                reached = SlimeLive && D.RoomIndexAt(P.Feet) == goal;
            }

            Vector3? SlimeDodge(Slime slime)
            {
                var forward = Flat(slime.Center - P.Feet).normalized;
                if (forward.sqrMagnitude < .1f) return null;
                var side = Vector3.Cross(Vector3.up, forward);
                var room = D.RoomIndexAt(P.Feet);
                foreach (float dir in new[] { 1f, -1f })
                {
                    var to = P.Feet + side * (.84f * dir);
                    if (room >= 0 && D.RoomIndexAt(to) != room) continue;
                    if (!ClearRouteSegment(P.Feet, to)) continue;
                    bool hazard = false;
                    foreach (var h in Hazard.All)
                        if (h != null && Flat(h.transform.position - to).magnitude < h.Radius + .20f)
                        { hazard = true; break; }
                    if (!hazard) return to;
                }
                return null;
            }

            // Natural attack; real controller inputs, horizontal head, no direct state writes.
            IEnumerator SlimeFaceProbe(bool rightOnly = false)
            {
                yield return EnterOrdinaryDungeon();
                if (!reached || !SlimeLive) { check("face-probe-entry", false, "ordinary entry failed"); yield break; }
                var plan = new DungeonSourcePlan { Floor = 1 };
                UpperCaves.DescribeBlocksForEditor(plan);
                int room = SlimeRoom();
                if (room < 0 || plan.Rooms.Count != D.Layout.Rooms.Count) { check("face-probe-route", false, "room graph unavailable"); yield break; }
                var parents = SlimeRoomParents(plan, room);
                Slime slime = null; int destination = -1; float best = float.PositiveInfinity;
                foreach (var m in MonsterRegistry.Alive)
                {
                    if (m is not Slime candidate || candidate.Dead || !candidate.Initialized) continue;
                    int r = D.RoomIndexAt(candidate.transform.position), hops = SlimeHops(r, room, parents);
                    if (hops < 0) continue;
                    float score = hops * 35f + Flat(candidate.Center-P.Feet).magnitude;
                    if (score < best) { slime = candidate; destination = r; best = score; }
                }
                if (slime == null) { check("face-probe-target", false, "no reachable slime"); yield break; }
                yield return SlimeWalkRooms(room, destination, parents, Time.realtimeSinceStartup+22f);
                if (!reached || !SlimeLive) { check("face-probe-route", false, "unable to reach target room"); yield break; }
                foreach (bool left in new[] {!rightOnly})
                {
                    string side = left ? "left" : "right";
                    float until = Time.realtimeSinceStartup+16f;
                    while (SlimeLive && slime != null && !slime.Dead && slime.State != "На лице" && Time.realtimeSinceStartup < until)
                    {
                        var delta = Flat(slime.Center-P.Feet);
                        if (delta.sqrMagnitude > .02f) SlimeLook(P.HeadPos+delta);
                        if (delta.magnitude > 1.3f && slime.State != "Прыжок" && slime.State != "Падает") SlimeSteer(delta,.70f);
                        else StickL(Vector2.zero);
                        SlimeInput("face-natural-attack-"+side); yield return null;
                    }
                    StickL(Vector2.zero);
                    bool attached = SlimeLive && slime != null && slime.State == "На лице";
                    check("face-natural-attach-"+side,attached,$"state={slime?.State}; headY={P.HeadForward.y:F3}; HP={P.Health.HP:F1}");
                    if (!attached) yield break;
                    MonsterGrabPoint grip = null;
                    foreach (var point in slime.GetComponentsInChildren<MonsterGrabPoint>()) if (point.Owner == slime && point.Active) { grip=point; break; }
                    if (grip == null) { check("face-active-grip-"+side,false,"no active grab point"); yield break; }
                    var ctrl = left ? P.Left : P.Right;
                    var cam = P.Cam; var viewport = cam.WorldToViewportPoint(slime.Center);
                    bool level = Mathf.Abs(P.HeadForward.y)<.0872f;
                    check("face-visible-level-"+side,level && viewport.z>0 && viewport.x>.10f && viewport.x<.9f && viewport.y>.10f && viewport.y<.9f,
                        $"headY={P.HeadForward.y:F3}; viewport={viewport}; center={slime.Center}; FOV={cam.fieldOfView}; screen={Screen.width}x{Screen.height}");
                    void Native(string name) => ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(VrLabSession.OutputDirectory,"face-"+side+"-"+name+".png"),1);
                    Native("attached");
                    var start = grip.transform.position + cam.transform.right * (left?-.10f:.10f);
                    var outward = (start-P.HeadPos).normalized;
                    var pull = (outward*.8f + Vector3.down*.6f).normalized;
                    void Pose(Vector3 position, float g)
                    {
                        var hand = left?frame.left:frame.right;
                        hand.pose = VirtualVrInput.FromWorldPose(position,cam.transform.rotation); hand.grip=g; hand.trigger=0;
                        if(left) frame.left=hand; else frame.right=hand;
                    }
                    Pose(start,0); yield return SlimeFrames("face-approach-"+side,6);
                    Pose(start,1); yield return SlimeFrames("face-grasp-"+side,6);
                    bool grabbed=ReferenceEquals(ctrl.Held,grip);
                    check("face-grasp-"+side,grabbed,$"real Grip; hand={ctrl.transform.position}; grip={grip.transform.position}; headY={P.HeadForward.y:F3}");
                    Native("grabbed");
                    var initial=slime.transform.position;
                    for(int i=1;i<=8;i++){Pose(start+pull*(.10f*i/8f),1);SlimeInput("face-half-pull-"+side);yield return null;}
                    float motion=Vector3.Distance(initial,slime.transform.position);
                    viewport=cam.WorldToViewportPoint(slime.Center);
                    check("face-progress-visible-"+side,grabbed && slime.State=="На лице" && motion>=.04f && viewport.z>0 && viewport.y>.10f && viewport.y<.9f,
                        $"actual root travel={motion:F3}m at 0.10m controller pull; state={slime.State}; viewport={viewport}");
                    Native("pull");
                    for(int i=1;i<=16;i++){Pose(start+pull*(.10f+.25f*i/16f),1);SlimeInput("face-outward-"+side);yield return null;}
                    bool detached = slime.State=="В руке" && ReferenceEquals(ctrl.Held,grip);
                    check("face-detached-"+side,detached,$"state={slime.State}; held={ReferenceEquals(ctrl.Held,grip)}; model-center to hand={Vector3.Distance(slime.Center,ctrl.transform.position):F3}m");
                    Native("detached");
                    Pose(start+pull*.35f,0); yield return SlimeFrames("face-release-"+side,8);
                    bool released=ctrl.Held==null && (slime.State=="Падает"||slime.State=="Оглушён");
                    check("face-release-"+side,released,$"state={slime.State}; free={ctrl.Held==null}; HP={P.Health.HP:F1}");
                    Native("released");
                    if(!released) yield break;
                    if(left) frame.left=VrInputFrame.Neutral().left; else frame.right=VrInputFrame.Neutral().right;
                }
            }
            IEnumerator SlimePeel(Slime slime)
            {
                MonsterGrabPoint grip = null;
                foreach (var point in slime.GetComponentsInChildren<MonsterGrabPoint>())
                    if (point.Owner == slime && point.Active) { grip = point; break; }
                if (grip == null || P.Left.Held != null) yield break;
                Vector3 start = grip.transform.position, outward = (start - P.HeadPos).normalized;
                StickL(Vector2.zero);
                for (int i = 0; i < 25 && SlimeLive && slime != null && !slime.Dead; i++)
                {
                    var hand = frame.left;
                    float travel = i < 8 ? 0f : Mathf.Clamp01((i - 7) / 13f) * .27f;
                    hand.pose = VirtualVrInput.FromWorldPose(start + outward * travel, P.Cam.transform.rotation);
                    hand.grip = i >= 4 && i < 21 ? 1f : 0f;
                    frame.left = hand;
                    SlimeInput(i < 4 ? "slime-face-grip-aim" : i < 21 ? "slime-face-grip-and-peel" : "slime-face-release");
                    yield return null;
                }
                frame.left = VrInputFrame.Neutral().left;
            }

            static bool SlimeHitGeometry(HitInfo hit, Tool tool, Slime slime, bool edge)
            {
                if (hit.Tool != tool || hit.Collider == null ||
                    !hit.Collider.TryGetComponent<HitZone>(out var zone) || zone.Owner != slime ||
                    !hit.Down || hit.Speed < Slime.MinimumSpatulaSpeed)
                    return false;
                float vertical = Mathf.Abs(Vector3.Dot(hit.BladeNormal.normalized, Vector3.up));
                return edge ? hit.Edge && vertical <= .45f : hit.Flat && vertical >= Mathf.Cos(45f * Mathf.Deg2Rad);
            }

            IEnumerator SlimeStroke(Slime slime, Tool tool, BoxCollider body, string label, float until, bool edge, SlimeObservation obs)
            {
                var localTip = tool.transform.InverseTransformPoint(tool.Tip.position);
                var initialTip = tool.Tip.position;
                var initialRotation = tool.transform.rotation;
                float start = Time.time, priorHit = Tool.LastHitTime;
                StickL(Vector2.zero);
                // Raise, roll above the target, settle, then swing down. The input
                // drives the real hand; no tool transform writes or direct OnHit.
                for (int i = 0; i < 100 && SlimeLive && Time.realtimeSinceStartup < until; i++)
                {
                    if (slime == null || slime.Dead || body == null || !body.enabled || P.Right.HeldTool != tool) yield break;
                    if (slime.State == "Прыжок" || slime.State == "На лице" || slime.State == "Падает") yield break;
                    if (edge && (slime.State != "Оглушён" || slime.StateAge >= Slime.StunTime)) yield break;
                    float elapsed = Time.time - start;
                    var b = body.bounds;
                    var high = new Vector3(b.center.x, b.max.y + .34f, b.center.z);
                    var direction = Flat(b.center - P.Feet);
                    if (direction.sqrMagnitude < .025f) direction = Flat(P.HeadForward);
                    var rot = Quaternion.LookRotation(direction, Vector3.up);
                    if (edge) rot *= Quaternion.AngleAxis(90f, Vector3.forward);
                    if (elapsed < .10f) rot = initialRotation;
                    else if (elapsed < .20f) rot = Quaternion.Slerp(initialRotation, rot, (elapsed - .10f) / .10f);
                    bool descent = elapsed >= .32f;
                    if (descent)
                    {
                        float bladeVertical = Mathf.Abs(Vector3.Dot(tool.BladeNormal.normalized, Vector3.up));
                        if ((edge && bladeVertical > .45f) || (!edge && bladeVertical < Mathf.Cos(45f * Mathf.Deg2Rad)))
                        {
                            Debug.Log($"[Slime QA] Refused {label}: tracked blade vertical={bladeVertical:F2}, edge requested={edge}.");
                            yield break;
                        }
                    }
                    var tip = elapsed < .10f ? Vector3.Lerp(initialTip, high, elapsed / .10f) :
                        high - Vector3.up * (.42f * Mathf.Clamp01((elapsed - .32f) / .13f));
                    var handPosition = tip - rot * localTip;
                    if (Vector3.Distance(handPosition, P.HeadPos - Vector3.up * .27f) > .95f) yield break;
                    var hand = frame.right;
                    hand.pose = VirtualVrInput.FromWorldPose(handPosition, rot);
                    hand.grip = 1f; hand.trigger = 0f; frame.right = hand;
                    SlimeLook(b.center);
                    SlimeInput(label + (!descent ? "-raise-roll-hold" : edge ? "-edge-down" : "-flat-down"));
                    yield return null;
                    // Validate the observed production contact, not the requested pose.
                    if (!edge && slime != null && slime.State == "Оглушён" &&
                        slime.LastHuntDecision == "slime-stunned" && Tool.LastHitTime > priorHit &&
                        SlimeHitGeometry(Tool.LastHit, tool, slime, false))
                    {
                        obs.flatStun = true; obs.flatSpeed = Tool.LastHit.Speed;
                        obs.flatVertical = Mathf.Abs(Vector3.Dot(Tool.LastHit.BladeNormal.normalized, Vector3.up));
                        Shot("slime-first-flat-hit");
                        yield break;
                    }
                    if (elapsed >= .45f) yield break;
                }
            }
            sealed class SlimeObservation
            {
                public DeathReason? defeat;
                public DungeonLoot pickup;
                public int id;
                public Vector3 drop;
                public int freshJelly;
                public bool heldAtCapture, flatStun, edgeCut, dodge, face, inputAttack;
                public string decision = "-", state = "-";
                public float distance, hp, flatSpeed, edgeSpeed, flatVertical, edgeVertical;
                public bool Success => defeat == DeathReason.Captured && freshJelly > 0 && heldAtCapture && inputAttack &&
                    decision == "jelly-released" && flatStun && edgeCut;
                public string Detail =>
                    $"slime={id}; state={state}; decision={decision}; death={defeat}; jelly={freshJelly}; drop={drop}; " +
                    $"real-grip={heldAtCapture}; stroke={inputAttack}; flat-stun={flatStun} ({flatSpeed:F2}m/s, vertical={flatVertical:F2}); edge-cut={edgeCut} ({edgeSpeed:F2}m/s, vertical={edgeVertical:F2}); side-step={dodge}; face={face}; distance={distance:F2}; HP={hp:F1}";
            }

            IEnumerator FightOrdinarySlime(Slime slime, Tool tool, SlimeObservation obs, float deadline)
            {
                var body = SlimeBody(slime);
                if (body == null) yield break;
                var existing = new System.Collections.Generic.HashSet<DungeonLoot>();
                foreach (var item in DungeonLoot.All)
                    if (item != null && item.Id == ItemId.SlimeJelly) existing.Add(item);
                void Death(Monster target, DeathReason reason)
                {
                    if (target == null || target.Id != obs.id) return;
                    obs.defeat = reason; obs.decision = target.LastHuntDecision; obs.state = target.State;
                    obs.heldAtCapture = P != null && P.Right.HeldTool == tool && SlimeLive;
                    if (reason == DeathReason.Captured && target is Slime captured &&
                        SlimeHitGeometry(Tool.LastHit, tool, captured, true))
                    {
                        obs.edgeCut = true; obs.edgeSpeed = Tool.LastHit.Speed;
                        obs.edgeVertical = Mathf.Abs(Vector3.Dot(Tool.LastHit.BladeNormal.normalized, Vector3.up));
                    }
                    foreach (var loot in DungeonLoot.All)
                    {
                        if (loot == null || loot.Id != ItemId.SlimeJelly || loot.Amount <= 0 ||
                            existing.Contains(loot) || D.WorldRoot == null ||
                            !loot.transform.IsChildOf(D.WorldRoot)) continue;
                        obs.freshJelly += loot.Amount; obs.drop = loot.transform.position;
                        if (obs.pickup == null) obs.pickup = loot;
                    }
                }
                float until = Mathf.Min(deadline, Time.realtimeSinceStartup + 17f);
                Vector3? dodgeTo = null, detourTo = null;
                bool dodgePlanned = false;
                int repath = 0, swipes = 0, nextSwipe = 0, peels = 0;
                GameEvents.MonsterDied += Death;
                try
                {
                    while (SlimeLive && slime != null && !slime.Dead && !obs.defeat.HasValue &&
                        P.Right.HeldTool == tool && Time.realtimeSinceStartup < until)
                    {
                        string s = obs.state = slime.State;
                        obs.decision = slime.LastHuntDecision; obs.hp = P.Health.HP;
                        var center = body.enabled ? body.bounds.center : slime.Center;
                        var to = Flat(center - P.Feet);
                        obs.distance = to.magnitude;
                        float age = slime.StateAge;
                        bool stunned = s == "Оглушён";
                        bool winding = s == "Готовится";
                        if (s != "Готовится" && s != "Прыжок" && s != "Падает")
                        { dodgeTo = null; dodgePlanned = false; }

                        if (s == "На лице" && peels++ < 2)
                        {
                            obs.face = true;
                            yield return SlimePeel(slime);
                            continue;
                        }

                        bool clearHand = obs.distance >= .36f && obs.distance < 1.04f &&
                            !Rays.Blocked(P.HeadPos, center, P.transform);
                        bool open = stunned && age >= (obs.flatStun ? .40f : 0f) && age < 1.42f;
                        bool first = (s == "Покой" || s == "Преследует" || (winding && age < .48f));
                        if (clearHand && (open || first) && swipes < 8 && Time.frameCount >= nextSwipe)
                        {
                            obs.inputAttack = true;
                            yield return SlimeStroke(slime, tool, body, "slime-stroke-" + (++swipes), until, stunned, obs);
                            if (obs.defeat.HasValue || slime == null || slime.Dead) break;
                            nextSwipe = Time.frameCount + 7;
                            continue;
                        }

                        if (winding && !dodgePlanned && age < .70f)
                        {
                            dodgePlanned = true; dodgeTo = SlimeDodge(slime);
                            if (dodgeTo.HasValue) { obs.dodge = true; Shot("slime-natural-windup"); }
                        }
                        if (dodgeTo.HasValue)
                        {
                            var delta = Flat(dodgeTo.Value - P.Feet);
                            SlimeSteer(delta, delta.magnitude <= .055f ? 0f : .97f);
                        }
                        else if (s == "Прыжок" || s == "Падает" || s == "На лице" || (stunned && obs.distance < 1.04f))
                            StickL(Vector2.zero);
                        else if (obs.distance > .84f)
                        {
                            var toward = P.Feet + to.normalized * (obs.distance - .78f);
                            if (Time.frameCount >= repath)
                            { detourTo = SlimeDetour(toward, D.RoomIndexAt(P.Feet)); repath = Time.frameCount + 23; }
                            if (detourTo.HasValue && Flat(detourTo.Value - P.Feet).magnitude <= .24f) detourTo = null;
                            SlimeSteer(Flat((detourTo ?? toward) - P.Feet));
                        }
                        else if (obs.distance < .45f && to.sqrMagnitude > .001f)
                            SlimeSteer(-to, .55f);
                        else StickL(Vector2.zero);

                        SlimeLook(center);
                        SlimeRestHand();
                        SlimeInput(dodgeTo.HasValue ? "slime-strafe-out-of-jump" : "slime-track-by-left-stick");
                        yield return null;
                    }
                }
                finally { GameEvents.MonsterDied -= Death; }
                StickL(Vector2.zero);
                obs.hp = P != null && P.Health != null ? P.Health.HP : 0f;
                if (obs.Success)
                {
                    for (int i = 0; i < 8 && SlimeLive; i++)
                    { SlimeLook(obs.drop); SlimeInput("slime-inspect-physical-jelly"); yield return null; }
                }
            }


            // Continue using the same physical drop from the accepted kill, not a fresh lookup or inventory grant.
            IEnumerator StoreJelly(DungeonLoot jelly, Tool tool, bool ruins = false)
            {
                bool Active() => ruins ? RuinsLive && OrdinarySafe : SlimeLive;
                string Key(string step) => ruins ? "ordinary-ruins-" + step : step;
                IEnumerator Frames(string step, int count) => ruins ? RuinsFrames(step, count) : SlimeFrames(step, count);
                IEnumerator WalkTo(Vector3 goal, string step, float until, float radius) =>
                    ruins ? RuinsWalk(goal, step, until, radius) : SlimeWalk(goal, step, until, radius);
                var bag = BackpackView.I;
                ItemId lootId = jelly == null ? ItemId.SlimeJelly : jelly.Id;
                if (!Active() || jelly == null || bag == null || P.Left.Held != null ||
                    P.Right.HeldTool != tool || tool.Home == null || bag.IsHeld)
                {
                    check(Key("jelly-bag-setup"), false, "requires same live drop, worn bag, a held tool and free left hand");
                    Shot(Key("jelly-bag-setup-blocked")); yield break;
                }

                // Keep the original hunting tool in the right hand during the entire deposit.
                RightHand(P.Right.transform.position, true, grip: 1f);
                yield return Frames(Key("jelly-keep-original-tool"), 8);

                var h = frame.head; h.position.y = .93f; frame.head = h;
                yield return Frames(Key("jelly-crouch-and-settle"), 18);
                // SlimeSplitVisual intentionally hides its one legitimate reward, including
                // colliders and CanGrab, for .92 seconds of gameplay time. The lab can use
                // a fixed simulation step, so a fixed wall-clock/frame delay is not proof
                // that this presentation finished. Keep observing the very same reward.
                Collider LivePickupCollider()
                {
                    if (jelly == null || jelly.Amount <= 0) return null;
                    var rootCollider = jelly.GetComponent<Collider>();
                    if (rootCollider != null && rootCollider.enabled && rootCollider.gameObject.activeInHierarchy)
                        return rootCollider;
                    foreach (var candidate in jelly.GetComponentsInChildren<Collider>(true))
                        if (candidate.enabled && candidate.gameObject.activeInHierarchy) return candidate;
                    return null;
                }
                var col = LivePickupCollider();
                float presentationStarted = Time.time, realStarted = Time.realtimeSinceStartup;
                while (Active() && jelly != null && jelly.Amount > 0 &&
                    (col == null || !jelly.CanGrab(P.Left)) &&
                    Time.time - presentationStarted < (lootId == ItemId.MushroomLegs ? 3.5f : 2f) &&
                    Time.realtimeSinceStartup - realStarted < (lootId == ItemId.MushroomLegs ? 8f : 6f))
                {
                    StickL(Vector2.zero);
                    var left = frame.left; left.grip = left.trigger = 0f; left.stick = Vector2.zero; frame.left = left;
                    var right = frame.right; right.grip = 1f; right.trigger = 0f; right.stick = Vector2.zero; frame.right = right;
                    SlimeLook(jelly.transform.position);
                    yield return Frames(Key("jelly-wait-real-capture-presentation"), 1);
                    col = LivePickupCollider();
                }
                bool pickupReady = Active() && jelly != null && col != null && jelly.CanGrab(P.Left);
                check(Key("jelly-original-reward-ready"), pickupReady,
                    $"same captured drop; waited={Time.time - presentationStarted:F2}s game/{Time.realtimeSinceStartup - realStarted:F2}s real; live collider={col != null}");
                if (!pickupReady)
                {
                    check(Key("jelly-left-grip"), false, "same drop did not become grabbable after its presentation; no forced enable or replacement");
                    Shot(Key("jelly-pickup-missing")); yield break;
                }
                var delta = Flat(col.bounds.center - P.Feet);
                if (delta.magnitude > .66f)
                    yield return WalkTo(P.Feet + delta.normalized * (delta.magnitude - .54f),
                        Key("jelly-approach"), Time.realtimeSinceStartup + 4f, .12f);
                if (!Active() || col == null || jelly == null || Flat(col.bounds.center - P.Feet).magnitude > .77f)
                {
                    check(Key("jelly-left-grip"), false, "same drop outside left-hand reach");
                    Shot(Key("jelly-pickup-unreachable")); yield break;
                }

                var facing = Flat(P.HeadForward);
                if (facing.sqrMagnitude < .01f) facing = Flat(P.Body.forward);
                var q = Quaternion.LookRotation(facing, Vector3.up);
                void Hand(bool left, Vector3 at, float grip)
                {
                    var v = left ? frame.left : frame.right;
                    v.pose = VirtualVrInput.FromWorldPose(at, q);
                    v.trigger = 0f; v.grip = grip; v.stick = Vector2.zero; v.stickClick = false;
                    if (left) frame.left = v; else frame.right = v;
                }
                for (int i = 0; i < 13 && Active() && col != null; i++)
                {
                    // Re-read the physical collider position while the falling drop settles.
                    bool pressed = i >= 6;
                    if (P.Left.Held == null)
                        Hand(true, col.bounds.center, pressed ? 1f : 0f);
                    SlimeInput(pressed ? Key("jelly-physical-left-grip") : Key("jelly-left-aim"));
                    yield return null;
                }
                bool leftHeld = Active() && jelly != null && ReferenceEquals(P.Left.Held, jelly) && jelly.Holder == P.Left;
                check(Key("jelly-left-grip"), leftHeld, "original live drop through left-controller Grip");
                if (!leftHeld) { Shot(Key("jelly-left-grip-failed")); yield break; }
                if (!ruins && !ordinaryFullRoute)
                    check("xr-guide-take-bag", Guide.I != null && Guide.I.Tutorial.Active && Guide.I.ObjectiveVisible && !HintsToggle.On && Guide.I.ObjectiveShown.Contains("мешочку"),
                        Guide.I?.ObjectiveShown ?? "Guide missing");

                var carry = P.Feet + q * new Vector3(-.38f, .76f, .37f);
                Hand(true, carry, 1f);
                yield return Frames(Key("jelly-lift-left"), 9);
                bool rightHeld = Active() && P.Right.HeldTool == tool && !bag.IsHeld;
                check(Key("pouch-mounted-tool-preserved"), rightHeld, "right hand still holds the original tool; the pouch stays mounted");
                if (!rightHeld || jelly == null) yield break;
                if (!ruins && !ordinaryFullRoute)
                    check("xr-guide-deposit", Guide.I != null && Guide.I.Tutorial.Active && Guide.I.ObjectiveVisible && !HintsToggle.On && Guide.I.ObjectiveShown.Contains("мешочку"),
                        Guide.I?.ObjectiveShown ?? "Guide missing");

                int before = global::Podz.Inventory.Backpack.Count(lootId), amount = jelly.Amount, gained = 0;
                var offset = P.Left.transform.InverseTransformPoint(jelly.transform.position);
                SlimeLook((jelly.transform.position + bag.Opening) * .5f);
                Shot(Key("jelly-visible-left-pouch-mounted"));
                yield return Frames(Key("jelly-hold-separated-for-proof"), 9);
                void Reward(ItemId id, int n) { if (id == lootId) gained += n; }
                GameEvents.LootGained += Reward;
                try
                {
                    for (int i = 1; i <= 18 && Active() && jelly != null && !bag.IsHeld && P.Right.HeldTool == tool; i++)
                    {
                        Hand(true, Vector3.Lerp(carry, bag.Opening - q * offset, Mathf.Min(1f, i / 16f)), 1f);
                        SlimeLook(bag.Opening);
                        SlimeInput(Key("jelly-insert-one-handed-tool-retained"));
                        yield return null;
                    }
                }
                finally { GameEvents.LootGained -= Reward; }

                int after = global::Podz.Inventory.Backpack.Count(lootId);
                bool removed = jelly == null || !DungeonLoot.All.Contains(jelly);
                bool ok = Active() && removed && P.Left.Held == null && P.Right.HeldTool == tool &&
                    amount > 0 && gained == amount && after == before + amount;
                check(Key("jelly-deposit"), ok,
                    $"original removed={removed}; left now free={P.Left.Held == null}; right still holding original tool={P.Right.HeldTool == tool}; " +
                    $"backpack inventory={before}->{after}; loot-event delta={gained}; original amount={amount}");
                Shot(ok ? Key("jelly-stored-in-live-pouch") : Key("jelly-deposit-failed"));
                // Leave both inputs unchanged through a camera frame, then release the bag normally.
                yield return Frames(Key("jelly-result-camera-proof"), 30);
                check(Key("pouch-absorption-finished"), jelly == null, "original accepted loot object gone after the absorption animation");
                // Release the already-free loot hand before stowing: a held Grip can intentionally transfer the tool.
                var releasedLootHand = frame.left; releasedLootHand.grip = 0f; frame.left = releasedLootHand;
                yield return Frames(Key("loot-hand-grip-released"), 2);
                if (Active() && P.Right.HeldTool == tool)
                {
                    Hand(false, tool.Home.position, 1f);
                    yield return Frames(Key("jelly-return-tool-to-holder"), 8);
                    Hand(false, tool.Home.position, 0f);
                    yield return Frames(Key("jelly-release-tool-to-holder"), 12);
                }
            }



            // Runner fragment: add "Test Mushroom" to Supports and dispatch it to OrdinaryMushroom().
            // It uses the established ordinary-entry and live-cave routing helpers, never the slime hunt itself.
            static BoxCollider MushroomHead(Mushroom m)
            {
                if (m == null) return null;
                foreach (var hit in m.GetComponentsInChildren<HitZone>())
                    if (hit.Owner == m && hit.Zone == Zone.Head && hit.TryGetComponent<BoxCollider>(out var c))
                        return c;
                return null;
            }

            static bool MushroomOpen(string state) => state == "Устал" || state == "Загнан в угол";

            IEnumerator MushroomDownstroke(Mushroom m, BoxCollider cap, Tool net, float deadline)
            {
                const float armLimit = .94f;
                var localTip = net.transform.InverseTransformPoint(net.Tip.position);
                StickL(Vector2.zero);
                // The old pose at 1.11 m and a 1.23 m approach could not reach the cap plane.
                // Deep crouch is sent through the HMD input first, not through a Transform write.
                var crouch = frame.head; crouch.position.y = .88f; frame.head = crouch;
                for (int i = 0; i < 7 && SlimeLive && Time.realtimeSinceStartup < deadline; i++)
                {
                    if (m == null || m.Dead || cap == null || !cap.enabled ||
                        !MushroomOpen(m.State) || P.Right.HeldTool != net) yield break;
                    SlimeLook(cap.transform.TransformPoint(cap.center));
                    SlimeInput("mushroom-settle-deep-crouch");
                    yield return null;
                }
                if (m == null || m.Dead || cap == null || !cap.enabled ||
                    !MushroomOpen(m.State) || P.Right.HeldTool != net) yield break;
                var capCenter = cap.transform.TransformPoint(cap.center);
                var aim = Flat(capCenter - P.Feet);
                if (aim.sqrMagnitude < .04f) yield break;
                var facing = Quaternion.LookRotation(aim, Vector3.up);
                var shoulder = P.HeadPos - Vector3.up * .27f;
                var upperPalm = capCenter + Vector3.up * .32f - facing * localTip;
                var lowerPalm = capCenter - Vector3.up * .08f - facing * localTip;
                if (P.HeadPos.y - P.Feet.y > 1.03f ||
                    Vector3.Distance(upperPalm, shoulder) > armLimit - .02f ||
                    Vector3.Distance(lowerPalm, shoulder) > armLimit - .02f)
                {
                    Debug.Log($"[Mushroom QA] Reach rejected BEFORE stroke: eye={P.HeadPos.y-P.Feet.y:F2}; " +
                        $"high={Vector3.Distance(upperPalm,shoulder):F2}m; low={Vector3.Distance(lowerPalm,shoulder):F2}m; limit={armLimit:F2}m");
                    yield break;
                }

                var initialTip = net.Tip.position;
                var initialRotation = net.transform.rotation;
                float started = Time.time;
                bool beganDown = false;
                // Raise and align, then hold for longer than the production 100 ms velocity buffer.
                // The input drives the real grip with a timed downward 40 cm stroke crossing the cap center.
                for (int i = 0; i < 100 && SlimeLive && Time.realtimeSinceStartup < deadline; i++)
                {
                    if (m == null || m.Dead || cap == null || !cap.enabled ||
                        !MushroomOpen(m.State) || P.Right.HeldTool != net) yield break;
                    float elapsed = Time.time - started;
                    var center = cap.transform.TransformPoint(cap.center);
                    var direction = Flat(center - P.Feet);
                    if (direction.sqrMagnitude < .04f) yield break;
                    var goalRotation = Quaternion.LookRotation(direction, Vector3.up);
                    var high = center + Vector3.up * .32f;
                    bool down = elapsed >= .30f;
                    if (down && !beganDown)
                    {
                        float normalY = Vector3.Dot(net.BladeNormal.normalized, Vector3.up);
                        float above = Vector3.Dot(net.Tip.position - center, net.BladeNormal.normalized);
                        if (normalY < .9f || above < .20f)
                        {
                            Debug.Log($"[Mushroom QA] Refused descent: actual hoop up={normalY:F2}, height={above:F2}m.");
                            yield break;
                        }
                        beganDown = true;
                    }
                    var tip = elapsed < .16f ? Vector3.Lerp(initialTip, high, elapsed / .16f) :
                        high - Vector3.up * (.40f * Mathf.Clamp01((elapsed - .30f) / .18f));
                    var rot = elapsed < .16f ? Quaternion.Slerp(initialRotation, goalRotation, elapsed / .16f) : goalRotation;
                    var palm = tip - rot * localTip;
                    if (Vector3.Distance(palm, P.HeadPos - Vector3.up * .27f) > armLimit)
                    {
                        Debug.Log($"[Mushroom QA] Reach limit mid-stroke ({elapsed:F2}s), no capture credit.");
                        yield break;
                    }
                    var hand = frame.right;
                    hand.pose = VirtualVrInput.FromWorldPose(palm, rot);
                    hand.grip = 1f; hand.trigger = 0f; frame.right = hand;
                    SlimeLook(center);
                    SlimeInput(down ? "mushroom-hoop-sweeps-down-across-cap" : "mushroom-hoop-above-cap");
                    yield return null;
                    if (elapsed >= .49f) yield break;
                }
            }

            IEnumerator OrdinaryMushroom(bool stow = false)
            {
                yield return EnterOrdinaryDungeon();
                bool ordinary = reached && SlimeLive && SaveSystem.VrLabProfileActive && !SaveSystem.VrLabProfileCheats;
                check("mushroom-ordinary-profile", ordinary, "ordinary isolated XR; entered the caves by stick and Trigger");
                if (!ordinary) yield break;
                if (D.Layout == null || !P.Tools.TryGetValue(ToolType.Net, out var net) ||
                    net == null || net.Home == null || !net.IsHome || net.Tip == null)
                {
                    check("mushroom-real-net-grip", false, "net needs its ordinary holster in the loaded cave");
                    Shot("mushroom-missing-home-net"); yield break;
                }

                RightHand(net.Home.position, true, grip: 0f);
                yield return SlimeFrames("mushroom-net-holster-aim", 12);
                RightHand(net.Home.position, true, grip: 1f);
                yield return SlimeFrames("mushroom-net-holster-grip", 10);
                bool held = SlimeLive && P.Right.HeldTool == net && net.Holder == P.Right;
                check("mushroom-real-net-grip", held, "ordinary net held through a real right Grip edge");
                if (!held) { Shot("mushroom-net-grip-failed"); yield break; }

                void RestNet()
                {
                    var r = frame.right;
                    r.pose = new VrPose(new Vector3(.30f, Mathf.Min(1.24f, frame.head.position.y + .15f), .20f), Quaternion.identity);
                    r.grip = 1f; r.trigger = 0f; frame.right = r;
                }
                RestNet();
                var head = frame.head; head.position.y = 1.52f; frame.head = head;
                yield return SlimeFrames("mushroom-carry-net", 8);
                var plan = new DungeonSourcePlan { Floor = 1 };
                UpperCaves.DescribeBlocksForEditor(plan);
                bool match = plan.Rooms.Count > 0 && plan.Rooms.Count == D.Layout.Rooms.Count;
                if (match)
                {
                    var origin = D.RoomCenter(0) - Flat(plan.Rooms[0].center);
                    for (int i = 0; match && i < plan.Rooms.Count; i++)
                        match = Flat(D.RoomCenter(i) - origin - plan.Rooms[i].center).magnitude < .12f;
                }
                if (!match)
                {
                    check("mushroom-capture-by-net", false, "authored room graph not aligned to the runtime floor");
                    Shot("mushroom-map-mismatch"); yield break;
                }

                var excluded = new System.Collections.Generic.HashSet<int>();
                var diagnostics = new System.Collections.Generic.List<string>();
                float end = Time.realtimeSinceStartup + 48f;
                for (int attempt = 1; attempt <= 3 && SlimeLive && Time.realtimeSinceStartup < end; attempt++)
                {
                    int start = SlimeRoom();
                    if (start < 0) break;
                    int[] parent = SlimeRoomParents(plan, start);
                    Mushroom m = null; int destination = -1;
                    float best = float.PositiveInfinity;
                    foreach (var monster in MonsterRegistry.Alive)
                    {
                        if (monster is not Mushroom candidate || candidate.Dead || !candidate.Initialized ||
                            excluded.Contains(candidate.Id) || MushroomHead(candidate) == null) continue;
                        int room = D.RoomIndexAt(candidate.transform.position);
                        int hops = SlimeHops(room, start, parent);
                        if (hops < 0) continue;
                        float rank = 35f * hops + Flat(candidate.Center - P.Feet).magnitude;
                        if (hops == 0 && Rays.Blocked(P.HeadPos, candidate.Center, P.transform)) rank += 12f;
                        if (rank < best) { best = rank; m = candidate; destination = room; }
                    }
                    if (m == null) break;
                    int id = m.Id; excluded.Add(id);
                    yield return SlimeWalkRooms(start, destination, parent, Mathf.Min(end, Time.realtimeSinceStartup + 18f));
                    var cap = MushroomHead(m);
                    if (!reached || cap == null || m == null || m.Dead)
                    {
                        diagnostics.Add($"attempt={attempt}; ID={id}; room={destination}; room route did not reach target");
                        Shot("mushroom-route-blocked-" + attempt); continue;
                    }

                    var old = new System.Collections.Generic.HashSet<DungeonLoot>();
                    foreach (var loot in DungeonLoot.All)
                        if (loot != null && loot.Id == ItemId.MushroomLegs) old.Add(loot);
                    var state = "-"; var decision = "-";
                    int count = 0, swings = 0;
                    bool netHeldAtCapture = false, windowSeen = false;
                    float speed = 0f, distance = 0f;
                    Vector3 lootAt = default;
                    DungeonLoot pickup = null;
                    DeathReason? defeat = null;
                    void Died(Monster creature, DeathReason why)
                    {
                        if (creature == null || creature.Id != id) return;
                        defeat = why; state = creature.State; decision = creature.LastHuntDecision;
                        netHeldAtCapture = SlimeLive && P.Right.HeldTool == net && net.Holder == P.Right;
                        speed = net.TipVelocity.magnitude;
                        foreach (var loot in DungeonLoot.All)
                        {
                            if (loot == null || loot.Id != ItemId.MushroomLegs || loot.Amount <= 0 ||
                                old.Contains(loot) || D.WorldRoot == null || !loot.transform.IsChildOf(D.WorldRoot)) continue;
                            count += loot.Amount; lootAt = loot.transform.position; pickup = loot;
                        }
                    }

                    float until = Mathf.Min(end, Time.realtimeSinceStartup + 21f);
                    int repath = 0, nextSwing = 0;
                    Vector3? detour = null;
                    GameEvents.MonsterDied += Died;
                    try
                    {
                        while (SlimeLive && m != null && !m.Dead && !defeat.HasValue &&
                            cap != null && P.Right.HeldTool == net && Time.realtimeSinceStartup < until)
                        {
                            state = m.State; decision = m.LastHuntDecision ?? "-";
                            var center = cap.transform.TransformPoint(cap.center);
                            var to = Flat(center - P.Feet);
                            distance = to.magnitude;
                            bool window = MushroomOpen(state);
                            if (window && !windowSeen)
                            {
                                windowSeen = true; SlimeLook(center); Shot("mushroom-natural-catch-window-" + attempt);
                            }
                            if (window && m.StateAge < 2.23f && distance >= .82f && distance <= 1.10f &&
                                P.HeadPos.y - P.Feet.y <= 1.03f && swings < 7 &&
                                Time.frameCount >= nextSwing && !Rays.Blocked(P.HeadPos, center, P.transform))
                            {
                                swings++;
                                yield return MushroomDownstroke(m, cap, net, until);
                                if (defeat.HasValue || m == null || m.Dead) break;
                                nextSwing = Time.frameCount + 7;
                                continue;
                            }

                            var upright = frame.head;
                            upright.position.y = window ? .88f : 1.52f;
                            frame.head = upright;
                            SlimeLook(center);
                            float nearLimit = window ? 1.07f : 1.25f;
                            float desired = window ? 1.00f : 1.19f;
                            if (distance > nearLimit)
                            {
                                var goal = P.Feet + to.normalized * (distance - desired);
                                if (Time.frameCount >= repath)
                                { detour = SlimeDetour(goal, D.RoomIndexAt(P.Feet)); repath = Time.frameCount + 18; }
                                if (detour.HasValue && Flat(detour.Value - P.Feet).magnitude < .25f) detour = null;
                                SlimeSteer(Flat((detour ?? goal) - P.Feet), distance < 1.65f ? .53f : .98f);
                            }
                            else if (distance < (window ? .82f : .95f) && to.sqrMagnitude > .025f) SlimeSteer(-to, .58f);
                            else StickL(Vector2.zero);
                            RestNet();
                            SlimeInput(window ? "mushroom-close-during-natural-window" : "mushroom-chase-left-stick");
                            yield return null;
                        }
                    }
                    finally { GameEvents.MonsterDied -= Died; }

                    StickL(Vector2.zero);
                    bool pass = defeat == DeathReason.Captured && netHeldAtCapture && decision == "mushroom-caught" &&
                        MushroomOpen(state) && count > 0 && swings > 0;
                    string detail = $"attempt={attempt}; mushroom={id}; room={destination}; state={state}; decision={decision}; " +
                        $"death={defeat}; natural window={windowSeen}; sweeps={swings}; speed={speed:F2} m/s; " +
                        $"distance={distance:F2} m; real right grip={netHeldAtCapture}; fresh MushroomLegs={count}; HP={P.Health.HP:F1}";
                    if (pass)
                    {
                        check("mushroom-capture-by-net", true, detail);
                        for (int i = 0; i < 10 && SlimeLive; i++)
                        { SlimeLook(lootAt); SlimeInput("mushroom-observe-physical-legs"); yield return null; }
                        Shot("mushroom-caught-and-physical-legs");
                        yield return SlimeFrames("mushroom-capture-camera-proof", 15);
                        if (stow)
                        {
                            if (pickup != null) yield return StoreJelly(pickup, net);
                            else check("mushroom-physical-pickup", false, "Captured mushroom did not supply the original physical drop.");
                        }
                        yield break;
                    }
                    diagnostics.Add(detail);
                    Shot("mushroom-attempt-unscored-" + attempt);
                }

                check("mushroom-capture-by-net", false, diagnostics.Count == 0 ?
                    "No eligible nearby mushroom on the verified live room graph." : string.Join(" | ", diagnostics));
                Shot("mushroom-unconfirmed");
            }


            static GameObject TradePanel() => GameObject.Find("TavernMerchantMenu");
            static TextMesh TradeText(Transform root, string key)
            {
                if (root == null) return null;
                foreach (var t in root.GetComponentsInChildren<TextMesh>()) if (t.name == key) return t;
                return null;
            }
            static int TradeNumber(Transform root, string key)
            {
                var t = TradeText(root, key);
                return t != null && int.TryParse(t.text.Trim(), out int n) ? n : -1;
            }
            static Pressable TradeButton(string key)
            {
                var panel = TradePanel();
                if (panel != null) foreach (var b in panel.GetComponentsInChildren<Pressable>()) if (b.name == key) return b;
                return null;
            }
            static Pressable TradeCard(string title)
            {
                var panel = TradePanel();
                if (panel != null) foreach (var t in panel.GetComponentsInChildren<TextMesh>())
                    if (t.name == "ItemName" && t.text.Trim() == title) return t.transform.parent.GetComponentInChildren<Pressable>();
                return null;
            }
            IEnumerator TradePress(Pressable b, string step, bool repeat = false)
            {
                if (!Steady || b == null || !b.Interactable) yield break;
                var point = b.transform.position;
                var from = P.HeadPos + (point - P.HeadPos).normalized * .59f + Vector3.down * .07f;
                var hand = frame.right;
                hand.pose = VirtualVrInput.FromWorldPose(from, Quaternion.LookRotation(point - from, Vector3.up));
                hand.trigger = 0f; hand.grip = 0f; frame.right = hand;
                yield return Hold(step + "-aim", repeat ? .055f : .19f);
                hand.trigger = 1f; frame.right = hand;
                yield return Hold(step + "-trigger", .065f);
                hand.trigger = 0f; frame.right = hand;
                yield return Hold(step + "-release", repeat ? .24f : .14f);
            }

            // Read authored hall colliders, but execute the returned route only via Walk/left stick.
            static System.Collections.Generic.List<Vector3> BuildHallPath(Vector3 start, Vector3 goal, out string diagnostics,
                Bounds? confinedRoom = null, Vector3? rejectedWaypoint = null)
            {
                const float cell = .34f;
                const float margin = 4.7f;
                var origin = new Vector3(start.x, start.y, start.z);
                Vector3 Point(Vector2Int k) => origin + new Vector3(k.x * cell, 0, k.y * cell);
                var controller = P.GetComponentInChildren<CharacterController>();
                var radius = (controller != null ? controller.radius : .30f) + .043f;
                var high = Mathf.Max(1.38f, controller != null ? controller.height -.04f : 1.57f);
                var collision = new Collider[24];
                var walkable = new System.Collections.Generic.Dictionary<Vector2Int,bool>();
                float x0 = Mathf.Min(start.x, goal.x) - margin, x1 = Mathf.Max(start.x, goal.x) + margin;
                float z0 = Mathf.Min(start.z, goal.z) - margin, z1 = Mathf.Max(start.z, goal.z) + margin;
                if (confinedRoom.HasValue)
                {
                    var room = confinedRoom.Value;
                    float pad = Mathf.Max(.23f, radius - .02f);
                    x0 = Mathf.Max(x0, room.min.x + pad); x1 = Mathf.Min(x1, room.max.x - pad);
                    z0 = Mathf.Max(z0, room.min.z + pad); z1 = Mathf.Min(z1, room.max.z - pad);
                }

                string probeWhy = "";
                bool IsBlocked(Vector3 point)
                {
                    if (point.x < x0 || point.x > x1 || point.z < z0 || point.z > z1)
                    { probeWhy = "outside-confined-room"; return true; }
                    if (rejectedWaypoint.HasValue && Flat(point - rejectedWaypoint.Value).sqrMagnitude < .58f * .58f &&
                        Flat(point - rejectedWaypoint.Value).sqrMagnitude <= Flat(start - rejectedWaypoint.Value).sqrMagnitude)
                    { probeWhy = "previously-stalled-local-lane"; return true; }
                    Collider supportCollider = null;
                    float bestSupport = float.PositiveInfinity;
                    foreach (var hit in Physics.RaycastAll(point + Vector3.up * .32f, Vector3.down, .58f, ~0,
                                 QueryTriggerInteraction.Ignore))
                    {
                        if (hit.collider == null || hit.collider.transform.IsChildOf(P.transform) || hit.normal.y < .65f) continue;
                        float levelError = Mathf.Abs(point.y - hit.point.y);
                        if (levelError <= .16f && levelError < bestSupport)
                        { bestSupport = levelError; supportCollider = hit.collider; }
                    }
                    if (supportCollider == null)
                    {
                        probeWhy = "no-level-floor";
                        return true;
                    }
                    int count = Physics.OverlapCapsuleNonAlloc(point + Vector3.up * (radius + .085f),
                        point + Vector3.up * Mathf.Max(radius + .09f, high - radius), radius, collision, ~0,
                        QueryTriggerInteraction.Ignore);
                    if (count == collision.Length) { probeWhy = "overlap-buffer-full"; return true; }
                    for (int i = 0; i < count; i++)
                    {
                        var c = collision[i];
                        if (c != null && c != supportCollider && !c.transform.IsChildOf(P.transform))
                        { probeWhy = "obstacle=" + c.name; return true; }
                    }
                    probeWhy = "floor=" + supportCollider.name;
                    return false;

                }

                bool Pass(Vector2Int cellKey)
                {
                    if (walkable.TryGetValue(cellKey, out var result)) return result;
                    result = !IsBlocked(Point(cellKey));
                    walkable[cellKey] = result;
                    return result;
                }

                IsBlocked(start); string startProbe = probeWhy;
                IsBlocked(goal); string goalProbe = probeWhy;
                diagnostics = $"startProbe={startProbe}; goalProbe={goalProbe}; capsule={radius:0.00}/{high:0.00}";
                float nearestDistance = float.PositiveInfinity; Vector3 nearest = start;
                var open = new System.Collections.Generic.List<Vector2Int> { Vector2Int.zero };
                var openSet = new System.Collections.Generic.HashSet<Vector2Int> { Vector2Int.zero };
                var closed = new System.Collections.Generic.HashSet<Vector2Int>();
                var costs = new System.Collections.Generic.Dictionary<Vector2Int, float> { [Vector2Int.zero] = 0f };
                var parents = new System.Collections.Generic.Dictionary<Vector2Int, Vector2Int>();
                var dirs = new[] { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down,
                    new Vector2Int(1,1), new Vector2Int(-1,1), new Vector2Int(1,-1), new Vector2Int(-1,-1) };
                for (int searched = 0; open.Count != 0 && searched < 2400; searched++)
                {
                    int best = 0;
                    float score = float.PositiveInfinity;
                    for (int i = 0; i < open.Count; i++)
                    {
                        var k = open[i]; float f = costs[k] + Flat(Point(k) - goal).magnitude;
                        if (f < score) { score = f; best = i; }
                    }
                    var cur = open[best];
                    open.RemoveAt(best); openSet.Remove(cur); closed.Add(cur);
                    var p = Point(cur);
                    float dist = Flat(p - goal).magnitude;
                    if (dist < nearestDistance) { nearestDistance = dist; nearest = p; }
                    bool nearGoal = dist <= .38f;
                    bool exact = nearGoal && !IsBlocked(goal) && !IsBlocked(Vector3.Lerp(p, goal, .5f));
                    if (nearGoal && (!confinedRoom.HasValue || exact))
                    {
                        var points = new System.Collections.Generic.List<Vector3>();
                        if (exact) points.Add(goal);
                        while (cur != Vector2Int.zero)
                        {
                            points.Add(Point(cur));
                            cur = parents[cur];
                        }
                        points.Reverse();
                        return points;
                    }
                    foreach (var dir in dirs)
                    {
                        var next = cur + dir;
                        if (closed.Contains(next) || !Pass(next)) continue;
                        bool diagonal = dir.x != 0 && dir.y != 0;
                        if (diagonal && (!Pass(cur + new Vector2Int(dir.x,0)) || !Pass(cur + new Vector2Int(0,dir.y)))) continue;
                        if (IsBlocked((p + Point(next)) * .5f)) continue;
                        float g = costs[cur] + (diagonal ? 1.414214f : 1f) * cell;
                        if (costs.TryGetValue(next, out float old) && old <= g) continue;
                        parents[next] = cur; costs[next] = g;
                        if (openSet.Add(next)) open.Add(next);
                    }
                }
                diagnostics += $"; explored={closed.Count}; nearest={nearest}; gap={nearestDistance:0.00}";
                return null;
            }

            IEnumerator WalkHallToMerchant(Vector3 goal)
            {
                reached = false;
                for (int attempt = 0; attempt < 2 && Steady && !D.InDungeon; attempt++)
                {
                    var path = BuildHallPath(P.Feet, goal, out string diagnostics);
                    if (path == null)
                    {
                        check("trade-hall-route-plan", false, $"no grounded capsule path from {P.Feet} to {goal}; {diagnostics}");
                        yield break;
                    }
                    check("trade-hall-route-plan", true, $"capsule-cleared points={path.Count}; feet={P.Feet}; goal={goal}; {diagnostics}");
                    var previous = P.Feet;
                    for (int i = 0; i < path.Count && Steady;)
                    {
                        // Compress consecutive collinear certified nodes, no corner cutting.
                        int j = i;
                        var direction = Flat(path[i] - previous).normalized;
                        while (j + 1 < path.Count && Vector3.Dot(direction, Flat(path[j+1] - path[j]).normalized) > .999f) j++;
                        var target = path[j];
                        yield return Walk(target, $"trade-hall-path-{attempt}-{i}-{j}", .11f,
                            Mathf.Clamp(2.2f + Flat(target - P.Feet).magnitude / 1.2f, 3f, 10f));
                        if (!reached)
                        {
                            check("trade-hall-leg", false, $"blocked at {P.Feet}, waypoint={target}; recalculating from actual feet");
                            Shot("trade-hall-route-obstruction");
                            break;
                        }
                        previous = target;
                        i = j + 1;
                    }
                    reached = Steady && Flat(P.Feet - goal).magnitude <= .51f;
                    if (reached)
                    {
                        check("trade-hall-route-arrival", true, $"feet={P.Feet}; goal={goal}; observed stick-driven travel");
                        Shot("trade-hall-before-merchant");
                        yield break;
                    }
                }
                reached = false;
                check("trade-hall-route-arrival", false, $"actual feet={P.Feet}; requested hall point={goal}");
            }

            IEnumerator OpenTavernHallLeaf(Transform shellPlane, Vector3 westFeet, Vector3 eastFeet)
            {
                var passage = GameObject.Find("TavernPassageDoor");
                var leaf = passage == null ? null : passage.transform.Find("Leaf");
                if (leaf == null)
                {
                    check("trade-authored-arch-leaf", false, "production TavernPassageDoor/Leaf not found");
                    reached = false;
                    yield break;
                }
                BoxCollider panel = null;
                foreach (var b in leaf.GetComponents<BoxCollider>()) if (!b.isTrigger) { panel = b; break; }
                var press = leaf.GetComponent<Pressable>();
                if (panel == null || press == null || !press.Interactable)
                {
                    check("trade-authored-arch-leaf", false, "production solid leaf/active trigger binding missing");
                    reached = false;
                    yield break;
                }
                float Angle() => Quaternion.Angle(Quaternion.identity, leaf.localRotation);
                var cc = P.GetComponentInChildren<CharacterController>();
                var radius = cc == null ? .30f : cc.radius;
                string TheMouth()
                {
                    var p = shellPlane.TransformPoint(new Vector3(4.09f, 0, -2.15f));
                    var hits = new System.Collections.Generic.List<string>();
                    foreach (var col in Physics.OverlapCapsule(p + Vector3.up * (radius + .08f),
                        p + Vector3.up * (1.54f - radius), radius, ~0, QueryTriggerInteraction.Ignore))
                        if (!col.transform.IsChildOf(P.transform)) hits.Add(col.name + "/" + col.transform.parent?.name);
                    return $"solid at mouth [{string.Join(", ", hits)}], angle={Angle():0.0}, radius={radius:0.00}; feet={P.Feet}; east={eastFeet}";
                }
                check("trade-authored-arch-leaf", true, TheMouth());
                if (Angle() < 140f)
                {
                    yield return Walk(westFeet, "trade-step-back-for-leaf-sweep", .11f, 3f);
                    if (!reached || !Steady)
                    { check("trade-open-authored-leaf", false, "unable to stand clear at west approach"); yield break; }

                    var west = -shellPlane.right;
                    var aim = shellPlane.TransformPoint(new Vector3(3.65f, 1.17f, -2.15f));
                    var touch = panel.ClosestPoint(aim) + west * .025f;
                    if (Vector3.Distance(P.HeadPos, touch) > .94f)
                    {
                        reached = false;
                        check("trade-open-authored-leaf", false, $"door touch outside tracked hand reach at {touch}; {TheMouth()}");
                        yield break;
                    }
                    var head = frame.head;
                    head.rotation = Quaternion.LookRotation(P.Offset.InverseTransformDirection((touch-P.HeadPos).normalized), Vector3.up);
                    frame.head = head;
                    RightHand(touch, true);
                    yield return Hold("trade-arch-leaf-touch-aim", .18f);
                    var gap = Vector3.Distance(P.Right.transform.position, panel.ClosestPoint(P.Right.transform.position));
                    check("trade-arch-leaf-hand-contact", gap <= .10f, $"tracked hand-to-collider={gap:0.000} m; {TheMouth()}");
                    if (gap > .10f) { reached = false; yield break; }
                    Shot("trade-arch-closed-leaf-hand-touch");
                    RightHand(touch, true, trigger: 1f);
                    yield return Hold("trade-arch-leaf-real-trigger-down", .07f);
                    RightHand(touch, true);
                    yield return Hold("trade-arch-leaf-real-trigger-up", .12f);
                    Neutral();
                }
                yield return WaitFor("trade-wait-for-physical-leaf-swing", () => Angle() >= 140f && Steady, 4f);
                check("trade-open-authored-leaf", reached, TheMouth());
                Shot(reached ? "trade-arch-real-leaf-open" : "trade-arch-leaf-swing-blocked");
                yield return Hold("trade-arch-leaf-observation", .17f);
            }

            IEnumerator ReturnEarnedJellyAndBuyCleaver(int carried)
            {
                if (!SlimeLive || carried < 1 || DebugOverlay.TestMode || Guide.God ||
                    !SaveSystem.VrLabProfileActive || SaveSystem.VrLabProfileCheats) yield break;
                var plan = new DungeonSourcePlan { Floor = 1 };
                UpperCaves.DescribeBlocksForEditor(plan);
                int start = SlimeRoom(), goal = D.Layout.Start;
                if (start < 0 || SlimeHops(goal, start, SlimeRoomParents(plan, start)) < 0)
                { check("trade-return-route", false, $"no route from room {start}"); yield break; }

                int before = Podz.Inventory.Fridge.Count(ItemId.SlimeJelly);
                Neutral(); yield return Hold("trade-stand-and-release", .22f);
                yield return SlimeWalkRooms(start, goal, SlimeRoomParents(plan, start), Time.realtimeSinceStartup + 24f);
                if (!reached || !SlimeLive)
                { check("trade-return-route", false, $"blocked: feet={P.Feet}"); yield break; }
                Portal portal = null;
                foreach (var item in D.WorldRoot.GetComponentsInChildren<Portal>()) if (item.Label == "В таверну") { portal = item; break; }
                if (portal == null) { check("trade-return-route", false, "normal portal missing"); yield break; }
                Shot("trade-earned-jelly-before-return");
                yield return Walk(portal.transform.position, "trade-step-into-real-return-portal", .25f, 9f);
                yield return WaitFor("trade-tavern-fade", () => D != null && !D.InDungeon && Steady, 18f);
                int added = Podz.Inventory.Fridge.Count(ItemId.SlimeJelly) - before;
                int residue = Podz.Inventory.Backpack.Count(ItemId.SlimeJelly);
                bool returned = reached && added > 0 && carried == added + residue;
                check("trade-real-return-and-transfer", returned, $"fridge {before}->{before+added}; carried={carried}; backpack={residue}; {DungeonManager.LastHomeLoot}");
                Shot("trade-normal-tavern-return");
                if (!returned) yield break;

                var hall = GameObject.Find("TavernMerchant");
                var talk = GameObject.Find("TalkToGoldtooth");
                var col = talk == null ? null : talk.GetComponent<Collider>() ?? talk.GetComponentInChildren<Collider>();
                if (hall == null || col == null)
                { check("trade-open-goldtooth", false, "merchant talk collider missing"); yield break; }
                var front = hall.transform;
                // The west partition is solid except for z=-2.82..-1.48. Cross its actual
                // ground-level opening before planning a path in the east dining hall.
                var shellPlane = front.parent;
                var westOfOpening = shellPlane.TransformPoint(new Vector3(3.43f, 0, -2.15f));
                var eastOfOpening = shellPlane.TransformPoint(new Vector3(4.72f, 0, -2.15f));
                if (shellPlane.InverseTransformPoint(P.Feet).x < 4.12f)
                {
                    yield return WalkHallToMerchant(westOfOpening);
                    if (!reached) { check("trade-authored-arch-approach", false, $"feet={P.Feet}; west={westOfOpening}"); yield break; }
                    yield return Walk(westOfOpening, "trade-center-west-arch", .14f, 3f);
                    if (!reached) { check("trade-authored-arch-approach", false, $"could not align at {westOfOpening}"); yield break; }
                    yield return OpenTavernHallLeaf(shellPlane, westOfOpening, eastOfOpening);
                    if (!reached) yield break;
                    yield return Walk(eastOfOpening, "trade-cross-open-authored-arch", .16f, 5f);
                    check("trade-authored-arch-crossed", reached && shellPlane.InverseTransformPoint(P.Feet).x > 4.28f,
                        $"ground arch z=-2.15; feet={P.Feet}");
                    Shot("trade-east-side-of-tavern-arch");
                    if (!reached) yield break;
                }
                var goalFront = front.TransformPoint(new Vector3(-1.35f, 0, 2.27f));
                yield return WalkHallToMerchant(goalFront);
                if (!reached)
                    yield return WalkHallToMerchant(front.TransformPoint(new Vector3(-.72f, 0, 2.63f)));

                if (!reached) { check("trade-open-goldtooth", false, $"hall path blocked at {P.Feet}"); yield break; }
                for (int i = 0; i < 4 && TradePanel() == null && Steady; i++)
                {
                    var x = front.InverseTransformPoint(col.bounds.center).x;
                    yield return Walk(front.TransformPoint(new Vector3(Mathf.Clamp(x, -2.63f, -.47f), 0, .66f)),
                        "trade-align-to-moving-merchant", .17f, 3f);
                    var center = col.bounds.center;
                    var aim = center - P.HeadPos;
                    var head = frame.head;
                    head.rotation = Quaternion.LookRotation(P.Offset.InverseTransformDirection(aim.normalized), Vector3.up);
                    frame.head = head;
                    yield return Hold("trade-face-moving-merchant", .13f);
                    var merchantPress = talk.GetComponent<Pressable>();
                    bool RightHover()
                    {
                        var interactor = VrRig.I == null ? null : VrRig.I.RightInteractor;
                        if (interactor == null || merchantPress == null) return false;
                        foreach (var hit in interactor.interactablesHovered)
                            if (hit is Component c && c.GetComponentInParent<Pressable>() == merchantPress) return true;
                        return false;
                    }

                    void SetTalkRay(float trigger, int variant)
                    {
                        var center = col.bounds.center + Vector3.up * (variant == 1 ? .18f : variant == 2 ? -.06f : .07f);
                        var dir = (center - P.HeadPos).normalized;
                        var lateral = Vector3.Cross(Vector3.up, dir).normalized;
                        var origin = P.HeadPos + dir * .55f + lateral * (variant == 2 ? -.11f : .11f) + Vector3.down * .07f;
                        var hand = frame.right;
                        hand.pose = VirtualVrInput.FromWorldPose(origin, Quaternion.LookRotation(center - origin, Vector3.up));
                        hand.trigger = trigger; hand.grip = 0f; frame.right = hand;
                    }

                    bool hovering = false;
                    int mode = 0;
                    for (; mode < 3 && !hovering; mode++)
                    {
                        int stable = 0;
                        for (int j = 0; j < 20 && Steady; j++)
                        {
                            SetTalkRay(0f, mode);
                            frame.label = $"trade-merchant-ray-acquire-{i}-{mode}"; frame.frames = 1;
                            send(frame);
                            yield return null;
                            stable = RightHover() ? stable + 1 : 0;
                            if (stable >= 2) { hovering = true; break; }
                        }
                    }
                    int xrDispatches = VrRig.XriPresses;
                    if (hovering)
                    {
                        Shot("trade-right-xri-hover-merchant");
                        SetTalkRay(1f, mode - 1);
                        yield return Hold("trade-real-merchant-ray-trigger", .065f);
                        SetTalkRay(0f, mode - 1);
                        yield return Hold("trade-merchant-ray-trigger-up", .12f);
                    }
                    else
                    {
                        center = col.bounds.center;
                        var face = col.ClosestPoint(center + Flat(P.HeadPos - center).normalized);
                        if (Vector3.Distance(P.HeadPos, face) > .95f)
                        {
                            check("trade-merchant-ray-acquisition", false,
                                $"attempt={i+1}; expected={talk.name}; no right XRI hover; head={P.HeadPos}; target={col.bounds.center}");
                            Shot("trade-merchant-ray-missed");
                            continue;
                        }
                        RightHand(face, true); yield return Hold("trade-reach-merchant", .075f);
                        RightHand(face, true, trigger: 1f); yield return Hold("trade-real-merchant-touch-trigger", .065f);
                        RightHand(face, true); yield return Hold("trade-merchant-touch-trigger-up", .12f);
                    }
                    yield return WaitFor("trade-greeting-finish", () => TradePanel() != null || !Steady, 3f);
                    bool opened = TradePanel() != null;
                    check("trade-merchant-input-attempt", opened,
                        $"attempt={i+1}; right hover={hovering}; ray dispatches delta={VrRig.XriPresses-xrDispatches}; menu opened={opened}");

                }
                var panel = TradePanel();
                check("trade-open-goldtooth", panel != null, "tracked right-hand XRI ray or real close contact; greeting and shop");
                if (panel == null) yield break;
                Shot("trade-merchant-open");

                var cleaver = Tools.Name(ToolType.Cleaver);
                var card = TradeCard(cleaver);
                int price = card == null ? -1 : TradeNumber(card.transform.parent, "UnitPrice");
                yield return TradePress(TradeButton("SellTab"), "trade-sell-tab");
                string jelly = Items.Name(ItemId.SlimeJelly);
                yield return TradePress(TradeCard(jelly), "trade-select-jelly");
                var confirm = TradeButton("ConfirmTrade");
                if (confirm?.Label == null || confirm.Label.text != "Продать" || TradeNumber(panel.transform, "Quantity") != 1 ||
                    TradeText(panel.transform, "SelectedName")?.text != jelly)
                { check("trade-sell-earned-jelly", false, "exact one-jelly sale selection not verified"); yield break; }
                int wallet = Wallet.Coins, stockJelly = Podz.Inventory.Fridge.Count(ItemId.SlimeJelly);
                yield return TradePress(confirm, "trade-sell-one-earned-jelly");
                bool sold = Wallet.Coins == wallet + 2 && Podz.Inventory.Fridge.Count(ItemId.SlimeJelly) == stockJelly - 1;
                check("trade-sell-earned-jelly", sold, $"fungible stock, earned haul +{added}; jelly {stockJelly}->{Podz.Inventory.Fridge.Count(ItemId.SlimeJelly)}; coins {wallet}->{Wallet.Coins}");
                Shot("trade-one-jelly-sold");
                if (!sold || price <= 0) yield break;

                if (Wallet.Coins < price)
                {
                    const ItemId starter = ItemId.DragonMeat;
                    string kind = Items.Name(starter);
                    yield return TradePress(TradeButton("PageNext"), "trade-starter-stock-page");
                    var starterCard = TradeCard(kind);
                    int unit = starterCard == null ? -1 : TradeNumber(starterCard.transform.parent, "UnitPrice");
                    yield return TradePress(starterCard, "trade-select-starter-stock");
                    int stock = Podz.Inventory.Fridge.Count(starter);
                    int qty = unit < 1 ? -1 : Mathf.CeilToInt((price - Wallet.Coins) / (float)unit);
                    if (qty < 1 || qty > 32 || stock < qty || TradeText(panel.transform, "SelectedName")?.text != kind)
                    { check("trade-sell-starter-stock", false, $"unit={unit}, qty={qty}, stock={stock}"); yield break; }
                    int found = TradeNumber(panel.transform, "Quantity");
                    for (int i = 0; found > 0 && found < qty && i < qty + 4; i++)
                    {
                        yield return TradePress(TradeButton("QuantityPlus"), $"trade-plus-{i+1}", true);
                        found = TradeNumber(panel.transform, "Quantity");
                    }
                    if (found != qty)
                    { check("trade-sell-starter-stock", false, $"expected quantity={qty}, observed={found}; no confirm"); yield break; }
                    wallet = Wallet.Coins;
                    yield return TradePress(TradeButton("ConfirmTrade"), "trade-sell-existing-starter-stock");
                    bool funded = Wallet.Coins == wallet + qty * unit && Wallet.Coins >= price && Podz.Inventory.Fridge.Count(starter) == stock - qty;
                    check("trade-sell-starter-stock", funded, $"starter stock {stock}->{Podz.Inventory.Fridge.Count(starter)}; coins {wallet}->{Wallet.Coins}; price={price}; not earned-only");
                    Shot("trade-starter-stock-funded");
                    if (!funded) yield break;
                }

                yield return TradePress(TradeButton("BuyTab"), "trade-buy-tab");
                yield return TradePress(TradeCard(cleaver), "trade-select-cleaver");
                confirm = TradeButton("ConfirmTrade");
                if (confirm?.Label == null || confirm.Label.text != "Купить" || TradeNumber(panel.transform, "Quantity") != 1 ||
                    TradeText(panel.transform, "SelectedName")?.text != cleaver || Wallet.Coins < price || P.Has(ToolType.Cleaver))
                { check("trade-buy-cleaver", false, "normal purchase prerequisites not verified"); yield break; }
                wallet = Wallet.Coins;
                yield return TradePress(confirm, "trade-buy-cleaver-trigger");
                check("trade-buy-cleaver", P.Has(ToolType.Cleaver) && Wallet.Coins == wallet - price,
                    $"coins {wallet}->{Wallet.Coins}; displayed price={price}; rig owns={P.Has(ToolType.Cleaver)}");
                Shot("trade-cleaver-purchased");
                yield return Hold("trade-cleaver-capture", .17f);
                if (P.Has(ToolType.Cleaver) && Wallet.Coins == wallet - price)
                {
                    if (ordinaryFullRoute)
                    {
                        yield return OrdinaryBuyLaterTools(panel);
                        if (!P.Has(ToolType.Hammer) || !P.Has(ToolType.Shield)) yield break;
                    }
                    var x = frame.left; x.primary = true; frame.left = x;
                    yield return Hold("trade-shop-close-by-left-X", .18f);
                    Neutral();
                    yield return Hold("trade-shop-X-release", .18f);
                    check("trade-keeps-cleaver-after-shop-close", !(TradePanel() != null) && P.Has(ToolType.Cleaver) && !DebugOverlay.TestMode,
                        $"shop={(TradePanel() != null)}; owns={P.Has(ToolType.Cleaver)}; ordinary={!DebugOverlay.TestMode}");
                    if (!(TradePanel() != null)) yield return Floor();
                }
            }

            IEnumerator OrdinaryProgression() => OrdinarySlime(true);

            IEnumerator OrdinarySlime(bool trade=false)
            {
                yield return EnterOrdinaryDungeon();
                bool ordinary = reached && SlimeLive && SaveSystem.VrLabProfileActive && !SaveSystem.VrLabProfileCheats;
                check("slime-ordinary-setup", ordinary, "ordinary isolated VR profile; floor one entered by stick and trigger");
                if (!ordinary) yield break;
                if (D.Layout == null || !P.Tools.TryGetValue(ToolType.Spatula, out var item) || item == null ||
                    item.Home == null || !item.IsHome)
                {
                    check("slime-spatula-grip", false, "loaded caves and a normally holstered spatula are required");
                    Shot("slime-setup-blocked"); yield break;
                }

                RightHand(item.Home.position, true, grip: 0f);
                yield return SlimeFrames("slime-hand-at-spatula-holster", 12);
                RightHand(item.Home.position, true, grip: 1f);
                yield return SlimeFrames("slime-closed-grip-on-spatula", 10);
                bool grabbed = P.Right.HeldTool == item && item.Holder == P.Right && item.Tip != null;
                check("slime-spatula-grip", grabbed, "production Grab via Right Grip; no inventory grant");
                if (!grabbed) { Shot("slime-grip-failed"); yield break; }

                var head = frame.head; head.position.y = 1.04f; frame.head = head;
                SlimeRestHand();
                yield return SlimeFrames("slime-crouch-and-hold-spatula", 10);
                var plan = new DungeonSourcePlan { Floor = 1 };
                UpperCaves.DescribeBlocksForEditor(plan);
                bool valid = plan.Rooms.Count > 0 && plan.Rooms.Count == D.Layout.Rooms.Count;
                if (valid)
                {
                    var origin = D.RoomCenter(0) - Flat(plan.Rooms[0].center);
                    for (int i = 0; valid && i < plan.Rooms.Count; i++)
                        valid = Flat(D.RoomCenter(i) - origin - plan.Rooms[i].center).magnitude < .12f;
                }
                if (!valid)
                {
                    check("slime-authored-room-graph", false, "source room graph does not match the live cave");
                    Shot("slime-route-layout-mismatch"); yield break;
                }

                var attempted = new System.Collections.Generic.HashSet<int>();
                float until = Time.realtimeSinceStartup + 44f;
                string detail = "No eligible Slime reachable in the live room graph.";
                var failures = new System.Collections.Generic.List<string>();
                for (int attempt = 0; attempt < 3 && SlimeLive && Time.realtimeSinceStartup < until; attempt++)
                {
                    int start = SlimeRoom();
                    if (start < 0) break;
                    var parent = SlimeRoomParents(plan, start);
                    Slime slime = null; int destination = -1;
                    float score = float.PositiveInfinity;
                    foreach (var monster in MonsterRegistry.Alive)
                    {
                        if (monster is not Slime candidate || candidate.Dead || !candidate.Initialized ||
                            attempted.Contains(candidate.Id) || SlimeBody(candidate) == null) continue;
                        int room = D.RoomIndexAt(candidate.transform.position);
                        int hops = SlimeHops(room, start, parent);
                        if (hops < 0) continue;
                        float value = 35f * hops + Flat(candidate.Center - P.Feet).magnitude;
                        if (hops == 0 && Rays.Blocked(P.HeadPos, candidate.Center, P.transform)) value += 12f;
                        if (value >= score) continue;
                        slime = candidate; destination = room; score = value;
                    }
                    if (slime == null) break;
                    int id = slime.Id;
                    attempted.Add(id);
                    yield return SlimeWalkRooms(start, destination, parent, Mathf.Min(until, Time.realtimeSinceStartup + 16f));
                    if (!reached || slime == null || slime.Dead)
                    {
                        detail = $"attempt={attempt + 1}; slime={id}; room={destination}; feet={P.Feet}; route did not reach live target";
                        failures.Add(detail);
                        Shot("slime-authored-route-blocked-" + (attempt + 1));
                        continue;
                    }
                    var obs = new SlimeObservation { id = id, hp = P.Health.HP };
                    yield return FightOrdinarySlime(slime, item, obs, until);
                    detail = $"attempt={attempt + 1}; room={destination}; {obs.Detail}";
                    bool actualAlternate=ordinaryFullRoute&&obs.defeat==DeathReason.Captured&&obs.freshJelly>0&&obs.heldAtCapture&&obs.inputAttack&&obs.decision=="jelly-released"&&obs.face&&obs.edgeCut;
                    Shot(obs.Success||actualAlternate ? "slime-captured-physical-jelly" : "slime-attempt-unscored-" + (attempt + 1));
                    if (!obs.Success&&!actualAlternate) { failures.Add(detail); continue; }
                    if(actualAlternate&&!obs.Success)check("ordinary-slime-flat-stun-strict",false,"Valid face-removal and edge capture; separate flat-stun did not occur in this run.");
                    check("slime-captured-with-real-vr-input", true, detail);
                    int beforeJelly = Podz.Inventory.Backpack.Count(ItemId.SlimeJelly);
                    yield return StoreJelly(obs.pickup, item);
                    int carried = Podz.Inventory.Backpack.Count(ItemId.SlimeJelly);
                    if (trade && carried > beforeJelly) yield return ReturnEarnedJellyAndBuyCleaver(carried);
                    yield break;
                }
                check("slime-captured-with-real-vr-input", false,
                    failures.Count == 0 ? detail : string.Join(" | ", failures));
                Shot("slime-hunt-final-failure");
            }

            IEnumerator DragonTestEntry()
            {
                if (!DebugOverlay.TestMode || Guide.God || D == null)
                { check("dragon-lab-profile", false, "requires isolated cheats profile and God OFF"); yield break; }
                yield return MenuButton("Инструменты и +1000", "dragon-issue-tools",
                    () => P.Has(ToolType.Shield), () => "shield unlocked through actual menu trigger");
                if (!reached || !P.Has(ToolType.Shield)) yield break;
                yield return MenuButton("Этаж 4", "dragon-arena-entry",
                    () => D.InDungeon && D.Level == 4 && Steady && !DebugOverlay.VrMenuOpen,
                    () => $"floor={D.Level}; isolated arena entry with cheats; combat God OFF");
                if (!reached || D.Level != 4) yield break;
                yield return DragonDefenseSmoke();
                Shot("dragon-defense-probe-finish");
                yield return Hold("dragon-finish-camera", .16f);
            }

            // VR Lab advances a fixed simulation step per queued frame. A real-time-only
            // walk can expire while the rig is still making the expected 0.9-stick progress.
            string dragonBreathWalk;
            IEnumerator WalkIntoDragonBreathLane(Vector3 to, string label, float radius)
            {
                reached = false;
                var world = D.WorldRoot;
                var start = P.Feet;
                float initial = Flat(to - start).magnitude, best = initial;
                float tick = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : 1f / 72f;
                int budget = Mathf.Clamp(Mathf.CeilToInt((initial / Mathf.Max(.65f, P.MoveSpeed * .45f) + 1.5f) / tick), 90, 1200);
                int stallLimit = Mathf.Clamp(Mathf.CeilToInt(1.0f / tick), 18, 180);
                float hardEnd = Time.realtimeSinceStartup + 50f;
                int moves = 0, stagnant = 0;
                bool SameArena() => Steady && !DTime.Paused && D != null && D.InDungeon
                    && D.Level == 4 && D.WorldRoot == world;
                while (SameArena() && moves < budget && Time.realtimeSinceStartup < hardEnd)
                {
                    var delta = Flat(to - P.Feet);
                    float distance = delta.magnitude;
                    if (distance <= radius) break;
                    if (distance < best - .03f) { best = distance; stagnant = 0; }
                    else if (++stagnant >= stallLimit) break;
                    var forward = Flat(P.HeadForward).normalized;
                    var right = Vector3.Cross(Vector3.up, forward);
                    var axis = new Vector2(Vector3.Dot(right, delta), Vector3.Dot(forward, delta));
                    StickL(Vector2.ClampMagnitude(axis * 2.4f, .9f));
                    frame.label = label; frame.frames = 1; send(frame);
                    moves++;
                    yield return null;
                }
                StickL(Vector2.zero);
                for (int i = 0; i < 4 && SameArena(); i++)
                { frame.label = label + "-neutral"; frame.frames = 1; send(frame); yield return null; }
                var feet = P != null ? P.Feet : start;
                reached = SameArena() && Flat(to - feet).magnitude <= radius;
                string stop = reached ? "reached" : !SameArena() ? "arena-not-ready" :
                    stagnant >= stallLimit ? "no-progress" : moves >= budget ? "simulation-frame-limit" : "wall-time-safety-limit";
                dragonBreathWalk = $"start={start}; target={to}; feet={feet}; moved={Flat(feet - start).magnitude:F2} m; " +
                    $"stick frames={moves}/{budget}; no-progress frames={stagnant}/{stallLimit}; stop={stop}";
            }

            // Call immediately after cheat-floor-4 (a fresh arena, God already OFF).
            // Test only the shield against phase-one breath, not a boss defeat / physical headset test.
            IEnumerator DragonDefenseSmoke()
            {
                Neutral();
                var world = D != null ? D.WorldRoot : null;
                var dragon = world != null ? world.GetComponentInChildren<Dragon>() : null;
                var headPivot = dragon != null ? dragon.transform.Find("HeadPivot") : null;
                var flame = headPivot != null ? headPivot.Find("BreathStream") : null;
                bool Ready() => Steady && D != null && D.InDungeon && D.Level == 4 && D.WorldRoot == world
                    && dragon != null && !dragon.Dead && !Guide.God && !DTime.Paused;
                if (!Ready() || !DebugOverlay.TestMode || dragon.Phase != 1 || dragon.TotalThroatHits != 0
                    || headPivot == null || flame == null || P.Health.HP < 40f
                    || !P.Tools.TryGetValue(ToolType.Shield, out var shield) || shield == null
                    || shield.Home == null || !shield.IsHome || P.Right.Held != null)
                {
                    check("dragon-breath-setup", false, "Fresh test-profile arena, God OFF, phase 1, >=40 HP, shield holstered");
                    yield break;
                }

                var standDelta = Flat(P.Feet - dragon.transform.position);
                var facing = Flat(dragon.transform.forward).normalized;
                if (standDelta.magnitude > 11.6f || standDelta.magnitude < 6.4f
                    || Vector3.Dot(facing, standDelta.normalized) < .81f)
                {
                    var stand = dragon.transform.position + facing * 10.1f;
                    yield return WalkIntoDragonBreathLane(stand, "dragon-walk-into-front-breath-lane", .40f);
                    check("dragon-breath-lane", reached && Ready(), dragonBreathWalk);
                    if (!reached || !Ready()) yield break;
                }

                RightHand(shield.Home.position, true, grip: 0f);
                yield return Hold("dragon-shield-at-mount-open-grip", .15f);
                RightHand(shield.Home.position, true, grip: 1f);
                yield return Hold("dragon-shield-real-grip", .16f);
                bool held = shield.Holder == P.Right && P.Right.HeldTool == shield;
                check("dragon-shield-real-grip", held, $"holder={shield.Holder?.name ?? "-"}; normal VR Grip");
                if (!held) yield break;

                Vector3 Mouth() => headPivot.TransformPoint(new Vector3(0f, .1f, 1f));
                void ShieldInput(bool faceDragon, string step)
                {
                    var toMouth = (Mouth() - P.HeadPos).normalized;
                    var right = frame.right;
                    var pose = right.pose;
                    pose.position = P.Offset.InverseTransformPoint(P.HeadPos + toMouth * .42f);
                    pose.rotation = Quaternion.LookRotation(P.Offset.InverseTransformDirection(faceDragon ? toMouth : -toMouth));
                    right.pose = pose; right.grip = 1f; right.trigger = 0f; frame.right = right;
                    frame.label = step; frame.frames = 1; send(frame);
                }
                float deadline = Time.realtimeSinceStartup + 30f; // start after real locomotion and grip
                bool Firing() => Ready() && dragon.State == "Огонь";
                bool Exposed(out bool faceDragon)
                {
                    var source = Mouth();
                    var line = P.HeadPos - source;
                    var shieldPoint = shield.transform.position;
                    float along = Vector3.Dot(shieldPoint - source, line.normalized);
                    faceDragon = P.ShieldRaisedTowards(source) && along >= 0f && along <= line.magnitude + .12f
                        && Vector3.Distance(shieldPoint, source + line.normalized * along) < .63f;
                    return !P.Health.EntryProtected && line.magnitude < 12f
                        && Vector3.Angle(flame.forward, line) < 20f
                        && FireCover.Between(source, P.HeadPos, out _) == null
                        && !Rays.Blocked(source, P.HeadPos, dragon.transform);
                }
                IEnumerator Compare()
                {
                    bool sawWarning = false;
                    while (Ready() && !Firing() && Time.realtimeSinceStartup < deadline)
                    {
                        sawWarning |= dragon.State == "Вдох";
                        ShieldInput(true, "dragon-ready-for-natural-breath");
                        yield return null;
                    }
                    bool fresh = Firing() && sawWarning && dragon.StateAge < .32f;
                    check("dragon-natural-first-breath", fresh, $"warning={sawWarning}; state={dragon.State}; age={dragon.StateAge:F2}; phase={dragon.Phase}; God={Guide.God}");
                    if (!fresh) yield break;

                    var feet = P.Feet;
                    var head = P.HeadPos;
                    float start = P.Health.TotalDamage;
                    int guardSamples = 0, unguardSamples = 0;
                    while (Firing() && shield.Holder == P.Right && dragon.StateAge < .85f && Time.realtimeSinceStartup < deadline)
                    {
                        if (Exposed(out bool guarded) && guarded) guardSamples++;
                        ShieldInput(true, "dragon-guard-breath");
                        yield return null;
                    }
                    float guardLoss = P.Health.TotalDamage - start;
                    Shot("dragon-defense-shield-guarding");
                    while (Firing() && dragon.StateAge < 1.02f && Time.realtimeSinceStartup < deadline)
                    {
                        ShieldInput(false, "dragon-rotate-held-shield-away");
                        yield return null;
                    }
                    start = P.Health.TotalDamage;
                    while (Firing() && shield.Holder == P.Right && dragon.StateAge < 1.56f && Time.realtimeSinceStartup < deadline)
                    {
                        var towards = (Mouth() - shield.transform.position).normalized;
                        if (Exposed(out bool guarded) && !guarded && Vector3.Dot(shield.transform.forward, towards) < -.8f) unguardSamples++;
                        ShieldInput(false, "dragon-unguarded-same-breath");
                        yield return null;
                    }
                    float unguardLoss = P.Health.TotalDamage - start;
                    bool turnedSource = (P.Health.LastSource ?? "").StartsWith("дыхание дракона", StringComparison.Ordinal);

                    // Compare a third condition in this same attack: actually release Grip
                    // at the ordinary holster, instead of treating a turned shield as no shield.
                    while (Firing() && shield.Holder == P.Right && dragon.StateAge < 1.70f && Time.realtimeSinceStartup < deadline)
                    {
                        RightHand(shield.Home.position, true, grip: 1f);
                        frame.label = "dragon-defense-holster-while-breathing"; frame.frames = 1; send(frame);
                        yield return null;
                    }
                    while (Firing() && dragon.StateAge < 1.84f && Time.realtimeSinceStartup < deadline)
                    {
                        RightHand(shield.Home.position, true, grip: 0f);
                        frame.label = "dragon-defense-release-grip"; frame.frames = 1; send(frame);
                        yield return null;
                    }
                    bool NoShield() => shield.Holder == null && P.Right.HeldTool != shield && shield.IsHome;
                    bool holstered = NoShield();
                    int nakedSamples = 0;
                    start = P.Health.TotalDamage;
                    while (Firing() && NoShield() && dragon.StateAge < 2.40f && Time.realtimeSinceStartup < deadline)
                    {
                        if (Exposed(out bool guarded) && !guarded) nakedSamples++;
                        frame.label = "dragon-defense-no-held-shield"; frame.frames = 1; send(frame);
                        yield return null;
                    }
                    float nakedLoss = P.Health.TotalDamage - start;
                    bool stationary = Flat(P.Feet - feet).magnitude < .12f && Vector3.Distance(P.HeadPos, head) < .15f;
                    bool nakedSource = (P.Health.LastSource ?? "").StartsWith("дыхание дракона", StringComparison.Ordinal);
                    bool pass = guardSamples >= 5 && unguardSamples >= 5 && stationary && guardLoss <= .2f
                        && unguardLoss >= 4f && turnedSource;
                    check("dragon-shield-compared-with-same-breath", pass,
                        $"guard={guardLoss:F2} HP n={guardSamples}; turned-away={unguardLoss:F2} HP n={unguardSamples}; stationary={stationary}; source={P.Health.LastSource}");
                    check("dragon-breath-with-no-held-shield", Firing() && dragon.StateAge >= 2.40f && holstered
                        && NoShield() && stationary && nakedSamples >= 5 && nakedLoss >= 4f && nakedSource,
                        $"physically holstered={holstered && NoShield()}; no-shield loss={nakedLoss:F2} HP n={nakedSamples}; stationary={stationary}; age={dragon.StateAge:F2}");
                    Shot("dragon-defense-shield-holstered-damage");
                }

                yield return Compare();
                if (Ready() && shield.Holder == P.Right && shield.Home != null)
                {
                    RightHand(shield.Home.position, true, grip: 1f);
                    yield return Hold("dragon-shield-back-to-mount", .13f);
                    RightHand(shield.Home.position, true, grip: 0f);
                    yield return Hold("dragon-shield-holster-release", .14f);
                }
                Neutral();
            }

            // Runner fragment. Add "Test Dragon Phase One" to Supports and dispatch it to DragonPhaseOneEntry().
            // Cheat UI is for loadout/arena entry only. From there all actions are virtual XR input.
            IEnumerator DragonFullEntry() => DragonPhaseOneEntry(true);

            IEnumerator DragonPhaseOneEntry(bool follow=false)
            {
                if (!Steady || !DebugOverlay.TestMode || Guide.God || D == null)
                { check("dragon-phase-one-profile", false, "requires a fresh isolated cheats profile, God OFF"); yield break; }
                yield return MenuButton("Инструменты и +1000", "dragon-phase-one-real-kit",
                    () => P.Has(ToolType.Shield) && P.Has(ToolType.Cleaver),
                    () => $"shield={P.Has(ToolType.Shield)}; cleaver={P.Has(ToolType.Cleaver)}; menu trigger");
                if (!reached) yield break;
                var previous = D.WorldRoot;
                yield return MenuButton("Этаж 4", "dragon-phase-one-real-entry",
                    () => D.InDungeon && D.Level == 4 && D.WorldRoot != previous && Steady && !DebugOverlay.VrMenuOpen,
                    () => $"floor={D.Level}; new arena={D.WorldRoot != previous}; God={Guide.God}");
                if (!reached) yield break;
                yield return DragonPhaseOneSmoke(follow);
            }

            // Can also be called directly from Cheats() immediately after its successful floor-4 entry.
            IEnumerator DragonPhaseOneSmoke(bool follow=false)
            {
                Neutral();
                var world = D != null ? D.WorldRoot : null;
                var dragon = world != null ? world.GetComponentInChildren<Dragon>() : null;
                var headPivot = dragon != null ? dragon.transform.Find("HeadPivot") : null;
                var flame = headPivot != null ? headPivot.Find("BreathStream") : null;
                var throat = headPivot != null ? headPivot.Find("Throat")?.GetComponent<BoxCollider>() : null;
                float deadline = Time.realtimeSinceStartup + 95f;
                bool Live() => Steady && D != null && D.InDungeon && D.Level == 4 && D.WorldRoot == world
                    && dragon != null && !dragon.Dead && !Guide.God && !DTime.Paused && Time.realtimeSinceStartup < deadline;
                if (!Live() || dragon.Phase != 1 || dragon.TotalThroatHits != 0 || flame == null || throat == null
                    || !P.Tools.TryGetValue(ToolType.Shield, out var shield) || shield == null || !shield.IsHome
                    || !P.Tools.TryGetValue(ToolType.Cleaver, out var cleaver) || cleaver == null || !cleaver.IsHome
                    || cleaver.Tip == null || P.Left.Held != null || P.Right.Held != null)
                { check("dragon-phase-one-setup", false, "fresh dragon, live throat trigger and two unheld holstered tools required"); yield break; }

                Vector3 DragonForward() => Flat(dragon.transform.forward).normalized;
                Vector3 Mouth() => headPivot.TransformPoint(new Vector3(0f, .1f, 1f));
                Vector3 ScaleCenter() => throat.transform.TransformPoint(throat.center);
                void Send(string label) { frame.label = label; frame.frames = 1; send(frame); }
                void Hand(bool left, Vector3 pos, Quaternion rot, float grip)
                {
                    var hand = left ? frame.left : frame.right;
                    hand.pose = VirtualVrInput.FromWorldPose(pos, rot);
                    hand.trigger = 0f; hand.grip = grip;
                    if (left) frame.left = hand; else frame.right = hand;
                }
                IEnumerator GrabMounted(Tool tool, bool left, string label)
                {
                    for (int i = 0; i < 21 && Live(); i++)
                    {
                        Hand(left, tool.Home.position, P.Offset.rotation, i < 10 ? 0f : 1f);
                        Send(label + (i < 10 ? "-at-mount-release" : "-physical-grip"));
                        yield return null;
                    }
                    var holder = left ? P.Left : P.Right;
                    check(label, tool.Holder == holder && holder.HeldTool == tool, $"holder={tool.Holder?.name ?? "-"}");
                }
                void Guard()
                {
                    var towards = (Mouth() - P.HeadPos).normalized;
                    Hand(true, P.HeadPos + towards * .42f, Quaternion.LookRotation(towards), 1f);
                }
                void StowLeftOutOfView()
                {
                    var left = frame.left;
                    left.pose = new VrPose(new Vector3(-.34f, 1.08f, .26f), Quaternion.identity);
                    left.grip = 1f; left.trigger = 0f; frame.left = left;
                }

                var fromBoss = Flat(P.Feet - dragon.transform.position);
                if (fromBoss.magnitude > 11.6f || fromBoss.magnitude < 6.4f
                    || Vector3.Dot(fromBoss.normalized, DragonForward()) < .81f)
                {
                    yield return WalkIntoDragonBreathLane(dragon.transform.position + DragonForward() * 10.1f, "dragon-start-breath-lane", .38f);
                    check("dragon-start-breath-lane", reached && Live(), dragonBreathWalk + $"; state={dragon.State}");
                    if (!reached || !Live()) yield break;
                }
                yield return GrabMounted(shield, true, "dragon-left-shield-grip");
                if (shield.Holder != P.Left) yield break;
                yield return GrabMounted(cleaver, false, "dragon-right-cleaver-grip");
                if (cleaver.Holder != P.Right) yield break;
                var rightRest = frame.right;
                rightRest.pose = new VrPose(new Vector3(.28f, 1.10f, .25f), Quaternion.identity);
                frame.right = rightRest;

                bool warned = false, fired = false;
                float visibleGuardSeconds = 0f, damageBefore = P.Health.TotalDamage;
                float watchTo = Time.time + 12f;
                while (Live() && Time.time < watchTo && !dragon.Vulnerable)
                {
                    if (shield.Holder != P.Left || cleaver.Holder != P.Right) break;
                    warned |= dragon.State == "Вдох";
                    if (dragon.State == "Огонь")
                    {
                        fired = true;
                        var mouth = Mouth();
                        var line = P.HeadPos - mouth;
                        if (!P.Health.EntryProtected && line.magnitude < 12f && Vector3.Angle(flame.forward, line) < 20f
                            && P.ShieldRaisedTowards(mouth) && FireCover.Between(mouth, P.HeadPos, out _) == null
                            && !Rays.Blocked(mouth, P.HeadPos, dragon.transform))
                            visibleGuardSeconds += Time.deltaTime;
                    }
                    Guard();
                    SlimeLook(Mouth());
                    Send("dragon-wait-and-block-natural-breath");
                    yield return null;
                }
                float guardDamage = P.Health.TotalDamage - damageBefore;
                bool open = Live() && warned && fired && dragon.State == "Перегрев"
                    && visibleGuardSeconds > .6f && guardDamage <= .25f;
                check("dragon-real-overheat-window", open,
                    $"warning={warned}; breath={fired}; open={dragon.State}; exposed with shield={visibleGuardSeconds:F2}s; damage={guardDamage:F2}");
                if (!open) yield break;

                // Walk the capsule close enough for a human-length swing. During "Перегрев" the neck
                // moves down and forward, so derive the standing point from the actual throat each tick.
                StowLeftOutOfView();
                var startFeet = P.Feet;
                bool inReach = false;
                while (Live() && dragon.Vulnerable && dragon.StateAge < 3.1f)
                {
                    var aim = ScaleCenter();
                    var step = Flat(aim + DragonForward() * .84f - P.Feet);
                    if (step.magnitude < .135f) { inReach = true; break; }
                    SlimeSteer(step, Mathf.Clamp(step.magnitude * 2.7f, .36f, 1f));
                    SlimeLook(aim);
                    Send("dragon-walk-into-hunting-reach");
                    yield return null;
                }
                StickL(Vector2.zero);
                check("dragon-throat-stood-within-reach", inReach,
                    $"walk={Flat(P.Feet - startFeet).magnitude:F2} m; throat-flat-gap={Flat(P.Feet - ScaleCenter()).magnitude:F2} m; age={dragon.StateAge:F2}s");
                if (!inReach) yield break;

                // Measure the actual grip-to-tip offset. Tool's tracking buffer and sphere cast
                // see a separate stroke each time; we do not call the collider/game callback.
                var tipOffset = Quaternion.Inverse(cleaver.transform.rotation)
                    * (cleaver.Tip.position - cleaver.transform.position);
                bool CanStrike() => Live() && dragon.Phase == 1 && dragon.Vulnerable
                    && shield.Holder == P.Left && cleaver.Holder == P.Right && throat.enabled;
                float maxReach = 0f, minGap = float.PositiveInfinity, peak = 0f;
                int contacts = 0;
                bool AimTip(float outside, string step, float blend = 1f, Vector3 start = default, Quaternion initial = default)
                {
                    var away = DragonForward();
                    var aim = ScaleCenter();
                    var rot = Quaternion.LookRotation(-away, Vector3.up);
                    var palm = aim + away * outside - rot * tipOffset;
                    if (blend < 1f) { palm = Vector3.Lerp(start, palm, blend); rot = Quaternion.Slerp(initial, rot, blend); }
                    float reach = Vector3.Distance(palm, P.HeadPos - Vector3.up * .26f);
                    maxReach = Mathf.Max(maxReach, reach);
                    if (reach > .94f) return false;
                    Hand(false, palm, rot, 1f);
                    SlimeLook(aim);
                    Send(step);
                    return true;
                }
                for (int attempt = 1; attempt <= 4 && CanStrike(); attempt++)
                {
                    int before = dragon.TotalThroatHits;
                    float beforeTime = Time.time;
                    var palmStart = P.Right.transform.position;
                    var rotStart = P.Right.transform.rotation;
                    bool poseOk = true;
                    for (int i = 1; i <= 21 && CanStrike(); i++)
                    {
                        poseOk = AimTip(.72f, "dragon-retract-and-settle-cleaver", Mathf.Clamp01(i / 11f), palmStart, rotStart);
                        if (!poseOk) break;
                        yield return null;
                    }
                    if (!poseOk || !CanStrike()) break;
                    for (int i = 1; i <= 13 && CanStrike() && dragon.TotalThroatHits == before; i++)
                    {
                        if (!AimTip(Mathf.Lerp(.72f, -.10f, i / 13f), "dragon-edgewise-real-cleaver-thrust")) break;
                        yield return null;
                        var last = Tool.LastHit;
                        if (Tool.LastHitTime >= beforeTime && last.Tool == cleaver && last.Collider == throat) contacts++;
                        var tip = cleaver.Tip.position;
                        minGap = Mathf.Min(minGap, Vector3.Distance(tip, throat.ClosestPoint(tip)));
                        peak = Mathf.Max(peak, cleaver.TipVelocity.magnitude);
                    }
                    if (dragon.TotalThroatHits != before)
                        check("dragon-accepted-throat-" + dragon.TotalThroatHits, true,
                            $"before={before}; now={dragon.TotalThroatHits}; actual virtual sword-tip peak={peak:F2} m/s; window={dragon.State}; age={dragon.StateAge:F2}s");
                    if (dragon.TotalThroatHits >= 3) break;
                }

                bool fell = Live() && dragon.TotalThroatHits == 3 && dragon.FallKind == 1;
                check("dragon-first-fall-from-three-hits", fell,
                    $"hits={dragon.TotalThroatHits}; phase={dragon.Phase}; state={dragon.State}; age={dragon.StateAge:F2}; tip peak={peak:F2}; max palm reach={maxReach:F2}; tip/collider min gap={minGap:F3}; last-hit observations={contacts}");
                if (!fell) yield break;
                float fallTimeout = Time.time + 4.2f;
                while (Live() && dragon.Phase == 1 && Time.time < fallTimeout)
                {
                    frame.right = rightRest;
                    SlimeLook(dragon.transform.position + Vector3.up * 1.25f);
                    Send("dragon-observe-first-fall-with-no-stroke");
                    yield return null;
                }
                check("dragon-natural-phase-two-unlocked", Live() && dragon.Phase == 2 && dragon.TotalThroatHits == 3
                    && dragon.ScalesDamaged && dragon.FlightAllowed,
                    $"phase={dragon.Phase}; hits={dragon.TotalThroatHits}/9; scales={dragon.ScalesDamaged}; flight allowed={dragon.FlightAllowed}; victory/reward not tested");
                if (follow && Live() && dragon.Phase == 2 && dragon.TotalThroatHits == 3) yield return DragonFollowThrough(dragon, shield, cleaver, throat);
                Neutral();
            }


            // Test Mandrake / Test Basilisk Runner methods. Only initial loadout and floor entry
            // use the actual debug UI; the hunts are real input with God mode OFF.
            bool RuinsLive => Steady && D != null && D.InDungeon && D.Level == 2 &&
                !DTime.Paused && !Guide.God && !DebugOverlay.VrMenuOpen;

            IEnumerator RuinsFrames(string label, int frames)
            {
                for (int i = 0; i < frames && RuinsLive; i++)
                { SlimeInput(label); yield return null; }
            }

            void RuinsHand(bool left, Vector3 at, Quaternion rotation, float grip)
            {
                var h = left ? frame.left : frame.right;
                h.pose = VirtualVrInput.FromWorldPose(at, rotation);
                h.grip = grip; h.trigger = 0f;
                if (left) frame.left = h; else frame.right = h;
            }

            void RuinsRestCleaver()
            {
                var r = frame.right;
                r.pose = new VrPose(new Vector3(.31f, .86f, .24f), Quaternion.identity);
                r.grip = 1f; r.trigger = 0f; frame.right = r;
            }

            void RuinsHeight(float y)
            {
                var h = frame.head; h.position.y = y; frame.head = h;
            }

            static BoxCollider RuinsHitBox(Monster owner, Zone zone, string name)
            {
                if (owner == null) return null;
                foreach (var hit in owner.GetComponentsInChildren<HitZone>())
                    if (hit.Owner == owner && hit.Zone == zone && hit.name == name &&
                        hit.TryGetComponent<BoxCollider>(out var c)) return c;
                return null;
            }

            static MonsterGrabPoint RuinsActiveGrip(Monster owner)
            {
                if (owner == null) return null;
                foreach (var point in owner.GetComponentsInChildren<MonsterGrabPoint>())
                    if (point.Owner == owner && point.Active && point.TryGetComponent<Collider>(out var c) && c.enabled)
                        return point;
                return null;
            }

            IEnumerator RuinsLeftGrip(MonsterGrabPoint grip, string key)
            {
                if (grip == null) yield break;
                var col = grip.GetComponent<Collider>();
                if (col == null) yield break;
                StickL(Vector2.zero);
                for (int i = 0; i < 13 && RuinsLive && grip != null && col != null; i++)
                {
                    if (P.Left.Held == null)
                    {
                        var center = col.bounds.center;
                        if (!col.enabled || Vector3.Distance(center, P.HeadPos - Vector3.up * .25f) > .98f)
                            yield break;
                        RuinsHand(true, center, P.Cam.transform.rotation, i >= 6 ? 1f : 0f);
                    }
                    SlimeInput(key + (i >= 6 ? "-grip" : "-aim"));
                    yield return null;
                }
            }

            IEnumerator RuinsWalk(Vector3 to, string label, float until, float radius = .22f, float speed = .91f)
            {
                reached = false;
                for (int i = 0; i < 920 && RuinsLive && Time.realtimeSinceStartup < until; i++)
                {
                    var delta = Flat(to - P.Feet);
                    if (delta.magnitude <= radius) { reached = true; break; }
                    // Gaze below a basilisk's eyes even when locomoting toward it.
                    SlimeLook(P.Feet + delta + Vector3.up * .60f);
                    SlimeSteer(delta, delta.magnitude < .40f ? Mathf.Min(.52f, speed) : speed);
                    SlimeInput(label); yield return null;
                }
                StickL(Vector2.zero);
                yield return RuinsFrames(label + "-neutral", 2);
                reached = reached || (RuinsLive && Flat(P.Feet - to).magnitude <= radius);
            }

            IEnumerator RuinsRoute(int start, int goal, int[] parent, float until, string key)
            {
                reached = start == goal;
                if (reached) yield break;
                var route = new System.Collections.Generic.List<int>();
                for (int i = goal; i != start; i = parent[i]) route.Add(i);
                route.Add(start); route.Reverse();
                for (int i = 1; i < route.Count && RuinsLive && Time.realtimeSinceStartup < until; i++)
                {
                    int a = route[i - 1], b = route[i];
                    var src = D.RoomFlatBounds(a); var dst = D.RoomFlatBounds(b);
                    var dir = Flat(dst.center - src.center).normalized;
                    float srcHalf = Mathf.Abs(dir.x) > .5f ? src.extents.x : src.extents.z;
                    float dstHalf = Mathf.Abs(dir.x) > .5f ? dst.extents.x : dst.extents.z;
                    var mouthA = src.center + dir * (srcHalf - .48f);
                    var mouthB = dst.center - dir * (dstHalf - .52f);
                    var side = SlimeDetour(mouthA, a);
                    if (side.HasValue)
                    {
                        yield return RuinsWalk(side.Value, key + "-detour-" + a, until);
                        if (!reached) yield break;
                    }
                    yield return RuinsWalk(mouthA, key + "-exit-room-" + a, until);
                    if (!reached) yield break;
                    yield return RuinsWalk(mouthB, key + "-enter-room-" + b, until, .17f);
                    if (!reached) yield break;
                }
                reached = RuinsLive && D.RoomIndexAt(P.Feet) == goal;
            }

            sealed class RuinsResult
            {
                public int id, drops, strokes, acceptedNeck;
                public string stage = "approach", state = "-", decision = "-";
                public bool leafHeld, cut, naturalPeck, bentHead, leftAtCapture, toolAtCapture;
                public MonsterGrabPoint grip;
                public DungeonLoot pickup;
                public DeathReason? defeat;
                public Vector3 drop;
                public float hp;
                public bool CapturePassed => defeat == DeathReason.Captured && drops > 0 && leftAtCapture && toolAtCapture;
                public string Summary => $"ID={id}; stage={stage}; state={state}; decision={decision}; " +
                    $"death={defeat}; new drops={drops}; left grip at event={leftAtCapture}; cleaver right={toolAtCapture}; " +
                    $"leaf grip={leafHeld}; leaf cut={cut}; peck missed={naturalPeck}; neck hits={acceptedNeck}; " +
                    $"grab window={bentHead}; swings={strokes}; HP={hp:F1}";
            }

            IEnumerator RuinsObserve(Monster m, Tool tool, ItemId lootId, RuinsResult result, IEnumerator fight)
            {
                var old = new System.Collections.Generic.HashSet<DungeonLoot>();
                foreach (var item in DungeonLoot.All)
                    if (item != null && item.Id == lootId) old.Add(item);
                void OnDeath(Monster defeated, DeathReason why)
                {
                    if (defeated == null || defeated.Id != result.id) return;
                    result.defeat = why; result.state = defeated.State;
                    result.decision = defeated.LastHuntDecision ?? "-";
                    // This event precedes the monster's routine clearing the gripped object from the hand.
                    result.leftAtCapture = RuinsLive && result.grip != null && ReferenceEquals(P.Left.Held, result.grip);
                    result.toolAtCapture = RuinsLive && P.Right.HeldTool == tool && tool.Holder == P.Right;
                    foreach (var item in DungeonLoot.All)
                    {
                        if (item == null || item.Id != lootId || item.Amount <= 0 ||
                            old.Contains(item) || !item.transform.IsChildOf(D.WorldRoot)) continue;
                        result.drops += item.Amount; result.drop = item.transform.position; result.pickup = item;
                    }
                }
                GameEvents.MonsterDied += OnDeath;
                try { yield return fight; }
                finally { GameEvents.MonsterDied -= OnDeath; }
                result.hp = P != null && P.Health != null ? P.Health.HP : 0f;
                if (m != null && !m.Dead)
                { result.state = m.State; result.decision = m.LastHuntDecision ?? result.decision; }
            }

            IEnumerator RuinsCleaverStroke(Monster target, Tool tool, BoxCollider zone, bool horizontal,
                float until, string label, RuinsResult result)
            {
                if (zone == null || !zone.enabled) yield break;
                var localTip = tool.transform.InverseTransformPoint(tool.Tip.position);
                var palmFrom = P.Right.transform.position;
                var rotationFrom = P.Right.transform.rotation;
                bool sent = false;
                StickL(Vector2.zero);
                for (int i = 1; i <= 36 && RuinsLive && Time.realtimeSinceStartup < until; i++)
                {
                    if (target == null || target.Dead || zone == null || !zone.enabled ||
                        P.Right.HeldTool != tool) yield break;
                    var center = zone.transform.TransformPoint(zone.center);
                    var forward = Flat(center - P.Feet);
                    if (forward.sqrMagnitude < .04f) yield break;
                    forward.Normalize();
                    var rotation = Quaternion.LookRotation(forward, Vector3.up);
                    if (horizontal) rotation *= Quaternion.Euler(0, 0, 90f);
                    // Horizontal draw cut: leading edge moves across the leaf base. Vertical
                    // edge chop: the blade normal is sideways while the tool travels down.
                    var axis = horizontal ? Vector3.Cross(Vector3.up, forward) : Vector3.down;
                    var lineStart = center - axis * .35f;
                    var tip = lineStart + axis * (.54f * Mathf.Clamp01((i - 20) / 16f));
                    var palmAt = tip - rotation * localTip;
                    var palm = i <= 9 ? Vector3.Lerp(palmFrom, palmAt, i / 9f) : palmAt;
                    var q = i <= 9 ? Quaternion.Slerp(rotationFrom, rotation, i / 9f) : rotation;
                    if (Vector3.Distance(palm, P.HeadPos - Vector3.up * .27f) > .98f)
                    {
                        result.stage = label + "-palm-outside-reach";
                        yield break;
                    }
                    RuinsHand(false, palm, q, 1f);
                    SlimeLook(center);
                    SlimeInput(label + (i <= 20 ? "-edge-air-aim" : "-move-edge-through-zone"));
                    if (i > 20 && !sent) { sent = true; result.strokes++; }
                    yield return null;
                }
            }

            Vector3 RuinsSpotNear(Vector3 target, float distance, int room)
            {
                var from = Flat(P.Feet - target).normalized;
                if (from.sqrMagnitude < .05f) from = -Flat(P.HeadForward).normalized;
                var first = target + from * distance;
                first.y = P.Feet.y;
                Vector3 best = first;
                float score = float.PositiveInfinity;
                foreach (float angle in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f })
                {
                    var at = target + Quaternion.Euler(0, angle, 0) * from * distance;
                    at.y = P.Feet.y;
                    if (room >= 0 && D.RoomIndexAt(at) != room) continue;
                    if (Rays.Blocked(at + Vector3.up * .48f, target, P.transform)) continue;
                    bool straight = ClearRouteSegment(P.Feet, at);
                    float value = Flat(at - P.Feet).magnitude + (straight ? 0f : 6f);
                    if (value < score) { best = at; score = value; }
                }
                return best;
            }

            IEnumerator RuinsMandrakeFight(Mandrake m, Tool tool, RuinsResult obs, float until)
            {
                RuinsHeight(.86f);
                RuinsRestCleaver();
                var leaves = RuinsActiveGrip(m);
                var leafCol = leaves != null ? leaves.GetComponent<Collider>() : null;
                var cut = RuinsHitBox(m, Zone.Leaves, "MandrakeCutZone");
                if (leafCol == null || cut == null || !cut.enabled)
                { obs.stage = "leaf or exact cut collider missing"; yield break; }

                var spot = RuinsSpotNear(leafCol.bounds.center, .56f, D.RoomIndexAt(m.transform.position));
                var detour = SlimeDetour(spot, D.RoomIndexAt(P.Feet));
                if (detour.HasValue)
                    yield return RuinsWalk(detour.Value, "mandrake-crouch-around-obstacle", until, .24f, .68f);
                yield return RuinsWalk(spot, "mandrake-crouch-to-leaves", until, .12f, .64f);
                if (!reached || !RuinsLive || m == null || m.Dead || P.Left.Held != null)
                { obs.stage = "could not walk to leaf grip"; yield break; }

                obs.stage = "leaf grip";
                SlimeLook(leafCol.bounds.center);
                yield return RuinsLeftGrip(leaves, "mandrake-left-leaf");
                obs.leafHeld = RuinsLive && m != null && !m.Dead && m.State == "Схвачена" &&
                    ReferenceEquals(P.Left.Held, leaves);
                if (!obs.leafHeld) yield break;
                Shot("mandrake-leaves-in-left-hand");
                obs.stage = "horizontal cut";
                for (int i = 0; i < 3 && RuinsLive && m != null && m.State == "Схвачена" &&
                    ReferenceEquals(P.Left.Held, leaves) && m.StateAge < m.HoldWindowSeconds - .60f; i++)
                {
                    yield return RuinsCleaverStroke(m, tool, cut, true, until, "mandrake-horizontal-cutter", obs);
                    if (m == null || m.Dead || m.State != "Схвачена") break;
                    yield return RuinsFrames("mandrake-release-hit-cooldown-not-leaf-grip", 19);
                }

                obs.cut = RuinsLive && m != null && !m.Dead && m.State == "Срезана" &&
                    m.LastHuntDecision == "mandrake-cut" && m.StateAge < m.RootWindowSeconds;
                if (!obs.cut) yield break;
                obs.stage = "root grip";
                obs.grip = RuinsActiveGrip(m);
                var root = obs.grip != null ? obs.grip.GetComponent<Collider>() : null;
                if (root == null || ReferenceEquals(obs.grip, leaves)) yield break;
                Shot("mandrake-cut-exposes-root");
                // Park the right cleaver away to avoid confusing left Grip with two-handed support.
                RuinsRestCleaver();
                var l = frame.left; l.grip = 0f; l.trigger = 0f; frame.left = l;
                yield return RuinsFrames("mandrake-open-left-grip-clear-cleaver", 8);
                if (m == null || m.Dead || m.State != "Срезана") yield break;
                yield return RuinsLeftGrip(obs.grip, "mandrake-left-root");
                bool heldWithoutLoot = m != null && !m.Dead && m.State == "Срезана" &&
                    ReferenceEquals(P.Left.Held, obs.grip) && Mathf.Abs(obs.grip.PullUp) < .06f;
                check("mandrake-root-grip-alone-does-not-extract", heldWithoutLoot,
                    "Actual left Grip at ground level; no root capture without a measured lift.");
                if (!heldWithoutLoot) { obs.stage = "root grip changed state before lifting"; yield break; }

                var pickup = P.Left.transform.position;
                var rotation = P.Left.transform.rotation;
                RuinsHand(true, pickup, rotation, 0f);
                yield return RuinsFrames("mandrake-left-release-without-pull", 4);
                bool rearmed = m != null && !m.Dead && m.State == "Срезана" &&
                    P.Left.Held == null && obs.grip.Active;
                check("mandrake-root-release-rearms-without-loot", rearmed,
                    "Actual Grip release without lift leaves the root available.");
                if (!rearmed) { obs.stage = "root did not rearm after neutral release"; yield break; }
                yield return RuinsLeftGrip(obs.grip, "mandrake-left-root-regrip");
                if (m == null || m.Dead || !ReferenceEquals(P.Left.Held, obs.grip))
                { obs.stage = "root regrip not established"; yield break; }

                pickup = P.Left.transform.position;
                rotation = P.Left.transform.rotation;
                float lifted = 0f;
                float requiredLift = Mandrake.RootPullHeight;
                obs.stage = "root vertical lift through held Grip";
                for (int i = 1; i <= 16 && RuinsLive && m != null && !m.Dead &&
                    ReferenceEquals(P.Left.Held, obs.grip) && Time.realtimeSinceStartup < until; i++)
                {
                    RuinsHand(true, pickup + Vector3.up * ((requiredLift + .07f) * i / 16f), rotation, 1f);
                    SlimeInput("mandrake-root-lift-with-actual-left-grip");
                    yield return null;
                    lifted = Mathf.Max(lifted, P.Left.transform.position.y - pickup.y);
                }
                check("mandrake-root-physical-lift", (m == null || m.Dead) && lifted >= requiredLift - .01f,
                    $"measured hand lift={lifted:F3}m; threshold={requiredLift:F3}m; fresh loot scored independently; no game-state calls.");
            }

            IEnumerator MandrakeTestEntry() => RuinsTestEntry("mandrake", ItemId.MandrakeRoot,
                m => m is Mandrake, (m, tool, result, until) => RuinsMandrakeFight((Mandrake)m, tool, result, until),
                result => result.leafHeld && result.cut);


            IEnumerator RuinsTestEntry(string key, ItemId loot,
                Func<Monster, bool> matches, Func<Monster, Tool, RuinsResult, float, IEnumerator> fight,
                Func<RuinsResult, bool> conforms, bool ordinary = false)
            {
                if (ordinary)
                {
                    bool entered = OrdinarySafe && RuinsLive && P.Has(ToolType.Cleaver);
                    check(key + "-ordinary-ruins-entry", entered, "Actual prior portal with purchased cleaver; no loadout or floor selector.");
                    if (!entered) yield break;
                    reached = true;
                }
                else
                {
                    bool assisted = Steady && DebugOverlay.TestMode && SaveSystem.VrLabProfileActive &&
                        SaveSystem.VrLabProfileCheats && !Guide.God && D != null;
                    check(key + "-assisted-profile", assisted, "isolated debug profile; real UI unlock and entry only; God OFF");
                    if (!assisted) yield break;
                    yield return MenuButton("Инструменты и +1000", key + "-ui-cleaver-grant",
                        () => P.Has(ToolType.Cleaver), () => "loadout from real controller Trigger; not a natural unlock");
                    if (!reached || !P.Has(ToolType.Cleaver)) yield break;
                    yield return MenuButton("Этаж 2", key + "-ui-floor-two-entry",
                        () => D.InDungeon && D.Level == 2 && Steady && !DebugOverlay.VrMenuOpen,
                        () => $"floor={D.Level}; assisted floor entry with real menu Trigger; God OFF={(!Guide.God)}");
                }
                if (!reached || !RuinsLive || D.Layout == null) yield break;
                if (!P.Tools.TryGetValue(ToolType.Cleaver, out var tool) ||
                    tool == null || tool.Home == null || !tool.IsHome || tool.Tip == null)
                { check(key + "-real-cleaver-grip", false, "cleaver not on its ordinary mount"); yield break; }

                RightHand(tool.Home.position, true, grip: 0f);
                yield return RuinsFrames(key + "-right-at-cleaver-holster", 12);
                RightHand(tool.Home.position, true, grip: 1f);
                yield return RuinsFrames(key + "-right-grip-cleaver", 10);
                bool held = RuinsLive && P.Right.HeldTool == tool && tool.Holder == P.Right;
                check(key + "-real-cleaver-grip", held, "right hand picked up via production VR Grip");
                if (!held) { Shot(key + "-failed-holster"); yield break; }

                RuinsRestCleaver();
                var plan = new DungeonSourcePlan { Floor = 2 };
                OvergrownRuins.DescribeBlocksForEditor(plan);
                bool valid = plan.Rooms.Count > 0 && plan.Rooms.Count == D.Layout.Rooms.Count;
                if (valid)
                {
                    var origin = D.RoomCenter(0) - Flat(plan.Rooms[0].center);
                    for (int i = 0; valid && i < plan.Rooms.Count; i++)
                        valid = Flat(D.RoomCenter(i) - origin - plan.Rooms[i].center).magnitude < .12f;
                }
                if (!valid)
                { check(key + "-genuine-hunt", false, "authored Ruins graph not aligned to the runtime floor"); yield break; }

                var skipped = new System.Collections.Generic.HashSet<int>();
                var failures = new System.Collections.Generic.List<string>();
                float deadline = Time.realtimeSinceStartup + 54f;
                for (int attempt = 1; attempt <= 3 && RuinsLive && Time.realtimeSinceStartup < deadline; attempt++)
                {
                    int start = SlimeRoom();
                    if (start < 0) break;
                    int[] parent = SlimeRoomParents(plan, start);
                    int destination = -1;
                    float best = float.PositiveInfinity;
                    Monster selected = null;
                    foreach (var m in MonsterRegistry.Alive)
                    {
                        if (m == null || m.Dead || !m.Initialized || !matches(m) || skipped.Contains(m.Id)) continue;
                        int room = D.RoomIndexAt(m.transform.position);
                        int hops = SlimeHops(room, start, parent);
                        if (hops < 0) continue;
                        float rank = 35f * hops + Flat(m.Center - P.Feet).magnitude;
                        if (hops == 0 && Rays.Blocked(P.HeadPos, m.Center, P.transform)) rank += 12f;
                        if (rank < best) { best = rank; selected = m; destination = room; }
                    }
                    if (selected == null) break;
                    int identity = selected.Id;
                    skipped.Add(identity);
                    RuinsHeight(1.45f);
                    yield return RuinsRoute(start, destination, parent, Mathf.Min(deadline, Time.realtimeSinceStartup + 25f), key);
                    if (!reached || selected == null || selected.Dead)
                    {
                        failures.Add($"attempt={attempt}; ID={identity}; room={destination}; live room route not reached");
                        Shot(key + "-route-blocked-" + attempt); continue;
                    }

                    var result = new RuinsResult { id = identity, hp = P.Health.HP };
                    float until = Mathf.Min(deadline, Time.realtimeSinceStartup + 18f);
                    yield return RuinsObserve(selected, tool, loot, result, fight(selected, tool, result, until));
                    string detail = $"attempt={attempt}; floor=2; room={destination}; God OFF={(!Guide.God)}; {result.Summary}";
                    if (result.CapturePassed && conforms(result))
                    {
                        check(key + "-genuine-hunt", true, detail);
                        for (int i = 0; i < 10 && RuinsLive; i++)
                        { SlimeLook(result.drop); SlimeInput(key + "-look-at-live-drop"); yield return null; }
                        Shot(key + "-capture-and-live-drop");
                        yield return RuinsFrames(key + "-capture-proof-hold", 15);
                        if (ordinary) yield return StoreJelly(result.pickup, tool, true);
                        yield break;
                    }
                    failures.Add(detail); Shot(key + "-attempt-unscored-" + attempt);
                    // Release at unchanged pose before resetting the hand; don't lift failed leaf grips.
                    var left = frame.left; left.grip = 0f; left.trigger = 0f; frame.left = left;
                    RuinsRestCleaver();
                    yield return RuinsFrames(key + "-release-left-before-retry", 8);
                    frame.left = VrInputFrame.Neutral().left;
                }
                check(key + "-genuine-hunt", false, failures.Count == 0 ?
                    "No eligible nearby monster found via the active floor-two room graph." : string.Join(" | ", failures));
                Shot(key + "-hunt-unconfirmed");
            }




            // Basilisk-only Runner fragment. Uses the shared Ruins harness shipped with Mandrake.
            IEnumerator BasiliskTestEntry() => RuinsTestEntry("basilisk", ItemId.BasiliskMeat,
                m => m is Basilisk, (m, tool, result, until) => RuinsBasiliskFight((Basilisk)m, tool, result, until),
                result => result.naturalPeck && result.acceptedNeck == 2 && result.bentHead);

            Vector3? BasiliskDodgePoint(Basilisk b, Vector3 peck)
            {
                var side = Vector3.Cross(Vector3.up, Flat(b.transform.forward).normalized);
                if (side.sqrMagnitude < .05f) return null;
                int room = D.RoomIndexAt(P.Feet);
                foreach (float n in new[] { .98f, -.98f, 1.18f, -1.18f })
                {
                    var p = P.Feet + side * n;
                    if ((room >= 0 && D.RoomIndexAt(p) != room) || Flat(p - peck).magnitude < .91f ||
                        !ClearRouteSegment(P.Feet, p)) continue;
                    bool hazard = false;
                    foreach (var h in Hazard.All)
                        if (h != null && Flat(h.transform.position - p).magnitude < h.Radius + .18f)
                        { hazard = true; break; }
                    if (!hazard) return p;
                }
                return null;
            }

            IEnumerator BasiliskRearm(Tool tool, BoxCollider neck, float until)
            {
                // A gentle recovery motion cannot count as a second edge strike.
                var localTip = tool.transform.InverseTransformPoint(tool.Tip.position);
                var from = P.Right.transform.position;
                var startRotation = P.Right.transform.rotation;
                for (int i = 1; i <= 43 && RuinsLive && Time.realtimeSinceStartup < until; i++)
                {
                    if (neck == null || !neck.enabled || P.Right.HeldTool != tool) yield break;
                    var center = neck.transform.TransformPoint(neck.center);
                    var direction = Flat(center - P.Feet);
                    if (direction.sqrMagnitude < .04f) yield break;
                    var q = Quaternion.LookRotation(direction, Vector3.up);
                    var palmAt = center + Vector3.up * .35f - q * localTip;
                    var palm = Vector3.Lerp(from, palmAt, i / 43f);
                    if (Vector3.Distance(palm, P.HeadPos - Vector3.up * .27f) > .98f) yield break;
                    RuinsHand(false, palm, Quaternion.Slerp(startRotation, q, i / 43f), 1f);
                    SlimeLook(center);
                    SlimeInput("basilisk-lift-cleaver-slowly-out-of-contact");
                    yield return null;
                }
            }


            // Basilisk only: the speed rating occurs on FIRST contact over a ~0.10 s sample.
            // Keep the entire downward run-up clear of weak-neck extents and authored cleaver cast radius.
            IEnumerator BasiliskFastEdge(Basilisk target, Tool tool, BoxCollider neck, float until, RuinsResult obs)
            {
                if (neck == null || !neck.enabled) yield break;
                const float cleaverProbeRadius = .08f;
                const float freeRunIn = .34f;
                const int fastFrames = 9;
                var tipLocal = tool.transform.InverseTransformPoint(tool.Tip.position);
                var palm0 = P.Right.transform.position;
                var rotation0 = P.Right.transform.rotation;
                var original = neck.bounds;
                var initial = tool.Tip.position;
                bool nearContact = Flat(initial - original.center).magnitude < .27f &&
                    initial.y < original.max.y + .17f;
                int lift = nearContact ? 43 : 24;
                const int settled = 9;
                int priorHits = target.NeckHits;
                bool accepted = false;
                StickL(Vector2.zero);
                for (int i = 1; i <= lift + settled + fastFrames && RuinsLive && Time.realtimeSinceStartup < until; i++)
                {
                    if (target == null || target.Dead || neck == null || !neck.enabled ||
                        target.State != "Клюв застрял" || P.Right.HeldTool != tool) yield break;
                    var bounds = neck.bounds;
                    var center = neck.transform.TransformPoint(neck.center);
                    var aim = Flat(center - P.Feet);
                    if (aim.sqrMagnitude < .04f) yield break;
                    var q = Quaternion.LookRotation(aim, Vector3.up);
                    float high = bounds.max.y + cleaverProbeRadius + freeRunIn;
                    float low = center.y - .04f;
                    float k = Mathf.Clamp01((i - lift - settled) / (float)fastFrames);
                    // Fall in one vertical line through the exact live weak-neck box. The blade
                    // normal stays horizontal, perpendicular to the entire downstroke.
                    var tip = new Vector3(center.x, Mathf.Lerp(high, low, k), center.z);
                    var settledPalm = tip - q * tipLocal;
                    var palm = i <= lift ? Vector3.Lerp(palm0, settledPalm, i / (float)lift) : settledPalm;
                    var rotation = i <= lift ? Quaternion.Slerp(rotation0, q, i / (float)lift) : q;
                    if (Vector3.Distance(palm, P.HeadPos - Vector3.up * .27f) > .98f)
                    {
                        obs.stage = "basilisk fast edge outside real palm reach";
                        yield break;
                    }
                    RuinsHand(false, palm, rotation, 1f);
                    SlimeLook(center);
                    if (i == lift + settled + 1) obs.strokes++;
                    SlimeInput(k > 0f ? "basilisk-fast-edge-across-weak-neck" : "basilisk-clear-air-runup-aim");
                    yield return null;
                    if (!accepted && target != null && target.NeckHits > priorHits)
                    {
                        accepted = true; obs.acceptedNeck = target.NeckHits;
                        obs.stage = $"weak neck accepted during fast translation; tip speed={tool.TipVelocity.magnitude:F2} m/s; full stroke={high - low:F2} m";
                        Debug.Log($"[Basilisk VR] accepted neck={obs.acceptedNeck}; speed={tool.TipVelocity.magnitude:F2}; " +
                            $"precontact travel={freeRunIn:F2}; stroke={high - low:F2}");
                        if (target.State == "Оглушён") yield break;
                    }
                }
            }


            IEnumerator RuinsBasiliskFight(Basilisk b, Tool tool, RuinsResult obs, float until)
            {
                var neck = RuinsHitBox(b, Zone.Neck, "BasiliskWeakNeck");
                if (neck == null) { obs.stage = "exact weak-neck collider missing"; yield break; }
                RuinsHeight(1.47f);
                RuinsRestCleaver();
                string prior = "-";
                bool sawLockedWindup = false;
                Vector3? dodgeTo = null, detourTo = null;
                Vector3 peck = default, from = default;
                int repath = 0, cycles = 0;
                obs.stage = "approach, look below eyes";
                while (RuinsLive && b != null && !b.Dead && P.Right.HeldTool == tool && Time.realtimeSinceStartup < until)
                {
                    string state = obs.state = b.State;
                    obs.decision = b.LastHuntDecision ?? "-";
                    var at = b.transform.position;
                    var to = Flat(at - P.Feet);
                    float distance = to.magnitude;
                    // Player head pitch is a real synthetic HMD input. Looking at the knees avoids the gaze check.
                    SlimeLook(at + Vector3.up * .27f);

                    if (state == "Замах" && prior != "Замах")
                    {
                        var ring = b.transform.Find("PeckTarget");
                        peck = ring != null ? ring.position : at + Flat(b.transform.forward).normalized * 1.6f;
                        from = P.Feet;
                        sawLockedWindup = true;
                        dodgeTo = BasiliskDodgePoint(b, peck);
                        obs.stage = dodgeTo.HasValue ? "real sidestep during windup" : "no unobstructed sidestep location";
                        if (dodgeTo.HasValue) Shot("basilisk-peck-tell-and-sidestep");
                    }
                    if (state == "Клюв застрял" && prior != "Клюв застрял")
                    {
                        cycles++;
                        float actualTravel = Flat(P.Feet - from).magnitude;
                        float actualMiss = Flat(P.Feet - peck).magnitude;
                        bool natural = sawLockedWindup && dodgeTo.HasValue && actualTravel > .40f && actualMiss >= .80f;
                        obs.naturalPeck |= natural;
                        obs.stage = natural ? "peck missed after physical sidestep" :
                            $"unscored natural miss: moved={actualTravel:F2}; away from peck={actualMiss:F2}";
                        dodgeTo = null; sawLockedWindup = false;
                        if (natural) Shot("basilisk-peck-stuck-open-neck");
                    }
                    prior = state;

                    if (state == "Клюв застрял" && obs.naturalPeck && neck.enabled && cycles <= 4)
                    {
                        RuinsHeight(.99f);
                        var center = neck.transform.TransformPoint(neck.center);
                        var delta = Flat(center - P.Feet);
                        if (delta.magnitude > .90f || delta.magnitude < .40f ||
                            Rays.Blocked(P.HeadPos, center, P.transform))
                        {
                            var spot = RuinsSpotNear(center, .61f, D.RoomIndexAt(at));
                            yield return RuinsWalk(spot, "basilisk-step-to-open-neck", Mathf.Min(until,
                                Time.realtimeSinceStartup + 1.65f), .13f, .86f);
                        }
                        if (!RuinsLive || b == null || b.Dead || b.State != "Клюв застрял" || !neck.enabled)
                            continue;
                        obs.stage = "first or second edge stroke at live weak neck";
                        int before = b.NeckHits;
                        if (before == 1) yield return BasiliskRearm(tool, neck, until);
                        if (b != null && !b.Dead && b.State == "Клюв застрял" && neck.enabled)
                            yield return BasiliskFastEdge(b, tool, neck, until, obs);
                        if (b == null || b.Dead) break;
                        obs.acceptedNeck = b.NeckHits;
                        if (obs.acceptedNeck > before)
                            Shot("basilisk-neck-hit-" + obs.acceptedNeck);
                        if (b.State == "Клюв застрял" && obs.acceptedNeck == before)
                            yield return RuinsFrames("basilisk-allow-real-hit-cooldown", 20);
                        continue;
                    }

                    if (state == "Оглушён" && b.NeckHits == 2 && obs.naturalPeck)
                    {
                        obs.acceptedNeck = b.NeckHits;
                        obs.bentHead = true; obs.stage = "left head grip";
                        obs.grip = RuinsActiveGrip(b);
                        var col = obs.grip != null ? obs.grip.GetComponent<Collider>() : null;
                        if (col == null) yield break;
                        RuinsHeight(.96f); RuinsRestCleaver();
                        var center = col.bounds.center;
                        if (Flat(center - P.Feet).magnitude > .70f)
                        {
                            var spot = RuinsSpotNear(center, .56f, D.RoomIndexAt(at));
                            yield return RuinsWalk(spot, "basilisk-close-to-unconscious-head",
                                Mathf.Min(until, Time.realtimeSinceStartup + 1.75f), .13f, .87f);
                        }
                        if (!RuinsLive || b == null || b.Dead || b.State != "Оглушён") continue;
                        Shot("basilisk-head-ready-left-grip");
                        yield return RuinsLeftGrip(obs.grip, "basilisk-left-head");
                        if (obs.defeat.HasValue || b == null || b.Dead) yield break;
                        yield return RuinsFrames("basilisk-head-grip-observation", 10);
                        continue;
                    }

                    RuinsHeight(1.47f);
                    if ((state == "Замах" || state == "Клевок") && dodgeTo.HasValue)
                    {
                        var delta = Flat(dodgeTo.Value - P.Feet);
                        SlimeSteer(delta, delta.magnitude <= .055f ? 0f : .98f);
                    }
                    else if (state == "Замах" || state == "Клевок" || state == "Клюв застрял" || state == "Оглушён")
                        StickL(Vector2.zero);
                    else
                    {
                        if (state != "Хвост: замах") { dodgeTo = null; sawLockedWindup = false; }
                        if (distance > 1.89f)
                        {
                            var goal = P.Feet + to.normalized * (distance - 1.81f);
                            if (Time.frameCount >= repath)
                            { detourTo = SlimeDetour(goal, D.RoomIndexAt(P.Feet)); repath = Time.frameCount + 20; }
                            if (detourTo.HasValue && Flat(detourTo.Value - P.Feet).magnitude < .24f) detourTo = null;
                            SlimeSteer(Flat((detourTo ?? goal) - P.Feet));
                        }
                        else if (distance < 1.34f && to.sqrMagnitude > .025f) SlimeSteer(-to, .65f);
                        else StickL(Vector2.zero);
                    }
                    RuinsRestCleaver();
                    SlimeInput(dodgeTo.HasValue ? "basilisk-left-stick-sidestep" : "basilisk-live-approach-low-gaze");
                    yield return null;
                }
            }



            IEnumerator MimicViaFortress() => Fortress(true);
            IEnumerator ArmorViaFortress() => Fortress(false);
            // Optional continuation: call from DragonPhaseOneSmoke BEFORE Neutral(),
            // and only if phase==2 / hits==3. No setup shortcuts in this stage. Stages are independently reported.
            IEnumerator DragonFollowThrough(Dragon dragon, Tool shield, Tool cleaver, BoxCollider throat)
            {
                var world = D.WorldRoot;
                var pivot = dragon.transform.Find("HeadPivot");
                var end = Time.realtimeSinceStartup + 100f;
                bool Running() => Steady && D.WorldRoot == world && !Guide.God && !DTime.Paused
                    && Time.realtimeSinceStartup < end;
                bool Live() => Running() && dragon != null && !dragon.Dead;
                Vector3 Forward() => Flat(dragon.transform.forward).normalized;
                Vector3 Mouth() => pivot.TransformPoint(new Vector3(0f, .1f, 1f));
                Vector3 ScaleCenter() => throat.transform.TransformPoint(throat.center);
                Vector3 Landing() => D.Arena != null ? D.Arena.GroundAt(0) : DungeonManager.Origin + DragonLair.GroundPoints[0];
                void Send(string label) { frame.label = label; frame.frames = 1; send(frame); }
                void SetHand(bool left, Vector3 pos, Quaternion rot, float grip)
                {
                    var hand = left ? frame.left : frame.right;
                    hand.pose = VirtualVrInput.FromWorldPose(pos, rot);
                    hand.trigger = 0f; hand.grip = grip;
                    if (left) frame.left = hand; else frame.right = hand;
                }
                void Guard()
                {
                    if (shield.Holder != P.Left) return;
                    var aim = (Mouth() - P.HeadPos).normalized;
                    SetHand(true, P.HeadPos + aim * .42f, Quaternion.LookRotation(aim), 1f);
                }
                void RestCleaver()
                {
                    var hand = frame.right;
                    hand.pose = new VrPose(new Vector3(.28f, 1.10f, .25f), Quaternion.identity);
                    hand.grip = 1f; hand.trigger = 0f; frame.right = hand;
                }
                void RestShield()
                {
                    var hand = frame.left;
                    hand.pose = new VrPose(new Vector3(-.34f, 1.08f, .26f), Quaternion.identity);
                    hand.grip = 1f; hand.trigger = 0f; frame.left = hand;
                }
                void Steer(Vector3 goal)
                {
                    var delta = Flat(goal - P.Feet);
                    if (delta.magnitude < .11f) StickL(Vector2.zero);
                    else SlimeSteer(delta, Mathf.Clamp(delta.magnitude * 2.7f, .37f, 1f));
                }
                if (!Live() || dragon.Phase != 2 || dragon.TotalThroatHits != 3
                    || shield.Holder != P.Left || cleaver.Holder != P.Right)
                { check("dragon-continuation-setup", false, "needs live phase 2/3 hits and the same left shield/right cleaver"); yield break; }

                Vector3 DodgeGoal(Vector3 reference)
                {
                    var start = P.Feet;
                    var radial = Flat(start - Mouth()).normalized;
                    if (radial.sqrMagnitude < .5f) radial = Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, radial);
                    var best = start + radial * 2f;
                    var score = float.PositiveInfinity;
                    for (int i = 0; i < 12; i++)
                    {
                        var candidate = start + Quaternion.AngleAxis(i * 30f, Vector3.up) * radial * 2.1f;
                        var relative = Flat(candidate - dragon.RoomBounds.center);
                        if (Mathf.Abs(relative.x) > dragon.RoomBounds.extents.x - 1.3f ||
                            Mathf.Abs(relative.z) > dragon.RoomBounds.extents.z - 1.3f ||
                            Rays.Blocked(start + Vector3.up * .86f, candidate + Vector3.up * .86f, P.transform)) continue;
                        var shift = Flat(candidate - start);
                        if (Mathf.Min(shift.magnitude, Mathf.Min((shift - side * 2.8f).magnitude, (shift + side * 2.8f).magnitude)) < 1.6f)
                            continue;
                        float q = Flat(candidate - reference).sqrMagnitude;
                        if (q < score) { best = candidate; score = q; }
                    }
                    return best;
                }

                bool flew = false, warnedLanding = false;
                int waves = 0;
                var reference = dragon.transform.position + Forward() * 4.93f;
                var dodge = P.Feet;
                var landingStand = P.Feet;
                var rainStart = P.Health.TotalDamage;
                string lastState = "";
                float lastAge = -1f;
                float flyLimit = Time.time + 28f;
                while (Live() && dragon.Phase == 2 && dragon.State != "После посадки" && Time.time < flyLimit)
                {
                    RestCleaver(); RestShield();
                    var state = dragon.State;
                    var age = dragon.StateAge;
                    flew |= dragon.InTransfer && state == "Перелёт";
                    if (state == "Дождь" && (lastState != state || age + .04f < lastAge))
                    { waves++; dodge = DodgeGoal(reference); }
                    if (state == "Дождь") Steer(dodge);
                    else if (state == "Тень посадки")
                    {
                        if (lastState != state)
                        {
                            warnedLanding = true;
                            var outward = Flat(P.Feet - Landing()).normalized;
                            if (outward.sqrMagnitude < .5f) outward = Flat(reference - Landing()).normalized;
                            landingStand = Landing() + outward * 4.95f;
                        }
                        Steer(landingStand);
                    }
                    else if (state == "Снижение") Steer(landingStand);
                    else if (state == "Ждёт") Steer(dragon.transform.position + Forward() * 4.93f);
                    else StickL(Vector2.zero);
                    SlimeLook((state == "Тень посадки" || state == "Снижение") ? Landing() + Vector3.up : Mouth());
                    Send("dragon-flight-and-rain-" + state);
                    lastState = state; lastAge = age;
                    yield return null;
                }
                bool landed = Live() && flew && warnedLanding && waves == 3 && dragon.State == "После посадки";
                check("dragon-natural-flight-rain-and-landing", landed,
                    $"flew={flew}; rain waves={waves}; warned landing={warnedLanding}; state={dragon.State}; damage={P.Health.TotalDamage-rainStart:F2}; landing radius={Flat(P.Feet-Landing()).magnitude:F2}");
                if (!landed) yield break;

                var offset = Quaternion.Inverse(cleaver.transform.rotation) * (cleaver.Tip.position - cleaver.transform.position);
                float peak = 0f, reachMax = 0f, gap = float.PositiveInfinity;
                int touches = 0;
                bool StrikeReady() => Live() && dragon.Vulnerable && throat.enabled && cleaver.Holder == P.Right && !cleaver.Broken;
                bool Tip(float front, bool support, string label, Vector3 from, Quaternion initial, float blend)
                {
                    var dir = Forward();
                    var rot = Quaternion.LookRotation(-dir, Vector3.up);
                    var palm = ScaleCenter() + dir * front - rot * offset;
                    if (blend < 1f) { palm = Vector3.Lerp(from, palm, blend); rot = Quaternion.Slerp(initial, rot, blend); }
                    float reach = Vector3.Distance(palm, P.HeadPos - Vector3.up * .26f);
                    reachMax = Mathf.Max(reachMax, reach);
                    if (reach > .94f) return false;
                    SetHand(false, palm, rot, 1f);
                    if (support)
                        SetHand(true, palm + rot * new Vector3(-.045f, 0f, -.035f), rot, 1f);
                    SlimeLook(ScaleCenter());
                    Send(label);
                    return true;
                }
                IEnumerator ReachAndHit(int hitsWanted, bool twoHands)
                {
                    var approachUntil = Time.time + (twoHands ? 3f : 2f);
                    while (StrikeReady() && Time.time < approachUntil)
                    {
                        var target = ScaleCenter() + Forward() * .84f;
                        if (Flat(target - P.Feet).magnitude < .135f) break;
                        Steer(target); SlimeLook(ScaleCenter()); Send("dragon-later-window-stick-approach");
                        yield return null;
                    }
                    StickL(Vector2.zero);
                    if (!StrikeReady() || Flat(ScaleCenter() + Forward() * .84f - P.Feet).magnitude > .20f)
                    {
                        check("dragon-later-throat-in-reach-" + hitsWanted, false,
                            $"feet={P.Feet}; scale={ScaleCenter()}; state={dragon.State}; age={dragon.StateAge:F2}");
                        yield break;
                    }
                    for (int attempt = 0; attempt < (twoHands ? 3 : 4) && StrikeReady() && dragon.TotalThroatHits < hitsWanted; attempt++)
                    {
                        int prior = dragon.TotalThroatHits;
                        float startAt = Time.time;
                        var start = P.Right.transform.position;
                        var rot = P.Right.transform.rotation;
                        for (int i = 1; i <= 21 && StrikeReady(); i++)
                        {
                            // Bring the free left hand to the handle before first pressing Grip.
                            if (twoHands && i == 1)
                                SetHand(true, cleaver.transform.TransformPoint(new Vector3(-.045f, 0f, -.035f)), cleaver.transform.rotation, 0f);
                            if (!Tip(.72f, twoHands && i > 1, "dragon-later-retract-and-settle", start, rot, Mathf.Clamp01(i / 11f)))
                                yield break;
                            yield return null;
                        }
                        if (twoHands)
                        {
                            bool support = P.Left.Held == null && !P.Left.ElixirOut
                                && Vector3.Distance(P.Left.transform.position, cleaver.transform.TransformPoint(new Vector3(0f, 0f, -.035f))) < .16f;
                            check("dragon-physical-support-grip", support, $"left grip={frame.left.grip:F1}; free={P.Left.Held == null}");
                            if (!support) yield break;
                        }
                        for (int i = 1; i <= 13 && StrikeReady() && dragon.TotalThroatHits == prior; i++)
                        {
                            if (!Tip(Mathf.Lerp(.72f, -.10f, i / 13f), twoHands, twoHands ? "dragon-two-hand-real-finisher" : "dragon-later-real-cleaver-hit",
                                default, Quaternion.identity, 1f))
                                yield break;
                            yield return null;
                            var h = Tool.LastHit;
                            if (Tool.LastHitTime >= startAt && h.Tool == cleaver && h.Collider == throat) touches++;
                            var tip = cleaver.Tip.position;
                            gap = Mathf.Min(gap, Vector3.Distance(tip, throat.ClosestPoint(tip)));
                            peak = Mathf.Max(peak, cleaver.TipVelocity.magnitude);
                        }
                        if (dragon.TotalThroatHits > prior)
                            check("dragon-accepted-throat-" + dragon.TotalThroatHits, true,
                                $"old={prior}; new={dragon.TotalThroatHits}; phase={dragon.Phase}; state={dragon.State}; real tip peak={peak:F2} m/s");
                    }
                    check("dragon-later-throat-target-" + hitsWanted, dragon.TotalThroatHits == hitsWanted,
                        $"hit goal={hitsWanted}; actual={dragon.TotalThroatHits}; state={dragon.State}; peak={peak:F2}; reach={reachMax:F2}; gap={gap:F3}; tracked touches={touches}");
                }
                yield return ReachAndHit(6, false);
                bool secondFall = Live() && dragon.FallKind == 2 && dragon.TotalThroatHits == 6;
                check("dragon-real-second-fall", secondFall, $"hits={dragon.TotalThroatHits}; state={dragon.State}; phase={dragon.Phase}");
                if (!secondFall) yield break;
                float riseLimit = Time.time + 5.2f;
                while (Live() && dragon.Phase == 2 && Time.time < riseLimit)
                {
                    RestCleaver(); RestShield(); StickL(Vector2.zero);
                    SlimeLook(dragon.transform.position + Vector3.up * 1.4f);
                    Send("dragon-watch-second-fall");
                    yield return null;
                }
                bool phaseThree = Live() && dragon.Phase == 3 && dragon.WingDamaged && !dragon.FlightAllowed;
                check("dragon-natural-phase-three-grounded", phaseThree,
                    $"phase={dragon.Phase}; wing damaged={dragon.WingDamaged}; flight allowed={dragon.FlightAllowed}; hits={dragon.TotalThroatHits}");
                if (!phaseThree) yield break;

                float groundLimit = Time.time + 30f;
                var sidestep = P.Feet;
                lastState = "";
                while (Live() && !dragon.Vulnerable && Time.time < groundLimit)
                {
                    if (ordinaryFullRoute && Elixirs.Count > 0 && P.Health.HP <= 70f)
                    {
                        Guard(); yield return OrdinaryUseCarriedElixir("ordinary-dragon-ground-fight");
                        if (!Live()) break;
                    }
                    var state = dragon.State;
                    RestCleaver(); Guard(); SlimeLook(Mouth());
                    if (state == "Лапа: замах" || state == "Лапа: удар")
                    {
                        if (state == "Лапа: замах" && lastState != state)
                            sidestep = P.Feet + Vector3.Cross(Vector3.up, Forward()) * 1.48f;
                        Steer(sidestep);
                    }
                    else if (state == "Ждёт" || state == "Восстановление")
                        Steer(dragon.transform.position + Forward() * 4.95f);
                    else StickL(Vector2.zero);
                    lastState = state;
                    Send("dragon-final-ground-fight-" + state);
                    yield return null;
                }
                check("dragon-third-phase-window", Live() && dragon.Vulnerable,
                    $"state={dragon.State}; HP={P.Health.HP:F1}; phase={dragon.Phase}");
                if (!Live() || !dragon.Vulnerable) yield break;
                RestShield();
                yield return ReachAndHit(8, false);
                bool thirdFall = Live() && dragon.TotalThroatHits == 8 && dragon.FallKind == 3;
                check("dragon-real-third-fall", thirdFall, $"hits={dragon.TotalThroatHits}; state={dragon.State}");
                if (!thirdFall) yield break;

                // Physically return the shield, leaving the left hand available as real support for the right.
                RestCleaver(); StickL(Vector2.zero);
                for (int i = 0; i < 23 && Live() && shield.Home != null; i++)
                {
                    SetHand(true, shield.Home.position, P.Offset.rotation, i < 12 ? 1f : 0f);
                    Send(i < 12 ? "dragon-left-shield-to-holster" : "dragon-release-shield-to-free-left");
                    yield return null;
                }
                float finalLimit = Time.time + 5.2f;
                while (Live() && dragon.State != "Последняя чешуя" && Time.time < finalLimit)
                {
                    SlimeLook(ScaleCenter());
                    Send("dragon-wait-for-final-scale");
                    yield return null;
                }
                bool finalReady = Live() && dragon.State == "Последняя чешуя" && shield.IsHome && P.Left.Held == null;
                check("dragon-final-window-and-free-left-hand", finalReady, $"state={dragon.State}; shield holstered={shield.IsHome}; left free={P.Left.Held == null}");
                if (!finalReady) yield break;
                var head = frame.head; head.position.y = 1.06f; frame.head = head;
                for (int i = 0; i < 9 && Live(); i++) { SlimeLook(ScaleCenter()); Send("dragon-crouch-to-final-scale"); yield return null; }
                yield return ReachAndHit(9, true);
                bool petrified = Running() && dragon.TotalThroatHits == 9 && dragon.IsPetrifying;
                check("dragon-real-ninth-hit-starts-petrification", petrified,
                    $"hits={dragon.TotalThroatHits}; state={dragon.State}; last HP={P.Health.HP:F1}");
                if (!petrified) yield break;
                float winLimit = Time.time + 6f;
                while (Running() && !dragon.Victory && Time.time < winLimit)
                { Send("dragon-witness-petrification-without-attacking"); yield return null; }
                int meat = 0, scales = 0;
                foreach (var loot in DungeonLoot.All)
                {
                    if (loot == null || !loot.transform.IsChildOf(world)) continue;
                    if (loot.Id == ItemId.DragonMeat) meat += loot.Amount;
                    if (loot.Id == ItemId.DragonScale) scales += loot.Amount;
                }
                bool victory = Running() && dragon.Victory && dragon.Dead && GameFlow.I.Save.dragonDefeated;
                check("dragon-vr-lab-victory-and-drops", victory && meat == 2 && scales == 1,
                    $"victory={victory}; hits={dragon.TotalThroatHits}/9; HP={P.Health.HP:F1}; meat={meat}; scales={scales}; loot visible in world, not collected at this point; ordinary profile={(!SaveSystem.VrLabProfileCheats)}; physical headset not tested");
                Shot("dragon-victory-and-loot-world");
                yield return Hold("dragon-reward-capture-in-world", .12f);
                if (victory && scales == 1) yield return DragonVictoryRewardsAndReturn(dragon, cleaver);
                Neutral();
            }


            // Optional Runner stage: in DragonFollowThrough just before its final Neutral(),
            // add: if (victory && scales == 1) yield return DragonVictoryRewardsAndReturn(dragon, cleaver);
            // Uses fresh arena drops, two tracked grips, the bag mouth, a real portal stand-in, and VR route buttons.
            IEnumerator DragonVictoryRewardsAndReturn(Dragon dragon, Tool cleaver)
            {
                var world = D != null ? D.WorldRoot : null;
                var bag = BackpackView.I;
                var deadline = Time.realtimeSinceStartup + 180f;
                bool Arena() => Time.realtimeSinceStartup < deadline && Steady && D != null && D.InDungeon
                    && D.Level == 4 && D.WorldRoot == world && !Guide.God;
                if (!Arena() || dragon == null || !dragon.Victory || !dragon.Dead || bag == null || bag.IsHeld
                    || !SaveSystem.VrLabProfileActive || (!SaveSystem.VrLabProfileCheats && !OrdinarySafe) || GameFlow.I.Save.dragonScaleCollected)
                { check("dragon-reward-setup", false, "fresh victorious isolated arena with a worn backpack and unclaimed trophy"); yield break; }

                DungeonLoot scale = null;
                var meat = new System.Collections.Generic.List<DungeonLoot>();
                foreach (var loot in DungeonLoot.All)
                {
                    if (loot == null || !loot.transform.IsChildOf(world) || loot.Amount <= 0) continue;
                    if (loot.Id == ItemId.DragonScale) scale = loot;
                    else if (loot.Id == ItemId.DragonMeat) meat.Add(loot);
                }
                check("dragon-original-trophy-found", scale != null, $"fresh loose meat objects={meat.Count}");
                if (scale == null) yield break;

                void Hand(bool left, Vector3 pos, Quaternion q, float grip, float trigger = 0f)
                {
                    var input = left ? frame.left : frame.right;
                    input.pose = VirtualVrInput.FromWorldPose(pos, q);
                    input.grip = grip; input.trigger = trigger; input.stick = Vector2.zero; input.stickClick = false;
                    if (left) frame.left = input; else frame.right = input;
                }
                IEnumerator Frames(string label, int count)
                {
                    for (int i = 0; i < count && Arena(); i++) { SlimeInput(label); yield return null; }
                }
                Transform Panel()
                {
                    if (world == null) return null;
                    foreach (Transform child in world)
                        if (child.gameObject.activeInHierarchy && child.name == "DragonEndingPanel") return child;
                    return null;
                }
                Pressable PanelButton(string label)
                {
                    var panel = Panel();
                    if (panel != null)
                        foreach (var button in panel.GetComponentsInChildren<Pressable>())
                            if (button.Interactable && button.Label != null && button.Label.text == label) return button;
                    return null;
                }
                string PanelTargets()
                {
                    var current = Panel();
                    if (current == null) return "(none)";
                    var labels = new System.Collections.Generic.List<string>();
                    foreach (var b in current.GetComponentsInChildren<Pressable>())
                        if (b.isActiveAndEnabled && b.Interactable && b.Label != null) labels.Add(b.Label.text);
                    return string.Join(" | ", labels);
                }
                IEnumerator Tap(string label, string step)
                {
                    var originalPanel = Panel();
                    var button = PanelButton(label);
                    var originalLabels = PanelTargets();
                    if (!Arena() || originalPanel == null || button == null || !button.TryGetComponent<BoxCollider>(out var box))
                    {
                        check(step + "-unique-active-touch", false, $"wanted={label}; active button/box unavailable; before=[{originalLabels}]");
                        yield break;
                    }

                    bool ValidTarget() => Arena() && originalPanel != null && Panel() == originalPanel &&
                        button != null && button.isActiveAndEnabled && button.Interactable && box != null && box.enabled;
                    bool Gate() => ValidTarget() && !DTime.Paused && !HudPanel.ModalOpen && !DebugOverlay.VrMenuOpen &&
                        DragonAdventure.I?.DeathOpen != true;
                    Vector3 Center() => box.transform.TransformPoint(box.center);
                    Vector3 AimPoint(Vector2 offset, float distance)
                    {
                        var t = box.transform;
                        var size = box.size;
                        return t.TransformPoint(box.center + new Vector3(offset.x * size.x, offset.y * size.y, -.5f * size.z))
                            - t.forward * distance;
                    }
                    bool InReach(Vector3 point) => Vector3.Distance(point, P.HeadPos - Vector3.up * .26f) <= 1.03f;

                    // Wait for the newly spawned panel on the next physics/input frame. Use the
                    // authored BoxCollider face, not a held world-space bounds/ClosestPoint sample.
                    Neutral();
                    yield return Frames(step + "-panel-settle-neutral", 5);
                    bool selected = false, ray = false;
                    string seen = "(none)";
                    float observedGap = float.PositiveInfinity, poseError = float.PositiveInfinity;

                    if (ValidTarget())
                    {
                        Physics.SyncTransforms();
                        var touch = AimPoint(Vector2.zero, .083f);
                        if (!InReach(touch))
                        {
                            var approach = Flat(touch - P.Feet);
                            if (approach.sqrMagnitude > .025f)
                            {
                                var point = P.Feet + approach.normalized * Mathf.Clamp(approach.magnitude - .68f, .12f, .55f);
                                if (ClearRouteSegment(P.Feet, point))
                                    yield return Walk(point, step + "-panel-reach-nudge", .045f, 5f);
                            }
                        }

                        var offsets = new[] { Vector2.zero, new Vector2(.20f, 0), new Vector2(-.20f, 0),
                            new Vector2(0, .14f), new Vector2(0, -.14f) };
                        foreach (var offset in offsets)
                        {
                            foreach (var standOff in new[] { .083f, .089f, .094f })
                            {
                                if (!ValidTarget()) break;
                                touch = AimPoint(offset, standOff);
                                if (!InReach(touch)) continue;
                                for (int i = 0; i < 10 && ValidTarget(); i++)
                                {
                                    SlimeLook(Center());
                                    touch = AimPoint(offset, standOff);
                                    Hand(false, touch, Quaternion.LookRotation(box.transform.forward, Vector3.up), 0f);
                                    SlimeInput(step + "-adaptive-aim");
                                    yield return null;
                                }
                                if (!Gate()) continue;
                                Physics.SyncTransforms();
                                var palm = P.Right.transform.position;
                                observedGap = Vector3.Distance(palm, box.ClosestPoint(palm));
                                poseError = Vector3.Distance(palm, touch);
                                ray = box.Raycast(new Ray(palm, P.Right.transform.forward), out _, .18f);
                                var nearby = new System.Collections.Generic.HashSet<Pressable>();
                                foreach (var candidate in Physics.OverlapSphere(palm, .10f, ~0, QueryTriggerInteraction.Collide))
                                {
                                    var pressable = candidate.GetComponentInParent<Pressable>();
                                    if (pressable != null && pressable.isActiveAndEnabled && pressable.Interactable)
                                        nearby.Add(pressable);
                                }
                                var labels = new System.Collections.Generic.List<string>();
                                foreach (var p in nearby) labels.Add(p.Label != null ? p.Label.text : p.name);
                                seen = labels.Count == 0 ? "(none)" : string.Join(" | ", labels);
                                selected = observedGap <= .10f && poseError <= .045f && nearby.Count == 1 && nearby.Contains(button);
                                if (!selected) continue;

                                // Both the contact observation and command now agree. Use the
                                // actual right Trigger, and do not read the collider after it can
                                // be destroyed by changing pages or returning to the tavern.
                                Hand(false, touch, Quaternion.LookRotation(box.transform.forward, Vector3.up), 0f, 1f);
                                yield return Frames(step + "-real-trigger", 6);
                                var released = frame.right;
                                released.trigger = 0f;
                                frame.right = released;
                                if (P != null) SlimeInput(step + "-release-trigger-edge");
                                yield return Frames(step + "-release-trigger", 9);
                                break;
                            }
                            if (selected || !ValidTarget()) break;
                        }
                    }

                    check(step + "-unique-active-touch", selected,
                        $"wanted={label}; sphere={seen}; gap={observedGap:F3}; pose error={poseError:F3}; ray={ray}; " +
                        $"paused={DTime.Paused}; modal={HudPanel.ModalOpen}; before=[{originalLabels}]; " +
                        $"after=[{PanelTargets()}]; panel changed={Panel() != originalPanel}; in dungeon={D != null && D.InDungeon}");
                }
                IEnumerator Go(Vector3 goal, float radius, string label)
                {
                    reached = false;
                    if (!Arena()) yield break;
                    float Budget(Vector3 point) => Mathf.Min(Mathf.Max(.2f, deadline - Time.realtimeSinceStartup),
                        2.4f + Flat(point - P.Feet).magnitude / 1.05f);
                    if (ClearRouteSegment(P.Feet, goal))
                    {
                        yield return Walk(goal, label + "-stick-direct", radius, Budget(goal));
                        if (reached || !Arena()) yield break;
                    }
                    var path = BuildHallPath(P.Feet, goal, out _);
                    if (path == null) yield break;
                    var previous = P.Feet;
                    for (int i = 0; i < path.Count && Arena();)
                    {
                        int j = i;
                        var direction = Flat(path[i] - previous).normalized;
                        while (j + 1 < path.Count && Vector3.Dot(direction, Flat(path[j+1] - path[j]).normalized) > .999f) j++;
                        var leg = path[j];
                        yield return Walk(leg, label + "-capsule-detour-" + i, j + 1 == path.Count ? radius : .13f, Budget(leg));
                        if (!reached) yield break;
                        previous = leg; i = j + 1;
                    }
                    reached = Arena() && Flat(goal - P.Feet).magnitude <= Mathf.Max(radius, .27f);
                }

                // Open the left supporting grip BEFORE releasing the right-hand cleaver.
                Hand(true, P.HeadPos + P.Cam.transform.right * -.30f + Vector3.down * .20f, P.Offset.rotation, 0f);
                yield return Frames("dragon-reward-left-release-support", 10);
                if (cleaver != null && cleaver.Holder == P.Right && cleaver.Home != null)
                {
                    RightHand(cleaver.Home.position, true, grip: 1f);
                    yield return Frames("dragon-reward-cleaver-to-holster", 11);
                    RightHand(cleaver.Home.position, true, grip: 0f);
                    yield return Frames("dragon-reward-cleaver-release", 10);
                }
                if (!Arena() || P.Left.Held != null || P.Right.Held != null)
                { check("dragon-reward-free-hands", false, "failed to free both hands via grip release and normal holstering"); yield break; }

                if (PanelButton("Пропустить") != null &&
                    UnityEditor.SessionState.GetBool("Podz.FinalQA.WatchStory", false))
                {
                    var video = Panel()?.GetComponentInChildren<UnityEngine.Video.VideoPlayer>();
                    // Drive the same tracked head input a player would use. The camera may
                    // still be aimed into the defeated boss while the panel is to the side.
                    bool probeIntentionalGaze = UnityEditor.SessionState.GetBool("Podz.FinalQA.CheckStoryGaze", false);
                    if (probeIntentionalGaze && video != null)
                    {
                        bool isolated = SaveSystem.VrLabProfileActive;
                        var direction = Flat(video.transform.position - P.HeadPos).normalized;
                        var opposite = P.HeadPos - direction * 2f;
                        for (int i = 0; i < 80 && Arena(); ++i)
                        {
                            SlimeLook(opposite);
                            SlimeInput("dragon-story-deliberately-looking-away");
                            yield return null;
                        }
                        bool noStart = isolated && !video.isPlaying && video.time < .04;
                        check("dragon-story-away-does-not-consume", noStart,
                            $"Actual head away; playing={video.isPlaying}; position={video.time:F3}s");
                        if (!noStart) yield break;
                    }
                    var observedCenter = false;
                    for (int i = 0; video != null && Arena() && i < 32; ++i)
                    {
                        var center = video.transform.position;
                        SlimeLook(center);
                        SlimeInput("dragon-story-look-at-real-panel");
                        yield return null;
                        var v = P.Cam.WorldToViewportPoint(center);
                        if (v.z > 0f && Mathf.Abs(v.x - .5f) < .14f && Mathf.Abs(v.y - .5f) < .14f)
                            observedCenter = true;
                    }
                    check("dragon-story-panel-in-view", observedCenter,
                        "Virtual head turns toward the actual world panel; no camera/pose teleport or video state changes.");
                    if (!observedCenter) yield break;
                    Shot("dragon-story-panel-on-camera");
                    if (probeIntentionalGaze && video != null)
                    {
                        yield return WaitFor("dragon-story-start-on-view", () => video.isPlaying && video.time > .12, 12f);
                        bool startedVisible = video.isPlaying && video.time > .12;
                        check("dragon-story-starts-in-view", startedVisible,
                            $"Game clip begun after looking; position={video.time:F3}s");
                        if (!startedVisible) yield break;
                        Shot("dragon-story-playing-visible");
                        var direction = Flat(video.transform.position - P.HeadPos).normalized;
                        var opposite = P.HeadPos - direction * 2f;
                        for (int i = 0; i < 100 && Arena(); ++i)
                        {
                            SlimeLook(opposite);
                            SlimeInput("dragon-story-look-away-until-paused");
                            yield return null;
                        }
                        double pausedAt = video.time;
                        bool paused = !video.isPlaying && pausedAt > .12;
                        yield return Frames("dragon-story-stays-paused", 20);
                        paused = paused && !video.isPlaying && System.Math.Abs(video.time - pausedAt) < .09;
                        check("dragon-story-looks-away-pauses", paused,
                            $"Actual paused position={pausedAt:F3}s -> {video.time:F3}s");
                        if (!paused) yield break;
                        for (int i = 0; i < 40 && Arena(); ++i)
                        {
                            SlimeLook(video.transform.position);
                            SlimeInput("dragon-story-looks-back");
                            yield return null;
                        }
                        yield return WaitFor("dragon-story-resume-past-position", () => video.isPlaying && video.time > pausedAt + .12, 12f);
                        bool resumed = video.isPlaying && video.time > pausedAt + .12;
                        check("dragon-story-resumes-from-pause", resumed,
                            $"Previous position={pausedAt:F3}s; actual={video.time:F3}s");
                        if (!resumed) yield break;
                        Shot("dragon-story-resumed-visible");
                    }
                    bool complete = false;
                    void End(UnityEngine.Video.VideoPlayer _) => complete = true;
                    if (video != null) video.loopPointReached += End;
                    try
                    {
                        yield return WaitFor("dragon-watch-epilogue-to-end", () => complete, 40f);
                        check("dragon-story-video-ended", complete,
                            $"natural loopPointReached={complete}; frames={video?.frameCount}; audio={video?.audioTrackCount}");
                        if (!complete) yield break;
                        Shot("dragon-story-full-video-end");
                        yield return Frames("dragon-story-hold-camera-after-end-shot",2);
                        for (int page = 0; page < 12 && Arena() && PanelButton("Далее") != null; page++)
                        {
                            var previousPanel = Panel();
                            yield return Tap("Далее", "dragon-story-next-page-" + page);
                            if (Panel() == previousPanel) break;
                        }
                        check("dragon-story-read-to-results", PanelButton("Куда дальше") != null,
                            "End of clip observed; story pages advanced with real right Trigger.");
                    }
                    finally { if (video != null) video.loopPointReached -= End; }
                }
                else if (PanelButton("Пропустить") != null)
                    yield return Tap("Пропустить", "dragon-story-skip-to-results");
                bool results = PanelButton("Куда дальше") != null && PanelButton("Вернуться к добыче") != null;
                check("dragon-results-after-vr-trigger", results, "ordinary victory story/results UI; no direct callbacks");
                if (!results) yield break;
                yield return Tap("Вернуться к добыче", "dragon-results-back-to-loot");
                bool closed = Panel() == null;
                check("dragon-results-closed-to-loot", closed, $"active ending panel={Panel() != null}");
                if (!closed) yield break;

                int meatAtStart = Podz.Inventory.Backpack.Count(ItemId.DragonMeat);
                var hmd = frame.head; hmd.position.y = .96f; frame.head = hmd;
                yield return Frames("dragon-reward-crouch", 16);
                bool oneStored = false;
                IEnumerator Store(DungeonLoot item, string label)
                {
                    oneStored = false;
                    if (!Arena() || item == null || item.Amount <= 0 || P.Left.Held != null) yield break;
                    var id = item.Id;
                    bool trophy = id == ItemId.DragonScale;
                    var col = item.GetComponent<Collider>() ?? item.GetComponentInChildren<Collider>();
                    if (col == null || !col.enabled) { check(label + "-collider", false, "original loose item is missing"); yield break; }
                    var dist = Flat(col.bounds.center - P.Feet);
                    if (dist.magnitude > .66f)
                        yield return Go(P.Feet + dist.normalized * (dist.magnitude - .52f), .12f, label + "-approach");
                    if (!Arena() || col == null || Flat(col.bounds.center - P.Feet).magnitude > .76f)
                    { check(label + "-reach", false, $"loot not reachable on foot; feet={P.Feet}"); yield break; }

                    var facing = Flat(P.HeadForward);
                    if (facing.sqrMagnitude < .01f) facing = Flat(P.Body.forward);
                    var q = Quaternion.LookRotation(facing, Vector3.up);
                    for (int i = 0; i < 13 && Arena() && col != null; i++)
                    {
                        if (P.Left.Held == null) Hand(true, col.bounds.center, q, i < 6 ? 0f : 1f);
                        SlimeInput(label + (i < 6 ? "-at-loose-collider" : "-real-left-grip"));
                        yield return null;
                    }
                    bool got = Arena() && item != null && item.Holder == P.Left && ReferenceEquals(P.Left.Held, item);
                    check(label + "-real-left-grip", got, $"original loot held={got}");
                    if (!got) yield break;

                    var carry = P.Feet + q * new Vector3(-.38f, .75f, .37f);
                    Hand(true, carry, q, 1f);
                    yield return Frames(label + "-lift-before-bag", 9);
                    bool mounted = !bag.IsHeld && P.Right.Held == null;
                    check(label + "-mounted-pouch", mounted, "pouch stays on the belt; no second hand required");
                    if (!mounted || !Arena() || item == null || item.Holder != P.Left) yield break;

                    int before = Podz.Inventory.Backpack.Count(id), amount = item.Amount, gained = 0;
                    var offset = P.Left.transform.InverseTransformPoint(item.transform.position);
                    float closest = float.PositiveInfinity;
                    void Reward(ItemId itemId, int n) { if (itemId == id) gained += n; }
                    GameEvents.LootGained += Reward;
                    try
                    {
                        for (int i = 1; i <= 20 && Arena() && item != null && !bag.IsHeld && P.Right.Held == null; i++)
                        {
                            closest = Mathf.Min(closest, Vector3.Distance(item.transform.position, bag.Opening));
                            Hand(true, Vector3.Lerp(carry, bag.Opening - q * offset, Mathf.Clamp01(i / 16f)), q, 1f);
                            SlimeLook(bag.Opening);
                            SlimeInput(label + "-physical-insert-one-hand");
                            yield return null;
                        }
                    }
                    finally { GameEvents.LootGained -= Reward; }

                    int after = Podz.Inventory.Backpack.Count(id);
                    bool removed = item == null || !DungeonLoot.All.Contains(item);
                    bool updated = trophy ? GameFlow.I.Save.dragonScaleCollected && after == before : after == before + amount;
                    oneStored = Arena() && removed && P.Left.Held == null && !bag.IsHeld && P.Right.Held == null && gained == amount && amount > 0 && updated;
                    check(label + "-bag-mouth-deposit", oneStored,
                        $"original gone={removed}; event={gained}/{amount}; bag {before}->{after}; trophy profile={GameFlow.I.Save.dragonScaleCollected}; mouth min gap={closest:F3}");
                }

                yield return Store(scale, "dragon-scale");
                if (!oneStored) yield break;
                bool DiskHasScale(out string sha)
                {
                    sha = "(none)";
                    var isolated = SaveSystem.VrLabIsolatedSavePath;
                    if (!SaveSystem.VrLabProfileActive || string.IsNullOrEmpty(isolated) || !System.IO.File.Exists(isolated)) return false;
                    try
                    {
                        byte[] bytes = System.IO.File.ReadAllBytes(isolated);
                        using (var digest = System.Security.Cryptography.SHA256.Create())
                            sha = BitConverter.ToString(digest.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
                        return JsonUtility.FromJson<SaveData>(System.Text.Encoding.UTF8.GetString(bytes))?.dragonScaleCollected == true;
                    }
                    catch (System.IO.IOException) { return false; }
                    catch (ArgumentException) { return false; }
                    catch (UnauthorizedAccessException) { return false; }
                }
                bool trophyFlushed = DiskHasScale(out var scaleSha);
                check("dragon-trophy-saved-on-disk-before-exit", trophyFlushed,
                    $"atomic isolated-profile trophy flag; no trophy in backpack count; isolated SHA256={scaleSha}");

                for (int i = 0; i < meat.Count && Arena(); i++)
                {
                    yield return Store(meat[i], "dragon-meat-" + (i + 1));
                    if (!oneStored)
                    {
                        // Do not drag a rejected physical item through the route: release the grip and leave it in the arena.
                        Hand(true, P.Left.transform.position, P.Left.transform.rotation, 0f);
                        yield return Frames("dragon-release-uncollected-meat", 8);
                        break;
                    }
                }
                int packedMeat = Podz.Inventory.Backpack.Count(ItemId.DragonMeat) - meatAtStart;
                check("dragon-meat-in-backpack-before-exit", packedMeat == 2, $"gained={packedMeat}/2");
                Hand(false, P.Right.transform.position, P.Right.transform.rotation, 0f);
                yield return Frames("dragon-pouch-always-mounted", 12);
                Neutral(); yield return Frames("dragon-stand-for-return", 14);
                if (!Arena() || P.Left.Held != null || P.Right.Held != null)
                { check("dragon-return-empty-hands", false, "hands not free for ending panel"); yield break; }

                Portal portal = null;
                foreach (var p in world.GetComponentsInChildren<Portal>()) if (p.Label == "Дальше") { portal = p; break; }
                if (portal == null) { check("dragon-real-exit-portal", false, "post-victory Дальше portal missing"); yield break; }
                if (Panel() != null && PanelButton("Вернуться к добыче") != null)
                    yield return Tap("Вернуться к добыче", "dragon-clear-old-results-before-portal");
                if (Panel() != null) { check("dragon-real-exit-portal", false, "old panel obstructs a clean portal observation"); yield break; }
                // Arm the portal by being outside before intentionally walking into its disc.
                if (Flat(portal.transform.position - P.Feet).magnitude < 1.05f)
                {
                    var away = Flat(P.Feet - portal.transform.position).normalized;
                    if (away.sqrMagnitude < .5f) away = -Flat(P.HeadForward).normalized;
                    yield return Go(portal.transform.position + away * 1.27f, .12f, "dragon-step-out-to-arm-exit");
                }
                yield return Go(portal.transform.position, .22f, "dragon-step-into-real-exit-disc");
                float heightGap = Mathf.Abs(P.Feet.y - portal.transform.position.y);
                bool stoodInside = Arena() && Flat(portal.transform.position - P.Feet).magnitude < .70f && heightGap < .25f;
                yield return WaitFor("dragon-exit-disc-dwell", () => PanelButton("Куда дальше") != null,
                    Mathf.Max(.2f, Mathf.Min(2.5f, deadline - Time.realtimeSinceStartup)));
                bool portalWorked = stoodInside && reached && Arena();
                check("dragon-real-exit-portal", portalWorked,
                    $"inside={stoodInside}; height gap={heightGap:F2}; results came back={reached}; no use callback");
                if (!portalWorked) yield break;

                // The new panels can be placed at standing head height. Observe their actual targets.
                yield return Tap("Куда дальше", "dragon-portal-results-open-routes");
                bool routes = PanelButton("Таверна") != null;
                check("dragon-results-route-buttons", routes, "used the actual Куда дальше button with VR Trigger");
                if (!routes) yield break;
                int fridge = Podz.Inventory.Fridge.Count(ItemId.DragonMeat);
                bool returned = false, died = false;
                var d = D;
                void Home(bool wasDeath) { returned = true; died = wasDeath; }
                d.Returned += Home;
                try
                {
                    yield return Tap("Таверна", "dragon-return-route-actual-tavern-trigger");
                    if (Arena() && PanelButton("Таверна") != null)
                    {
                        bool warning = false;
                        foreach (var t in Panel().GetComponentsInChildren<TextMesh>())
                            if (t.text.Contains("Нажми ещё раз, чтобы уйти")) { warning = true; break; }
                        if (warning)
                        {
                            yield return Hold("dragon-respect-route-loot-warning", .32f);
                            yield return Tap("Таверна", "dragon-confirm-tavern-after-real-warning");
                        }
                    }
                    yield return WaitFor("dragon-tavern-arrival-after-fade",
                        () => returned && D != null && !D.InDungeon && Steady,
                        Mathf.Max(.2f, Mathf.Min(9f, deadline - Time.realtimeSinceStartup)));
                }
                finally { d.Returned -= Home; }
                int delivered = Podz.Inventory.Fridge.Count(ItemId.DragonMeat) - fridge;
                bool trophyAfterReturn = DiskHasScale(out var returnSha);
                check("dragon-real-return-with-trophy", reached && returned && !died && D.WorldRoot == null && trophyAfterReturn,
                    $"return event={returned}; died={died}; dungeon={D.InDungeon}; profile trophy={GameFlow.I.Save.dragonScaleCollected}; isolated SHA256={returnSha}; no kitchen controls used");
                check("dragon-automatic-meat-transfer", reached && packedMeat == 2 && delivered == packedMeat
                    && Podz.Inventory.Backpack.Count(ItemId.DragonMeat) == 0,
                    $"had packed={packedMeat}; automatically transferred={delivered}; in backpack={Podz.Inventory.Backpack.Count(ItemId.DragonMeat)}");
                Neutral();
            }

            IEnumerator MenuButton(string label, string step, Func<bool> state, Func<string> detail)
            {
                yield return OpenCheats(step + "-menu-open");
                if (!reached) yield break;
                var button = Button(label);
                if (button == null) { check(step, false, $"Button not found: {label}"); yield break; }
                Shot(step + "-before");
                yield return Hold(step + "-capture-before", .15f);
                yield return Trigger(button, step);
                yield return WaitFor(step + "-effect", state, step.StartsWith("belt-",StringComparison.Ordinal) ? 75f : 18f);
                check(step, reached, detail());
                Shot(step + "-after");
                yield return Hold(step + "-capture-after", .18f);
            }

            static TextMesh MenuLabel(string view,string text)
            {
                var root=GameObject.Find("GameMenu_"+view);if(root==null)return null;
                foreach(var t in root.GetComponentsInChildren<TextMesh>(true))if(t.text==text)return t;
                return null;
            }
            IEnumerator AimLabel(string view,string text,string label)
            {
                var target=MenuLabel(view,text);
                if(target==null){check(label,false,"label not found "+text);yield break;}
                var point=target.transform.position;Neutral();RightHand(point,false);yield return Hold(label+"-aim",.25f);
                RightHand(point,false,1);yield return Hold(label+"-press",.12f);
                RightHand(point,false);yield return Hold(label+"-release",.25f);
            }
            IEnumerator HybridMain()
            {
                Neutral();yield return Hold("main-neutral",.35f);
                check("main-open",GameMenu.CurrentView=="Main","isolated menu-only startup");
                check("main-continue-disabled",MenuLabel("Main","Продолжить (нет сохранения)")!=null&&GameMenu.StickFocus==1,$"focus={GameMenu.StickFocus}");
                Shot("main-current");
                StickL(Vector2.down);StickR(Vector2.down);yield return Hold("two-sticks",.14f);
                int focus=GameMenu.StickFocus;check("one-focus-step",focus==2,$"focus={focus}");
                StickL(Vector2.zero);yield return Hold("only-right-held",.56f);
                check("competing-stick-no-repeat",GameMenu.StickFocus==focus,$"focus={GameMenu.StickFocus}");
                Neutral();yield return Hold("real-neutral",.25f);
                StickR(Vector2.down);yield return Hold("fresh-right",.14f);
                check("fresh-right-step",GameMenu.StickFocus==3,$"focus={GameMenu.StickFocus}");
                Neutral();yield return Hold("main-neutral-again",.15f);
                yield return AimLabel("Main","Продолжить (нет сохранения)","disabled-resume");
                check("disabled-ray-does-not-confirm-focus",GameMenu.CurrentView=="Main","still Main");
                yield return AimLabel("Main","Управление","mixed-ray-controls");
                check("ray-after-stick-chooses-target",GameMenu.CurrentView=="Controls","ray chose Controls, not focused Settings");
                Shot("main-controls");yield return Hold("controls-proof",.45f);
                yield return AimLabel("Controls","Назад","controls-back");
                yield return AimLabel("Main","Настройки","settings-open");
                check("settings-open",GameMenu.CurrentView=="Settings","settings reachable");
                Shot("main-settings");yield return Hold("settings-proof",.60f);
                yield return AimLabel("Settings","Назад","settings-back");
                check("main-return",GameMenu.CurrentView=="Main","main restored");
            }
            IEnumerator HybridDungeon()
            {
                if(!DebugOverlay.TestMode){check("hybrid-prepared",false,"prepared profile required");yield break;}
                yield return MenuButton("Этаж 1","belt-hybrid-floor",()=>D.InDungeon&&D.Level==1&&Steady&&!DebugOverlay.VrMenuOpen,()=> $"floor={D.Level}");
                if(!reached)yield break;
                Neutral();yield return Hold("hybrid-neutral",.3f);
                var l=frame.left;l.primary=true;frame.left=l;yield return Hold("open-gear-X",.22f);
                l.primary=false;frame.left=l;yield return Hold("gear-neutral",.2f);
                check("floor-specific-gear",GameMenu.GearOpen&&MenuLabel("Gear","Лопатка")!=null&&MenuLabel("Gear","Сачок")!=null&&MenuLabel("Gear","Молоток")==null,"two recommended tools");
                Shot("gear-recommended");yield return Hold("gear-proof",.45f);
                var r=frame.right;r.primary=true;frame.right=r;
                yield return Hold("long-A-from-gear",.9f);
                check("pause-from-gear",GameMenu.PauseOpen&&!GameMenu.GearOpen&&DTime.Paused,$"view={GameMenu.CurrentView}");
                Shot("pause-from-gear");yield return Hold("pause-proof",.4f);
                var feet=P.Feet;StickL(Vector2.up);yield return Hold("pause-stick-no-walk",.25f);
                check("paused-no-walk",Flat(P.Feet-feet).magnitude<.06f,"movement frozen");
                StickL(Vector2.zero);r.primary=false;frame.right=r;yield return Hold("pause-release",.22f);
                r.primary=true;frame.right=r;yield return Hold("long-A-close-pause",.85f);
                r.primary=false;frame.right=r;yield return Hold("pause-closed-neutral",.20f);
                check("pause-closed",!GameMenu.Open&&!DTime.Paused,"ordinary gameplay restored");
                Neutral();yield return Hold("book-neutral",.25f);
                l=frame.left;l.secondary=true;frame.left=l;yield return Hold("Y-open-book",.25f);
                l.secondary=false;frame.left=l;yield return Hold("book-settle",.35f);
                var kind=BestiaryCard.LastKind;check("book-open",BestiaryCard.Open,"Y opened book");
                StickL(Vector2.right);yield return Hold("left-stick-page",.22f);StickL(Vector2.zero);yield return Hold("book-page-settle",.40f);
                check("book-left-page",BestiaryCard.LastKind!=kind,$"{kind}->{BestiaryCard.LastKind}");
                kind=BestiaryCard.LastKind;StickR(Vector2.right);yield return Hold("right-stick-page",.22f);StickR(Vector2.zero);yield return Hold("book-page-settle-2",.40f);
                check("book-right-page",BestiaryCard.LastKind!=kind,$"{kind}->{BestiaryCard.LastKind}");
                Shot("book-page");yield return Hold("book-proof",.45f);
                r=frame.right;r.primary=true;frame.right=r;yield return Hold("A-close-book",.20f);r.primary=false;frame.right=r;yield return Hold("book-closed",.25f);
                check("book-closed",!BestiaryCard.Open&&!DTime.Paused,"A closed without opening pouch");
                Neutral();var left=frame.left;left.pose.position=new Vector3(-.2f,1.35f,.35f);
                left.pose.rotation=Quaternion.FromToRotation(Vector3.up,(frame.head.position-left.pose.position).normalized);frame.left=left;
                yield return Hold("wrist-facing-head",.55f);
                bool wrist=GameObject.Find("Карманный справочник")!=null;check("wrist-guide-visible",wrist,"intentional static wrist gesture");
                Shot("wrist-guide");yield return Hold("wrist-proof",.45f);
                Neutral();yield return Hold("wrist-neutral",.30f);
                check("wrist-guide-hides",GameObject.Find("Карманный справочник")==null,"normal gameplay restored");
                var tool=P.Tools[ToolType.Spatula];RightHand(tool.Home.position,true,grip:0);yield return Hold("stow-grip-ready",.22f);
                RightHand(tool.Home.position,true,grip:1);yield return Hold("stow-grab",.25f);
                check("stow-tool-in-hand",P.Right.HeldTool==tool,"actual grip");
                l=frame.left;l.primary=true;frame.left=l;yield return Hold("stow-X-held",.22f);
                l.primary=false;frame.left=l;yield return Hold("stow-X-neutral",.22f);
                var stow=MenuLabel("Gear","Убрать (курок)");
                if(stow!=null){var point=stow.transform.position;RightHand(point,false,0,1);yield return Hold("stow-aim",.22f);
                    RightHand(point,false,1,1);yield return Hold("stow-trigger",.18f);
                    check("stow-with-held-grip",P.Right.HeldTool==null&&tool.IsHome&&!GameMenu.GearOpen,"returned without releasing Grip first");
                    Shot("stow-returned");yield return Hold("stow-proof",.4f);}
                else check("stow-with-held-grip",false,"stow button missing");
                Neutral();yield return Hold("stow-neutral",.3f);
            }
            IEnumerator HybridMerchant()
            {
                if(!DebugOverlay.TestMode){check("trade-prepared",false,"prepared isolated profile");yield break;}
                var hall=GameObject.Find("TavernMerchant");var talk=GameObject.Find("TalkToGoldtooth");
                if(hall==null||talk==null){check("trade-shop",false,"merchant absent");yield break;}
                var position=hall.transform.parent.TransformPoint(new Vector3(8.9f,0,5.4f));
                var direction=talk.transform.position-position;direction.y=0f;
                P.Teleport(position,Quaternion.LookRotation(direction,Vector3.up).eulerAngles.y);
                Neutral();yield return Hold("trade-prepared-position",.45f);
                yield return TradePress(talk.GetComponent<Pressable>(),"merchant-actual-ray");
                yield return WaitFor("merchant-greeting",()=>TradePanel()!=null,4f);
                if(TradePanel()==null)
                {
                    // Prepared opening only; previous ordinary test proved the actual greeting route.
                    var shop=System.Array.Find(hall.GetComponents<Component>(),c=>c!=null&&c.GetType().Name=="TavernMerchantShop");
                    var method=shop?.GetType().GetMethod("OpenMenu",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);
                    bool opened=method!=null&&(bool)method.Invoke(shop,null);
                    check("trade-prepared-open",opened,$"prepared opening only, feet={P.Feet}; local={hall.transform.InverseTransformPoint(P.Feet)}");
                    if(!opened||TradePanel()==null)yield break;
                }
                Neutral();yield return Hold("shop-neutral",.35f);
                Pressable Find(string name){var root=GameObject.Find("TavernMerchantMenu");if(root==null)return null;foreach(var b in root.GetComponentsInChildren<Pressable>(true))if(b.name==name&&b.isActiveAndEnabled)return b;return null;}
                yield return Hold("trade-settle",.2f);
                StickL(Vector2.down);yield return Hold("merchant-stick-focus",.16f);StickL(Vector2.zero);yield return Hold("merchant-neutral",.18f);
                string focused="stick moved before ray";
                yield return TradePress(Find("SellTab"),"merchant-ray-sell");
                check("merchant-ray-after-stick",Find("Sell_SlimeJelly")!=null&&Find("Buy_Cleaver")==null,$"prior focus={focused}; actual sell tab");
                var before=Wallet.Coins;var jelly=Podz.Inventory.Fridge.Count(ItemId.SlimeJelly);
                yield return TradePress(Find("Sell_SlimeJelly"),"merchant-jelly-card");
                yield return TradePress(Find("ConfirmTrade"),"merchant-jelly-confirm");
                check("merchant-sell",Wallet.Coins==before+2&&Podz.Inventory.Fridge.Count(ItemId.SlimeJelly)==jelly-1,$"coins={Wallet.Coins}; jelly={Podz.Inventory.Fridge.Count(ItemId.SlimeJelly)}");
                Shot("merchant-sell-result");yield return Hold("merchant-proof",.5f);
                yield return TradePress(Find("BuyTab"),"merchant-buy-tab");
                var cleaverCard=TradeCard("Тесак");check("merchant-cleaver-card-found",cleaverCard!=null,"real item name");yield return TradePress(cleaverCard,"merchant-cleaver-no-money");
                var confirm=Find("ConfirmTrade");
                check("merchant-no-money-disabled",confirm!=null&&!confirm.Interactable&&!P.Has(ToolType.Cleaver),"insufficient funds");
                if(confirm!=null)
                {
                    var aim=confirm.transform.position;RightHand(aim,false,0);yield return Hold("disabled-confirm-aim",.2f);
                    RightHand(aim,false,1);yield return Hold("disabled-confirm-trigger",.12f);
                    RightHand(aim,false,0);yield return Hold("disabled-confirm-release",.2f);
                    check("merchant-disabled-ray-no-purchase",Wallet.Coins==before+2&&!P.Has(ToolType.Cleaver),"currency and ownership unchanged");
                }
                Wallet.Add(500);yield return Hold("prepared-test-funds",.45f);yield return TradePress(TradeCard("Тесак"),"merchant-cleaver-with-funds");
                int costBefore=Wallet.Coins;
                confirm=Find("ConfirmTrade");
                if(confirm!=null)
                {
                    var point=confirm.transform.position;RightHand(point,false);var second=frame.left;
                    second.pose=VirtualVrInput.FromWorldPose(P.HeadPos+(point-P.HeadPos).normalized*.55f,Quaternion.LookRotation(point-(P.HeadPos+(point-P.HeadPos).normalized*.55f),Vector3.up));
                    frame.left=second;yield return Hold("two-trigger-aim",.20f);
                    RightHand(point,false,1);second.trigger=1;frame.left=second;yield return Hold("two-triggers-confirm",.12f);
                    RightHand(point,false);second.trigger=0;frame.left=second;yield return Hold("confirm-release",.25f);
                    check("merchant-two-trigger-one-purchase",P.Has(ToolType.Cleaver)&&Wallet.Coins==costBefore-150,$"coins {costBefore}->{Wallet.Coins}");
                }
                Shot("merchant-purchase-result");yield return Hold("merchant-proof-2",.45f);
                var left=frame.left;left.primary=true;frame.left=left;
                yield return Hold("merchant-X-close",.25f);
                check("merchant-X-close",TradePanel()==null,"shop closed");
            }

            IEnumerator Foley()
            {
                if(!DebugOverlay.TestMode){check("foley-prepared",false,"isolated floor test");yield break;}
                yield return MenuButton("Этаж 1","belt-foley-floor",()=>D.InDungeon&&D.Level==1&&Steady&&!DebugOverlay.VrMenuOpen,()=> $"floor={D.Level}");
                if(!reached)yield break;
                Neutral();yield return Hold("foley-begin",.45f);
                var listener=UnityEngine.Object.FindAnyObjectByType<AudioListener>();var tap=listener!=null?listener.gameObject.AddComponent<LabAudioTap>():null;if(tap!=null)tap.Begin();
                int before=DungeonFoley.Steps;var start=P.Feet;
                StickL(new Vector2(0,.65f));yield return Hold("footsteps-real-stick",1.3f);StickL(Vector2.zero);
                yield return Hold("settle-foot-plants",.75f);
                check("footstep-on-movement",DungeonFoley.Steps>before,$"steps={DungeonFoley.Steps-before}; distance={Flat(P.Feet-start).magnitude:F2}; clip={DungeonFoley.LastClip}");
                int still=DungeonFoley.Steps;yield return Hold("standing-still",.8f);check("no-stationary-footsteps",DungeonFoley.Steps==still,$"steps={still}");
                Shot("foley-walk");yield return Hold("foley-proof",.35f);
                var door=UnityEngine.Object.FindAnyObjectByType<TransitionDoor>();
                if(door!=null)
                {
                    var stand=door.transform.TransformPoint(new Vector3(0,0,-1.45f));
                    P.Teleport(stand,door.transform.eulerAngles.y);Neutral();yield return Hold("door-prepared-position",.35f);
                    var button=door.GetComponentInChildren<Pressable>();int dc=DungeonFoley.Doors;bool was=door.IsOpen;
                    if(button!=null){yield return TradePress(button,"door-real-trigger");yield return Hold("door-hinge-animate",.45f);}
                    check("door-foley",door.IsOpen!=was&&DungeonFoley.Doors==dc+1,$"open={door.IsOpen}; sound={DungeonFoley.Doors-dc}");
                    Shot("foley-door");yield return Hold("door-proof",.45f);
                }
                else check("door-foley",false,"no door in floor");
                yield return MenuButton("Этаж 3","belt-foley-fortress",()=>D.InDungeon&&D.Level==3&&Steady&&!DebugOverlay.VrMenuOpen,()=> $"floor={D.Level}");
                if(reached)
                {
                    var wind=GameObject.Find("FortressWind")?.GetComponent<AudioSource>();check("fortress-spatial-wind",wind!=null&&wind.isPlaying&&wind.spatialBlend==1f,"one floor-bound spatial loop");
                    var chest=UnityEngine.Object.FindAnyObjectByType<Chest>();
                    if(chest!=null)
                    {
                        var stand=chest.transform.position+chest.transform.forward*.85f;stand.y=P.Feet.y;
                        P.Teleport(stand,Quaternion.LookRotation(-chest.transform.forward,Vector3.up).eulerAngles.y);
                        Neutral();yield return Hold("chest-prepared-position",.45f);
                        var button=chest.GetComponentInChildren<Pressable>();int cc=DungeonFoley.Chests;int coins=Wallet.Coins;
                        if(button!=null){yield return TradePress(button,"chest-real-trigger");yield return Hold("chest-open",.4f);}
                        check("chest-foley",DungeonFoley.Chests==cc+1&&Wallet.Coins>coins,$"sounds={DungeonFoley.Chests-cc}; coins={Wallet.Coins-coins}");
                        Shot("foley-chest");yield return Hold("chest-proof",.4f);
                    }else check("chest-foley",false,"no chest found");
                }
                var path=System.IO.Path.Combine(VrLabSession.OutputDirectory,"game-audio.wav");
                string audio=tap!=null?tap.Finish(path):"FAIL: listener capture component unavailable";check("actual-mix-recorded",audio.StartsWith("PASS"),audio);
                UnityEngine.Object.Destroy(tap);
            }

            IEnumerator ElixirBelt()
            {
                if(!DebugOverlay.TestMode){check("elixir-belt-setup",false,"prepared isolated profile");yield break;}
                yield return MenuButton("Этаж 1","belt-elixir-floor",()=>D.InDungeon&&D.Level==1&&Steady&&!DebugOverlay.VrMenuOpen,()=> $"floor={D.Level}");
                if(!reached)yield break;
                // Prepared stock/HP for edge cases only; every grab, use and release below is actual XR input.
                Elixirs.Count=2;
                Neutral();yield return Hold("elixir-stock-prepared",.35f);
                check("elixir-slot-visible",BackpackView.BeltElixirAvailable,"2 available; no duplicate bottle");
                var down=frame.head;down.rotation=Quaternion.Euler(76,0,0);frame.head=down;
                yield return Hold("elixir-belt-lookdown",.35f);Shot("elixir-belt-visible"); yield return Hold("elixir-view-proof",.65f);
                Neutral();yield return Hold("elixir-before-grab",.15f);
                var l=frame.left;l.pose.position=P.Offset.InverseTransformPoint(BackpackView.BeltElixirPoint);frame.left=l;
                yield return Hold("elixir-left-approach",.15f);
                l.grip=1;frame.left=l;yield return Hold("elixir-left-grab",.25f);
                check("elixir-grab-no-use",P.Left.ElixirOut&&Elixirs.Count==2&&!BackpackView.BeltElixirAvailable,$"left={P.Left.ElixirOut}; count={Elixirs.Count}");
                l.trigger=1;frame.left=l;yield return Hold("full-health-trigger",.18f);
                check("full-health-no-consume",Elixirs.Count==2&&Mathf.Approximately(P.Health.HP,100f),$"count={Elixirs.Count}; hp={P.Health.HP}");
                l.trigger=0;l.grip=0;frame.left=l;yield return Hold("elixir-release",.22f);
                check("elixir-release-preserves-stock",!P.Left.ElixirOut&&Elixirs.Count==2&&BackpackView.BeltElixirAvailable,"release without consume");
                yield return WaitFor("entry-protection-expired",()=>!P.Health.EntryProtected,12f); P.Health.Damage(35f,"isolated-elixir-test");yield return Hold("prepared-health",.20f); check("prepared-hp-65",Mathf.Abs(P.Health.HP-65f)<1f,$"HP={P.Health.HP}; protected={P.Health.EntryProtected}; god={Guide.God}"); if(Mathf.Abs(P.Health.HP-65f)>=1f)yield break;
                var r=frame.right;r.pose.position=P.Offset.InverseTransformPoint(BackpackView.BeltElixirPoint); frame.right=r;
                yield return Hold("elixir-right-approach",.15f);
                r.grip=1;frame.right=r;yield return Hold("elixir-right-grab",.25f);
                check("right-hand-bottle",P.Right.ElixirOut&&Elixirs.Count==2,$"right={P.Right.ElixirOut}");
                Shot("elixir-in-right-hand");
                r.trigger=1;r.secondary=true;frame.right=r;yield return Hold("right-trigger-and-B",.20f);
                check("elixir-single-consume",Elixirs.Count==1&&!P.Right.ElixirOut&&Mathf.Abs(P.Health.HP-85f)<1f,$"count={Elixirs.Count}; HP={P.Health.HP}");
                r.trigger=0;r.secondary=false;r.grip=0;frame.right=r;yield return Hold("elixir-second-ready",.20f);
                check("next-bottle-available",BackpackView.BeltElixirAvailable,"refill from remaining count");
                r.secondary=true;frame.right=r;yield return Hold("B-shortcut",.20f);
                check("B-shortcut-works",Elixirs.Count==0&&Mathf.Abs(P.Health.HP-100f)<1f,$"count={Elixirs.Count}; HP={P.Health.HP}");
                Neutral();yield return Hold("empty-stock",.20f);check("no-empty-bottle",!BackpackView.BeltElixirAvailable,"no visual duplicate at zero stock");
                Shot("elixir-empty");
            }

            IEnumerator Belt()
            {
                if(!DebugOverlay.TestMode){check("belt-prepared-profile",false,"Isolated cheat setup only");yield break;}
                yield return MenuButton("Инструменты и +1000","belt-kit",()=>P.Has(ToolType.Cleaver)&&P.Has(ToolType.Hammer)&&P.Has(ToolType.Shield),()=> "same owned tools on every floor");
                if(!reached)yield break;
                var homes=new System.Collections.Generic.Dictionary<ToolType,Transform>();
                var rackHomes=new System.Collections.Generic.Dictionary<ToolType,Transform>();var identities=new System.Collections.Generic.Dictionary<ToolType,Tool>();
                var prop=typeof(Tool).GetProperty("AvatarHome",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public);
                foreach(var k in Hotbar.DungeonSet){var t=P.Tools[k];identities[k]=t;homes[k]=(Transform)prop.GetValue(t);rackHomes[k]=t.Home;}
                for(int level=1;level<=4;level++)
                {
                    int floor=level;
                    yield return MenuButton("Этаж "+floor,"belt-floor-"+floor,()=>D.InDungeon&&D.Level==floor&&Steady&&!DebugOverlay.VrMenuOpen,()=> $"floor={D.Level}");
                    if(!reached)yield break;
                    Neutral();yield return Hold("belt-settle-"+floor,.30f);
                    bool valid=true;string details="";
                    foreach(var k in Hotbar.DungeonSet)
                    {
                        var t=P.Tools[k];int side=ToolRules.FloorSide(k,floor);
                        float x=Vector3.Dot(t.Home.position-P.Avatar.waist.position,P.Avatar.waist.right);
                        bool visible=t.Home.gameObject.activeInHierarchy;
                        valid&=visible==(side!=0)&&ReferenceEquals(t,identities[k])&&t.Home==homes[k]&&t.IsHome&&(side==0||x*side>.20f);
                        details+=$"{k}={visible},{x:F2}; ";
                    }
                    check("belt-layout-"+floor,valid,details);
                    var down=frame.head;down.rotation=Quaternion.Euler(58,0,0);frame.head=down;
                    yield return Hold("belt-look-down-"+floor,.45f);Shot("belt-layout-"+floor);
                    yield return Hold("belt-view-"+floor,.6f);Neutral();yield return Hold("belt-look-forward-"+floor,.15f);
                    foreach(var k in Hotbar.DungeonSet)
                    {
                        int side=ToolRules.FloorSide(k,floor);if(side==0)continue;
                        var tool=P.Tools[k]; bool left=side<0;
                        var hand=left?P.Left:P.Right;
                        Neutral();
                        var h=left?frame.left:frame.right;var pose=h.pose;
                        pose.position=P.Offset.InverseTransformPoint(tool.Home.position);h.pose=pose;
                        if(left)frame.left=h;else frame.right=h;
                        yield return Hold($"belt-{floor}-{k}-reach",.18f);
                        h.grip=1;if(left)frame.left=h;else frame.right=h;
                        yield return Hold($"belt-{floor}-{k}-grip",.20f);
                        check($"belt-{floor}-{k}-grab",hand.HeldTool==tool,$"hand={hand.HeldTool?.Type}");
                        Shot($"belt-{floor}-{k}-held");
                        h.grip=0;if(left)frame.left=h;else frame.right=h;
                        yield return Hold($"belt-{floor}-{k}-release",.25f);
                        check($"belt-{floor}-{k}-stow",hand.HeldTool==null&&tool.IsHome,"release at authored home");
                    }
                    Neutral();yield return Hold("belt-after-"+floor,.15f);
                }
                yield return MenuButton("В таверну","belt-return",()=>!D.InDungeon&&Steady&&!DebugOverlay.VrMenuOpen,()=> "return through existing cheat UI");
                if(reached){Neutral();yield return Hold("belt-restore",.30f);bool all=true;foreach(var k in Hotbar.DungeonSet)all&=ReferenceEquals(P.Tools[k],identities[k])&&P.Tools[k].Home==rackHomes[k]&&(Transform)prop.GetValue(P.Tools[k])==homes[k]&&P.Tools[k].Home.gameObject.activeInHierarchy;check("belt-homes-restored",all,"no re-creation or hidden tavern mounts");}
            }

            IEnumerator Cheats()
            {
                if (!DebugOverlay.TestMode || D == null)
                { check("cheats-setup", false, "requires explicitly isolated cheat profile; ordinary game never switched by this scenario"); yield break; }
                yield return OpenCheats("vr-cheat-entry");
                if (!reached) yield break;
                Shot("vr-cheat-menu");
                var before = Wallet.Coins;
                yield return MenuButton("+200 монет", "cheat-200-coins", () => Wallet.Coins != before,
                    () => $"{before}->{Wallet.Coins}; expected +200");
                check("cheat-coins-exact", Wallet.Coins == before + 200, $"actual delta={Wallet.Coins - before}");
                before = Wallet.Coins;
                bool HuntingKit() => P.Has(ToolType.Spatula) && P.Has(ToolType.Net) && P.Has(ToolType.Cleaver)
                    && P.Has(ToolType.Hammer) && P.Has(ToolType.Shield);
                yield return MenuButton("Инструменты и +1000", "cheat-hunt-kit", () => Wallet.Coins == before + 1000 && HuntingKit(),
                    () => $"coins={before}->{Wallet.Coins}; hunting-tools={HuntingKit()}");
                var god = Guide.God;
                yield return MenuButton("Бессмертие", "cheat-toggle-god-on-or-off", () => Guide.God != god,
                    () => $"{god}->{Guide.God}; toggle only, immunity requires a real hit");
                if (Guide.God)
                    yield return MenuButton("Бессмертие", "cheat-god-restore-off", () => !Guide.God, () => $"god={Guide.God}");

                for (int i = 1; i <= 4; i++)
                {
                    int floor = i;
                    yield return MenuButton("Этаж " + floor, "cheat-floor-" + floor,
                        () => D.InDungeon && D.Level == floor && Steady && !DebugOverlay.VrMenuOpen,
                        () => $"floor={D.Level}; dungeon={D.InDungeon}; steady={Steady}");
                    if (floor == 1 && reached) yield return CheatHealthFromCaveSpores();
                }
                if (D.InDungeon)
                    yield return MenuButton("В таверну", "cheat-tavern", () => !D.InDungeon && Steady && !DebugOverlay.VrMenuOpen,
                        () => $"dungeon={D.InDungeon}; steady={Steady}; no kitchen interaction");
            }

            // Invoked only after the actual cheat UI has landed a living VR player in floor 1.
            IEnumerator CheatHealthFromCaveSpores()
            {
                if (!DebugOverlay.TestMode || !Steady || D == null || !D.InDungeon || D.Level != 1 || Guide.God ||
                    D.Layout == null || D.Layout.Rooms.Count < 3)
                { check("cheat-real-hazard-setup", false, "fresh isolated cheat floor 1 required, God OFF"); yield break; }

                Hazard hazard = null;
                foreach (var item in Hazard.All)
                    if (item != null && item.transform.IsChildOf(D.WorldRoot) && D.RoomIndexAt(item.transform.position) == 2 &&
                        string.Equals(item.Name, "споры", StringComparison.Ordinal)) { hazard = item; break; }
                if (hazard == null)
                { check("cheat-real-hazard-setup", false, "authored spores hazard missing from cave room 2"); yield break; }

                // Layout source fixes both of these connections; confirm them before use.
                var plan = new DungeonSourcePlan { Floor = 1 };
                UpperCaves.DescribeBlocksForEditor(plan);
                int[] rooms = { 0, 1, 2 };
                for (int i = 1; i < rooms.Length; i++)
                {
                    var a = rooms[i - 1]; var b = rooms[i];
                    if (!plan.Edges.Exists(e => (e.x == a && e.y == b) || (e.x == b && e.y == a)))
                    { check("cheat-real-hazard-route", false, $"source lacks edge {a}-{b}"); yield break; }
                    var src = D.RoomFlatBounds(a); var dst = D.RoomFlatBounds(b);
                    var dir = Flat(dst.center - src.center).normalized;
                    float srcHalf = Mathf.Abs(dir.x) > .5f ? src.extents.x : src.extents.z;
                    float dstHalf = Mathf.Abs(dir.x) > .5f ? dst.extents.x : dst.extents.z;
                    yield return RouteLeg(src.center + dir * (srcHalf - .48f), $"cheat-spores-{a}-{b}-near", a);
                    if (reached) yield return RouteLeg(dst.center - dir * (dstHalf - .52f), $"cheat-spores-{a}-{b}-far");
                    if (!reached || !Steady)
                    { check("cheat-real-hazard-route", false, $"blocked on edge {a}-{b}, feet={P.Feet}"); yield break; }
                }

                var origin = hazard.transform.position;
                var entrySide = Flat(P.Feet - origin).normalized;
                var safe = origin + entrySide * (hazard.Radius + .65f);
                var contact = origin + entrySide * (hazard.Radius * .62f);
                yield return RouteLeg(safe, "cheat-spores-safe-start", 2);
                if (!reached || !Steady || P.Health.HP < 30f)
                { check("cheat-real-hazard-safety", false, $"outside point unavailable or low HP: {P.Health.HP}"); yield break; }
                yield return WaitFor("cheat-spores-fresh-warning", () => hazard.Warning || !Steady, 12f);
                Shot("cheat-spores-warning");

                int count0 = Hazard.PlayerHits;
                float hp0 = P.Health.HP, damage0 = P.Health.TotalDamage;
                yield return Walk(contact, "cheat-ordinary-walk-into-spore-disc", .14f, 4f);
                if (!Steady || Flat(P.Feet - origin).magnitude >= hazard.Radius)
                { check("cheat-spores-damage", false, "normal player did not stand in the live disc"); yield break; }
                yield return WaitFor("cheat-spores-natural-hit", () => Hazard.PlayerHits > count0 || !Steady, 12f);
                bool damaged = Steady && Hazard.PlayerHits > count0 &&
                    Hazard.LastHitName == hazard.Name && P.Health.LastSource == hazard.Name &&
                    P.Health.HP < hp0 && P.Health.TotalDamage > damage0;
                check("cheat-spores-damage", damaged, $"hitCnt={count0}->{Hazard.PlayerHits}; HP={hp0:0.0}->{P.Health.HP:0.0}; source={P.Health.LastSource}");
                Shot("cheat-spores-after-real-hit");
                if (!damaged) yield break;

                yield return RouteLeg(safe, "cheat-spores-step-out-for-heal", 2);
                if (!reached || !Steady) { check("cheat-heal-from-spores", false, "failed to step to safe side"); yield break; }
                var hurt = P.Health.HP;
                if (hurt >= PlayerHealth.Max - .01f)
                { check("cheat-heal-from-spores", false, "no remaining HP loss to restore"); yield break; }
                yield return MenuButton("Восстановить HP", "cheat-heal-from-spores",
                    () => Steady && P.Health.HP >= PlayerHealth.Max - .01f,
                    () => $"verified real hazard before menu: HP={hurt:0.0}->{P.Health.HP:0.0}");
                if (!reached) yield break;
                yield return MenuButton("Бессмертие", "cheat-enable-god-for-repeated-spores", () => Guide.God, () => $"god={Guide.God}");
                if (!Guide.God) yield break;

                yield return CloseCheatsForHazard();
                if (Steady && !DebugOverlay.VrMenuOpen)
                {
                    int count1 = Hazard.PlayerHits;
                    float hp1 = P.Health.HP, damage1 = P.Health.TotalDamage;
                    yield return Walk(contact, "cheat-god-walk-into-same-spore-disc", .14f, 4f);
                    if (Steady && Flat(P.Feet - origin).magnitude < hazard.Radius)
                        yield return WaitFor("cheat-spores-repeated-natural-hit", () => Hazard.PlayerHits > count1 || !Steady, 12f);
                    var immune = Steady && Flat(P.Feet - origin).magnitude < hazard.Radius &&
                        Hazard.PlayerHits > count1 && Hazard.LastHitName == hazard.Name &&
                        Mathf.Abs(P.Health.HP - hp1) < .01f && Mathf.Abs(P.Health.TotalDamage - damage1) < .01f;
                    check("cheat-god-blocks-repeat-spores", immune,
                        $"hitCnt={count1}->{Hazard.PlayerHits}; HP={hp1:0.0}->{P.Health.HP:0.0}; totalDamage={damage1:0.0}->{P.Health.TotalDamage:0.0}");
                    Shot("cheat-spores-repeat-with-god");
                    yield return RouteLeg(safe, "cheat-spores-step-out-again", 2);
                }
                else check("cheat-god-blocks-repeat-spores", false, "menu did not close before repeat");

                if (Steady && Guide.God)
                    yield return MenuButton("Бессмертие", "cheat-god-off-after-real-test", () => !Guide.God, () => $"god={Guide.God}");
            }

            IEnumerator CloseCheatsForHazard()
            {
                if (DebugOverlay.VrMenuOpen)
                {
                    var button = Button("Закрыть");
                    if (button != null) yield return Trigger(button, "cheat-health-close-menu-for-hazard");
                    if (DebugOverlay.VrMenuOpen)
                    {
                        Neutral();
                        yield return Hold("cheat-health-neutral-before-closing", .16f);
                        StickL(Vector2.zero, true);
                        yield return Hold("cheat-health-long-stick-to-close", .80f);
                        StickL(Vector2.zero);
                        yield return Hold("cheat-health-left-stick-up", .15f);
                    }
                }
                check("cheat-health-world-unpaused", !DebugOverlay.VrMenuOpen && Steady, "menu closed through actual controller input");
            }

            bool ClearRouteSegment(Vector3 start, Vector3 end)
            {
                var delta = Flat(end - start);
                if (delta.sqrMagnitude < .01f) return true;
                var origin = start + Vector3.up * .72f;
                foreach (var hit in Physics.SphereCastAll(origin, .26f, delta.normalized, delta.magnitude, ~0,
                             QueryTriggerInteraction.Ignore))
                    if (hit.collider != null && !hit.collider.transform.IsChildOf(P.transform)) return false;
                return true;
            }

            IEnumerator RouteLeg(Vector3 to, string label, int room = -1)
            {
                var feet = P.Feet;
                if (room >= 0 && !ClearRouteSegment(feet, to))
                {
                    var bounds = D.RoomFlatBounds(room);
                    var center = bounds.center;
                    center.y = feet.y;
                    Vector3? via = null;
                    float shortest = float.PositiveInfinity;
                    // Search local detours within this room only; never steer a detour through an inferred opening.
                    for (int x = -2; x <= 2; x++)
                    for (int z = -2; z <= 2; z++)
                    {
                        var candidate = center + new Vector3(x * (bounds.extents.x - .8f) / 2f, 0,
                            z * (bounds.extents.z - .8f) / 2f);
                        var cost = Flat(candidate - feet).magnitude + Flat(to - candidate).magnitude;
                        if (cost >= shortest || !ClearRouteSegment(feet, candidate) || !ClearRouteSegment(candidate, to)) continue;
                        shortest = cost;
                        via = candidate;
                    }
                    if (via.HasValue)
                    {
                        yield return Walk(via.Value, label + "-room-detour", .26f,
                            Mathf.Clamp(3f + Flat(via.Value - feet).magnitude / .55f, 4f, 15f));
                        if (!reached) yield break;
                    }
                }
                yield return Walk(to, label, .20f, Mathf.Clamp(3f + Flat(to - P.Feet).magnitude / .55f, 4f, 20f));
            }

            IEnumerator ApproachCaveStair(TransitionDoor door)
            {
                reached = false;
                var layout = D.Layout;
                if (layout == null || D.Level != 1 || !Steady)
                { check("cave-route-layout", false, "requires loaded floor-one layout"); yield break; }

                // Fixed authored caves: use the exported source graph and verify its room
                // centers against the actual instantiated layout before using any edge.
                var plan = new DungeonSourcePlan { Floor = 1 };
                UpperCaves.DescribeBlocksForEditor(plan);
                var count = layout.Rooms.Count;
                if (count != plan.Rooms.Count || count < 2)
                { check("cave-route-layout", false, $"source={plan.Rooms.Count}; runtime={count}"); yield break; }
                var origin = D.RoomCenter(0) - Flat(plan.Rooms[0].center);
                for (int i = 0; i < count; i++)
                    if (Flat(D.RoomCenter(i) - origin - plan.Rooms[i].center).magnitude > .12f)
                    { check("cave-route-layout", false, $"source/runtime room {i} mismatch"); yield break; }

                int start = D.RoomIndexAt(P.Feet), finish = layout.Stairs;
                if (start < 0 || finish < 0 || finish >= count || start == finish)
                { check("cave-route-layout", false, $"start={start}; stair room={finish}"); yield break; }
                var parent = new int[count];
                for (int i = 0; i < count; i++) parent[i] = -1;
                parent[start] = start;
                var open = new System.Collections.Generic.Queue<int>();
                open.Enqueue(start);
                while (open.Count != 0 && parent[finish] < 0)
                {
                    var current = open.Dequeue();
                    foreach (var edge in plan.Edges)
                    {
                        var node = edge.x == current ? edge.y : edge.y == current ? edge.x : -1;
                        if (node < 0 || node >= count || parent[node] >= 0) continue;
                        parent[node] = current;
                        open.Enqueue(node);
                    }
                }
                if (parent[finish] < 0) { check("cave-route-graph", false, "No authored staircase path"); yield break; }
                var path = new System.Collections.Generic.List<int>();
                for (var i = finish; i != start; i = parent[i]) path.Add(i);
                path.Add(start);
                path.Reverse();
                check("cave-route-graph", true, $"authored rooms={string.Join(" -> ", path)}; action stream is sticks only");

                for (int i = 1; i < path.Count; i++)
                {
                    int a = path[i - 1], b = path[i];
                    var srcRoom = D.RoomFlatBounds(a);
                    var dstRoom = D.RoomFlatBounds(b);
                    var dir = Flat(dstRoom.center - srcRoom.center).normalized;
                    float srcHalf = Mathf.Abs(dir.x) > .5f ? srcRoom.extents.x : srcRoom.extents.z;
                    float dstHalf = Mathf.Abs(dir.x) > .5f ? dstRoom.extents.x : dstRoom.extents.z;
                    var mouthA = srcRoom.center + dir * (srcHalf - .48f);
                    var mouthB = dstRoom.center - dir * (dstHalf - .52f);
                    var key = $"cave-edge-{a}-{b}";
                    yield return RouteLeg(mouthA, key + "-near-mouth", a);
                    if (reached)
                        yield return RouteLeg(b == finish ? door.transform.TransformPoint(new Vector3(0, 0, -1.32f)) : mouthB,
                            key + (b == finish ? "-front-of-closed-door" : "-far-mouth"));
                    check(key, reached, $"floor={D.Level}; feet={P.Feet}; room={D.RoomIndexAt(P.Feet)}; HP={P.Health.HP:0.0}");
                    Shot(key + (reached ? "-reached" : "-blocked"));
                    yield return Hold(key + "-capture", .12f);
                    if (!reached) yield break;
                }
            }

            IEnumerator Floor(bool alreadyInDungeon = false)
            {
                if (!alreadyInDungeon)
                {
                    yield return EnterOrdinaryDungeon();
                    if (!reached) yield break;
                }
                else if (!OrdinarySafe || !D.InDungeon) yield break;
                if (D == null || !D.InDungeon || D.Level >= 4 || D.WorldRoot == null)
                { check("floor-setup", false, "requires an ordinary start on floor 1, 2, or 3"); yield break; }
                int level = D.Level;
                TransitionDoor door = null; var nearest = float.PositiveInfinity;
                foreach (var candidate in D.WorldRoot.GetComponentsInChildren<TransitionDoor>())
                {
                    if (candidate.NextLevel != level + 1) continue;
                    var dist = Flat(candidate.transform.position - P.Feet).sqrMagnitude;
                    if (dist < nearest) { nearest = dist; door = candidate; }
                }
                if (door == null)
                { check("floor-setup", false, "stair door not present on current floor"); yield break; }
                if (nearest > 25f)
                {
                    if (level == 1) yield return ApproachCaveStair(door);
                    else yield return ApproachBeyondCaveStair(door);
                    if (!reached)
                    {
                        check("floor-approach-stairs", false, $"floor={level}; actual feet={P.Feet}; staircase={door.transform.position}");
                        yield break;
                    }
                }
                var stand = door.transform.TransformPoint(new Vector3(0, 0, -1.32f));
                yield return Walk(stand, "approach-stair-door", .18f, 5f);
                check("walk-approach", reached, $"feet={P.Feet}");
                if (!reached) yield break;
                var through = door.transform.TransformPoint(new Vector3(0, 0, .8f));
                if (!door.IsOpen)
                {
                    yield return Walk(through, "try-closed-door", .25f, 1.05f);
                    bool blocked = !reached && door.transform.InverseTransformPoint(P.Feet).z < 0f;
                    check("closed-door-blocks", blocked, $"local Z={door.transform.InverseTransformPoint(P.Feet).z:0.00}");
                    Shot("floor-closed-door");
                    Pressable handle = null;
                    float frontDepth = float.PositiveInfinity;
                    foreach (var button in door.GetComponentsInChildren<Pressable>())
                    {
                        if (!button.Interactable || button.GetComponent<Collider>() == null) continue;
                        float z = door.transform.InverseTransformPoint(button.transform.position).z;
                        if (z < frontDepth) { frontDepth = z; handle = button; }
                    }
                    if (handle == null)
                    { check("door-opens-via-trigger", false, "usable hand-side Pressable with collider missing"); yield break; }

                    var local = door.transform.InverseTransformPoint(handle.transform.position);
                    var handleFeet = door.transform.TransformPoint(new Vector3(local.x * .80f, 0f, -.61f));
                    yield return Walk(handleFeet, "door-align-to-real-front-handle", .15f, 3f);
                    if (!reached || !Steady)
                    { check("door-handle-in-reach", false, $"feet={P.Feet}; target={handleFeet}"); yield break; }

                    var target = handle.transform.position;
                    var touch = target - door.transform.forward * .035f;
                    if (Vector3.Distance(P.HeadPos, touch) > .91f)
                    {
                        check("door-handle-in-reach", false, $"head={P.HeadPos}; hand target={touch}");
                        yield break;
                    }
                    Neutral();
                    var facing = Flat(target - P.HeadPos);
                    if (facing.sqrMagnitude > .025f)
                    {
                        var head = frame.head;
                        head.rotation = Quaternion.LookRotation(P.Offset.InverseTransformDirection(facing.normalized));
                        frame.head = head;
                    }
                    RightHand(touch, true);
                    yield return Hold("door-real-hand-contact-aim", .20f);
                    float gap = Vector3.Distance(P.Right.transform.position, handle.GetComponent<Collider>().ClosestPoint(P.Right.transform.position));
                    check("door-handle-in-reach", gap <= .10f,
                        $"hand/collider gap={gap:0.000} m; hand={P.Right.transform.position}; handle local Z={local.z:0.000}");
                    if (gap > .10f) yield break;
                    if (!SaveSystem.VrLabProfileCheats)
                    {
                        // This world handle is known-good after the modal closes. Read the actual outcomes.
                        var rr = frame.right; rr.primary = true; frame.right = rr;
                        yield return Hold("settings-open-through-right-A", 1.0f);
                        rr = frame.right; rr.primary = false; frame.right = rr;
                        yield return Hold("settings-A-release", .18f);
                        bool opened = DungeonSettings.Open && DTime.Paused;
                        check("settings-open-through-right-A", opened, $"open={DungeonSettings.Open}; paused={DTime.Paused}");
                        if (opened)
                        {
                            Shot("vr-settings-real-A");
                            float beforeTime = DTime.Now;
                            var ll = frame.left;
                            ll.pose = VirtualVrInput.FromWorldPose(touch, P.Right.transform.rotation);
                            ll.trigger = 1f; frame.left = ll;
                            yield return Hold("settings-block-left-world-trigger", .14f);
                            bool leftBlocked = DungeonSettings.Open && !door.IsOpen;
                            ll = frame.left; ll.trigger = 0f; frame.left = ll;
                            yield return Hold("settings-left-release", .10f);
                            RightHand(touch, true, trigger:1f);
                            yield return Hold("settings-block-right-world-trigger", .14f);
                            bool rightBlocked = DungeonSettings.Open && !door.IsOpen;
                            check("settings-block-both-world-triggers", leftBlocked && rightBlocked,
                                $"left={leftBlocked}; right={rightBlocked}; world clock delta={DTime.Now-beforeTime:F3}");
                            RightHand(touch, true);
                            yield return Hold("settings-right-release", .16f);
                            rr = frame.right; rr.primary = true; frame.right = rr;
                            yield return Hold("settings-close-through-right-A", 1.0f);
                            rr = frame.right; rr.primary = false; frame.right = rr;
                            yield return Hold("settings-close-A-release", .18f);
                            check("settings-close-through-right-A", !DungeonSettings.Open && !DTime.Paused, $"open={DungeonSettings.Open}; paused={DTime.Paused}");
                        }
                        if (DungeonSettings.Open || HudPanel.ModalOpen) yield break;

                        var b = frame.left; b.secondary = true; frame.left = b;
                        yield return Hold("bestiary-open-through-left-Y", .22f);
                        b = frame.left; b.secondary = false; frame.left = b;
                        yield return Hold("bestiary-Y-release", .22f);
                        bool book = BestiaryCard.Open && DTime.Paused;
                        check("bestiary-open-through-left-Y",book,$"open={BestiaryCard.Open}; paused={DTime.Paused}");
                        if (book)
                        {
                            Shot("vr-bestiary-real-Y");
                            RightHand(touch, true, trigger:1f);
                            yield return Hold("bestiary-block-world-trigger", .15f);
                            check("bestiary-blocks-world-trigger", BestiaryCard.Open && !door.IsOpen, $"closed-door={!door.IsOpen}");
                            RightHand(touch, true);
                            yield return Hold("bestiary-release-trigger", .18f);
                            rr = frame.right; rr.primary = true; frame.right = rr;
                            yield return Hold("bestiary-close-through-right-A", .18f);
                            rr = frame.right; rr.primary = false; frame.right = rr;
                            yield return Hold("bestiary-close-A-release", .18f);
                            check("bestiary-closes-without-opening-settings", !BestiaryCard.Open && !DungeonSettings.Open && !DTime.Paused,
                                $"book={BestiaryCard.Open}; settings={DungeonSettings.Open}; paused={DTime.Paused}");
                        }
                        if (HudPanel.ModalOpen) yield break;
                    }

                    Shot("door-right-hand-reaches-front-handle");
                    RightHand(touch, true, trigger: 1f);
                    yield return Hold("door-open-real-touch-trigger-down", .085f);
                    RightHand(touch, true);
                    yield return Hold("door-open-real-touch-trigger-up", .13f);
                    yield return WaitFor("door-leaf-open", () => door.IsOpen, 2f);
                    check("door-opens-via-trigger", reached, $"door open={door.IsOpen}; handle interactable={handle.Interactable}; intro={HuntIntro.Open}");
                    if (!reached) yield break;
                    Neutral();
                    yield return Hold("door-animation-settle", .8f);
                    yield return Walk(stand, "door-centre-before-crossing", .19f, 3f);
                    if (!reached)
                    { check("door-centre-before-crossing", false, $"feet={P.Feet}; centre={stand}"); yield break; }

                }
                yield return Walk(through, "walk-through-open-door", .24f, 3f);
                check("door-crossed-without-teleport", reached && D.Level == level, $"feet={P.Feet}; floor={D.Level}");
                Shot("floor-open-door-and-crossing");
                string nextLabel = level == 3 ? "В логово" : "На −" + (level + 1);
                Portal portal = null; nearest = float.PositiveInfinity;
                foreach (var item in D.WorldRoot.GetComponentsInChildren<Portal>())
                {
                    if (item.CanUse == null || item.Label != nextLabel) continue;
                    var dist = Flat(item.transform.position - P.Feet).sqrMagnitude;
                    if (dist < nearest) { nearest = dist; portal = item; }
                }
                // The authored Ruins landing is about 10.5m past its door, unlike the cave landing.
                // Keep a finite route bound, but size it from the real door-to-portal lane.
                if (portal == null || nearest > 18f * 18f)
                {
                    check("portal-approach", false, $"forward portal missing or too far; floor={level}; nearest={Mathf.Sqrt(nearest):F2} m; feet={P.Feet}");
                    yield break;
                }
                var portalPoint = portal.transform.position;
                var travel = Mathf.Clamp(4f + Mathf.Sqrt(nearest) / .55f, 7f, 32f);
                yield return Walk(portalPoint, "walk-into-real-portal", .30f, travel);
                check("portal-approach", reached || D.Level != level || (Fader.I != null && Fader.I.Busy),
                    $"floor={level}; actual feet={P.Feet}; portal={portalPoint}; initial flat distance={Mathf.Sqrt(nearest):F2}m");
                var requirement = DungeonManager.Requirement(level + 1);
                var entitled = !requirement.HasValue || P.Has(requirement.Value);
                if (!entitled)
                {
                    yield return Hold("portal-hold-inside-without-tool", .85f);
                    var feet = P.Feet;
                    bool inActivationDisc = Flat(feet - portal.transform.position).magnitude < .70f &&
                        Mathf.Abs(feet.y - portal.transform.position.y) < .24f;
                    check("portal-rejects-missing-tool", inActivationDisc && D.Level == level && Steady,
                        $"floor={D.Level}; missing={requirement}; within disc={inActivationDisc}; feet={feet}; portal={portal.transform.position}");
                    Shot("floor-portal-locked-result");
                    yield return Hold("floor-portal-locked-capture", .12f);
                    yield break;
                }
                yield return WaitFor("portal-transition", () => D.Level == level + 1 && Steady, 16f);
                check("portal-transitions-via-physical-presence", reached, $"floor={D.Level}; normal purchase required for {DungeonManager.Requirement(level + 1)}");
                Shot("floor-portal-result");
            }
        }
    }
}
#endif
