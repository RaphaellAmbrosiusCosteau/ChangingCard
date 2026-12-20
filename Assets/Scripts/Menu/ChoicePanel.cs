using System;
using ChangingCard.Battle.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Надписи раздела выбора на столе меню (противник, активный предмет, сброс прогресса): заголовок и пояснение
    /// слева сверху, подробности о карте справа, «К столу» слева снизу. Сами варианты — физические карты на столе
    /// (<see cref="MenuTableView"/>). О правилах не знает: показывает переданный текст и сообщает о нажатиях.
    /// </summary>
    internal sealed class ChoicePanel
    {
        private const float Margin = 36f;
        private const float ColumnWidth = 460f;

        private readonly GameObject root;
        private readonly Text titleText;
        private readonly Text subtitleText;
        private readonly Text detailText;

        /// <summary>
        /// Строит раздел (скрытым) внутри холста меню.
        /// </summary>
        /// <param name="kit">Общие примитивы оформления интерфейса.</param>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        public ChoicePanel(HudKit kit, RectTransform parent)
        {
            RectTransform panel = kit.Fill(parent, "Choice");
            root = panel.gameObject;

            Vector2 topLeft = new Vector2(0f, 1f);
            titleText = kit.Label(panel, "Title", 30, TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(Margin, -28f), new Vector2(ColumnWidth + 200f, 38f), topLeft, topLeft);
            subtitleText = kit.Label(panel, "Subtitle", 19, TextAnchor.UpperLeft, FontStyle.Italic, new Vector2(Margin, -68f), new Vector2(ColumnWidth + 420f, 52f), topLeft, topLeft);
            subtitleText.color = kit.MutedTextColor;

            Vector2 topRight = new Vector2(1f, 1f);
            detailText = kit.Label(panel, "Detail", 20, TextAnchor.UpperLeft, FontStyle.Normal, new Vector2(-Margin, -28f), new Vector2(ColumnWidth, 600f), topRight, topRight);

            Vector2 bottomLeft = Vector2.zero;
            kit.TextButton(panel, "Back", bottomLeft, bottomLeft, new Vector2(Margin, 28f), new Vector2(180f, 44f), 20, TextAnchor.MiddleLeft, false, () => BackRequested?.Invoke())
               .Label.text = "‹ К столу";

            root.SetActive(false);
        }

        /// <summary>«К столу».</summary>
        public event Action BackRequested;

        /// <summary>
        /// Показывает раздел с заголовком и пояснением.
        /// </summary>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="subtitle">Текст подзаголовка или пояснения.</param>
        public void Show(string title, string subtitle)
        {
            titleText.text = title;
            subtitleText.text = subtitle;
            detailText.text = string.Empty;
            root.SetActive(true);
        }

        /// <summary>
        /// Меняет пояснение под заголовком.
        /// </summary>
        /// <param name="subtitle">Текст подзаголовка или пояснения.</param>
        public void SetSubtitle(string subtitle)
        {
            subtitleText.text = subtitle;
        }

        /// <summary>
        /// Подробности о выбранной карте (справа).
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        public void SetDetail(string text)
        {
            detailText.text = text;
        }

        /// <summary>
        /// Скрывает раздел.
        /// </summary>
        public void Hide()
        {
            root.SetActive(false);
        }
    }
}
