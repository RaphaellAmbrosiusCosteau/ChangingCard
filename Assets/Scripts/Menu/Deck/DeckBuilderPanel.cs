using System;
using System.Collections.Generic;
using ChangingCard.Battle;
using ChangingCard.Battle.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Menu.Deck
{
    /// <summary>
    /// Надписи экрана колоды поверх стола меню, в том же стиле, что и интерфейс боя (<see cref="HudKit"/>: тонкий текст
    /// без плашек, рамка только у главных действий). Слева — описание выбранной карты под её увеличенным изображением
    /// и «Добавить» / «Убрать»; справа — состав колоды со счётчиком и «Сохранить»; снизу — страницы коллекции и «К столу».
    /// Сами карты коллекции лежат на столе (<see cref="CollectionTableView"/>). О правилах не знает:
    /// показывает переданный текст и сообщает о нажатиях через события.
    /// </summary>
    internal sealed class DeckBuilderPanel
    {
        /// <summary>
        /// Строка состава колоды.
        /// </summary>
        public readonly struct Row
        {
            /// <summary>
            /// Создаёт строку.
            /// </summary>
            /// <param name="cardId">Стабильный идентификатор карты.</param>
            /// <param name="text">Текст отображаемой надписи.</param>
            /// <param name="selected">Текущий выбранный элемент.</param>
            public Row(string cardId, string text, bool selected)
            {
                CardId = cardId;
                Text = text;
                Selected = selected;
            }

            /// <summary>Идентификатор карты.</summary>
            public string CardId { get; }

            /// <summary>Текст строки.</summary>
            public string Text { get; }

            /// <summary>Выбрана ли карта.</summary>
            public bool Selected { get; }
        }

        private const float Margin = 36f;
        private const float ColumnWidth = 440f;
        private const float RowHeight = 30f;

        private readonly HudKit kit;
        private readonly GameObject root;
        private readonly RectTransform deckList;
        private readonly List<(HudButton select, HudButton remove)> rowButtons = new List<(HudButton, HudButton)>();
        private readonly List<string> rowIds = new List<string>();
        private readonly Text rulesText;
        private readonly Text detailText;
        private readonly Text countText;
        private readonly Text statusText;
        private readonly Text pageText;
        private readonly HudButton addButton;
        private readonly HudButton removeButton;
        private readonly HudButton saveButton;
        private readonly HudButton previousPage;
        private readonly HudButton nextPage;

        /// <summary>
        /// Строит экран (скрытым) внутри холста меню.
        /// </summary>
        /// <param name="kit">Общие примитивы оформления интерфейса.</param>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        public DeckBuilderPanel(HudKit kit, RectTransform parent)
        {
            this.kit = kit;
            RectTransform panel = kit.Fill(parent, "DeckBuilder");
            root = panel.gameObject;

            // Левая колонка: заголовок, правила, описание выбранной карты (её крупное изображение — перед камерой).
            Vector2 topLeft = new Vector2(0f, 1f);
            kit.Label(panel, "Title", 30, TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(Margin, -28f), new Vector2(ColumnWidth, 38f), topLeft, topLeft)
               .text = "Колода";
            rulesText = kit.Label(panel, "Rules", 19, TextAnchor.UpperLeft, FontStyle.Italic, new Vector2(Margin, -68f), new Vector2(ColumnWidth, 52f), topLeft, topLeft);
            rulesText.color = kit.MutedTextColor;

            Vector2 bottomLeft = Vector2.zero;
            detailText = kit.Label(panel, "Detail", 20, TextAnchor.UpperLeft, FontStyle.Normal, new Vector2(Margin, 400f), new Vector2(ColumnWidth, 250f), bottomLeft, topLeft);
            addButton = kit.TextButton(panel, "Add", bottomLeft, bottomLeft, new Vector2(Margin, 100f), new Vector2(210f, 44f), 20, TextAnchor.MiddleCenter, true, () => AddRequested?.Invoke());
            addButton.Label.text = "Добавить в колоду";
            removeButton = kit.TextButton(panel, "Remove", bottomLeft, bottomLeft, new Vector2(Margin + 226f, 100f), new Vector2(190f, 44f), 20, TextAnchor.MiddleCenter, false, () => RemoveRequested?.Invoke());
            removeButton.Label.text = "Убрать из колоды";
            kit.TextButton(panel, "Back", bottomLeft, bottomLeft, new Vector2(Margin, 28f), new Vector2(180f, 44f), 20, TextAnchor.MiddleLeft, false, () => BackRequested?.Invoke())
               .Label.text = "‹ К столу";

            // Правая колонка: счётчик, итог проверки, состав колоды и сохранение.
            Vector2 topRight = new Vector2(1f, 1f);
            kit.Label(panel, "DeckTitle", 30, TextAnchor.MiddleRight, FontStyle.Normal, new Vector2(-Margin, -28f), new Vector2(ColumnWidth, 38f), topRight, topRight)
               .text = BattleDeck.PersonalTitle;
            countText = kit.Label(panel, "Count", 24, TextAnchor.MiddleRight, FontStyle.Bold, new Vector2(-Margin, -70f), new Vector2(ColumnWidth, 32f), topRight, topRight);
            statusText = kit.Label(panel, "Status", 18, TextAnchor.UpperRight, FontStyle.Italic, new Vector2(-Margin, -104f), new Vector2(ColumnWidth, 48f), topRight, topRight);
            deckList = kit.Rect(panel, "DeckList", topRight, topRight, new Vector2(-Margin, -160f), new Vector2(ColumnWidth, 640f));

            Vector2 bottomRight = new Vector2(1f, 0f);
            saveButton = kit.TextButton(panel, "Save", bottomRight, bottomRight, new Vector2(-Margin, 28f), new Vector2(236f, 50f), 22, TextAnchor.MiddleCenter, true, () => SaveRequested?.Invoke());
            saveButton.Label.text = "Сохранить";

            // Снизу по центру — страницы коллекции.
            Vector2 bottom = new Vector2(0.5f, 0f);
            previousPage = kit.TextButton(panel, "PreviousPage", bottom, new Vector2(1f, 0f), new Vector2(-90f, 64f), new Vector2(60f, 40f), 28, TextAnchor.MiddleCenter, false, () => PageRequested?.Invoke(-1));
            previousPage.Label.text = "‹";
            nextPage = kit.TextButton(panel, "NextPage", bottom, Vector2.zero, new Vector2(90f, 64f), new Vector2(60f, 40f), 28, TextAnchor.MiddleCenter, false, () => PageRequested?.Invoke(1));
            nextPage.Label.text = "›";
            pageText = kit.Label(panel, "Page", 20, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, 64f), new Vector2(180f, 40f), bottom, bottom);
            pageText.color = kit.MutedTextColor;

            root.SetActive(false);
        }

        /// <summary>«Добавить в колоду» для выбранной карты.</summary>
        public event Action AddRequested;

        /// <summary>«Убрать из колоды» для выбранной карты.</summary>
        public event Action RemoveRequested;

        /// <summary>Выбрана строка состава (Id карты).</summary>
        public event Action<string> RowSelected;

        /// <summary>Нажат «−» в строке состава (Id карты).</summary>
        public event Action<string> RowRemoveRequested;

        /// <summary>«Сохранить».</summary>
        public event Action SaveRequested;

        /// <summary>«К столу».</summary>
        public event Action BackRequested;

        /// <summary>Листание коллекции (−1 / +1).</summary>
        public event Action<int> PageRequested;

        /// <summary>Показан ли экран.</summary>
        public bool IsVisible => root.activeSelf;

        /// <summary>
        /// Показывает или скрывает экран.
        /// </summary>
        /// <param name="visible">Признак видимости объекта.</param>
        public void SetVisible(bool visible)
        {
            root.SetActive(visible);
        }

        /// <summary>
        /// Правила состава под заголовком.
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        public void SetRules(string text)
        {
            rulesText.text = text;
        }

        /// <summary>
        /// Описание выбранной карты и доступность «Добавить» / «Убрать» (недоступная кнопка приглушена,
        /// но нажимается — причину отказа покажет сообщение).
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        /// <param name="hasSelection">Указывает, есть ли действующий выбор.</param>
        /// <param name="canAdd">Разрешает добавление карты в колоду.</param>
        /// <param name="canRemove">Разрешает удаление карты из колоды.</param>
        public void SetDetails(string text, bool hasSelection, bool canAdd, bool canRemove)
        {
            detailText.text = text;
            addButton.Button.gameObject.SetActive(hasSelection);
            removeButton.Button.gameObject.SetActive(hasSelection);
            kit.SetDimmed(addButton, !canAdd);
            kit.SetDimmed(removeButton, !canRemove);
        }

        /// <summary>
        /// Состав колоды: счётчик, итог проверки (ошибка выделена цветом) и строки карт.
        /// </summary>
        /// <param name="count">Количество элементов.</param>
        /// <param name="status">Текущий статус операции.</param>
        /// <param name="valid">Признак выполнения требований.</param>
        /// <param name="rows">Строки выводимой таблицы.</param>
        public void SetDeck(string count, string status, bool valid, IReadOnlyList<Row> rows)
        {
            countText.text = count;
            countText.color = valid ? kit.TextColor : kit.ErrorColor;
            statusText.text = status;
            statusText.color = valid ? kit.MutedTextColor : kit.ErrorColor;
            kit.SetDimmed(saveButton, !valid);

            while (rowButtons.Count < rows.Count)
            {
                CreateRow(rowButtons.Count);
            }

            rowIds.Clear();
            for (int i = 0; i < rowButtons.Count; i++)
            {
                bool used = i < rows.Count;
                rowButtons[i].select.Button.gameObject.SetActive(used);
                rowButtons[i].remove.Button.gameObject.SetActive(used);
                if (!used)
                {
                    continue;
                }

                rowIds.Add(rows[i].CardId);
                rowButtons[i].select.Label.text = rows[i].Text;
                rowButtons[i].select.Label.fontStyle = rows[i].Selected ? FontStyle.Bold : FontStyle.Normal;
            }
        }

        /// <summary>
        /// Номер страницы коллекции; при одной странице листание скрыто.
        /// </summary>
        /// <param name="page">Индекс страницы отображения.</param>
        /// <param name="pageCount">Общее число страниц.</param>
        public void SetPage(int page, int pageCount)
        {
            bool paged = pageCount > 1;
            pageText.text = paged ? $"{page + 1} / {pageCount}" : string.Empty;
            previousPage.Button.gameObject.SetActive(paged);
            nextPage.Button.gameObject.SetActive(paged);
        }

        /// <summary>Добавляет строку списка состава колоды.</summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        private void CreateRow(int index)
        {
            Vector2 topRight = new Vector2(1f, 1f);
            float y = -index * RowHeight;
            HudButton select = kit.TextButton(deckList, $"Row_{index}", topRight, topRight, new Vector2(-40f, y), new Vector2(ColumnWidth - 40f, RowHeight), 19,
                                              TextAnchor.MiddleRight, false, () => RowSelected?.Invoke(IdAt(index)));
            HudButton remove = kit.TextButton(deckList, $"RowRemove_{index}", topRight, topRight, new Vector2(0f, y), new Vector2(36f, RowHeight), 24,
                                              TextAnchor.MiddleCenter, false, () => RowRemoveRequested?.Invoke(IdAt(index)));
            remove.Label.text = "−";
            rowButtons.Add((select, remove));
        }

        /// <summary>Получает идентификатор карты в строке списка колоды.</summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        private string IdAt(int index)
        {
            return index < rowIds.Count ? rowIds[index] : null;
        }
    }
}
