using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Тонкая шкала интерфейса боя с делением на каждую единицу (здоровье, энергия, перезарядка)
    /// и небольшим числом текущего значения. Без фоновой плашки: пустые деления — бледные риски.
    /// При изменении значения затронутые деления коротко вспыхивают и гаснут, число слегка «вздрагивает».
    /// Строится в коде через <see cref="Configure"/>; правил боя не знает.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHudGauge : MonoBehaviour
    {
        /// <summary>
        /// Форма делений.
        /// </summary>
        public enum Shape
        {
            /// <summary>Узкие прямоугольники, вплотную образующие полосу заданной ширины.</summary>
            Bar,

            /// <summary>Отдельные ромбы фиксированного размера (энергия, перезарядка).</summary>
            Diamond
        }

        private const float FlashDuration = 0.45f;
        private const float PunchDuration = 0.25f;

        private readonly List<Image> segments = new List<Image>();
        private readonly List<float> flashes = new List<float>();
        private RectTransform root;
        private Text valueText;
        private Shape shape;
        private float length;
        private float thickness;
        private float gap;
        private Color fillColor;
        private Color emptyColor;
        private Color flashColor;
        private int max;
        private int value = -1;
        private float punch;

        /// <summary>Текущее значение.</summary>
        public int Value => Mathf.Max(0, value);

        /// <summary>
        /// Задаёт вид шкалы.
        /// </summary>
        /// <param name="gaugeShape">Форма делений.</param>
        /// <param name="barLength">Для полосы — её полная ширина; для ромбов — шаг между центрами.</param>
        /// <param name="segmentThickness">Высота полосы или размер ромба.</param>
        /// <param name="fill">Цвет заполненного деления.</param>
        /// <param name="empty">Цвет пустого деления.</param>
        /// <param name="flash">Цвет вспышки изменившихся делений.</param>
        /// <param name="label">Подпись числа (может отсутствовать).</param>
        public void Configure(Shape gaugeShape, float barLength, float segmentThickness, Color fill, Color empty, Color flash, Text label)
        {
            root = (RectTransform)transform;
            shape = gaugeShape;
            length = barLength;
            thickness = segmentThickness;
            gap = gaugeShape == Shape.Bar ? 2f : 0f;
            fillColor = fill;
            emptyColor = empty;
            flashColor = flash;
            valueText = label;
        }

        /// <summary>
        /// Меняет цвет заполненных делений (например, приглушает будущий сегмент здоровья).
        /// </summary>
        /// <param name="fill">Цвет заливки фигуры.</param>
        public void SetFillColor(Color fill)
        {
            if (fill == fillColor)
            {
                return;
            }

            fillColor = fill;
            Paint();
        }

        /// <summary>
        /// Задаёт число делений (максимум показателя). Значение сохраняется.
        /// </summary>
        /// <param name="newMax">Верхняя граница диапазона.</param>
        public void SetMax(int newMax)
        {
            newMax = Mathf.Max(0, newMax);
            if (newMax == max && segments.Count == newMax)
            {
                return;
            }

            max = newMax;
            Rebuild();
        }

        /// <summary>
        /// Показывает значение. Первое значение ставится без анимации, последующие изменения — с короткой вспышкой.
        /// </summary>
        /// <param name="newValue">Значение, которое следует применить.</param>
        public void SetValue(int newValue)
        {
            newValue = Mathf.Max(0, newValue);
            if (newValue == value)
            {
                return;
            }

            if (value >= 0)
            {
                int from = Mathf.Min(value, newValue);
                int to = Mathf.Max(value, newValue);
                for (int i = from; i < to && i < flashes.Count; i++)
                {
                    flashes[i] = 1f;
                }

                punch = 1f;
            }

            value = newValue;
            if (valueText != null)
            {
                valueText.text = newValue.ToString();
            }

            Paint();
        }

        /// <summary>
        /// Гасит вспышки делений и возвращает размер числа.
        /// </summary>
        private void Update()
        {
            float deltaTime = Time.deltaTime;
            bool changed = false;
            for (int i = 0; i < flashes.Count; i++)
            {
                if (flashes[i] > 0f)
                {
                    flashes[i] = Mathf.Max(0f, flashes[i] - deltaTime / FlashDuration);
                    changed = true;
                }
            }

            if (changed)
            {
                Paint();
            }

            if (punch > 0f && valueText != null)
            {
                punch = Mathf.Max(0f, punch - deltaTime / PunchDuration);
                valueText.rectTransform.localScale = Vector3.one * (1f + 0.2f * punch);
            }
        }

        /// <summary>Перестраивает графические элементы шкалы.</summary>
        private void Rebuild()
        {
            foreach (Image segment in segments)
            {
                Destroy(segment.gameObject);
            }

            segments.Clear();
            flashes.Clear();
            float segmentWidth = shape == Shape.Bar && max > 0 ? Mathf.Max(2f, (length - gap * (max - 1)) / max) : thickness;
            float step = shape == Shape.Bar ? segmentWidth + gap : length;
            for (int i = 0; i < max; i++)
            {
                var go = new GameObject($"Segment_{i}", typeof(RectTransform));
                var rect = (RectTransform)go.transform;
                rect.SetParent(root, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                if (shape == Shape.Diamond)
                {
                    // Квадрат, повёрнутый на 45°, с диагональю, равной толщине шкалы.
                    float side = thickness / Mathf.Sqrt(2f);
                    rect.sizeDelta = new Vector2(side, side);
                    rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
                    rect.anchoredPosition = new Vector2(thickness * 0.5f + i * step, 0f);
                }
                else
                {
                    rect.sizeDelta = new Vector2(segmentWidth, thickness);
                    rect.anchoredPosition = new Vector2(segmentWidth * 0.5f + i * step, 0f);
                }

                var image = go.AddComponent<Image>();
                image.raycastTarget = false;
                segments.Add(image);
                flashes.Add(0f);
            }

            Paint();
        }

        /// <summary>Обновляет заполнение и цвета шкалы.</summary>
        private void Paint()
        {
            for (int i = 0; i < segments.Count; i++)
            {
                Color baseColor = i < value ? fillColor : emptyColor;
                segments[i].color = Color.Lerp(baseColor, flashColor, flashes[i]);
            }
        }
    }
}
