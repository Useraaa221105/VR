using UnityEngine;

namespace Podz
{
    /// <summary>Продукты и миски в руке не должны толкать капсулу игрока.</summary>
    public abstract class KitchenGrabItem : GrabItem
    {
        CharacterController _holderBody;
        Collider _solid;

        public override void Grab(HandController hand)
        {
            base.Grab(hand);
            var player = PlayerRig.I;
            if (player == null) return;

            // У готовых префабов и у процедурных предметов одна физическая коробка на корне.
            // Не отключаем сам коллайдер: он нужен доске, котлу, урне и второй руке.
            var body = player.CollisionCapsule;
            var solid = GetComponent<BoxCollider>();
            if (body == null || solid == null || Physics.GetIgnoreCollision(solid, body)) return;
            Physics.IgnoreCollision(solid, body);
            _holderBody = body;
            _solid = solid;
        }

        protected void LateUpdate()
        {
            if (_holderBody == null || IsHeld || _solid == null || !_solid.enabled || !_holderBody.enabled) return;

            // При взгляде вниз или с VR-рукой у груди предмет можно отпустить внутри капсулы.
            // Вернуть контакт сразу — значит вытолкнуть игрока уже на следующем Move().
            var clearance = _holderBody.bounds;
            clearance.Expand(2f * (_holderBody.skinWidth + _solid.contactOffset));
            if (clearance.Intersects(_solid.bounds)) return;

            Physics.IgnoreCollision(_solid, _holderBody, false);
            _holderBody = null;
            _solid = null;
        }
    }
}
