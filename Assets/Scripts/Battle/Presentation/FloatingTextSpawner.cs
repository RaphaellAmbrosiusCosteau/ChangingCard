using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Всплывающие надписи над столом (урон, лечение, энергия, щит): поднимаются и гаснут,
    /// всегда повёрнуты к камере. Текст SDF (TextMeshPro) с тёмным контуром, поэтому надпись остаётся чёткой
    /// на любом расстоянии и читается поверх стола. Объекты переиспользуются.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloatingTextSpawner : MonoBehaviour
    {
        /// <summary>Состояние отдельной всплывающей надписи.</summary>
        private sealed class Entry
        {
            public TextMeshPro Text;
            public Vector3 Origin;
            public Color Color;
            public float Age;
            public float Scale;
        }

        [Tooltip("Камера, к которой поворачиваются надписи. Если пусто — Camera.main.")]
        [SerializeField] private Camera viewCamera;

        [Tooltip("Шрифт надписей. Если пусто — шрифт TextMeshPro по умолчанию.")]
        [SerializeField] private TMP_FontAsset font;

        [Tooltip("Материал с контуром. Если пусто — пресет контура шрифта по умолчанию.")]
        [SerializeField] private Material outlineMaterial;

        [SerializeField, Min(0.1f)] private float lifetime = 1.2f;
        [SerializeField, Min(0f)] private float riseDistance = 0.10f;
        [Tooltip("Размер шрифта на метр расстояния до камеры.")]
        [SerializeField, Min(0.001f)] private float fontSizePerMeter = 0.23f;

        private readonly List<Entry> active = new List<Entry>();
        private readonly Stack<TextMeshPro> pool = new Stack<TextMeshPro>();

        /// <summary>
        /// Показывает надпись в мировой точке.
        /// </summary>
        /// <param name="worldPosition">Точка появления.</param>
        /// <param name="message">Текст.</param>
        /// <param name="color">Цвет.</param>
        /// <param name="scale">Множитель размера.</param>
        public void Spawn(Vector3 worldPosition, string message, Color color, float scale = 1f)
        {
            TextMeshPro text = pool.Count > 0 ? pool.Pop() : CreateText();
            text.gameObject.SetActive(true);
            text.text = message;
            text.color = color;
            active.Add(new Entry { Text = text, Origin = worldPosition, Color = color, Age = 0f, Scale = scale });
            UpdateEntry(active[active.Count - 1]);
        }

        /// <summary>Подготавливает спавнер всплывающего текста.</summary>
        private void Awake()
        {
            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }

            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            if (outlineMaterial == null)
            {
                outlineMaterial = Resources.Load<Material>("Fonts & Materials/LiberationSans SDF - Outline");
            }
        }

        /// <summary>Обновляет позицию и прозрачность всплывающих надписей и удаляет завершённые.</summary>
        private void LateUpdate()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Entry entry = active[i];
                entry.Age += Time.deltaTime;
                if (entry.Age >= lifetime)
                {
                    entry.Text.gameObject.SetActive(false);
                    pool.Push(entry.Text);
                    active.RemoveAt(i);
                    continue;
                }

                UpdateEntry(entry);
            }
        }

        /// <summary>Пересчитывает вид активной всплывающей надписи.</summary>
        /// <param name="entry">Запись обрабатываемого списка.</param>
        private void UpdateEntry(Entry entry)
        {
            float progress = entry.Age / lifetime;
            Transform textTransform = entry.Text.transform;
            textTransform.position = entry.Origin + Vector3.up * (riseDistance * Mathf.Sqrt(progress));
            if (viewCamera != null)
            {
                textTransform.rotation = viewCamera.transform.rotation;
                float distance = Vector3.Distance(viewCamera.transform.position, textTransform.position);
                entry.Text.fontSize = fontSizePerMeter * distance * entry.Scale;
            }

            Color color = entry.Color;
            color.a = progress < 0.7f ? 1f : 1f - (progress - 0.7f) / 0.3f;
            entry.Text.color = color;
        }

        /// <summary>Создаёт визуальный объект всплывающей надписи.</summary>
        private TextMeshPro CreateText()
        {
            var go = new GameObject("FloatingText");
            go.transform.SetParent(transform, false);
            var text = go.AddComponent<TextMeshPro>();
            if (font != null)
            {
                text.font = font;
            }

            if (outlineMaterial != null)
            {
                text.fontSharedMaterial = outlineMaterial;
            }

            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(1f, 0.2f);
            go.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }
    }
}
