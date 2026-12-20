using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Панель QTE в центре экрана, в стиле остального интерфейса боя (тёмная подложка, тонкая рамка, тот же шрифт):
    /// пульсирующее предупреждение о специальной атаке, крупная плашка клавиши, подсказка, полоса оставшегося времени
    /// с секундами и итог («Увернулись!» / «Попадание!»), который сам гаснет. Только показ: время и нажатия ведёт
    /// <see cref="BattleEngine"/>, а передаёт их состояние боя QTE. Строится программно в <see cref="BattleHud"/>.
    /// </summary>
    public sealed class BattleHudQte : MonoBehaviour
    {
        private const float PanelWidth = 700f;
        private const float BarWidth = 520f;
        private const float ResultDuration = 1.6f;

        private static readonly Color SuccessColor = BattleVisuals.Heal;

        private RectTransform panel;
        private Text title;
        private RectTransform keyBadge;
        private Text keyLabel;
        private Text prompt;
        private RectTransform barFill;
        private Image barFillImage;
        private Text seconds;
        private Text result;
        private Color warningColor;
        private Color barColor;
        private float resultLeft;
        private float pulse;

        /// <summary>Видна ли панель с заданием.</summary>
        public bool IsShowingChallenge => panel != null && panel.gameObject.activeSelf;

        /// <summary>
        /// Строит панель.
        /// </summary>
        /// <param name="kit">Общие примитивы оформления интерфейса.</param>
        /// <param name="border">Графика рамки элемента.</param>
        /// <param name="warning">Текст предупреждения или признак его показа.</param>
        /// <param name="bar">Прямоугольник шкалы.</param>
        /// <param name="empty">Материал или признак для пустого состояния.</param>
        internal void Build(HudKit kit, Color border, Color warning, Color bar, Color empty)
        {
            warningColor = warning;
            barColor = bar;
            var root = (RectTransform)transform;
            Vector2 center = new Vector2(0.5f, 0.5f);

            panel = kit.Rect(root, "Challenge", center, center, new Vector2(0f, 110f), new Vector2(PanelWidth, 290f));
            var back = panel.gameObject.AddComponent<Image>();
            back.color = new Color(0.06f, 0.04f, 0.02f, 0.84f);
            back.raycastTarget = false;
            kit.Frame(panel, new Color(warning.r, warning.g, warning.b, 0.85f));

            Vector2 top = new Vector2(0.5f, 1f);
            title = kit.Label(panel, "Warning", 34, TextAnchor.MiddleCenter, FontStyle.Bold, new Vector2(0f, -16f), new Vector2(PanelWidth - 40f, 48f), top, top);
            title.color = warning;

            // Длинное предупреждение уменьшается, а не переносится на плашку клавиши.
            title.horizontalOverflow = HorizontalWrapMode.Wrap;
            title.verticalOverflow = VerticalWrapMode.Truncate;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 20;
            title.resizeTextMaxSize = 34;

            keyBadge = kit.Rect(panel, "Key", top, top, new Vector2(0f, -76f), new Vector2(110f, 96f));
            var badgeBack = keyBadge.gameObject.AddComponent<Image>();
            badgeBack.color = new Color(0.16f, 0.10f, 0.05f, 0.95f);
            badgeBack.raycastTarget = false;
            kit.Frame(keyBadge, border);
            keyLabel = kit.Label(keyBadge, "Label", 58, TextAnchor.MiddleCenter, FontStyle.Bold, Vector2.zero, new Vector2(240f, 90f), center, center);
            keyLabel.color = kit.HoverTextColor;

            prompt = kit.Label(panel, "Prompt", 20, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, -182f), new Vector2(PanelWidth - 30f, 28f), top, top);
            prompt.color = kit.MutedTextColor;

            RectTransform barBack = kit.Rect(panel, "Timer", top, top, new Vector2(-24f, -232f), new Vector2(BarWidth, 14f));
            var barBackImage = barBack.gameObject.AddComponent<Image>();
            barBackImage.color = empty;
            barBackImage.raycastTarget = false;
            barFill = kit.Rect(barBack, "Fill", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(BarWidth, 14f));
            barFillImage = barFill.gameObject.AddComponent<Image>();
            barFillImage.color = bar;
            barFillImage.raycastTarget = false;
            seconds = kit.Label(barBack, "Seconds", 20, TextAnchor.MiddleLeft, FontStyle.Bold, new Vector2(12f, 0f), new Vector2(70f, 26f),
                                new Vector2(1f, 0.5f), new Vector2(0f, 0.5f));
            seconds.color = kit.TextColor;

            result = kit.Label(root, "Result", 46, TextAnchor.MiddleCenter, FontStyle.Bold, new Vector2(0f, 110f), new Vector2(1000f, 64f), center, center);
            result.color = Color.clear;

            panel.gameObject.SetActive(false);
        }

        /// <summary>
        /// Показывает предупреждение и клавишу; полоса времени полная.
        /// </summary>
        /// <param name="warning">Текст предупреждения или признак его показа.</param>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        /// <param name="hint">Краткая подсказка для пользователя.</param>
        /// <param name="timeLimit">Срок для ответа на особое событие.</param>
        public void ShowChallenge(string warning, QteKey key, string hint, float timeLimit)
        {
            title.text = warning;
            string label = QteKeyText.Label(key);
            keyLabel.text = label;
            keyLabel.fontSize = label.Length > 1 ? 34 : 58;
            keyBadge.sizeDelta = new Vector2(label.Length > 1 ? 200f : 110f, 96f);
            prompt.text = hint;
            resultLeft = 0f;
            result.color = Color.clear;
            pulse = 0f;
            SetTime(1f, timeLimit);
            panel.gameObject.SetActive(true);
        }

        /// <summary>
        /// Обновляет полосу и секунды: чем меньше времени, тем ближе цвет полосы к цвету предупреждения.
        /// </summary>
        /// <param name="fraction">Доля диапазона в интервале от 0 до 1.</param>
        /// <param name="secondsLeft">Оставшееся время в секундах.</param>
        public void SetTime(float fraction, float secondsLeft)
        {
            fraction = Mathf.Clamp01(fraction);
            barFill.sizeDelta = new Vector2(BarWidth * fraction, barFill.sizeDelta.y);
            barFillImage.color = Color.Lerp(warningColor, barColor, Mathf.Clamp01(fraction * 1.6f));
            seconds.text = $"{Mathf.Max(0f, secondsLeft):0.0} с";
        }

        /// <summary>
        /// Скрывает задание и показывает итог, который гаснет сам.
        /// </summary>
        /// <param name="state">Состояние, которое анализируется или передаётся.</param>
        /// <param name="text">Текст отображаемой надписи.</param>
        public void ShowResult(QteState state, string text)
        {
            panel.gameObject.SetActive(false);
            if (state == QteState.Active || string.IsNullOrEmpty(text))
            {
                return;
            }

            result.text = text;
            result.fontSize = state == QteState.Cancelled ? 28 : 46;
            result.color = state == QteState.Succeeded ? SuccessColor : state == QteState.Failed ? warningColor : prompt.color;
            resultLeft = ResultDuration;
        }

        /// <summary>
        /// Скрывает всё сразу (конец боя, перезапуск).
        /// </summary>
        public void Hide()
        {
            panel.gameObject.SetActive(false);
            resultLeft = 0f;
            result.color = Color.clear;
        }

        /// <summary>Обновляет анимацию интерфейса особого события.</summary>
        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (panel != null && panel.gameObject.activeSelf)
            {
                // Пульс предупреждения; на паузе (игровое время стоит) замирает вместе с таймером.
                pulse += deltaTime * 6f;
                float alpha = 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(pulse));
                title.color = new Color(warningColor.r, warningColor.g, warningColor.b, alpha);
            }

            if (resultLeft > 0f)
            {
                resultLeft -= deltaTime;
                Color color = result.color;
                color.a = Mathf.Clamp01(resultLeft / (ResultDuration * 0.45f));
                result.color = color;
            }
        }
    }
}
