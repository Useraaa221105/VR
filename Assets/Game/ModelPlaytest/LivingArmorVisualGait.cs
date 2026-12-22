using System;
using UnityEngine;

namespace Podz
{
    // Render-only overlay for the approved armoured model. No root-motion, physics changes,
    // Animator, per-frame allocations or changes to the living armour combat state machine.
    internal sealed class LivingArmorVisualGait
    {
        const float Duty = .60f; // 60% stance per foot; right is exactly half a cycle later.
        const float Clearance = .003f;
        const float TurnTravelPerDegree = .0035f;
        const float MaxPhaseStep = .095f; // cannot skip the .10 cycle of double support
        readonly LivingArmor owner;
        readonly Transform root;
        readonly Leg left, right;
        readonly RaycastHit[] groundHits = new RaycastHit[12];
        int lastFrame;
        float phase, gaitWeight;
        bool ready, audioPrepared;
        int checkedTouchdownFrame = -1;
        Leg touchdownLeg;
        Vector3 lastPosition, velocity;
        Quaternion lastRotation;

        internal int LastTouchdownFrame { get; private set; } = -1;
        internal Vector3 LastTouchdown { get; private set; }

        sealed class Leg
        {
            internal readonly Transform hip, knee, ankle;
            internal readonly Vector3 hipRest, sole, heel, toe;
            internal readonly Quaternion hipBasis, kneeLocal, ankleLocal;
            internal readonly float upper, lower, toeYaw, scale;
            internal Vector3 plant, swingStart, swingGoal, ankleTarget;
            internal Quaternion plantYaw, fromYaw, goalYaw, ankleRotation;
            internal float heelSettle;
            internal bool swing;

            internal Leg(Transform root, Transform thigh, Transform foot, float toeOut)
            {
                if (thigh == null || foot == null || foot.parent == null || foot.parent.parent != thigh)
                    throw new InvalidOperationException("Armour gait: missing articulated thigh / knee / ankle.");
                hip = thigh; knee = foot.parent; ankle = foot; toeYaw = toeOut;
                hipRest = root.InverseTransformPoint(hip.position);
                hipBasis = Quaternion.Inverse(root.rotation) * hip.rotation;
                kneeLocal = knee.localRotation; ankleLocal = ankle.localRotation;
                upper = Vector3.Distance(hip.position, knee.position);
                lower = Vector3.Distance(knee.position, ankle.position);
                scale = ankle.lossyScale.x;
                if (upper < .1f || lower < .1f || scale < .1f)
                    throw new InvalidOperationException("Armour gait: invalid leg lengths.");
                var min = Vector3.one * float.PositiveInfinity;
                var max = Vector3.one * float.NegativeInfinity;
                foreach (var filter in ankle.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter.sharedMesh == null) continue;
                    Bounds bounds = filter.sharedMesh.bounds;
                    Matrix4x4 toFoot = ankle.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    for (int i = 0; i < 8; i++)
                    {
                        Vector3 e = bounds.extents;
                        var p = toFoot.MultiplyPoint3x4(bounds.center + new Vector3(
                            (i & 1) == 0 ? -e.x : e.x, (i & 2) == 0 ? -e.y : e.y, (i & 4) == 0 ? -e.z : e.z));
                        min = Vector3.Min(min, p);
                        max = Vector3.Max(max, p);
                    }
                }
                if (float.IsInfinity(min.y)) throw new InvalidOperationException("Armour gait: sole render mesh was not retained.");
                // Contacts along the underside of the actual retained sabaton. The rounded
                // toe caps remain cosmetic; this pair supplies ankle roll, not a collider.
                heel = new Vector3(0f, min.y, min.z + .015f);
                toe = new Vector3(0f, min.y, max.z - .020f);
                sole = (heel + toe) * .5f;
                neutralSole = root.InverseTransformPoint(ankle.TransformPoint(sole));
            }

            internal readonly Vector3 neutralSole;

            internal void RestoreHinges()
            {
                knee.localRotation = kneeLocal;
                ankle.localRotation = ankleLocal;
            }
        }

