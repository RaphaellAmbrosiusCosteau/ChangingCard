using TMPro;
using UnityEngine;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Одна физическая карта на столе меню: надпись, необязательная картинка (портрет босса, значок предмета)
    /// и короткая подпись внизу. Плавно перемещается к назначенной позе, при наведении приподнимается и чуть поворачивается,
    /// выбранная карта обведена золотой каймой, закрытая — приглушена. Недоступная функция отвечает покачиванием.
    /// О камере, вводе, сценах и правилах ничего не знает.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuCard : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");

        // Лицевая сторона префаба: 0.075 × 0.105 м, смотрит в -Z.
        private const float FaceWidth = 0.075f;
        private const float FaceHeight = 0.105f;
        private const float FaceDepth = -0.0016f;

        // Закрытая картинка темнее и полупрозрачна (у значков), чтобы отличаться от открытой издалека.
        private static readonly Color LockedPictureColor = new Color(0.32f, 0.30f, 0.29f, 0.75f);

        [Header("References")]
        [Tooltip("Старая подпись TextMesh из префаба: скрывается, надписи рисует TextMeshPro.")]
        [SerializeField] private TextMesh label;

        [Tooltip("Рендерер тела карты (для приглушения закрытых карт).")]
        [SerializeField] private Renderer bodyRenderer;

        [Tooltip("Коллайдер для выбора мышью.")]
        [SerializeField] private Collider hitCollider;

        [Header("Text")]
        [Tooltip("Цвет надписи.")]
        [SerializeField] private Color labelColor = new Color(0.22f, 0.13f, 0.08f, 1f);

        [Tooltip("Цвет подписи внизу карты.")]
        [SerializeField] private Color captionColor = new Color(0.45f, 0.16f, 0.10f, 1f);

        [Tooltip("Цвет надписи закрытой или недоступной карты.")]
        [SerializeField] private Color unavailableLabelColor = new Color(0.28f, 0.26f, 0.24f, 1f);

        [Header("Motion")]
        [Tooltip("Время сглаживания перемещения, секунды.")]
        [SerializeField, Min(0.01f)] private float moveSmoothTime = 0.12f;

        [Tooltip("Время сглаживания поворота, секунды.")]
        [SerializeField, Min(0.01f)] private float rotationSmoothTime = 0.08f;

        [Tooltip("Подъём карты при наведении, метры (в масштабе карты 1).")]
        [SerializeField, Min(0f)] private float hoverLift = 0.014f;

        [Tooltip("Поворот карты при наведении, градусы.")]
        [SerializeField] private float hoverTwist = 3f;

        [Header("State")]
        [Tooltip("Оттенок тела закрытой или недоступной карты.")]
        [SerializeField] private Color unavailableTint = new Color(0.48f, 0.45f, 0.42f, 1f);

        [Tooltip("Цвет каймы выбранной карты.")]
        [SerializeField] private Color selectedRimColor = new Color(0.95f, 0.72f, 0.28f, 1f);

        [Tooltip("Длительность покачивания при выборе недоступной карты, секунды.")]
        [SerializeField, Min(0.01f)] private float shakeDuration = 0.35f;

        [Tooltip("Амплитуда покачивания, градусы.")]
        [SerializeField, Min(0f)] private float shakeAngle = 7f;

        private MaterialPropertyBlock propertyBlock;
        private TextMeshPro title;
        private TextMeshPro caption;
        private Renderer picture;
        private Renderer rim;
        private Vector3 hoverAxis = Vector3.up;
        private Vector3 targetLocalPosition;
        private Quaternion targetLocalRotation = Quaternion.identity;
        private Vector3 velocity;
        private float shakeRemaining;
        private bool isHovered;
        private bool isLocked;
        private bool hasPicture;
        private bool hasTarget;

        /// <summary>Описание карты стола (null — карта раскладки раздела).</summary>
        public MenuCardDefinition Definition { get; private set; }

        /// <summary>Ключ карты раскладки раздела (Id босса, предмета или действия).</summary>
        public string Key { get; private set; }

        /// <summary>Можно ли выбрать функцию этой карты стола.</summary>
        public bool IsPlayable => Definition == null || Definition.IsPlayable;

        /// <summary>
        /// Связывает карту стола с описанием из конфигурации меню.
        /// </summary>
        /// <param name="cardDefinition">Исходное определение карты.</param>
        public void Bind(MenuCardDefinition cardDefinition)
        {
            Definition = cardDefinition;
            Key = cardDefinition.Action.ToString();
            Show("MenuCard_" + cardDefinition.Label, cardDefinition.Label);
            SetLocked(!cardDefinition.IsPlayable);
        }

        /// <summary>
        /// Связывает карту раскладки раздела с ключом и надписью.
        /// </summary>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        /// <param name="text">Текст отображаемой надписи.</param>
        public void Bind(string key, string text)
        {
            Definition = null;
            Key = key;
            Show("ChoiceCard_" + key, text);
            SetLocked(false);
        }

        /// <summary>
        /// Короткая подпись внизу карты (пусто — без подписи).
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        public void SetCaption(string text)
        {
            EnsureInitialized();
            caption.text = text ?? string.Empty;
        }

        /// <summary>
        /// Картинка на лицевой стороне (null — без картинки): часть текстуры uvRect, вписанная в верхнюю часть карты.
        /// </summary>
        /// <param name="texture">Текстура.</param>
        /// <param name="uvRect">Видимая часть текстуры (0..1).</param>
        /// <param name="material">Материал картинки (непрозрачный портрет или прозрачный значок).</param>
        public void SetPicture(Texture texture, Rect uvRect, Material material)
        {
            EnsureInitialized();
            hasPicture = texture != null && material != null;
            picture.gameObject.SetActive(hasPicture);
            if (hasPicture)
            {
                picture.sharedMaterial = material;
                float aspect = texture.width * uvRect.width / Mathf.Max(1f, texture.height * uvRect.height);
                Vector2 box = new Vector2(FaceWidth * 0.8f, FaceHeight * 0.52f);
                Vector2 size = aspect >= box.x / box.y ? new Vector2(box.x, box.x / aspect) : new Vector2(box.y * aspect, box.y);
                picture.transform.localScale = new Vector3(size.x, size.y, 1f);
                var block = new MaterialPropertyBlock();
                block.SetTexture(BaseMapId, texture);
                block.SetVector(BaseMapStId, new Vector4(uvRect.width, uvRect.height, uvRect.x, uvRect.y));
                block.SetColor(BaseColorId, isLocked ? LockedPictureColor : Color.white);
                picture.SetPropertyBlock(block);
            }

            LayoutText();
        }

        /// <summary>
        /// Отмечает выбранную карту золотой каймой.
        /// </summary>
        /// <param name="selected">Текущий выбранный элемент.</param>
        public void SetSelected(bool selected)
        {
            EnsureInitialized();
            rim.gameObject.SetActive(selected);
        }

        /// <summary>
        /// Приглушает закрытую карту (её всё равно можно нажать — причину покажет сообщение).
        /// </summary>
        /// <param name="locked">Признак заблокированного действия.</param>
        public void SetLocked(bool locked)
        {
            EnsureInitialized();
            isLocked = locked;
            ApplyTint();
            title.color = locked ? unavailableLabelColor : labelColor;
            caption.color = locked ? unavailableLabelColor : captionColor;
            if (hasPicture)
            {
                var block = new MaterialPropertyBlock();
                picture.GetPropertyBlock(block);
                block.SetColor(BaseColorId, locked ? LockedPictureColor : Color.white);
                picture.SetPropertyBlock(block);
            }
        }

        /// <summary>
        /// Ось подъёма при наведении в собственных осях карты (для карты, лежащей на столе, — нормаль лицевой стороны,
        /// Vector3.back) и высота подъёма в метрах.
        /// </summary>
        /// <param name="localAxis">Локальная ось перемещения или вращения.</param>
        /// <param name="lift">Высота подъёма объекта.</param>
        public void SetHoverAxis(Vector3 localAxis, float lift)
        {
            hoverAxis = localAxis;
            hoverLift = Mathf.Max(0f, lift);
        }

        /// <summary>
        /// Включает или выключает возможность выбрать карту мышью.
        /// </summary>
        /// <param name="interactable">Признак доступности взаимодействия.</param>
        public void SetInteractable(bool interactable)
        {
            if (hitCollider != null)
            {
                hitCollider.enabled = interactable;
            }

            if (!interactable)
            {
                isHovered = false;
            }
        }

        /// <summary>
        /// Отмечает, находится ли над картой указатель.
        /// </summary>
        /// <param name="hovered">Признак наведения указателя.</param>
        public void SetHovered(bool hovered)
        {
            isHovered = hovered;
        }

        /// <summary>
        /// Плавно перемещает карту к позе относительно нового родителя, сохраняя текущее мировое положение как старт.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="localPosition">Позиция относительно родителя.</param>
        /// <param name="localRotation">Поворот относительно родителя.</param>
        public void MoveTo(Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            if (transform.parent != parent)
            {
                transform.SetParent(parent, true);
                velocity = Vector3.zero;
            }

            targetLocalPosition = localPosition;
            targetLocalRotation = localRotation;
            hasTarget = true;
        }

        /// <summary>
        /// Мгновенно ставит карту в позу относительно родителя.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="localPosition">Позиция относительно родителя.</param>
        /// <param name="localRotation">Поворот относительно родителя.</param>
        public void SnapTo(Transform parent, Vector3 localPosition, Quaternion localRotation)
        {
            transform.SetParent(parent, false);
            transform.localPosition = localPosition;
            transform.localRotation = localRotation;
            targetLocalPosition = localPosition;
            targetLocalRotation = localRotation;
            velocity = Vector3.zero;
            hasTarget = true;
        }

        /// <summary>
        /// Короткое покачивание, сообщающее, что функция сейчас недоступна.
        /// </summary>
        public void PlayUnavailableFeedback()
        {
            shakeRemaining = shakeDuration;
        }

        /// <summary>Подготавливает визуальные компоненты карты меню.</summary>
        private void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>Обновляет положение и анимацию карты меню.</summary>
        private void Update()
        {
            if (hasTarget)
            {
                AnimateTowardsTarget(Time.deltaTime);
            }
        }

        /// <summary>Выводит надпись на карте меню.</summary>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="text">Текст отображаемой надписи.</param>
        private void Show(string objectName, string text)
        {
            EnsureInitialized();
            name = objectName;
            title.text = text;
            caption.text = string.Empty;
            hasPicture = false;
            picture.gameObject.SetActive(false);
            rim.gameObject.SetActive(false);
            LayoutText();
        }

        /// <summary>
        /// Однократно создаёт надписи, картинку и кайму на лицевой стороне.
        /// </summary>
        private void EnsureInitialized()
        {
            if (propertyBlock != null)
            {
                return;
            }

            propertyBlock = new MaterialPropertyBlock();
            if (label != null)
            {
                label.gameObject.SetActive(false);
            }

            title = CreateText("Title", FontStyles.Bold);
            caption = CreateText("Caption", FontStyles.Italic);

            picture = CreateQuad("Picture", new Vector3(0f, FaceHeight * 0.14f, FaceDepth));
            picture.gameObject.SetActive(false);

            // Кайма — пластина чуть больше карты внутри её толщины: сверху видна только золотая полоска по краю.
            rim = CreateQuad("SelectedRim", new Vector3(0f, 0f, 0.001f));
            rim.transform.localScale = new Vector3(FaceWidth + 0.008f, FaceHeight + 0.008f, 1f);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit != null)
            {
                rim.sharedMaterial = new Material(unlit) { name = "MenuCardRim", color = selectedRimColor };
                rim.sharedMaterial.SetColor(BaseColorId, selectedRimColor);
            }

            rim.gameObject.SetActive(false);
            LayoutText();
        }

        /// <summary>Создаёт объект надписи на карте меню.</summary>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        private TextMeshPro CreateText(string objectName, FontStyles style)
        {
            var text = new GameObject(objectName, typeof(RectTransform)).AddComponent<TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.alignment = TextAlignmentOptions.Center;
            text.fontStyle = style;
            text.enableAutoSizing = true;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Truncate;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Создаёт плоскость оформления карты в заданной позиции.</summary>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="localPosition">Позиция относительно родителя.</param>
        private Renderer CreateQuad(string objectName, Vector3 localPosition)
        {
            GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = objectName;
            Destroy(quad.GetComponent<Collider>());
            quad.transform.SetParent(transform, false);
            quad.transform.localPosition = localPosition;
            return quad.GetComponent<Renderer>();
        }

        /// <summary>
        /// С картинкой надпись — под ней, без картинки — по центру карты; подпись всегда внизу.
        /// </summary>
        private void LayoutText()
        {
            if (title == null)
            {
                return;
            }

            float width = FaceWidth * 0.84f;
            Place(title, hasPicture ? new Vector2(0f, -FaceHeight * 0.22f) : new Vector2(0f, FaceHeight * 0.04f),
                  hasPicture ? new Vector2(width, FaceHeight * 0.14f) : new Vector2(width, FaceHeight * 0.46f), 0.035f, hasPicture ? 0.085f : 0.12f);
            Place(caption, new Vector2(0f, -FaceHeight * 0.375f), new Vector2(width, FaceHeight * 0.1f), 0.03f, 0.06f);
        }

        /// <summary>Размещает и ограничивает размер надписи карты.</summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="minSize">Минимальный размер.</param>
        /// <param name="maxSize">Максимальный размер.</param>
        private static void Place(TextMeshPro text, Vector2 position, Vector2 size, float minSize, float maxSize)
        {
            text.rectTransform.localPosition = new Vector3(position.x, position.y, FaceDepth - 0.0004f);
            text.rectTransform.sizeDelta = size;
            text.fontSizeMin = minSize;
            text.fontSizeMax = maxSize;
        }

        /// <summary>Плавно перемещает карту к целевой позиции.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private void AnimateTowardsTarget(float deltaTime)
        {
            Vector3 lift = isHovered ? targetLocalRotation * hoverAxis * hoverLift : Vector3.zero;
            transform.localPosition = Vector3.SmoothDamp(transform.localPosition, targetLocalPosition + lift, ref velocity, moveSmoothTime, Mathf.Infinity, deltaTime);

            Quaternion twist = isHovered ? Quaternion.Euler(0f, 0f, hoverTwist) : Quaternion.identity;
            Quaternion goalRotation = targetLocalRotation * twist * EvaluateShake(deltaTime);
            transform.localRotation = Quaternion.Slerp(transform.localRotation, goalRotation, 1f - Mathf.Exp(-deltaTime / rotationSmoothTime));
        }

        /// <summary>Вычисляет текущее смещение в анимации покачивания карты.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private Quaternion EvaluateShake(float deltaTime)
        {
            if (shakeRemaining <= 0f)
            {
                return Quaternion.identity;
            }

            shakeRemaining = Mathf.Max(0f, shakeRemaining - deltaTime);
            float progress = 1f - shakeRemaining / shakeDuration;
            float angle = Mathf.Sin(progress * Mathf.PI * 6f) * shakeAngle * (1f - progress);
            return Quaternion.Euler(0f, 0f, angle);
        }

        /// <summary>
        /// Приглушает тело закрытой карты через MaterialPropertyBlock, не изменяя материалы.
        /// </summary>
        private void ApplyTint()
        {
            if (bodyRenderer == null)
            {
                return;
            }

            propertyBlock.Clear();
            if (isLocked)
            {
                propertyBlock.SetColor(BaseColorId, unavailableTint);
            }

            bodyRenderer.SetPropertyBlock(propertyBlock);
        }

        /// <summary>Освобождает созданные при оформлении карты ресурсы.</summary>
        private void OnDestroy()
        {
            if (rim != null && rim.sharedMaterial != null)
            {
                Destroy(rim.sharedMaterial);
            }
        }
    }
}
