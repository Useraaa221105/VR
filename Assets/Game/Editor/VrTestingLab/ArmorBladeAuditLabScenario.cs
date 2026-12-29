#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Podz.EditorLab
{
    // Observes real HP and current sword/rig poses. All player actions use the existing virtual inputs.
    public static partial class LabGameScenario
    {
        sealed partial class Runner
        {
            static readonly System.Reflection.PropertyInfo ArmorActualWindup =
                typeof(LivingArmor).GetProperty("WindupSeconds",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            sealed class ArmorBladeProbe
            {
                public bool overhead, shot, skipForSpace, swingPositionRecorded;
                public int plan, damageEvents, frames, impactFrame, firstFrame, liveStickFrames;
                public float windup, damage, gapAtDamage = float.NaN, observedGap = float.NaN;
                public float minimumActiveGap = float.PositiveInfinity, poseGap = float.NaN, poseAngle = float.NaN;
                public float tellClearance = float.NaN, tellVerticality = float.NaN, shoulderShift = float.NaN;
                public float startDamage;
                public Vector3 desired, localAtImpact, localAtPlateau, localAtStart, localAtSwing;
                public string approach = "original";
                public ArmorBladeFrame previous;
                public bool previousValid;
                public string outcome, source = "-";
                public string Type => overhead ? "overhead" : "sweep";
                public string Plan => plan == 0 ? "outer" : plan == 1 ? "inner" : "evasion";
                public string Name => "armor-edge-" + Type + "-" + Plan;
                public string Detail =>
                    $"type={Type}; plan={Plan}; desiredLocal={desired:F3}; tellPlayerLocal={localAtPlateau:F3}; " +
                    $"swingPlayerLocal={localAtSwing:F3}; startPlayerLocal={localAtStart:F3}; realStickFrames={liveStickFrames}; approach={approach}; " +
                    $"impactPlayerLocal={localAtImpact:F3}; ending={outcome}; frames={frames}; attackFrame={firstFrame}; damageFrame={impactFrame}; " +
                    $"swordDamage={damage:F2}; damageEvents={damageEvents}; source={source}; activeMinGap={minimumActiveGap:F3}m; " +
                    $"measuredGapAtDamage={gapAtDamage:F3}m; visiblePreviousGap={observedGap:F3}m; " +
                    $"visualGripError={poseGap:F3}m; visualAxisError={poseAngle:F1}deg; steelCrownClearance={tellClearance:F3}m; " +
                    $"bladeVerticality={tellVerticality:F3}; shoulderShiftFromLegacyAnchor={shoulderShift:F3}m; God OFF";
            }

            struct ArmorBladeFrame
            {
                public Vector3 edge, tip, playerLow, playerHigh;
                public float radius;
            }

            static float ArmorSegmentDistance(Vector3 p, Vector3 q, Vector3 r, Vector3 s)
            {
                var a = q - p;
                var b = s - r;
                var offset = p - r;
                float aa = Vector3.Dot(a, a), bb = Vector3.Dot(b, b), ab = Vector3.Dot(a, b),
                      ar = Vector3.Dot(a, offset), br = Vector3.Dot(b, offset);
                float u, v;
                if (aa <= .000001f && bb <= .000001f) return Vector3.Distance(p, r);
                if (aa <= .000001f) { u = 0f; v = Mathf.Clamp01(br / bb); }
                else if (bb <= .000001f) { v = 0f; u = Mathf.Clamp01(-ar / aa); }
                else
                {
                    float d = aa * bb - ab * ab;
                    u = d > .000001f ? Mathf.Clamp01((ab * br - ar * bb) / d) : 0f;
                    v = (ab * u + br) / bb;
                    if (v < 0f) { v = 0f; u = Mathf.Clamp01(-ar / aa); }
                    else if (v > 1f) { v = 1f; u = Mathf.Clamp01((ab - ar) / aa); }
                }
                return Vector3.Distance(p + a * u, r + b * v);
            }

            static float ArmorBladeGap(ArmorBladeFrame f) =>
                ArmorSegmentDistance(f.edge, f.tip, f.playerLow, f.playerHigh) - f.radius;

            static float ArmorBladeSweptGap(ArmorBladeFrame before, ArmorBladeFrame current)
            {
                float best = Mathf.Min(ArmorBladeGap(before), ArmorBladeGap(current));
                // Interpolate the actual blade axes, not a sector centered on the actor.
                var oldBlade = before.tip - before.edge;
                var newBlade = current.tip - current.edge;
                for (int i = 1; i < 8; i++)
                {
                    float t = i / 8f;
                    var edge = Vector3.Lerp(before.edge, current.edge, t);
                    var tip = edge + Vector3.Slerp(oldBlade, newBlade, t);
                    var lo = Vector3.Lerp(before.playerLow, current.playerLow, t);
                    var hi = Vector3.Lerp(before.playerHigh, current.playerHigh, t);
                    best = Mathf.Min(best, ArmorSegmentDistance(edge, tip, lo, hi)
                                          - Mathf.Max(before.radius, current.radius));
                }
                return best;
            }

            static bool ArmorReadBlade(Transform root, Transform sword, Transform visual, CharacterController player,
                out ArmorBladeFrame f, out Vector3 grip, out float visibleGap)
            {
                f = default; grip = Vector3.zero; visibleGap = float.NaN;
                if (root == null || sword == null || visual == null || player == null || !player.enabled) return false;
                var axis = root.TransformVector(root.InverseTransformDirection(sword.forward));
                grip = sword.position - axis * .42f; // actual input to ModelPlaytestLink.AlignSword
                var height = Mathf.Max(0, player.height * .5f - player.radius);
                var scale = player.transform.lossyScale;
                f.playerLow = player.transform.TransformPoint(player.center - Vector3.up * height);
                f.playerHigh = player.transform.TransformPoint(player.center + Vector3.up * height);
                // Conservative: use the maximum authored blade half-width along its entire length, and capsule skin.
                // If this gives a positive gap (air), the actual blade cannot have intersected the player.
                f.radius = (player.radius + player.skinWidth) * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) + .060f;
                f.edge = grip + axis * (.133f * .91f);
                f.tip = grip + axis * (1.043f * .91f);
                // Reads the actual renderer-driving bone from the preceding late update. Same-frame proof is f above.
                var v1 = visual.TransformPoint(new Vector3(0f, .133f, 0f));
                var v2 = visual.TransformPoint(new Vector3(0f, 1.043f, 0f));
                visibleGap = ArmorSegmentDistance(v1, v2, f.playerLow, f.playerHigh) - f.radius;
                return true;
            }

            bool ArmorProbeMove(LivingArmor enemy, Vector3 localGoal) =>
                ArmorProbeDrive(enemy.transform.TransformPoint(localGoal));

            bool ArmorProbeDrive(Vector3 target)
            {
                target.y = P.Feet.y;
                var d = Flat(target - P.Feet);
                if (d.magnitude <= .055f) { StickL(Vector2.zero); return true; }
                int room = D.RoomIndexAt(P.Feet);
                if (room >= 0)
                {
                    var b = D.RoomFlatBounds(room);
                    if (target.x < b.min.x + .30f || target.x > b.max.x - .30f ||
                        target.z < b.min.z + .30f || target.z > b.max.z - .30f)
                    { StickL(Vector2.zero); return false; }
                }
                // Follow the same real Controller stick as existing fortress combat. No state or pose injection.
                SlimeSteer(d, Mathf.Clamp(d.magnitude * 2.8f, .16f, .92f));
                return true;
            }

            int ArmorProbeRoom(LivingArmor enemy)
            {
                int room = D.RoomIndexAt(P.Feet);
                return room >= 0 ? room : D.RoomIndexAt(enemy.transform.position);
            }

            bool ArmorProbeWithin(int room, Vector3 target, float margin)
            {
                if (room < 0) return false;
                var b = D.RoomFlatBounds(room);
                return target.x >= b.min.x + margin && target.x <= b.max.x - margin &&
                       target.z >= b.min.z + margin && target.z <= b.max.z - margin;
            }

            string ArmorProbeObstruction(LivingArmor enemy, Vector3 localGoal)
            {
                var target = enemy.transform.TransformPoint(localGoal);
                target.y = P.Feet.y;
                int room = ArmorProbeRoom(enemy);
                if (!ArmorProbeWithin(room, target, .30f))
                    return $"room margin; room={room}; goal={target:F3}; feet={P.Feet:F3}";
                if (Flat(target - P.Feet).magnitude > .09f && !ClearRouteSegment(P.Feet, target))
                    return $"solid path blocked; room={room}; goal={target:F3}; feet={P.Feet:F3}";
                return null;
            }

            bool TryArmorEvasionPosition(LivingArmor enemy, Vector3 start, out Vector3 chosen, out string why)
            {
                chosen = default;
                why = "";
                // Keep the intended real sidestep (>0.45m at the strike), but select a test
                // mark by today's room. Do not prescribe a mark inside a pillar or through a wall.
                var candidates = new[] { -.84f, 1f, -.72f, .84f, -1.02f, .72f };
                var depths = new[] { 1.22f, 1.35f, 1.12f };
                float best = float.PositiveInfinity;
                foreach (float x in candidates)
                {
                    if (Mathf.Sign(x) * (x - start.x) < .57f) continue;
                    foreach (float z in depths)
                    {
                        var local = new Vector3(x, 0f, z);
                        var blocked = ArmorProbeObstruction(enemy, local);
                        if (blocked != null)
                        {
                            if (string.IsNullOrEmpty(why)) why = blocked;
                            continue;
                        }
                        float cost = Flat(local - start).sqrMagnitude + Mathf.Abs(z - 1.22f) * .32f;
                        if (cost < best) { best = cost; chosen = local; }
                    }
                }
                return !float.IsPositiveInfinity(best);
            }

            bool ArmorProbeRallyPoint(LivingArmor enemy, out Vector3 chosen)
            {
                chosen = default;
                int room = ArmorProbeRoom(enemy);
                if (room < 0) return false;
                var origin = enemy.transform.position;
                var roomCenter = D.RoomFlatBounds(room).center;
                var inward = Flat(roomCenter - origin);
                if (inward.sqrMagnitude < .04f) inward = Flat(P.Feet - origin);
                if (inward.sqrMagnitude < .04f) inward = enemy.transform.forward;
                inward.Normalize();
                float best = float.PositiveInfinity;
                foreach (float yaw in FortressAngles)
                {
                    var dir = Quaternion.Euler(0f, yaw, 0f) * inward;
                    for (int i = 0; i < 3; i++)
                    {
                        var target = origin + dir * (2.65f + .40f * i);
                        target.y = P.Feet.y;
                        if (!ArmorProbeWithin(room, target, 1.05f) || !ClearRouteSegment(P.Feet, target)) continue;
                        float rank = Flat(target - roomCenter).sqrMagnitude + .25f * Flat(target - P.Feet).sqrMagnitude;
                        if (rank < best) { best = rank; chosen = target; }
                    }
                }
                return !float.IsPositiveInfinity(best);
            }

            static Vector3 ArmorProbePosition(bool overhead, int plan)
            {
                if (plan == 0) return new Vector3(0f, 0f, 1.62f);
                if (plan == 1) return overhead ? new Vector3(.35f, 0f, 1.04f) : new Vector3(.05f, 0f, 1.10f);
                return overhead ? new Vector3(-.84f, 0f, 1.22f) : new Vector3(0f, 0f, 2.14f);
            }

            IEnumerator ArmorBladeProbeTarget(LivingArmor enemy, float deadline)
            {
                var sword = enemy.transform.Find("Sword");
                var torso = enemy.transform.Find("Torso");
                var rig = enemy.GetComponentInChildren<global::ModelPlaytestBones>(true);
                var capsule = P.GetComponentInChildren<CharacterController>(true);
                if (sword == null || torso == null || rig == null || rig.Weapon == null || rig.Head == null || capsule == null)
                {
                    check("armor-visible-sword-binding", false, "Saved Sword, model weapon, Helmet, and player capsule are required.");
                    yield break;
                }
                check("armor-visible-sword-binding", true, $"target={enemy.Id}; model={rig.name}; weapon={rig.Weapon.name}; blade=0.121–0.949 m");
                var shoulder = rig.Limbs != null && rig.Limbs.Length > 3 ? rig.Limbs[3] : null;
                var counts = new int[2];
                ArmorBladeProbe probe = null;
                int attempts = 0;
                bool firstOver = false, firstSweep = false, overheadOuter = false, overheadEvasion = false;
                bool rallyAvailable = false;
                Vector3 rally = default;
                int spaceRetries = 0;
                int firstProbeFrame = Time.frameCount;
                while (FortressLive && enemy != null && !enemy.Dead && attempts < 14 &&
                       Time.frameCount - firstProbeFrame < 7200 &&
                       Time.realtimeSinceStartup < deadline && (counts[0] < 3 || counts[1] < 3))
                {
                    if (rallyAvailable && Flat(P.Feet - rally).magnitude <= .22f) rallyAvailable = false;
                    var state = enemy.State;
                    if (state == "Замах")
                    {
                        if (probe == null && enemy.StateAge < .35f)
                        {
                            string cue = enemy.Hunt().Text ?? "";
                            bool over = cue.StartsWith("Меч над шлемом", StringComparison.Ordinal);
                            bool sweep = cue.StartsWith("Меч у бедра", StringComparison.Ordinal);
                            if (over || sweep)
                            {
                                int key = over ? 0 : 1;
                                probe = new ArmorBladeProbe {
                                    overhead = over, plan = Mathf.Min(counts[key], 2), firstFrame = Time.frameCount,
                                    startDamage = P.Health.TotalDamage,
                                    windup = ArmorActualWindup?.GetValue(enemy) is float actual ? actual : (over ? .80f : .95f)
                                };
                                probe.desired = ArmorProbePosition(over, probe.plan);
                                probe.localAtStart = enemy.transform.InverseTransformPoint(P.Feet);
                                if (rallyAvailable)
                                {
                                    // Retreat may span an intervening sweep; do not abandon the
                                    // collision-checked rally just because a new tell appeared.
                                    probe.skipForSpace = true;
                                    probe.approach = "continuing real-stick rally to " + rally.ToString("F3");
                                }
                                else if ((over && probe.plan != 1 || !over && probe.plan == 2) && counts[key] < 3)
                                {
                                    string blocked;
                                    if (over && probe.plan == 2)
                                    {
                                        if (TryArmorEvasionPosition(enemy, probe.localAtStart, out var clear, out blocked))
                                        {
                                            probe.desired = clear;
                                            probe.approach = "capsule-clear lateral mark " + clear.ToString("F3");
                                            blocked = null;
                                        }
                                        else if (string.IsNullOrEmpty(blocked))
                                            blocked = "no reachable lateral mark with the required displacement";
                                    }
                                    else blocked = ArmorProbeObstruction(enemy, probe.desired);
                                    if (blocked != null)
                                    {
                                        probe.skipForSpace = true;
                                        probe.approach = blocked;
                                        rallyAvailable = ArmorProbeRallyPoint(enemy, out rally);
                                        spaceRetries++;
                                        Debug.Log($"[Armor Blade Audit] {probe.Name} setup not scored. {blocked}; " +
                                                  $"real-stick open-room rally={(rallyAvailable ? rally.ToString("F3") : "no clear rally")}");
                                    }
                                }
                                if (!probe.skipForSpace || !rallyAvailable) attempts++;
                            }
                        }
                        if (probe != null)
                        {
                            float age = enemy.StateAge;
                            if (ArmorReadBlade(enemy.transform, sword, rig.Weapon, capsule,
                                out var live, out var grip, out var prevVisibleGap))
                            {
                                probe.frames++;
                                float gap = probe.previousValid ? ArmorBladeSweptGap(probe.previous, live) : ArmorBladeGap(live);
                                if (age >= probe.windup - .018f)
                                {
                                    probe.minimumActiveGap = Mathf.Min(probe.minimumActiveGap, gap);
                                    if (!probe.swingPositionRecorded)
                                    {
                                        probe.swingPositionRecorded = true;
                                        probe.localAtSwing = enemy.transform.InverseTransformPoint(P.Feet);
                                    }
                                }
                                float delta = P.Health.TotalDamage - probe.startDamage;
                                if (delta > probe.damage + .001f)
                                {
                                    probe.source = P.Health.LastSource ?? "-";
                                    probe.damage = delta; probe.damageEvents++;
                                    if (probe.impactFrame == 0)
                                    {
                                        probe.impactFrame = Time.frameCount;
                                        probe.gapAtDamage = gap; probe.observedGap = prevVisibleGap;
                                        probe.localAtImpact = enemy.transform.InverseTransformPoint(P.Feet);
                                    }
                                }
                                probe.previous = live; probe.previousValid = true;
                                if (!probe.skipForSpace && !probe.shot && age >= probe.windup * .72f + .035f && age < probe.windup - .035f)
                                {
                                    probe.shot = true;
                                    probe.localAtPlateau = enemy.transform.InverseTransformPoint(P.Feet);
                                    probe.poseGap = Vector3.Distance(grip, rig.Weapon.position);
                                    probe.poseAngle = Vector3.Angle(sword.forward, rig.Weapon.up);
                                    var hardCrown = rig.Head.TransformPoint(new Vector3(0f, .494f, -.001f));
                                    var visibleTip = rig.Weapon.TransformPoint(new Vector3(0f, 1.043f, 0f));
                                    probe.tellClearance = Vector3.Dot(visibleTip - hardCrown, enemy.transform.up);
                                    probe.tellVerticality = Mathf.Abs(Vector3.Dot(rig.Weapon.up, enemy.transform.up));
                                    if (shoulder != null)
                                    {
                                        var neutral = new Vector3(.293f * .91f, 1.505f * .91f, 0f);
                                        var torsoShift = torso.localPosition - new Vector3(0f,.95f,0f);
                                        probe.shoulderShift = Vector3.Distance(enemy.transform.InverseTransformPoint(shoulder.position), neutral + torsoShift);
                                    }
                                    if (probe.overhead && !firstOver)
                                    { firstOver = true; Shot("armor-overhead-windup-blade-vs-helmet"); }
                                    if (!probe.overhead && !firstSweep)
                                    { firstSweep = true; Shot("armor-sweep-windup-blade-near-hip"); }
                                }
                            }
                            if (probe.skipForSpace)
                            {
                                if (rallyAvailable) ArmorProbeDrive(rally);
                                else FortressSteerFight(enemy, 2.12f);
                            }
                            else if (age < probe.windup - .045f) ArmorProbeMove(enemy, probe.desired);
                            else StickL(Vector2.zero);
                            if (frame.left.stick.sqrMagnitude > .0225f) probe.liveStickFrames++;
                            FortressHead(1.59f, enemy.transform.position + Vector3.up * (probe.overhead ? 1.52f : 1.34f));
                            FortressRestHammer(1.59f);
                            FortressSend(probe.Name + (probe.skipForSpace ? "-real-stick-space-retry" : "-real-sticks"));
                            yield return null;
                            continue;
                        }
                    }
                    else if (probe != null)
                    {
                        probe.outcome = state;
                        // The terminal strike tick can switch state in the same frame as the only damage.
                        // Do not mistake a final-tick hit for zero damage.
                        float tailDamage = P.Health.TotalDamage - probe.startDamage;
                        if (tailDamage > probe.damage + .001f)
                        {
                            probe.source = P.Health.LastSource ?? "-";
                            probe.damage = tailDamage; probe.damageEvents++;
                            if (probe.impactFrame == 0 &&
                                ArmorReadBlade(enemy.transform, sword, rig.Weapon, capsule,
                                    out var last, out _, out var visibleGap))
                            {
                                probe.impactFrame = Time.frameCount;
                                probe.gapAtDamage = probe.previousValid ? ArmorBladeSweptGap(probe.previous, last) : ArmorBladeGap(last);
                                probe.observedGap = visibleGap;
                                probe.localAtImpact = enemy.transform.InverseTransformPoint(P.Feet);
                                probe.minimumActiveGap = Mathf.Min(probe.minimumActiveGap, probe.gapAtDamage);
                            }
                        }
                        int k = probe.overhead ? 0 : 1;
                        bool completed = state == "Пауза" || state == "Меч застрял" || state == "Открыт после взмаха";
                        bool tracking = probe.shot && probe.frames >= 8 && probe.poseGap <= .025f && probe.poseAngle <= 2.5f;
                        bool hasActive = !float.IsPositiveInfinity(probe.minimumActiveGap);
                        bool tell = tracking && (probe.overhead ?
                            probe.tellVerticality >= .90f && probe.tellClearance >= .065f :
                            probe.tellVerticality <= .20f);
                        bool requestedOverhead = probe.overhead && probe.plan != 1;
                        var witness = requestedOverhead ? probe.localAtSwing : probe.localAtPlateau;
                        bool displaced = Flat(witness - probe.desired).magnitude > (requestedOverhead ? .14f : .26f) ||
                                         (requestedOverhead && !probe.swingPositionRecorded);
                        bool wrongSource = probe.damage > .001f && probe.source != "меч доспеха";
                        if (probe.skipForSpace)
                        {
                            Debug.Log($"[Armor Blade Audit] room setup only, not a hit or miss assertion. {probe.Detail}");
                        }
                        else if (!completed || !tracking || !hasActive || wrongSource || displaced)
                        {
                            check(probe.Name + "-incomplete", false,
                                $"{probe.Detail}; tracking={tracking}; actualWitnessDisplaced={displaced}; cancelled is not a miss");
                        }
                        else if (counts[k] < 3)
                        {
                            if (counts[k] == 0)
                                check("armor-blade-" + probe.Type + "-tell-geometry", tell, probe.Detail);
                            counts[k]++;
                            bool contactAtDamage = probe.damage <= .001f || (!float.IsNaN(probe.gapAtDamage) && probe.gapAtDamage <= .025f);
                            bool pass = probe.plan == 0 ? contactAtDamage :
                                probe.plan == 1 ? probe.damage > .001f && probe.damageEvents == 1 && contactAtDamage :
                                probe.damage <= .001f && state == (probe.overhead ? "Меч застрял" : "Открыт после взмаха");
                            float sideways = Mathf.Sign(probe.desired.x) * (witness.x - probe.localAtStart.x);
                            if (probe.overhead && probe.plan == 0)
                            {
                                pass = Mathf.Abs(witness.x) <= .11f && witness.z >= 1.49f && witness.z <= 1.75f &&
                                       probe.damage <= .001f && state == "Меч застрял" && probe.minimumActiveGap >= .065f;
                                overheadOuter = pass;
                            }
                            else if (probe.overhead && probe.plan == 2)
                            {
                                pass = pass && sideways >= .45f && probe.liveStickFrames >= 5 && probe.minimumActiveGap > .025f;
                                overheadEvasion = pass;
                            }
                            float backStep = witness.z - probe.localAtStart.z;
                            if (!probe.overhead && probe.plan == 2)
                            {
                                pass = pass && backStep >= .45f && probe.liveStickFrames >= 5 &&
                                    probe.minimumActiveGap > .025f;
                            }
                            check(probe.Name, pass, $"{probe.Detail}; signedSideStep={sideways:F3}m; measuredBackStep={backStep:F3}m");
                            if (probe.plan == 2 && pass) Shot("armor-" + probe.Type + "-completed-dodge-window");
                        }
                        probe = null;
                    }

                    FortressHead(1.59f, enemy.transform.position + Vector3.up * 1.45f);
                    FortressRestHammer(1.59f);
                    if (rallyAvailable) ArmorProbeDrive(rally);
                    else FortressSteerFight(enemy, 1.55f, front: state == "Спит");
                    FortressSend(rallyAvailable ? "armor-edge-real-stick-open-room-rally" : "armor-edge-approach-no-attacks-by-player");
                    yield return null;
                }

                check("armor-two-live-attacks-witnessed", firstOver && firstSweep && counts[0] == 3 && counts[1] == 3,
                    $"same target={enemy.Id}; overhead completed={counts[0]}/3; sweep completed={counts[1]}/3; " +
                    $"overhead tell rendered={firstOver}; sweep tell rendered={firstSweep}; no player damage injection or teleport");
                check("armor-overhead-two-positions-verified", overheadOuter && overheadEvasion,
                    $"same target={enemy.Id}; centered outer verified={overheadOuter}; measured stick sidestep verified={overheadEvasion}; " +
                    $"unscored blocked setup retries={spaceRetries}; all player movement via virtual sticks");
                StickL(Vector2.zero);
            }

            IEnumerator ArmorBladeAuditEntry()
            {
                if (!DebugOverlay.TestMode || Guide.God || D == null ||
                    !SaveSystem.VrLabProfileActive || !SaveSystem.VrLabProfileCheats)
                { check("armor-blade-audit-isolated", false, "Requires a fresh isolated lab profile, God OFF."); yield break; }

                yield return AssistedSetup(FixtureAction.GrantKit,0, "armor-edge-kit",
                    () => P.Has(ToolType.Hammer), () => "setup via menu: tool unlock only");
                if (!reached || !P.Has(ToolType.Hammer)) yield break;
                yield return AssistedSetup(FixtureAction.EnterFloor,3, "armor-edge-floor",
                    () => FortressLive, () => $"setup via menu: floor={D.Level}; God={Guide.God}");
                if (!reached || !FortressLive) yield break;

                Neutral();
                if (P.Tools.TryGetValue(ToolType.Hammer, out var hammer) && hammer.Home != null)
                {
                    RightHand(hammer.Home.position, true, grip: 0f);
                    yield return FortressFrames("armor-edge-hand-at-mount", 10);
                    RightHand(hammer.Home.position, true, grip: 1f);
                    yield return FortressFrames("armor-edge-real-hammer-grip", 9);
                    check("armor-edge-hammer-held-neutral", hammer.Holder == P.Right, "Hammer is carried, never swung in audit.");
                }

                int start = D.RoomIndexAt(P.Feet);
                var route = FortressRouteParents(start);
                if (route == null)
                { check("armor-edge-route", false, $"floor 3 room at feet unresolved: {start}"); yield break; }

                LivingArmor target = null;
                int targetRoom = -1;
                float best = float.PositiveInfinity;
                foreach (var m in MonsterRegistry.Alive)
                {
                    if (!(m is LivingArmor a) || m.Dead || !m.Initialized) continue;
                    int room = D.RoomIndexAt(m.transform.position);
                    int hops = SlimeHops(room, start, route);
                    if (hops < 0) continue;
                    float score = hops * 38f + Flat(m.transform.position - P.Feet).magnitude;
                    if (room == start && Rays.Blocked(P.HeadPos, m.Center, P.transform)) score += 12f;
                    if (score < best) { best = score; target = a; targetRoom = room; }
                }
                if (target == null)
                { check("armor-edge-route", false, "No live armor reachable in the normal fortress layout."); yield break; }

                yield return FortressWalkRooms(start, targetRoom, route);
                check("armor-edge-route", reached && FortressLive,
                    $"room={targetRoom}; target={target.Id}; all progress via real simulated controls");
                if (!reached || !FortressLive) yield break;
                // The physical attack remains on its original simulated timer. Give the
                // Editor wall clock headroom for a collision-checked rally and a third tell.
                yield return ArmorBladeProbeTarget(target, Time.realtimeSinceStartup + 215f);
            }
        }
    }
}
#endif
