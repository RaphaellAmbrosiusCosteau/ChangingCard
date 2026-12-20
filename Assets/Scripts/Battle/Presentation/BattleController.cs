using System;
using System.Collections.Generic;
using ChangingCard.Battle.Presentation.States;
using ChangingCard.CameraControl;
using ChangingCard.Common;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Координатор боя в салуне (по образцу <see cref="Menu.MenuController"/>): создаёт бой по настройке и прогрессу —
    /// с противником, личной колодой и активным предметом, выбранными на столе главного меню (<see cref="BattleSetup"/>),
    /// держит текущее состояние взаимодействия, переводит ввод (W/S, указатель, левый и правый клик)
    /// и кнопки интерфейса в действия, проигрывает события боя на столе и сохраняет итог. Награду за победу выдаёт
    /// <see cref="BossRewards"/>, а показывает <see cref="BossRewardScreen"/>; сам контроллер только связывает их.
    /// Правый клик по значку способности или предмета (или по линии с ловушкой) открывает (и повторным кликом закрывает)
    /// единственное окно описания; левый клик в любом месте, смена состояния или ракурса его закрывают.
    /// Способности, которым нужен выбор игрока, ведут в режим выбора: карта на столе (<see cref="BattleTargetState"/>),
    /// линия (<see cref="BattleLaneTargetState"/>) или карта своего сброса (<see cref="BattleChoiceState"/>).
    /// Если после проигрывания событий босс начал особую атаку, контроллер переходит в <see cref="BattleQteState"/>:
    /// каждый кадр передаёт движку нажатую клавишу и прошедшее игровое время, а по итогу проигрывает последствия.
    /// Пауза выключает контроллер, и он ставит таймер QTE на паузу (<see cref="BattleEngine.SetQtePaused"/>).
    /// Правила боя выполняет <see cref="BattleEngine"/>; камеру двигает существующий <see cref="CameraViewController"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleController : MonoBehaviour
    {
        [Header("Data")]
        [Tooltip("Настройка боя: правила, колоды, босс, расходники, предметы.")]
        [SerializeField] private BattleConfig config;

        [Header("Systems")]
        [Tooltip("Контроллер ракурсов камеры салуна.")]
        [SerializeField] private CameraViewController viewController;

        [Tooltip("Стол боя.")]
        [SerializeField] private BattleBoardView board;

        [Tooltip("Интерфейс боя.")]
        [SerializeField] private BattleHud hud;

        [Tooltip("Экран получения награды после первой победы над боссом (необязательно: без него награда описывается на обычном экране победы).")]
        [SerializeField] private BossRewardScreen rewardScreen;

        [Tooltip("Загрузчик сцен (для нового боя и выхода в меню).")]
        [SerializeField] private SceneLoader sceneLoader;

        [Tooltip("Имя сцены главного меню.")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        [Header("Pointer")]
        [Tooltip("Камера, из которой выполняется выбор мышью.")]
        [SerializeField] private Camera pointerCamera;

        [Tooltip("Слои, участвующие в выборе мышью.")]
        [SerializeField] private LayerMask interactionMask = ~0;

        [Tooltip("Максимальная дальность выбора мышью, метры.")]
        [SerializeField, Min(0.1f)] private float maxPointerDistance = 6f;

        [Header("Input")]
        [Tooltip("Взгляд вверх / обзор стола (Camera/ViewOverview, клавиша W).")]
        [SerializeField] private InputActionReference viewUpAction;

        [Tooltip("Взгляд вниз / назад (Camera/ViewNormal, клавиша S).")]
        [SerializeField] private InputActionReference viewDownAction;

        [Tooltip("Позиция указателя (UI/Point).")]
        [SerializeField] private InputActionReference pointAction;

        [Tooltip("Нажатие для выбора (UI/Click).")]
        [SerializeField] private InputActionReference selectAction;

        [Tooltip("Отмена и описание по значку (UI/RightClick).")]
        [SerializeField] private InputActionReference cancelAction;

        private static readonly (QteKey Qte, Key Input)[] QteKeys = MapQteKeys();

        private readonly Queue<BattleEvent> playback = new Queue<BattleEvent>();
        private BattleEngine engine;
        private ProgressStore progress;
        private BossRewards rewards;
        private BattleState state;
        private Action afterPlayback;
        private float playbackWait;
        private bool syncPending;
        private bool resultRecorded;
        private BattleCardView hoveredCard;
        private BattleLaneView hoveredLane;
        private bool ownsViewUp;
        private bool ownsViewDown;
        private bool ownsPoint;
        private bool ownsSelect;
        private bool ownsCancel;

        /// <summary>Текущий бой.</summary>
        public BattleEngine Engine => engine;

        /// <summary>Стол.</summary>
        public BattleBoardView Board => board;

        /// <summary>Рука игрока.</summary>
        public BattleHandView Hand => board.Hand;

        /// <summary>Интерфейс.</summary>
        public BattleHud Hud => hud;

        /// <summary>Текущее состояние взаимодействия (для отладки и проверки).</summary>
        public BattleState CurrentState => state;

        /// <summary>Идёт ли проигрывание событий.</summary>
        public bool IsPlaying => playback.Count > 0 || playbackWait > 0f;

        // ---------------------------------------------------------------- State transitions

        /// <summary>
        /// Переходит к взгляду на стол в указанном ракурсе.
        /// </summary>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        public void EnterTable(CameraViewController.CameraView view)
        {
            ChangeState(new BattleTableState(this, view));
        }

        /// <summary>
        /// Переходит к просмотру руки.
        /// </summary>
        public void EnterHand()
        {
            ChangeState(new BattleHandState(this));
        }

        /// <summary>
        /// Переходит к выбору линии для карты из руки.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void EnterPlacement(BattleCardView card)
        {
            ChangeState(new BattlePlacementState(this, card));
        }

        /// <summary>
        /// Переходит к выбору для способности розыгрыша карты (карта на столе, линия или карта своего сброса).
        /// Отмена возвращает к выбору линии; карта разыгрывается только после выбора.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        public void EnterPlayChoice(BattleCardView card, int lane)
        {
            CardInstance instance = card.Card;
            AbilityChoiceKind kind = engine.GetPlayChoiceKind(instance, lane);
            string prompt = $"{instance.Definition.DisplayName}: {ChoicePrompt(kind)}";
            Action cancel = () => EnterPlacement(card);
            Action done = () => PlayThen(AfterCardPlayed);
            ActionResult Check(AbilityChoice choice)
            {
                ActionResult valid = engine.CheckPlayChoice(instance, lane, choice);
                return valid.Success ? engine.CanPlayAt(instance, lane) : valid;
            }

            switch (kind)
            {
                case AbilityChoiceKind.EnemyCard:
                case AbilityChoiceKind.OwnCard:
                    ChangeState(new BattleTargetState(this, prompt, target => Check(AbilityChoice.ForCard(target)),
                        target => engine.PlayCard(instance, lane, AbilityChoice.ForCard(target)), cancel, done));
                    break;
                case AbilityChoiceKind.EnemyLane:
                case AbilityChoiceKind.OwnAdjacentLane:
                    BattleSide side = kind == AbilityChoiceKind.EnemyLane ? BattleSide.Boss : BattleSide.Player;
                    ChangeState(new BattleLaneTargetState(this, side, prompt, chosen => Check(AbilityChoice.ForLane(chosen)),
                        chosen => engine.PlayCard(instance, lane, AbilityChoice.ForLane(chosen)), null, cancel, done));
                    break;
                case AbilityChoiceKind.OwnDiscard:
                    EnterDiscardChoice(prompt, card, Check, choice => engine.PlayCard(instance, lane, choice), cancel, done);
                    break;
                default:
                    CommitPlay(card, lane, null);
                    break;
            }
        }

        /// <summary>
        /// Нажатие на свою карту на столе: применяет её активируемую способность (с выбором цели, если нужен),
        /// предлагает выбрать одну из нескольких или объясняет, почему сейчас нельзя.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void TryActivate(BattleCardView card)
        {
            CardInstance instance = card.Card;
            var indices = new List<int>();
            foreach (AbilityState ability in instance.Abilities)
            {
                if (ability.Spec.Trigger == AbilityTrigger.Activated)
                {
                    indices.Add(ability.Index);
                }
            }

            if (indices.Count == 0)
            {
                return;
            }

            if (indices.Count == 1)
            {
                Activate(card, indices[0]);
                return;
            }

            var options = new List<(string Label, bool Enabled)>();
            foreach (int index in indices)
            {
                ActionResult ready = engine.CanActivateAbility(instance, index);
                string label = AbilitySpecText.Short(instance.Abilities[index].Spec);
                options.Add((ready.Success ? label : $"{label} — {ready.Reason}", ready.Success));
            }

            ChangeState(new BattleChoiceState(this, $"{instance.Definition.DisplayName}: какую способность применить?", options, picked =>
            {
                ActionResult ready = engine.CanActivateAbility(instance, indices[picked]);
                if (!ready.Success)
                {
                    Refuse(ready.Reason, card);
                    return false;
                }

                Activate(card, indices[picked]);
                return true;
            }, card, () => EnterTable(CameraViewController.CameraView.Overview)));
        }

        /// <summary>
        /// Разыгрывает карту в линию: энергия списывается движком один раз, затем проигрывается перелёт карты.
        /// При отказе ничего не тратится и показывается причина.
        /// </summary>
        /// <returns>True, если карта разыграна.</returns>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="lane">Индекс линии боя.</param>
        /// <param name="target">Объект, на который направлено действие.</param>
        public bool CommitPlay(BattleCardView card, int lane, CardInstance target)
        {
            ActionResult result = engine.PlayCard(card.Card, lane, target);
            if (!result.Success)
            {
                Refuse(result.Reason, card);
                return false;
            }

            PlayThen(AfterCardPlayed);
            return true;
        }

        /// <summary>
        /// Проигрывает накопленные события, блокируя действия, и затем выполняет продолжение.
        /// </summary>
        /// <param name="next">Следующий элемент, действие или состояние.</param>
        public void PlayThen(Action next)
        {
            Flush();
            ChangeState(new BattleBusyState(this, string.Empty));
            afterPlayback = next;
        }

        /// <summary>
        /// Применяет одну активируемую способность карты: сразу или через выбор цели.
        /// </summary>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="index">Индекс элемента в обрабатываемом списке.</param>
        private void Activate(BattleCardView card, int index)
        {
            CardInstance instance = card.Card;
            string name = AbilitySpecText.Short(instance.Abilities[index].Spec);
            ActionResult ready = engine.CanActivateAbility(instance, index);
            if (!ready.Success)
            {
                Refuse($"{name}: {ready.Reason}", card);
                return;
            }

            AbilityChoiceKind kind = engine.GetAbilityChoiceKind(instance, index);
            string prompt = $"{name}: {ChoicePrompt(kind)}";
            Action cancel = () => EnterTable(CameraViewController.CameraView.Overview);
            Action done = () => PlayThen(() => EnterTable(CameraViewController.CameraView.Overview));
            switch (kind)
            {
                case AbilityChoiceKind.EnemyCard:
                case AbilityChoiceKind.OwnCard:
                    ChangeState(new BattleTargetState(this, prompt, target => engine.CanActivateAbility(instance, index, AbilityChoice.ForCard(target)),
                        target => engine.ActivateAbility(instance, index, AbilityChoice.ForCard(target)), cancel, done));
                    break;
                case AbilityChoiceKind.EnemyLane:
                case AbilityChoiceKind.OwnAdjacentLane:
                    BattleSide side = kind == AbilityChoiceKind.EnemyLane ? BattleSide.Boss : BattleSide.Player;
                    ChangeState(new BattleLaneTargetState(this, side, prompt, lane => engine.CanActivateAbility(instance, index, AbilityChoice.ForLane(lane)),
                        lane => engine.ActivateAbility(instance, index, AbilityChoice.ForLane(lane)), card, cancel, done));
                    break;
                case AbilityChoiceKind.OwnDiscard:
                    EnterDiscardChoice(prompt, card, choice => engine.CanActivateAbility(instance, index, choice),
                        choice => engine.ActivateAbility(instance, index, choice), cancel, done);
                    break;
                default:
                    ActionResult result = engine.ActivateAbility(instance, index, AbilityChoice.None);
                    if (result.Success)
                    {
                        done();
                    }
                    else
                    {
                        Refuse(result.Reason, card);
                    }

                    break;
            }
        }

        /// <summary>
        /// Выбор карты своего сброса: одинаковые карты собраны в одну строку (берётся карта с меньшим номером поколения — оригинал раньше копии).
        /// </summary>
        /// <param name="prompt">Текст инструкции для выбора.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        /// <param name="validate">Функция предварительной проверки действия.</param>
        /// <param name="execute">Функция выполнения проверенного действия.</param>
        /// <param name="cancel">Обработчик отмены.</param>
        /// <param name="done">Действие после успешного завершения.</param>
        private void EnterDiscardChoice(string prompt, BattleCardView card, Func<AbilityChoice, ActionResult> validate,
                                        Func<AbilityChoice, ActionResult> execute, Action cancel, Action done)
        {
            var picks = new List<CardInstance>();
            var counts = new List<int>();
            foreach (CardInstance discarded in engine.Player.DiscardCards)
            {
                int index = picks.FindIndex(existing => existing.Definition == discarded.Definition);
                if (index < 0)
                {
                    picks.Add(discarded);
                    counts.Add(1);
                }
                else
                {
                    counts[index]++;
                    if (discarded.Generation < picks[index].Generation)
                    {
                        picks[index] = discarded;
                    }
                }
            }

            if (picks.Count == 0)
            {
                Refuse("В вашем сбросе нет карт", card);
                return;
            }

            var options = new List<(string Label, bool Enabled)>();
            for (int i = 0; i < picks.Count; i++)
            {
                CardDefinition definition = picks[i].Definition;
                string copies = counts[i] > 1 ? $" ×{counts[i]}" : string.Empty;
                options.Add(($"{definition.DisplayName}{copies} — {definition.Cost} эн., {definition.Attack}/{definition.Health}", validate(AbilityChoice.ForCard(picks[i])).Success));
            }

            ChangeState(new BattleChoiceState(this, prompt, options, picked =>
            {
                AbilityChoice choice = AbilityChoice.ForCard(picks[picked]);
                ActionResult result = validate(choice);
                if (result.Success)
                {
                    result = execute(choice);
                }

                if (!result.Success)
                {
                    Refuse(result.Reason, card);
                    return false;
                }

                done();
                return true;
            }, card, cancel));
        }

        /// <summary>Выбирает подсказку для нужного вида цели способности.</summary>
        /// <param name="kind">Тип действия или объекта, определяющий его обработку.</param>
        private static string ChoicePrompt(AbilityChoiceKind kind)
        {
            switch (kind)
            {
                case AbilityChoiceKind.EnemyCard: return "выберите карту противника";
                case AbilityChoiceKind.OwnCard: return "выберите свою карту";
                case AbilityChoiceKind.OwnAdjacentLane: return "выберите соседнюю линию";
                case AbilityChoiceKind.EnemyLane: return "выберите линию противника";
                case AbilityChoiceKind.OwnDiscard: return "выберите карту из своего сброса";
                default: return string.Empty;
            }
        }

        // ---------------------------------------------------------------- Helpers for states

        /// <summary>
        /// Переводит камеру в ракурс.
        /// </summary>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        public void SetCameraView(CameraViewController.CameraView view)
        {
            if (viewController.HasView(view) && viewController.CurrentView != view)
            {
                hud.Tooltip.Hide();
                viewController.SetView(view);
            }
        }

        /// <summary>
        /// Показывает понятную причину отказа и покачивает карту, если она указана.
        /// </summary>
        /// <param name="reason">Причина ограничения или отказа.</param>
        /// <param name="card">Игровой экземпляр карты.</param>
        public void Refuse(string reason, BattleCardView card)
        {
            hud.ShowToast(reason, true);
            if (card != null)
            {
                card.PlayShake();
            }
        }

        /// <summary>
        /// Обновляет подсказку управления по текущему состоянию.
        /// </summary>
        public void RefreshHint()
        {
            hud.SetHint(state != null ? state.Hint : string.Empty);
        }

        /// <summary>
        /// Перечисляет карты обеих сторон на столе.
        /// </summary>
        public IEnumerable<CardInstance> BoardCards()
        {
            foreach (CardInstance card in engine.Player.BoardCards)
            {
                yield return card;
            }

            foreach (CardInstance card in engine.Boss.BoardCards)
            {
                yield return card;
            }
        }

        // ---------------------------------------------------------------- Commands (HUD and table objects)

        /// <summary>
        /// Выбрать вариант расходника раунда.
        /// </summary>
        /// <param name="offerIndex">Индекс предложения расходуемого предмета.</param>
        public void RequestConsumable(int offerIndex)
        {
            if (!CanCommand())
            {
                return;
            }

            SideState player = engine.Player;
            if (player.ConsumableUsedThisRound)
            {
                Refuse("Расходник в этом раунде уже использован", null);
                return;
            }

            if (offerIndex < 0 || offerIndex >= player.Offers.Count)
            {
                return;
            }

            ConsumableDefinition item = player.Offers[offerIndex];
            if (item.TargetKind == TargetKind.None)
            {
                ActionResult result = engine.UseConsumable(BattleSide.Player, offerIndex, null);
                if (!result.Success)
                {
                    Refuse(result.Reason, null);
                    return;
                }

                Flush();
                return;
            }

            string what = item.TargetKind == TargetKind.EnemyCard ? "карту противника" : "свою карту";
            StartTargeting($"{item.DisplayName}: выберите {what}",
                target => engine.CanUseConsumable(BattleSide.Player, offerIndex, target),
                target => engine.UseConsumable(BattleSide.Player, offerIndex, target));
        }

        /// <summary>
        /// Применить активный предмет.
        /// </summary>
        public void RequestActiveItem()
        {
            if (!CanCommand())
            {
                return;
            }

            ActiveItemDefinition item = engine.Player.ActiveItem;
            if (item == null)
            {
                Refuse("Нет активного предмета", null);
                return;
            }

            if (engine.GetActiveItemCooldown(BattleSide.Player) > 0)
            {
                Refuse(engine.CanUseActiveItem(BattleSide.Player, null).Reason, null);
                return;
            }

            StartTargeting($"{item.DisplayName}: выберите свою карту",
                target => engine.CanUseActiveItem(BattleSide.Player, target),
                target => engine.UseActiveItem(BattleSide.Player, target));
        }

        /// <summary>
        /// Завершить ход: ход босса, бой и начало следующего раунда проигрываются на столе.
        /// </summary>
        public void RequestEndTurn()
        {
            if (!CanCommand())
            {
                return;
            }

            Hand.Lower();
            SetCameraView(CameraViewController.CameraView.Overview);
            ActionResult result = engine.EndPlayerTurn();
            if (!result.Success)
            {
                Refuse(result.Reason, null);
                return;
            }

            Flush();
            ChangeState(new BattleBusyState(this, "W / S — ракурс"));
            afterPlayback = () => EnterTable(CameraViewController.CameraView.Overview);
        }

        // ---------------------------------------------------------------- Unity lifecycle

        /// <summary>
        /// Включает действия ввода, если они ещё не включены.
        /// </summary>
        private void OnEnable()
        {
            engine?.SetQtePaused(false);
            ownsViewUp = viewUpAction.EnableIfNeeded();
            ownsViewDown = viewDownAction.EnableIfNeeded();
            ownsPoint = pointAction.EnableIfNeeded();
            ownsSelect = selectAction.EnableIfNeeded();
            ownsCancel = cancelAction.EnableIfNeeded();
        }

        /// <summary>
        /// Выключает только те действия ввода, которые включил этот компонент.
        /// </summary>
        private void OnDisable()
        {
            // Пауза выключает контроллер: таймер QTE стоит, пока игра не продолжится.
            engine?.SetQtePaused(true);
            viewUpAction.DisableIfOwned(ownsViewUp);
            viewDownAction.DisableIfOwned(ownsViewDown);
            pointAction.DisableIfOwned(ownsPoint);
            selectAction.DisableIfOwned(ownsSelect);
            cancelAction.DisableIfOwned(ownsCancel);
            ownsViewUp = ownsViewDown = ownsPoint = ownsSelect = ownsCancel = false;
        }

        /// <summary>
        /// Загружает прогресс и начинает бой с выбранными в меню противником, колодой и предметом.
        /// </summary>
        private void Start()
        {
            if (!HasValidSetup())
            {
                enabled = false;
                return;
            }

            progress = ProgressStore.CreateDefault();
            progress.Load(ProgressDefaults.FromConfig(config));

            // Награды прошлых побед (сохранения до появления наград) выдаются до боя, чтобы повторная победа не показала их как новые.
            rewards = new BossRewards(config, progress);
            rewards.RestoreEarned();
            if (rewardScreen != null)
            {
                rewardScreen.BackRequested += OnMainMenu;
            }

            StartBattle(BattleSetup.Resolve(config, progress));
        }

        /// <summary>
        /// Создаёт бой и раздаёт карты. Если сохранённая колода не проходит проверку (меню такой бой не начинает,
        /// но сцену можно открыть и напрямую), бой идёт со стартовой колодой настройки, а причина показывается.
        /// </summary>
        /// <param name="setup">Подготовленная конфигурация сцены или боя.</param>
        private void StartBattle(BattleSetup setup)
        {
            foreach (string note in setup.Notes)
            {
                Debug.LogWarning($"{nameof(BattleController)}: {note}");
            }

            if (setup.Deck == null)
            {
                Debug.LogWarning($"{nameof(BattleController)}: личная колода не готова ({setup.DeckProblem}) — бой со стартовой колодой.");
            }

            engine = setup.CreateEngine(System.Environment.TickCount);
            hud.SetLimits(engine.Player.MaxHealth, engine.BossPhases.Phases, engine.Rules.MaxEnergy);
            hud.SetIcons(board.Icons);
            SubscribeHud(true);

            engine.StartBattle();
            hud.Refresh(engine, false);
            board.SyncAll(engine);
            Flush();
            ChangeState(new BattleBusyState(this, string.Empty));
            afterPlayback = () => EnterTable(CameraViewController.CameraView.Normal);
            if (setup.Deck == null)
            {
                hud.ShowToast($"Колода не готова ({setup.DeckProblem}) — бой со стартовой колодой", true);
            }
        }

        /// <summary>
        /// Отписывается от интерфейса.
        /// </summary>
        private void OnDestroy()
        {
            if (hud != null && engine != null)
            {
                SubscribeHud(false);
            }

            if (rewardScreen != null)
            {
                rewardScreen.BackRequested -= OnMainMenu;
            }
        }

        /// <summary>
        /// Проигрывает события, обновляет наведение и обрабатывает ввод.
        /// </summary>
        private void Update()
        {
            if (state is BattleQteState)
            {
                TickQte(Time.deltaTime);
            }

            TickPlayback(Time.deltaTime);
            CloseStaleTooltip();
            UpdateHover();
            HandleInput();
        }

        // ---------------------------------------------------------------- Internals

        /// <summary>Завершает текущее состояние интерфейса и активирует следующее.</summary>
        /// <param name="next">Следующий элемент, действие или состояние.</param>
        private void ChangeState(BattleState next)
        {
            hud.Tooltip.Hide();
            state?.Exit();
            state = next;
            state.Enter();
            RefreshHint();
            if (engine != null)
            {
                // Пока события не проиграны, здоровье, энергия и раунд обновляются самими событиями.
                hud.Refresh(engine, state.AllowsCommands, !syncPending);
            }
        }

        /// <summary>Проверяет, может ли игрок сейчас отдать команду боя.</summary>
        private bool CanCommand()
        {
            if (state == null || !state.AllowsCommands)
            {
                return false;
            }

            if (engine.Phase != BattlePhase.PlayerTurn)
            {
                Refuse("Сейчас ход соперника", null);
                return false;
            }

            return true;
        }

        /// <summary>Включает выбор карты-цели с проверкой и выполнением переданного действия.</summary>
        /// <param name="prompt">Текст инструкции для выбора.</param>
        /// <param name="validate">Функция предварительной проверки действия.</param>
        /// <param name="execute">Функция выполнения проверенного действия.</param>
        private void StartTargeting(string prompt, Func<CardInstance, ActionResult> validate, Func<CardInstance, ActionResult> execute)
        {
            ActionResult firstReason = ActionResult.Fail("На столе нет подходящей цели");
            bool anyTarget = false;
            foreach (CardInstance card in BoardCards())
            {
                ActionResult result = validate(card);
                if (result.Success)
                {
                    anyTarget = true;
                    break;
                }

                if (firstReason.Reason == "На столе нет подходящей цели" && !result.Reason.StartsWith("Выберите", StringComparison.Ordinal))
                {
                    firstReason = result;
                }
            }

            if (!anyTarget)
            {
                Refuse(firstReason.Reason, null);
                return;
            }

            BattleState previous = state;
            CameraViewController.CameraView returnView = previous is BattleHandState ? CameraViewController.CameraView.Hand : CameraViewController.CameraView.Overview;
            ChangeState(new BattleTargetState(this, prompt, validate, execute,
                () => ReturnAfterAction(returnView),
                () => PlayThen(() => ReturnAfterAction(CameraViewController.CameraView.Overview))));
        }

        /// <summary>Возвращает управление к боевому столу после анимации команды.</summary>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        private void ReturnAfterAction(CameraViewController.CameraView view)
        {
            if (view == CameraViewController.CameraView.Hand)
            {
                EnterHand();
            }
            else
            {
                EnterTable(view);
            }
        }

        /// <summary>Обновляет режим управления после розыгрыша карты.</summary>
        private void AfterCardPlayed()
        {
            if (engine.Player.Hand.Count > 0 && engine.Phase == BattlePhase.PlayerTurn)
            {
                EnterHand();
            }
            else
            {
                EnterTable(CameraViewController.CameraView.Overview);
            }
        }

        /// <summary>Переносит накопленные события движка в очередь анимаций.</summary>
        private void Flush()
        {
            foreach (BattleEvent battleEvent in engine.DrainEvents())
            {
                playback.Enqueue(battleEvent);
            }

            syncPending = true;
        }

        /// <summary>Проигрывает боевые события по очереди с учётом задержек.</summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private void TickPlayback(float deltaTime)
        {
            if (playbackWait > 0f)
            {
                playbackWait -= deltaTime;
                if (playbackWait > 0f)
                {
                    return;
                }
            }

            playbackWait = 0f;
            while (playback.Count > 0)
            {
                BattleEvent current = playback.Dequeue();
                float delay = board.Play(current, engine, hud, playback.Count > 0 ? playback.Peek() : null);
                if (delay > 0f)
                {
                    playbackWait = delay;
                    return;
                }
            }

            if (!syncPending)
            {
                return;
            }

            syncPending = false;
            RefreshAll();
            if (engine.IsFinished)
            {
                afterPlayback = null;
                FinishBattle();
                return;
            }

            // Особая атака босса началась в начале раунда: сначала QTE, потом ход игрока.
            if (engine.ActiveQte != null)
            {
                afterPlayback = null;
                ChangeState(new BattleQteState(this, engine.ActiveQte));
                return;
            }

            Action next = afterPlayback;
            afterPlayback = null;
            next?.Invoke();
        }

        /// <summary>
        /// Ведёт QTE: нажатая клавиша и прошедшее время — движку, остаток — на полосу. По итогу последствия
        /// проигрываются на столе, затем начинается ход игрока.
        /// </summary>
        /// <param name="deltaTime">Прошедшее игровое время в секундах.</param>
        private void TickQte(float deltaTime)
        {
            QteSession session = engine.ActiveQte;
            if (session != null && session.IsActive)
            {
                if (TryReadQteKey(out QteKey pressed))
                {
                    engine.PressQteKey(pressed);
                }

                if (session.IsActive)
                {
                    engine.TickQte(deltaTime);
                }

                if (session.IsActive)
                {
                    hud.Qte.SetTime(session.TimeFraction, session.TimeLeft);
                    return;
                }
            }

            Flush();
            ChangeState(new BattleBusyState(this, string.Empty));
            afterPlayback = () => EnterTable(CameraViewController.CameraView.Overview);
        }

        /// <summary>
        /// Первая из клавиш QTE (буквы и пробел), нажатая в этом кадре.
        /// </summary>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        private static bool TryReadQteKey(out QteKey key)
        {
            key = QteKey.Space;
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.anyKey.wasPressedThisFrame)
            {
                return false;
            }

            foreach ((QteKey qte, Key input) in QteKeys)
            {
                if (keyboard[input].wasPressedThisFrame)
                {
                    key = qte;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Связывает игровые клавиши особого события с клавишами Input System.</summary>
        private static (QteKey, Key)[] MapQteKeys()
        {
            var keys = new List<(QteKey, Key)>();
            foreach (QteKey qte in (QteKey[])Enum.GetValues(typeof(QteKey)))
            {
                if (Enum.TryParse(qte.ToString(), out Key input))
                {
                    keys.Add((qte, input));
                }
            }

            return keys.ToArray();
        }

        /// <summary>Синхронизирует стол и интерфейс с текущим состоянием боя.</summary>
        private void RefreshAll()
        {
            board.SyncAll(engine);
            hud.Refresh(engine, state != null && state.AllowsCommands);
        }

        /// <summary>Фиксирует результат и показывает экран финала или наград.</summary>
        private void FinishBattle()
        {
            if (state is BattleEndState || state is BattleRewardState)
            {
                return;
            }

            string body;
            if (!resultRecorded)
            {
                resultRecorded = true;
                if (engine.Outcome == BattleOutcome.Victory)
                {
                    BossRewardGrant grant = rewards.RecordVictory(engine.BossDefinition);
                    if (grant.ShowsRewardScreen && rewardScreen != null)
                    {
                        ChangeState(new BattleRewardState(this));
                        hud.SetVisible(false);
                        rewardScreen.Show(grant, $"Раундов: {engine.Round} · побед: {progress.Data.wins} · поражений: {progress.Data.losses}");
                        return;
                    }

                    body = VictoryText(grant);
                }
                else
                {
                    progress.RecordDefeat();
                    body = "Открытые предметы сохранены.\nСоберите другую тактику и попробуйте снова.";
                }

                // Оба героя живы — бой закончился тупиком колод (ни колоды, ни руки, ни сброса): в последней фазе итог решило здоровье,
                // в промежуточной фазе босс не побеждён.
                if (engine.Player.Health > 0 && engine.Boss.Health > 0)
                {
                    BossPhaseTracker phases = engine.BossPhases;
                    string bossLeft = phases.IsFinalPhase ? $"у босса {engine.Boss.Health}"
                        : $"босс не побеждён: фаза {phases.CurrentIndex + 1} из {phases.Count}, осталось {phases.RemainingHealth} здоровья";
                    body = $"Карты закончились у обеих сторон: у вас {engine.Player.Health} здоровья, {bossLeft}.\n" + body;
                }

                body += $"\n<size=18>Раундов: {engine.Round} · побед: {progress.Data.wins} · поражений: {progress.Data.losses}</size>";
            }
            else
            {
                body = string.Empty;
            }

            ChangeState(new BattleEndState(this));
            hud.ShowEnd(engine.Outcome, body);
        }

        /// <summary>
        /// Текст обычного экрана победы: награда уже получена раньше, у босса её нет или экрана награды в сцене нет.
        /// </summary>
        /// <param name="grant">Результат начисления награды.</param>
        private static string VictoryText(BossRewardGrant grant)
        {
            BossDefinition boss = grant.Boss;
            if (boss == null || !boss.HasReward)
            {
                return "Босс повержен.";
            }

            var parts = new List<string>();
            if (boss.RewardCardSet != null)
            {
                parts.Add($"набор карт «{boss.RewardCardSet.DisplayName}»");
            }

            if (boss.RewardItem != null)
            {
                parts.Add($"предмет «{boss.RewardItem.DisplayName}»");
            }

            string reward = string.Join(" и ", parts);
            return grant.IsNewReward
                ? $"Открыто: {reward}.\nКарты — в коллекции (карта стола «Колода»), предмет — на карте «Активный предмет»."
                : $"Награда за этого противника уже получена раньше: {reward}.";
        }

        /// <summary>Преобразует действия ввода в команды текущего состояния боя.</summary>
        private void HandleInput()
        {
            if (viewUpAction.WasPressedThisFrame())
            {
                state.OnViewUp();
                return;
            }

            if (viewDownAction.WasPressedThisFrame())
            {
                state.OnViewDown();
                return;
            }

            if (cancelAction.WasPressedThisFrame())
            {
                // Правый клик по значку — описание; при открытом описании правый клик в другом месте только закрывает его.
                if (TryToggleTooltip())
                {
                    return;
                }

                if (hud.Tooltip.IsOpen)
                {
                    hud.Tooltip.Hide();
                    return;
                }

                state.OnCancel();
                return;
            }

            if (!selectAction.WasPressedThisFrame())
            {
                return;
            }

            // Левый клик в любом месте закрывает описание и выполняет обычное действие.
            hud.Tooltip.Hide();
            if (hud.IsPointerOverUi || !TryRaycastPointer(out RaycastHit hit))
            {
                return;
            }

            BattleCardView card = hit.collider.GetComponentInParent<BattleCardView>();
            if (card != null && card.Definition != null)
            {
                state.OnCardClicked(card);
                return;
            }

            BattleLaneView lane = hit.collider.GetComponentInParent<BattleLaneView>();
            if (lane != null)
            {
                state.OnLaneClicked(lane);
                return;
            }

            BattleItemTokenView token = hit.collider.GetComponentInParent<BattleItemTokenView>();
            if (token != null)
            {
                if (token.TokenKind == BattleItemTokenView.Kind.ActiveItem)
                {
                    RequestActiveItem();
                }
                else
                {
                    RequestConsumable(token.Index);
                }
            }
        }

        /// <summary>Обновляет выделение карты или линии под указателем.</summary>
        private void UpdateHover()
        {
            BattleCardView card = null;
            BattleLaneView lane = null;
            if (!hud.IsPointerOverUi && TryRaycastPointer(out RaycastHit hit))
            {
                card = hit.collider.GetComponentInParent<BattleCardView>();
                lane = card != null && card.Card != null && card.Card.IsOnBoard
                    ? board.GetLane(card.Card.Owner, card.Card.Lane)
                    : hit.collider.GetComponentInParent<BattleLaneView>();
            }

            if (lane != hoveredLane)
            {
                hoveredLane = lane;
                state.OnLaneHovered(lane);
            }

            if (card == hoveredCard)
            {
                return;
            }

            if (hoveredCard != null)
            {
                hoveredCard.SetHovered(false);
            }

            hoveredCard = card;
            if (hoveredCard != null && hoveredCard.Definition != null)
            {
                hoveredCard.SetHovered(true);
            }
        }

        /// <summary>
        /// Открывает описание значка под указателем (способность карты, жетон предмета на столе или значок
        /// предмета в интерфейсе) или закрывает его, если оно уже открыто для того же значка.
        /// </summary>
        /// <returns>True, если правый клик пришёлся на значок.</returns>
        private bool TryToggleTooltip()
        {
            BattleTooltipView tooltip = hud.Tooltip;
            if (hud.IsPointerOverUi)
            {
                if (!hud.TryGetHoveredItem(out ScriptableObject hudItem, out Vector2 center, out float clearance))
                {
                    return false;
                }

                ShowItemTooltip(hudItem, hudItem, center, clearance);
                return true;
            }

            if (!TryRaycastPointer(out RaycastHit hit))
            {
                return false;
            }

            var icon = hit.collider.GetComponent<BattleAbilityIcon>();
            if (icon != null && icon.HasIcon && icon.Owner != null && icon.Owner.Definition != null)
            {
                if (tooltip.IsShowing(icon))
                {
                    tooltip.Hide();
                    return true;
                }

                string title;
                string body;
                if (icon.Owner.Card != null && engine != null)
                {
                    BattleTooltipText.Ability(engine, icon.Owner.Card, out title, out body);
                }
                else
                {
                    BattleTooltipText.Ability(icon.Owner.Definition, out title, out body);
                }

                tooltip.Show(icon, title, body, ToScreen(icon.transform.position), ScreenRadius(icon.GetComponent<Collider>().bounds));
                return true;
            }

            var trapLane = hit.collider.GetComponentInParent<BattleLaneView>();
            if (trapLane != null && trapLane.Trap != null)
            {
                if (tooltip.IsShowing(trapLane))
                {
                    tooltip.Hide();
                    return true;
                }

                BattleTooltipText.Trap(trapLane.Trap, out string trapTitle, out string trapBody);
                tooltip.Show(trapLane, trapTitle, trapBody, ToScreen(trapLane.CardAnchor.position), ScreenRadius(hit.collider.bounds));
                return true;
            }

            var token = hit.collider.GetComponentInParent<BattleItemTokenView>();
            if (token == null || engine == null)
            {
                return false;
            }

            SideState player = engine.Player;
            ScriptableObject item = token.TokenKind == BattleItemTokenView.Kind.ActiveItem
                ? player.ActiveItem
                : token.Index < player.Offers.Count ? player.Offers[token.Index] : null;
            if (item == null)
            {
                return false;
            }

            ShowItemTooltip(token, item, ToScreen(token.IconPoint), ScreenRadius(hit.collider.bounds));
            return true;
        }

        /// <summary>Показывает описание предмета возле его экранной позиции.</summary>
        /// <param name="key">Клавиша или ключ идентификации записи.</param>
        /// <param name="item">Определение предмета.</param>
        /// <param name="screenPoint">Координата точки на экране.</param>
        /// <param name="clearance">Свободный отступ вокруг объекта.</param>
        private void ShowItemTooltip(object key, ScriptableObject item, Vector2 screenPoint, float clearance)
        {
            BattleTooltipView tooltip = hud.Tooltip;
            if (tooltip.IsShowing(key))
            {
                tooltip.Hide();
                return;
            }

            string title;
            string body;
            if (item is ActiveItemDefinition activeItem)
            {
                BattleTooltipText.ActiveItem(activeItem, engine.GetActiveItemCooldown(BattleSide.Player), out title, out body);
            }
            else if (item is ConsumableDefinition consumable)
            {
                BattleTooltipText.Consumable(consumable, engine.Player.ConsumableUsedThisRound, out title, out body);
            }
            else
            {
                return;
            }

            tooltip.Show(key, title, body, screenPoint, clearance);
        }

        /// <summary>
        /// Закрывает описание, если его источник исчез (например, карта погибла во время боя).
        /// </summary>
        private void CloseStaleTooltip()
        {
            if (hud.Tooltip.IsOpen && hud.Tooltip.Key is UnityEngine.Object source && source == null)
            {
                hud.Tooltip.Hide();
            }
        }

        /// <summary>Преобразует мировую точку в координаты экрана.</summary>
        /// <param name="world">Позиция в мировых координатах.</param>
        private Vector2 ToScreen(Vector3 world)
        {
            return pointerCamera.WorldToScreenPoint(world);
        }

        /// <summary>Оценивает экранный размер границ объекта для размещения подсказки.</summary>
        /// <param name="bounds">Пространственные границы объекта.</param>
        private float ScreenRadius(Bounds bounds)
        {
            Vector2 center = ToScreen(bounds.center);
            Vector2 edge = ToScreen(bounds.center + pointerCamera.transform.right * bounds.extents.magnitude * 0.75f);
            return Vector2.Distance(center, edge);
        }

        /// <summary>Ищет объект взаимодействия лучом из позиции указателя.</summary>
        /// <param name="hit">Результат попадания луча в коллайдер.</param>
        private bool TryRaycastPointer(out RaycastHit hit)
        {
            hit = default;
            InputAction point = pointAction != null ? pointAction.action : null;
            if (pointerCamera == null || point == null)
            {
                return false;
            }

            Ray ray = pointerCamera.ScreenPointToRay(point.ReadValue<Vector2>());
            return Physics.Raycast(ray, out hit, maxPointerDistance, interactionMask, QueryTriggerInteraction.Collide);
        }

        /// <summary>Подключает или снимает подписки контроллера на элементы интерфейса боя.</summary>
        /// <param name="subscribe">Включает подписку при true и снимает её при false.</param>
        private void SubscribeHud(bool subscribe)
        {
            if (subscribe)
            {
                hud.ConsumableRequested += RequestConsumable;
                hud.ActiveItemRequested += RequestActiveItem;
                hud.EndTurnRequested += RequestEndTurn;
                hud.CancelRequested += OnHudCancel;
                hud.RestartRequested += OnRestart;
                hud.MainMenuRequested += OnMainMenu;
            }
            else
            {
                hud.ConsumableRequested -= RequestConsumable;
                hud.ActiveItemRequested -= RequestActiveItem;
                hud.EndTurnRequested -= RequestEndTurn;
                hud.CancelRequested -= OnHudCancel;
                hud.RestartRequested -= OnRestart;
                hud.MainMenuRequested -= OnMainMenu;
            }
        }

        /// <summary>Передаёт запрос отмены текущему состоянию.</summary>
        private void OnHudCancel()
        {
            state.OnCancel();
        }

        /// <summary>Загружает текущую сцену заново для повторного боя.</summary>
        private void OnRestart()
        {
            sceneLoader.TryLoad(SceneManager.GetActiveScene().name);
        }

        /// <summary>Запрашивает загрузку главного меню.</summary>
        private void OnMainMenu()
        {
            sceneLoader.TryLoad(mainMenuScene);
        }

        /// <summary>Проверяет наличие обязательных ссылок сцены перед началом работы.</summary>
        private bool HasValidSetup()
        {
            bool valid = config != null && config.Boss != null && config.PlayerDeck != null && config.CardCatalog != null && viewController != null && board != null && hud != null && sceneLoader != null && pointerCamera != null
                         && viewController.HasView(CameraViewController.CameraView.Hand) && viewController.HasView(CameraViewController.CameraView.Overview)
                         && board.HasValidSetup(config.Rules.LaneCount);
            if (!valid)
            {
                Debug.LogError($"{nameof(BattleController)} on '{name}': required references, camera view points or table objects are missing; battle disabled.", this);
            }

            return valid;
        }
    }
}
