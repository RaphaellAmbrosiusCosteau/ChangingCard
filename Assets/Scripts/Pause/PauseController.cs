using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChangingCard.Pause
{
    /// <summary>
    /// Состояние паузы игровой локации: останавливает игровое время и звук, отключает компоненты
    /// игрового ввода и восстанавливает всё это при продолжении. Не знает об интерфейсе и загрузке сцен:
    /// окно паузы подписывается на <see cref="PausedChanged"/>, а ввод вызывает <see cref="Toggle"/>.
    /// В сцене допускается только один активный контроллер.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PauseController : MonoBehaviour
    {
        private static PauseController active;

        [Tooltip("Компоненты игрового ввода и взаимодействия, которые выключаются на время паузы " +
                 "(например, CameraViewInput). Анимации и эффекты на игровом времени замирают сами.")]
        [SerializeField] private List<Behaviour> gameplayBehaviours = new List<Behaviour>();

        private readonly List<Behaviour> suspendedBehaviours = new List<Behaviour>();
        private float timeScaleBeforePause = 1f;
        private bool isPaused;
        private bool isExiting;

        /// <summary>
        /// Вызывается при входе в паузу (true) и при выходе из неё (false).
        /// </summary>
        public event Action<bool> PausedChanged;

        /// <summary>Открыта ли сейчас пауза.</summary>
        public bool IsPaused => isPaused;

        /// <summary>Покидает ли игрок локацию; после этого пауза больше не открывается.</summary>
        public bool IsExiting => isExiting;

        /// <summary>
        /// Открывает паузу, если она ещё не открыта и игрок не покидает локацию.
        /// </summary>
        public void Pause()
        {
            if (isPaused || isExiting)
            {
                return;
            }

            isPaused = true;
            timeScaleBeforePause = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            SuspendGameplay();
            PausedChanged?.Invoke(true);
        }

        /// <summary>
        /// Закрывает паузу и возвращает игру в то состояние, в котором она была до паузы.
        /// </summary>
        public void Resume()
        {
            if (!isPaused || isExiting)
            {
                return;
            }

            RestoreTimeAndAudio();
            RestoreGameplay();
            PausedChanged?.Invoke(false);
        }

        /// <summary>
        /// Переключает паузу: открывает, если игра идёт, и закрывает, если игра на паузе.
        /// </summary>
        public void Toggle()
        {
            if (isPaused)
            {
                Resume();
            }
            else
            {
                Pause();
            }
        }

        /// <summary>
        /// Готовит выход из локации: восстанавливает время и звук до загрузки другой сцены,
        /// но оставляет игровой ввод выключенным и больше не позволяет открыть паузу.
        /// </summary>
        public void PrepareForExit()
        {
            if (isExiting)
            {
                return;
            }

            bool wasPaused = isPaused;
            isExiting = true;
            if (wasPaused)
            {
                RestoreTimeAndAudio();
                PausedChanged?.Invoke(false);
            }
            else
            {
                SuspendGameplay();
            }
        }

        /// <summary>
        /// Отменяет подготовку к выходу (например, если сцену загрузить не удалось) и снова открывает паузу.
        /// </summary>
        public void CancelExit()
        {
            if (!isExiting)
            {
                return;
            }

            isExiting = false;
            RestoreGameplay();
            Pause();
        }

        /// <summary>
        /// Сбрасывает ссылку на активный контроллер при запуске Play Mode без перезагрузки домена.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActive()
        {
            active = null;
        }

        /// <summary>
        /// Регистрирует контроллер как единственный в сцене; лишняя копия уничтожается.
        /// </summary>
        private void Awake()
        {
            if (active != null && active != this)
            {
                Debug.LogWarning($"{nameof(PauseController)}: another pause controller is already active; duplicate '{name}' destroyed.", this);
                Destroy(gameObject);
                return;
            }

            active = this;
        }

        /// <summary>
        /// Гарантирует, что время и звук не останутся остановленными, если объект уничтожен во время паузы
        /// (например, при смене сцены другим способом).
        /// </summary>
        private void OnDestroy()
        {
            if (active != this)
            {
                return;
            }

            if (isPaused)
            {
                RestoreTimeAndAudio();
            }

            active = null;
        }

        /// <summary>
        /// Выключает включённые компоненты игрового ввода и запоминает их для восстановления.
        /// </summary>
        private void SuspendGameplay()
        {
            foreach (Behaviour behaviour in gameplayBehaviours)
            {
                if (behaviour != null && behaviour.enabled && !suspendedBehaviours.Contains(behaviour))
                {
                    behaviour.enabled = false;
                    suspendedBehaviours.Add(behaviour);
                }
            }
        }

        /// <summary>
        /// Включает обратно только те компоненты, которые были выключены паузой.
        /// </summary>
        private void RestoreGameplay()
        {
            foreach (Behaviour behaviour in suspendedBehaviours)
            {
                if (behaviour != null)
                {
                    behaviour.enabled = true;
                }
            }

            suspendedBehaviours.Clear();
        }

        /// <summary>
        /// Возвращает масштаб времени, бывший до паузы, и снимает паузу со звука.
        /// </summary>
        private void RestoreTimeAndAudio()
        {
            isPaused = false;
            Time.timeScale = timeScaleBeforePause;
            AudioListener.pause = false;
        }
    }
}
