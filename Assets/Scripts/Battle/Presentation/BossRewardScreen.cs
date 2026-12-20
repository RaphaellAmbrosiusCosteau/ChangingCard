using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Экран получения награды после первой победы над боссом. Стол затемняется, сверху — поздравление и имя противника,
    /// слева — открытый набор: название, веер из нескольких его карт (вылетают по очереди на тёплом свечении) и описание,
    /// справа — уникальный активный предмет со значком и описанием, внизу — «К главному столу».
    /// Показывает готовый итог выдачи (<see cref="BossRewardGrant"/>): что выдавать, решает <see cref="BossRewards"/>.
    /// Надписи — на своём холсте в стиле интерфейса боя (<see cref="HudKit"/>), карты — <see cref="RewardCardShowcase"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BossRewardScreen : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Префаб карты боя.")]
        [SerializeField] private BattleCardView cardPrefab;

        [Tooltip("Значки способностей и предметов.")]
        [SerializeField] private BattleIconSet icons;

        [Tooltip("Камера боя (перед ней показываются карты).")]
        [SerializeField] private Camera viewCamera;

        [Header("Style")]
        [SerializeField] private Font font;
        [SerializeField] private Color borderColor = new Color(0.66f, 0.48f, 0.22f, 1f);
        [SerializeField] private Color textColor = new Color(0.93f, 0.84f, 0.64f, 1f);
        [SerializeField] private Color mutedTextColor = new Color(0.70f, 0.62f, 0.50f, 1f);
        [SerializeField] private Color hoverTextColor = new Color(1f, 0.95f, 0.80f, 1f);
        [Tooltip("Золотые подписи разделов и рамка значка предмета.")]
        [SerializeField] private Color accentColor = new Color(1f, 0.78f, 0.32f, 1f);
        [SerializeField] private Color textShadowColor = new Color(0f, 0f, 0f, 0.75f);
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [Tooltip("Порядок холста: выше интерфейса боя (10).")]
        [SerializeField] private int sortingOrder = 20;

        [Header("Cards")]
        [Tooltip("Сколько карт набора показать.")]
        [SerializeField, Min(1)] private int maxCards = 4;

        [Tooltip("Центр веера карт: x, y — доля экрана, z — расстояние от камеры, метры.")]
        [SerializeField] private Vector3 cardsViewport = new Vector3(0.34f, 0.50f, 0.32f);

        [Tooltip("Высота карты — доля высоты кадра.")]
        [SerializeField, Range(0.1f, 0.6f)] private float cardHeight = 0.30f;

        [Tooltip("Шаг веера — доля ширины карты.")]
        [SerializeField, Min(0.3f)] private float cardStep = 0.92f;

        [Tooltip("Наклон соседних карт веера, градусы.")]
        [SerializeField, Range(0f, 20f)] private float fanAngle = 5f;

        [SerializeField, Min(0f)] private float firstCardDelay = 0.35f;
        [SerializeField, Min(0f)] private float revealInterval = 0.16f;

        [Header("Backdrop")]
        [Tooltip("Расстояние затемнения от камеры, метры: сразу за картами и ближе стола, иначе ближний край стола не затемнится.")]
        [SerializeField, Min(0.05f)] private float curtainDistance = 0.36f;
        [SerializeField] private Color curtainColor = new Color(0.02f, 0.012f, 0.008f, 0.96f);
        [SerializeField] private Color glowColor = new Color(1f, 0.66f, 0.25f, 0.8f);

        [Tooltip("Плавное появление надписей, секунды.")]
        [SerializeField, Min(0.01f)] private float fadeDuration = 0.45f;

        private const bool Top = true;

        private HudKit kit;
        private RewardCardShowcase showcase;
        private CanvasGroup group;
        private Text kickerText;
        private Text titleText;
        private Text subtitleText;
        private Text descriptionText;
        private GameObject setColumn;
        private Text setNameText;
        private Text setDescriptionText;
        private GameObject itemColumn;
        private Image itemIcon;
        private Text itemNameText;
        private Text itemDescriptionText;
        private Text footerText;
        private HudButton backButton;
        private float shownFor;

        /// <summary>Нажато «К главному столу».</summary>
        public event Action BackRequested;

        /// <summary>Показан ли экран.</summary>
        public bool IsShown { get; private set; }

        /// <summary>Готов ли экран к работе (назначены ссылки).</summary>
        public bool HasValidSetup => cardPrefab != null && viewCamera != null;

        /// <summary>
        /// Показывает награду.
        /// </summary>
        /// <param name="grant">Что открыла первая победа.</param>
        /// <param name="footer">Итог боя мелким шрифтом (раунды, счёт).</param>
        public void Show(BossRewardGrant grant, string footer)
        {
            EnsureBuilt();
            BossDefinition boss = grant.Boss;
            kickerText.text = "ПЕРВАЯ ПОБЕДА  ·  НОВАЯ НАГРАДА";
            titleText.text = "Победа!";
            subtitleText.text = boss != null ? $"Противник «{boss.DisplayName}» повержен — вы открыли новый контент." : "Противник повержен — вы открыли новый контент.";
            descriptionText.text = string.IsNullOrEmpty(grant.Description) ? string.Empty : $"<i>{grant.Description}</i>";
            footerText.text = footer;

            CardSetDefinition set = grant.CardSet;
            setColumn.SetActive(set != null);
            var shown = new List<CardDefinition>();
            if (set != null)
            {
                IReadOnlyList<CardDefinition> all = set.Cards;
                for (int i = 0; i < all.Count && shown.Count < maxCards; i++)
                {
                    shown.Add(all[i]);
                }

                setNameText.text = set.DisplayName;
                string more = all.Count > shown.Count ? $" Показаны {shown.Count} из {all.Count}." : string.Empty;
                setDescriptionText.text = $"{set.Description}\n<color=#{ColorUtility.ToHtmlStringRGBA(accentColor)}>В коллекцию добавлено карт: {all.Count}.</color>{more}\n"
                                          + "Собрать с ними колоду можно на столе меню: карта «Колода».";
            }

            ActiveItemDefinition item = grant.Item;
            itemColumn.SetActive(item != null);
            if (item != null)
            {
                Sprite sprite = icons != null ? icons.For(item) : null;
                itemIcon.sprite = sprite;
                itemIcon.enabled = sprite != null;
                itemNameText.text = item.DisplayName;
                itemDescriptionText.text = $"{item.Description}\n\n<color=#{ColorUtility.ToHtmlStringRGBA(mutedTextColor)}>Взять его в бой — карта «Активный предмет» на столе меню. "
                                           + "Выбранный сейчас предмет не изменился.</color>";
            }

            showcase.Show(shown, Style);
            group.alpha = 0f;
            backButton.Button.interactable = false;
            shownFor = 0f;
            group.gameObject.SetActive(true);
            IsShown = true;
        }

        /// <summary>
        /// Скрывает экран и убирает карты.
        /// </summary>
        public void Hide()
        {
            IsShown = false;
            if (group != null)
            {
                group.gameObject.SetActive(false);
            }

            showcase?.Clear();
        }

        private RewardShowcaseStyle Style => new RewardShowcaseStyle
        {
            CardsViewport = cardsViewport,
            CardHeight = cardHeight,
            CardStep = cardStep,
            FanAngle = fanAngle,
            FirstCardDelay = firstCardDelay,
            RevealInterval = revealInterval,
            CurtainDistance = Mathf.Max(curtainDistance, cardsViewport.z + 0.02f),
            CurtainColor = curtainColor,
            GlowColor = glowColor
        };

        /// <summary>Отслеживает действия игрока на экране наград.</summary>
        private void Update()
        {
            if (!IsShown)
            {
                return;
            }

            shownFor += Time.deltaTime;
            group.alpha = Mathf.Clamp01(shownFor / fadeDuration);
            float punch = 1f + 0.12f * Mathf.Exp(-shownFor * 6f) * Mathf.Sin(Mathf.Min(shownFor * 9f, Mathf.PI));
            titleText.rectTransform.localScale = Vector3.one * punch;
            showcase.Tick(Time.deltaTime, Style);

            // Кнопка оживает, когда награда показана целиком, чтобы случайный клик не пропустил экран.
            if (!backButton.Button.interactable && shownFor >= fadeDuration && showcase.IsRevealed)
            {
                backButton.Button.interactable = true;
                kit.Paint(backButton);
            }
        }

        /// <summary>Освобождает созданные экраном ресурсы.</summary>
        private void OnDestroy()
        {
            showcase?.Clear();
        }

        /// <summary>Готовит экран награды при первом обращении.</summary>
        private void EnsureBuilt()
        {
            if (kit != null)
            {
                return;
            }

            kit = new HudKit(font, borderColor, textColor, mutedTextColor, hoverTextColor, textColor, textShadowColor);
            showcase = new RewardCardShowcase(cardPrefab, icons, viewCamera);

            var canvasObject = new GameObject("RewardCanvas", typeof(RectTransform));
            canvasObject.transform.SetParent(transform, false);
            HudKit.SetupCanvas(canvasObject, referenceResolution, sortingOrder);
            group = canvasObject.AddComponent<CanvasGroup>();
            var root = (RectTransform)canvasObject.transform;

            Vector2 center = new Vector2(0.5f, 0.5f);
            kickerText = Label(root, "Kicker", 20, new Vector2(0.5f, 0.945f), new Vector2(900f, 30f), accentColor);
            titleText = Label(root, "Title", 66, new Vector2(0.5f, 0.89f), new Vector2(900f, 84f), textColor);
            subtitleText = Label(root, "Subtitle", 24, new Vector2(0.5f, 0.825f), new Vector2(1300f, 34f), textColor);
            descriptionText = Label(root, "Description", 20, new Vector2(0.5f, 0.788f), new Vector2(1300f, 30f), mutedTextColor);

            // Набор карт: подпись над веером и описание под ним; сам веер — трёхмерный, в той же колонке.
            RectTransform setRoot = kit.Fill(root, "Set");
            setColumn = setRoot.gameObject;
            float setX = cardsViewport.x;
            float cardsTop = cardsViewport.y + cardHeight * 0.5f;
            float cardsBottom = cardsViewport.y - cardHeight * 0.5f;
            Label(setRoot, "SetKicker", 18, new Vector2(setX, cardsTop + 0.07f), new Vector2(700f, 26f), accentColor).text = "НАБОР КАРТ";
            setNameText = Label(setRoot, "SetName", 34, new Vector2(setX, cardsTop + 0.035f), new Vector2(800f, 44f), textColor);
            setDescriptionText = Label(setRoot, "SetDescription", 19, new Vector2(setX, cardsBottom - 0.05f), new Vector2(820f, 96f), mutedTextColor, Top);

            // Активный предмет: значок в золотой рамке, название и описание.
            RectTransform itemRoot = kit.Fill(root, "Item");
            itemColumn = itemRoot.gameObject;
            const float itemX = 0.80f;
            Label(itemRoot, "ItemKicker", 18, new Vector2(itemX, cardsTop + 0.07f), new Vector2(500f, 26f), accentColor).text = "АКТИВНЫЙ ПРЕДМЕТ";
            RectTransform iconFrame = kit.Rect(itemRoot, "IconFrame", new Vector2(itemX, cardsViewport.y + 0.04f), center, Vector2.zero, new Vector2(176f, 176f));
            var iconBack = iconFrame.gameObject.AddComponent<Image>();
            iconBack.color = new Color(0.08f, 0.05f, 0.03f, 0.75f);
            iconBack.raycastTarget = false;
            kit.Frame(iconFrame, accentColor);
            RectTransform iconRect = kit.Rect(iconFrame, "Icon", center, center, Vector2.zero, new Vector2(148f, 148f));
            itemIcon = iconRect.gameObject.AddComponent<Image>();
            itemIcon.preserveAspect = true;
            itemIcon.raycastTarget = false;
            itemNameText = Label(itemRoot, "ItemName", 30, new Vector2(itemX, cardsViewport.y - 0.085f), new Vector2(520f, 40f), textColor);
            itemDescriptionText = Label(itemRoot, "ItemDescription", 19, new Vector2(itemX, cardsBottom - 0.05f), new Vector2(470f, 120f), mutedTextColor, Top);

            backButton = kit.TextButton(root, "Back", new Vector2(0.5f, 0.085f), center, Vector2.zero, new Vector2(320f, 56f), 24, TextAnchor.MiddleCenter, true,
                                        () => BackRequested?.Invoke());
            backButton.Label.text = "К главному столу";
            footerText = Label(root, "Footer", 16, new Vector2(0.5f, 0.032f), new Vector2(900f, 24f), mutedTextColor);
            canvasObject.SetActive(false);
        }

        /// <summary>Создаёт текстовую подпись интерфейса в заданной области.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="box">Размер области текста.</param>
        /// <param name="color">Цвет оформления.</param>
        /// <param name="top">Верхняя граница или признак верхней привязки.</param>
        private Text Label(RectTransform parent, string objectName, int size, Vector2 anchor, Vector2 box, Color color, bool top = false)
        {
            // Многострочные описания растут вниз от верхнего края, чтобы не налезать на карты.
            Text text = kit.Label(parent, objectName, size, top ? TextAnchor.UpperCenter : TextAnchor.MiddleCenter, FontStyle.Normal, Vector2.zero, box, anchor,
                                  new Vector2(0.5f, top ? 1f : 0.5f));
            text.color = color;
            return text;
        }
    }
}
