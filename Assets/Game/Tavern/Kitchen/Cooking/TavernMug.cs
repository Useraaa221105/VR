using UnityEngine;

namespace Podz
{
    public sealed class TavernMug : LiquidVessel
    {
        public static TavernMug I { get; private set; }
        protected override Vector3 Grip => new Vector3(0, .098f, -.105f);
        protected override float Height => .182f;
        protected override string VesselName => "Кружка";

        internal static TavernMug Create(Transform counter, Vector3 localHome)
        {
            var mug = new GameObject("TavernMug").AddComponent<TavernMug>();
            mug.Build(counter, localHome, "TavernMug", new Vector3(0, .091f, -.028f), new Vector3(.151f, .182f, .208f));
            I = mug;
            return mug;
        }

        protected override void BuildFallback()
        {
            var wood = new Color(.43f, .23f, .12f);
            Prim.Cyl("Cup", transform, Vector3.up * .085f, new Vector3(.149f, .165f, .149f), wood);
            Prim.Cyl("Handle", transform, Grip, new Vector3(.025f, .11f, .025f), wood);
            for (int side = -1; side <= 1; side += 2)
                Prim.Cyl("Loop", transform, Grip + new Vector3(0, side * .046f, .017f), new Vector3(.024f, .05f, .024f), wood, new Vector3(90, 0, 0));
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();
            if (I == this) I = null;
        }
    }
}
