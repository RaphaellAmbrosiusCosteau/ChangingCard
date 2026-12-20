using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Минималистичный интерфейс боя поверх салуна: без панелей и плашек, только тонкие элементы по углам.
    /// Верхний левый угол — здоровье босса отдельной полоской на каждую фазу (<see cref="BattleHudBossHealth"/>), здоровье игрока
    /// и энергия с делениями, раунд и способность босса; при смене фазы босса — короткое затемнение с названием новой фазы;
    /// нижний правый — значки предметов (без текста) и «Завершить ход»; снизу по центру — короткая подсказка и «Отмена» при выборе линии или цели,
    /// а при выборе из списка (карта своего сброса, одна из способностей карты) — небольшая панель вариантов над подсказкой;
    /// при особой атаке босса — панель QTE в центре (<see cref="BattleHudQte"/>). Описания карт и предметов
    /// постоянно не показываются: их открывает правый клик по значку (<see cref="Tooltip"/>).
    /// Характеристики карт не дублируются — они напечатаны на самих картах. Кнопок добора нет: карты раздаются
    /// автоматически, остаток колоды и сброс подписаны у колоды на столе (<see cref="BattleDeckView"/>).
    /// Примитивы (надписи, кнопки-надписи, рамки) общие с экранами главного меню — <see cref="HudKit"/>.
    /// Строится в коде при запуске; цвета и размеры настраиваются в Inspector.
    /// О правилах не знает: показывает переданные данные и сообщает о нажатиях через события.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHud : MonoBehaviour
    {
        private const float Margin = 36f;
        private const float ItemIconSize = 58f;
        private const float BarLength = 330f;
        private const float ValueColumn = 58f;

        [Header("Style")]
        [SerializeField] private Font font;
        [SerializeField] private Color borderColor = new Color(0.66f, 0.48f, 0.22f, 1f);
        [SerializeField] private Color textColor = new Color(0.93f, 0.84f, 0.64f, 1f);
        [SerializeField] private Color mutedTextColor = new Color(0.70f, 0.62f, 0.50f, 1f);
        [SerializeField] private Color hoverTextColor = new Color(1f, 0.95f, 0.80f, 1f);
        [SerializeField] private Color errorColor = new Color(1f, 0.55f, 0.45f, 1f);
        [SerializeField] private Color healthColor = new Color(0.70f, 0.20f, 0.16f, 1f);
        [SerializeField] private Color energyColor = new Color(0.95f, 0.75f, 0.25f, 1f);
        [Tooltip("Пустое деление шкалы: бледная риска, видимая на любом фоне.")]
        [SerializeField] private Color emptySegmentColor = new Color(0.93f, 0.84f, 0.64f, 0.18f);
        [Tooltip("Вспышка изменившихся делений.")]
        [SerializeField] private Color flashColor = new Color(1f, 0.95f, 0.85f, 1f);
        [Tooltip("Тонкая тень текста для читаемости поверх салуна.")]
        [SerializeField] private Color textShadowColor = new Color(0f, 0f, 0f, 0.65f);
        [Tooltip("Опорное разрешение: чем больше, тем компактнее интерфейс относительно стола.")]
        [SerializeField] private Vector2 referenceResolution = new Vector2(1920f, 1080f);
        [SerializeField, Min(0.1f)] private float toastDuration = 2.8f;
        [SerializeField, Min(0.1f)] private float bannerDuration = 1.1f;
        [Tooltip("Длительность перехода фазы босса: затемнение, название новой фазы, реплика.")]
        [SerializeField, Min(0.5f)] private float phaseTransitionDuration = 2.4f;
        [Tooltip("Нарастание и спад затемнения перехода фазы; в середине нарастания меняется портрет и полоски здоровья.")]
        [SerializeField, Min(0.05f)] private float phaseTransitionFade = 0.4f;

        private const float ChoiceRowHeight = 40f;
        private const float ChoiceWidth = 560f;

        private readonly HudButton[] consumableButtons = new HudButton[2];
        private readonly List<HudButton> choiceButtons = new List<HudButton>();

        // Движок очищает предложения после использования; HUD держит их до конца раунда, чтобы показать «использовано».
        private readonly List<ConsumableDefinition> shownOffers = new List<ConsumableDefinition>();

        private HudKit kit;
        private Text bossName;
        private Text bossAbility;
        private BattleHudHover bossAbilityHover;
        private BattleHudBossHealth bossHealth;
        private BattleHudGauge playerHealth;
        private BattleHudGauge playerEnergy;
        private Text energyValue;
        private Text roundText;
        private HudButton activeItemButton;
        private ActiveItemDefinition shownActiveItem;
        private BattleHudGauge activeItemCooldown;
        private RectTransform activeItemCooldownRect;
        private HudButton endTurnButton;
        private Text detailText;
        private Text hintText;
        private Text toastText;
        private Text bannerText;
        private HudButton cancelButton;
        private GameObject endPanel;
        private Text endTitle;
        private Text endBody;
        private BattleTooltipView tooltip;
        private BattleHudQte qte;
        private RectTransform choicePanel;
        private Text choiceTitle;
        private Action<int> choicePicked;
        private BattleIconSet icons;
        private GameObject phaseOverlay;
        private Image phaseDim;
        private Text phaseTitle;
        private Text phaseLine;
        private IReadOnlyList<BossPhaseDefinition> bossPhases;
        private string bossDisplayName = string.Empty;
        private float phaseElapsed = -1f;
        private int pendingPhase = -1;
        private string bossAbilityDetail;
        private int displayedRound;
        private BattlePhase displayedPhase;
        private float toastRemaining;
        private float bannerRemaining;

        /// <summary>Выбран вариант расходника (индекс).</summary>
        public event Action<int> ConsumableRequested;

        /// <summary>Выбран активный предмет.</summary>
        public event Action ActiveItemRequested;

        /// <summary>Запрошено завершение хода.</summary>
        public event Action EndTurnRequested;

        /// <summary>Нажата кнопка отмены.</summary>
        public event Action CancelRequested;

        /// <summary>Запрошен новый бой.</summary>
        public event Action RestartRequested;

        /// <summary>Запрошен выход в главное меню.</summary>
        public event Action MainMenuRequested;

        /// <summary>Находится ли указатель над элементом интерфейса.</summary>
        public bool IsPointerOverUi => EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        /// <summary>Единственное всплывающее окно описания.</summary>
        public BattleTooltipView Tooltip => tooltip;

        /// <summary>Панель QTE (предупреждение, клавиша, время, итог).</summary>
        public BattleHudQte Qte => qte;

        /// <summary>
        /// Задаёт набор значков предметов.
        /// </summary>
        /// <param name="iconSet">Набор значков для интерфейса.</param>
        public void SetIcons(BattleIconSet iconSet)
        {
            icons = iconSet;
        }

        /// <summary>
        /// Находит значок предмета под указателем (для правого клика): расходник или активный предмет.
        /// </summary>
        /// <param name="item">Определение предмета (<see cref="ConsumableDefinition"/> или <see cref="ActiveItemDefinition"/>).</param>
        /// <param name="screenCenter">Центр значка в пикселях экрана.</param>
        /// <param name="clearance">Половина размера значка в пикселях.</param>
        /// <returns>True, если указатель над значком предмета.</returns>
        public bool TryGetHoveredItem(out ScriptableObject item, out Vector2 screenCenter, out float clearance)
        {
            for (int i = 0; i < consumableButtons.Length; i++)
            {
                if (consumableButtons[i].Hover.IsHovered && i < shownOffers.Count)
                {
                    item = shownOffers[i];
                    return Center(consumableButtons[i], out screenCenter, out clearance);
                }
            }

            if (activeItemButton.Hover.IsHovered && shownActiveItem != null)
            {
                item = shownActiveItem;
                return Center(activeItemButton, out screenCenter, out clearance);
            }

            item = null;
            screenCenter = Vector2.zero;
            clearance = 0f;
            return false;
        }

        /// <summary>Идёт ли сейчас переход фазы босса.</summary>
        public bool IsPhaseTransitionPlaying => phaseElapsed >= 0f;

        /// <summary>
        /// Задаёт максимумы шкал: по делению на каждую единицу здоровья и энергии; у босса — по полоске на фазу.
        /// </summary>
        /// <param name="playerHealthMax">Предел здоровья игрока.</param>
        /// <param name="phases">Упорядоченные определения фаз противника.</param>
        /// <param name="energyMax">Верхний предел энергии.</param>
        public void SetLimits(int playerHealthMax, IReadOnlyList<BossPhaseDefinition> phases, int energyMax)
        {
            playerHealth.SetMax(Mathf.Max(1, playerHealthMax));
            bossPhases = phases;
            bossHealth.SetPhases(phases);

            // Ромбы энергии занимают ту же ширину, что и полосы здоровья.
            int energy = Mathf.Max(1, energyMax);
            float step = BarLength / energy;
            playerEnergy.Configure(BattleHudGauge.Shape.Diamond, step, Mathf.Min(20f, step * 0.8f), energyColor, emptySegmentColor, flashColor, energyValue);
            playerEnergy.SetMax(energy);
        }

        /// <summary>
        /// Обновляет интерфейс по фактическому состоянию боя.
        /// </summary>
        /// <param name="engine">Бой.</param>
        /// <param name="commandsEnabled">Доступны ли сейчас команды хода.</param>
        /// <param name="syncState">
        /// Сверить показатели с фактическим состоянием. Пока проигрываются события, передаётся false:
        /// здоровье, энергия и раунд меняются по ходу событий, а не прыгают сразу к итогу,
        /// предметы остаются прежними до конца проигрывания, кнопки только блокируются.
        /// </param>
        public void Refresh(BattleEngine engine, bool commandsEnabled, bool syncState = true)
        {
            if (!syncState)
            {
                LockCommands();
                return;
            }

            SideState player = engine.Player;
            BossDefinition bossDefinition = engine.BossDefinition;
            SetDisplayedHealth(BattleSide.Player, player.Health);
            if (!IsPhaseTransitionPlaying)
            {
                bossHealth.Show(engine.BossPhases.CurrentIndex, engine.Boss.Health);
            }

            SetDisplayedEnergy(player.Energy);
            displayedRound = engine.Round;
            displayedPhase = engine.Phase;
            UpdateRoundCaption();

            bossDisplayName = bossDefinition.DisplayName;
            UpdateBossCaption();
            int abilityCooldown = engine.GetBossAbilityCooldown();
            bossAbility.text = abilityCooldown > 0 ? $"«{bossDefinition.AbilityName}» · через {abilityCooldown} р." : $"«{bossDefinition.AbilityName}» · готова";
            bossAbilityDetail = Detail(bossDefinition.AbilityName, bossDefinition.Title, bossDefinition.AbilityDescription, null);

            bool playerTurn = engine.Phase == BattlePhase.PlayerTurn && commandsEnabled;
            RefreshItems(engine, player, playerTurn);

            endTurnButton.Button.interactable = playerTurn;
            endTurnButton.Dimmed = !playerTurn;
            Paint(endTurnButton);
            RefreshDetail();
        }

        /// <summary>
        /// Показывает здоровье героя (во время проигрывания событий — промежуточное значение).
        /// Изменение сопровождается короткой вспышкой делений.
        /// </summary>
        /// <param name="side">Сторона боя.</param>
        /// <param name="health">Текущее здоровье.</param>
        public void SetDisplayedHealth(BattleSide side, int health)
        {
            if (side == BattleSide.Player)
            {
                playerHealth.SetValue(health);
            }
            else
            {
                bossHealth.SetCurrentHealth(health);
            }
        }

        /// <summary>
        /// Показывает начало фазы босса (полоска новой фазы полная) и подпись состояния у имени.
        /// </summary>
        /// <param name="phaseIndex">Индекс фазы босса.</param>
        public void SetDisplayedBossPhase(int phaseIndex)
        {
            bossHealth.SetPhase(phaseIndex);
            UpdateBossCaption();
        }

        /// <summary>
        /// Короткий переход фазы босса: стол затемняется, появляются название новой фазы и реплика босса,
        /// в середине нарастания полоски здоровья переключаются на новую фазу, затем затемнение спадает.
        /// </summary>
        /// <param name="phaseIndex">Номер новой фазы (с 0).</param>
        /// <param name="swapAt">Через сколько секунд стоит сменить портрет (затемнение уже плотное).</param>
        /// <returns>Длительность перехода: на это время проигрывание событий приостанавливается.</returns>
        public float ShowBossPhaseTransition(int phaseIndex, out float swapAt)
        {
            swapAt = 0f;
            if (bossPhases == null || phaseIndex < 0 || phaseIndex >= bossPhases.Count)
            {
                SetDisplayedBossPhase(phaseIndex);
                return 0.1f;
            }

            BossPhaseDefinition phase = bossPhases[phaseIndex];
            Color accent = phase.Visuals.BarColor;
            phaseTitle.text = $"<size=26><color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(accent, Color.white, 0.45f))}>Фаза {phaseIndex + 1} из {bossPhases.Count}</color></size>\n{phase.DisplayName}";
            string line = phase.Visuals.TransitionLine;
            phaseLine.text = string.IsNullOrEmpty(line) ? phase.Description : $"{bossDisplayName}: {line}";
            pendingPhase = phaseIndex;
            phaseElapsed = 0f;
            phaseOverlay.SetActive(true);
            PaintPhaseOverlay(0f);
            tooltip.Hide();
            swapAt = phaseTransitionFade * 0.5f;
            return phaseTransitionDuration;
        }

        /// <summary>
        /// Показывает энергию игрока.
        /// </summary>
        /// <param name="energy">Доступная энергия.</param>
        public void SetDisplayedEnergy(int energy)
        {
            playerEnergy.SetValue(energy);
        }

        /// <summary>
        /// Показывает номер раунда во время проигрывания событий.
        /// </summary>
        /// <param name="round">Номер раунда боя.</param>
        public void SetDisplayedRound(int round)
        {
            displayedRound = round;
            UpdateRoundCaption();
        }

        /// <summary>
        /// Показывает фазу хода во время проигрывания событий.
        /// </summary>
        /// <param name="phase">Данные текущей фазы боя.</param>
        public void SetDisplayedPhase(BattlePhase phase)
        {
            displayedPhase = phase;
            UpdateRoundCaption();
        }

        /// <summary>
        /// Показывает короткую подсказку управления для текущего состояния (пустая строка — скрыть).
        /// </summary>
        /// <param name="hint">Краткая подсказка для пользователя.</param>
        public void SetHint(string hint)
        {
            hintText.text = hint;
        }

        /// <summary>
        /// Показывает временное сообщение; ошибки (причина отказа) выделяются цветом.
        /// </summary>
        /// <param name="message">Текст сообщения.</param>
        /// <param name="isError">Признак сообщения об ошибке.</param>
        public void ShowToast(string message, bool isError)
        {
            toastText.text = message;
            toastText.color = isError ? errorColor : textColor;
            toastRemaining = toastDuration;
        }

        /// <summary>
        /// Показывает надпись по центру экрана на мгновение (раунд, фаза).
        /// </summary>
        /// <param name="message">Текст сообщения.</param>
        public void ShowBanner(string message)
        {
            bannerText.text = message;
            bannerRemaining = bannerDuration;
        }

        /// <summary>
        /// Показывает компактную кнопку отмены (при выборе линии или цели).
        /// </summary>
        /// <param name="visible">Признак видимости объекта.</param>
        public void SetCancelVisible(bool visible)
        {
            cancelButton.Button.gameObject.SetActive(visible);
        }

        /// <summary>Открыта ли панель выбора.</summary>
        public bool ChoicesVisible => choicePanel != null && choicePanel.gameObject.activeSelf;

        /// <summary>
        /// Показывает панель вариантов над подсказкой. Недоступные варианты приглушены, но нажимаются —
        /// причину отказа покажет сообщение (как у остальных кнопок интерфейса).
        /// </summary>
        /// <param name="title">Что выбрать.</param>
        /// <param name="options">Подписи вариантов и их доступность.</param>
        /// <param name="picked">Вызывается с индексом нажатого варианта.</param>
        public void ShowChoices(string title, IReadOnlyList<(string Label, bool Enabled)> options, Action<int> picked)
        {
            choicePicked = picked;
            choiceTitle.text = title;
            while (choiceButtons.Count < options.Count)
            {
                int index = choiceButtons.Count;
                HudButton button = TextButton(choicePanel, $"Choice_{index}", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero,
                                              new Vector2(ChoiceWidth - 32f, ChoiceRowHeight - 4f), 20, TextAnchor.MiddleCenter, false, () => choicePicked?.Invoke(index));
                choiceButtons.Add(button);
            }

            for (int i = 0; i < choiceButtons.Count; i++)
            {
                HudButton button = choiceButtons[i];
                bool shown = i < options.Count;
                button.Button.gameObject.SetActive(shown);
                if (!shown)
                {
                    continue;
                }

                ((RectTransform)button.Button.transform).anchoredPosition = new Vector2(0f, 14f + (options.Count - 1 - i) * ChoiceRowHeight);
                button.Label.text = options[i].Label;
                kit.SetDimmed(button, !options[i].Enabled);
            }

            choicePanel.sizeDelta = new Vector2(ChoiceWidth, 64f + options.Count * ChoiceRowHeight);
            choicePanel.gameObject.SetActive(true);
            tooltip.Hide();
        }

        /// <summary>
        /// Скрывает панель вариантов.
        /// </summary>
        public void HideChoices()
        {
            choicePicked = null;
            if (choicePanel != null)
            {
                choicePanel.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Показывает или скрывает весь интерфейс боя (например, под экраном награды).
        /// </summary>
        /// <param name="visible">Признак видимости объекта.</param>
        public void SetVisible(bool visible)
        {
            var canvas = GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.enabled = visible;
            }

            if (!visible)
            {
                tooltip.Hide();
            }
        }

        /// <summary>
        /// Показывает итог боя.
        /// </summary>
        /// <param name="outcome">Итог игрового действия или испытания.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        public void ShowEnd(BattleOutcome outcome, string body)
        {
            qte.Hide();
            endPanel.SetActive(true);
            endTitle.text = outcome == BattleOutcome.Victory ? "Победа" : "Поражение";
            endBody.text = body;
            SetCancelVisible(false);
            tooltip.Hide();
            RefreshDetail();
        }

        /// <summary>
        /// Строит интерфейс.
        /// </summary>
        private void Awake()
        {
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }

            Build();
        }

        /// <summary>
        /// Гасит временные сообщения.
        /// </summary>
        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (toastRemaining > 0f)
            {
                toastRemaining -= deltaTime;
                Color color = toastText.color;
                color.a = Mathf.Clamp01(toastRemaining / 0.4f);
                toastText.color = color;
            }

            if (bannerRemaining > 0f)
            {
                bannerRemaining -= deltaTime;
                Color color = bannerText.color;
                color.a = Mathf.Clamp01(bannerRemaining / (bannerDuration * 0.4f));
                bannerText.color = color;
            }

            if (phaseElapsed >= 0f)
            {
                TickPhaseTransition(deltaTime);
            }
        }

        /// <summary>
        /// Ведёт переход фазы: нарастание, удержание и спад затемнения; полоски переключаются в середине нарастания.
        /// </summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private void TickPhaseTransition(float deltaTime)
        {
            phaseElapsed += deltaTime;
            if (pendingPhase >= 0 && phaseElapsed >= phaseTransitionFade * 0.5f)
            {
                SetDisplayedBossPhase(pendingPhase);
                pendingPhase = -1;
            }

            if (phaseElapsed >= phaseTransitionDuration)
            {
                phaseElapsed = -1f;
                phaseOverlay.SetActive(false);
                return;
            }

            float fadeIn = Mathf.Clamp01(phaseElapsed / phaseTransitionFade);
            float fadeOut = Mathf.Clamp01((phaseTransitionDuration - phaseElapsed) / phaseTransitionFade);
            PaintPhaseOverlay(Mathf.Min(fadeIn, fadeOut));
        }

        /// <summary>Устанавливает непрозрачность предупреждения о смене фазы.</summary>
        /// <param name="alpha">Непрозрачность от 0 до 1.</param>
        private void PaintPhaseOverlay(float alpha)
        {
            phaseDim.color = new Color(0f, 0f, 0f, 0.62f * alpha);
            phaseTitle.color = new Color(textColor.r, textColor.g, textColor.b, alpha);
            phaseLine.color = new Color(mutedTextColor.r, mutedTextColor.g, mutedTextColor.b, alpha);
        }

        /// <summary>
        /// Имя босса и, если фаз несколько, номер фазы и подпись её состояния.
        /// </summary>
        private void UpdateBossCaption()
        {
            int index = bossHealth.CurrentPhase;
            if (bossPhases == null || bossPhases.Count < 2 || index >= bossPhases.Count)
            {
                bossName.text = bossDisplayName;
                return;
            }

            BossPhaseDefinition phase = bossPhases[index];
            string label = !string.IsNullOrEmpty(phase.Visuals.StateLabel) ? phase.Visuals.StateLabel : phase.DisplayName;
            string muted = ColorUtility.ToHtmlStringRGBA(mutedTextColor);
            bossName.text = $"{bossDisplayName}  <size=19><color=#{muted}>· фаза {index + 1}/{bossPhases.Count} · {label}</color></size>";
        }

        // ---------------------------------------------------------------- Refresh helpers

        /// <summary>Блокирует кнопки боевых действий на время проигрывания событий.</summary>
        private void LockCommands()
        {
            foreach (HudButton button in consumableButtons)
            {
                Lock(button);
            }

            Lock(activeItemButton);
            Lock(endTurnButton);
        }

        /// <summary>Переводит переданную кнопку в недоступное состояние.</summary>
        /// <param name="button">Кнопка интерфейса и её представление.</param>
        private void Lock(HudButton button)
        {
            button.Button.interactable = false;
            button.Dimmed = true;
            Paint(button);
        }

        /// <summary>Обновляет подпись текущего раунда.</summary>
        private void UpdateRoundCaption()
        {
            string phase = displayedPhase == BattlePhase.PlayerTurn ? "ваш ход"
                : displayedPhase == BattlePhase.Finished ? "бой окончен"
                : displayedPhase == BattlePhase.BossSpecial ? "атака босса" : "ход соперника";
            roundText.text = $"Раунд {displayedRound} · {phase}";
        }

        /// <summary>Обновляет подписи и доступность предметов боя.</summary>
        /// <param name="engine">Движок текущего боя.</param>
        /// <param name="player">Состояние стороны игрока.</param>
        /// <param name="playerTurn">Признак хода игрока.</param>
        private void RefreshItems(BattleEngine engine, SideState player, bool playerTurn)
        {
            if (player.Offers.Count > 0)
            {
                shownOffers.Clear();
                shownOffers.AddRange(player.Offers);
            }
            else if (!player.ConsumableUsedThisRound)
            {
                shownOffers.Clear();
            }

            for (int i = 0; i < consumableButtons.Length; i++)
            {
                HudButton button = consumableButtons[i];
                bool hasOffer = i < shownOffers.Count;
                button.Button.gameObject.SetActive(hasOffer);
                if (!hasOffer)
                {
                    continue;
                }

                button.Icon.sprite = icons != null ? icons.For(shownOffers[i]) : null;
                button.Button.interactable = playerTurn;
                button.Dimmed = !playerTurn || player.ConsumableUsedThisRound;
                Paint(button);
            }

            ActiveItemDefinition activeItem = player.ActiveItem;
            shownActiveItem = activeItem;
            activeItemButton.Button.gameObject.SetActive(activeItem != null);
            if (activeItem == null)
            {
                return;
            }

            int cooldown = engine.GetActiveItemCooldown(BattleSide.Player);
            int total = Mathf.Max(cooldown, activeItem.CooldownRounds);
            activeItemButton.Icon.sprite = icons != null ? icons.For(activeItem) : null;
            activeItemButton.Button.interactable = playerTurn;
            activeItemButton.Dimmed = !playerTurn || cooldown > 0;

            // Индикатор перезарядки под значком: ромбы заполняются по мере восстановления, все заполнены — предмет готов.
            activeItemCooldown.SetMax(total);
            activeItemCooldown.SetValue(total - cooldown);
            activeItemCooldownRect.sizeDelta = new Vector2(total * 14f, 12f);
            Paint(activeItemButton);
        }

        /// <summary>Обновляет оформление конкретной кнопки боя.</summary>
        /// <param name="button">Кнопка интерфейса и её представление.</param>
        private void Paint(HudButton button)
        {
            kit.Paint(button);
        }

        /// <summary>
        /// Пояснение способности босса в верхнем правом углу — только пока указатель над её названием.
        /// </summary>
        private void RefreshDetail()
        {
            detailText.text = bossAbilityHover != null && bossAbilityHover.IsHovered ? bossAbilityDetail : string.Empty;
        }

        /// <summary>Возвращает экранный центр кнопки и отступ для подсказки.</summary>
        /// <param name="button">Кнопка интерфейса и её представление.</param>
        /// <param name="screenCenter">Экранная координата центра, возвращаемая методом.</param>
        /// <param name="clearance">Свободный отступ вокруг объекта.</param>
        private static bool Center(HudButton button, out Vector2 screenCenter, out float clearance)
        {
            var rect = (RectTransform)button.Button.transform;
            Vector3[] corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            screenCenter = (corners[0] + corners[2]) * 0.5f;
            clearance = Mathf.Abs(corners[2].x - corners[0].x) * 0.5f;
            return true;
        }

        /// <summary>Собирает подробный текст действия с причиной недоступности.</summary>
        /// <param name="title">Заголовок элемента.</param>
        /// <param name="subtitle">Текст подзаголовка или пояснения.</param>
        /// <param name="body">Основной текст окна или подсказки.</param>
        /// <param name="reason">Причина ограничения или отказа.</param>
        private string Detail(string title, string subtitle, string body, string reason)
        {
            string muted = ColorUtility.ToHtmlStringRGBA(mutedTextColor);
            string result = $"<size=26><b>{title}</b></size>\n<size=18><i><color=#{muted}>{subtitle}</color></i></size>\n{body}";
            if (!string.IsNullOrEmpty(reason))
            {
                result += $"\n<color=#{ColorUtility.ToHtmlStringRGBA(errorColor)}>{reason}</color>";
            }

            return result;
        }

        // ---------------------------------------------------------------- Construction

        /// <summary>Строит экранные элементы боевого интерфейса.</summary>
        private void Build()
        {
            kit = new HudKit(font, borderColor, textColor, mutedTextColor, hoverTextColor, errorColor, textShadowColor);
            HudKit.SetupCanvas(gameObject, referenceResolution, 10);

            var root = (RectTransform)transform;

            // Затемнение перехода фазы — под остальным интерфейсом: стол темнеет, а полоски здоровья видны.
            BuildPhaseOverlay(root);
            BuildVitals(root);
            BuildItems(root);
            BuildCenter(root);
            BuildQte(root);
            BuildEnd(root);

            var tooltipObject = new GameObject("Tooltip", typeof(RectTransform));
            tooltip = tooltipObject.AddComponent<BattleTooltipView>();
            tooltip.Build(root, font, hoverTextColor, textColor, new Color(borderColor.r, borderColor.g, borderColor.b, 0.8f));
        }

        /// <summary>
        /// Верхний левый угол: босс, игрок, энергия и раунд — колонка чисел слева, шкалы с делениями справа от неё.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private void BuildVitals(RectTransform root)
        {
            RectTransform group = Rect(root, "Vitals", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(Margin, -28f), new Vector2(520f, 260f));
            bossName = Label(group, "BossName", 24, TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(0f, 0f), new Vector2(560f, 30f));
            bossHealth = BossGauge(group, "BossHealth", -44f, 12f, textColor);
            bossAbility = Label(group, "BossAbility", 19, TextAnchor.MiddleLeft, FontStyle.Italic, new Vector2(0f, -60f), new Vector2(480f, 26f));
            bossAbility.color = mutedTextColor;
            bossAbility.raycastTarget = true;
            bossAbilityHover = bossAbility.gameObject.AddComponent<BattleHudHover>();
            bossAbilityHover.HoverChanged += _ => RefreshDetail();

            Label(group, "PlayerName", 24, TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(0f, -104f), new Vector2(200f, 30f)).text = "Вы";
            playerHealth = Gauge(group, "PlayerHealth", -148f, BattleHudGauge.Shape.Bar, 12f, healthColor, textColor);
            playerEnergy = Gauge(group, "PlayerEnergy", -182f, BattleHudGauge.Shape.Diamond, 20f, energyColor, energyColor);
            energyValue = playerEnergy.GetComponentInChildren<Text>();
            roundText = Label(group, "Round", 19, TextAnchor.MiddleLeft, FontStyle.Normal, new Vector2(0f, -208f), new Vector2(480f, 26f));
            roundText.color = mutedTextColor;
        }

        /// <summary>
        /// Нижний правый угол: «Завершить ход» и над ним строка значков — два припаса раунда и активный предмет
        /// с индикатором перезарядки. Текста у предметов нет: название и описание открывает правый клик по значку.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private void BuildItems(RectTransform root)
        {
            RectTransform group = Rect(root, "Items", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Margin, 28f), new Vector2(440f, 160f));
            Vector2 corner = new Vector2(1f, 0f);
            endTurnButton = TextButton(group, "EndTurn", corner, corner, Vector2.zero, new Vector2(236f, 50f), 22, TextAnchor.MiddleCenter, true, () => EndTurnRequested?.Invoke());
            endTurnButton.Label.text = "Завершить ход";

            float y = 50f + 18f + 12f;
            activeItemButton = IconButton(group, "ActiveItem", new Vector2(0f, y), () => ActiveItemRequested?.Invoke());
            activeItemCooldownRect = Rect((RectTransform)activeItemButton.Button.transform, "Cooldown", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(42f, 12f));
            activeItemCooldown = activeItemCooldownRect.gameObject.AddComponent<BattleHudGauge>();
            activeItemCooldown.Configure(BattleHudGauge.Shape.Diamond, 14f, 11f, energyColor, emptySegmentColor, flashColor, null);

            for (int i = 0; i < consumableButtons.Length; i++)
            {
                int index = i;
                // Тот же порядок, что у жетонов на столе: первый вариант ближе к игроку (правее, рядом с активным предметом).
                float x = -(ItemIconSize + 22f) * (i + 1) - 10f;
                consumableButtons[i] = IconButton(group, $"Consumable_{i}", new Vector2(x, y), () => ConsumableRequested?.Invoke(index));
            }
        }

        /// <summary>
        /// Центр: подсказка и «Отмена» снизу, короткие сообщения сверху, надпись раунда,
        /// пояснение способности босса в верхнем правом углу.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private void BuildCenter(RectTransform root)
        {
            Vector2 bottom = new Vector2(0.5f, 0f);
            hintText = Label(root, "Hint", 19, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, 22f), new Vector2(1100f, 28f), bottom, bottom);
            hintText.color = mutedTextColor;

            cancelButton = TextButton(root, "Cancel", bottom, bottom, new Vector2(0f, 62f), new Vector2(160f, 44f), 20, TextAnchor.MiddleCenter, true, () => CancelRequested?.Invoke());
            cancelButton.Label.text = "Отмена";
            SetCancelVisible(false);

            Vector2 top = new Vector2(0.5f, 1f);
            toastText = Label(root, "Toast", 24, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, -34f), new Vector2(1100f, 34f), top, top);
            toastText.color = new Color(textColor.r, textColor.g, textColor.b, 0f);

            Vector2 center = new Vector2(0.5f, 0.5f);
            bannerText = Label(root, "Banner", 44, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, 150f), new Vector2(1000f, 64f), center, center);
            bannerText.color = new Color(textColor.r, textColor.g, textColor.b, 0f);

            Vector2 topRight = new Vector2(1f, 1f);
            detailText = Label(root, "Detail", 21, TextAnchor.UpperRight, FontStyle.Normal, new Vector2(-Margin, -28f), new Vector2(460f, 200f), topRight, topRight);

            // Панель вариантов: над «Отменой», появляется только при выборе из списка.
            choicePanel = Rect(root, "Choices", bottom, bottom, new Vector2(0f, 116f), new Vector2(ChoiceWidth, 120f));
            var choiceBack = choicePanel.gameObject.AddComponent<Image>();
            choiceBack.color = new Color(0.06f, 0.04f, 0.02f, 0.72f);
            kit.Frame(choicePanel, new Color(borderColor.r, borderColor.g, borderColor.b, 0.6f));
            choiceTitle = Label(choicePanel, "Title", 21, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, -8f), new Vector2(ChoiceWidth - 24f, 30f),
                                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            choiceTitle.color = mutedTextColor;
            choicePanel.gameObject.SetActive(false);
        }

        /// <summary>
        /// Переход фазы босса: полупрозрачное затемнение стола, название новой фазы и реплика. Скрыт, пока перехода нет;
        /// нажатия не перехватывает — во время перехода действия и так заблокированы проигрыванием событий.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private void BuildPhaseOverlay(RectTransform root)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform overlay = Rect(root, "BossPhase", Vector2.zero, center, Vector2.zero, Vector2.zero);
            overlay.anchorMax = Vector2.one;
            phaseDim = overlay.gameObject.AddComponent<Image>();
            phaseDim.raycastTarget = false;
            phaseTitle = Label(overlay, "Title", 54, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, 60f), new Vector2(1100f, 130f), center, center);
            phaseLine = Label(overlay, "Line", 24, TextAnchor.UpperCenter, FontStyle.Italic, new Vector2(0f, -10f), new Vector2(1000f, 80f), center, new Vector2(0.5f, 1f));
            phaseTitle.raycastTarget = false;
            phaseLine.raycastTarget = false;
            phaseOverlay = overlay.gameObject;
            phaseOverlay.SetActive(false);
        }

        /// <summary>
        /// QTE: панель задания в центре над столом и надпись итога. Скрыта, пока QTE нет; нажатия мыши не перехватывает.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private void BuildQte(RectTransform root)
        {
            RectTransform rect = kit.Fill(root, "Qte");
            qte = rect.gameObject.AddComponent<BattleHudQte>();
            qte.Build(kit, borderColor, errorColor, energyColor, emptySegmentColor);
        }

        /// <summary>
        /// Итог боя: затемнение стола, крупная надпись и два текстовых действия.
        /// </summary>
        /// <param name="root">Корневой объект обрабатываемой иерархии.</param>
        private void BuildEnd(RectTransform root)
        {
            Vector2 center = new Vector2(0.5f, 0.5f);
            RectTransform end = Rect(root, "End", Vector2.zero, center, Vector2.zero, Vector2.zero);
            end.anchorMax = Vector2.one;
            var dim = end.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.55f);
            endPanel = end.gameObject;
            endTitle = Label(end, "Title", 64, TextAnchor.MiddleCenter, FontStyle.Normal, new Vector2(0f, 130f), new Vector2(900f, 80f), center, center);
            endBody = Label(end, "Body", 22, TextAnchor.UpperCenter, FontStyle.Normal, new Vector2(0f, 72f), new Vector2(900f, 150f), center, new Vector2(0.5f, 1f));
            endBody.color = mutedTextColor;
            TextButton(end, "Restart", center, new Vector2(1f, 0.5f), new Vector2(-12f, -130f), new Vector2(250f, 50f), 22, TextAnchor.MiddleCenter, true, () => RestartRequested?.Invoke())
                .Label.text = "Сыграть снова";
            TextButton(end, "MainMenu", center, new Vector2(0f, 0.5f), new Vector2(12f, -130f), new Vector2(250f, 50f), 22, TextAnchor.MiddleCenter, true, () => MainMenuRequested?.Invoke())
                .Label.text = "В главное меню";
            endPanel.SetActive(false);
        }

        // ---------------------------------------------------------------- Primitives

        /// <summary>Создаёт прямоугольник интерфейса с заданными якорем и размерами.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="pivot">Опорная точка прямоугольника.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        private RectTransform Rect(RectTransform parent, string objectName, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            return kit.Rect(parent, objectName, anchor, pivot, position, size);
        }

        /// <summary>Создаёт текстовую подпись интерфейса в заданной области.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="alignment">Выравнивание надписи внутри её области.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="box">Размер области текста.</param>
        private Text Label(RectTransform parent, string objectName, int size, TextAnchor alignment, FontStyle style, Vector2 position, Vector2 box)
        {
            return Label(parent, objectName, size, alignment, style, position, box, new Vector2(0f, 1f), new Vector2(0f, 1f));
        }

        /// <summary>Создаёт текстовую подпись интерфейса в заданной области.</summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="size">Размер создаваемого объекта.</param>
        /// <param name="alignment">Выравнивание надписи внутри её области.</param>
        /// <param name="style">Параметры визуального оформления.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="box">Размер области текста.</param>
        /// <param name="anchor">Точка привязки элемента.</param>
        /// <param name="pivot">Опорная точка прямоугольника.</param>
        private Text Label(RectTransform parent, string objectName, int size, TextAnchor alignment, FontStyle style, Vector2 position, Vector2 box, Vector2 anchor, Vector2 pivot)
        {
            return kit.Label(parent, objectName, size, alignment, style, position, box, anchor, pivot);
        }

        /// <summary>
        /// Шкала с числом слева; y — центральная линия шкалы относительно верха группы.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="y">Вертикальная координата.</param>
        /// <param name="shape">Форма фигуры или области размещения.</param>
        /// <param name="thickness">Толщина элемента.</param>
        /// <param name="fill">Цвет заливки фигуры.</param>
        /// <param name="valueColor">Цвет числового значения.</param>
        private BattleHudGauge Gauge(RectTransform parent, string objectName, float y, BattleHudGauge.Shape shape, float thickness, Color fill, Color valueColor)
        {
            RectTransform rect = Rect(parent, objectName, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ValueColumn, y), new Vector2(BarLength, Mathf.Max(thickness, 20f)));
            Text value = Label(rect, "Value", 28, TextAnchor.MiddleLeft, FontStyle.Bold, new Vector2(-ValueColumn, 0f), new Vector2(ValueColumn - 8f, 34f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            value.color = valueColor;
            var gauge = rect.gameObject.AddComponent<BattleHudGauge>();
            gauge.Configure(shape, BarLength, thickness, fill, emptySegmentColor, flashColor, value);
            return gauge;
        }

        /// <summary>
        /// Здоровье босса по фазам с числом текущей фазы слева; y — центральная линия полосок относительно верха группы.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="y">Вертикальная координата.</param>
        /// <param name="thickness">Толщина элемента.</param>
        /// <param name="valueColor">Цвет числового значения.</param>
        private BattleHudBossHealth BossGauge(RectTransform parent, string objectName, float y, float thickness, Color valueColor)
        {
            RectTransform rect = Rect(parent, objectName, new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(ValueColumn, y), new Vector2(BarLength, Mathf.Max(thickness, 20f)));
            Text value = Label(rect, "Value", 28, TextAnchor.MiddleLeft, FontStyle.Bold, new Vector2(-ValueColumn, 0f), new Vector2(ValueColumn - 8f, 34f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f));
            value.color = valueColor;
            var gauge = rect.gameObject.AddComponent<BattleHudBossHealth>();
            gauge.Configure(BarLength, thickness, emptySegmentColor, flashColor, value);
            return gauge;
        }

        /// <summary>
        /// Квадратная кнопка-значок предмета (правый нижний угол группы предметов): только картинка,
        /// подсветка при наведении — яркостью значка. Подпись пустая и нужна лишь для единой окраски.
        /// </summary>
        /// <param name="parent">Родительский объект для создаваемого элемента.</param>
        /// <param name="objectName">Имя создаваемого или настраиваемого объекта.</param>
        /// <param name="position">Начальная позиция объекта.</param>
        /// <param name="onClick">Обработчик нажатия кнопки.</param>
        private HudButton IconButton(RectTransform parent, string objectName, Vector2 position, Action onClick)
        {
            Vector2 corner = new Vector2(1f, 0f);
            HudButton result = TextButton(parent, objectName, corner, corner, position, new Vector2(ItemIconSize, ItemIconSize), 16, TextAnchor.MiddleCenter, false, onClick);
            RectTransform iconRect = Rect((RectTransform)result.Button.transform, "Icon", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ItemIconSize, ItemIconSize));
            result.Icon = iconRect.gameObject.AddComponent<Image>();
            result.Icon.preserveAspect = true;
            result.Icon.raycastTarget = false;
            Paint(result);
            return result;
        }

        /// <summary>Создаёт текстовую кнопку и связывает её с обработчиком нажатия.</summary>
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
        private HudButton TextButton(RectTransform parent, string objectName, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, int fontSize,
                                     TextAnchor alignment, bool framed, Action onClick)
        {
            return kit.TextButton(parent, objectName, anchor, pivot, position, size, fontSize, alignment, framed, onClick);
        }
    }
}
