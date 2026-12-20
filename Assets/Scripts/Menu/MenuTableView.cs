using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Вариант выбора, выкладываемый на стол картой (<see cref="MenuTableView.ShowChoices"/>): босс, предмет или действие.
    /// </summary>
    public sealed class MenuChoice
    {
        /// <summary>Ключ, по которому карта сообщает о нажатии.</summary>
        public string Key;

        /// <summary>Надпись на карте.</summary>
        public string Title;

        /// <summary>Подпись внизу карты.</summary>
        public string Caption;

        /// <summary>Картинка (null — без картинки).</summary>
        public Texture Picture;

        /// <summary>Видимая часть картинки.</summary>
        public Rect PictureUv = new Rect(0f, 0f, 1f, 1f);

        /// <summary>Картинка с прозрачностью (значок), а не непрозрачный портрет.</summary>
        public bool PictureIsIcon;

        /// <summary>Выбрана ли (золотая кайма).</summary>
        public bool Selected;

        /// <summary>Закрыта ли (приглушена).</summary>
        public bool Locked;

        /// <summary>Ряд раскладки сверху вниз.</summary>
        public int Row;
    }

    /// <summary>
    /// Стол главного меню: раскладывает карты меню в ряд у нижнего края, при открытии раздела убирает их к краю стола
    /// и выкладывает в центре карты раздела (<see cref="MenuChoice"/>). Пишет счёт на записке.
    /// Только показывает: что означает нажатие на карту, решают состояния меню.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuTableView : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Префаб карты меню.")]
        [SerializeField] private MenuCard cardPrefab;

        [Tooltip("Центр ряда карт меню на поверхности стола.")]
        [SerializeField] private Transform menuCardsRoot;

        [Tooltip("Центр раскладки раздела на поверхности стола.")]
        [SerializeField] private Transform choicesRoot;

        [Tooltip("Надпись на записке со счётом (необязательно).")]
        [SerializeField] private TextMeshPro scoreNote;

        [Tooltip("Материал портретов (непрозрачный).")]
        [SerializeField] private Material portraitMaterial;

        [Tooltip("Материал значков (с прозрачностью).")]
        [SerializeField] private Material iconMaterial;

        [Header("Menu cards")]
        [Tooltip("Масштаб карт меню.")]
        [SerializeField, Min(0.1f)] private float menuCardScale = 2f;

        [Tooltip("Расстояние между центрами карт меню, метры.")]
        [SerializeField, Min(0f)] private float menuCardSpacing = 0.19f;

        [Tooltip("Наибольший случайный наклон карты на столе, градусы.")]
        [SerializeField, Min(0f)] private float menuCardTilt = 4f;

        [Tooltip("Куда сдвигаются карты меню, пока открыт раздел (относительно их места), метры.")]
        [SerializeField] private Vector3 awayOffset = new Vector3(0f, 0f, -0.75f);

        [Tooltip("Подъём карты при наведении, метры.")]
        [SerializeField, Min(0f)] private float hoverLift = 0.03f;

        [Header("Choice cards")]
        [Tooltip("Масштаб карт раздела.")]
        [SerializeField, Min(0.1f)] private float choiceCardScale = 2.8f;

        [Tooltip("Шаг раскладки раздела по ширине и глубине стола, метры.")]
        [SerializeField] private Vector2 choiceSpacing = new Vector2(0.26f, 0.34f);

        private readonly List<MenuCard> menuCards = new List<MenuCard>();
        private readonly List<Vector3> menuCardHome = new List<Vector3>();
        private readonly List<MenuCard> choiceCards = new List<MenuCard>();

        /// <summary>Карты меню на столе.</summary>
        public IReadOnlyList<MenuCard> MenuCards => menuCards;

        /// <summary>Карты раздела на столе.</summary>
        public IReadOnlyList<MenuCard> ChoiceCards => choiceCards;

        /// <summary>Готов ли стол к работе (назначены ссылки).</summary>
        public bool HasValidSetup => cardPrefab != null && menuCardsRoot != null && choicesRoot != null;

        /// <summary>
        /// Раскладывает карты меню в ряд (заменяет прежние).
        /// </summary>
        /// <param name="definitions">Определения, используемые для подготовки игровых объектов.</param>
        public void ShowMenuCards(IReadOnlyList<MenuCardDefinition> definitions)
        {
            foreach (MenuCard card in menuCards)
            {
                Destroy(card.gameObject);
            }

            menuCards.Clear();
            menuCardHome.Clear();
            for (int i = 0; i < definitions.Count; i++)
            {
                MenuCard card = CreateCard(menuCardsRoot, menuCardScale);
                card.Bind(definitions[i]);
                Vector3 home = new Vector3((i - (definitions.Count - 1) * 0.5f) * menuCardSpacing, 0f, (i % 2 == 0 ? 0.008f : -0.008f));
                menuCards.Add(card);
                menuCardHome.Add(home);
                card.SnapTo(menuCardsRoot, home, LyingRotation(Tilt(i)));
            }
        }

        /// <summary>
        /// Карта меню с этим действием (или null).
        /// </summary>
        /// <param name="action">Действие, которое необходимо выполнить или показать.</param>
        public MenuCard FindMenuCard(MenuCardAction action)
        {
            return menuCards.Find(card => card.Definition != null && card.Definition.Action == action);
        }

        /// <summary>
        /// Сдвигает карты меню к краю стола (раздел открыт) или возвращает их на место.
        /// </summary>
        /// <param name="away">Убирает карты с основной позиции стола.</param>
        public void SetMenuCardsAway(bool away)
        {
            for (int i = 0; i < menuCards.Count; i++)
            {
                menuCards[i].MoveTo(menuCardsRoot, menuCardHome[i] + (away ? awayOffset : Vector3.zero), LyingRotation(Tilt(i)));
                menuCards[i].SetInteractable(!away);
            }
        }

        /// <summary>
        /// Выкладывает карты раздела: каждый ряд по центру, ряды сверху вниз (заменяет прежние).
        /// </summary>
        /// <param name="choices">Доступные варианты выбора.</param>
        public void ShowChoices(IReadOnlyList<MenuChoice> choices)
        {
            ClearChoices();
            int rowCount = 0;
            foreach (MenuChoice choice in choices)
            {
                rowCount = Mathf.Max(rowCount, choice.Row + 1);
            }

            for (int row = 0; row < rowCount; row++)
            {
                List<MenuChoice> inRow = new List<MenuChoice>();
                foreach (MenuChoice choice in choices)
                {
                    if (choice.Row == row)
                    {
                        inRow.Add(choice);
                    }
                }

                for (int i = 0; i < inRow.Count; i++)
                {
                    MenuChoice choice = inRow[i];
                    MenuCard card = CreateCard(choicesRoot, choiceCardScale);
                    card.Bind(choice.Key, choice.Title);
                    card.SetPicture(choice.Picture, choice.PictureUv, choice.PictureIsIcon ? iconMaterial : portraitMaterial);
                    card.SetCaption(choice.Caption);
                    card.SetLocked(choice.Locked);
                    card.SetSelected(choice.Selected);
                    Vector3 position = new Vector3((i - (inRow.Count - 1) * 0.5f) * choiceSpacing.x, 0f, ((rowCount - 1) * 0.5f - row) * choiceSpacing.y);
                    card.SnapTo(choicesRoot, position + awayOffset * 0.35f, LyingRotation(0f));
                    card.MoveTo(choicesRoot, position, LyingRotation(0f));
                    choiceCards.Add(card);
                }
            }
        }

        /// <summary>
        /// Обновляет отметки выбора и подписи уже выложенных карт раздела по ключу.
        /// </summary>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        /// <param name="selected">Текущий выбранный элемент.</param>
        /// <param name="caption">Краткая подпись объекта.</param>
        public void UpdateChoice(string key, bool selected, string caption)
        {
            foreach (MenuCard card in choiceCards)
            {
                if (card.Key == key)
                {
                    card.SetSelected(selected);
                    card.SetCaption(caption);
                }
            }
        }

        /// <summary>
        /// Убирает карты раздела со стола.
        /// </summary>
        public void ClearChoices()
        {
            foreach (MenuCard card in choiceCards)
            {
                Destroy(card.gameObject);
            }

            choiceCards.Clear();
        }

        /// <summary>
        /// Текст на записке со счётом.
        /// </summary>
        /// <param name="text">Текст отображаемой надписи.</param>
        public void SetScore(string text)
        {
            if (scoreNote != null)
            {
                scoreNote.text = text;
            }
        }

        /// <summary>Создаёт физическую карту меню для раскладки на столе.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="scale">Масштаб объекта или эффекта.</param>
        private MenuCard CreateCard(Transform parent, float scale)
        {
            MenuCard card = Instantiate(cardPrefab, parent);
            card.transform.localScale = Vector3.one * scale;
            card.SetHoverAxis(Vector3.back, hoverLift);
            card.SetInteractable(true);
            return card;
        }

        /// <summary>
        /// Карта лежит лицом вверх (лицевая сторона префаба смотрит в -Z), верх надписи — к дальнему краю стола.
        /// </summary>
        /// <param name="tilt">Угол наклона.</param>
        private static Quaternion LyingRotation(float tilt)
        {
            return Quaternion.Euler(90f, tilt, 0f);
        }

        // Небольшой «живой» наклон, одинаковый при каждом запуске.
        /// <summary>Возвращает поворот карты по её месту на столе.</summary>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        private float Tilt(int index)
        {
            return Mathf.Sin(index * 2.39f + 0.7f) * menuCardTilt;
        }
    }
}
