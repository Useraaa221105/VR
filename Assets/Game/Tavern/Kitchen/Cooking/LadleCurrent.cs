using UnityEngine;

namespace Podz
{
    // All flow coordinates are in the plane of SoupSurface, in pot-local units.
    // The two pots have different scales, but the same disc and ingredient layout.
    internal sealed class LadleCurrent
    {
        readonly Renderer surface;
        HandController hand;
        Transform restParent;
        public bool AnimatingHand => hand;
        float orbit, orbitCos = 1, orbitSin;
        Vector2 drift;
        Vector3 rest, tipOffset;
        Quaternion restRotation;
        float age, turns;
        const float Reach = .20f, Lap = .64f, Lift = .23f;

        bool immersed, moving;
        Vector2 point, velocity;
        float strength, spin;

        public LadleCurrent(Renderer surface) => this.surface = surface;

        public void DesktopTurn(Tool ladle)
        {
            if (hand == ladle.Holder && age <= Reach + turns * Lap)
            {
                // Another E during the stroke continues the circle without
                // retracting the arm. Never accumulate a long animation queue.
                turns = Mathf.Min(turns + 1, Mathf.Floor(Mathf.Max(0, age - Reach) / Lap) + 2);
                return;
            }
            EndDesktop();
            hand = ladle.Holder;
            restParent = hand.transform.parent;
            rest = hand.transform.localPosition;
            restRotation = hand.transform.localRotation;
            tipOffset = hand.transform.InverseTransformPoint(ladle.Tip.position);
            age = 0;
            turns = 1;
        }

        public void EndDesktop()
        {
            if (hand && hand.transform.parent == restParent && !ControlHints.XR && !hand.Swinging)
                hand.transform.SetLocalPositionAndRotation(rest, restRotation);
            hand = null;
            restParent = null;
        }

        void AnimateHand(Tool ladle, float dt)
        {
            age += dt;
            float duration = turns * Lap;
            var camera = hand.transform.parent;
            if (!ladle || ladle.Holder != hand || hand.Swinging || ControlHints.XR ||
                age >= Reach + duration + Lift || !camera || camera != restParent ||
                (surface.transform.position - camera.position).sqrMagnitude > 3.2f * 3.2f)
            {
                EndDesktop();
                return;
            }
            var toward = Vector3.ProjectOnPlane(surface.transform.position - camera.position, Vector3.up);
            if (toward.sqrMagnitude < .001f) toward = Vector3.forward;
            var facing = Quaternion.LookRotation(toward);
            float angle = Mathf.Clamp(age - Reach, 0, duration) * (2f * Mathf.PI / Lap);
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
            var rotation = facing * Quaternion.Euler(43 + z * 9, x * 12, -x * 6);
            float reach = Mathf.SmoothStep(0, 1, Mathf.Min(age / Reach, 1 - (age - Reach - duration) / Lift));
            float radius = .16f * surface.transform.lossyScale.x;
            var tip = surface.transform.position + facing * new Vector3(x * radius, -.012f, z * radius);
            hand.transform.SetPositionAndRotation(
                Vector3.Lerp(camera.TransformPoint(rest), tip - rotation * tipOffset, reach),
                Quaternion.Slerp(camera.rotation * restRotation, rotation, reach));
        }

        public bool Step(Tool ladle, float dt, Color broth)
        {
            if (hand) AnimateHand(ladle, dt);
            // The stroke is cosmetic; a stalled frame must not fling the contents.
            dt = Mathf.Clamp(dt, .00001f, .1f);
            bool contact = ladle && ladle.Tip && ladle.Holder && ladle.Holder.TrackingAvailable &&
                (ControlHints.XR || hand);
            Vector2 next = point;
            if (contact)
            {
                Vector3 p = surface.transform.InverseTransformPoint(ladle.Tip.position);
                next = new Vector2(p.x, p.z);
                contact = p.y >= -.13f && p.y <= .035f && next.sqrMagnitude <= .30f * .30f;
            }
            // Ignore tiny tracking noise, teleportation and the first sample on entry.
            var delta = next - point;
            bool stroke = contact && immersed && delta.sqrMagnitude < .25f * .25f &&
                delta.sqrMagnitude > dt * dt * .025f * .025f;
            immersed = contact;
            if (contact) point = next;
            if (!moving && !stroke) return false;

            var speed = stroke ? Vector2.ClampMagnitude(delta / dt, 2) : Vector2.zero;
            float torque = Mathf.Clamp((point.x * speed.y - point.y * speed.x) * 24f, -5f, 5f);
            float blend = 1 - Mathf.Exp(-(stroke ? 13f : 3.4f) * dt);
            spin = Mathf.Lerp(spin, torque, blend);
            strength = Mathf.Lerp(strength, Mathf.Clamp01(speed.magnitude * 1.8f), blend);
            velocity = Vector2.Lerp(velocity, speed, blend);
            if (!stroke && strength < .01f)
            {
                RestSurface();
                return false;
            }
            if (!contact)
                point = Rotate(point, spin * dt);
            // Advect the original layout as one floating raft. Integrating a force
            // separately for every piece made them converge and stick to the rim
            // after several laps. A bounded translation also shows straight strokes.
            orbit = Mathf.Repeat(orbit + spin * dt, 2 * Mathf.PI);
            orbitCos = Mathf.Cos(orbit);
            orbitSin = Mathf.Sin(orbit);
            drift = Vector2.ClampMagnitude(velocity * .026f, .018f);
            DrawWave(broth);
            return true;
        }

