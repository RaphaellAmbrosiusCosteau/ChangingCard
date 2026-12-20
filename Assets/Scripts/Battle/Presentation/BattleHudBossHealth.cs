using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ChangingCard.Battle.Presentation
{
    /// <summary>
    /// Здоровье босса по фазам: отдельная полоска на каждую фазу (ширина пропорциональна здоровью фазы, цвет — из её
    /// оформления) и число здоровья текущей фазы слева. Пройденные фазы пусты, текущая показывает остаток делениями,
    /// будущие — полные, но приглушённые. Изменения вспыхивают, как у остальных шкал (<see cref="BattleHudGauge"/>).
    /// Строится в коде через <see cref="Configure"/>; правил боя не знает — показывает переданные значения.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BattleHudBossHealth : MonoBehaviour
    {
        private const float Gap = 10f;
        private const float FutureAlpha = 0.45f;
        private const float PunchDuration = 0.25f;

        private readonly List<BattleHudGauge> bars = new List<BattleHudGauge>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> maxima = new List<int>();
        private RectTransform root;
        private Text valueText;
        private float length;
        private float thickness;
        private Color emptyColor;
        private Color flashColor;
        private int currentPhase;
        private int currentHealth = -1;
        private float punch;

        /// <summary>Показанная текущая фаза (с 0).</summary>
        public int CurrentPhase => currentPhase;

        /// <summary>Показанное здоровье текущей фазы.</summary>
        public int CurrentHealth => Mathf.Max(0, currentHealth);

        /// <summary>Число полосок.</summary>
        public int PhaseCount => bars.Count;

        /// <summary>
        /// Задаёт вид полосок.
        /// </summary>
        /// <param name="barLength">Общая ширина всех полосок вместе с промежутками.</param>
        /// <param name="barThickness">Высота полосок.</param>
        /// <param name="empty">Цвет пустого деления.</param>
        /// <param name="flash">Цвет вспышки изменившихся делений.</param>
        /// <param name="label">Число здоровья текущей фазы.</param>
        public void Configure(float barLength, float barThickness, Color empty, Color flash, Text label)
        {
            root = (RectTransform)transform;
            length = barLength;
            thickness = barThickness;
            emptyColor = empty;
            flashColor = flash;
            valueText = label;
        }

        /// <summary>
        /// Строит по полоске на каждую фазу. Показанные значения сбрасываются: первая фаза полная.
        /// </summary>
        /// <param name="phases">Упорядоченные определения фаз противника.</param>
        public void SetPhases(IReadOnlyList<BossPhaseDefinition> phases)
        {
            foreach (BattleHudGauge bar in bars)
            {
                Destroy(bar.gameObject);
            }

            bars.Clear();
            colors.Clear();
            maxima.Clear();
            if (phases == null || phases.Count == 0)
            {
                return;
            }

            int total = 0;
            foreach (BossPhaseDefinition phase in phases)
            {
                total += phase.MaxHealth;
            }

            float available = Mathf.Max(1f, length - Gap * (phases.Count - 1));
            float x = 0f;
            for (int i = 0; i < phases.Count; i++)
            {
                BossPhaseDefinition phase = phases[i];
                float width = available * phase.MaxHealth / total;
                var rect = new GameObject($"Phase_{i + 1}", typeof(RectTransform)).GetComponent<RectTransform>();
                rect.SetParent(root, false);
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
                rect.pivot = new Vector2(0f, 0.5f);
                rect.anchoredPosition = new Vector2(x, 0f);
                rect.sizeDelta = new Vector2(width, Mathf.Max(thickness, 20f));
                var bar = rect.gameObject.AddComponent<BattleHudGauge>();
                bar.Configure(BattleHudGauge.Shape.Bar, width, thickness, phase.Visuals.BarColor, emptyColor, flashColor, null);
                bar.SetMax(phase.MaxHealth);
                bars.Add(bar);
                colors.Add(phase.Visuals.BarColor);
                maxima.Add(phase.MaxHealth);
                x += width + Gap;
            }

            currentHealth = -1;
            Show(0, maxima[0]);
        }

        /// <summary>
        /// Показывает фазу и её здоровье: пройденные полоски пусты, будущие полные и приглушённые.
        /// </summary>
        /// <param name="phaseIndex">Индекс фазы босса.</param>
        /// <param name="health">Текущее здоровье.</param>
        public void Show(int phaseIndex, int health)
        {
            if (bars.Count == 0)
            {
                return;
            }

            currentPhase = Mathf.Clamp(phaseIndex, 0, bars.Count - 1);
            for (int i = 0; i < bars.Count; i++)
            {
                Color color = colors[i];
                if (i > currentPhase)
                {
                    color.a *= FutureAlpha;
                }

                bars[i].SetFillColor(color);
                bars[i].SetValue(i < currentPhase ? 0 : i == currentPhase ? health : maxima[i]);
            }

            SetValueText(health);
        }

        /// <summary>
        /// Показывает здоровье текущей фазы (во время проигрывания событий — промежуточное значение).
        /// </summary>
        /// <param name="health">Текущее здоровье.</param>
        public void SetCurrentHealth(int health)
        {
            if (bars.Count == 0)
            {
                return;
            }

            bars[currentPhase].SetValue(health);
            SetValueText(health);
        }

        /// <summary>
        /// Переключает на следующую фазу с полным здоровьем (переход фазы).
        /// </summary>
        /// <param name="phaseIndex">Индекс фазы босса.</param>
        public void SetPhase(int phaseIndex)
        {
            if (bars.Count == 0)
            {
                return;
            }

            int index = Mathf.Clamp(phaseIndex, 0, bars.Count - 1);
            Show(index, maxima[index]);
        }

        /// <summary>
        /// Возвращает размер числа после «вздрагивания».
        /// </summary>
        private void Update()
        {
            if (punch > 0f && valueText != null)
            {
                punch = Mathf.Max(0f, punch - Time.deltaTime / PunchDuration);
                valueText.rectTransform.localScale = Vector3.one * (1f + 0.2f * punch);
            }
        }

        /// <summary>Показывает числовой остаток здоровья в подписи.</summary>
        /// <param name="health">Текущее здоровье.</param>
        private void SetValueText(int health)
        {
            health = Mathf.Max(0, health);
            if (health == currentHealth)
            {
                return;
            }

            if (currentHealth >= 0)
            {
                punch = 1f;
            }

            currentHealth = health;
            if (valueText != null)
            {
                valueText.text = health.ToString();
            }
        }
    }
}
