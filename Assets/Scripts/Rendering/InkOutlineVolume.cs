using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace ChangingCard.Rendering
{
    /// <summary>
    /// Настройки чернильного контура для Volume. Пока сила равна нулю (значение по умолчанию), эффект не выполняется:
    /// он появляется только в сценах, где профиль Volume явно содержит этот компонент (сейчас — салун).
    /// </summary>
    [System.Serializable]
    [VolumeComponentMenu("ChangingCard/Ink Outline")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class InkOutlineVolume : VolumeComponent, IPostProcessComponent
    {
        [Tooltip("Сила чернильных линий (0 — эффект выключен).")]
        public ClampedFloatParameter intensity = new ClampedFloatParameter(0f, 0f, 1f);

        [Tooltip("Цвет туши.")]
        public ColorParameter inkColor = new ColorParameter(new Color(0.11f, 0.075f, 0.06f), false, false, true);

        [Tooltip("Толщина линий в пикселях кадра 1080p.")]
        public ClampedFloatParameter thickness = new ClampedFloatParameter(1.1f, 0.5f, 3f);

        [Tooltip("Чувствительность к перепаду глубины (силуэты).")]
        public ClampedFloatParameter depthSensitivity = new ClampedFloatParameter(1f, 0f, 3f);

        [Tooltip("Чувствительность к излому нормалей (рёбра).")]
        public ClampedFloatParameter normalSensitivity = new ClampedFloatParameter(1f, 0f, 3f);

        [Tooltip("Дрожание руки, пиксели.")]
        public ClampedFloatParameter wobble = new ClampedFloatParameter(0.8f, 0f, 3f);

        [Tooltip("Зерно бумаги поверх кадра.")]
        public ClampedFloatParameter paperOverlay = new ClampedFloatParameter(0.08f, 0f, 0.4f);

        [Tooltip("Дальность, на которой линии полностью исчезают, метры.")]
        public MinFloatParameter fadeDistance = new MinFloatParameter(9f, 0.5f);

        [Tooltip("Масштаб бумаги поверх кадра (повторов по высоте кадра).")]
        public MinFloatParameter paperScale = new MinFloatParameter(1.4f, 0.1f);

        /// <inheritdoc />
        public bool IsActive() => intensity.value > 0f;
    }
}