        static Vector2 Rotate(Vector2 p, float radians)
        {
            float c = Mathf.Cos(radians), s = Mathf.Sin(radians);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }

        public Vector3 Carry(Vector2 origin, float idleHeight)
        {
            var p = new Vector2(origin.x * orbitCos - origin.y * orbitSin,
                                origin.x * orbitSin + origin.y * orbitCos) + drift;
            return new Vector3(p.x, idleHeight + Height(p), p.y);
        }

        // The saved disc has no interior rings. Temporarily substitute a deformable
        // surface with two tapered bow waves, never edit the shared prefab mesh.
        const int Rings = 8, Sides = 40, Arc = 14;
        const int Disc = 1 + Rings * Sides;
        MeshFilter filter;
        Mesh original, wave;
        Material[] originalSlots, wakeSlots;
        MaterialPropertyBlock foam;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor"),
                            EmissionColor = Shader.PropertyToID("_EmissionColor");
        Vector3[] vertices;

        void BuildWave()
        {
            filter = surface.GetComponent<MeshFilter>();
            original = filter.sharedMesh;
            originalSlots = surface.sharedMaterials;
            wakeSlots = new[] { originalSlots[0], originalSlots[0] };
            foam = new MaterialPropertyBlock();
            vertices = new Vector3[Disc + 4 * (Arc + 1)];
            int[] disc = new int[Sides * (2 * Rings - 1) * 3], crests = new int[12 * Arc];
            int n = 0;
            for (int ring = 0; ring < Rings; ring++)
            for (int j = 0; j < Sides; j++)
            {
                int start = 1 + ring * Sides, a = start + j, b = start + (j + 1) % Sides;
                float angle = j * (2 * Mathf.PI / Sides);
                vertices[a] = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (.32f * (ring + 1) / Rings);
                disc[n++] = ring == 0 ? 0 : a - Sides; disc[n++] = b; disc[n++] = a;
                if (ring == 0) continue;
                disc[n++] = a - Sides; disc[n++] = b - Sides; disc[n++] = b;
            }
            n = 0;
            for (int k = 0; k < 2; k++)
            for (int j = 0; j < Arc; j++)
            {
                int a = Disc + 2 * (k * (Arc + 1) + j);
                crests[n++] = a; crests[n++] = a + 2; crests[n++] = a + 1;
                crests[n++] = a + 1; crests[n++] = a + 2; crests[n++] = a + 3;
            }
            wave = new Mesh { name = "LadleWake" };
            wave.MarkDynamic();
            wave.vertices = vertices;
            wave.subMeshCount = 2;
            wave.SetTriangles(disc, 0, false);
            wave.SetTriangles(crests, 1, false);
            wave.bounds = new Bounds(Vector3.zero, new Vector3(.65f, .1f, .65f));
        }

        float Height(Vector2 p)
        {
            float distance = (p - point).magnitude;
            float ripple = -.013f * Mathf.Cos(distance * 48) / (1 + 75 * distance * distance);
            return ripple * strength + .0025f * Mathf.Abs(spin) * (10 * p.sqrMagnitude - .5f);
        }

        void DrawWave(Color broth)
        {
            if (!wave) BuildWave();
            if (!moving)
            {
                filter.sharedMesh = wave;
                surface.sharedMaterials = wakeSlots;
                moving = true;
            }
            for (int i = 0; i < Disc; i++)
                vertices[i].y = Height(new Vector2(vertices[i].x, vertices[i].z));
            float heading = Mathf.Atan2(velocity.y, velocity.x);
            int n = Disc;
            for (int k = 0; k < 2; k++)
            for (int j = 0; j <= Arc; j++)
            {
                float t = j / (float)Arc;
                float a = heading + (t - .5f) * (k == 0 ? 3.8f : 2.45f);
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var p = point + d * (k == 0 ? .065f : .112f);
                float w = Mathf.Sin(t * Mathf.PI) * strength * (k == 0 ? .011f : .006f);
                w *= Mathf.Clamp01((.30f - p.magnitude) * 30);
                p = Vector2.ClampMagnitude(p, .30f);
                float y = Height(p) + .005f;
                vertices[n++] = new Vector3(p.x, y, p.y);
                vertices[n++] = new Vector3(p.x + d.x * w, y, p.y + d.y * w);
            }
            wave.vertices = vertices;
            wave.RecalculateNormals();
            var tint = Color.Lerp(broth, new Color(1, .98f, .80f), strength * .7f);
            foam.SetColor(BaseColor, tint);
            foam.SetColor(EmissionColor, tint * (.12f * strength));
            surface.SetPropertyBlock(foam, 1);
        }

        void RestSurface()
        {
            if (moving && surface && filter)
            {
                surface.SetPropertyBlock(null, 1);
                surface.sharedMaterials = originalSlots;
                filter.sharedMesh = original;
            }
            moving = false;
            strength = spin = 0;
            velocity = Vector2.zero;
        }

        public void Suspend()
        {
            EndDesktop();
            immersed = false;
            if (moving) RestSurface();
        }

        public void Stop()
        {
            Suspend();
            orbit = orbitSin = 0;
            orbitCos = 1;
            drift = Vector2.zero;
        }

        public void Dispose()
        {
            Stop();
            if (wave) Object.Destroy(wave);
        }
    }
}
