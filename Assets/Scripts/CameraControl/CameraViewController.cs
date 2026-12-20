using UnityEngine;

namespace ChangingCard.CameraControl
{
    /// <summary>
    /// Плавно переводит существующую камеру сцены между заранее заданными ракурсами
    /// (обычный, обзорный над столом и, при наличии точки, ракурс рассмотрения руки).
    /// Отвечает только за положение камеры: ввод и игровая логика находятся в других компонентах,
    /// которые вызывают <see cref="SetView"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CameraViewController : MonoBehaviour
    {
        /// <summary>
        /// Заранее определённые ракурсы камеры.
        /// </summary>
        public enum CameraView
        {
            /// <summary>Обычный ракурс от первого лица.</summary>
            Normal = 0,

            /// <summary>Обзорный ракурс над игровой поверхностью.</summary>
            Overview = 1,

            /// <summary>Ракурс рассмотрения карт в руке (используется в меню).</summary>
            Hand = 2
        }

        // Доля длительности перехода, используемая как smoothTime для SmoothDamp:
        // критически демпфированное движение проходит ~99% пути за 3.3 * smoothTime.
        private const float SmoothTimePerDuration = 1f / 3.3f;

        // Пороги, ниже которых камера фиксируется точно в цели.
        private const float SettlePositionSqr = 1e-8f;
        private const float SettleAngleDegrees = 0.01f;

        [Header("Camera")]
        [Tooltip("Камера, которую двигает контроллер. Если пусто — используется Camera.main.")]
        [SerializeField] private Transform cameraTransform;

        [Header("View Points")]
        [Tooltip("Точка обычного ракурса.")]
        [SerializeField] private Transform normalViewPoint;

        [Tooltip("Точка обзорного ракурса над игровым столом.")]
        [SerializeField] private Transform overviewViewPoint;

        [Tooltip("Необязательная точка ракурса рассмотрения руки.")]
        [SerializeField] private Transform handViewPoint;

        [Tooltip("Ракурс, в котором камера находится при запуске сцены.")]
        [SerializeField] private CameraView startView = CameraView.Normal;

        [Header("Transition")]
        [Tooltip("Примерное время перехода между ракурсами, в секундах.")]
        [SerializeField, Min(0.05f)] private float transitionDuration = 0.6f;

        private CameraView targetView;
        private Vector3 positionVelocity;
        private Vector4 rotationVelocity;
        private bool isTransitioning;

        /// <summary>
        /// Ракурс, к которому камера движется или в котором уже находится.
        /// </summary>
        public CameraView CurrentView => targetView;

        /// <summary>
        /// Выполняется ли сейчас переход между ракурсами.
        /// </summary>
        public bool IsTransitioning => isTransitioning;

        /// <summary>
        /// Запускает плавный переход к указанному ракурсу из текущего положения камеры.
        /// Повторный вызов во время движения меняет только цель и сохраняет текущую скорость.
        /// </summary>
        /// <param name="view">Целевой ракурс.</param>
        public void SetView(CameraView view)
        {
            if (GetViewPoint(view) == null)
            {
                Debug.LogWarning($"{nameof(CameraViewController)}: view point for '{view}' is not assigned.", this);
                return;
            }

            targetView = view;
            isTransitioning = true;
        }

        /// <summary>
        /// Мгновенно ставит камеру в указанный ракурс без анимации.
        /// </summary>
        /// <param name="view">Ракурс, в который нужно поставить камеру.</param>
        public void SnapToView(CameraView view)
        {
            Transform point = GetViewPoint(view);
            if (point == null || cameraTransform == null)
            {
                return;
            }

            targetView = view;
            cameraTransform.SetPositionAndRotation(point.position, point.rotation);
            StopMotion();
        }

        /// <summary>
        /// Проверяет, назначена ли точка для указанного ракурса.
        /// </summary>
        /// <param name="view">Проверяемый ракурс.</param>
        /// <returns>True, если ракурс можно использовать.</returns>
        public bool HasView(CameraView view)
        {
            return GetViewPoint(view) != null;
        }

        /// <summary>
        /// Находит камеру по умолчанию, если она не назначена в Inspector.
        /// </summary>
        private void Awake()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
        }

        /// <summary>
        /// Проверяет настройку и ставит камеру в стартовый ракурс.
        /// </summary>
        private void Start()
        {
            if (!HasValidSetup())
            {
                enabled = false;
                return;
            }

            SnapToView(startView);
        }

