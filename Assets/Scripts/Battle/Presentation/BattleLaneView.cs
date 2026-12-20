using TMPro;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Одна линия стола (существующая ячейка PlayerSlot/OpponentSlot): принимает нажатие, даёт точку,
    /// куда кладётся карта, и показывает место карты тонким тиснёным орнаментом на поверхности стола.
    /// Пустой орнамент виден, но не выглядит кнопкой; доступная линия мягко «теплеет»,
    /// линия под указателем — чуть ярче. Карта ложится внутрь рамки, узор остаётся видимым вокруг неё.
    /// Точка карты — отдельный объект без масштаба ячейки, чтобы карта не искажалась.
    /// Линия с ловушкой окрашивается (ловушка игрока — тёплым, ловушка противника — красным) и подписана
    /// небольшой надписью у края со стороны центра стола; правый клик по линии открывает описание ловушки.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleLaneView : MonoBehaviour
    {
        /// <summary>
        /// Вид подсветки линии.
        /// </summary>
        public enum Highlight
        {
            /// <summary>Обычный вид.</summary>
            None,

            /// <summary>Сюда можно положить карту или сделать ход.</summary>
            Available,

            /// <summary>Доступная линия под указателем.</summary>
            Selected
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("Сторона, которой принадлежит линия.")]
        [SerializeField] private BattleSide side;

        [Tooltip("Индекс линии слева направо (с 0).")]
        [SerializeField, Min(0)] private int laneIndex;

        [Tooltip("Точка, в которую кладётся карта (лицом вверх, без масштаба ячейки).")]
        [SerializeField] private Transform cardAnchor;

        [Tooltip("Орнамент места карты, который подсвечивается.")]
        [SerializeField] private Renderer markerRenderer;

        [Tooltip("Коллайдер для выбора линии мышью.")]
        [SerializeField] private Collider hitCollider;

        [Header("Colors")]
        [Tooltip("Тёплое свечение доступной линии (HDR-интенсивность невелика, чтобы не превращать узор в кнопку).")]
        [SerializeField, ColorUsage(false, true)] private Color availableGlow = new Color(0.55f, 0.36f, 0.12f, 1f);
        [SerializeField, ColorUsage(false, true)] private Color selectedGlow = new Color(1.1f, 0.78f, 0.32f, 1f);
        [Tooltip("Доля свечения доступной линии: нижняя граница и размах медленной пульсации.")]
        [SerializeField, Range(0f, 1f)] private float availableStrength = 0.45f;
        [SerializeField, Range(0f, 1f)] private float pulseAmplitude = 0.35f;
        [SerializeField, Min(0f)] private float pulseSpeed = 2.4f;
        [Tooltip("Насколько ярче становится сам узор у доступной линии.")]
        [SerializeField, Range(0f, 1f)] private float availableTintBoost = 0.25f;

        [Header("Trap")]
        [Tooltip("Свечение линии с ловушкой игрока.")]
        [SerializeField, ColorUsage(false, true)] private Color ownTrapGlow = new Color(0.55f, 0.42f, 0.10f, 1f);
        [Tooltip("Свечение линии с ловушкой противника.")]
        [SerializeField, ColorUsage(false, true)] private Color enemyTrapGlow = new Color(0.70f, 0.12f, 0.08f, 1f);
        [SerializeField] private Color ownTrapText = new Color(1f, 0.82f, 0.40f, 1f);
        [SerializeField] private Color enemyTrapText = new Color(1f, 0.45f, 0.35f, 1f);
        [Tooltip("Смещение надписи ловушки от точки карты к центру стола, метры.")]
        [SerializeField, Min(0f)] private float trapLabelOffset = 0.165f;
        [Tooltip("Размер шрифта надписи ловушки (единицы TextMeshPro в мире).")]
        [SerializeField, Min(0.01f)] private float trapLabelSize = 0.26f;

        private MaterialPropertyBlock block;
        private Color baseColor = Color.white;
        private Highlight highlight;
        private LaneTrap trap;
        private TextMeshPro trapLabel;

        /// <summary>Сторона линии.</summary>
        public BattleSide Side => side;

        /// <summary>Индекс линии.</summary>
        public int LaneIndex => laneIndex;

        /// <summary>Точка карты.</summary>
        public Transform CardAnchor => cardAnchor;

        /// <summary>Текущая подсветка.</summary>
        public Highlight CurrentHighlight => highlight;

        /// <summary>Ловушка на линии (null — нет).</summary>
        public LaneTrap Trap => trap;

        /// <summary>
        /// Задаёт подсветку линии.
        /// </summary>
        /// <param name="value">Значение, которое следует применить.</param>
        public void SetHighlight(Highlight value)
        {
            highlight = value;
            if (value == Highlight.None)
            {
                ApplyIdle();
            }
        }

        /// <summary>
        /// Показывает ловушку на линии или убирает обозначение (null).
        /// </summary>
        /// <param name="value">Значение, которое следует применить.</param>
        public void SetTrap(LaneTrap value)
        {
            trap = value;
            if (trap != null && trapLabel == null)
            {
                trapLabel = CreateTrapLabel();
            }

            if (trapLabel != null)
            {
                trapLabel.gameObject.SetActive(trap != null);
                if (trap != null)
                {
                    bool own = trap.Owner == BattleSide.Player;
                    trapLabel.text = trap.ChargesLeft > 1 ? $"ловушка ×{trap.ChargesLeft}" : "ловушка";
                    trapLabel.color = own ? ownTrapText : enemyTrapText;
                }
            }

            if (highlight == Highlight.None)
            {
                ApplyIdle();
            }
        }

        /// <summary>
        /// Назначает параметры линии (используется настройкой сцены).
        /// </summary>
        /// <param name="newSide">Сторона боя.</param>
        /// <param name="newIndex">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="marker">Индикатор состояния объекта.</param>
        /// <param name="collider">Коллайдер для взаимодействия с объектом.</param>
        public void Configure(BattleSide newSide, int newIndex, Transform anchor, Renderer marker, Collider collider)
        {
            side = newSide;
            laneIndex = newIndex;
            cardAnchor = anchor;
            markerRenderer = marker;
            hitCollider = collider;
        }

        /// <summary>
        /// Запоминает исходный цвет орнамента.
        /// </summary>
        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (markerRenderer != null && markerRenderer.sharedMaterial != null && markerRenderer.sharedMaterial.HasProperty(BaseColorId))
            {
                baseColor = markerRenderer.sharedMaterial.GetColor(BaseColorId);
            }
        }

        /// <summary>
        /// Медленно пульсирует свечением доступной линии.
        /// </summary>
        private void Update()
        {
            switch (highlight)
            {
                case Highlight.Available:
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed);
                    float strength = availableStrength + pulseAmplitude * pulse;
                    Apply(Brighten(baseColor, availableTintBoost), availableGlow * strength);
                    break;
                case Highlight.Selected:
                    Apply(Brighten(baseColor, availableTintBoost * 2f), selectedGlow);
                    break;
            }
        }

        /// <summary>Возвращает линии базовое оформление.</summary>
        private void ApplyIdle()
        {
            if (trap == null)
            {
                Apply(baseColor, Color.black);
                return;
            }

            Apply(Brighten(baseColor, availableTintBoost), trap.Owner == BattleSide.Player ? ownTrapGlow : enemyTrapGlow);
        }

        /// <summary>Создаёт подпись для ловушки на линии.</summary>
        private TextMeshPro CreateTrapLabel()
        {
            Transform anchor = cardAnchor != null ? cardAnchor : transform;
            var go = new GameObject("TrapLabel");
            go.transform.SetParent(transform.parent, false);
            Vector3 towardCenter = side == BattleSide.Player ? Vector3.forward : Vector3.back;
            go.transform.position = anchor.position + towardCenter * trapLabelOffset + Vector3.up * 0.002f;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var text = go.AddComponent<TextMeshPro>();
            if (TMP_Settings.defaultFontAsset != null)
            {
                text.font = TMP_Settings.defaultFontAsset;
            }

            text.fontSize = trapLabelSize;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(0.3f, 0.05f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        /// <summary>Осветляет цвет на указанную величину.</summary>
        /// <param name="color">Цвет оформления.</param>
        /// <param name="amount">Величина применяемого изменения.</param>
        private static Color Brighten(Color color, float amount)
        {
            Color result = Color.Lerp(color, Color.white, amount);
            result.a = Mathf.Clamp01(color.a + amount);
            return result;
        }

        /// <summary>Назначает материалу линии оттенок и цвет свечения.</summary>
        /// <param name="tint">Оттенок оформления.</param>
        /// <param name="emission">Цвет самосвечения.</param>
        private void Apply(Color tint, Color emission)
        {
            if (markerRenderer == null || block == null)
            {
                return;
            }

            markerRenderer.GetPropertyBlock(block);
            block.SetColor(BaseColorId, tint);
            block.SetColor(EmissionColorId, emission);
            markerRenderer.SetPropertyBlock(block);
        }
    }
}
