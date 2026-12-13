using System;
using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    /// <summary>Общий слив, поленница и независимые топки с указателями жара.</summary>
    public sealed class CauldronControls : MonoBehaviour
    {
        const float DrainDuration = .60f;
        static readonly Vector3 DrainMount = new Vector3(-4f, 0, .04f);
        static readonly Vector3 LeverHinge = new Vector3(0, 1.29f, .185f);
        static readonly Vector3 Grip = new Vector3(0, 1.47f, .335f);

        sealed class Damper
        {
            public Pressable Control;
            public StoveHeatGauge Gauge;
            public Firebox Fire;
        }

        readonly Dictionary<Cauldron, Damper> _dampers = new Dictionary<Cauldron, Damper>();
        Transform _lever;
        Firewood[] _wood;
        float _age;

        public static CauldronControls I { get; private set; }
        public bool Draining { get; private set; }
        public Pressable DrainLever { get; private set; }
        public Vector3 DrainPosition => DrainLever.transform.position;
        public Vector3 FirePosition(Cauldron pot) => _dampers[pot].Fire.Position;
        public Vector3 WoodPosition(Cauldron pot)
        {
            // Одна общая поленница, ближайшее свободное полено сверху.
            foreach (var log in _wood)
                if (log != null && log.Holder == null) return log.Home;
            return _wood[0].Home;
        }
        public Pressable DraftControl(Cauldron pot) =>
            pot != null && _dampers.TryGetValue(pot, out var damper) ? damper.Control : null;
        public Vector3 DraftPosition(Cauldron pot) => DraftControl(pot).transform.position;

        public static CauldronControls Build(Transform room, IReadOnlyList<Cauldron> pots)
        {
            var mount = Child(room, "CauldronDrain", DrainMount);
            mount.localRotation = Quaternion.Euler(0, 90f, 0);
            var controls = mount.gameObject.AddComponent<CauldronControls>();
            I = controls;
            controls.InstallDrain();
            controls._wood = Firewood.InstallRack(room);
            foreach (var pot in pots)
                if (pot != null) controls.InstallDamper(pot);
            return controls;
        }

        static Transform Child(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        // Один Pressable принимает E, нажатие рукой и курок XRI. Зона касания
        // охватывает полный ход рукояти; для луча без триггеров есть тонкая пластина.
        static Pressable Target(Transform parent, string name, Vector3 at, Vector3 size,
            Vector3 centre, float plateZ, Action action)
        {
            var hit = Child(parent, name, at).gameObject;
            var touch = hit.AddComponent<BoxCollider>();
            touch.isTrigger = true;
            touch.center = centre;
            touch.size = size;
            var plate = hit.AddComponent<BoxCollider>();
            plate.center = new Vector3(centre.x, centre.y, plateZ - at.z);
            plate.size = new Vector3(size.x, size.y, .006f);
            var press = hit.AddComponent<Pressable>();
            press.OnPress = action;
            return press;
        }

        // Ось задаётся в координатах крепления независимо от конвертации осей FBX.
        static bool LoadArt(Transform mount, Transform pivot, string movingPart)
        {
            var model = Resources.Load<GameObject>("PodzKitchenArt/" + mount.name);
            if (model == null) return false;
            var art = Instantiate(model, mount, false);
            KitchenArt.PrepareModel(art);
            Transform body = null, moving = null;
            foreach (var mesh in art.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mesh.name == "Body") body = mesh.transform;
                if (mesh.name == movingPart) moving = mesh.transform;
            }
            if (body != null && moving != null)
            {
                moving.SetParent(pivot, true);
                return true;
            }
            art.SetActive(false);
            Destroy(art);
            return false;
        }

        void InstallDrain()
        {
            _lever = Child(transform, "LeverPivot", LeverHinge);
            if (!LoadArt(transform, _lever, "Lever"))
            {
                var bronze = new Color32(172, 112, 61, 255);
                Prim.Cube("Bracket", transform, new Vector3(0, 1.29f, .09f),
                    new Vector3(.25f, .2f, .18f), bronze, false);
                Prim.Cube("Lever", _lever, new Vector3(0, .13f, .075f),
                    new Vector3(.037f, .3f, .037f), bronze, false).transform.localRotation = Quaternion.Euler(30, 0, 0);
                Prim.Cube("Grip", _lever, new Vector3(0, .26f, .15f),
                    new Vector3(.28f, .062f, .062f), new Color32(167, 49, 32, 255), false);
            }
            Prim.Cube("DrainSign", transform, new Vector3(0, 1.703f, .063f),
                new Vector3(.52f, .093f, .024f), new Color32(72, 42, 29, 255), false);
            var sign = Prim.Text(transform, new Vector3(0, 1.703f, .077f), "Слив обоих котлов",
                .042f, new Color32(255, 225, 161, 255));
            sign.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            DrainLever = Target(transform, "Рычаг слива", Grip, new Vector3(.38f, .51f, .42f),
                new Vector3(0, -.05f, 0), .12f, DrainBoth);
        }

        void InstallDamper(Cauldron pot)
        {
            var panel = pot.transform.Find("Panel");
            if (panel == null) panel = Child(pot.transform, "Panel", new Vector3(0, 0, -.52f));
            var mount = Child(panel, "StoveHeatGauge", new Vector3(0, .738f, -.042f));
            mount.localRotation = Quaternion.Euler(-12f, 180f, 0);
            pot.HideLegacyHeatLabel();
            var gauge = new StoveHeatGauge(mount);
            gauge.Draw(pot.CurrentHeat, BurnSeconds(pot));
            var control = Target(mount, "Регулятор тяги", Vector3.forward * .043f,
                new Vector3(.66f, .23f, .05f), Vector3.zero, .041f, pot.LowerDraft);
            _dampers.Add(pot, new Damper { Control = control, Gauge = gauge, Fire = new Firebox(pot) });
        }

        static float BurnSeconds(Cauldron pot) =>
            Kitchen.I != null ? Kitchen.I.Hearth.SecondsUntilDrop(pot.Large) : Hearth.BurnTime;

        public void DrainBoth()
        {
            if (!isActiveAndEnabled || Draining || DTime.Paused) return;
            _age = 0;
            Draining = true;
            bool wasFull = false;
            foreach (var pot in _dampers.Keys)
            {
                if (pot == null) continue;
                wasFull |= pot.State != SoupState.Empty;
                pot.BeginDrain();
            }
            if (wasFull) Sfx.Play(SfxId.Pour, DrainPosition, .65f);
            Hints.Show(wasFull ? "Сливаем оба котла" : "Оба котла уже пусты", HintPri.Action, 1f);
        }

        void Update() => Step(DTime.Delta);

        public void Step(float dt)
        {
            if (dt <= 0 || DTime.Paused) return;
            foreach (var pair in _dampers)
            {
                if (pair.Key == null) continue;
                int heat = pair.Key.CurrentHeat;
                pair.Value.Gauge.Draw(heat, BurnSeconds(pair.Key));
                pair.Value.Fire.Step(heat, dt);
            }
            if (!Draining) return;
            _age += dt;
            float open = Mathf.SmoothStep(0, 1, _age / .16f);
            float close = Mathf.SmoothStep(0, 1, (_age - .40f) / .20f);
            _lever.localRotation = Quaternion.AngleAxis(70f * (open - close), Vector3.right);
            float amount = Mathf.SmoothStep(0, 1, (_age - .055f) / .51f);
            foreach (var pot in _dampers.Keys)
                if (pot != null) pot.DrainTo(amount);
            if (_age >= DrainDuration) FinishDrain();
        }

        void FinishDrain()
        {
            foreach (var pot in _dampers.Keys)
                if (pot != null) pot.EndDrain();
            if (_lever != null) _lever.localRotation = Quaternion.identity;
            Draining = false;
        }

        void OnDisable() { if (Draining) FinishDrain(); }
        void OnDestroy()
        {
            foreach (var damper in _dampers.Values) damper.Gauge.Dispose();
            if (I == this) I = null;
        }
    }
}
