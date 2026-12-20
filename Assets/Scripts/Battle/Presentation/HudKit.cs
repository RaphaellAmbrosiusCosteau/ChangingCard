using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Текстовая кнопка без фоновой плашки (по желанию — с тонкой рамкой) и её вид.
    /// </summary>
    internal sealed class HudButton
    {
        public Button Button;
        public Text Label;
        public Image Icon;
        public BattleHudHover Hover;
        public bool Dimmed;
    }

    /// <summary>
    /// Общие примитивы интерфейса игры: тонкий текст с тенью, кнопки-надписи (рамка — только у главных действий),
    /// подсветка сменой цвета текста. Ими строятся интерфейс боя (<see cref="BattleHud"/>) и экраны главного меню,
    /// поэтому у них один стиль. Сам ничего не показывает и о правилах не знает.
    /// </summary>
    internal sealed class HudKit
    {
        private readonly Font font;
        private readonly Color borderColor;
        private readonly Color hoverTextColor;
        private readonly Color textShadowColor;

        /// <summary>
        /// Создаёт набор примитивов с цветами стиля.
        /// </summary>
        /// <param name="font">Шрифт надписи.</param>
        /// <param name="borderColor">Цвет рамки.</param>
        /// <param name="textColor">Основной цвет текста.</param>
        /// <param name="mutedTextColor">Приглушённый цвет второстепенного текста.</param>
        /// <param name="hoverTextColor">Цвет текста под указателем.</param>
        /// <param name="errorColor">Цвет сообщения об ошибке.</param>
        /// <param name="textShadowColor">Цвет тени текста.</param>
        public HudKit(Font font, Color borderColor, Color textColor, Color mutedTextColor, Color hoverTextColor, Color errorColor, Color textShadowColor)
        {
            this.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            this.borderColor = borderColor;
            TextColor = textColor;
            MutedTextColor = mutedTextColor;
            this.hoverTextColor = hoverTextColor;
            ErrorColor = errorColor;
            this.textShadowColor = textShadowColor;
        }

        /// <summary>Шрифт.</summary>
        public Font Font => font;

        /// <summary>Основной цвет текста.</summary>
        public Color TextColor { get; }

        /// <summary>Приглушённый цвет текста.</summary>
        public Color MutedTextColor { get; }

        /// <summary>Цвет ошибок.</summary>
        public Color ErrorColor { get; }

        /// <summary>Цвет текста под указателем.</summary>
        public Color HoverTextColor => hoverTextColor;

        /// <summary>Цвет рамок.</summary>
        public Color BorderColor => borderColor;

        /// <summary>
        /// Настраивает объект как экранный холст с масштабированием под опорное разрешение.
        /// </summary>
        /// <param name="host">Объект, на котором размещается компонент.</param>
        /// <param name="referenceResolution">Опорное разрешение интерфейса.</param>
        /// <param name="sortingOrder">Порядок отрисовки элемента.</param>
        public static Canvas SetupCanvas(GameObject host, Vector2 referenceResolution, int sortingOrder)
        {
            Canvas canvas = host.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = host.AddComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = host.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = host.AddComponent<CanvasScaler>();
            }

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.matchWidthOrHeight = 0.5f;
            if (host.GetComponent<GraphicRaycaster>() == null)
            {
                host.AddComponent<GraphicRaycaster>();
            }

            return canvas;
        }

        /// <summary>
        /// Пустой прямоугольник с якорем и опорной точкой в одной точке родителя.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="pivot">Опорная точка прямоугольника.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        public RectTransform Rect(RectTransform parent, string objectName, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>
        /// Растягивает прямоугольник на весь родитель.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        public RectTransform Fill(RectTransform parent, string objectName)
        {
            RectTransform rect = Rect(parent, objectName, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rect.anchorMax = Vector2.one;
            return rect;
        }

        /// <summary>
        /// Надпись с тонкой тенью; нажатия не перехватывает.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="alignment">Выравнивание надписи внутри её области.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="box">Размер области текста.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="pivot">Опорная точка прямоугольника.</param>
        public Text Label(RectTransform parent, string objectName, int size, TextAnchor alignment, FontStyle style, Vector2 position, Vector2 box, Vector2 anchor, Vector2 pivot)
        {
            RectTransform rect = Rect(parent, objectName, anchor, pivot, position, box);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = TextColor;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = textShadowColor;
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return text;
        }

        /// <summary>
        /// Тонкая рамка из четырёх линий (эффект Outline просвечивал бы сквозь полупрозрачную заливку).
        /// </summary>
        /// <param name="rect">Прямоугольник интерфейса.</param>
        /// <param name="color">Цвет оформления.</param>
        public void Frame(RectTransform rect, Color color)
        {
            Vector2[] mins = { new Vector2(0f, 1f), Vector2.zero, Vector2.zero, new Vector2(1f, 0f) };
            Vector2[] maxs = { Vector2.one, new Vector2(1f, 0f), new Vector2(0f, 1f), Vector2.one };
            Vector2[] sizes = { new Vector2(0f, 1.5f), new Vector2(0f, 1.5f), new Vector2(1.5f, 0f), new Vector2(1.5f, 0f) };
            for (int i = 0; i < mins.Length; i++)
            {
                RectTransform line = Rect(rect, "Frame", mins[i], new Vector2(0.5f, 0.5f), Vector2.zero, sizes[i]);
                line.anchorMax = maxs[i];
                var image = line.gameObject.AddComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
            }
        }

        /// <summary>
        /// Кнопка-надпись. Прозрачная область ловит нажатия; рамка (framed) — только у главных действий.
        /// Подсветка при наведении — сменой цвета текста, без вспышек и свечения.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="pivot">Опорная точка прямоугольника.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="fontSize">Размер шрифта надписи.</param>
        /// <param name="alignment">Выравнивание надписи внутри её области.</param>
        /// <param name="framed">Определяет, нужна ли рамка.</param>
        /// <param name="onClick">Обработчик нажатия кнопки.</param>
        public HudButton TextButton(RectTransform parent, string objectName, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, int fontSize,
                                    TextAnchor alignment, bool framed, Action onClick)
        {
            RectTransform rect = Rect(parent, objectName, anchor, pivot, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = framed ? new Color(0.08f, 0.05f, 0.03f, 0.45f) : new Color(0f, 0f, 0f, 0f);
            if (framed)
            {
                Frame(rect, new Color(borderColor.r, borderColor.g, borderColor.b, 0.7f));
            }

            var button = rect.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.targetGraphic = image;

            Text label = Label(rect, "Label", fontSize, alignment, FontStyle.Normal, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            label.rectTransform.anchorMax = Vector2.one;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;

            var result = new HudButton { Button = button, Label = label, Hover = rect.gameObject.AddComponent<BattleHudHover>() };
            result.Hover.HoverChanged += _ => Paint(result);
            button.onClick.AddListener(() =>
            {
                // Снимаем выделение, чтобы Enter не «нажимал» последнюю кнопку повторно.
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }

                onClick();
            });
            Paint(result);
            return result;
        }

        /// <summary>
        /// Окрашивает кнопку по состоянию: под указателем, приглушена или обычная.
        /// </summary>
        /// <param name="button">Кнопка интерфейса и её представление.</param>
        public void Paint(HudButton button)
        {
            bool hovered = button.Hover != null && button.Hover.IsHovered && button.Button.interactable;
            Color color = hovered ? hoverTextColor : button.Dimmed ? MutedTextColor : TextColor;
            color.a = button.Dimmed && !hovered ? 0.55f : 1f;
            button.Label.color = color;
            if (button.Icon != null)
            {
                button.Icon.color = hovered ? Color.white : button.Dimmed ? new Color(0.62f, 0.58f, 0.52f, 0.6f) : new Color(0.92f, 0.90f, 0.86f, 1f);
            }
        }

        /// <summary>
        /// Приглушает кнопку (она остаётся нажимаемой — причину отказа покажет сообщение).
        /// </summary>
        /// <param name="button">Кнопка интерфейса и её представление.</param>
        /// <param name="dimmed">Указывает, требуется ли приглушить оформление.</param>
        public void SetDimmed(HudButton button, bool dimmed)
        {
            button.Dimmed = dimmed;
            Paint(button);
        }

        /// <summary>
        /// Цвет в виде, пригодном для тега &lt;color&gt;.
        /// </summary>
        /// <param name="color">Цвет оформления.</param>
        public static string Hex(Color color)
        {
            return "#" + ColorUtility.ToHtmlStringRGBA(color);
        }
    }
}
