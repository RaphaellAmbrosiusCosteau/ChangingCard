using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Небольшой значок способности на карте. Правый клик по нему открывает описание способности;
    /// у карты без способности значок скрыт вместе со своим коллайдером, поэтому фиктивных значков нет.
    /// Коллайдер значка чуть выступает над лицевой стороной, чтобы луч указателя попадал в него раньше карты.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleAbilityIcon : MonoBehaviour
    {
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [Tooltip("Карта, которой принадлежит значок.")]
        [SerializeField] private BattleCardView owner;

        [Tooltip("Изображение значка.")]
        [SerializeField] private Renderer iconRenderer;

        [Tooltip("Коллайдер для правого клика.")]
        [SerializeField] private Collider hitCollider;

        private MaterialPropertyBlock block;
        private bool hasIcon;
        private bool interactable = true;

        /// <summary>Карта значка.</summary>
        public BattleCardView Owner => owner;

        /// <summary>Есть ли у карты способность (значок виден).</summary>
        public bool HasIcon => hasIcon;

        /// <summary>
        /// Назначает части значка (используется генератором префаба карты).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="renderer">Рендерер оформляемого объекта.</param>
        /// <param name="collider">Коллайдер для взаимодействия с объектом.</param>
        public void Configure(BattleCardView card, Renderer renderer, Collider collider)
        {
            owner = card;
            iconRenderer = renderer;
            hitCollider = collider;
        }

        /// <summary>
        /// Показывает значок способности или скрывает его, если способности нет.
        /// </summary>
        /// <param name="sprite">Спрайт для интерфейса.</param>
        public void SetIcon(Sprite sprite)
        {
            hasIcon = sprite != null;
            if (iconRenderer != null)
            {
                iconRenderer.enabled = hasIcon;
                if (hasIcon)
                {
                    block ??= new MaterialPropertyBlock();
                    iconRenderer.GetPropertyBlock(block);
                    block.SetTexture(BaseMapId, sprite.texture);
                    iconRenderer.SetPropertyBlock(block);
                }
            }

            UpdateCollider();
        }

        /// <summary>
        /// Разрешает правый клик по значку вместе с выбором самой карты.
        /// </summary>
        /// <param name="value">Значение, которое следует применить.</param>
        public void SetInteractable(bool value)
        {
            interactable = value;
            UpdateCollider();
        }

        /// <summary>Подгоняет коллайдер под размеры значка способности.</summary>
        private void UpdateCollider()
        {
            if (hitCollider != null)
            {
                hitCollider.enabled = hasIcon && interactable;
            }
        }
    }
}
