using UnityEngine;

namespace ChangingCard.Environment
{
    /// <summary>
    /// Очень мягкое нерегулярное покачивание вагона, применяемое к одному целевому объекту
    /// (по умолчанию — к риг камеры). Игровые объекты на столе не двигаются друг относительно друга.
    /// Отключается снятием флажка компонента; при отключении целевой объект возвращается в исходную позу.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainSway : MonoBehaviour
    {
        [Tooltip("Объект, который покачивается. Если пусто — объект с этим компонентом.")]
        [SerializeField] private Transform target;

        [Tooltip("Общая интенсивность эффекта (0 — нет движения, 1 — полные амплитуды ниже).")]
        [SerializeField, Range(0f, 1f)] private float intensity = 1f;

        [Tooltip("Множитель скорости покачивания.")]
        [SerializeField, Min(0f)] private float speed = 1f;

        [Header("Amplitudes at full intensity")]
        [Tooltip("Крен вагона из стороны в сторону, градусы.")]
        [SerializeField, Min(0f)] private float rollDegrees = 0.25f;

        [Tooltip("Продольный наклон, градусы.")]
        [SerializeField, Min(0f)] private float pitchDegrees = 0.06f;

        [Tooltip("Вертикальное покачивание, метры.")]
        [SerializeField, Min(0f)] private float verticalBob = 0.004f;

        [Tooltip("Боковое смещение, метры.")]
        [SerializeField, Min(0f)] private float lateralShift = 0.003f;

        [Header("Rail joints")]
        [Tooltip("Интервал между мягкими толчками на стыках рельсов, секунды.")]
        [SerializeField, Min(0.1f)] private float railJointInterval = 0.9f;

        [Tooltip("Высота толчка на стыке, метры.")]
        [SerializeField, Min(0f)] private float railJointBump = 0.0012f;

        private Vector3 baseLocalPosition;
        private Quaternion baseLocalRotation;
        private float swayTime;
        private float noiseSeed;

        /// <summary>
        /// Запоминает исходную позу цели и выбирает случайную фазу шума.
        /// </summary>
        private void OnEnable()
        {
            if (target == null)
            {
                target = transform;
            }

            baseLocalPosition = target.localPosition;
            baseLocalRotation = target.localRotation;
            noiseSeed = Random.Range(0f, 100f);
        }

        /// <summary>
        /// Возвращает цель в исходную позу при отключении эффекта.
        /// </summary>
        private void OnDisable()
        {
            if (target != null)
            {
                target.localPosition = baseLocalPosition;
                target.localRotation = baseLocalRotation;
            }
        }

        /// <summary>
        /// Обновляет покачивание до LateUpdate, чтобы контроллер камеры видел актуальные точки ракурсов.
        /// </summary>
        private void Update()
        {
            swayTime += Time.deltaTime * speed;
            EvaluateOffset(swayTime, out Vector3 positionOffset, out Quaternion rotationOffset);
            target.localPosition = baseLocalPosition + positionOffset;
            target.localRotation = baseLocalRotation * rotationOffset;
        }

        /// <summary>
        /// Вычисляет смещение и поворот покачивания для заданного момента времени.
        /// </summary>
        /// <param name="time">Время эффекта с учётом скорости.</param>
        /// <param name="positionOffset">Смещение позиции в локальных координатах родителя.</param>
        /// <param name="rotationOffset">Дополнительный поворот относительно исходной позы.</param>
        private void EvaluateOffset(float time, out Vector3 positionOffset, out Quaternion rotationOffset)
        {
            float roll = (Noise(time * 0.35f, 0f) * 0.75f + Mathf.Sin(time * 1.3f) * 0.25f) * rollDegrees;
            float pitch = Noise(time * 0.22f, 10f) * pitchDegrees;
            float bob = (Noise(time * 0.6f, 20f) * 0.7f + Mathf.Sin(time * 2.1f) * 0.3f) * verticalBob + RailJointBump(time);
            float lateral = Noise(time * 0.3f, 30f) * lateralShift;

            positionOffset = new Vector3(lateral, bob, 0f) * intensity;
            rotationOffset = Quaternion.Euler(pitch * intensity, 0f, roll * intensity);
        }

        /// <summary>
        /// Короткий затухающий толчок на стыке рельсов (двойной — от двух тележек вагона).
        /// </summary>
        /// <param name="time">Время эффекта.</param>
        /// <returns>Вертикальное смещение толчка в метрах.</returns>
        private float RailJointBump(float time)
        {
            float phase = Mathf.Repeat(time, railJointInterval);
            float first = Mathf.Exp(-phase * 30f);
            float second = Mathf.Exp(-Mathf.Abs(phase - 0.18f) * 30f) * 0.6f;
            return -(first + second) * railJointBump;
        }

        /// <summary>
        /// Плавный шум Перлина в диапазоне примерно от -1 до 1.
        /// </summary>
        /// <param name="x">Координата шума.</param>
        /// <param name="channel">Смещение канала для независимых осей.</param>
        /// <returns>Значение шума.</returns>
        private float Noise(float x, float channel)
        {
            return (Mathf.PerlinNoise(x, noiseSeed + channel) - 0.5f) * 2f;
        }
    }
}