        /// <summary>
        /// Продвигает переход после остальных Update, чтобы учесть движение точек ракурсов в этом кадре.
        /// При остановленном времени (пауза) камера не трогается: иначе повторная запись позы
        /// накапливала бы погрешность округления и камера медленно смещалась бы поверх паузы.
        /// </summary>
        private void LateUpdate()
        {
            if (isTransitioning && Time.deltaTime > 0f)
            {
                AdvanceTowardsTarget(Time.deltaTime);
            }
        }

        /// <summary>
        /// Сглаженно приближает позу камеры к точке целевого ракурса и фиксирует её по достижении.
        /// </summary>
        /// <param name="deltaTime">Время кадра в секундах.</param>
        private void AdvanceTowardsTarget(float deltaTime)
        {
            Transform target = GetViewPoint(targetView);
            if (target == null || cameraTransform == null)
            {
                StopMotion();
                return;
            }

            float smoothTime = transitionDuration * SmoothTimePerDuration;
            Vector3 position = Vector3.SmoothDamp(cameraTransform.position, target.position, ref positionVelocity, smoothTime, Mathf.Infinity, deltaTime);
            Quaternion rotation = SmoothDampRotation(cameraTransform.rotation, target.rotation, ref rotationVelocity, smoothTime, deltaTime);

            if ((position - target.position).sqrMagnitude < SettlePositionSqr && Quaternion.Angle(rotation, target.rotation) < SettleAngleDegrees)
            {
                cameraTransform.SetPositionAndRotation(target.position, target.rotation);
                StopMotion();
                return;
            }

            cameraTransform.SetPositionAndRotation(position, rotation);
        }

        /// <summary>
        /// Сбрасывает скорости и завершает переход.
        /// </summary>
        private void StopMotion()
        {
            positionVelocity = Vector3.zero;
            rotationVelocity = Vector4.zero;
            isTransitioning = false;
        }

        /// <summary>
        /// Возвращает точку, соответствующую ракурсу.
        /// </summary>
        /// <param name="view">Ракурс.</param>
        /// <returns>Transform точки ракурса или null, если она не назначена.</returns>
        private Transform GetViewPoint(CameraView view)
        {
            switch (view)
            {
                case CameraView.Overview: return overviewViewPoint;
                case CameraView.Hand: return handViewPoint;
                default: return normalViewPoint;
            }
        }

        /// <summary>
        /// Проверяет, что камера и обязательные точки ракурсов назначены.
        /// </summary>
        /// <returns>True, если контроллер может работать.</returns>
        private bool HasValidSetup()
        {
            bool valid = cameraTransform != null && normalViewPoint != null && GetViewPoint(startView) != null;
            if (!valid)
            {
                Debug.LogWarning($"{nameof(CameraViewController)} on '{name}': camera or view points are not assigned; controller disabled.", this);
            }

            return valid;
        }

        /// <summary>
        /// Критически демпфированное сглаживание поворота по компонентам кватерниона.
        /// </summary>
        /// <param name="current">Текущий поворот.</param>
        /// <param name="target">Целевой поворот.</param>
        /// <param name="velocity">Скорость изменения компонентов, хранимая между кадрами.</param>
        /// <param name="smoothTime">Время сглаживания.</param>
        /// <param name="deltaTime">Время кадра.</param>
        /// <returns>Новый нормализованный поворот.</returns>
        private static Quaternion SmoothDampRotation(Quaternion current, Quaternion target, ref Vector4 velocity, float smoothTime, float deltaTime)
        {
            if (Quaternion.Dot(current, target) < 0f)
            {
                target = new Quaternion(-target.x, -target.y, -target.z, -target.w);
            }

            Vector4 result = new Vector4(
                Mathf.SmoothDamp(current.x, target.x, ref velocity.x, smoothTime, Mathf.Infinity, deltaTime),
                Mathf.SmoothDamp(current.y, target.y, ref velocity.y, smoothTime, Mathf.Infinity, deltaTime),
                Mathf.SmoothDamp(current.z, target.z, ref velocity.z, smoothTime, Mathf.Infinity, deltaTime),
                Mathf.SmoothDamp(current.w, target.w, ref velocity.w, smoothTime, Mathf.Infinity, deltaTime)).normalized;

            return new Quaternion(result.x, result.y, result.z, result.w);
        }
    }
}
