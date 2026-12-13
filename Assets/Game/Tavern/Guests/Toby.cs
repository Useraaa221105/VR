using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    public class Toby : MonoBehaviour
    {
        class Job { public Guest G; public Bowl B; public Vector3 Pickup, Service; public int Step, Waypoint; public float Travel; }
        readonly List<Job> _jobs = new List<Job>();
        Vector3 _home;
        [SerializeField] Transform _carry;
        [SerializeField, Min(.01f)] float Speed = 2.5f, DeliveryTime = 3f;
        CourierLook _look;

        public static Toby Create(Vector3 home)
        {
            var prefab = SavedDungeonAssets.Active?.Toby;
            if (prefab != null && prefab._carry != null)
            {
                var saved = Instantiate(prefab, home, Quaternion.identity);
                saved._home = home;
                SavedDungeonAssets.RestoreText(saved.gameObject);
                saved.InstallLook();
                return saved;
            }
            var fallback = NewVisual(home);
            fallback.InstallLook();
            return fallback;
        }

#if UNITY_EDITOR
        public static Toby BuildForEditor() => NewVisual(Vector3.zero);
#endif

        static Toby NewVisual(Vector3 home)
        {
            var go = new GameObject("Toby"); go.transform.position = home;
            var t = go.AddComponent<Toby>(); t._home = home;
            Prim.Cube("Body", go.transform, new Vector3(0, 0.45f, 0), new Vector3(0.35f, 0.9f, 0.3f), new Color(0.3f, 0.5f, 0.3f), false);
            Prim.Cube("Head", go.transform, new Vector3(0, 1.05f, 0), new Vector3(0.28f, 0.28f, 0.28f), new Color(0.95f, 0.8f, 0.65f), false);
            Prim.Text(go.transform, new Vector3(0, 1.45f, 0), "Тоби", 0.08f, new Color(0.8f, 1f, 0.8f)).gameObject.AddComponent<FaceCam>();
            t._carry = new GameObject("CarryPoint").transform;
            t._carry.SetParent(go.transform, false); t._carry.localPosition = new Vector3(0, .95f, .3f);
            return t;
        }

        // The former visual and metadata stay as fallback for the original prefab.
        void InstallLook()
        {
            var model = Resources.Load<GameObject>("PodzVisitorArt/TobyCourier");
            if (model == null) return;
            var art = new GameObject("TobyModel").transform;
            art.SetParent(transform, false);
            var instance = Instantiate(model, art, false);
            if (instance.GetComponentInChildren<MeshRenderer>(true) == null)
            {
                Destroy(art.gameObject);
                return;
            }

            KitchenArt.PrepareModel(instance);
            foreach (var part in new[] { "Body", "Head" })
            {
                var old = transform.Find(part);
                if (old != null)
                    foreach (var renderer in old.GetComponentsInChildren<MeshRenderer>(true))
                        renderer.enabled = false;
            }
            _look = new CourierLook(transform, art, _carry);
        }

        void LateUpdate()
        {
            if (_look != null) _look.Step(DTime.Delta);
        }

        sealed class CourierLook
        {
            readonly Transform _owner, _art, _tray, _socket, _carry;
            readonly Pivot _legL, _legR, _armL, _armR, _head;
            Vector3 _last;
            float _phase, _stride, _carryBlend, _breath;

            readonly struct Pivot
            {
                readonly Transform _node;
                readonly Quaternion _rest;
                readonly Vector3 _side;

                internal Pivot(Transform node, Transform owner)
                {
                    _node = node;
                    _rest = node != null ? node.localRotation : Quaternion.identity;
                    _side = node != null ? node.parent.InverseTransformDirection(owner.right) : Vector3.right;
                }

                internal void Pitch(float degrees)
                {
                    if (_node != null) _node.localRotation = Quaternion.AngleAxis(degrees, _side) * _rest;
                }
            }

            static Transform Find(Transform root, string name)
            {
                if (root.name == name) return root;
                foreach (Transform child in root)
                {
                    var found = Find(child, name);
                    if (found != null) return found;
                }
                return null;
            }

            internal CourierLook(Transform owner, Transform art, Transform carry)
            {
                _owner = owner;
                _art = art;
                _carry = carry;
                _last = owner.position;
                _legL = new Pivot(Find(art, "LegL"), owner);
                _legR = new Pivot(Find(art, "LegR"), owner);
                _armL = new Pivot(Find(art, "ArmL"), owner);
                _armR = new Pivot(Find(art, "ArmR"), owner);
                _head = new Pivot(Find(art, "Head"), owner);
                _tray = Find(art, "TrayPivot");
                _socket = Find(art, "CarrySocket");
                Step(0);
            }

            internal void Step(float dt)
            {
                Vector3 delta = _owner.position - _last;
                _last = _owner.position;
                delta.y = 0;
                float distance = delta.magnitude;
                if (distance > .40f) distance = 0; // a day reset is not a footstep
                bool loaded = _carry.childCount != 0;
                _carryBlend = Mathf.MoveTowards(_carryBlend, loaded ? 1f : 0f, dt * 13f);
                if (_tray != null && _tray.gameObject.activeSelf != loaded) _tray.gameObject.SetActive(loaded);
                _stride = Mathf.MoveTowards(_stride, distance > .001f ? 1f : 0f, dt * 8f);
                _phase = Mathf.Repeat(_phase + distance * (Mathf.PI * 2f / .82f), Mathf.PI * 2f);
                _breath = Mathf.Repeat(_breath + dt * 2.1f, Mathf.PI * 2f);

                float swing = Mathf.Sin(_phase) * _stride;
                _legL.Pitch(swing * 25f);
                _legR.Pitch(-swing * 25f);
                _armL.Pitch((52f - swing * 13f) * (1f - _carryBlend));
                _armR.Pitch((52f + swing * 13f) * (1f - _carryBlend));
                _head.Pitch(Mathf.Sin(_breath) * 1.6f - swing * 1.4f);
                float bounce = (.5f - .5f * Mathf.Cos(_phase * 2f)) * _stride;
                _art.localPosition = Vector3.up * (bounce * Mathf.Lerp(.022f, .009f, _carryBlend));

                // A real Bowl keeps its original unit-scale parent, colliders and reservation.
                // Use the authored socket only for position so the soup always stays level.
                if (_socket != null && _carry.parent != null)
                    _carry.localPosition = _carry.parent.InverseTransformPoint(_socket.position);
            }
        }

        public bool Deliver(Guest g, Bowl b)
        {
            if (g == null || b == null || !g.Waiting || g.Assigned || g.Order != b.Recipe || _jobs.Count >= 2 || !b.Reserve(this)) return false;
            g.Assigned = true;
            Debug.Log($"[TavernDelivery] reserved table={g.Table + 1} bowl={b.GetHashCode()}");
            _jobs.Add(new Job { G = g, B = b, Pickup = b.transform.position,
                Service = g.transform.position + new Vector3(0, 0, g.transform.position.z > 0 ? -.8f : .8f) });
            return true;
        }

        public string StatusFor(Guest g)
        {
            var j = _jobs.Find(x => x.G == g);
            return j == null ? "ждёт" : j.Step == 0 ? "Тоби идёт к стойке" : j.Step == 1 ? "несут" : "возврат";
        }

        public void ResetAll()
        {
            foreach (var j in _jobs)
            {
                if (j.G != null) { j.G.Assigned = false; j.G.DishInTransit = false; }
                if (j.B != null) j.B.ReleaseDelivery(j.Pickup, true);
            }
            _jobs.Clear(); transform.position = _home;
        }

        bool Walk(Vector3 target, float dt)
        {
            target.y = transform.position.y;
            var delta = target - transform.position;
            if (delta.magnitude < .08f) return true;
            var dir = delta.normalized;
            // Нет телепорта через стену и нет физического толкания игрока. При занятом проходе ждём/обходим.
            foreach (float turn in new[] { 0f, 45f, -45f, 90f, -90f })
            {
                var stepDir = Quaternion.Euler(0, turn, 0) * dir;
                var next = transform.position + stepDir * Mathf.Min(Speed * dt, delta.magnitude);
                var player = PlayerRig.I;
                if (player != null) { var near = next - player.Feet; near.y = 0; if (near.sqrMagnitude < .45f * .45f) continue; }
                if (Physics.CheckCapsule(next + Vector3.up * .22f, next + Vector3.up * 1.15f, .18f, ~(1 << 2), QueryTriggerInteraction.Ignore)) continue;
                transform.position = next; transform.rotation = Quaternion.LookRotation(stepDir); break;
            }
            return false;
        }

        void Finish(Job j)
        {
            if (j.G != null) { j.G.Assigned = false; j.G.DishInTransit = false; }
            _jobs.Remove(j);
        }

        void Update()
        {
            float dt = DTime.Delta;
            if (dt <= 0 || (DungeonManager.I != null && DungeonManager.I.InDungeon)) return;
            if (_jobs.Count == 0) { Walk(_home, dt); return; }
            var j = _jobs[0];
            if (j.B == null) { Finish(j); return; }
            if (j.Step < 2 && (j.G == null || !j.G.Waiting))
            {
                if (j.Step == 0) { j.B.ReleaseDelivery(j.Pickup, true); Finish(j); return; }
                j.Step = 2; j.Waypoint = 0;
                if (j.G != null) { j.G.Assigned = false; j.G.DishInTransit = false; }
            }
            if (j.Step == 0)
            {
                var counter = new Vector3(4.65f, 0, j.Pickup.z);
                if (!Walk(counter, dt)) return;
                if (!Kitchen.I.InWindow(j.B.transform.position) || !j.B.BeginCarry(_carry))
                { j.B.ReleaseDelivery(j.Pickup, true); Finish(j); return; }
                Debug.Log($"[TavernDelivery] picked table={j.G.Table + 1} bowl={j.B.GetHashCode()}");
                j.G.DishInTransit = true; j.Step = 1; j.Waypoint = 0; j.Travel = 0;
                return;
            }
            if (j.Step == 1)
            {
                j.Travel += dt;
                Vector3 target = j.Waypoint == 0 ? new Vector3(5.15f, 0, 0) : j.Waypoint == 1 ? new Vector3(j.Service.x, 0, 0) : j.Service;
                if (!Walk(target, dt)) return;
                if (j.Waypoint < 2) { j.Waypoint++; return; }
                if (j.Travel < DeliveryTime) return;
                bool accepted = j.G.Receive(j.B.Recipe, j.B.Stars, j.B.HalfPrice);
                j.G.Assigned = false; j.G.DishInTransit = false;
                if (accepted)
                {
                    j.B.ServeTo(j.G, Kitchen.I.Tables[j.G.Table].position + Vector3.up * .84f);
                    j.G.SetDish(j.B);
                    Debug.Log($"[TavernDelivery] accepted table={j.G.Table + 1} bowl={j.B.GetHashCode()}");
                    Finish(j); return;
                }
                Hints.Show($"Стол {j.G.Table + 1}: блюдо отклонено — Тоби возвращает ту же миску", HintPri.Error, 4f);
                j.Step = 2; j.Waypoint = 0;
                return;
            }
            Vector3 homeward = j.Waypoint == 0 ? new Vector3(j.Service.x, 0, 0) : j.Waypoint == 1 ? new Vector3(5.15f, 0, 0) : new Vector3(4.65f, 0, j.Pickup.z);
            if (!Walk(homeward, dt)) return;
            if (j.Waypoint < 2) { j.Waypoint++; return; }
            if (!Kitchen.I.TryReturnSlot(j.B, out var point)) return; // заполненная стойка: держим предмет, не теряем
            Debug.Log($"[TavernDelivery] returned bowl={j.B.GetHashCode()}");
            j.B.ReleaseDelivery(point, true); Finish(j);
        }
    }
}
