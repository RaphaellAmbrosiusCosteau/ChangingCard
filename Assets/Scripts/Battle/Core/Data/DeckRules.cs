using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Правила состава личной колоды игрока: размер и лимит копий одной карты.
    /// Хранятся в <see cref="BattleConfig"/> и меняются в Inspector; проверку выполняет <see cref="DeckValidator"/>.
    /// </summary>
    [Serializable]
    public sealed class DeckRules
    {
        [Tooltip("Минимум карт в личной колоде.")]
        [SerializeField, Min(1)] private int minDeckSize = 12;

        [Tooltip("Максимум карт в личной колоде (не меньше минимума).")]
        [SerializeField, Min(1)] private int maxDeckSize = 20;

        [Tooltip("Сколько копий одной карты можно положить в колоду.")]
        [SerializeField, Min(1)] private int maxCopiesPerCard = 2;

        /// <summary>
        /// Правила по умолчанию (используются при создании ассета).
        /// </summary>
        public DeckRules()
        {
        }

        /// <summary>
        /// Правила с заданными значениями. Используется тестами.
        /// </summary>
        /// <param name="minDeckSize">Минимальный размер колоды.</param>
        /// <param name="maxDeckSize">Максимальный размер колоды.</param>
        /// <param name="maxCopiesPerCard">Предельное число копий одной карты.</param>
        public DeckRules(int minDeckSize, int maxDeckSize, int maxCopiesPerCard)
        {
            this.minDeckSize = minDeckSize;
            this.maxDeckSize = maxDeckSize;
            this.maxCopiesPerCard = maxCopiesPerCard;
        }

        /// <summary>Минимум карт в колоде.</summary>
        public int MinDeckSize => Mathf.Max(1, minDeckSize);

        /// <summary>Максимум карт в колоде.</summary>
        public int MaxDeckSize => Mathf.Max(MinDeckSize, maxDeckSize);

        /// <summary>Лимит копий одной карты.</summary>
        public int MaxCopiesPerCard => Mathf.Max(1, maxCopiesPerCard);
    }
}
