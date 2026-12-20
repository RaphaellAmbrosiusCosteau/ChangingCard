using System.Collections.Generic;
using ChangingCard.Battle;
using ChangingCard.Battle.Presentation;
using TMPro;
using UnityEngine;

namespace ChangingCard.Menu.Deck
{
    /// <summary>
    /// Карты коллекции, разложенные на столе меню сеткой по страницам, и увеличенная выбранная карта перед камерой.
    /// Карты — те же <see cref="BattleCardView"/>, что и в бою, но без карт боя (<see cref="BattleCardView.Definition"/>).
    /// Под каждой картой — пометка: в колоде, максимум копий, не добавлена или закрыта. Закрытые карты приглушены.
    /// О правилах колоды не знает: пометки и выбор передаёт <see cref="DeckBuilderScreen"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CollectionTableView : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Префаб карты боя.")]
        [SerializeField] private BattleCardView cardPrefab;

        [Tooltip("Значки способностей.")]
        [SerializeField] private BattleIconSet icons;

        [Tooltip("Камера меню (перед ней показывается увеличенная карта).")]
        [SerializeField] private Camera viewCamera;

        [Tooltip("Центр сетки на поверхности стола; карты лежат лицом вверх (поворот 90° по X).")]
        [SerializeField] private Transform gridRoot;

        [Header("Grid")]
        [Tooltip("Карт в ряду.")]
        [SerializeField, Min(1)] private int columns = 6;

        [Tooltip("Рядов на странице.")]
        [SerializeField, Min(1)] private int rows = 2;

        [Tooltip("Масштаб карты на столе (в бою на линии — 2.4).")]
        [SerializeField, Min(0.1f)] private float cardScale = 1.45f;

        [Tooltip("Шаг сетки по ширине и глубине стола, метры.")]
        [SerializeField] private Vector2 spacing = new Vector2(0.128f, 0.215f);

        [Tooltip("Размер пометки под картой.")]
        [SerializeField, Min(0.01f)] private float markSize = 0.14f;

        [Header("Marks")]
        [SerializeField] private Color inDeckColor = new Color(0.93f, 0.84f, 0.64f, 1f);
        [SerializeField] private Color atMaximumColor = new Color(1f, 0.78f, 0.32f, 1f);
        [SerializeField] private Color notInDeckColor = new Color(0.66f, 0.60f, 0.50f, 1f);
        [SerializeField] private Color lockedColor = new Color(0.78f, 0.45f, 0.38f, 1f);

        [Header("Preview")]
        [Tooltip("Где перед камерой показана выбранная карта: x, y — доля экрана, z — расстояние от камеры, метры.")]
        [SerializeField] private Vector3 previewViewport = new Vector3(0.12f, 0.62f, 0.55f);

        [Tooltip("Масштаб увеличенной карты.")]
        [SerializeField, Min(0.1f)] private float previewScale = 1.7f;

        private readonly List<BattleCardView> views = new List<BattleCardView>();
        private readonly List<TextMeshPro> marks = new List<TextMeshPro>();
        private Transform previewAnchor;
        private BattleCardView preview;

        /// <summary>Карт на одной странице.</summary>
        public int PageSize => columns * rows;

        /// <summary>Готов ли стол к работе (назначены ссылки).</summary>
        public bool HasValidSetup => cardPrefab != null && viewCamera != null && gridRoot != null;

        /// <summary>
        /// Раскладывает карты страницы (не больше <see cref="PageSize"/>), лишние объекты убирает.
        /// </summary>
        /// <param name="cards">Карты, участвующие в операции.</param>
        public void ShowPage(IReadOnlyList<CardDefinition> cards)
        {
            int count = Mathf.Min(cards.Count, PageSize);
            while (views.Count > count)
            {
                Destroy(views[views.Count - 1].gameObject);
                Destroy(marks[marks.Count - 1].gameObject);
                views.RemoveAt(views.Count - 1);
                marks.RemoveAt(marks.Count - 1);
            }

            for (int i = 0; i < count; i++)
            {
                if (i == views.Count)
                {
                    views.Add(CreateView(gridRoot));
                    marks.Add(CreateMark(views[i]));
                }

                BattleCardView view = views[i];
                Vector3 position = GridPosition(i, count);
                view.BindDefinition(cards[i], IconFor(cards[i]));
                view.SnapTo(gridRoot, position, Quaternion.identity, cardScale);
                view.SetHoverAxis(Vector3.back);
                view.SetInteractable(true);
                marks[i].transform.localPosition = position + new Vector3(0f, -(CardHalfLength + 0.016f), -0.001f);
                marks[i].text = string.Empty;
            }
        }

