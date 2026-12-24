using UnityEngine;
using UnityEngine.Rendering;

namespace Podz
{
    // Hysteresis keeps tracking jitter and moving a tilted shaker between pots from dosing twice.
    internal struct TiltGate
    {
        bool tipped;
        public bool Tip(float up)
        {
            if (up > .45f) tipped = false;
            if (tipped || up > -.28f) return false;
            tipped = true;
            return true;
        }
    }

    [DefaultExecutionOrder(-10)]
    public sealed class SpiceShaker : MonoBehaviour, IGrabbable
    {
        static readonly SpiceShaker[] jars = new SpiceShaker[4];
        static Material glass;
        static bool warnedMissingGlass;
        const float Reach = .31f, Pour = .28f, Return = .29f;
        const float Gravity = 9.81f, Speed = .32f;
        public Spice Kind { get; private set; }
        public HandController Holder { get; private set; }
        public static SpiceShaker Find(Spice kind) => jars[(int)kind];

        Transform counter;
        Vector3 home, rest;
        Quaternion restRotation;
        BoxCollider pickup;
        Rigidbody body;
        float height, elapsed;
        TiltGate tilt;
        Cauldron target;
        bool tracked, released, dispensed;
        ParticleSystem grains;
        float sprayFor, lifetime;
        int emitted;
        const float BurstTime = .18f;

        internal static void Install(Transform kitchen)
        {
            Make(Spice.Salt, .55f, .162f, .051f, Color.white);
            Make(Spice.Pepper, .78f, .225f, .050f, new Color(.08f,.055f,.045f));
            Make(Spice.Fire, 1.02f, .173f, .063f, new Color(1f,.26f,.025f));
            Make(Spice.Herbs, 1.28f, .195f, .076f, new Color(.32f,.76f,.12f));

            void Make(Spice kind, float x, float height, float radius, Color color)
            {
                var jar = new GameObject("Shaker_" + kind).AddComponent<SpiceShaker>();
                jars[(int)kind] = jar;
                jar.Kind = kind;
                jar.counter = kitchen;
                jar.height = height;
                jar.home = new Vector3(x,.905f,2.42f);
                jar.pickup = jar.gameObject.AddComponent<BoxCollider>();
                jar.pickup.center = Vector3.up * (height * .5f);
                jar.pickup.size = new Vector3(radius * 2,height,radius * 2);
                jar.body = jar.gameObject.AddComponent<Rigidbody>();
                jar.body.constraints = RigidbodyConstraints.FreezeRotation;
                jar.body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                jar.Home();
                Model(jar.transform, kind);
                jar.BuildParticles(color);
            }
        }

