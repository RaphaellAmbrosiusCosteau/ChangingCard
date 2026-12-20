using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Портрет босса за стойкой: показывает оформление текущей фазы (портрет и оттенок) через MaterialPropertyBlock,
    /// не меняя общий материал. При переходе фазы портрет меняется с задержкой (под затемнением), коротко вспыхивает
    /// и вздрагивает. Пропорции объекта подстраиваются под портрет фазы, если он отличается от исходного.
    /// Правил боя не знает — показывает переданные данные.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Renderer))]
    public sealed class BossPortraitView : MonoBehaviour
    {
        /// <summary>Имя объекта портрета в сцене салуна (для поиска, если ссылка не назначена).</summary>
        public const string SceneObjectName = "BossPortrait";

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [Tooltip("Длительность вспышки и дрожи при смене фазы, секунды.")]
        [SerializeField, Min(0f)] private float shakeDuration = 0.5f;

        [Tooltip("Размах дрожи при смене фазы, метры.")]
        [SerializeField, Min(0f)] private float shakeAmplitude = 0.01f;

        [Tooltip("Цвет вспышки при смене фазы.")]
        [SerializeField] private Color flashColor = new Color(1f, 0.55f, 0.45f, 1f);

        private Renderer target;
        private MaterialPropertyBlock block;
        private Vector3 basePosition;
        private Vector3 baseScale;
        private float baseAspect;
        private Texture shownTexture;
        private Color shownTint = Color.white;
        private Texture pendingTexture;
        private Color pendingTint;
        private float pendingDelay = -1f;
        private float shake;

        /// <summary>Показанный портрет (null — портрет общего материала).</summary>
        public Texture ShownTexture => shownTexture;

        /// <summary>Показанный оттенок.</summary>
        public Color ShownTint => shownTint;

        /// <summary>
        /// Находит портрет босса в открытых сценах: компонент или объект с именем <see cref="SceneObjectName"/>
        /// (тогда компонент добавляется во время игры, сцена не меняется).
        /// </summary>
        /// <returns>Портрет или null, если в сцене его нет.</returns>
        public static BossPortraitView FindInScene()
        {
            var existing = FindAnyObjectByType<BossPortraitView>();
            if (existing != null)
            {
                return existing;
            }

            GameObject named = GameObject.Find(SceneObjectName);
            return named != null && named.GetComponent<Renderer>() != null ? named.AddComponent<BossPortraitView>() : null;
        }

        /// <summary>
        /// Сразу показывает портрет и оттенок (без анимации). Отложенная смена отменяется.
        /// </summary>
        /// <param name="texture">Текстура оформления объекта.</param>
        /// <param name="tint">Оттенок оформления.</param>
        public void Show(Texture texture, Color tint)
        {
            pendingDelay = -1f;
            Apply(texture, tint);
        }

        /// <summary>
        /// Меняет портрет через паузу (под затемнением перехода), затем коротко вспыхивает и вздрагивает.
        /// </summary>
        /// <param name="delay">Задержка до следующего этапа в секундах.</param>
        /// <param name="texture">Текстура оформления объекта.</param>
        /// <param name="tint">Оттенок оформления.</param>
        public void ShowAfter(float delay, Texture texture, Color tint)
        {
            pendingTexture = texture;
            pendingTint = tint;
            pendingDelay = Mathf.Max(0f, delay);
        }

        /// <summary>Подготавливает рендерер портрета босса.</summary>
        private void Awake()
        {
            Initialize();
        }

        /// <summary>Обновляет переход между портретами фаз босса.</summary>
        private void Update()
        {
            if (pendingDelay >= 0f)
            {
                pendingDelay -= Time.deltaTime;
                if (pendingDelay < 0f)
                {
                    Apply(pendingTexture, pendingTint);
                    shake = 1f;
                }
            }

            if (shake <= 0f)
            {
                return;
            }

            shake = Mathf.Max(0f, shake - Time.deltaTime / Mathf.Max(0.01f, shakeDuration));
            float offset = Mathf.Sin(Time.time * 70f) * shakeAmplitude * shake;
            transform.localPosition = basePosition + new Vector3(offset, 0f, 0f);
            Paint(Color.Lerp(shownTint, flashColor, shake * 0.8f));
            if (shake <= 0f)
            {
                transform.localPosition = basePosition;
            }
        }

        /// <summary>Получает рендерер и исходные параметры портрета.</summary>
        private void Initialize()
        {
            if (target != null)
            {
                return;
            }

            target = GetComponent<Renderer>();
            block = new MaterialPropertyBlock();
            basePosition = transform.localPosition;
            baseScale = transform.localScale;
            Texture original = target.sharedMaterial != null && target.sharedMaterial.HasProperty(BaseMapId) ? target.sharedMaterial.GetTexture(BaseMapId) : null;
            baseAspect = Aspect(original, baseScale.x / Mathf.Max(0.0001f, baseScale.y));
        }

        /// <summary>Назначает портрету текстуру и оттенок.</summary>
        /// <param name="texture">Текстура оформления объекта.</param>
        /// <param name="tint">Оттенок оформления.</param>
        private void Apply(Texture texture, Color tint)
        {
            Initialize();
            shownTexture = texture;
            shownTint = tint;
            float aspect = Aspect(texture, baseAspect);
            transform.localScale = new Vector3(baseScale.x * aspect / baseAspect, baseScale.y, baseScale.z);
            Paint(tint);
        }

        /// <summary>Применяет цвет к материалу портрета.</summary>
        /// <param name="tint">Оттенок оформления.</param>
        private void Paint(Color tint)
        {
            target.GetPropertyBlock(block);
            if (shownTexture != null)
            {
                block.SetTexture(BaseMapId, shownTexture);
            }

            block.SetColor(BaseColorId, tint);
            target.SetPropertyBlock(block);
        }

        /// <summary>Определяет пропорции текстуры, используя запасное значение при её отсутствии.</summary>
        /// <param name="texture">Текстура оформления объекта.</param>
        /// <param name="fallback">Запасное значение при отсутствии основного.</param>
        private static float Aspect(Texture texture, float fallback)
        {
            return texture != null && texture.height > 0 ? texture.width / (float)texture.height : fallback;
        }
    }
}
