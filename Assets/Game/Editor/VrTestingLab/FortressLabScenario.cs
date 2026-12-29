#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Podz.EditorLab
{
    // Runner extension: the developer menu only unlocks the kit / chooses the test floor.
    // Once there, all locomotion, hits, and grabs go through virtual XR inputs.
    public static partial class LabGameScenario
    {
        sealed partial class Runner
        {
            bool FortressLive => Steady && SaveSystem.VrLabProfileActive &&
                (SaveSystem.VrLabProfileCheats ? DebugOverlay.TestMode : ordinaryFullRoute && OrdinarySafe) &&
                !Guide.God && D != null && D.InDungeon && D.Level == 3 &&
                D.WorldRoot != null && !DTime.Paused && !DebugOverlay.VrMenuOpen;

            void FortressSend(string label) { frame.label = label; frame.frames = 1; send(frame); }

            IEnumerator FortressFrames(string label, int count)
            {
                for (int i = 0; i < count && FortressLive; i++) { FortressSend(label); yield return null; }
            }

            void FortressHead(float height, Vector3 target)
            {
                var h = frame.head; h.position.y = height; frame.head = h; SlimeLook(target);
            }

            void FortressHand(bool left, Vector3 palm, Quaternion rotation, float grip)
            {
                var h = left ? frame.left : frame.right;
                h.pose = VirtualVrInput.FromWorldPose(palm, rotation);
                h.grip = grip; h.trigger = 0f;
                if (left) frame.left = h; else frame.right = h;
            }

            void FortressRestHammer(float height)
            {
                // In facing space, rather than a world-relative teleport of the attached tool.
                var head = frame.head.rotation;
                var forward = Flat(head * Vector3.forward).normalized;
                if (forward.sqrMagnitude < .01f) forward = Vector3.forward;
                var right = Vector3.Cross(Vector3.up, forward);
                var h = frame.right;
                h.pose = new VrPose(Vector3.up * (height - .32f) + right * .31f + forward * .10f,
                    Quaternion.LookRotation(right, Vector3.up));
                h.grip = 1f; h.trigger = 0f; frame.right = h;
            }

            static Collider FortressZone(Monster creature, Zone zone)
            {
                if (creature == null) return null;
                foreach (var hit in creature.GetComponentsInChildren<HitZone>())
                    if (hit.Owner == creature && hit.Zone == zone && hit.TryGetComponent<Collider>(out var box) &&
                        box.enabled && box.gameObject.activeInHierarchy) return box;
                return null;
            }

            static bool FortressEdge(FloorLayout layout, int a, int b, Transform world)
            {
                Vector2Int x = layout.Cells[a], y = layout.Cells[b];
                if (Mathf.Abs(x.x - y.x) + Mathf.Abs(x.y - y.y) != 1) return false;
                return world.Find($"Corridor_{x.x}{x.y}_{y.x}{y.y}") != null ||
                       world.Find($"Corridor_{y.x}{y.y}_{x.x}{x.y}") != null;
            }

            int[] FortressRouteParents(int start)
            {
                var layout = D.Layout;
                if (layout == null || layout.Rooms.Count != layout.Cells.Count ||
                    start < 0 || start >= layout.Rooms.Count) return null;
                var parents = new int[layout.Rooms.Count];
                for (int i = 0; i < parents.Length; ++i) parents[i] = -1;
                parents[start] = start;
                var queue = new Queue<int>(); queue.Enqueue(start);
                while (queue.Count > 0)
                {
                    int here = queue.Dequeue();
                    for (int i = 0; i < parents.Length; ++i)
                    {
                        if (parents[i] >= 0 || i == layout.Stairs || !FortressEdge(layout, here, i, D.WorldRoot)) continue;
                        parents[i] = here; queue.Enqueue(i);
                    }
                }
                return parents;
            }

            IEnumerator FortressWalkRooms(int start, int end, int[] parents)
            {
                reached = false;
                if (!FortressLive || parents == null || end < 0 || end >= parents.Length || parents[end] < 0) yield break;
                var route = new Stack<int>();
                for (int i = end; i != start; i = parents[i]) route.Push(i);
                int room = start;
                while (route.Count > 0 && FortressLive)
                {
                    int next = route.Pop();
                    var a = D.RoomFlatBounds(room); var b = D.RoomFlatBounds(next);
                    var dir = Flat(b.center - a.center).normalized;
                    bool horizontal = Mathf.Abs(dir.x) > .5f;
                    var mouth = a.center + dir * ((horizontal ? a.extents.x : a.extents.z) - .70f);
                    var entrance = b.center - dir * ((horizontal ? b.extents.x : b.extents.z) - .85f);
                    FortressHead(1.59f, entrance + Vector3.up * 1.36f);
                    FortressRestHammer(1.59f);
                    yield return RouteLeg(mouth, $"fortress-room-{room}-mouth", room);
                    if (!reached || !FortressLive) yield break;
                    yield return Walk(entrance, $"fortress-real-corridor-{room}-to-{next}", .24f, 12f);
                    if (!reached || !FortressLive) yield break;
                    room = next;
                }
                reached = FortressLive && D.RoomIndexAt(P.Feet) == end;
            }

            sealed class FortressProof
            {
                public bool tap, windup, missed, reachedWindow, gripped;
                public int swings, accepted, acceptedStrokes, reward, contacts;
                // The native counter is authoritative even when a hit occurs during
                // real locomotion/rest pose instead of a scripted swing coroutine.
                public int nativeBaseline = -1, nativeFinal = -1;
                public string nativeCaptureState = "-";
                public bool NativeThreeContacts => nativeBaseline == 0 && nativeFinal >= 3 && reachedWindow &&
                    (nativeCaptureState == "На колене" || nativeCaptureState == "Треснул");
                public float tapSpeed, maxSpeed, motionMax, damage, pull, swordHp;
                public string state = "-", decision = "-";
                public DeathReason? defeat;
                public Vector3 drop;
                public string Detail =>
                    $"state={state}; decision={decision}; tap={tap}; tap-speed={tapSpeed:F2}; " +
                    $"sword-windup={windup}; sword-missed={missed}; attempted-swings={swings}; " +
                    $"scripted-swing-hits={accepted}; separate-accepted-scripted-swings={acceptedStrokes}; monitored-contacts={contacts}; " +
                    $"native-Hits={nativeBaseline}->{nativeFinal}; state-at-capture={nativeCaptureState}; native-three={NativeThreeContacts}; " + $"max-contact={maxSpeed:F2} m/s; max-tip-motion={motionMax:F2} m/s; " +
                    $"grab-window={reachedWindow}; Left Grip owner={gripped}; hand delta={pull:F2} m; " +
                    $"defeat={defeat}; fresh physical loot={reward}; damage-taken={damage:F1}; God OFF";
            }

            // Aim from the actual BoxCollider and use the same production swept hammer as a headset.
            // A tap is a .33 m/s downward stroke. A hit is a separate 3.65 m/s stroke.
            IEnumerator FortressSwing(Monster target, Collider zone, Tool hammer, bool vertical, bool tap,
                Func<bool> finished, FortressProof proof, float deadline)
            {
                if (zone == null || !zone.enabled) yield break;
                var begun = Time.time;
                var from = P.Right.transform.position;
                var oldRot = P.Right.transform.rotation;
                var localTip = hammer.transform.InverseTransformPoint(hammer.Tip.position);
                float travelled = 0f;
                int prep = 8, settled = 12;
                float stand = vertical ? 1.12f : 1.58f;
                float reset = tap ? .205f : .335f;
                float speed = tap ? .33f : 3.65f;
                float stop = tap ? reset - .021f : reset + .065f;
                void Observe()
                {
                    if (hammer != null && hammer.Holder == P.Right)
                        proof.motionMax = Mathf.Max(proof.motionMax, hammer.TipVelocity.magnitude);
                    var latest = Tool.LastHit;
                    if (Tool.LastHitTime >= begun && latest.Tool == hammer &&
                        latest.Collider != null && latest.Collider.TryGetComponent<HitZone>(out var hit) &&
                        hit.Owner == target && (target is Mimic ? hit.Zone == Zone.Lid : hit.Zone == Zone.Body || hit.Zone == Zone.Head))
                    {
                        proof.contacts++;
                        proof.maxSpeed = Mathf.Max(proof.maxSpeed, latest.Speed);
                        if (tap && target.LastHuntDecision == "mimic-revealed") proof.tapSpeed = latest.Speed;
                        begun = Tool.LastHitTime + .00001f;
                    }
                }
                StickL(Vector2.zero);
                if (vertical)
                {
                    // The production VR hammer sweeps its two physical caps, not the
                    // centre of the head. For a downward tap align +right with down.
                    var b = zone.bounds;
                    var roof = new Vector3(b.center.x, b.max.y, b.center.z);
                    if (zone is MeshCollider) roof = zone.ClosestPoint(roof + Vector3.up * .40f);
                    var ahead = Flat(roof - P.Feet).normalized;
                    if (ahead.sqrMagnitude < .1f) yield break;
                    var aim = Quaternion.LookRotation(ahead, Vector3.Cross(ahead, Vector3.down));
                    var capLocal = localTip + Vector3.right * .103f;
                    var safePalm = roof + Vector3.up * reset - aim * capLocal;
                    Vector3 RoofOffset()
                    {
                        if (!ordinaryFullRoute || zone == null) return Vector3.zero;
                        var live = zone.bounds;
                        var current = new Vector3(live.center.x, live.max.y, live.center.z);
                        if (zone is MeshCollider) current = zone.ClosestPoint(current + Vector3.up * .40f);
                        return current - roof;
                    }
                    float high = Mathf.Max(from.y, roof.y + .25f + capLocal.magnitude);
                    var lifted = new Vector3(from.x, high, from.z);
                    var horizontal = new Vector3(safePalm.x, high, safePalm.z);
                    var palm = from;
                    var rotation = oldRot;
                    bool Valid() => FortressLive && target != null && !target.Dead && zone != null &&
                        zone.enabled && hammer.Holder == P.Right && !finished() && Time.realtimeSinceStartup < deadline;
                    // Lift both caps clear, roll outside the roof, align and settle.
                    for (int step = 0; step < 4 && Valid(); step++)
                    {
                        Vector3 goal = step < 2 ? lifted : step == 2 ? horizontal : safePalm;
                        Quaternion goalRot = step == 0 ? oldRot : aim;
                        for (int j = 0; j < 180 && Valid() &&
                            (Vector3.Distance(palm, goal) > .004f || Quaternion.Angle(rotation, goalRot) > .5f); j++)
                        {
                            float dt = Mathf.Clamp(Time.deltaTime, .005f, .033f);
                            palm = Vector3.MoveTowards(palm, goal + (step >= 2 ? RoofOffset() : Vector3.zero), .95f * dt);
                            rotation = Quaternion.RotateTowards(rotation, goalRot, 360f * dt);
                            if (Vector3.Distance(palm, P.HeadPos - Vector3.up * .23f) > 1.035f) yield break;
                            FortressHead(stand, roof);
                            FortressHand(false, palm, rotation, 1f);
                            FortressSend("mimic-clear-lift-roll-align");
                            yield return null; Observe();
                        }
                    }
                    if (!Valid()) yield break;
                    float settleStart = Time.time;
                    while (Valid() && Time.time - settleStart < .18f)
                    {
                        FortressHand(false, safePalm + RoofOffset(), aim, 1f);
                        FortressSend("mimic-cap-settle-above-roof");
                        yield return null; Observe();
                    }
                    if (!Valid() || Vector3.Dot(hammer.transform.right, Vector3.down) < .95f ||
                        hammer.TipVelocity.magnitude > .12f) yield break;
                    float depth = 0, goalDepth = tap ? reset - .021f : reset + .065f;
                    while (Valid() && depth < goalDepth)
                    {
                        depth = Mathf.Min(goalDepth, depth + speed * Mathf.Clamp(Time.deltaTime, .005f, .033f));
                        FortressHand(false, safePalm + RoofOffset() + Vector3.down * depth, aim, 1f);
                        FortressSend(tap ? "mimic-real-cap-tap-.33mps" : "mimic-real-cap-strike-3.65mps");
                        yield return null; Observe();
                    }
                    for (int j = 0; j < 3 && Valid(); j++)
                    {
                        FortressSend("mimic-await-native-cap-contact");
                        yield return null; Observe();
                    }
                    yield break;
                }
                for (int i = 1; i < 145 && FortressLive && Time.realtimeSinceStartup < deadline; i++)
                {
                    if (target == null || target.Dead || zone == null || !zone.enabled || hammer.Holder != P.Right || finished()) yield break;
                    var shape = zone.bounds;
                    var center = shape.center;
                    var ahead = Flat(center - P.Feet);
                    if (ahead.sqrMagnitude < .045f) yield break;
                    ahead.Normalize();
                    var aim = Quaternion.LookRotation(ahead, Vector3.up);
                    Vector3 strikeDir = vertical ? Vector3.down : ahead;
                    if (vertical)
                    {
                        center.y = shape.max.y;
                        if(zone is MeshCollider)
                            center=zone.ClosestPoint(center+Vector3.up*.40f);
                    }
                    else
                    {
                        // Draw the impact away from the living armor's left-side shield.
                        center += target.transform.right * .095f;
                        // ClosestPoint to a point on the outside along this strike line.
                        center = zone.ClosestPoint(center - ahead * .8f);
                    }
                    if (i > prep + settled)
                        travelled = Mathf.Min(stop, travelled + speed * Mathf.Clamp(Time.deltaTime, .005f, .033f));
                    var palmTarget = center - strikeDir * (reset - travelled) - aim * localTip;
                    float t = Mathf.Clamp01(i / (float)prep);
                    var palm = Vector3.Lerp(from, palmTarget, t);
                    var handRotation = Quaternion.Slerp(oldRot, aim, t);
                    if (Vector3.Distance(palm, P.HeadPos - Vector3.up * .23f) > 1.035f) yield break;
                    FortressHead(stand, center);
                    FortressHand(false, palm, handRotation, 1f);
                    FortressSend(i <= prep + settled ? "fortress-hammer-reset-off-target" :
                        tap ? "mimic-light-downward-tap-.33mps" : "fortress-separate-fast-hammer-sweep");
                    yield return null;

                    Observe();
                    if (finished()) yield break;
                    if (travelled >= stop)
                    {
                        // This coroutine resumes before Tool.LateUpdate. The last queued
                        // controller pose must reach production physics before counting its hit.
                        // Keeping the terminal pose adds no follow-up physical swing.
                        for (int settle = 0; settle < 3 && FortressLive; settle++)
                        {
                            FortressSend("fortress-await-hammer-late-update");
                            yield return null;
                            Observe();
                            if (finished()) yield break;
                        }
                        yield break;
                    }
                }
            }

            bool FortressSteerFight(Monster creature, float radius, bool front = false)
            {
                var pos = creature.transform.position;
                var outwards = Flat(P.Feet - pos);
                var direction = outwards.sqrMagnitude > .025f ? outwards.normalized : -Flat(P.HeadForward).normalized;
                if (front) direction = Flat(creature.transform.forward).normalized;
                var here = D.RoomIndexAt(P.Feet);
                var bounds = D.RoomFlatBounds(here >= 0 ? here : D.RoomIndexAt(pos) >= 0 ? D.RoomIndexAt(pos) : D.Layout.Start);
                var angles = FortressAngles;
                for (int i = 0; i < angles.Length; i++)
                {
                    var v = pos + Quaternion.Euler(0, angles[i], 0) * direction * radius;
                    v.y = P.Feet.y;
                    if (v.x < bounds.min.x + .33f || v.x > bounds.max.x - .33f ||
                        v.z < bounds.min.z + .33f || v.z > bounds.max.z - .33f ||
                        !ClearRouteSegment(P.Feet, v)) continue;
                    var d = Flat(v - P.Feet);
                    if (d.magnitude < .085f) { StickL(Vector2.zero); return true; }
                    SlimeSteer(d, Mathf.Clamp(d.magnitude * 2.4f, .20f, .96f));
                    return true;
                }
                StickL(Vector2.zero); return false;
            }

            static readonly float[] FortressAngles = { 0f, 28f, -28f, 57f, -57f, 86f, -86f, 122f, -122f, 180f };

            IEnumerator FortressGrabFinish(Monster target, bool mimic, FortressProof proof, float deadline)
            {
                var wish = mimic ? "Треснул" : "На колене";
                float height = mimic ? 1.03f : 1.58f;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    MonsterGrabPoint grip = null;
                    Vector3 point = default;
                    bool reachVerified = false;
                    while (FortressLive && target != null && !target.Dead && target.State == wish &&
                        Time.realtimeSinceStartup < deadline)
                    {
                        FortressHead(height, target.Center);
                        FortressRestHammer(height);
                        var highlighted = target.Hunt().Target;
                        if (highlighted != null && highlighted.TryGetComponent<MonsterGrabPoint>(out var exact) && exact.Active)
                            grip = exact;
                        else
                            foreach (var candidate in target.GetComponentsInChildren<MonsterGrabPoint>())
                                if (candidate.Owner == target && candidate.Active) { grip = candidate; break; }
                        if (grip == null) { StickL(Vector2.zero); FortressSend("fortress-natural-capture-window"); yield return null; continue; }

                        point = grip.transform.position;
                        if (grip.TryGetComponent<Collider>(out var col)) point = col.bounds.center;
                        var shoulder = new Vector3(P.Feet.x, P.Feet.y + height - .21f, P.Feet.z);
                        if (Vector3.Distance(shoulder, point) < .82f &&
                            !Rays.Blocked(P.HeadPos, point, P.transform)) { reachVerified = true; break; }
                        FortressSteerFight(target, mimic ? .64f : .67f);
                        FortressSend("fortress-approach-active-grip");
                        yield return null;
                    }
                    if (!reachVerified || !FortressLive || grip == null || !grip.Active || target == null || target.State != wish || target.Dead)
                        yield break;
                    proof.reachedWindow = true;
                    StickL(Vector2.zero);
                    var rot = Quaternion.LookRotation(P.HeadForward, Vector3.up);
                    FortressHand(true, point, rot, 0f);
                    yield return FortressFrames("fortress-free-left-hand-at-capture-point", 6);
                    if (!FortressLive || target == null || target.State != wish || !grip.Active) yield break;
                    FortressHand(true, point, rot, 1f);
                    yield return FortressFrames("fortress-physical-left-grip", 4);
                    if (grip == null || !grip.Held || !ReferenceEquals(P.Left.Held, grip))
                    {
                        FortressHand(true, point, rot, 0f);
                        yield return FortressFrames("fortress-release-unregistered-grip", 4);
                        continue;
                    }
                    proof.gripped = true;
                    Shot(mimic ? "mimic-left-hand-on-exposed-leg" : "armor-left-hand-on-open-helmet");
                    var start = P.Left.transform.position;
                    var outward = mimic ? Flat(grip.transform.position - target.Center).normalized : Vector3.up;
                    if (outward.sqrMagnitude < .01f) yield break;
                    for (int i = 1; i <= 12 && FortressLive && target != null && !target.Dead; i++)
                    {
                        float distance = .29f * i / 12f;
                        var next = start + outward * distance;
                        if (Vector3.Distance(next, P.HeadPos - Vector3.up * .22f) > 1.03f) yield break;
                        proof.pull = distance;
                        FortressHand(true, next, rot, 1f);
                        FortressSend(mimic ? "mimic-left-hand-pull-away-from-body" : "armor-left-hand-lift-at-least-20cm");
                        yield return null;
                    }
                    yield break;
                }
            }

            static int FortressHits(Monster creature) =>
                creature is Mimic mimic ? mimic.Hits : creature is LivingArmor armor ? armor.Hits : -1;

            IEnumerator FortressFight(Monster enemy, bool mimic, Tool hammer, FortressProof proof, float deadline)
            {
                var reward = mimic ? ItemId.MimicMeat : ItemId.ShellfishMeat;
                var previously = new HashSet<DungeonLoot>();
                foreach (var x in DungeonLoot.All) if (x != null && x.Id == reward) previously.Add(x);
                float damageAtStart = P.Health.TotalDamage;
                int id = enemy.Id;
                void Died(Monster who, DeathReason why)
                {
                    if (who == null || who.Id != id) return;
                    proof.defeat = why;
                    proof.state = who.State;
                    proof.nativeFinal = FortressHits(who);
                    proof.nativeCaptureState = who.State;
                    foreach (var drop in DungeonLoot.All)
                    {
                        if (drop == null || drop.Id != reward || drop.Amount < 1 || previously.Contains(drop) ||
                            D.WorldRoot == null || !drop.transform.IsChildOf(D.WorldRoot)) continue;
                        proof.reward += drop.Amount; proof.drop = drop.transform.position;
                    }
                }

                float nextSwingAt = Time.time;
                GameEvents.MonsterDied += Died;
                try
                {
                    while (FortressLive && enemy != null && !enemy.Dead && hammer.Holder == P.Right &&
                        Time.realtimeSinceStartup < deadline && proof.swings < 14)
                    {
                        if(ordinaryFullRoute&&Elixirs.Count>0&&P.Health.HP<=70f)
                        {yield return OrdinaryUseCarriedElixir("ordinary-fight-heal");if(!FortressLive)break;}
                        var state = enemy.State;
                        bool swordExposed = state == "Меч застрял" || state == "Открыт после взмаха";
                        if (!mimic && state == "Замах" && proof.state != state)
                        {
                            proof.windup = true;
                            proof.swordHp = P.Health.HP;
                        }
                        if (!mimic && swordExposed && proof.state == "Замах" && P.Health.HP >= proof.swordHp - .001f)
                            proof.missed = true;

                        proof.state = state; proof.decision = enemy.LastHuntDecision ?? "-";
                        if (state == (mimic ? "Треснул" : "На колене"))
                        {
                            proof.reachedWindow = true;
                            yield return FortressGrabFinish(enemy, mimic, proof, deadline);
                            if (proof.defeat == DeathReason.Captured || !FortressLive) break;
                            // Failed to grip this opening: keep observing only until the actual state changes.
                            if (enemy != null && enemy.State == state)
                            {
                                StickL(Vector2.zero);
                                FortressSend("fortress-capture-window-unscored");
                                yield return null;
                                continue;
                            }
                        }

                        if (enemy == null || enemy.Dead) break;
                        bool tap = mimic && state == "Маскировка";
                        var zone = FortressZone(enemy, mimic ? Zone.Lid : Zone.Body);
                        var position = zone != null ? zone.bounds.center : enemy.Center;
                        float dist = Flat(position - P.Feet).magnitude;
                        float h = mimic ? 1.12f : 1.58f;
                        FortressHead(h, position);
                        bool rear = !mimic && enemy.transform.InverseTransformPoint(P.Feet).z < -.18f;
                        bool allowed = mimic ? state != "Треснул" && (!ordinaryFullRoute || state != "Замах" && state != "Готовится") && (state != "Замах" || enemy.StateAge >= .48f) :
                            (state == "Меч застрял" && enemy.StateAge < 2.45f || state == "Открыт после взмаха" && enemy.StateAge < .95f) || rear && state != "На колене" && state != "Замах";
                        if (zone != null && allowed && dist >= .54f && dist <= 1.15f &&
                            Time.time >= nextSwingAt && !Rays.Blocked(P.HeadPos, position, P.transform))
                        {
                            int before = FortressHits(enemy);
                            proof.swings++;
                            yield return FortressSwing(enemy, zone, hammer, mimic, tap,
                                () => enemy == null || enemy.Dead || FortressHits(enemy) > before ||
                                      tap && enemy.State != "Маскировка" ||
                                      !mimic && !rear && enemy.State != "Меч застрял" && enemy.State != "Открыт после взмаха",
                                proof, deadline);
                            if (enemy == null || enemy.Dead) break;
                            int after = FortressHits(enemy);
                            proof.accepted += Mathf.Max(0, after - before);
                            if (after > before) proof.acceptedStrokes++;
                            proof.decision = enemy.LastHuntDecision ?? "-";
                            if (tap && proof.decision == "mimic-revealed" && enemy.State != "Маскировка" &&
                                proof.tapSpeed >= .15f && proof.tapSpeed < .5f)
                            {
                                proof.tap = true;
                                Shot("mimic-revealed-by-gentle-hammer");
                            }
                            if (after > before)
                                Shot(mimic ? $"mimic-hammer-hit-{after}" : $"armor-hammer-hit-{after}");
                            nextSwingAt = Time.time + .045f; // retraction and settling already clear the .25 s game cooldown
                            continue;
                        }

                        // Wait out the telegraph or simply use the enemy's rear during a real opening.
                        if (state == "Замах" && !mimic)
                            FortressSteerFight(enemy, 2.28f);
                        else if (mimic && (state == "Замах" && (ordinaryFullRoute || enemy.StateAge < .48f) || ordinaryFullRoute && state == "Готовится"))
                            FortressSteerFight(enemy, ordinaryFullRoute ? 1.72f : 1.42f);
                        else if (!mimic && state == "Спит" && !rear)
                            FortressSteerFight(enemy, 1.75f, front: true);
                        else
                            FortressSteerFight(enemy, mimic ? .84f : .93f);
                        FortressRestHammer(h);
                        FortressSend(state == "Замах" ? "fortress-read-telegraph-and-dodge" : "fortress-real-combat-footwork");
                        yield return null;
                    }
                }
                finally
                {
                    GameEvents.MonsterDied -= Died;
                    if (P != null && P.Health != null) proof.damage = P.Health.TotalDamage - damageAtStart;
                }
                StickL(Vector2.zero);
            }

            IEnumerator Fortress(bool mimic)
            {
                string subject = mimic ? "mimic" : "living-armor";
                if (!DebugOverlay.TestMode || Guide.God || D == null ||
                    !SaveSystem.VrLabProfileActive || !SaveSystem.VrLabProfileCheats)
                { check(subject + "-isolated-profile", false, "requires a fresh isolated cheats profile and God OFF"); yield break; }

                yield return AssistedSetup(FixtureAction.GrantKit,0, subject + "-issue-kit",
                    () => P.Has(ToolType.Hammer), () => "only setup: hammer unlocked by isolated Editor fixture");
                if (!reached || !P.Has(ToolType.Hammer)) yield break;
                yield return AssistedSetup(FixtureAction.EnterFloor,3, subject + "-enter-fortress",
                    () => FortressLive, () => $"floor={D.Level}; only setup: menu selects floor 3; god={Guide.God}");
                if (!reached || !FortressLive) yield break;

                Neutral();
                if (!P.Tools.TryGetValue(ToolType.Hammer, out var hammer) || hammer.Home == null || hammer.Tip == null)
                { check(subject + "-hammer-grip", false, "missing hammer rig"); yield break; }
                RightHand(hammer.Home.position, true, grip: 0f);
                yield return FortressFrames("fortress-hand-at-hammer-mount", 10);
                RightHand(hammer.Home.position, true, grip: 1f);
                yield return FortressFrames("fortress-real-right-grip-on-hammer", 9);
                bool held = hammer.Holder == P.Right && ReferenceEquals(P.Right.Held, hammer);
                check(subject + "-hammer-grip", held, "Right Grip on actual holster; no programmatic Grab");
                if (!held) { Shot(subject + "-no-hammer-grip"); yield break; }
                FortressRestHammer(1.59f);

                var wantKind = mimic ? MonsterKind.Mimic : MonsterKind.Armor;
                var attempted = new HashSet<int>();
                float totalUntil = Time.realtimeSinceStartup + (mimic ? 90f : 64f);
                var failures = new List<string>();
                string detail = "No eligible monster reachable through the generated corridors.";
                for (int attempt = 1; attempt <= 2 && FortressLive && Time.realtimeSinceStartup < totalUntil; attempt++)
                {
                    int start = D.RoomIndexAt(P.Feet);
                    var parents = FortressRouteParents(start);
                    if (parents == null) break;
                    Monster enemy = null;
                    int room = -1;
                    float rank = float.PositiveInfinity;
                    foreach (var m in MonsterRegistry.Alive)
                    {
                        if (m == null || m.Dead || !m.Initialized || m.Kind != wantKind || attempted.Contains(m.Id) ||
                            FortressZone(m, mimic ? Zone.Lid : Zone.Body) == null) continue;
                        int r = D.RoomIndexAt(m.transform.position);
                        int hops = SlimeHops(r, start, parents);
                        if (hops < 0) continue;
                        float score = hops * 38f + Flat(m.transform.position - P.Feet).magnitude;
                        if (!mimic && r == start && Rays.Blocked(P.HeadPos, m.Center, P.transform)) score += 12f;
                        if (score >= rank) continue;
                        enemy = m; room = r; rank = score;
                    }
                    if (enemy == null) break;
                    int id = enemy.Id; attempted.Add(id);
                    var proof = new FortressProof { nativeBaseline = FortressHits(enemy) };
                    yield return FortressWalkRooms(start, room, parents);
                    if (!reached || enemy == null || enemy.Dead)
                    {
                        detail = $"attempt={attempt}; target={id}; destination={room}; did not reach actual target room; feet={P.Feet}";
                        failures.Add(detail); Shot(subject + "-route-blocked-" + attempt); continue;
                    }

                    yield return FortressFight(enemy, mimic, hammer, proof, Mathf.Min(totalUntil, Time.realtimeSinceStartup + (mimic ? 44f : 29f)));
                    detail = $"attempt={attempt}; target={id}; room={room}; {proof.Detail}";
                    bool verifiedStrikes = proof.NativeThreeContacts;
                    if (proof.defeat == DeathReason.Captured && proof.gripped && proof.reward > 0)
                    {
                        if (mimic) check("mimic-gentle-reveal", proof.tap, detail);
                        else if (proof.missed) check("living-armor-sword-dodge-observed", true,
                            "Observed natural windup, evaded with stick, no HP loss on swing.");
                        check(subject + "-three-hammer-hits", verifiedStrikes, detail);
                        check(subject + "-grip-capture-fresh-loot", true, detail);
                        for (int i = 0; i < 10 && FortressLive; ++i)
                        { SlimeLook(proof.drop); FortressSend(subject + "-look-at-fresh-drop"); yield return null; }
                        Shot(subject + "-captured-fresh-physical-loot");
                        yield return FortressFrames(subject + "-capture-render", 12);
                        yield break;
                    }

                    failures.Add(detail);
                    if (mimic && proof.tap) check("mimic-gentle-reveal", true, detail);
                    if (!mimic && proof.missed) check("living-armor-sword-dodge-observed", true, detail);
                    if (verifiedStrikes) check(subject + "-three-hammer-hits", true, detail);
                    Shot(subject + "-unscored-attempt-" + attempt);
                    // A positive capture by a different path is not a failure of physics.
                    if (proof.defeat == DeathReason.Captured) break;
                }
                check(subject + "-grip-capture-fresh-loot", false, failures.Count == 0 ? detail : string.Join(" | ", failures));
                yield return FortressFrames(subject + "-failure-evidence", 8);
            }
        }
    }
}
#endif
