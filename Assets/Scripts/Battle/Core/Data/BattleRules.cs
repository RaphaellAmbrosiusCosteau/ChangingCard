using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>
    /// Числовые правила боя. Значения по умолчанию соответствуют базовым правилам прототипа;
    /// все их можно менять в ассете <see cref="BattleConfig"/>.
    /// </summary>
    [Serializable]
    public sealed class BattleRules
    {
        [Header("Heroes")]
        [Tooltip("Здоровье игрока в начале боя (здоровье босса задаётся в его данных).")]
        [SerializeField, Min(1)] private int playerHealth = 20;

        [Header("Board")]
        [Tooltip("Число линий у каждой стороны.")]
        [SerializeField, Range(1, 7)] private int laneCount = 5;

        [Tooltip("Максимальный размер руки.")]
        [SerializeField, Min(1)] private int maxHandSize = 10;

        [Tooltip("Максимум розыгрышей карт за раунд.")]
        [SerializeField, Min(1)] private int maxPlaysPerRound = 5;

        [Header("Energy")]
        [Tooltip("Энергия в первом раунде.")]
        [SerializeField, Min(0)] private int startingEnergy = 3;

        [Tooltip("Восстановление энергии в начале каждого следующего раунда.")]
        [SerializeField, Min(0)] private int energyPerRound = 2;

        [Tooltip("Максимальный запас энергии.")]
        [SerializeField, Min(1)] private int maxEnergy = 10;

        [Header("Hands")]
        [Tooltip("Стартовая рука игрока: раздаётся перед первым ходом, до добора первого хода.")]
        [SerializeField, Min(0)] private int playerStartingHand = 3;

        [Tooltip("Стартовая рука босса: раздаётся перед первым ходом, до добора первого хода.")]
        [SerializeField, Min(0)] private int bossStartingHand = 3;

        [Tooltip("Сколько карт каждая сторона автоматически берёт в начале каждого хода, включая первый.")]
        [SerializeField, Min(0)] private int cardsDrawnPerTurn = 1;

        [Header("Consumables")]
        [Tooltip("Сколько вариантов расходуемого предмета предлагается каждой стороне в начале раунда.")]
        [SerializeField, Min(0)] private int consumableOffersPerRound = 2;

        /// <summary>Здоровье игрока.</summary>
        public int PlayerHealth => playerHealth;

        /// <summary>Число линий у стороны.</summary>
        public int LaneCount => laneCount;

        /// <summary>Максимум карт в руке.</summary>
        public int MaxHandSize => maxHandSize;

        /// <summary>Максимум розыгрышей за раунд.</summary>
        public int MaxPlaysPerRound => maxPlaysPerRound;

        /// <summary>Стартовая энергия.</summary>
        public int StartingEnergy => startingEnergy;

        /// <summary>Восстановление энергии за раунд.</summary>
        public int EnergyPerRound => energyPerRound;

        /// <summary>Максимум энергии.</summary>
        public int MaxEnergy => maxEnergy;

        /// <summary>Стартовая рука игрока.</summary>
        public int PlayerStartingHand => playerStartingHand;

        /// <summary>Стартовая рука босса.</summary>
        public int BossStartingHand => bossStartingHand;

        /// <summary>Автоматический добор в начале каждого хода.</summary>
        public int CardsDrawnPerTurn => cardsDrawnPerTurn;

        /// <summary>Варианты расходников за раунд.</summary>
        public int ConsumableOffersPerRound => consumableOffersPerRound;
    }
}
