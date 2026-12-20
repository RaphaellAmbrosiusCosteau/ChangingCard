using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Жетон предмета на столе (существующие ячейки ConsumableSlot): вариант расходника раунда
    /// или активный предмет. Показывает только сам предмет — жетон с небольшим значком — и его доступность;
    /// левый клик применяет предмет, правый открывает краткое описание (его выбирает контроллер боя).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleItemTokenView : MonoBehaviour
    {
        /// <summary>
        /// Что изображает жетон.
        /// </summary>
        public enum Kind
        {
            /// <summary>Вариант расходника (индекс в предложении раунда).</summary>
            Consumable,

            /// <summary>Активный предмет.</summary>
            ActiveItem
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [SerializeField] private Kind kind;
        [Tooltip("Индекс варианта расходника.")]
        [SerializeField, Min(0)] private int index;
        [SerializeField] private Renderer tokenRenderer;
        [Tooltip("Значок предмета на жетоне.")]
        [SerializeField] private Renderer iconRenderer;
        [SerializeField] private Collider hitCollider;
        [SerializeField] private Color availableColor = new Color(0.86f, 0.70f, 0.40f, 1f);
        [SerializeField] private Color unavailableColor = new Color(0.32f, 0.27f, 0.22f, 1f);
        [SerializeField] private Color availableIconTint = Color.white;
        [SerializeField] private Color unavailableIconTint = new Color(0.55f, 0.52f, 0.48f, 1f);

        private MaterialPropertyBlock block;

        /// <summary>Вид жетона.</summary>
        public Kind TokenKind => kind;

        /// <summary>Индекс варианта расходника.</summary>
        public int Index => index;

        /// <summary>Мировая точка значка (для всплывающего описания).</summary>
        public Vector3 IconPoint => iconRenderer != null ? iconRenderer.bounds.center : transform.position;

        /// <summary>
        /// Назначает параметры жетона (используется настройкой сцены).
        /// </summary>
        /// <param name="newKind">Тип действия или объекта, определяющий его обработку.</param>
        /// <param name="newIndex">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="newRenderer">Рендерер оформляемого объекта.</param>
        /// <param name="newIcon">Рендерер значка для жетона.</param>
        /// <param name="collider">Коллайдер для взаимодействия с объектом.</param>
        public void Configure(Kind newKind, int newIndex, Renderer newRenderer, Renderer newIcon, Collider collider)
        {
            kind = newKind;
            index = newIndex;
            tokenRenderer = newRenderer;
            iconRenderer = newIcon;
            hitCollider = collider;
        }

        /// <summary>
        /// Показывает жетон со значком или скрывает его, если значка нет (предмета нет).
        /// </summary>
        /// <param name="icon">Значок предмета; null — скрыть жетон.</param>
        /// <param name="available">Можно ли применить предмет сейчас.</param>
        public void Show(Sprite icon, bool available)
        {
            block ??= new MaterialPropertyBlock();
            bool visible = icon != null;
            if (tokenRenderer != null)
            {
                tokenRenderer.enabled = visible;
                tokenRenderer.GetPropertyBlock(block);
                block.SetColor(BaseColorId, available ? availableColor : unavailableColor);
                tokenRenderer.SetPropertyBlock(block);
            }

            if (iconRenderer != null)
            {
                iconRenderer.enabled = visible;
                if (visible)
                {
                    iconRenderer.GetPropertyBlock(block);
                    block.SetTexture(BaseMapId, icon.texture);
                    block.SetColor(BaseColorId, available ? availableIconTint : unavailableIconTint);
                    iconRenderer.SetPropertyBlock(block);
                }
            }

            if (hitCollider != null)
            {
                hitCollider.enabled = visible;
            }
        }
    }
}