        internal static Transform Model(Transform parent, Spice kind)
        {
            var prefab = Resources.Load<GameObject>("PodzKitchenArt/Spice" + kind);
            var model = Instantiate(prefab, parent, false);
            KitchenArt.PrepareModel(model);
            if (!glass)
            {
                var shader = Resources.Load<Shader>("PodzKitchenArt/SpiceGlass");
                if (!shader || !shader.isSupported)
                    shader = Shader.Find("Podz/Tavern/SpiceGlass");
                if (shader && shader.isSupported)
                    glass = new Material(shader);
                else if (!warnedMissingGlass)
                {
                    warnedMissingGlass = true;
                    Debug.LogWarning("SpiceGlass shader unavailable; spice jars remain usable without their glass shell.");
                }
            }
            // Individual draw properties also keep the moving opaque meshes in sync with
            // the transparent glass on cameras using the GPU resident drawer.
            var props = new MaterialPropertyBlock();
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.name.EndsWith("Glass"))
                {
                    if (glass) r.sharedMaterial = glass;
                    else r.enabled = false;
                    continue;
                }
                bool grains = r.name.EndsWith("Contents");
                var slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var mat = slots[i];
                    if (!mat || !mat.HasProperty("_BaseColor")) continue;
                    mat.EnableKeyword("_EMISSION");
                    props.SetVector("_EmissionColor", (Vector4)(mat.GetColor("_BaseColor").linear * (grains ? .62f : .17f)));
                    r.SetPropertyBlock(props, i);
                }
            }
            return model.transform;
        }

        void BuildParticles(Color color)
        {
            var emitter = new GameObject("Grains_" + Kind);
            emitter.transform.SetParent(counter, false);
            grains = emitter.AddComponent<ParticleSystem>();
            grains.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = grains.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1;
            main.startSize3D = true;
            main.startRotation3D = true;
            main.maxParticles = 80;
            var emission = grains.emission;
            emission.enabled = false;
            var shape = grains.shape;
            shape.enabled = false;
            var renderer = grains.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.sharedMaterial = GameAssets.I.lit;
            Prim.SetColor(renderer, color, color * .18f);
        }

        public bool CanGrab(HandController hand) => hand != null && !Holder && !hand.Swinging && !DTime.Paused;

        public void Grab(HandController hand)
        {
            Holder = hand;
            tracked = ControlHints.XR;
            released = false;
            tilt = default;
            body.isKinematic = true;
            pickup.enabled = false;
            rest = hand.transform.localPosition;
            restRotation = hand.transform.localRotation;
            transform.SetParent(hand.transform, false);
            transform.SetLocalPositionAndRotation(Vector3.down * (height * .45f), Quaternion.identity);
            InteractionFeedback.Emit(transform.position, hand);
        }

        public void Release(HandController hand, Vector3 velocity)
        {
            if (!tracked) { Home(); return; }
            Detach();
            // Set the base below the grip, upright, and let gravity put it on the actual worktop.
            var center = transform.TransformPoint(pickup.center);
            transform.SetParent(counter, true);
            transform.rotation = Quaternion.identity;
            transform.position = center - pickup.center + Vector3.up * .015f;
            pickup.isTrigger = false;
            pickup.enabled = true;
            body.isKinematic = false;
            body.linearVelocity = Vector3.zero;
            released = true;
            var player = PlayerRig.I;
            if (player && player.CollisionCapsule) Physics.IgnoreCollision(pickup, player.CollisionCapsule);
        }

        void Detach()
        {
            if (Holder != null)
            {
                if (!tracked) Holder.transform.SetLocalPositionAndRotation(rest, restRotation);
                Holder.ClearIfHolding(this);
            }
            Holder = null;
            sprayFor = 0;
            target = null;
        }

        internal void Home()
        {
            Detach();
            released = false;
            body.isKinematic = true;
            transform.SetParent(counter, false);
            transform.SetLocalPositionAndRotation(home, Quaternion.identity);
            pickup.isTrigger = true;
            pickup.enabled = true;
        }

        internal void Sprinkle(Cauldron pot)
        {
            if (tracked || target || !Holder || DTime.Paused || !pot.AcceptsSpices) return;
            target = pot;
            elapsed = 0;
            dispensed = false;
        }

        void LateUpdate()
        {
            if (released)
            {
                if (Kitchen.I && transform.position.y < Kitchen.I.FloorY + .06f) Home();
                return;
            }
            if (!Holder || DTime.Paused) return;
            if (tracked)
            {
                if (!Holder.TrackingAvailable) { sprayFor = 0; return; }
                if (tilt.Tip(transform.up.y)) Dispense();
                if (transform.up.y >= 0) sprayFor = 0;
            }
            else if (target != null) DesktopAnimation();
            if (sprayFor > 0) EmitGrains();
        }

        void DesktopAnimation()
        {
            var hand = Holder.transform;
            var camera = PlayerRig.I.Cam.transform;
            elapsed += DTime.Delta;
            if (elapsed >= Reach + Pour + Return || !target.isActiveAndEnabled ||
                (!dispensed && !target.AcceptsSpices) || (camera.position - target.MouthPosition).sqrMagnitude > 10f)
            {
                hand.SetLocalPositionAndRotation(rest, restRotation);
                target = null;
                return;
            }
            var forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            var angle = Quaternion.LookRotation(forward) * Quaternion.Euler(0,0,132);
            var cap = target.MouthPosition + Vector3.up * .22f + camera.right * .06f;
            var grip = cap - angle * Vector3.up * (height * .55f);
            float t = Mathf.SmoothStep(0,1,Mathf.Min(elapsed / Reach, 1 - (elapsed - Reach - Pour) / Return));
            hand.SetPositionAndRotation(Vector3.Lerp(hand.parent.TransformPoint(rest),grip,t),
                Quaternion.Slerp(hand.parent.rotation * restRotation,angle,t));
            if (!dispensed && elapsed >= Reach)
            {
                dispensed = true;
                Dispense();
            }
        }

        void Dispense()
        {
            var cap = transform.position + transform.up * height;
            var velocity = transform.up * Speed;
            Cauldron hit = null;
            float flight = .44f;
            foreach (var pot in Cauldron.All)
            {
                if (!pot || !pot.isActiveAndEnabled) continue;
                float drop = cap.y - pot.WorldRimY;
                if (drop < 0 || drop > .9f) continue;
                float time = (velocity.y + Mathf.Sqrt(velocity.y * velocity.y + 2 * Gravity * drop)) / Gravity;
                var local = pot.transform.InverseTransformPoint(cap + velocity * time);
                float dz = local.z - .05f;
                if (local.x * local.x + dz * dz > .30f * .30f) continue;
                hit = pot;
                flight = time + .10f;
                break;
            }
            lifetime = flight;
            emitted = 0;
            sprayFor = BurstTime;
            if (hit && hit.AddSpice(Kind)) InteractionFeedback.Emit(cap, Holder, true);
        }

        void EmitGrains()
        {
            var cap = transform.position + transform.up * height;
            var velocity = transform.up * Speed;
            bool herbs = Kind == Spice.Herbs;
            int holes = herbs ? 3 : Kind == Spice.Salt ? 8 : Kind == Spice.Pepper ? 5 : 6;
            float radius = .46f * (herbs ? .064f : Kind == Spice.Salt ? .049f : Kind == Spice.Pepper ? .033f : .041f);
            var particle = new ParticleSystem.EmitParams();
            sprayFor = Mathf.Max(0, sprayFor - DTime.Delta);
            int count = Mathf.CeilToInt((herbs ? 22 : 44) * (1 - sprayFor / BurstTime));
            for (int i = emitted; i < count; i++)
            {
                float a = i * Mathf.PI * 2 / holes;
                particle.position = cap + (transform.right * Mathf.Cos(a) + transform.forward * Mathf.Sin(a)) * radius;
                particle.velocity = velocity * Random.Range(.6f,1.4f) + Random.insideUnitSphere * .14f;
                particle.startLifetime = lifetime + Random.Range(0,.045f);
                particle.rotation3D = Random.insideUnitSphere * 180;
                particle.startSize3D = (herbs ? new Vector3(.016f,.003f,.009f) : Vector3.one * .006f) * Random.Range(.65f,1.25f);
                grains.Emit(particle, 1);
            }
            emitted = count;
        }

        void OnDestroy()
        {
            if (jars[(int)Kind] == this) jars[(int)Kind] = null;
            if (Holder) Holder.ClearIfHolding(this);
            if (grains) Destroy(grains.gameObject);
        }
    }
}
