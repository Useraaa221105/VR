using UnityEngine;

namespace Podz
{
    public sealed class KitchenPreparation : MonoBehaviour
    {
        // Рабочие поверхности и их зоны остаются полноразмерными. Между
        // зонами 5 см, между правым бортиком доски и чугунной решёткой 13 см.
        internal const float BoardX = -.64f, GrillX = .06f;
        internal static readonly Bounds BoardArea = new Bounds(new Vector3(BoardX, 1.05f, 2.55f), new Vector3(.7f,.35f,.55f));
        internal static readonly Bounds GrillArea = new Bounds(new Vector3(GrillX, 1.05f, 2.55f), new Vector3(.6f,.35f,.55f));

        public Bounds Sink = new Bounds(new Vector3(-2.3f, 1.1f, 2.55f), new Vector3(.7f,.45f,.6f));
        public Bounds Board = BoardArea;
        public Bounds Grill = GrillArea;

        // Старые префабы хранят и центры зон, и отдельные физические бортики.
        // Сдвигаем их вместе только на экземпляре. На новом префабе сдвиг нулевой.
        internal void ArrangeStations()
        {
            Align(ref Board, BoardX, "Board", "BoardRimN", "BoardRimW", "BoardRimE");
            Align(ref Grill, GrillX, "Grill");
        }

        void Align(ref Bounds area, float x, params string[] parts)
        {
            var delta = Vector3.right * (x - area.center.x);
            if (delta == Vector3.zero) return;
            foreach (var name in parts)
            {
                var part = transform.Find(name);
                if (part != null) part.localPosition += delta;
            }
            area.center += delta;
        }

        public Bounds WorldBounds(Bounds box)
        {
            var result = new Bounds(transform.TransformPoint(box.center), Vector3.zero);
            for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                    for (int z = -1; z <= 1; z += 2)
                        result.Encapsulate(transform.TransformPoint(box.center + Vector3.Scale(box.extents, new Vector3(x,y,z))));
            return result;
        }
    }
}
