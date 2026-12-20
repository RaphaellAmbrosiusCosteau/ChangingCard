using UnityEngine;

namespace ChangingCard.Environment
{
    /// <summary>
    /// Прокручивает текстуру материала через MaterialPropertyBlock (например, пейзаж за окном поезда),
    /// не изменяя сам ассет материала.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TextureScroller : MonoBehaviour
    {
        [Tooltip("Рендерер, текстура которого прокручивается. Если пусто — рендерер на этом объекте.")]
        [SerializeField] private Renderer targetRenderer;

        [Tooltip("Имя свойства текстуры шейдера (для URP Lit/Unlit — _BaseMap).")]
        [SerializeField] private string textureProperty = "_BaseMap";

        [Tooltip("Скорость прокрутки в долях текстуры в секунду.")]
        [SerializeField] private Vector2 scrollSpeed = new Vector2(0.01f, 0f);

        private MaterialPropertyBlock propertyBlock;
        private int scaleOffsetId;
        private Vector4 baseScaleOffset;
        private Vector2 offset;

        /// <summary>
        /// Кэширует рендерер и исходные масштаб и смещение текстуры.
        /// </summary>
        private void Awake()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponent<Renderer>();
            }

            propertyBlock = new MaterialPropertyBlock();
            scaleOffsetId = Shader.PropertyToID(textureProperty + "_ST");
            if (targetRenderer != null && targetRenderer.sharedMaterial != null && targetRenderer.sharedMaterial.HasProperty(scaleOffsetId))
            {
                baseScaleOffset = targetRenderer.sharedMaterial.GetVector(scaleOffsetId);
            }
            else
            {
                baseScaleOffset = new Vector4(1f, 1f, 0f, 0f);
            }
        }

        /// <summary>
        /// Сдвигает текстуру на величину, пропорциональную времени кадра.
        /// </summary>
        private void Update()
        {
            if (targetRenderer == null)
            {
                return;
            }

            offset.x = Mathf.Repeat(offset.x + scrollSpeed.x * Time.deltaTime, 1f);
            offset.y = Mathf.Repeat(offset.y + scrollSpeed.y * Time.deltaTime, 1f);
            ApplyOffset();
        }

        /// <summary>
        /// Снимает переопределение при отключении, возвращая исходный вид материала.
        /// </summary>
        private void OnDisable()
        {
            if (targetRenderer != null)
            {
                targetRenderer.SetPropertyBlock(null);
            }
        }

        /// <summary>
        /// Записывает текущее смещение текстуры в блок свойств рендерера.
        /// </summary>
        private void ApplyOffset()
        {
            targetRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetVector(scaleOffsetId, new Vector4(baseScaleOffset.x, baseScaleOffset.y, baseScaleOffset.z + offset.x, baseScaleOffset.w + offset.y));
            targetRenderer.SetPropertyBlock(propertyBlock);
        }
    }
}
