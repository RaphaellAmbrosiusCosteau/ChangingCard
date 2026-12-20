using ChangingCard.Common;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ChangingCard.CameraControl
{
    /// <summary>
    /// Переключает ракурсы <see cref="CameraViewController"/> по действиям ввода игровой локации:
    /// W — обзор над столом, S — обычный ракурс. Используется в игровых сценах; меню управляет камерой само.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraViewInput : MonoBehaviour
    {
        [Tooltip("Контроллер ракурсов, которым управляет этот компонент.")]
        [SerializeField] private CameraViewController viewController;

        [Tooltip("Действие перехода в обзорный ракурс (по умолчанию Camera/ViewOverview, клавиша W).")]
        [SerializeField] private InputActionReference overviewAction;

        [Tooltip("Действие возврата в обычный ракурс (по умолчанию Camera/ViewNormal, клавиша S).")]
        [SerializeField] private InputActionReference normalAction;

        private bool ownsOverviewAction;
        private bool ownsNormalAction;

        /// <summary>
        /// Подставляет контроллер с того же объекта, если ссылка не назначена.
        /// </summary>
        private void Awake()
        {
            if (viewController == null)
            {
                viewController = GetComponent<CameraViewController>();
            }
        }

        /// <summary>
        /// Включает действия ввода, если они ещё не включены другой системой.
        /// </summary>
        private void OnEnable()
        {
            ownsOverviewAction = overviewAction.EnableIfNeeded();
            ownsNormalAction = normalAction.EnableIfNeeded();
        }

        /// <summary>
        /// Выключает только те действия, которые включил этот компонент.
        /// </summary>
        private void OnDisable()
        {
            overviewAction.DisableIfOwned(ownsOverviewAction);
            normalAction.DisableIfOwned(ownsNormalAction);
            ownsOverviewAction = false;
            ownsNormalAction = false;
        }

        /// <summary>
        /// Переключает ракурс по однократному нажатию соответствующего действия.
        /// </summary>
        private void Update()
        {
            if (viewController == null)
            {
                return;
            }

            if (overviewAction.WasPressedThisFrame())
            {
                viewController.SetView(CameraViewController.CameraView.Overview);
            }
            else if (normalAction.WasPressedThisFrame())
            {
                viewController.SetView(CameraViewController.CameraView.Normal);
            }
        }
    }
}