        internal LivingArmorVisualGait(LivingArmor owner, Transform root, Transform leftHip, Transform rightHip,
            Transform leftFoot, Transform rightFoot)
        {
            this.owner = owner; this.root = root;
            left = new Leg(root, leftHip, leftFoot, -9f);
            right = new Leg(root, rightHip, rightFoot, 9f);
            audioPrepared = LivingArmorFootfallAudio.Prepare(DungeonManager.I != null ? DungeonManager.I.WorldRoot : null);
        }

        static Vector3 Horizontal(Vector3 value) { value.y = 0f; return value; }

        float Surface(Vector3 p)
        {
            float baseY = root.position.y;
            // Sample only footprints, not per frame. Use nearby upward, static dungeon
            // surfaces; don't plant on players, monsters, grabbables or moving solids.
            var origin = new Vector3(p.x, baseY + .15f, p.z);
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, .34f, ~0,
                QueryTriggerInteraction.Ignore);
            float best = float.PositiveInfinity, y = baseY;
            var world = DungeonManager.I != null ? DungeonManager.I.WorldRoot : null;
            for (int i = 0; i < n; i++)
            {
                var h = groundHits[i];
                if (h.collider == null || h.normal.y < .72f || h.distance >= best ||
                    Mathf.Abs(h.point.y - baseY) > .115f ||
                    h.rigidbody != null || world == null || !h.collider.transform.IsChildOf(world) ||
                    h.collider.GetComponentInParent<Monster>() != null ||
                    h.collider.GetComponentInParent<PlayerRig>() != null) continue;
                best = h.distance;
                y = h.point.y;
            }
            return y + Clearance;
        }

        Quaternion Yaw(Leg leg, float predict = 0f) =>
            Quaternion.LookRotation(Horizontal(root.forward).normalized, Vector3.up)
            * Quaternion.Euler(0, predict + leg.toeYaw, 0);

        void Seed(Leg leg)
        {
            leg.swing = false; leg.heelSettle = 1f;
            leg.plant = root.TransformPoint(leg.neutralSole);
            leg.plant.y = Surface(leg.plant);
            leg.plantYaw = Yaw(leg);
            leg.ankleRotation = leg.plantYaw;
            leg.ankleTarget = leg.plant - leg.plantYaw * (leg.sole * leg.scale);
        }

        void SetAnkle(Leg leg, Vector3 contact, Quaternion yaw, float roll)
        {
            // Pitch about the correct part of the footprint: heel on heel-strike,
            // toe as the foot leaves. Held world contact is independent of root travel.
            Vector3 hinge = roll > 0f ? leg.toe : leg.heel;
            leg.ankleRotation = yaw * Quaternion.Euler(roll, 0f, 0f);
            leg.ankleTarget = contact + yaw * ((hinge - leg.sole) * leg.scale)
                - leg.ankleRotation * (hinge * leg.scale);
        }

        void Foot(Leg leg, float q, float dt, float speed, float yawRate, float stride, float phaseRate, float translationShare, bool moving)
        {
            bool raised = q >= Duty;
            if (raised)
            {
                if (!leg.swing)
                {
                    leg.swing = true;
                    leg.swingStart = leg.plant;
                    leg.fromYaw = leg.plantYaw;
                    float prediction = (1f - q) / Mathf.Max(.6f, phaseRate);
                    float predictedTurn = Mathf.Clamp(yawRate * prediction, -38f, 38f);
                    Vector3 neutral = root.TransformVector(leg.neutralSole);
                    // Aim ahead of the *future* hips at landing by half the upcoming
                    // stance travel, not merely ahead of today's hips. Capping the
                    // whole forward target at a quarter metre would force slippage
                    // near toe-off at 1 m/s.
                    Vector3 strideDirection = velocity.sqrMagnitude > .012f ? velocity.normalized : Vector3.zero;
                    float lead = Mathf.Min(.43f, (1f - q + Duty * .5f) * stride * translationShare);
                    leg.swingGoal = root.position + Quaternion.Euler(0f, predictedTurn, 0f) * neutral
                        + strideDirection * lead;
                    leg.swingGoal.y = Surface(leg.swingGoal);
                    leg.goalYaw = Yaw(leg, predictedTurn);
                }
                if (!moving && dt > 0f)
                {
                    // A wall/attack can stop the hips after the foot left the ground.
                    // Shorten the moving foot's target; never drag its planted partner.
                    Vector3 neutral = root.TransformPoint(leg.neutralSole);
                    Vector3 near = neutral + Vector3.ClampMagnitude(Horizontal(leg.swingGoal - neutral), .20f);
                    near.y = leg.swingGoal.y;
                    leg.swingGoal = Vector3.MoveTowards(leg.swingGoal, near, dt * 3.2f);
                }
                float t = Mathf.Clamp01((q - Duty) / (1f - Duty));
                var contact = Vector3.Lerp(leg.swingStart, leg.swingGoal, Mathf.SmoothStep(0f, 1f, t));
                // No value in the other foot's swing range can be here simultaneously.
                float sin = Mathf.Sin(t * Mathf.PI);
                contact.y += (0.076f + 0.025f * Mathf.Clamp01(speed)) * sin * sin;
                var yaw = Quaternion.Slerp(leg.fromYaw, leg.goalYaw, Mathf.SmoothStep(0f, 1f, t));
                float ankleRoll = 12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .52f))
                    - 8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.58f, 1f, t));
                SetAnkle(leg, contact, yaw, ankleRoll);
                return;
            }

            if (leg.swing)
            {
                leg.swing = false;
                leg.plant = leg.swingGoal;
                leg.plantYaw = leg.goalYaw;
                leg.heelSettle = 0f;
                LastTouchdownFrame = Time.frameCount;
                touchdownLeg = leg;
                LastTouchdown = leg.plant + leg.plantYaw * ((leg.heel - leg.sole) * leg.scale);
            }
            else leg.heelSettle = Mathf.MoveTowards(leg.heelSettle, 1f, dt / .095f);
            SetAnkle(leg, leg.plant, leg.plantYaw, Mathf.Lerp(-8f, 0f,
                Mathf.SmoothStep(0f, 1f, leg.heelSettle)));
        }

        static float NeedDrop(Leg leg, Vector3 hip)
        {
            var v = leg.ankleTarget - hip;
            float radius = leg.upper + leg.lower - .004f;
            float vertical = Mathf.Sqrt(Mathf.Max(.02f, radius * radius - v.x * v.x - v.z * v.z));
            return Mathf.Max(0f, hip.y - leg.ankleTarget.y - vertical);
        }

        void Solve(Leg leg, Vector3 hip)
        {
            Vector3 a = leg.ankleTarget - hip;
            float d = a.magnitude;
            Vector3 dir = d > .0001f ? a / d : Vector3.down;
            d = Mathf.Clamp(d, Mathf.Abs(leg.upper - leg.lower) + .003f, leg.upper + leg.lower - .002f);
            float along = (leg.upper * leg.upper - leg.lower * leg.lower + d * d) / (2f * d);
            float h = Mathf.Sqrt(Mathf.Max(0f, leg.upper * leg.upper - along * along));
            var pole = Vector3.ProjectOnPlane(root.forward, dir);
            if (pole.sqrMagnitude < .0001f) pole = Vector3.ProjectOnPlane(root.right, dir);
            var knee = hip + dir * along + pole.normalized * h;
            var ankle = hip + dir * d;
            Quaternion thighRest = root.rotation * leg.hipBasis;
            leg.hip.SetPositionAndRotation(hip, Quaternion.FromToRotation(
                thighRest * leg.knee.localPosition.normalized, knee - hip) * thighRest);
            Quaternion kneeRest = leg.hip.rotation * leg.kneeLocal;
            leg.knee.rotation = Quaternion.FromToRotation(kneeRest * leg.ankle.localPosition.normalized,
                ankle - knee) * kneeRest;
            leg.ankle.rotation = leg.ankleRotation;
        }

        // Called after old render proxies and before the independent sword alignment.
        // Returns a few millimetres of correlated torso/pauldron translation; no collider moves.
        internal Vector3 Update(float dt)
        {
            if (owner.Dead || owner.State == "На колене")
            {
                left.RestoreHinges(); right.RestoreHinges();
                ready = false; gaitWeight = 0f;
                return Vector3.zero; // authoritative authored kneel / helmet capture
            }
            if (!audioPrepared)
                audioPrepared = LivingArmorFootfallAudio.Prepare(DungeonManager.I != null ? DungeonManager.I.WorldRoot : null);
            Vector3 now = root.position;
            Quaternion rot = root.rotation;
            Vector3 delta = ready ? Horizontal(now - lastPosition) : Vector3.zero;
            float step = delta.magnitude;
            float yawDelta = ready ? Vector3.SignedAngle(lastRotation * Vector3.forward,
                rot * Vector3.forward, Vector3.up) : 0f;
            if (step > .34f || Mathf.Abs(yawDelta) > 40f || Time.frameCount - lastFrame > 4)
                ready = false;
            lastPosition = now; lastRotation = rot; lastFrame = Time.frameCount;
            if (!ready)
            {
                ready = true; phase = 0f; velocity = Vector3.zero; delta = Vector3.zero; step = 0f;
                gaitWeight = 0f; yawDelta = 0f;
                Seed(left); Seed(right);
            }
            bool isAttack = owner.State == "Замах" || owner.State == "Меч застрял"
                || owner.State == "Открыт после взмаха" || owner.State == "Пауза";
            bool moving = !isAttack && dt > 0f && (step > .00025f || Mathf.Abs(yawDelta) > .10f);
            if (dt > 0f)
            {
                Vector3 actual = moving ? Vector3.ClampMagnitude(delta / dt, 1.8f) : Vector3.zero;
                velocity = Vector3.Lerp(velocity, actual, 1f - Mathf.Exp(-20f * dt));
            }
            float speed = velocity.magnitude;
            float stride = Mathf.Lerp(.66f, .76f, Mathf.InverseLerp(0f, 1.45f, speed));
            float turnTravel = Mathf.Abs(yawDelta) * TurnTravelPerDegree;
            float gaitTravel = step + turnTravel;
            float advance = Mathf.Min(MaxPhaseStep, gaitTravel / stride);
            if (moving) phase = Mathf.Repeat(phase + advance, 1f);
            else if (dt > 0f && (left.swing || right.swing))
            {
                // Land the last lifted foot even when AI has stopped; don't start a second
                // step or pull a planted foot after a wall stop or before a wind-up.
                float q = left.swing ? phase : Mathf.Repeat(phase + .5f, 1f);
                phase = Mathf.Repeat(phase + Mathf.Min(1.00001f - q, dt * (isAttack ? 4.5f : 2.8f)), 1f);
            }
            float yawRate = dt > .00001f ? yawDelta / dt : 0f;
            float share = Mathf.Clamp01(step / Mathf.Max(.0001f, gaitTravel));
            float phaseRate = dt > .00001f ? advance / dt : 0f;
            Foot(left, phase, dt, speed, yawRate, stride, phaseRate, share, moving);
            Foot(right, Mathf.Repeat(phase + .5f, 1f), dt, speed, yawRate, stride, phaseRate, share, moving);

            gaitWeight = isAttack ? 0f : Mathf.MoveTowards(gaitWeight, moving ? 1f : 0f, dt * 5.5f);
            float sway = Mathf.Sin(2f * Mathf.PI * phase) * gaitWeight;
            var hipSway = root.right * (sway * .014f);
            var a = root.TransformPoint(left.hipRest) + hipSway;
            var b = root.TransformPoint(right.hipRest) + hipSway;
            float drop = Mathf.Min(.16f, Mathf.Max(.022f, Mathf.Max(NeedDrop(left, a), NeedDrop(right, b))));
            Solve(left, a - Vector3.up * drop);
            Solve(right, b - Vector3.up * drop);
            if (audioPrepared && touchdownLeg != null && LastTouchdownFrame == Time.frameCount &&
                checkedTouchdownFrame != Time.frameCount)
            {
                checkedTouchdownFrame = Time.frameCount;
                Vector3 actualHeel = touchdownLeg.ankle.TransformPoint(touchdownLeg.heel);
                // The solver can clamp unreachable placement at sharp turns. Don't
                // produce a floor contact sound if the visible heel didn't arrive.
                if ((actualHeel - LastTouchdown).sqrMagnitude <= .018f * .018f)
                    LivingArmorFootfallAudio.TryTouchdown(actualHeel, owner);
            }
            return root.right * (sway * .008f)
                + Vector3.up * (gaitWeight * .005f * (1f - Mathf.Cos(4f * Mathf.PI * phase)));
        }
    }
}