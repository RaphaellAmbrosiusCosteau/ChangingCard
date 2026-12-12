using System;
using UnityEngine;

namespace ChangingCard.Battle
{
    /// <summary>Начальное здоровье, число линий и лимит розыгрышей за раунд.</summary>
    [Serializable]
    public sealed class BattleRules
    {
        [SerializeField, Min(1)] private int playerHealth;
        [SerializeField, Range(1, 7)] private int laneCount;
        [SerializeField, Min(1)] private int maxPlaysPerRound;

        /// <summary>Создаёт набор правил карточного боя.</summary>
        /// <param name="playerHealth">Начальное здоровье игрока.</param>
        /// <param name="laneCount">Число линий на каждой стороне.</param>
        /// <param name="maxPlaysPerRound">Предельное количество розыгрышей за раунд.</param>
        public BattleRules(int playerHealth = 20, int laneCount = 5, int maxPlaysPerRound = 5)
        {
            this.playerHealth = playerHealth;
            this.laneCount = laneCount;
            this.maxPlaysPerRound = maxPlaysPerRound;
        }

        /// <summary>Начальное здоровье игрока.</summary>
        public int PlayerHealth => Mathf.Max(1, playerHealth);

        /// <summary>Число линий на каждой стороне.</summary>
        public int LaneCount => Mathf.Clamp(laneCount, 1, 7);

        /// <summary>Предельное количество розыгрышей за раунд.</summary>
        public int MaxPlaysPerRound => Mathf.Max(1, maxPlaysPerRound);
    }
}
