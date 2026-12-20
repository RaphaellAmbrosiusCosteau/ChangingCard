using System.Collections.Generic;
using ChangingCard.Battle;
using ChangingCard.Battle.Presentation;
using ChangingCard.CameraControl;
using ChangingCard.Common;
using ChangingCard.Menu.Deck;
using ChangingCard.Menu.States;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChangingCard.Menu
{
    /// <summary>
    /// Координатор главного меню — стола с картами, на который камера смотрит сверху. Загружает прогресс,
    /// держит текущий раздел (<see cref="IMenuState"/>: стол, противник, колода, предмет, сброс, загрузка боя),
    /// переводит указатель, нажатие и возврат (правый клик, Esc) в события раздела и предоставляет разделам
    /// стол, надписи, данные игры и загрузчик сцен. При загрузке выдаёт заслуженные, но не выданные награды боссов
    /// (<see cref="BossRewards.RestoreEarned"/>). Сам карты не двигает и правил не проверяет:
    /// раскладку делает <see cref="MenuTableView"/>, правила — <see cref="BossRoster"/>, <see cref="ActiveItemLoadout"/>,
    /// <see cref="DeckEditor"/> и <see cref="BattleSetup"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MenuController : MonoBehaviour
    {
        [Header("Data")]
        [Tooltip("Настройка боя: боссы, предметы, реестр карт, стартовые колоды и правила колоды.")]
        [SerializeField] private BattleConfig battleConfig;

        [Tooltip("Карты на столе меню и их действия.")]
        [SerializeField] private MainMenuConfig config;

        [Tooltip("Значки предметов и способностей.")]
        [SerializeField] private BattleIconSet icons;

        [Header("Systems")]
        [Tooltip("Стол с картами меню.")]
        [SerializeField] private MenuTableView table;

        [Tooltip("Карты коллекции на столе (экран колоды).")]
        [SerializeField] private CollectionTableView collection;

        [Tooltip("Надписи поверх стола.")]
        [SerializeField] private MenuHud hud;

        [Tooltip("Загрузчик сцен боя.")]
        [SerializeField] private SceneLoader sceneLoader;

        [Tooltip("Ракурсы камеры (необязательно): Normal — стол, Overview — экран колоды.")]
        [SerializeField] private CameraViewController viewController;

        [Header("Pointer")]
        [Tooltip("Камера, из которой выполняется выбор мышью.")]
        [SerializeField] private Camera pointerCamera;

        [Tooltip("Слои, участвующие в выборе мышью.")]
        [SerializeField] private LayerMask interactionMask = ~0;

        [Tooltip("Максимальная дальность выбора мышью, метры.")]
        [SerializeField, Min(0.1f)] private float maxPointerDistance = 10f;

        [Header("Input")]
        [Tooltip("Позиция указателя (UI/Point).")]
        [SerializeField] private InputActionReference pointAction;

        [Tooltip("Нажатие для выбора (UI/Click).")]
        [SerializeField] private InputActionReference selectAction;

        [Tooltip("Возврат правой кнопкой (UI/RightClick).")]
        [SerializeField] private InputActionReference backAction;

        [Tooltip("Возврат клавишей Esc (UI/Cancel).")]
        [SerializeField] private InputActionReference cancelAction;

        private IMenuState currentState;
        private ProgressStore progress;
        private Component hovered;
        private bool ownsPoint;
        private bool ownsSelect;
        private bool ownsBack;
        private bool ownsCancel;

        /// <summary>Настройка боя.</summary>
        public BattleConfig Config => battleConfig;

        /// <summary>Прогресс игрока.</summary>
        public ProgressStore Progress => progress;

        /// <summary>Значки предметов и способностей.</summary>
        public BattleIconSet Icons => icons;

        /// <summary>Стол с картами меню.</summary>
        public MenuTableView Table => table;

        /// <summary>Карты коллекции на столе.</summary>
        public CollectionTableView Collection => collection;

        /// <summary>Надписи поверх стола.</summary>
        public MenuHud Hud => hud;

        /// <summary>Загрузчик сцен.</summary>
        public SceneLoader SceneLoader => sceneLoader;

        /// <summary>Текущий раздел (для отладки и проверки).</summary>
        public IMenuState CurrentState => currentState;

        /// <summary>
        /// Возвращает к главному столу.
        /// </summary>
        public void EnterTable()
        {
            ChangeState(new MenuTableState(this));
        }

        /// <summary>
        /// Открывает раздел карты стола.
        /// </summary>
        /// <param name="action">Действие, которое необходимо выполнить или показать.</param>
        public void Open(MenuCardAction action)
        {
            switch (action)
            {
                case MenuCardAction.ChooseBoss:
                    ChangeState(new MenuBossState(this));
                    break;
                case MenuCardAction.EditDeck:
                    ChangeState(new MenuDeckState(this));
                    break;
                case MenuCardAction.ChooseItem:
                    ChangeState(new MenuItemState(this));
                    break;
                case MenuCardAction.ResetProgress:
                    ChangeState(new MenuResetState(this));
                    break;
                case MenuCardAction.StartBattle:
                    StartBattle();
                    break;
                case MenuCardAction.Quit:
                    Quit();
                    break;
                default:
                    ShowToast("Пока недоступно", true);
                    break;
            }
        }

        /// <summary>
        /// Начинает бой с выбранными противником, сохранённой колодой и предметом: проверяет их (<see cref="BattleSetup"/>)
        /// и загружает сцену боя противника. Колода, не прошедшая проверку, в бой не идёт.
        /// </summary>
        public void StartBattle()
        {
            BattleSetup setup = BattleSetup.Resolve(battleConfig, progress);
            if (!setup.IsReady)
            {
                table.FindMenuCard(MenuCardAction.StartBattle)?.PlayUnavailableFeedback();
                string reason = setup.Boss == null ? "Нет доступного противника" : $"Колода не готова: {setup.DeckProblem}. Откройте карту «Колода».";
                ShowToast(reason, true);
                return;
            }

            ChangeState(new MenuLoadingState(this, setup.Boss.SceneName));
        }

        /// <summary>
        /// Сбрасывает прогресс к стартовому (в тот же файл сохранения).
        /// </summary>
        /// <param name="error">Причина отказа.</param>
        /// <returns>True, если сброс выполнен.</returns>
        public bool ResetProgress(out string error)
        {
            return progress.ResetProgress(ProgressDefaults.FromConfig(battleConfig), out error);
        }

        /// <summary>
        /// Закрывает игру; в редакторе — завершает Play Mode.
        /// </summary>
        public void Quit()
        {
            Debug.Log($"{nameof(MenuController)}: выход из игры.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>
        /// Временное сообщение.
        /// </summary>
        /// <param name="message">Текст сообщения.</param>
        /// <param name="isError">Признак сообщения об ошибке.</param>
        public void ShowToast(string message, bool isError)
        {
            hud.ShowToast(message, isError);
        }

        /// <summary>
        /// Переводит камеру в ракурс (если ракурсы настроены).
        /// </summary>
        /// <param name="view">Запрошенный ракурс или объект представления.</param>
        public void SetCameraView(CameraViewController.CameraView view)
        {
            if (viewController != null && viewController.HasView(view))
            {
                viewController.SetView(view);
            }
        }

        /// <summary>
        /// Подписи на картах стола (выбранные противник, колода и предмет) и счёт на записке.
        /// </summary>
        public void RefreshTableInfo()
        {
            BattleSetup setup = BattleSetup.Resolve(battleConfig, progress);
            SetCaption(MenuCardAction.ChooseBoss, setup.Boss != null ? setup.Boss.DisplayName : string.Empty);
            SetCaption(MenuCardAction.EditDeck, setup.Deck != null ? $"{setup.DeckSize} карт" : $"{setup.DeckSize} карт · не готова");
            SetCaption(MenuCardAction.ChooseItem, setup.Item != null ? setup.Item.DisplayName : "нет");
            SetCaption(MenuCardAction.StartBattle, setup.Boss != null ? $"против: {setup.Boss.DisplayName}" : string.Empty);
            table.SetScore($"Побед: {progress.Data.wins}\nПоражений: {progress.Data.losses}");
        }

        /// <summary>Обновляет подпись конкретной команды главного меню.</summary>
        /// <param name="action">Действие, которое необходимо выполнить или показать.</param>
        /// <param name="caption">Краткая подпись объекта.</param>
        private void SetCaption(MenuCardAction action, string caption)
        {
            MenuCard card = table.FindMenuCard(action);
            if (card != null)
            {
                card.SetCaption(caption);
            }
        }

        /// <summary>Включает действия ввода, которыми управляет меню.</summary>
        private void OnEnable()
        {
            ownsPoint = pointAction.EnableIfNeeded();
            ownsSelect = selectAction.EnableIfNeeded();
            ownsBack = backAction.EnableIfNeeded();
            ownsCancel = cancelAction.EnableIfNeeded();
        }

        /// <summary>Выключает действия ввода, включённые этим контроллером.</summary>
        private void OnDisable()
        {
            pointAction.DisableIfOwned(ownsPoint);
            selectAction.DisableIfOwned(ownsSelect);
            backAction.DisableIfOwned(ownsBack);
            cancelAction.DisableIfOwned(ownsCancel);
            ownsPoint = ownsSelect = ownsBack = ownsCancel = false;
        }

        /// <summary>
        /// Загружает прогресс (новому игроку — стартовая коллекция и колода) и раскладывает стол.
        /// </summary>
        private void Start()
        {
            if (!HasValidSetup())
            {
                enabled = false;
                return;
            }

            progress = ProgressStore.CreateDefault();
            ProgressLoadStatus status = progress.Load(ProgressDefaults.FromConfig(battleConfig));

            // Награды уже побеждённых боссов из сохранений до появления наград выдаются без экрана награды.
            IReadOnlyList<BossRewardGrant> restored = new BossRewards(battleConfig, progress).RestoreEarned();
            if ((status == ProgressLoadStatus.Created || restored.Count > 0) && progress.CanSave)
            {
                // Первый запуск: стартовая колода сразу записывается, чтобы она была и у боя, и у меню.
                progress.Save();
            }

            hud.AboutRequested += OpenProjectInfo;
            table.ShowMenuCards(config.TableCards);
            EnterTable();
            if (progress.LoadError != null)
            {
                ShowToast("Сохранение не прочитано — подробности в журнале", true);
            }
            else if (restored.Count > 0)
            {
                ShowToast(RestoredText(restored), false);
            }
        }

        /// <summary>Снимает подписку на пункт меню при выгрузке сцены.</summary>
        private void OnDestroy()
        {
            if (hud != null)
            {
                hud.AboutRequested -= OpenProjectInfo;
            }
        }

        /// <summary>Переводит меню из главного стола в окно сведений.</summary>
        private void OpenProjectInfo()
        {
            if (currentState is MenuTableState)
            {
                ChangeState(new MenuAboutState(this));
            }
        }

        /// <summary>Собирает сообщение о наградах, восстановленных из прошлого прогресса.</summary>
        /// <param name="restored">Список восстановленных наград.</param>
        private static string RestoredText(IReadOnlyList<BossRewardGrant> restored)
        {
            var names = new List<string>();
            foreach (BossRewardGrant grant in restored)
            {
                if (grant.CardSet != null && !names.Contains($"набор «{grant.CardSet.DisplayName}»"))
                {
                    names.Add($"набор «{grant.CardSet.DisplayName}»");
                }

                if (grant.ItemUnlocked)
                {
                    names.Add($"предмет «{grant.Item.DisplayName}»");
                }
            }

            return names.Count > 0 ? $"За прошлые победы открыто: {string.Join(", ", names)}" : "Награды прошлых побед восстановлены";
        }

        /// <summary>Обновляет состояние меню, наведение и ввод.</summary>
        private void Update()
        {
            currentState.Tick(Time.deltaTime);
            UpdateHover();
            HandleInput();
        }

        /// <summary>Завершает текущее состояние интерфейса и активирует следующее.</summary>
        /// <param name="next">Следующий элемент, действие или состояние.</param>
        private void ChangeState(IMenuState next)
        {
            SetHovered(null);
            currentState?.Exit();
            currentState = next;
            hud.SetHint(next.Hint);
            currentState.Enter();
        }

        /// <summary>
        /// За кадр обрабатывается одно действие: возврат или нажатие. Нажатия по надписям и кнопкам холста
        /// обрабатывают сами кнопки.
        /// </summary>
        private void HandleInput()
        {
            if (backAction.WasPressedThisFrame() || cancelAction.WasPressedThisFrame())
            {
                currentState.OnBack();
                return;
            }

            if (!selectAction.WasPressedThisFrame() || hud.IsPointerOverUi)
            {
                return;
            }

            currentState.OnClicked(TryRaycastPointer(out RaycastHit hit) ? hit.collider.gameObject : null);
        }

        /// <summary>
        /// Приподнимает карту под указателем.
        /// </summary>
        private void UpdateHover()
        {
            Component target = null;
            if (!hud.IsPointerOverUi && TryRaycastPointer(out RaycastHit hit))
            {
                MenuCard menuCard = hit.collider.GetComponentInParent<MenuCard>();
                target = menuCard != null ? menuCard : hit.collider.GetComponentInParent<BattleCardView>();
            }

            if (target != hovered)
            {
                SetHovered(target);
            }
        }

        /// <summary>Применяет состояние наведения к указанному объекту.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        private void SetHovered(Component target)
        {
            SetHoverFlag(hovered, false);
            hovered = target;
            SetHoverFlag(hovered, true);
        }

        /// <summary>Включает или выключает подсветку физической карты.</summary>
        /// <param name="target">Объект, на который направлено действие.</param>
        /// <param name="value">Значение, которое следует применить.</param>
        private static void SetHoverFlag(Component target, bool value)
        {
            if (target == null)
            {
                return;
            }

            if (target is MenuCard menuCard)
            {
                menuCard.SetHovered(value);
            }
            else if (target is BattleCardView cardView)
            {
                cardView.SetHovered(value);
            }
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

        /// <summary>Проверяет наличие обязательных ссылок сцены перед началом работы.</summary>
        private bool HasValidSetup()
        {
            bool valid = battleConfig != null && battleConfig.CardCatalog != null && battleConfig.Boss != null && config != null
                         && table != null && table.HasValidSetup && collection != null && collection.HasValidSetup
                         && hud != null && sceneLoader != null && pointerCamera != null;
            if (!valid)
            {
                Debug.LogError($"{nameof(MenuController)} on '{name}': required references are missing; menu disabled.", this);
            }

            return valid;
        }
    }
}
