using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>Отмечает линию стороны на столе и предоставляет позицию карты.</summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class BattleLaneView : MonoBehaviour
    {
        [SerializeField] private BattleSide side;
        [SerializeField, Min(0)] private int laneIndex;
        [SerializeField] private Transform cardAnchor;
        [SerializeField] private BoxCollider hitCollider;

        /// <summary>Сторона, которой принадлежит линия.</summary>
        public BattleSide Side => side;

        /// <summary>Индекс линии слева направо.</summary>
        public int LaneIndex => laneIndex;

        /// <summary>Точка в центре линии над поверхностью стола.</summary>
        public Vector3 CardPosition => cardAnchor != null
            ? cardAnchor.position
            : hitCollider.bounds.center + Vector3.up * (hitCollider.bounds.extents.y + 0.045f);
    }
}