        /// <summary>
        /// Показывает на карте коллекции её пометку (с числом копий) и выбрана ли она.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="status">Текущий статус операции.</param>
        /// <param name="inDeck">Число копий карты в колоде.</param>
        /// <param name="maxCopies">Предельное количество копий.</param>
        /// <param name="selected">Текущий выбранный элемент.</param>
        public void SetCardState(CardDefinition card, DeckCardStatus status, int inDeck, int maxCopies, bool selected)
        {
            for (int i = 0; i < views.Count; i++)
            {
                BattleCardView view = views[i];
                if (view.Definition != card)
                {
                    continue;
                }

                TextMeshPro mark = marks[i];
                switch (status)
                {
                    case DeckCardStatus.InDeck:
                        mark.text = $"в колоде {inDeck}/{maxCopies}";
                        mark.color = inDeckColor;
                        break;
                    case DeckCardStatus.AtMaximum:
                        mark.text = $"максимум · {inDeck}/{maxCopies}";
                        mark.color = atMaximumColor;
                        break;
                    case DeckCardStatus.Locked:
                        mark.text = "закрыта";
                        mark.color = lockedColor;
                        break;
                    default:
                        mark.text = "не добавлена";
                        mark.color = notInDeckColor;
                        break;
                }

                view.SetDimmed(status == DeckCardStatus.Locked || status == DeckCardStatus.Unknown);
                view.SetHighlight(selected ? BattleCardView.Highlight.Selected : BattleCardView.Highlight.None);
            }
        }

        /// <summary>
        /// Показывает карту крупно перед камерой (null — скрывает).
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="locked">Признак заблокированного действия.</param>
        public void ShowPreview(CardDefinition card, bool locked)
        {
            if (card == null)
            {
                if (preview != null)
                {
                    preview.gameObject.SetActive(false);
                }

                return;
            }

            if (preview == null)
            {
                EnsurePreviewAnchor();
                preview = CreateView(previewAnchor);
                preview.name = "CollectionPreviewCard";

                // Карта висит перед камерой: её тень на столе выглядела бы тёмным пятном под раскладкой.
                foreach (Renderer part in preview.GetComponentsInChildren<Renderer>(true))
                {
                    part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            preview.gameObject.SetActive(true);
            preview.BindDefinition(card, IconFor(card));
            preview.SnapTo(previewAnchor, Vector3.zero, Quaternion.identity, previewScale);
            preview.SetInteractable(false);
            preview.SetDimmed(locked);
        }

        /// <summary>
        /// Убирает со стола все карты коллекции и увеличенную карту.
        /// </summary>
        public void Clear()
        {
            foreach (BattleCardView view in views)
            {
                Destroy(view.gameObject);
            }

            foreach (TextMeshPro mark in marks)
            {
                Destroy(mark.gameObject);
            }

            views.Clear();
            marks.Clear();
            if (preview != null)
            {
                Destroy(preview.gameObject);
                preview = null;
            }
        }

        /// <summary>
        /// Держит увеличенную карту в той же доле экрана при любом соотношении сторон и ракурсе.
        /// </summary>
        private void LateUpdate()
        {
            if (previewAnchor == null || viewCamera == null)
            {
                return;
            }

            Vector3 world = viewCamera.ViewportToWorldPoint(previewViewport);
            previewAnchor.localPosition = viewCamera.transform.InverseTransformPoint(world);
            previewAnchor.localRotation = Quaternion.identity;
        }

        /// <summary>Освобождает ресурсы раскладки коллекции при выгрузке.</summary>
        private void OnDestroy()
        {
            if (previewAnchor != null)
            {
                Destroy(previewAnchor.gameObject);
            }
        }

        /// <summary>Создаёт опору для предварительного просмотра карты при необходимости.</summary>
        private void EnsurePreviewAnchor()
        {
            if (previewAnchor != null)
            {
                return;
            }

            previewAnchor = new GameObject("CollectionPreview").transform;
            previewAnchor.SetParent(viewCamera.transform, false);
            LateUpdate();
        }

        /// <summary>Создаёт представление карты коллекции под заданным родителем.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        private BattleCardView CreateView(Transform parent)
        {
            BattleCardView view = Instantiate(cardPrefab, parent);
            view.SetHighlight(BattleCardView.Highlight.None);
            return view;
        }

        // Длина карты префаба (при масштабе 1) — 0.105 м, как у BattleBoardView.
        private float CardHalfLength => 0.105f * cardScale * 0.5f;

        /// <summary>Создаёт отметку количества копий на карте коллекции.</summary>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        private TextMeshPro CreateMark(BattleCardView view)
        {
            var mark = new GameObject("Mark", typeof(RectTransform)).AddComponent<TextMeshPro>();
            mark.transform.SetParent(gridRoot, false);
            TMP_Text cardText = view.GetComponentInChildren<TMP_Text>(true);
            if (cardText != null)
            {
                mark.font = cardText.font;
            }

            mark.rectTransform.sizeDelta = new Vector2(spacing.x, 0.024f);
            mark.fontSize = markSize;
            mark.alignment = TextAlignmentOptions.Center;
            mark.textWrappingMode = TextWrappingModes.NoWrap;
            mark.raycastTarget = false;
            return mark;
        }

        /// <summary>Вычисляет позицию карты в раскладке текущей страницы.</summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        /// <param name="count">Количество элементов.</param>
        private Vector3 GridPosition(int index, int count)
        {
            int row = index / columns;
            int column = index % columns;
            int inRow = Mathf.Min(columns, count - row * columns);
            float x = (column - (inRow - 1) * 0.5f) * spacing.x;
            float y = ((rows - 1) * 0.5f - row) * spacing.y;
            return new Vector3(x, y, 0f);
        }

        /// <summary>Выбирает значок способности для карты коллекции.</summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        private Sprite IconFor(CardDefinition card)
        {
            return icons != null ? icons.For(card) : null;
        }
    }
}
