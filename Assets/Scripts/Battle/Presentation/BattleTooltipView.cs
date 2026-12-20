using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Компактное всплывающее окно описания (способность карты, расходник, активный предмет).
    /// Одно на весь бой: новое описание заменяет предыдущее, поэтому на экране никогда не бывает
    /// нескольких окон. Появляется сбоку от значка, по которому кликнули, и не выходит за край экрана.
    /// Создаётся интерфейсом боя (<see cref="BattleHud"/>); когда открывать и закрывать, решает контроллер.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleTooltipView : MonoBehaviour
    {
        private const float Width = 340f;
        private const float EdgeMargin = 16f;

        private RectTransform canvasRect;
        private RectTransform panel;
        private Text titleText;
        private Text bodyText;
        private object currentKey;

        /// <summary>Источник открытого описания (null — окно закрыто).</summary>
        public object Key => IsOpen ? currentKey : null;

        /// <summary>Открыто ли окно.</summary>
        public bool IsOpen => panel != null && panel.gameObject.activeSelf;

        /// <summary>
        /// Открыто ли окно для указанного источника (значка или предмета).
        /// </summary>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        public bool IsShowing(object key)
        {
            return IsOpen && key != null && Equals(currentKey, key);
        }

        /// <summary>
        /// Строит окно под холстом интерфейса.
        /// </summary>
        /// <param name="canvas">Холст интерфейса.</param>
        /// <param name="font">Шрифт.</param>
        /// <param name="textColor">Цвет заголовка.</param>
        /// <param name="bodyColor">Цвет описания.</param>
        /// <param name="frameColor">Цвет тонкой рамки.</param>
        public void Build(RectTransform canvas, Font font, Color textColor, Color bodyColor, Color frameColor)
        {
            canvasRect = canvas;
            panel = (RectTransform)transform;
            panel.SetParent(canvas, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = new Vector2(Width, 0f);

            var background = gameObject.AddComponent<Image>();
            background.color = new Color(0.07f, 0.045f, 0.03f, 0.92f);
            background.raycastTarget = false;
            AddFrame(frameColor);

            var layout = gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 14);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            titleText = CreateText("Title", font, 22, FontStyle.Bold, textColor);
            bodyText = CreateText("Body", font, 19, FontStyle.Normal, bodyColor);
            panel.gameObject.SetActive(false);
        }

        /// <summary>
        /// Показывает описание рядом с точкой экрана.
        /// </summary>
        /// <param name="key">Источник (для повторного клика — закрыть то же окно).</param>
        /// <param name="title">Название.</param>
        /// <param name="body">Краткое описание эффекта (поддерживает rich text).</param>
        /// <param name="screenPoint">Центр значка в пикселях экрана.</param>
        /// <param name="clearance">Половина размера значка в пикселях: окно не заходит на значок.</param>
        public void Show(object key, string title, string body, Vector2 screenPoint, float clearance)
        {
            if (panel == null)
            {
                return;
            }

            currentKey = key;
            titleText.text = title;
            bodyText.text = body;
            bodyText.gameObject.SetActive(!string.IsNullOrEmpty(body));
            panel.gameObject.SetActive(true);
            panel.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
            Place(screenPoint, clearance);
        }

        /// <summary>
        /// Закрывает окно.
        /// </summary>
        public void Hide()
        {
            currentKey = null;
            if (panel != null)
            {
                panel.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Ставит окно справа от значка, а если там не хватает места — слева; по вертикали — по центру значка
        /// с удержанием в пределах экрана.
        /// </summary>
        /// <param name="screenPoint">Координата точки на экране.</param>
        /// <param name="clearance">Свободный отступ вокруг объекта.</param>
        private void Place(Vector2 screenPoint, float clearance)
        {
            Canvas canvas = canvasRect.GetComponentInParent<Canvas>();
            float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
            Vector2 size = panel.rect.size;
            float gap = clearance / scale + 12f;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screenPoint, null, out Vector2 local);
            Rect bounds = canvasRect.rect;

            bool right = local.x + gap + size.x <= bounds.xMax - EdgeMargin || local.x - gap - size.x < bounds.xMin + EdgeMargin;
            float x = right ? local.x + gap : local.x - gap - size.x;
            x = Mathf.Clamp(x, bounds.xMin + EdgeMargin, bounds.xMax - EdgeMargin - size.x);
            float y = Mathf.Clamp(local.y - size.y * 0.5f, bounds.yMin + EdgeMargin, bounds.yMax - EdgeMargin - size.y);

            panel.pivot = Vector2.zero;
            panel.anchoredPosition = new Vector2(x, y);
        }

        /// <summary>Добавляет текстовую часть во всплывающую подсказку.</summary>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="font">Шрифт надписи.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        /// <param name="color">Цвет оформления.</param>
        private Text CreateText(string objectName, Font font, int size, FontStyle style, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            go.transform.SetParent(panel, false);
            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.color = color;
            text.alignment = TextAnchor.UpperLeft;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.lineSpacing = 1.05f;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>
        /// Тонкая рамка из четырёх линий, не участвующих в раскладке.
        /// </summary>
        /// <param name="color">Цвет оформления.</param>
        private void AddFrame(Color color)
        {
            Vector2[] mins = { new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(1f, 0f) };
            Vector2[] maxs = { Vector2.one, new Vector2(1f, 0f), new Vector2(0f, 1f), Vector2.one };
            Vector2[] sizes = { new Vector2(0f, 1.5f), new Vector2(0f, 1.5f), new Vector2(1.5f, 0f), new Vector2(1.5f, 0f) };
            for (int i = 0; i < mins.Length; i++)
            {
                var line = new GameObject("Frame", typeof(RectTransform));
                var rect = (RectTransform)line.transform;
                rect.SetParent(panel, false);
                rect.anchorMin = mins[i];
                rect.anchorMax = maxs[i];
                rect.sizeDelta = sizes[i];
                line.AddComponent<LayoutElement>().ignoreLayout = true;
                var image = line.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
        }
    }
}
