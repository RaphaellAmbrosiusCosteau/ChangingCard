using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Что происходит по итогу QTE (<see cref="QteOutcome.Type"/>). Значения хранятся в ассетах — не переставлять.
    /// </summary>
    public enum QteOutcomeType
    {
        /// <summary>Ничего.</summary>
        None = 0,

        /// <summary>Герой игрока получает Amount урона.</summary>
        DamagePlayerHero = 1,

        /// <summary>Каждая карта игрока на поле получает Amount урона (с учётом брони, уклонение не спасает).</summary>
        DamagePlayerCards = 2,

        /// <summary>Босс получает Amount урона.</summary>
        DamageBossHero = 3
    }

    /// <summary>
    /// Одно последствие QTE: тип и сила. Выполняет его <see cref="BattleEngine"/> своими внутренними операциями,
    /// поэтому урон, гибель карт и смена фазы босса проходят по обычным правилам боя.
    /// </summary>
    [Serializable]
    public sealed class QteOutcome
    {
        [Tooltip("Что происходит.")]
        [SerializeField] private QteOutcomeType type;

        [Tooltip("Сила последствия.")]
        [SerializeField, Min(0)] private int amount = 1;

        /// <summary>
        /// Пустое последствие (для сериализации).
        /// </summary>
        public QteOutcome()
        {
        }

        /// <summary>
        /// Создаёт последствие. Используется генератором контента и тестами.
        /// </summary>
        /// <param name="newType">Тип создаваемого объекта или применяемого эффекта.</param>
        /// <param name="newAmount">Величина применяемого изменения.</param>
        public QteOutcome(QteOutcomeType newType, int newAmount)
        {
            type = newType;
            amount = Mathf.Max(0, newAmount);
        }

        /// <summary>Тип.</summary>
        public QteOutcomeType Type => type;

        /// <summary>Сила.</summary>
        public int Amount => amount;

        /// <summary>
        /// Короткое описание для подсказок.
        /// </summary>
        public string Describe()
        {
            switch (type)
            {
                case QteOutcomeType.DamagePlayerHero: return $"{amount} урона вам";
                case QteOutcomeType.DamagePlayerCards: return $"{amount} урона каждой вашей карте";
                case QteOutcomeType.DamageBossHero: return $"{amount} урона боссу";
                default: return string.Empty;
            }
        }
    }
}
