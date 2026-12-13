using UnityEngine;

namespace Podz
{
    /// <summary>A fixed wall bracket, a suspended bronze bell and a free clapper.</summary>
    public sealed class ServiceBell : MonoBehaviour
    {
        const string Model = "PodzKitchenArt/ServiceBell";
        const float Duration = 1.50f;
        static readonly Vector3 Target = new Vector3(0, -.335f, 0);
        Transform _swing, _clapper;
        float _age, _angle, _tongue, _start, _startTongue, _impulse;

        internal static Vector3 Build(Transform mount)
        {
            var bell = mount.gameObject.AddComponent<ServiceBell>();
            bell.Install();
            // A fixed target covers the full swing, including the pull loop. Pressable.Start
            // bridges this same collider to XRI; the PC ray and near-hand path use it too.
            var hit = Child(mount, "Btn_Колокольчик", Target);
            var touch = hit.gameObject.AddComponent<BoxCollider>();
            touch.isTrigger = true;
            touch.size = new Vector3(.46f, .61f, .27f);
            // This project's XRI far caster ignores triggers. A second, 6 mm deep target
            // sits against the wall (x=3.891..3.897), never in front of the serving hatch.
            var rayPlate = hit.gameObject.AddComponent<BoxCollider>();
            rayPlate.center = Vector3.back * .314f;
            rayPlate.size = new Vector3(.54f, .79f, .006f);
            hit.gameObject.AddComponent<Pressable>().OnPress = bell.Ring;
            bell.enabled = false;
            return hit.position;
        }

        static Transform Child(Transform parent, string name, Vector3 at)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = at;
            return child;
        }

        void Install()
        {
            _swing = Child(transform, "Swing", Vector3.zero);
            _clapper = Child(_swing, "ClapperPivot", new Vector3(0, -.22f, 0));
            var prefab = Resources.Load<GameObject>(Model);
            if (prefab)
            {
                var art = Instantiate(prefab, transform, false);
                KitchenArt.PrepareModel(art);
                Transform body = null, tongue = null;
                foreach (var mesh in art.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mesh.name == "BellBody") body = mesh.transform;
                    if (mesh.name == "BellTongue") tongue = mesh.transform;
                }
                if (body && tongue)
                {
                    // Use kitchen-space axes even when the FBX importer applies an axis conversion.
                    body.SetParent(_swing, true);
                    tongue.SetParent(_clapper, true);
                    return;
                }
                art.SetActive(false);
                Destroy(art);
            }

            // Keep a visible, working instrument if a build was made without the art folder.
            Debug.LogWarning("Service bell model missing or incomplete: " + Model, this);
            var gold = new Color32(213, 152, 65, 255);
            var cord = new Color32(139, 85, 43, 255);
            Prim.Cube("Mount", transform, new Vector3(0, .02f, -.14f),
                new Vector3(.06f, .06f, .36f), cord, false);
            Prim.Shape(PrimitiveType.Cylinder, "Cord", _swing, Vector3.down * .1f,
                new Vector3(.022f, .1f, .022f), cord, false);
            Prim.Shape(PrimitiveType.Sphere, "BellBody", _swing, Vector3.down * .287f,
                new Vector3(.213f, .22f, .213f), gold, false);
            Prim.Shape(PrimitiveType.Cylinder, "Lip", _swing, Vector3.down * .368f,
                new Vector3(.25f, .023f, .25f), gold, false);
            Prim.Shape(PrimitiveType.Cylinder, "BellTongue", _clapper, Vector3.down * .172f,
                new Vector3(.021f, .17f, .021f), cord, false);
        }

        void Ring()
        {
            // Re-trigger from the current pose, not from a snapped upright pose.
            _start = _angle;
            _startTongue = _tongue;
            _impulse = _angle > 0 ? -1f : 1f;
            _age = 0;
            enabled = true;
            Step(.012f);

            // GuestManager.Bell owns the chime during service, but returns before playing
            // it in preparation and at night. The bell still rings then; no dishes move.
            var manager = GuestManager.I;
            var game = GameFlow.I;
            if (manager == null || game == null || (game.State != DayState.Open && game.State != DayState.Closing))
                Sfx.Play(SfxId.Bell, transform.TransformPoint(Target));
            if (manager != null) manager.Bell();
        }

        void Update() => Step(DTime.Delta);

        internal void Step(float dt)
        {
            if (!enabled || dt <= 0) return;
            _age += dt;
            if (_age >= Duration)
            {
                Rest();
                enabled = false;
                return;
            }

            // Different periods let the striker lag the moving shell, then catch up.
            // The clapper's angle is absolute; subtract the parent's swing at the hinge.
            float damping = Mathf.Exp(-2.45f * _age) * (1f - Mathf.SmoothStep(0, 1, (_age - 1.12f) / .38f));
            float wave = 14.5f * _age, fast = 22f * _age;
            _angle = Mathf.Clamp((_start * Mathf.Cos(wave) + 15f * _impulse * Mathf.Sin(wave)) * damping, -15f, 15f);
            _tongue = Mathf.Clamp((_startTongue * Mathf.Cos(fast) - 11f * _impulse * Mathf.Sin(fast)) * damping, -11f, 11f);
            _swing.localRotation = Quaternion.AngleAxis(_angle, Vector3.forward);
            _clapper.localRotation = Quaternion.AngleAxis(_tongue - _angle, Vector3.forward);
        }

        void OnDisable() => Rest();

        void Rest()
        {
            _angle = _tongue = 0;
            if (_swing) _swing.localRotation = Quaternion.identity;
            if (_clapper) _clapper.localRotation = Quaternion.identity;
        }
    }
}
