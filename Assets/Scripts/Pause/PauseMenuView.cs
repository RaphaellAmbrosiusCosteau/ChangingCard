using ChangingCard.Common;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ChangingCard.Pause
{
    /// <summary>
    /// Окно паузы поверх игровой сцены: показывает затемнение и панель, пока открыта пауза,
    /// и передаёт нажатия кнопок контроллеру паузы и загрузчику сцен.
    /// Само не меняет время, звук и ввод — это делает <see cref="PauseController"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseMenuView : MonoBehaviour
    {
        [Header("Systems")]
        [Tooltip("Контроллер паузы, состояние которого отображает окно.")]
        [SerializeField] private PauseController pauseController;

        [Tooltip("Загрузчик сцен для возврата в главное меню.")]
        [SerializeField] private SceneLoader sceneLoader;

        [Tooltip("Имя сцены главного меню в Build Settings.")]
        [SerializeField] private string mainMenuScene = "MainMenu";

        [Header("UI")]
        [Tooltip("Корневой объект окна (затемнение и панель); скрыт, пока игра идёт.")]
        [SerializeField] private GameObject root;

        [Tooltip("Кнопка «Продолжить».")]
        [SerializeField] private Button continueButton;

        [Tooltip("Кнопка «В главное меню».")]
        [SerializeField] private Button mainMenuButton;

        /// <summary>
        /// Подписывается на кнопки и скрывает окно до первой паузы.
        /// </summary>
        private void Awake()
        {
            continueButton.onClick.AddListener(OnContinueClicked);
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
            SetVisible(false);
        }

        /// <summary>
        /// Подписывается на изменение состояния паузы.
        /// </summary>
        private void OnEnable()
        {
            pauseController.PausedChanged += OnPausedChanged;
        }

        /// <summary>
        /// Отписывается от изменения состояния паузы.
        /// </summary>
        private void OnDisable()
        {
            pauseController.PausedChanged -= OnPausedChanged;
        }

        /// <summary>
        /// Снимает подписки с кнопок.
        /// </summary>
        private void OnDestroy()
        {
            continueButton.onClick.RemoveListener(OnContinueClicked);
            mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
        }

        /// <summary>
        /// Показывает или скрывает окно вместе с паузой.
        /// </summary>
        /// <param name="paused">True, если пауза открыта.</param>
        private void OnPausedChanged(bool paused)
        {
            SetVisible(paused);
        }

        /// <summary>
        /// Закрывает паузу и возвращает игрока в игру.
        /// </summary>
        private void OnContinueClicked()
        {
            pauseController.Resume();
        }

        /// <summary>
        /// Снимает паузу со времени и звука и загружает главное меню.
        /// Если загрузить меню не удалось, пауза открывается снова.
        /// </summary>
        private void OnMainMenuClicked()
        {
            pauseController.PrepareForExit();
            if (!sceneLoader.TryLoad(mainMenuScene))
            {
                pauseController.CancelExit();
            }
        }

        /// <summary>
        /// Включает или выключает окно и делает первую кнопку выбранной для клавиатуры и геймпада.
        /// </summary>
        /// <param name="visible">True, чтобы показать окно.</param>
        private void SetVisible(bool visible)
        {
            root.SetActive(visible);
            continueButton.interactable = visible;
            mainMenuButton.interactable = visible;

            EventSystem eventSystem = EventSystem.current;
            if (eventSystem != null)
            {
                eventSystem.SetSelectedGameObject(visible ? continueButton.gameObject : null);
            }
        }
    }
}
