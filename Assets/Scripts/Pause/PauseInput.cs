using ChangingCard.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChangingCard.Pause
{
    /// <summary>
    /// Открывает и закрывает паузу по действию ввода (по умолчанию Game/Pause, клавиша Esc).
    /// Работает и при остановленном времени, потому что Update вызывается при Time.timeScale = 0.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseInput : MonoBehaviour
    {
        [Tooltip("Контроллер паузы. Если пусто — берётся с этого же объекта.")]
        [SerializeField] private PauseController pauseController;

        [Tooltip("Действие паузы (по умолчанию Game/Pause, клавиша Esc).")]
        [SerializeField] private InputActionReference pauseAction;

        private bool ownsPauseAction;

        /// <summary>
        /// Подставляет контроллер с того же объекта, если ссылка не назначена.
        /// </summary>
        private void Awake()
        {
            if (pauseController == null)
            {
                pauseController = GetComponent<PauseController>();
            }
        }

        /// <summary>
        /// Включает действие паузы, если оно ещё не включено другой системой.
        /// </summary>
        private void OnEnable()
        {
            ownsPauseAction = pauseAction.EnableIfNeeded();
        }

        /// <summary>
        /// Выключает действие, только если его включил этот компонент.
        /// </summary>
        private void OnDisable()
        {
            pauseAction.DisableIfOwned(ownsPauseAction);
            ownsPauseAction = false;
        }

        /// <summary>
        /// Переключает паузу по однократному нажатию.
        /// </summary>
        private void Update()
        {
            if (pauseController != null && pauseAction.WasPressedThisFrame())
            {
                pauseController.Toggle();
            }
        }
    }
}
