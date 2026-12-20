using TMPro;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Физическая карта боя. На ней напечатано только нужное для решения: имя, портрет, стоимость,
    /// атака, здоровье и небольшой значок способности (описание открывается правым кликом по значку).
    /// Перемещается короткими «перелётами» к назначенной позе (в руке или на столе) и показывает отклики:
    /// подсветку и увеличение при наведении, покачивание при отказе, удар-«рогатку» при атаке,
    /// толчок и вспышку при уроне, быстрый отскок в сторону при уклонении. Правил боя не знает.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleCardView : MonoBehaviour
    {
        /// <summary>
        /// Вид подсветки рамки карты.
        /// </summary>
        public enum Highlight
        {
            /// <summary>Без подсветки.</summary>
            None,

            /// <summary>Под указателем.</summary>
            Hover,

            /// <summary>Выбрана.</summary>
            Selected,

            /// <summary>Допустимая цель.</summary>
            Target
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");

        [Header("Renderers")]
        [Tooltip("Тело карты (модель карты меню).")]
        [SerializeField] private Renderer bodyRenderer;

        [Tooltip("Иллюстрация.")]
        [SerializeField] private Renderer portraitRenderer;

        [Tooltip("Полоса имени цвета фракции.")]
        [SerializeField] private Renderer bandRenderer;

        [Tooltip("Рамка подсветки за картой.")]
        [SerializeField] private Renderer highlightRenderer;

        [Tooltip("Плашка стоимости.")]
        [SerializeField] private Renderer costBadge;

        [Tooltip("Плашка атаки.")]
        [SerializeField] private Renderer attackBadge;

        [Tooltip("Плашка здоровья.")]
        [SerializeField] private Renderer healthBadge;

        [Tooltip("Значок способности (скрыт у карты без способности).")]
        [SerializeField] private BattleAbilityIcon abilityIcon;

        [Header("Texts")]
        [SerializeField] private TMP_Text nameText;
        [SerializeField] private TMP_Text costText;
        [SerializeField] private TMP_Text attackText;
        [SerializeField] private TMP_Text healthText;
        [SerializeField] private TMP_Text statusText;

        [Header("Interaction")]
        [Tooltip("Коллайдер для выбора мышью.")]
        [SerializeField] private Collider hitCollider;

        [Header("Colors")]
        [SerializeField] private Color costColor = new Color(0.20f, 0.28f, 0.45f, 1f);
        [SerializeField] private Color attackColor = new Color(0.55f, 0.16f, 0.12f, 1f);
        [SerializeField] private Color healthColor = new Color(0.20f, 0.40f, 0.18f, 1f);
        [SerializeField] private Color hoverGlow = new Color(0.95f, 0.85f, 0.55f, 1f);
        [SerializeField] private Color selectedGlow = new Color(1f, 0.70f, 0.20f, 1f);
        [SerializeField] private Color targetGlow = new Color(0.95f, 0.30f, 0.20f, 1f);
        [SerializeField] private Color dimTint = new Color(0.62f, 0.60f, 0.58f, 1f);
        [Tooltip("Значок стоимости карты, которую сейчас нельзя сыграть.")]
        [SerializeField] private Color unavailableCostColor = new Color(0.36f, 0.33f, 0.31f, 1f);
        [SerializeField] private Color unavailableCostTextColor = new Color(1f, 0.62f, 0.52f, 1f);

        [Header("Flight")]
        [Tooltip("Длительность короткого перелёта (раскладка руки), секунды.")]
        [SerializeField, Min(0.02f)] private float minFlightDuration = 0.12f;
        [Tooltip("Длительность самого дальнего перелёта (из руки на стол), секунды.")]
        [SerializeField, Min(0.02f)] private float maxFlightDuration = 0.24f;
        [Tooltip("Добавка длительности на метр пути, секунды.")]
        [SerializeField, Min(0f)] private float flightSecondsPerMeter = 0.22f;
        [Tooltip("Высота дуги перелёта на метр пути (к зрителю / над столом).")]
        [SerializeField, Min(0f)] private float arcPerMeter = 0.18f;
        [SerializeField, Min(0f)] private float maxArc = 0.05f;

        [Header("Hover")]
        [Tooltip("Подъём карты при наведении (вдоль её верхнего края в руке), метры.")]
        [SerializeField, Min(0f)] private float hoverLift = 0.016f;
        [Tooltip("Увеличение карты под указателем.")]
        [SerializeField, Min(1f)] private float hoverScale = 1.14f;
        [Tooltip("Выдвижение карты под указателем к зрителю, чтобы она перекрывала соседей, метры.")]
        [SerializeField, Min(0f)] private float hoverForward = 0.008f;
        [SerializeField, Min(0.01f)] private float hoverSmoothTime = 0.045f;

        [Header("Feedback")]
        [SerializeField, Min(0.01f)] private float shakeDuration = 0.25f;
        [SerializeField, Min(0f)] private float shakeAngle = 6f;
        [SerializeField, Min(0.01f)] private float flashDuration = 0.28f;

        [Header("Strike (slingshot)")]
        [Tooltip("Оттяжка назад перед ударом, секунды.")]
        [SerializeField, Min(0.01f)] private float windupTime = 0.08f;
        [Tooltip("Рывок к цели, секунды.")]
        [SerializeField, Min(0.01f)] private float strikeTime = 0.07f;
        [Tooltip("Касание цели, секунды.")]
        [SerializeField, Min(0f)] private float contactTime = 0.04f;
        [Tooltip("Возврат на место, секунды.")]
        [SerializeField, Min(0.01f)] private float recoverTime = 0.12f;
        [Tooltip("Оттяжка назад, метры.")]
        [SerializeField, Min(0f)] private float windupDistance = 0.035f;
        [Tooltip("Подъём над столом в момент удара, чтобы карта не цепляла поверхность, метры.")]
        [SerializeField, Min(0f)] private float strikeLift = 0.012f;
        [Tooltip("Толчок карты, получившей удар, метры.")]
        [SerializeField, Min(0f)] private float knockDistance = 0.018f;
        [SerializeField, Min(0.01f)] private float knockDuration = 0.14f;

        [Header("Dodge")]
        [Tooltip("Отскок в сторону при уклонении от удара, метры.")]
        [SerializeField, Min(0f)] private float dodgeDistance = 0.045f;
        [SerializeField, Min(0.01f)] private float dodgeDuration = 0.34f;

        private MaterialPropertyBlock block;

        // Назначенная поза (локально относительно родителя) и текущий перелёт к ней.
        private Vector3 targetLocalPosition;
        private Quaternion targetLocalRotation = Quaternion.identity;
        private float targetScale = 1f;
        private Vector3 flightStartPosition;
        private Quaternion flightStartRotation = Quaternion.identity;
        private float flightStartScale = 1f;
        private float flightElapsed;
        private float flightDuration;
        private float flightArc;
        private bool flightPop;
        private bool hasTarget;

        // Поза без откликов (наведение, удар) — с неё начинается следующий перелёт.
        private Vector3 basePosition;
        private Quaternion baseRotation = Quaternion.identity;
        private float baseScale = 1f;

        private bool isHovered;
        private float hoverBlend;
        private float hoverVelocity;
        private bool isDimmed;
        private bool isCostDiscounted;
        private Highlight highlight;
        private Vector3 hoverAxis = Vector3.up;
        private float shakeRemaining;
        private float flashRemaining;

        private float strikeElapsed = -1f;
        private Vector3 strikeDirection;
        private float strikeReach;
        private float knockElapsed = -1f;
        private Vector3 knockDirection;
        private float dodgeElapsed = -1f;
        private Vector3 dodgeDirection;

        /// <summary>Карта боя, которую показывает этот объект (null — показ карты вне боя, например при сборке колоды).</summary>
        public CardInstance Card { get; private set; }

        /// <summary>Определение показанной карты (в бою — определение <see cref="Card"/>).</summary>
        public CardDefinition Definition { get; private set; }

        /// <summary>Значок способности.</summary>
        public BattleAbilityIcon AbilityIcon => abilityIcon;

        /// <summary>Время от начала удара до касания цели, секунды.</summary>
        public float StrikeImpactDelay => windupTime + strikeTime;

        /// <summary>
        /// Связывает объект с картой боя и заполняет постоянные надписи.
        /// </summary>
        /// <param name="card">Карта боя.</param>
        /// <param name="abilitySprite">Значок способности; null — у карты нет способности.</param>
        public void Bind(CardInstance card, Sprite abilitySprite)
        {
            Card = card;
            Show(card.Definition, abilitySprite);
        }

        /// <summary>
        /// Показывает карту по определению, без карты боя (сборка колоды, просмотр коллекции).
        /// </summary>
        /// <param name="definition">Определение карты.</param>
        /// <param name="abilitySprite">Значок способности; null — у карты нет способности.</param>
        public void BindDefinition(CardDefinition definition, Sprite abilitySprite)
        {
            Card = null;
            Show(definition, abilitySprite);
        }

        /// <summary>Заполняет оформление карты значениями из её определения.</summary>
        /// <param name="definition">Исходное определение создаваемого объекта.</param>
        /// <param name="abilitySprite">Значок способности для оформления карты.</param>
        private void Show(CardDefinition definition, Sprite abilitySprite)
        {
            EnsureInitialized();
            Definition = definition;
            name = "BattleCard_" + definition.DisplayName;
            nameText.text = definition.DisplayName;
            nameText.color = BattleVisuals.Parchment;
            ApplyTint(bandRenderer, BattleVisuals.FactionColor(definition.Faction));
            ApplyTint(costBadge, costColor);
            ApplyTint(attackBadge, attackColor);
            ApplyTint(healthBadge, healthColor);
            if (portraitRenderer != null && definition.Portrait != null)
            {
                portraitRenderer.GetPropertyBlock(block);
                block.SetTexture(BaseMapId, definition.Portrait);
                portraitRenderer.SetPropertyBlock(block);
            }

            if (abilityIcon != null)
            {
                abilityIcon.SetIcon(definition.HasAbilities ? abilitySprite : null);
            }

            SetCost(definition.Cost, false);
            SetStats(definition.Attack, definition.Health, definition.Attack, definition.Health);
            SetStatus(string.Empty, BattleVisuals.Ink);
            SetHighlight(Highlight.None);
        }

        /// <summary>
        /// Показывает текущую стоимость; сниженная стоимость выделяется цветом.
        /// </summary>
        /// <param name="cost">Стоимость розыгрыша карты или оценки действия.</param>
        /// <param name="discounted">Стоимость с учётом скидки.</param>
        public void SetCost(int cost, bool discounted)
        {
            costText.text = cost.ToString();
            isCostDiscounted = discounted;
            ApplyCostColors();
        }

        /// <summary>
        /// Показывает атаку и здоровье; отличие от базовых значений выделяется цветом.
        /// </summary>
        /// <param name="attack">Значение атаки.</param>
        /// <param name="health">Текущее здоровье.</param>
        /// <param name="baseAttack">Атака без действующих модификаторов.</param>
        /// <param name="maxHealth">Максимальное здоровье.</param>
        public void SetStats(int attack, int health, int baseAttack, int maxHealth)
        {
            attackText.text = attack.ToString();
            healthText.text = health.ToString();
            attackText.color = attack > baseAttack ? new Color(0.75f, 1f, 0.65f, 1f) : attack < baseAttack ? new Color(1f, 0.70f, 0.55f, 1f) : BattleVisuals.Parchment;
            healthText.color = health < maxHealth ? new Color(1f, 0.70f, 0.55f, 1f) : BattleVisuals.Parchment;
        }

        /// <summary>
        /// Показывает короткую строку состояния (щит, ослабление, «готовится»).
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        /// <param name="color">Цвет оформления.</param>
        public void SetStatus(string text, Color color)
        {
            if (statusText == null)
            {
                return;
            }

            statusText.text = text;
            statusText.color = color;
        }

        /// <summary>
        /// Помечает карту, которую сейчас нельзя сыграть (например, не хватает энергии):
        /// приглушает корпус и значок стоимости. Причину объясняет короткое сообщение при попытке сыграть.
        /// </summary>
        /// <param name="dimmed">Указывает, требуется ли приглушить оформление.</param>
        public void SetDimmed(bool dimmed)
        {
            if (isDimmed == dimmed)
            {
                return;
            }

            isDimmed = dimmed;
            ApplyTint(bodyRenderer, dimmed ? dimTint : Color.white);
            ApplyCostColors();
        }

        /// <summary>
        /// Включает подсветку рамки.
        /// </summary>
        /// <param name="value">Значение, которое следует применить.</param>
        public void SetHighlight(Highlight value)
        {
            highlight = value;
            UpdateHighlight();
        }

        /// <summary>
        /// Разрешает или запрещает выбор карты мышью (вместе со значком способности).
        /// </summary>
        /// <param name="interactable">Признак доступности взаимодействия.</param>
        public void SetInteractable(bool interactable)
        {
            if (hitCollider != null)
            {
                hitCollider.enabled = interactable;
            }

            if (abilityIcon != null)
            {
                abilityIcon.SetInteractable(interactable);
            }

            if (!interactable)
            {
                SetHovered(false);
            }
        }

        /// <summary>
        /// Отмечает наведение указателя.
        /// </summary>
        /// <param name="hovered">Признак наведения указателя.</param>
        public void SetHovered(bool hovered)
        {
            isHovered = hovered;
            UpdateHighlight();
        }

        /// <summary>
        /// Задаёт направление подъёма при наведении в локальных осях карты:
        /// в руке — вверх по карте, на столе — от поверхности стола.
        /// </summary>
        /// <param name="localAxis">Локальная ось перемещения или вращения.</param>
        public void SetHoverAxis(Vector3 localAxis)
        {
            hoverAxis = localAxis;
        }

        /// <summary>
        /// Коротким перелётом переводит карту в позу относительно нового родителя.
        /// Длительность и высота дуги зависят от расстояния; повторный вызов с той же позой ничего не меняет.
        /// </summary>
        /// <param name="parent">Новый родитель.</param>
        /// <param name="localPosition">Поза относительно родителя.</param>
        /// <param name="localRotation">Поворот относительно родителя.</param>
        /// <param name="scale">Масштаб.</param>
        /// <param name="pop">Небольшой акцент масштаба при прилёте (взятие карты).</param>
        public void MoveTo(Transform parent, Vector3 localPosition, Quaternion localRotation, float scale, bool pop = false)
        {
            bool reparent = transform.parent != parent;
            if (!reparent && hasTarget && localPosition == targetLocalPosition && localRotation == targetLocalRotation && Mathf.Approximately(scale, targetScale))
            {
                return;
            }

            if (reparent || !hasTarget)
            {
                transform.SetParent(parent, true);
                basePosition = transform.localPosition;
                baseRotation = transform.localRotation;
                baseScale = transform.localScale.x / Mathf.Lerp(1f, hoverScale, hoverBlend);
            }

            targetLocalPosition = localPosition;
            targetLocalRotation = localRotation;
            targetScale = scale;
            flightStartPosition = basePosition;
            flightStartRotation = baseRotation;
            flightStartScale = baseScale;
            float distance = Vector3.Distance(parent != null ? parent.TransformPoint(basePosition) : basePosition,
                                              parent != null ? parent.TransformPoint(localPosition) : localPosition);
            flightDuration = Mathf.Clamp(minFlightDuration + distance * flightSecondsPerMeter, minFlightDuration, maxFlightDuration);
            flightArc = Mathf.Min(maxArc, distance * arcPerMeter);
            flightElapsed = 0f;
            flightPop = pop;
            hasTarget = true;
        }

        /// <summary>
        /// Мгновенно ставит карту в позу относительно родителя.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="localPosition">Позиция относительно родителя.</param>
        /// <param name="localRotation">Поворот относительно родителя.</param>
        /// <param name="scale">Масштаб объекта или эффекта.</param>
        public void SnapTo(Transform parent, Vector3 localPosition, Quaternion localRotation, float scale)
        {
            transform.SetParent(parent, false);
            transform.localPosition = basePosition = targetLocalPosition = localPosition;
            transform.localRotation = baseRotation = targetLocalRotation = localRotation;
            transform.localScale = Vector3.one * scale;
            baseScale = targetScale = scale;
            flightDuration = flightElapsed = 0f;
            hasTarget = true;
        }

        /// <summary>
        /// Покачивание, сообщающее об отказе.
        /// </summary>
        public void PlayShake()
        {
            shakeRemaining = shakeDuration;
        }

        /// <summary>
        /// Удар «рогаткой»: короткая оттяжка назад, рывок строго по линии атаки до касания цели
        /// и немедленный возврат. Смещение накладывается поверх позы и не накапливается.
        /// </summary>
        /// <param name="worldDirection">Направление удара в мировых координатах (по линии атаки).</param>
        /// <param name="reach">Насколько карта продвигается к цели, метры.</param>
        public void PlayStrike(Vector3 worldDirection, float reach)
        {
            strikeDirection = worldDirection.sqrMagnitude > 0f ? worldDirection.normalized : Vector3.zero;
            strikeReach = Mathf.Max(0f, reach);
            strikeElapsed = 0f;
        }

        /// <summary>
        /// Короткий толчок назад по направлению пришедшего удара.
        /// </summary>
        /// <param name="worldDirection">Направление в мировых координатах.</param>
        public void PlayKnock(Vector3 worldDirection)
        {
            knockDirection = worldDirection.sqrMagnitude > 0f ? worldDirection.normalized : Vector3.zero;
            knockElapsed = 0f;
        }

        /// <summary>
        /// Уклонение: карта быстро отскакивает в сторону от линии удара и возвращается на место.
        /// </summary>
        /// <param name="worldSideways">Направление отскока в мировых координатах (поперёк линии атаки).</param>
        public void PlayDodge(Vector3 worldSideways)
        {
            dodgeDirection = worldSideways.sqrMagnitude > 0f ? worldSideways.normalized : Vector3.right;
            dodgeElapsed = 0f;
        }

        /// <summary>
        /// Короткая красная вспышка рамки при получении урона.
        /// </summary>
        public void PlayHitFlash()
        {
            flashRemaining = flashDuration;
            UpdateHighlight();
        }

        /// <summary>
        /// Кэширует служебные объекты.
        /// </summary>
        private void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>
        /// Продвигает перелёт, отклики и удар.
        /// </summary>
        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (flashRemaining > 0f)
            {
                flashRemaining -= deltaTime;
                if (flashRemaining <= 0f)
                {
                    UpdateHighlight();
                }
            }

            if (!hasTarget)
            {
                return;
            }

            AdvanceFlight(deltaTime);
            hoverBlend = Mathf.SmoothDamp(hoverBlend, isHovered ? 1f : 0f, ref hoverVelocity, hoverSmoothTime, Mathf.Infinity, deltaTime);

            // Лицевая сторона карты смотрит вдоль -Z, поэтому Vector3.back выдвигает её к зрителю и в руке, и на столе.
            Vector3 hoverOffset = targetLocalRotation * (hoverAxis * hoverLift + Vector3.back * hoverForward) * hoverBlend;
            transform.localPosition = basePosition + hoverOffset;
            transform.localRotation = baseRotation * EvaluateShake(deltaTime);
            transform.localScale = Vector3.one * (baseScale * Mathf.Lerp(1f, hoverScale, hoverBlend));
            transform.position += EvaluateStrike(deltaTime) + EvaluateKnock(deltaTime) + EvaluateDodge(deltaTime);
        }

        /// <summary>Обновляет позицию карты во время перемещения к цели.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private void AdvanceFlight(float deltaTime)
        {
            if (flightElapsed >= flightDuration)
            {
                basePosition = targetLocalPosition;
                baseRotation = targetLocalRotation;
                baseScale = targetScale;
                return;
            }

            flightElapsed += deltaTime;
            float t = Mathf.Clamp01(flightElapsed / flightDuration);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            basePosition = Vector3.LerpUnclamped(flightStartPosition, targetLocalPosition, eased) + Vector3.back * (flightArc * 4f * t * (1f - t));
            baseRotation = Quaternion.Slerp(flightStartRotation, targetLocalRotation, eased);
            baseScale = Mathf.LerpUnclamped(flightStartScale, targetScale, flightPop ? EaseOutBack(t) : eased);
        }

        /// <summary>Вычисляет смещение карты в анимации удара.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private Vector3 EvaluateStrike(float deltaTime)
        {
            if (strikeElapsed < 0f)
            {
                return Vector3.zero;
            }

            strikeElapsed += deltaTime;
            float time = strikeElapsed;
            float distance;
            float lift;
            if (time < windupTime)
            {
                float t = time / windupTime;
                distance = -windupDistance * (1f - (1f - t) * (1f - t));
                lift = 0f;
            }
            else if ((time -= windupTime) < strikeTime)
            {
                float t = time / strikeTime;
                distance = Mathf.Lerp(-windupDistance, strikeReach, t * t);
                lift = strikeLift * t;
            }
            else if ((time -= strikeTime) < contactTime)
            {
                distance = strikeReach;
                lift = strikeLift;
            }
            else if ((time -= contactTime) < recoverTime)
            {
                float t = time / recoverTime;
                float eased = 1f - (1f - t) * (1f - t) * (1f - t);
                distance = strikeReach * (1f - eased);
                lift = strikeLift * (1f - eased);
            }
            else
            {
                strikeElapsed = -1f;
                return Vector3.zero;
            }

            return strikeDirection * distance + Vector3.up * lift;
        }

        /// <summary>Вычисляет смещение карты от получения удара.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private Vector3 EvaluateKnock(float deltaTime)
        {
            if (knockElapsed < 0f)
            {
                return Vector3.zero;
            }

            knockElapsed += deltaTime;
            if (knockElapsed >= knockDuration)
            {
                knockElapsed = -1f;
                return Vector3.zero;
            }

            float t = knockElapsed / knockDuration;
            return knockDirection * (knockDistance * Mathf.Sin(t * Mathf.PI) * (1f - t * 0.5f));
        }

        /// <summary>Вычисляет смещение карты во время уклонения.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private Vector3 EvaluateDodge(float deltaTime)
        {
            if (dodgeElapsed < 0f)
            {
                return Vector3.zero;
            }

            dodgeElapsed += deltaTime;
            if (dodgeElapsed >= dodgeDuration)
            {
                dodgeElapsed = -1f;
                return Vector3.zero;
            }

            // Резкий уход в сторону (первая треть) и плавный возврат.
            float t = dodgeElapsed / dodgeDuration;
            float offset = t < 0.3f ? 1f - (1f - t / 0.3f) * (1f - t / 0.3f) : 1f - Mathf.SmoothStep(0f, 1f, (t - 0.3f) / 0.7f);
            return dodgeDirection * (dodgeDistance * offset) + Vector3.up * (strikeLift * offset);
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
            return Quaternion.Euler(0f, 0f, Mathf.Sin(progress * Mathf.PI * 6f) * shakeAngle * (1f - progress));
        }

        /// <summary>Вычисляет сглаживание с небольшим выходом за конечную точку.</summary>
        /// <param name="t">Нормализованный параметр хода анимации.</param>
        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.4f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        /// <summary>Подкрашивает стоимость карты по сравнению с её базовым значением.</summary>
        private void ApplyCostColors()
        {
            ApplyTint(costBadge, isDimmed ? unavailableCostColor : costColor);
            costText.color = isDimmed ? unavailableCostTextColor : isCostDiscounted ? new Color(0.70f, 1f, 0.65f, 1f) : BattleVisuals.Parchment;
        }

        /// <summary>Обновляет визуальное выделение карты.</summary>
        private void UpdateHighlight()
        {
            if (highlightRenderer == null)
            {
                return;
            }

            Color glow;
            bool visible = true;
            if (flashRemaining > 0f)
            {
                glow = BattleVisuals.Damage;
            }
            else if (highlight == Highlight.Selected)
            {
                glow = selectedGlow;
            }
            else if (highlight == Highlight.Target)
            {
                glow = targetGlow;
            }
            else if (isHovered || highlight == Highlight.Hover)
            {
                glow = hoverGlow;
            }
            else
            {
                glow = Color.clear;
                visible = false;
            }

            highlightRenderer.enabled = visible;
            if (visible)
            {
                ApplyTint(highlightRenderer, glow);
            }
        }

        /// <summary>Передаёт цвет конкретному рендереру карты.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="color">Цвет оформления.</param>
        private void ApplyTint(Renderer target, Color color)
        {
            if (target == null)
            {
                return;
            }

            EnsureInitialized();
            target.GetPropertyBlock(block);
            block.SetColor(BaseColorId, color);
            target.SetPropertyBlock(block);
        }

        /// <summary>Однократно получает необходимые компоненты карты.</summary>
        private void EnsureInitialized()
        {
            block ??= new MaterialPropertyBlock();
        }
    }
}
